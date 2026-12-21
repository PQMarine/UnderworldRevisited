using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// The player's movement: the facade over the engine-free motion core (UWPlayerMotion, since the
/// motion rework of 2026-10-05/06). The frames are the session's step since cleanup plan 2 phase E
/// step E4-10 (UWSessionMovement: the switches, the ticks, the steps, their results, the move
/// triggers, the easy movement); here the input of both schemes (UWPlayerInput, asked by the step),
/// the transform's read-back and its write from the motion, the footsteps and the speed measure.
///
/// Replaces the 2014 combination of CharacterMotorC (a generic, 650-line physics motor
/// with slope curves, moving platforms and jump physics - none of which occurs in a
/// dungeon with fixed tile heights) and FPSInputControllerC. Both ran independently of
/// each other every frame and wrote the same value (motor.inputMoveDirection); depending
/// on script execution order, one script could overwrite the other, which could make the
/// original controls unusable.
/// Here there is exactly one movement per frame from exactly one source. The
/// CharacterController's own movement path, which the core replaced, went in cleanup step 4.1
/// (2026-10-18), THE CONTROLLER ITSELF in cleanup plan 2, phase D2 step W11b (2026-12-02): it no
/// longer moved, nothing collided with it and nothing but the measures below was read from it.
/// </summary>
[DefaultExecutionOrder(UWUpdateOrder.Movement)]
public class UWPlayerMovement : MonoBehaviour, IUWTickLoop
{
    // Original and Modern feel differently fast at the same numeric value -
    // Original moves in fixed steps per cursor zone, Modern glides freely with WASD.
    // Hence separately adjustable instead of one shared pair of values.
    // Only the two forward speeds are left since cleanup 4.1 (2026-10-18): the head bob, the
    // weapon's jitter and the footsteps measure against them (NormalForwardSpeed); the motion
    // core walks at the original's own speeds.

    /// <summary>Measured on the original: ten tiles in 3.15 seconds, i.e. 203 units per
    /// second at a tile width of 64 units (per user, 2026-09-04, DOSBox Staging at a
    /// fixed 30000 cycles). Before that this was 230 - about 13 percent too fast, because
    /// it had been tuned against the original at cycles=max.</summary>
    [Header("Original scheme: speed in units per second (a tile is 64 wide)")]
    [SerializeField]
    private float mfOriginalForwardSpeed = 203f;

    [Header("Modern scheme: speed in units per second")]
    [SerializeField]
    private float mfModernForwardSpeed = 200f;

    private UWControlScheme mScheme;

    /// <summary>The input of both schemes turned into the frame's command (UWPlayerInput, its own
    /// class since cleanup step 4.7, 2026-10-18).</summary>
    private UWPlayerInput mOInput;

    /// <summary>The player's input: the cursor walk, the easy movement's repeat, the jump click.</summary>
    public UWPlayerInput Input => mOInput;

    /// <summary>
    /// The active motion spells as a bit field (UWPlayerVitals' LevitateBit and the others): the session player's status
    /// since phase E step E4-10, which the motion's step reads too (UWCharacter and UWVitalsUw2 handed it on until then).
    /// </summary>
    public int MagicalMotionAbilities
    {
        get
        {
            UWSessionPlayer lOPlayer = UWSessionPlayer.Current;

            return lOPlayer != null && lOPlayer.Status != null ? lOPlayer.Status.MotionAbilities : 0;
        }
    }

    /// <summary>What the movement sees - read-only in the Inspector. Added 2026-09-24 for the slow
    /// walk after Tybal's death cutscene (per user; Todo "SLOW AFTER TYBAL'S DEATH"); the hover and
    /// speed factor fields of the controller path went with it in cleanup 4.1 (2026-10-18).</summary>
    [Header("Read only")]
    [SerializeField]
    private int miDebugMagicalMotionAbilities;

    [SerializeField]
    private bool mbDebugWorldInputBlocked;

    [SerializeField]
    private bool mbDebugGrounded;

    private void fUpdateDebugFields()
    {
        miDebugMagicalMotionAbilities = MagicalMotionAbilities;
        mbDebugWorldInputBlocked = mScheme != null && mScheme.IsWorldInputBlocked;
        mbDebugGrounded = fIsOnGround();
    }

    /// <summary>
    /// The quake throws the player up. READ 2026-09-25 (BouncePlayer_seg008_D9E, whole): it
    /// writes intensity * 0x2F / 4 into the same vertical motion value a jump starts with
    /// 0x263, and halves both horizontal speeds. So the take-off is that fraction of a jump's
    /// take-off. No quake trap in the nine levels is reachable (the only quality 62 record is
    /// an unlinked leftover), so this only keeps the rule; until 2026-09-25 the speed was an
    /// estimate per intensity point.
    /// </summary>
    public void BounceUp(int piIntensity)
    {
        if (piIntensity <= 0 || Motion == null)
            return;

        Motion.Bounce(piIntensity);
    }

    /// <summary>The second game's jump trap (UWPlayerMotion.Jump, set_jmp).</summary>
    public bool Jump(int piForce, bool pbStop, int piMinimum)
    {
        return Motion != null && Motion.Jump(piForce, pbStop, piMinimum);
    }

    /// <summary>The floor under the player rose or sank (UWPlayerMotion.FollowFloor, change_terrain's raise_up and
    /// put_down).</summary>
    public void FollowFloor(int piOldZPos, int piNewZPos, bool pbSetHeight)
    {
        if (Motion != null)
            Motion.FollowFloor(piOldZPos, piNewZPos, pbSetHeight);
    }

    /// <summary>
    /// LEVITATE AND FLY GIVE A SMALL HOP when cast (do_spell calls phys_bounce_up for class 1
    /// minors 3 and 5, UnderworldExhumed SPELLS.C and PHYSICS.C, read 2026-10-12): on the ground
    /// the vertical speed becomes 0x8D, gravity off in any case - UWPlayerMotion.StopFalling,
    /// the same routine. That is the lift-off of a CAST spell while standing (per user in the
    /// original, 2026-09-03); a ring does not come here - it lets one walk normally and only
    /// carries once the ground is gone (per user, 2026-09-09). Without a world there is no
    /// motion and nothing to hop.
    /// </summary>
    public void SpellHop()
    {
        if (Motion != null)
            Motion.StopFalling();
    }

    /// <summary>In water: the core's contact state is water (2) - the swim state, whatever the
    /// height on a water slope; the water-edge state 0x20 is not (UWPlayerTerrain's view and sound
    /// read it). READ FROM THE CORE since cleanup step 4.7 (2026-10-18): until then UWPlayerTerrain
    /// copied the contact into IsInLiquid and IsOnLava here in its Update, before or after the
    /// frame's steps, so the landing's splash saw the contact of before the landing.</summary>
    public bool IsInWater => Motion != null && Motion.IsInWater;

    /// <summary>In liquid, water or lava: the head bob, the landing's splash and the footsteps
    /// read it.</summary>
    public bool IsInLiquid => IsInWater || IsOnLava;

    /// <summary>Standing on lava: the core's contact state is lava (4). Lava counts as liquid, but
    /// it is ground for the head bob and lands with the ordinary sound - the original lets the
    /// player jump onto and off lava (per user, 2026-09-14).</summary>
    public bool IsOnLava => Motion != null && Motion.Params.Contact == UWMotionTables.ContactLava;

    /// <summary>Is the character currently moving horizontally? For creature
    /// perception: whoever stands still makes no noise (see UWCritter).</summary>
    public bool IsMoving => Motion != null && Motion.Params.Speed > 0;

    /// <summary>The picture's measured speed (UWPlayerFootsteps, its own part since cleanup step 4.7,
    /// 2026-10-18; the footsteps and the momentum are the core's since E9d).</summary>
    private readonly UWPlayerFootsteps mOFootsteps = new UWPlayerFootsteps();

    /// <summary>How fast the character really moved, smoothed - the head bob and the weapon's
    /// jitter read it (UWPlayerFootsteps.SmoothedHorizontalSpeed).</summary>
    public float SmoothedHorizontalSpeed => mOFootsteps.SmoothedHorizontalSpeed;

    /// <summary>The full forward speed of the current scheme with the load and terrain factor
    /// - what the head bob measures the current speed against.</summary>
    public float FullForwardSpeed => Motion != null
        ? NormalForwardSpeed * Motion.ForwardSpeed / UWPlayerMotion.BaseForwardSpeed
        : NormalForwardSpeed;

    /// <summary>The forward speed of the current scheme on normal ground - the original's base
    /// speed of 0x3AC, which the weapon jitter's thresholds are counted against.</summary>
    public float NormalForwardSpeed =>
        mScheme != null && UWControlScheme.IsModern ? mfModernForwardSpeed : mfOriginalForwardSpeed;

    /// <summary>Measures the speed after the frame's move (UWPlayerFootsteps.MeasureSpeed).</summary>
    /// <summary>The measured speed, at the movement's late stage of the game tick (phase E step E4-11).</summary>
    private void fMeasureSpeed()
    {
        mOFootsteps.MeasureSpeed(transform.position, NormalForwardSpeed);
    }

    /// <summary>On the ground and not hovering or swimming - the head bob runs only then, as
    /// the original skips it while the player is off the ground. LAVA IS GROUND: one walks on
    /// it, and the original's bob (PlayerMotion_seg034_2F89_604) asks only for the off-ground
    /// bit; until 2026-10-02 every liquid tile stopped the bob and the weapon's jitter (per
    /// user: "on lava the head bob is missing").</summary>
    public bool IsWalkingOnGround => fIsOnGround() && !fIsHovering()
        && (!IsInLiquid || IsOnLava);

    /// <summary>Floating in the air with Levitate or Fly - the original's motion_state bit 0x08
    /// (PHYSICS.C parse_player_terr), which makes the player louder (UWCharacter.IsInMotionState).
    /// </summary>
    public bool IsHovering => fIsHovering();

    private void Awake()
    {
        mScheme = GetComponent<UWControlScheme>();
        mOInput = new UWPlayerInput(this, mScheme);
    }

    private void Start()
    {
        // The game tick runs this loop's stages (phase E step E4-11).
        UWTickStages.Join(this, UWTickStage.Movement, UWTickStage.MovementTriggers, UWTickStage.MovementLate);

        mOInput.Bind(GetComponentInChildren<UWGameUI>(), mScheme.Controls.Player);
    }

    /// <summary>An input in place of the player's (the session trace's script, phase E step E4b-0); null for the player's.</summary>
    public static IUWMovementInput ScriptedInput;

    /// <summary>Whether the movement's step ran this frame: its move triggers follow (the tick's MovementTriggers).</summary>
    private bool mbStepRan;

    /// <summary>The motion the step ran on (fBeforeStep).</summary>
    private UWPlayerMotion mOStepMotion;

    /// <summary>
    /// THE MOVEMENT'S STAGES OF THE GAME TICK (phase E step E4-11): before the step the transform's read-back and the
    /// frame's switches and input (fBeforeStep), after it the picture (fAfterStep); the move triggers' stage then the
    /// debug fields and the footsteps (fAfterTriggers); the late stage the measured speed.
    /// </summary>
    bool IUWTickLoop.BeforeRule(UWTickStage peStage)
    {
        switch (peStage)
        {
            case UWTickStage.Movement:
                return fBeforeStep();

            case UWTickStage.MovementTriggers:
                return mbStepRan;

            default:
                fMeasureSpeed();

                return false;
        }
    }

    void IUWTickLoop.AfterRule(UWTickStage peStage, bool pbResult)
    {
        if (peStage == UWTickStage.Movement)
            fAfterStep(pbResult);
        else
            fAfterTriggers();
    }

    private bool fBeforeStep()
    {
        mbStepRan = false;

        fUpdateDebugFields();

        UWPlayerMotion lOMotion = fEnsureMotion();

        // NO WORLD, NO MOTION: the main menu at launch and the frames before the loader's Start
        // have no floor to stand on, so the player stands still - no falling, no footsteps
        // (cleanup 4.1, 2026-10-18). Until then the CharacterController path ran there, its
        // gravity held only by the stopped game clock.
        if (lOMotion == null)
        {
            fStandStill();

            return false;
        }

        mOStepMotion = lOMotion;

        UWGameSession lOSession = UWGameSession.Current;

        // THE SWITCHES (UWUserSettings, the Graphics menu's Motion rows): Original's whole steps of its frame length with
        // the view drawn between them, Smooth's precision mode in one frame per rendered frame, Modern's motor on top.
        lOSession.Movement.Switches = new UWMovementSwitches
        {
            Smooth = UWUserSettings.MotionSmooth,
            Modern = UWUserSettings.MotionModern,
            SmoothStepTicks = miCoreStepTicks,
            OriginalFrameTicks = UWUserSettings.OriginalFrameTicks,
            ModernRampTicks = UWUserSettings.ModernRampTicks,
            SmoothRampTicks = UWUserSettings.SmoothRampTicks,
            InputBlocked = mScheme != null && mScheme.IsWorldInputBlocked
        };
        lOSession.Movement.Input = ScriptedInput ?? mOInput;

        fListen(lOSession);

        return true;
    }

    /// <summary>Without a world: no cursor walk, no pending jump, no momentum.</summary>
    private void fStandStill()
    {
        UWGameSession.Current?.Movement.StandStill(mOInput);
    }

    /// <summary>
    /// One command of the easy movement, from the keys or from the three arrows under the
    /// compass (UWHudCompass). A turn snaps onto the 45 degree line when the view is not on
    /// one; a step carries half a tile forward or a quarter back, and does nothing at all when
    /// something is in the way - the original's CheckIfItemFitsInTile is likewise all or
    /// nothing.
    ///
    /// It is the original's step since 2026-10-06 (UWPlayerMotion.EasyStep: the target,
    /// CheckIfItemFitsInTile, the floor-kind rule, the drop) and its gate
    /// (UWPlayerMotion.MayEasyMove). The CharacterController path's sweep of the capsule along
    /// the step went in cleanup 4.1 (2026-10-18).
    /// </summary>
    public bool TryEasyMovement(int piCommand)
    {
        UWGameSession lOSession = UWGameSession.Current;

        // The step, its gate and what it gives the world are the session's (phase E step E4-10, UWSessionMovement.EasyMove).
        if (lOSession == null || !lOSession.EasyMove(UWProgramRun.Current.TickHost, piCommand, mScheme != null && mScheme.IsWorldInputBlocked))
            return false;

        // The transform takes the motion's place and heading (the step's footstep is the session's make_noise, E9d).
        fApplyMotionToTransform(Motion);

        return true;
    }

    /// <summary>The motion's place and heading on the body at once (an easy step made by the session for the trace's script,
    /// G-f4c-1; TryEasyMovement does the same after its step).</summary>
    public void ShowMotionNow()
    {
        if (Motion != null)
            fApplyMotionToTransform(Motion);
    }

    /// <summary>A window holds the world's input (the easy step's gate).</summary>
    public bool IsWorldInputBlocked => mScheme != null && mScheme.IsWorldInputBlocked;

    /// <summary>Is the character currently levitating or flying?</summary>
    private bool fIsHovering()
    {
        return Motion != null && (Motion.CurrentState == UWPlayerMotion.State.Levitating
            || Motion.CurrentState == UWPlayerMotion.State.Flying);
    }

    // ------------------------------------------------------------------
    // The motion core (stage 3 of the motion rework, 2026-10-05)
    // ------------------------------------------------------------------

    /// <summary>
    /// THE PLAYER ON THE ENGINE-FREE CORE: since stage 3 of the motion rework his motion is
    /// UW.EXE's own (UWPlayerMotion on UWMotionCore) - the params block that persists between
    /// frames, the commands of CalculateMotionFromCommand, the acceleration by the motion
    /// weight, the states with their speeds (swimming three tenths, lava a half, levitation a
    /// tenth, flying seven tenths, slow fall two tenths), the ledge that holds a creeping
    /// player and lets a running one off, the jump of 0x263 with the height cuts, the fall
    /// damage through the Acrobat check, the slide along walls with the camera following. The
    /// transform is set from the params every frame; there is no physics body (W11b).
    ///
    /// This component is the FACADE: it has the input of both schemes turned into the one command
    /// a frame of the original takes (keyboard poll seg034_2F89_1DA, pointer scheme seg034_2F89_4E;
    /// UWPlayerInput since cleanup 4.7), feeds the frame's PIT ticks (UWMotionStepper), writes the
    /// position and the camera yaw back, and acts on
    /// the frame's result - the damage, the landing sound. What the controller path did on its
    /// own - hover oscillation, knockback, slope keep, fall grace - has no part here; that path
    /// went in cleanup 4.1 (2026-10-18).
    ///
    /// THE MOTION IS THE SESSION'S, made by the level build (UWSessionPlayer.MakeMotion, cleanup plan 2 G-f2, 2026-12-18;
    /// made here on the first frame with a world until then, and placed from the transform where a placement came first).
    /// </summary>
    public UWPlayerMotion Motion => UWGameSession.Current != null ? UWGameSession.Current.PlayerState.Motion : null;

    /// <summary>Whether a motion exists - false only without a world (UWLevelLoader.HasWorld):
    /// since cleanup 4.1 (2026-10-18) the core is the one path, the Inspector switch to the
    /// CharacterController path is gone.</summary>
    public bool UsesMotionCore => Motion != null;

    /// <summary>The motion this body was last drawn from: a new one (the build made it) snaps the picture onto it.</summary>
    private UWPlayerMotion mOSeenMotion;

    /// <summary>The fine ticks handed to the motion so far, for the smoke run's check against the clock (the session's
    /// stepper since phase E step E4-10).</summary>
    internal long MotionFed => UWGameSession.Current != null ? UWGameSession.Current.Movement.Stepper.Fed : 0;

    /// <summary>
    /// THE SIMULATION STEP (2026-10-06, per user after the first test: "the movements and the
    /// looking around are not as smooth any more"). The original runs one motion frame per
    /// rendered frame with the ticks that passed - 13 to 17 of them at its 15 to 20 frames a
    /// second. Doing the same at 60 or 144 frames a second gives 4 or 5 ticks a frame, an
    /// integer: every other frame moves and turns a fifth more than its neighbour, and the
    /// positions and the yaw are whole units on top. So the frame runs in STEPS OF THIS MANY
    /// TICKS, and the camera is drawn between the last two states (the creatures do the same
    /// with their pictures). 16 would be the original's own frame length at its usual pace,
    /// with the acceleration (0x60 a frame, ten frames to the run) and the turn (7.25 degrees a
    /// frame at the key) at the original's speeds - but the stop then felt late (per user,
    /// 2026-10-06: 'das Abbremsen ist schon deutlich weiter'): nine steps of decay plus up to a
    /// step until the release is seen plus a step of interpolation. 8 halves all three; the
    /// run is reached in 0.28 s. The mouse look is NOT stepped: its delta goes onto both states
    /// at once.
    /// </summary>
    [Header("Motion core (stage 3 of the motion rework)")]
    [SerializeField]
    [Tooltip("Without effect since the second stage of the precision mode: Smooth runs one frame per rendered frame with the frame's time in 1/256 ticks (FineTicks), cut at MaxFrameTicks whatever this says; Original takes the frame length of the Motion dialog's 'Original fps' (UWMotionStepper).")]
    [Range(1, 32)]
    private int miCoreStepTicks = 4;

    /// <summary>The yaw the transform was last written with: the drawn heading. The core's own except between two
    /// steps of Original with the even picture, where the view is drawn on its way to it. Nobody turns the transform
    /// but fWriteYaw since phase E step E2c - the look and the loader turn the core (TurnBy, SetHeading).</summary>
    private int miLastWrittenYaw;

    // The position last written (mOLastWrittenPosition) went with G-f2: nothing moves the transform but this component
    // and noclip's return (OnEnable), so a frame no longer compares it to find a move from outside.

    [SerializeField]
    private int miDebugCoreSpeed;

    [SerializeField]
    private string msDebugCoreState;

    [SerializeField]
    private int miDebugCoreContact;

    [SerializeField]
    private int miDebugCoreZ;

    [SerializeField]
    private int miDebugCoreVz;

    /// <summary>The session's motion (the build makes it, G-f2); a new one - a build on a new world - snaps the picture
    /// onto its spot, which the session placed it at (a placement waits there for the motion).</summary>
    private UWPlayerMotion fEnsureMotion()
    {
        UWPlayerMotion lOMotion = Motion;

        if (lOMotion != null && !ReferenceEquals(lOMotion, mOSeenMotion))
        {
            mOSeenMotion = lOMotion;
            UWGameSession.Current.Movement.Stepper.ResetTime();
            fSnapInterpolation(lOMotion);
            fApplyMotionToTransform(lOMotion);
        }

        return lOMotion;
    }

    /// <summary>
    /// One frame on the core: THE SESSION'S STEP (phase E step E4-10, 2026-12-07; UWSessionMovement.Step) - the motion's
    /// switches, the frame's ticks, the player's values, the command the input builds (UWPlayerInput), the steps and their
    /// results. Here, around it: the transform's read-back before (someone else moved it), its write after, then the move
    /// triggers the steps met and the held fall damage (StepMovementTriggers), the footsteps.
    /// </summary>
    /// <summary>
    /// After the step: nothing ran (no motion, the second game's blink) - the session's momentum stands at 0; else THE PICTURE: Smooth draws the
    /// current state (the step snapped); Original's Stepped sets the view once per step (UWUserSettings.MotionViewStepped -
    /// with 16 ticks the 15-20 pictures a second of the original on DOSBox), Even draws it between the steps at the
    /// monitor's rate. The move triggers the steps met fire after it (the tick's next stage), so that a teleport is not
    /// overwritten by the step; then the held fall damage.
    /// </summary>
    private void fAfterStep(bool pbRan)
    {
        if (!pbRan)
            return;

        mbStepRan = true;

        UWGameSession lOSession = UWGameSession.Current;
        UWPlayerMotion lOMotion = mOStepMotion;

        if (UWUserSettings.MotionSmooth || UWUserSettings.MotionViewStepped)
        {
            lOSession.Movement.Snap(lOMotion);
            fApplyMotionToTransform(lOMotion);
        }
        else
            fApplyMotionToTransform(lOMotion, lOSession.Movement.Alpha);
    }

    /// <summary>After the move triggers: the debug fields (the footsteps are the session's make_noise since E9d).</summary>
    private void fAfterTriggers()
    {
        UWPlayerMotion lOMotion = mOStepMotion;

        miDebugCoreSpeed = lOMotion.Params.Speed;
        msDebugCoreState = lOMotion.CurrentState.ToString();
        miDebugCoreContact = lOMotion.Params.Contact;
        miDebugCoreZ = lOMotion.Params.Z;
        miDebugCoreVz = lOMotion.Params.Vz;
    }

    /// <summary>The session whose landing sound this listens to.</summary>
    private UWGameSession mOListening;

    private void fListen(UWGameSession pOSession)
    {
        if (pOSession == mOListening)
            return;

        if (mOListening != null)
            mOListening.Movement.LandingSound -= fOnLandingSound;

        mOListening = pOSession;

        if (pOSession != null)
            pOSession.Movement.LandingSound += fOnLandingSound;
    }

    private void OnDestroy()
    {
        fListen(null);
    }

    private static void fOnLandingSound(int piEffect, int piVolume)
    {
        UWAudioService.PlayEffect(piEffect, piVolume);
    }

    /// <summary>The transform from the params: the feet at the fine position and height, the
    /// body a foot offset above them (as UWLevelLoader.fPlacePlayerOnFloor sets it), the yaw
    /// from the camera yaw - drawn pfAlpha of the way from the state before the last step to
    /// the current one (1 = the current state, as after a placement).</summary>
    private void fApplyMotionToTransform(UWPlayerMotion pOMotion, float pfAlpha = 1f)
    {
        pfAlpha = Mathf.Clamp01(pfAlpha);

        // The state before the last step is the session's (phase E step E4-10).
        UWSessionMovement lOMovement = UWGameSession.Current.Movement;

        // The fine positions with their fraction (0 without the precision mode), as world points.
        Vector3 lOFeet = Vector3.Lerp(
            fFineToWorld(lOMovement.PrevFineX, lOMovement.PrevFineY, lOMovement.PrevFineZ),
            fFineToWorld(pOMotion.FineX, pOMotion.FineY, pOMotion.FineZ),
            pfAlpha);

        int liYaw = (lOMovement.PrevYaw + Mathf.RoundToInt((short)(pOMotion.CameraYaw - lOMovement.PrevYaw) * pfAlpha)) & 0xFFFF;

        transform.position = lOFeet + (Vector3.up * FootOffset);
        fWriteYaw(liYaw);
    }

    /// <summary>THE ONE WRITER OF THE BODY'S TURN: the transform's rotation from a heading in the original's units.</summary>
    private void fWriteYaw(int piYaw)
    {
        transform.rotation = Quaternion.Euler(0f, UWViewpoint.AngleToDegrees(piYaw), 0f);
        miLastWrittenYaw = piYaw;
    }

    /// <summary>
    /// THE LOOK TURNS THE PLAYER (phase E step E2c, 2026-12-04): the turn goes onto the core's camera yaw at once, in
    /// the original's units, and the transform is written from it. Until this step the look rotated the transform and
    /// the next frame on the core took the difference - the heading had two homes for a part of every frame, and a
    /// reader in between had to add the two (CoreYaw). Both states of the picture's interpolation take the turn, so
    /// the mouse does not wait for a step, while the simulated turn (the turn input, the deflection follow) is stepped
    /// and drawn between the steps as the position is. The same rounding to a unit per call as the difference had.
    /// Without a core (no world yet) the transform turns.
    /// </summary>
    public void TurnBy(float pfDegrees)
    {
        if (Motion == null)
        {
            transform.Rotate(0f, pfDegrees, 0f);
            return;
        }

        int liTurn = Mathf.RoundToInt(pfDegrees * UWWorldScale.FullCircleUnits / 360f);

        if (liTurn == 0)
            return;

        Motion.CameraYaw = (Motion.CameraYaw + liTurn) & 0xFFFF;
        UWGameSession.Current.Movement.TurnPrev(liTurn);
        fWriteYaw((miLastWrittenYaw + liTurn) & 0xFFFF);
    }

    /// <summary>
    /// THE LOADER'S HEADING (a loaded save, a teleport with a heading, a new game; phase E step E2c), in the original's
    /// units: onto the core's two yaws as a placement sets them (UWPlayerMotion.PlaceAt), the picture's interpolation
    /// onto it, the transform written from it. Without a core - the first placement is still to come - the transform
    /// holds it and the placement takes it from there (fPlaceMotionFromTransform, the loader's hand-over of a spot).
    /// </summary>
    public void SetHeading(int piAngle)
    {
        piAngle &= 0xFFFF;
        UWGameSession.Current.PlayerState.SetHeading(piAngle);

        if (Motion != null)
            UWGameSession.Current.Movement.SetPrevYaw(piAngle);

        fWriteYaw(piAngle);
    }

    /// <summary>Back from noclip (the player object was inactive and was put at the spectator
    /// camera's spot) or any other re-activation: the motion takes the transform's spot - THE ONE PLACE WHERE THE
    /// TRANSFORM IS READ since G-c2, a debug hand-over.</summary>
    private void OnEnable()
    {
        if (Motion != null)
            fPlaceMotionFromTransform();
    }

    /// <summary>Both interpolation states onto the current one: after a placement, a teleport,
    /// an easy step.</summary>
    private void fSnapInterpolation(UWPlayerMotion pOMotion)
    {
        UWGameSession.Current.Movement.Snap(pOMotion);
    }

    /// <summary>A fine position with its fraction as a world point (UWUnits' scale, the half tile
    /// of the axes, no rounding).</summary>
    private static Vector3 fFineToWorld(float pfX, float pfY, float pfZ)
    {
        return new Vector3(
            (pfX * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize,
            pfZ * UWWorldScale.UnitsPerOriginalUnit,
            (pfY * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize);
    }

    /// <summary>The feet's world height on the core: the params' fine z (with its fraction) as
    /// a world height - the floor the player stands or swims on, slope included.</summary>
    public float CoreFeetHeight => Motion != null ? Motion.FineZ * UWWorldScale.UnitsPerOriginalUnit : transform.position.y - FootOffset;

    /// <summary>The feet in zpos steps: the params' height over eight, what phys_affect_player
    /// writes into the player object (UnderworldExhumed PHYSICS.C:401, PN.z >> 3) - the height
    /// the rules that count on the tile grid measure from (UWCharacter.GetFeetZPos, since cleanup
    /// 4.1, 2026-10-18). Without a world the transform's feet.</summary>
    public int FeetZPos => Motion != null ? Motion.FeetZPos : UWUnits.WorldToZPos(transform.position.y - FootOffset);

    /// <summary>
    /// A MOTION CORE'S FEET AS A WORLD POINT, the fraction with it: where the player IS for the rules (phase E step
    /// E2, 2026-12-04) - the motion's current state, not the picture's. Original with the Even picture draws the body
    /// between two steps (fApplyMotionToTransform with the stepper's alpha), and the camera hangs at the view's offset
    /// beside the body (UWPlayerTerrain). For what needs a world point of the session's player (UWWorld's drops).
    /// </summary>
    public static Vector3 FeetPointOf(UWPlayerMotion pOMotion)
    {
        return fFineToWorld(pOMotion.FineX, pOMotion.FineY, pOMotion.FineZ);
    }

    /// <summary>How far the transform's origin sits above the body's bottom, in world units: half the height (40) of
    /// the capsule the player carried until phase D2 W11b (2026-12-02), whose centre was the origin. The bottom is
    /// what the capsule's bounds gave as the feet (BodyBottom).</summary>
    public const float OriginAboveBottom = 20f;

    /// <summary>The capsule's skin, which lay between its bottom and the floor: the motion's feet are this much
    /// below the body's bottom.</summary>
    public const float BottomAboveFeet = 0.05f;

    /// <summary>How far the transform's origin sits above the feet. THE ONE HOME since cleanup 4.1 (2026-10-18): the
    /// motion's write-back, its placement and the loader's placement on the floor (UWLevelLoader.fPlacePlayerOnFloor)
    /// all use it. A constant since W11b; until then read from the CharacterController (its bottom plus its skin).</summary>
    public const float FeetBelowOrigin = OriginAboveBottom + BottomAboveFeet;

    public float FootOffset => FeetBelowOrigin;

    /// <summary>The middle of the body's bottom - where the capsule's bounds ended, BottomAboveFeet above the
    /// motion's feet. The drop, the throw, the touch and the liquid entry measure from here (UWPlayerThrow.GetFeet).</summary>
    public Vector3 BodyBottom => transform.position - (Vector3.up * OriginAboveBottom);

    /// <summary>
    /// The transform's yaw in the original's units, ROUNDED (since 2026-10-10): the transform
    /// gives back an angle written as 45 degrees as 44.99998, and the truncating
    /// UWViewpoint.DegreesToAngle made that 8191 instead of 8192 - the look's delta then pulled
    /// the camera yaw one unit below the eighth, and the easy turn to the right (which snaps up
    /// to the next eighth) landed on the same eighth again: the compass disc's right arrow did
    /// nothing after a few clicks until the pointer was locked and freed (per user).
    /// </summary>
    private int fTransformYawToAngle()
    {
        return UWHeadings.DegreesToAngleUnits(transform.eulerAngles.y);
    }

    /// <summary>
    /// THE PLACEMENT IS THE CORE'S (cleanup plan 2, G-c2, 2026-12-18): the loader hands the feet's spot in the
    /// original's units (fine x/y 0 to 0x3FFF, fine z 0 to 0x3FF) - a level entry, a loaded save, a teleport - and the
    /// motion takes it with PlaceAt and the heading last set (the reset of PlacePlayerInTile_seg008_6D1); the transform
    /// snaps onto the params. Until G-c2 the loader set the transform and this read it back (PlaceFromTransform).
    /// Without a running world (no motion yet) the transform alone stands there, as before.
    /// </summary>
    /// <summary>The body drawn where the session's motion stands and faces (a game's start placed it in the core,
    /// UWSessionStart, G-f4a): nothing without a motion.</summary>
    public void FollowMotion()
    {
        UWPlayerMotion lOMotion = fEnsureMotion();

        if (lOMotion != null)
            fApplyMotionToTransform(lOMotion);
    }

    public void PlaceAt(int piX, int piY, int piFineZ)
    {
        // The spot is the session player's (G-f2): onto its motion, or waiting for the build to make one.
        UWGameSession.Current.PlayerState.PlaceAt(piX, piY, piFineZ);

        UWPlayerMotion lOMotion = fEnsureMotion();

        if (lOMotion == null)
        {
            // Only the picture stands there until the motion is made.
            transform.position = new Vector3(UWUnits.OriginalToWorldAxis(Mathf.Clamp(piX, 0, 0x3FFF)),
                UWUnits.OriginalToWorldHeight(Mathf.Clamp(piFineZ, 0, 0x3FF)) + FootOffset, UWUnits.OriginalToWorldAxis(Mathf.Clamp(piY, 0, 0x3FFF)));

            return;
        }

        UWGameSession.Current.Movement.Stepper.ResetTime();
        fSnapInterpolation(lOMotion);
        fApplyMotionToTransform(lOMotion);
    }

    private void fPlaceMotionFromTransform()
    {
        if (Motion == null)
            return;

        Vector3 lOFeet = transform.position - (Vector3.up * FootOffset);
        int liX = Mathf.Clamp(UWViewpoint.WorldToOriginalX(lOFeet.x), 0, 0x3FFF);
        int liY = Mathf.Clamp(UWViewpoint.WorldToOriginalY(lOFeet.z), 0, 0x3FFF);
        int liZ = Mathf.Clamp(UWViewpoint.WorldToOriginalZ(lOFeet.y), 0, 0x3FF);

        Motion.PlaceAt(liX, liY, liZ, fTransformYawToAngle());
        UWGameSession.Current.Movement.Stepper.ResetTime();
        fSnapInterpolation(Motion);
        fApplyMotionToTransform(Motion);
    }

    /// <summary>On the ground: the core's contact state. Without a world the player stands.
    /// </summary>
    private bool fIsOnGround()
    {
        return Motion == null || !Motion.IsAirborne;
    }
}
