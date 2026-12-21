namespace UWDataImport.UWData
{
	/// <summary>
	/// WHAT THE ENGINE SHOWS AND PLAYS OF THE PLAYER'S RULES (cleanup plan 2, phase G step G-f2, 2026-12-18): the pictures,
	/// sounds and scene services the core's player policies (UWPlayerPolicyUw1, UWPlayerPolicyUw2) hand on. The rules
	/// themselves - the record writes, the clock, the ticks, the shake's rounds, the lore reset - are the policies'; the
	/// first game's UWCharacter and the second game's UWVitalsUw2 implement this and nothing of the rules. Until G-f2 those
	/// two components were the policies themselves and made the vitals and the host.
	///
	/// NOT THERE: the session's player runs without one (the self-check; the first moments of a scene) - every call is
	/// skipped then.
	/// </summary>
	public interface IUWPlayerPresenter
	{
		/// <summary>The world the player is in, null without one (the vitals' level, the five-minute block, a crash's
		/// damage).</summary>
		IUWWorld World { get; }

		/// <summary>Health, mana or poison changed (the first game's flasks; the second game's read the record).</summary>
		void ShowVitals();

		/// <summary>The view flashes in a palette colour (a landed blow, a curse, drowning).</summary>
		void FlashWindow(int piPaletteColour, float pfSeconds);

		/// <summary>The combat music hears of damage to the player that did not kill him.</summary>
		void TellMusicPlayerDamaged(int piHitPoints, int piMaxHitPoints, bool pbOwnMissile);

		/// <summary>A shake began on the session's rounds (UWSessionPlayer.Shake): the camera's drawer is made if it is not
		/// there. piCombatLevel is the blow's level (0 to 3), -1 for the tremor channel.</summary>
		void ShowShake(int piCombatLevel);

		/// <summary>A line for the message scroll.</summary>
		void ShowMessage(string psMessage);

		/// <summary>The player killed a creature (the fanfare, the first game's dragons).</summary>
		void ShowKill(bool pbRewarded);

		/// <summary>The active spells changed as the view shows them: Roaming Sight's detached view on or off, the second
		/// game's rune icons.</summary>
		void ShowSpells(bool pbRoamingSight);

		/// <summary>The status was made anew (the first game's crown of maze navigation recolours the level). False when
		/// it could not be delivered yet: the status is marked stale and made anew next frame.</summary>
		bool ShowStatus(UWArmourProtection.Status pOStatus);

		/// <summary>The piece of a critically struck part wears down, the game's attack host's way (G-f3 takes it).</summary>
		void WearOnCriticalHit(int piPart);
	}

	/// <summary>
	/// THE SECOND GAME'S SCENE SERVICES the player's rules ask for (G-f2): the schedules, which run over the scene's loader
	/// (UWSessionScheduleHost), and the Void's punt, which drops the pointer's thing (UWSleepUw2.WakeFromVoid).
	/// </summary>
	public interface IUWPlayerPresenterUw2 : IUWPlayerPresenter
	{
		/// <summary>Killorn Keep crashes: every schedule runs (set_all_clocks) before the crash's damage.</summary>
		void RunAllSchedules();

		/// <summary>The hour: block 0 of the schedules runs up to the new day clock (PLAYTIME.C:155).</summary>
		void StepScheduleDay();

		/// <summary>The sleep in the Void ran out: punt_void.</summary>
		void WakeFromVoid();
	}
}
