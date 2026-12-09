using UnityEngine;
using UWDataImport.UWData;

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
/// happens there only in fixed steps via the keys 1 to 3 (fUpdateClassicPitch).
/// </summary>
// Before the movement: the frame's turn goes into the frame's walk (UWUpdateOrder, cleanup 4.7).
[DefaultExecutionOrder(UWUpdateOrder.Look)]
public class UWPlayerLook : MonoBehaviour
{
    [SerializeField]
    [Tooltip("Camera that is pitched. Leave empty to look up Camera.main on start.")]
    private Transform mCameraTransform;

    [SerializeField]
    private float mfSensitivityX = 5f;

    [SerializeField]
    private float mfSensitivityY = 5f;

    [Header("Gamepad stick (degrees per second at full deflection)")]
    [SerializeField]
    private float mfStickSensitivityX = 180f;

    [SerializeField]
    private float mfStickSensitivityY = 180f;

    /// <summary>
    /// THE MODERN TURN KEYS' RATE (per user 2026-12-05, forum feedback): degrees per second while one is held, a fixed
    /// rate as the stick's at full deflection - so the same turn at any frame rate. Not scaled by the mouse's or the
    /// stick's speed setting.
    /// </summary>
    private const float KeyTurnDegreesPerSecond = 120f;

    [SerializeField]
    private float mfMinPitch = -60f;

    [SerializeField]
    private float mfMaxPitch = 60f;

    private UWControlScheme mScheme;
    private UWGameUI mOGameUi;
    private UWControls.PlayerActions mInput;

    /// <summary>Classic scheme: the current step, negative is up, positive is
    /// down.</summary>
    private int miClassicSteps;

    /// <summary>
    /// A HELD LOOK KEY REPEATS (GitHub issue 26, 2026-11-10: held, 1 and 3 tilted one step, the
    /// DOS game goes on): the original reads held keys from its key array no more often than every 30 ticks of its
    /// 1/256 s clock after the last key (Underworld Exhumed uw1 ui/MOUSE.C do_keyarray_input), so a held 1 or 3
    /// steps again about every 0.12 s.
    /// </summary>
    private const float ClassicLookRepeatSeconds = 30f / 256f;

    /// <summary>When a held look key steps again (unscaled time); infinity while none is held.</summary>
    private float mfClassicLookRepeatAt = float.PositiveInfinity;
    private float mfPitch;
    private UWControlScheme.SchemeEnum mePreviousScheme = UWControlScheme.SchemeEnum.Modern;

    public Transform CameraTransform
    {
        get { return mCameraTransform; }
        set { mCameraTransform = value; }
    }

    /// <summary>The view's own pitch in degrees - what the camera's x angle rests at. The
    /// swimmer's view jitters around it (UWPlayerTerrain, 2026-10-15).</summary>
    public float Pitch
    {
        get { return mfPitch; }
    }

    /// <summary>A run that drives the game itself (the smoke run, the session trace) keeps the real mouse and stick away from the
    /// look: a hand on the mouse, or the cursor's jump as the window takes it, turned the body between a load and its check
    /// (phase E step E4b-1). The run's own turns and swings (TurnBy, Swing) still go through.</summary>
    public static bool IgnoreDevices;

    /// <summary>
    /// A pitch of the look (degrees, down positive as the camera's x angle) in the original's units, positive up:
    /// 0x10000 a circle, a step of the classic look 0x400 (chg_plyp). Rounded - the modern scheme's pitch is free.
    /// </summary>
    public static int PitchToOriginal(float pfDegreesDown)
    {
        return -Mathf.RoundToInt(pfDegreesDown * UWWorldScale.FullCircleUnits / 360f);
    }

    /// <summary>THE VIEW'S PITCH GOES TO THE SESSION'S PLAYER with every change (UWSessionPlayer.ViewPitch, phase E
    /// step E2c): the look's own, without the shake and the swimmer's view that move the camera around it.</summary>
    private void fPublishPitch()
    {
        UWGameSession.Current.PlayerState.TakeViewPitch(PitchToOriginal(mfPitch));
    }

    /// <summary>The body the view turns with (the same object): its motion core holds the heading.</summary>
    private UWPlayerMovement mOBody;

    private void Awake()
    {
        mScheme = GetComponent<UWControlScheme>();
        mOBody = GetComponent<UWPlayerMovement>();
    }

    private void Start()
    {
        if (mCameraTransform == null && Camera.main != null)
            mCameraTransform = Camera.main.transform;

        mInput = mScheme.Controls.Player;

        // Straight ahead after a start or a load (per user, 2026-10-04: the view always pointed up)
        // - the original keeps the pitch in its data segment, not in PLAYER.DAT.
        fResetPitch();
        miQuietFrames = QuietFrames;
    }

    /// <summary>Frames in which the mouse does not turn the view: after the scene starts and after
    /// the pointer locks, the first deltas carry the jump of the pointer being caught.</summary>
    private const int QuietFrames = 3;

    private int miQuietFrames;

    private bool mbWasFree;

    private int miLoadCount = -1;

    private void Update()
    {
        UWControlScheme.SchemeEnum leCurrent = mScheme.Current;

        // When the scheme changes, the view points straight ahead again - the free pitch of the
        // mouse matches none of the fixed steps, and vice versa.
        if (mePreviousScheme != leCurrent)
            fResetPitch();

        mePreviousScheme = leCurrent;

        // A game loaded (or begun): straight ahead, whether or not the scene was rebuilt.
        if (miLoadCount != UWHelpNotes.LoadCount)
        {
            miLoadCount = UWHelpNotes.LoadCount;
            fResetPitch();
            miQuietFrames = QuietFrames;
        }

        // Under a menu or a screen the pointer is out too - the first deltas after it are quiet.
        if (mScheme.IsWorldInputBlocked)
        {
            mbWasFree = true;
            return;
        }

        if (leCurrent != UWControlScheme.SchemeEnum.Modern)
        {
            fUpdateClassicPitch();
            return;
        }

        // The pointer is out for the bags (UWModernBags): the mouse moves it, not the view. The
        // gamepad's right stick still turns it (UWGamepad) - it has nothing else to do there yet.
        if (mScheme.IsPointerFree)
        {
            mbWasFree = true;

            // Not while it moves the gamepad's pointer instead (UWGamepadPointer). The turn keys turn as with the pointer
            // locked (fApplyLook).
            fApplyLook(Vector2.zero, UWGamepadPointer.IsDriving ? Vector2.zero : fReadLookStick());

            return;
        }

        if (mbWasFree)
        {
            mbWasFree = false;
            miQuietFrames = Mathf.Max(miQuietFrames, QuietFrames);
        }

        if (miQuietFrames > 0)
        {
            miQuietFrames--;
            mInput.Look.ReadValue<Vector2>();
            return;
        }

        // A script owns the input (the session trace, phase E step E4b-0) or a run drives the game itself (the smoke run):
        // the real mouse and stick do not turn the body.
        if (IgnoreDevices || UWPlayerMovement.ScriptedInput != null)
            return;

        // The mouse delivers an already elapsed pixel delta (scaled down in the action to the
        // magnitude of the old Input Manager), whereas the stick delivers
        // a held deflection - that is why the latter additionally needs Time.deltaTime.
        fApplyLook(fReadLookMouse(), fReadLookStick());
    }

    /// <summary>The mouse's delta, its up and down reversed if the player wants it
    /// (UWUserSettings.MouseInvertY, the Controls dialog's keyboard tab).</summary>
    private Vector2 fReadLookMouse()
    {
        Vector2 lOMouse = mInput.Look.ReadValue<Vector2>();

        if (UWUserSettings.MouseInvertY)
            lOMouse.y = -lOMouse.y;

        return lOMouse;
    }

    /// <summary>The look stick, its up and down reversed if the player wants it
    /// (UWUserSettings.StickInvertY, the Controls dialog's gamepad tab).</summary>
    private Vector2 fReadLookStick()
    {
        Vector2 lOStick = mInput.LookStick.ReadValue<Vector2>();

        if (UWUserSettings.StickInvertY)
            lOStick.y = -lOStick.y;

        return lOStick;
    }

    private void fApplyLook(Vector2 pOMouseDelta, Vector2 pOStickDelta)
    {
        // The player's own factor on the mouse (UWUserSettings.MouseLookSpeed, the Controls
        // dialog); the stick keeps its degrees per second.
        float lfSpeed = UWUserSettings.MouseLookSpeed;

        // The stick's own factor (UWUserSettings.StickLookSpeed, the Controls dialog's gamepad tab).
        float lfStickSpeed = UWUserSettings.StickLookSpeed * Time.deltaTime;

        // The modern turn keys (ModernTurn, unbound unless the player gives them keys): a held key turns at a fixed rate,
        // the same way as the mouse and the stick, into the view's yaw the motion takes.
        float lfKeys = Mathf.Clamp(mInput.ModernTurn.ReadValue<float>(), -1f, 1f);

        float lfYaw = (pOMouseDelta.x * mfSensitivityX * lfSpeed) + (pOStickDelta.x * mfStickSensitivityX * lfStickSpeed)
            + (lfKeys * KeyTurnDegreesPerSecond * Time.deltaTime);
        float lfPitchDelta = (pOMouseDelta.y * mfSensitivityY * lfSpeed) + (pOStickDelta.y * mfStickSensitivityY * lfStickSpeed);

        // The turn is the motion core's (phase E step E2c): the body is turned from the core's heading.
        if (mOBody != null)
            mOBody.TurnBy(lfYaw);
        else
            transform.Rotate(0f, lfYaw, 0f);

        mfPitch = Mathf.Clamp(mfPitch - lfPitchDelta, mfMinPitch, mfMaxPitch);
        fPublishPitch();

        if (mCameraTransform != null)
            mCameraTransform.localEulerAngles = new Vector3(mfPitch, 0f, 0f);
    }

    /// <summary>The right stick is pushed up or down past a step (fUpdateClassicPitch).</summary>
    private bool mbStickPitchHeld;

    /// <summary>
    /// Classic scheme: tilt the view in fixed steps, as in the original - 1 one step
    /// down, 3 one step up, 2 straight again; the original's four steps of 5.625 degrees each way,
    /// up to 22.5 (Underworld Exhumed uw1 game/PLAYER.C chg_plyp: steps of 0x400 up to 0x1000 of
    /// 0x10000; per user 2026-10-29, after three of 15 since 2026-09-13). Free mouse look is
    /// reserved for the modern scheme.
    ///
    /// Not while typing - there the digits belong to the text entry, e.g. at "Move
    /// how many?".
    /// </summary>
    private void fUpdateClassicPitch()
    {
        if (mOGameUi == null)
            mOGameUi = GetComponentInChildren<UWGameUI>();

        if (mOGameUi != null && mOGameUi.TextEntry.IsTextEntryActive)
            return;

        UnderworldRevisited.UWSettings lOSettings = UnderworldRevisited.UWSettings.Instance;
        float lfStep = lOSettings != null ? lOSettings.ClassicLookStepDegrees : 5.625f;
        int liMaxSteps = lOSettings != null ? lOSettings.ClassicLookSteps : 4;

        int liSteps = miClassicSteps;
        float lfNow = Time.unscaledTime;

        if (mInput.LookDown.WasPressedThisFrame())
        {
            liSteps++;
            mfClassicLookRepeatAt = lfNow + ClassicLookRepeatSeconds;
        }

        if (mInput.LookUp.WasPressedThisFrame())
        {
            liSteps--;
            mfClassicLookRepeatAt = lfNow + ClassicLookRepeatSeconds;
        }

        // Held: a step each time the repeat comes due; one key alone repeats, both held cancel out.
        bool lbDownHeld = mInput.LookDown.IsPressed();
        bool lbUpHeld = mInput.LookUp.IsPressed();

        if (lbDownHeld == lbUpHeld)
            mfClassicLookRepeatAt = float.PositiveInfinity;
        else if (lfNow >= mfClassicLookRepeatAt)
        {
            liSteps += lbDownHeld ? 1 : -1;
            mfClassicLookRepeatAt = lfNow + ClassicLookRepeatSeconds;
        }

        if (mInput.LookReset.WasPressedThisFrame())
            liSteps = 0;

        // THE GAMEPAD'S RIGHT STICK up and down tilts a step per push (UWGamepad, per user
        // 2026-10-07); it has to come back near the middle before the next step.
        float lfStickPitch = UWGamepadPointer.IsDriving ? 0f : fReadLookStick().y;

        if (!mbStickPitchHeld && Mathf.Abs(lfStickPitch) >= 0.6f)
        {
            mbStickPitchHeld = true;
            liSteps += lfStickPitch > 0f ? -1 : 1;
        }
        else if (Mathf.Abs(lfStickPitch) < 0.3f)
        {
            mbStickPitchHeld = false;
        }

        liSteps = Mathf.Clamp(liSteps, -liMaxSteps, liMaxSteps);

        if (liSteps == miClassicSteps && Mathf.Approximately(mfPitch, liSteps * lfStep))
            return;

        miClassicSteps = liSteps;
        mfPitch = liSteps * lfStep;

        fPublishPitch();
        fApplyPitchKeepingRoll();
    }

    /// <summary>Sets only the pitch - the roll while swimming (UWPlayerTerrain) lives
    /// on the same camera and is left untouched.</summary>
    private void fApplyPitchKeepingRoll()
    {
        if (mCameraTransform == null)
            return;

        Vector3 lOAngles = mCameraTransform.localEulerAngles;

        mCameraTransform.localEulerAngles = new Vector3(mfPitch, 0f, lOAngles.z);
    }

    /// <summary>
    /// THE VIEW SWINGS (the second game's special spells 3 and 4: chg_plyp(+-3), uw2 game/PLAYER.C:540): the
    /// pitch moves by piSteps of the original's 0x400 (positive up) when one more step up would stay within the
    /// bound - mvcheck tests a step of 0x400 the other way for anything but -1 (sys/UTIL.C:19), so the swing
    /// may carry the view past the four steps; the next look key brings it back. In the modern scheme the
    /// same degrees, within its own bounds.
    /// </summary>
    public void Swing(int piSteps)
    {
        UnderworldRevisited.UWSettings lOSettings = UnderworldRevisited.UWSettings.Instance;
        float lfStep = lOSettings != null ? lOSettings.ClassicLookStepDegrees : 5.625f;
        int liMaxSteps = lOSettings != null ? lOSettings.ClassicLookSteps : 4;

        if (mScheme != null && mScheme.Current == UWControlScheme.SchemeEnum.Original)
        {
            // Ours counts down as positive: the original's pitch is -miClassicSteps.
            if (-miClassicSteps + 1 > liMaxSteps)
                return;

            miClassicSteps -= piSteps;
            mfPitch = miClassicSteps * lfStep;
        }
        else
            mfPitch = Mathf.Clamp(mfPitch - (piSteps * lfStep), mfMinPitch, mfMaxPitch);

        fPublishPitch();
        fApplyPitchKeepingRoll();
    }

    private void fResetPitch()
    {
        mfPitch = 0f;
        miClassicSteps = 0;

        fPublishPitch();
        fApplyPitchKeepingRoll();
    }
}
