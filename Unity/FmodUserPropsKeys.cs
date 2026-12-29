// FmodUserPropsKeys.cs
// Key check used by the debug overlay and the demo scene.
// Works with the old Input Manager and with the new Input System package:
// projects created from the Unity 6 templates use the Input System only, where UnityEngine.Input throws.

using UnityEngine;

namespace SilentCorner.FmodUserProps
{
    public static class FmodUserPropsKeys
    {
        public static bool Down(KeyCode code)
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            UnityEngine.InputSystem.Keyboard keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null)
            {
                return false;
            }
            string name = code.ToString();
            if (name.StartsWith("Alpha"))
            {
                name = "Digit" + name.Substring(5);
            }
            UnityEngine.InputSystem.Key key;
            if (!System.Enum.TryParse(name, out key))
            {
                return false;
            }
            return keyboard[key].wasPressedThisFrame;
#else
            return Input.GetKeyDown(code);
#endif
        }
    }
}
