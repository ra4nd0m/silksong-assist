using InControl;
using UnityEngine;

namespace SilksongAssist
{
    internal static class Gamepad
    {
        internal static InputDevice Device
        {
            get
            {
                InputDevice device = InputManager.ActiveDevice;
                return device == null ? InputDevice.Null : device;
            }
        }

        internal static bool Held(InputControlType type)
        {
            InputControl control = Device.GetControl(type);
            return control != null && control.IsPressed;
        }

        internal static bool Pressed(InputControlType type)
        {
            InputControl control = Device.GetControl(type);
            return control != null && control.WasPressed;
        }

        internal static float LeftStickY => Device.LeftStick == null ? 0f : Device.LeftStick.Y;

        internal static float LeftStickX => Device.LeftStick == null ? 0f : Device.LeftStick.X;

        // Uses the game's own bindings so it works regardless of whether the pad
        // reports Select, Back or View.
        internal static bool MenuComboHeld
        {
            get
            {
                // Raw first: it keeps working while the game's action set is disabled.
                if (Held(InputControlType.Start)
                    && (Held(InputControlType.Select) || Held(InputControlType.Back)
                        || Held(InputControlType.View) || Held(InputControlType.Minus)))
                {
                    return true;
                }

                InputHandler handler = InputHandler.Instance;
                if (handler != null && handler.inputActions != null)
                {
                    return handler.inputActions.Pause.IsPressed
                        && handler.inputActions.OpenInventory.IsPressed;
                }

                return false;
            }
        }
    }
}
