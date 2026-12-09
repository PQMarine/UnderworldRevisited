using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Phase E step E4-0 (2026-12-06): the game tick's skeleton - the frame's input enters the session as it entered the
    /// clock before (the same ticks, the same gates), and the stage hook forwards each stage's name in order and is
    /// silent without a receiver.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckGameTick()
        {
            // THE FRAME'S INPUT: the session's BeginFrame gives the clock what the feed gave it before.
            UWGameSession lOSession = new UWGameSession(UWGameProfiles.Uw1, 1);
            UWSessionClock lODirect = new UWSessionClock();
            List<string> lOSeen = new List<string>();
            double[] ldSeconds = { 0.125, 1.0 / 60.0, 1.0, 0.125, 0.3 };
            bool[] lbHeld = { false, false, false, true, false };
            bool[] lbTalking = { false, false, false, false, true };

            for (int liFrame = 0; liFrame < ldSeconds.Length; liFrame++)
            {
                lOSession.BeginFrame(new UWFrameInput(ldSeconds[liFrame], lbHeld[liFrame], lbTalking[liFrame]));
                lODirect.BeginFrame(ldSeconds[liFrame], lbHeld[liFrame], lbTalking[liFrame]);
                lOSeen.Add(lOSession.Clock.FrameRawTicks + "/" + lOSession.Clock.FrameTicks + "/" + lOSession.Clock.FrameRuns
                    + (lOSession.Clock.FrameRawTicks == lODirect.FrameRawTicks && lOSession.Clock.FrameTicks == lODirect.FrameTicks
                        && lOSession.Clock.FrameRuns == lODirect.FrameRuns ? "" : "!"));
            }

            Check.Str("frame input: five frames (running, 60 a second, a whole second, held, talking) - raw/game/runs, as the clock "
                + "itself", string.Join(" ", lOSeen), "32/32/True 4/4/True 256/64/True 32/0/False 77/0/False");
            Check.Str("frame input: the session's counts after them - Raw, Now, RunTicks",
                lOSession.Clock.Raw + " " + lOSession.Clock.Now + " " + lOSession.Clock.RunTicks,
                lODirect.Raw + " " + lODirect.Now + " " + lODirect.RunTicks);

            // THE STAGE HOOK: the names in order to the receiver, nothing without one.
            UWProgramRun lOBefore = UWProgramRun.Current;

            try
            {
                UWProgramRun.Current = new UWProgramRun();
                UWGameSession.MarkStage("before a receiver");

                List<string> lOStages = new List<string>();

                UWProgramRun.Current.StageMarked = lOStages.Add;
                UWGameSession.MarkStage("UWSessionClockFeed.Update");
                UWGameSession.MarkStage("UWCharacter.Update");
                Check.Str("stage hook: the stages' names in order, none from before the receiver", string.Join(", ", lOStages),
                    "UWSessionClockFeed.Update, UWCharacter.Update");
                Check.Bool("tick host: none in a fresh program run (the feed then holds no gate)", UWProgramRun.Current.TickHost == null, true);
            }
            finally
            {
                UWProgramRun.Current = lOBefore;
            }

            fCheckDoorsStep();
            fCheckPlayerStep();
            fCheckDeathStep();
            fCheckCreaturesStep();
            fCheckActiveListWalk();
            fCheckSchedulerAndVictorySteps();
            fCheckVoidStep();
            fCheckOncePerFrameSteps();
        }

        /// <summary>E4-7: the steps any picture may call run once a frame - the flights' touch, the rocks, the animations'
        /// expiry - and the expiry ends each animation when the running ticks reach it, in the order they were put in: one
        /// that goes leaves the world, one that stops leaves only the list; none on a held frame.</summary>
        private static void fCheckOncePerFrameSteps()
        {
            UWGameSession lOSession = new UWGameSession(UWGameProfiles.Uw1, 1);
            TickHostStub lOHost = new TickHostStub();
            List<string> lOSeen = new List<string>();

            lOSession.BeginFrame(new UWFrameInput(0.125, false, false));
            lOSeen.Add("touch " + lOSession.StepFlightTouch(lOHost) + "/" + lOSession.StepFlightTouch(lOHost));
            lOSeen.Add("rocks " + lOSession.StepRockGather(lOHost) + "/" + lOSession.StepRockGather(lOHost));
            lOSeen.Add("expiry " + lOSession.StepAnimationExpiry(lOHost) + "/" + lOSession.StepAnimationExpiry(lOHost));
            lOSession.BeginFrame(new UWFrameInput(0.125, false, false));
            lOSeen.Add("next frame " + lOSession.StepFlightTouch(lOHost) + "/" + lOSession.StepRockGather(lOHost) + "/"
                + lOSession.StepAnimationExpiry(lOHost));
            Check.Str("once a frame: each step runs at its first call in a frame only", string.Join(", ", lOSeen),
                "touch True/False, rocks True/False, expiry True/False, next frame True/True/True");

            FakeWorld lOWorld = new FakeWorld { Level = new UWLevel(0) { TileData = fOpenMap() } };
            UWObject lOBlood = new UWObject(0x1C0);
            UWObject lOStays = new UWObject(0x1C1);
            UWObject lOLater = new UWObject(0x1C2);
            List<string> lOEnded = new List<string>();

            lOHost.World = lOWorld;
            lOSession.Expiries.Add(lOBlood, lOSession.Clock.RunTicks, 0x40, true);
            lOSession.Expiries.Add(lOStays, lOSession.Clock.RunTicks, 0x20, false);
            lOSession.Expiries.Add(lOLater, lOSession.Clock.RunTicks, 0x80, true);

            for (int liFrame = 0; liFrame < 6; liFrame++)
            {
                bool lbHeld = liFrame == 1;

                lOHost.IsClockHeld = lbHeld;
                lOSession.BeginFrame(new UWFrameInput(0.125, lbHeld, false));
                lOSession.StepAnimationExpiry(lOHost);

                List<string> lOThese = new List<string>();

                foreach (UWObject lOObject in lOSession.Expiries.Ended)
                    lOThese.Add(lOObject.ID.ToString("X") + (lOSession.Expiries.Removed.Contains(lOObject) ? " gone" : " stops"));

                lOEnded.Add(liFrame + (lbHeld ? " held" : "") + ": " + string.Join("+", lOThese));
            }

            lOHost.IsClockHeld = false;
            Check.Str("animation expiry: what ended in each frame (32 running ticks a frame), what the world removed",
                string.Join(", ", lOEnded) + "; " + string.Join(" ", lOWorld.Log) + "; left " + lOSession.Expiries.Count,
                "0: 1C1 stops, 1 held: , 2: 1C0 gone, 3: , 4: 1C2 gone, 5: ; remove 448 remove 450; left 0");
        }

        /// <summary>E4-6: the Void's step - its ticks on the world's running time on level 9 only, the drain through the
        /// session player's vitals, none while the view is off, none in the second game.</summary>
        private static void fCheckVoidStep()
        {
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                foreach (IUWGameProfile lOGame in new IUWGameProfile[] { UWGameProfiles.Uw1, UWGameProfiles.Uw2 })
                {
                    UWGameSession lOSession = new UWGameSession(lOGame, 1);
                    TickHostStub lOHost = new TickHostStub();
                    UWPlayerVitals lOVitals = fWoundedVitals(new FakeVitalsHost());
                    List<string> lOSeen = new List<string>();
                    int liEffects = 0;
                    int liDrained = 0;

                    UWGameSession.MakeCurrent(lOSession);
                    lOSession.PlayerState.TakeVitals(lOVitals, null);
                    lOVitals.ApplyConversationValues(lOVitals.Hunger, 200, lOVitals.CurrentMana, lOVitals.Poison);
                    lOSession.VoidEffectDue += pOEffect => { liEffects++; liDrained += pOEffect.Drain; };

                    void Frames(string psWhat, int piFrames)
                    {
                        int liTicks = 0;
                        bool lbIn = false;

                        for (int liFrame = 0; liFrame < piFrames; liFrame++)
                        {
                            lOSession.BeginFrame(new UWFrameInput(0.125, lOHost.IsClockHeld, false));
                            lOSession.StepScheduler(lOHost);
                            lbIn = lOSession.StepVoid(lOHost);
                            liTicks += lOSession.VoidTicks;
                        }

                        lOSeen.Add(psWhat + " " + (lbIn ? "in" : "out") + " " + liTicks);
                    }

                    lOHost.LevelIndex = 0;
                    Frames("level-1", 8);
                    lOHost.LevelIndex = lOSession.Rules.Levels.Void;
                    Frames("void", 80);
                    lOHost.IsViewShown = false;
                    Frames("view-off", 8);
                    lOHost.IsViewShown = true;
                    lOHost.IsClockHeld = true;
                    Frames("held", 8);
                    lOHost.IsClockHeld = false;
                    Frames("void-again", 8);

                    Check.Str("Void step, " + lOGame.Game + ": ticks per stretch, the effects, the drain from 200 hit points",
                        string.Join(", ", lOSeen) + "; " + liEffects + " effect(s), drained " + liDrained + ", hp " + lOVitals.CurrentHP,
                        lOGame.Game == UWGame.Uw2
                            ? "level-1 out 0, void out 0, view-off out 0, held out 0, void-again out 0; 0 effect(s), drained 0, hp 200"
                            : "level-1 out 0, void in 320, view-off in 0, held in 0, void-again in 32; 11 effect(s), drained 20, hp 180");
                }
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>E4-2: the player's step runs the session's host, in the host's own order; nothing without one.</summary>
        private static void fCheckPlayerStep()
        {
            UWGameSession lOSession = new UWGameSession(UWGameProfiles.Uw1, 1);

            lOSession.BeginFrame(new UWFrameInput(0.125, false, false));
            Check.Bool("player step: no host in the session - nothing runs", lOSession.StepPlayer(), false);

            HostPolicyStub lOPolicy = new HostPolicyStub { Vitals = fWoundedVitals(new FakeVitalsHost()), FrameTicks = 0 };
            UWPlayerHost lOHost = new UWPlayerHost(false, UWPlayerTick.PitTicks);

            lOHost.Use(lOPolicy);
            lOSession.PlayerState.TakeHost(lOHost);

            bool lbRan = lOSession.StepPlayer();

            Check.Str("player step: the session's host runs its frame, its parts in the host's order",
                lbRan + ": " + string.Join(", ", lOPolicy.Calls), "True: start, time, clock 0 at 0, counted 0, ran 0 spell 0");
        }

        /// <summary>A tick host with set answers.</summary>
        private sealed class TickHostStub : IUWTickHost
        {
            public bool IsClockHeld { get; set; }

            public bool IsTalking { get; set; }

            public bool IsLevelLoaded { get; set; } = true;

            public bool HasWorld { get; set; } = true;

            public bool HasCharacter { get; set; } = true;

            public bool IsVictoryRunning { get; set; }

            public bool IsDeathRunning { get; set; }

            public UWMobileWorld Flights { get; set; }

            public UWMobileObjectMotion FlightMotion => null;

            public int LevelIndex { get; set; }

            public bool IsViewShown { get; set; } = true;

            public IUWWorld World { get; set; }

            public IUWLateTriggerHost LateTriggers { get; set; }

            public bool IsWorldRunning { get; set; } = true;

            public float PlayerMomentum { get; set; }

            public bool IsBlinking { get; set; }

            public int TeleportCount { get; set; }

            public void FlightStepped(UWFlight pOFlight)
            {
            }
        }

        /// <summary>E4-5: the scheduler's gate (the talking of the creatures' step, the clock held now) and the first
        /// game's victory check (the talisman counter, the world, a victory or launch running, never the second game); since
        /// E4b-8 only when flagged (a new session, FlagVictoryCheck, the end trap's FlagEndGame), kept while it waits.</summary>
        private static void fCheckSchedulerAndVictorySteps()
        {
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                foreach (IUWGameProfile lOGame in new IUWGameProfile[] { UWGameProfiles.Uw1, UWGameProfiles.Uw2 })
                {
                    UWGameSession lOSession = new UWGameSession(lOGame, 1);
                    TickHostStub lOHost = new TickHostStub();
                    List<string> lOSeen = new List<string>();

                    UWGameSession.MakeCurrent(lOSession);

                    // The frame as the tick runs it since E4b-8: the victory check first (before the doors), then the
                    // creatures and the scheduler.
                    void Frame(string psWhat)
                    {
                        lOSession.BeginFrame(new UWFrameInput(0.125, false, false));

                        UWVictoryOutcome leFound = lOSession.StepVictory(lOHost);

                        lOSession.StepCreatures(lOHost);

                        if (psWhat == "talk-after-walk")
                            lOHost.IsTalking = true;

                        if (psWhat == "held-after-walk")
                            lOHost.IsClockHeld = true;

                        bool lbRuns = lOSession.StepScheduler(lOHost);

                        lOSeen.Add(psWhat + " " + (lbRuns ? "runs" : "-") + (leFound != UWVictoryOutcome.None ? " " + leFound : "")
                            + (lOSession.VictoryCheckDue ? " due" : ""));
                        lOHost.IsTalking = false;
                        lOHost.IsClockHeld = false;
                    }

                    bool lbUw1 = lOGame.Game == UWGame.Uw1;

                    // A new session is a full refresh: the check runs once and finds nothing at 8.
                    lOSession.Quests.Set(UWEndgameRules.TalismanQuestFlag, 8);
                    Frame("counter-8");
                    Frame("talk-after-walk");
                    Frame("held-after-walk");

                    // The counter at 0 without the flag: nothing (E4b-8); flagged, the check waits for a running frame
                    // with the world built.
                    lOSession.Quests.Set(UWEndgameRules.TalismanQuestFlag, 0);
                    Frame("counter-0");
                    lOSession.FlagVictoryCheck();
                    lOHost.HasWorld = false;
                    Frame("no-world");
                    lOHost.HasWorld = true;
                    lOHost.IsTalking = true;
                    Frame("talking");
                    lOHost.IsTalking = false;
                    lOHost.IsClockHeld = true;
                    Frame("held");
                    lOHost.IsClockHeld = false;
                    Frame("flagged");
                    Frame("again");

                    // A victory running spends the flag and finds nothing; the end trap plays the victory.
                    lOSession.FlagVictoryCheck();
                    lOHost.IsVictoryRunning = true;
                    Frame("victory-running");
                    lOHost.IsVictoryRunning = false;
                    lOSession.FlagEndGame(1);
                    Frame("end-trap");

                    Check.Str("scheduler and victory steps, " + lOGame.Game + ": the world runs, the victory only when flagged",
                        string.Join(", ", lOSeen),
                        "counter-8 runs, talk-after-walk runs, held-after-walk -, counter-0 runs, no-world runs" + (lbUw1 ? " due" : "")
                        + ", talking -" + (lbUw1 ? " due" : "") + ", held -" + (lbUw1 ? " due" : "") + ", flagged runs" + (lbUw1 ? " Launch" : "") + ", again runs, victory-running runs, end-trap runs" + (lbUw1 ? " Win" : ""));
                }
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>E4-4: the creatures' step - the clock's units of a running frame, none in a conversation (the clock
        /// left as it was), the easy move's fixed step, the Speed flag without the spell.</summary>
        private static void fCheckCreaturesStep()
        {
            UWGameSession lOSession = new UWGameSession(UWGameProfiles.Uw1, 1);
            TickHostStub lOHost = new TickHostStub();
            List<string> lOSeen = new List<string>();

            lOSession.BeginFrame(new UWFrameInput(0.125, false, false));
            lOSeen.Add("frame " + lOSession.StepCreatures(lOHost));
            lOHost.IsTalking = true;
            lOSession.BeginFrame(new UWFrameInput(0.125, false, false));
            lOSeen.Add("talking " + lOSession.StepCreatures(lOHost));
            lOHost.IsTalking = false;
            lOSeen.Add("fixed " + lOSession.StepCreaturesFixed(lOHost));
            lOSession.BeginFrame(new UWFrameInput(0.125, true, false));
            lOSeen.Add("held " + lOSession.StepCreatures(lOHost));
            lOSeen.Add("no host " + lOSession.StepCreaturesFixed(null));

            Check.Str("creatures' step: the clock's units - a running frame, talking, the easy move, a held frame, no host; Speed",
                string.Join(", ", lOSeen) + "; " + lOSession.PlayerHasSpeed, "frame 2, talking 0, fixed 4, held 0, no host 4; False");
        }

        /// <summary>E4b-2: the mobiles' walk over the live active list - an entry taken out in its step gets the last one in its
        /// place, walked next; an entry added in a step is walked in the same walk; a list that keeps refilling stops at the
        /// guard.</summary>
        private static void fCheckActiveListWalk()
        {
            List<int> lOList = new List<int> { 1, 5, 7, 9, 11 };
            List<int> lOWalked = new List<int>();

            UWGameSession.WalkActiveList(lOList, piIndex =>
            {
                lOWalked.Add(piIndex);

                if (piIndex == 7)
                    UWLevArkCodec.RemoveActiveMobile(lOList, 7);

                if (piIndex == 9)
                    UWLevArkCodec.AddActiveMobile(lOList, 13);
            });

            List<int> lOEndless = new List<int> { 3 };
            int liSteps = UWGameSession.WalkActiveList(lOEndless, piIndex => UWLevArkCodec.AddActiveMobile(lOEndless, piIndex + 1));

            Check.Str("active list walk: the order walked, the list after; a refilling list's steps",
                string.Join(",", lOWalked) + " / " + string.Join(",", lOList) + "; " + liSteps + (UWGameSession.WalkActiveList(null, null) == 0 ? ", none" : ""),
                "1,5,7,11,9,13 / 1,5,11,9,13; 1024, none");
        }

        /// <summary>E4-3: the death's detection - Died marks it pending, each game's gates keep it, a heal in the
        /// meantime takes it back, vitals taken at zero count, the Void's rearm.</summary>
        private static void fCheckDeathStep()
        {
            foreach (IUWGameProfile lOGame in new IUWGameProfile[] { UWGameProfiles.Uw1, UWGameProfiles.Uw2 })
            {
                UWGameSession lOSession = new UWGameSession(lOGame, 1);
                TickHostStub lOHost = new TickHostStub();
                UWPlayerVitals lOVitals = fWoundedVitals(new FakeVitalsHost());
                List<string> lOSeen = new List<string>();
                int liDue = 0;

                lOSession.DeathWatch.DeathDue += () => liDue++;
                lOSession.PlayerState.TakeVitals(lOVitals, null);

                void Step(string psWhat)
                {
                    bool lbDue = lOSession.StepDeathDetection(lOHost);

                    lOSeen.Add(psWhat + " " + (lbDue ? "due" : lOSession.DeathWatch.IsPending ? "pending" : "-"));
                }

                void Hp(int piHp)
                {
                    lOVitals.ApplyConversationValues(lOVitals.Hunger, piHp, lOVitals.CurrentMana, lOVitals.Poison);
                }

                Step("alive");
                Hp(0);
                lOHost.HasWorld = false;
                Step("dead,no-world");
                lOHost.HasWorld = true;
                lOHost.IsVictoryRunning = true;
                Step("victory");
                lOHost.IsVictoryRunning = false;
                lOHost.IsTalking = true;
                Step("talking");
                lOHost.IsTalking = false;
                Step("open");
                Step("again");
                Hp(5);
                Hp(0);
                Hp(5);
                Step("healed");
                Hp(0);
                lOHost.IsDeathRunning = true;
                Step("flow-running");
                lOHost.IsDeathRunning = false;
                Step("flow-done");
                Hp(5);
                Hp(0);
                lOHost.IsTalking = true;
                Step("dead,talking");
                lOHost.IsTalking = false;
                Step("talk-over");
                lOSession.DeathWatch.Rearm();
                Step("rearmed");

                UWPlayerVitals lOAtZero = fWoundedVitals(new FakeVitalsHost());

                lOAtZero.ApplyConversationValues(lOAtZero.Hunger, 0, lOAtZero.CurrentMana, lOAtZero.Poison);
                lOSession.PlayerState.TakeVitals(lOAtZero, null);
                Step("new-vitals-at-zero");

                Check.Str("death step, " + lOGame.Game + ": each frame's detection and the deaths told",
                    string.Join(", ", lOSeen) + "; told " + liDue, lOGame.Game == UWGame.Uw2
                        ? "alive -, dead,no-world due, victory -, talking -, open -, again -, healed -, flow-running pending, flow-done due, "
                            + "dead,talking pending, talk-over due, rearmed due, new-vitals-at-zero due; told 5"
                        : "alive -, dead,no-world pending, victory pending, talking due, open -, again -, healed -, flow-running pending, "
                            + "flow-done due, dead,talking due, talk-over -, rearmed due, new-vitals-at-zero due; told 5");
                lOSession.DeathWatch.Release();
            }
        }

        /// <summary>E4-1: the doors' step feeds the frame's fine ticks, none without a level, none on a held frame.</summary>
        private static void fCheckDoorsStep()
        {
            UWGameSession lOSession = new UWGameSession(UWGameProfiles.Uw1, 1);
            TickHostStub lOHost = new TickHostStub();
            List<string> lOSeen = new List<string>();

            lOSession.BeginFrame(new UWFrameInput(0.125, false, false));
            lOSeen.Add(lOSession.StepDoors(lOHost) + "/" + lOSession.World.Doors.Fed);
            lOHost.IsLevelLoaded = false;
            lOSession.BeginFrame(new UWFrameInput(0.125, false, false));
            lOSeen.Add(lOSession.StepDoors(lOHost) + "/" + lOSession.World.Doors.Fed);
            lOHost.IsLevelLoaded = true;
            lOSession.BeginFrame(new UWFrameInput(0.125, true, false));
            lOSeen.Add(lOSession.StepDoors(lOHost) + "/" + lOSession.World.Doors.Fed);
            lOSession.BeginFrame(new UWFrameInput(0.125, false, false));
            lOSeen.Add(lOSession.StepDoors(null) + "/" + lOSession.World.Doors.Fed);

            Check.Str("doors' step: fed/counted - running, no level, held, no host (a level)", string.Join(" ", lOSeen),
                "8192/8192 0/8192 0/8192 8192/16384");
        }
    }
}
