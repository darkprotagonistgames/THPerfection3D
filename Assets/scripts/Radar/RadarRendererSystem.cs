using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

/// <summary>
/// Managed system that paints a <see cref="Texture2D"/> radar each frame: a grid background, a round
/// blip in three flat palette steps for every <see cref="HeatSignatureData"/> entity in range, and a dot for the player.
/// The view is centered on the player when <see cref="RadarRendererConfig.FollowPlayer"/> is set.
/// Uses <see cref="SystemBase"/> (class) so that managed fields like Texture2D and arrays
/// are kept alive across frames. <see cref="ISystem"/> is a struct and cannot safely
/// hold managed references between OnCreate and OnUpdate.
/// The resulting texture is stored in <see cref="RadarTextureHolder.Texture"/> and consumed
/// by <c>GameHudController</c> (and the older <see cref="RadarUIBridge"/>).
/// Buffers are allocated lazily on the first <see cref="OnUpdate"/> once the config singleton
/// is available, and reallocated if <see cref="RadarRendererConfig.MapSizePixels"/> changes.
/// </summary>
public partial class RadarRendererSystem : SystemBase
{
    private const int PlayerDotRadius = 6;

    /// <summary>Blip brightness below this draws the rim color, below <see cref="MidMaxBrightness"/> the mid color, else the core.</summary>
    private const float RimMaxBrightness = 0.66f;
    private const float MidMaxBrightness = 0.85f;
    private const int GridLineWidth   = 2;

    private int       _allocatedSize;
    private float[]   _heatGrid;
    private Color32[] _pixels;
    private Texture2D _texture;

    protected override void OnCreate()
    {
        RequireForUpdate<RadarRendererConfig>();
    }

    protected override void OnDestroy()
    {
        if (_texture != null)
            UnityEngine.Object.Destroy(_texture);

        RadarTextureHolder.Texture = null;
    }

    protected override void OnUpdate()
    {
        RadarRendererConfig config  = SystemAPI.GetSingleton<RadarRendererConfig>();
        int                 mapSize = config.MapSizePixels;

        // Allocate (or reallocate) buffers when the configured size changes.
        if (mapSize != _allocatedSize)
            ReallocateBuffers(mapSize);

        System.Array.Clear(_heatGrid, 0, _heatGrid.Length);

        bool   hasPlayer = false;
        float2 playerXZ  = default;
        foreach (var transformRef in
                 SystemAPI.Query<RefRO<LocalTransform>>().WithAll<PlayerMovementData>())
        {
            playerXZ  = transformRef.ValueRO.Position.xz;
            hasPlayer = true;
            break;
        }

        float2 center = config.FollowPlayer && hasPlayer ? playerXZ : config.WorldCenterXZ;
        float  extent = math.max(config.WorldHalfExtent, 1f);

        // 1. Stamp a blip for every qualifying signature in range.
        float maxHeat = 0f;
        foreach (var (dataRef, transformRef) in
                 SystemAPI.Query<RefRO<HeatSignatureData>, RefRO<LocalTransform>>())
        {
            HeatSignatureData data = dataRef.ValueRO;
            if ((data.SignatureType & config.FilterFlags) == 0 || data.Heat <= 0)
                continue;

            // Out of range: leave it off. Pinning to the edge would stack heat there and dim real blips.
            if (!TryWorldToPixel(transformRef.ValueRO.Position.xz, center, extent, mapSize, out int2 pixel))
                continue;

            int radius = math.max(1, config.BlipRadiusPixels + math.max(0, data.Spread));
            StampBlip(pixel, radius, data.Heat, mapSize, ref maxHeat);
        }

        // 2. Colorize.
        Paint(config, mapSize, maxHeat);

        if (hasPlayer && TryWorldToPixel(playerXZ, center, extent, mapSize, out int2 playerPixel))
            DrawDot(playerPixel, PlayerDotRadius, config.PlayerColor, mapSize);

        // 3. Upload to GPU.
        _texture.SetPixels32(_pixels);
        _texture.Apply(false);
    }

    /// <summary>Maps world XZ into the texture. False when outside ±extent around center.</summary>
    private static bool TryWorldToPixel(float2 worldXZ, float2 center, float extent, int mapSize, out int2 pixel)
    {
        float2 offset = worldXZ - center;
        pixel = math.clamp((int2)((offset + extent) / (2f * extent) * mapSize), 0, mapSize - 1);
        return !math.any(math.abs(offset) > extent);
    }

    /// <summary>Adds a round blob of heat that fades out toward <paramref name="radius"/>.</summary>
    private void StampBlip(int2 center, int radius, float heat, int mapSize, ref float maxHeat)
    {
        int   minX     = math.max(0, center.x - radius);
        int   maxX     = math.min(mapSize - 1, center.x + radius);
        int   minY     = math.max(0, center.y - radius);
        int   maxY     = math.min(mapSize - 1, center.y + radius);
        float invRadSq = 1f / (radius * radius);

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                int   dx      = x - center.x;
                int   dy      = y - center.y;
                float falloff = 1f - (dx * dx + dy * dy) * invRadSq;
                if (falloff <= 0f)
                    continue;

                int   index = y * mapSize + x;
                float total = _heatGrid[index] + heat * falloff * falloff;
                _heatGrid[index] = total;
                maxHeat = math.max(maxHeat, total);
            }
        }
    }

    /// <summary>Background and grid (lines aligned to the middle), with heat painted over the top.</summary>
    private void Paint(in RadarRendererConfig config, int mapSize, float maxHeat)
    {
        int   half    = mapSize / 2;
        int   spacing = config.GridSpacingPixels;
        float invMax  = maxHeat > 0f ? 1f / maxHeat : 0f;

        for (int y = 0; y < mapSize; y++)
        {
            bool gridRow = IsGridLine(y, half, spacing);
            int  row     = y * mapSize;
            for (int x = 0; x < mapSize; x++)
            {
                float heat = _heatGrid[row + x];
                if (heat > 0f)
                {
                    // Flat palette steps (rim, mid, core), never a blend, so every pixel stays on palette.
                    float t = math.lerp(config.MinBlipBrightness, 1f, heat * invMax);
                    _pixels[row + x] = t < RimMaxBrightness ? config.BlipRimColor
                        : t < MidMaxBrightness ? config.BlipMidColor
                        : config.TargetColor;
                }
                else
                {
                    _pixels[row + x] = gridRow || IsGridLine(x, half, spacing)
                        ? config.GridColor
                        : config.BackgroundColor;
                }
            }
        }
    }

    /// <summary>True on grid lines, and on a double-width cross through the middle.</summary>
    private static bool IsGridLine(int coordinate, int half, int spacing)
    {
        int offset = coordinate - half;
        if (offset >= -GridLineWidth && offset < GridLineWidth)
            return true;

        return spacing > 0 && ((offset % spacing) + spacing) % spacing < GridLineWidth;
    }

    private void DrawDot(int2 center, int radius, Color32 color, int mapSize)
    {
        for (int y = math.max(0, center.y - radius); y <= math.min(mapSize - 1, center.y + radius); y++)
        {
            for (int x = math.max(0, center.x - radius); x <= math.min(mapSize - 1, center.x + radius); x++)
            {
                int dx = x - center.x;
                int dy = y - center.y;
                if (dx * dx + dy * dy <= radius * radius)
                    _pixels[y * mapSize + x] = color;
            }
        }
    }

    /// <summary>
    /// Destroys the old texture and recreates all buffers at the new <paramref name="mapSize"/>.
    /// Also refreshes <see cref="RadarTextureHolder.Texture"/> so the UI
    /// picks up the new instance automatically.
    /// </summary>
    private void ReallocateBuffers(int mapSize)
    {
        if (_texture != null)
            UnityEngine.Object.Destroy(_texture);

        _heatGrid = new float[mapSize * mapSize];
        _pixels   = new Color32[mapSize * mapSize];
        _texture  = new Texture2D(mapSize, mapSize, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point, // no smoothing: scaling must not invent in-between colors
            wrapMode   = TextureWrapMode.Clamp,
        };

        RadarTextureHolder.Texture = _texture;
        _allocatedSize = mapSize;
    }
}
