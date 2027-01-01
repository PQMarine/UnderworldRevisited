using System.Collections.Generic;
using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Uw1;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// Single source of truth for which control scheme is currently active, and
    /// owner of the shared UWControls instance (Player action map) for the player.
    ///
    /// Original: movement via the mouse pointer position in the game window, as in the original from
    /// 1992 - the pointer is visible and free, held with the left mouse button. Modern:
    /// free mouse look plus WASD/gamepad stick, as usual in today's games - the pointer
    /// is invisible and locked to the centre of the screen (UWPointer.IsLookLocked).
    ///
    /// Other scripts ask exclusively here (Current, Controls), instead of
    /// interpreting the pointer's visibility or the state of individual movement/look scripts themselves
    /// or creating their own UWControls instance for the same player.
    /// </summary>
    public class UWControlScheme : UWSceneBehaviour
    {
        public enum SchemeEnum
        {
            Original = 0,
            Modern = 1
        }

        [SerializeField]
        private SchemeEnum _defaultScheme = SchemeEnum.Modern;

        private UWControls _controls;

        public UWControls Controls
        {
            get { return _controls; }
        }

        public SchemeEnum Current { get; private set; }

        /// <summary>The interface in force, UWClassicUiScheme or UWModernUiScheme, swapped in Apply with the scheme
        /// (UWSceneObjects.UiScheme, which everybody asks).</summary>
        public IUWUiScheme Ui => _ui;

        private IUWUiScheme _ui;

        private UWClassicUiScheme _classicUi;

        private UWModernUiScheme _modernUi;

        private readonly HashSet<string> _uiModalHolds = new HashSet<string>();

        /// <summary>While a modal UI panel is open (e.g. the Modern inventory - with
        /// Original the system pointer is always free anyway), the pointer must be visible/unlocked
        /// regardless of the control scheme, and look/interaction scripts should
        /// pause. Single source of truth for this, just as for the scheme itself.
        ///
        /// A set of named holds instead of one boolean: the backpack closing does not
        /// free the controls that the options panel or a cutscene still hold.</summary>
        public bool IsUIModalOpen
        {
            get { return _uiModalHolds.Count > 0; }
        }

        /// <summary>
        /// A HOLD THAT DOES NOT CHANGE LEAVES THE POINTER ALONE: the cursor state is
        /// applied only when a hold is really added or taken away. UWModernPointer.Tick releases its
        /// pointer hold in EVERY frame of the classic scheme, so applying the state on every call would show
        /// the system pointer again each frame, over the yes/no question, the count prompt and the map
        /// note, whatever had hidden it.
        /// </summary>
        public void HoldUiModal(string reason)
        {
            if (_uiModalHolds.Add(reason))
                ApplyCursorState();
        }

        public void ReleaseUiModal(string reason)
        {
            if (_uiModalHolds.Remove(reason))
                ApplyCursorState();
        }

        public void SetUiModal(string reason, bool open)
        {
            if (open)
                HoldUiModal(reason);
            else
                ReleaseUiModal(reason);
        }

        private readonly HashSet<string> _pointerHolds = new HashSet<string>();

        /// <summary>
        /// INPUT HELD WITHOUT TOUCHING THE POINTER (asleep, the modern scheme's
        /// pointer must not come free): the world's input stops as under a modal hold, but the pointer stays
        /// as it is - a modal hold shows it. Named holds as with HoldUiModal.
        /// </summary>
        private readonly HashSet<string> _inputHolds = new HashSet<string>();

        /// <summary>Named holds, or the session's question (UWSessionPrompt.HoldsInput: while one stands, through its answer's
        /// frame, and until the buttons that answered are up - both games).</summary>
        public bool IsInputHeld => _inputHolds.Count > 0 || IsQuestionHoldingInput;

        /// <summary>The session's question has the input (UWSessionPrompt.HoldsInput).</summary>
        public bool IsQuestionHoldingInput => Scene.Session.Prompt.HoldsInput;

        /// <summary>The holds standing, for a report (the smoke run's 'modern' step): the modal ones, the input
        /// ones, the detached view, the conversation.</summary>
        internal string HoldsText => "modal [" + string.Join(", ", _uiModalHolds) + "], input [" + string.Join(", ", _inputHolds) + (IsQuestionHoldingInput ? ", the question" : "") + "]"
            + (IsRemoteCameraActive ? ", the view detached" : "") + (_isConversationOpen ? ", a conversation" : "");

        public void HoldInput(string reason)
        {
            _inputHolds.Add(reason);
        }

        public void ReleaseInput(string reason)
        {
            _inputHolds.Remove(reason);
        }

        /// <summary>
        /// THE FREE POINTER of the modern scheme's bags (UWModernBags: I or B
        /// frees the pointer, walking goes on). Unlike a modal hold it stops only what the mouse
        /// does in the world - the mouse look and the buttons' attack and look -, not movement and
        /// not the keys. Named holds as with HoldUiModal.
        /// </summary>
        public bool IsPointerFree
        {
            get { return _pointerHolds.Count > 0; }
        }

        public void HoldPointer(string reason)
        {
            if (_pointerHolds.Add(reason))
                ApplyCursorState();
        }

        public void ReleasePointer(string reason)
        {
            if (_pointerHolds.Remove(reason))
                ApplyCursorState();
        }

        /// <summary>
        /// Set by UWRemoteCamera while the view is detached.
        ///
        /// A SEPARATE FIELD, NOT IsUIModalOpen: its setter releases the
        /// system pointer, and while the camera flies it should stay locked.
        /// </summary>
        public bool IsRemoteCameraActive { get; set; }

        /// <summary>
        /// Set by UWConversationScreen while a conversation is running.
        ///
        /// A SEPARATE FIELD, NOT IsUIModalOpen: the conversation halts look, movement and the
        /// world, but NOT the inventory - in the original the paperdoll stays usable during the
        /// conversation, it is needed for trading.
        /// </summary>
        public bool IsConversationOpen
        {
            get { return _isConversationOpen; }
            set
            {
                _isConversationOpen = value;
                ApplyCursorState();
            }
        }

        private bool _isConversationOpen;

        /// <summary>The input contexts this component's holds put on the stack: UiModal for a modal hold, the detached
        /// view or an input hold, Conversation while one runs - over the World.</summary>
        public UWInputContext HeldContexts
        {
            get
            {
                UWInputContext set = UWInputContext.World;

                if (IsUIModalOpen || IsRemoteCameraActive || IsInputHeld)
                    set |= UWInputContext.UiModal;

                if (_isConversationOpen)
                    set |= UWInputContext.Conversation;

                return set;
            }
        }

        /// <summary>World input is paused: either a display lies on top, the view
        /// is detached, or a conversation is running. Look, movement and use query this
        /// (UWInputContexts.BlocksWorld).
        /// </summary>
        public bool IsWorldInputBlocked
        {
            get { return UWInputContexts.BlocksWorld(HeldContexts); }
        }

        /// <summary>Inventory input is paused - like the world, just not during a conversation (see
        /// IsConversationOpen). UWItemDrag queries this (UWInputContexts.BlocksInventory).</summary>
        public bool IsInventoryInputBlocked
        {
            get { return UWInputContexts.BlocksInventory(HeldContexts); }
        }

        protected override void Entered()
        {
            _classicUi = new UWClassicUiScheme(this, Input);
            _modernUi = new UWModernUiScheme(this);
            _ui = _classicUi;
            _controls = new UWControls(Scene);
            _controls.Enable();
        }

        private void OnDestroy()
        {
            if (Scene != null)
                Scene.Leave(this);

            _controls?.Dispose();
        }

        /// <summary>
        /// THE LAST CHOSEN SCHEME: Shift+F2 stores it in the user settings, and
        /// it is chosen again where the scene starts - a new game, a loaded one (the scene is rebuilt)
        /// - and when the player comes back from noclip (the player object was switched off; its
        /// pointer state is applied anew). Not chosen yet: the scene's default.
        /// </summary>
        private void Start()
        {
            _started = true;
            Apply(Remembered());
        }

        private bool _started;

        private void OnEnable()
        {
            if (_started)
                Apply(Remembered());
        }

        private SchemeEnum Remembered()
        {
            int scheme = Settings.ControlScheme;

            return scheme == (int)SchemeEnum.Original || scheme == (int)SchemeEnum.Modern ? (SchemeEnum)scheme : _defaultScheme;
        }

        private void Update()
        {
            // On the keyboard SHIFT+F2: plain F2 is the original's talk key (UWHotkeys,
            // ShiftOnKeyboard).
            if (_keys == null)
                _keys = new SchemeKeys(this);

            UWHotkeys.Route(UWHotkeySite.Scheme, _keys);
        }

        private SchemeKeys _keys;

        /// <summary>The scheme's hotkey (UWHotkeys): Shift+F2 switches it.</summary>
        private sealed class SchemeKeys : UWHotkeyPort
        {
            private readonly UWControlScheme _scheme;

            public SchemeKeys(UWControlScheme scheme)
                : base(scheme.Scene)
            {
                _scheme = scheme;
            }

            protected override UWControls Controls => _scheme._controls;

            /// <summary>The font group's gates (UWHotkeys group 0) and the quick group's (16), answered alike for both games: the key lock every
            /// game's interface sets (UWInput.IsTextEntryActive), the main menu and the character creation (not the map: the font
            /// switches over it), a cutscene holding the keys.</summary>
            public override bool Gate(UWHotkeyGate gate, UWHotkeyRow row)
            {
                switch (gate)
                {
                    case UWHotkeyGate.Typing: return Input.IsTextEntryActive;
                    case UWHotkeyGate.ScreenMenu: return _scheme.Scene.Screens.IsBeforeGame;
                    case UWHotkeyGate.Cutscene: return _scheme.Scene.IntroPlayer != null && _scheme.Scene.IntroPlayer.HoldsKeys;
                    case UWHotkeyGate.AnyPressTaken: return _scheme.Scene.InputLayers.IsAnyPressTaken;

                    // The quick group's (UWHotkeys group 16), alike for both games.
                    case UWHotkeyGate.WorldHeld: return _scheme.IsWorldInputBlocked;
                    case UWHotkeyGate.Roaming: return _scheme.Scene.IsRoaming;
                    default: return false;
                }
            }

            public override bool Run(UWHotkeyHandler handler)
            {
                switch (handler)
                {
                    case UWHotkeyHandler.SwitchScheme:
                        _scheme.Choose(_scheme.Current == SchemeEnum.Original ? SchemeEnum.Modern : SchemeEnum.Original);
                        return true;

                    case UWHotkeyHandler.ToggleFont:
                        UWTextLabel.ChooseModernFont(_scheme.Settings, !UWTextLabel.UseModernFont);
                        return true;

                    case UWHotkeyHandler.QuickSave:
                        return _scheme.Scene.Saves.QuickSave();

                    case UWHotkeyHandler.QuickLoad:
                        return _scheme.Scene.Saves.QuickLoad();

                    case UWHotkeyHandler.QuickLoadFromMenu:
                        return _scheme.Scene.Saves.QuickLoadFromMainMenu();

                    default:
                        return false;
                }
            }
        }

        /// <summary>The player's choice of a scheme - Shift+F2 or the Controls dialog of the menu bar
        /// (UWSetupMenu) - applied and kept for the next start.</summary>
        public void Choose(SchemeEnum scheme)
        {
            Apply(scheme);
            Settings.ControlScheme = (int)Current;
            Settings.Save();
        }

        public void Apply(SchemeEnum scheme)
        {
            SchemeEnum before = Current;

            Current = scheme;

            // The interface the game logic talks to follows the scheme (Ui) - before the menus are
            // handed over, which the new scheme's interface sees as before.
            _ui = scheme == SchemeEnum.Modern ? (IUWUiScheme)_modernUi : _classicUi;

            // THE POINTER STAYS WHERE IT IS when the scheme is switched, for example from the bar's switch. Between the old menu's
            // close and the new one's open no modal hold is left, and the modern scheme would go into its mouse look for that
            // moment - the capture would put the pointer in the middle of the window, and leaving the look again would keep it
            // there. The cursor state is applied once, after the hand-over.
            if (before != scheme && _started)
            {
                _handingOver = true;

                try
                {
                    HandOverMenus(before);
                }
                finally
                {
                    _handingOver = false;
                }
            }

            // The easy steps lie on the turn keys in the classic scheme and on the keys beside the walk
            // in the modern one, and the options' key is the game's own or the game menu's: put anew - an unchanged one is left alone.
            Input.ApplySchemeKeys();

            ApplyCursorState();
        }

        /// <summary>
        /// A MENU SURVIVES THE SCHEME CHANGE (for example the classic options up - the way to the menu
        /// bar - and the Controls dialog switching to Modern). The old scheme's menu
        /// closes and the new scheme's opens in its place, so the player still stands in a menu
        /// and can close it.
        /// </summary>
        private void HandOverMenus(SchemeEnum from)
        {
            UWGameUI ui = Scene.GameUi;
            UWHudOptions options = ui != null ? ui.Options : null;
            UWModernHud modern = Modern.Hud;

            if (from == SchemeEnum.Original)
            {
                if (options == null || !options.IsOpen)
                    return;

                options.CloseForSchemeChange();

                if (modern != null)
                    modern.Menu.OpenMenu(UWModernGameMenu.PageEnum.Main);
            }
            else
            {
                if (modern == null || !modern.IsOpen)
                    return;

                modern.Menu.CloseMenu();

                if (options != null)
                    options.OpenForSchemeChange();
            }
        }

        /// <summary>Apply is handing the menus over to the new scheme: the cursor state waits for its end.</summary>
        private bool _handingOver;

        /// <summary>
        /// THE LOOK MODE AND THE POINTER'S VISIBILITY, through UWPointer: the modern scheme without a
        /// modal hold, a conversation or its free pointer turns the view with the mouse and hides the
        /// pointer; otherwise the pointer shows - in the game it is our own, captured (UWPointer), in the
        /// menus the system's.
        /// </summary>
        private void ApplyCursorState()
        {
            if (_handingOver)
                return;

            // NOT IN A MENU'S SCENE: the first game's launch makes the game's interface for its main
            // menu, and before the menu's hold came the look would take the pointer for a frame - the capture's end puts it in the
            // middle. A scene that is to show the main menu has no world to look at.
            bool look = Current == SchemeEnum.Modern && !IsUIModalOpen && !_isConversationOpen && !IsPointerFree
                && !Scene.GameStart.ShowsMainMenu;

            // With Original the pointer always stays visible and free anyway, as in the original
            // from 1992 - UWPointerZones only clamps it to the small view window during a held cursor
            // movement. With Modern and an open UI panel (IsUIModalOpen) the same applies temporarily.
            Input.Pointer.IsLookLocked = look;
            Input.Pointer.IsShown = !look;
        }
    }
}
