using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

/// <summary>
/// Runs <see cref="BulletPatternData"/> bursts: while a matching hurtbox is in range, fires volleys
/// of bullets in a fan / ring / spiral. Bullets are spawned unparented in world space (they outlive
/// the shooter) with <see cref="HitboxOwner"/> set to the shooter and <see cref="BulletData"/>
/// direction and speed filled in.
/// </summary>
[BurstCompile]
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(TransformSystemGroup))]
public partial struct BulletPatternSystem : ISystem
{
    const float FullCircle = 2f * math.PI;

    EntityQuery _hurtboxTargetQuery;

    [BurstCompile]
    public void OnCreate(ref SystemState state)
    {
        _hurtboxTargetQuery = CombatAttackTargeting.CreateHurtboxTargetQuery(ref state);
        state.RequireForUpdate<BulletPatternData>();
        state.RequireForUpdate<EndSimulationEntityCommandBufferSystem.Singleton>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        // A ready volley would still fire once at timeScale 0; hold it while paused.
        if (SystemAPI.HasSingleton<GamePausedTag>())
            return;

        var targets = new NativeList<CombatAttackTargetCandidate>(Allocator.Temp);
        CombatAttackTargeting.CollectHurtboxTargets(_hurtboxTargetQuery, targets);

        var ecb = SystemAPI.GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>()
            .CreateCommandBuffer(state.WorldUnmanaged);

        var bulletLookup = SystemAPI.GetComponentLookup<BulletData>(true);
        var transformLookup = SystemAPI.GetComponentLookup<LocalTransform>(true);

        float deltaTime = SystemAPI.Time.DeltaTime;

        foreach (var (patternRef, transform, entity) in SystemAPI
                     .Query<RefRW<BulletPatternData>, RefRO<LocalTransform>>()
                     .WithEntityAccess())
        {
            ref BulletPatternData pattern = ref patternRef.ValueRW;

            if (pattern.TimerRemaining > 0f)
            {
                pattern.TimerRemaining = math.max(0f, pattern.TimerRemaining - deltaTime);
                continue;
            }

            if (pattern.BulletPrefab == Entity.Null || !bulletLookup.HasComponent(pattern.BulletPrefab))
                continue;

            float2 origin = TopDownPlane.FromPosition(transform.ValueRO.Position);

            if (!TryFindClosestTargetPosition(origin, entity, targets, pattern.TargetLayerMask, pattern.Range,
                    out float2 targetPos))
            {
                // Lost the target: drop the rest of the burst, wait for a new one.
                pattern.VolleysLeftInBurst = 0;
                continue;
            }

            if (pattern.VolleysLeftInBurst <= 0)
                pattern.VolleysLeftInBurst = pattern.VolleysPerBurst;

            float2 baseDir = pattern.AimAtTarget
                ? SafeNormalize(targetPos - origin, TopDownPlane.ForwardFromRotation(transform.ValueRO.Rotation))
                : TopDownPlane.ForwardFromRotation(transform.ValueRO.Rotation);

            BulletData prefabBullet = bulletLookup[pattern.BulletPrefab];
            float prefabScale = transformLookup.HasComponent(pattern.BulletPrefab)
                ? transformLookup[pattern.BulletPrefab].Scale
                : 1f;

            FireVolley(ref ecb, in pattern, entity, transform.ValueRO.Position, baseDir, prefabBullet, prefabScale);

            pattern.SpinAngle = math.fmod(pattern.SpinAngle + pattern.SpinPerVolleyRadians, FullCircle);
            pattern.VolleysLeftInBurst--;
            pattern.TimerRemaining = pattern.VolleysLeftInBurst > 0 ? pattern.VolleyInterval : pattern.BurstCooldown;
        }

        targets.Dispose();
    }

    static void FireVolley(
        ref EntityCommandBuffer ecb,
        in BulletPatternData pattern,
        Entity shooter,
        float3 shooterPosition,
        float2 baseDir,
        BulletData prefabBullet,
        float prefabScale)
    {
        int count = math.max(1, pattern.BulletsPerVolley);
        bool ring = pattern.SpreadRadians >= FullCircle - 1e-4f;

        for (int i = 0; i < count; i++)
        {
            float angle;
            if (ring)
                angle = i * (FullCircle / count);
            else if (count == 1)
                angle = 0f;
            else
                angle = -0.5f * pattern.SpreadRadians + i * (pattern.SpreadRadians / (count - 1));

            angle += pattern.SpinAngle;

            float2 dir = Rotate(baseDir, angle);
            float3 position = shooterPosition
                              + new float3(dir.x, 0f, dir.y) * pattern.SpawnDistance
                              + new float3(0f, pattern.SpawnHeight, 0f);

            BulletData bullet = prefabBullet;
            bullet.Direction = dir;
            bullet.Speed = pattern.BulletSpeed;

            Entity instance = ecb.Instantiate(pattern.BulletPrefab);
            ecb.SetComponent(instance, LocalTransform.FromPositionRotationScale(
                position, FacingRotation(dir), prefabScale));
            ecb.SetComponent(instance, bullet);
            ecb.SetComponent(instance, new HitboxOwner { Value = shooter });
        }
    }

    static bool TryFindClosestTargetPosition(
        float2 origin,
        Entity shooter,
        in NativeList<CombatAttackTargetCandidate> targets,
        uint targetLayerMask,
        float range,
        out float2 targetPosition)
    {
        targetPosition = default;
        if (targetLayerMask == 0 || range <= 0f)
            return false;

        float bestDistSq = range * range;
        bool found = false;

        for (int i = 0; i < targets.Length; i++)
        {
            CombatAttackTargetCandidate candidate = targets[i];
            if (!CombatAttackTargeting.IsValidCandidate(in candidate, shooter, targetLayerMask))
                continue;

            float distSq = math.lengthsq(candidate.PositionXZ - origin);
            if (distSq > bestDistSq)
                continue;

            bestDistSq = distSq;
            targetPosition = candidate.PositionXZ;
            found = true;
        }

        return found;
    }

    static float2 Rotate(float2 v, float radians)
    {
        math.sincos(radians, out float s, out float c);
        return new float2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    static float2 SafeNormalize(float2 v, float2 fallback)
    {
        float lenSq = math.lengthsq(v);
        return lenSq > 1e-8f ? v * math.rsqrt(lenSq) : fallback;
    }

    /// <summary>Yaw that points model forward (-Z) along <paramref name="dirXZ"/>.</summary>
    public static quaternion FacingRotation(float2 dirXZ) =>
        quaternion.LookRotationSafe(new float3(-dirXZ.x, 0f, -dirXZ.y), math.up());
}
