using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;
using UnderworldRevisited;
using UnderworldRevisited.Build;

/// <summary>
/// Water and lava under the player's feet.
///
/// Which tile carries what is stored in TERRAIN.DAT (see UWLevelLoader.IsWaterTile and
/// IsLavaTile). What happens then, however, is not recorded anywhere in the data and comes
/// from the user's description (2026-09-01):
///
///   WATER: you swim. The view is an estimated 16 to 32 above the floor height of the
///   tile (since readjusted, see UWSettings.SwimViewHeight) and sways. The swimming skill makes you faster and reduces the
///   sway. Staying in the water too long without training causes damage - the user was
///   not sure about this last point, so it can be switched off in the
///   settings.
///
///   LAVA: you walk normally, only slower, and take damage.
///
/// Swimming is implemented via the camera height, not via the body: the
/// CharacterController cannot sink into the floor, so a lowered body would
/// push against the floor. The body therefore keeps standing on the ground, and only
/// the view slides to the height the user gave - visually it is the same.
///
/// Creatures are deliberately not affected here. They do not avoid lava and take no
/// damage there either, see UWCritter.
///
/// THE RULES ARE THE SESSION'S since cleanup plan 2 phase E step E4-9 (2026-12-07, UWSessionTerrain: swimming and lava
/// from the motion core's contact, the swim counter, the lava, the second game's noise, the automap and the band); this
/// class draws the view - the swimmer's dip, sway and roll, the head and levitation bob - and plays the water's rushing.
/// </summary>
// After the movement: the view of where the frame ended (UWUpdateOrder, cleanup 4.7).
[DefaultExecutionOrder(UWUpdateOrder.Terrain)]
public class UWPlayerTerrain : MonoBehaviour, IUWTickLoop
{
    private UWLevelLoader mOLevelLoader;
    private UWPlayerMovement mOMovement;
    private Transform mOCamera;

    private float mfBaseCameraLocalY;
    private float mfAppliedCameraOffset;
    private float mfAppliedCameraRoll;

    /// <summary>The ground's rules are the session's (phase E step E4-9, UWSessionTerrain); this class draws the view.</summary>
    private static UWSessionTerrain fTerrain => UWGameSession.Current != null ? UWGameSession.Current.Terrain : null;

    /// <summary>PLAYER.DAT 0xB9, the session's (UWSessionTerrain.SwimCounter). Public for the save game.</summary>
    public int SwimCounter => fTerrain != null ? fTerrain.SwimCounter : 0;

    public const int SwimCounterOnEntering = UWPlayerTerrainRules.SwimCounterOnEntering;

    /// <summary>A counter unit is an eighth of a zpos step, a zpos step two world units.</summary>
    private const float SwimCounterWorldUnit = 0.25f;

    /// <summary>The session's: the core's contact is water and no Water Walk holds the player on top.</summary>
    public bool IsSwimming => fTerrain != null && fTerrain.IsSwimming;

    /// <summary>The session's: the core's contact is lava.</summary>
    public bool IsOnLava => fTerrain != null && fTerrain.IsOnLava;

    public void Init(UWLevelLoader pOLevelLoader, Transform pOCamera)
    {
        mOLevelLoader = pOLevelLoader;
        mOCamera = pOCamera;

        // The eye 0xA4 above the feet, as the original's get_eye puts it (UWWorldScale.EyeHeight); the
        // transform's origin sits FootOffset above them.
        if (mOCamera != null)
            mfBaseCameraLocalY = mOMovement != null ? UWWorldScale.EyeHeight - mOMovement.FootOffset : mOCamera.localPosition.y;
    }

    private void Awake()
    {
        mOMovement = GetComponent<UWPlayerMovement>();
    }

    /// <summary>The game tick runs this loop's stages (phase E step E4-11).</summary>
    private void Start()
    {
        UWTickStages.Join(this, UWTickStage.Terrain);
    }

    /// <summary>
    /// THE RULES ARE THE SESSION'S STEP (phase E step E4-9, 2026-12-07): swimming and lava from the core's contact, the swim
    /// counter, the lava, the second game's noise, the automap and the band (UWSessionTerrain), which the game tick runs at
    /// the terrain's stage (E4-11). What follows it is the view.
    /// </summary>
    bool IUWTickLoop.BeforeRule(UWTickStage peStage)
    {
        fListen(UWGameSession.Current);

        return true;
    }

    void IUWTickLoop.AfterRule(UWTickStage peStage, bool pbResult)
    {
        // NO SOUND ON ENTERING. Until 2026-09-21 the water sound was played here; the user
        // listened for it in the original and there is none - walking into water is silent.
        // The sound belongs to what falls IN: the player's own jump (UWPlayerMovement.fLandingSound)
        // and anything that lands in the water (UWSessionMotion.Splash).
        // What one DOES hear in the water is the rushing: effect 0 held for as long as one is
        // in it (UWAudioService.UpdateWaterLoop, built 2026-09-21 after the user described it).
        UWAudioService.UpdateWaterLoop(IsSwimming);

        if (UWGameSession.Current != null && UWGameSession.Current.Game.Terrain.BobsViewInWater)
        {
            fUpdateViewBobUw2();

            return;
        }

        // The view's water line sits over the core's feet, not over the tile's low edge (2026-10-06, a water slope).
        fUpdateCamera(UWSettings.Instance, mOMovement != null ? mOMovement.CoreFeetHeight : 0f);
    }

    /// <summary>The session whose events this listens to.</summary>
    private UWGameSession mOListening;

    /// <summary>The session's events: the music when punt_fightmode put the weapon away (UWGameSession.FightPunted: the
    /// water, the jail), the noise's sound, the scroll's line when the djinn's mud bakes.</summary>
    private void fListen(UWGameSession pOSession)
    {
        if (pOSession == mOListening)
            return;

        if (mOListening != null)
        {
            mOListening.FightPunted -= fOnFightPunted;
            mOListening.Terrain.NoiseDue -= fOnNoise;
            mOListening.Terrain.MudBakedUw2 -= fOnMudBaked;
        }

        mOListening = pOSession;

        if (pOSession != null)
        {
            pOSession.FightPunted += fOnFightPunted;
            pOSession.Terrain.NoiseDue += fOnNoise;
            pOSession.Terrain.MudBakedUw2 += fOnMudBaked;
        }
    }

    private void OnDestroy()
    {
        fListen(null);
    }

    /// <summary>punt_fightmode's music: the first game's level theme whatever plays (seg014_1DC5_15C5,
    /// UWMusicSelector.OnCombatModeLeft), the second game's set_random_walking_music (UWMusicSelectorUw2.WeaponDrawn).</summary>
    private void fOnFightPunted()
    {
        if (mOListening != null && mOListening.Game.Game == UWGame.Uw2)
            UWAudioService.MusicUw2?.WeaponDrawn(false);
        else
            UWAudioService.MusicUw1?.PickLevelTheme();
    }

    private static void fOnNoise(int piSound, int piVolume)
    {
        UWAudioService.PlayEffect(piSound, piVolume);
    }

    /// <summary>To the second game's scroll (per user 2026-11-14, test 38.7: the world's own presentation is the first
    /// game's message channel, which the second game's session does not have, so the line went nowhere).</summary>
    private static void fOnMudBaked()
    {
        UWWorld lOWorld = UWScene.World;

        if (lOWorld == null)
            return;

        IUWPresentation lOScroll = UWSleepUw2.Current != null ? UWSleepUw2.Current.ScrollPresentation(lOWorld) : lOWorld.Presentation;

        lOScroll.AddGeneralMessage(UWPlayerRecordUw2.MudBakesString);
    }

    /// <summary>The viewing distance of the current light level in tile rows: how deep the
    /// render band goes, and with it how far one can see at all - what is not drawn cannot be
    /// looked at either (see Interaction.IsWithinSight).</summary>
    public int ViewingDistance
    {
        get { return fGetViewingDistance(); }
    }

    /// <summary>The viewing distance of the current light level (SHADES.DAT), the most rows
    /// the band reaches; without a lighting component the full depth.</summary>
    private int fGetViewingDistance()
    {
        // The light level of the rules is the session's player's (phase E step E2a; UWLighting.GameLightLevel before).
        UWPlayerLight lOLight = UWGameSession.Current.PlayerState.Light;
        UWShades.Entry lOShade;

        if (lOLight != null && mOLevelLoader.UWDataImporter.Shades != null
            && mOLevelLoader.UWDataImporter.Shades.TryGet(lOLight.RuleLevel, out lOShade))
            return lOShade.ViewingDistance;

        return UWExplorationRules.RenderBandMaxDepth;
    }

    /// <summary>
    /// While swimming the view sinks to the given height above the tile floor and
    /// sways around it. The calculation uses the camera's world position, so it does not
    /// matter how deep the camera hangs below the player object.
    /// </summary>
    private void fUpdateCamera(UWSettings pOSettings, float pfTileFloor)
    {
        if (mOCamera == null)
            return;

        float lfWanted = 0f;

        if (IsSwimming)
        {
            float lfHeight = pOSettings != null ? pOSettings.SwimViewHeight : 17f;

            // SwimViewHeight is the view at the counter of 0x60 set on entering; every failed
            // swimming check lowers it further (see UWPlayerTerrainRules.SwimCheck).
            lfHeight -= (SwimCounter - SwimCounterOnEntering) * SwimCounterWorldUnit;

            // THE SWAY by the swimming view's switch (UWUserSettings.SwimViewMode, 2026-10-15):
            // only Smooth, our gentle sine that calms with the Swimming skill, scaled by its
            // strength, rides on the followed height here; Original's own bob is added
            // unfollowed below (fGetOriginalSwimHeight), Off has none. The dip by the counter
            // above stays in every setting.
            float lfSway = 0f;

            if (UWUserSettings.SwimViewMode == UWHeadBobRules.ModeEnum.Smooth)
            {
                float lfRough = pOSettings != null ? pOSettings.SwimSwayUnskilled : 4f;
                float lfSteady = pOSettings != null ? pOSettings.SwimSwaySkilled : 1f;
                float lfFrequency = pOSettings != null ? pOSettings.SwimSwayFrequency : 1.1f;

                lfSway = Mathf.Sin(Time.time * lfFrequency * Mathf.PI * 2f)
                    * Mathf.Lerp(lfRough, lfSteady, fGetSwimSkillFraction(pOSettings))
                    * UWUserSettings.SwimViewStrength;
            }

            // The rigid distance between player object and camera, without EVERYTHING this method put on it last frame -
            // the followed offset, Original's swim offsets, the head and levitation bob (cleanup plan 2, G25, 2026-11-27:
            // until then only the followed offset came off, so the follow chased Original's wave and damped it; the
            // original adds it to PN.z + 0xA4 and nothing cancels it, uw1 motion/PLAYMOVE.C:527-544; the second game's
            // fSwimViewUw2 takes its whole mfAppliedBobUw2 off).
            float lfRigidOffset = mOCamera.position.y - transform.position.y - mfAppliedExtraUw1;

            lfWanted = pfTileFloor + lfHeight + lfSway - (transform.position.y + lfRigidOffset);
        }

        float lfSpeed = pOSettings != null ? pOSettings.SwimViewFollowSpeed : 60f;

        mfAppliedCameraOffset = Mathf.MoveTowards(mfAppliedCameraOffset, lfWanted, lfSpeed * Time.deltaTime);

        // The head bob's phase first: the swimmer's view reads the same clock byte (tsteps).
        float lfHeadBob = fGetHeadBob();

        fUpdateOriginalSwimView();

        // The view's offset from the eye (UWWorldScale.ViewOffsetAcross/Up, head_view's record): across
        // as it is, up turned with the camera's pitch (its up leans forward by the pitch).
        float lfPitch = mOCamera.localEulerAngles.x * Mathf.Deg2Rad;

        Vector3 lOLocal = mOCamera.localPosition;
        mfAppliedExtraUw1 = mfAppliedCameraOffset + lfHeadBob + fGetLevitationBob() + (mOSwimView.HeightEighths * SwimCounterWorldUnit);
        lOLocal.x = UWWorldScale.ViewOffsetAcross;
        lOLocal.y = mfBaseCameraLocalY + mfAppliedExtraUw1 + (UWWorldScale.ViewOffsetUp * Mathf.Cos(lfPitch));
        lOLocal.z = UWWorldScale.ViewOffsetUp * Mathf.Sin(lfPitch);

        mOCamera.localPosition = lOLocal;
    }

    /// <summary>The original's swimming offsets of the moment (UWSwimViewRules), zero unless
    /// the switch stands on Original and the player swims.</summary>
    private UWSwimViewRules.Offsets mOSwimView;

    /// <summary>What fUpdateCamera put on the camera's height last frame above its base (G25).</summary>
    private float mfAppliedExtraUw1;

    /// <summary>The roll's pace on the session clock (cleanup plan 2 phase E step E1e; a float of the engine's scaled
    /// seconds until then).</summary>
    private readonly UWRatePacer mOSwimViewRoll = new UWRatePacer(UWSwimViewRules.OriginalRollsPerSecond);

    /// <summary>The frame's game time in the session clock's fine ticks; none without a session.</summary>
    private static int fFrameFineTicks()
    {
        return UWGameSession.Current != null ? UWGameSession.Current.Clock.FrameFineTicks : 0;
    }

    /// <summary>
    /// THE ORIGINAL'S SWIMMING VIEW (UWSwimViewRules, parse_effect): new offsets
    /// OriginalRollsPerSecond times a second, held in between, so the view jumps as in the
    /// original at twenty frames a second and not with our frame rate. The draws come from the
    /// session's generator, as the weapon's jitter does.
    /// </summary>
    private void fUpdateOriginalSwimView()
    {
        if (!IsSwimming || mOMovement == null || UWUserSettings.SwimViewMode != UWHeadBobRules.ModeEnum.Original)
        {
            mOSwimView = default;
            mOSwimViewRoll.Reset();

            return;
        }

        if (!mOSwimViewRoll.Due(fFrameFineTicks()))
            return;

        bool lbStanding = mOMovement.SmoothedHorizontalSpeed
            < mOMovement.NormalForwardSpeed * UWHeadBobRules.StandingFraction;

        mOSwimView = UWSwimViewRules.GetOriginal(SwimCounter, mfHeadBobPhase,
            mOMovement.SmoothedHorizontalSpeed, mOMovement.FullForwardSpeed, lbStanding, UWPresentationRandom.Next);
    }

    /// <summary>
    /// THE LEVITATION BOB of WalkOnSurfaceTypes_seg034_93D (labels A6A to A91): while PD[0xB8]
    /// bit 3 stands - the player off the ground under Levitate or Fly (UWPlayerMotion.SurfaceBits)
    /// - the view rides |16 - (clock / 8)| * 3 above the body, a triangle wave over the 256
    /// ticks of the clock byte, one second, in eighths of a zpos step. Only on the motion core;
    /// the controller path had its own sine (fUpdateHover).
    /// </summary>
    private float fGetLevitationBob()
    {
        if (mOMovement == null || !mOMovement.UsesMotionCore || (mOMovement.Motion.SurfaceBits & 8) == 0)
            return 0f;

        int liClock = Mathf.FloorToInt(Time.time * UWCritter.PitTicksPerSecond) & 0xFF;
        int liEighths = Mathf.Abs(16 - (liClock >> 3)) * 3;

        return liEighths * SwimCounterWorldUnit;
    }

    private float mfHeadBobPhase;

    /// <summary>What fUpdateViewBobUw2 put on the camera's height last frame.</summary>
    private float mfAppliedBobUw2;

    /// <summary>
    /// THE SECOND GAME'S VIEW BOB (per user, 2026-11-06: no bobbing in the air under Levitate and Fly): the same
    /// two as the first game's (uw2 motion/PLAYMOVE.C move_player's bobEffect while walking, parse_effect's
    /// |16 - tsteps / 8| * 3 under motion_state 8), the only part of this class's view the second game's session runs
    /// so far - its water, lava and swim view are phase 4 (Update). Added to the camera's height as a change from
    /// the last frame, so the eye the session set stays as it is.
    /// </summary>
    private void fUpdateViewBobUw2()
    {
        if (mOCamera == null)
            return;

        float lfBob = fGetHeadBob() + fGetLevitationBob() + fSwimViewUw2();

        // THE EYE AND THE VIEW'S OFFSET AS THE FIRST GAME'S (UW2 beta gate, 2026-11-25, per user with a pair in front of a
        // plain wall: every joint of ours 7 rows higher than the original's, the same at every height - the eye too low).
        // The second game's get_eye is the first's (uw2 motion/PLAYMOVE.C: PN.z + 0xA4) and its camera the same head_view;
        // the first game's correction of 2026-10-29 (the eye 0xA4 above the feet, the view's record -8 across and 11 up,
        // turned with the pitch; fUpdateOriginalSwimView) had never reached this path, which only added the bob to the
        // camera where the scene put it. Now it is set as there, the bob on top.
        float lfPitch = mOCamera.localEulerAngles.x * Mathf.Deg2Rad;
        float lfBase = mOMovement != null ? UWWorldScale.EyeHeight - mOMovement.FootOffset : mfBaseCameraLocalY;
        Vector3 lOLocal = mOCamera.localPosition;

        lOLocal.x = UWWorldScale.ViewOffsetAcross;
        lOLocal.y = lfBase + lfBob + (UWWorldScale.ViewOffsetUp * Mathf.Cos(lfPitch));
        lOLocal.z = UWWorldScale.ViewOffsetUp * Mathf.Sin(lfPitch);
        mOCamera.localPosition = lOLocal;
        mfAppliedBobUw2 = lfBob;
    }

    /// <summary>
    /// The swimming view on the second game's camera, as a height on top of its eye (fUpdateViewBobUw2 adds it as a
    /// change): the first game's dip to SwimViewHeight above the water and lower with the counter, Smooth's sway or
    /// Original's offsets (fUpdateOriginalSwimView); the roll and jitter are LateUpdate's, as on the first game.
    /// </summary>
    private float fSwimViewUw2()
    {
        UWSettings lOSettings = UWSettings.Instance;
        float lfWanted = 0f;

        if (IsSwimming && mOMovement != null && mOCamera != null)
        {
            float lfHeight = (lOSettings != null ? lOSettings.SwimViewHeight : 17f) - ((SwimCounter - SwimCounterOnEntering) * SwimCounterWorldUnit);
            float lfSway = 0f;

            if (UWUserSettings.SwimViewMode == UWHeadBobRules.ModeEnum.Smooth)
                lfSway = Mathf.Sin(Time.time * (lOSettings != null ? lOSettings.SwimSwayFrequency : 1.1f) * Mathf.PI * 2f)
                    * Mathf.Lerp(lOSettings != null ? lOSettings.SwimSwayUnskilled : 4f, lOSettings != null ? lOSettings.SwimSwaySkilled : 1f,
                        fGetSwimSkillFraction(lOSettings)) * UWUserSettings.SwimViewStrength;

            // The eye without what this class put on it.
            float lfRigidOffset = mOCamera.position.y - transform.position.y - mfAppliedBobUw2;

            lfWanted = mOMovement.CoreFeetHeight + lfHeight + lfSway - (transform.position.y + lfRigidOffset);
        }

        float lfSpeed = lOSettings != null ? lOSettings.SwimViewFollowSpeed : 60f;

        mfAppliedCameraOffset = Mathf.MoveTowards(mfAppliedCameraOffset, lfWanted, lfSpeed * Time.deltaTime);
        fUpdateOriginalSwimView();

        return mfAppliedCameraOffset + (mOSwimView.HeightEighths * SwimCounterWorldUnit);
    }

    /// <summary>
    /// THE HEAD BOB, in world units (UWHeadBobRules): the phase runs on real time like the
    /// original's PIT counter, the offset comes in eighths of a zpos step, the same unit as the
    /// swim counter. Not in water or in the air. The menu bar's three-way switch
    /// (UWUserSettings.HeadBobMode, per user): Off - "there are enough people who cannot take
    /// it" -, Original with its steps, or Smooth, our curve through the same table.
    /// </summary>
    private float fGetHeadBob()
    {
        mfHeadBobPhase = UWHeadBobRules.AdvancePhase(mfHeadBobPhase, Time.deltaTime);

        UWHeadBobRules.ModeEnum leMode = UWUserSettings.HeadBobMode;

        if (leMode == UWHeadBobRules.ModeEnum.Off || mOMovement == null || IsSwimming || !mOMovement.IsWalkingOnGround)
            return 0f;

        float lfEighths = leMode == UWHeadBobRules.ModeEnum.Smooth
            ? UWHeadBobRules.GetSmoothOffset(mfHeadBobPhase, mOMovement.SmoothedHorizontalSpeed, mOMovement.FullForwardSpeed)
                * UWUserSettings.HeadBobStrength
            : UWHeadBobRules.GetOffset(mfHeadBobPhase, mOMovement.SmoothedHorizontalSpeed, mOMovement.FullForwardSpeed);

        return lfEighths * SwimCounterWorldUnit;
    }

    /// <summary>
    /// The sideways tilt. It sits in LateUpdate because UWPlayerLook sets the camera rotation
    /// completely anew in Update - a roll angle set earlier would be gone again
    /// every frame. The angle is set absolutely, not added up, so that nothing
    /// builds up.
    /// </summary>
    private void LateUpdate()
    {
        UWFrameOrder.Mark("UWPlayerTerrain.LateUpdate");

        if (mOCamera == null)
            return;

        UWSettings lOSettings = UWSettings.Instance;

        float lfWanted = 0f;
        UWHeadBobRules.ModeEnum leMode = UWUserSettings.SwimViewMode;

        if (IsSwimming && leMode == UWHeadBobRules.ModeEnum.Smooth)
        {
            float lfRough = lOSettings != null ? lOSettings.SwimRollUnskilled : 1.5f;
            float lfSteady = lOSettings != null ? lOSettings.SwimRollSkilled : 0.3f;
            float lfFrequency = lOSettings != null ? lOSettings.SwimRollFrequency : 2.5f;

            lfWanted = Mathf.Sin(Time.time * lfFrequency * Mathf.PI * 2f)
                * Mathf.Lerp(lfRough, lfSteady, fGetSwimSkillFraction(lOSettings))
                * UWUserSettings.SwimViewStrength;
        }

        // Original's bank jumps to its value as the original's does; ours glides.
        bool lbOriginal = IsSwimming && leMode == UWHeadBobRules.ModeEnum.Original;

        mfAppliedCameraRoll = lbOriginal
            ? UWSwimViewRules.AngleToDegrees(mOSwimView.Bank)
            : Mathf.MoveTowards(mfAppliedCameraRoll, lfWanted, 30f * Time.deltaTime);

        Vector3 lOAngles = mOCamera.localEulerAngles;
        lOAngles.z = mfAppliedCameraRoll;

        // ORIGINAL'S HEADING AND PITCH JITTER, set absolutely from the look's own pitch and the
        // camera's resting yaw of 0 (the body carries the yaw), so nothing builds up; once more
        // after it ends, to put both back.
        bool lbJitter = lbOriginal && (mOSwimView.Heading != 0 || mOSwimView.Pitch != 0);

        if (lbJitter || mbSwimJitterApplied)
        {
            if (mOLook == null)
                mOLook = GetComponentInChildren<UWPlayerLook>();

            if (mOLook != null)
            {
                lOAngles.x = mOLook.Pitch + (lbJitter ? UWSwimViewRules.AngleToDegrees(mOSwimView.Pitch) : 0f);
                lOAngles.y = lbJitter ? UWSwimViewRules.AngleToDegrees(mOSwimView.Heading) : 0f;
            }

            mbSwimJitterApplied = lbJitter;
        }

        mOCamera.localEulerAngles = lOAngles;
    }

    private UWPlayerLook mOLook;

    private bool mbSwimJitterApplied;

    // THE CURRENT THAT IS NOT (the mechanism, fUpdateFlow with UWSettings.WaterFlowStrength and
    // WaterFlowHeadingDegrees, was switched off since 2026-09-03 and removed in cleanup step 4.4,
    // 2026-10-17, as nothing on the motion core read it). Its record stays:
    //
    // Current.
    //
    // The user observes in the original that at one spot you swim noticeably faster
    // west than in other directions (level 1, tile 13/26). The tile data
    // shows nothing there - the tile is flat, without slope, without an object, and its four
    // neighbours likewise. TERRAIN.DAT does not help at first either: the file does know
    // current directions (0x48, 0x50, 0x58, 0x60 - uw-formats.txt misreads these values
    // as swamp and ice), but none of them occurs in UW1.
    //
    // The solution lies in the original's movement routine: it does not read the
    // whole terrain value, only its bits 3 to 5, and turns them into one of four
    // slide directions. Ordinary water has the value 0x10, so (0x10 & 0x38) >> 3 = 2,
    // and the branch runs as soon as the swim bit is set.
    //
    // From this follows something easily overlooked: EVERY water in UW1 flows, and
    // everywhere in the same direction - all water tiles of the game carry the same value.
    // The user's spot is therefore nothing special, it is merely the one where it
    // was noticed.
    //
    // It acts as a FACTOR on your own movement, not as a push: whoever stands still does
    // not drift (checked by user in the original, 2026-09-01). This is computed in
    // UWPlayerMovement, where the movement direction is available.
    //
    // Which direction it is, the data do not say unambiguously. The routine knows only four
    // axes, but the user observed in the middle part of level 1 that it goes faster to the west
    // AND to the south (2026-09-01) - that is a diagonal, not an axis.
    // So the direction is stored here as a free angle: 225 degrees, south-west.
    //
    // RESOLVED, and against us (2026-09-03): the same south-west drift occurs in the
    // original while LEVITATING too and, as the user checked afterwards, even when
    // just walking on dry ground. So it has nothing to do with water - we
    // attributed a current that does not exist to a bug in the original. That is exactly why
    // the diagonal could not be explained.
    //
    // The strength is therefore set to zero, which switches the whole thing off. The mechanism
    // stays in place in case real per-tile currents turn up after all; we do NOT
    // replicate the original's bug.

    /// <summary>N plus N rolls from zero to the range minus one, as DiceRoll in UW.EXE.</summary>
    private int fGetSwimSkill()
    {
        UWPlayerVitals lOVitals = UWGameSession.Current.PlayerState.Vitals;

        return lOVitals != null ? lOVitals.GetSkill(UWPlayerData.Skill.Swimming) : 0;
    }

    private float fGetSwimSkillFraction(UWSettings pOSettings)
    {
        float lfFull = pOSettings != null ? pOSettings.SwimSkillForFullEffect : 15f;

        return lfFull <= 0f ? 1f : Mathf.Clamp01(fGetSwimSkill() / lfFull);
    }
}
