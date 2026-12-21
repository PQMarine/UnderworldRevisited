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
            fCheckGdHoldsAndStatus();
            fCheckGe1BeginAndEnd();
            fCheckGe3SessionState();
            fCheckOncePerFrameSteps();
        }

        /// <summary>E4-7: the steps any picture may call run once a frame - the flights' touch, the rocks, the animations'
        /// expiry - and the expiry ends each animation when the running ticks reach it, in the order they were put in: one
        /// that goes leaves the world, one that stops leaves only the list; none on a held frame.</summary>
        /// <summary>
        /// Cleanup plan 2, G-d (2026-12-18): the world's holds are the core's (UWClockHolds), the flights' touch and the
        /// animations' expiry run with no picture joined, the screen shake's rounds and the second game's paralysis run
        /// on the session clock's game time.
        /// </summary>
        private static void fCheckGdHoldsAndStatus()
        {
            // THE HOLDS (G-d1, D126 (a)): one set, named holds, the night's gate, outside the world, talking beside.
            UWClockHolds.ReleaseAll();
            UWClockHolds.Hold(UWClockHolds.NightHold);
            string lsNight = UWClockHolds.IsHeld + " " + UWClockHolds.IsHeldOnlyBy(UWClockHolds.NightHold) + " "
                + UWClockHolds.IsOutsideTheWorld;
            UWClockHolds.Hold(UWClockHolds.PagingHold);
            string lsTwo = UWClockHolds.IsHeldOnlyBy(UWClockHolds.NightHold) + " " + UWClockHolds.IsHeldBy(UWClockHolds.PagingHold);
            UWClockHolds.Release(UWClockHolds.NightHold);
            UWClockHolds.Hold(UWClockHolds.MainMenuHold);
            string lsMenu = UWClockHolds.IsOutsideTheWorld + " " + UWClockHolds.IsHeldBy(UWClockHolds.NightHold);
            UWClockHolds.ReleaseAll();
            UWClockHolds.SetTalking(true);
            string lsTalk = UWClockHolds.IsHeld + " " + UWClockHolds.IsTalking;
            UWClockHolds.SetTalking(false);
            Check.Str("holds (G-d1): the night alone, under a page, the main menu, all let go while talking",
                lsNight + " | " + lsTwo + " | " + lsMenu + " | " + lsTalk + " " + UWClockHolds.IsTalking,
                "True True False | False True | True False | False True False");

            // THE CORE'S STAGES WITHOUT A PICTURE (G-d1): no loop joined, the touch and the expiry still ran this frame.
            UWGameSession lOSession = new UWGameSession(UWGameProfiles.Uw1, 1);
            TickHostStub lOHost = new TickHostStub { Session = lOSession };
            NoPictureStages lOStages = new NoPictureStages();

            lOSession.BeginFrame(new UWFrameInput(0.125, false, false));
            lOSession.Tick(lOHost, lOStages);
            Check.Str("stages (G-d1, G-f3d-1): with no picture joined the touch, the expiry and the rocks ran (a second call is "
                + "refused), no picture asked before or after",
                lOSession.StepFlightTouch(lOHost) + "/" + lOSession.StepAnimationExpiry(lOHost) + "/" + lOSession.StepRockGather(lOHost)
                + " " + lOStages.Asked, "False/False/False 0");

            // THE SHAKE ON THE SESSION CLOCK (G-d2): 20 rounds a second of game time, none while held; a combat shake of
            // level 1 (duration 5) runs five rounds of strength 1 (the idle tremor's 1, the counter / 8 is 0), then the
            // counter's wrap is the jolt (255 / 8, at most 3, plus 1) and the view rests. A frame of 0.05 s is 12 or 13
            // PIT ticks, so one frame of the nine holds the round before it (the jolt shown twice).
            UWGameSession lOShaken = new UWGameSession(UWGameProfiles.Uw1, 1);
            UWShakeRounds lOShake = lOShaken.PlayerState.Shake;
            List<string> lOStrengths = new List<string>();

            lOShake.Start(UWShakeRounds.CombatChannel, 5);
            lOShaken.BeginFrame(new UWFrameInput(0.2, true, false));
            lOStrengths.Add("held " + lOShake.Strength + " " + lOShake.IsShaking);

            for (int liFrame = 0; liFrame < 9; liFrame++)
            {
                lOShaken.BeginFrame(new UWFrameInput(0.05, false, false));
                lOStrengths.Add(lOShake.Strength.ToString());
            }

            Check.Str("shake (G-d2): a round each 1/20 second of game time, held nothing; the counter's last round is the jolt",
                string.Join(" ", lOStrengths) + " " + lOShake.IsShaking, "held 0 True 1 1 1 1 1 4 4 0 0 False");

            // THE SECOND GAME'S PARALYSIS (G-d2): one step down a second of game time.
            UWPlayerFile lOFile = UWPlayerFile.Create(UWGame.Uw2, new byte[UWPlayerFile.Uw2RecordSize], 1,
                new byte[UWPlayerFile.WorkspaceHeaderSize]);
            UWParalysisClockUw2 lOParalysis = new UWParalysisClockUw2();
            List<string> lOLeft = new List<string>();

            UWPlayerRecordUw2.SetParalysis(lOFile, 3);

            foreach (int liTicks in new[] { 0, 200, 100, 256, 600 })
            {
                lOParalysis.Advance(lOFile, liTicks);
                lOLeft.Add(UWPlayerRecordUw2.Paralysis(lOFile).ToString());
            }

            Check.Str("paralysis uw2 (G-d2): a step down a second of game time, none in a held frame", string.Join(" ", lOLeft),
                "3 3 2 1 0");
        }

        /// <summary>
        /// Cleanup plan 2, G-e1 (2026-12-18; D128 (a)): Begin makes a session current and begun, End ends it - the old one
        /// stays Current but is no longer begun, and the holds and the talking flag go with it; MakeCurrent (the checks'
        /// seam) leaves the begun state as it is.
        /// </summary>
        private static void fCheckGe1BeginAndEnd()
        {
            UWGameSession lOBefore = UWGameSession.Current;
            bool lbBefore = UWGameSession.HasBegun;

            try
            {
                UWGameSession lOFirst = new UWGameSession(UWGameProfiles.Uw1, 1);
                UWGameSession lOSecond = new UWGameSession(UWGameProfiles.Uw2, 2);
                List<string> lOSeen = new List<string>();

                UWGameSession.Begin(lOFirst);
                lOSeen.Add((UWGameSession.Current == lOFirst) + " " + UWGameSession.HasBegun);

                UWClockHolds.Hold(UWClockHolds.ConversationHold);
                UWClockHolds.SetTalking(true);
                UWGameSession.End();
                lOSeen.Add((UWGameSession.Current == lOFirst) + " " + UWGameSession.HasBegun + " " + UWClockHolds.IsHeld + " "
                    + UWClockHolds.IsTalking);

                UWGameSession.MakeCurrent(lOSecond);
                lOSeen.Add((UWGameSession.Current == lOSecond) + " " + UWGameSession.HasBegun);

                UWGameSession.Begin(lOSecond);
                lOSeen.Add(UWGameSession.HasBegun.ToString());

                Check.Str("begin and end (G-e1): begun; ended - the old one current, not begun, holds and talking gone; "
                    + "MakeCurrent leaves it ended; begun again", string.Join(" | ", lOSeen),
                    "True True | True False False False | True False | True");
            }
            finally
            {
                if (lbBefore)
                    UWGameSession.Begin(lOBefore);
                else
                {
                    UWGameSession.End();
                    UWGameSession.MakeCurrent(lOBefore);
                }
            }
        }

        /// <summary>
        /// G-e3: the knowledge, the second game's sleeper's feet, the attack state and the pending spell are a session's - a
        /// new session has its own (the feet -1); a controller over the session player's state follows the current
        /// session; the session player's Clear (the scene going) keeps the attack state.
        /// </summary>
        private static void fCheckGe3SessionState()
        {
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                UWGameSession lOFirst = new UWGameSession(UWGameProfiles.Uw1, 1);
                UWGameSession lOSecond = new UWGameSession(UWGameProfiles.Uw2, 2);
                List<string> lOSeen = new List<string>();

                lOSeen.Add((lOFirst.Knowledge != lOSecond.Knowledge) + " " + lOFirst.SleeperFeetZPos + " "
                    + (lOFirst.PlayerState.Attack != lOSecond.PlayerState.Attack) + " "
                    + (lOFirst.PlayerState.PendingSpell != lOSecond.PlayerState.PendingSpell));

                UWPlayerAttackController lOController = new UWPlayerAttackController(() => UWSessionPlayer.Current.Attack);

                UWGameSession.MakeCurrent(lOFirst);
                bool lbFirst = lOController.State == lOFirst.PlayerState.Attack;
                UWGameSession.MakeCurrent(lOSecond);
                lOSeen.Add(lbFirst + " " + (lOController.State == lOSecond.PlayerState.Attack));

                UWPlayerAttackState lOAttack = lOSecond.PlayerState.Attack;
                lOSecond.PlayerState.Clear();
                lOSeen.Add((lOSecond.PlayerState.Attack == lOAttack).ToString());

                Check.Str("session state (G-e3): knowledge, feet, attack and spell a session's own; the controller follows the "
                    + "current session; Clear keeps the attack state", string.Join(" | ", lOSeen), "True -1 True True | True True | True");
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>A scene with no tick loop joined (G-d1).</summary>
        private sealed class NoPictureStages : IUWTickStages
        {
            public int Asked;

            public bool Has(UWTickStage peStage) => false;

            public bool Before(UWTickStage peStage)
            {
                Asked++;

                return false;
            }

            public void After(UWTickStage peStage, bool pbResult)
            {
                Asked++;
            }
        }

        private static void fCheckOncePerFrameSteps()
        {
            UWGameSession lOSession = new UWGameSession(UWGameProfiles.Uw1, 1);
            TickHostStub lOHost = new TickHostStub { Session = lOSession };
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
                    TickHostStub lOHost = new TickHostStub { Session = lOSession };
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

        /// <summary>A tick host with set answers - and, since G-f3a (D145 (a)), the setter of the session's facts the tick
        /// reads where they are kept: the clock's hold and the talking (UWClockHolds), the world built, the level and its
        /// index (UWSessionWorld), the blink (UWSessionBlack). Given a session it starts as the old stub did: a world built
        /// on level 1.</summary>
        private sealed class TickHostStub : IUWTickHost
        {
            private const string CheckHold = "tick check";

            private UWGameSession mOSession;

            public UWGameSession Session
            {
                get { return mOSession; }
                set
                {
                    mOSession = value;
                    mOSession.World.HasWorld = true;
                    mOSession.World.UseWorldForChecks(mIWorld);

                    if (mOSession.World.LevelIndex < 0)
                        mOSession.World.LevelIndex = 0;
                }
            }

            public bool IsClockHeld
            {
                get { return UWClockHolds.IsHeldBy(CheckHold); }
                set
                {
                    if (value)
                        UWClockHolds.Hold(CheckHold);
                    else
                        UWClockHolds.Release(CheckHold);
                }
            }

            public bool IsTalking
            {
                get { return UWClockHolds.IsTalking; }
                set { UWClockHolds.SetTalking(value); }
            }

            public bool HasWorld
            {
                get { return mOSession.World.HasWorld; }
                set { mOSession.World.HasWorld = value; }
            }

            public int LevelIndex
            {
                get { return mOSession.World.LevelIndex; }
                set { mOSession.World.LevelIndex = value; }
            }

            public bool IsLevelLoaded
            {
                get { return mOSession.World.CurrentLevel != null; }
                set { mOSession.World.CurrentLevel = value ? mOSession.World.CurrentLevel ?? new UWLevel(0) : null; }
            }

            /// <summary>A blink of the session's black with nothing to do at its black (no picture: nothing refuses it).</summary>
            public bool IsBlinking
            {
                get { return mOSession.Black.IsBlinking; }
                set
                {
                    if (value)
                        mOSession.Black.Blink(() => { }, null);
                    else
                        mOSession.Black.Drop();
                }
            }

            public bool IsViewShown { get; set; } = true;

            private IUWWorld mIWorld;

            /// <summary>The check's world, put into the session in place of its core world (UWSessionWorld.UseWorldForChecks):
            /// the tick host answered it until phase G step G-f3c-1.</summary>
            public IUWWorld World
            {
                get { return mIWorld; }
                set
                {
                    mIWorld = value;

                    if (mOSession != null)
                        mOSession.World.UseWorldForChecks(value);
                }
            }

            public IUWLateTriggerHost LateTriggers { get; set; }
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
                    TickHostStub lOHost = new TickHostStub { Session = lOSession };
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
                    lOSession.Flow.BeginEnding();
                    Frame("victory-running");
                    lOSession.Flow.EndEnding();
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
            TickHostStub lOHost = new TickHostStub { Session = lOSession };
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
                TickHostStub lOHost = new TickHostStub { Session = lOSession };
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
                lOSession.Flow.BeginEnding();
                Step("victory");
                lOSession.Flow.EndEnding();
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
                lOSession.Flow.BeginDeath();
                Step("flow-running");
                lOSession.Flow.EndDeath();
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
            TickHostStub lOHost = new TickHostStub { Session = lOSession, IsLevelLoaded = true };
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
