using UnderworldRevisited.Uw1;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE GAMEPAD'S POINTER (stage 2 of the gamepad, "as Assassin's Creed does in
    /// its menus"): the look stick moves the system pointer, A clicks (held: drags; RT too, for the
    /// index finger to hold while the thumb steers; LT likewise for X), X is the right
    /// button, the WALK STICK turns the wheel while the pointer is over a window or a window holds
    /// the world (the d-pad keeps its work in both modes; StickScrolls, UWPlayerInput.MoveInput stops the
    /// walk meanwhile). The pad drives THE POINTER
    /// (UWPointer.MoveTo: in the game our own, in the menus the system's by a warp) and presses its own
    /// mouse's buttons and wheel (UWPointer.PadButton, PadWheel), so every window
    /// works as with the mouse.
    ///
    /// WHEN: R3 switches it on and off (the modern scheme frees or locks its pointer with it,
    /// UWModernPointer); on its own while a window holds the world - the game menu, the options, the
    /// map, a conversation, the character creation, the manual (UWControlScheme.IsUIModalOpen,
    /// IsConversationOpen) - and with no scheme at all. While it drives, the stick does not turn the
    /// view (UWPlayerLook, UWPlayerInput.ClassicTurn), and the gamepad buttons it uses do not do
    /// their other work: the PadPointer context (UWInput.PadPointerTakes) - A's use, X's look,
    /// RT's strike, LT's cast, as the pointer's buttons are bound.
    /// </summary>
    // LATE IN THE FRAME: what waits for a pad press owns it before the pointer (UWInputLayers), so the pointer does not click with it as well.
    [DefaultExecutionOrder(UWUpdateOrder.GamepadPointer)]
    public class UWGamepadPointer : UWSceneBehaviour
    {
        /// <summary>Switched on by R3.</summary>
        public bool IsOn { get; private set; }

        private int _drivingFrame = -1;

        private bool _driving;

        /// <summary>The pointer at full deflection crosses this many screen heights a second.</summary>
        private const float ScreensPerSecond = 1.1f;

        /// <summary>The wheel repeats while the d-pad is held: the first repeat after this, then every
        /// WheelRepeatSeconds.</summary>
        private const float WheelDelaySeconds = 0.35f;

        private const float WheelRepeatSeconds = 0.08f;

        // Where the pad put the pointer and whether its position counts are UWPointer's: PadOwnsPosition,
        // PadPosition, PadPlaced, MoveTo.

        private bool _leftDown;

        private bool _rightDown;

        /// <summary>The wheel's repeat (UWRepeat): each repeat Every after the last one's due time.</summary>
        private readonly UWRepeat _wheelRepeat = new UWRepeat(WheelDelaySeconds, WheelRepeatSeconds, UWRepeat.RuleEnum.Accumulate);

        private bool _clicks;

        private bool _stickScrolls;

        /// <summary>The walk stick turns the wheel instead of walking this frame: the pointer drives and
        /// lies on a window - the modern interface's, the classic one outside the view - or a window
        /// holds the world (the menu, a conversation).</summary>
        public bool StickScrolls
        {
            get
            {
                Refresh();
                return _stickScrolls;
            }
        }

        /// <summary>The stick moves the pointer this frame (worked out once a frame).</summary>
        public bool IsDriving
        {
            get
            {
                Refresh();
                return _driving;
            }
        }

        /// <summary>
        /// The pad's mouse buttons work this frame: while the pointer drives, and IN THE CLASSIC SCHEME
        /// always - its pointer is free anyway, so A, RB and RT are the left button and X, LB and LT
        /// the right one there even with the stick turning the view. The wheel
        /// only while it drives.
        /// </summary>
        public bool ClicksActive
        {
            get
            {
                Refresh();
                return _clicks;
            }
        }

        private int _steppedFrame = -10;

        private int _yieldFrame = -10;

        /// <summary>A menu stepped by the pad is open (this frame or the last, UWPadEntryStepper): the stick neither walks nor
        /// scrolls.</summary>
        public bool IsMenuStepped => Time.frameCount - _steppedFrame <= 1;

        /// <summary>The walk stick is the wheel's, not the menu's (this frame or the last): the pointer stands on the area the menu
        /// gave for scrolling.</summary>
        private bool StickYields => Time.frameCount - _yieldFrame <= 1;

        /// <summary>A menu's entries are stepped this frame (UWPadEntryStepper).</summary>
        public void NoteMenuStepped()
        {
            _steppedFrame = Time.frameCount;
        }

        /// <summary>The pointer stands on the menu's area for the wheel this frame.</summary>
        public void NoteStickYields()
        {
            _yieldFrame = Time.frameCount;
        }

        /// <summary>
        /// THE FRAME'S DECISION, before anyone asks (UWPointerDriver, the first script of
        /// the frame): whether the pointer drives, has its buttons (the PadPointer context) and scrolls -
        /// once a frame, the same for every reader. The pointer's own Update decides again after R3.
        /// </summary>
        public void DecideFrame()
        {
            Refresh();
        }

        private void Refresh()
        {
            if (_drivingFrame == Time.frameCount)
                return;

            _drivingFrame = Time.frameCount;
            _driving = ComputeDriving(out bool free);

            UWControlScheme scheme = Scene.ControlScheme;

            _clicks = UWPressOwners.PadPointerContext(_driving, free, scheme != null, Scene.IsModernScheme)
                == UWInputContext.PadPointer;
            _stickScrolls = _driving && IsOverWindow(scheme);
        }

        private bool IsOverWindow(UWControlScheme scheme)
        {
            // An open context menu has the stick for its entries, wherever it stands (UWModernBags).
            if (IsHeldByWindow(scheme) || Modern.IsBagMenuOpen || Modern.IsBagSplitOpen
                || IsMenuStepped)
                return true;

            Vector2 at = Input.Pointer.Position;

            // A window of the modern UI, or outside the classic view window (IUWUiScheme).
            return Scene.UiScheme.IsPointerOverInterface(at);
        }

        private bool IsHeldByWindow(UWControlScheme scheme)
        {
            return scheme == null || scheme.IsUIModalOpen || scheme.IsConversationOpen;
        }

        /// <summary>free: nothing else has the pad's buttons (the grid, a classic prompt), the
        /// pointer is not locked. The rule is UWPressOwners.PadPointerDrives; the
        /// states are read here.</summary>
        private bool ComputeDriving(out bool free)
        {
            // NOT BY THE POINTER'S VISIBILITY: the classic drag hides the pointer behind the thing's
            // icon (UWDragIcon.Hold, from UWItemDrag.BeginActualDrag), and taking that for "off" would let the button go at once
            // - the thing would fall back, and in a container the neighbour would seem to be taken. The letter grid has the pad while it is up (UWLetterGrid), the classic
            // count and yes/no prompts read it themselves (UWItemDrag, UWPromptController). The modern look mode:
            // in the game the system pointer is always captured.
            UWSceneObjects objects = Scene;
            UWControlScheme scheme = objects.ControlScheme;
            bool yesNoOnPad = objects.Prompts.IsAskingYesNo
                && (scheme == null || objects.UiScheme.Policy.PadButtonsAnswerYesNo);

            // THE MODERN SCHEME'S FREE POINTER IS THE PAD'S as well, however it was freed (with the
            // pointer freed, RT, RB, LT and LB would otherwise do their game work instead).
            bool modernFree = objects.UiScheme.IsPointerUnlocked;

            return UWPressOwners.PadPointerDrives(Input.Pointer.IsLookLocked, Input.Letters.IsShown,
                (objects.ItemDrag != null && objects.ItemDrag.IsAskingCount) || objects.Uw2.IsAskingCount, yesNoOnPad, IsOn, modernFree,
                IsHeldByWindow(scheme), out free);
        }

        /// <summary>Whether a control is one of the pointer's buttons - bound to its click or its right
        /// button (PadClick, PadContext). In the PadPointer context such a pad press is the pointer's
        /// (UWInput.PadPointerTakes).</summary>
        public bool IsPointerButton(InputControl control)
        {
            UWControls controls = Controls();

            if (controls == null || control == null)
                return false;

            UWControls.PlayerActions player = controls.Player;

            return BoundTo(player.PadClick, control) || BoundTo(player.PadContext, control);
        }

        private static bool BoundTo(InputAction action, InputControl control)
        {
            foreach (InputControl bound in action.controls)
            {
                if (bound == control)
                    return true;
            }

            return false;
        }

        private UWControls Controls()
        {
            UWControlScheme scheme = Scene.ControlScheme;

            return scheme != null && scheme.Controls != null ? scheme.Controls : Input.AnyControls;
        }

        private void Update()
        {
            UWControls controls = Controls();

            if (controls == null)
                return;

            UWControls.PlayerActions player = controls.Player;
            UWControlScheme scheme = Scene.ControlScheme;
            bool modern = scheme != null && Scene.IsModernScheme;

            // The modern pointer locked some other way (the right mouse button): R3's state goes.
            if (IsOn && modern && !scheme.IsPointerFree && !IsHeldByWindow(scheme))
                IsOn = false;

            if (player.PadPointer.WasPressedThisFrame() && !IsHeldByWindow(scheme))
                Toggle(scheme, modern);

            // Worked out again after R3.
            _drivingFrame = -1;

            if (!ClicksActive)
            {
                LetGo();
                return;
            }

            if (IsDriving)
            {
                Move(player.LookStick.ReadValue<Vector2>());
                Wheel(player);
            }
            else
            {
                _wheelRepeat.Reset();
            }

            Button(player.PadClick, false, ref _leftDown);
            Button(player.PadContext, true, ref _rightDown);
        }

        /// <summary>R3: in the modern scheme its pointer frees or locks with it, whoever freed it
        /// (locking puts back what hangs on it, or stays free if there is no room - UWModernPointer.Lock);
        /// in the classic one the pointer is always free, only the stick changes over.</summary>
        private void Toggle(UWControlScheme scheme, bool modern)
        {
            if (modern)
            {
                if (!scheme.IsPointerFree)
                {
                    Modern.Pointer.Free(true);
                    Modern.Pointer.PadHoldsLock = false;
                    IsOn = true;
                }
                else if (Modern.Pointer.Lock())
                {
                    Modern.Pointer.PadHoldsLock = true;
                    IsOn = false;
                }

                return;
            }

            IsOn = !IsOn;
        }

        private float _rightSentAt = -10f;

        private bool _rightHeld;

        /// <summary>The right mouse button now down or just pressed is the pad's: the modern pointer
        /// does not switch on it (UWModernPointer.Tick) - R3 does that for the pad.</summary>
        public bool IsPadRightButton => _rightHeld || Time.unscaledTime - _rightSentAt < 0.25f;

        private void Move(Vector2 stick)
        {
            if (!Input.Pointer.HasMouse || stick.sqrMagnitude < 0.0001f)
                return;

            // From where the pointer is (UWPointer.Position: ours in the game, where the mouse moves it too;
            // in the menus the pad's own place while it was used last, else the system pointer's).
            Vector2 at = Input.Pointer.Position;

            // Faster the further out, so small moves stay fine (the deflection once more).
            float speed = ScreensPerSecond * Screen.height * Settings.StickLookSpeed * stick.magnitude;

            at += stick * (speed * Time.unscaledDeltaTime);
            at.x = Mathf.Clamp(at.x, 0f, Screen.width - 1f);
            at.y = Mathf.Clamp(at.y, 0f, Screen.height - 1f);

            // THE CLASSIC WALK BY THE POINTER (a left button held in the view): the pointer stays inside the
            // original's view window (UWPointerZones). Our own pointer has one position, which UWPointer.MoveTo
            // holds in the window as well.
            UWGameUI ui = Scene.GameUi;

            if (ui != null && Scene.PlayerMovement != null && Scene.PlayerMovement.PlayerInput.IsCursorMovementInProgress)
            {
                Rect view = ui.ClassicScreen.MovementAreaRect;

                at.x = Mathf.Clamp(at.x, view.xMin, view.xMax);
                at.y = Mathf.Clamp(at.y, view.yMin, view.yMax);
            }

            Input.Pointer.MoveTo(at, UWPointer.SourceEnum.Pad);
        }

        /// <summary>A pad button that clicks (right: the right mouse button) - on the pad's own mouse
        /// (UWPointer.PadButton).</summary>
        private void Button(InputAction action, bool right, ref bool down)
        {
            // A press a place waiting for a pad press owns clicks nothing (UWInputLayers).
            if (!down && action.WasPressedThisFrame() && UWGamepad.IsFromGamepad(action) && Scene.InputLayers.PointerClicks)
            {
                Input.Pointer.PadButton(right, true);
                down = true;

                if (right)
                    _rightSentAt = Time.unscaledTime;
            }
            else if (down && !action.IsPressed())
            {
                Input.Pointer.PadButton(right, false);
                down = false;

                if (right)
                    _rightSentAt = Time.unscaledTime;
            }

            if (right)
                _rightHeld = down;
        }

        /// <summary>The walk stick up and down over a window: a notch on the push, then repeating,
        /// faster the further out (StickScrolls).</summary>
        private void Wheel(UWControls.PlayerActions player)
        {
            // Not under an open context menu: there the stick steps through the entries (UWModernBags).
            float stick = StickScrolls && !Modern.IsBagMenuOpen && !Modern.IsBagSplitOpen
                && (!IsMenuStepped || StickYields)
                && UWGamepad.IsFromGamepad(player.Move)
                ? player.Move.ReadValue<Vector2>().y : 0f;

            if (Mathf.Abs(stick) < 0.35f)
            {
                _wheelRepeat.Reset();
                return;
            }

            int direction = stick > 0f ? 1 : -1;

            // A notch on the push, the first repeat WheelDelaySeconds later, then the faster the further
            // out (the stick as it is at the repeat). One key for both directions: a flip without the
            // dead zone between goes on with the repeat, as it did.
            _wheelRepeat.Every = Mathf.Lerp(0.22f, WheelRepeatSeconds, Mathf.InverseLerp(0.35f, 1f, Mathf.Abs(stick)));

            if (!_wheelRepeat.Tick(1, _wheelRepeat.Held == 0, true, Time.unscaledTime))
                return;

            Input.Pointer.PadWheel(direction);
        }

        /// <summary>A button still down when the pointer stops driving goes up.</summary>
        private void LetGo()
        {
            if (_leftDown)
                Input.Pointer.PadButton(false, false);

            if (_rightDown)
            {
                Input.Pointer.PadButton(true, false);
                _rightSentAt = Time.unscaledTime;
            }

            _leftDown = false;
            _rightDown = false;
            _rightHeld = false;
            _wheelRepeat.Reset();
        }

        private void OnDisable()
        {
            LetGo();
        }
    }
}
