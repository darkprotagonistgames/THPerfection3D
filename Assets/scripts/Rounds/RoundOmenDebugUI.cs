using UnityEngine;

namespace THPerfection.Rounds
{
    /// <summary>
    /// Placeholder IMGUI for the omen choice: three omens shown, click one to discard,
    /// the remaining two stay active. Replace with real UI later (palette rules apply then).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RoundDirector))]
    public sealed class RoundOmenDebugUI : MonoBehaviour
    {
        public bool ShowNextRoundButton = true;

        [Tooltip("Top-left corner of the round status panel, in screen pixels.")]
        public Vector2 StatusPosition = new(10f, 160f);

        RoundDirector _rounds;

        void Awake() => _rounds = GetComponent<RoundDirector>();

        void OnGUI()
        {
            if (_rounds == null)
                return;

            switch (_rounds.Phase)
            {
                case RoundPhase.ChoosingOmen:
                    DrawChoice();
                    break;
                case RoundPhase.Gameplay:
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
                $"Round {_rounds.RoundIndex}: discard one omen. The other two shape this round's events.");

            for (int i = 0; i < omens.Count; i++)
            {
                OmenDefinition omen = omens[i];
                var rect = new Rect(x + i * (cardW + gap), y, cardW, cardH);
                GUI.Box(rect, omen.Label);
                GUI.Label(new Rect(rect.x + 8f, rect.y + 24f, cardW - 16f, cardH - 64f), omen.Description);

                if (GUI.Button(new Rect(rect.x + 8f, rect.yMax - 34f, cardW - 16f, 26f), "Discard"))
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
            GUI.Box(area, GUIContent.none);
            GUILayout.BeginArea(new Rect(area.x + 8f, area.y + 6f, area.width - 16f, area.height - 12f));
            GUILayout.Label($"Round {r.RoundIndex} | omens: {kept}");
            for (int i = 0; i < r.AppliedLog.Count; i++)
                GUILayout.Label(r.AppliedLog[i]);

            if (ShowNextRoundButton && GUILayout.Button("Next round", GUILayout.Width(120f)))
                _rounds.BeginRound();
            GUILayout.EndArea();
        }
    }
}
