using System;
using System.Collections.Generic;
using THPerfection.LevelGen;
using THPerfection.Progress;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace THPerfection.VisualNovel
{
    /// <summary>
    /// Plays visual novel scenes over the game area while <see cref="PauseReason.Scene"/> holds the game paused.
    /// Spawns itself once per Play session, so no scene setup is needed. From any gameplay code:
    /// <code>VisualNovelDirector.Trigger(VisualNovelTrigger.Victory, "name");</code>
    /// The catalog decides whether a scene answers.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VisualNovelDirector : MonoBehaviour
    {
        /// <summary>Ignore input briefly after a scene opens, so a key already being mashed does not skip page one.</summary>
        const float OpenInputDelay = 0.25f;

        readonly VisualNovelView _view = new();
        readonly HashSet<string> _enemiesNotifiedThisRun = new();
        VisualNovelQueue _queue;
        VisualNovelCatalog _catalog;
        BuildingRunDirector _building;
        InputAction _advance;
        float _acceptInputAt;
        int _lastMenuFrame = -10;

        public static VisualNovelDirector Instance { get; private set; }

        public bool IsPlaying => _queue.Current != null;

        /// <summary>Raised after the player closes a scene, with what triggered it. A game over screen can start here.</summary>
        public static event Action<VisualNovelScene, VisualNovelTrigger> SceneFinished;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            SceneFinished = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Instance != null)
                return;

            var go = new GameObject(nameof(VisualNovelDirector));
            DontDestroyOnLoad(go);
            go.AddComponent<VisualNovelDirector>();
        }

        void Awake()
        {
            Instance = this;
            _queue = new VisualNovelQueue(() => PlayerProgress.Current);
            _catalog = Resources.Load<VisualNovelCatalog>(VisualNovelCatalog.ResourceName);
            if (_catalog == null)
                Debug.LogWarning($"[VisualNovel] No {VisualNovelCatalog.ResourceName} in a Resources folder; no scenes will trigger.");

            _advance = new InputAction("Advance scene", InputActionType.Button);
            _advance.AddBinding("<Keyboard>/space");
            _advance.AddBinding("<Keyboard>/enter");
            _advance.AddBinding("<Keyboard>/numpadEnter");
            _advance.AddBinding("<Gamepad>/buttonSouth");
            _advance.Enable();

            BindRun();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            UnbindRun();
            _advance?.Dispose();
            GamePause.Resume(PauseReason.Scene);
            if (Instance == this)
                Instance = null;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_building == null)
                BindRun();
        }

        void BindRun()
        {
            _building = FindAnyObjectByType<BuildingRunDirector>();
            if (_building == null)
                return;

            _building.RunStarted += OnRunStarted;
            _building.RunCleared += ResetRun;
        }

        void UnbindRun()
        {
            if (_building == null)
                return;

            _building.RunStarted -= OnRunStarted;
            _building.RunCleared -= ResetRun;
        }

        void OnRunStarted(BuildingGenerationResult _) => ResetRun();

        void ResetRun()
        {
            _queue.ResetRun();
            _enemiesNotifiedThisRun.Clear();
            _view.Close();
            GamePause.Resume(PauseReason.Scene);
        }

        // ---------- Triggers ----------

        /// <summary>
        /// Something happened that may have a scene. True if one was queued; the game pauses at once.
        /// </summary>
        public static bool Trigger(VisualNovelTrigger trigger, string triggerName = null)
        {
            if (Instance == null || Instance._catalog == null)
                return false;

            foreach (VisualNovelCatalog.Entry entry in Instance._catalog.Entries)
            {
                if (entry.Scene == null || !entry.Matches(trigger, triggerName))
                    continue;
                if (!Instance._queue.CanPlay(entry.Scene.Id, entry.Repeat))
                    continue;

                return Instance.Enqueue(entry.Scene, trigger, entry.Repeat, false);
            }

            return false;
        }

        /// <summary>Plays a scene for testing, whatever its repeat rule, without recording it as read.</summary>
        public static bool Preview(VisualNovelScene scene) =>
            Instance != null && scene != null
            && Instance.Enqueue(scene, VisualNovelTrigger.Custom, VisualNovelRepeat.EveryTime, true);

        /// <summary>True until this enemy type has been reported this run.</summary>
        public bool IsNewEnemyThisRun(string enemyId) => !_enemiesNotifiedThisRun.Contains(enemyId);

        /// <summary>An enemy type is on screen. Records it for good, then lets the catalog answer once per run.</summary>
        public void NotifyEnemySeen(string enemyId)
        {
            if (!_enemiesNotifiedThisRun.Add(enemyId))
                return;

            PlayerProgress.Current.Add(PlayerProgress.EnemiesSeen, enemyId);
            Trigger(VisualNovelTrigger.EnemySeen, enemyId);
        }

        /// <summary>The space between the side panels, in camera viewport terms.</summary>
        public Rect GameAreaViewport() => _view.GameAreaViewport();

        bool Enqueue(VisualNovelScene scene, VisualNovelTrigger trigger, VisualNovelRepeat repeat, bool preview)
        {
            if (scene.Pages.Count == 0)
            {
                Debug.LogWarning($"[VisualNovel] Scene '{scene.name}' has no pages; skipped.", scene);
                return false;
            }

            if (!_view.TryBind())
            {
                Debug.LogWarning($"[VisualNovel] No game HUD in this Unity scene to show '{scene.name}'; skipped.", scene);
                return false;
            }

            var request = new VisualNovelRequest
            {
                SceneId = scene.Id,
                Trigger = trigger,
                Repeat = repeat,
                IsPreview = preview,
                Scene = scene,
            };
            if (!_queue.Enqueue(request))
                return false;

            // Opens in Update, so triggers from the same frame can be put in order first.
            GamePause.Pause(PauseReason.Scene);
            return true;
        }

        // ---------- Playback ----------

        void Update()
        {
            if (GamePause.IsPausedFor(PauseReason.Menu))
                _lastMenuFrame = Time.frameCount;

            if (_queue.IsEmpty)
                return;

            if (!_view.TryBind())
            {
                Debug.LogWarning("[VisualNovel] The game HUD went away during a scene; scene closed.");
                _queue.AbandonCurrent();
                while (_queue.StartNext() != null)
                    _queue.AbandonCurrent();
                _view.Close();
                GamePause.Resume(PauseReason.Scene);
                return;
            }

            if (_queue.Current == null)
            {
                OpenNext();
                return;
            }

            _view.Tick(Time.unscaledDeltaTime);
            if (!AdvancePressed() || _view.NextPage())
                return;

            VisualNovelRequest finished = _queue.Current;
            _queue.FinishCurrent();
            if (_queue.IsEmpty)
            {
                _view.Close();
                GamePause.Resume(PauseReason.Scene);
            }
            else
            {
                OpenNext();
            }

            SceneFinished?.Invoke(finished.Scene, finished.Trigger);
        }

        void OpenNext()
        {
            _view.Open(_queue.StartNext().Scene);
            _acceptInputAt = Time.unscaledTime + OpenInputDelay;
        }

        bool AdvancePressed()
        {
            bool pressed = _view.Clicked || _advance.WasPerformedThisFrame();
            _view.Clicked = false;

            // The pause menu sits on top. Its Resume click can reach the panel up to a frame or two later.
            bool menuInTheWay = Time.frameCount <= _lastMenuFrame + 2;
            return pressed && !menuInTheWay && Time.unscaledTime >= _acceptInputAt;
        }
    }
}
