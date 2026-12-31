using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Water and lava under the player's feet.
    ///
    /// Which tile carries what is stored in TERRAIN.DAT (see UWTileQueries.IsWaterTile and
    /// IsLavaTile). What happens then, however, is not recorded anywhere in the data and comes
    /// from observation of the original:
    ///
    ///   WATER: you swim. The view is an estimated 16 to 32 above the floor height of the
    ///   tile (see UWSettings.SwimViewHeight) and sways. The swimming skill makes you faster and reduces the
    ///   sway. Staying in the water too long without training causes damage - this last point is
    ///   uncertain, so it can be switched off in the settings.
    ///
    ///   LAVA: you walk normally, only slower, and take damage.
    ///
    /// Swimming is implemented via the camera height, not via the body: the body keeps
    /// standing on the ground, and only the view slides to the swim height.
    ///
    /// Creatures are deliberately not affected here. They do not avoid lava and take no
    /// damage there either, see UWCritter.
    ///
    /// THE RULES ARE THE SESSION'S (UWSessionTerrain: swimming and lava
    /// from the motion core's contact, the swim counter, the lava, the second game's noise, the automap and the band); this
    /// class draws the view - the swimmer's dip, sway and roll, the head and levitation bob - and plays the water's rushing.
    /// </summary>
    // After the movement: the view of where the frame ended (UWUpdateOrder).
    [DefaultExecutionOrder(UWUpdateOrder.Terrain)]
    public class UWPlayerTerrain : UWSceneBehaviour, IUWTickLoop
    {
        private UWPlayerMovement _movement;
        private Transform _camera;

        private float _baseCameraLocalY;
        private float _appliedCameraOffset;
        private float _appliedCameraRoll;

        /// <summary>The ground's rules are the session's (UWSessionTerrain); this class draws the view.</summary>
        private UWSessionTerrain Terrain => Scene.Session.Terrain;

        /// <summary>PLAYER.DAT 0xB9, the session's (UWSessionTerrain.SwimCounter). Public for the save game.</summary>
        public int SwimCounter => Terrain != null ? Terrain.SwimCounter : 0;

        public const int SwimCounterOnEntering = UWPlayerTerrainRules.SwimCounterOnEntering;

        /// <summary>A counter unit is an eighth of a zpos step, a zpos step two world units.</summary>
        private const float SwimCounterWorldUnit = 0.25f;

        /// <summary>The session's: the core's contact is water and no Water Walk holds the player on top.</summary>
        public bool IsSwimming => Terrain != null && Terrain.IsSwimming;

        /// <summary>The session's: the core's contact is lava.</summary>
        public bool IsOnLava => Terrain != null && Terrain.IsOnLava;

        public void Init(Transform camera)
        {
            _camera = camera;

            // The eye 0xA4 above the feet, as the original's get_eye puts it (UWWorldScale.EyeHeight); the
            // transform's origin sits FootOffset above them.
            if (_camera != null)
                _baseCameraLocalY = _movement != null ? UWWorldScale.EyeHeight - _movement.FootOffset : _camera.localPosition.y;
        }

        private void Awake()
        {
            _movement = GetComponent<UWPlayerMovement>();
        }

        /// <summary>The game tick runs this loop's stages.</summary>
        private void Start()
        {
            Scene.Stages.Join(this, UWTickStage.Terrain);
        }

        /// <summary>
        /// THE RULES ARE THE SESSION'S STEP: swimming and lava from the core's contact, the swim
        /// counter, the lava, the second game's noise, the automap and the band (UWSessionTerrain), which the game tick runs at
        /// the terrain's stage. What follows it is the view.
        /// </summary>
        bool IUWTickLoop.BeforeRule(UWTickStage stage)
        {
            Listen(Scene.Session);

            return true;
        }

        void IUWTickLoop.AfterRule(UWTickStage stage, bool result)
        {
            // NO SOUND ON ENTERING. In the original there is no water sound when walking into water.
            // The sound belongs to what falls IN: the player's own jump (UWPlayerMovement.OnLandingSound)
            // and anything that lands in the water (UWSessionMotion.Splash).
            // What one DOES hear in the water is the rushing: effect 0 held for as long as one is
            // in it (UWAudioService.UpdateWaterLoop).
            Scene.Audio.UpdateWaterLoop(IsSwimming);

            if (Scene.Session.Game.Facts.Terrain.BobsViewInWater)
            {
                UpdateViewBobUw2();

                return;
            }

            // The view's water line sits over the core's feet, not over the tile's low edge (a water slope).
            UpdateCamera(Scene.Tuning, _movement != null ? _movement.CoreFeetHeight : 0f);
        }

        /// <summary>The session whose events this listens to.</summary>
        private UWGameSession _listening;

        /// <summary>The session's events: the noise's sound, the scroll's line when the djinn's mud bakes.</summary>
        private void Listen(UWGameSession session)
        {
            if (session == _listening)
                return;

            if (_listening != null)
            {
                _listening.Terrain.NoiseDue -= OnNoise;
                _listening.Terrain.MudBakedUw2 -= OnMudBaked;
            }

            _listening = session;

            if (session != null)
            {
                session.Terrain.NoiseDue += OnNoise;
                session.Terrain.MudBakedUw2 += OnMudBaked;
            }
        }

        private void OnDestroy()
        {
            Listen(null);
        }

        private void OnNoise(int sound, int volume)
        {
            Scene.Audio.PlayEffect(sound, volume);
        }

        private void OnMudBaked()
        {
            Scene.Session.Presentation.AddGeneralMessage(UWPlayerRecordUw2.MudBakesString);
        }

        /// <summary>The viewing distance of the current light level in tile rows: how deep the
        /// render band goes, and with it how far one can see at all - what is not drawn cannot be
        /// looked at either (see UWWorldSight.Sees).</summary>
        public int ViewingDistance
        {
            get { return GetViewingDistance(); }
        }

        /// <summary>The viewing distance of the current light level (SHADES.DAT), the most rows
        /// the band reaches; without a lighting component the full depth.</summary>
        private int GetViewingDistance()
        {
            // The light level of the rules is the session's player's.
            UWPlayerLight light = Scene.Session.PlayerState.Light;
            UWShades.Entry shade;

            UWShades shades = Scene.Data.GameData.Shades;

            if (light != null && shades != null && shades.TryGet(light.RuleLevel, out shade))
                return shade.ViewingDistance;

            return UWExplorationRules.RenderBandMaxDepth;
        }

        /// <summary>
        /// While swimming the view sinks to the given height above the tile floor and
        /// sways around it. The calculation uses the camera's world position, so it does not
        /// matter how deep the camera hangs below the player object.
        /// </summary>
        private void UpdateCamera(UWSettings settings, float tileFloor)
        {
            if (_camera == null)
                return;

            float wanted = 0f;

            if (IsSwimming)
            {
                float height = settings != null ? settings.SwimViewHeight : 17f;

                // SwimViewHeight is the view at the counter of 0x60 set on entering; every failed
                // swimming check lowers it further (see UWPlayerTerrainRules.SwimCheck).
                height -= (SwimCounter - SwimCounterOnEntering) * SwimCounterWorldUnit;

                // THE SWAY by the swimming view's switch (UWUserSettings.SwimViewMode):
                // only Smooth, our gentle sine that calms with the Swimming skill, scaled by its
                // strength, rides on the followed height here; Original's own bob is added
                // unfollowed below (UpdateOriginalSwimView), Off has none. The dip by the counter
                // above stays in every setting.
                float sway = 0f;

                if (Settings.SwimViewMode == UWHeadBobRules.ModeEnum.Smooth)
                {
                    float rough = settings != null ? settings.SwimSwayUnskilled : 4f;
                    float steady = settings != null ? settings.SwimSwaySkilled : 1f;
                    float frequency = settings != null ? settings.SwimSwayFrequency : 1.1f;

                    sway = Mathf.Sin(Time.time * frequency * Mathf.PI * 2f)
                        * Mathf.Lerp(rough, steady, GetSwimSkillFraction(settings))
                        * Settings.SwimViewStrength;
                }

                // The rigid distance between player object and camera, without EVERYTHING this method put on it last frame -
                // the followed offset, Original's swim offsets, the head and levitation bob (the
                // original adds it to PN.z + 0xA4 and nothing cancels it, uw1 motion/PLAYMOVE.C:527-544; the second game's
                // SwimViewUw2 takes its whole _appliedBobUw2 off).
                float rigidOffset = _camera.position.y - transform.position.y - _appliedExtraUw1;

                wanted = tileFloor + height + sway - (transform.position.y + rigidOffset);
            }

            float speed = settings != null ? settings.SwimViewFollowSpeed : 60f;

            _appliedCameraOffset = Mathf.MoveTowards(_appliedCameraOffset, wanted, speed * Time.deltaTime);

            // The head bob's phase first: the swimmer's view reads the same clock byte (tsteps).
            float headBob = GetHeadBob();

            UpdateOriginalSwimView();

            // The view's offset from the eye (UWWorldScale.ViewOffsetAcross/Up, head_view's record): across
            // as it is, up turned with the camera's pitch (its up leans forward by the pitch).
            float pitch = _camera.localEulerAngles.x * Mathf.Deg2Rad;

            Vector3 local = _camera.localPosition;
            _appliedExtraUw1 = _appliedCameraOffset + headBob + GetLevitationBob() + (_swimView.HeightEighths * SwimCounterWorldUnit);
            local.x = UWWorldScale.ViewOffsetAcross;
            local.y = _baseCameraLocalY + _appliedExtraUw1 + (UWWorldScale.ViewOffsetUp * Mathf.Cos(pitch));
            local.z = UWWorldScale.ViewOffsetUp * Mathf.Sin(pitch);

            _camera.localPosition = local;
        }

        /// <summary>The original's swimming offsets of the moment (UWSwimViewRules), zero unless
        /// the switch stands on Original and the player swims.</summary>
        private UWSwimViewRules.Offsets _swimView;

        /// <summary>What UpdateCamera put on the camera's height last frame above its base.</summary>
        private float _appliedExtraUw1;

        /// <summary>The roll's pace on the session clock.</summary>
        private readonly UWRatePacer _swimViewRoll = new UWRatePacer(UWSwimViewRules.OriginalRollsPerSecond);

        /// <summary>The frame's game time in the session clock's fine ticks; none without a session.</summary>
        private int FrameFineTicks()
        {
            return Scene.Session.Clock.FrameFineTicks;
        }

        /// <summary>
        /// THE ORIGINAL'S SWIMMING VIEW (UWSwimViewRules, parse_effect): new offsets
        /// OriginalRollsPerSecond times a second, held in between, so the view jumps as in the
        /// original at twenty frames a second and not with our frame rate. The draws come from the
        /// session's generator, as the weapon's jitter does.
        /// </summary>
        private void UpdateOriginalSwimView()
        {
            if (!IsSwimming || _movement == null || Settings.SwimViewMode != UWHeadBobRules.ModeEnum.Original)
            {
                _swimView = default;
                _swimViewRoll.Reset();

                return;
            }

            if (!_swimViewRoll.Due(FrameFineTicks()))
                return;

            bool standing = _movement.SmoothedHorizontalSpeed
                < _movement.NormalForwardSpeed * UWHeadBobRules.StandingFraction;

            _swimView = UWSwimViewRules.GetOriginal(SwimCounter, _headBobPhase,
                _movement.SmoothedHorizontalSpeed, _movement.FullForwardSpeed, standing, Scene.Session.PresentationRandom.Next);
        }

        /// <summary>
        /// THE LEVITATION BOB of WalkOnSurfaceTypes_seg034_93D (labels A6A to A91): while PD[0xB8]
        /// bit 3 stands - the player off the ground under Levitate or Fly (UWPlayerMotion.SurfaceBits)
        /// - the view rides |16 - (clock / 8)| * 3 above the body, a triangle wave over the 256
        /// ticks of the clock byte, one second, in eighths of a zpos step.
        /// </summary>
        private float GetLevitationBob()
        {
            if (_movement == null || !_movement.UsesMotionCore || (_movement.Motion.SurfaceBits & 8) == 0)
                return 0f;

            int clock = Mathf.FloorToInt(Time.time * UWCritter.PitTicksPerSecond) & 0xFF;
            int eighths = Mathf.Abs(16 - (clock >> 3)) * 3;

            return eighths * SwimCounterWorldUnit;
        }

        private float _headBobPhase;

        /// <summary>What UpdateViewBobUw2 put on the camera's height last frame.</summary>
        private float _appliedBobUw2;

        /// <summary>
        /// THE SECOND GAME'S VIEW BOB: no bobbing in the air under Levitate and Fly. The same
        /// two as the first game's (uw2 motion/PLAYMOVE.C move_player's bobEffect while walking, parse_effect's
        /// |16 - tsteps / 8| * 3 under motion_state 8). Added to the camera's height as a change from
        /// the last frame, so the eye the session set stays as it is.
        /// </summary>
        private void UpdateViewBobUw2()
        {
            if (_camera == null)
                return;

            float bob = GetHeadBob() + GetLevitationBob() + SwimViewUw2();

            // THE EYE AND THE VIEW'S OFFSET AS THE FIRST GAME'S: the second game's get_eye is the first's
            // (uw2 motion/PLAYMOVE.C: PN.z + 0xA4) and its camera the same head_view, so the eye is 0xA4 above the feet and
            // the view's record -8 across and 11 up, turned with the pitch (UpdateOriginalSwimView). It is set as there, the bob
            // on top.
            float pitch = _camera.localEulerAngles.x * Mathf.Deg2Rad;
            float baseY = _movement != null ? UWWorldScale.EyeHeight - _movement.FootOffset : _baseCameraLocalY;
            Vector3 local = _camera.localPosition;

            local.x = UWWorldScale.ViewOffsetAcross;
            local.y = baseY + bob + (UWWorldScale.ViewOffsetUp * Mathf.Cos(pitch));
            local.z = UWWorldScale.ViewOffsetUp * Mathf.Sin(pitch);
            _camera.localPosition = local;
            _appliedBobUw2 = bob;
        }

        /// <summary>
        /// The swimming view on the second game's camera, as a height on top of its eye (UpdateViewBobUw2 adds it as a
        /// change): the first game's dip to SwimViewHeight above the water and lower with the counter, Smooth's sway or
        /// Original's offsets (UpdateOriginalSwimView); the roll and jitter are LateUpdate's, as on the first game.
        /// </summary>
        private float SwimViewUw2()
        {
            UWSettings settings = Scene.Tuning;
            float wanted = 0f;

            if (IsSwimming && _movement != null && _camera != null)
            {
                float height = (settings != null ? settings.SwimViewHeight : 17f) - ((SwimCounter - SwimCounterOnEntering) * SwimCounterWorldUnit);
                float sway = 0f;

                if (Settings.SwimViewMode == UWHeadBobRules.ModeEnum.Smooth)
                    sway = Mathf.Sin(Time.time * (settings != null ? settings.SwimSwayFrequency : 1.1f) * Mathf.PI * 2f)
                        * Mathf.Lerp(settings != null ? settings.SwimSwayUnskilled : 4f, settings != null ? settings.SwimSwaySkilled : 1f,
                            GetSwimSkillFraction(settings)) * Settings.SwimViewStrength;

                // The eye without what this class put on it.
                float rigidOffset = _camera.position.y - transform.position.y - _appliedBobUw2;

                wanted = _movement.CoreFeetHeight + height + sway - (transform.position.y + rigidOffset);
            }

            float speed = settings != null ? settings.SwimViewFollowSpeed : 60f;

            _appliedCameraOffset = Mathf.MoveTowards(_appliedCameraOffset, wanted, speed * Time.deltaTime);
            UpdateOriginalSwimView();

            return _appliedCameraOffset + (_swimView.HeightEighths * SwimCounterWorldUnit);
        }

        /// <summary>
        /// THE HEAD BOB, in world units (UWHeadBobRules): the phase runs on real time like the
        /// original's PIT counter, the offset comes in eighths of a zpos step, the same unit as the
        /// swim counter. Not in water or in the air. The menu bar's three-way switch
        /// (UWUserSettings.HeadBobMode): Off, for those who cannot take it, Original with its steps, or Smooth, our curve
        /// through the same table.
        /// </summary>
        private float GetHeadBob()
        {
            _headBobPhase = UWHeadBobRules.AdvancePhase(_headBobPhase, Time.deltaTime);

            UWHeadBobRules.ModeEnum mode = Settings.HeadBobMode;

            if (mode == UWHeadBobRules.ModeEnum.Off || _movement == null || IsSwimming || !_movement.IsWalkingOnGround)
                return 0f;

            float eighths = mode == UWHeadBobRules.ModeEnum.Smooth
                ? UWHeadBobRules.GetSmoothOffset(_headBobPhase, _movement.SmoothedHorizontalSpeed, _movement.FullForwardSpeed)
                    * Settings.HeadBobStrength
                : UWHeadBobRules.GetOffset(_headBobPhase, _movement.SmoothedHorizontalSpeed, _movement.FullForwardSpeed);

            return eighths * SwimCounterWorldUnit;
        }

        /// <summary>
        /// The sideways tilt. It sits in LateUpdate because UWPlayerLook sets the camera rotation
        /// completely anew in Update - a roll angle set earlier would be gone again
        /// every frame. The angle is set absolutely, not added up, so that nothing
        /// builds up.
        /// </summary>
        private void LateUpdate()
        {
            Scene.Program.MarkStage("UWPlayerTerrain.LateUpdate");

            if (_camera == null)
                return;

            UWSettings settings = Scene.Tuning;

            float wanted = 0f;
            UWHeadBobRules.ModeEnum mode = Settings.SwimViewMode;

            if (IsSwimming && mode == UWHeadBobRules.ModeEnum.Smooth)
            {
                float rough = settings != null ? settings.SwimRollUnskilled : 1.5f;
                float steady = settings != null ? settings.SwimRollSkilled : 0.3f;
                float frequency = settings != null ? settings.SwimRollFrequency : 2.5f;

                wanted = Mathf.Sin(Time.time * frequency * Mathf.PI * 2f)
                    * Mathf.Lerp(rough, steady, GetSwimSkillFraction(settings))
                    * Settings.SwimViewStrength;
            }

            // Original's bank jumps to its value as the original's does; ours glides.
            bool original = IsSwimming && mode == UWHeadBobRules.ModeEnum.Original;

            _appliedCameraRoll = original
                ? UWSwimViewRules.AngleToDegrees(_swimView.Bank)
                : Mathf.MoveTowards(_appliedCameraRoll, wanted, 30f * Time.deltaTime);

            Vector3 angles = _camera.localEulerAngles;
            angles.z = _appliedCameraRoll;

            // ORIGINAL'S HEADING AND PITCH JITTER, set absolutely from the look's own pitch and the
            // camera's resting yaw of 0 (the body carries the yaw), so nothing builds up; once more
            // after it ends, to put both back.
            bool jitter = original && (_swimView.Heading != 0 || _swimView.Pitch != 0);

            if (jitter || _swimJitterApplied)
            {
                if (_look == null)
                    _look = GetComponentInChildren<UWPlayerLook>();

                if (_look != null)
                {
                    angles.x = _look.Pitch + (jitter ? UWSwimViewRules.AngleToDegrees(_swimView.Pitch) : 0f);
                    angles.y = jitter ? UWSwimViewRules.AngleToDegrees(_swimView.Heading) : 0f;
                }

                _swimJitterApplied = jitter;
            }

            _camera.localEulerAngles = angles;
        }

        private UWPlayerLook _look;

        private bool _swimJitterApplied;

        // NO WATER CURRENT. A record of what was found, for the case that real per-tile currents turn up.
        //
        // In the original the movement routine reads not the whole terrain value but its bits 3 to 5, and
        // turns them into one of four slide directions. The file TERRAIN.DAT does know current
        // directions (0x48, 0x50, 0x58, 0x60 - uw-formats.txt misreads these values as swamp and ice),
        // but none of them occurs in UW1. Ordinary water has the value 0x10, so (0x10 & 0x38) >> 3 = 2,
        // and the branch runs as soon as the swim bit is set. So EVERY water in UW1 flows, and
        // everywhere in the same direction.
        //
        // It acts as a FACTOR on one's own movement, not as a push: whoever stands still does
        // not drift. Which direction it is, the data do not say unambiguously; a swim noticeably faster
        // south-west was observed in the original (level 1, tile 13/26, and the middle part of level 1).
        //
        // That south-west drift occurs in the original while LEVITATING too and even when just walking on
        // dry ground. So it has nothing to do with water; it is a bug of the original, and we do NOT
        // replicate it.

        /// <summary>N plus N rolls from zero to the range minus one, as DiceRoll in UW.EXE.</summary>
        private int GetSwimSkill()
        {
            UWPlayerVitals vitals = Scene.Session.PlayerState.Vitals;

            return vitals != null ? vitals.Skills.GetSkill(UWSkill.Swimming) : 0;
        }

        private float GetSwimSkillFraction(UWSettings settings)
        {
            float full = settings != null ? settings.SwimSkillForFullEffect : 15f;

            return full <= 0f ? 1f : Mathf.Clamp01(GetSwimSkill() / full);
        }
    }
}
