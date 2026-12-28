using NUnit.Framework;
using THPerfection.GeneratedEvents;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace THPerfection.Coins.Tests
{
    /// <summary>Coin drops, pickup and the timed invincibility, run on the real systems in their own world.</summary>
    public sealed class CoinTests
    {
        World _world;
        EntityManager _em;

        [SetUp]
        public void SetUp()
        {
            _world = new World("CoinTests");
            _em = _world.EntityManager;
            RunWallet.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            _world.Dispose();
            RunWallet.Reset();
        }

        Entity CreateCoinPrefab()
        {
            Entity prefab = _em.CreateEntity(typeof(Coin), typeof(LocalTransform), typeof(Prefab));
            _em.SetComponentData(prefab, new Coin { Value = 1, PickupRadius = 14f });
            return prefab;
        }

        Entity CreateZombie(Entity coinPrefab, float chance, float3 position)
        {
            Entity zombie = _em.CreateEntity(typeof(CoinDrop), typeof(LocalTransform));
            _em.SetComponentData(zombie, new CoinDrop { CoinPrefab = coinPrefab, Chance = chance });
            _em.SetComponentData(zombie, LocalTransform.FromPosition(position));
            return zombie;
        }

        void Kill(Entity victim)
        {
            Entity ev = _em.CreateEntity(typeof(deathEvent));
            _em.SetComponentData(ev, new deathEvent { Sender = victim, Enabled = true });
        }

        int CoinCount()
        {
            using EntityQuery query = _em.CreateEntityQuery(typeof(Coin));
            return query.CalculateEntityCount();
        }

        [Test]
        public void Death_DropsOneCoinWhereItHappened_EvenWithTwoDeathEvents()
        {
            Entity zombie = CreateZombie(CreateCoinPrefab(), 1f, new float3(30f, 0f, -40f));
            Kill(zombie);
            Kill(zombie);

            _world.CreateSystemManaged<CoinDropSystem>().Update();

            using EntityQuery query = _em.CreateEntityQuery(typeof(Coin), typeof(LocalTransform));
            Assert.AreEqual(1, query.CalculateEntityCount());
            Assert.AreEqual(new float3(30f, 0f, -40f), query.GetSingleton<LocalTransform>().Position);
        }

        [Test]
        public void DropChance_IsRolledPerDeath()
        {
            Entity prefab = CreateCoinPrefab();
            for (int i = 0; i < 1000; i++)
                Kill(CreateZombie(prefab, 0.25f, float3.zero));

            _world.CreateSystemManaged<CoinDropSystem>().Update();

            // Seven standard deviations either side of 250.
            Assert.That(CoinCount(), Is.InRange(155, 345));
        }

        [Test]
        public void ZeroChance_NeverDrops()
        {
            Entity prefab = CreateCoinPrefab();
            for (int i = 0; i < 100; i++)
                Kill(CreateZombie(prefab, 0f, float3.zero));

            _world.CreateSystemManaged<CoinDropSystem>().Update();

            Assert.AreEqual(0, CoinCount());
        }

        [Test]
        public void Player_CollectsCoinsInReach_AndLeavesTheRest()
        {
            Entity prefab = CreateCoinPrefab();
            _em.SetComponentData(_em.Instantiate(prefab), LocalTransform.FromPosition(new float3(10f, 0f, 0f)));
            _em.SetComponentData(_em.Instantiate(prefab), LocalTransform.FromPosition(new float3(40f, 0f, 0f)));
            Entity player = _em.CreateEntity(typeof(PlayerMovementData), typeof(LocalTransform));
            // Height does not matter: the game is played on the XZ plane.
            _em.SetComponentData(player, LocalTransform.FromPosition(new float3(0f, 50f, 0f)));

            _world.CreateSystemManaged<CoinPickupSystem>().Update();

            Assert.AreEqual(1, RunWallet.Coins);
            Assert.AreEqual(1, CoinCount());
        }

        [Test]
        public void Wallet_RefusesToOverspend()
        {
            RunWallet.Add(3);
            Assert.IsFalse(RunWallet.TrySpend(4));
            Assert.AreEqual(3, RunWallet.Coins);
            Assert.IsTrue(RunWallet.TrySpend(3));
            Assert.AreEqual(0, RunWallet.Coins);
        }

        [Test]
        public void Invincibility_LastsItsTime_AndSpawnProtectionStaysOneFrame()
        {
            SystemHandle cleanup = _world.CreateSystem<SpawnInvulnerabilityCleanupSystem>();
            Entity player = _em.CreateEntity();
            _em.AddComponentData(player, new SpawnInvulnerabilityTag { SecondsRemaining = 3f });
            Entity spawned = _em.CreateEntity(typeof(SpawnInvulnerabilityTag));

            Tick(cleanup, 0.5f);
            Assert.IsFalse(_em.HasComponent<SpawnInvulnerabilityTag>(spawned));

            for (int i = 0; i < 4; i++)
                Tick(cleanup, 0.5f);
            Assert.IsTrue(_em.HasComponent<SpawnInvulnerabilityTag>(player), "2.5 seconds in.");

            // Paused: no game time passes.
            for (int i = 0; i < 100; i++)
                Tick(cleanup, 0f);
            Assert.IsTrue(_em.HasComponent<SpawnInvulnerabilityTag>(player), "Paused.");

            Tick(cleanup, 0.5f);
            Assert.IsFalse(_em.HasComponent<SpawnInvulnerabilityTag>(player), "3 seconds in.");
        }

        void Tick(SystemHandle system, float deltaTime)
        {
            _world.SetTime(new TimeData(_world.Time.ElapsedTime + deltaTime, deltaTime));
            system.Update(_world.Unmanaged);
        }
    }
}
