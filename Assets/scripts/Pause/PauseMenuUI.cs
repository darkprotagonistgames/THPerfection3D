using THPerfection.UI;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Placeholder IMGUI pause menu: Escape / gamepad Start toggles <see cref="PauseReason.Menu"/>.
/// Spawns itself once per Play session, so no scene setup is needed. Replace with real UI later
/// (palette rules apply then). Drawn with <see cref="PaletteGui"/> styles so it stays on palette.
/// </summary>
[DisallowMultipleComponent]
public sealed class PauseMenuUI : MonoBehaviour
{
    InputAction _pauseAction;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (FindAnyObjectByType<PauseMenuUI>() != null)
            return;

        var go = new GameObject(nameof(PauseMenuUI));
        DontDestroyOnLoad(go);
        go.AddComponent<PauseMenuUI>();
    }

    void OnEnable()
    {
        _pauseAction ??= new InputAction("Pause", InputActionType.Button);
        if (_pauseAction.bindings.Count == 0)
        {
            _pauseAction.AddBinding("<Keyboard>/escape");
            _pauseAction.AddBinding("<Gamepad>/start");
        }

        _pauseAction.Enable();
    }

    void OnDisable() => _pauseAction?.Disable();

    void OnDestroy()
    {
        _pauseAction?.Dispose();
        _pauseAction = null;
        GamePause.Resume(PauseReason.Menu);
    }

    void Update()
    {
        if (_pauseAction != null && _pauseAction.WasPerformedThisFrame())
            GamePause.Toggle(PauseReason.Menu);
    }

    void OnGUI()
    {
        if (!GamePause.IsPausedFor(PauseReason.Menu))
            return;

        const float w = 260f;
        const float h = 120f;
        var rect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
        GUI.Box(rect, "Paused", PaletteGui.Panel);

        if (GUI.Button(new Rect(rect.x + 20f, rect.y + 40f, w - 40f, 30f), "Resume", PaletteGui.Button))
            GamePause.Resume(PauseReason.Menu);

        GUI.Label(new Rect(rect.x + 20f, rect.y + 80f, w - 40f, 24f), "Esc / Start to resume", PaletteGui.Secondary);
    }
}
