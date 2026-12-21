using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE GAME'S PART OF THE PLAYER'S HOST, IN THE CORE (cleanup plan 2, phase G step G-f2, 2026-12-18): the rows of the
	/// vitals' events and the frame's hooks (IUWPlayerHostPolicy) for one session's player, made by the session's player
	/// with the host and the vitals (UWSessionPlayer.BeginFirstGame, BeginSecondGame). What only the engine can do - the
	/// pictures, the sounds, the scene's services - goes to the presenter (IUWPlayerPresenter), which the game's component
	/// is. Until G-f2 that component was the policy itself and made the vitals and the host, one per scene.
	///
	/// Both games' rows that are the same are here: the shakes start the session's rounds (UWSessionPlayer.Shake; the
	/// camera's UWScreenShake started them until G-f2), the lore reset walks the world's level and the session's carried
	/// things, the lines and the kill go to the presenter.
	/// </summary>
	public abstract class UWPlayerPolicy : IUWPlayerHostPolicy
	{
		protected UWPlayerPolicy(UWSessionPlayer pOPlayer, UWPlayerHost pOHost, DataImport pOData)
		{
			Player = pOPlayer;
			Host = pOHost;
			Data = pOData;
			pOHost.StatusRefreshed += fOnStatusRefreshed;
		}

		/// <summary>The session's player this policy runs.</summary>
		protected UWSessionPlayer Player { get; }

		/// <summary>The host this policy is the game's part of.</summary>
		protected UWPlayerHost Host { get; }

		/// <summary>The engine's side, null without one.</summary>
		protected IUWPlayerPresenter Presenter => Player.Presenter;

		/// <summary>The game's data, for the armour's numbers and the lore reset.</summary>
		public DataImport Data { get; }

		/// <summary>The session's vitals.</summary>
		public UWPlayerVitals Vitals => Player.Vitals;

		/// <summary>The session's inventory (the first game hands its UWInventory's model over before the vitals start, the
		/// second game's session controller whenever the record is another).</summary>
		public UWInventoryModel WornInventory => Player.Inventory;

		/// <summary>
		/// The world the player's rules ask: the session's (its LevelWorld, cleanup plan 2 G-f3d-1), else the presenter's (a
		/// check's fake). Until G-f3d-1 always the presenter's - the scene's UWWorld, which forwards to the same core world;
		/// since the session begins the second game's vitals itself, a frame may come before the presenter is there.
		/// </summary>
		public IUWWorld World
		{
			get
			{
				IUWWorld lIWorld = Player.SessionWorld != null ? Player.SessionWorld.LevelWorld : null;

				return lIWorld ?? (Presenter != null ? Presenter.World : null);
			}
		}

		public abstract UWPlayerFile Record { get; }

		public void WearOnCriticalHit(int piPart)
		{
			if (Presenter != null)
				Presenter.WearOnCriticalHit(piPart);
		}

		public virtual void OnVitalsChanged()
		{
		}

		public virtual void OnSwimCheckRun()
		{
		}

		/// <summary>
		/// The level's lore tries cleared (clear_all_loretries) - both games: UW2's get_skill does it too (uw2
		/// game/SKILLS.C:180-184; duplication audit G3, 2026-11-26) - and what the player carries: the original's walk reaches
		/// it through the player object (UWLoreCheck). UWCharacter.ResetWorldIdentification until G-f2.
		/// </summary>
		public void OnIdentificationReset()
		{
			UWLevel lOLevel = World != null ? World.Level : null;

			if (lOLevel == null || Data == null)
				return;

			UWLoreCheck.ResetAttempts(lOLevel.Masterlist, Data.CommonObjectProperties);

			if (Player.Inventory != null)
				UWLoreCheck.ResetAttempts(Player.Inventory.EnumerateAll(), Data.CommonObjectProperties);
		}

		public abstract void OnDamaged(UWDamageRequest pORequest, UWDamageOutcome pOOutcome);

		/// <summary>
		/// A blow or a missile hit the player (COMBAT.C do_damage): the combat channel for the damage level times five, the
		/// level from the damage after the armour and before the Easy halving, at most three (UWPlayerVitals.ShakeForCombatHit).
		/// Level zero sets zero and so ends a running combat shake, as set_effect(0x20, 0) does. Nothing else shakes the view on
		/// damage (since 2026-10-12, the user's decision).
		/// </summary>
		public void OnCombatShake(int piLevel)
		{
			Player.Shake.Start(UWShakeRounds.CombatChannel, Math.Max(0, piLevel) * CombatShakeFactor);

			if (Presenter != null)
				Presenter.ShowShake(piLevel);
		}

		/// <summary>The combat shake's rounds per damage level (the reference's duration: level times five).</summary>
		public const int CombatShakeFactor = 5;

		/// <summary>A failed sip, or waking from the drink: the tremor channel.</summary>
		public void OnUnsteadyShake(int piDuration)
		{
			StartTremor(piDuration);
		}

		/// <summary>set_effect on the tremor channel: the new value overwrites the counter, zero starts its last round.</summary>
		protected void StartTremor(int piRounds)
		{
			Player.Shake.Start(UWShakeRounds.TremorChannel, Math.Max(0, piRounds));

			if (Presenter != null)
				Presenter.ShowShake(-1);
		}

		public void OnMessage(string psMessage)
		{
			if (Presenter != null)
				Presenter.ShowMessage(psMessage);
		}

		public void OnKill(bool pbRewarded)
		{
			if (Presenter != null)
				Presenter.ShowKill(pbRewarded);
		}

		public abstract void OnActiveSpellsChanged(bool pbHastened, bool pbRoamingSight, bool pbTimeFrozen, bool pbTelekinesis);

		public abstract int TakeFrameTicks(UWSessionClock pOClock);

		/// <summary>Nothing at the frame's start in either game: the record reaches the vitals at named moments only (E12a,
		/// D65).</summary>
		public void OnFrameStart()
		{
		}

		public virtual void OnClockAdvanced(int piFrameTicks)
		{
		}

		public virtual void OnTicksCounted(int piTicks)
		{
		}

		public virtual void OnTicksRun(int piTicks)
		{
		}

		/// <summary>The host made the status anew: the presenter takes it, and a presenter that could not deliver yet marks it
		/// stale for the next frame. (The light is the session's player's, which hears the host itself, step E3g; the motion's
		/// abilities are read from the status by the movement's step, E4-10.)</summary>
		private void fOnStatusRefreshed(UWArmourProtection.Status pOStatus)
		{
			if (Presenter != null && !Presenter.ShowStatus(pOStatus))
				Host.MarkStatusStale();
		}

		/// <summary>The damage's flash when it landed and the combat music when it did not kill: the killing blow changes no
		/// music, the death's theme follows (uw1 critter/AI.C:1490-1495, uw2 AI.C:1505).</summary>
		protected void ShowDamage(UWDamageRequest pORequest, UWDamageOutcome pOOutcome, bool pbFlashFirst, bool pbOwnMissile)
		{
			if (Presenter == null)
				return;

			bool lbFlash = pOOutcome.Landed && pORequest.FlashColour != UWDamageRequest.NoFlash;

			if (pbFlashFirst && lbFlash)
				Presenter.FlashWindow(pORequest.FlashColour, pORequest.FlashSeconds);

			if (pORequest.TellsMusic && !pOOutcome.Died && Vitals != null)
				Presenter.TellMusicPlayerDamaged(Vitals.CurrentHP, Vitals.MaxHP, pbOwnMissile);

			if (!pbFlashFirst && lbFlash)
				Presenter.FlashWindow(pORequest.FlashColour, pORequest.FlashSeconds);
		}
	}

	/// <summary>
	/// THE FIRST GAME'S PLAYER POLICY (G-f2; UWCharacter's IUWPlayerHostPolicy members until then): the frame's own game time,
	/// the count preloaded after a load, the program's timer of the last tick, the vitals into the first game's record.
	/// </summary>
	public sealed class UWPlayerPolicyUw1 : UWPlayerPolicy
	{
		public UWPlayerPolicyUw1(UWSessionPlayer pOPlayer, UWPlayerHost pOHost, DataImport pOData)
			: base(pOPlayer, pOHost, pOData)
		{
		}

		/// <summary>
		/// THE FIRST TICK AFTER LOADING (per user, 2026-09-29: a torch of quality 2 went out about 15 s earlier in the
		/// original): the original's player tick (UWPlayerTick has the evidence) adds the whole seconds of the timer since its
		/// last call, counted from the program's start, into a byte and runs the tick once that is above 20. Loaded from the main menu,
		/// the first call finds the last time still at the start - far more than 20 seconds - and ticks at once; restored
		/// during play, the count simply goes on. So the first frame after the vitals began starts the count with the
		/// program's timer since the last tick, at most one tick's length (UWProgramRun.TimerTicks and LastPlayerTickTimer,
		/// which outlive the scene and the session). At the first frame: the timer then holds the scene's load too.
		/// </summary>
		private bool mbTickPreloadDue = true;

		/// <summary>The session's record while it is the first game's, else null.</summary>
		public override UWPlayerFile Record => Player.Record.FileUw1;

		/// <summary>The flasks show health, mana and poison; the host writes the record.</summary>
		public override void OnVitalsChanged()
		{
			if (Presenter != null)
				Presenter.ShowVitals();
		}

		/// <summary>The flash first, then the music; the player's own missile tells the music so (UWDamageMusic.Player, since
		/// 2026-10-19).</summary>
		public override void OnDamaged(UWDamageRequest pORequest, UWDamageOutcome pOOutcome)
		{
			ShowDamage(pORequest, pOOutcome, true, pORequest.Music == UWDamageMusic.Player);
		}

		/// <summary>
		/// The active spells changed: Roaming Sight's view at once (all endings converge in the vitals' spell pass: expiry,
		/// the icon, sleep, a load), then the status anew - light, motion, armour and protection depend on spells and
		/// equipment, and the same pass computes both. SPEED does not make the player walk faster: the original's only readers
		/// of its flag are the two frame ticks, which halve the slot units handed to the world (UWCritterDriver.PlayerHasSpeed).
		/// </summary>
		public override void OnActiveSpellsChanged(bool pbHastened, bool pbRoamingSight, bool pbTimeFrozen, bool pbTelekinesis)
		{
			if (Presenter != null)
				Presenter.ShowSpells(pbRoamingSight);

			Host.RefreshStatus();
		}

		/// <summary>The frame's own game time: the first game's vitals run from their first frame on.</summary>
		public override int TakeFrameTicks(UWSessionClock pOClock)
		{
			return pOClock.FrameTicks;
		}

		/// <summary>The count preloaded at the first frame (mbTickPreloadDue): the program's timer since the last tick.</summary>
		public override void OnClockAdvanced(int piFrameTicks)
		{
			if (!mbTickPreloadDue)
				return;

			UWProgramRun lORun = UWProgramRun.Current;

			mbTickPreloadDue = false;

			if (lORun != null)
				Host.PreloadTicks(lORun.TimerTicks - lORun.LastPlayerTickTimer);
		}

		/// <summary>The program's timer at the last tick, which outlives the scene (UWProgramRun.LastPlayerTickTimer).</summary>
		public override void OnTicksCounted(int piTicks)
		{
			if (piTicks > 0 && UWProgramRun.Current != null)
				UWProgramRun.Current.LastPlayerTickTimer = UWProgramRun.Current.TimerTicks;
		}

		/// <summary>
		/// THE VITALS INTO THE FIRST GAME'S RECORD AT THE SECOND GAME'S MOMENTS (phase E step E11a-4, 2026-12-05, D25): after
		/// ticks that ran, as the second game's, through the core's one writer (UWPlayerRecordVitals). Only the save reads the
		/// first game's record, so nothing a player sees moves.
		/// </summary>
		public override void OnTicksRun(int piTicks)
		{
			if (piTicks > 0)
				UWPlayerRecordVitals.Write(Record, Vitals);
		}
	}
}
