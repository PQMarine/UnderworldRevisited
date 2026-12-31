#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// What the weapon hand reads from the player: the combat mode. The press, the release,
    /// the charge and the aim are the attack's (UWPlayerAttackController, over IUWSwingView).
    /// </summary>
    public interface IUWWeaponHand
    {
        bool IsCombatModeActive { get; }
    }

    /// <summary>
    /// The weapon hand in the view window: drawing and sheathing, the wind-up, the blow and the
    /// retraction, the weapon switch in two motions, and which frame of the weapon picture and of
    /// the power gem is shown.
    ///
    /// ENGINE-FREE: the host (UWWeaponView) hands in the elapsed frame time and the hand's input,
    /// turns Frame and GemPicture into textures and answers the events (music, noise, the hit
    /// check). The frame times (0.125 s per weapon frame, the draw in half a second) are
    /// presentation timing.
    /// </summary>
    public sealed class UWWeaponSwing : IUWSwingView
    {
        public enum AttackStatusEnum
        {
            Seathed = 0,
            Seathing = 1,
            Readying = 2,
            Ready = 3,
            PowerUp = 4,
            PoweUpComplete = 5,
            Release = 6,

            /// <summary>Released too early: the wind-up motion runs backwards again without a
            /// blow being struck.</summary>
            PowerDown = 7
        }

        /// <summary>
        /// THE SWING IN THE ORIGINAL'S STEPS (uw1 ui/PANELS.C adjust_weapon):
        /// weap_frame 0 to 2 the wind-up, 3 the hold, 4 to 8 the release, 9 ready again - the picture is the kind's
        /// row of nine plus the step (do_fbuf_bms: setting[8] * 9 + weap_frame), so our wind-up pictures 0 to 3 are its
        /// steps 0 to 3 and our release pictures 0 to 4 its steps 4 to 8.
        /// </summary>
        public const int HoldStep = 3;

        /// <summary>The step the blow lands: uw1 combat/COMBAT.C player_attack 'if (weap_frame != 6) return', then the
        /// blow - for every weapon and attack kind, as the original.</summary>
        public const int StrikeStep = 6;

        /// <summary>The step that ends the swing: adjust_weapon's 'case 9', ready again.</summary>
        public const int EndStep = 9;

        /// <summary>The first release picture's step.</summary>
        private const int FirstReleaseStep = HoldStep + 1;

        /// <summary>PIT ticks per step of the swing: the original's 32-tick grid (UWStepGrid).</summary>
        public const int FramePitTicks = UWStepGrid.StepPitTicks;

        /// <summary>
        /// THE SWING'S STEPS ON THE ORIGINAL'S GRID, whole steps, at most one a frame, none dropped (the second game's hand
        /// the same, UWWeaponStepsUw2): the swing goes by the game's ticks, not by the frame rate, and begins each part on its
        /// step.
        /// </summary>
        private readonly UWStepGrid _grid = new UWStepGrid();

        /// <summary>PIT ticks the draw and the sheathing take: half a second.</summary>
        public const int DrawPitTicks = 128;

        /// <summary>What a fine tick adds to CurrentReadyWeaponTime (2 to the -15, exact in a float).</summary>
        private const float ReadyPerFineTick = 1f / (DrawPitTicks * UWSessionClock.FineTicksPerTick);

        /// <summary>The full gem's pulse: five pictures a second.</summary>
        private const float PulsePerFineTick = 5f / UWSessionClock.FineTicksPerSecond;

        /// <summary>The weapon whose pictures are shown.</summary>
        public WeaponTypes WeaponType { get; private set; }

        /// <summary>The swing of the next blow - set by the attack every frame.</summary>
        public AttackTypes AttackType = AttackTypes.Slash;

        /// <summary>
        /// A ranged weapon is NOT held up into view.
        ///
        /// In the original, with a bow or sling in hand you see nothing at all in the
        /// view window - no image, no wind-up motion. A ranged weapon is missing from the melee
        /// table, so without this flag the display would keep the previous weapon.
        ///
        /// This is kept up to date continuously while combat mode is active, see
        /// UWGameTick.StepWeaponInHand.
        /// </summary>
        public bool HasRangedWeapon { get; set; }

        private bool _isCombatModeActive;

        private UWWeaponAnimations Weapons => _weapons ?? throw new InvalidOperationException("Init names the weapons.");

        private UWWeaponAnimation Animation => _currentWeaponAnimation ?? throw new InvalidOperationException("Init names the weapons.");

        private UWPowerGem Gem => _powerGem ?? throw new InvalidOperationException("Init names the gem.");

        public bool DrawWWeapon
        {
            get { return !HasRangedWeapon
                && (_isCombatModeActive || _attackStatus == AttackStatusEnum.Seathing); }
        }

        private UWWeaponAnimations? _weapons;

        /// <summary>Init gave the hand its pictures' steps; before, no step runs (UWSessionPlayer.HasSwing).</summary>
        public bool IsInitialised => _weapons != null && _powerGem != null;

        private AttackStatusEnum _attackStatus;

        public AttackStatusEnum State => _attackStatus;

        /// <summary>The swing began or goes on this frame (BeginSwing, ResumeSwing): its steps from the grid's next border,
        /// taken when the frame's ticks are added (Tick).</summary>
        private bool _restart;

        /// <summary>The gem's step the attack asked for (ShowPower): 0 none, 1 the press, 2 to 8 the charge, 9 full.</summary>
        private int _power;

        /// <summary>Weapon to switch to after sheathing.</summary>
        private WeaponTypes _pendingWeapon;

        private bool _hasPendingWeapon;

        /// <summary>How far the weapon is drawn, 0 to 1 - the picture slides up by it.</summary>
        public float CurrentReadyWeaponTime = 0f;

        /// <summary>weap_frame: the swing's step, -1 before the first (the ready picture).</summary>
        public int Step { get; private set; } = -1;

        private UWTexture? _currentWeaponFrame;
        private UWWeaponAnimation? _currentWeaponAnimation;
        private WeaponCoordinate _currentWeaponCoodinate;
        private UWPowerGem? _powerGem;
        private float _maxAttackPowerAnimationTime;

        /// <summary>The weapon picture to show - see FrameVersion.</summary>
        public UWTexture? Frame => _currentWeaponFrame;

        /// <summary>Counts every time the weapon picture was chosen anew, even the same one: the
        /// host converts it then (and only then, as UWCharacter.UpdateWeapon did).</summary>
        public int FrameVersion { get; private set; }

        /// <summary>The power gem's picture; null until one was chosen.</summary>
        public UWTexture? GemPicture { get; private set; }

        public WeaponCoordinate GetWeaponOffset()
        {
            return _currentWeaponCoodinate;
        }

        /// <summary>The weapon pictures and the gem from the data: the start weapon (the
        /// Inspector's on UWCharacter) sheathed, the gem inactive.</summary>
        public void Init(UWWeaponAnimations weapons, UWPowerGem gem, WeaponTypes startWeapon)
        {
            WeaponType = startWeapon;
            _weapons = weapons;
            _currentWeaponAnimation = _weapons.GetWeaponAnimation(WeaponType);
            _attackStatus = AttackStatusEnum.Seathed;
            UpdateWeapon();

            _isCombatModeActive = false;

            _powerGem = gem;
            UpdatePowerGemTeture(_powerGem.Inactive);
        }

        /// <summary>
        /// Changes the weapon visible in the hand. The field alone is not enough - the frame
        /// sequence must be fetched again, otherwise the player keeps striking with the old one.
        /// </summary>
        public void SetWeaponType(WeaponTypes weapon, bool nothingVisible = false)
        {
            if (_weapons == null || weapon == (_hasPendingWeapon ? _pendingWeapon : WeaponType))
                return;

            // Outside combat mode the weapon can be swapped silently - none is visible
            // anyway. THE SAME HOLDS WITH A RANGED WEAPON IN HAND: nothing is held up into view
            // then (HasRangedWeapon), so there is nothing to sheathe. Otherwise laying the bow down in
            // combat mode would play the AXE'S sheathing motion, because the weapon type would keep
            // whatever was last in hand while the bow hid it.
            if (!_isCombatModeActive || nothingVisible)
            {
                WeaponType = weapon;
                _currentWeaponAnimation = _weapons.GetWeaponAnimation(weapon);

                // NOTHING TO SHEATHE, BUT THE NEW WEAPON IS STILL DRAWN. The original plays the readying motion
                // for the new weapon when the bow is laid down in combat mode. Outside combat mode nothing is visible either
                // way, so the motion only starts while it is on.
                if (nothingVisible && _isCombatModeActive)
                {
                    _attackStatus = AttackStatusEnum.Readying;
                    CurrentReadyWeaponTime = 0f;
                    Step = -1;
                }

                UpdateWeapon();

                return;
            }

            // As long as the weapon has not been drawn at all, it is swapped silently. Otherwise
            // on the FIRST entry into combat mode the player would first sheathe the weapon he
            // did not even have in hand yet.
            if (_attackStatus != AttackStatusEnum.Ready && _attackStatus != AttackStatusEnum.PowerUp
                && _attackStatus != AttackStatusEnum.PoweUpComplete && _attackStatus != AttackStatusEnum.Release)
            {
                WeaponType = weapon;
                _currentWeaponAnimation = _weapons.GetWeaponAnimation(weapon);

                UpdateWeapon();

                return;
            }

            // In combat the switch takes two motions, as in the original: first sheathe the old weapon, then draw the new one.
            // No attack is possible before the draw motion ends.
            _pendingWeapon = weapon;
            _hasPendingWeapon = true;

            _attackStatus = AttackStatusEnum.Seathing;
            CurrentReadyWeaponTime = 1f;
        }

        /// <summary>Whether a blow can be struck now. Not while sheathing or drawing.</summary>
        public bool CanAttack
        {
            get { return _attackStatus == AttackStatusEnum.Ready; }
        }

        /// <summary>
        /// Whether the wind-up motion has run through. In the original, exactly this decides
        /// whether releasing becomes a blow: once the animation is through, the blow is struck -
        /// regardless of how far the charge counter got. The
        /// minimum charge does not decide WHETHER a blow is struck, only how much
        /// damage comes out of it.
        /// </summary>
        public bool IsWindupComplete
        {
            get { return _attackStatus == AttackStatusEnum.PoweUpComplete; }
        }

        /// <summary>
        /// One frame of the weapon hand: entering and leaving combat mode, drawing, sheathing and
        /// the weapon switch, the wind-up, the gem while charging, the blow and the retraction.
        ///
        /// THE TIME COMES IN FINE TICKS of the session clock (UWSessionClock.FrameFineTicks). The swing steps in whole
        /// 32-tick steps, at most one a frame, the rest kept (see StepFineTicks).
        /// </summary>
        public void Tick(int fineTicks, IUWWeaponHand hand)
        {
            if (fineTicks < 0)
                fineTicks = 0;

            _grid.Add(fineTicks);

            if (_restart)
            {
                _grid.Restart();
                _restart = false;
            }

            if (!_isCombatModeActive && hand.IsCombatModeActive) //Enter combat mode
            {
                _isCombatModeActive = true;
                _attackStatus = AttackStatusEnum.Readying;
                CurrentReadyWeaponTime = 0f;
                Step = -1;
                UpdateWeapon();
                _power = 0;
                UpdatePowerGemTeture(Gem.Unpowered);
            }
            else if (_isCombatModeActive && !hand.IsCombatModeActive) //Exit combat mode
            {
                _isCombatModeActive = false;
                _attackStatus = AttackStatusEnum.Seathing;
                CurrentReadyWeaponTime = 1f;
                _power = 0;
                UpdatePowerGemTeture(Gem.Inactive);

                // THE SHEATHING STARTS FROM ITS OWN PICTURE, wherever a blow stood (adjust_weapon,
                // UnderworldExhumed PANELS.C: the goal "sheathed" sets the state to
                // sheathing from its first frame). Otherwise walking into
                // water mid-charge would drop the raised weapon out instead of showing the sheathing.
                Step = -1;
                UpdateWeapon();
            }
            else if (_isCombatModeActive && _attackStatus == AttackStatusEnum.Readying) //Readying weapon
            {
                CurrentReadyWeaponTime += fineTicks * ReadyPerFineTick;
                if (CurrentReadyWeaponTime >= 1f)
                {
                    CurrentReadyWeaponTime = 1f;
                    _attackStatus = AttackStatusEnum.Ready;
                }
            }
            else if (_attackStatus == AttackStatusEnum.Seathing) //Seathing weapon
            {
                CurrentReadyWeaponTime -= fineTicks * ReadyPerFineTick;
                if (CurrentReadyWeaponTime <= 0f)
                {
                    CurrentReadyWeaponTime = 0f;

                    // Weapon switch in combat: the old weapon is sheathed, now the new one
                    // is drawn. Without a pending switch it stays sheathed.
                    if (_hasPendingWeapon)
                    {
                        _hasPendingWeapon = false;

                        WeaponType = _pendingWeapon;
                        _currentWeaponAnimation = Weapons.GetWeaponAnimation(_pendingWeapon);

                        _attackStatus = AttackStatusEnum.Readying;
                        Step = -1;
                        UpdateWeapon();
                    }
                    else
                    {
                        _attackStatus = AttackStatusEnum.Seathed;
                    }
                }
            }

            if (!_isCombatModeActive) return;

            // The wind-up up to the hold, where the steps stand until the release (adjust_weapon's 'case 3' clears
            // fast_adjust; ResumeSwing sets it again). A let-go before is CancelSwing's.
            if (_attackStatus == AttackStatusEnum.PowerUp && TakeGridStep())
            {
                if (++Step >= HoldStep)
                    _attackStatus = AttackStatusEnum.PoweUpComplete;

                UpdateWeapon();
            }

            if (_attackStatus == AttackStatusEnum.PowerDown)
            {
                // Backwards through the wind-up frames, then ready again. No blow, no
                // hit: an attack released too early is not carried out.
                //
                // ONE FRAME A STEP, as the original (uw1 ui/PANELS.C adjust_weapon: a goal of 'ready' before the hold
                // runs 'if ((weap_frame -= 2) < -1) ready', and the swing's own step after it '++weap_frame' - one back
                // a step, ready from frame 0).
                if (TakeGridStep())
                {
                    if (Step - 2 >= -1)
                    {
                        Step--;
                        UpdateWeapon();
                    }
                    else
                    {
                        _attackStatus = AttackStatusEnum.Ready;
                        Step = -1;
                        UpdateWeapon();
                    }
                }
            }

            // The release's steps to the end; the blow's step (StrikeStep) is the attack's to read (UWPlayerAttackController,
            // at its stage before this one).
            if (_attackStatus == AttackStatusEnum.Release && TakeGridStep())
            {
                if (++Step >= EndStep)
                {
                    _attackStatus = AttackStatusEnum.Ready;
                    Step = -1;
                }

                UpdateWeapon();
            }

            // THE FULL GEM PULSES (adjust_power, UnderworldExhumed PANELS.C): the gem set to 9 runs
            // through frames 9 to 13 for as long as it stays there - a full charge, and a launcher's aim.
            if (_power >= UWPowerGem.RangedFrame)
            {
                _maxAttackPowerAnimationTime += fineTicks * PulsePerFineTick;

                if (_maxAttackPowerAnimationTime >= 5f)
                    _maxAttackPowerAnimationTime = 0f;

                ShowGem();
            }
        }

        // ------------------------------------------------- IUWSwingView (the attack's)

        public bool IsReady => _attackStatus == AttackStatusEnum.Ready && _isCombatModeActive;

        public bool IsSwinging => _attackStatus == AttackStatusEnum.PowerUp || _attackStatus == AttackStatusEnum.PoweUpComplete
            || _attackStatus == AttackStatusEnum.Release;

        /// <summary>Where the swing stands by weap_frame: 0 to 2 (and before the first step) the lead-in, 3 the hold, 6 the
        /// blow, the rest on the way.</summary>
        public UWSwingPoint Point => !IsSwinging ? UWSwingPoint.None
            : Step < HoldStep ? UWSwingPoint.LeadIn
            : Step == HoldStep ? UWSwingPoint.Hold
            : Step == StrikeStep ? UWSwingPoint.Strike
            : UWSwingPoint.Release;

        /// <summary>The press began a swing of this kind: the ready picture until the grid's next border, then the
        /// wind-up's steps (player_attack's set_screen_frame(8, kind)).</summary>
        public void BeginSwing(AttackTypes kind)
        {
            if (!IsReady)
                return;

            AttackType = kind;
            _attackStatus = AttackStatusEnum.PowerUp;
            Step = -1;
            _restart = true;
            UpdateWeapon();
        }

        /// <summary>The button came up on the hold: the blow goes on at the grid's next border. A launcher's hold ends with
        /// StopSwing (the shot); which of the two is the attack's, fixed at the press.</summary>
        public void ResumeSwing()
        {
            if (_attackStatus != AttackStatusEnum.PoweUpComplete)
                return;

            _attackStatus = AttackStatusEnum.Release;
            _restart = true;
            UpdateWeapon();
        }

        /// <summary>Let go during the wind-up: the motion runs back from EXACTLY THIS frame, not from the last one,
        /// one frame a step (PowerDown).</summary>
        public void CancelSwing()
        {
            if (_attackStatus == AttackStatusEnum.PowerUp)
                _attackStatus = AttackStatusEnum.PowerDown;
        }

        /// <summary>
        /// The swing ends at once, the weapon ready. A SHOT ENDS SO (GitHub issue 24): the original's
        /// player_attack fires on the release at weap_frame 3 and calls missile_finish, whose goal "ready" makes
        /// adjust_weapon jump straight to ready (the swing had reached frame 3, "swung") - the frames 4 to 8 of a blow never
        /// run for a launcher, and the next press starts the next draw.
        /// </summary>
        public void StopSwing()
        {
            if (!IsSwinging)
                return;

            _attackStatus = AttackStatusEnum.Ready;
            Step = -1;
            UpdateWeapon();
        }

        /// <summary>The gem's step (player_attack's set_screen_frame(3, n)): 0 and 1 the unpowered gem, 2 to 8 the yellow
        /// ones by the charge, 9 the green ones pulsing. Only while the weapon is out; the sheathed gem is inactive.</summary>
        public void ShowPower(int step)
        {
            if (!_isCombatModeActive)
                return;

            if (step >= UWPowerGem.RangedFrame && _power < UWPowerGem.RangedFrame)
                _maxAttackPowerAnimationTime = 0f;

            _power = step;
            ShowGem();
        }

        /// <summary>
        /// The gem's picture for its step. THE CHARGE IS THE ORIGINAL'S frame = 1 + charge / 12 over 0 to 100: with
        /// the yellow frames squeezed between the minimum charge and full, the fist's gem would jump from red
        /// to green. Frames 2 to 8 hold no green pixel; green begins with 9. A launcher knows no yellow: the attack sets 9 at
        /// the hold.
        /// </summary>
        private void ShowGem()
        {
            if (_powerGem == null)
                return;

            if (_power >= UWPowerGem.RangedFrame)
                UpdatePowerGemTeture(_powerGem.FullyPowered[(int)_maxAttackPowerAnimationTime]);
            else if (_power <= 1)
                UpdatePowerGemTeture(_powerGem.Unpowered);
            else if (_power - 2 < _powerGem.Powering.Count)
                UpdatePowerGemTeture(_powerGem.Powering[_power - 2]);
            else
                UpdatePowerGemTeture(_powerGem.FullyPowered[0]);
        }

        /// <summary>One step of the swing at a border of the grid.</summary>
        private bool TakeGridStep()
        {
            return _grid.Take();
        }

        /// <summary>The charge as the gem counts it, 0 to UWCombat.FullCharge: the fraction
        /// clamped and rounded to the nearest whole (to even on a half, as Mathf.RoundToInt did).
        /// </summary>
        public static int GetChargeForGem(float charge)
        {
            float clamped = charge < 0f ? 0f : (charge > 1f ? 1f : charge);

            return UWRounding.HalfToEven(clamped * UWCombat.FullCharge);
        }

        private void UpdateWeapon()
        {
            switch (_attackStatus)
            {
                // PowerDown runs through the same frames as PowerUp, only backwards - without
                // this case it would end up in default and show the ready frame, so the
                // retraction would not be visible. Before the first step the ready picture.
                case AttackStatusEnum.PowerUp when Step < 0:
                case AttackStatusEnum.PowerDown when Step < 0:
                    _currentWeaponFrame = Animation.GetReadyFrame();
                    _currentWeaponCoodinate = Animation.GetReadyCoord();
                    break;
                case AttackStatusEnum.PowerUp:
                case AttackStatusEnum.PowerDown:
                case AttackStatusEnum.PoweUpComplete:
                case AttackStatusEnum.Release when Step < FirstReleaseStep:
                    _currentWeaponFrame = Animation.GetPowerupFrame(AttackType, Step < HoldStep ? Step : HoldStep);
                    _currentWeaponCoodinate = Animation.GetPowerupCoord(AttackType, Step < HoldStep ? Step : HoldStep);
                    break;
                case AttackStatusEnum.Release:
                    _currentWeaponFrame = Animation.GetReleaseFrame(AttackType, Step - FirstReleaseStep);
                    _currentWeaponCoodinate = Animation.GetReleaseCoord(AttackType, Step - FirstReleaseStep);
                    break;
                default:
                    _currentWeaponFrame = Animation.GetReadyFrame();
                    _currentWeaponCoodinate = Animation.GetReadyCoord();
                    break;
            }

            FrameVersion++;
        }

        /// <summary>Chooses the gem's picture; null keeps the one shown (the host converts each
        /// picture once, see UWWeaponView).</summary>
        private void UpdatePowerGemTeture(UWTexture texture)
        {
            if (texture == null)
                return;

            GemPicture = texture;
        }
    }
}
