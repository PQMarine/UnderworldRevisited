using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// All input action maps of the game: Player (movement/look/interaction),
    /// Noclip (free debug camera) and Debug (developer tools).
    ///
    /// Builds the actions directly in C# instead of via a generated .inputactions asset.
    /// Reason: the code generation of the Input System importer runs via an
    /// AssetPostprocessor that, on the very first editor start after package installation, did not
    /// reliably finish before script compilation (no asset, no generated
    /// wrapper class, compile errors) - reproducible even after a clean
    /// Library rebuild. The code path is independent of the asset import and needs no
    /// second attempt.
    /// </summary>
    public class UWControls : System.IDisposable
    {
        public readonly struct PlayerActions
        {
            public readonly InputAction Move;
            public readonly InputAction Look;
            public readonly InputAction LookStick;
            public readonly InputAction CursorDrag;
            public readonly InputAction Interact;
            public readonly InputAction ToggleScheme;
            public readonly InputAction ToggleInventory;

            /// <summary>Height while hovering and flying: E up, Q down - as in the
            /// original.</summary>
            public readonly InputAction HoverHeight;

            /// <summary>Turning via the keyboard: A left, D right. Only in the original scheme -
            /// in the modern one the mouse turns, and there A/D stays strafing.</summary>
            public readonly InputAction Turn;

            /// <summary>Strafing via the keyboard, on the two keys next to the X.
            /// Likewise only in the original scheme.</summary>
            public readonly InputAction Strafe;

            /// <summary>Jumping: J as in the original, plus the space bar.</summary>
            public readonly InputAction Jump;

            /// <summary>Classic scheme: look one step down (1), straight (2), one
            /// step up (3) - as in the original.</summary>
            public readonly InputAction LookDown;

            public readonly InputAction LookReset;

            public readonly InputAction LookUp;

            /// <summary>The overview map, if the character carries one - our own key, the original
            /// has none.</summary>
            public readonly InputAction ToggleMap;

            /// <summary>Between the original font and a modern one (see UWTextLabel).</summary>
            public readonly InputAction ToggleFont;

            /// <summary>The help window beside the picture (UWHelpWindow) - our own key, Tab (F1 to F10 are
            /// the original's); ignored while Alt is held, so
            /// Alt+Tab to another program does not open it.</summary>
            public readonly InputAction ToggleHelp;

            /// <summary>THE ORIGINAL'S FUNCTION KEYS (key table of InitPlayerAndRegisterKeys):
            /// F1 to F6 the command icons - bound here in the first game's order: options, talk, get, look, fight,
            /// use; the second game's is its own (UWCommandKeys, UWKeyBindings.BuiltInPath) -, F7 turns the panel, F8 casts the runes on the shelf, F9 uses the track skill,
            /// F10 makes camp. Ignored with Shift, which our own F-keys take, and with
            /// Alt (Alt+F4) and Ctrl (the original's option shortcuts).</summary>
            public readonly InputAction KeyOptions;
            public readonly InputAction KeyTalk;
            public readonly InputAction KeyGet;
            public readonly InputAction KeyLook;
            public readonly InputAction KeyFight;
            public readonly InputAction KeyUse;
            public readonly InputAction KeyPanel;
            public readonly InputAction KeyCast;
            public readonly InputAction KeyTrack;
            public readonly InputAction KeyCamp;

            /// <summary>The letters of the original's Ctrl shortcuts - S, R, M, F, D, Q, bound by
            /// the character as the font and map keys are; UWGameUI takes them only with Ctrl held
            /// (UWHudOptions.ChooseByShortcut). Not in the menu bar: they are the original's.</summary>
            public readonly InputAction OptSave;
            public readonly InputAction OptRestore;
            public readonly InputAction OptMusic;
            public readonly InputAction OptSound;
            public readonly InputAction OptDetail;
            public readonly InputAction OptQuit;

            /// <summary>
            /// The easy movement on the same WASD keys, held together with SHIFT (the classic scheme)
            /// or EasyModifier (the modern one, Left Alt) - one step forward, one back, one turn of
            /// 45 degrees each way (UWEasyMovement). The modifier is asked for in UWPlayerInput, not
            /// bound here, so that the actions stay ordinary buttons. W may step off a ledge, X is the
            /// same step without it. FOUR OF THEM FOLLOW THE WALK AND TURN KEYS:
            /// UWKeyBindings.ApplyEasySteps puts the walk's or the turn's key in force on
            /// them as an override, per scheme (UWEasyMovement.FollowedKeys); X keeps its own.
            /// </summary>
            public readonly InputAction EasyForward;

            public readonly InputAction EasyWalkForward;

            public readonly InputAction EasyBack;

            public readonly InputAction EasyTurnLeft;

            public readonly InputAction EasyTurnRight;

            /// <summary>THE MODERN SCHEME'S OWN KEYS: E does what fits
            /// the thing under the crosshair - talk, use, pick up -, R draws or puts away the weapon
            /// (the left button draws it too), Space and the left Ctrl rise and sink while flying (E is taken), and
            /// Escape opens the game menu. Read only in the modern scheme.</summary>
            public readonly InputAction ModernUse;

            public readonly InputAction ModernReady;

            /// <summary>THE MODERN SCHEME'S SLOW WALK: held, or pressed once with
            /// UWUserSettings.WalkSlowToggle, the walk keys go at the original's S value
            /// (UWPlayerMotion.WalkSlow) instead of the run. Left Shift by default, as in shooters
            /// that run by default; the classic scheme keeps Shift for the
            /// easy movement, as the original.</summary>
            public readonly InputAction WalkSlow;

            /// <summary>The modern scheme's easy-movement modifier (Left Alt - Shift
            /// walks there); the classic scheme asks for Shift itself (UWPlayerInput.ReadEasyMovement).</summary>
            public readonly InputAction EasyModifier;

            public readonly InputAction ModernHover;

            public readonly InputAction Menu;

            /// <summary>B: the modern scheme's bag windows (UWModernBags); C (ToggleInventory) is its character panel.
            /// The debug brightness is on F11.</summary>
            public readonly InputAction ModernBags;

            /// <summary>Q: look at the crosshair's target in the modern scheme (the right button switches
            /// the pointer there, UWModernPointer). In the original scheme Q sinks while flying.</summary>
            public readonly InputAction ModernLook;

            /// <summary>The key left of X (Y on a German keyboard, Z on an English one - bound by its
            /// place, not its letter): the modern rune panel (UWModernRunePanel).</summary>
            public readonly InputAction ModernRunes;

            /// <summary>The modern scheme's turn keys: unbound by default. Bound, they
            /// turn the view smoothly at a fixed rate, the pointer locked or free (UWPlayerLook, the mouse's and the stick's
            /// way). A and D stay the side steps, Alt with them the eighth turns.</summary>
            public readonly InputAction ModernTurn;

            /// <summary>G: casts the runes on the shelf in the modern scheme (UWModernRunePanel through IUWModernMagic.CastShelf,
            /// as a click on the hollow), the rune panel open or closed. F8 is the classic scheme's.</summary>
            public readonly InputAction ModernCast;

            /// <summary>H: hides the modern interface and the weapon, and shows it again (UWInterfaceHide).
            /// Bound by its letter, as B and Q are.</summary>
            public readonly InputAction ModernHideUi;

            /// <summary>1 to 9 and 0: the modern scheme's action bar (UWModernActionBar). In the
            /// original scheme 1 to 3 look down, straight and up - read only there.</summary>
            public readonly InputAction[] ModernSlots;

            /// <summary>The modern scheme's weapon button: the left mouse button and the gamepad's
            /// right trigger (UWGamepad) - CursorDrag stays the mouse's for the windows.</summary>
            public readonly InputAction ModernAttack;

            /// <summary>The gamepad's B (UWGamepad): closes what is open.</summary>
            public readonly InputAction PadBack;

            /// <summary>The gamepad's Y: jumps.</summary>
            public readonly InputAction PadJump;

            /// <summary>The gamepad's left trigger: tapped casts the hollow, held the rune panel.</summary>
            public readonly InputAction PadCast;

            /// <summary>The gamepad's shoulders pick a slot of the action bar, up on the d-pad uses it.</summary>
            public readonly InputAction PadSlotPrevious;

            public readonly InputAction PadSlotNext;

            public readonly InputAction PadSlotUse;

            /// <summary>THE GAMEPAD'S POINTER (UWGamepadPointer): R3 switches it, A clicks, X is the right
            /// button (the wheel is the walk stick over a window, UWGamepadPointer) - read only while it drives.</summary>
            public readonly InputAction PadPointer;

            public readonly InputAction PadClick;

            public readonly InputAction PadContext;

            internal PlayerActions(InputActionMap map)
            {
                Move = map["Move"];
                Look = map["Look"];
                LookStick = map["LookStick"];
                CursorDrag = map["CursorDrag"];
                Interact = map["Interact"];
                ToggleScheme = map["ToggleScheme"];
                ToggleInventory = map["ToggleInventory"];
                HoverHeight = map["HoverHeight"];
                Turn = map["Turn"];
                Strafe = map["Strafe"];
                Jump = map["Jump"];
                LookDown = map["LookDown"];
                LookReset = map["LookReset"];
                LookUp = map["LookUp"];
                ToggleMap = map["ToggleMap"];
                ToggleFont = map["ToggleFont"];
                ToggleHelp = map["ToggleHelp"];
                KeyOptions = map["KeyOptions"];
                KeyTalk = map["KeyTalk"];
                KeyGet = map["KeyGet"];
                KeyLook = map["KeyLook"];
                KeyFight = map["KeyFight"];
                KeyUse = map["KeyUse"];
                KeyPanel = map["KeyPanel"];
                KeyCast = map["KeyCast"];
                KeyTrack = map["KeyTrack"];
                KeyCamp = map["KeyCamp"];
                OptSave = map["OptSave"];
                OptRestore = map["OptRestore"];
                OptMusic = map["OptMusic"];
                OptSound = map["OptSound"];
                OptDetail = map["OptDetail"];
                OptQuit = map["OptQuit"];
                EasyForward = map["EasyForward"];
                EasyWalkForward = map["EasyWalkForward"];
                EasyBack = map["EasyBack"];
                EasyTurnLeft = map["EasyTurnLeft"];
                EasyTurnRight = map["EasyTurnRight"];
                ModernUse = map["ModernUse"];
                ModernReady = map["ModernReady"];
                WalkSlow = map["WalkSlow"];
                EasyModifier = map["EasyModifier"];
                ModernHover = map["ModernHover"];
                Menu = map["Menu"];
                ModernBags = map["ModernBags"];
                ModernLook = map["ModernLook"];
                ModernRunes = map["ModernRunes"];
                ModernTurn = map["ModernTurn"];
                ModernCast = map["ModernCast"];
                ModernHideUi = map["ModernHideUi"];
                ModernAttack = map["ModernAttack"];
                PadBack = map["PadBack"];
                PadJump = map["PadJump"];
                PadCast = map["PadCast"];
                PadSlotPrevious = map["PadSlotPrevious"];
                PadSlotNext = map["PadSlotNext"];
                PadSlotUse = map["PadSlotUse"];
                PadPointer = map["PadPointer"];
                PadClick = map["PadClick"];
                PadContext = map["PadContext"];

                ModernSlots = new InputAction[ModernSlotCount];

                for (int slot = 0; slot < ModernSlotCount; slot++)
                    ModernSlots[slot] = map["ModernSlot" + (slot + 1)];
            }
        }

        public readonly struct NoclipActions
        {
            public readonly InputAction Move;
            public readonly InputAction Look;
            public readonly InputAction Up;
            public readonly InputAction Down;
            public readonly InputAction Sprint;

            internal NoclipActions(InputActionMap map)
            {
                Move = map["Move"];
                Look = map["Look"];
                Up = map["Up"];
                Down = map["Down"];
                Sprint = map["Sprint"];
            }
        }

        public readonly struct DebugActions
        {
            public readonly InputAction ToggleOverlay;
            public readonly InputAction ToggleSpectator;
            public readonly InputAction NextLevel;
            public readonly InputAction PrevLevel;
            public readonly InputAction ToggleBrightness;
            public readonly InputAction DumpShaderGlobals;
            public readonly InputAction ForceCast;

            internal DebugActions(InputActionMap map)
            {
                DumpShaderGlobals = map["DumpShaderGlobals"];
                ForceCast = map["ForceCast"];
                ToggleOverlay = map["ToggleOverlay"];
                ToggleSpectator = map["ToggleSpectator"];
                NextLevel = map["NextLevel"];
                PrevLevel = map["PrevLevel"];
                ToggleBrightness = map["ToggleBrightness"];
            }
        }

        // Mouse deltas come raw in pixels per frame; this scaling brings them to the
        // order of magnitude the Input Manager delivered at Sensitivity 0.1, so that the
        // tuned _sensitivityX/Y values in UWPlayerLook/UWNoclipCamera still
        // fit.
        private const string MouseDeltaScale = "scaleVector2(x=0.1,y=0.1)";

        private readonly InputActionMap _playerMap;
        private readonly InputActionMap _noclipMap;
        private readonly InputActionMap _debugMap;

        private readonly UWSceneObjects _scene;

        private readonly UWInput _input;

        private bool _enabled;

        /// <summary>The actions the shortcut modifier switched off in this instance, to switch on again.</summary>
        private readonly bool[] _shortcutSilenced = new bool[UWActionTable.Count];

        /// <summary>
        /// The two locks onto the actions. The actions that stay silent while typing: everything tied to
        /// the keyboard - the TextEntry input context's (UWInputContexts.SilencedWhileTyping, checked by
        /// UWInputLockCheck). The debug
        /// map lies entirely on keys. And while the shortcut modifier is held, the Player map's actions on
        /// the shortcuts' keys. An action neither lock touches is left as it is.
        /// </summary>
        public void ApplyLocks()
        {
            if (!_enabled)
                return;

            bool[] keyed = _input.IsShortcutModifierHeld ? ShortcutKeyed() : null;

            for (int act = 0; act < UWActionTable.Count; act++)
            {
                bool typing = UWInputContexts.SilencedWhileTyping((UWAct)act);
                bool shortcut = keyed != null && keyed[act];

                if (!typing && !shortcut && !_shortcutSilenced[act])
                    continue;

                _shortcutSilenced[act] = shortcut;

                if ((_input.IsTextEntryActive && typing) || shortcut)
                    _acts[act].Disable();
                else
                    _acts[act].Enable();
            }
        }

        /// <summary>The Player map's actions with a key of the scheme's Ctrl shortcuts (their own acts not
        /// counted), by the controls the bindings resolve to now.</summary>
        private bool[] ShortcutKeyed()
        {
            bool[] keyed = new bool[UWActionTable.Count];
            System.Collections.Generic.List<UWAct> shortcuts = UWHotkeys.ShortcutActs(_scene.IsModernScheme);
            System.Collections.Generic.HashSet<InputControl> keys = new System.Collections.Generic.HashSet<InputControl>();

            foreach (UWAct shortcut in shortcuts)
            {
                foreach (InputControl control in _acts[(int)shortcut].controls)
                {
                    if (control.device is Keyboard)
                        keys.Add(control);
                }
            }

            for (int act = 0; act < (int)UWActionTable.FirstNoclip; act++)
            {
                if (shortcuts.Contains((UWAct)act))
                    continue;

                foreach (InputControl control in _acts[act].controls)
                {
                    if (keys.Contains(control))
                    {
                        keyed[act] = true;
                        break;
                    }
                }
            }

            return keyed;
        }

        /// <summary>The slots of the modern action bar, on the keys 1 to 0.</summary>
        public const int ModernSlotCount = 10;

        public PlayerActions Player { get; }
        public NoclipActions Noclip { get; }
        public DebugActions Debug { get; }

        /// <summary>Every action by its UWAct, found once by the map and
        /// name UWActionTable gives - the strings the maps are built with here.</summary>
        private readonly InputAction[] _acts = new InputAction[UWActionTable.Count];

        /// <summary>An action by its UWAct - what UWInput reads.</summary>
        public InputAction this[UWAct act] => _acts[(int)act];

        public UWControls(UWSceneObjects scene)
        {
            _scene = scene;
            _input = scene.Input;

            _playerMap = BuildPlayerMap();
            _noclipMap = BuildNoclipMap();
            _debugMap = BuildDebugMap();

            Player = new PlayerActions(_playerMap);
            Noclip = new NoclipActions(_noclipMap);
            Debug = new DebugActions(_debugMap);

            // The table and the maps must agree action for action (the self-check holds the table against
            // the maps as recorded, UWInputLockCheck); a gap shows here at once.
            for (int actIndex = 0; actIndex < UWActionTable.Count; actIndex++)
            {
                UWAct act = (UWAct)actIndex;

                _acts[actIndex] = FindAction(UWActionTable.MapOf(act), UWActionTable.NameOf(act));

                if (_acts[actIndex] == null)
                    UnityEngine.Debug.LogError("UWControls: no action " + UWActionTable.MapOf(act) + "|" + UWActionTable.NameOf(act));
            }

            _input.Join(this);

            // The keys the player changed in the menu bar (see UWKeyBindings).
            _input.Bindings.ApplyTo(this);
        }

        /// <summary>An action by map and name, or null.</summary>
        public InputAction FindAction(string map, string action)
        {
            InputActionMap actionMap = map == "Noclip" ? _noclipMap : (map == "Debug" ? _debugMap : _playerMap);

            return actionMap.FindAction(action);
        }

        public void Enable()
        {
            _playerMap.Enable();
            _noclipMap.Enable();
            _debugMap.Enable();
            _enabled = true;

            // Enabling a map also re-enables the locked actions.
            if (_input.IsTextEntryActive || _input.IsShortcutModifierHeld)
                ApplyLocks();
        }

        public void Disable()
        {
            _playerMap.Disable();
            _noclipMap.Disable();
            _debugMap.Disable();
            _enabled = false;
        }

        public void Dispose()
        {
            _input.Leave(this);

            _playerMap.Dispose();
            _noclipMap.Dispose();
            _debugMap.Dispose();
        }

        private static InputActionMap BuildPlayerMap()
        {
            InputActionMap map = new InputActionMap("Player");

            InputAction move = map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            move.AddBinding("<Gamepad>/leftStick");

            map.AddAction("Look", InputActionType.Value, expectedControlLayout: "Vector2")
                .AddBinding("<Mouse>/delta").WithProcessor(MouseDeltaScale);

            map.AddAction("LookStick", InputActionType.Value, expectedControlLayout: "Vector2")
                .AddBinding("<Gamepad>/rightStick");

            map.AddAction("CursorDrag", InputActionType.Button)
                .AddBinding("<Mouse>/leftButton");

            // E and Q are OUT here: in the original they belong to hover height (see
            // HoverHeight further down). Use works via right click, combat mode
            // via a click on the weapon on the paper doll - both the original's way.
            // They may come back in the modern scheme.
            // The gamepad has its own actions (UWGamepad).
            InputAction interact = map.AddAction("Interact", InputActionType.Button);
            interact.AddBinding("<Mouse>/rightButton");

            InputAction toggleScheme = map.AddAction("ToggleScheme", InputActionType.Button);
            toggleScheme.AddBinding("<Keyboard>/f2");

            // C: the modern scheme's character panel with the bags (UWModernBags);
            // the original scheme reads it nowhere.
            InputAction toggleInventory = map.AddAction("ToggleInventory", InputActionType.Button);
            toggleInventory.AddBinding("<Keyboard>/#(c)");
            // The pad's d-pad down (Y jumps instead).
            toggleInventory.AddBinding("<Gamepad>/dpad/down");

            // Height while hovering. Q and E come from the original;
            // combat mode and interaction do not use these keys.
            InputAction hoverHeight = map.AddAction("HoverHeight", InputActionType.Value, expectedControlLayout: "Axis");
            hoverHeight.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/q")
                .With("Positive", "<Keyboard>/e");

            // In the original scheme A and D turn, strafing goes via the two keys next to
            // the X. Move keeps A/D because the modern scheme uses them to
            // strafe as usual; in the original scheme Move's x axis is
            // ignored there.
            InputAction turn = map.AddAction("Turn", InputActionType.Value, expectedControlLayout: "Axis");
            turn.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/a")
                .With("Positive", "<Keyboard>/d");

            // The hash notation binds to the CHARACTER the key produces, not to
            // its position on a US keyboard - otherwise the key would be somewhere else on a German
            // keyboard.
            InputAction strafe = map.AddAction("Strafe", InputActionType.Value, expectedControlLayout: "Axis");
            strafe.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/#(y)")
                .With("Positive", "<Keyboard>/#(c)");

            // Jumping. J is the original's key; the hash notation binds to the
            // character, as with Strafe above.
            InputAction jump = map.AddAction("Jump", InputActionType.Button);
            jump.AddBinding("<Keyboard>/space");
            jump.AddBinding("<Keyboard>/#(j)");

            // Look pitch in the classic scheme: the number keys above the letters.
            map.AddAction("LookDown", InputActionType.Button).AddBinding("<Keyboard>/1");
            map.AddAction("LookReset", InputActionType.Button).AddBinding("<Keyboard>/2");
            map.AddAction("LookUp", InputActionType.Button).AddBinding("<Keyboard>/3");

            // Our own keys: the map (only with a map in the pack) and the font switch. The hash
            // notation binds to the character, as with Strafe above.
            // THE PAD'S VIEW BUTTON: tapped the map, held the help - two
            // interactions on the one button, so the readers ask WasPerformedThisFrame (a key
            // without an interaction performs on its press).
            InputAction toggleMap = map.AddAction("ToggleMap", InputActionType.Button);
            toggleMap.AddBinding("<Keyboard>/#(m)");
            toggleMap.AddBinding("<Gamepad>/select").WithInteraction("tap(duration=0.5)");

            map.AddAction("ToggleFont", InputActionType.Button).AddBinding("<Keyboard>/#(f)");

            InputAction toggleHelp = map.AddAction("ToggleHelp", InputActionType.Button);
            toggleHelp.AddBinding("<Keyboard>/tab");
            toggleHelp.AddBinding("<Gamepad>/select").WithInteraction("hold(duration=0.5)");

            // The original's function keys (see KeyOptions).
            map.AddAction("KeyOptions", InputActionType.Button).AddBinding("<Keyboard>/f1");
            map.AddAction("KeyTalk", InputActionType.Button).AddBinding("<Keyboard>/f2");
            map.AddAction("KeyGet", InputActionType.Button).AddBinding("<Keyboard>/f3");
            map.AddAction("KeyLook", InputActionType.Button).AddBinding("<Keyboard>/f4");
            map.AddAction("KeyFight", InputActionType.Button).AddBinding("<Keyboard>/f5");
            map.AddAction("KeyUse", InputActionType.Button).AddBinding("<Keyboard>/f6");
            map.AddAction("KeyPanel", InputActionType.Button).AddBinding("<Keyboard>/f7");
            map.AddAction("KeyCast", InputActionType.Button).AddBinding("<Keyboard>/f8");
            map.AddAction("KeyTrack", InputActionType.Button).AddBinding("<Keyboard>/f9");
            map.AddAction("KeyCamp", InputActionType.Button).AddBinding("<Keyboard>/f10");

            // The letters of the original's Ctrl shortcuts (see OptSave).
            map.AddAction("OptSave", InputActionType.Button).AddBinding("<Keyboard>/#(s)");
            map.AddAction("OptRestore", InputActionType.Button).AddBinding("<Keyboard>/#(r)");
            map.AddAction("OptMusic", InputActionType.Button).AddBinding("<Keyboard>/#(m)");
            map.AddAction("OptSound", InputActionType.Button).AddBinding("<Keyboard>/#(f)");
            map.AddAction("OptDetail", InputActionType.Button).AddBinding("<Keyboard>/#(d)");
            map.AddAction("OptQuit", InputActionType.Button).AddBinding("<Keyboard>/#(q)");

            // The easy movement (UWEasyMovement). The original hangs it on the UPPERCASE codes of
            // A, D, S, W and X, which is its shift; here the keys are bound plain and the shift is
            // checked in UWPlayerInput, because the same keys still have to walk without it.
            // W STEPS OFF A LEDGE, X DOES NOT - that is the original's difference between its W
            // and its S. Our S is the modern
            // backward key, so the careful step went to the X that was left over.
            map.AddAction("EasyForward", InputActionType.Button).AddBinding("<Keyboard>/w");
            map.AddAction("EasyWalkForward", InputActionType.Button).AddBinding("<Keyboard>/#(x)");
            map.AddAction("EasyBack", InputActionType.Button).AddBinding("<Keyboard>/s");
            map.AddAction("EasyTurnLeft", InputActionType.Button).AddBinding("<Keyboard>/a");
            map.AddAction("EasyTurnRight", InputActionType.Button).AddBinding("<Keyboard>/d");

            // The modern scheme's own keys (see ModernUse). The hash notation binds to the character,
            // as with Strafe above.
            InputAction modernUse = map.AddAction("ModernUse", InputActionType.Button);
            modernUse.AddBinding("<Keyboard>/#(e)");
            modernUse.AddBinding("<Gamepad>/buttonSouth");

            InputAction modernReady = map.AddAction("ModernReady", InputActionType.Button);
            modernReady.AddBinding("<Keyboard>/#(r)");
            modernReady.AddBinding("<Gamepad>/leftStickPress");

            // The slow walk and the easy movement's modifier of the modern scheme (see WalkSlow); the
            // pad's stick walks slowly by its deflection already.
            map.AddAction("WalkSlow", InputActionType.Button).AddBinding("<Keyboard>/leftShift");
            map.AddAction("EasyModifier", InputActionType.Button).AddBinding("<Keyboard>/leftAlt");

            // The LEFT CTRL sinks. The
            // original's Ctrl shortcuts take the right Ctrl in the modern scheme (UWGameUI).
            InputAction modernHover = map.AddAction("ModernHover", InputActionType.Value, expectedControlLayout: "Axis");
            modernHover.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/leftCtrl")
                .With("Positive", "<Keyboard>/space");
            modernHover.AddCompositeBinding("1DAxis")
                .With("Negative", "<Gamepad>/dpad/left")
                .With("Positive", "<Gamepad>/dpad/right");

            // THE PAD'S MENU BUTTON: tapped the menu, held the interface hidden (ModernHideUi) -
            // as the View button's map and help, so the menu's reader asks WasPerformedThisFrame (UWInputFrame).
            InputAction menu = map.AddAction("Menu", InputActionType.Button);
            menu.AddBinding("<Keyboard>/escape");
            menu.AddBinding("<Gamepad>/start").WithInteraction("tap(duration=0.5)");

            map.AddAction("ModernBags", InputActionType.Button).AddBinding("<Keyboard>/#(b)");

            InputAction modernLook = map.AddAction("ModernLook", InputActionType.Button);
            modernLook.AddBinding("<Keyboard>/#(q)");
            modernLook.AddBinding("<Gamepad>/buttonWest");

            map.AddAction("ModernRunes", InputActionType.Button).AddBinding("<Keyboard>/z");

            // The modern turn keys, no key of their own (ModernTurn): the player gives them one in the Controls window.
            InputAction modernTurn = map.AddAction("ModernTurn", InputActionType.Value, expectedControlLayout: "Axis");
            modernTurn.AddCompositeBinding("1DAxis")
                .With("Negative", "")
                .With("Positive", "");

            // G casts the shelf (ModernCast); bound by its letter, as B and Q are.
            map.AddAction("ModernCast", InputActionType.Button).AddBinding("<Keyboard>/#(g)");

            // H hides the modern interface (UWInterfaceHide); on the pad the menu button held.
            InputAction modernHideUi = map.AddAction("ModernHideUi", InputActionType.Button);
            modernHideUi.AddBinding("<Keyboard>/#(h)");
            modernHideUi.AddBinding("<Gamepad>/start").WithInteraction("hold(duration=0.5)");

            // THE GAMEPAD'S OWN (UWGamepad).
            InputAction modernAttack = map.AddAction("ModernAttack", InputActionType.Button);
            modernAttack.AddBinding("<Mouse>/leftButton");
            modernAttack.AddBinding("<Gamepad>/rightTrigger");

            // B only goes back, Y jumps.
            map.AddAction("PadBack", InputActionType.Button).AddBinding("<Gamepad>/buttonEast");
            map.AddAction("PadJump", InputActionType.Button).AddBinding("<Gamepad>/buttonNorth");
            map.AddAction("PadCast", InputActionType.Button).AddBinding("<Gamepad>/leftTrigger");
            map.AddAction("PadSlotPrevious", InputActionType.Button).AddBinding("<Gamepad>/leftShoulder");
            map.AddAction("PadSlotNext", InputActionType.Button).AddBinding("<Gamepad>/rightShoulder");
            map.AddAction("PadSlotUse", InputActionType.Button).AddBinding("<Gamepad>/dpad/up");

            map.AddAction("PadPointer", InputActionType.Button).AddBinding("<Gamepad>/rightStickPress");
            // RT clicks as well: holding A while the same thumb steers the stick does not work for a
            // drag - the index finger holds RT instead, as on a mouse, where it
            // is the left button too (RT's strike then follows the pointer, UWAttackPortUw1). RB stays the
            // action bar's: six click buttons for two mouse buttons would be too many, and the bar was gone with the pointer free.
            InputAction padClick = map.AddAction("PadClick", InputActionType.Button);
            padClick.AddBinding("<Gamepad>/buttonSouth");
            padClick.AddBinding("<Gamepad>/rightTrigger");
            // LT is the right button as well, mirroring RT: X with the stick under the same thumb could
            // not drag. LB is the action bar's.
            InputAction padContext = map.AddAction("PadContext", InputActionType.Button);
            padContext.AddBinding("<Gamepad>/buttonWest");
            padContext.AddBinding("<Gamepad>/leftTrigger");

            for (int slot = 1; slot <= ModernSlotCount; slot++)
                map.AddAction("ModernSlot" + slot, InputActionType.Button).AddBinding("<Keyboard>/" + (slot % 10));

            // THE QUICK SAVE AND LOAD: a key (binding 0) and a pad button (binding 1), both
            // empty - F1 to F10 are the original's commands and the modern Ctrl sinks, so the player picks them in the
            // Controls window (UWKeyBindings). An empty path is no binding; the player's override fills it.
            foreach (string quickName in new[] { "QuickSave", "QuickLoad" })
            {
                InputAction quick = map.AddAction(quickName, InputActionType.Button);
                quick.AddBinding("");
                quick.AddBinding("");
            }

            return map;
        }

        private static InputActionMap BuildNoclipMap()
        {
            InputActionMap map = new InputActionMap("Noclip");

            InputAction move = map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");

            map.AddAction("Look", InputActionType.Value, expectedControlLayout: "Vector2")
                .AddBinding("<Mouse>/delta").WithProcessor(MouseDeltaScale);

            map.AddAction("Up", InputActionType.Button).AddBinding("<Keyboard>/space");
            map.AddAction("Down", InputActionType.Button).AddBinding("<Keyboard>/leftCtrl");
            map.AddAction("Sprint", InputActionType.Button).AddBinding("<Keyboard>/leftShift");

            return map;
        }

        private static InputActionMap BuildDebugMap()
        {
            InputActionMap map = new InputActionMap("Debug");

            // Shift+F1: plain F1 opens the help window.
            map.AddAction("ToggleOverlay", InputActionType.Button).AddCompositeBinding("OneModifier")
                .With("Modifier", "<Keyboard>/shift").With("Binding", "<Keyboard>/f1");
            map.AddAction("ToggleSpectator", InputActionType.Button).AddBinding("<Keyboard>/n");
            // Page Down a level deeper (1 to 2), Page Up back (the higher levels lie deeper).
            map.AddAction("NextLevel", InputActionType.Button).AddBinding("<Keyboard>/pageDown");
            map.AddAction("PrevLevel", InputActionType.Button).AddBinding("<Keyboard>/pageUp");
            // F11: B opens the bags in the modern scheme.
            map.AddAction("ToggleBrightness", InputActionType.Button).AddBinding("<Keyboard>/f11");
            // Shift+F12: the shader globals and resource counts into a file
            // (UWShaderGlobalsDump), the oracle of the rendering work.
            map.AddAction("DumpShaderGlobals", InputActionType.Button).AddCompositeBinding("OneModifier")
                .With("Modifier", "<Keyboard>/shift").With("Binding", "<Keyboard>/f12");
            // Shift+F11: the nearest creature casts its second spell at once
            // (DebugFunctions, UWCritterBrain.ForceSpell) - the area spells are rolled rarely.
            map.AddAction("ForceCast", InputActionType.Button).AddCompositeBinding("OneModifier")
                .With("Modifier", "<Keyboard>/shift").With("Binding", "<Keyboard>/f11");
            // Shift+F7 and Shift+F10, the debug tools' jump and spell list: actions so
            // the Controls window can change them; the tools read the key off the device
            // (UWHotkeyTrigger.RawKey), as their key must close their tab while typing locks the actions.
            map.AddAction("DebugJump", InputActionType.Button).AddCompositeBinding("OneModifier")
                .With("Modifier", "<Keyboard>/shift").With("Binding", "<Keyboard>/f7");
            map.AddAction("DebugSearch", InputActionType.Button).AddCompositeBinding("OneModifier")
                .With("Modifier", "<Keyboard>/shift").With("Binding", "<Keyboard>/f10");

            return map;
        }
    }
}
