using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SESSION'S CLOCK (cleanup plan 2, phase E step E1a, 2026-12-04; decision D20): the one place the frame's real
	/// time enters the game. The engine hands it over ONCE a frame, as the frame begins (UWSessionClockFeed), and every
	/// rule takes its time from here in whole PIT ticks, 256 a second - no rule reads the engine's time.
	///
	/// THE ORIGINAL MEASURES ONCE A PASS and has three views of it (check_physics; the private notes' main loop):
	///
	///   RAW       the timer itself, which never stops - not in a menu and not in a conversation. The display, the
	///             charge and the first game's seconds for the player's tick count on it. Nothing reads it yet; the
	///             steps E1b and E1e bring their readers.
	///   NOW       the game clock: the frame's ticks while the world runs, capped at 0x40 (a quarter of a second), plus
	///             0x40 for every easy step or turn. The waits read it (the cast pause, the spells from things, the
	///             second game's timers) - through UWWorldScheduler.Now, which is this count.
	///   RUNTICKS  the frames' capped ticks alone, without the easy steps: for the rules the original runs once a pass
	///             and the port at a fixed rate (the noise, the lava, the Void).
	///
	/// The world's units, the third view of the original (16-tick slots, at most four a frame, halved under Speed, none
	/// in Freeze Time), are worked out by the level's UWCritterClock from the frame's ticks handed on from here
	/// (FrameTicks) - one per level, as init_level_creature_stuff starts it afresh.
	///
	/// WHAT RUNS IS DECIDED AS THE FRAME BEGINS: a held game clock (a menu, the map, a death) or an open conversation
	/// gives the frame no game time. A hold or a conversation that begins later in the frame leaves the frame its time;
	/// whoever must not act while a conversation is open asks for that itself (UWCritterDriver, the scheduler's
	/// conversation waits), as before.
	///
	/// WHOLE TICKS: the frame's seconds become ticks at one place (FineTicksOf), the fraction carried to the next
	/// frame, so the counts are the same at 30, 60 and 144 frames a second.
	///
	/// FINE TICKS (step E1d): the conversion counts in 256ths of a tick, the motion's own unit
	/// (UWMotionParams.FineTicksPerTick), and the whole ticks are every 256 of them. What must run evenly at any frame
	/// rate reads the frame in fine ticks (FrameFineTicks) - the player's motion, which in its Smooth mode simulates the
	/// frame's own length, and the doors' glide between two steps: at 144 frames a second a frame is 1.78 ticks, and in
	/// whole ticks it would be one tick or two by turns. No rule compares the fine ticks with the whole ones.
	/// </summary>
	public sealed class UWSessionClock
	{
		/// <summary>The most one frame gives the game clock: 0x40 PIT ticks (check_physics caps its delta there).</summary>
		public const int MaxFrameTicks = UWCritterRules.SlotPitTicks * UWCritterRules.MaxSlotsPerFrame;

		/// <summary>What an easy step or turn adds to the game clock: 0x40 (player_simple_move: game_clock += 0x40).</summary>
		public const int EasyStepTicks = 0x40;

		/// <summary>The most real time one frame is counted with, in ticks: an hour. A frame cannot be longer; the limit
		/// only keeps a broken measure out of the counts.</summary>
		public const int MaxRawFrameTicks = 3600 * UWPlayerTick.PitTicksPerSecond;

		/// <summary>A tick's parts for what must run evenly at any frame rate: 256, the motion's fine tick.</summary>
		public const int FineTicksPerTick = UWMotionParams.FineTicksPerTick;

		/// <summary>A second in fine ticks, 65536.</summary>
		public const int FineTicksPerSecond = UWPlayerTick.PitTicksPerSecond * FineTicksPerTick;

		/// <summary>The raw timer: every frame's real ticks, whatever the game does.</summary>
		public long Raw { get; private set; }

		/// <summary>The game clock: the running frames, each capped, and the easy steps.</summary>
		public long Now { get; private set; }

		/// <summary>The running frames' ticks alone, each capped - Now without the easy steps.</summary>
		public long RunTicks { get; private set; }

		/// <summary>The real ticks of the frame that began last.</summary>
		public int FrameRawTicks { get; private set; }

		/// <summary>The game time of the frame that began last: its real ticks capped at MaxFrameTicks, 0 when the
		/// frame began held or in a conversation.</summary>
		public int FrameTicks { get; private set; }

		/// <summary>Whether the frame that began last began with the world running.</summary>
		public bool FrameRuns { get; private set; }

		/// <summary>The game time of the frame that began last in fine ticks: its real fine ticks capped at MaxFrameTicks
		/// whole ones, 0 when the frame began held or in a conversation. For the motion and the doors' glide.</summary>
		public int FrameFineTicks { get; private set; }

		/// <summary>The running frames' fine ticks, each frame capped - every FrameFineTicks so far.</summary>
		public long RunFineTicks { get; private set; }

		/// <summary>The fraction of a fine tick the frames have not handed over yet (FineTicksOf).</summary>
		private double mdRemainder;

		/// <summary>The fine ticks that have not made a whole tick yet, 0 to FineTicksPerTick - 1.</summary>
		private int miFineCarry;

		/// <summary>
		/// THE ONE CONVERSION: pdSeconds of real time as whole FINE ticks (65536 a second), the fraction kept in
		/// pdRemainder for the next call. Never negative, never more than MaxRawFrameTicks whole ticks.
		/// </summary>
		public static int FineTicksOf(double pdSeconds, ref double pdRemainder)
		{
			if (!(pdSeconds > 0.0))
				return 0;

			const int MostFine = MaxRawFrameTicks * FineTicksPerTick;

			double ldFine = pdRemainder + (pdSeconds * UWPlayerTick.PitTicksPerSecond * FineTicksPerTick);

			if (ldFine >= MostFine)
			{
				pdRemainder = 0.0;

				return MostFine;
			}

			int liFine = (int)Math.Floor(ldFine);

			pdRemainder = ldFine - liFine;

			return liFine;
		}

		/// <summary>
		/// A frame begins: pdRealSeconds of real time have passed since the last one began. pbHeld: the game clock is
		/// held; pbTalking: a conversation is open. Either gives the frame no game time; the raw timer goes on.
		/// </summary>
		public void BeginFrame(double pdRealSeconds, bool pbHeld, bool pbTalking)
		{
			int liFine = FineTicksOf(pdRealSeconds, ref mdRemainder);
			int liCarried = miFineCarry + (liFine % FineTicksPerTick);
			int liRaw = (liFine / FineTicksPerTick) + (liCarried / FineTicksPerTick);

			miFineCarry = liCarried % FineTicksPerTick;

			fBegin(liRaw, liFine, !pbHeld && !pbTalking);
		}

		/// <summary>A frame begins with piRawTicks whole ticks of real time - a check's or a scheduler's own way in
		/// (UWWorldScheduler.Advance); the fine ticks are 256 for each.</summary>
		public void BeginFrameTicks(int piRawTicks, bool pbRuns)
		{
			int liRaw = Math.Clamp(piRawTicks, 0, MaxRawFrameTicks);

			fBegin(liRaw, liRaw * FineTicksPerTick, pbRuns);
		}

		private void fBegin(int piRawTicks, int piRawFineTicks, bool pbRuns)
		{
			FrameRawTicks = Math.Clamp(piRawTicks, 0, MaxRawFrameTicks);
			FrameRuns = pbRuns;
			FrameTicks = pbRuns ? Math.Min(FrameRawTicks, MaxFrameTicks) : 0;
			FrameFineTicks = pbRuns ? Math.Clamp(piRawFineTicks, 0, MaxFrameTicks * FineTicksPerTick) : 0;

			Raw += FrameRawTicks;
			Now += FrameTicks;
			RunTicks += FrameTicks;
			RunFineTicks += FrameFineTicks;
		}

		/// <summary>An easy step or turn was made: the game clock goes on by 0x40. No frame's time - RunTicks and
		/// FrameTicks stay.</summary>
		public void AddEasyStep()
		{
			Now += EasyStepTicks;
		}
	}
}
