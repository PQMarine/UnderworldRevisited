using System;
using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Uw1;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE POINTER, IN ONE PLACE: where the pointer is (Position, screen pixels with y up), how the mouse moved
    /// and turned its wheel this frame (Delta, Scroll), its three buttons (pressed, held, released this frame),
    /// whether the system pointer is captured (IsCaptured / IsFree) and who placed the pointer last (Source).
    /// Nobody else reads Mouse.current; everyone asks here.
    ///
    /// THE POINTER OF OUR OWN:
    ///
    ///   - IN THE RUNNING GAME the system pointer is locked and hidden (CAPTURED) and the pointer is ours:
    ///     moved by the mouse's counts times the Pointer speed setting (UWUserSettings.PointerSpeed, 1 =
    ///     one count per screen pixel, no acceleration), held in the window, drawn by us with the picture
    ///     UWPointerCursor chooses, at its hotspot (UWPointerDriver). In both schemes and every preset - the
    ///     HUD, the inventory, the map, the help, a conversation, the classic walk by the pointer, the
    ///     modern free pointer. The modern look mode stays locked; the pointer is hidden there and
    ///     stands in the middle of the view, where the free pointer appears again.
    ///   - THE MENUS FREE the system pointer (IsFree): the main menu and the character creation, the modern
    ///     game menu (the layout editor with it), the classic options panel (the classic game menu, treated
    ///     like the modern one), the setup bar's windows and the effects screen, the first run - and every
    ///     scene without a world or a control scheme. There the position is the system's, drawn by Unity
    ///     with our picture (Cursor.SetCursor, ForceSoftware).
    ///   - THE SWITCH: free to captured, ours starts where the system pointer stands; captured to free, the
    ///     system pointer is put once where ours was (one WarpCursorPosition; where the platform refuses it
    ///     - Wayland, XWayland - ours takes the system's position after a few frames, UWPointerMotion).
    ///   - THE FOCUS: lost (Alt+Tab, another window), the capture is let go without a warp; back, the
    ///     capture comes back with our pointer where it was, and the click that gave the focus back is
    ///     taken out of the mouse's events (UWFocusClick) - it clicks nothing in the game.
    ///   - THE PAD (UWGamepadPointer, UWPadEntryStepper, the modern bags' slot of UWModernPointer) moves
    ///     this pointer (MoveTo); captured that moves ours, free the system pointer by a warp.
    ///     Its buttons and wheel press a MOUSE OF OUR OWN (an Input System device, "UWPadPointer") instead
    ///     of the system's real buttons: every binding to a mouse button takes them as it takes the
    ///     system's clicks - one frame later, as those come -, and the buttons here are the system mouse's
    ///     and that one's together. No system click is made, so none goes astray.
    ///   - THE CLASSIC WALK'S CLAMP holds our position in the original's view window (ClampTo, from
    ///     UWPointerZones) - no warp while captured.
    ///   - THE POINTER'S VISIBILITY (IsShown) is the game's one switch for "the pointer is to be seen" -
    ///     what Cursor.visible is to its writers (the drag's icon, the prompts, the map's note, the
    ///     intro, the scheme's look mode); the Cursor itself is written here only, and only when what it
    ///     should be changes.
    /// </summary>
    public sealed class UWPointer
    {
        private readonly UWSceneObjects _scene;

        private readonly UWInputScript _script;

        public UWPointer(UWSceneObjects scene, UWInputScript script)
        {
            _scene = scene;
            _script = script;
        }

        private UWModernUi Modern => _scene.Modern;

        /// <summary>Who put the pointer where it is: the mouse, the gamepad's pointer (UWGamepadPointer,
        /// UWPadEntryStepper, UWModernPointer's slot) or the classic walk's clamp to the view window
        /// (UWPointerZones).</summary>
        public enum SourceEnum
        {
            Mouse,
            Pad,
            ClassicWarp
        }

        /// <summary>The pad's mouse's name among the Input System's devices.</summary>
        internal const string PadMouseName = "UWPadPointer";

        /// <summary>A wheel notch as the pad's mouse reports it - Windows' raw step; the readers take the sign, the kit's rows one step per 120.</summary>
        private const float WheelNotch = 120f;

        private readonly UWPointerMotion _motion = new UWPointerMotion();

        private readonly UWFocusClick _focusClick = new UWFocusClick();

        /// <summary>The system's mouse: the current one unless that is the pad's.</summary>
        private Mouse _systemMouse;

        /// <summary>The pad's buttons and wheel (made by the driver at the start).</summary>
        private Mouse _padMouse;

        private ushort _padButtons;

        private SourceEnum _source = SourceEnum.Mouse;

        // ------------------------------------------------- Where and how

        /// <summary>A mouse is there - the system's or the pad's. Without one the position is (0, 0) and
        /// no button is down.</summary>
        public bool HasMouse => SystemMouse() != null || _padMouse != null;

        /// <summary>
        /// The pointer's position in screen pixels, y up: ours while captured (and while the warp at the
        /// release has not arrived), the pad's where it placed the system pointer and was used last (the
        /// system's report lags a warp), else the system pointer's.
        /// </summary>
        public Vector2 Position
        {
            get
            {
                if (_script.PointerAt.HasValue)
                    return _script.PointerAt.Value;

                if (_motion.IsCaptured || _motion.IsWarpPending)
                    return new Vector2(_motion.X, _motion.Y);

                if (PadOwnsPosition)
                    return _padPosition;

                Mouse mouse = SystemMouse();

                return mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            }
        }

        /// <summary>Whether it lies on a shown picture of an overlay canvas (the menus').</summary>
        public bool IsOver(UnityEngine.UI.RawImage image)
        {
            return image != null && image.gameObject.activeInHierarchy && HasMouse
                && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)image.transform, Position, null);
        }

        /// <summary>How far the system mouse moved this frame, in its own counts.</summary>
        public Vector2 Delta
        {
            get
            {
                Mouse mouse = SystemMouse();

                return mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
            }
        }

        /// <summary>The wheel this frame (y away from the player positive): the system mouse's and the
        /// pad's.</summary>
        public Vector2 Scroll
        {
            get
            {
                Mouse mouse = SystemMouse();
                Vector2 scroll = mouse != null ? mouse.scroll.ReadValue() : Vector2.zero;

                return _padMouse != null ? scroll + _padMouse.scroll.ReadValue() : scroll;
            }
        }

        /// <summary>The system pointer is locked and hidden; ours is the pointer (the running game).</summary>
        public bool IsCaptured => _motion.IsCaptured;

        /// <summary>The system pointer is free - the menus, no game.</summary>
        public bool IsFree => !_motion.IsCaptured;

        /// <summary>Who placed the pointer last.</summary>
        public SourceEnum Source => _source;

        /// <summary>
        /// THE MODERN LOOK MODE (UWControlScheme): the mouse turns the view, the pointer is hidden and
        /// stands in the middle. Locked the system pointer as before; the kit's windows and the pad's
        /// pointer leave it alone (what "Cursor.lockState == Locked" meant to them until 7.7B).
        /// </summary>
        public bool IsLookLocked
        {
            get => _lookLocked;
            set
            {
                if (_lookLocked == value)
                    return;

                _lookLocked = value;

                // Out of the look the pointer appears in the middle of the view, as unlocking the system
                // pointer left it (UWModernPointer.Free).
                if (!value && _motion.IsCaptured)
                    PlaceInMiddle();

                Apply();
            }
        }

        private bool _lookLocked;

        /// <summary>The pointer is to be seen (what Cursor.visible was to the game): set by whoever hides
        /// it - the drag's icon, a prompt, the map's note, the intro - and shows it again. Applied at once,
        /// written to the Cursor only when its state changes.</summary>
        public bool IsShown
        {
            get => _shown;
            set
            {
                if (_shown == value)
                    return;

                _shown = value;
                Apply();
            }
        }

        private bool _shown = true;

        // ------------------------------------------------- The buttons: the system mouse's and the pad's

        public bool LeftPressed => ControlPressed(SystemMouse()?.leftButton) || ControlPressed(_padMouse?.leftButton);

        public bool LeftHeld => ControlHeld(SystemMouse()?.leftButton) || ControlHeld(_padMouse?.leftButton);

        public bool LeftReleased => ControlReleased(SystemMouse()?.leftButton) || ControlReleased(_padMouse?.leftButton);

        public bool RightPressed => ControlPressed(SystemMouse()?.rightButton) || ControlPressed(_padMouse?.rightButton);

        public bool RightHeld => ControlHeld(SystemMouse()?.rightButton) || ControlHeld(_padMouse?.rightButton);

        public bool RightReleased => ControlReleased(SystemMouse()?.rightButton) || ControlReleased(_padMouse?.rightButton);

        public bool MiddlePressed => ControlPressed(SystemMouse()?.middleButton);

        public bool MiddleHeld => ControlHeld(SystemMouse()?.middleButton);

        public bool MiddleReleased => ControlReleased(SystemMouse()?.middleButton);

        /// <summary>Any of the three went down this frame.</summary>
        public bool AnyPressed => LeftPressed || RightPressed || MiddlePressed;

        /// <summary>Any of the three is down.</summary>
        public bool AnyHeld => LeftHeld || RightHeld || MiddleHeld;

        /// <summary>
        /// A bound button (UWMouseButtons, which follows the rebinding of the two world buttons): a mouse
        /// button counts on the system mouse and the pad's alike - the binding's path finds the first
        /// mouse's control only - , any other control as it is.
        /// </summary>
        public bool Pressed(ButtonControl control)
        {
            return ControlPressed(control) || ControlPressed(Twin(control));
        }

        public bool Held(ButtonControl control)
        {
            return ControlHeld(control) || ControlHeld(Twin(control));
        }

        public bool Released(ButtonControl control)
        {
            return ControlReleased(Twin(control)) || ControlReleased(control);
        }

        /// <summary>The device is the pad's mouse - its presses are the pad's (UWGamepad: not the player
        /// taking up the mouse).</summary>
        public bool IsPadMouse(InputDevice device)
        {
            return device != null && device == _padMouse;
        }

        private bool ControlPressed(ButtonControl control)
        {
            return control != null && control.wasPressedThisFrame;
        }

        private bool ControlHeld(ButtonControl control)
        {
            return control != null && control.isPressed;
        }

        private bool ControlReleased(ButtonControl control)
        {
            return control != null && control.wasReleasedThisFrame;
        }

        /// <summary>The same button on the other mouse (system and pad), null for none.</summary>
        private ButtonControl Twin(ButtonControl control)
        {
            if (control == null || !(control.device is Mouse mouse))
                return null;

            Mouse other = mouse == _padMouse ? SystemMouse() : _padMouse;

            if (other == null || other == mouse)
                return null;

            if (control == mouse.leftButton)
                return other.leftButton;

            return control == mouse.rightButton ? other.rightButton : null;
        }

        /// <summary>The system's mouse: the current one, or the last current one while the pad's mouse
        /// took that place (its events make it current).</summary>
        private Mouse SystemMouse()
        {
            Mouse current = Mouse.current;

            if (current != null && current != _padMouse)
                _systemMouse = current;

            if (_systemMouse != null && !_systemMouse.added)
                _systemMouse = null;

            return _systemMouse;
        }

        // ------------------------------------------------- The pad

        private bool _padPlaced;

        private Vector2 _padPosition;

        /// <summary>The pad has put the pointer somewhere (PadPosition is meaningful).</summary>
        public bool PadPlaced => _padPlaced;

        /// <summary>Where the pad put the pointer last.</summary>
        public Vector2 PadPosition => _padPosition;

        /// <summary>The pad placed the free system pointer and was used last: its position is the pointer's
        /// - the Input System's own is not to be trusted after a warp. Captured, ours is the pointer anyway.</summary>
        public bool PadOwnsPosition => _padPlaced && _scene.Input.Pad.IsActive && !_motion.IsCaptured;

        /// <summary>
        /// PUTS THE POINTER THERE (the pad's stick, its menu stepper, the modern bags' first slot): captured,
        /// ours goes there, held in the window and in the classic walk's view window while that holds it;
        /// free, the system pointer is warped there as the pad did before 7.7B.
        /// </summary>
        public void MoveTo(Vector2 at, SourceEnum source)
        {
            _source = source;

            if (_motion.IsCaptured)
            {
                _motion.Place(at.x, at.y, Screen.width, Screen.height);
                ApplyClamp();

                if (source == SourceEnum.Pad)
                    NotePad();

                return;
            }

            Mouse mouse = SystemMouse();

            if (mouse != null)
                mouse.WarpCursorPosition(at);

            if (source == SourceEnum.Pad)
                NotePad(at);

            _scene.Input.Pad.NoteSyntheticMouse();
        }

        private void NotePad()
        {
            NotePad(new Vector2(_motion.X, _motion.Y));
        }

        private void NotePad(Vector2 at)
        {
            _padPosition = at;
            _padPlaced = true;
        }

        /// <summary>The pad's left or right button (UWGamepadPointer): pressed or let go on the pad's own
        /// mouse, which the Input System takes up with its next update, as it took the system clicks.</summary>
        public void PadButton(bool right, bool down)
        {
            MouseButton button = right ? MouseButton.Right : MouseButton.Left;
            ushort bit = (ushort)(1 << (int)button);
            ushort buttons = down ? (ushort)(_padButtons | bit) : (ushort)(_padButtons & ~bit);

            if (buttons == _padButtons)
                return;

            _padButtons = buttons;
            QueuePad(0f);
        }

        /// <summary>The pad turns the wheel by notches, positive away from the player (up).</summary>
        public void PadWheel(int notches)
        {
            if (notches != 0)
                QueuePad(notches * WheelNotch);
        }

        private void QueuePad(float scrollY)
        {
            if (_padMouse == null || !_padMouse.added)
                return;

            MouseState state = new MouseState
            {
                position = Position,
                buttons = _padButtons,
                scroll = new Vector2(0f, scrollY)
            };

            InputSystem.QueueStateEvent(_padMouse, state);
        }

        // ------------------------------------------------- The classic walk's clamp

        private int _clampFrame = -10;

        private Rect _clamp;

        /// <summary>
        /// THE CLASSIC WALK BY THE POINTER holds it in the original's view window (UWPointerZones, every
        /// frame of the walk): captured, our position is clamped now and again after every move until a
        /// frame passes without the request; free (not in a running game) the system pointer is warped
        /// back as before 7.7B. Returns the position.
        /// </summary>
        public Vector2 ClampTo(Rect area)
        {
            _clamp = area;
            _clampFrame = Time.frameCount;

            if (_motion.IsCaptured)
            {
                ApplyClamp();
                return Position;
            }

            Vector2 at = Position;
            Vector2 clamped = new Vector2(Mathf.Clamp(at.x, area.xMin, area.xMax), Mathf.Clamp(at.y, area.yMin, area.yMax));
            Mouse mouse = SystemMouse();

            if (mouse != null && (!Mathf.Approximately(clamped.x, at.x) || !Mathf.Approximately(clamped.y, at.y)))
            {
                mouse.WarpCursorPosition(clamped);
                _source = SourceEnum.ClassicWarp;
            }

            return clamped;
        }

        /// <summary>The clamp asked for this frame or the last, applied to our position.</summary>
        private void ApplyClamp()
        {
            if (Time.frameCount - _clampFrame > 1)
                return;

            if (_motion.Clamp(_clamp.xMin, _clamp.yMin, _clamp.xMax, _clamp.yMax))
                _source = SourceEnum.ClassicWarp;
        }

        // ------------------------------------------------- The picture

        private Texture2D _picture;

        private Vector2 _hotspot;

        /// <summary>The picture we draw while captured (UWPointerDriver), null for none.</summary>
        internal Texture2D Picture => _picture;

        /// <summary>Its hotspot, pixels from the top-left corner as Cursor.SetCursor takes it.</summary>
        internal Vector2 Hotspot => _hotspot;

        /// <summary>Our pointer is drawn this frame: captured, to be seen, not in the look mode.</summary>
        internal bool IsDrawn => (_motion.IsCaptured || _script.PointerAt.HasValue) && _shown && !_lookLocked && _picture != null;

        /// <summary>
        /// The pointer's picture and hotspot (UWPointerCursor, every frame it shows one): captured we draw
        /// it; free the system pointer gets it, drawn by Unity itself (PointerCursorMode).
        /// </summary>
        public void SetPicture(Texture2D picture, Vector2 hotspot)
        {
            _picture = picture;
            _hotspot = hotspot;

            if (!_motion.IsCaptured && picture != null && !SystemArrow && !_script.PointerAt.HasValue)
                HandToSystem(picture, hotspot);
        }

        /// <summary>The picture Unity holds as the system pointer's (Cursor.SetCursor), null for none.</summary>
        private Texture2D _handed;

        private void HandToSystem(Texture2D picture, Vector2 hotspot)
        {
            Cursor.SetCursor(picture, hotspot, PointerCursorMode);
            _handed = picture;
        }

        /// <summary>
        /// A POINTER PICTURE IS ABOUT TO BE DESTROYED: Unity gives it back first. THE ONE PLACE for it - every
        /// owner of pointer pictures calls this before its Destroy (UWPointerCursor.ReleaseScaledCursors,
        /// UWGameScreenUw2).
        ///
        /// WHY: the system pointer shows our texture (CursorMode.ForceSoftware), and the scaled pictures are
        /// destroyed at every scene rebuild and every change of scale. The new picture reaches Unity only while
        /// the pointer is free and shown (SetPicture), so with a captured pointer Unity would keep a destroyed
        /// texture as its cursor until the focus changes (Release sets it again). Whether that causes a crash
        /// after the focus has been away is not proven; handing Unity a picture that still exists is right either way.
        ///
        /// The comparison is by reference: the picture may be destroyed already.
        /// </summary>
        public void ReleasePicture(Texture2D picture)
        {
            if (ReferenceEquals(picture, null))
                return;

            if (ReferenceEquals(_handed, picture))
            {
                Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
                _handed = null;
            }

            if (ReferenceEquals(_picture, picture))
                _picture = null;
        }

        /// <summary>
        /// While the second game runs without a game screen, without its own menu pointer (UWMenuPointerUw2) and
        /// without a cutscene, the plain system arrow shows, free and always visible.
        ///
        /// NEVER WHILE A SESSION RUNS: the session's screen (UWSceneUw2.Screen) has the game's own pointers in both
        /// schemes, set by UWPointerCursorUw2.Update. Without this condition every frame that frees the pointer there
        /// (our options, the game menu) would put the plain arrow in place of the cross.
        /// </summary>
        private bool SystemArrow => _scene.Installation.Game.Game == UWGame.Uw2
            && _scene.Uw2.Screen == null && !_scene.Uw2.MenuPointer.IsActive && !CutscenePlaying;

        /// <summary>A cutscene plays (UWIntroPlayer): it hides the pointer, and the arrow must not force it back.</summary>
        private bool CutscenePlaying => _scene.IntroPlayer != null && _scene.IntroPlayer.IsPlaying;

        /// <summary>Whether the plain arrow has been put in place of a picture (SystemArrow).</summary>
        private bool _arrowWritten;

        /// <summary>
        /// How the free system pointer's picture is drawn: BY UNITY ITSELF, in both schemes. The system limits the
        /// size of a hardware pointer, so the system pointer would come smaller than the frame's scale asks for - the
        /// quill on the map and every pointer; the original drew its pointer itself too. The price is a frame's delay
        /// behind the hand.
        /// </summary>
        private static CursorMode PointerCursorMode => CursorMode.ForceSoftware;

        // ------------------------------------------------- The capture

        private bool _focused = true;

        /// <summary>The capture was let go with the focus: taken up again, ours comes back where it was
        /// (_keptAtFocus - the position follows the system pointer meanwhile).</summary>
        private bool _lostToFocus;

        private Vector2 _keptAtFocus;

        private bool _written;

        private bool _writtenVisible;

        private CursorLockMode _writtenLock;

        /// <summary>
        /// THE RUNNING GAME CAPTURES: a world, a control scheme, the game's interface,
        /// and none of the menus that free the pointer. The modern look mode is captured anyway.
        /// </summary>
        private bool WantsCapture()
        {
            if (!_focused || _scene.Scheme == null)
                return false;

            if (_lookLocked)
                return true;

            UWGameUI ui = _scene.GameUi;

            // The second game's session: the modern scheme's mouse look captures as in the game; the classic scheme captures for the
            // game's own pointer once its screen is up (UWGameScreenUw2), the system arrow before. Its menus free it as the first
            // game's do.
            if (_scene.Game.IsSecondGameWorld)
                return (_scene.Scheme.Current == UWControlScheme.SchemeEnum.Modern || _scene.Uw2.IsClassicActive)
                    && !Modern.IsMenuOpen && !_scene.Uw2.IsOptionsOpen
                    && !_scene.Screens.MenuBarHasPanel && !_scene.Screens.IsEffectsWindowOpen;

            if (!_scene.Session.World.HasWorld || ui == null)
                return false;

            return !_scene.IsScreenMenuOpen && !Modern.IsMenuOpen && !ui.Classic.IsOptionsOpen
                && !_scene.Screens.MenuBarHasPanel && !_scene.Screens.IsEffectsWindowOpen;
        }

        /// <summary>Takes up or lets go the capture as the game asks, and writes the Cursor's state - only
        /// when it is to change.</summary>
        private void Apply()
        {
            bool capture = WantsCapture();

            if (capture && !_motion.IsCaptured)
                Capture();
            else if (!capture && _motion.IsCaptured)
                Release();

            if (!capture && _focused)
                _lostToFocus = false;

            WriteCursor();
        }

        private void Capture()
        {
            if (_lostToFocus)
            {
                // Back from Alt+Tab: our pointer where it was.
                _lostToFocus = false;
                _motion.Capture(_keptAtFocus.x, _keptAtFocus.y, Screen.width, Screen.height);
            }
            else
            {
                Vector2 at = Position;

                _motion.Capture(at.x, at.y, Screen.width, Screen.height);
                _source = SourceEnum.Mouse;
            }

            if (_lookLocked)
                PlaceInMiddle();
        }

        private void Release()
        {
            bool warp = _focused;

            _keptAtFocus = new Vector2(_motion.X, _motion.Y);
            _motion.Release(warp);
            _lostToFocus = !_focused;

            // The Cursor first, then the warp: the system pointer is free to be put somewhere.
            WriteCursor();

            Mouse mouse = SystemMouse();
            Vector2 at = new Vector2(_motion.X, _motion.Y);

            if (warp && mouse != null)
                mouse.WarpCursorPosition(at);

            // The pad goes on from there (it placed the system pointer before 7.7B too).
            if (_padPlaced)
                _padPosition = at;

            if (_picture != null && !SystemArrow && !_script.PointerAt.HasValue)
                HandToSystem(_picture, _hotspot);
        }

        /// <summary>The Cursor's lock and visibility, written when they differ from what was written last.</summary>
        private void WriteCursor()
        {
            bool captured = _motion.IsCaptured;
            CursorLockMode lockMode = captured ? CursorLockMode.Locked : CursorLockMode.None;
            // HIDDEN UNDER THE LOADING COVER WITHOUT A WORLD: otherwise a switch to the second game would show the
            // system arrow over the black until its menu's pointer comes. Cases: the launch's black, a switch, a creation's end. A
            // conversation's fade in a world keeps the pointer as it is.
            bool visible = !captured && (_shown || SystemArrow) && !(_scene.Cover.IsShown && !_scene.Game.IsWorldRunning)
                && !_script.PointerAt.HasValue;

            if (SystemArrow && !_arrowWritten)
            {
                Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
                _handed = null;
                _arrowWritten = true;
            }
            else if (!SystemArrow)
            {
                // Written again when the arrow comes back (the session's screen gone, the main menu up).
                _arrowWritten = false;
            }

            if (!_written || _writtenLock != lockMode)
                Cursor.lockState = lockMode;

            if (!_written || _writtenVisible != visible)
                Cursor.visible = visible;

            _written = true;
            _writtenLock = lockMode;
            _writtenVisible = visible;
        }

        /// <summary>
        /// LINUX ONLY (UWIntroPlayer): a pointer hidden before the window is fully up
        /// is lost by the player and shows anyway, and writing the same value again does nothing - so while
        /// a sequence plays it is shown and hidden within one frame, twice a second. Only where the system
        /// pointer is to be hidden; the written state stays.
        /// </summary>
        public void ReassertHidden()
        {
            if (_written && _writtenVisible)
                return;

            Cursor.visible = true;
            Cursor.visible = false;
        }

        private void PlaceInMiddle()
        {
            _motion.Place(Screen.width * 0.5f, Screen.height * 0.5f, Screen.width, Screen.height);
        }

        // ------------------------------------------------- The frame (UWPointerDriver)

        /// <summary>The driver's start: the pad's mouse, the focus and the mouse's events.</summary>
        internal void Start()
        {
            _focused = Application.isFocused;

            Application.focusChanged -= OnFocus;
            Application.focusChanged += OnFocus;
            InputSystem.onEvent -= OnEvent;
            InputSystem.onEvent += OnEvent;

            SystemMouse();

            _padMouse = InputSystem.GetDevice(PadMouseName) as Mouse;

            if (_padMouse == null)
            {
                try
                {
                    _padMouse = InputSystem.AddDevice<Mouse>(PadMouseName);
                }
                catch (Exception error)
                {
                    Debug.LogWarning("UWPointer: no mouse for the gamepad's pointer (" + error.GetType().Name + ": " + error.Message + ").");
                }
            }

            RestoreCurrentMouse();
        }

        /// <summary>The driver's end (the game quits, the editor leaves play mode): the hooks and the pad's
        /// mouse go, so the editor does not keep a mouse of ours as its current one.</summary>
        internal void Stop()
        {
            Application.focusChanged -= OnFocus;
            InputSystem.onEvent -= OnEvent;

            if (_padMouse != null && _padMouse.added)
                InputSystem.RemoveDevice(_padMouse);

            _padMouse = null;
            _padButtons = 0;
        }

        /// <summary>
        /// ONCE A FRAME, FIRST (UWUpdateOrder.Pointer): the capture as the game asks; captured, ours moves by
        /// the mouse's counts times the speed and is held in the classic walk's window while that is asked,
        /// or stands in the middle in the look mode; free, it follows the system pointer.
        /// </summary>
        internal void Tick()
        {
            _focusClick.Tick(Time.realtimeSinceStartupAsDouble);
            RestoreCurrentMouse();
            Apply();

            if (!_motion.IsCaptured)
            {
                Mouse mouse = SystemMouse();

                if (mouse != null)
                {
                    Vector2 system = mouse.position.ReadValue();

                    _motion.FollowSystem(system.x, system.y);
                }

                return;
            }

            if (_lookLocked)
            {
                PlaceInMiddle();
                return;
            }

            Vector2 delta = Delta;

            if (delta.x != 0f || delta.y != 0f)
            {
                _motion.Move(delta.x, delta.y, _scene.Settings.PointerSpeed, Screen.width, Screen.height);
                _source = SourceEnum.Mouse;
            }
            else
            {
                // A smaller window keeps it inside as well.
                _motion.Place(_motion.X, _motion.Y, Screen.width, Screen.height);
            }

            ApplyClamp();
        }

        /// <summary>The pad's mouse becomes current with its events: the system's is made current again,
        /// so whoever asks Mouse.current keeps meeting the real one.</summary>
        private void RestoreCurrentMouse()
        {
            if (_padMouse == null || Mouse.current != _padMouse)
                return;

            if (_systemMouse == null || !_systemMouse.added)
            {
                _systemMouse = null;

                foreach (InputDevice device in InputSystem.devices)
                {
                    if (device is Mouse mouse && mouse != _padMouse)
                    {
                        _systemMouse = mouse;
                        break;
                    }
                }
            }

            if (_systemMouse != null)
                _systemMouse.MakeCurrent();
        }

        private void OnFocus(bool focused)
        {
            _focused = focused;

            // Back into the running game, the click on the window is not the game's; back into a menu it
            // clicks as any click there.
            if (focused && WantsCapture())
                _focusClick.FocusGained();
            else
                _focusClick.FocusLost();

            Apply();
        }

        /// <summary>The click that gives the focus back: its buttons taken out of the system mouse's events
        /// (UWFocusClick).</summary>
        private void OnEvent(InputEventPtr eventPtr, InputDevice device)
        {
            if (!_focusClick.IsWatching || !(device is Mouse mouse) || mouse == _padMouse)
                return;

            if (!eventPtr.IsA<StateEvent>() && !eventPtr.IsA<DeltaStateEvent>())
                return;

            try
            {
                bool down = DownIn(mouse.leftButton, eventPtr) || DownIn(mouse.rightButton, eventPtr)
                    || DownIn(mouse.middleButton, eventPtr);

                if (!_focusClick.Swallows(down, Time.realtimeSinceStartupAsDouble))
                    return;

                mouse.leftButton.WriteValueIntoEvent(0f, eventPtr);
                mouse.rightButton.WriteValueIntoEvent(0f, eventPtr);
                mouse.middleButton.WriteValueIntoEvent(0f, eventPtr);
            }
            catch (Exception)
            {
                // An event of a format the mouse does not read: left as it is.
            }
        }

        private static bool DownIn(ButtonControl button, InputEventPtr eventPtr)
        {
            return button.ReadValueFromEvent(eventPtr, out float value) && value >= 0.5f;
        }
    }
}
