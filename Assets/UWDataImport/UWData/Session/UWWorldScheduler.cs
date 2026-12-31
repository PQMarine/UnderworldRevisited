#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE GAME'S OWN SEQUENCING: what the world has to do later -
    /// after a number of clock units, once a conversation is over, on every frame of a running
    /// sequence - without a coroutine and without Time.time. The respawn stays in the five-minute block, where its
    /// random draws keep their order.
    ///
    /// WHY: game logic must never depend on the frame rate. Everything here runs on the game's own clock, so 60 and 144
    /// frames a second give the same result, and the scheduler belongs to the session (UWGameSession.Schedule): a new game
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
    /// IT IS THE ORIGINAL'S GAME CLOCK: a frame gives it at most 0x40 ticks (MaxTicksPerAdvance - a quarter of a second,
    /// the same cap the creatures' clock has, so a long frame does not let the waits run ahead of the world), and an easy
    /// step or turn adds 0x40 (AddEasyStep; PLAYMOVE.C:304, uw2 :297).
    ///
    /// THE COUNTS ARE THE SESSION CLOCK'S (UWSessionClock): the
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
            public readonly long Due;

            public readonly long Order;

            public readonly Action Action;

            public Timed(long due, long order, Action action)
            {
                Due = due;
                Order = order;
                Action = action;
            }
        }

        private sealed class Waiting
        {
            public long Order;

            public bool Armed;

            public readonly Action Action;

            public Waiting(Action action)
            {
                Action = action;
            }
        }

        private sealed class Step
        {
            public long Order;

            public readonly Func<bool> Run;

            public Step(Func<bool> run)
            {
                Run = run;
            }
        }

        private readonly UWSessionClock _clock;

        /// <summary>A scheduler with a clock of its own, moved by Advance - a check's.</summary>
        public UWWorldScheduler()
            : this(null)
        {
        }

        /// <summary>A scheduler on clock, the session's: whoever begins the frames moves it, the scheduler runs what is
        /// due (Run).</summary>
        public UWWorldScheduler(UWSessionClock? clock)
        {
            _clock = clock ?? new UWSessionClock();
        }

        /// <summary>The clock the counts are read from.</summary>
        public UWSessionClock Clock => _clock;

        private readonly List<Timed> _timed = new List<Timed>();

        private readonly List<Waiting> _afterConversation = new List<Waiting>();

        private readonly List<Step> _perFrame = new List<Step>();

        /// <summary>Stamps every request, so that what is asked for during an advance waits for
        /// the next one.</summary>
        private long _nextOrder;

        /// <summary>The stamp at the start of the running advance.</summary>
        private long _advanceStamp;

        /// <summary>The most one frame gives the clock: 0x40 PIT ticks (check_physics caps its delta there; the creatures'
        /// clock has the same cap, UWCritterClock.Advance).</summary>
        public const int MaxTicksPerAdvance = UWSessionClock.MaxFrameTicks;

        /// <summary>What an easy step or turn adds to the game clock: 0x40 (player_simple_move: game_clock += 0x40).</summary>
        public const int EasyStepTicks = UWSessionClock.EasyStepTicks;

        /// <summary>The game clock, in PIT ticks: the running frames, each capped, and the easy steps (UWSessionClock.Now).</summary>
        public long Now => _clock.Now;

        /// <summary>The running frames' ticks alone, each capped - Now without the easy steps (see the class's text).</summary>
        public long RunTicks => _clock.RunTicks;

        /// <summary>An easy step or turn was made: the game clock goes on by 0x40. What falls due by it runs on the next
        /// advance.</summary>
        public void AddEasyStep()
        {
            _clock.AddEasyStep();
        }

        /// <summary>The game time in whole units (Now / TicksPerUnit).</summary>
        public long NowUnits => Now / TicksPerUnit;

        /// <summary>How many one-time actions are still waiting (timed and conversation waits).</summary>
        public int Pending => _timed.Count + _afterConversation.Count;

        /// <summary>How many per-frame steps are still running.</summary>
        public int RunningSteps => _perFrame.Count;

        /// <summary>Runs action once, units clock units from now (0: on the next advance).</summary>
        public void After(int units, Action action)
        {
            AfterTicks((long)Math.Max(0, units) * TicksPerUnit, action);
        }

        /// <summary>Runs action once, ticks PIT ticks from now - for a span that is no whole
        /// number of units.</summary>
        public void AfterTicks(long ticks, Action action)
        {
            _timed.Add(new Timed(Now + Math.Max(0L, ticks), _nextOrder++, action));
        }

        /// <summary>
        /// Runs action once no conversation is open any more. "NOT YET OPEN" IS HANDLED: the wait
        /// first lets one advance pass, running or not (the coroutine it replaces yielded one frame
        /// before it looked), so a conversation that opens only on the next frame is still waited
        /// for; one that never opens lets the action run on the running advance after that. An open
        /// conversation is no running advance, so the action comes on the first frame the world
        /// runs again - as the coroutine fired on the first frame it found the conversation closed.
        /// </summary>
        public void AfterConversation(Action action)
        {
            _afterConversation.Add(new Waiting(action) { Order = _nextOrder++ });
        }

        /// <summary>
        /// Calls step on every running advance - once a frame while the world runs - until it
        /// returns false. For a sequence whose picture moves every frame (the moongate flight,
        /// UWEndgameSequence); the step reads Now for its timing, so its rule steps stay on the
        /// clock.
        /// </summary>
        public void EveryAdvance(Func<bool> step)
        {
            _perFrame.Add(new Step(step) { Order = _nextOrder++ });
        }

        /// <summary>
        /// One frame of a scheduler with a clock of its own: pitTicks of game time passed, of which
        /// at most MaxTicksPerAdvance count, then what is due runs (Run). worldRuns is false while the
        /// game clock holds or a conversation is open - then nothing runs and no time passes; only the
        /// conversation waits count the frame (AfterConversation). The session's scheduler is not
        /// moved this way: its clock is moved as the frame begins, and the driver calls Run.
        /// </summary>
        public void Advance(int pitTicks, bool worldRuns)
        {
            _clock.BeginFrameTicks(pitTicks, worldRuns);
            Run(worldRuns);
        }

        /// <summary>
        /// What is due at the clock's time runs: the timed actions, the conversation waits, the per-frame
        /// steps. worldRuns is false while the game clock holds or a conversation is open NOW - then
        /// nothing runs, whatever time the frame was given when it began; only the conversation waits
        /// count the frame.
        /// </summary>
        public void Run(bool worldRuns)
        {
            _advanceStamp = _nextOrder;

            if (!worldRuns)
            {
                foreach (Waiting wait in _afterConversation)
                {
                    if (wait.Order < _advanceStamp)
                        wait.Armed = true;
                }

                return;
            }

            RunTimed();
            RunAfterConversation();
            RunPerFrame();
        }

        /// <summary>Drops everything pending - nothing the session started runs any more.</summary>
        public void Clear()
        {
            _timed.Clear();
            _afterConversation.Clear();
            _perFrame.Clear();
        }

        /// <summary>The due timed actions, earliest first, equal ticks in the order asked for. Each
        /// leaves the list before it runs, so an action that throws costs only itself.</summary>
        private void RunTimed()
        {
            while (true)
            {
                int best = -1;

                for (int at = 0; at < _timed.Count; at++)
                {
                    Timed entry = _timed[at];

                    if (entry.Due > Now || entry.Order >= _advanceStamp)
                        continue;

                    if (best < 0 || entry.Due < _timed[best].Due
                        || (entry.Due == _timed[best].Due && entry.Order < _timed[best].Order))
                        best = at;
                }

                if (best < 0)
                    return;

                Action action = _timed[best].Action;

                _timed.RemoveAt(best);
                action();
            }
        }

        private void RunAfterConversation()
        {
            Waiting[] waiting = _afterConversation.ToArray();

            foreach (Waiting wait in waiting)
            {
                if (wait.Order >= _advanceStamp)
                    continue;

                if (!wait.Armed)
                {
                    wait.Armed = true;
                    continue;
                }

                _afterConversation.Remove(wait);
                wait.Action();
            }
        }

        private void RunPerFrame()
        {
            Step[] steps = _perFrame.ToArray();

            foreach (Step step in steps)
            {
                if (step.Order < _advanceStamp && !step.Run())
                    _perFrame.Remove(step);
            }
        }
    }
}
