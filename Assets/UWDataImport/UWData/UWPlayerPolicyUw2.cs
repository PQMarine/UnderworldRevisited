namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SECOND GAME'S PLAYER POLICY (cleanup plan 2, phase G step G-f2, 2026-12-18; UWVitalsUw2's IUWPlayerHostPolicy
	/// members and record writers until then): the record stays the save's truth - after every tick the numbers go into it,
	/// so the flasks, the conversations and the save read them, and what a conversation wrote there comes back at a named
	/// moment (TakeFromRecord). The saved game time and the paralysis run with the clock, the spells that began or ended go
	/// into the record and the view, Killorn's countdown and the Void's sleep follow the swim check, the hour steps the day
	/// clock and the schedules. Made with the vitals whenever the record is another (UWSessionPlayer.BeginSecondGame).
	/// </summary>
	public sealed class UWPlayerPolicyUw2 : UWPlayerPolicy
	{
		/// <summary>The current session's second-game policy, null in the first game or before the vitals began.</summary>
		public static UWPlayerPolicyUw2 Current => UWSessionPlayer.Current != null ? UWSessionPlayer.Current.Policy as UWPlayerPolicyUw2 : null;

		public UWPlayerPolicyUw2(UWSessionPlayer pOPlayer, UWPlayerHost pOHost, DataImport pOData, UWPlayerFile pOFile)
			: base(pOPlayer, pOHost, pOData)
		{
			mOFile = pOFile;
		}

		/// <summary>The record the vitals were made from.</summary>
		private readonly UWPlayerFile mOFile;

		/// <summary>
		/// The frames' game time comes through this (2026-12-04), not from the frame's own ticks: the vitals begin at the
		/// first look of the second game's stage after the record arrived, which can fall into the frame after the one the
		/// session's clock was first fed in. That frame's ticks were lost to the saved time, the paralysis and the player
		/// tick (UWRunTicksReader has the story).
		/// </summary>
		private readonly UWRunTicksReader mOFrameTime = new UWRunTicksReader();

		/// <summary>The game time of frames before the vitals' first, for the smoke run's report.</summary>
		public long FrameTimeCaughtUp => mOFrameTime.CaughtUp;

		/// <summary>The PIT ticks handed to the player tick so far, for the smoke run's check against the clock: 20 seconds a
		/// tick (UWPlayerVariantUw2.TickLength; uw2 ui/INTERACT.C:116-118).</summary>
		public long PlayerTickFed => Host.TicksFed;

		/// <summary>A spell began or ended since the last ticks ran.</summary>
		private bool mbSpellsChanged;

		/// <summary>The active spells hold Roaming Sight.</summary>
		private bool mbRoaming;

		/// <summary>Freeze Time is on (TimeStop): Killorn's countdown holds.</summary>
		private bool mbTimeFrozen;

		/// <summary>The status computed once since the record was taken up.</summary>
		private bool mbFirstStatusDone;

		/// <summary>The record taken at the vitals' start, which the host writes the vitals into.</summary>
		public override UWPlayerFile Record => mOFile;

		private IUWPlayerPresenterUw2 fPresenter => Presenter as IUWPlayerPresenterUw2;

		/// <summary>damage_critter on the player by someone (a creature's blow, a miss's 0 included, or a missile, his own too):
		/// the danger or combat theme first, then the flash.</summary>
		public override void OnDamaged(UWDamageRequest pORequest, UWDamageOutcome pOOutcome)
		{
			ShowDamage(pORequest, pOOutcome, false, false);
		}

		/// <summary>
		/// duration_check's next two after the swim check (G6): Killorn's countdown - the shake each check, at the end the
		/// crash, every schedule and 0xFF to the player - and the Void's sleep, the session's steps since E10d.
		/// </summary>
		public override void OnSwimCheckRun()
		{
			UWGameSession lOSession = UWGameSession.Current;

			if (lOSession == null)
				return;

			UWVoidRulesUw2.CountdownEnum leStep = lOSession.StepKillornCountdown(mbTimeFrozen);

			if (leStep != UWVoidRulesUw2.CountdownEnum.None)
			{
				StartTremor(UWVoidRulesUw2.CountdownShake);

				if (leStep == UWVoidRulesUw2.CountdownEnum.Crash)
				{
					UWLog.Info("[Session] Killorn Keep crashes.");

					if (fPresenter != null)
						fPresenter.RunAllSchedules();

					IUWWorld lOWorld = World;

					if (lOWorld != null)
						lOWorld.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Plain(UWVoidRulesUw2.CrashDamage, UWDamageTypes.None)));
				}
			}

			if (lOSession.StepSleepBits() && fPresenter != null)
				fPresenter.WakeFromVoid();
		}

		/// <summary>A spell began or ended: the record, the view and the rune icons follow at the next ticks (OnTicksRun).</summary>
		public override void OnActiveSpellsChanged(bool pbHastened, bool pbRoamingSight, bool pbTimeFrozen, bool pbTelekinesis)
		{
			mbSpellsChanged = true;
			mbRoaming = pbRoamingSight;
			mbTimeFrozen = pbTimeFrozen;
		}

		/// <summary>The frame's game time, measured once as the frame began: none while the game is held or a conversation is
		/// open. With it whatever the session's clock ran in frames before the vitals began.</summary>
		public override int TakeFrameTicks(UWSessionClock pOClock)
		{
			return mOFrameTime.Take(pOClock);
		}

		/// <summary>THE SAVED GAME TIME RUNS WITH THE CLOCK (step E1c): the vitals' clock into the record at once - the watch,
		/// the conversations, the schedules and the save read it there; then the paralysis on the frame's time (the session's
		/// since G-d2, UWParalysisClockUw2).</summary>
		public override void OnClockAdvanced(int piFrameTicks)
		{
			if (piFrameTicks > 0)
				UWPlayerRecordUw2.SetGameClock(mOFile, Vitals.ClockValue);

			Player.ParalysisUw2.Advance(mOFile, piFrameTicks);
		}

		/// <summary>
		/// THE STATUS AT ONCE AFTER A LOAD (per user, 2026-11-07: the debug overlay showed no armour until a piece was moved):
		/// as soon as the session has the inventory, not at the first tick - worn light and motion from the start. The
		/// refresh only, without the curse's strike.
		/// </summary>
		public override void OnTicksCounted(int piTicks)
		{
			if (!mbFirstStatusDone && WornInventory != null)
			{
				mbFirstStatusDone = true;
				Host.RefreshStatus();
			}
		}

		/// <summary>The spells that began or ended into the record and the view (every ending - its time, its icon, the night,
		/// a load - goes through here), and after a tick the status anew and the numbers into the record. WizEye's light is the
		/// session player's, which hears the vitals' active spells itself (step E3g).</summary>
		public override void OnTicksRun(int piTicks)
		{
			if (mbSpellsChanged)
			{
				mbSpellsChanged = false;
				UWPlayerRecordUw2.WriteActiveSpells(mOFile, Vitals.ActiveSpells);

				if (Presenter != null)
					Presenter.ShowSpells(mbRoaming);
			}

			if (piTicks > 0)
			{
				Host.RefreshStatus();
				Vitals.StealthBonus = Host.Status.StealthBonus;
				WriteToRecord();
			}
		}

		/// <summary>The hour: X clock 0 one step on, and block 0 of the schedules run up to it (PLAYTIME.C:155, G6 part 1).</summary>
		public void StepDay()
		{
			UWPlayerRecordUw2.StepDayClock(mOFile);

			if (fPresenter != null)
				fPresenter.StepScheduleDay();
		}

		/// <summary>
		/// THE RECORD'S VITALS AND GAME CLOCK INTO THE VITALS, AT A NAMED MOMENT (phase E step E3d, 2026-12-04): a rule wrote
		/// hunger, hit points, mana, poison or the clock into the record, and the vitals take them now - the conversation's
		/// hand-back (UWConversationHostUw2.ApplyConversationValues). Returns whether the record held anything the vitals did
		/// not have.
		/// </summary>
		public bool TakeFromRecord()
		{
			return UWPlayerRecordVitals.Take(mOFile, Vitals, out _);
		}

		/// <summary>The numbers as they stand into the record (before a save too) - the core's one writer over the second
		/// game's layout (UWPlayerRecordVitals.Write, phase E step E11a-4).</summary>
		public void WriteToRecord()
		{
			UWPlayerRecordVitals.Write(mOFile, Vitals);
		}

		/// <summary>A skill raised in a conversation (x_skills, G5 part 1): the twenty skills, the maxima player_compute gave
		/// and the skill points into the record, which the save, the panel and the next conversation read.</summary>
		public void WriteSkillsToRecord()
		{
			if (mOFile == null || Vitals == null)
				return;

			UWPlayerRecordUw2.WriteSkills(mOFile, Vitals.GetSkillByNumber);
			UWPlayerRecordVitals.WriteMaxima(mOFile, Vitals.MaxHP, Vitals.MaxMana);
			WriteToRecord();
		}

		/// <summary>The Valor spell's bonus to the attack score, 10 + Casting / 5 (uw2 PLAYDATA.C:222).</summary>
		public int Valor => Host.Status.HasValor && Vitals != null ? ValorBase + (Vitals.GetSkill(UWPlayerData.Skill.Casting) / ValorCastingDivisor) : 0;

		/// <summary>Poison Weapon's share of the damage in fortieths, Casting + 30 (COMBAT.C:325).</summary>
		public int PoisonWeaponShare => Host.Status.HasPoisonWeapon && Vitals != null ? Vitals.GetSkill(UWPlayerData.Skill.Casting) + PoisonWeaponBase : 0;

		private const int ValorBase = 10;

		private const int ValorCastingDivisor = 5;

		private const int PoisonWeaponBase = 30;
	}
}
