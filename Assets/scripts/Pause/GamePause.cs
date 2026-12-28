using System;
using UnityEngine;

/// <summary>Why the game is paused. Several can be active at once; the game stays paused until all clear.</summary>
[Flags]
public enum PauseReason
{
    None       = 0,
    Menu       = 1 << 0,
    OmenChoice = 1 << 1,
    /// <summary>A visual novel scene is playing or about to open.</summary>
    Scene      = 1 << 2,
    /// <summary>The player left the building: omen draw, store and map expansion are running.</summary>
    MapExit    = 1 << 3,
}

/// <summary>
/// Single pause switch for the run. While any <see cref="PauseReason"/> is active, <c>Time.timeScale</c> is 0,
/// so every ECS system driven by <c>SystemAPI.Time.DeltaTime</c>, the fixed-step physics group and Rukhanka
/// animation stop. <see cref="GamePauseSyncSystem"/> mirrors the state into a <see cref="GamePausedTag"/>
/// singleton for systems that act on input or targets instead of time.
/// </summary>
public static class GamePause
{
    static PauseReason _reasons;
    static float _resumeTimeScale = 1f;
    static int _changedFrame = -1;

    public static bool IsPaused => _reasons != PauseReason.None;
    public static PauseReason Reasons => _reasons;

    /// <summary>
    /// True while paused and on the frame the pause state changed. Gameplay input checks this so the key
    /// press that closes a pause (e.g. discarding an omen with key 1) does not also act in gameplay.
    /// </summary>
    public static bool BlocksGameplayInput => IsPaused || _changedFrame == Time.frameCount;

    /// <summary>Raised with the new <see cref="IsPaused"/> value when it flips.</summary>
    public static event Action<bool> PausedChanged;

    public static bool IsPausedFor(PauseReason reason) => (_reasons & reason) != 0;

    public static void Pause(PauseReason reason) => Set(_reasons | reason);

    public static void Resume(PauseReason reason) => Set(_reasons & ~reason);

    public static void Toggle(PauseReason reason)
    {
        if (IsPausedFor(reason))
            Resume(reason);
        else
            Pause(reason);
    }

    static void Set(PauseReason next)
    {
        bool wasPaused = IsPaused;
        _reasons = next;
        if (wasPaused == IsPaused)
            return;

        if (IsPaused)
        {
            _resumeTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
        }
        else
        {
            Time.timeScale = _resumeTimeScale;
        }

        _changedFrame = Time.frameCount;
        PausedChanged?.Invoke(IsPaused);
    }

    // Statics survive Play mode when domain reload is disabled.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        _reasons = PauseReason.None;
        _resumeTimeScale = 1f;
        _changedFrame = -1;
        PausedChanged = null;
    }
}
