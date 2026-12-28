using THPerfection.LevelGen;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

/// <summary>
/// Keeps <see cref="NavMap"/> up to date with the layout and with each target, then points every
/// <see cref="NavAgent"/> along its route while spacing it out from the agents around it.
/// </summary>
[BurstCompile]
[UpdateAfter(typeof(FollowPlayerSystem))]
[UpdateBefore(typeof(MoveToSystem))]
public partial struct NavSteeringSystem : ISystem
{
    EntityQuery _agents;

    [BurstCompile]
    public void OnCreate(ref SystemState state)
    {
        _agents = SystemAPI.QueryBuilder().WithAll<NavAgent, LocalTransform>().Build();
        state.RequireForUpdate(_agents);

        Entity map = state.EntityManager.CreateEntity();
        state.EntityManager.AddComponentData(map, new NavMap
        {
            Grid = NavGrid.CreateEmpty(Allocator.Persistent),
            Fields = new NativeArray<NavField>(NavMap.MaxTargets, Allocator.Persistent),
            Distances = new NativeArray<int>(1, Allocator.Persistent),
        });
    }

    [BurstCompile]
    public void OnDestroy(ref SystemState state)
    {
        state.CompleteDependency();
        if (!SystemAPI.TryGetSingletonRW(out RefRW<NavMap> map))
            return;

        map.ValueRW.Grid.Dispose();
        if (map.ValueRO.Distances.IsCreated)
            map.ValueRW.Distances.Dispose();
        if (map.ValueRO.Fields.IsCreated)
            map.ValueRW.Fields.Dispose();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        // The grid and distance maps are rebuilt in place, so last frame's readers must be done.
        state.CompleteDependency();

        ref NavMap map = ref SystemAPI.GetSingletonRW<NavMap>().ValueRW;
        RefreshGrid(ref state, ref map);
        RefreshFields(ref state, ref map);

        var neighbors = new NativeParallelMultiHashMap<int2, NavNeighbor>(
            _agents.CalculateEntityCount(), state.WorldUpdateAllocator);

        state.Dependency = new CollectNeighborsJob
        {
            Map = map,
            Neighbors = neighbors.AsParallelWriter(),
        }.ScheduleParallel(state.Dependency);

        state.Dependency = new SteerJob
        {
            DeltaTime = SystemAPI.Time.DeltaTime,
            Map = map,
            Neighbors = neighbors,
        }.ScheduleParallel(state.Dependency);
    }

    void RefreshGrid(ref SystemState state, ref NavMap map)
    {
        bool hasLayout = SystemAPI.TryGetSingletonEntity<BuildingLayoutSingletonTag>(out Entity layoutEntity);
        BuildingLayoutBlobRef layout = hasLayout
            ? SystemAPI.GetComponent<BuildingLayoutBlobRef>(layoutEntity)
            : default;

        // The version restarts when a run is cleared, so the one-frame change flag is checked too.
        bool changed = layout.LayoutVersion != map.LayoutVersion
            || (hasLayout && SystemAPI.IsComponentEnabled<BuildingLayoutChanged>(layoutEntity));
        if (!changed)
            return;

        map.Grid.Dispose();
        map.Distances.Dispose();
        for (int i = 0; i < map.Fields.Length; i++)
            map.Fields[i] = default;
        map.LayoutVersion = layout.LayoutVersion;

        if (!layout.Layout.IsCreated)
        {
            map.Grid = NavGrid.CreateEmpty(Allocator.Persistent);
            map.Distances = new NativeArray<int>(1, Allocator.Persistent);
            return;
        }

        BuildingSpatialConfig config = SystemAPI.GetComponent<BuildingSpatialConfig>(layoutEntity);
        map.Grid = NavGrid.Build(
            ref layout.Layout.Value,
            FloorId.Main,
            config.CellSize,
            NavGrid.DefaultTilesPerCell,
            NavGrid.DefaultDoorwayWidth,
            Allocator.Persistent);
        map.Distances = new NativeArray<int>(
            math.max(1, map.Grid.TileCount * NavMap.MaxTargets), Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
    }

    void RefreshFields(ref SystemState state, ref NavMap map)
    {
        var wanted = new NativeHashSet<Entity>(NavMap.MaxTargets, Allocator.Temp);
        foreach (RefRO<NavAgent> agent in SystemAPI.Query<RefRO<NavAgent>>())
        {
            Entity target = agent.ValueRO.Target;
            if (target != Entity.Null && SystemAPI.HasComponent<LocalTransform>(target))
                wanted.Add(target);
        }

        for (int i = 0; i < map.Fields.Length; i++)
        {
            if (map.Fields[i].Target != Entity.Null && !wanted.Contains(map.Fields[i].Target))
                map.Fields[i] = default;
        }

        foreach (Entity target in wanted)
        {
            int slot = map.FindField(target);
            if (slot < 0)
                slot = FindFreeSlot(in map);
            if (slot < 0)
                continue; // More than MaxTargets: agents of the extra targets wait for a slot.

            NavField field = map.Fields[slot];
            bool isNew = field.Target != target;
            field.Target = target;
            field.TargetPosition = TopDownPlane.FromPosition(SystemAPI.GetComponent<LocalTransform>(target).Position);

            int2 tile = map.Grid.WorldToTile(field.TargetPosition);
            bool moved = isNew || !field.HasDistances || !tile.Equals(field.TargetTile);

            // A target that leaves the building keeps its last reachable distance map.
            if (moved && map.Grid.IsWalkable(tile))
            {
                int count = map.Grid.TileCount;
                map.Grid.ComputeDistances(tile, map.Distances.GetSubArray(slot * count, count));
                field.TargetTile = tile;
                field.HasDistances = true;
            }

            map.Fields[slot] = field;
        }

        wanted.Dispose();
    }

    static int FindFreeSlot(in NavMap map)
    {
        for (int i = 0; i < map.Fields.Length; i++)
        {
            if (map.Fields[i].Target == Entity.Null)
                return i;
        }

        return -1;
    }

    struct NavNeighbor
    {
        public Entity Entity;
        public float2 Position;

        /// <summary>Walking cost left to its target. Lower goes first when two agents want the same spot.</summary>
        public int RemainingCost;
    }

    /// <summary>Neighbor buckets are this wide, which is also the largest usable spacing.</summary>
    const float BucketSize = 30f;

    static int2 BucketOf(float2 position) => (int2)math.floor(position / BucketSize);

    static int RemainingCost(in NavMap map, int slot, float2 position)
    {
        if (slot < 0 || !map.Fields[slot].HasDistances)
            return NavGrid.Unreachable;

        int2 tile = map.Grid.WorldToTile(position);
        return map.Grid.IsWalkable(tile)
            ? map.Distances[slot * map.Grid.TileCount + map.Grid.IndexOf(tile)]
            : NavGrid.Unreachable;
    }

    [BurstCompile]
    partial struct CollectNeighborsJob : IJobEntity
    {
        [ReadOnly] public NavMap Map;
        public NativeParallelMultiHashMap<int2, NavNeighbor>.ParallelWriter Neighbors;

        void Execute(Entity entity, in NavAgent agent, in LocalTransform transform)
        {
            float2 position = TopDownPlane.FromPosition(transform.Position);
            Neighbors.Add(BucketOf(position), new NavNeighbor
            {
                Entity = entity,
                Position = position,
                RemainingCost = RemainingCost(in Map, Map.FindField(agent.Target), position),
            });
        }
    }

    [BurstCompile]
    partial struct SteerJob : IJobEntity
    {
        /// <summary>How strongly crowding bends the route.</summary>
        const float PushWeight = 0.5f;

        /// <summary>Fastest shuffle away from a neighbor, as a fraction of max speed.</summary>
        const float MaxNudge = 0.6f;

        /// <summary>How strongly an agent steps around someone standing in its way.</summary>
        const float SidestepWeight = 0.8f;

        /// <summary>Pushes weaker than this are ignored while waiting, so packed agents stand still.</summary>
        const float PushDeadZone = 0.15f;

        /// <summary>This many close neighbors plus one in the way counts as packed.</summary>
        const int PackedNeighbors = 3;

        /// <summary>Slowest speed for an agent that can still get around the one in front.</summary>
        const float SqueezeSpeed = 0.35f;

        /// <summary>A neighbor nearer than this fraction of spacing stops forward movement.</summary>
        const float OverlapCloseness = 0.4f;

        /// <summary>Forward speed returns over this much more distance, as a fraction of spacing.</summary>
        const float OverlapEaseRange = 0.25f;

        /// <summary>How fast the speed fraction changes, per second.</summary>
        const float SpeedChangeRate = 5f;

        /// <summary>Shoulder room used when checking for a clear line, as a fraction of spacing.</summary>
        const float HalfWidthOfSpacing = 0.35f;

        /// <summary>Close neighbors considered per agent. Only a badly overlapping crowd has more.</summary>
        const int MaxCloseNeighbors = 32;

        public float DeltaTime;
        [ReadOnly] public NavMap Map;
        [ReadOnly] public NativeParallelMultiHashMap<int2, NavNeighbor> Neighbors;

        void Execute(Entity entity, ref MoveToTarget moveTo, ref NavAgent agent, in LocalTransform transform)
        {
            float2 position = TopDownPlane.FromPosition(transform.Position);
            moveTo.IsActive = true;

            int slot = Map.FindField(agent.Target);
            if (slot < 0)
            {
                Stop(ref moveTo, ref agent, position);
                return;
            }

            NavField field = Map.Fields[slot];
            float2 toTarget = field.TargetPosition - position;
            float spacing = math.clamp(agent.Spacing, 0f, BucketSize);

            bool onMap = Map.Grid.IsWalkable(Map.Grid.WorldToTile(position));
            float2 waypoint = field.TargetPosition;
            int remaining = RemainingCost(in Map, slot, position);
            if (onMap && field.HasDistances)
            {
                if (remaining == NavGrid.Unreachable)
                {
                    Stop(ref moveTo, ref agent, position);
                    return;
                }

                int count = Map.Grid.TileCount;
                waypoint = Map.Grid.FindWaypoint(
                    position,
                    field.TargetPosition,
                    new NativeSlice<int>(Map.Distances, slot * count, count),
                    spacing * HalfWidthOfSpacing);
            }

            bool arrived = math.lengthsq(toTarget) < spacing * spacing
                && (!onMap || Map.Grid.CanWalk(position, field.TargetPosition));
            float2 route = arrived ? float2.zero : math.normalizesafe(waypoint - position);

            Crowd crowd = LookAround(entity, position, route, remaining, spacing);
            float push = math.length(crowd.Push);

            float speed = 0f;
            if (!arrived)
            {
                bool packed = crowd.CloseCount >= PackedNeighbors;
                speed = math.max(1f - crowd.Blocked, packed ? 0f : SqueezeSpeed);

                // Already overlapping someone: make room before pressing on.
                speed *= math.saturate((crowd.Closest - OverlapCloseness) / OverlapEaseRange);
            }

            agent.Nudge = push > PushDeadZone
                ? crowd.Push / push * math.min(push - PushDeadZone, MaxNudge)
                : float2.zero;

            float2 desired = math.normalizesafe(
                route + crowd.Push * PushWeight + crowd.Sidestep * SidestepWeight, route);
            if (math.lengthsq(desired) < 0.5f)
                speed = 0f;
            else
                agent.Heading = TurnTowards(agent.Heading, desired, agent.TurnRate * DeltaTime);

            // Ease off while facing the wrong way, so tight turns do not swing wide.
            speed *= math.lerp(0.3f, 1f, math.saturate(math.dot(agent.Heading, desired)));

            float maxChange = SpeedChangeRate * DeltaTime;
            agent.SpeedScale += math.clamp(speed - agent.SpeedScale, -maxChange, maxChange);

            // MoveToSystem only uses the direction; NavVelocitySystem applies the speed.
            moveTo.TargetPosition = position + agent.Heading * BucketSize;
        }

        static void Stop(ref MoveToTarget moveTo, ref NavAgent agent, float2 position)
        {
            moveTo.TargetPosition = position;
            agent.SpeedScale = 0f;
            agent.Nudge = float2.zero;
        }

        struct Crowd
        {
            /// <summary>Sum of directions away from neighbors that are too close, stronger when closer.</summary>
            public float2 Push;
            public float2 Sidestep;

            /// <summary>0 = nobody in the way, 1 = someone standing right in front.</summary>
            public float Blocked;
            public int CloseCount;

            /// <summary>Distance to the nearest neighbor as a fraction of spacing.</summary>
            public float Closest;
        }

        Crowd LookAround(Entity self, float2 position, float2 route, int remaining, float spacing)
        {
            var crowd = new Crowd { Closest = float.MaxValue };
            if (spacing <= 0f)
                return crowd;

            int2 bucket = BucketOf(position);
            for (int y = -1; y <= 1; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    if (!Neighbors.TryGetFirstValue(bucket + new int2(x, y), out NavNeighbor other, out var iterator))
                        continue;

                    do
                    {
                        if (other.Entity == self)
                            continue;
                        if (crowd.CloseCount >= MaxCloseNeighbors)
                            return crowd;

                        Consider(self, position, route, remaining, spacing, in other, ref crowd);
                    }
                    while (Neighbors.TryGetNextValue(out other, ref iterator));
                }
            }

            return crowd;
        }

        void Consider(
            Entity self,
            float2 position,
            float2 route,
            int remaining,
            float spacing,
            in NavNeighbor other,
            ref Crowd crowd)
        {
            float reach = spacing * 1.2f;
            float2 offset = other.Position - position;
            float distance = math.length(offset);
            if (distance > reach)
                return;

            // Agents on opposite sides of a wall do not crowd each other.
            if (Map.Grid.IsWalkable(Map.Grid.WorldToTile(position)) && !Map.Grid.CanWalk(position, other.Position))
                return;

            crowd.CloseCount++;

            float2 away;
            if (distance > 0.01f)
            {
                away = -offset / distance;
            }
            else
            {
                // Stacked exactly: every entity picks its own direction out.
                math.sincos(self.Index * 2.4f, out float sin, out float cos);
                away = new float2(cos, sin);
            }

            // Rises steeply up close, so a tight pair separates even when the crowd around it pushes back.
            float closeness = distance / spacing;
            crowd.Closest = math.min(crowd.Closest, closeness);
            if (closeness < 1f)
                crowd.Push += away * ((1f - closeness) / (closeness + 0.15f));

            bool ahead = math.dot(-away, route) > 0.6f;
            bool goesFirst = other.RemainingCost < remaining
                || (other.RemainingCost == remaining && other.Entity.Index < self.Index);
            if (!ahead || !goesFirst)
                return;

            float blocked = math.saturate((reach - distance) / (spacing * 0.4f));
            crowd.Blocked = math.max(crowd.Blocked, blocked);

            float2 left = new float2(-route.y, route.x);
            float side = math.dot(left, offset);
            bool goLeft = math.abs(side) > 0.05f * spacing ? side < 0f : (self.Index & 1) == 0;
            crowd.Sidestep += (goLeft ? left : -left) * blocked;
        }

        static float2 TurnTowards(float2 heading, float2 desired, float maxAngle)
        {
            if (math.lengthsq(heading) < 0.5f)
                return desired;

            float angle = math.atan2(
                heading.x * desired.y - heading.y * desired.x,
                math.dot(heading, desired));
            math.sincos(math.clamp(angle, -maxAngle, maxAngle), out float sin, out float cos);
            return math.normalize(new float2(
                heading.x * cos - heading.y * sin,
                heading.x * sin + heading.y * cos));
        }
    }
}
