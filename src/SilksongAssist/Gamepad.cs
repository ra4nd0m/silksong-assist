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
    }
}
