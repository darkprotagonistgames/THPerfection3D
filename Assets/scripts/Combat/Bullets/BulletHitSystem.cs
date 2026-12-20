using Unity.Burst;
using Unity.Entities;
using Unity.Physics;
using Unity.Physics.Systems;

/// <summary>
/// Consumes <see cref="BulletData.DestroyOnHit"/> bullets that overlap a valid hurtbox. Damage is
/// dealt by <see cref="HitboxTriggerSystem"/>; this system only zeroes the bullet's
/// <see cref="TtlData"/> (so <see cref="TtlSystem"/> is the single destroy path) and strips its
/// <see cref="HitboxData"/> so it cannot hit again before it is gone.
/// </summary>
[BurstCompile]
[UpdateInGroup(typeof(PhysicsSimulationGroup))]
[UpdateAfter(typeof(HitboxTriggerSystem))]
public partial struct BulletHitSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<SimulationSingleton>();
        state.RequireForUpdate<BulletData>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var ecb = SystemAPI
            .GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>()
            .CreateCommandBuffer(state.WorldUnmanaged);

        state.Dependency = new BulletHitJob
        {
            BulletLookup = SystemAPI.GetComponentLookup<BulletData>(true),
            HitboxDataLookup = SystemAPI.GetComponentLookup<HitboxData>(true),
            HitboxOwnerLookup = SystemAPI.GetComponentLookup<HitboxOwner>(true),
            HurtboxOwnerLookup = SystemAPI.GetComponentLookup<HurtboxOwner>(true),
            InvulnerableLookup = SystemAPI.GetComponentLookup<SpawnInvulnerabilityTag>(true),
            Ecb = ecb,
        }.Schedule(SystemAPI.GetSingleton<SimulationSingleton>(), state.Dependency);
    }

    [BurstCompile]
    struct BulletHitJob : ITriggerEventsJob
    {
        [Unity.Collections.ReadOnly] public ComponentLookup<BulletData> BulletLookup;
        [Unity.Collections.ReadOnly] public ComponentLookup<HitboxData> HitboxDataLookup;
        [Unity.Collections.ReadOnly] public ComponentLookup<HitboxOwner> HitboxOwnerLookup;
        [Unity.Collections.ReadOnly] public ComponentLookup<HurtboxOwner> HurtboxOwnerLookup;
        [Unity.Collections.ReadOnly] public ComponentLookup<SpawnInvulnerabilityTag> InvulnerableLookup;
        public EntityCommandBuffer Ecb;

        public void Execute(TriggerEvent triggerEvent)
        {
            Entity a = triggerEvent.EntityA;
            Entity b = triggerEvent.EntityB;

            Entity bullet, hurtbox;
            if (BulletLookup.HasComponent(a) && HurtboxOwnerLookup.HasComponent(b))
            {
                bullet = a;
                hurtbox = b;
            }
            else if (BulletLookup.HasComponent(b) && HurtboxOwnerLookup.HasComponent(a))
            {
                bullet = b;
                hurtbox = a;
            }
            else
            {
                return;
            }

            if (!BulletLookup[bullet].DestroyOnHit || !HitboxDataLookup.HasComponent(bullet))
                return;

            Entity victim = HurtboxOwnerLookup[hurtbox].Value;
            if (HitboxOwnerLookup.HasComponent(bullet) && HitboxOwnerLookup[bullet].Value == victim)
                return;

            if (InvulnerableLookup.HasComponent(victim))
                return;

            Ecb.SetComponent(bullet, new TtlData { SecondsRemaining = 0f });
            Ecb.RemoveComponent<HitboxData>(bullet);
        }
    }
}
