using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The game tick's skeleton - the frame's input enters the session as it entered the
    /// clock before (the same ticks, the same gates), and the stage hook forwards each stage's name in order and is
    /// silent without a receiver.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckGameTick()
        {
            // THE FRAME'S INPUT: the session's BeginFrame gives the clock what the feed gave it before.
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw1, 1);
            UWSessionClock direct = new UWSessionClock();
            List<string> seen = new List<string>();
            double[] seconds = { 0.125, 1.0 / 60.0, 1.0, 0.125, 0.3 };
            bool[] held = { false, false, false, true, false };
            bool[] talking = { false, false, false, false, true };

            for (int frame = 0; frame < seconds.Length; frame++)
            {
                session.BeginFrame(new UWFrameInput(seconds[frame], held[frame], talking[frame]));
                direct.BeginFrame(seconds[frame], held[frame], talking[frame]);
                seen.Add(session.Clock.FrameRawTicks + "/" + session.Clock.FrameTicks + "/" + session.Clock.FrameRuns
                    + (session.Clock.FrameRawTicks == direct.FrameRawTicks && session.Clock.FrameTicks == direct.FrameTicks
                        && session.Clock.FrameRuns == direct.FrameRuns ? "" : "!"));
            }

            Check.Str("frame input: five frames (running, 60 a second, a whole second, held, talking) - raw/game/runs, as the clock "
                + "itself", string.Join(" ", seen), "32/32/True 4/4/True 256/64/True 32/0/False 77/0/False");
            Check.Str("frame input: the session's counts after them - Raw, Now, RunTicks",
                session.Clock.Raw + " " + session.Clock.Now + " " + session.Clock.RunTicks,
                direct.Raw + " " + direct.Now + " " + direct.RunTicks);

            // THE STAGE HOOK: the names in order to the receiver, nothing without one.
            UWProgramRun run = new UWProgramRun();
            List<string> stages = new List<string>();

            run.MarkStage("before a receiver");
            run.StageMarked = stages.Add;
            run.MarkStage("UWSessionClockFeed.Update");
            run.MarkStage("UWCharacter.Update");
            Check.Str("stage hook: the stages' names in order, none from before the receiver", string.Join(", ", stages),
                "UWSessionClockFeed.Update, UWCharacter.Update");
            Check.Str("choices: every one Off without a port", run.IceGrip + " " + run.LizardWords + " " + run.SkillRaises + " "
                + run.PassesPeaceful(UWGame.Uw1), "Off Off Off False");

            // WHOSE RUN IT IS: the one handed over, a load's the replaced session's, else one of the session's own.
            UWGameSession handed = new UWGameSession(UWGameProfiles.Uw1, 1, run);

            Check.Str("program run: a session keeps the one handed over, without one it has its own",
                ReferenceEquals(handed.Program, run) + " "
                + ReferenceEquals(new UWGameSession(UWGameProfiles.Uw1, 1).Program, new UWGameSession(UWGameProfiles.Uw1, 1).Program),
                "True False");

            CheckDoorsStep();
            CheckPlayerStep();
            CheckDeathStep();
            CheckCreaturesStep();
            CheckActiveListWalk();
            CheckSchedulerAndVictorySteps();
            CheckVoidStep();
            CheckGdHoldsAndStatus();
            CheckGe1BeginAndEnd();
            CheckGe3SessionState();
            CheckOncePerFrameSteps();
        }

        /// <summary>
        /// The world's holds are the core's (UWClockHolds), the flights' touch and the
        /// animations' expiry run with no picture joined, the screen shake's rounds and the second game's paralysis run
        /// on the session clock's game time.
        /// </summary>
        private static void CheckGdHoldsAndStatus()
        {
            // THE HOLDS (G-d1, D126 (a)): one set, named holds, the night's gate, outside the world, talking beside.
            UWClockHolds holds = new UWClockHolds();

            holds.Hold(UWClockHolds.NightHold);
            string night = holds.IsHeld + " " + holds.IsHeldOnlyBy(UWClockHolds.NightHold) + " "
                + holds.IsOutsideTheWorld;
            holds.Hold(UWClockHolds.PagingHold);
            string two = holds.IsHeldOnlyBy(UWClockHolds.NightHold) + " " + holds.IsHeldBy(UWClockHolds.PagingHold);
            holds.Release(UWClockHolds.NightHold);
            holds.Hold(UWClockHolds.MainMenuHold);
            string menu = holds.IsOutsideTheWorld + " " + holds.IsHeldBy(UWClockHolds.NightHold);
            holds.ReleaseAll();
            holds.SetTalking(true);
            string talk = holds.IsHeld + " " + holds.IsTalking;
            holds.SetTalking(false);
            Check.Str("holds (G-d1): the night alone, under a page, the main menu, all let go while talking",
                night + " | " + two + " | " + menu + " | " + talk + " " + holds.IsTalking,
                "True True False | False True | True False | False True False");

            // THE CORE'S STAGES WITHOUT A PICTURE: no loop joined, the touch and the expiry still ran this frame.
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw1, 1);
            TickStub tick = new TickStub { Session = session };
            NoPictureStages stages = new NoPictureStages();

            session.BeginFrame(new UWFrameInput(0.125, false, false));
            session.Ports.Stages = stages;
            session.Tick();
            Check.Str("stages (G-d1, G-f3d-1): with no picture joined the touch, the expiry and the rocks ran (a second call is "
                + "refused), no picture asked before or after",
                session.StepFlightTouch() + "/" + session.StepAnimationExpiry() + "/" + session.StepRockGather()
                + " " + stages.Asked, "False/False/False 0");

            // THE SHAKE ON THE SESSION CLOCK: 20 rounds a second of game time, none while held; a combat shake of
            // level 1 (duration 5) runs five rounds of strength 1 (the idle tremor's 1, the counter / 8 is 0), then the
            // counter's wrap is the jolt (255 / 8, at most 3, plus 1) and the view rests. A frame of 0.05 s is 12 or 13
            // PIT ticks, so one frame of the nine holds the round before it (the jolt shown twice).
            UWGameSession shaken = new UWGameSession(UWGameProfiles.Uw1, 1);
            UWShakeRounds shake = shaken.PlayerState.Shake;
            List<string> strengths = new List<string>();

            shake.Start(UWShakeRounds.CombatChannel, 5);
            shaken.BeginFrame(new UWFrameInput(0.2, true, false));
            strengths.Add("held " + shake.Strength + " " + shake.IsShaking);

            for (int frame = 0; frame < 9; frame++)
            {
                shaken.BeginFrame(new UWFrameInput(0.05, false, false));
                strengths.Add(shake.Strength.ToString());
            }

            Check.Str("shake (G-d2): a round each 1/20 second of game time, held nothing; the counter's last round is the jolt",
                string.Join(" ", strengths) + " " + shake.IsShaking, "held 0 True 1 1 1 1 1 4 4 0 0 False");

            // THE SECOND GAME'S PARALYSIS: one step down a second of game time.
            UWPlayerRecordUw2 file = UWPlayerRecordUw2.Create(new byte[UWPlayerFile.Uw2RecordSize], 1,
                new byte[UWPlayerFile.WorkspaceHeaderSize]);
            UWParalysisClockUw2 paralysis = new UWParalysisClockUw2();
            List<string> left = new List<string>();

            file.SetParalysis(3);

            foreach (int ticks in new[] { 0, 200, 100, 256, 600 })
            {
                paralysis.Advance(file, ticks);
                left.Add(file.Paralysis.ToString());
            }

            Check.Str("paralysis uw2 (G-d2): a step down a second of game time, none in a held frame", string.Join(" ", left),
                "3 3 2 1 0");
        }

        /// <summary>A game is left (UWProgramRun.EndGame): the world's holds and the talking flag go with it.</summary>
        private static void CheckGe1BeginAndEnd()
        {
            UWProgramRun run = new UWProgramRun();
            UWClockHolds holds = run.ClockHolds;

            holds.Hold(UWClockHolds.ConversationHold);
            holds.SetTalking(true);

            string before = holds.IsHeld + " " + holds.IsTalking;

            run.EndGame();
            Check.Str("end of a game (G-e1): the holds and the talking flag are gone", before + " | " + holds.IsHeld + " " + holds.IsTalking,
                "True True | False False");
        }

        /// <summary>
        /// G-e3: the knowledge, the second game's sleeper's feet, the attack state and the pending spell are a session's - a
        /// new session has its own (the feet -1); a controller over the session player's state follows the current
        /// session; the session player's Clear (the scene going) keeps the attack state.
        /// </summary>
        private void CheckGe3SessionState()
        {
            UWGameSession before = Session;

            try
            {
                UWGameSession first = new UWGameSession(UWGameProfiles.Uw1, 1);
                UWGameSession second = new UWGameSession(UWGameProfiles.Uw2, 2);
                List<string> seen = new List<string>();

                seen.Add((first.Knowledge != second.Knowledge) + " " + first.SleeperFeetZPos + " "
                    + (first.PlayerState.Attack != second.PlayerState.Attack) + " "
                    + (first.PlayerState.PendingSpell != second.PlayerState.PendingSpell));

                UWPlayerAttackController controller = new UWPlayerAttackController(() => Session.PlayerState.Attack);

                Session = first;
                bool firstMatches = controller.State == first.PlayerState.Attack;
                Session = second;
                seen.Add(firstMatches + " " + (controller.State == second.PlayerState.Attack));

                UWPlayerAttackState attack = second.PlayerState.Attack;
                second.PlayerState.Clear();
                seen.Add((second.PlayerState.Attack == attack).ToString());

                Check.Str("session state (G-e3): knowledge, feet, attack and spell a session's own; the controller follows the "
                    + "current session; Clear keeps the attack state", string.Join(" | ", seen), "True -1 True True | True True | True");
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>A scene with no tick loop joined.</summary>
        private sealed class NoPictureStages : IUWStagesPort
        {
            public int Asked;

            public bool Has(UWTickStage stage) => false;

            public bool Before(UWTickStage stage)
            {
                Asked++;

                return false;
            }

            public void After(UWTickStage stage, bool result)
            {
                Asked++;
            }
        }

        /// <summary>The steps any picture may call run once a frame - the flights' touch, the rocks, the animations'
        /// expiry - and the expiry ends each animation when the running ticks reach it, in the order they were put in: one
        /// that goes leaves the world, one that stops leaves only the list; none on a held frame.</summary>
        private void CheckOncePerFrameSteps()
        {
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw1, 1);
            TickStub tick = new TickStub { Session = session };
            List<string> seen = new List<string>();

            session.BeginFrame(new UWFrameInput(0.125, false, false));
            seen.Add("touch " + session.StepFlightTouch() + "/" + session.StepFlightTouch());
            seen.Add("rocks " + session.StepRockGather() + "/" + session.StepRockGather());
            seen.Add("expiry " + session.StepAnimationExpiry() + "/" + session.StepAnimationExpiry());
            session.BeginFrame(new UWFrameInput(0.125, false, false));
            seen.Add("next frame " + session.StepFlightTouch() + "/" + session.StepRockGather() + "/"
                + session.StepAnimationExpiry());
            Check.Str("once a frame: each step runs at its first call in a frame only", string.Join(", ", seen),
                "touch True/False, rocks True/False, expiry True/False, next frame True/True/True");

            FakeWorld world = new FakeWorld(_context) { Level = new UWLevel(0) { TileData = OpenMap() } };
            UWObject blood = new UWObject(0x1C0);
            UWObject stays = new UWObject(0x1C1);
            UWObject later = new UWObject(0x1C2);
            List<string> ended = new List<string>();

            tick.World = world;
            session.Expiries.Add(blood, session.Clock.RunTicks, 0x40, true);
            session.Expiries.Add(stays, session.Clock.RunTicks, 0x20, false);
            session.Expiries.Add(later, session.Clock.RunTicks, 0x80, true);

            for (int frame = 0; frame < 6; frame++)
            {
                bool held = frame == 1;

                tick.IsClockHeld = held;
                session.BeginFrame(new UWFrameInput(0.125, held, false));
                session.StepAnimationExpiry();

                List<string> these = new List<string>();

                foreach (UWObject endedThing in session.Expiries.Ended)
                    these.Add(endedThing.ID.ToString("X") + (session.Expiries.Removed.Contains(endedThing) ? " gone" : " stops"));

                ended.Add(frame + (held ? " held" : "") + ": " + string.Join("+", these));
            }

            tick.IsClockHeld = false;
            Check.Str("animation expiry: what ended in each frame (32 running ticks a frame), what the world removed",
                string.Join(", ", ended) + "; " + string.Join(" ", world.Log) + "; left " + session.Expiries.Count,
                "0: 1C1 stops, 1 held: , 2: 1C0 gone, 3: , 4: 1C2 gone, 5: ; remove 448 remove 450; left 0");
        }

        /// <summary>E4-6: the Void's step - its ticks on the world's running time on level 9 only, the drain through the
        /// session player's vitals, none while the view is off, none in the second game.</summary>
        private void CheckVoidStep()
        {
            UWGameSession before = Session;

            try
            {
                foreach (IUWGameProfile game in new IUWGameProfile[] { UWGameProfiles.Uw1, UWGameProfiles.Uw2 })
                {
                    UWGameSession session = new UWGameSession(game, 1);
                    TickStub tick = new TickStub { Session = session };
                    UWPlayerVitals vitals = WoundedVitals(new FakeVitalsHost());
                    List<string> seen = new List<string>();
                    int effects = 0;
                    int drained = 0;

                    Session = session;
                    session.PlayerState.TakeVitals(vitals, null);
                    vitals.ApplyConversationValues(vitals.Needs.Hunger, 200, vitals.CurrentMana, vitals.Poison);
                    session.VoidEffectDue += effect => { effects++; drained += effect.Drain; };

                    void Frames(string what, int frames)
                    {
                        int ticks = 0;
                        bool inVoid = false;

                        for (int frame = 0; frame < frames; frame++)
                        {
                            session.BeginFrame(new UWFrameInput(0.125, tick.IsClockHeld, false));
                            session.StepScheduler();
                            inVoid = session.StepVoid();
                            ticks += session.VoidTicks;
                        }

                        seen.Add(what + " " + (inVoid ? "in" : "out") + " " + ticks);
                    }

                    tick.LevelIndex = 0;
                    Frames("level-1", 8);
                    tick.LevelIndex = session.Rules.Levels.Void;
                    Frames("void", 80);
                    tick.IsViewShown = false;
                    Frames("view-off", 8);
                    tick.IsViewShown = true;
                    tick.IsClockHeld = true;
                    Frames("held", 8);
                    tick.IsClockHeld = false;
                    Frames("void-again", 8);

                    Check.Str("Void step, " + game.Game + ": ticks per stretch, the effects, the drain from 200 hit points",
                        string.Join(", ", seen) + "; " + effects + " effect(s), drained " + drained + ", hp " + vitals.CurrentHP
                            + "; compass " + tick.CompassSteps + (tick.CompassFrozen ? " still" : " free"),
                        game.Game == UWGame.Uw2
                            ? "level-1 out 0, void out 0, view-off out 0, held out 0, void-again out 0; 0 effect(s), drained 0, hp 200; compass 0 free"
                            : "level-1 out 0, void in 320, view-off in 0, held in 0, void-again in 32; 11 effect(s), drained 20, hp 180; compass 11 still");
                }
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>E4-2: the player's step runs the session's host, in the host's own order; nothing without one.</summary>
        private void CheckPlayerStep()
        {
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw1, 1);

            session.BeginFrame(new UWFrameInput(0.125, false, false));
            Check.Bool("player step: no host in the session - nothing runs", session.StepPlayer(), false);

            HostPolicyStub policy = new HostPolicyStub { Vitals = WoundedVitals(new FakeVitalsHost()), FrameTicks = 0 };
            UWPlayerHost host = new UWPlayerHost(Session, false, UWPlayerTick.PitTicks);

            host.Use(policy);
            session.PlayerState.TakeHost(host);

            bool ran = session.StepPlayer();

            Check.Str("player step: the session's host runs its frame, its parts in the host's order",
                ran + ": " + string.Join(", ", policy.Calls), "True: start, time, clock 0 at 0, counted 0, ran 0 spell 0");
        }

        /// <summary>The Void's port with a set answer - and the setter of the session's facts the tick
        /// reads where they are kept: the clock's hold and the talking (UWClockHolds), the world built, the level and its
        /// index (UWSessionWorld), the blink (UWSessionBlack). Given a session it starts with a world built
        /// on level 1.</summary>
        private sealed class TickStub : IUWVoidPort
        {
            private const string CheckHold = "tick check";

            private UWGameSession _session;

            public UWGameSession Session
            {
                get { return _session; }
                set
                {
                    _session = value;
                    _session.World.HasWorld = true;
                    _session.World.UseWorldForChecks(_world);
                    _session.World.Traps.UseLateTriggersForChecks(_lateTriggers);
                    _session.Ports.Void = this;

                    if (_session.World.LevelIndex < 0)
                        _session.World.LevelIndex = 0;
                }
            }

            public bool IsClockHeld
            {
                get { return _session.Program.ClockHolds.IsHeldBy(CheckHold); }
                set
                {
                    if (value)
                        _session.Program.ClockHolds.Hold(CheckHold);
                    else
                        _session.Program.ClockHolds.Release(CheckHold);
                }
            }

            public bool IsTalking
            {
                get { return _session.Program.ClockHolds.IsTalking; }
                set { _session.Program.ClockHolds.SetTalking(value); }
            }

            public bool HasWorld
            {
                get { return _session.World.HasWorld; }
                set { _session.World.HasWorld = value; }
            }

            public int LevelIndex
            {
                get { return _session.World.LevelIndex; }
                set { _session.World.LevelIndex = value; }
            }

            public bool IsLevelLoaded
            {
                get { return _session.World.CurrentLevel != null; }
                set { _session.World.CurrentLevel = value ? _session.World.CurrentLevel ?? new UWLevel(0) : null; }
            }

            /// <summary>A blink of the session's black with nothing to do at its black (no picture: nothing refuses it).</summary>
            public bool IsBlinking
            {
                get { return _session.Black.IsBlinking; }
                set
                {
                    if (value)
                        _session.Black.Blink(() => { }, null);
                    else
                        _session.Black.Drop();
                }
            }

            public bool IsViewShown { get; set; } = true;

            private IUWWorld _world;

            /// <summary>The check's world, put into the session in place of its core world (UWSessionWorld.UseWorldForChecks).</summary>
            public IUWWorld World
            {
                get { return _world; }
                set
                {
                    _world = value;

                    if (_session != null)
                        _session.World.UseWorldForChecks(value);
                }
            }

            private IUWLateTriggerHost _lateTriggers;

            /// <summary>The check's late triggers, put into the session in place of its own.</summary>
            public IUWLateTriggerHost LateTriggers
            {
                get { return _lateTriggers; }
                set
                {
                    _lateTriggers = value;

                    if (_session != null)
                        _session.World.Traps.UseLateTriggersForChecks(value);
                }
            }

            /// <summary>What the compass was told: the steps thrown, and whether it stands still now.</summary>
            public int CompassSteps { get; private set; }

            public bool CompassFrozen { get; private set; }

            public void ShowCompassStep(int step) => CompassSteps++;

            public void FreezeCompass(bool frozen) => CompassFrozen = frozen;
        }

        /// <summary>E4-5: the scheduler's gate (the talking of the creatures' step, the clock held now) and the first
        /// game's victory check (the talisman counter, the world, a victory or launch running, never the second game); since
        /// E4b-8 only when flagged (a new session, FlagVictoryCheck, the end trap's FlagEndGame), kept while it waits.</summary>
        private void CheckSchedulerAndVictorySteps()
        {
            UWGameSession before = Session;

            try
            {
                foreach (IUWGameProfile game in new IUWGameProfile[] { UWGameProfiles.Uw1, UWGameProfiles.Uw2 })
                {
                    UWGameSession session = new UWGameSession(game, 1);
                    TickStub tick = new TickStub { Session = session };
                    List<string> seen = new List<string>();

                    Session = session;

                    // The frame as the tick runs it: the victory check first (before the doors), then the
                    // creatures and the scheduler.
                    void Frame(string what)
                    {
                        session.BeginFrame(new UWFrameInput(0.125, false, false));

                        UWVictoryOutcome found = session.StepVictory();

                        session.StepCreatures();

                        if (what == "talk-after-walk")
                            tick.IsTalking = true;

                        if (what == "held-after-walk")
                            tick.IsClockHeld = true;

                        bool runs = session.StepScheduler();

                        seen.Add(what + " " + (runs ? "runs" : "-") + (found != UWVictoryOutcome.None ? " " + found : "")
                            + (session.VictoryCheckDue ? " due" : ""));
                        tick.IsTalking = false;
                        tick.IsClockHeld = false;
                    }

                    bool uw1 = game.Game == UWGame.Uw1;

                    // A new session is a full refresh: the check runs once and finds nothing at 8.
                    session.Quests.Set(UWEndgameRules.TalismanQuestFlag, 8);
                    Frame("counter-8");
                    Frame("talk-after-walk");
                    Frame("held-after-walk");

                    // The counter at 0 without the flag: nothing; flagged, the check waits for a running frame
                    // with the world built.
                    session.Quests.Set(UWEndgameRules.TalismanQuestFlag, 0);
                    Frame("counter-0");
                    session.FlagVictoryCheck();
                    tick.HasWorld = false;
                    Frame("no-world");
                    tick.HasWorld = true;
                    tick.IsTalking = true;
                    Frame("talking");
                    tick.IsTalking = false;
                    tick.IsClockHeld = true;
                    Frame("held");
                    tick.IsClockHeld = false;
                    Frame("flagged");
                    Frame("again");

                    // A victory running spends the flag and finds nothing; the end trap plays the victory.
                    session.FlagVictoryCheck();
                    session.Flow.BeginEnding();
                    Frame("victory-running");
                    session.Flow.EndEnding();
                    session.FlagEndGame(1);
                    Frame("end-trap");

                    Check.Str("scheduler and victory steps, " + game.Game + ": the world runs, the victory only when flagged",
                        string.Join(", ", seen),
                        "counter-8 runs, talk-after-walk runs, held-after-walk -, counter-0 runs, no-world runs" + (uw1 ? " due" : "")
                        + ", talking -" + (uw1 ? " due" : "") + ", held -" + (uw1 ? " due" : "") + ", flagged runs" + (uw1 ? " Launch" : "") + ", again runs, victory-running runs, end-trap runs" + (uw1 ? " Win" : ""));
                }
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>E4-4: the creatures' step - the clock's units of a running frame, none in a conversation (the clock
        /// left as it was), the easy move's fixed step, the Speed flag without the spell.</summary>
        private static void CheckCreaturesStep()
        {
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw1, 1);
            TickStub tick = new TickStub { Session = session };
            List<string> seen = new List<string>();

            session.BeginFrame(new UWFrameInput(0.125, false, false));
            seen.Add("frame " + session.StepCreatures());
            tick.IsTalking = true;
            session.BeginFrame(new UWFrameInput(0.125, false, false));
            seen.Add("talking " + session.StepCreatures());
            tick.IsTalking = false;
            seen.Add("fixed " + session.StepCreaturesFixed());
            session.BeginFrame(new UWFrameInput(0.125, true, false));
            seen.Add("held " + session.StepCreatures());

            Check.Str("creatures' step: the clock's units - a running frame, talking, the easy move, a held frame; Speed",
                string.Join(", ", seen) + "; " + session.PlayerHasSpeed, "frame 2, talking 0, fixed 4, held 0; False");
        }

        /// <summary>E4b-2: the mobiles' walk over the live active list - an entry taken out in its step gets the last one in its
        /// place, walked next; an entry added in a step is walked in the same walk; a list that keeps refilling stops at the
        /// guard.</summary>
        private static void CheckActiveListWalk()
        {
            List<int> list = new List<int> { 1, 5, 7, 9, 11 };
            List<int> walked = new List<int>();

            UWGameSession.WalkActiveList(list, index =>
            {
                walked.Add(index);

                if (index == 7)
                    UWLevArkCodec.RemoveActiveMobile(list, 7);

                if (index == 9)
                    UWLevArkCodec.AddActiveMobile(list, 13);
            });

            List<int> endless = new List<int> { 3 };
            int steps = UWGameSession.WalkActiveList(endless, index => UWLevArkCodec.AddActiveMobile(endless, index + 1));

            Check.Str("active list walk: the order walked, the list after; a refilling list's steps",
                string.Join(",", walked) + " / " + string.Join(",", list) + "; " + steps + (UWGameSession.WalkActiveList(null, null) == 0 ? ", none" : ""),
                "1,5,7,11,9,13 / 1,5,11,9,13; 1024, none");
        }

        /// <summary>E4-3: the death's detection - Died marks it pending, each game's gates keep it, a heal in the
        /// meantime takes it back, vitals taken at zero count, the Void's rearm.</summary>
        private void CheckDeathStep()
        {
            foreach (IUWGameProfile game in new IUWGameProfile[] { UWGameProfiles.Uw1, UWGameProfiles.Uw2 })
            {
                UWGameSession session = new UWGameSession(game, 1);
                TickStub tick = new TickStub { Session = session };
                UWPlayerVitals vitals = WoundedVitals(new FakeVitalsHost());
                List<string> seen = new List<string>();
                int dueCount = 0;

                session.DeathWatch.DeathDue += () => dueCount++;
                session.PlayerState.TakeVitals(vitals, null);

                void Step(string what)
                {
                    bool due = session.StepDeathDetection();

                    seen.Add(what + " " + (due ? "due" : session.DeathWatch.IsPending ? "pending" : "-"));
                }

                void Hp(int hp)
                {
                    vitals.ApplyConversationValues(vitals.Needs.Hunger, hp, vitals.CurrentMana, vitals.Poison);
                }

                Step("alive");
                Hp(0);
                tick.HasWorld = false;
                Step("dead,no-world");
                tick.HasWorld = true;
                session.Flow.BeginEnding();
                Step("victory");
                session.Flow.EndEnding();
                tick.IsTalking = true;
                Step("talking");
                tick.IsTalking = false;
                Step("open");
                Step("again");
                Hp(5);
                Hp(0);
                Hp(5);
                Step("healed");
                Hp(0);
                session.Flow.BeginDeath();
                Step("flow-running");
                session.Flow.EndDeath();
                Step("flow-done");
                Hp(5);
                Hp(0);
                tick.IsTalking = true;
                Step("dead,talking");
                tick.IsTalking = false;
                Step("talk-over");
                session.DeathWatch.Rearm();
                Step("rearmed");

                UWPlayerVitals atZero = WoundedVitals(new FakeVitalsHost());

                atZero.ApplyConversationValues(atZero.Needs.Hunger, 0, atZero.CurrentMana, atZero.Poison);
                session.PlayerState.TakeVitals(atZero, null);
                Step("new-vitals-at-zero");

                Check.Str("death step, " + game.Game + ": each frame's detection and the deaths told",
                    string.Join(", ", seen) + "; told " + dueCount, game.Game == UWGame.Uw2
                        ? "alive -, dead,no-world due, victory -, talking -, open -, again -, healed -, flow-running pending, flow-done due, "
                            + "dead,talking pending, talk-over due, rearmed due, new-vitals-at-zero due; told 5"
                        : "alive -, dead,no-world pending, victory pending, talking due, open -, again -, healed -, flow-running pending, "
                            + "flow-done due, dead,talking due, talk-over -, rearmed due, new-vitals-at-zero due; told 5");
                session.DeathWatch.Release();
            }
        }

        /// <summary>E4-1: the doors' step feeds the frame's fine ticks, none without a level, none on a held frame.</summary>
        private static void CheckDoorsStep()
        {
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw1, 1);
            TickStub tick = new TickStub { Session = session, IsLevelLoaded = true };
            List<string> seen = new List<string>();

            session.BeginFrame(new UWFrameInput(0.125, false, false));
            seen.Add(session.StepDoors() + "/" + session.World.Doors.Fed);
            tick.IsLevelLoaded = false;
            session.BeginFrame(new UWFrameInput(0.125, false, false));
            seen.Add(session.StepDoors() + "/" + session.World.Doors.Fed);
            tick.IsLevelLoaded = true;
            session.BeginFrame(new UWFrameInput(0.125, true, false));
            seen.Add(session.StepDoors() + "/" + session.World.Doors.Fed);
            session.BeginFrame(new UWFrameInput(0.125, false, false));
            seen.Add(session.StepDoors() + "/" + session.World.Doors.Fed);

            Check.Str("doors' step: fed/counted - running, no level, held, running", string.Join(" ", seen),
                "8192/8192 0/8192 0/8192 8192/16384");
        }
    }
}
