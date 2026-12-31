using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// The player's movement: the facade over the engine-free motion core (UWPlayerMotion). The frames are the session's
    /// step (UWSessionMovement: the switches, the ticks, the steps, their results, the move triggers, the easy movement);
    /// here the input of both schemes (UWPlayerInput, asked by the step), the transform's read-back and its write from the
    /// motion, the footsteps and the speed measure.
    ///
    /// There is exactly one movement per frame from exactly one source, so two scripts cannot overwrite each other's input
    /// and make the original controls unusable. The motion core moves the player; the transform is only written from it, no
    /// physics body moves or collides with it.
    /// </summary>
    [DefaultExecutionOrder(UWUpdateOrder.Movement)]
    public class UWPlayerMovement : UWSceneBehaviour, IUWTickLoop
    {
        // Original and Modern feel differently fast at the same numeric value -
        // Original moves in fixed steps per cursor zone, Modern glides freely with WASD.
        // Hence separately adjustable instead of one shared pair of values.
        // Only the two forward speeds are left: the head bob, the
        // weapon's jitter and the footsteps measure against them (NormalForwardSpeed); the motion
        // core walks at the original's own speeds.

        /// <summary>Measured on the original: ten tiles in 3.15 seconds, i.e. 203 units per
        /// second at a tile width of 64 units (DOSBox Staging at a fixed 30000 cycles).</summary>
        [Header("Original scheme: speed in units per second (a tile is 64 wide)")]
        [SerializeField]
        private float _originalForwardSpeed = 203f;

        [Header("Modern scheme: speed in units per second")]
        [SerializeField]
        private float _modernForwardSpeed = 200f;

        private UWControlScheme _scheme;

        /// <summary>The input of both schemes turned into the frame's command (UWPlayerInput).</summary>
        private UWPlayerInput _input;

        /// <summary>The player's input: the cursor walk, the easy movement's repeat, the jump click.</summary>
        public UWPlayerInput PlayerInput => _input;

        /// <summary>
        /// The active motion spells as a bit field (UWPlayerSpells.LevitateBit and the others): the session player's status,
        /// which the motion's step reads too.
        /// </summary>
        public int MagicalMotionAbilities
        {
            get
            {
                UWSessionPlayer player = Scene.Session.PlayerState;

                return player != null && player.Status != null ? player.Status.MotionAbilities : 0;
            }
        }

        /// <summary>What the movement sees - read-only in the Inspector.</summary>
        [Header("Read only")]
        [SerializeField]
        private int _debugMagicalMotionAbilities;

        [SerializeField]
        private bool _debugWorldInputBlocked;

        [SerializeField]
        private bool _debugGrounded;

        private void UpdateDebugFields()
        {
            _debugMagicalMotionAbilities = MagicalMotionAbilities;
            _debugWorldInputBlocked = _scheme != null && _scheme.IsWorldInputBlocked;
            _debugGrounded = IsOnGround();
        }

        /// <summary>
        /// The quake throws the player up. READ (BouncePlayer_seg008_D9E, whole): it
        /// writes intensity * 0x2F / 4 into the same vertical motion value a jump starts with
        /// 0x263, and halves both horizontal speeds. So the take-off is that fraction of a jump's
        /// take-off. No quake trap in the nine levels is reachable (the only quality 62 record is
        /// an unlinked leftover), so this only keeps the rule.
        /// </summary>
        public void BounceUp(int intensity)
        {
            if (intensity <= 0 || Motion == null)
                return;

            Motion.Bounce(intensity);
        }

        /// <summary>The second game's jump trap (UWPlayerMotion.Jump, set_jmp).</summary>
        public bool Jump(int force, bool stop, int minimum)
        {
            return Motion != null && Motion.Jump(force, stop, minimum);
        }

        /// <summary>The floor under the player rose or sank (UWPlayerMotion.FollowFloor, change_terrain's raise_up and
        /// put_down).</summary>
        public void FollowFloor(int oldZPos, int newZPos, bool setHeight)
        {
            if (Motion != null)
                Motion.FollowFloor(oldZPos, newZPos, setHeight);
        }

        /// <summary>In water: the core's contact state is water (2) - the swim state, whatever the
        /// height on a water slope; the water-edge state 0x20 is not (UWPlayerTerrain's view and sound
        /// read it). Read from the core's contact directly, so the landing's splash sees the contact of the frame's
        /// steps.</summary>
        public bool IsInWater => Motion != null && Motion.IsInWater;

        /// <summary>In liquid, water or lava: the head bob, the landing's splash and the footsteps
        /// read it.</summary>
        public bool IsInLiquid => IsInWater || IsOnLava;

        /// <summary>Standing on lava: the core's contact state is lava (4). Lava counts as liquid, but
        /// it is ground for the head bob and lands with the ordinary sound - the original lets the
        /// player jump onto and off lava.</summary>
        public bool IsOnLava => Motion != null && Motion.Params.Contact == UWMotionTables.ContactLava;

        /// <summary>Is the character currently moving horizontally? For creature
        /// perception: whoever stands still makes no noise (see UWCritter).</summary>
        public bool IsMoving => Motion != null && Motion.Params.Speed > 0;

        /// <summary>The picture's measured speed (UWPlayerFootsteps; the footsteps and the momentum are the core's).</summary>
        private readonly UWPlayerFootsteps _footsteps = new UWPlayerFootsteps();

        /// <summary>How fast the character really moved, smoothed - the head bob and the weapon's
        /// jitter read it (UWPlayerFootsteps.SmoothedHorizontalSpeed).</summary>
        public float SmoothedHorizontalSpeed => _footsteps.SmoothedHorizontalSpeed;

        /// <summary>The full forward speed of the current scheme with the load and terrain factor
        /// - what the head bob measures the current speed against.</summary>
        public float FullForwardSpeed => Motion != null
            ? NormalForwardSpeed * Motion.ForwardSpeed / UWPlayerMotion.BaseForwardSpeed
            : NormalForwardSpeed;

        /// <summary>The forward speed of the current scheme on normal ground - the original's base
        /// speed of 0x3AC, which the weapon jitter's thresholds are counted against.</summary>
        public float NormalForwardSpeed =>
            _scheme != null && Scene.IsModernScheme ? _modernForwardSpeed : _originalForwardSpeed;

        /// <summary>Measures the speed after the frame's move (UWPlayerFootsteps.MeasureSpeed), at the movement's late stage
        /// of the game tick.</summary>
        private void MeasureSpeed()
        {
            _footsteps.MeasureSpeed(transform.position, NormalForwardSpeed);
        }

        /// <summary>On the ground and not hovering or swimming - the head bob runs only then, as
        /// the original skips it while the player is off the ground. LAVA IS GROUND: one walks on
        /// it, and the original's bob (PlayerMotion_seg034_2F89_604) asks only for the off-ground
        /// bit, so lava does not stop the bob or the weapon's jitter.</summary>
        public bool IsWalkingOnGround => IsOnGround() && !IsLevitatingOrFlying()
            && (!IsInLiquid || IsOnLava);

        /// <summary>Floating in the air with Levitate or Fly - the original's motion_state bit 0x08
        /// (PHYSICS.C parse_player_terr), which makes the player louder (UWCharacter.IsInMotionState).
        /// </summary>
        public bool IsHovering => IsLevitatingOrFlying();

        private void Awake()
        {
            _scheme = GetComponent<UWControlScheme>();
            _input = new UWPlayerInput(this, _scheme);
        }

        private void Start()
        {
            // The game tick runs this loop's stages.
            Scene.Stages.Join(this, UWTickStage.Movement, UWTickStage.MovementTriggers, UWTickStage.MovementLate);

            _input.Bind(GetComponentInChildren<UWGameUI>(), _scheme.Controls.Player);
        }

        /// <summary>Whether the movement's step ran this frame: its move triggers follow (the tick's MovementTriggers).</summary>
        private bool _stepRan;

        /// <summary>The motion the step ran on (BeforeStep).</summary>
        private UWPlayerMotion _stepMotion;

        /// <summary>
        /// THE MOVEMENT'S STAGES OF THE GAME TICK: before the step the transform's read-back and the
        /// frame's switches and input (BeforeStep), after it the picture (AfterStep); the move triggers' stage then the
        /// debug fields and the footsteps (AfterTriggers); the late stage the measured speed.
        /// </summary>
        bool IUWTickLoop.BeforeRule(UWTickStage stage)
        {
            switch (stage)
            {
                case UWTickStage.Movement:
                    return BeforeStep();

                case UWTickStage.MovementTriggers:
                    return _stepRan;

                default:
                    MeasureSpeed();

                    return false;
            }
        }

        void IUWTickLoop.AfterRule(UWTickStage stage, bool result)
        {
            if (stage == UWTickStage.Movement)
                AfterStep(result);
            else
                AfterTriggers();
        }

        /// <summary>
        /// One frame on the core: THE SESSION'S STEP (UWSessionMovement.Step) - the motion's
        /// switches, the frame's ticks, the player's values, the command the input builds (UWPlayerInput), the steps and their
        /// results. Here, around it: the transform's read-back before (someone else moved it), its write after, then the move
        /// triggers the steps met and the held fall damage (StepMovementTriggers), the footsteps.
        /// </summary>
        private bool BeforeStep()
        {
            _stepRan = false;

            UpdateDebugFields();

            UWPlayerMotion motion = EnsureMotion();

            // NO WORLD, NO MOTION: the main menu at launch and the frames before the scene's start
            // have no floor to stand on, so the player stands still - no falling, no footsteps.
            if (motion == null)
            {
                StandStill();

                return false;
            }

            _stepMotion = motion;

            UWGameSession session = Scene.Session;

            // THE SWITCHES (UWUserSettings, the Graphics menu's Motion rows): Original's whole steps of its frame length with
            // the view drawn between them, Smooth's precision mode in one frame per rendered frame, Modern's motor on top.
            session.Movement.Switches = new UWMovementSwitches
            {
                Smooth = Settings.MotionSmooth,
                Modern = Settings.MotionModern,
                SmoothStepTicks = _coreStepTicks,
                OriginalFrameTicks = Settings.OriginalFrameTicks,
                ModernRampTicks = Settings.ModernRampTicks,
                SmoothRampTicks = Settings.SmoothRampTicks,
                InputBlocked = _scheme != null && _scheme.IsWorldInputBlocked
            };
            session.Movement.Input = Input.Script.Movement ?? _input;

            Listen(session);

            return true;
        }

        /// <summary>Without a world: no cursor walk, no pending jump, no momentum.</summary>
        private void StandStill()
        {
            Scene.Session.Movement.StandStill(_input);
        }

        /// <summary>
        /// One command of the easy movement, from the keys or from the three arrows under the
        /// compass (UWHudCompass). A turn snaps onto the 45 degree line when the view is not on
        /// one; a step carries half a tile forward or a quarter back, and does nothing at all when
        /// something is in the way - the original's CheckIfItemFitsInTile is likewise all or
        /// nothing.
        ///
        /// It is the original's step (UWPlayerMotion.EasyStep: the target,
        /// CheckIfItemFitsInTile, the floor-kind rule, the drop) and its gate
        /// (UWPlayerMotion.MayEasyMove).
        /// </summary>
        public bool TryEasyMovement(int command)
        {
            UWGameSession session = Scene.Session;

            // The step, its gate and what it gives the world are the session's (UWSessionMovement.EasyMove).
            if (session == null || !session.EasyMove(command, _scheme != null && _scheme.IsWorldInputBlocked))
                return false;

            // The transform takes the motion's place and heading (the step's footstep is the session's make_noise).
            ApplyMotionToTransform(Motion);

            return true;
        }

        /// <summary>The motion's place and heading on the body at once (an easy step made by the session for the trace's script;
        /// TryEasyMovement does the same after its step).</summary>
        public void ShowMotionNow()
        {
            if (Motion != null)
                ApplyMotionToTransform(Motion);
        }

        /// <summary>A window holds the world's input (the easy step's gate).</summary>
        public bool IsWorldInputBlocked => _scheme != null && _scheme.IsWorldInputBlocked;

        /// <summary>Is the character currently levitating or flying?</summary>
        private bool IsLevitatingOrFlying()
        {
            return Motion != null && (Motion.CurrentState == UWPlayerMotion.State.Levitating
                || Motion.CurrentState == UWPlayerMotion.State.Flying);
        }

        // ------------------------------------------------------------------
        // The motion core
        // ------------------------------------------------------------------

        /// <summary>
        /// THE PLAYER ON THE ENGINE-FREE CORE: his motion is
        /// UW.EXE's own (UWPlayerMotion on UWMotionCore) - the params block that persists between
        /// frames, the commands of CalculateMotionFromCommand, the acceleration by the motion
        /// weight, the states with their speeds (swimming three tenths, lava a half, levitation a
        /// tenth, flying seven tenths, slow fall two tenths), the ledge that holds a creeping
        /// player and lets a running one off, the jump of 0x263 with the height cuts, the fall
        /// damage through the Acrobat check, the slide along walls with the camera following. The
        /// transform is set from the params every frame; there is no physics body.
        ///
        /// This component is the FACADE: it has the input of both schemes turned into the one command
        /// a frame of the original takes (keyboard poll seg034_2F89_1DA, pointer scheme seg034_2F89_4E;
        /// UWPlayerInput), feeds the frame's PIT ticks (UWMotionStepper), writes the
        /// position and the camera yaw back, and acts on
        /// the frame's result - the damage, the landing sound.
        ///
        /// THE MOTION IS THE SESSION'S, made by the level build (UWSessionPlayer.MakeMotion).
        /// </summary>
        public UWPlayerMotion Motion => Scene.Session.PlayerState.Motion;

        /// <summary>Whether a motion exists - false only without a world (UWSessionWorld.HasWorld).</summary>
        public bool UsesMotionCore => Motion != null;

        /// <summary>The motion this body was last drawn from: a new one (the build made it) snaps the picture onto it.</summary>
        private UWPlayerMotion _seenMotion;

        /// <summary>
        /// THE SIMULATION STEP. The original runs one motion frame per
        /// rendered frame with the ticks that passed - 13 to 17 of them at its 15 to 20 frames a
        /// second. Doing the same at 60 or 144 frames a second gives 4 or 5 ticks a frame, an
        /// integer: every other frame moves and turns a fifth more than its neighbour, and the
        /// positions and the yaw are whole units on top. So the frame runs in STEPS OF THIS MANY
        /// TICKS, and the camera is drawn between the last two states (the creatures do the same
        /// with their pictures). 16 would be the original's own frame length at its usual pace,
        /// with the acceleration (0x60 a frame, ten frames to the run) and the turn (7.25 degrees a
        /// frame at the key) at the original's speeds - but the stop then feels late: nine steps of decay plus up to a
        /// step until the release is seen plus a step of interpolation. 8 halves all three; the
        /// run is reached in 0.28 s. The mouse look is NOT stepped: its delta goes onto both states
        /// at once.
        /// </summary>
        [Header("Motion core (stage 3 of the motion rework)")]
        [SerializeField]
        [Tooltip("Without effect since the second stage of the precision mode: Smooth runs one frame per rendered frame with the frame's time in 1/256 ticks (FineTicks), cut at MaxFrameTicks whatever this says; Original takes the frame length of the Motion dialog's 'Original fps' (UWMotionStepper).")]
        [Range(1, 32)]
        private int _coreStepTicks = 4;

        /// <summary>The yaw the transform was last written with: the drawn heading. The core's own except between two
        /// steps of Original with the even picture, where the view is drawn on its way to it. Nobody turns the transform
        /// but WriteYaw - the look and a placement turn the core (TurnBy, SetHeading).</summary>
        private int _lastWrittenYaw;

        // Nothing moves the transform but this component and noclip's return (OnEnable), so no frame compares
        // the written position to find a move from outside.

        [SerializeField]
        private int _debugCoreSpeed;

        [SerializeField]
        private string _debugCoreState;

        [SerializeField]
        private int _debugCoreContact;

        [SerializeField]
        private int _debugCoreZ;

        [SerializeField]
        private int _debugCoreVz;

        /// <summary>The session's motion (the build makes it); a new one - a build on a new world - snaps the picture
        /// onto its spot, which the session placed it at (a placement waits there for the motion).</summary>
        private UWPlayerMotion EnsureMotion()
        {
            UWPlayerMotion motion = Motion;

            if (motion != null && !ReferenceEquals(motion, _seenMotion))
            {
                _seenMotion = motion;
                Scene.Session.Movement.Stepper.ResetTime();
                SnapInterpolation(motion);
                ApplyMotionToTransform(motion);
            }

            return motion;
        }

        /// <summary>
        /// After the step: nothing ran (no motion, the second game's blink) - the session's momentum stands at 0; else THE PICTURE: Smooth draws the
        /// current state (the step snapped); Original's Stepped sets the view once per step (UWUserSettings.MotionViewStepped -
        /// with 16 ticks the 15-20 pictures a second of the original on DOSBox), Even draws it between the steps at the
        /// monitor's rate. The move triggers the steps met fire after it (the tick's next stage), so that a teleport is not
        /// overwritten by the step; then the held fall damage.
        /// </summary>
        private void AfterStep(bool ran)
        {
            if (!ran)
                return;

            _stepRan = true;

            UWGameSession session = Scene.Session;
            UWPlayerMotion motion = _stepMotion;

            if (Settings.MotionSmooth || Settings.MotionViewStepped)
            {
                session.Movement.Snap(motion);
                ApplyMotionToTransform(motion);
            }
            else
                ApplyMotionToTransform(motion, session.Movement.Alpha);
        }

        /// <summary>After the move triggers: the debug fields (the footsteps are the session's make_noise).</summary>
        private void AfterTriggers()
        {
            UWPlayerMotion motion = _stepMotion;

            _debugCoreSpeed = motion.Params.Speed;
            _debugCoreState = motion.CurrentState.ToString();
            _debugCoreContact = motion.Params.Contact;
            _debugCoreZ = motion.Params.Z;
            _debugCoreVz = motion.Params.Vz;
        }

        /// <summary>The session whose landing sound this listens to.</summary>
        private UWGameSession _listening;

        private void Listen(UWGameSession session)
        {
            if (session == _listening)
                return;

            if (_listening != null)
                _listening.Movement.LandingSound -= OnLandingSound;

            _listening = session;

            if (session != null)
                session.Movement.LandingSound += OnLandingSound;
        }

        private void OnDestroy()
        {
            Listen(null);
        }

        private void OnLandingSound(int effect, int volume)
        {
            Scene.Audio.PlayEffect(effect, volume);
        }

        /// <summary>The transform from the params: the feet at the fine position and height, the
        /// body a foot offset above them (as a placement on the floor sets it), the yaw
        /// from the camera yaw - drawn alpha of the way from the state before the last step to
        /// the current one (1 = the current state, as after a placement).</summary>
        private void ApplyMotionToTransform(UWPlayerMotion motion, float alpha = 1f)
        {
            alpha = Mathf.Clamp01(alpha);

            // The state before the last step is the session's.
            UWSessionMovement movement = Scene.Session.Movement;

            // The fine positions with their fraction (0 without the precision mode), as world points.
            Vector3 feet = Vector3.Lerp(
                FineToWorld(movement.PrevFineX, movement.PrevFineY, movement.PrevFineZ),
                FineToWorld(motion.FineX, motion.FineY, motion.FineZ),
                alpha);

            int yaw = (movement.PrevYaw + Mathf.RoundToInt((short)(motion.CameraYaw - movement.PrevYaw) * alpha)) & 0xFFFF;

            transform.position = feet + (Vector3.up * FootOffset);
            WriteYaw(yaw);
        }

        /// <summary>THE ONE WRITER OF THE BODY'S TURN: the transform's rotation from a heading in the original's units.</summary>
        private void WriteYaw(int yaw)
        {
            transform.rotation = Quaternion.Euler(0f, UWViewpoint.AngleToDegrees(yaw), 0f);
            _lastWrittenYaw = yaw;
        }

        /// <summary>
        /// THE LOOK TURNS THE PLAYER: the turn goes onto the core's camera yaw at once, in
        /// the original's units, and the transform is written from it. Both states of the picture's interpolation take the turn, so
        /// the mouse does not wait for a step, while the simulated turn (the turn input, the deflection follow) is stepped
        /// and drawn between the steps as the position is.
        /// Without a core (no world yet) the transform turns.
        /// </summary>
        public void TurnBy(float degrees)
        {
            if (Motion == null)
            {
                transform.Rotate(0f, degrees, 0f);
                return;
            }

            int turn = Mathf.RoundToInt(degrees * UWWorldScale.FullCircleUnits / 360f);

            if (turn == 0)
                return;

            Motion.CameraYaw = (Motion.CameraYaw + turn) & 0xFFFF;
            Scene.Session.Movement.TurnPrev(turn);
            WriteYaw((_lastWrittenYaw + turn) & 0xFFFF);
        }

        /// <summary>
        /// A PLACEMENT'S HEADING (a loaded save, a teleport with a heading, a new game), in the original's
        /// units: onto the core's two yaws as a placement sets them (UWPlayerMotion.PlaceAt), the picture's interpolation
        /// onto it, the transform written from it. Without a core - the first placement is still to come - the transform
        /// holds it and the placement takes it from there (PlaceMotionFromTransform).
        /// </summary>
        public void SetHeading(int angle)
        {
            angle &= 0xFFFF;
            Scene.Session.PlayerState.SetHeading(angle);

            if (Motion != null)
                Scene.Session.Movement.SetPrevYaw(angle);

            WriteYaw(angle);
        }

        /// <summary>Back from noclip (the player object was inactive and was put at the spectator
        /// camera's spot) or any other re-activation: the motion takes the transform's spot - THE ONE PLACE WHERE THE
        /// TRANSFORM IS READ, a debug hand-over.</summary>
        private void OnEnable()
        {
            // At the scene's load this runs before the scene is handed over: no game of this scene has begun, nothing to place.
            if (Scene != null && Motion != null)
                PlaceMotionFromTransform();
        }

        /// <summary>Both interpolation states onto the current one: after a placement, a teleport,
        /// an easy step.</summary>
        private void SnapInterpolation(UWPlayerMotion motion)
        {
            Scene.Session.Movement.Snap(motion);
        }

        /// <summary>A fine position with its fraction as a world point (UWUnits' scale, the half tile
        /// of the axes, no rounding).</summary>
        private static Vector3 FineToWorld(float x, float y, float z)
        {
            return new Vector3(
                (x * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize,
                z * UWWorldScale.UnitsPerOriginalUnit,
                (y * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize);
        }

        /// <summary>The feet's world height on the core: the params' fine z (with its fraction) as
        /// a world height - the floor the player stands or swims on, slope included.</summary>
        public float CoreFeetHeight => Motion != null ? Motion.FineZ * UWWorldScale.UnitsPerOriginalUnit : transform.position.y - FootOffset;

        /// <summary>The feet in zpos steps: the params' height over eight, what phys_affect_player
        /// writes into the player object (UnderworldExhumed PHYSICS.C:401, PN.z >> 3) - the height
        /// the rules that count on the tile grid measure from (UWCharacter.GetFeetZPos).
        /// Without a world the transform's feet.</summary>
        public int FeetZPos => Motion != null ? Motion.FeetZPos : UWUnits.WorldToZPos(transform.position.y - FootOffset);

        /// <summary>
        /// A MOTION CORE'S FEET AS A WORLD POINT, the fraction with it: where the player IS for the rules - the
        /// motion's current state, not the picture's. Original with the Even picture draws the body
        /// between two steps (ApplyMotionToTransform with the stepper's alpha), and the camera hangs at the view's offset
        /// beside the body (UWPlayerTerrain). For what needs a world point of the session's player (UWWorld's drops).
        /// </summary>
        public static Vector3 FeetPointOf(UWPlayerMotion motion)
        {
            return FineToWorld(motion.FineX, motion.FineY, motion.FineZ);
        }

        /// <summary>How far the transform's origin sits above the body's bottom, in world units (BodyBottom).</summary>
        public const float OriginAboveBottom = 20f;

        /// <summary>The capsule's skin, which lay between its bottom and the floor: the motion's feet are this much
        /// below the body's bottom.</summary>
        public const float BottomAboveFeet = 0.05f;

        /// <summary>How far the transform's origin sits above the feet. THE ONE HOME: the
        /// motion's write-back, and its placement on the floor
        /// use it. A constant.</summary>
        public const float FeetBelowOrigin = OriginAboveBottom + BottomAboveFeet;

        public float FootOffset => FeetBelowOrigin;

        /// <summary>The middle of the body's bottom - where the capsule's bounds ended, BottomAboveFeet above the
        /// motion's feet. The drop, the throw, the touch and the liquid entry measure from here.</summary>
        public Vector3 BodyBottom => transform.position - (Vector3.up * OriginAboveBottom);

        /// <summary>
        /// The transform's yaw in the original's units, ROUNDED: the transform
        /// gives back an angle written as 45 degrees as 44.99998, and the truncating
        /// UWViewpoint.DegreesToAngle made that 8191 instead of 8192 - the look's delta then pulled
        /// the camera yaw one unit below the eighth, and the easy turn to the right (which snaps up
        /// to the next eighth) landed on the same eighth again: the compass disc's right arrow did
        /// nothing after a few clicks until the pointer was locked and freed.
        /// </summary>
        private int TransformYawToAngle()
        {
            return UWHeadings.DegreesToAngleUnits(transform.eulerAngles.y);
        }

        /// <summary>The body drawn where the session's motion stands and faces (a game's start placed it in the core,
        /// UWSessionStart): nothing without a motion.</summary>
        public void FollowMotion()
        {
            UWPlayerMotion motion = EnsureMotion();

            if (motion != null)
                ApplyMotionToTransform(motion);
        }

        /// <summary>
        /// THE PLACEMENT IS THE CORE'S: the session's start and its travel hand the feet's spot in the
        /// original's units (fine x/y 0 to 0x3FFF, fine z 0 to 0x3FF) - a level entry, a loaded save, a teleport - and the
        /// motion takes it with PlaceAt and the heading last set (the reset of PlacePlayerInTile_seg008_6D1); the transform
        /// snaps onto the params.
        /// Without a running world (no motion yet) the transform alone stands there.
        /// </summary>
        public void PlaceAt(int x, int y, int fineZ)
        {
            // The spot is the session player's: onto its motion, or waiting for the build to make one.
            Scene.Session.PlayerState.PlaceAt(x, y, fineZ);

            UWPlayerMotion motion = EnsureMotion();

            if (motion == null)
            {
                // Only the picture stands there until the motion is made.
                transform.position = new Vector3(UWUnits.OriginalToWorldAxis(Mathf.Clamp(x, 0, 0x3FFF)),
                    UWUnits.OriginalToWorldHeight(Mathf.Clamp(fineZ, 0, 0x3FF)) + FootOffset, UWUnits.OriginalToWorldAxis(Mathf.Clamp(y, 0, 0x3FFF)));

                return;
            }

            Scene.Session.Movement.Stepper.ResetTime();
            SnapInterpolation(motion);
            ApplyMotionToTransform(motion);
        }

        private void PlaceMotionFromTransform()
        {
            if (Motion == null)
                return;

            Vector3 feet = transform.position - (Vector3.up * FootOffset);
            int x = Mathf.Clamp(UWViewpoint.WorldToOriginalX(feet.x), 0, 0x3FFF);
            int y = Mathf.Clamp(UWViewpoint.WorldToOriginalY(feet.z), 0, 0x3FFF);
            int z = Mathf.Clamp(UWViewpoint.WorldToOriginalZ(feet.y), 0, 0x3FF);

            Motion.PlaceAt(x, y, z, TransformYawToAngle());
            Scene.Session.Movement.Stepper.ResetTime();
            SnapInterpolation(Motion);
            ApplyMotionToTransform(Motion);
        }

        /// <summary>On the ground: the core's contact state. Without a world the player stands.
        /// </summary>
        private bool IsOnGround()
        {
            return Motion == null || !Motion.IsAirborne;
        }
    }
}
