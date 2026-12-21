using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// What the weapon hand reads from the player (cleanup step 4.6, 2026-10-18): the combat mode. The press, the release,
	/// the charge and the aim are the attack's since cleanup plan 2 E5c (UWPlayerAttackController, over IUWSwingView).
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
	/// ENGINE-FREE SINCE CLEANUP STEP 4.6 (2026-10-18): the state machine lived in UWCharacter.Update
	/// until then. The host (UWWeaponView) hands in the elapsed frame time and the hand's input,
	/// turns Frame and GemPicture into textures and answers the events (music, noise, the hit
	/// check). The frame times (0.125 s per weapon frame, the draw in half a second) are
	/// presentation timing, as they were.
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
		/// THE SWING IN THE ORIGINAL'S STEPS (uw1 ui/PANELS.C adjust_weapon; cleanup plan 2 phase E2 step E5b, 2026-12-09):
		/// weap_frame 0 to 2 the wind-up, 3 the hold, 4 to 8 the release, 9 ready again - the picture is the kind's
		/// row of nine plus the step (do_fbuf_bms: setting[8] * 9 + weap_frame), so our wind-up pictures 0 to 3 are its
		/// steps 0 to 3 and our release pictures 0 to 4 its steps 4 to 8. Until E5b the swing counted frames of its own
		/// (the wind-up went one step past the hold, the release two past its last picture) and showed each next picture
		/// at once on the press and the release.
		/// </summary>
		public const int HoldStep = 3;

		/// <summary>The step the blow lands: uw1 combat/COMBAT.C player_attack 'if (weap_frame != 6) return', then the
		/// blow - for every weapon and attack kind (D30, per user 2026-12-09, 'wie das Original').</summary>
		public const int StrikeStep = 6;

		/// <summary>The step that ends the swing: adjust_weapon's 'case 9', ready again.</summary>
		public const int EndStep = 9;

		/// <summary>The first release picture's step.</summary>
		private const int FirstReleaseStep = HoldStep + 1;

		/// <summary>PIT ticks per step of the swing: the original's 32-tick grid (UWStepGrid).</summary>
		public const int FramePitTicks = UWStepGrid.StepPitTicks;

		/// <summary>
		/// THE SWING'S STEPS ON THE ORIGINAL'S GRID, whole steps, at most one a frame, none dropped (D32, per user
		/// 2026-12-09, 'wie das Original'; the second game's hand the same, UWWeaponStepsUw2): until E5b a step ended with
		/// the first rendered frame past 32 ticks counted from the last and dropped the rest, so the swing went by the
		/// frame rate and began each part a step late.
		/// </summary>
		private readonly UWStepGrid mOGrid = new UWStepGrid();

		/// <summary>PIT ticks the draw and the sheathing take: half a second.</summary>
		public const int DrawPitTicks = 128;

		/// <summary>What a fine tick adds to CurrentReadyWeaponTime (2 to the -15, exact in a float).</summary>
		private const float ReadyPerFineTick = 1f / (DrawPitTicks * UWSessionClock.FineTicksPerTick);

		/// <summary>The full gem's pulse: five pictures a second.</summary>
		private const float PulsePerFineTick = 5f / UWSessionClock.FineTicksPerSecond;

		/// <summary>The weapon whose pictures are shown (UWCharacter.CurrentWeaponType until 4.6).</summary>
		public WeaponTypes WeaponType { get; private set; }

		/// <summary>The swing of the next blow - set by Interaction every frame.</summary>
		public AttackTypes AttackType = AttackTypes.Slash;

		/// <summary>
		/// A ranged weapon is NOT held up into view.
		///
		/// In the original, with a bow or sling in hand you see nothing at all in the
		/// view window - no image, no wind-up motion (per user, 2026-09-10). Ours raised the
		/// axe instead, because a ranged weapon is missing from the melee table and the
		/// display therefore simply kept the previous weapon.
		///
		/// This is kept up to date continuously while combat mode is active, see
		/// UWAttackSeatUw1.fUpdateWeaponType.
		/// </summary>
		public bool HasRangedWeapon { get; set; }

		private bool mIsCombatModeActive;

		public bool DrawWWeapon
		{
			get { return !HasRangedWeapon
				&& (mIsCombatModeActive || meAttackStatus == AttackStatusEnum.Seathing); }
		}

		private UWWeaponAnimations mOWeapons;

		/// <summary>Init gave the hand its pictures' steps; before, no step runs (UWSessionPlayer.HasSwing).</summary>
		public bool IsInitialised => mOWeapons != null && mPowerGem != null;

		private AttackStatusEnum meAttackStatus;

		public AttackStatusEnum State => meAttackStatus;

		/// <summary>The swing began or goes on this frame (BeginSwing, ResumeSwing): its steps from the grid's next border,
		/// taken when the frame's ticks are added (Tick).</summary>
		private bool mbRestart;

		/// <summary>The gem's step the attack asked for (ShowPower): 0 none, 1 the press, 2 to 8 the charge, 9 full.</summary>
		private int miPower;

		/// <summary>Weapon to switch to after sheathing.</summary>
		private WeaponTypes mePendingWeapon;

		private bool mbHasPendingWeapon;

		/// <summary>The weapon is drawn on entering combat mode (the music hears of it).</summary>
		public event Action CombatModeEntered;

		/// <summary>Combat mode was left, the weapon is being sheathed.</summary>
		public event Action CombatModeLeft;

		/// <summary>How far the weapon is drawn, 0 to 1 - the picture slides up by it.</summary>
		public float CurrentReadyWeaponTime = 0f;

		/// <summary>weap_frame: the swing's step, -1 before the first (the ready picture).</summary>
		public int Step { get; private set; } = -1;

		private UWTexture mCurrentWeaponFrame;
		private UWWeaponAnimation mCurrentWeaponAnimation;
		private WeaponCoordinate mCurrentWeaponCoodinate;
		private UWPowerGem mPowerGem;
		private float mMaxAttackPowerAnimationTime;

		/// <summary>The weapon picture to show - see FrameVersion.</summary>
		public UWTexture Frame => mCurrentWeaponFrame;

		/// <summary>Counts every time the weapon picture was chosen anew, even the same one: the
		/// host converts it then (and only then, as UWCharacter.fUpdateWeapon did).</summary>
		public int FrameVersion { get; private set; }

		/// <summary>The power gem's picture; null until one was chosen.</summary>
		public UWTexture GemPicture { get; private set; }

		public WeaponCoordinate GetWeaponOffset()
		{
			return mCurrentWeaponCoodinate;
		}

		/// <summary>The weapon pictures and the gem from the data: the start weapon (the
		/// Inspector's on UWCharacter) sheathed, the gem inactive.</summary>
		public void Init(UWWeaponAnimations pOWeapons, UWPowerGem pOGem, WeaponTypes peStartWeapon)
		{
			WeaponType = peStartWeapon;
			mOWeapons = pOWeapons;
			mCurrentWeaponAnimation = mOWeapons.GetWeaponAnimation(WeaponType);
			meAttackStatus = AttackStatusEnum.Seathed;
			fUpdateWeapon();

			mIsCombatModeActive = false;

			mPowerGem = pOGem;
			fUpdatePowerGemTeture(mPowerGem.Inactive);
		}

		/// <summary>
		/// Changes the weapon visible in the hand. The field alone is not enough - the frame
		/// sequence must be fetched again, otherwise the player keeps striking with the old one.
		/// </summary>
		public void SetWeaponType(WeaponTypes peWeapon, bool pbNothingVisible = false)
		{
			if (mOWeapons == null || peWeapon == (mbHasPendingWeapon ? mePendingWeapon : WeaponType))
				return;

			// Outside combat mode the weapon can be swapped silently - none is visible
			// anyway. THE SAME HOLDS WITH A RANGED WEAPON IN HAND: nothing is held up into view
			// then (HasRangedWeapon), so there is nothing to sheathe. Laying the bow down in
			// combat mode played the AXE'S sheathing motion, because the weapon type had kept
			// whatever was last in hand while the bow hid it (per user, 2026-09-20).
			if (!mIsCombatModeActive || pbNothingVisible)
			{
				WeaponType = peWeapon;
				mCurrentWeaponAnimation = mOWeapons.GetWeaponAnimation(peWeapon);

				// NOTHING TO SHEATHE, BUT THE NEW WEAPON IS STILL DRAWN. Laying the bow down in
				// combat mode had the fist there at once; the original plays the readying motion
				// for it (per user, 2026-09-20). Outside combat mode nothing is visible either
				// way, so the motion only starts while it is on.
				if (pbNothingVisible && mIsCombatModeActive)
				{
					meAttackStatus = AttackStatusEnum.Readying;
					CurrentReadyWeaponTime = 0f;
					Step = -1;
				}

				fUpdateWeapon();

				return;
			}

			// As long as the weapon has not been drawn at all, it is swapped silently. Otherwise
			// on the FIRST entry into combat mode the player would first sheathe the weapon he
			// did not even have in hand yet (per user, 2026-08-30).
			if (meAttackStatus != AttackStatusEnum.Ready && meAttackStatus != AttackStatusEnum.PowerUp
				&& meAttackStatus != AttackStatusEnum.PoweUpComplete && meAttackStatus != AttackStatusEnum.Release)
			{
				WeaponType = peWeapon;
				mCurrentWeaponAnimation = mOWeapons.GetWeaponAnimation(peWeapon);

				fUpdateWeapon();

				return;
			}

			// In combat the switch takes two motions, as observed in the original
			// (user, 2026-08-30): first sheathe the old weapon, then draw the new one. No attack
			// is possible before the draw motion ends.
			mePendingWeapon = peWeapon;
			mbHasPendingWeapon = true;

			meAttackStatus = AttackStatusEnum.Seathing;
			CurrentReadyWeaponTime = 1f;
		}

		/// <summary>Whether a blow can be struck now. Not while sheathing or drawing.</summary>
		public bool CanAttack
		{
			get { return meAttackStatus == AttackStatusEnum.Ready; }
		}

		/// <summary>
		/// Whether the wind-up motion has run through. In the original, exactly this decides
		/// whether releasing becomes a blow: once the animation is through, the blow is struck -
		/// regardless of how far the charge counter got (per user, 2026-09-01). The
		/// minimum charge does not decide WHETHER a blow is struck, only how much
		/// damage comes out of it.
		/// </summary>
		public bool IsWindupComplete
		{
			get { return meAttackStatus == AttackStatusEnum.PoweUpComplete; }
		}

		/// <summary>
		/// One frame of the weapon hand: entering and leaving combat mode, drawing, sheathing and
		/// the weapon switch, the wind-up, the gem while charging, the blow and the retraction.
		/// Moved from UWCharacter.Update in cleanup step 4.6 (2026-10-18), in the same order.
		///
		/// THE TIME COMES IN FINE TICKS of the session clock (UWSessionClock.FrameFineTicks; cleanup plan 2 phase E step
		/// E1e, 2026-12-04 - the engine's scaled seconds until then). The swing steps in whole 32-tick steps, at most one
		/// a frame, the rest kept (E5b, see StepFineTicks).
		/// </summary>
		public void Tick(int piFineTicks, IUWWeaponHand pOHand)
		{
			if (piFineTicks < 0)
				piFineTicks = 0;

			mOGrid.Add(piFineTicks);

			if (mbRestart)
			{
				mOGrid.Restart();
				mbRestart = false;
			}

			if (!mIsCombatModeActive && pOHand.IsCombatModeActive) //Enter combat mode
			{
				mIsCombatModeActive = true;
				meAttackStatus = AttackStatusEnum.Readying;
				CurrentReadyWeaponTime = 0f;
				Step = -1;
				fUpdateWeapon();
				miPower = 0;
				fUpdatePowerGemTeture(mPowerGem.Unpowered);

				// Weapon drawn: the "Armed" theme, unless combat music plays (UWMusicSelector.OnWeaponDrawn).
				CombatModeEntered?.Invoke();
			}
			else if (mIsCombatModeActive && !pOHand.IsCombatModeActive) //Exit combat mode
			{
				mIsCombatModeActive = false;
				meAttackStatus = AttackStatusEnum.Seathing;
				CurrentReadyWeaponTime = 1f;
				miPower = 0;
				fUpdatePowerGemTeture(mPowerGem.Inactive);

				// THE SHEATHING STARTS FROM ITS OWN PICTURE, wherever a blow stood (adjust_weapon,
				// UnderworldExhumed PANELS.C, read 2026-10-22: the goal "sheathed" sets the state to
				// sheathing from its first frame). Ours kept the picture of the charge - walking into
				// water mid-charge, the raised weapon dropped out instead of the sheathing (per user,
				// the same day, the original shows it).
				Step = -1;
				fUpdateWeapon();

				CombatModeLeft?.Invoke();
			}
			else if (mIsCombatModeActive && meAttackStatus == AttackStatusEnum.Readying) //Readying weapon
			{
				CurrentReadyWeaponTime += piFineTicks * ReadyPerFineTick;
				if (CurrentReadyWeaponTime >= 1f)
				{
					CurrentReadyWeaponTime = 1f;
					meAttackStatus = AttackStatusEnum.Ready;
				}
			}
			else if (meAttackStatus == AttackStatusEnum.Seathing) //Seathing weapon
			{
				CurrentReadyWeaponTime -= piFineTicks * ReadyPerFineTick;
				if (CurrentReadyWeaponTime <= 0f)
				{
					CurrentReadyWeaponTime = 0f;

					// Weapon switch in combat: the old weapon is sheathed, now the new one
					// is drawn. Without a pending switch it stays sheathed.
					if (mbHasPendingWeapon)
					{
						mbHasPendingWeapon = false;

						WeaponType = mePendingWeapon;
						mCurrentWeaponAnimation = mOWeapons.GetWeaponAnimation(mePendingWeapon);

						meAttackStatus = AttackStatusEnum.Readying;
						Step = -1;
						fUpdateWeapon();
					}
					else
					{
						meAttackStatus = AttackStatusEnum.Seathed;
					}
				}
			}

			if (!mIsCombatModeActive) return;

			// The wind-up up to the hold, where the steps stand until the release (adjust_weapon's 'case 3' clears
			// fast_adjust; ResumeSwing sets it again). A let-go before is CancelSwing's.
			if (meAttackStatus == AttackStatusEnum.PowerUp && fStep())
			{
				if (++Step >= HoldStep)
					meAttackStatus = AttackStatusEnum.PoweUpComplete;

				fUpdateWeapon();
			}

			if (meAttackStatus == AttackStatusEnum.PowerDown)
			{
				// Backwards through the wind-up frames, then ready again. No blow, no
				// hit (per user, 2026-08-30: an attack released too early is not
				// carried out).
				//
				// ONE FRAME A STEP, as the original (uw1 ui/PANELS.C adjust_weapon: a goal of 'ready' before the hold
				// runs 'if ((weap_frame -= 2) < -1) ready', and the swing's own step after it '++weap_frame' - one back
				// a step, ready from frame 0). E5 candidate 2 (2026-12-09) read only the first half and ran two frames a
				// step; taken back the same day, before any release.
				if (fStep())
				{
					if (Step - 2 >= -1)
					{
						Step--;
						fUpdateWeapon();
					}
					else
					{
						meAttackStatus = AttackStatusEnum.Ready;
						Step = -1;
						fUpdateWeapon();
					}
				}
			}

			// The release's steps to the end; the blow's step (StrikeStep) is the attack's to read (UWPlayerAttackController,
			// at its stage before this one - D31).
			if (meAttackStatus == AttackStatusEnum.Release && fStep())
			{
				if (++Step >= EndStep)
				{
					meAttackStatus = AttackStatusEnum.Ready;
					Step = -1;
				}

				fUpdateWeapon();
			}

			// THE FULL GEM PULSES (adjust_power, UnderworldExhumed PANELS.C, read 2026-10-22): the gem set to 9 runs
			// through frames 9 to 13 for as long as it stays there - a full charge, and a launcher's aim.
			if (miPower >= UWPowerGem.RangedFrame)
			{
				mMaxAttackPowerAnimationTime += piFineTicks * PulsePerFineTick;

				if (mMaxAttackPowerAnimationTime >= 5f)
					mMaxAttackPowerAnimationTime = 0f;

				fShowGem();
			}
		}

		// ------------------------------------------------- IUWSwingView (the attack's, E5c)

		public bool IsReady => meAttackStatus == AttackStatusEnum.Ready && mIsCombatModeActive;

		public bool IsSwinging => meAttackStatus == AttackStatusEnum.PowerUp || meAttackStatus == AttackStatusEnum.PoweUpComplete
			|| meAttackStatus == AttackStatusEnum.Release;

		/// <summary>Where the swing stands by weap_frame: 0 to 2 (and before the first step) the lead-in, 3 the hold, 6 the
		/// blow, the rest on the way.</summary>
		public UWSwingPoint Point => !IsSwinging ? UWSwingPoint.None
			: Step < HoldStep ? UWSwingPoint.LeadIn
			: Step == HoldStep ? UWSwingPoint.Hold
			: Step == StrikeStep ? UWSwingPoint.Strike
			: UWSwingPoint.Release;

		/// <summary>The press began a swing of this kind: the ready picture until the grid's next border, then the
		/// wind-up's steps (player_attack's set_screen_frame(8, kind)).</summary>
		public void BeginSwing(AttackTypes peKind)
		{
			if (!IsReady)
				return;

			AttackType = peKind;
			meAttackStatus = AttackStatusEnum.PowerUp;
			Step = -1;
			mbRestart = true;
			fUpdateWeapon();
		}

		/// <summary>The button came up on the hold: the blow goes on at the grid's next border. A launcher's hold ends with
		/// StopSwing (the shot); which of the two is the attack's, fixed at the press.</summary>
		public void ResumeSwing()
		{
			if (meAttackStatus != AttackStatusEnum.PoweUpComplete)
				return;

			meAttackStatus = AttackStatusEnum.Release;
			mbRestart = true;
			fUpdateWeapon();
		}

		/// <summary>Let go during the wind-up: the motion runs back from EXACTLY THIS frame, not from the last one (per
		/// user, 2026-08-30), one frame a step (PowerDown).</summary>
		public void CancelSwing()
		{
			if (meAttackStatus == AttackStatusEnum.PowerUp)
				meAttackStatus = AttackStatusEnum.PowerDown;
		}

		/// <summary>
		/// The swing ends at once, the weapon ready. A SHOT ENDS SO (GitHub issue 24, 2026-11-10, per user): the original's
		/// player_attack fires on the release at weap_frame 3 and calls missile_finish, whose goal "ready" makes
		/// adjust_weapon jump straight to ready (the swing had reached frame 3, "swung") - the frames 4 to 8 of a blow never
		/// run for a launcher, and the next press starts the next draw.
		/// </summary>
		public void StopSwing()
		{
			if (!IsSwinging)
				return;

			meAttackStatus = AttackStatusEnum.Ready;
			Step = -1;
			fUpdateWeapon();
		}

		/// <summary>The gem's step (player_attack's set_screen_frame(3, n)): 0 and 1 the unpowered gem, 2 to 8 the yellow
		/// ones by the charge, 9 the green ones pulsing. Only while the weapon is out; the sheathed gem is inactive.</summary>
		public void ShowPower(int piStep)
		{
			if (!mIsCombatModeActive)
				return;

			if (piStep >= UWPowerGem.RangedFrame && miPower < UWPowerGem.RangedFrame)
				mMaxAttackPowerAnimationTime = 0f;

			miPower = piStep;
			fShowGem();
		}

		/// <summary>
		/// The gem's picture for its step. THE CHARGE IS THE ORIGINAL'S frame = 1 + charge / 12 over 0 to 100 (per user,
		/// 2026-09-01: the yellow frames squeezed between the minimum charge and full made the fist's gem jump from red to
		/// green). Frames 2 to 8 hold no green pixel; green begins with 9. A launcher knows no yellow: the attack sets 9 at
		/// the hold (2026-09-10, 2026-10-12 C2).
		/// </summary>
		private void fShowGem()
		{
			if (mPowerGem == null)
				return;

			if (miPower >= UWPowerGem.RangedFrame)
				fUpdatePowerGemTeture(mPowerGem.FullyPowered[(int)mMaxAttackPowerAnimationTime]);
			else if (miPower <= 1)
				fUpdatePowerGemTeture(mPowerGem.Unpowered);
			else if (miPower - 2 < mPowerGem.Powering.Count)
				fUpdatePowerGemTeture(mPowerGem.Powering[miPower - 2]);
			else
				fUpdatePowerGemTeture(mPowerGem.FullyPowered[0]);
		}

		/// <summary>One step of the swing at a border of the grid.</summary>
		private bool fStep()
		{
			return mOGrid.Take();
		}

		/// <summary>The charge as the gem counts it, 0 to UWCombat.FullCharge: the fraction
		/// clamped and rounded to the nearest whole (to even on a half, as Mathf.RoundToInt did).
		/// </summary>
		public static int GetChargeForGem(float pfCharge)
		{
			float lfClamped = pfCharge < 0f ? 0f : (pfCharge > 1f ? 1f : pfCharge);

			return UWRounding.HalfToEven(lfClamped * UWCombat.FullCharge);
		}

		private void fUpdateWeapon()
		{
			switch (meAttackStatus)
			{
				// PowerDown runs through the same frames as PowerUp, only backwards - without
				// this case it ended up in default and showed the ready frame, so the
				// retraction was not visible (per user, 2026-08-30). Before the first step the ready picture.
				case AttackStatusEnum.PowerUp when Step < 0:
				case AttackStatusEnum.PowerDown when Step < 0:
					mCurrentWeaponFrame = mCurrentWeaponAnimation.GetReadyFrame();
					mCurrentWeaponCoodinate = mCurrentWeaponAnimation.GetReadyCoord();
					break;
				case AttackStatusEnum.PowerUp:
				case AttackStatusEnum.PowerDown:
				case AttackStatusEnum.PoweUpComplete:
				case AttackStatusEnum.Release when Step < FirstReleaseStep:
					mCurrentWeaponFrame = mCurrentWeaponAnimation.GetPowerupFrame(AttackType, Step < HoldStep ? Step : HoldStep);
					mCurrentWeaponCoodinate = mCurrentWeaponAnimation.GetPowerupCoord(AttackType, Step < HoldStep ? Step : HoldStep);
					break;
				case AttackStatusEnum.Release:
					mCurrentWeaponFrame = mCurrentWeaponAnimation.GetReleaseFrame(AttackType, Step - FirstReleaseStep);
					mCurrentWeaponCoodinate = mCurrentWeaponAnimation.GetReleaseCoord(AttackType, Step - FirstReleaseStep);
					break;
				default:
					mCurrentWeaponFrame = mCurrentWeaponAnimation.GetReadyFrame();
					mCurrentWeaponCoodinate = mCurrentWeaponAnimation.GetReadyCoord();
					break;
			}

			FrameVersion++;
		}

		/// <summary>Chooses the gem's picture; null keeps the one shown (the host converts each
		/// picture once, see UWWeaponView).</summary>
		private void fUpdatePowerGemTeture(UWTexture pTexture)
		{
			if (pTexture == null)
				return;

			GemPicture = pTexture;
		}
	}
}
