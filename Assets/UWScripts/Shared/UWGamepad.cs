using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE GAMEPAD (tested with an Xbox controller). Stage 1 plays in the world
    /// in the modern scheme, the bindings in UWControls (Xbox names):
    ///
    ///   left stick walk and strafe (analog), right stick look, A use (held: use directly), X look,
    ///   B close what is open (bags, panels, the menu, a waiting spell; UWInputLayers), Y jump,
    ///   d-pad down tapped the character panel with
    ///   the bags (the bags alone while the panel is pinned), held every carried bag, View tapped the
    ///   map, held the help, RT draws the weapon and strikes (held charges), L3 draws
    ///   or puts it away, LT tapped casts what lies in the hollow, held opens the rune panel, LB and RB
    ///   pick a slot of the action bar, up on the d-pad uses it, down the map, left and right sink and
    ///   rise while flying, Start the menu, View the help.
    ///
    /// Stage 2, the pointer on the right stick, is UWGamepadPointer, the letter grid for typing
    /// UWLetterGrid; stage 3 brings the hints - with the button names
    /// chosen in the menu, never detected (a PlayStation controller often reports as an
    /// Xbox one through Steam or DS4Windows).
    /// </summary>
    public sealed class UWGamepad
    {
        private readonly UWUserSettings _settings;

        private readonly UWPointer _pointer;

        public UWGamepad(UWUserSettings settings, UWPointer pointer)
        {
            _settings = settings;
            _pointer = pointer;
        }

        /// <summary>Which names the buttons get on screen (UWUserSettings.GamepadButtonStyle).</summary>
        public enum ButtonStyleEnum
        {
            Xbox,
            PlayStation,
            Nintendo,

            /// <summary>The Steam Deck: Xbox's places, the Deck's printed
            /// marks - A B X Y in one colour, L1 R1 L2 R2, L3 R3. Steam Input hands the game an Xbox pad.</summary>
            SteamDeck
        }

        public ButtonStyleEnum ButtonStyle => (ButtonStyleEnum)Mathf.Clamp(_settings.GamepadButtonStyle, 0, (int)ButtonStyleEnum.SteamDeck);

        // The buttons' names per style and the controls by place: UWBindingInfo.ButtonName.

        /// <summary>The last action came from a gamepad - the action bar shows its chosen slot only
        /// then. Any mouse or keyboard action turns it off again.</summary>
        public bool IsActive { get; private set; }

        /// <summary>The buttons' hints show now: the pad was used last and they are switched on.</summary>
        public bool ShowsHints => IsActive && _settings.GamepadButtonHints;

        // CALLED AFTER THE SCENE LOAD (UWProgramStart): the Input System clears its global action callbacks at BeforeSceneLoad
        // in a player (InputActionState.InitializeGlobalActionState), so a hook made earlier would be gone
        // and the action bar's ring would never show.
        public void Start()
        {
            IsActive = false;
            InputSystem.onActionChange += OnActionChange;

            // THE STICKS' OWN DEADZONE OFF: every stick control applies the settings' deadzone (0.125 to
            // 0.925) before any binding sees it, so a smaller one per stick could not be set. The
            // bindings carry their own instead (UWKeyBindings.ApplyStickSwap). A
            // copy of the settings, so the editor's asset is not touched.
            InputSettings settings = Object.Instantiate(InputSystem.settings);
            settings.defaultDeadzoneMin = 0f;
            settings.defaultDeadzoneMax = 1f;
            InputSystem.settings = settings;
        }

        /// <summary>The two sticks have traded places (the Controls window).</summary>
        public bool SwapsSticks => _settings.GamepadSwapSticks;

        public void Stop()
        {
            InputSystem.onActionChange -= OnActionChange;
        }

        private void OnActionChange(object source, InputActionChange change)
        {
            if (change != InputActionChange.ActionPerformed || !(source is InputAction action))
                return;

            InputControl control = action.activeControl;

            if (control == null)
                return;

            // A SYSTEM SHORTCUT is not the player taking up the keyboard (Win+Shift+S for a
            // screenshot would switch to keyboard and mouse).
            if (control.device is Keyboard && IsSystemShortcut)
                return;

            // The pad's own pointer clicks its own mouse (UWPointer.PadButton) and moves
            // the system pointer in the menus (UWGamepadPointer): that is not the player taking up the mouse.
            if (_pointer.IsPadMouse(control.device))
                return;

            if (control.device is Mouse && Time.unscaledTime < _mouseIgnoredUntil)
                return;

            // NOR WHERE THE PAD PUT THE POINTER, however late Windows reports the warp (the bar's pale
            // ring would flicker in the game menu) - the real mouse has to move
            // away from there to count.
            if (control.device is Mouse mouse && _pointer.PadPlaced
                && (mouse.position.ReadValue() - _pointer.PadPosition).sqrMagnitude < 9f)
                return;

            IsActive = control.device is Gamepad;
        }

        private float _mouseIgnoredUntil;

        /// <summary>The Windows key is held or was just pressed, or Print - a system shortcut such as
        /// Win+Shift+S for a screenshot, whose keys mean nothing to the game here.</summary>
        public bool IsSystemShortcut
        {
            get
            {
                Keyboard keyboard = Keyboard.current;

                return keyboard != null && (keyboard.leftMetaKey.isPressed || keyboard.rightMetaKey.isPressed
                    || keyboard.leftMetaKey.wasReleasedThisFrame || keyboard.rightMetaKey.wasReleasedThisFrame
                    || keyboard.printScreenKey.wasPressedThisFrame);
            }
        }

        /// <summary>The gamepad's pointer moved the system pointer just now (a warp in the menus,
        /// UWPointer.MoveTo; its presses are its own mouse's).</summary>
        public void NoteSyntheticMouse()
        {
            _mouseIgnoredUntil = Time.unscaledTime + 0.3f;
        }

        /// <summary>
        /// A gamepad button pressed this frame - for what waits for "any key" (a window picture, the
        /// next page of a long text, a conversation's text, the intro). With sticks a stick pushed out
        /// counts too. Whether one of them owns the press, so that the pad's pointer does not click with
        /// it as well, UWInputLayers decides.
        /// </summary>
        public bool AnyPressed(bool sticks)
        {
            Gamepad pad = Gamepad.current;

            if (pad == null)
                return false;

            if (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame
                || pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame
                || pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame
                || pad.leftTrigger.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame
                || pad.leftStickButton.wasPressedThisFrame || pad.rightStickButton.wasPressedThisFrame
                || pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame
                || pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame
                || pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame)
                return true;

            return sticks && (StickPushed(pad.leftStick) || StickPushed(pad.rightStick));
        }

        private static bool StickPushed(UnityEngine.InputSystem.Controls.StickControl stick)
        {
            return stick.up.wasPressedThisFrame || stick.down.wasPressedThisFrame
                || stick.left.wasPressedThisFrame || stick.right.wasPressedThisFrame;
        }

        /// <summary>Whether an action's current press comes from a gamepad.</summary>
        public static bool IsFromGamepad(InputAction action)
        {
            return action != null && action.activeControl != null && action.activeControl.device is Gamepad;
        }
    }
}
