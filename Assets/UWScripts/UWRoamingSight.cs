using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

/// <summary>
/// Roaming Sight (spell class 11, minor class 7 when cast, effect slot 1): the view
/// detaches from the body and travels across the level while the figure stays put.
///
/// BELONGS TO THE EFFECT, NOT TO THE CASTING. The view is set up and ended from
/// UWCharacter.fApplyActiveSpells, and ALL endings converge there: expiry,
/// clicking the icon away, sleep and loading a saved game.
///
/// ONE EXCEPTION, THE ORIGINAL'S BUG (xt_spells, UnderworldExhumed SPELLS.C, read 2026-10-12;
/// followed by the user's decision of 2026-10-12): cast with all three slots taken, the view
/// detaches all the same with no spell in the bar (Begin with pbWithoutSpell). No expiry and no
/// icon ends it then; the original's GameInputMode 8 locks the view window, the inventory, the
/// runes, the options and saving, as ours does while the view roams. THE WAYS OUT, the
/// original's: a death without a silver tree (real_death runs reset_game, which reattaches the
/// eye, and the start menu follows) or quitting the program - in ours the death's main menu
/// loads or starts anew, which rebuilds the scene. A resurrection at the silver tree clears the
/// spells but not the view in the original; in ours a resurrection on another level ends it
/// with the level change (one on the same level was not tried). OURS ADDS Escape in the modern scheme, as for the spell (below).
/// Until 2026-10-12 ours left the camera alone when no slot was free.
///
/// THE FIGURE STANDS STILL, gravity included - that is how the original does it, suppressing its entire
/// movement calculation meanwhile. Whoever casts the spell mid-jump hangs in
/// the air and only continues falling at the end.
///
/// BOTH GAMES (UW2 plan G1 part D3, 2026-11-12): the second game's xt_spells case 7 is the first game's - home_cam(0)
/// at 0x458 with the pitch -0x400, move_cam's same steps and clamp, attach_eye(-1), GameInputMode + 8, and
/// dispel_spell reattaching the eye - so UWVitalsUw2 drives this component as UWCharacter does on the first game.
/// Both games start it through Start (one player host H3, 2026-12-15) with their pointer cell (PointerCell; null asks
/// the first game's UWGameUI); the spell ends on the session's vitals.
/// </summary>
public sealed class UWRoamingSight : MonoBehaviour
{
    /// <summary>How high the view rises. The reference sets 0x458 = 1112 original units,
    /// so 278 in our units.
    ///
    /// THAT IS ABOVE THE CEILING (256), and that is correct: the ceiling quad is built with
    /// a downward-pointing normal, and both dungeon shaders discard back faces. From
    /// above, the ceiling is therefore invisible and the view looks down into the rooms. The
    /// only condition: if someone switches the shaders to double-sided drawing, the
    /// view abruptly becomes one single ceiling surface.</summary>
    [SerializeField]
    [Tooltip("Height of the detached view in world units. Original 0x458 divided by four.")]
    private float mfHeight = 278f;

    /// <summary>The view points slightly downwards. The reference sets -1024 in its
    /// angle measure, which is 5.625 degrees - negative there because its coordinate system pitches
    /// the other way round (see UWViewpoint.PitchToDegrees).</summary>
    [SerializeField]
    [Tooltip("Downward pitch angle in degrees. Original -1024, i.e. 5.625 degrees.")]
    private float mfPitchDegrees = 5.625f;

    /// <summary>
    /// How fast the view turns and travels.
    ///
    /// CONVERTED, NOT GUESSED: the reference turns per tick by 0x400 = 1024 heading units
    /// (5.625 degrees) and travels about 128 original units (32 world units, half a
    /// tile). Its tick is 0.097659 seconds, i.e. 10.24 ticks per second - giving 57.6 degrees
    /// and 327.68 world units per second.
    ///
    /// FOR COMPARISON: the figure walks at about 200 and turns at 105 degrees per second. So the
    /// view glides one and a half times as fast and turns half as fast as the figure. That is
    /// not a calculation error, but it is noticeable when trying it out - and the reference's tick is
    /// itself marked there as an estimate from breakpoints. Hence adjustable.
    ///
    /// READ 2026-09-25 (ovr134_AF7): the original steps once PER FRAME, steered only by the
    /// pointer's third of the view window, so its speed is its frame rate - not measured yet
    /// (Todo.md, marker audit row 24). So ours steps by the original's amounts - 0x400 of the
    /// heading (5.625 degrees) and the sine or cosine >> 8 (half a tile, 32 world units) - at
    /// mfOriginalFramesPerSecond, which stays the reference's 10.24 until the measurement.
    /// </summary>
    [SerializeField]
    [Tooltip("How many frames a second the original draws while the view roams - each frame turns 5.625 degrees or travels half a tile. 10.24 is the reference's estimated tick; replace it by the measured value.")]
    private float mfOriginalFramesPerSecond = 10.24f;

    /// <summary>One frame's turn: 0x400 of the 16-bit heading.</summary>
    private const float TurnDegreesPerFrame = 5.625f;

    /// <summary>One frame's travel: the sine or cosine (up to 0x7FFF) >> 8, of 0x100 a tile -
    /// half a tile.</summary>
    private const float MoveUnitsPerFrame = 32f;

    private float mfTurnDegreesPerSecond => TurnDegreesPerFrame * mfOriginalFramesPerSecond;

    /// <summary>
    /// TRAVEL AT WALKING SPEED (per user, 2026-09-27: the turn feels right, "straight ahead I
    /// would take the walking speed"). The original has no speed of its own to copy - it steps
    /// once per drawn frame, unthrottled, far too fast in DOSBox - and half a tile per step at
    /// 10.24 steps a second glided one and a half times as fast as the figure walks. So the
    /// view travels as fast as the figure walks on normal ground in the current scheme; the
    /// turn stays 5.625 degrees per original step.
    /// </summary>
    private float mfMoveUnitsPerSecond
    {
        get
        {
            UWPlayerMovement lOMovement = UWScene.PlayerMovement;

            return lOMovement != null ? lOMovement.NormalForwardSpeed : MoveUnitsPerFrame * mfOriginalFramesPerSecond;
        }
    }

    /// <summary>The reference clamps the view to 0x180 to 0x3D80, that is the centre of
    /// tile 1 to the centre of tile 61. No height change, no collision check.
    /// </summary>
    private const float MinAxis = 64f;

    private const float MaxAxis = 3904f;

    private int miClaim;

    /// <summary>The view roams without a Roaming Sight spell (see the class comment) - the
    /// effect list's Stop does not end it.</summary>
    private bool mbWithoutSpell;

    private UWControlScheme mOScheme;

    /// <summary>The pointer's third of the view window while the left button is held: the column 0 to 2 from the left
    /// and the row 0 to 2 from the top; false when the pointer is not in the view or the button is not held. Null asks
    /// the first game's classic screen. Each game's row, given to Start.</summary>
    public delegate bool PointerCellFunction(out int piColumn, out int piRow);

    public PointerCellFunction PointerCell;

    /// <summary>The component whose view roams now (either game's), or null.</summary>
    private static UWRoamingSight msRunning;

    public bool IsRunning
    {
        get
        {
            return miClaim > 0 && UWRemoteCamera.Current != null
                && UWRemoteCamera.Current.HasClaim(miClaim);
        }
    }

    /// <summary>The frame Escape ended the view in (modern scheme).</summary>
    private static int msEscapeFrame = -1;

    /// <summary>Escape ended the view in this very frame - the game's key routing (UWGameUI) must
    /// not open the menu with the same press, as it did for a cancelled dream (2026-10-13).</summary>
    public static bool EndedByEscapeThisFrame => msEscapeFrame == Time.frameCount;

    /// <summary>Whether the player's view is roaming right now - the options button does not
    /// open meanwhile (UWHudOptions), as in the original.</summary>
    public static bool IsAnyRunning
    {
        get { return msRunning != null && msRunning.IsRunning; }
    }

    /// <summary>
    /// WHERE THE VIEW LEAVES FROM (cleanup plan 2 phase E2 step E6c, D36 (a), 2026-12-10): the motion core's place and the
    /// view's heading (the world's avatar, UWSessionAvatar), as home_cam takes the player object's; until then the first
    /// game's body transform and the second game's body with the camera's yaw. Before a core exists, the transform given.
    /// </summary>
    public static void StartPlace(Transform pOFallback, out Vector3 pOAt, out float pfYaw)
    {
        IUWWorld lOWorld = UWGameSession.Current.World.LevelWorld;
        IUWPlayerAvatar lIPlayer = lOWorld != null ? lOWorld.Player : null;

        if (lIPlayer != null && lIPlayer.HasBody)
        {
            lIPlayer.GetEyePosition(out float lfX, out float lfZ);
            pOAt = new Vector3(lfX, 0f, lfZ);
            pfYaw = lIPlayer.ViewYawDegrees;

            return;
        }

        pOAt = pOFallback != null ? pOFallback.position : Vector3.zero;
        pfYaw = pOFallback != null ? pOFallback.eulerAngles.y : 0f;
    }

    /// <summary>Detaches the view. Can be called repeatedly - UWCharacter.fApplyActiveSpells runs
    /// on every spell change and on every twenty-second tick. pbWithoutSpell: cast with no free
    /// slot, nothing in the effect list ends it.</summary>
    public void Begin(Vector3 pOBodyPosition, float pfBodyYaw, bool pbWithoutSpell = false)
    {
        if (IsRunning)
            return;

        mbWithoutSpell = pbWithoutSpell;

        UWRemoteCamera lOCamera = UWRemoteCamera.Ensure();

        miClaim = lOCamera.Begin(UWRemoteCamera.SpellPriority,
            new Vector3(pOBodyPosition.x, mfHeight, pOBodyPosition.z),
            pfBodyYaw, mfPitchDegrees, false, fOnCameraEnded);
        msRunning = this;
    }

    private void OnDestroy()
    {
        if (msRunning == this)
            msRunning = null;
    }

    /// <summary>The session's vitals lose the effect (Escape, a level change) - both games' since one player host H3
    /// (2026-12-15; the first game asked its UWCharacter, the second gave an ender of its own, the same vitals).</summary>
    private void fEndSpell()
    {
        UWPlayerVitals lOVitals = UWGameSession.Current != null ? UWGameSession.Current.PlayerState.Vitals : null;

        if (lOVitals != null)
            lOVitals.EndSpellEffect(UWMiscSpell.MajorClass, UWMiscSpell.RoamingSightEffectMinor);
    }

    /// <summary>
    /// THE VIEW LEAVES, ONE START FOR BOTH GAMES (one player host, step H3, D95 (a), 2026-12-15): the component on the
    /// owner (made the first time), the game's pointer cell, the place from the core (StartPlace; before a core the body,
    /// else the camera). The spell's effect calls it (the first game at once, the second at its next frame's ticks), and
    /// a cast with every slot taken with pbWithoutSpell. Until H3 UWCharacter.fApplyRoamingSight, UWCastSeatUw1 and
    /// UWVitalsUw2.BeginRoamingSight each had these lines. Again while it runs: nothing (Begin).
    /// </summary>
    public static void Start(GameObject pOOwner, bool pbWithoutSpell, PointerCellFunction pfPointerCell)
    {
        if (pOOwner == null)
            return;

        UWRoamingSight lOSight = pOOwner.GetComponent<UWRoamingSight>();

        if (lOSight == null)
            lOSight = pOOwner.AddComponent<UWRoamingSight>();

        lOSight.PointerCell = pfPointerCell;

        UWPlayerMovement lOBody = UWScene.PlayerMovement;
        Camera lOView = Camera.main;
        Transform lOFallback = lOBody != null ? lOBody.transform : lOView != null ? lOView.transform : pOOwner.transform;

        StartPlace(lOFallback, out Vector3 lOFrom, out float lfYaw);
        lOSight.Begin(lOFrom, lfYaw, pbWithoutSpell);
    }

    /// <summary>A scripted travel added to the keys' (the smoke's step 'roaming sight moves', as UWPageInput.ScriptedPress);
    /// zero in play.</summary>
    public static float ScriptedForward;

    /// <summary>Where the roaming view is now; false when none roams (the smoke's step 'roaming sight').</summary>
    public bool TryGetViewPosition(out Vector3 pOAt)
    {
        pOAt = Vector3.zero;

        UWRemoteCamera lOCamera = UWRemoteCamera.Current;

        return miClaim > 0 && lOCamera != null && lOCamera.GetPose(miClaim, out pOAt, out float _, out float _);
    }

    /// <summary>The effect is gone: the owner's view comes back, unless it roams without the spell (Stop).</summary>
    public static void StopOn(GameObject pOOwner)
    {
        UWRoamingSight lOSight = pOOwner != null ? pOOwner.GetComponent<UWRoamingSight>() : null;

        if (lOSight != null)
            lOSight.Stop();
    }

    /// <summary>The effect list has no Roaming Sight (UWCharacter.fApplyRoamingSight): ends the
    /// view, unless it roams without the spell.</summary>
    public void Stop()
    {
        if (mbWithoutSpell)
            return;

        fEnd();
    }

    private void fEnd()
    {
        mbWithoutSpell = false;

        if (miClaim <= 0)
            return;

        int liClaim = miClaim;

        // Remember first, then clear: the callback should not try to end the spell a second
        // time.
        miClaim = 0;

        if (UWRemoteCamera.Current != null)
            UWRemoteCamera.Current.End(liClaim);
    }

    /// <summary>The camera was dropped from outside - on a level change, for example. Then
    /// the spell must end as well, otherwise it would stay in the icon bar without a view.</summary>
    private void fOnCameraEnded()
    {
        if (miClaim <= 0)
            return;

        miClaim = 0;
        mbWithoutSpell = false;

        fEndSpell();
    }

    private void Update()
    {
        UWFrameOrder.Mark("UWRoamingSight.Update");

        if (miClaim <= 0)
            return;

        UWRemoteCamera lOCamera = UWRemoteCamera.Current;

        if (lOCamera == null || !lOCamera.HasClaim(miClaim))
        {
            miClaim = 0;
            mbWithoutSpell = false;

            return;
        }

        // If the trap view is on top, nothing moves here - the view belongs to it
        // for that time, and the key press that ends it should not also move the view.
        if (!lOCamera.IsClaimActive(miClaim))
            return;

        if (mOScheme == null)
            mOScheme = UWScene.ControlScheme;

        if (mOScheme == null || mOScheme.Controls == null)
            return;

        // IN THE MODERN SCHEME THERE IS NO WAY OUT VIA THE SPELL ICON: the classic
        // interface is switched off there, so the icon bar cannot be clicked. Without
        // this line one would be trapped in the view until expiry. DELIBERATE ADDITION - the
        // original has no modern scheme.
        // ESCAPE ENDS THE SPELL as the icon's click does, not the camera alone: fEnd clears the
        // claim first, so fOnCameraEnded never ended the spell, and the next spell change or
        // tick (UWCharacter.fApplyActiveSpells) began the view again (2026-10-13, reference
        // audit, finding of the fix agents).
        if (UWControlScheme.Ui.Policy.RoamingSightEndsOnEscape
            && UWInput.HasKeyboard && UWBack.Takes(UWBackOwner.RoamingSight))
        {
            bool lbWithSpell = !mbWithoutSpell;

            msEscapeFrame = Time.frameCount;
            fEnd();

            if (lbWithSpell)
                fEndSpell();

            return;
        }

        Vector3 lOPosition;
        float lfYaw;
        float lfPitch;

        if (!lOCamera.GetPose(miClaim, out lOPosition, out lfYaw, out lfPitch))
            return;

        float lfTurn;
        float lfForward;

        // THE KEYS STEER IN BOTH SCHEMES: turning on Turn and the X axis of Move, travel on the
        // Y axis of Move. In the original scheme that is a DELIBERATE DEVIATION (per user,
        // 2026-09-27: the original steers by the pointer alone, which is clumsy - "I would allow
        // the keyboard anyway"); the pointer's thirds with the left button add to it.
        lfTurn = mOScheme.Controls.Player.Turn.ReadValue<float>()
            + mOScheme.Controls.Player.Move.ReadValue<Vector2>().x;
        lfForward = mOScheme.Controls.Player.Move.ReadValue<Vector2>().y + ScriptedForward;

        if (UWControlScheme.Ui.Policy.PointerThirdsSteerSight)
        {
            fReadPointerThirds(out float lfPointerTurn, out float lfPointerForward);

            lfTurn += lfPointerTurn;
            lfForward += lfPointerForward;
        }

        lfTurn = Mathf.Clamp(lfTurn, -1f, 1f);
        lfForward = Mathf.Clamp(lfForward, -1f, 1f);

        lfYaw += lfTurn * mfTurnDegreesPerSecond * Time.deltaTime;

        lOPosition += Quaternion.Euler(0f, lfYaw, 0f) * Vector3.forward
            * lfForward * mfMoveUnitsPerSecond * Time.deltaTime;

        lOPosition.x = Mathf.Clamp(lOPosition.x, MinAxis, MaxAxis);
        lOPosition.z = Mathf.Clamp(lOPosition.z, MinAxis, MaxAxis);
        lOPosition.y = mfHeight;

        lOCamera.SetPose(miClaim, lOPosition, lfYaw, mfPitchDegrees);
    }

    /// <summary>
    /// THE ORIGINAL SCHEME STEERS BY THE POINTER (ovr134_AF7, marker audit row 24): the view
    /// window is cut into thirds each way - the left third turns left, the right third right,
    /// the top third travels forward, the bottom third back, the middle does nothing - every
    /// frame WHILE THE LEFT BUTTON IS HELD (per user in the original, 2026-09-27; the routine
    /// itself asks no button, so its caller must, as the walking in the view does). Ours
    /// steered with the movement keys in both schemes until 2026-09-27. Outside the view window
    /// nothing moves (what the original does with a pointer over the panels was not read).
    /// </summary>
    private void fReadPointerThirds(out float pfTurn, out float pfForward)
    {
        pfTurn = 0f;
        pfForward = 0f;

        if (PointerCell != null)
        {
            if (PointerCell(out int liCellColumn, out int liCellRow))
            {
                pfTurn = Mathf.Clamp(liCellColumn, 0, 2) - 1;
                pfForward = 1 - Mathf.Clamp(liCellRow, 0, 2);
            }

            return;
        }

        UWGameUI lOGameUi = UWScene.GameUi;

        if (lOGameUi == null || !UWPointer.HasMouse || !UWPointer.LeftHeld)
            return;

        Vector2 lOPointer = UWPointer.Position;

        if (!lOGameUi.ClassicScreen.IsScreenPositionInGameArea(lOPointer))
            return;

        UWPlayerThrow.GetPointerInView(lOGameUi, lOPointer, out int liX, out int liY);

        // x * 3 / width and y * 3 / height as the original divides; its y counts from the top,
        // GetPointerInView's from the bottom.
        int liColumn = Mathf.Clamp((liX * 3) / (ViewWidth + 1), 0, 2);
        int liRow = Mathf.Clamp(((ViewHeight - liY) * 3) / (ViewHeight + 1), 0, 2);

        pfTurn = liColumn - 1;
        pfForward = 1 - liRow;
    }

    /// <summary>The view window in the original's pixels, 0 to 0xAC and 0 to 0x71
    /// (UWPlayerThrow.GetPointerInView).</summary>
    private const int ViewWidth = 0xAC;

    private const int ViewHeight = 0x71;
}
