namespace UWDataImport.UWData
{
	/// <summary>Where a swing stands, as player_attack reads it: the first game by weap_frame (0 to 2, 3, 6), the second by
	/// the step's flag bits (below 0x40, 0x40, 0x80).</summary>
	public enum UWSwingPoint
	{
		/// <summary>No swing.</summary>
		None,

		/// <summary>Before the hold: a let-go button gives the swing up.</summary>
		LeadIn,

		/// <summary>The hold: the charge runs while the button is down, the release goes on to the blow.</summary>
		Hold,

		/// <summary>On the way from the hold to the blow's step, or past it.</summary>
		Release,

		/// <summary>The blow's step.</summary>
		Strike
	}

	/// <summary>
	/// A GAME'S WEAPON HAND AS THE ATTACK SEES IT (cleanup plan 2 phase E2 step E5c, 2026-12-09): the first game's
	/// UWWeaponSwing, the second game's UWWeaponStepsUw2, each under its screen. The controller asks where the swing
	/// stands and tells it to begin, to go on from the hold, to give up in the lead-in, to stop (a shot), and which gem
	/// step to show (player_attack's set_screen_frame(3, n): 0 none, 1 the press, 1 + charge / 12, 9 full).
	/// </summary>
	public interface IUWSwingView
	{
		/// <summary>The weapon is drawn and stands ready (weap_frame -1): a press may begin a swing.</summary>
		bool IsReady { get; }

		bool IsSwinging { get; }

		UWSwingPoint Point { get; }

		void BeginSwing(AttackTypes peKind);

		/// <summary>The button came up on the hold: on to the blow.</summary>
		void ResumeSwing();

		/// <summary>Let go in the lead-in: the weapon goes back to ready.</summary>
		void CancelSwing();

		/// <summary>The swing ends here, the weapon stands ready (a shot, clear_fight_state).</summary>
		void StopSwing();

		void ShowPower(int piStep);
	}

	/// <summary>
	/// THE GAME AROUND THE ATTACK (E5c): what decides whether a press is meant as a blow and may begin one, the weapon in
	/// the hand (a launcher, its ammunition, the charge's speed), and what the attack does to the world - the noise, the
	/// blow, the shot. Both games' host is the session's attack (UWSessionAttack, G-f3d-2; UWPlayerAttackHost in E5d, each game's in E5c), over the scene's seat.
	/// </summary>
	public interface IUWAttackHost
	{
		/// <summary>The attack waits and the button reads as up (the second game's prompts, its paralysis ...).</summary>
		bool IsBusy { get; }

		/// <summary>The press that went down this frame is meant as a blow: it aims at the world, with the game free. It
		/// decides for as long as the button stays down.</summary>
		bool PressAimed(in UWAttackFrameInput pOFrame);

		/// <summary>A held, aimed press may begin a swing now.</summary>
		bool CanBegin(in UWAttackFrameInput pOFrame);

		/// <summary>A launcher is in the hand: the swing is a shot (fire_mode, fixed at the press).</summary>
		bool HoldsLauncher();

		/// <summary>A launcher has its ammunition; false says so (GetPlayerWeapon's refusal).</summary>
		bool CheckAmmunitionToBegin();

		/// <summary>What one charge step adds: the weapon's speed.</summary>
		int ChargeSpeed();

		/// <summary>A swing began (pbFireMode) or a launcher without ammunition refused (pbRefused).</summary>
		void OnBegin(bool pbFireMode, bool pbRefused);

		void MakeNoise(int piLevel);

		/// <summary>The blow at its step, with what the release kept (UWPlayerAttackState.Pending...).</summary>
		void Strike();

		/// <summary>The shot on the release after the hold.</summary>
		void Shoot();

		/// <summary>The button came up during a swing, whatever came of it.</summary>
		void OnLetGo();
	}

	/// <summary>
	/// THE PLAYER'S ATTACK, ONCE FOR BOTH GAMES (player_attack, uw1 and uw2 combat/COMBAT.C; cleanup plan 2 phase E2 step
	/// E5c, 2026-12-09 - UWAttackUw2's loop and the first game's attack input's press, release and charge until then): run once a
	/// frame at the attack's stage over the frame's input (UWAttackFrameInput), the game's swing (IUWSwingView) and the
	/// game around it (IUWAttackHost). The press begins a swing when the weapon stands ready, the kind chosen there; in
	/// the lead-in a let-go button gives it up; at the hold the button held charges by the weapon's speed every 16 ticks
	/// and is loud, the release keeps the charge, the kind and the ninth and goes on; the blow's step lands the blow
	/// (loud). A launcher's swing (fire mode, fixed at the press) aims at the hold and shoots on the release, if the
	/// pointer aims at the world. The swing's steps are the view's, advanced after this at the drawing (D31).
	/// </summary>
	public sealed class UWPlayerAttackController
	{
		public enum PhaseEnum
		{
			None,

			/// <summary>The lead-in and the hold, the button down.</summary>
			Raising,

			/// <summary>The button came up on the hold, the weapon goes on to the strike's step.</summary>
			Released,

			/// <summary>The blow is done, the weapon comes back.</summary>
			Struck
		}

		/// <summary>Over a fixed state (the checks).</summary>
		public UWPlayerAttackController(UWPlayerAttackState pOState)
		{
			UWPlayerAttackState lOState = pOState ?? new UWPlayerAttackState();

			mfState = () => lOState;
		}

		/// <summary>Over the state pfState gives each time it is asked (the game: the current session player's, G-e3).</summary>
		public UWPlayerAttackController(System.Func<UWPlayerAttackState> pfState)
		{
			mfState = pfState;
		}

		private readonly System.Func<UWPlayerAttackState> mfState;

		/// <summary>The press, the kind, the charge and what the release kept.</summary>
		public UWPlayerAttackState State => mfState();

		public PhaseEnum Phase { get; private set; } = PhaseEnum.None;

		/// <summary>A launcher is in this swing (fire_mode).</summary>
		public bool IsFireMode { get; private set; }

		/// <summary>The launcher is drawn: the aiming pointer, and a release shoots.</summary>
		public bool IsAiming { get; private set; }

		/// <summary>The button went down where a blow is meant; that decides for as long as it stays down.</summary>
		public bool IsAimed { get; private set; }

		/// <summary>A launcher without ammunition refused the press; spent until the button is up (mouse_release).</summary>
		public bool IsRefused { get; private set; }

		/// <summary>
		/// One frame of the attack. piFineTicks the frame's fine ticks of the session clock, piChargeStepTicks the rule
		/// set's charge step (combat.player.chargeStepTicks). The caller does not run it while a screen of the game's own
		/// has it (the original's player_attack does not run then).
		/// </summary>
		public void Run(in UWAttackFrameInput pOFrame, IUWSwingView pIView, IUWAttackHost pIHost, int piFineTicks, int piChargeStepTicks)
		{
			if (pOFrame.WentDown)
			{
				State.FromPad = pOFrame.FromPad;
				IsAimed = pIHost.PressAimed(pOFrame);
				State.PressInViewport = IsAimed;
			}

			if (IsRefused && !pOFrame.Held)
				IsRefused = false;

			// PRESSED AGAIN DURING A BLOW, the next starts when the weapon is ready and the button still down (per user
			// 2026-08-30).
			if (Phase == PhaseEnum.None)
			{
				if (pIHost.CanBegin(pOFrame) && pIView.IsReady && IsAimed && pOFrame.Held && !IsRefused)
					fBegin(pOFrame, pIView, pIHost);

				return;
			}

			if (!pIView.IsSwinging)
			{
				fFinish(pIView);

				return;
			}

			UWSwingPoint lePoint = pIView.Point;
			bool lbHeld = !pIHost.IsBusy && pOFrame.Held;

			if (IsFireMode)
			{
				fRunShot(pOFrame, pIView, pIHost, lePoint, lbHeld);

				return;
			}

			if (Phase == PhaseEnum.Raising)
			{
				if (lePoint == UWSwingPoint.LeadIn || lePoint == UWSwingPoint.None)
				{
					if (!lbHeld)
					{
						pIView.CancelSwing();
						fFinish(pIView);
						pIHost.OnLetGo();
					}

					return;
				}

				if (lePoint == UWSwingPoint.Hold)
				{
					if (lbHeld)
					{
						pIHost.MakeNoise(UWPlayerVitals.ChargingNoise);
						State.StepCharge(piFineTicks, piChargeStepTicks);
						pIView.ShowPower(UWPowerGem.GetFrame(State.PlayPow));

						return;
					}

					State.Release(true);
					Phase = PhaseEnum.Released;
					pIView.ResumeSwing();
					pIHost.OnLetGo();

					return;
				}
			}

			if (lePoint == UWSwingPoint.Strike && Phase != PhaseEnum.Struck)
			{
				if (Phase == PhaseEnum.Raising)
					State.Release(true);

				Phase = PhaseEnum.Struck;
				pIView.ShowPower(0);
				pIHost.MakeNoise(UWPlayerVitals.StrikeNoise);

				if (State.TakePendingBlow())
					pIHost.Strike();
			}
		}

		/// <summary>clear_fight_state: a blow under way ends here, the weapon ready.</summary>
		public void Clear(IUWSwingView pIView)
		{
			IsAimed = false;

			if (Phase == PhaseEnum.None || pIView == null)
				return;

			pIView.StopSwing();
			fFinish(pIView);
		}

		/// <summary>Forgets the swing without telling the weapon - the weapon went away or came out
		/// (Interaction.fResetAttackState): the charge, a blow waiting for its step, the phase.</summary>
		public void Reset()
		{
			State.Reset();
			Phase = PhaseEnum.None;
			IsFireMode = false;
			IsAiming = false;
		}

		/// <summary>player_attack's fire_mode: let go before the hold, nothing flies; at the hold the gem goes full and the
		/// aiming pointer comes up; the release after it shoots, if the pointer aims at the world.</summary>
		private void fRunShot(in UWAttackFrameInput pOFrame, IUWSwingView pIView, IUWAttackHost pIHost, UWSwingPoint pePoint,
			bool pbHeld)
		{
			if (pePoint == UWSwingPoint.LeadIn || pePoint == UWSwingPoint.None)
			{
				if (!pbHeld)
				{
					pIView.CancelSwing();
					fFinish(pIView);
					pIHost.OnLetGo();
				}

				return;
			}

			if (!IsAiming)
			{
				IsAiming = true;
				pIView.ShowPower(UWPowerGem.RangedFrame);

				return;
			}

			if (pbHeld)
				return;

			if (!pIHost.IsBusy && (State.FromPad || pOFrame.PointerAimsAtWorld))
				pIHost.Shoot();

			pIView.StopSwing();
			fFinish(pIView);
			pIHost.OnLetGo();
		}

		private void fBegin(in UWAttackFrameInput pOFrame, IUWSwingView pIView, IUWAttackHost pIHost)
		{
			IsFireMode = pIHost.HoldsLauncher();

			// A launcher without its ammunition says so and does not begin (GetPlayerWeapon).
			if (IsFireMode && !pIHost.CheckAmmunitionToBegin())
			{
				IsFireMode = false;
				IsRefused = true;
				pIHost.OnBegin(true, true);

				return;
			}

			pIHost.OnBegin(IsFireMode, false);

			// The kind and the clicked column the frame's source gives.
			State.SetKind(pOFrame.Kind);

			if (pOFrame.Column != UWAttackFrameInput.NoColumn)
				State.SetColumn(pOFrame.Column);

			State.Begin(pIHost.ChargeSpeed());
			Phase = PhaseEnum.Raising;
			pIView.BeginSwing(pOFrame.Kind);
			pIView.ShowPower(1);
		}

		private void fFinish(IUWSwingView pIView)
		{
			Phase = PhaseEnum.None;
			IsFireMode = false;
			IsAiming = false;
			State.IsAttacking = false;
			State.ClearCharge();
			pIView.ShowPower(0);
		}
	}
}
