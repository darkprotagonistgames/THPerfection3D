using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

/// <summary>
/// Runtime bullet-pattern config and state baked from <see cref="BulletPatternAuthoring"/>.
/// One component covers aimed shots, fans, rings and spirals.
/// </summary>
public struct BulletPatternData : IComponentData
{
    public Entity BulletPrefab;

    // Shape of one volley
    public int BulletsPerVolley;
    /// <summary>Total arc in radians. ≥ 2π fires an evenly spaced ring.</summary>
    public float SpreadRadians;
    public float BulletSpeed;
    /// <summary>Added to the volley angle after every volley (spirals).</summary>
    public float SpinPerVolleyRadians;

    // Timing
    public int VolleysPerBurst;
    public float VolleyInterval;
    public float BurstCooldown;

    // Targeting
    public float Range;
    /// <summary>Bit mask of physics layers (1 &lt;&lt; layer index) for valid hurtbox targets.</summary>
    public uint TargetLayerMask;
    /// <summary>Aim the volley center at the target; otherwise use the shooter's facing (-Z model forward).</summary>
    public bool AimAtTarget;

    // Spawn placement
    public float SpawnDistance;
    public float SpawnHeight;

    // Runtime state
    public float TimerRemaining;
    public int VolleysLeftInBurst;
    public float SpinAngle;
}

/// <summary>
/// Put on an enemy root (next to <see cref="CharacterSettings"/>). When a hurtbox on
/// <see cref="TargetLayers"/> is within <see cref="Range"/>, fires bursts of volleys of
/// <see cref="BulletPrefab"/> (a prefab with <see cref="BulletAuthoring"/>).
/// </summary>
[DisallowMultipleComponent]
public class BulletPatternAuthoring : MonoBehaviour
{
    [Tooltip("Prefab with BulletAuthoring on its root.")]
    public GameObject BulletPrefab;

    [Header("Volley shape")]
    [Min(1)]
    public int BulletsPerVolley = 5;

    [Range(0f, 360f)]
    [Tooltip("Total arc in degrees. 360 = full ring.")]
    public float SpreadDegrees = 60f;

    [Min(0f)]
    [Tooltip("Bullet speed in units/s.")]
    public float BulletSpeed = 6f;

    [Tooltip("Degrees added to the pattern after each volley. Non-zero turns a ring into a spiral.")]
    public float SpinPerVolleyDegrees = 0f;

    [Header("Timing")]
    [Min(1)]
    public int VolleysPerBurst = 3;

    [Min(0f)]
    [Tooltip("Seconds between volleys inside one burst.")]
    public float VolleyInterval = 0.15f;

    [Min(0f)]
    [Tooltip("Seconds of rest after a burst before the next one can start.")]
    public float BurstCooldown = 2f;

    [Min(0f)]
    [Tooltip("Delay before the first burst after spawn.")]
    public float InitialDelay = 1f;

    [Header("Targeting")]
    [Min(0f)]
    [Tooltip("Only fires while a target hurtbox is this close (XZ plane).")]
    public float Range = 12f;

    [Tooltip("Physics layers for hurtbox colliders that count as targets.")]
    public LayerMask TargetLayers = CombatLayers.PlayerHurtboxLayers;

    [Tooltip("Aim at the closest target. Off = shoot along the enemy's facing.")]
    public bool AimAtTarget = true;

    [Header("Spawn placement")]
    [Min(0f)]
    [Tooltip("How far from the enemy's center bullets appear.")]
    public float SpawnDistance = 0.6f;

    [Tooltip("Y offset from the enemy root. Bullets must overlap the target hurtbox height.")]
    public float SpawnHeight = 0f;

    void OnValidate()
    {
        if (TargetLayers.value == 0)
            TargetLayers = CombatLayers.PlayerHurtboxLayers;
    }

    [ContextMenu("Preset: Aimed fan")]
    void PresetAimedFan()
    {
        BulletsPerVolley = 5;
        SpreadDegrees = 60f;
        BulletSpeed = 6f;
        SpinPerVolleyDegrees = 0f;
        VolleysPerBurst = 3;
        VolleyInterval = 0.15f;
        BurstCooldown = 2f;
        AimAtTarget = true;
    }

    [ContextMenu("Preset: Spiral ring")]
    void PresetSpiralRing()
    {
        BulletsPerVolley = 12;
        SpreadDegrees = 360f;
        BulletSpeed = 4f;
        SpinPerVolleyDegrees = 12f;
        VolleysPerBurst = 8;
        VolleyInterval = 0.12f;
        BurstCooldown = 3f;
        AimAtTarget = false;
    }

    public class Baker : Baker<BulletPatternAuthoring>
    {
        public override void Bake(BulletPatternAuthoring authoring)
        {
            DependsOn(authoring.BulletPrefab);

            uint layerMask = (uint)authoring.TargetLayers.value;
            if (layerMask == 0)
                layerMask = (uint)CombatLayers.PlayerHurtboxLayers.value;

            Entity entity = GetEntity(TransformUsageFlags.Dynamic);
            AddComponent(entity, new BulletPatternData
            {
                BulletPrefab = authoring.BulletPrefab != null
                    ? GetEntity(authoring.BulletPrefab, TransformUsageFlags.Dynamic)
                    : Entity.Null,
                BulletsPerVolley = math.max(1, authoring.BulletsPerVolley),
                SpreadRadians = math.radians(math.clamp(authoring.SpreadDegrees, 0f, 360f)),
                BulletSpeed = math.max(0f, authoring.BulletSpeed),
                SpinPerVolleyRadians = math.radians(authoring.SpinPerVolleyDegrees),
                VolleysPerBurst = math.max(1, authoring.VolleysPerBurst),
                VolleyInterval = math.max(0f, authoring.VolleyInterval),
                BurstCooldown = math.max(0f, authoring.BurstCooldown),
                Range = math.max(0f, authoring.Range),
                TargetLayerMask = layerMask,
                AimAtTarget = authoring.AimAtTarget,
                SpawnDistance = math.max(0f, authoring.SpawnDistance),
                SpawnHeight = authoring.SpawnHeight,
                TimerRemaining = math.max(0f, authoring.InitialDelay),
                VolleysLeftInBurst = 0,
                SpinAngle = 0f,
            });
        }
    }
}
