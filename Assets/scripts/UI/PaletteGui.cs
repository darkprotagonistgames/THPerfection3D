using UnityEngine;

namespace THPerfection.UI
{
    /// <summary>
    /// IMGUI styles in the Lu + Neutral palette (Assets/DesignDock/FactionPaletteRules.md), so the
    /// placeholder IMGUI screens (omen picker, round status, pause menu) never show Unity's default
    /// greys or white. Textures and styles are built once, on first use inside OnGUI, and cached.
    /// </summary>
    public static class PaletteGui
    {
        public static readonly Color32 LuBg1 = new(0x24, 0x17, 0x18, 0xFF);
        public static readonly Color32 LuBg2 = new(0x3B, 0x23, 0x22, 0xFF);
        public static readonly Color32 LuBg3 = new(0x5A, 0x34, 0x30, 0xFF);
        public static readonly Color32 LuFg2 = new(0xF0, 0xC0, 0x6A, 0xFF);
        public static readonly Color32 LuFg3 = new(0xF4, 0xE3, 0xB2, 0xFF);
        public static readonly Color32 NeutralFg2 = new(0xB4, 0xAA, 0x8B, 0xFF);

        static Texture2D _panelTexture;
        static Texture2D _buttonTexture;
        static Texture2D _highlightTexture;

        static GUIStyle _panel;
        static GUIStyle _label;
        static GUIStyle _secondary;
        static GUIStyle _button;

        /// <summary>Panel with a Lu BG 3 border; its text is a centered title in Lu FG 3.</summary>
        public static GUIStyle Panel { get { Ensure(); return _panel; } }

        /// <summary>Main text, Lu FG 3.</summary>
        public static GUIStyle Label { get { Ensure(); return _label; } }

        /// <summary>Secondary, word-wrapped text, Neutral FG 2.</summary>
        public static GUIStyle Secondary { get { Ensure(); return _secondary; } }

        /// <summary>Lu BG 2 button; hover / press / focus use Lu FG 2 with Lu BG 1 text.</summary>
        public static GUIStyle Button { get { Ensure(); return _button; } }

        static void Ensure()
        {
            // Textures are destroyed on domain or scene reloads; rebuild everything then.
            if (_panel != null && _panelTexture != null && _buttonTexture != null && _highlightTexture != null)
                return;

            _panelTexture = BorderedTexture(LuBg1, LuBg3);
            _buttonTexture = BorderedTexture(LuBg2, LuBg3);
            _highlightTexture = BorderedTexture(LuFg2, LuFg2);

            var border = new RectOffset(1, 1, 1, 1);

            _panel = new GUIStyle(GUI.skin.box) { border = border, alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold };
            SetAll(_panel, _panelTexture, LuFg3);

            _label = new GUIStyle(GUI.skin.label) { wordWrap = true };
            SetAll(_label, null, LuFg3);

            _secondary = new GUIStyle(_label);
            SetAll(_secondary, null, NeutralFg2);

            _button = new GUIStyle(GUI.skin.button) { border = border };
            SetAll(_button, _buttonTexture, LuFg3);
            foreach (GUIStyleState state in new[] { _button.hover, _button.active, _button.focused, _button.onHover, _button.onActive })
            {
                state.background = _highlightTexture;
                state.textColor = LuBg1;
            }
        }

        static void SetAll(GUIStyle style, Texture2D background, Color text)
        {
            foreach (GUIStyleState state in new[]
                     {
                         style.normal, style.hover, style.active, style.focused,
                         style.onNormal, style.onHover, style.onActive, style.onFocused,
                     })
            {
                state.background = background;
                state.textColor = text;
                state.scaledBackgrounds = System.Array.Empty<Texture2D>();
            }
        }

        /// <summary>3x3 texture: one fill pixel framed by a border; 9-sliced with a 1 px border.</summary>
        static Texture2D BorderedTexture(Color32 fill, Color32 edge)
        {
            var texture = new Texture2D(3, 3, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };

            var pixels = new Color32[9];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = i == 4 ? fill : edge;

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
