using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnderworldRevisited.Uw2;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE PLAYER'S INPUT, turned into the one command a frame of the original takes (the keyboard
    /// poll seg034_2F89_1DA, the pointer scheme seg034_2F89_4E): the walk of both schemes and the pad,
    /// the fly keys, the jump (handed to the stepper, which keeps it for the next step), the cursor
    /// walk of the original scheme with its right-click jump, and the easy movement's keys and repeat.
    /// The movement owns it and asks it once
    /// per frame, in its own Update, so the input and the motion it drives cannot run in either order.
    /// The movement keeps what the input asks for: the easy step itself (TryEasyMovement, the session's, which asks this
    /// input through IUWMovementInput) and the motion abilities.
    /// </summary>
    public sealed class UWPlayerInput : IUWMovementInput
    {
        private readonly UWPlayerMovement _host;

        private UWModernUi Modern => _host.Scene.Modern;

        private UWInput Input => _host.Scene.Input;
        private readonly UWControlScheme _scheme;
        private UWGameUI _gameUi;
        private UWItemDrag _itemDrag;
        private UWControls.PlayerActions _input;

        public UWPlayerInput(UWPlayerMovement host, UWControlScheme scheme)
        {
            _host = host;
            _scheme = scheme;
        }

        /// <summary>The movement's Start: the game UI and the controls exist then.</summary>
        public void Bind(UWGameUI gameUi, UWControls.PlayerActions input)
        {
            _gameUi = gameUi;
            _input = input;
        }

        /// <summary>
        /// Original scheme: is a cursor movement in progress? UWGameUI needs this so that the
        /// brief exit from the tiny game window while dragging, typical for the original, does
        /// not immediately snap back to the centre position.
        /// </summary>
        public bool IsCursorMovementInProgress { get; private set; }

        /// <summary>Did the current left-button press begin inside the 3D viewport?</summary>
        private bool _cursorDragStartedInViewport;

        /// <summary>The movement's step ends the walk (IUWMovementInput): the cursor walk.</summary>
        public void EndWalk()
        {
            EndCursorWalk();
        }

        /// <summary>Without a world, or while a modal window holds the controls: no cursor walk.</summary>
        public void EndCursorWalk()
        {
            IsCursorMovementInProgress = false;
            _cursorDragStartedInViewport = false;
        }

        private int _jumpClickFrame = -1;

        private bool _jumpClickLatched;

        /// <summary>
        /// Original scheme: a right click while moving with the held left button makes the player
        /// jump, and that click does nothing else - no look, no use, no pickup, no attack.
        /// True from the press until the right button is up again. Evaluated at most
        /// once per frame, whichever component asks first, so all consumers agree.
        /// </summary>
        public bool ConsumesRightClick()
        {
            if (!Input.Pointer.HasMouse)
                return false;

            if (_jumpClickFrame != Time.frameCount)
            {
                _jumpClickFrame = Time.frameCount;

                // In the fight mode both buttons drive on and the right one attacks (seg034_2F89_4E,
                // UWPlayerMotion.PointerDrives) - the click is not the jump's then.
                if (Input.Mouse.RightPressed)
                    _jumpClickLatched = IsCursorMoving() && !IsFightMode();
                else if (!Input.Mouse.RightHeld && !Input.Mouse.RightReleased)
                    _jumpClickLatched = false;
            }

            return _jumpClickLatched;
        }

        /// <summary>The fight mode of the original scheme (the drawn weapon, PD[0x5F] bit 1).</summary>
        private bool IsFightMode()
        {
            return _host.Scene.Controller.IsFightMode;
        }

        /// <summary>A press that pages a long text, or comes while its last page's click is held: it never starts
        /// a walk (scroll_wait's mouse_release, uw1 SCROLLIO.C:102-121).</summary>
        private bool PressPages()
        {
            return _host.Scene.Scroll.HoldsInput;
        }

        /// <summary>Left button held with a press that started in the viewport, original scheme. The second game's
        /// walk too (a right click to jump while walking by pointer works there as well; mous_in_3d
        /// breaks off with the left button down in both games, uw2 ui/INTERACT.C:483) - its first-game interface is
        /// not set up there.</summary>
        private bool IsCursorMoving()
        {
            return _scheme != null && !_host.Scene.IsModernScheme
                && (_gameUi != null || _host.Scene.Game.IsSecondGameWorld) && Input.Mouse.LeftHeld && _cursorDragStartedInViewport;
        }

        /// <summary>
        /// THE EASY MOVEMENT on the keyboard: shift with W, S, A, D and X (UWEasyMovement holds
        /// the rule and where it comes from; the four are whatever keys
        /// the walk and the turn lie on, UWKeyBindings.ApplyEasySteps) - in the modern scheme its own
        /// modifier instead (UWControls.EasyModifier, Left Alt), Shift walks slowly there. Returns whether the
        /// modifier claims the movement keys this frame - then the ordinary walking stays still,
        /// otherwise one would step and walk at once.
        /// </summary>
        public bool ReadEasyMovement()
        {
            UnityEngine.InputSystem.Keyboard keyboard = Input.Keyboard;
            bool modifier = _host.Scene.IsModernScheme
                ? _input.EasyModifier.IsPressed()
                : keyboard != null && keyboard.shiftKey.isPressed;

            if (keyboard == null || !modifier)
            {
                ReleaseEasyMovementIfIdle();

                return false;
            }

            if (_input.EasyTurnLeft.IsPressed())
                HoldEasyMovement(UWEasyMovement.CommandTurnLeft);
            else if (_input.EasyTurnRight.IsPressed())
                HoldEasyMovement(UWEasyMovement.CommandTurnRight);
            else if (_input.EasyForward.IsPressed())
                HoldEasyMovement(UWEasyMovement.CommandRunForward);
            else if (_input.EasyWalkForward.IsPressed())
                HoldEasyMovement(UWEasyMovement.CommandStepForward);
            else if (_input.EasyBack.IsPressed())
                HoldEasyMovement(UWEasyMovement.CommandStepBack);
            else
                ReleaseEasyMovementIfIdle();

            return true;
        }

        /// <summary>
        /// A HELD KEY OR ARROW REPEATS, as in the original. The first call
        /// steps at once, every further one when the interval has passed; a different command
        /// starts over. How long the interval is comes from the settings
        /// (UWUserSettings.EasyMovementInterval) - the original's own pace is too fast to aim
        /// with, see UWEasyMovement.DefaultRepeatSeconds.
        ///
        /// Called every frame while the key or the mouse button is down, by the movement for the
        /// keys and by the compass (UWHudCompass, UWModernHudInput) for the three arrows. The repeat is UWRepeat's:
        /// the interval as the first delay and between the steps, each counted from
        /// the step before, on the game's clock (Time.time).
        /// </summary>
        public void HoldEasyMovement(int command)
        {
            _easyHoldFrame = Time.frameCount;

            float interval = _host.Scene.Settings.EasyMovementInterval;

            _easyRepeat.Delay = interval;
            _easyRepeat.Every = interval;

            // The commands run from -2 to 2: shifted, so that none is the repeat's "nothing held".
            if (_easyRepeat.Hold(command + EasyCommandShift, Time.time))
                _host.TryEasyMovement(command);
        }

        /// <summary>Lets go of the repeat unless someone asked for it in this frame or the one
        /// before - the compass and the movement update in an order that is not fixed. (Which caller
        /// holds the step is told by the frame; the repeat's timing is the clock's.)</summary>
        private void ReleaseEasyMovementIfIdle()
        {
            if (_easyRepeat.Held != 0 && _easyHoldFrame < Time.frameCount - 1)
                _easyRepeat.Reset();
        }

        private const int EasyCommandShift = 10;

        private readonly UWRepeat _easyRepeat = new UWRepeat(UWEasyMovement.DefaultRepeatSeconds, UWEasyMovement.DefaultRepeatSeconds,
            UWRepeat.RuleEnum.FromNow);

        private int _easyHoldFrame = -2;

        /// <summary>The bits that matter here - the same values as in UWCharacter.</summary>
        private const int LevitateBit = UWPlayerSpells.LevitateBit;

        private const int FlyBit = UWPlayerSpells.FlyBit;

        /// <summary>
        /// THE ONE COMMAND OF THE FRAME, as the original's input gives it (MotionCommand_75A with
        /// Walk_763 and TurnInput_765): the jump first (J or Space, the right click of a cursor walk;
        /// with shift the standing jump, command 6 - TWO JUMPS as in the original:
        /// "j jumps up and Shift + j jumps forward"), then the fly keys under Levitate or
        /// Fly (the original's E and Q, commands 0xC and 0xD), then the scheme's walk. The jump is not
        /// gated by water or the air here: CalculateMotionFromCommand takes it anywhere, and the
        /// states do the rest (a jump while levitating is a hop that the decay swallows).
        /// </summary>
        public void BuildCommand(UWPlayerMotion motion, bool easyHeld, UWMotionStepper stepper)
        {
            bool typing = _host.Scene.InputLayers.HoldsLetters;

            ReadWalkSlowToggle();
            bool jumpClick = Input.Mouse.RightPressed && ConsumesRightClick();

            // A JUMP IS A PRESS, AND A PRESS MUST WAIT FOR A STEP: with 16-tick steps only every fourth rendered frame
            // at 60 Hz runs a step, and a press in a frame without one would be gone by the next. So the
            // jump is kept until the next step takes it (UWMotionStepper), whatever the walk does.
            if (!typing && (_input.Jump.WasPressedThisFrame() || jumpClick || PadJumps()))
            {
                bool shift = Input.IsShiftHeld;

                // In the modern scheme Shift is the slow walk: a jump on the move is the
                // jump, the standing one only from a standstill - the standing jump does nothing while
                // the player moves (UWPlayerMotion.MotionFromCommand).
                if (shift && _scheme != null && _host.Scene.IsModernScheme && MoveInput().sqrMagnitude >= 0.01f)
                    shift = false;

                stepper.PressJump(shift ? UWPlayerMotion.Command.StandingJump : UWPlayerMotion.Command.Jump);
            }

            // Shift held: the walk keys belong to the easy movement this frame.
            if (easyHeld)
                return;

            bool modern = _scheme != null && _host.Scene.IsModernScheme;

            if ((_host.MagicalMotionAbilities & (LevitateBit | FlyBit)) != 0)
            {
                float hover = modern ? _input.ModernHover.ReadValue<float>() : _input.HoverHeight.ReadValue<float>();

                if (hover > 0.01f)
                {
                    motion.MotionCommand = UWPlayerMotion.Command.FlyUp;

                    return;
                }

                if (hover < -0.01f)
                {
                    motion.MotionCommand = UWPlayerMotion.Command.FlyDown;

                    return;
                }
            }

            if (modern)
                BuildModernCoreCommand(motion);
            else
                BuildOriginalCoreCommand(motion);
        }

        /// <summary>
        /// THE GAMEPAD IN THE CLASSIC SCHEME: the usual two sticks as in the modern scheme: the RIGHT stick sideways TURNS, as
        /// A and D do there (up and down it tilts the view a step, UWPlayerLook).
        /// </summary>
        private float ClassicTurn()
        {
            // Not while the stick moves the gamepad's pointer (UWGamepadPointer) or the letter grid has it (UWLetterGrid).
            float stick = Input.PadPointer.IsDriving || Input.Letters.TakesDirections ? 0f : _input.LookStick.ReadValue<Vector2>().x;

            return Mathf.Clamp(_input.Turn.ReadValue<float>() + stick, -1f, 1f);
        }

        /// <summary>The strafe keys plus the LEFT stick pushed well sideways - Move's x axis counts only
        /// while the stick drives it, so a key the player bound for the modern strafe does not slide
        /// here, and only past half, so walking forward a little askew does not slide either (the
        /// original's slide takes the place of the walk).</summary>
        private float ClassicStrafe()
        {
            float stick = UWGamepad.IsFromGamepad(_input.Move) ? MoveInput().x : 0f;

            return Mathf.Clamp(_input.Strafe.ReadValue<float>() + (Mathf.Abs(stick) >= 0.5f ? Mathf.Sign(stick) : 0f), -1f, 1f);
        }

        /// <summary>Move's value - without the gamepad's stick while it turns the wheel over a window
        /// (UWGamepadPointer.StickScrolls); the keys still walk.</summary>
        private Vector2 MoveInput()
        {
            if (Input.PadPointer.StickScrolls && UWGamepad.IsFromGamepad(_input.Move))
                return Vector2.zero;

            return _input.Move.ReadValue<Vector2>();
        }

        /// <summary>The gamepad's Y jumps.</summary>
        private bool PadJumps()
        {
            return !Input.IsTextEntryActive && _input.PadJump.WasPressedThisFrame();
        }

        /// <summary>The walk for a stick: the run scaled by its deflection (UWGamepad) - the keys and
        /// a full stick give the run itself, the modern slow walk no more than the original's S
        /// (UWPlayerMotion.WalkSlow).</summary>
        private int StickWalk(Vector2 direction)
        {
            int walk = Mathf.Max(1, Mathf.RoundToInt(UWPlayerMotion.WalkRun * Mathf.Clamp01(direction.magnitude)));

            return IsWalkingSlow() ? Mathf.Min(walk, UWPlayerMotion.WalkSlow) : walk;
        }

        /// <summary>The slow walk switched on by the key (UWUserSettings.WalkSlowToggle).</summary>
        private bool _walkSlowOn;

        /// <summary>Another key or a mouse button went down while the slow-walk key was held -
        /// Shift+F2, Shift and a click to split a stack -, or the free pointer was on a window: its
        /// release does not switch.</summary>
        private bool _walkSlowChord;

        /// <summary>
        /// THE SLOW-WALK KEY (UWControls.WalkSlow; issue 4): held it walks slowly, or with
        /// the toggle setting each release switches the slow walk. The switch waits for the release
        /// and skips it when another key or a mouse button was pressed meanwhile, and when the free
        /// pointer lay on a window at the press or the release (Shift is the
        /// windows' own there) - whatever key the action is bound to.
        /// </summary>
        private void ReadWalkSlowToggle()
        {
            if (!_host.Scene.Settings.WalkSlowToggle || _scheme == null || !_host.Scene.IsModernScheme)
            {
                _walkSlowOn = _host.Scene.Settings.WalkSlowToggle && _walkSlowOn;

                return;
            }

            // The press frame only asks for the pointer: its own key went down then, and the walk
            // keys held from before do not count.
            if (_input.WalkSlow.WasPressedThisFrame())
                _walkSlowChord = PointerOnWindow();
            else if (_input.WalkSlow.IsPressed() && !_walkSlowChord)
                _walkSlowChord = OtherInputPressed();

            if (_input.WalkSlow.WasReleasedThisFrame() && !_walkSlowChord && !PointerOnWindow())
                _walkSlowOn = !_walkSlowOn;
        }

        /// <summary>A key or a mouse button pressed in this frame.</summary>
        private bool OtherInputPressed()
        {
            if (Input.Pointer.HasMouse && (Input.Pointer.LeftPressed || Input.Pointer.RightPressed
                || Input.Pointer.MiddlePressed))
                return true;

            UnityEngine.InputSystem.Keyboard keyboard = Input.Keyboard;

            if (keyboard == null)
                return false;

            foreach (UnityEngine.InputSystem.Controls.KeyControl key in keyboard.allKeys)
            {
                if (key != null && key.wasPressedThisFrame)
                    return true;
            }

            return false;
        }

        /// <summary>The free modern pointer lies on one of the windows (UWModernUi.IsOverUi).</summary>
        private bool PointerOnWindow()
        {
            return Modern.Pointer.IsFree && Input.Pointer.HasMouse && Modern.IsOverUi(Input.Pointer.Position);
        }

        /// <summary>The slow walk, of the modern scheme only - the classic one's Shift is the easy movement.</summary>
        private bool IsWalkingSlow()
        {
            if (_scheme == null || !_host.Scene.IsModernScheme)
                return false;

            return _host.Scene.Settings.WalkSlowToggle ? _walkSlowOn : _input.WalkSlow.IsPressed();
        }

        /// <summary>
        /// WASD of the modern scheme: forward is the run (Walk 0x70, which gives 822 of the 940),
        /// back the original's back command (0xBC - a fifth of the forward speed, not the half the
        /// controller path had), the strafes the slides (0xEB, a quarter). A DIAGONAL has no
        /// command in the original; the port's Free command walks at the run along the stick's
        /// angle from the view (UWPlayerMotion.FreeOffset). The mouse look turns the transform
        /// itself (UWPlayerLook), the frame takes the yaw from there.
        /// </summary>
        private void BuildModernCoreCommand(UWPlayerMotion motion)
        {
            Vector2 direction = MoveInput();

            if (direction.sqrMagnitude < 0.01f)
                return;

            bool side = Mathf.Abs(direction.x) > 0.01f;
            bool along = Mathf.Abs(direction.y) > 0.01f;

            if (along && !side)
            {
                motion.MotionCommand = direction.y > 0f ? UWPlayerMotion.Command.Walk : UWPlayerMotion.Command.Back;
                motion.Walk = StickWalk(direction);

                return;
            }

            if (side && !along)
            {
                motion.MotionCommand = direction.x > 0f ? UWPlayerMotion.Command.SlideRight : UWPlayerMotion.Command.SlideLeft;
                // The walk for the slide too: Modern runs it at three quarters of the walk, so the slow
                // walk slows it; the core's slides keep their own speed.
                motion.Walk = StickWalk(direction);

                return;
            }

            motion.MotionCommand = UWPlayerMotion.Command.Free;
            motion.Walk = StickWalk(direction);
            motion.FreeOffset = UWViewpoint.DegreesToAngle(Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg) & 0xFFFF;
        }

        /// <summary>The pointer scheme's walk and turn of the last driving frame - the jump with
        /// both buttons keeps them (seg034_2F89_4E does not clear them there).</summary>
        private int _pointerWalk;

        private int _pointerTurn;

        /// <summary>
        /// The original scheme: with the left button held and the press begun in the viewport the
        /// pointer drives with the original's own values (UWPlayerMotion.PointerCommand, from the
        /// pointer's pixel in the 172 by 113 area, UWPointerZones.CursorAreaX/Y). Both buttons outside
        /// the fight mode jump, on the run and again on every landing while held
        /// (UWPlayerMotion.PointerJumpCommand); in the fight mode they drive on. Without the pointer
        /// the keys: W and S, the turn keys, the strafe keys.
        /// </summary>
        private void BuildOriginalCoreCommand(UWPlayerMotion motion)
        {
            // Lazy instead of in Start(): UWItemDrag is only created later at runtime via
            // AddComponent (UWFrontEndUw1.InitialiseUi), at a point in time that is not
            // guaranteed relative to this Start() - a one-time Start() lookup could
            // therefore permanently cache null.
            if (_itemDrag == null)
                _itemDrag = _host.GetComponentInChildren<UWItemDrag>();

            // While UWItemDrag drags an item from the backpack onto the paper doll (same
            // mouse button as the cursor movement), crossing the 3D viewport must not
            // move the player at the same time - otherwise one starts walking while equipping.
            // Only while the button is HELD: an item that merely sticks to the pointer leaves the
            // left button to walking.
            bool heldDrag = _itemDrag != null && _itemDrag.IsHeldDrag;

            // While a spell waits for its target, the character KEEPS walking: in the original
            // the left button remains movement.
            //
            // It triggers NOTHING in the process - the spell stays pending, targeting in the
            // viewport is done with the right button only.
            // ONLY A PRESS THAT STARTED IN THE VIEWPORT moves. A left click on the panels (backpack,
            // runes, compass) does not count as a cursor drag: the pointer would be clamped into the
            // viewport and the player would stop, even while walking with the keyboard. Once started,
            // the drag may leave the viewport.
            // The left button is read through UWMouseButtons: a click under a held right button is
            // ignored there, everywhere.
            //
            // THE SECOND GAME'S SESSION drives in its own screen's window, 208 by 128
            // (UWGameScreenUw2); the first game's interface stays uninitialised there.
            UWGameScreenUw2 uw2Screen = _host.Scene.Game.IsSecondGameWorld ? _host.Scene.Uw2.Screen : null;

            // WHILE A TEXT PAGES the world and this frame stand still, so the paging's own presses never reach here: the drag
            // of a press from before the text must not drive once its last page comes with the button held.
            if (PressPages())
                _cursorDragStartedInViewport = false;

            if (!heldDrag && (_gameUi != null || uw2Screen != null) && Input.Mouse.LeftPressed && Input.Pointer.HasMouse)
                _cursorDragStartedInViewport = uw2Screen != null
                    ? uw2Screen.ClassicScreen.IsInViewWindow(Input.Pointer.Position)
                    : _gameUi.ClassicScreen.IsScreenPositionInGameArea(Input.Pointer.Position) && !PressPages();

            IsCursorMovementInProgress = !heldDrag && (_gameUi != null || uw2Screen != null) && Input.Mouse.LeftHeld
                && _cursorDragStartedInViewport;

            if (IsCursorMovementInProgress)
            {
                int buttons = 1 | (Input.Mouse.RightHeld ? 2 : 0);

                if (UWPlayerMotion.PointerDrives(buttons, IsFightMode()))
                {
                    UWPlayerMotion.Command command;

                    if (uw2Screen != null)
                        UWPlayerMotion.PointerCommand(uw2Screen.Pointer.CursorAreaX, uw2Screen.Pointer.CursorAreaY,
                            UWPointerCursorUw2.CursorAreaWidth, UWPointerCursorUw2.CursorAreaHeight,
                            out command, out _pointerWalk, out _pointerTurn);
                    else
                        UWPlayerMotion.PointerCommand(_gameUi.PointerZones.CursorAreaX, _gameUi.PointerZones.CursorAreaY,
                            UWPlayerMotion.PointerAreaWidth, UWPlayerMotion.PointerAreaHeight,
                            out command, out _pointerWalk, out _pointerTurn);

                    motion.MotionCommand = command;
                    motion.Walk = _pointerWalk;
                    motion.TurnInput = _pointerTurn;

                    return;
                }

                // Both buttons, no fight mode: the jump, with the last walk and turn carrying on.
                motion.MotionCommand = motion.PointerJumpCommand;
                motion.Walk = _pointerWalk;
                motion.TurnInput = _pointerTurn;

                return;
            }

            // Without the pointer the keys: W and S forward and back, A and D TURN, sideways is on
            // the two keys next to X - that is closer to the original.
            float turn = ClassicTurn();
            float forward = MoveInput().y;
            float strafe = ClassicStrafe();

            if (Mathf.Abs(strafe) > 0.01f)
            {
                motion.MotionCommand = strafe > 0f ? UWPlayerMotion.Command.SlideRight : UWPlayerMotion.Command.SlideLeft;

                return;
            }

            if (forward < -0.01f)
            {
                motion.MotionCommand = UWPlayerMotion.Command.Back;

                return;
            }

            if (forward > 0.01f || Mathf.Abs(turn) > 0.01f)
            {
                motion.MotionCommand = UWPlayerMotion.Command.Walk;
                motion.Walk = forward > 0.01f ? StickWalk(new Vector2(0f, forward)) : 0;
                motion.TurnInput = Mathf.RoundToInt(Mathf.Clamp(turn, -1f, 1f) * UWPlayerMotion.TurnInputStep);
            }
        }
    }
}
