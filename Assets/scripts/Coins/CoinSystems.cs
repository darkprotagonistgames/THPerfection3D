using THPerfection.GeneratedEvents;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

/// <summary>Rolls <see cref="CoinDrop"/> for everything that died this frame and leaves a coin on the spot.</summary>
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(EnableAllEcsEventsSystem))]
[UpdateBefore(typeof(DeathSystem))]
[UpdateBefore(typeof(CleanupAllEcsEventsSystem))]
public partial class CoinDropSystem : SystemBase
{
    Random _random;

    protected override void OnCreate()
    {
        _random = Random.CreateFromIndex((uint)System.Environment.TickCount);
        RequireForUpdate<deathEvent>();
    }

    protected override void OnUpdate()
    {
        var ecb = new EntityCommandBuffer(Allocator.Temp);
        var handled = new NativeHashSet<Entity>(16, Allocator.Temp);

        foreach (var ev in SystemAPI.Query<RefRO<deathEvent>>())
        {
            // Several death events can name the same entity.
            Entity dead = ev.ValueRO.Sender;
            if (!ev.ValueRO.Enabled || !SystemAPI.HasComponent<CoinDrop>(dead) || !handled.Add(dead))
                continue;

            CoinDrop drop = SystemAPI.GetComponent<CoinDrop>(dead);
            if (drop.CoinPrefab == Entity.Null || _random.NextFloat() >= drop.Chance)
                continue;

            Entity coin = ecb.Instantiate(drop.CoinPrefab);
            ecb.SetComponent(coin, LocalTransform.FromPosition(SystemAPI.GetComponent<LocalTransform>(dead).Position));
        }

        ecb.Playback(EntityManager);
        ecb.Dispose();
        handled.Dispose();
    }
}

/// <summary>Collects every <see cref="Coin"/> the player is standing on into <see cref="RunWallet"/>.</summary>
[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateAfter(typeof(TransformSystemGroup))]
public partial class CoinPickupSystem : SystemBase
{
    protected override void OnCreate()
    {
        RequireForUpdate<Coin>();
        RequireForUpdate<PlayerMovementData>();
    }

    protected override void OnUpdate()
    {
        Entity player = SystemAPI.GetSingletonEntity<PlayerMovementData>();
        float2 playerPosition = TopDownPlane.FromPosition(SystemAPI.GetComponent<LocalTransform>(player).Position);
        var ecb = new EntityCommandBuffer(Allocator.Temp);

        foreach (var (coin, transform, entity) in SystemAPI
                     .Query<RefRO<Coin>, RefRO<LocalTransform>>()
                     .WithEntityAccess())
        {
            float radius = coin.ValueRO.PickupRadius;
            float2 position = TopDownPlane.FromPosition(transform.ValueRO.Position);
            if (math.distancesq(position, playerPosition) > radius * radius)
                continue;

            RunWallet.Add(coin.ValueRO.Value);
            ecb.DestroyEntity(entity);
        }

        ecb.Playback(EntityManager);
        ecb.Dispose();
    }
}
