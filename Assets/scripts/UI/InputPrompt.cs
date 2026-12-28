using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace THPerfection.UI
{
    /// <summary>
    /// Button names for on-screen prompts. The game is played mainly on controller, so a connected
    /// controller's own button name (A, Cross, ...) wins over the keyboard key.
    /// </summary>
    public static class InputPrompt
    {
        public static bool UsesGamepad => Gamepad.current != null;

        public static string For(GamepadButton button, string key)
        {
            if (!UsesGamepad)
                return key;

            ButtonControl control = Gamepad.current[button];
            return string.IsNullOrEmpty(control.shortDisplayName) ? control.displayName : control.shortDisplayName;
        }

        /// <summary>Prompt for picking one of three cards: the same face buttons as the weapon hand.</summary>
        public static string ForCard(int index) => index switch
        {
            0 => For(GamepadButton.West, "1"),
            1 => For(GamepadButton.North, "2"),
            2 => For(GamepadButton.East, "3"),
            _ => string.Empty,
        };
    }
}
