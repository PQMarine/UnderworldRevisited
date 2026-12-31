using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The world's sequencing on the game's own clock - the scheduler
    /// (order, pausing, the conversation wait, the per-frame steps, the player ticks), the trigger
    /// pacer (the same hit rate at 60 and 144 frames a second) and the launch into the void (the
    /// sequence's order, its Step timing in both modes, the guard against a second launch).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckWorldScheduler()
        {
            Check.Group("World scheduler (UWWorldScheduler: order, pausing, conversation wait, player ticks)");

            // ORDER: by due tick, equal ticks in the order asked for.
            UWWorldScheduler schedule = new UWWorldScheduler();
            List<string> ran = new List<string>();

            schedule.After(2, () => ran.Add("A"));
            schedule.After(1, () => ran.Add("B"));
            schedule.After(1, () => ran.Add("C"));
            schedule.AfterTicks(UWWorldScheduler.TicksPerUnit, () => ran.Add("D"));
            schedule.Advance(UWWorldScheduler.TicksPerUnit - 1, true);
            Check.Str("scheduler: nothing before its tick", string.Concat(ran), "");
            schedule.Advance(1, true);
            Check.Str("scheduler: equal ticks in the order asked for", string.Concat(ran), "BCD");
            schedule.Advance(3 * UWWorldScheduler.TicksPerUnit, true);
            Check.Str("scheduler: then the later one", string.Concat(ran), "BCDA");
            Check.Int("scheduler: the clock counts ticks", (int)schedule.Now, 4 * UWWorldScheduler.TicksPerUnit);
            Check.Int("scheduler: and units of 16", (int)schedule.NowUnits, 4);

            // One advance runs several due actions earliest first, even when asked for the other way.
            ran.Clear();
            schedule.After(3, () => ran.Add("late"));
            schedule.After(1, () => ran.Add("early"));
            schedule.Advance(10 * UWWorldScheduler.TicksPerUnit, true);
            Check.Str("scheduler: a long frame runs them earliest first", string.Join(",", ran), "early,late");

            // PAUSING: a held clock is no running frame - no time passes, nothing runs.
            ran.Clear();
            long before = schedule.Now;

            schedule.After(0, () => ran.Add("x"));
            schedule.Advance(500, false);
            Check.Bool("scheduler: a held frame runs nothing", ran.Count == 0, true);
            Check.Bool("scheduler: and passes no time", schedule.Now == before, true);
            schedule.Advance(0, true);
            Check.Str("scheduler: After(0) runs on the next running advance", string.Concat(ran), "x");

            // What an action asks for waits for a later advance, even After(0).
            ran.Clear();
            schedule.After(0, () =>
            {
                ran.Add("first");
                schedule.After(0, () => ran.Add("second"));
            });
            schedule.Advance(1, true);
            Check.Str("scheduler: asked for while running - not in the same advance", string.Join(",", ran), "first");
            schedule.Advance(1, true);
            Check.Str("scheduler: but on the next", string.Join(",", ran), "first,second");

            // AFTER THE CONVERSATION. Opened at once (the usual case: Begin is synchronous): the frames
            // it is open are no running advances; the action comes on the first running one.
            ran.Clear();
            schedule.AfterConversation(() => ran.Add("burial"));
            schedule.Advance(0, false);
            schedule.Advance(0, false);
            Check.Bool("conversation wait: nothing while it is open", ran.Count == 0, true);
            schedule.Advance(4, true);
            Check.Str("conversation wait: the first running frame after it", string.Concat(ran), "burial");

            // Not yet open: the first frame only arms the wait; a conversation opening on the next
            // frame is still waited for.
            ran.Clear();
            schedule.AfterConversation(() => ran.Add("burial"));
            schedule.Advance(4, true);
            Check.Bool("conversation wait: not on the frame it was asked for", ran.Count == 0, true);
            schedule.Advance(0, false);
            schedule.Advance(0, false);
            Check.Bool("conversation wait: a conversation opened a frame later holds it", ran.Count == 0, true);
            schedule.Advance(4, true);
            Check.Str("conversation wait: then it runs", string.Concat(ran), "burial");

            // Never opened: it runs on the second running frame, as the coroutine looked after one.
            ran.Clear();
            schedule.AfterConversation(() => ran.Add("burial"));
            schedule.Advance(4, true);
            schedule.Advance(4, true);
            Check.Str("conversation wait: without a conversation one frame later", string.Concat(ran), "burial");
            Check.Int("scheduler: nothing left pending", schedule.Pending, 0);

            // PER-FRAME STEPS: every running advance, held frames skipped, until the Step says stop.
            int calls = 0;

            schedule.EveryAdvance(() => ++calls < 3);
            schedule.Advance(0, true);
            schedule.Advance(0, false);
            schedule.Advance(1, true);
            Check.Int("per-frame step: running frames only, a 0-tick frame included", calls, 2);
            schedule.Advance(1, true);
            schedule.Advance(1, true);
            Check.Int("per-frame step: stops when it returns false", calls, 3);
            Check.Int("per-frame step: and is gone", schedule.RunningSteps, 0);

            schedule.After(1, () => ran.Add("dropped"));
            schedule.Clear();
            schedule.Advance(100, true);
            Check.Bool("scheduler: Clear drops everything", schedule.Pending == 0 && !ran.Contains("dropped"), true);

            // THE GAME CLOCK'S PATTERN (the original's check_physics): a frame
            // gives at most 0x40 ticks, an easy Step adds 0x40, and the running ticks leave the steps out.
            UWWorldScheduler game = new UWWorldScheduler();
            List<string> due = new List<string>();

            game.Advance(200, true);
            Check.Int("game clock: a long frame counts 0x40 ticks", (int)game.Now, 0x40);
            game.Advance(0x40, true);
            game.Advance(0x41, true);
            Check.Int("game clock: 0x40 whole, 0x41 capped", (int)game.Now, 0xC0);
            Check.Int("game clock: the running ticks the same so far", (int)game.RunTicks, 0xC0);

            game.AfterTicks(0x40, () => due.Add("due"));
            game.AddEasyStep();
            Check.Int("game clock: an easy step adds 0x40", (int)game.Now, 0x100);
            Check.Int("game clock: but not to the running ticks", (int)game.RunTicks, 0xC0);
            Check.Bool("game clock: what the step makes due waits for the next advance", due.Count == 0, true);
            game.Advance(0, true);
            Check.Str("game clock: and runs there", string.Concat(due), "due");
            game.Advance(500, false);
            Check.Bool("game clock: a held frame moves neither", game.Now == 0x100 && game.RunTicks == 0xC0, true);

            // The creatures' clock has the same cap and the same Step: over the same frames and steps the two move alike.
            UWWorldScheduler beside = new UWWorldScheduler();
            UWCritterClock creatures = new UWCritterClock();
            long creaturesStart = creatures.Clock;

            foreach (int frameTicks in new[] { 5, 300, 64, 17, 0, 65, 1 })
            {
                creatures.Advance(frameTicks, false);
                beside.Advance(frameTicks, true);
            }

            for (int step = 0; step < 3; step++)
            {
                creatures.AdvanceFixedStep(false);
                beside.AddEasyStep();
            }

            Check.Int("game clock: the creatures' clock moved by the same ticks", (int)(creatures.Clock - creaturesStart), (int)beside.Now);
            Check.Int("game clock: 5 + 64 + 64 + 17 + 64 + 1 and three steps", (int)beside.Now, 215 + (3 * 0x40));

            // One per session.
            UWGameSession first = new UWGameSession(UWGameProfiles.Uw1, 1);
            UWGameSession second = new UWGameSession(UWGameProfiles.Uw1, 1);

            Check.Bool("scheduler: each session has its own", !ReferenceEquals(first.Schedule, second.Schedule)
                && !ReferenceEquals(first.Endgame, second.Endgame), true);
        }

        /// <summary>
        /// The session's clock - the one conversion of the frame's seconds
        /// into whole ticks, the raw timer, the game clock with its cap and the easy Step, the running ticks, the frame
        /// that began held or in a conversation, and the session's scheduler reading it.
        /// </summary>
        private static void CheckSessionClock()
        {
            Check.Group("Session clock (UWSessionClock: one conversion a frame, the raw timer, the game clock, the running ticks)");

            // THE CONVERSION: whole fine ticks (256 to a tick), the fraction carried to the next frame.
            double rest = 0.0;

            Check.Int("conversion: a 60th of a second is 1092 fine ticks, 4 ticks and 68", UWSessionClock.FineTicksOf(1.0 / 60.0, ref rest), 1092);
            Check.Near("conversion: ... and four fifteenths of a fine tick carried", rest, 4.0 / 15.0, 1e-7);
            Check.Int("conversion: no time, no ticks", UWSessionClock.FineTicksOf(0.0, ref rest), 0);
            Check.Int("conversion: nor for a time running backwards", UWSessionClock.FineTicksOf(-1.0, ref rest), 0);
            Check.Int("conversion: nor for no number", UWSessionClock.FineTicksOf(double.NaN, ref rest), 0);
            Check.Near("conversion: the carried fraction stays", rest, 4.0 / 15.0, 1e-7);
            Check.Int("conversion: a broken measure counts an hour at most", UWSessionClock.FineTicksOf(1e12, ref rest),
                UWSessionClock.MaxRawFrameTicks * UWSessionClock.FineTicksPerTick);

            // THE FINE TICKS: the frame's game time in 256ths, the whole ticks every 256 of them.
            foreach (double frameRate in new[] { 30.0, 60.0, 144.0 })
            {
                UWSessionClock fine = new UWSessionClock();
                int least = int.MaxValue;
                int most = 0;
                bool wholeFollow = true;

                for (int frame = 0; frame < (int)(frameRate * 10.0); frame++)
                {
                    fine.BeginFrame(1.0 / frameRate, false, false);
                    least = Math.Min(least, fine.FrameFineTicks);
                    most = Math.Max(most, fine.FrameFineTicks);
                    wholeFollow &= fine.RunTicks == fine.RunFineTicks / UWSessionClock.FineTicksPerTick;
                }

                Check.Bool("fine ticks at " + frameRate + " frames a second: every frame within one of the next (" + least + " to " + most
                    + "), the whole ticks are every 256 of them", most - least <= 1 && wholeFollow && fine.RunFineTicks >= 655359, true);
            }

            UWSessionClock fineFrames = new UWSessionClock();

            fineFrames.BeginFrame(1.0, false, false);
            Check.Int("fine ticks: a whole second gives the frame a quarter", fineFrames.FrameFineTicks, 0x40 * 256);
            fineFrames.BeginFrame(0.125, true, false);
            Check.Int("fine ticks: a frame begun held has none", fineFrames.FrameFineTicks, 0);
            fineFrames.BeginFrameTicks(5, true);
            Check.Int("fine ticks: whole ticks handed in are 256 each", fineFrames.FrameFineTicks, 5 * 256);
            fineFrames.AddEasyStep();
            Check.Bool("fine ticks: an easy step is no frame's time", fineFrames.RunFineTicks == (0x40 + 5) * 256L, true);

            // WHAT ENDS BY RULE ON THE CLOCK: an animation's length in ticks.
            Check.Int("animation: a length of 2 lasts three steps of 0x40", UWExplosionRules.LengthToPitTicks(2), 192);
            Check.Near("animation: ... the same as its seconds", UWExplosionRules.LengthToPitTicks(4) / 256.0,
                UWExplosionRules.LengthToSeconds(4), 1e-9);

            // SO MANY TIMES A SECOND ON THE CLOCK (Step E1e, UWRatePacer): the second game's noise calls and the swimming
            // view's roll, twenty a second at any frame rate.
            foreach (int fps in new[] { 30, 60, 144 })
            {
                UWRatePacer callPacer = new UWRatePacer(20);
                UWRatePacer rollPacer = new UWRatePacer(20);
                int calls = 0;
                int rolls = 0;
                int mostAFrame = 0;

                for (int frame = 0; frame < fps; frame++)
                {
                    int fine = (int)(((frame + 1L) * 65536 / fps) - ((long)frame * 65536 / fps));
                    int now = callPacer.Take(fine, 4);

                    calls += now;
                    mostAFrame = Math.Max(mostAFrame, now);

                    if (rollPacer.Due(fine))
                        rolls++;
                }

                Check.Str("pacer: a second at " + fps + " frames a second - calls, rolls (the first at once)", calls + " " + rolls,
                    fps >= 20 ? "20 21" : "20 20");
                Check.Bool("pacer: ... no frame with more than one call above twenty frames a second", fps < 20 || mostAFrame == 1, true);
            }

            UWRatePacer longPacer = new UWRatePacer(20);

            Check.Int("pacer: a quarter of a second holds five calls, four are made", longPacer.Take(16384, 4), 4);
            Check.Int("pacer: ... and the fifth is dropped", longPacer.Take(0, 4), 0);
            Check.Int("pacer: a held frame makes none", longPacer.Take(0, 4), 0);

            UWRatePacer longRoll = new UWRatePacer(20);

            Check.Str("pacer: a roll is due at once, after a long frame the next frame's too, then not",
                longRoll.Due(65536) + " " + longRoll.Due(0) + " " + longRoll.Due(0), "True True False");
            longRoll.Reset();
            Check.Bool("pacer: from the start again a roll is due", longRoll.Due(0), true);

            Check.Str("the weapon's steps in ticks: the first game's frame and draw, the second game's step",
                UWWeaponSwing.FramePitTicks + " " + UWWeaponSwing.DrawPitTicks + " " + UWClassicLayoutUw2.Weapon.StepPitTicks, "32 128 32");

            // THE SAME COUNTS AT ANY FRAME RATE: ten seconds of running frames.
            long at30 = SessionClockAfter(30.0, 10.0).Now;
            long at60 = SessionClockAfter(60.0, 10.0).Now;
            long at144 = SessionClockAfter(144.0, 10.0).Now;

            Check.Bool("frame rate: ten seconds are 2560 ticks at 30, 60 and 144 frames a second (" + at30 + ", " + at60 + ", "
                + at144 + ")", Math.Abs(at30 - 2560) <= 1 && Math.Abs(at60 - 2560) <= 1 && Math.Abs(at144 - 2560) <= 1, true);

            UWSessionClock slow = SessionClockAfter(2.0, 10.0);

            Check.Int("frame rate: at two frames a second the game clock gets a quarter of a second a frame", (int)slow.Now,
                20 * UWSessionClock.MaxFrameTicks);
            Check.Int("frame rate: ... the raw timer all of it", (int)slow.Raw, 2560);

            // ONE FRAME: the raw ticks, the game time, the three counts.
            UWSessionClock clock = new UWSessionClock();

            clock.BeginFrame(0.125, false, false);
            Check.Str("frame: an eighth of a second running - raw, game time, runs; Raw, Now, RunTicks",
                clock.FrameRawTicks + " " + clock.FrameTicks + " " + clock.FrameRuns + "; " + clock.Raw + " " + clock.Now + " "
                + clock.RunTicks, "32 32 True; 32 32 32");
            clock.BeginFrame(1.0, false, false);
            Check.Str("frame: a whole second - the game clock takes 0x40, the raw timer all",
                clock.FrameRawTicks + " " + clock.FrameTicks + "; " + clock.Raw + " " + clock.Now + " " + clock.RunTicks,
                "256 64; 288 96 96");
            clock.BeginFrame(0.125, true, false);
            Check.Str("frame: begun held - no game time, the raw timer goes on",
                clock.FrameRawTicks + " " + clock.FrameTicks + " " + clock.FrameRuns + "; " + clock.Raw + " " + clock.Now + " "
                + clock.RunTicks, "32 0 False; 320 96 96");
            clock.BeginFrame(0.125, false, true);
            Check.Str("frame: begun in a conversation - the same",
                clock.FrameTicks + " " + clock.FrameRuns + "; " + clock.Raw + " " + clock.Now + " " + clock.RunTicks,
                "0 False; 352 96 96");
            clock.AddEasyStep();
            Check.Str("easy step: 0x40 on the game clock alone, no frame's time",
                clock.FrameTicks + "; " + clock.Raw + " " + clock.Now + " " + clock.RunTicks, "0; 352 160 96");

            // THE SESSION'S SCHEDULER READS THE SESSION'S CLOCK and only runs what is due.
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw1, 1);
            List<string> ran = new List<string>();

            Check.Bool("session: the scheduler's clock is the session's", ReferenceEquals(session.Schedule.Clock, session.Clock), true);
            Check.Int("session: a new session's clock stands at 0", (int)(session.Clock.Now + session.Clock.Raw), 0);

            session.Schedule.AfterTicks(16, () => ran.Add("timed"));
            session.Clock.BeginFrameTicks(16, true);
            Check.Int("session: the frame's start moves the scheduler's time", (int)session.Schedule.Now, 16);
            Check.Bool("session: ... and runs nothing yet", ran.Count == 0, true);
            session.Schedule.Run(false);
            Check.Bool("session: nothing runs while a conversation is open now, whatever time the frame has", ran.Count == 0, true);
            Check.Int("session: ... and Run gives no time", (int)session.Schedule.Now, 16);
            session.Schedule.Run(true);
            Check.Str("session: the next run brings what was due", string.Concat(ran), "timed");

            ran.Clear();
            session.Schedule.AfterConversation(() => ran.Add("after"));
            session.Clock.BeginFrameTicks(4, true);
            session.Schedule.Run(false);
            session.Clock.BeginFrameTicks(4, false);
            session.Schedule.Run(false);
            Check.Bool("session: a conversation wait holds through the frame the talk opened in", ran.Count == 0, true);
            session.Clock.BeginFrameTicks(4, true);
            session.Schedule.Run(true);
            Check.Str("session: ... and runs on the first frame after it", string.Concat(ran), "after");

            session.Schedule.AddEasyStep();
            Check.Int("session: the scheduler's easy step is the clock's", (int)(session.Clock.Now - session.Clock.RunTicks),
                UWSessionClock.EasyStepTicks);

            // A READER OF THE RUNNING TIME LOSES NO FRAME (UWRunTicksReader): the second game's vitals must see the
            // frame they were made in, and its ticks must reach the saved game time.
            UWSessionClock late = new UWSessionClock();
            UWRunTicksReader reader = new UWRunTicksReader();

            late.BeginFrameTicks(4, true);
            late.BeginFrameTicks(5, true);
            Check.Str("reader: the first take brings the frame it was not there for", reader.Take(late) + " " + reader.CaughtUp, "9 4");
            Check.Int("reader: a second take in the same frame brings nothing", reader.Take(late), 0);
            late.BeginFrameTicks(6, true);
            Check.Str("reader: a frame it runs in is the frame's own time", reader.Take(late) + " " + reader.CaughtUp, "6 4");
            late.BeginFrameTicks(7, false);
            Check.Int("reader: a held frame brings nothing", reader.Take(late), 0);
            late.AddEasyStep();
            Check.Int("reader: an easy step is not a frame's time", reader.Take(late), 0);
            late.BeginFrameTicks(1000, true);
            Check.Int("reader: a long frame is the clock's cap", reader.Take(late), UWSessionClock.MaxFrameTicks);
            late.BeginFrameTicks(3, true);
            late.BeginFrameTicks(7, false);
            Check.Str("reader: a running frame it missed arrives in a held one", reader.Take(late) + " " + reader.CaughtUp, "3 7");
            Check.Bool("reader: all in all it took what the clock's frames ran", late.RunTicks == 9 + 6 + UWSessionClock.MaxFrameTicks + 3, true);

            UWSessionClock other = new UWSessionClock();

            other.BeginFrameTicks(2, true);
            Check.Int("reader: another clock is read from its start", reader.Take(other), 2);
            Check.Int("reader: no clock, no time", reader.Take(null), 0);

            // THE CREATURES' CLOCK FED THE FRAME'S TICKS moves as the game clock does, a held stretch and long frames included.
            UWSessionClock shared = new UWSessionClock();
            UWCritterClock creatures = new UWCritterClock();
            double[] frames = { 1.0 / 60.0, 1.0 / 60.0, 0.5, 1.0 / 144.0, 0.25, 0.26, 1.0 / 30.0 };

            for (int round = 0; round < 40; round++)
            {
                bool held = round >= 10 && round < 14;

                foreach (double seconds in frames)
                {
                    shared.BeginFrame(seconds, held, false);
                    creatures.Advance(shared.FrameTicks, false);
                }

                if (round % 8 == 3)
                {
                    shared.AddEasyStep();
                    creatures.AdvanceFixedStep(false);
                }
            }

            Check.Bool("creatures: their clock fed the frame's ticks moved as the game clock (" + shared.Now + " ticks)",
                creatures.Clock == shared.Now && shared.Now > 0 && shared.Raw > shared.Now, true);
        }

        /// <summary>
        /// The player tick's count in PIT ticks of the session clock - the
        /// two games' lengths, the rest kept, the same ticks at any frame rate, none while held, and the first game's
        /// start of a scene from the program's timer.
        /// </summary>
        private static void CheckPlayerTick()
        {
            Check.Group("Player tick (UWPlayerTickCounter: the session clock's ticks in, whole player ticks out)");

            Check.Int("lengths: the first game's tick is 21 seconds, 5376 ticks", UWPlayerTick.PitTicks, 5376);
            Check.Int("lengths: the second game's is 20 seconds, 5120 ticks", UWPlayerVariantUw2.TickPitTicks, 5120);

            UWPlayerTickCounter counter = new UWPlayerTickCounter(UWPlayerTick.PitTicks);

            Check.Int("count: one tick short of the length brings none", counter.Advance(5375), 0);
            Check.Int("count: ... and they are collected", counter.Collected, 5375);
            Check.Int("count: the last one brings the player tick", counter.Advance(1), 1);
            Check.Int("count: ... and nothing is left", counter.Collected, 0);
            Check.Int("count: a frame's 0x40 more are kept", counter.Advance(0x40) + counter.Collected, 0x40);
            Check.Int("count: two lengths at once are two player ticks", counter.Advance(2 * 5376), 2);
            Check.Int("count: ... and the rest stays", counter.Collected, 0x40);
            Check.Int("count: no ticks, no player tick", counter.Advance(0), 0);
            Check.Int("count: nor for a negative number", counter.Advance(-5), 0);
            Check.Bool("count: all that was handed in is told (" + counter.Fed + ")", counter.Fed == 5375 + 1 + 0x40 + (2 * 5376), true);
            Check.Int("count: a length of zero never ticks", new UWPlayerTickCounter(0).Advance(100000), 0);

            // THE START OF A SCENE: at most one length, so the next frame brings one tick at once and no more.
            counter.Preload(1000);
            Check.Int("preload: the time since the last tick counts on", counter.Collected, 1000);
            counter.Preload(1000000);
            Check.Int("preload: at most one length", counter.Collected, 5376);
            Check.Int("preload: ... which the next ticks turn into one player tick", counter.Advance(4), 1);
            Check.Int("preload: ... keeping their own", counter.Collected, 4);
            counter.Preload(-7);
            Check.Int("preload: never less than nothing", counter.Collected, 0);

            // THE SAME AT ANY FRAME RATE: 64 seconds of running frames are three ticks of either game.
            foreach (double fps in new[] { 30.0, 60.0, 144.0 })
            {
                UWSessionClock clock = new UWSessionClock();
                UWPlayerTickCounter firstCounter = new UWPlayerTickCounter(UWPlayerTick.PitTicks);
                UWPlayerTickCounter secondCounter = new UWPlayerTickCounter(UWPlayerVariantUw2.TickPitTicks);
                int first = 0;
                int second = 0;
                int frames = (int)Math.Round(fps * 64.0);

                for (int frame = 0; frame < frames; frame++)
                {
                    clock.BeginFrame(1.0 / fps, false, false);
                    first += firstCounter.Advance(clock.FrameTicks);
                    second += secondCounter.Advance(clock.FrameTicks);
                }

                Check.Bool("frame rate " + fps + ": 64 seconds are three ticks of either game, the count is the clock's",
                    first == 3 && second == 3 && firstCounter.Fed == clock.RunTicks && secondCounter.Fed == clock.RunTicks, true);
            }

            // HELD OR TALKING: the frame has no game time, the count stands; an easy Step is no frame's time either.
            UWSessionClock held = new UWSessionClock();
            UWPlayerTickCounter stands = new UWPlayerTickCounter(UWPlayerVariantUw2.TickPitTicks);
            int whileHeld = 0;

            for (int frame = 0; frame < 6000; frame++)
            {
                held.BeginFrame(1.0 / 60.0, frame % 2 == 0, frame % 2 == 1);
                held.AddEasyStep();
                whileHeld += stands.Advance(held.FrameTicks);
            }

            Check.Bool("held: 100 seconds held or in a conversation bring no player tick, whatever the easy steps add",
                whileHeld == 0 && stands.Collected == 0 && held.Raw > 25000 && held.Now == 6000L * UWSessionClock.EasyStepTicks, true);

            // THE FIRST GAME'S FIRST FRAME OF A SCENE (UWCharacter): the program's timer since the last player tick.
            UWProgramRun run = new UWProgramRun();

            run.TimerTicks = 60 * UWPlayerTick.PitTicksPerSecond;

            UWPlayerTickCounter fromMenu = new UWPlayerTickCounter(UWPlayerTick.PitTicks);

            fromMenu.Preload(run.TimerTicks - run.LastPlayerTickTimer);
            Check.Int("scene start: a minute in the main menu, and the first frame's ticks bring the tick at once", fromMenu.Advance(4), 1);

            run.LastPlayerTickTimer = run.TimerTicks;
            run.TimerTicks += 5 * UWPlayerTick.PitTicksPerSecond;

            UWPlayerTickCounter restored = new UWPlayerTickCounter(UWPlayerTick.PitTicks);

            restored.Preload(run.TimerTicks - run.LastPlayerTickTimer);
            Check.Int("scene start: restored five seconds after a tick, the count goes on from there", restored.Collected, 5 * 256);
            Check.Int("scene start: ... and sixteen seconds more bring the next", restored.Advance(16 * 256), 1);
        }

        /// <summary>
        /// The saved game time (PLAYER.DAT 0xCE) runs with the session
        /// clock - every frame's ticks and an easy Step's 0x40, nothing from the player tick - and a save keeps it to the
        /// unit.
        /// </summary>
        private void CheckSavedTime()
        {
            Check.Group("Saved game time (runs with the session clock; the player tick adds nothing; a save keeps it to the unit)");

            UWPlayerVitals vitals = new UWPlayerVitals(new FakeVitalsHost(), Session);

            vitals.Initialise(null, UWPlayerVitals.StartValues.Default);
            Check.Int("start: without a save the clock stands at 0", vitals.ClockValue, 0);

            // THIRTY SECONDS OF PLAY at 60 frames a second with an easy Step every 100 frames: the saved time is the game
            // clock at every moment, and the one player tick in it moves nothing.
            UWSessionClock clock = new UWSessionClock();
            UWPlayerTickCounter counter = new UWPlayerTickCounter(UWPlayerTick.PitTicks);
            int playerTicks = 0;
            int steps = 0;
            bool always = true;

            for (int frame = 0; frame < 1800; frame++)
            {
                // Every tenth second of it held or in a conversation: no game time.
                bool held = frame / 60 % 10 == 9;

                clock.BeginFrame(1.0 / 60.0, held, false);
                vitals.AdvanceClock(clock.FrameTicks);

                for (int tick = counter.Advance(clock.FrameTicks); tick > 0; tick--)
                {
                    int before = vitals.ClockValue;

                    vitals.RunGameTick(0);
                    playerTicks++;
                    always &= vitals.ClockValue == before;
                }

                if (frame % 100 == 0 && !held)
                {
                    clock.AddEasyStep();
                    vitals.ReportEasyMovementStep();
                    steps++;
                }

                always &= vitals.ClockValue == clock.Now;
            }

            Check.Bool("play: thirty seconds with " + steps + " easy steps and " + playerTicks + " player tick - the saved time is the game clock in every frame ("
                + vitals.ClockValue + ")", always && playerTicks == 1 && steps > 10
                && clock.Now == clock.RunTicks + ((long)steps * UWSessionClock.EasyStepTicks) && clock.Raw > clock.RunTicks, true);

            int at = vitals.ClockValue;

            vitals.AdvanceClock(0);
            vitals.AdvanceClock(-40);
            Check.Int("advance: no ticks and a negative number move nothing", vitals.ClockValue, at);
            vitals.RunGameTick(0);
            Check.Int("advance: a player tick moves nothing", vitals.ClockValue, at);
            vitals.ReportEasyMovementStep();
            Check.Int("advance: an easy step is 0x40", vitals.ClockValue - at, 0x40);

            // THE LUMPS beside the clock stay: the sleep's hours, the repair's minutes, a conversation's set.
            at = vitals.ClockValue;
            vitals.AdvanceClockHours(2);
            vitals.AdvanceClockMinutes(3);
            Check.Int("lumps: two hours of sleep and three minutes at the anvil", vitals.ClockValue - at,
                (2 * UWGameClock.UnitsPerHour) + (3 * UWGameClock.UnitsPerMinute));
            vitals.Record.GameClock = 123456789;
            Check.Int("lumps: a clock set in the record is the vitals'", vitals.ClockValue, 123456789);

            // THE SAVE keeps the clock to the unit - no rounding to a tick's length.
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "UWSelfCheck-savedtime-" + Guid.NewGuid().ToString("N"));

            try
            {
                System.IO.Directory.CreateDirectory(folder);

                UWPlayerRecordUw1 made = UWPlayerRecordUw1.NewCharacter(new UWNewCharacter(Session.Rules)
                {
                    Name = "Selfcheck", Strength = 20, Dexterity = 20, Intelligence = 20, MaxVitality = 34, MaxMana = 18
                });
                int newClock = made.GameClock;
                int odd = newClock + (3 * UWPlayerTick.PitTicks) + 1234 + 0x40;

                made.GameClock = odd;
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, UWSaveCodec.PlayerFileName), made.ToBytes());

                Check.Bool("save: a new character's clock (" + newClock + ") moved on by an odd amount comes back to the unit",
                    newClock == 0x10B3000 && UWPlayerRecordUw1.Load(folder).GameClock == odd, true);
            }
            finally
            {
                try
                {
                    System.IO.Directory.Delete(folder, true);
                }
                catch (System.IO.IOException)
                {
                }
            }
        }

        /// <summary>A clock after seconds of running frames at fps.</summary>
        private static UWSessionClock SessionClockAfter(double fps, double seconds)
        {
            UWSessionClock clock = new UWSessionClock();
            int frames = (int)Math.Round(fps * seconds);

            for (int frame = 0; frame < frames; frame++)
                clock.BeginFrame(1.0 / fps, false, false);

            return clock;
        }

        private static void CheckTriggerPacer()
        {
            Check.Group("Trigger pacer (UWTriggerPacer: once per clock unit, the same rate at any frame rate)");

            Check.Int("pacer: the spacing is one unit, 16 PIT ticks (16/256 s)", UWTriggerPacer.SpacingTicks, 16);
            Check.Bool("pacer: not again within the unit", UWTriggerPacer.IsSpaced(0, 15), false);
            Check.Bool("pacer: again in the next unit", UWTriggerPacer.IsSpaced(0, 16), true);
            Check.Bool("pacer: the unit, not 16 ticks since", UWTriggerPacer.IsSpaced(15, 16), true);
            Check.Bool("pacer: within the later unit", UWTriggerPacer.IsSpaced(16, 31), false);
            Check.Bool("pacer: a clock that started afresh", UWTriggerPacer.IsSpaced(100, 5), true);

            // THE HIT RATE: a mover standing in a damage trigger's reach for ten seconds, the trigger
            // queued every frame. Frames feed the clock as UWCritterDriver does (whole PIT ticks of
            // the frame time, the rest carried).
            int firings60 = PacedFirings(60.0, 10.0);
            int firings144 = PacedFirings(144.0, 10.0);
            int firings30 = PacedFirings(30.0, 10.0);

            Check.Int("pacer: 60 fps fire 16 a second", firings60, 160);
            Check.Int("pacer: 144 fps the same", firings144, 160);
            Check.Int("pacer: 30 fps the same", firings30, 160);
            Check.Int("pacer: below 16 fps once a frame", PacedFirings(10.0, 10.0), 100);

            // Keys: the trigger by reference and the mover.
            UWTriggerPacer pacer = new UWTriggerPacer(2);
            object trigger = new object();
            object other = new object();

            pacer.MarkFired(trigger, 5, 0);
            Check.Bool("pacer: the same mover waits", pacer.IsReady(trigger, 5, 8), false);
            Check.Bool("pacer: another mover does not", pacer.IsReady(trigger, 6, 8), true);
            Check.Bool("pacer: another trigger does not", pacer.IsReady(other, 5, 8), true);

            pacer.MarkFired(other, 5, 0);
            pacer.MarkFired(other, 6, 0);
            pacer.BeginBatch();
            Check.Int("pacer: a batch forgets above its limit", pacer.Count, 0);
        }

        /// <summary>How often a trigger queued every frame fires in seconds at fps.</summary>
        private static int PacedFirings(double fps, double seconds)
        {
            UWWorldScheduler clock = new UWWorldScheduler();
            UWTriggerPacer pacer = new UWTriggerPacer(64);
            object trigger = new object();
            double remainder = 0.0;
            int frames = (int)Math.Round(fps * seconds);
            int fired = 0;

            for (int frame = 0; frame < frames; frame++)
            {
                if (pacer.IsReady(trigger, 1, clock.Now))
                {
                    pacer.MarkFired(trigger, 1, clock.Now);
                    fired++;
                }

                remainder += UWPlayerTick.PitTicksPerSecond / fps;

                int ticks = (int)Math.Floor(remainder + 1e-9);

                remainder -= ticks;
                clock.Advance(ticks, true);
            }

            return fired;
        }

        private void CheckEndgameSequence()
        {
            Check.Group("Endgame sequence (UWEndgameSequence, UWMoongateFlight: the launch into the void)");

            // THE ORDER at the start, then the journey and the last message. The rending sound is
            // the impact's, not the launch's, because the victory check starts it.
            int savedCounter = Session.Quests.Get(UWEndgameRules.TalismanQuestFlag);

            Session.Quests.Set(UWEndgameRules.TalismanQuestFlag, 0);

            UWWorldScheduler schedule = new UWWorldScheduler();
            UWEndgameSequence sequence = new UWEndgameSequence();
            LoggingEndgame host = new LoggingEndgame(_context) { Clock = schedule };
            IUWBlackPort blackBefore = host.World.Session.Ports.Black;

            // No black can be shown: the journey at once after the flight.
            host.World.Session.Ports.Black = new BlackPicture { CannotShow = true };

            // The volcano's centre with the gate the launch puts there (the fake world only logs the spawn).
            int centre = host.World.Session.Rules.Story.Volcano.Centre;
            int gateAt = centre * UWWorldScale.TilesPerAxis + centre;

            host.World.Level = new UWLevel(0) { TileData = new UWTile[UWLevArkLayout.TileCount] };
            host.World.Level.TileData[gateAt] = new UWTile(gateAt, 0, new ushort[64]);
            host.World.Level.TileData[gateAt].ObjectsInTile.Add(new UWObject(UWObjectMechanics.MoongateObjectId));

            Check.Bool("launch: starts", sequence.Launch(host.World, host.Port, schedule), true);
            Check.Str("launch: at the start", string.Join("; ", host.Log),
                "spawn 15A 32/32 2C0 PutDown; general 280; camera");
            Check.Int("launch: the counter stays 0 during the flight", Session.Quests.Get(UWEndgameRules.TalismanQuestFlag), 0);
            Check.Int("launch: step 0 shown at once", host.Port.Poses.Count, 1);
            Check.Bool("launch: running", sequence.IsLaunching, true);
            Check.Bool("launch: a second one while it runs does nothing",
                sequence.Launch(host.World, host.Port, schedule), false);

            // The launch's own frame, then 60 fps: the flight takes 64 Step lengths of game time.
            long start = -1;
            int frames = 0;
            double remainder = 0.0;

            while (sequence.IsLaunching && frames < 10000)
            {
                remainder += UWPlayerTick.PitTicksPerSecond / 60.0;

                int ticks = (int)Math.Floor(remainder);

                remainder -= ticks;
                schedule.Advance(ticks, true);

                if (start < 0)
                    start = schedule.Now;

                frames++;

                // A menu in between: the flight stands.
                if (frames == 20)
                {
                    int shown = host.Port.Poses.Count;

                    schedule.Advance(0, false);
                    schedule.Advance(0, false);
                    Check.Int("launch: a held clock holds the flight", host.Port.Poses.Count, shown);
                }
            }

            double seconds = (host.TravelledAt - start) / (double)UWPlayerTick.PitTicksPerSecond;

            Check.Near("launch: 64 steps of 1/15 s on the game clock", seconds, 64.0 / 15.0, 1.0 / 60.0);
            Check.Int("launch: every step shown once at 60 fps", host.Port.Poses.Count, UWMoongateFlight.Steps);
            Check.Str("launch: then the camera ends, the gate taken out, the journey, the last message (E10f D57)",
                string.Join("; ", host.Log.GetRange(3, host.Log.Count - 3)), "end camera; remove 346; travel 8 27/23; general 281");
            Check.Int("launch: the counter 0xFF after the journey (check_victory)", Session.Quests.Get(UWEndgameRules.TalismanQuestFlag),
                UWEndgameRules.TalismansAfterVictory);
            Check.Bool("launch: no victory check due at 0xFF", Session.EndgameRules.AllTalismansGone(), false);

            // THE TALISMANS IN THE VOLCANO count down; the last one only brings the counter to 0,
            // which the victory check watches (mob_to_static, check_victory).
            int left;

            Session.Quests.Set(UWEndgameRules.TalismanQuestFlag, 2);
            Check.Str("talisman: one of two burns", Session.EndgameRules.DropTalismanInLava(310, UWEndgameRules.VolcanoLevelIndex,
                32, 32, true, true, out left).ToString(), "Flame");
            Check.Int("talisman: ... one left", left, 1);
            Check.Bool("talisman: ... no victory yet", Session.EndgameRules.AllTalismansGone(), false);
            Check.Str("talisman: the last one", Session.EndgameRules.DropTalismanInLava(10, UWEndgameRules.VolcanoLevelIndex,
                33, 31, true, true, out left).ToString(), "Last");
            Check.Int("talisman: ... the counter at 0", Session.Quests.Get(UWEndgameRules.TalismanQuestFlag), 0);
            Check.Bool("talisman: ... the victory check is due", Session.EndgameRules.AllTalismansGone(), true);
            Check.Str("talisman: one more at 0 wraps to 0xFF, a flame", Session.EndgameRules.DropTalismanInLava(54,
                UWEndgameRules.VolcanoLevelIndex, 32, 32, true, true, out left).ToString(), "Flame");
            Check.Int("talisman: ... the counter 0xFF", Session.Quests.Get(UWEndgameRules.TalismanQuestFlag), 0xFF);
            Session.Quests.Set(UWEndgameRules.TalismanQuestFlag, 0);
            Check.Bool("launch: no longer running", sequence.IsLaunching, false);
            Check.Int("launch: its step is gone", schedule.RunningSteps, 0);

            // STEP LENGTH 0: one Step per running frame, the launch's own frame showing Step 0.
            UWWorldScheduler frameScheduler = new UWWorldScheduler();
            UWEndgameSequence perFrame = new UWEndgameSequence();
            LoggingEndgame frameHost = new LoggingEndgame(_context) { Clock = frameScheduler };
            int advances = 0;

            frameHost.Port.StepSeconds = 0f;
            perFrame.Launch(frameHost.World, frameHost.Port, frameScheduler);

            while (perFrame.IsLaunching && advances < 1000)
            {
                frameScheduler.Advance(1, true);
                advances++;
            }

            Check.Int("per frame: the journey on the 65th advance (frames 0 to 63 show the steps)", advances, UWMoongateFlight.Steps + 1);
            Check.Int("per frame: every step once", frameHost.Port.Poses.Count, UWMoongateFlight.Steps);

            // Without a camera the flight still takes its time.
            UWWorldScheduler blind = new UWWorldScheduler();
            UWEndgameSequence blindSequence = new UWEndgameSequence();
            LoggingEndgame blindHost = new LoggingEndgame(_context) { Clock = blind };

            blindHost.Port.HasCamera = false;
            blindHost.Port.StepSeconds = 0.1f;
            blindSequence.Launch(blindHost.World, blindHost.Port, blind);
            blind.Advance(0, true);

            for (int tick = 0; tick < 1637 && blindSequence.IsLaunching; tick++)
                blind.Advance(1, true);

            Check.Bool("no camera: still flying after 6.39 s", blindSequence.IsLaunching, true);
            blind.Advance(2, true);
            Check.Bool("no camera: arrives at 6.4 s", blindSequence.IsLaunching, false);
            Check.Int("no camera: no pose and no camera end", blindHost.Port.Poses.Count, 0);
            Check.Bool("no camera: still the journey", blindHost.Log.Contains("travel 8 27/23"), true);

            // THE BLACK AFTER THE FLIGHT is the session's: the journey at its middle.
            UWWorldScheduler dark = new UWWorldScheduler();
            UWEndgameSequence darkSequence = new UWEndgameSequence();
            LoggingEndgame darkHost = new LoggingEndgame(_context) { Clock = dark };
            UWSessionBlack black = darkHost.World.Session.Black;

            darkHost.World.Session.Ports.Black = new BlackPicture();
            darkSequence.Launch(darkHost.World, null, dark);

            for (int tick = 0; tick < 2000 && !black.IsBlinking; tick++)
                dark.Advance(1, true);

            string atBlack = black.IsBlinking + " " + darkSequence.IsLaunching;

            for (int frame = 0; frame < 1000 && darkSequence.IsLaunching; frame++)
                black.Step(UWSessionBlack.MaxStep);

            Check.Str("launch: without a port the flight ends in the session's black, the journey at its middle",
                atBlack + " | " + darkSequence.IsLaunching + " " + darkHost.Log.Contains("travel 8 27/23"), "True True | False True");
            black.Drop();
            host.World.Session.Ports.Black = blackBefore;

            // THE FLIGHT'S POSES: Step 0 at the start, the path shrinking to the gate.
            UWMoongateFlight flight = UWMoongateFlight.From(new UWVector3(32 * 64f + 256f, 40f, 32 * 64f), 270f, 32, 32);
            UWMoongateFlight.Pose first = flight.PoseAt(0);
            UWMoongateFlight.Pose last = flight.PoseAt(UWMoongateFlight.Steps - 1);

            Check.Near("flight: step 0 at the camera (x)", first.Position.X, 32 * 64f + 256f, 0.01);
            Check.Near("flight: step 0 at the camera (z)", first.Position.Z, 32 * 64f, 0.01);
            Check.Near("flight: looking at the gate (east of it, so west)", first.Yaw, 270.0, 0.01);
            Check.Near("flight: no roll at step 0", first.Roll, 0.0, 0.0001);
            Check.Near("flight: the last step a 64th of the way out", Math.Sqrt(Math.Pow(last.Position.X - 32 * 64f, 2)
                + Math.Pow(last.Position.Z - 32 * 64f, 2)), 256.0 / 64.0, 0.01);
            Check.Near("flight: sinking two fine units a step", last.Position.Y, 40.0 - (63 * 0.5), 0.001);
            Check.Near("flight: rolling 0x800 a step", flight.PoseAt(1).Roll, 11.25, 0.0001);
            Check.Near("flight: circling 0xCCB a step", flight.PoseAt(1).Yaw - first.Yaw, 0xCCB * 360.0 / 65536.0, 0.001);
            Check.Int("flight: step at 1/15 s after 17 ticks", UWMoongateFlight.StepAt(host.Port.StepSeconds, 17, 0), 0);
            Check.Int("flight: and after 18", UWMoongateFlight.StepAt(host.Port.StepSeconds, 18, 0), 1);
            Check.Int("flight: step length 0 counts frames", UWMoongateFlight.StepAt(0f, 5000, 7), 7);

            Session.Quests.Set(UWEndgameRules.TalismanQuestFlag, savedCounter);
        }
    }
}
