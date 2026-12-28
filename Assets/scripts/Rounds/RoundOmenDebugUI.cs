using THPerfection.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace THPerfection.Rounds
{
    /// <summary>
    /// Placeholder IMGUI for the omen choice: three omens shown, click one (or press its weapon key,
    /// Attack1–Attack3 / keys 1–3) to discard, the remaining two stay active. Replace with real UI later
    /// (palette rules apply then). Drawn with <see cref="PaletteGui"/> styles so it stays on palette.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RoundDirector))]
    public sealed class RoundOmenDebugUI : MonoBehaviour
    {
        static readonly string[] DiscardActionNames = { "Attack1", "Attack2", "Attack3" };

        public bool ShowNextRoundButton = true;

        [Tooltip("Top-left corner of the round status panel, in screen pixels.")]
        public Vector2 StatusPosition = new(10f, 160f);

        RoundDirector _rounds;
        InputSystem_Actions _actions;
        readonly InputAction[] _discardActions = new InputAction[DiscardActionNames.Length];

        static bool IsCovered => GamePause.IsPausedFor(PauseReason.Menu | PauseReason.Scene);

        void Awake() => _rounds = GetComponent<RoundDirector>();

        void OnEnable()
        {
            _actions ??= new InputSystem_Actions();
            _actions.Player.Enable();

            InputActionMap playerMap = _actions.Player.Get();
            for (int i = 0; i < DiscardActionNames.Length; i++)
                _discardActions[i] = playerMap.FindAction(DiscardActionNames[i], throwIfNotFound: true);
        }

        void OnDisable()
        {
            if (_actions == null)
                return;

            _actions.Player.Disable();
            _actions.Dispose();
            _actions = null;
        }

        void Update()
        {
            if (_rounds == null || _actions == null || _rounds.Phase != RoundPhase.ChoosingOmen)
                return;

            // The pause menu and visual novel scenes sit on top of the omen choice; keys wait until they close.
            if (IsCovered)
                return;

            for (int i = 0; i < _discardActions.Length && i < _rounds.OfferedOmens.Count; i++)
            {
                InputAction action = _discardActions[i];
                if (!action.WasPerformedThisFrame())
                    continue;

                // Attack1 is also bound to the left mouse button; mouse picks go through the Discard buttons.
                if (action.activeControl != null && action.activeControl.device is Pointer)
                    continue;

                _rounds.DiscardOmen(i);
                return;
            }
        }

        void OnGUI()
        {
            if (_rounds == null)
                return;

            if (IsCovered)
                return;

            switch (_rounds.Phase)
            {
                case RoundPhase.ChoosingOmen:
                    DrawChoice();
                    break;
                case RoundPhase.Gameplay:
                    // Its Next round button must not start a round behind the store.
                    if (!GamePause.IsPausedFor(PauseReason.MapExit))
                        DrawStatus();
                    break;
            }
        }

        void DrawChoice()
        {
            const float cardW = 220f;
            const float cardH = 190f;
            const float gap = 16f;
            var omens = _rounds.OfferedOmens;
            float totalW = omens.Count * cardW + (omens.Count - 1) * gap;
            float x = (Screen.width - totalW) * 0.5f;
            float y = Screen.height * 0.5f - cardH * 0.5f;

            GUI.Label(new Rect(x, y - 30f, totalW, 24f),
                $"Round {_rounds.RoundIndex}: discard one omen ({InputPrompt.ForCard(0)}, {InputPrompt.ForCard(1)} or {InputPrompt.ForCard(2)}). The other two shape this round's events.",
                PaletteGui.Label);

            for (int i = 0; i < omens.Count; i++)
            {
                OmenDefinition omen = omens[i];
                var rect = new Rect(x + i * (cardW + gap), y, cardW, cardH);
                GUI.Box(rect, omen.Label, PaletteGui.Panel);
                GUI.Label(new Rect(rect.x + 8f, rect.y + 24f, cardW - 16f, cardH - 64f), omen.Description, PaletteGui.Secondary);

                if (GUI.Button(new Rect(rect.x + 8f, rect.yMax - 34f, cardW - 16f, 26f), i < DiscardActionNames.Length ? $"Discard [{InputPrompt.ForCard(i)}]" : "Discard", PaletteGui.Button))
                    _rounds.DiscardOmen(i);
            }
        }

        void DrawStatus()
        {
            RoundRecord r = _rounds.Current;
            if (r == null)
                return;

            string kept = r.Kept.Count switch
            {
                0 => "none",
                1 => r.Kept[0].Label,
                _ => $"{r.Kept[0].Label} + {r.Kept[1].Label}",
            };

            float height = 60f + r.AppliedLog.Count * 22f;
            var area = new Rect(StatusPosition.x, StatusPosition.y, 400f, height);
            GUI.Box(area, GUIContent.none, PaletteGui.Panel);
            GUILayout.BeginArea(new Rect(area.x + 8f, area.y + 6f, area.width - 16f, area.height - 12f));
            GUILayout.Label($"Round {r.RoundIndex} | omens: {kept}", PaletteGui.Label);
            for (int i = 0; i < r.AppliedLog.Count; i++)
                GUILayout.Label(r.AppliedLog[i], PaletteGui.Secondary);

            if (ShowNextRoundButton && GUILayout.Button("Next round", PaletteGui.Button, GUILayout.Width(120f)))
                _rounds.BeginRound();
            GUILayout.EndArea();
        }
    }
}
