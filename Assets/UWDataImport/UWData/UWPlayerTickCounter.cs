using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE PLAYER TICK'S COUNT (cleanup plan 2, phase E step E1b, 2026-12-04): the session clock's PIT ticks go in, whole
	/// player ticks come out, and the rest stays for the next call. UWTickClock's pattern in whole ticks: the player tick
	/// of either game counted the engine's scaled seconds in a float until then, each in its own Update.
	///
	/// WHAT IS COUNTED is the caller's choice. Both games hand in the frame's game time (UWSessionClock.FrameTicks: a
	/// frame's ticks capped at 0x40, none while the game is held or a conversation is open) - what the engine's scaled
	/// frame time gave them before, but for the cap, a quarter of a second in place of the engine's third.
	///
	/// THE ORIGINALS COUNT OTHERWISE, and both are left as they were here (step E1b keeps the behaviour):
	///   - The first game adds the raw timer's whole seconds since its last call (PlayerUpdateTick, see UWPlayerTick), so
	///     the time of a conversation or a menu, where the main loop stands, arrives in one lump afterwards and brings
	///     one tick at once. A candidate, to be verified apart.
	///   - The second game counts the seconds of the saved game clock (display_scr, uw2 ui/INTERACT.C:111-121), which
	///     also moves with every easy step and with the sleep. That is step E1c's, where the saved game time joins the
	///     session clock.
	/// </summary>
	public sealed class UWPlayerTickCounter
	{
		/// <summary>PIT ticks per player tick. Zero or less never ticks.</summary>
		public int IntervalTicks { get; }

		/// <summary>The PIT ticks collected toward the next player tick, 0 to IntervalTicks.</summary>
		public int Collected { get; private set; }

		/// <summary>Every PIT tick handed in so far (Advance; not the preload) - for a check against the clock.</summary>
		public long Fed { get; private set; }

		public UWPlayerTickCounter(int piIntervalTicks)
		{
			IntervalTicks = piIntervalTicks;
		}

		/// <summary>Adds piTicks and returns how many whole player ticks that completes (usually 0 or 1).</summary>
		public int Advance(int piTicks)
		{
			if (IntervalTicks <= 0 || piTicks <= 0)
				return 0;

			Fed += piTicks;

			long llCollected = (long)Collected + piTicks;
			int liPlayerTicks = (int)(llCollected / IntervalTicks);

			Collected = (int)(llCollected % IntervalTicks);

			return liPlayerTicks;
		}

		/// <summary>
		/// Starts with plTicks already collected, at most one interval - so the next Advance brings at most one player tick
		/// at once. The first game's start of a scene: the time since the last tick counts on (UWProgramRun.TimerTicks
		/// and LastPlayerTickTimer).
		/// </summary>
		public void Preload(long plTicks)
		{
			Collected = (int)Math.Max(0L, Math.Min(plTicks, (long)Math.Max(0, IntervalTicks)));
		}
	}
}
