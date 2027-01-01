using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE INPUT, one object for the program (UWSceneObjects.Input), with its parts: the pointer, the mouse's buttons, the
    /// gamepad and its pointer, the letter grid, the page press, the bindings and their names, what a test run scripts.
    ///
    /// ITSELF THE FACADE OF THE ACTS: the game asks
    /// for an action by its UWAct - Pressed, Held, Released, Performed, Value - instead of reaching into
    /// a UWControls instance's struct fields. A THIN WRAPPER over the actions UWControls builds: the same
    /// Input System actions, bindings and rebinds (UWKeyBindings), the same frame semantics
    /// (WasPressedThisFrame and its kin); nothing is read differently.
    ///
    /// The Player map's acts are read from the player's controls (UWSceneObjects.PlayerControls). The
    /// four UWControls instances stay (each for its reason): UWControlScheme's is the player's, switched
    /// off while the classic options or the debug tools are open (UWHudOptions, UWDebugTools);
    /// DebugFunctions' and UWDebugOverlay's carry the debug keys, which must work while the player's are
    /// off; UWNoclipCamera's lives with the noclip camera, enabled only while it flies. Those three read
    /// their own instance through the overloads that take one.
    /// </summary>
    public sealed class UWInput
    {
        public UWInput(UWSceneObjects scene)
        {
            _scene = scene;
            Pointer = new UWPointer(scene, Script);
            Mouse = new UWMouseButtons(scene, Pointer);
            Pad = new UWGamepad(scene.Settings, Pointer);
            Pages = new UWPageInput(Pointer, Mouse, Pad, Script);
            Names = new UWBindingInfo(this);
            Bindings = new UWKeyBindings(scene, this);
        }

        private readonly UWSceneObjects _scene;

        /// <summary>The Input System's callbacks, once the first scene is loaded (UWProgramStart).</summary>
        public void Start()
        {
            InputSystem.onAfterUpdate += AfterInputUpdate;
            Pad.Start();

            // The sticks' own deadzone is off now, their bindings carry one.
            ApplyKeyBindings();
            Names.Start();
        }

        /// <summary>The game quits, the editor leaves play mode (UWPointerDriver).</summary>
        public void Stop()
        {
            InputSystem.onAfterUpdate -= AfterInputUpdate;
            Pad.Stop();
            Names.Stop();
        }

        /// <summary>What a test run puts in place of the devices.</summary>
        public UWInputScript Script { get; } = new UWInputScript();

        /// <summary>The pointer: where it is, who placed it, the mouse's own buttons and wheel.</summary>
        public UWPointer Pointer { get; }

        /// <summary>The game's two mouse buttons as they are bound, with what holds them.</summary>
        public UWMouseButtons Mouse { get; }

        /// <summary>The gamepad: whether it was used last, its buttons' style and hints.</summary>
        public UWGamepad Pad { get; }

        /// <summary>The gamepad's pointer. There once the first scene is loaded (UWProgramStart).</summary>
        public UWGamepadPointer PadPointer { get; set; }

        /// <summary>The gamepad's letter grid, there with it.</summary>
        public UWLetterGrid Letters { get; set; }

        /// <summary>The characters typed where the system sends none, for the text entries.</summary>
        public UWTypedKeys TypedKeys { get; } = new UWTypedKeys();

        /// <summary>The keys and buttons the player may change: storing and applying them, waiting for a new one.</summary>
        public UWKeyBindings Bindings { get; }

        /// <summary>Which key or button an action has now, what it is called and its picture.</summary>
        public UWBindingInfo Names { get; }

        /// <summary>The press that turns a waiting text's page.</summary>
        public UWPageInput Pages { get; }

        // ------------------------------------------------- The controls and their locks

        /// <summary>All live controls - several scripts keep their own (controls,
        /// noclip, debug), and the key lock while typing must reach all of them.</summary>
        private readonly System.Collections.Generic.List<UWControls> _controls = new System.Collections.Generic.List<UWControls>();

        /// <summary>Called by UWControls only, as it is made.</summary>
        public void Join(UWControls controls)
        {
            _controls.Add(controls);
        }

        /// <summary>Called by UWControls only, as it is disposed.</summary>
        public void Leave(UWControls controls)
        {
            _controls.Remove(controls);
        }

        /// <summary>
        /// Is text being typed right now - mantra, map note, savegame name, input line,
        /// debug input? Then all actions bound to letter and special keys stay silent,
        /// otherwise a typed A would turn the character, and an N would switch to noclip.
        /// Mouse and clicks remain.
        ///
        /// Set as every frame begins (UWInputFrame). Keys that are polled directly outside UWControls
        /// check this value themselves.
        /// </summary>
        public bool IsTextEntryActive { get; private set; }

        /// <summary>The modifiers as they are held right now - our own F-keys want Shift, the
        /// original's want neither Shift nor Alt, Tab ignores Alt (Alt+Tab), and the original's
        /// Ctrl+letter shortcuts are not ours.</summary>
        public bool IsShiftHeld => Keyboard != null && Keyboard.shiftKey.isPressed;

        public bool IsAltHeld => Keyboard != null && Keyboard.altKey.isPressed;

        public bool IsCtrlHeld => Keyboard != null && Keyboard.ctrlKey.isPressed;

        /// <summary>The right Ctrl alone - the modern scheme's Ctrl shortcuts, its left Ctrl sinks.</summary>
        public bool IsRightCtrlHeld => Keyboard != null && Keyboard.rightCtrlKey.isPressed;

        public void SetTextEntryActive(bool active)
        {
            if (IsTextEntryActive == active)
                return;

            IsTextEntryActive = active;

            foreach (UWControls controls in _controls)
                controls.ApplyLocks();
        }

        /// <summary>
        /// THE SHORTCUT MODIFIER IS HELD: the modern right Ctrl
        /// or the classic Ctrl - UWHotkeys.IsShortcutModifierHeld. Meanwhile the player's actions that
        /// share a key with the Ctrl shortcuts (S, R, M, F, D, Q by default: the walk keys, ModernReady,
        /// HoverHeight, ModernLook, the map, the font, the easy steps) stay silent, as the typing lock
        /// silences its own: otherwise right Ctrl+R would open the restore page and ready the weapon, Ctrl+S would save and
        /// walk. Which actions is worked out from their keys when the modifier goes down (a rebind
        /// counts). Only the Player map: the noclip camera's left Ctrl sinks with its own walk keys. Move is
        /// one action for all walk keys, so W and A pause with S and D while the modifier is held; a walk
        /// key still down walks on once it is let go (a value action looks at its keys when switched on).
        ///
        /// Put after every input update (AfterInputUpdate), before any Update reads an action.
        /// </summary>
        public bool IsShortcutModifierHeld { get; private set; }

        public void SetShortcutModifierHeld(bool held)
        {
            if (IsShortcutModifierHeld == held)
                return;

            IsShortcutModifierHeld = held;

            foreach (UWControls controls in _controls)
                controls.ApplyLocks();
        }

        /// <summary>Once an input update has its events in: whether the scheme's shortcut modifier is held
        /// now (on change only the actions are switched).</summary>
        private void AfterInputUpdate()
        {
            if (!UnityEngine.Application.isPlaying)
                return;

            SetShortcutModifierHeld(UWHotkeys.IsShortcutModifierHeld(_scene.IsModernScheme, HeldMods));
        }

        /// <summary>Any live instance - for reading the built-in binding of an action
        /// (UWKeyBindings).</summary>
        public UWControls AnyControls => _controls.Count > 0 ? _controls[0] : null;

        /// <summary>Puts changed keys onto every live instance.</summary>
        public void ApplyKeyBindings()
        {
            foreach (UWControls controls in _controls)
                Bindings.ApplyTo(controls);
        }

        /// <summary>The keys that hang on the game and the scheme in force, on every live instance
        /// (UWKeyBindings.ApplySchemeKeys; the scheme changed or the start chose its game).</summary>
        public void ApplySchemeKeys()
        {
            foreach (UWControls controls in _controls)
                Bindings.ApplySchemeKeys(controls, _scene.IsModernScheme);
        }

        /// <summary>The modifiers held now, for every site and for the shortcut modifier's rule.</summary>
        public UWHotkeyMods HeldMods
        {
            get
            {
                UWHotkeyMods mods = UWHotkeyMods.None;

                if (IsShiftHeld)
                    mods |= UWHotkeyMods.Shift;

                if (IsAltHeld)
                    mods |= UWHotkeyMods.Alt;

                if (IsCtrlHeld)
                    mods |= UWHotkeyMods.Ctrl;

                if (IsRightCtrlHeld)
                    mods |= UWHotkeyMods.RightCtrl;

                return mods;
            }
        }

        // ------------------------------------------------- The devices

        // THE DEVICE FACADE: the menus, prompts, screens and the game's input
        // ask here for the keyboard and the pad instead of Unity's Keyboard.current and Gamepad.current, and the pointer's
        // owner (UWPointer) for the mouse. The same devices and the same keys - a thin door, no rebinding. Reading Unity's
        // devices is left to this file, UWPointer, the nine wrappers (UWMouseButtons, UWGamepad, UWInputFrame,
        // UWTextEntry, UWTypedKeys, UWPageInput, UWKitKeyNav, UWPadEntryStepper, UWLetterGrid) and the two debug tools
        // (UWDebugTools, UWCinematicCamera); the self-check's device lint (DeviceReads) holds that. Shift, Alt and Ctrl are
        // IsShiftHeld and its kin below.

        /// <summary>The keyboard, null without one.</summary>
        public Keyboard Keyboard => UnityEngine.InputSystem.Keyboard.current;

        /// <summary>The gamepad, null without one.</summary>
        public Gamepad PadDevice => Gamepad.current;

        public bool HasKeyboard => UnityEngine.InputSystem.Keyboard.current != null;

        public bool HasPad => Gamepad.current != null;

        /// <summary>Any key of the keyboard went down this frame (anyKey; no mouse and no pad).</summary>
        public bool AnyKeyPressed
        {
            get
            {
                Keyboard keyboard = UnityEngine.InputSystem.Keyboard.current;

                return keyboard != null && keyboard.anyKey.wasPressedThisFrame;
            }
        }

        /// <summary>Any key of the keyboard is down.</summary>
        public bool AnyKeyHeld
        {
            get
            {
                Keyboard keyboard = UnityEngine.InputSystem.Keyboard.current;

                return keyboard != null && keyboard.anyKey.isPressed;
            }
        }

        /// <summary>
        /// THE INPUT CONTEXTS IN FORCE NOW (UWInputContext; what each does is UWInputContexts'): the world
        /// at the bottom; UiModal and Conversation from the control scheme's holds (UWControlScheme.
        /// HeldContexts); TextEntry while the typing lock holds (IsTextEntryActive, which
        /// UWInputFrame puts as the frame begins and the bags' menu and split box at once);
        /// ScreenMenu over the main menu and the character creation; Cutscene while a sequence plays or
        /// ended in this frame; PadPointer while the pad's pointer has its buttons (PadPointerContext).
        /// Asked anew each time, as the tests it replaces were.
        /// </summary>
        public UWInputContext Contexts
        {
            get
            {
                UWControlScheme scheme = _scene.Scheme;
                UWInputContext set = scheme != null ? scheme.HeldContexts : UWInputContext.World;

                if (IsTextEntryActive)
                    set |= UWInputContext.TextEntry;

                if (_scene.IsScreenMenuOpen)
                    set |= UWInputContext.ScreenMenu;

                if (_scene.IntroPlayer != null && _scene.IntroPlayer.HoldsKeys)
                    set |= UWInputContext.Cutscene;

                return set | PadPointerContext;
            }
        }

        /// <summary>The PadPointer context alone: the pad's pointer has its buttons
        /// (UWGamepadPointer.ClicksActive, decided once a frame before every other script; the rule is
        /// UWPressOwners.PadPointerContext).</summary>
        public UWInputContext PadPointerContext => PadPointer.ClicksActive ? UWInputContext.PadPointer : UWInputContext.None;

        /// <summary>
        /// THE PAD'S POINTER TAKES THIS PRESS of an action: the PadPointer context holds, the press comes from the pad,
        /// and its control is one of the pointer's buttons (PadClick, PadContext as bound) - the action leaves it to the
        /// pointer (UWInputContexts.PadPointerTakes).
        /// </summary>
        public bool PadPointerTakes(InputAction action)
        {
            if (action == null)
                return false;

            bool fromPad = UWGamepad.IsFromGamepad(action);

            return UWInputContexts.PadPointerTakes(UWInputContext.World | PadPointerContext, fromPad,
                fromPad && PadPointer.IsPointerButton(action.activeControl));
        }

        /// <summary>Whether a context is in force now.</summary>
        public bool In(UWInputContext context)
        {
            return (Contexts & context) != 0;
        }

        /// <summary>The player's action of an act, null without controls.</summary>
        public InputAction Action(UWAct act)
        {
            return Action(_scene.PlayerControls, act);
        }

        /// <summary>An instance's action of an act, null without the instance.</summary>
        public InputAction Action(UWControls controls, UWAct act)
        {
            return controls != null ? controls[act] : null;
        }

        /// <summary>Pressed in this frame (InputAction.WasPressedThisFrame).</summary>
        public bool Pressed(UWAct act)
        {
            return Pressed(_scene.PlayerControls, act);
        }

        public bool Pressed(UWControls controls, UWAct act)
        {
            InputAction action = Action(controls, act);

            return action != null && action.WasPressedThisFrame();
        }

        private readonly UWPressHold _pressHold = new UWPressHold();

        /// <summary>
        /// A CONTEXT CHANGE TOOK THIS PRESS: the
        /// right button that freed or locked the modern pointer (UWModernPointer.Tick) uses nothing else in
        /// that frame - the press is held for the rest of it (UWPressHold); its readers ask PressedUnheld.
        /// </summary>
        public void HoldPress(UWAct act)
        {
            _pressHold.Hold(act, UnityEngine.Time.frameCount);
        }

        /// <summary>Pressed in this frame, and not held by a context change (HoldPress).</summary>
        public bool PressedUnheld(UWControls controls, UWAct act)
        {
            return Pressed(controls, act) && !_pressHold.Holds(act, UnityEngine.Time.frameCount);
        }

        /// <summary>Performed in this frame (InputAction.WasPerformedThisFrame) - for an action with an
        /// interaction, such as the pad's View button tapped for the map and held for the help.</summary>
        public bool Performed(UWAct act)
        {
            return Performed(_scene.PlayerControls, act);
        }

        public bool Performed(UWControls controls, UWAct act)
        {
            InputAction action = Action(controls, act);

            return action != null && action.WasPerformedThisFrame();
        }

        /// <summary>Released in this frame (InputAction.WasReleasedThisFrame).</summary>
        public bool Released(UWAct act)
        {
            return Released(_scene.PlayerControls, act);
        }

        public bool Released(UWControls controls, UWAct act)
        {
            InputAction action = Action(controls, act);

            return action != null && action.WasReleasedThisFrame();
        }

        /// <summary>Held down now (InputAction.IsPressed).</summary>
        public bool Held(UWAct act)
        {
            return Held(_scene.PlayerControls, act);
        }

        public bool Held(UWControls controls, UWAct act)
        {
            InputAction action = Action(controls, act);

            return action != null && action.IsPressed();
        }

        /// <summary>
        /// THE PAD'S BUTTON OF AN ACT'S GAMEPAD BINDING, as it is in force (a rebind included,
        /// Names.PadPath; builtIn where none is known), pressed this frame - read on the pad
        /// itself, not through the action. For the places that read the
        /// pad's buttons by their place (the count prompt, the split box, the classic yes/no,
        /// the screens before the game): they follow a rebind of that binding, and still work where the
        /// player's actions are off (the typing lock leaves the pad's actions on, the classic options'
        /// panel switches every action off) or not yet there.
        /// </summary>
        public bool PadPressed(UWAct act, int binding, string builtIn)
        {
            Gamepad pad = Gamepad.current;

            if (pad == null)
                return false;

            string path = Names.PadPath(UWActionTable.NameOf(act), binding) ?? builtIn;

            if (string.IsNullOrEmpty(path) || !path.StartsWith(GamepadPrefix))
                return false;

            ButtonControl button = pad.TryGetChildControl(path.Substring(GamepadPrefix.Length)) as ButtonControl;

            return button != null && button.wasPressedThisFrame;
        }

        private const string GamepadPrefix = "<Gamepad>/";

        /// <summary>The value now (InputAction.ReadValue) - an axis as float, a stick or the walk keys as
        /// a Vector2; the default without controls.</summary>
        public T Value<T>(UWAct act) where T : struct
        {
            return Value<T>(_scene.PlayerControls, act);
        }

        public T Value<T>(UWControls controls, UWAct act) where T : struct
        {
            InputAction action = Action(controls, act);

            return action != null ? action.ReadValue<T>() : default(T);
        }
    }
}
