using System.Collections;
using UnityEngine;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE RUN'S OWN KEYBOARD: a keyboard device the run adds to the Input System and presses through it, so the menus and
    /// the creation read their keys the way they read a player's (Keyboard.current, wasPressedThisFrame, the text events).
    /// The run goes minimized, without the focus, where the Input System turns a keyboard off.
    /// ONLY THIS KEYBOARD RUNS IN THE BACKGROUND: its own layout, a keyboard marked runInBackground, which the Input
    /// System's default (ResetAndDisableNonBackgroundDevices) leaves on without the focus. BackgroundBehavior.IgnoreFocus
    /// would count the game as focused for every device (InputManager's gameShouldGetInputRegardlessOfFocus) and turn none
    /// off, so the player's mouse and keyboard would reach the run - and a click elsewhere ends the use-on wait. The use
    /// step checks that the system's devices are off (BackgroundDevicesOn).
    /// </summary>
    internal sealed class UWSmokeKeyboard
    {
        private UnityEngine.InputSystem.Keyboard _device;

        private const string KeysLayout = "UWSmokeKeyboard";

        private bool _isLayoutKnown;

        /// <summary>The presses the keyboard did not hold and that were queued again (the report's head).</summary>
        public int PressesRepeated { get; private set; }

        internal UnityEngine.InputSystem.Keyboard Device()
        {
            if (_device == null || !_device.added)
            {
                if (!_isLayoutKnown)
                {
                    UnityEngine.InputSystem.InputSystem.RegisterLayout(
                        "{ \"name\": \"" + KeysLayout + "\", \"extend\": \"Keyboard\", \"runInBackground\": \"enabled\" }");
                    _isLayoutKnown = true;
                }

                _device = (UnityEngine.InputSystem.Keyboard)UnityEngine.InputSystem.InputSystem.AddDevice(KeysLayout);
            }

            if (!_device.enabled)
                UnityEngine.InputSystem.InputSystem.EnableDevice(_device);

            _device.MakeCurrent();

            return _device;
        }

        /// <summary>The system's own devices (not this run's keyboard, not the game's pad mouse) left on while the run has no
        /// focus, by name; empty when none is, or when the run has the focus (a player who clicked its window).</summary>
        internal string BackgroundDevicesOn()
        {
            if (Application.isFocused)
                return string.Empty;

            System.Text.StringBuilder on = new System.Text.StringBuilder();

            foreach (UnityEngine.InputSystem.InputDevice device in UnityEngine.InputSystem.InputSystem.devices)
            {
                if (device.native && device.enabled && !device.canRunInBackground
                    && (device is UnityEngine.InputSystem.Pointer || device is UnityEngine.InputSystem.Keyboard))
                    on.Append(on.Length > 0 ? ", " : string.Empty).Append(device.name);
            }

            return on.ToString();
        }

        /// <summary>
        /// One key down for a frame, then up: the frame after the press reads it as pressed this frame. A press the keyboard
        /// does not hold in that frame (its state reset between the event and the frame, the way the Input System resets a
        /// device on a change of the focus) is queued again, up to three times (PressesRepeated). Checked after the frame's
        /// updates, where the game has read its keys: down then means the game saw the press.
        /// </summary>
        internal IEnumerator Press(UnityEngine.InputSystem.Key key)
        {
            UnityEngine.InputSystem.Keyboard keys = Device();

            for (int attempt = 0; ; attempt++)
            {
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keys, new UnityEngine.InputSystem.LowLevel.KeyboardState(key));
                yield return null;

                if (keys[key].isPressed || attempt >= 3)
                    break;

                PressesRepeated++;
                keys = Device();
            }

            UnityEngine.InputSystem.InputSystem.QueueStateEvent(keys, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            yield return null;
            yield return null;
        }

        /// <summary>A key pressed with others held since the frame before, as a player's hand does.</summary>
        internal IEnumerator Chord(UnityEngine.InputSystem.Key key, params UnityEngine.InputSystem.Key[] held)
        {
            UnityEngine.InputSystem.Key[] all = new UnityEngine.InputSystem.Key[held.Length + 1];

            held.CopyTo(all, 0);
            all[held.Length] = key;

            UnityEngine.InputSystem.InputSystem.QueueStateEvent(Device(), new UnityEngine.InputSystem.LowLevel.KeyboardState(held));
            yield return null;

            UnityEngine.InputSystem.InputSystem.QueueStateEvent(Device(), new UnityEngine.InputSystem.LowLevel.KeyboardState(all));
            yield return null;

            UnityEngine.InputSystem.InputSystem.QueueStateEvent(Device(), new UnityEngine.InputSystem.LowLevel.KeyboardState());
            yield return null;
            yield return null;
        }

        /// <summary>Typed text, a character a frame, as the text events bring a player's typing.</summary>
        internal IEnumerator Type(string text)
        {
            foreach (char letter in text)
            {
                UnityEngine.InputSystem.InputSystem.QueueTextEvent(Device(), letter);
                yield return null;
            }

            yield return null;
        }
    }
}
