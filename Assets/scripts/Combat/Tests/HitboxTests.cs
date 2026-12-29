using System;
using System.Collections.Generic;
using NUnit.Framework;
using THPerfection.GeneratedEvents;
using Unity.Collections;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Transforms;

namespace THPerfection.Combat.Tests
{
    /// <summary>Hitboxes and hurtboxes run through real physics steps in their own world.</summary>
    public sealed class HitboxTests
    {
        const uint HitLayer = 1u;
        const uint HurtLayer = 2u;

        World _world;
        EntityManager _em;
        PhysicsSystemGroup _physics;
        EndSimulationEntityCommandBufferSystem _endOfFrame;
        readonly List<BlobAssetReference<Collider>> _colliders = new();

        [SetUp]
        public void SetUp()
        {
            _world = new World("HitboxTests");
            _em = _world.EntityManager;

            var systems = new List<Type>
            {
                typeof(HitboxTriggerSystem),
                typeof(EndSimulationEntityCommandBufferSystem),
                typeof(FixedStepSimulationSystemGroup),
                typeof(TransformSystemGroup),
            };
            foreach (Type type in DefaultWorldInitialization.GetAllSystems(WorldSystemFilterFlags.Default))
            {
                if (type.Assembly == typeof(PhysicsSystemGroup).Assembly)
                    systems.Add(type);
            }

            DefaultWorldInitialization.AddSystemsToRootLevelSystemGroups(_world, systems);
            _physics = _world.GetExistingSystemManaged<PhysicsSystemGroup>();
            _endOfFrame = _world.GetExistingSystemManaged<EndSimulationEntityCommandBufferSystem>();
        }

        [TearDown]
        public void TearDown()
        {
            _em.CompleteAllTrackedJobs();
            _world.Dispose();
            foreach (BlobAssetReference<Collider> collider in _colliders)
                collider.Dispose();
            _colliders.Clear();
        }

        Entity CreateBody(float3 position, float3 size, uint belongsTo, uint collidesWith)
        {
            Material material = Material.Default;
            material.CollisionResponse = CollisionResponsePolicy.RaiseTriggerEvents;
            BlobAssetReference<Collider> collider = BoxCollider.Create(
                new BoxGeometry { Size = size, Orientation = quaternion.identity },
                new CollisionFilter { BelongsTo = belongsTo, CollidesWith = collidesWith },
                material);
            _colliders.Add(collider);

            Entity e = _em.CreateEntity(typeof(LocalTransform), typeof(LocalToWorld), typeof(PhysicsVelocity));
            _em.SetComponentData(e, LocalTransform.FromPosition(position));
            _em.SetComponentData(e, new LocalToWorld { Value = float4x4.Translate(position) });
            _em.AddComponentData(e, new PhysicsCollider { Value = collider });
            _em.AddComponentData(e, PhysicsMass.CreateKinematic(collider.Value.MassProperties));
            _em.AddSharedComponent(e, new PhysicsWorldIndex());
            return e;
        }

        Entity CreateHitbox(float3 position, float3 size, float damage, out Entity owner)
        {
            owner = _em.CreateEntity();
            Entity e = CreateBody(position, size, HitLayer, HurtLayer);
            _em.AddComponentData(e, new HitboxData { Damage = damage });
            _em.AddComponentData(e, new HitboxOwner { Value = owner });
            return e;
        }

        Entity CreateHurtbox(float3 position)
        {
            Entity owner = _em.CreateEntity();
            Entity e = CreateBody(position, new float3(5f), HurtLayer, HitLayer);
            _em.AddComponentData(e, new HurtboxData { InvulnerabilitySeconds = 0.5f });
            _em.AddComponentData(e, new HurtboxOwner { Value = owner });
            _em.AddBuffer<HurtboxInvulnerabilityLink>(e);
            return owner;
        }

        /// <summary>One frame that runs several physics steps, as a slow frame does.</summary>
        void Frame(int physicsSteps)
        {
            for (int i = 0; i < physicsSteps; i++)
            {
                _world.SetTime(new TimeData(_world.Time.ElapsedTime + 1.0 / 60.0, 1f / 60f));
                _physics.Update();
            }

            _em.CompleteAllTrackedJobs();
            _endOfFrame.Update();
        }

        List<damageEvent> Damage()
        {
            using EntityQuery query = _em.CreateEntityQuery(typeof(damageEvent));
            using NativeArray<damageEvent> events = query.ToComponentDataArray<damageEvent>(Allocator.Temp);
            return new List<damageEvent>(events);
        }

        List<deathEvent> Deaths()
        {
            using EntityQuery query = _em.CreateEntityQuery(typeof(deathEvent));
            using NativeArray<deathEvent> events = query.ToComponentDataArray<deathEvent>(Allocator.Temp);
            return new List<deathEvent>(events);
        }

        [Test]
        public void DieOnHit_DealsDamageOnce_AndKillsItsOwner_EvenOnASlowFrame()
        {
            Entity player = CreateHurtbox(float3.zero);
            Entity bite = CreateHitbox(new float3(2f, 0f, 0f), new float3(5f), 1f, out Entity rat);
            _em.AddComponent<DieOnHit>(bite);

            Frame(physicsSteps: 4);
            Frame(physicsSteps: 1);

            List<damageEvent> damage = Damage();
            Assert.AreEqual(1, damage.Count);
            Assert.AreEqual(player, damage[0].Sender);
            Assert.AreEqual(1f, damage[0].amount);

            List<deathEvent> deaths = Deaths();
            Assert.AreEqual(1, deaths.Count);
            Assert.AreEqual(rat, deaths[0].Sender);
        }

        [Test]
        public void DieOnHit_WaitsWhileTheTargetIsInvincible()
        {
            Entity player = CreateHurtbox(float3.zero);
            _em.AddComponentData(player, new SpawnInvulnerabilityTag { SecondsRemaining = 3f });
            Entity bite = CreateHitbox(float3.zero, new float3(5f), 1f, out _);
            _em.AddComponent<DieOnHit>(bite);

            Frame(physicsSteps: 2);
            Assert.AreEqual(0, Damage().Count);
            Assert.AreEqual(0, Deaths().Count);

            _em.RemoveComponent<SpawnInvulnerabilityTag>(player);
            Frame(physicsSteps: 1);
            Assert.AreEqual(1, Damage().Count);
            Assert.AreEqual(1, Deaths().Count);
        }

        [Test]
        public void OneSwing_HitsEveryEnemyInside_AndLeavesTheAttackerAlive()
        {
            var victims = new HashSet<Entity>();
            for (int i = 0; i < 12; i++)
                victims.Add(CreateHurtbox(new float3(-22f + i % 4 * 14f, 0f, -14f + i / 4 * 14f)));
            CreateHitbox(float3.zero, new float3(56f, 12f, 40f), 10f, out _);

            // A new physics world reports its first overlaps on the second step.
            Frame(physicsSteps: 2);

            var hit = new HashSet<Entity>();
            foreach (damageEvent ev in Damage())
                hit.Add(ev.Sender);
            Assert.IsTrue(hit.SetEquals(victims), $"Hit {hit.Count} of {victims.Count}.");
            Assert.AreEqual(0, Deaths().Count);
        }
    }
}