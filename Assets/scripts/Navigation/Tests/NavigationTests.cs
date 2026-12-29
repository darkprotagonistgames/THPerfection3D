using System.Collections.Generic;
using NUnit.Framework;
using THPerfection.LevelGen;
using Unity.Collections;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace THPerfection.Navigation.Tests
{
    /// <summary>
    /// Runs the real movement systems in their own world on small hand-made layouts.
    /// Positions are integrated here instead of by the physics step.
    /// </summary>
    public sealed class NavigationTests
    {
        const float CellSize = 150f;
        const float Dt = 1f / 60f;
        const float Speed = 50f;
        const float Spacing = 18f;

        World _world;
        SimulationSystemGroup _group;
        EntityManager _em;
        Entity _layout;
        uint _version;
        double _time;

        [SetUp]
        public void SetUp()
        {
            _world = new World("NavigationTests");
            _em = _world.EntityManager;
            _group = _world.CreateSystemManaged<SimulationSystemGroup>();
            _group.AddSystemToUpdateList(_world.CreateSystem<FollowPlayerSystem>());
            _group.AddSystemToUpdateList(_world.CreateSystem<NavSteeringSystem>());
            _group.AddSystemToUpdateList(_world.CreateSystem<MoveToSystem>());
            _group.AddSystemToUpdateList(_world.CreateSystem<NavVelocitySystem>());
            _group.AddSystemToUpdateList(_world.CreateSystem<PlayerMovementSystem>());
            _group.AddSystemToUpdateList(_world.CreateSystem<FaceVelocityRotationSystem>());
            _group.SortSystems();

            _layout = _em.CreateEntity(
                typeof(BuildingLayoutSingletonTag),
                typeof(BuildingSpatialConfig),
                typeof(BuildingLayoutBlobRef),
                typeof(BuildingLayoutChanged));
            _em.SetComponentData(_layout, new BuildingSpatialConfig { CellSize = CellSize });
            _version = 0;
            _time = 0;
        }

        [TearDown]
        public void TearDown()
        {
            _em.CompleteAllTrackedJobs();
            DisposeLayout();
            _world.Dispose();
        }

        static BuildingLayoutCellBlob Cell(int x, int y, int room, DoorMask doors = DoorMask.None) => new()
        {
            Floor = FloorId.Main,
            CellX = x,
            CellY = y,
            RoomInstanceId = room,
            Doors = doors,
        };

        static BlobAssetReference<BuildingLayoutBlob> BuildBlob(params BuildingLayoutCellBlob[] cells)
        {
            var sorted = new List<BuildingLayoutCellBlob>(cells);
            sorted.Sort((a, b) => a.CellX != b.CellX ? a.CellX.CompareTo(b.CellX) : a.CellY.CompareTo(b.CellY));

            using var builder = new BlobBuilder(Allocator.Temp);
            ref BuildingLayoutBlob root = ref builder.ConstructRoot<BuildingLayoutBlob>();
            BlobBuilderArray<BuildingLayoutCellBlob> array = builder.Allocate(ref root.Cells, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
                array[i] = sorted[i];
            builder.Allocate(ref root.Rooms, 0);
            return builder.CreateBlobAssetReference<BuildingLayoutBlob>(Allocator.Persistent);
        }

        void DisposeLayout()
        {
            BuildingLayoutBlobRef old = _em.GetComponentData<BuildingLayoutBlobRef>(_layout);
            if (old.Layout.IsCreated)
                old.Layout.Dispose();
            _em.SetComponentData(_layout, default(BuildingLayoutBlobRef));
        }

        void CommitLayout(params BuildingLayoutCellBlob[] cells)
        {
            DisposeLayout();
            _em.SetComponentData(_layout, new BuildingLayoutBlobRef
            {
                Layout = BuildBlob(cells),
                LayoutVersion = ++_version,
            });
            _em.SetComponentEnabled<BuildingLayoutChanged>(_layout, true);
        }

        Entity CreatePlayer(float2 position)
        {
            Entity e = _em.CreateEntity(typeof(PlayerMovementData), typeof(LocalTransform));
            _em.SetComponentData(e, LocalTransform.FromPosition(TopDownPlane.ToPosition(position, 0f)));
            return e;
        }

        Entity CreateZombie(float2 position, bool followPlayer = true)
        {
            Entity e = _em.CreateEntity(
                typeof(LocalTransform), typeof(PhysicsVelocity), typeof(MoveToTarget),
                typeof(MoveToStatsReference), typeof(NavAgent));
            _em.SetComponentData(e, LocalTransform.FromPosition(TopDownPlane.ToPosition(position, 0f)));
            _em.SetComponentData(e, new NavAgent { TurnRate = math.radians(360f), Spacing = Spacing });
            _em.SetComponentData(e, new MoveToStatsReference { Stats = _stats });
            if (followPlayer)
                _em.AddComponent<FollowPlayerTag>(e);
            return e;
        }

        BlobAssetReference<MoveToStats> _stats;

        [OneTimeSetUp]
        public void CreateStats() => _stats = BlobAssetReference<MoveToStats>.Create(
            new MoveToStats { Acceleration = 2000f, MaxMoveSpeed = Speed });

        [OneTimeTearDown]
        public void DisposeStats() => _stats.Dispose();

        float2 Position(Entity e) => TopDownPlane.FromPosition(_em.GetComponentData<LocalTransform>(e).Position);

        NavGrid Grid
        {
            get
            {
                using EntityQuery query = _em.CreateEntityQuery(ComponentType.ReadOnly<NavMap>());
                return query.GetSingleton<NavMap>().Grid;
            }
        }

        /// <summary>One frame. Fails if any agent's movement crosses a wall.</summary>
        void Step()
        {
            _time += Dt;
            _world.SetTime(new TimeData(_time, Dt));
            _group.Update();
            _em.CompleteAllTrackedJobs();
            _em.SetComponentEnabled<BuildingLayoutChanged>(_layout, false);

            using EntityQuery query = _em.CreateEntityQuery(typeof(NavAgent), typeof(LocalTransform), typeof(PhysicsVelocity));
            using NativeArray<Entity> agents = query.ToEntityArray(Allocator.Temp);
            NavGrid grid = Grid;
            foreach (Entity agent in agents)
            {
                LocalTransform transform = _em.GetComponentData<LocalTransform>(agent);
                float2 from = TopDownPlane.FromPosition(transform.Position);
                float2 to = from + TopDownPlane.FromPosition(_em.GetComponentData<PhysicsVelocity>(agent).Linear) * Dt;
                if (grid.IsWalkable(grid.WorldToTile(from)))
                    Assert.IsTrue(grid.CanWalk(from, to), $"Agent crossed a wall from {from} to {to}");
                transform.Position = TopDownPlane.ToPosition(to, 0f);
                _em.SetComponentData(agent, transform);
            }
        }

        /// <summary>Seconds until the agent is within reach of the point, or -1 when it never gets there.</summary>
        float SecondsToReach(Entity agent, float2 point, float maxSeconds)
        {
            for (float t = 0f; t < maxSeconds; t += Dt)
            {
                if (math.distance(Position(agent), point) < Spacing + 2f)
                    return t;
                Step();
            }

            return -1f;
        }

        /// <summary>
        /// Two rooms side by side with a solid wall between them. The only way across is up, through
        /// a third room on top.
        /// </summary>
        static BuildingLayoutCellBlob[] DetourLayout(bool shortcut) => new[]
        {
            Cell(0, 0, 1, DoorMask.North | (shortcut ? DoorMask.East : DoorMask.None)),
            Cell(1, 0, 2, DoorMask.North | (shortcut ? DoorMask.West : DoorMask.None)),
            Cell(0, 1, 3, DoorMask.South),
            Cell(1, 1, 3, DoorMask.South),
        };

        [Test]
        public void WallBetweenRooms_ZombieGoesAroundThroughDoors()
        {
            CommitLayout(DetourLayout(shortcut: false));
            CreatePlayer(new float2(150f, 0f));
            Entity zombie = CreateZombie(float2.zero);

            float highest = 0f;
            bool arrived = false;
            for (int i = 0; i < 60 * 20 && !arrived; i++)
            {
                Step();
                highest = math.max(highest, Position(zombie).y);
                arrived = math.distance(Position(zombie), new float2(150f, 0f)) < Spacing + 2f;
            }

            Assert.IsTrue(arrived, $"Stuck at {Position(zombie)}");
            Assert.Greater(highest, CellSize * 0.5f, "The route has to pass through the room on top.");
        }

        /// <summary>The values on the rat prefab. A bite lands about this far from the player.</summary>
        [Test]
        public void FastSwarm_PoursThroughDoors_AndEveryMemberReachesThePlayer()
        {
            const float biteReach = 16f;
            CommitLayout(DetourLayout(shortcut: false));
            CreatePlayer(new float2(150f, 0f));

            BlobAssetReference<MoveToStats> stats = BlobAssetReference<MoveToStats>.Create(
                new MoveToStats { Acceleration = 2000f, MaxMoveSpeed = 225f });
            var alive = new List<Entity>();
            for (int i = 0; i < 20; i++)
            {
                Entity rat = CreateZombie(THPerfection.Rounds.SwarmFormation.Offset(i, 20, 10f, 52f));
                _em.SetComponentData(rat, new NavAgent { TurnRate = math.radians(720f), Spacing = 8f });
                _em.SetComponentData(rat, new MoveToStatsReference { Stats = stats });
                alive.Add(rat);
            }

            float first = -1f, last = -1f;
            for (float t = 0f; t < 20f && alive.Count > 0; t += Dt)
            {
                Step();
                for (int i = alive.Count - 1; i >= 0; i--)
                {
                    if (math.distance(Position(alive[i]), new float2(150f, 0f)) > biteReach)
                        continue;
                    _em.DestroyEntity(alive[i]);
                    alive.RemoveAt(i);
                    first = first < 0f ? t : first;
                    last = t;
                }
            }

            int stuck = alive.Count;
            foreach (Entity rat in alive)
                _em.DestroyEntity(rat);
            stats.Dispose();

            TestContext.WriteLine($"First bite at {first:0.00}s, last at {last:0.00}s.");
            Assert.AreEqual(0, stuck, "Rats that never arrived.");
            Assert.Less(last - first, 3f, "The swarm has to arrive together.");
        }

        [Test]
        public void DoorOnOneSideOnly_IsClosed()
        {
            CommitLayout(Cell(0, 0, 1, DoorMask.East), Cell(1, 0, 2));
            CreatePlayer(new float2(150f, 0f));
            Entity zombie = CreateZombie(float2.zero);

            for (int i = 0; i < 300; i++)
                Step();

            Assert.Less(Position(zombie).x, CellSize * 0.5f);
        }

        [Test]
        public void Expansion_OpensShorterRoute()
        {
            CommitLayout(DetourLayout(shortcut: false));
            CreatePlayer(new float2(150f, 0f));
            Entity first = CreateZombie(float2.zero);
            float before = SecondsToReach(first, new float2(150f, 0f), 20f);
            _em.DestroyEntity(first);

            CommitLayout(DetourLayout(shortcut: true));
            Entity second = CreateZombie(float2.zero);
            float after = SecondsToReach(second, new float2(150f, 0f), 20f);

            Assert.Greater(before, 0f);
            Assert.Greater(after, 0f);
            Assert.Less(after, before * 0.6f);
        }

        [Test]
        public void Expansion_MidRoute_ReachesPlayerInNewRoom()
        {
            CommitLayout(Cell(0, 0, 1, DoorMask.East));
            Entity player = CreatePlayer(new float2(-40f, 0f));
            Entity zombie = CreateZombie(new float2(40f, 40f));
            for (int i = 0; i < 30; i++)
                Step();

            CommitLayout(Cell(0, 0, 1, DoorMask.East), Cell(1, 0, 2, DoorMask.West | DoorMask.North), Cell(1, 1, 3, DoorMask.South));
            var goal = new float2(180f, 170f);
            _em.SetComponentData(player, LocalTransform.FromPosition(TopDownPlane.ToPosition(goal, 0f)));

            Assert.Greater(SecondsToReach(zombie, goal, 20f), 0f, $"Stuck at {Position(zombie)}");
        }

        [Test]
        public void TargetCanBeAnyEntity()
        {
            CommitLayout(DetourLayout(shortcut: true));
            CreatePlayer(new float2(0f, 150f));
            Entity other = _em.CreateEntity(typeof(LocalTransform));
            var goal = new float2(150f, -30f);
            _em.SetComponentData(other, LocalTransform.FromPosition(TopDownPlane.ToPosition(goal, 0f)));

            Entity zombie = CreateZombie(float2.zero, followPlayer: false);
            NavAgent agent = _em.GetComponentData<NavAgent>(zombie);
            agent.Target = other;
            _em.SetComponentData(zombie, agent);

            Assert.Greater(SecondsToReach(zombie, goal, 20f), 0f, $"Stuck at {Position(zombie)}");
        }

        [Test]
        public void OpenRoom_RouteIsNearlyStraight()
        {
            var cells = new List<BuildingLayoutCellBlob>();
            for (int x = 0; x < 6; x++)
                for (int y = 0; y < 4; y++)
                    cells.Add(Cell(x, y, 1));
            CommitLayout(cells.ToArray());

            var goal = new float2(730f, 290f);
            CreatePlayer(goal);
            Entity zombie = CreateZombie(float2.zero);

            float seconds = SecondsToReach(zombie, goal, 40f);
            float straight = (math.length(goal) - Spacing) / Speed;
            Assert.Greater(seconds, 0f);
            Assert.Less(seconds, straight * 1.1f);
        }

        [Test]
        public void StackedZombies_MoveApart_AndSurroundThePlayer()
        {
            CommitLayout(Cell(0, 0, 1), Cell(1, 0, 1), Cell(0, 1, 1), Cell(1, 1, 1));
            CreatePlayer(new float2(75f, 75f));
            var zombies = new List<Entity>();
            for (int i = 0; i < 30; i++)
                zombies.Add(CreateZombie(new float2(-20f, -20f)));

            for (int i = 0; i < 60 * 15; i++)
                Step();

            Assert.Greater(ClosestPair(zombies), Spacing * 0.5f);
            foreach (Entity zombie in zombies)
                Assert.Less(math.distance(Position(zombie), new float2(75f, 75f)), 90f);
        }

        [Test]
        public void Horde_SqueezesThroughDoorway_WithoutCrossingWalls()
        {
            CommitLayout(
                Cell(0, 0, 1), Cell(0, 1, 1), Cell(1, 0, 1, DoorMask.East), Cell(1, 1, 1),
                Cell(2, 0, 2, DoorMask.West), Cell(3, 0, 2), Cell(2, 1, 2), Cell(3, 1, 2));
            CreatePlayer(new float2(450f, 75f));

            var rng = new Random(7);
            var zombies = new List<Entity>();
            for (int i = 0; i < 100; i++)
                zombies.Add(CreateZombie(rng.NextFloat2(new float2(-60f, -60f), new float2(200f, 200f))));

            for (int i = 0; i < 60 * 60; i++)
                Step();

            int through = 0;
            foreach (Entity zombie in zombies)
                through += Position(zombie).x > 225f ? 1 : 0;
            TestContext.WriteLine($"{through}/100 through, closest pair {ClosestPair(zombies):F1}");
            Assert.AreEqual(100, through);
            Assert.Greater(ClosestPair(zombies), Spacing * 0.5f);
        }

        [Test]
        public void WaitingCrowd_StandsStill()
        {
            CommitLayout(Cell(0, 0, 1), Cell(1, 0, 1), Cell(0, 1, 1), Cell(1, 1, 1));
            CreatePlayer(new float2(75f, 75f));
            var rng = new Random(3);
            var zombies = new List<Entity>();
            for (int i = 0; i < 40; i++)
                zombies.Add(CreateZombie(rng.NextFloat2(new float2(-60f, -60f), new float2(200f, 200f))));

            for (int i = 0; i < 60 * 15; i++)
                Step();

            float travelled = 0f;
            for (int i = 0; i < 120; i++)
            {
                var before = zombies.ConvertAll(Position);
                Step();
                for (int z = 0; z < zombies.Count; z++)
                    travelled += math.distance(before[z], Position(zombies[z]));
            }

            float averageSpeed = travelled / zombies.Count / 2f;
            TestContext.WriteLine($"Average speed while waiting: {averageSpeed:F2}, closest pair {ClosestPair(zombies):F1}");
            Assert.Less(averageSpeed, Speed * 0.1f);
        }

        float ClosestPair(List<Entity> agents)
        {
            float closest = float.MaxValue;
            for (int a = 0; a < agents.Count; a++)
                for (int b = a + 1; b < agents.Count; b++)
                    closest = math.min(closest, math.distance(Position(agents[a]), Position(agents[b])));
            return closest;
        }

        [Test]
        public void DistanceMap_MatchesHandCount()
        {
            BlobAssetReference<BuildingLayoutBlob> blob = BuildBlob(
                Cell(0, 0, 1, DoorMask.East), Cell(1, 0, 2, DoorMask.West));
            NavGrid grid = NavGrid.Build(ref blob.Value, FloorId.Main, CellSize, 5, 30f, Allocator.Temp);
            var distances = new NativeArray<int>(grid.TileCount, Allocator.Temp);
            grid.ComputeDistances(new int2(5, 2), distances);

            Assert.AreEqual(0, distances[grid.IndexOf(new int2(5, 2))]);
            Assert.AreEqual(10, distances[grid.IndexOf(new int2(4, 2))]);
            // The tile above the doorway has to step down before it can go through.
            Assert.AreEqual(20, distances[grid.IndexOf(new int2(4, 3))]);
            Assert.AreEqual(24, distances[grid.IndexOf(new int2(3, 3))]);

            Assert.IsTrue(grid.CanWalk(new float2(0f, 0f), new float2(150f, 0f)));
            Assert.IsFalse(grid.CanWalk(new float2(0f, 40f), new float2(150f, 40f)));

            distances.Dispose();
            grid.Dispose();
            blob.Dispose();
        }
    }
}
