using THPerfection.GeneratedEvents;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

/// <summary>
/// Moving projectile state. <see cref="BulletPatternSystem"/> writes <see cref="Direction"/> and
/// <see cref="Speed"/> at spawn; <see cref="BulletMoveSystem"/> integrates it on the XZ plane.
/// </summary>
public struct BulletData : IComponentData
{
    /// <summary>Normalized XZ travel direction.</summary>
    public float2 Direction;

    /// <summary>Current speed (units/s).</summary>
    public float Speed;

    /// <summary>Speed change per second (negative slows the bullet down).</summary>
    public float Acceleration;

    /// <summary>Speed cap; 0 means no cap. Speed never drops below 0.</summary>
    public float MaxSpeed;

    /// <summary>Signed turn rate in radians per second (curving bullets).</summary>
    public float TurnRateRadians;

    /// <summary>When true, <see cref="BulletHitSystem"/> consumes the bullet on its first hurtbox overlap.</summary>
    public bool DestroyOnHit;
}

/// <summary>
/// Bullet prefab root. Bakes <see cref="BulletData"/>, a runtime-owned <see cref="HitboxData"/> /
/// <see cref="HitboxOwner"/> pair (owner is set by the spawner, so this prefab needs no
/// <see cref="CharacterSettings"/> parent), and <see cref="TtlData"/> for its lifetime.
/// Damage itself goes through the existing <see cref="HitboxTriggerSystem"/>.
/// Do not also add <see cref="HitboxAuthoring"/> or <see cref="TtlAuthoring"/> to the same GameObject.
/// </summary>
[RequireComponent(typeof(Collider))]
[DisallowMultipleComponent]
public class BulletAuthoring : MonoBehaviour
{
    [Header("Damage")]
    [Tooltip("Damage dealt when this bullet overlaps a hurtbox.")]
    public float Damage = 1f;

    [Tooltip("Weapon type stored on damageEvent.sourceType.")]
    public wepon WeaponType = wepon.gun;

    [Tooltip("Consume the bullet on its first hit. Off = piercing.")]
    public bool DestroyOnHit = true;

    [Header("Motion")]
    [Tooltip("Speed used if the spawner does not set one (BulletPatternAuthoring always sets it).")]
    [Min(0f)]
    public float DefaultSpeed = 6f;

    [Tooltip("Speed change per second. Negative values slow the bullet down to a stop.")]
    public float Acceleration = 0f;

    [Tooltip("Speed cap in units/s. 0 = no cap.")]
    [Min(0f)]
    public float MaxSpeed = 0f;

    [Tooltip("Curve: degrees per second the bullet turns (positive = counter-clockwise seen from above).")]
    public float TurnRateDegrees = 0f;

    [Header("Lifetime")]
    [Min(0.01f)]
    [Tooltip("Seconds before the bullet is destroyed if it hits nothing.")]
    public float Lifetime = 4f;

    void OnValidate()
    {
        CombatColliderBakeUtility.EnsureKinematicRigidbody(gameObject);

        if (gameObject.layer != CombatLayers.HitBoxLayer
            && gameObject.layer != CombatLayers.PlayerHitBoxLayer)
        {
            gameObject.layer = CombatLayers.HitBoxLayer;
        }

        int includeMask = CombatLayers.GetHitBoxIncludeMask(gameObject.layer);

        if (TryGetComponent<SphereCollider>(out var sphere))
        {
            sphere.isTrigger = true;
            sphere.includeLayers = includeMask;
        }
        else if (TryGetComponent<BoxCollider>(out var box))
        {
            box.isTrigger = true;
            box.includeLayers = includeMask;
        }
        else if (TryGetComponent<CapsuleCollider>(out var capsule))
        {
            capsule.isTrigger = true;
            capsule.includeLayers = includeMask;
        }
    }

    public class Baker : Baker<BulletAuthoring>
    {
        public override void Bake(BulletAuthoring authoring)
        {
            Entity entity = GetEntity(TransformUsageFlags.Dynamic);

            AddComponent(entity, new BulletData
            {
                Direction = TopDownPlane.ModelForwardXZ,
                Speed = math.max(0f, authoring.DefaultSpeed),
                Acceleration = authoring.Acceleration,
                MaxSpeed = math.max(0f, authoring.MaxSpeed),
                TurnRateRadians = math.radians(authoring.TurnRateDegrees),
                DestroyOnHit = authoring.DestroyOnHit,
            });

            AddComponent(entity, new HitboxData
            {
                Damage = authoring.Damage,
                WeaponType = authoring.WeaponType,
            });

            // Filled in by the spawner (BulletPatternSystem) so self-hit checks and
            // per-attacker hurtbox invulnerability use the shooter's root.
            AddComponent(entity, new HitboxOwner { Value = Entity.Null });

            AddComponent(entity, new TtlData { SecondsRemaining = authoring.Lifetime });
        }
    }
}
