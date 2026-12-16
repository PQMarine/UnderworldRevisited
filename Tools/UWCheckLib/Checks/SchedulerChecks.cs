using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Cleanup step 3.4 (2026-10-17): the world's sequencing on the game's own clock - the scheduler
    /// (order, pausing, the conversation wait, the per-frame steps, the player ticks), the trigger
    /// pacer (the same hit rate at 60 and 144 frames a second) and the launch into the void (the
    /// sequence's order, its step timing in both modes, the guard against a second launch).
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckWorldScheduler()
        {
            Check.Group("World scheduler (UWWorldScheduler: order, pausing, conversation wait, player ticks)");

            // ORDER: by due tick, equal ticks in the order asked for.
            UWWorldScheduler lOSchedule = new UWWorldScheduler();
            List<string> lsRan = new List<string>();

            lOSchedule.After(2, () => lsRan.Add("A"));
            lOSchedule.After(1, () => lsRan.Add("B"));
            lOSchedule.After(1, () => lsRan.Add("C"));
            lOSchedule.AfterTicks(UWWorldScheduler.TicksPerUnit, () => lsRan.Add("D"));
            lOSchedule.Advance(UWWorldScheduler.TicksPerUnit - 1, true);
            Check.Str("scheduler: nothing before its tick", string.Concat(lsRan), "");
            lOSchedule.Advance(1, true);
            Check.Str("scheduler: equal ticks in the order asked for", string.Concat(lsRan), "BCD");
            lOSchedule.Advance(3 * UWWorldScheduler.TicksPerUnit, true);
            Check.Str("scheduler: then the later one", string.Concat(lsRan), "BCDA");
            Check.Int("scheduler: the clock counts ticks", (int)lOSchedule.Now, 4 * UWWorldScheduler.TicksPerUnit);
            Check.Int("scheduler: and units of 16", (int)lOSchedule.NowUnits, 4);

            // One advance runs several due actions earliest first, even when asked for the other way.
            lsRan.Clear();
            lOSchedule.After(3, () => lsRan.Add("late"));
            lOSchedule.After(1, () => lsRan.Add("early"));
            lOSchedule.Advance(10 * UWWorldScheduler.TicksPerUnit, true);
            Check.Str("scheduler: a long frame runs them earliest first", string.Join(",", lsRan), "early,late");

            // PAUSING: a held clock is no running frame - no time passes, nothing runs.
            lsRan.Clear();
            long llBefore = lOSchedule.Now;

            lOSchedule.After(0, () => lsRan.Add("x"));
            lOSchedule.Advance(500, false);
            Check.Bool("scheduler: a held frame runs nothing", lsRan.Count == 0, true);
            Check.Bool("scheduler: and passes no time", lOSchedule.Now == llBefore, true);
            lOSchedule.Advance(0, true);
            Check.Str("scheduler: After(0) runs on the next running advance", string.Concat(lsRan), "x");

            // What an action asks for waits for a later advance, even After(0).
            lsRan.Clear();
            lOSchedule.After(0, () =>
            {
                lsRan.Add("first");
                lOSchedule.After(0, () => lsRan.Add("second"));
            });
            lOSchedule.Advance(1, true);
            Check.Str("scheduler: asked for while running - not in the same advance", string.Join(",", lsRan), "first");
            lOSchedule.Advance(1, true);
            Check.Str("scheduler: but on the next", string.Join(",", lsRan), "first,second");

            // AFTER THE CONVERSATION. Opened at once (the usual case: Begin is synchronous): the frames
            // it is open are no running advances; the action comes on the first running one.
            lsRan.Clear();
            lOSchedule.AfterConversation(() => lsRan.Add("burial"));
            lOSchedule.Advance(0, false);
            lOSchedule.Advance(0, false);
            Check.Bool("conversation wait: nothing while it is open", lsRan.Count == 0, true);
            lOSchedule.Advance(4, true);
            Check.Str("conversation wait: the first running frame after it", string.Concat(lsRan), "burial");

            // Not yet open: the first frame only arms the wait; a conversation opening on the next
            // frame is still waited for.
            lsRan.Clear();
            lOSchedule.AfterConversation(() => lsRan.Add("burial"));
            lOSchedule.Advance(4, true);
            Check.Bool("conversation wait: not on the frame it was asked for", lsRan.Count == 0, true);
            lOSchedule.Advance(0, false);
            lOSchedule.Advance(0, false);
            Check.Bool("conversation wait: a conversation opened a frame later holds it", lsRan.Count == 0, true);
            lOSchedule.Advance(4, true);
            Check.Str("conversation wait: then it runs", string.Concat(lsRan), "burial");

            // Never opened: it runs on the second running frame, as the coroutine looked after one.
            lsRan.Clear();
            lOSchedule.AfterConversation(() => lsRan.Add("burial"));
            lOSchedule.Advance(4, true);
            lOSchedule.Advance(4, true);
            Check.Str("conversation wait: without a conversation one frame later", string.Concat(lsRan), "burial");
            Check.Int("scheduler: nothing left pending", lOSchedule.Pending, 0);

            // PER-FRAME STEPS: every running advance, held frames skipped, until the step says stop.
            int liCalls = 0;

            lOSchedule.EveryAdvance(() => ++liCalls < 3);
            lOSchedule.Advance(0, true);
            lOSchedule.Advance(0, false);
            lOSchedule.Advance(1, true);
            Check.Int("per-frame step: running frames only, a 0-tick frame included", liCalls, 2);
            lOSchedule.Advance(1, true);
            lOSchedule.Advance(1, true);
            Check.Int("per-frame step: stops when it returns false", liCalls, 3);
            Check.Int("per-frame step: and is gone", lOSchedule.RunningSteps, 0);

            lOSchedule.After(1, () => lsRan.Add("dropped"));
            lOSchedule.Clear();
            lOSchedule.Advance(100, true);
            Check.Bool("scheduler: Clear drops everything", lOSchedule.Pending == 0 && !lsRan.Contains("dropped"), true);

            // THE GAME CLOCK'S PATTERN (cleanup plan 2 decision D20, 2026-12-04; the original's check_physics): a frame
            // gives at most 0x40 ticks, an easy step adds 0x40, and the running ticks leave the steps out.
            UWWorldScheduler lOGame = new UWWorldScheduler();
            List<string> lsDue = new List<string>();

            lOGame.Advance(200, true);
            Check.Int("game clock: a long frame counts 0x40 ticks", (int)lOGame.Now, 0x40);
            lOGame.Advance(0x40, true);
            lOGame.Advance(0x41, true);
            Check.Int("game clock: 0x40 whole, 0x41 capped", (int)lOGame.Now, 0xC0);
            Check.Int("game clock: the running ticks the same so far", (int)lOGame.RunTicks, 0xC0);

            lOGame.AfterTicks(0x40, () => lsDue.Add("due"));
            lOGame.AddEasyStep();
            Check.Int("game clock: an easy step adds 0x40", (int)lOGame.Now, 0x100);
            Check.Int("game clock: but not to the running ticks", (int)lOGame.RunTicks, 0xC0);
            Check.Bool("game clock: what the step makes due waits for the next advance", lsDue.Count == 0, true);
            lOGame.Advance(0, true);
            Check.Str("game clock: and runs there", string.Concat(lsDue), "due");
            lOGame.Advance(500, false);
            Check.Bool("game clock: a held frame moves neither", lOGame.Now == 0x100 && lOGame.RunTicks == 0xC0, true);

            // The creatures' clock has the same cap and the same step: over the same frames and steps the two move alike.
            UWWorldScheduler lOBeside = new UWWorldScheduler();
            UWCritterClock lOCreatures = new UWCritterClock();
            long llCreaturesStart = lOCreatures.Clock;

            foreach (int liFrameTicks in new[] { 5, 300, 64, 17, 0, 65, 1 })
            {
                lOCreatures.Advance(liFrameTicks, false);
                lOBeside.Advance(liFrameTicks, true);
            }

            for (int liStep = 0; liStep < 3; liStep++)
            {
                lOCreatures.AdvanceFixedStep(false);
                lOBeside.AddEasyStep();
            }

            Check.Int("game clock: the creatures' clock moved by the same ticks", (int)(lOCreatures.Clock - llCreaturesStart), (int)lOBeside.Now);
            Check.Int("game clock: 5 + 64 + 64 + 17 + 64 + 1 and three steps", (int)lOBeside.Now, 215 + (3 * 0x40));

            // One per session.
            UWGameSession lOFirst = new UWGameSession(UWGameProfiles.Uw1, 1);
            UWGameSession lOSecond = new UWGameSession(UWGameProfiles.Uw1, 1);

            Check.Bool("scheduler: each session has its own", !ReferenceEquals(lOFirst.Schedule, lOSecond.Schedule)
                && !ReferenceEquals(lOFirst.Endgame, lOSecond.Endgame), true);
        }

        /// <summary>
        /// Cleanup plan 2, phase E step E1a (2026-12-04): the session's clock - the one conversion of the frame's seconds
        /// into whole ticks, the raw timer, the game clock with its cap and the easy step, the running ticks, the frame
        /// that began held or in a conversation, and the session's scheduler reading it.
        /// </summary>
        private static void fCheckSessionClock()
        {
            Check.Group("Session clock (UWSessionClock: one conversion a frame, the raw timer, the game clock, the running ticks)");

            // THE CONVERSION: whole fine ticks (256 to a tick), the fraction carried to the next frame.
            double ldRest = 0.0;

            Check.Int("conversion: a 60th of a second is 1092 fine ticks, 4 ticks and 68", UWSessionClock.FineTicksOf(1.0 / 60.0, ref ldRest), 1092);
            Check.Near("conversion: ... and four fifteenths of a fine tick carried", ldRest, 4.0 / 15.0, 1e-7);
            Check.Int("conversion: no time, no ticks", UWSessionClock.FineTicksOf(0.0, ref ldRest), 0);
            Check.Int("conversion: nor for a time running backwards", UWSessionClock.FineTicksOf(-1.0, ref ldRest), 0);
            Check.Int("conversion: nor for no number", UWSessionClock.FineTicksOf(double.NaN, ref ldRest), 0);
            Check.Near("conversion: the carried fraction stays", ldRest, 4.0 / 15.0, 1e-7);
            Check.Int("conversion: a broken measure counts an hour at most", UWSessionClock.FineTicksOf(1e12, ref ldRest),
                UWSessionClock.MaxRawFrameTicks * UWSessionClock.FineTicksPerTick);

            // THE FINE TICKS (step E1d): the frame's game time in 256ths, the whole ticks every 256 of them.
            foreach (double ldFps in new[] { 30.0, 60.0, 144.0 })
            {
                UWSessionClock lOFine = new UWSessionClock();
                int liLeast = int.MaxValue;
                int liMost = 0;
                bool lbWholeFollow = true;

                for (int liFrame = 0; liFrame < (int)(ldFps * 10.0); liFrame++)
                {
                    lOFine.BeginFrame(1.0 / ldFps, false, false);
                    liLeast = Math.Min(liLeast, lOFine.FrameFineTicks);
                    liMost = Math.Max(liMost, lOFine.FrameFineTicks);
                    lbWholeFollow &= lOFine.RunTicks == lOFine.RunFineTicks / UWSessionClock.FineTicksPerTick;
                }

                Check.Bool("fine ticks at " + ldFps + " frames a second: every frame within one of the next (" + liLeast + " to " + liMost
                    + "), the whole ticks are every 256 of them", liMost - liLeast <= 1 && lbWholeFollow && lOFine.RunFineTicks >= 655359, true);
            }

            UWSessionClock lOFineFrames = new UWSessionClock();

            lOFineFrames.BeginFrame(1.0, false, false);
            Check.Int("fine ticks: a whole second gives the frame a quarter", lOFineFrames.FrameFineTicks, 0x40 * 256);
            lOFineFrames.BeginFrame(0.125, true, false);
            Check.Int("fine ticks: a frame begun held has none", lOFineFrames.FrameFineTicks, 0);
            lOFineFrames.BeginFrameTicks(5, true);
            Check.Int("fine ticks: whole ticks handed in are 256 each", lOFineFrames.FrameFineTicks, 5 * 256);
            lOFineFrames.AddEasyStep();
            Check.Bool("fine ticks: an easy step is no frame's time", lOFineFrames.RunFineTicks == (0x40 + 5) * 256L, true);

            // WHAT ENDS BY RULE ON THE CLOCK (step E1d): an animation's length in ticks.
            Check.Int("animation: a length of 2 lasts three steps of 0x40", UWExplosionRules.LengthToPitTicks(2), 192);
            Check.Near("animation: ... the same as its seconds", UWExplosionRules.LengthToPitTicks(4) / 256.0,
                UWExplosionRules.LengthToSeconds(4), 1e-9);

            // SO MANY TIMES A SECOND ON THE CLOCK (step E1e, UWRatePacer): the second game's noise calls and the swimming
            // view's roll, twenty a second at any frame rate.
            foreach (int liFps in new[] { 30, 60, 144 })
            {
                UWRatePacer lOCalls = new UWRatePacer(20);
                UWRatePacer lORolls = new UWRatePacer(20);
                int liCalls = 0;
                int liRolls = 0;
                int liMostAFrame = 0;

                for (int liFrame = 0; liFrame < liFps; liFrame++)
                {
                    int liFine = (int)(((liFrame + 1L) * 65536 / liFps) - ((long)liFrame * 65536 / liFps));
                    int liNow = lOCalls.Take(liFine, 4);

                    liCalls += liNow;
                    liMostAFrame = Math.Max(liMostAFrame, liNow);

                    if (lORolls.Due(liFine))
                        liRolls++;
                }

                Check.Str("pacer: a second at " + liFps + " frames a second - calls, rolls (the first at once)", liCalls + " " + liRolls,
                    liFps >= 20 ? "20 21" : "20 20");
                Check.Bool("pacer: ... no frame with more than one call above twenty frames a second", liFps < 20 || liMostAFrame == 1, true);
            }

            UWRatePacer lOLong = new UWRatePacer(20);

            Check.Int("pacer: a quarter of a second holds five calls, four are made", lOLong.Take(16384, 4), 4);
            Check.Int("pacer: ... and the fifth is dropped", lOLong.Take(0, 4), 0);
            Check.Int("pacer: a held frame makes none", lOLong.Take(0, 4), 0);

            UWRatePacer lOLongRoll = new UWRatePacer(20);

            Check.Str("pacer: a roll is due at once, after a long frame the next frame's too, then not",
                lOLongRoll.Due(65536) + " " + lOLongRoll.Due(0) + " " + lOLongRoll.Due(0), "True True False");
            lOLongRoll.Reset();
            Check.Bool("pacer: from the start again a roll is due", lOLongRoll.Due(0), true);

            Check.Str("the weapon's steps in ticks: the first game's frame and draw, the second game's step",
                UWWeaponSwing.FramePitTicks + " " + UWWeaponSwing.DrawPitTicks + " " + UWClassicLayoutUw2.Weapon.StepPitTicks, "32 128 32");

            // THE SAME COUNTS AT ANY FRAME RATE: ten seconds of running frames.
            long llAt30 = fSessionClockAfter(30.0, 10.0).Now;
            long llAt60 = fSessionClockAfter(60.0, 10.0).Now;
            long llAt144 = fSessionClockAfter(144.0, 10.0).Now;

            Check.Bool("frame rate: ten seconds are 2560 ticks at 30, 60 and 144 frames a second (" + llAt30 + ", " + llAt60 + ", "
                + llAt144 + ")", Math.Abs(llAt30 - 2560) <= 1 && Math.Abs(llAt60 - 2560) <= 1 && Math.Abs(llAt144 - 2560) <= 1, true);

            UWSessionClock lOSlow = fSessionClockAfter(2.0, 10.0);

            Check.Int("frame rate: at two frames a second the game clock gets a quarter of a second a frame", (int)lOSlow.Now,
                20 * UWSessionClock.MaxFrameTicks);
            Check.Int("frame rate: ... the raw timer all of it", (int)lOSlow.Raw, 2560);

            // ONE FRAME: the raw ticks, the game time, the three counts.
            UWSessionClock lOClock = new UWSessionClock();

            lOClock.BeginFrame(0.125, false, false);
            Check.Str("frame: an eighth of a second running - raw, game time, runs; Raw, Now, RunTicks",
                lOClock.FrameRawTicks + " " + lOClock.FrameTicks + " " + lOClock.FrameRuns + "; " + lOClock.Raw + " " + lOClock.Now + " "
                + lOClock.RunTicks, "32 32 True; 32 32 32");
            lOClock.BeginFrame(1.0, false, false);
            Check.Str("frame: a whole second - the game clock takes 0x40, the raw timer all",
                lOClock.FrameRawTicks + " " + lOClock.FrameTicks + "; " + lOClock.Raw + " " + lOClock.Now + " " + lOClock.RunTicks,
                "256 64; 288 96 96");
            lOClock.BeginFrame(0.125, true, false);
            Check.Str("frame: begun held - no game time, the raw timer goes on",
                lOClock.FrameRawTicks + " " + lOClock.FrameTicks + " " + lOClock.FrameRuns + "; " + lOClock.Raw + " " + lOClock.Now + " "
                + lOClock.RunTicks, "32 0 False; 320 96 96");
            lOClock.BeginFrame(0.125, false, true);
            Check.Str("frame: begun in a conversation - the same",
                lOClock.FrameTicks + " " + lOClock.FrameRuns + "; " + lOClock.Raw + " " + lOClock.Now + " " + lOClock.RunTicks,
                "0 False; 352 96 96");
            lOClock.AddEasyStep();
            Check.Str("easy step: 0x40 on the game clock alone, no frame's time",
                lOClock.FrameTicks + "; " + lOClock.Raw + " " + lOClock.Now + " " + lOClock.RunTicks, "0; 352 160 96");

            // THE SESSION'S SCHEDULER READS THE SESSION'S CLOCK and only runs what is due.
            UWGameSession lOSession = new UWGameSession(UWGameProfiles.Uw1, 1);
            List<string> lsRan = new List<string>();

            Check.Bool("session: the scheduler's clock is the session's", ReferenceEquals(lOSession.Schedule.Clock, lOSession.Clock), true);
            Check.Int("session: a new session's clock stands at 0", (int)(lOSession.Clock.Now + lOSession.Clock.Raw), 0);

            lOSession.Schedule.AfterTicks(16, () => lsRan.Add("timed"));
            lOSession.Clock.BeginFrameTicks(16, true);
            Check.Int("session: the frame's start moves the scheduler's time", (int)lOSession.Schedule.Now, 16);
            Check.Bool("session: ... and runs nothing yet", lsRan.Count == 0, true);
            lOSession.Schedule.Run(false);
            Check.Bool("session: nothing runs while a conversation is open now, whatever time the frame has", lsRan.Count == 0, true);
            Check.Int("session: ... and Run gives no time", (int)lOSession.Schedule.Now, 16);
            lOSession.Schedule.Run(true);
            Check.Str("session: the next run brings what was due", string.Concat(lsRan), "timed");

            lsRan.Clear();
            lOSession.Schedule.AfterConversation(() => lsRan.Add("after"));
            lOSession.Clock.BeginFrameTicks(4, true);
            lOSession.Schedule.Run(false);
            lOSession.Clock.BeginFrameTicks(4, false);
            lOSession.Schedule.Run(false);
            Check.Bool("session: a conversation wait holds through the frame the talk opened in", lsRan.Count == 0, true);
            lOSession.Clock.BeginFrameTicks(4, true);
            lOSession.Schedule.Run(true);
            Check.Str("session: ... and runs on the first frame after it", string.Concat(lsRan), "after");

            lOSession.Schedule.AddEasyStep();
            Check.Int("session: the scheduler's easy step is the clock's", (int)(lOSession.Clock.Now - lOSession.Clock.RunTicks),
                UWSessionClock.EasyStepTicks);

            // A READER OF THE RUNNING TIME LOSES NO FRAME (UWRunTicksReader, 2026-12-04): the second game's vitals missed
            // the frame they were made in, and its ticks never reached the saved game time.
            UWSessionClock lOLate = new UWSessionClock();
            UWRunTicksReader lOReader = new UWRunTicksReader();

            lOLate.BeginFrameTicks(4, true);
            lOLate.BeginFrameTicks(5, true);
            Check.Str("reader: the first take brings the frame it was not there for", lOReader.Take(lOLate) + " " + lOReader.CaughtUp, "9 4");
            Check.Int("reader: a second take in the same frame brings nothing", lOReader.Take(lOLate), 0);
            lOLate.BeginFrameTicks(6, true);
            Check.Str("reader: a frame it runs in is the frame's own time", lOReader.Take(lOLate) + " " + lOReader.CaughtUp, "6 4");
            lOLate.BeginFrameTicks(7, false);
            Check.Int("reader: a held frame brings nothing", lOReader.Take(lOLate), 0);
            lOLate.AddEasyStep();
            Check.Int("reader: an easy step is not a frame's time", lOReader.Take(lOLate), 0);
            lOLate.BeginFrameTicks(1000, true);
            Check.Int("reader: a long frame is the clock's cap", lOReader.Take(lOLate), UWSessionClock.MaxFrameTicks);
            lOLate.BeginFrameTicks(3, true);
            lOLate.BeginFrameTicks(7, false);
            Check.Str("reader: a running frame it missed arrives in a held one", lOReader.Take(lOLate) + " " + lOReader.CaughtUp, "3 7");
            Check.Bool("reader: all in all it took what the clock's frames ran", lOLate.RunTicks == 9 + 6 + UWSessionClock.MaxFrameTicks + 3, true);

            UWSessionClock lOOther = new UWSessionClock();

            lOOther.BeginFrameTicks(2, true);
            Check.Int("reader: another clock is read from its start", lOReader.Take(lOOther), 2);
            Check.Int("reader: no clock, no time", lOReader.Take(null), 0);

            // THE CREATURES' CLOCK FED THE FRAME'S TICKS moves as the game clock does, a held stretch and long frames included.
            UWSessionClock lOShared = new UWSessionClock();
            UWCritterClock lOCreatures = new UWCritterClock();
            double[] ldFrames = { 1.0 / 60.0, 1.0 / 60.0, 0.5, 1.0 / 144.0, 0.25, 0.26, 1.0 / 30.0 };

            for (int liRound = 0; liRound < 40; liRound++)
            {
                bool lbHeld = liRound >= 10 && liRound < 14;

                foreach (double ldSeconds in ldFrames)
                {
                    lOShared.BeginFrame(ldSeconds, lbHeld, false);
                    lOCreatures.Advance(lOShared.FrameTicks, false);
                }

                if (liRound % 8 == 3)
                {
                    lOShared.AddEasyStep();
                    lOCreatures.AdvanceFixedStep(false);
                }
            }

            Check.Bool("creatures: their clock fed the frame's ticks moved as the game clock (" + lOShared.Now + " ticks)",
                lOCreatures.Clock == lOShared.Now && lOShared.Now > 0 && lOShared.Raw > lOShared.Now, true);
        }

        /// <summary>
        /// Cleanup plan 2, phase E step E1b (2026-12-04): the player tick's count in PIT ticks of the session clock - the
        /// two games' lengths, the rest kept, the same ticks at any frame rate, none while held, and the first game's
        /// start of a scene from the program's timer.
        /// </summary>
        private static void fCheckPlayerTick()
        {
            Check.Group("Player tick (UWPlayerTickCounter: the session clock's ticks in, whole player ticks out)");

            Check.Int("lengths: the first game's tick is 21 seconds, 5376 ticks", UWPlayerTick.PitTicks, 5376);
            Check.Int("lengths: the second game's is 20 seconds, 5120 ticks", UWPlayerVariantUw2.TickPitTicks, 5120);

            UWPlayerTickCounter lOCounter = new UWPlayerTickCounter(UWPlayerTick.PitTicks);

            Check.Int("count: one tick short of the length brings none", lOCounter.Advance(5375), 0);
            Check.Int("count: ... and they are collected", lOCounter.Collected, 5375);
            Check.Int("count: the last one brings the player tick", lOCounter.Advance(1), 1);
            Check.Int("count: ... and nothing is left", lOCounter.Collected, 0);
            Check.Int("count: a frame's 0x40 more are kept", lOCounter.Advance(0x40) + lOCounter.Collected, 0x40);
            Check.Int("count: two lengths at once are two player ticks", lOCounter.Advance(2 * 5376), 2);
            Check.Int("count: ... and the rest stays", lOCounter.Collected, 0x40);
            Check.Int("count: no ticks, no player tick", lOCounter.Advance(0), 0);
            Check.Int("count: nor for a negative number", lOCounter.Advance(-5), 0);
            Check.Bool("count: all that was handed in is told (" + lOCounter.Fed + ")", lOCounter.Fed == 5375 + 1 + 0x40 + (2 * 5376), true);
            Check.Int("count: a length of zero never ticks", new UWPlayerTickCounter(0).Advance(100000), 0);

            // THE START OF A SCENE: at most one length, so the next frame brings one tick at once and no more.
            lOCounter.Preload(1000);
            Check.Int("preload: the time since the last tick counts on", lOCounter.Collected, 1000);
            lOCounter.Preload(1000000);
            Check.Int("preload: at most one length", lOCounter.Collected, 5376);
            Check.Int("preload: ... which the next ticks turn into one player tick", lOCounter.Advance(4), 1);
            Check.Int("preload: ... keeping their own", lOCounter.Collected, 4);
            lOCounter.Preload(-7);
            Check.Int("preload: never less than nothing", lOCounter.Collected, 0);

            // THE SAME AT ANY FRAME RATE: 64 seconds of running frames are three ticks of either game.
            foreach (double ldFps in new[] { 30.0, 60.0, 144.0 })
            {
                UWSessionClock lOClock = new UWSessionClock();
                UWPlayerTickCounter lOFirst = new UWPlayerTickCounter(UWPlayerTick.PitTicks);
                UWPlayerTickCounter lOSecond = new UWPlayerTickCounter(UWPlayerVariantUw2.TickPitTicks);
                int liFirst = 0;
                int liSecond = 0;
                int liFrames = (int)Math.Round(ldFps * 64.0);

                for (int liFrame = 0; liFrame < liFrames; liFrame++)
                {
                    lOClock.BeginFrame(1.0 / ldFps, false, false);
                    liFirst += lOFirst.Advance(lOClock.FrameTicks);
                    liSecond += lOSecond.Advance(lOClock.FrameTicks);
                }

                Check.Bool("frame rate " + ldFps + ": 64 seconds are three ticks of either game, the count is the clock's",
                    liFirst == 3 && liSecond == 3 && lOFirst.Fed == lOClock.RunTicks && lOSecond.Fed == lOClock.RunTicks, true);
            }

            // HELD OR TALKING: the frame has no game time, the count stands; an easy step is no frame's time either.
            UWSessionClock lOHeld = new UWSessionClock();
            UWPlayerTickCounter lOStands = new UWPlayerTickCounter(UWPlayerVariantUw2.TickPitTicks);
            int liWhileHeld = 0;

            for (int liFrame = 0; liFrame < 6000; liFrame++)
            {
                lOHeld.BeginFrame(1.0 / 60.0, liFrame % 2 == 0, liFrame % 2 == 1);
                lOHeld.AddEasyStep();
                liWhileHeld += lOStands.Advance(lOHeld.FrameTicks);
            }

            Check.Bool("held: 100 seconds held or in a conversation bring no player tick, whatever the easy steps add",
                liWhileHeld == 0 && lOStands.Collected == 0 && lOHeld.Raw > 25000 && lOHeld.Now == 6000L * UWSessionClock.EasyStepTicks, true);

            // THE FIRST GAME'S FIRST FRAME OF A SCENE (UWCharacter): the program's timer since the last player tick.
            UWProgramRun lORun = new UWProgramRun();

            lORun.TimerTicks = 60 * UWPlayerTick.PitTicksPerSecond;

            UWPlayerTickCounter lOFromMenu = new UWPlayerTickCounter(UWPlayerTick.PitTicks);

            lOFromMenu.Preload(lORun.TimerTicks - lORun.LastPlayerTickTimer);
            Check.Int("scene start: a minute in the main menu, and the first frame's ticks bring the tick at once", lOFromMenu.Advance(4), 1);

            lORun.LastPlayerTickTimer = lORun.TimerTicks;
            lORun.TimerTicks += 5 * UWPlayerTick.PitTicksPerSecond;

            UWPlayerTickCounter lORestored = new UWPlayerTickCounter(UWPlayerTick.PitTicks);

            lORestored.Preload(lORun.TimerTicks - lORun.LastPlayerTickTimer);
            Check.Int("scene start: restored five seconds after a tick, the count goes on from there", lORestored.Collected, 5 * 256);
            Check.Int("scene start: ... and sixteen seconds more bring the next", lORestored.Advance(16 * 256), 1);
        }

        /// <summary>
        /// Cleanup plan 2, phase E step E1c (2026-12-04): the saved game time (PLAYER.DAT 0xCE) runs with the session
        /// clock - every frame's ticks and an easy step's 0x40, nothing from the player tick - and a save keeps it to the
        /// unit.
        /// </summary>
        private static void fCheckSavedTime()
        {
            Check.Group("Saved game time (runs with the session clock; the player tick adds nothing; a save keeps it to the unit)");

            UWPlayerVitals lOVitals = new UWPlayerVitals(new FakeVitalsHost());

            lOVitals.Initialise(null, UWPlayerVitals.StartValues.Default);
            Check.Int("start: without a save the clock stands at 0", lOVitals.ClockValue, 0);

            // THIRTY SECONDS OF PLAY at 60 frames a second with an easy step every 100 frames: the saved time is the game
            // clock at every moment, and the one player tick in it moves nothing.
            UWSessionClock lOClock = new UWSessionClock();
            UWPlayerTickCounter lOCounter = new UWPlayerTickCounter(UWPlayerTick.PitTicks);
            int liPlayerTicks = 0;
            int liSteps = 0;
            bool lbAlways = true;

            for (int liFrame = 0; liFrame < 1800; liFrame++)
            {
                // Every tenth second of it held or in a conversation: no game time.
                bool lbHeld = liFrame / 60 % 10 == 9;

                lOClock.BeginFrame(1.0 / 60.0, lbHeld, false);
                lOVitals.AdvanceClock(lOClock.FrameTicks);

                for (int liTick = lOCounter.Advance(lOClock.FrameTicks); liTick > 0; liTick--)
                {
                    int liBefore = lOVitals.ClockValue;

                    lOVitals.RunGameTick(0);
                    liPlayerTicks++;
                    lbAlways &= lOVitals.ClockValue == liBefore;
                }

                if (liFrame % 100 == 0 && !lbHeld)
                {
                    lOClock.AddEasyStep();
                    lOVitals.ReportEasyMovementStep();
                    liSteps++;
                }

                lbAlways &= lOVitals.ClockValue == lOClock.Now;
            }

            Check.Bool("play: thirty seconds with " + liSteps + " easy steps and " + liPlayerTicks + " player tick - the saved time is the game clock in every frame ("
                + lOVitals.ClockValue + ")", lbAlways && liPlayerTicks == 1 && liSteps > 10
                && lOClock.Now == lOClock.RunTicks + ((long)liSteps * UWSessionClock.EasyStepTicks) && lOClock.Raw > lOClock.RunTicks, true);

            int liAt = lOVitals.ClockValue;

            lOVitals.AdvanceClock(0);
            lOVitals.AdvanceClock(-40);
            Check.Int("advance: no ticks and a negative number move nothing", lOVitals.ClockValue, liAt);
            lOVitals.RunGameTick(0);
            Check.Int("advance: a player tick moves nothing", lOVitals.ClockValue, liAt);
            lOVitals.ReportEasyMovementStep();
            Check.Int("advance: an easy step is 0x40", lOVitals.ClockValue - liAt, 0x40);

            // THE LUMPS beside the clock stay: the sleep's hours, the repair's minutes, a conversation's set.
            liAt = lOVitals.ClockValue;
            lOVitals.AdvanceClockHours(2);
            lOVitals.AdvanceClockMinutes(3);
            Check.Int("lumps: two hours of sleep and three minutes at the anvil", lOVitals.ClockValue - liAt,
                (2 * UWGameClock.UnitsPerHour) + (3 * UWGameClock.UnitsPerMinute));
            lOVitals.TakeClock(123456789);
            Check.Int("lumps: a clock set from outside is taken", lOVitals.ClockValue, 123456789);

            // THE SAVE keeps the clock to the unit - no rounding to a tick's length.
            string lsFolder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "UWSelfCheck-savedtime-" + Guid.NewGuid().ToString("N"));

            try
            {
                System.IO.Directory.CreateDirectory(lsFolder);

                byte[] lyPlain = UWPlayerData.BuildNewCharacter(new UWPlayerData.NewCharacter
                {
                    Name = "Selfcheck", Strength = 20, Dexterity = 20, Intelligence = 20, MaxVitality = 34, MaxMana = 18
                });

                System.IO.File.WriteAllBytes(System.IO.Path.Combine(lsFolder, "PLAYER.DAT"), UWPlayerData.Encrypt(lyPlain, 0x2A));

                int liNew = new UWPlayerData(lsFolder).ClockValue;
                int liOdd = liNew + (3 * UWPlayerTick.PitTicks) + 1234 + 0x40;

                UWPlayerData.WritePosition(lsFolder, 1, 32 << 8, 2 << 8, 96 * 8, 0, new UWPlayerData.SavedState
                {
                    Hunger = 100, CurrentVitality = 34, MaxVitality = 34, CurrentMana = 18, MaxMana = 18, ClockValue = liOdd
                });

                Check.Bool("save: a new character's clock (" + liNew + ") moved on by an odd amount comes back to the unit",
                    liNew == 0x10B3000 && new UWPlayerData(lsFolder).ClockValue == liOdd, true);
            }
            finally
            {
                try
                {
                    System.IO.Directory.Delete(lsFolder, true);
                }
                catch (System.IO.IOException)
                {
                }
            }
        }

        /// <summary>A clock after pdSeconds of running frames at pdFps.</summary>
        private static UWSessionClock fSessionClockAfter(double pdFps, double pdSeconds)
        {
            UWSessionClock lOClock = new UWSessionClock();
            int liFrames = (int)Math.Round(pdFps * pdSeconds);

            for (int liFrame = 0; liFrame < liFrames; liFrame++)
                lOClock.BeginFrame(1.0 / pdFps, false, false);

            return lOClock;
        }

        private static void fCheckTriggerPacer()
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
            int li60 = fPacedFirings(60.0, 10.0);
            int li144 = fPacedFirings(144.0, 10.0);
            int li30 = fPacedFirings(30.0, 10.0);

            Check.Int("pacer: 60 fps fire 16 a second", li60, 160);
            Check.Int("pacer: 144 fps the same", li144, 160);
            Check.Int("pacer: 30 fps the same", li30, 160);
            Check.Int("pacer: below 16 fps once a frame", fPacedFirings(10.0, 10.0), 100);

            // Keys: the trigger by reference and the mover.
            UWTriggerPacer lOPacer = new UWTriggerPacer(2);
            object lOTrigger = new object();
            object lOOther = new object();

            lOPacer.MarkFired(lOTrigger, 5, 0);
            Check.Bool("pacer: the same mover waits", lOPacer.IsReady(lOTrigger, 5, 8), false);
            Check.Bool("pacer: another mover does not", lOPacer.IsReady(lOTrigger, 6, 8), true);
            Check.Bool("pacer: another trigger does not", lOPacer.IsReady(lOOther, 5, 8), true);

            lOPacer.MarkFired(lOOther, 5, 0);
            lOPacer.MarkFired(lOOther, 6, 0);
            lOPacer.BeginBatch();
            Check.Int("pacer: a batch forgets above its limit", lOPacer.Count, 0);
        }

        /// <summary>How often a trigger queued every frame fires in pdSeconds at pdFps.</summary>
        private static int fPacedFirings(double pdFps, double pdSeconds)
        {
            UWWorldScheduler lOClock = new UWWorldScheduler();
            UWTriggerPacer lOPacer = new UWTriggerPacer(64);
            object lOTrigger = new object();
            double ldRemainder = 0.0;
            int liFrames = (int)Math.Round(pdFps * pdSeconds);
            int liFired = 0;

            for (int liFrame = 0; liFrame < liFrames; liFrame++)
            {
                if (lOPacer.IsReady(lOTrigger, 1, lOClock.Now))
                {
                    lOPacer.MarkFired(lOTrigger, 1, lOClock.Now);
                    liFired++;
                }

                ldRemainder += UWPlayerTick.PitTicksPerSecond / pdFps;

                int liTicks = (int)Math.Floor(ldRemainder + 1e-9);

                ldRemainder -= liTicks;
                lOClock.Advance(liTicks, true);
            }

            return liFired;
        }

        private static void fCheckEndgameSequence()
        {
            Check.Group("Endgame sequence (UWEndgameSequence, UWMoongateFlight: the launch into the void)");

            // THE ORDER at the start, then the journey and the last message. The rending sound is
            // the impact's, not the launch's, since the victory check starts it (2026-10-18).
            int liSavedCounter = UWQuestFlags.Get(UWEndgameRules.TalismanQuestFlag);

            UWQuestFlags.Set(UWEndgameRules.TalismanQuestFlag, 0);

            UWWorldScheduler lOSchedule = new UWWorldScheduler();
            UWEndgameSequence lOSequence = new UWEndgameSequence();
            LoggingEndgameHost lOHost = new LoggingEndgameHost { Clock = lOSchedule };
            const float lfStep = 1f / 15f;

            // The volcano's centre with the gate the launch puts there (the fake world only logs the spawn).
            int liCentre = lOHost.World.Session.Rules.Story.Volcano.Centre;
            int liGateAt = liCentre * UWWorldScale.TilesPerAxis + liCentre;

            lOHost.World.Level = new UWLevel(0) { TileData = new UWTile[UWLevArkLayout.TileCount] };
            lOHost.World.Level.TileData[liGateAt] = new UWTile(liGateAt, 0, new ushort[64]);
            lOHost.World.Level.TileData[liGateAt].ObjectsInTile.Add(new UWObject(UWObjectMechanics.MoongateObjectId));

            Check.Bool("launch: starts", lOSequence.Launch(lOHost.World, lOHost, lOSchedule, lfStep), true);
            Check.Str("launch: at the start", string.Join("; ", lOHost.Log),
                "spawn 15A 32/32 2C0 PutDown; general 280; camera");
            Check.Int("launch: the counter stays 0 during the flight", UWQuestFlags.Get(UWEndgameRules.TalismanQuestFlag), 0);
            Check.Int("launch: step 0 shown at once", lOHost.Poses.Count, 1);
            Check.Bool("launch: running", lOSequence.IsLaunching, true);
            Check.Bool("launch: a second one while it runs does nothing",
                lOSequence.Launch(lOHost.World, lOHost, lOSchedule, lfStep), false);

            // The launch's own frame, then 60 fps: the flight takes 64 step lengths of game time.
            long llStart = -1;
            int liFrames = 0;
            double ldRemainder = 0.0;

            while (lOSequence.IsLaunching && liFrames < 10000)
            {
                ldRemainder += UWPlayerTick.PitTicksPerSecond / 60.0;

                int liTicks = (int)Math.Floor(ldRemainder);

                ldRemainder -= liTicks;
                lOSchedule.Advance(liTicks, true);

                if (llStart < 0)
                    llStart = lOSchedule.Now;

                liFrames++;

                // A menu in between: the flight stands.
                if (liFrames == 20)
                {
                    int liShown = lOHost.Poses.Count;

                    lOSchedule.Advance(0, false);
                    lOSchedule.Advance(0, false);
                    Check.Int("launch: a held clock holds the flight", lOHost.Poses.Count, liShown);
                }
            }

            double ldSeconds = (lOHost.TravelledAt - llStart) / (double)UWPlayerTick.PitTicksPerSecond;

            Check.Near("launch: 64 steps of 1/15 s on the game clock", ldSeconds, 64.0 / 15.0, 1.0 / 60.0);
            Check.Int("launch: every step shown once at 60 fps", lOHost.Poses.Count, UWMoongateFlight.Steps);
            Check.Str("launch: then the black, the camera ends, the gate taken out, the journey, the last message (E10f D57)",
                string.Join("; ", lOHost.Log.GetRange(3, lOHost.Log.Count - 3)), "black; end camera; remove 346; travel 8 27/23; general 281");
            Check.Int("launch: the counter 0xFF after the journey (check_victory)", UWQuestFlags.Get(UWEndgameRules.TalismanQuestFlag),
                UWEndgameRules.TalismansAfterVictory);
            Check.Bool("launch: no victory check due at 0xFF", UWEndgameRules.AllTalismansGone(), false);

            // THE TALISMANS IN THE VOLCANO count down; the last one only brings the counter to 0,
            // which the victory check watches (mob_to_static, check_victory).
            int liLeft;

            UWQuestFlags.Set(UWEndgameRules.TalismanQuestFlag, 2);
            Check.Str("talisman: one of two burns", UWEndgameRules.DropTalismanInLava(310, UWEndgameRules.VolcanoLevelIndex,
                32, 32, true, true, out liLeft).ToString(), "Flame");
            Check.Int("talisman: ... one left", liLeft, 1);
            Check.Bool("talisman: ... no victory yet", UWEndgameRules.AllTalismansGone(), false);
            Check.Str("talisman: the last one", UWEndgameRules.DropTalismanInLava(10, UWEndgameRules.VolcanoLevelIndex,
                33, 31, true, true, out liLeft).ToString(), "Last");
            Check.Int("talisman: ... the counter at 0", UWQuestFlags.Get(UWEndgameRules.TalismanQuestFlag), 0);
            Check.Bool("talisman: ... the victory check is due", UWEndgameRules.AllTalismansGone(), true);
            Check.Str("talisman: one more at 0 wraps to 0xFF, a flame", UWEndgameRules.DropTalismanInLava(54,
                UWEndgameRules.VolcanoLevelIndex, 32, 32, true, true, out liLeft).ToString(), "Flame");
            Check.Int("talisman: ... the counter 0xFF", UWQuestFlags.Get(UWEndgameRules.TalismanQuestFlag), 0xFF);
            UWQuestFlags.Set(UWEndgameRules.TalismanQuestFlag, 0);
            Check.Bool("launch: no longer running", lOSequence.IsLaunching, false);
            Check.Int("launch: its step is gone", lOSchedule.RunningSteps, 0);

            // STEP LENGTH 0: one step per running frame, the launch's own frame showing step 0.
            UWWorldScheduler lOFrames = new UWWorldScheduler();
            UWEndgameSequence lOPerFrame = new UWEndgameSequence();
            LoggingEndgameHost lOFrameHost = new LoggingEndgameHost { Clock = lOFrames };
            int liAdvances = 0;

            lOPerFrame.Launch(lOFrameHost.World, lOFrameHost, lOFrames, 0f);

            while (lOPerFrame.IsLaunching && liAdvances < 1000)
            {
                lOFrames.Advance(1, true);
                liAdvances++;
            }

            Check.Int("per frame: the journey on the 65th advance (frames 0 to 63 show the steps)", liAdvances, UWMoongateFlight.Steps + 1);
            Check.Int("per frame: every step once", lOFrameHost.Poses.Count, UWMoongateFlight.Steps);

            // Without a camera the flight still takes its time.
            UWWorldScheduler lOBlind = new UWWorldScheduler();
            UWEndgameSequence lOBlindSequence = new UWEndgameSequence();
            LoggingEndgameHost lOBlindHost = new LoggingEndgameHost { Clock = lOBlind, HasCamera = false };

            lOBlindSequence.Launch(lOBlindHost.World, lOBlindHost, lOBlind, 0.1f);
            lOBlind.Advance(0, true);

            for (int liTick = 0; liTick < 1637 && lOBlindSequence.IsLaunching; liTick++)
                lOBlind.Advance(1, true);

            Check.Bool("no camera: still flying after 6.39 s", lOBlindSequence.IsLaunching, true);
            lOBlind.Advance(2, true);
            Check.Bool("no camera: arrives at 6.4 s", lOBlindSequence.IsLaunching, false);
            Check.Int("no camera: no pose and no camera end", lOBlindHost.Poses.Count, 0);
            Check.Bool("no camera: still the journey", lOBlindHost.Log.Contains("travel 8 27/23"), true);

            // THE FLIGHT'S POSES: step 0 at the start, the path shrinking to the gate.
            UWMoongateFlight lOFlight = UWMoongateFlight.From(new UWVector3(32 * 64f + 256f, 40f, 32 * 64f), 270f, 32, 32);
            UWMoongateFlight.Pose lOFirst = lOFlight.PoseAt(0);
            UWMoongateFlight.Pose lOLast = lOFlight.PoseAt(UWMoongateFlight.Steps - 1);

            Check.Near("flight: step 0 at the camera (x)", lOFirst.Position.X, 32 * 64f + 256f, 0.01);
            Check.Near("flight: step 0 at the camera (z)", lOFirst.Position.Z, 32 * 64f, 0.01);
            Check.Near("flight: looking at the gate (east of it, so west)", lOFirst.Yaw, 270.0, 0.01);
            Check.Near("flight: no roll at step 0", lOFirst.Roll, 0.0, 0.0001);
            Check.Near("flight: the last step a 64th of the way out", Math.Sqrt(Math.Pow(lOLast.Position.X - 32 * 64f, 2)
                + Math.Pow(lOLast.Position.Z - 32 * 64f, 2)), 256.0 / 64.0, 0.01);
            Check.Near("flight: sinking two fine units a step", lOLast.Position.Y, 40.0 - (63 * 0.5), 0.001);
            Check.Near("flight: rolling 0x800 a step", lOFlight.PoseAt(1).Roll, 11.25, 0.0001);
            Check.Near("flight: circling 0xCCB a step", lOFlight.PoseAt(1).Yaw - lOFirst.Yaw, 0xCCB * 360.0 / 65536.0, 0.001);
            Check.Int("flight: step at 1/15 s after 17 ticks", UWMoongateFlight.StepAt(lfStep, 17, 0), 0);
            Check.Int("flight: and after 18", UWMoongateFlight.StepAt(lfStep, 18, 0), 1);
            Check.Int("flight: step length 0 counts frames", UWMoongateFlight.StepAt(0f, 5000, 7), 7);

            UWQuestFlags.Set(UWEndgameRules.TalismanQuestFlag, liSavedCounter);
        }
    }
}
