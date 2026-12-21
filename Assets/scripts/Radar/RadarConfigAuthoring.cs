using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

/// <summary>
/// Singleton ECS component that configures the radar renderer at runtime.
/// Baked by <see cref="RadarConfigAuthoring"/>.
/// </summary>
public struct RadarRendererConfig : IComponentData
{
    /// <summary>Bitmask of <see cref="HeatSignatureType"/> values to include in the heatmap.</summary>
    public HeatSignatureType FilterFlags;

    /// <summary>Width and height of the radar texture in pixels.</summary>
    public int MapSizePixels;

    /// <summary>Blip core color (the hottest pixels).</summary>
    public Color32 TargetColor;

    /// <summary>Blip middle ring color.</summary>
    public Color32 BlipMidColor;

    /// <summary>Blip outer ring color.</summary>
    public Color32 BlipRimColor;

    public Color32 BackgroundColor;
    public Color32 GridColor;
    public Color32 PlayerColor;

    /// <summary>Texture pixels between grid lines. 0 draws only the center cross.</summary>
    public int GridSpacingPixels;

    /// <summary>Base blip radius in texture pixels; a signature's <c>Spread</c> is added to it.</summary>
    public int BlipRadiusPixels;

    /// <summary>Brightness floor (0-1) for any heated pixel, so a crowd cannot hide a lone blip.</summary>
    public float MinBlipBrightness;

    /// <summary>Keep the player at the middle of the radar instead of <see cref="WorldCenterXZ"/>.</summary>
    public bool FollowPlayer;

    /// <summary>World XZ center of the radar when <see cref="FollowPlayer"/> is off or there is no player.</summary>
    public float2 WorldCenterXZ;

    /// <summary>
    /// Half-size of the square world region shown on radar.
    /// Positions in [center - extent, center + extent] on X and Z fill the texture.
    /// </summary>
    public float WorldHalfExtent;
}

/// <summary>
/// Static bridge that lets the managed <see cref="RadarRendererSystem"/> hand off its
/// <see cref="Texture2D"/> to MonoBehaviour-land without coupling the two directly.
/// </summary>
public static class RadarTextureHolder
{
    /// <summary>
    /// Written by <see cref="RadarRendererSystem"/> when it allocates its texture;
    /// read each frame by the HUD and <see cref="RadarUIBridge"/>.
    /// </summary>
    public static Texture2D Texture;
}

/// <summary>
/// Authoring component that bakes a singleton <see cref="RadarRendererConfig"/> entity.
/// Add this to one GameObject inside a sub-scene (e.g. the config entity in sampleSub).
/// </summary>
public class RadarConfigAuthoring : MonoBehaviour
{
    [Tooltip("Width and height of the radar texture in pixels.")]
    public int MapSizePixels = 512;

    [Header("Colors (see DesignDock/FactionPaletteRules.md)")]
    [Tooltip("Blip core, the hottest pixels. Default: Lu FG 2 gold.")]
    public Color TargetColor = new Color32(0xF0, 0xC0, 0x6A, 0xFF);

    [Tooltip("Blip middle ring. Default: Lu FG 1 orange.")]
    public Color BlipMidColor = new Color32(0xD4, 0x6A, 0x3A, 0xFF);

    [Tooltip("Blip outer ring. Default: Lu BG 3.")]
    public Color BlipRimColor = new Color32(0x5A, 0x34, 0x30, 0xFF);

    [Tooltip("Default: Neutral BG 1.")]
    public Color BackgroundColor = new Color32(0x1E, 0x1F, 0x1B, 0xFF);

    [Tooltip("Default: Neutral BG 2.")]
    public Color GridColor = new Color32(0x35, 0x37, 0x2F, 0xFF);

    [Tooltip("Player dot. Default: Lu cream.")]
    public Color PlayerColor = new Color32(0xF4, 0xE3, 0xB2, 0xFF);

    [Header("Drawing")]
    [Min(0)]
    [Tooltip("Texture pixels between grid lines. 0 draws only the center cross.")]
    public int GridSpacingPixels = 32;

    [Min(1)]
    [Tooltip("Base blip radius in texture pixels. Each signature's Spread is added to it.")]
    public int BlipRadiusPixels = 6;

    [Range(0f, 1f)]
    [Tooltip("Brightness floor for any heated pixel, so a crowd cannot hide a lone blip. Brightness picks the rim, mid or core color.")]
    public float MinBlipBrightness = 0.5f;

    [Header("World mapping")]
    [Tooltip("Which heat-signature types are rendered. Default: everything.")]
    public HeatSignatureType FilterFlags = HeatSignatureType.Monster | HeatSignatureType.Treasure;

    [Tooltip("Keep the player at the middle of the radar.")]
    public bool FollowPlayer = true;

    [Tooltip("World XZ center of the radar when Follow Player is off.")]
    public Vector2 WorldCenterXZ = Vector2.zero;

    [Tooltip("Half-size of the square region mapped to the radar (world units on X and Z).")]
    public float WorldHalfExtent = 60f;

    public class Baker : Baker<RadarConfigAuthoring>
    {
        public override void Bake(RadarConfigAuthoring authoring)
        {
            Entity entity = GetEntity(TransformUsageFlags.None);
            AddComponent(entity, new RadarRendererConfig
            {
                FilterFlags       = authoring.FilterFlags,
                MapSizePixels     = math.max(1, authoring.MapSizePixels),
                TargetColor       = authoring.TargetColor,
                BlipMidColor      = authoring.BlipMidColor,
                BlipRimColor      = authoring.BlipRimColor,
                BackgroundColor   = authoring.BackgroundColor,
                GridColor         = authoring.GridColor,
                PlayerColor       = authoring.PlayerColor,
                GridSpacingPixels = math.max(0, authoring.GridSpacingPixels),
                BlipRadiusPixels  = math.max(1, authoring.BlipRadiusPixels),
                MinBlipBrightness = math.saturate(authoring.MinBlipBrightness),
                FollowPlayer      = authoring.FollowPlayer,
                WorldCenterXZ     = authoring.WorldCenterXZ,
                WorldHalfExtent   = math.max(1f, authoring.WorldHalfExtent),
            });
        }
    }
}
