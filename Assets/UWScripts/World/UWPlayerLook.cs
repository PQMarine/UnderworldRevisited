using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Free mouse look for the modern control scheme.
    ///
    /// Replaces two separate MouseLook instances (one for yaw on the player object,
    /// one for pitch on the camera) whose interplay only worked by following a doc-comment
    /// instruction ("Set the mouse look to use LookX... LookY..."). Misconfigured,
    /// either the body rotates along or the camera does not rotate at all - here there
    /// is only one correct wiring: yaw on the own transform, pitch on the
    /// assigned camera.
    ///
    /// In the original scheme the cursor movement itself turns (see UWPlayerMovement); tilting
    /// happens there only in fixed steps via the keys 1 to 3 (UpdateClassicPitch).
    /// </summary>
    // Before the movement: the frame's turn goes into the frame's walk (UWUpdateOrder).
    [DefaultExecutionOrder(UWUpdateOrder.Look)]
    public class UWPlayerLook : UWSceneBehaviour
    {
        [SerializeField]
        [Tooltip("Camera that is pitched. Leave empty to look up Camera.main on start.")]
        private Transform _cameraTransform;

        [SerializeField]
        private float _sensitivityX = 5f;

        [SerializeField]
        private float _sensitivityY = 5f;

        [Header("Gamepad stick (degrees per second at full deflection)")]
        [SerializeField]
        private float _stickSensitivityX = 180f;

        [SerializeField]
        private float _stickSensitivityY = 180f;

        /// <summary>
        /// THE MODERN TURN KEYS' RATE: degrees per second while one is held, a fixed rate as at the stick's full deflection, so
        /// the same turn at any frame rate. Not scaled by the mouse's or the stick's speed setting.
        /// </summary>
        private const float KeyTurnDegreesPerSecond = 120f;

        [SerializeField]
        private float _minPitch = -60f;

        [SerializeField]
        private float _maxPitch = 60f;

        private UWControlScheme _scheme;
        private UWControls.PlayerActions _input;


        /// <summary>
        /// A HELD LOOK KEY REPEATS (GitHub issue 26): the original reads held keys from its key array no more often than every
        /// 30 ticks of its 1/256 s clock after the last key (Underworld Exhumed uw1 ui/MOUSE.C do_keyarray_input), so a held 1
        /// or 3 steps again about every 0.12 s.
        /// </summary>
        private const float ClassicLookRepeatSeconds = 30f / 256f;

        /// <summary>When a held look key steps again (unscaled time); infinity while none is held.</summary>
        private float _classicLookRepeatAt = float.PositiveInfinity;
        private float _pitch;
        private UWControlScheme.SchemeEnum _previousScheme = UWControlScheme.SchemeEnum.Modern;

        public Transform CameraTransform
        {
            get { return _cameraTransform; }
            set { _cameraTransform = value; }
        }

        /// <summary>The view's own pitch in degrees - what the camera's x angle rests at. The
        /// swimmer's view jitters around it (UWPlayerTerrain).</summary>
        public float Pitch
        {
            get { return _pitch; }
        }

        /// <summary>
        /// A pitch of the look (degrees, down positive as the camera's x angle) in the original's units, positive up:
        /// 0x10000 a circle, a step of the classic look 0x400 (chg_plyp). Rounded - the modern scheme's pitch is free.
        /// </summary>
        public static int PitchToOriginal(float degreesDown)
        {
            return -Mathf.RoundToInt(degreesDown * UWWorldScale.FullCircleUnits / 360f);
        }

        /// <summary>The original's units (positive up) in the camera's degrees (down positive): a step of 0x400 is 5.625.</summary>
        private static float UnitsToDegrees(int units)
        {
            return -units * 360f / UWWorldScale.FullCircleUnits;
        }

        /// <summary>THE VIEW'S PITCH IS THE SESSION PLAYER'S (UWViewPitch): the original's steps and the swing are its rules, this
        /// component draws them; the modern free look keeps its degrees here and writes them in (PublishPitch).</summary>
        private UWViewPitch ViewPitch => Scene.Session.PlayerState.Pitch;

        /// <summary>The modern free look's pitch to the session's player, rounded to the original's unit.</summary>
        private void PublishPitch()
        {
            ViewPitch.Take(PitchToOriginal(_pitch));
        }

        /// <summary>The body the view turns with (the same object): its motion core holds the heading.</summary>
        private UWPlayerMovement _body;

        private void Awake()
        {
            _scheme = GetComponent<UWControlScheme>();
            _body = GetComponent<UWPlayerMovement>();
        }

        private void Start()
        {
            if (_cameraTransform == null && Camera.main != null)
                _cameraTransform = Camera.main.transform;

            _input = _scheme.Controls.Player;

            // Straight ahead after a start or a load: the original keeps the pitch in its data segment, not in PLAYER.DAT.
            ResetPitch();
            _quietFrames = QuietFrames;
        }

        /// <summary>Frames in which the mouse does not turn the view: after the scene starts and after
        /// the pointer locks, the first deltas carry the jump of the pointer being caught.</summary>
        private const int QuietFrames = 3;

        private int _quietFrames;

        private bool _wasFree;

        private int _loadCount = -1;

        private void Update()
        {
            UWControlScheme.SchemeEnum current = _scheme.Current;

            // When the scheme changes, the view points straight ahead again - the free pitch of the
            // mouse matches none of the fixed steps, and vice versa.
            if (_previousScheme != current)
                ResetPitch();

            _previousScheme = current;

            // A game loaded (or begun): straight ahead, whether or not the scene was rebuilt.
            if (_loadCount != Scene.Game.Notes.LoadCount)
            {
                _loadCount = Scene.Game.Notes.LoadCount;
                ResetPitch();
                _quietFrames = QuietFrames;
            }

            // Under a menu or a screen the pointer is out too - the first deltas after it are quiet.
            if (_scheme.IsWorldInputBlocked)
            {
                _wasFree = true;
                return;
            }

            if (current != UWControlScheme.SchemeEnum.Modern)
            {
                UpdateClassicPitch();
                return;
            }

            // The pointer is out for the bags (UWModernBags): the mouse moves it, not the view. The
            // gamepad's right stick still turns it (UWGamepad) - it has nothing else to do there yet.
            if (_scheme.IsPointerFree)
            {
                _wasFree = true;

                // Not while it moves the gamepad's pointer instead (UWGamepadPointer). The turn keys turn as with the pointer
                // locked (ApplyLook).
                ApplyLook(Vector2.zero, Input.PadPointer.IsDriving ? Vector2.zero : ReadLookStick());

                return;
            }

            if (_wasFree)
            {
                _wasFree = false;
                _quietFrames = Mathf.Max(_quietFrames, QuietFrames);
            }

            if (_quietFrames > 0)
            {
                _quietFrames--;
                _input.Look.ReadValue<Vector2>();
                return;
            }

            // A script owns the input (the session trace) or a run drives the game itself (the smoke run):
            // the real mouse and stick do not turn the body.
            if (Input.Script.HoldsLook)
                return;

            // The mouse delivers an already elapsed pixel delta (scaled down in the action to the
            // magnitude of the old Input Manager), whereas the stick delivers
            // a held deflection - that is why the latter additionally needs Time.deltaTime.
            ApplyLook(ReadLookMouse(), ReadLookStick());
        }

        /// <summary>The mouse's delta, its up and down reversed if the player wants it
        /// (UWUserSettings.MouseInvertY, the Controls dialog's keyboard tab).</summary>
        private Vector2 ReadLookMouse()
        {
            Vector2 mouse = _input.Look.ReadValue<Vector2>();

            if (Settings.MouseInvertY)
                mouse.y = -mouse.y;

            return mouse;
        }

        /// <summary>The look stick, its up and down reversed if the player wants it
        /// (UWUserSettings.StickInvertY, the Controls dialog's gamepad tab). Still while the letter grid has the
        /// sticks (UWLetterGrid.TakesDirections).</summary>
        private Vector2 ReadLookStick()
        {
            if (Input.Letters.TakesDirections)
                return Vector2.zero;

            Vector2 stick = _input.LookStick.ReadValue<Vector2>();

            if (Settings.StickInvertY)
                stick.y = -stick.y;

            return stick;
        }

        private void ApplyLook(Vector2 mouseDelta, Vector2 stickDelta)
        {
            // The player's own factor on the mouse (UWUserSettings.MouseLookSpeed, the Controls
            // dialog); the stick keeps its degrees per second.
            float speed = Settings.MouseLookSpeed;

            // The stick's own factor (UWUserSettings.StickLookSpeed, the Controls dialog's gamepad tab).
            float stickSpeed = Settings.StickLookSpeed * Time.deltaTime;

            // The modern turn keys (ModernTurn, unbound unless the player gives them keys): a held key turns at a fixed rate,
            // the same way as the mouse and the stick, into the view's yaw the motion takes.
            float keys = Mathf.Clamp(_input.ModernTurn.ReadValue<float>(), -1f, 1f);

            float yaw = (mouseDelta.x * _sensitivityX * speed) + (stickDelta.x * _stickSensitivityX * stickSpeed)
                + (keys * KeyTurnDegreesPerSecond * Time.deltaTime);
            float pitchDelta = (mouseDelta.y * _sensitivityY * speed) + (stickDelta.y * _stickSensitivityY * stickSpeed);

            // The turn is the motion core's: the body is turned from the core's heading.
            if (_body != null)
                _body.TurnBy(yaw);
            else
                transform.Rotate(0f, yaw, 0f);

            _pitch = Mathf.Clamp(_pitch - pitchDelta, _minPitch, _maxPitch);
            PublishPitch();

            if (_cameraTransform != null)
                _cameraTransform.localEulerAngles = new Vector3(_pitch, 0f, 0f);
        }

        /// <summary>The right stick is pushed up or down past a step (UpdateClassicPitch).</summary>
        private bool _stickPitchHeld;

        /// <summary>
        /// Classic scheme: tilt the view in fixed steps, as in the original - 1 one step
        /// down, 3 one step up, 2 straight again; the original's four steps of 5.625 degrees each way,
        /// up to 22.5 (Underworld Exhumed uw1 game/PLAYER.C chg_plyp: steps of 0x400 up to 0x1000 of
        /// 0x10000). Free mouse look is reserved for the modern scheme.
        ///
        /// Not while typing - there the digits belong to the text entry, e.g. at "Move
        /// how many?".
        /// </summary>
        private void UpdateClassicPitch()
        {
            if (Scene.InputLayers.HoldsLetters)
                return;

            // Counted down positive here, as the keys read; the session's pitch is up positive.
            UWViewPitch pitch = ViewPitch;
            int steps = -pitch.Steps;
            float now = Time.unscaledTime;

            if (_input.LookDown.WasPressedThisFrame())
            {
                steps++;
                _classicLookRepeatAt = now + ClassicLookRepeatSeconds;
            }

            if (_input.LookUp.WasPressedThisFrame())
            {
                steps--;
                _classicLookRepeatAt = now + ClassicLookRepeatSeconds;
            }

            // Held: a step each time the repeat comes due; one key alone repeats, both held cancel out.
            bool downHeld = _input.LookDown.IsPressed();
            bool upHeld = _input.LookUp.IsPressed();

            if (downHeld == upHeld)
                _classicLookRepeatAt = float.PositiveInfinity;
            else if (now >= _classicLookRepeatAt)
            {
                steps += downHeld ? 1 : -1;
                _classicLookRepeatAt = now + ClassicLookRepeatSeconds;
            }

            if (_input.LookReset.WasPressedThisFrame())
                steps = 0;

            // THE GAMEPAD'S RIGHT STICK up and down tilts a step per push (UWGamepad);
            // it has to come back near the middle before the next step.
            float stickPitch = Input.PadPointer.IsDriving ? 0f : ReadLookStick().y;

            if (!_stickPitchHeld && Mathf.Abs(stickPitch) >= 0.6f)
            {
                _stickPitchHeld = true;
                steps += stickPitch > 0f ? -1 : 1;
            }
            else if (Mathf.Abs(stickPitch) < 0.3f)
            {
                _stickPitchHeld = false;
            }

            // The four steps either way (UWViewPitch.StepTo); a swing past them comes back at once.
            if (!pitch.StepTo(-steps) && Mathf.Approximately(_pitch, UnitsToDegrees(pitch.Units)))
                return;

            _pitch = UnitsToDegrees(pitch.Units);
            ApplyPitchKeepingRoll();
        }

        /// <summary>Sets only the pitch - the roll while swimming (UWPlayerTerrain) lives
        /// on the same camera and is left untouched.</summary>
        private void ApplyPitchKeepingRoll()
        {
            if (_cameraTransform == null)
                return;

            Vector3 angles = _cameraTransform.localEulerAngles;

            _cameraTransform.localEulerAngles = new Vector3(_pitch, 0f, angles.z);
        }

        /// <summary>
        /// THE VIEW SWINGS (the second game's special spells 3 and 4: chg_plyp(+-3), uw2 game/PLAYER.C:540): the
        /// pitch moves by steps of the original's 0x400 (positive up) when one more step up would stay within the
        /// bound - mvcheck tests a step of 0x400 the other way for anything but -1 (sys/UTIL.C:19), so the swing
        /// may carry the view past the four steps; the next look key brings it back. In the modern scheme the
        /// same degrees, within its own bounds.
        /// </summary>
        public void Swing(int steps)
        {
            if (_scheme != null && _scheme.Current == UWControlScheme.SchemeEnum.Original)
            {
                // The original's rule, the session's (UWViewPitch.Swing with mvcheck).
                if (!ViewPitch.Swing(steps))
                    return;

                _pitch = UnitsToDegrees(ViewPitch.Units);
            }
            else
            {
                _pitch = Mathf.Clamp(_pitch - (steps * UnitsToDegrees(-UWViewPitch.StepUnits)), _minPitch, _maxPitch);
                PublishPitch();
            }

            ApplyPitchKeepingRoll();
        }

        private void ResetPitch()
        {
            _pitch = 0f;
            ViewPitch.Reset();
            ApplyPitchKeepingRoll();
        }
    }
}
