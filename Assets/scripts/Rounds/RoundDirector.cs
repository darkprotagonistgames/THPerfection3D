using System;
using System.Collections.Generic;
using THPerfection.LevelGen;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace THPerfection.Rounds
{
    /// <summary>
    /// GameObject orchestrator for the round cycle (GameDesign "Round cycle"):
    /// offer three omens → player discards one → roll events weighted by the kept pair →
    /// apply them to the live run (expand rooms via <see cref="BuildingRunDirector"/>, bulk-spawn enemy entities).
    /// Never clears the map between rounds. ECS simulates whatever gets spawned.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BuildingRunDirector))]
    public sealed class RoundDirector : MonoBehaviour
    {
        [Header("Content")]
        public List<OmenDefinition> OmenPool = new();
        public List<RoundEventDefinition> EventTable = new();

        /// <summary>Exactly one event fires per round.</summary>
        public const int EventsPerRound = 1;

        [Header("Rules")]
        [Tooltip("Offer the first round's omens as soon as the building run starts.")]
        public bool BeginFirstRoundOnRunStart = true;

        [Header("Enemy placement")]
        [Tooltip("Spawn scatter inside a cell, as a fraction of cell size from the cell center. GUESS: 0.35.")]
        [Range(0f, 0.5f)] public float CellScatter = 0.35f;

        [Tooltip("Gap between enemies of an event that spawns together (units).")]
        [Min(0f)] public float SwarmSpacing = 10f;

        [Tooltip("Height above the floor to place spawned enemies.")]
        public float SpawnHeightOffset;

        BuildingRunDirector _building;
        readonly List<RoundRecord> _history = new();
        readonly OmenDeck _omenDeck = new();
        RoundRecord _current;
        bool _beginPending;
        Entity _stateEntity;

        public RoundPhase Phase { get; private set; } = RoundPhase.Idle;
        public int RoundIndex => _current?.RoundIndex ?? 0;
        public RoundRecord Current => _current;
        public IReadOnlyList<RoundRecord> History => _history;
        /// <summary>
        /// Omen cards still in the deck. Each round draws its offer from here; the discarded omen goes
        /// back in, the kept (used) pair waits until the deck runs out and is reshuffled.
        /// Refilled from <see cref="OmenPool"/> when a run starts.
        /// </summary>
        public IReadOnlyList<OmenDefinition> OmenDeck => _omenDeck.DrawPile;
        public int OmensRemaining => _omenDeck.DrawPile.Count;

        public IReadOnlyList<OmenDefinition> OfferedOmens =>
            _current != null ? _current.Offered : (IReadOnlyList<OmenDefinition>)Array.Empty<OmenDefinition>();

        public event Action<RoundRecord> OmensOffered;
        public event Action<RoundRecord> RoundResolved;

        void Awake()
        {
            _building = GetComponent<BuildingRunDirector>();
            ResetOmenDeck();
        }

        /// <summary>Refills the omen deck with every distinct omen in <see cref="OmenPool"/>.</summary>
        public void ResetOmenDeck() => _omenDeck.Reset(OmenPool);

        void OnValidate()
        {
            var seen = new HashSet<OmenType>();
            foreach (OmenDefinition omen in OmenPool)
            {
                if (omen == null)
                    continue;
                if (omen.Type == OmenType.None)
                    Debug.LogWarning($"[RoundDirector] Omen '{omen.name}' has no OmenType.", omen);
                else if (!seen.Add(omen.Type))
                    Debug.LogWarning($"[RoundDirector] OmenType {omen.Type} is used by more than one omen ('{omen.name}'). Each omen needs a unique type.", omen);
            }
        }

        void OnEnable()
        {
            if (_building == null)
                _building = GetComponent<BuildingRunDirector>();

            _building.RunStarted += OnRunStarted;
            _building.RunCleared += OnRunCleared;
        }

        void OnDisable()
        {
            if (_building == null)
                return;

            _building.RunStarted -= OnRunStarted;
            _building.RunCleared -= OnRunCleared;
            GamePause.Resume(PauseReason.OmenChoice);
        }

        void SyncOmenPause()
        {
            if (Phase == RoundPhase.ChoosingOmen)
                GamePause.Pause(PauseReason.OmenChoice);
            else
                GamePause.Resume(PauseReason.OmenChoice);
        }

        void Update()
        {
            // Deferred one frame so the layout ECS commit from RunStarted lands first.
            if (_beginPending && Phase == RoundPhase.Idle)
            {
                _beginPending = false;
                BeginRound();
            }
        }

        void OnRunStarted(BuildingGenerationResult _)
        {
            _history.Clear();
            _current = null;
            ResetOmenDeck();
            Phase = RoundPhase.Idle;
            _beginPending = BeginFirstRoundOnRunStart;
            SyncOmenPause();
        }

        void OnRunCleared()
        {
            _history.Clear();
            _current = null;
            ResetOmenDeck();
            Phase = RoundPhase.Idle;
            _beginPending = false;
            SyncOmenPause();
            PushEcsState();
        }

        /// <summary>Starts the next round: draws three omens and waits for <see cref="DiscardOmen"/>.</summary>
        [ContextMenu("Begin Next Round")]
        public void BeginRound()
        {
            if (_building.RunState == null)
            {
                Debug.LogWarning("[RoundDirector] Start a building run before beginning a round.");
                return;
            }

            if (Phase == RoundPhase.ChoosingOmen || Phase == RoundPhase.ApplyingEvents)
            {
                Debug.LogWarning($"[RoundDirector] Round {RoundIndex} is still {Phase}.");
                return;
            }

            int index = _history.Count + 1;
            var record = new RoundRecord
            {
                RoundIndex = index,
                Seed       = RoundRoller.SeedFor(_building.RunSeed, index, 0x0A11CE),
            };
            record.Offered.AddRange(_omenDeck.Draw(RoundRoller.SeedFor(record.Seed, index, 1)));

            _current = record;
            _history.Add(record);

            if (record.Offered.Count < RoundRoller.OmensOffered)
                Debug.LogWarning($"[RoundDirector] Only {record.Offered.Count} omens to offer, even after a reshuffle. Add more to OmenPool.");

            Phase = RoundPhase.ChoosingOmen;
            SyncOmenPause();
            PushEcsState();
            OmensOffered?.Invoke(record);

            if (record.Offered.Count == 0)
                ResolveRound(); // nothing to choose; roll unbiased
        }

        /// <summary>Player discards one of the offered omens (index into <see cref="OfferedOmens"/>).</summary>
        public void DiscardOmen(int offeredIndex)
        {
            if (Phase != RoundPhase.ChoosingOmen || _current == null)
            {
                Debug.LogWarning("[RoundDirector] No omen choice is open.");
                return;
            }

            if (offeredIndex < 0 || offeredIndex >= _current.Offered.Count)
            {
                Debug.LogWarning($"[RoundDirector] Omen index {offeredIndex} out of range.");
                return;
            }

            _current.Discarded = _current.Offered[offeredIndex];
            ResolveRound();
        }

        void ResolveRound()
        {
            RoundRecord record = _current;
            record.Kept.Clear();
            for (int i = 0; i < record.Offered.Count; i++)
            {
                if (record.Offered[i] != record.Discarded)
                    record.Kept.Add(record.Offered[i]);
            }

            // The discarded omen goes back into the deck; the kept pair waits for a reshuffle.
            _omenDeck.Discard(record.Discarded);
            foreach (OmenDefinition kept in record.Kept)
                _omenDeck.Use(kept);

            Phase = RoundPhase.ApplyingEvents;
            record.RolledEvents.AddRange(RoundRoller.RollEvents(
                EventTable, record.Kept, EventsPerRound, RoundRoller.SeedFor(record.Seed, record.RoundIndex, 2)));

            for (int i = 0; i < record.RolledEvents.Count; i++)
                ApplyEvent(record, record.RolledEvents[i], i);

            Phase = RoundPhase.Gameplay;
            SyncOmenPause();
            PushEcsState();
            Debug.Log(Describe(record));
            RoundResolved?.Invoke(record);
        }

        void ApplyEvent(RoundRecord record, RoundEventDefinition evt, int eventSlot)
        {
            if (evt == null)
                return;

            uint evtSeed = RoundRoller.SeedFor(record.Seed, record.RoundIndex, 100u + (uint)eventSlot);
            var rng = new Unity.Mathematics.Random(evtSeed);
            IReadOnlyList<RoomInstance> added = Array.Empty<RoomInstance>();

            if (evt.AddRooms > 0)
            {
                ExpansionResult expansion = _building.ExpandRun(evt.AddRooms, evtSeed);
                added = expansion.AddedInstances;
                record.RoomsAdded += added.Count;
                record.AppliedLog.Add($"{evt.Id}: added {added.Count}/{evt.AddRooms} rooms");
            }

            if (evt.HasEnemySpawn)
            {
                int lo = math.min(evt.EnemyCountMin, evt.EnemyCountMax);
                int hi = math.max(evt.EnemyCountMin, evt.EnemyCountMax);
                int count = rng.NextInt(lo, hi + 1);
                int spawned = SpawnEnemies(evt, added, count, record.RoundIndex, ref rng);
                record.EnemiesSpawned += spawned;
                record.AppliedLog.Add($"{evt.Id}: spawned {spawned}x {evt.EnemyPrefabId}");
            }

            if (evt.AddRooms <= 0 && !evt.HasEnemySpawn)
                record.AppliedLog.Add($"{evt.Id}: no world effect yet");
        }

        int SpawnEnemies(
            RoundEventDefinition evt,
            IReadOnlyList<RoomInstance> addedRooms,
            int count,
            int roundIndex,
            ref Unity.Mathematics.Random rng)
        {
            if (count <= 0)
                return 0;

            World world = World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated)
                return 0;

            EntityManager em = world.EntityManager;
            if (!TryGetEnemyPrefab(em, evt.EnemyPrefabId, out Entity prefab))
            {
                Debug.LogWarning($"[RoundDirector] Enemy id '{evt.EnemyPrefabId}' is not in RoundEnemyRegistryAuthoring (subscene). Event {evt.Id} spawned nothing.");
                return 0;
            }

            BuildingRunState run = _building.RunState;
            if (run == null || !run.Occupancy.TryGetFloor(run.Floor, out FloorGrid grid))
                return 0;

            List<int> roomPool = PickTargetRooms(evt.SpawnTarget, addedRooms, run, grid, ref rng);
            if (roomPool.Count == 0)
                return 0;

            Dictionary<int, List<int2>> cellsByRoom = CellsByRoom(grid);
            BuildingGenConfig config = _building.Config;
            LocalTransform prefabTransform = em.HasComponent<LocalTransform>(prefab)
                ? em.GetComponentData<LocalTransform>(prefab)
                : LocalTransform.Identity;

            int2 swarmCell = default;
            if (evt.SpawnTogether)
            {
                List<int2> swarmCells = cellsByRoom[roomPool[rng.NextInt(roomPool.Count)]];
                swarmCell = swarmCells[rng.NextInt(swarmCells.Count)];
            }

            using NativeArray<Entity> spawned = em.Instantiate(prefab, count, Allocator.Temp);
            for (int i = 0; i < spawned.Length; i++)
            {
                int2 cell;
                float2 jitter;
                if (evt.SpawnTogether)
                {
                    cell = swarmCell;
                    jitter = SwarmFormation.Offset(i, count, SwarmSpacing, CellScatter * config.CellSize);
                }
                else
                {
                    int roomId = roomPool[evt.SpawnTarget == RoundSpawnTarget.RandomRoomAwayFromPlayer ? 0 : rng.NextInt(roomPool.Count)];
                    List<int2> cells = cellsByRoom[roomId];
                    cell = cells[rng.NextInt(cells.Count)];
                    jitter = rng.NextFloat2(-CellScatter, CellScatter) * config.CellSize;
                }

                Vector3 center = LevelGenWorldTransform.CellCenter(cell, config.CellSize, config.FloorY);

                LocalTransform t = prefabTransform;
                t.Position = new float3(center.x + jitter.x, center.y + SpawnHeightOffset, center.z + jitter.y);
                em.SetComponentData(spawned[i], t);
                // Hitboxes follow the root's LocalToWorld. Without this, the first physics step would still
                // have them at the prefab's position, where they could hit a player standing there.
                em.SetComponentData(spawned[i], new LocalToWorld { Value = t.ToMatrix() });
                em.AddComponent<SpawnInvulnerabilityTag>(spawned[i]);
                em.AddComponentData(spawned[i], new SpawnedByRound { RoundIndex = roundIndex });
            }

            return spawned.Length;
        }

        List<int> PickTargetRooms(
            RoundSpawnTarget target,
            IReadOnlyList<RoomInstance> addedRooms,
            BuildingRunState run,
            FloorGrid grid,
            ref Unity.Mathematics.Random rng)
        {
            var result = new List<int>();

            if (target == RoundSpawnTarget.RoomsAddedByThisEvent)
            {
                for (int i = 0; i < addedRooms.Count; i++)
                    result.Add(addedRooms[i].Id);

                if (result.Count > 0)
                    return FilterToOccupied(result, grid);
            }

            int playerRoom = PlayerRoomId(grid, run.Config.CellSize);
            for (int i = 0; i < run.Instances.Count; i++)
            {
                if (run.Instances[i].Id != playerRoom)
                    result.Add(run.Instances[i].Id);
            }

            // Single-room building with the player in it: spawn there rather than nowhere.
            if (result.Count == 0 && playerRoom >= 0)
                result.Add(playerRoom);

            result = FilterToOccupied(result, grid);

            if (target == RoundSpawnTarget.RandomRoomAwayFromPlayer && result.Count > 1)
            {
                int keep = result[rng.NextInt(result.Count)];
                result.Clear();
                result.Add(keep);
            }

            return result;
        }

        static List<int> FilterToOccupied(List<int> roomIds, FloorGrid grid)
        {
            var present = new HashSet<int>();
            foreach (OccupiedCell cell in grid.Cells.Values)
                present.Add(cell.RoomInstanceId);

            roomIds.RemoveAll(id => !present.Contains(id));
            return roomIds;
        }

        static Dictionary<int, List<int2>> CellsByRoom(FloorGrid grid)
        {
            var map = new Dictionary<int, List<int2>>();
            foreach (KeyValuePair<int2, OccupiedCell> pair in grid.Cells)
            {
                if (!map.TryGetValue(pair.Value.RoomInstanceId, out List<int2> list))
                {
                    list = new List<int2>();
                    map[pair.Value.RoomInstanceId] = list;
                }

                list.Add(pair.Key);
            }

            return map;
        }

        static int PlayerRoomId(FloorGrid grid, float cellSize)
        {
            if (PlayerSingleton.Instance == null)
                return -1;

            Vector3 p = PlayerSingleton.Instance.transform.position;
            int2 cell = BuildingLayoutLookup.WorldToCell(new float2(p.x, p.z), cellSize);
            return grid.TryGet(cell, out OccupiedCell occupied) ? occupied.RoomInstanceId : -1;
        }

        static bool TryGetEnemyPrefab(EntityManager em, string prefabId, out Entity prefab)
        {
            prefab = Entity.Null;
            using EntityQuery query = em.CreateEntityQuery(
                ComponentType.ReadOnly<RoundEnemyPrefabRegistryTag>(),
                ComponentType.ReadOnly<RoundEnemyPrefabEntry>());

            using NativeArray<Entity> registries = query.ToEntityArray(Allocator.Temp);
            var id = new FixedString64Bytes(prefabId);
            for (int r = 0; r < registries.Length; r++)
            {
                DynamicBuffer<RoundEnemyPrefabEntry> entries = em.GetBuffer<RoundEnemyPrefabEntry>(registries[r], true);
                for (int i = 0; i < entries.Length; i++)
                {
                    if (entries[i].PrefabId == id)
                    {
                        prefab = entries[i].Prefab;
                        return prefab != Entity.Null;
                    }
                }
            }

            return false;
        }

        void PushEcsState()
        {
            World world = World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated)
                return;

            EntityManager em = world.EntityManager;
            if (_stateEntity == Entity.Null || !em.Exists(_stateEntity))
            {
                _stateEntity = em.CreateEntity(typeof(RoundStateSingleton));
                em.SetName(_stateEntity, "RoundState");
            }

            var state = new RoundStateSingleton
            {
                RoundIndex = RoundIndex,
                Phase      = Phase,
            };

            if (_current != null && _current.Kept.Count > 0)
                state.KeptOmenA = _current.Kept[0].Type;
            if (_current != null && _current.Kept.Count > 1)
                state.KeptOmenB = _current.Kept[1].Type;

            em.SetComponentData(_stateEntity, state);
        }

        public static string Describe(RoundRecord r)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append($"[RoundDirector] Round {r.RoundIndex}: offered ");
            for (int i = 0; i < r.Offered.Count; i++)
                sb.Append(i == 0 ? "" : ", ").Append(r.Offered[i].Id);
            sb.Append($" | discarded {(r.Discarded != null ? r.Discarded.Id : "-")} | kept ");
            for (int i = 0; i < r.Kept.Count; i++)
                sb.Append(i == 0 ? "" : " + ").Append(r.Kept[i].Id);
            sb.Append(" | events: ");
            if (r.AppliedLog.Count == 0)
                sb.Append("none");
            for (int i = 0; i < r.AppliedLog.Count; i++)
                sb.Append(i == 0 ? "" : "; ").Append(r.AppliedLog[i]);
            return sb.ToString();
        }
    }
}
