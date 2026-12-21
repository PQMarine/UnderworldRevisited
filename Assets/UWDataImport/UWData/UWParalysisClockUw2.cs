namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SECOND GAME'S PARALYSIS RUNNING DOWN (cleanup plan 2, G-d2, 2026-12-18; UWVitalsUw2's until then): the frame
	/// loop takes the record's counter down by one whenever the clock's second changes (uw2 ui/INTERACT.C:111-121: the
	/// game_clock >> 8, 256 units a real second) - so 4 to 19 seconds for the tym rune. On the frame's game time
	/// (UWSessionClock.FrameTicks): nothing while the world is held - the options panel among the holds, so its own test
	/// went. The original's own second is the saved game clock's, which the easy steps move too - step E1c's.
	/// The session player's (UWSessionPlayer.ParalysisUw2); the player host's frame runs it through the second game's
	/// policy after the clock advanced.
	/// </summary>
	public sealed class UWParalysisClockUw2
	{
		/// <summary>The PIT ticks toward the next step down, 256 a second.</summary>
		private int miTicks;

		public void Advance(UWPlayerFile pOFile, int piFrameTicks)
		{
			if (pOFile == null)
				return;

			int liLeft = UWPlayerRecordUw2.Paralysis(pOFile);

			if (liLeft <= 0)
			{
				miTicks = 0;

				return;
			}

			miTicks += piFrameTicks;

			while (miTicks >= UWPlayerTick.PitTicksPerSecond && liLeft > 0)
			{
				miTicks -= UWPlayerTick.PitTicksPerSecond;
				liLeft--;
			}

			UWPlayerRecordUw2.SetParalysis(pOFile, liLeft);
		}
	}
}
