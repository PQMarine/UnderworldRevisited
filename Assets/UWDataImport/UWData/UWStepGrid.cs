namespace UWDataImport.UWData
{
	/// <summary>
	/// THE ORIGINAL'S 32-TICK GRID for the weapon hand's swing in both games (uw1 and uw2 ui/PANELS.C update_screen: the
	/// fast elements step when the game clock's byte crosses a 32-tick border, 'now &gt;&gt; 5 != old_time &gt;&gt; 5'; cleanup plan 2
	/// phase E2 step E5b, D32 per user 2026-12-09, 'wie das Original'). The hand adds every frame's fine ticks; a swing
	/// that starts or goes on (the press, the release at the hold) steps at the next border, one that crossed during this
	/// frame included, as the original's update_screen after player_attack. Whole steps, at most one a frame, none dropped:
	/// borders a long frame crossed come one a frame after it. Until E5b each hand counted 32 ticks from the press.
	/// </summary>
	public sealed class UWStepGrid
	{
		/// <summary>PIT ticks between two borders.</summary>
		public const int StepPitTicks = 32;

		/// <summary>The fine ticks between two borders.</summary>
		public const int StepFineTicks = StepPitTicks * UWSessionClock.FineTicksPerTick;

		private long mlTotal;

		private long mlBefore;

		private long mlTaken;

		/// <summary>The fine ticks added so far, the grid's clock.</summary>
		public long Total => mlTotal;

		/// <summary>The frame's fine ticks, once a frame before any Restart or Take of that frame.</summary>
		public void Add(int piFineTicks)
		{
			mlBefore = mlTotal;

			if (piFineTicks > 0)
				mlTotal += piFineTicks;
		}

		/// <summary>The steps start (again) from the last frame: the next border, one this frame crossed included.</summary>
		public void Restart()
		{
			mlTaken = mlBefore / StepFineTicks;
		}

		/// <summary>A step is due: a border not yet taken lies behind the clock. One at a time.</summary>
		public bool Take()
		{
			if (mlTotal / StepFineTicks <= mlTaken)
				return false;

			mlTaken++;

			return true;
		}
	}
}
