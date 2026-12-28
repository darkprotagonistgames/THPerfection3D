using THPerfection.LevelGen;
using THPerfection.Store;
using THPerfection.Weapons;
using Unity.Entities;
using Unity.Physics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace THPerfection.Rounds
{
    /// <summary>
    /// What happens when the player leaves the building: back to spawn, omen draw, card store, map
    /// expansion, then play resumes with a few seconds of invincibility. <see cref="PauseReason.MapExit"/>
    /// holds the game paused from start to finish. Spawns itself once per Play session, so no scene setup is needed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapExitDirector : MonoBehaviour
    {
        public const float InvincibleSeconds = 3f;

        /// <summary>Ignore input briefly after the store opens, so the key that discarded an omen does not buy a card.</summary>
        const float OpenInputDelay = 0.25f;

        enum Step
        {
            None,
            Requested,
            Omens,
            Store,
        }

        readonly StoreView _view = new();
        CardStore<WeaponCardDefinition> _store;
        BuildingRunDirector _building;
        RoundDirector _rounds;
        PlayerInventoryManager _inventory;
        InputAction _leave;
        InputAction[] _buy;

        Step _step;
        int _exitCount;
        float _acceptInputAt;
        int _lastCoveredFrame = -10;
        LocalTransform _spawn;
        bool _hasSpawn;

        public static MapExitDirector Instance { get; private set; }

        /// <summary>The store that is open now, or null.</summary>
        public CardStore<WeaponCardDefinition> OpenStore => _step == Step.Store ? _store : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Instance != null)
                return;

            var go = new GameObject(nameof(MapExitDirector));
            DontDestroyOnLoad(go);
            go.AddComponent<MapExitDirector>();
        }

        void Awake()
        {
            Instance = this;

            _leave = new InputAction("Leave store", InputActionType.Button);
            _leave.AddBinding("<Keyboard>/space");
            _leave.AddBinding("<Keyboard>/enter");
            _leave.AddBinding("<Keyboard>/numpadEnter");
            _leave.AddBinding("<Gamepad>/buttonSouth");
            _leave.Enable();

            string[] pads = { "buttonWest", "buttonNorth", "buttonEast" };
            _buy = new InputAction[CardStore<WeaponCardDefinition>.OfferCount];
            for (int i = 0; i < _buy.Length; i++)
            {
                _buy[i] = new InputAction($"Buy card {i + 1}", InputActionType.Button);
                _buy[i].AddBinding($"<Keyboard>/{i + 1}");
                _buy[i].AddBinding($"<Gamepad>/{pads[i]}");
                _buy[i].Enable();
            }

            BindRun();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            UnbindRun();
            _leave.Dispose();
            foreach (InputAction action in _buy)
                action.Dispose();
            GamePause.Resume(PauseReason.MapExit);
            if (Instance == this)
                Instance = null;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_building != null)
                return;

            _hasSpawn = false;
            BindRun();
        }

        void BindRun()
        {
            _building = FindAnyObjectByType<BuildingRunDirector>();
            _rounds = FindAnyObjectByType<RoundDirector>();
            _inventory = FindAnyObjectByType<PlayerInventoryManager>();
            if (_building != null)
            {
                _building.RunStarted += OnRunStarted;
                _building.RunCleared += ResetRun;
            }

            if (_rounds != null)
                _rounds.RoundResolved += OnRoundResolved;
        }

        void UnbindRun()
        {
            if (_building != null)
            {
                _building.RunStarted -= OnRunStarted;
                _building.RunCleared -= ResetRun;
            }

            if (_rounds != null)
                _rounds.RoundResolved -= OnRoundResolved;
        }

        void OnRunStarted(BuildingGenerationResult _) => ResetRun();

        void ResetRun()
        {
            _exitCount = 0;
            RunWallet.Reset();
            Close();
        }

        void Close()
        {
            _step = Step.None;
            _store = null;
            _view.Close();
            GamePause.Resume(PauseReason.MapExit);
        }

        /// <summary>
        /// The player just stepped outside. Pauses at once; the rest runs from Update, because it changes
        /// entities and this is called from inside a system.
        /// </summary>
        public void RequestExit()
        {
            if (_step != Step.None || _building == null || _building.RunState == null)
                return;

            _step = Step.Requested;
            GamePause.Pause(PauseReason.MapExit);
        }

        void Update()
        {
            if (!_hasSpawn)
                RecordSpawn();

            switch (_step)
            {
                case Step.Requested:
                    BeginExit();
                    break;
                case Step.Store:
                    UpdateStore();
                    break;
            }
        }

        // ---------- Steps ----------

        void BeginExit()
        {
            _exitCount++;
            ReturnToSpawn();

            if (_rounds == null || !_rounds.isActiveAndEnabled)
            {
                OpenStoreOrFinish();
                return;
            }

            // Set first: with no omens to offer, the round resolves inside BeginRound.
            _step = Step.Omens;
            _rounds.BeginRound();
        }

        void OnRoundResolved(RoundRecord _)
        {
            if (_step == Step.Omens)
                OpenStoreOrFinish();
        }

        void OpenStoreOrFinish()
        {
            if (_inventory == null || _inventory.Deck == null || !_view.TryBind())
            {
                Debug.LogWarning("[MapExit] No weapon deck or game HUD, so the store is skipped.");
                Finish();
                return;
            }

            _store = new CardStore<WeaponCardDefinition>(
                _inventory.StartingDeck.BuildCardList(), Seed(1), card => card.Price, RunWallet.TrySpend);
            _step = Step.Store;
            _acceptInputAt = Time.unscaledTime + OpenInputDelay;
            _view.Open(_store);
        }

        void UpdateStore()
        {
            // The pause menu and story scenes sit on top. Their closing click can arrive a frame or two later.
            if (GamePause.IsPausedFor(PauseReason.Menu | PauseReason.Scene))
                _lastCoveredFrame = Time.frameCount;

            if (Time.frameCount <= _lastCoveredFrame + 2 || Time.unscaledTime < _acceptInputAt)
            {
                _view.ClearClicks();
                return;
            }

            if (!_view.TryBind())
            {
                Finish();
                return;
            }

            _view.RefreshPrompts();
            int offer = _view.ClickedOffer;
            for (int i = 0; i < _buy.Length; i++)
            {
                if (_buy[i].WasPerformedThisFrame())
                    offer = i;
            }

            bool leave = _view.LeaveClicked || _leave.WasPerformedThisFrame();
            _view.ClearClicks();

            if (_store.TryBuy(offer))
                _view.Show();
            if (leave)
                Finish();
        }

        /// <summary>Closes the store if it is open, grows the map and hands control back to the player.</summary>
        void Finish()
        {
            if (_inventory != null && _inventory.Deck != null)
                _inventory.Deck.ShuffleIn(_store?.Bought, Seed(2));

            _building.ExpandRun(Seed(3));
            MakeInvincible();
            Close();
        }

        uint Seed(uint salt) => RoundRoller.SeedFor(_building.RunSeed, _exitCount, 0xE817u + salt);

        // ---------- Player ----------

        static bool TryGetPlayer(out EntityManager em, out Entity player)
        {
            em = default;
            player = Entity.Null;
            World world = World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated)
                return false;

            em = world.EntityManager;
            using EntityQuery query = em.CreateEntityQuery(
                ComponentType.ReadOnly<PlayerMovementData>(),
                ComponentType.ReadOnly<LocalTransform>());
            return query.TryGetSingletonEntity<PlayerMovementData>(out player);
        }

        void RecordSpawn()
        {
            if (!TryGetPlayer(out EntityManager em, out Entity player))
                return;

            _spawn = em.GetComponentData<LocalTransform>(player);
            _hasSpawn = true;
        }

        void ReturnToSpawn()
        {
            if (!_hasSpawn || !TryGetPlayer(out EntityManager em, out Entity player))
                return;

            em.SetComponentData(player, _spawn);
            if (em.HasComponent<PhysicsVelocity>(player))
                em.SetComponentData(player, default(PhysicsVelocity));
        }

        static void MakeInvincible()
        {
            if (TryGetPlayer(out EntityManager em, out Entity player))
                em.AddComponentData(player, new SpawnInvulnerabilityTag { SecondsRemaining = InvincibleSeconds });
        }
    }
}
