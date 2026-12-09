using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE GAME'S OWN SEQUENCING (cleanup step 3.4, 2026-10-17): what the world has to do later -
	/// after a number of clock units, once a conversation is over, on every frame of a running
	/// sequence - without a coroutine and without Time.time. (A per-player-tick repeat was built
	/// and removed the same day, per user: the respawn stays in the five-minute block, where its
	/// random draws keep their order.)
	///
	/// WHY: until then the endgame ran as three coroutines on the level loader (the burial polled
	/// the conversation every frame, the void launch waited with WaitForSeconds and kept a static
	/// "launching" flag that a destroyed loader left set), and the trigger spacing compared
	/// Time.time. The user's standing rule (2026-10-17): game logic must never depend on the frame
	/// rate. Everything here runs on the game's own clock, so 60 and 144 frames a second give the
	/// same result, and the scheduler belongs to the session (UWGameSession.Schedule): a new game
	/// or a loaded one drops whatever the previous one had pending, by construction.
	///
	/// THE CLOCK: PIT ticks, 256 a second (UWPlayerTick.PitTicksPerSecond), handed in by the
	/// critter driver once per frame after the creatures and the flying objects ran
	/// (UWCritterDriver), out of the same scaled frame time the creatures' clock is fed from. One
	/// UNIT is the creatures' slot, 16 ticks (UWCritterRules.SlotPitTicks), 1/16 s. Unlike the
	/// creatures' units the scheduler's are NOT halved under the player's Speed and NOT dropped
	/// under Freeze Time. It stands still wherever the game clock holds (menus, death, the
	/// conversation) because the driver then hands in no running frame.
	///
	/// NOW IS THE ORIGINAL'S GAME CLOCK (2026-12-04, cleanup plan 2 decision D20; check_physics):
	/// a frame gives it at most 0x40 ticks (MaxTicksPerAdvance - a quarter of a second, the same
	/// cap the creatures' clock has always had, so a long frame no longer lets the waits run ahead
	/// of the world), and an easy step or turn adds 0x40 (AddEasyStep; PLAYMOVE.C:304, uw2 :297).
	/// Until then neither: the Time.time it replaced had run through both, and the one wait that
	/// needed the steps carried them beside the clock (UWThingSpellWait).
	///
	/// THE COUNTS ARE THE SESSION CLOCK'S (UWSessionClock, phase E step E1a, the same day): the
	/// session's scheduler reads the session's clock, which the frame's start has moved on before
	/// any rule runs; the driver then only RUNS what is due (Run). A scheduler made on its own - a
	/// check's - has a clock of its own and moves it itself (Advance).
	///
	/// RUNTICKS IS THE FRAMES' TIME ALONE, without the easy steps: for the rules the original runs
	/// once a pass and the port at a fixed rate instead (the noise, the lava, the Void: one call
	/// per 8 ticks). A step is ONE pass, and the noise has its own call for it - the step's 0x40
	/// would be eight.
	///
	/// ORDER within one advance: the timed actions by due tick, equal ticks in the order they were
	/// asked for; then the conversation waits; then the per-frame steps. Whatever an action asks
	/// for runs on a later advance at the earliest, even After(0).
	/// </summary>
	public sealed class UWWorldScheduler
	{
		/// <summary>One clock unit in PIT ticks: the creatures' slot (1/16 s).</summary>
		public const int TicksPerUnit = UWCritterRules.SlotPitTicks;

		private struct Timed
		{
			public long Due;

			public long Order;

			public Action Action;
		}

		private sealed class Waiting
		{
			public long Order;

			public bool Armed;

			public Action Action;
		}

		private sealed class Step
		{
			public long Order;

			public Func<bool> Run;
		}

		private readonly UWSessionClock mOClock;

		/// <summary>A scheduler with a clock of its own, moved by Advance - a check's.</summary>
		public UWWorldScheduler()
			: this(null)
		{
		}

		/// <summary>A scheduler on pOClock, the session's: whoever begins the frames moves it, the scheduler runs what is
		/// due (Run).</summary>
		public UWWorldScheduler(UWSessionClock pOClock)
		{
			mOClock = pOClock ?? new UWSessionClock();
		}

		/// <summary>The clock the counts are read from.</summary>
		public UWSessionClock Clock => mOClock;

		private readonly List<Timed> mOTimed = new List<Timed>();

		private readonly List<Waiting> mOAfterConversation = new List<Waiting>();

		private readonly List<Step> mOPerFrame = new List<Step>();

		/// <summary>Stamps every request, so that what is asked for during an advance waits for
		/// the next one.</summary>
		private long mlNextOrder;

		/// <summary>The stamp at the start of the running advance.</summary>
		private long mlAdvanceStamp;

		/// <summary>The most one frame gives the clock: 0x40 PIT ticks (check_physics caps its delta there; the creatures'
		/// clock has the same cap, UWCritterClock.Advance).</summary>
		public const int MaxTicksPerAdvance = UWSessionClock.MaxFrameTicks;

		/// <summary>What an easy step or turn adds to the game clock: 0x40 (player_simple_move: game_clock += 0x40).</summary>
		public const int EasyStepTicks = UWSessionClock.EasyStepTicks;

		/// <summary>The game clock, in PIT ticks: the running frames, each capped, and the easy steps (UWSessionClock.Now).</summary>
		public long Now => mOClock.Now;

		/// <summary>The running frames' ticks alone, each capped - Now without the easy steps (see the class's text).</summary>
		public long RunTicks => mOClock.RunTicks;

		/// <summary>An easy step or turn was made: the game clock goes on by 0x40. What falls due by it runs on the next
		/// advance.</summary>
		public void AddEasyStep()
		{
			mOClock.AddEasyStep();
		}

		/// <summary>The game time in whole units (Now / TicksPerUnit).</summary>
		public long NowUnits => Now / TicksPerUnit;

		/// <summary>How many one-time actions are still waiting (timed and conversation waits).</summary>
		public int Pending => mOTimed.Count + mOAfterConversation.Count;

		/// <summary>How many per-frame steps are still running.</summary>
		public int RunningSteps => mOPerFrame.Count;

		/// <summary>Runs pAction once, piUnits clock units from now (0: on the next advance).</summary>
		public void After(int piUnits, Action pAction)
		{
			AfterTicks((long)Math.Max(0, piUnits) * TicksPerUnit, pAction);
		}

		/// <summary>Runs pAction once, plTicks PIT ticks from now - for a span that is no whole
		/// number of units.</summary>
		public void AfterTicks(long plTicks, Action pAction)
		{
			if (pAction == null)
				return;

			mOTimed.Add(new Timed { Due = Now + Math.Max(0L, plTicks), Order = mlNextOrder++, Action = pAction });
		}

		/// <summary>
		/// Runs pAction once no conversation is open any more. "NOT YET OPEN" IS HANDLED: the wait
		/// first lets one advance pass, running or not (the coroutine it replaces yielded one frame
		/// before it looked), so a conversation that opens only on the next frame is still waited
		/// for; one that never opens lets the action run on the running advance after that. An open
		/// conversation is no running advance, so the action comes on the first frame the world
		/// runs again - as the coroutine fired on the first frame it found the conversation closed.
		/// </summary>
		public void AfterConversation(Action pAction)
		{
			if (pAction != null)
				mOAfterConversation.Add(new Waiting { Order = mlNextOrder++, Action = pAction });
		}

		/// <summary>
		/// Calls pFStep on every running advance - once a frame while the world runs - until it
		/// returns false. For a sequence whose picture moves every frame (the moongate flight,
		/// UWEndgameSequence); the step reads Now for its timing, so its rule steps stay on the
		/// clock.
		/// </summary>
		public void EveryAdvance(Func<bool> pFStep)
		{
			if (pFStep != null)
				mOPerFrame.Add(new Step { Order = mlNextOrder++, Run = pFStep });
		}

		/// <summary>
		/// One frame of a scheduler with a clock of its own: piPitTicks of game time passed, of which
		/// at most MaxTicksPerAdvance count, then what is due runs (Run). pbWorldRuns is false while the
		/// game clock holds or a conversation is open - then nothing runs and no time passes; only the
		/// conversation waits count the frame (AfterConversation). The session's scheduler is not
		/// moved this way: its clock is moved as the frame begins, and the driver calls Run.
		/// </summary>
		public void Advance(int piPitTicks, bool pbWorldRuns)
		{
			mOClock.BeginFrameTicks(piPitTicks, pbWorldRuns);
			Run(pbWorldRuns);
		}

		/// <summary>
		/// What is due at the clock's time runs: the timed actions, the conversation waits, the per-frame
		/// steps. pbWorldRuns is false while the game clock holds or a conversation is open NOW - then
		/// nothing runs, whatever time the frame was given when it began; only the conversation waits
		/// count the frame.
		/// </summary>
		public void Run(bool pbWorldRuns)
		{
			mlAdvanceStamp = mlNextOrder;

			if (!pbWorldRuns)
			{
				foreach (Waiting lOWait in mOAfterConversation)
				{
					if (lOWait.Order < mlAdvanceStamp)
						lOWait.Armed = true;
				}

				return;
			}

			fRunTimed();
			fRunAfterConversation();
			fRunPerFrame();
		}

		/// <summary>Drops everything pending - nothing the session started runs any more.</summary>
		public void Clear()
		{
			mOTimed.Clear();
			mOAfterConversation.Clear();
			mOPerFrame.Clear();
		}

		/// <summary>The due timed actions, earliest first, equal ticks in the order asked for. Each
		/// leaves the list before it runs, so an action that throws costs only itself.</summary>
		private void fRunTimed()
		{
			while (true)
			{
				int liBest = -1;

				for (int liAt = 0; liAt < mOTimed.Count; liAt++)
				{
					Timed lOEntry = mOTimed[liAt];

					if (lOEntry.Due > Now || lOEntry.Order >= mlAdvanceStamp)
						continue;

					if (liBest < 0 || lOEntry.Due < mOTimed[liBest].Due
						|| (lOEntry.Due == mOTimed[liBest].Due && lOEntry.Order < mOTimed[liBest].Order))
						liBest = liAt;
				}

				if (liBest < 0)
					return;

				Action lAction = mOTimed[liBest].Action;

				mOTimed.RemoveAt(liBest);
				lAction();
			}
		}

		private void fRunAfterConversation()
		{
			Waiting[] lOWaiting = mOAfterConversation.ToArray();

			foreach (Waiting lOWait in lOWaiting)
			{
				if (lOWait.Order >= mlAdvanceStamp)
					continue;

				if (!lOWait.Armed)
				{
					lOWait.Armed = true;
					continue;
				}

				mOAfterConversation.Remove(lOWait);
				lOWait.Action();
			}
		}

		private void fRunPerFrame()
		{
			Step[] lOSteps = mOPerFrame.ToArray();

			foreach (Step lOStep in lOSteps)
			{
				if (lOStep.Order < mlAdvanceStamp && !lOStep.Run())
					mOPerFrame.Remove(lOStep);
			}
		}
	}
}
