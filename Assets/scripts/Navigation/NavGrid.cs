using System;
using THPerfection.LevelGen;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Mathematics;

/// <summary>
/// Walkable tiles for the whole building. Each layout cell is split into
/// <see cref="TilesPerCell"/> squared tiles, and every tile stores which of its eight
/// neighbors can be stepped to. Built from <see cref="BuildingLayoutBlob"/>.
/// </summary>
public struct NavGrid : IDisposable
{
    /// <summary>5 puts exactly one 30-unit tile in a doorway at the default 150-unit cell size. Keep it odd.</summary>
    public const int DefaultTilesPerCell = 5;

    /// <summary>
    /// Clear doorway width in world units. The door model's 38-unit gap is off-center, so the
    /// two mirrored halves of a connected doorway only overlap by about this much.
    /// </summary>
    public const float DefaultDoorwayWidth = 30f;

    public const int DirectionCount = 8;
    public const int StraightCost = 10;
    public const int DiagonalCost = 14;
    public const int Unreachable = int.MaxValue;

    const ushort WalkableBit = 1 << 8;

    /// <summary>Lowest tile coordinate covered by <see cref="Tiles"/>.</summary>
    public int2 Min;
    public int2 Size;
    public int TilesPerCell;
    public float CellSize;
    public float TileSize;

    /// <summary>Bits 0-7: open directions (see <see cref="Direction"/>). Bit 8: walkable.</summary>
    public NativeArray<ushort> Tiles;

    public int TileCount => Size.x * Size.y;

    public void Dispose()
    {
        if (Tiles.IsCreated)
            Tiles.Dispose();
        this = default;
    }

    /// <summary>A grid with no walkable tiles. Its array is still allocated, because jobs need a valid container.</summary>
    public static NavGrid CreateEmpty(Allocator allocator) => new()
    {
        TilesPerCell = 1,
        CellSize = 1f,
        TileSize = 1f,
        Tiles = new NativeArray<ushort>(1, allocator),
    };

    /// <summary>0-3 are straight steps, 4-7 are diagonal.</summary>
    public static int2 Direction(int index) => index switch
    {
        0 => new int2(1, 0),
        1 => new int2(-1, 0),
        2 => new int2(0, 1),
        3 => new int2(0, -1),
        4 => new int2(1, 1),
        5 => new int2(1, -1),
        6 => new int2(-1, 1),
        _ => new int2(-1, -1),
    };

    static int DirectionIndex(int2 d)
    {
        if (d.y == 0)
            return d.x > 0 ? 0 : 1;
        if (d.x == 0)
            return d.y > 0 ? 2 : 3;
        return d.x > 0 ? (d.y > 0 ? 4 : 5) : (d.y > 0 ? 6 : 7);
    }

    public int2 WorldToTile(float2 worldXZ) =>
        (int2)math.floor((worldXZ + CellSize * 0.5f) / TileSize);

    public float2 TileCenter(int2 tile) =>
        ((float2)tile + 0.5f) * TileSize - CellSize * 0.5f;

    public bool Contains(int2 tile)
    {
        int2 local = tile - Min;
        return math.all(local >= 0) && math.all(local < Size);
    }

    public int IndexOf(int2 tile)
    {
        int2 local = tile - Min;
        return local.y * Size.x + local.x;
    }

    public int2 TileAt(int index) => Min + new int2(index % Size.x, index / Size.x);

    public bool IsWalkable(int2 tile) =>
        Contains(tile) && (Tiles[IndexOf(tile)] & WalkableBit) != 0;

    public bool CanStep(int tileIndex, int direction) =>
        (Tiles[tileIndex] & (1 << direction)) != 0;

    /// <summary>True when a straight line between two points never crosses a wall.</summary>
    public bool CanWalk(float2 from, float2 to)
    {
        int2 tile = WorldToTile(from);
        int2 end = WorldToTile(to);
        if (!IsWalkable(tile) || !IsWalkable(end))
            return false;

        float2 start = (from + CellSize * 0.5f) / TileSize;
        float2 delta = (to - from) / TileSize;
        int2 step = new int2(delta.x > 0f ? 1 : -1, delta.y > 0f ? 1 : -1);

        // Fraction of the line covered when it reaches the next vertical / horizontal tile border.
        float2 perTile = new float2(
            delta.x != 0f ? math.abs(1f / delta.x) : float.MaxValue,
            delta.y != 0f ? math.abs(1f / delta.y) : float.MaxValue);
        float2 next = new float2(
            NextBorder(start.x, tile.x, step.x, perTile.x),
            NextBorder(start.y, tile.y, step.y, perTile.y));

        int guard = math.csum(math.abs(end - tile));
        while (guard-- > 0 && !tile.Equals(end))
        {
            int2 move;
            if (tile.x == end.x)
                move = new int2(0, step.y);
            else if (tile.y == end.y)
                move = new int2(step.x, 0);
            else if (math.abs(next.x - next.y) < 1e-5f)
                move = step;
            else if (next.x < next.y)
                move = new int2(step.x, 0);
            else
                move = new int2(0, step.y);

            if (!CanStep(IndexOf(tile), DirectionIndex(move)))
                return false;

            tile += move;
            if (move.x != 0)
                next.x += perTile.x;
            if (move.y != 0)
                next.y += perTile.y;
        }

        return true;
    }

    static float NextBorder(float start, int tile, int step, float perTile)
    {
        if (perTile == float.MaxValue)
            return float.MaxValue;
        return (step > 0 ? tile + 1 - start : start - tile) * perTile;
    }

    /// <summary>
    /// <see cref="CanWalk"/> for a body with width: both shoulders must have a clear line too.
    /// </summary>
    public bool CanWalkWide(float2 from, float2 to, float halfWidth)
    {
        if (!CanWalk(from, to))
            return false;

        float2 along = math.normalizesafe(to - from);
        float2 side = new float2(-along.y, along.x) * halfWidth;
        return CanWalk(from, from + side) && CanWalk(from + side, to + side)
            && CanWalk(from, from - side) && CanWalk(from - side, to - side);
    }

    public static NavGrid Build(
        ref BuildingLayoutBlob layout,
        FloorId floor,
        float cellSize,
        int tilesPerCell,
        float doorwayWidth,
        Allocator allocator)
    {
        var grid = new NavGrid();
        int2 minCell = int.MaxValue;
        int2 maxCell = int.MinValue;
        for (int i = 0; i < layout.Cells.Length; i++)
        {
            ref BuildingLayoutCellBlob cell = ref layout.Cells[i];
            if (cell.Floor != floor)
                continue;
            minCell = math.min(minCell, new int2(cell.CellX, cell.CellY));
            maxCell = math.max(maxCell, new int2(cell.CellX, cell.CellY));
        }

        if (minCell.x > maxCell.x)
            return CreateEmpty(allocator);

        grid.TilesPerCell = math.max(1, tilesPerCell);
        grid.CellSize = cellSize;
        grid.TileSize = cellSize / grid.TilesPerCell;
        grid.Min = minCell * grid.TilesPerCell;
        grid.Size = (maxCell - minCell + 1) * grid.TilesPerCell;
        grid.Tiles = new NativeArray<ushort>(grid.TileCount, allocator);

        for (int i = 0; i < layout.Cells.Length; i++)
        {
            BuildingLayoutCellBlob cell = layout.Cells[i];
            if (cell.Floor == floor)
                grid.StampCell(ref layout, in cell, doorwayWidth);
        }

        grid.LinkDiagonals();
        return grid;
    }

    void StampCell(ref BuildingLayoutBlob layout, in BuildingLayoutCellBlob cell, float doorwayWidth)
    {
        int n = TilesPerCell;
        int2 cellCoord = new int2(cell.CellX, cell.CellY);
        int2 origin = cellCoord * n;

        for (int direction = 0; direction < 4; direction++)
        {
            int2 offset = Direction(direction);
            bool open = false;
            bool doorOnly = false;
            if (BuildingLayoutLookup.TryGetCell(ref layout, cell.Floor, cellCoord + offset, out BuildingLayoutCellBlob other))
            {
                if (other.RoomInstanceId == cell.RoomInstanceId)
                {
                    open = true;
                }
                else
                {
                    DoorSide side = SideOf(direction);
                    open = GridTransforms.HasDoor(cell.Doors, side)
                        && GridTransforms.HasDoor(other.Doors, GridTransforms.Opposite(side));
                    doorOnly = true;
                }
            }

            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int2 local = new int2(x, y);
                    int2 next = local + offset;
                    bool insideCell = math.all(next >= 0) && math.all(next < n);
                    int along = offset.x != 0 ? y : x;
                    bool canStep = insideCell || (open && (!doorOnly || IsDoorwayTile(along, doorwayWidth)));

                    int index = IndexOf(origin + local);
                    int bits = Tiles[index] | WalkableBit;
                    if (canStep)
                        bits |= 1 << direction;
                    Tiles[index] = (ushort)bits;
                }
            }
        }
    }

    static DoorSide SideOf(int direction) => direction switch
    {
        0 => DoorSide.East,
        1 => DoorSide.West,
        2 => DoorSide.North,
        _ => DoorSide.South,
    };

    /// <summary>A tile fits the doorway when its whole width does. The middle tile always counts.</summary>
    bool IsDoorwayTile(int along, float doorwayWidth)
    {
        float fromMiddle = math.abs(along - (TilesPerCell - 1) * 0.5f);
        return fromMiddle < 0.75f || (fromMiddle + 0.5f) * TileSize <= doorwayWidth * 0.5f + 0.01f;
    }

    /// <summary>A diagonal is open only when both ways around its corner are, so nothing clips a wall end.</summary>
    void LinkDiagonals()
    {
        for (int i = 0; i < Tiles.Length; i++)
        {
            if ((Tiles[i] & WalkableBit) == 0)
                continue;

            int2 tile = TileAt(i);
            for (int direction = 4; direction < DirectionCount; direction++)
            {
                int2 offset = Direction(direction);
                int alongX = DirectionIndex(new int2(offset.x, 0));
                int alongY = DirectionIndex(new int2(0, offset.y));
                if (!CanStep(i, alongX) || !CanStep(i, alongY))
                    continue;

                if (CanStep(IndexOf(tile + new int2(offset.x, 0)), alongY)
                    && CanStep(IndexOf(tile + new int2(0, offset.y)), alongX))
                    Tiles[i] = (ushort)(Tiles[i] | (1 << direction));
            }
        }
    }

    /// <summary>
    /// Fills <paramref name="distances"/> with the walking cost from every tile to
    /// <paramref name="target"/> (Dijkstra with one bucket per possible step cost).
    /// </summary>
    public void ComputeDistances(int2 target, NativeArray<int> distances)
    {
        for (int i = 0; i < distances.Length; i++)
            distances[i] = Unreachable;

        if (!IsWalkable(target))
            return;

        const int bucketCount = DiagonalCost + 1;
        var buckets = new NativeArray<UnsafeList<int>>(bucketCount, Allocator.Temp);
        for (int i = 0; i < bucketCount; i++)
            buckets[i] = new UnsafeList<int>(64, Allocator.Temp);

        int start = IndexOf(target);
        distances[start] = 0;
        UnsafeList<int> first = buckets[0];
        first.Add(start);
        buckets[0] = first;

        int pending = 1;
        for (int cost = 0; pending > 0; cost++)
        {
            int slot = cost % bucketCount;
            UnsafeList<int> current = buckets[slot];

            // Steps always cost more than zero and less than the bucket count,
            // so nothing is added to this bucket while it is being read.
            for (int i = 0; i < current.Length; i++)
            {
                pending--;
                int index = current[i];
                if (distances[index] != cost)
                    continue;

                int2 tile = TileAt(index);
                for (int direction = 0; direction < DirectionCount; direction++)
                {
                    if (!CanStep(index, direction))
                        continue;

                    int next = IndexOf(tile + Direction(direction));
                    int nextCost = cost + (direction < 4 ? StraightCost : DiagonalCost);
                    if (nextCost >= distances[next])
                        continue;

                    distances[next] = nextCost;
                    int nextSlot = nextCost % bucketCount;
                    UnsafeList<int> bucket = buckets[nextSlot];
                    bucket.Add(next);
                    buckets[nextSlot] = bucket;
                    pending++;
                }
            }

            current.Clear();
            buckets[slot] = current;
        }

        for (int i = 0; i < bucketCount; i++)
            buckets[i].Dispose();
        buckets.Dispose();
    }

    /// <summary>
    /// The farthest point on the way to the target that can be walked to in a straight line.
    /// Returns <paramref name="targetPosition"/> itself once that is in clear view.
    /// </summary>
    public float2 FindWaypoint(
        float2 position,
        float2 targetPosition,
        NativeSlice<int> distances,
        float halfWidth)
    {
        if (CanWalkWide(position, targetPosition, halfWidth))
            return targetPosition;

        const int maxSteps = 60;
        var path = new FixedList512Bytes<int>();
        int index = IndexOf(WorldToTile(position));
        while (path.Length < maxSteps && distances[index] > 0)
        {
            int best = -1;
            int bestCost = Unreachable;
            int2 tile = TileAt(index);
            for (int direction = 0; direction < DirectionCount; direction++)
            {
                if (!CanStep(index, direction))
                    continue;

                int next = IndexOf(tile + Direction(direction));
                if (distances[next] == Unreachable)
                    continue;

                int total = distances[next] + (direction < 4 ? StraightCost : DiagonalCost);
                if (total < bestCost)
                {
                    bestCost = total;
                    best = next;
                }
            }

            if (best < 0)
                break;

            path.Add(best);
            index = best;
        }

        // Already on the target's tile, but too close to a wall for the wide check.
        if (path.Length == 0)
            return targetPosition;

        int visible = 0;
        int low = 1;
        int high = path.Length - 1;
        while (low <= high)
        {
            int middle = (low + high) >> 1;
            if (CanWalkWide(position, TileCenter(TileAt(path[middle])), halfWidth))
            {
                visible = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return TileCenter(TileAt(path[visible]));
    }
}
