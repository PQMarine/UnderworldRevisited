using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE STAGES RUN FROM THE SESSION: every rule stage of the
    /// running game runs its rule whether a picture joined or not, the pictures only follow (their Before is their own
    /// work, their After comes for those that went on); each game runs only its own stages. The engine parts of the
    /// stages are the session's steps: the pending move carried out through the session's travel seat (with
    /// or without a scene), the victory's end and the journey into the void (no scene: the flight without a camera), the
    /// death's flow started with the session's facts over the scene's death seat (none: the death waits), the second
    /// game's vitals begun from the session's data.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>Stages whose pictures are joined; Before answers as set, the calls are written down.</summary>
        private sealed class RecordingStages : IUWStagesPort
        {
            public readonly Dictionary<UWTickStage, bool> Joined = new Dictionary<UWTickStage, bool>();

            public readonly List<string> Log = new List<string>();

            public bool Has(UWTickStage stage) => Joined.ContainsKey(stage);

            public bool Before(UWTickStage stage)
            {
                Log.Add("before " + stage);

                return Joined[stage];
            }

            public void After(UWTickStage stage, bool result)
            {
                Log.Add("after " + stage + " " + result);
            }
        }

        private void CheckSessionTick(CheckContext context)
        {
            Check.Group("Session tick (G-f3d: the stages run from the session's facts, the pictures follow; the attack a stage)");

            UWGameSession before = Session;

            try
            {
                CheckTickStagesOfGames();
                CheckTickPicturesFollow();
                CheckTickNewPlayerPos(context.Data);
                CheckTickDeath();
                CheckTickVitalsUw2(context.Data);

                if (context.Data != null && context.Data.Session.World.Levels != null)
                {
                    CheckTickVictory(context.Data);
                    CheckTickAttack(new DataImport(context.DataPath, null, null, UWGameProfiles.Uw1));
                }
                else
                {
                    Check.Pass("session tick: the attack", "no data here: skipped");
                }

                if (context.Uw2DataPath != null)
                    CheckTickHandUw2(new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2));
                else
                    Check.Pass("session tick: the second game's hand", "no second game here: skipped");
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>The stages with a rule of the session, each game's in the tick's order.</summary>
        private static void CheckTickStagesOfGames()
        {
            string Rules(UWGame game)
            {
                List<string> rules = new List<string>();

                foreach (UWTickStage[] part in new[] { UWTickOrder.Early, UWTickOrder.Late })
                {
                    foreach (UWTickStage stage in part)
                    {
                        if (UWTickOrder.HasRule(stage) && UWTickOrder.IsStageOf(game, stage))
                            rules.Add(stage.ToString());
                    }
                }

                return string.Join(" ", rules);
            }

            Check.Str("session tick: the first game's rule stages in the tick's order", Rules(UWGame.Uw1),
                "NewPlayerPos Victory Doors AnimationExpiry Movement MovementTriggers Black Creatures Flights RockGather Terrain "
                + "Weapon Death Character Void WeaponSteps WorldInput LateTriggers");
            Check.Str("session tick: the second game's rule stages in the tick's order", Rules(UWGame.Uw2),
                "NewPlayerPos Doors AnimationExpiry Movement MovementTriggers WorldViewUw2 Black Creatures Flights Terrain AttackUw2 Death "
                + "VitalsUw2 WorldInput LateTriggers GameScreenLateUw2");
        }

        /// <summary>A joined picture whose Before does not go on: the rule runs anyway, its After does not come; a picture
        /// of a stage without a rule follows with true; a stage of the other game does not run its rule.</summary>
        private void CheckTickPicturesFollow()
        {
            foreach (IUWGameProfile game in new IUWGameProfile[] { UWGameProfiles.Uw1, UWGameProfiles.Uw2 })
            {
                UWGameSession session = new UWGameSession(game, 1);
                TickStub tick = new TickStub { Session = session };
                RecordingStages stages = new RecordingStages();

                Session = session;
                stages.Joined[UWTickStage.RockGather] = false;
                stages.Joined[UWTickStage.MovementLate] = true;
                session.BeginFrame(new UWFrameInput(0.125, false, false));
                session.Ports.Stages = stages;
                session.Tick();

                // The late movement: a stage without a rule (every early stage of the first game has one).
                session.LateTick();

                Check.Str("session tick, " + game.Game + ": the pictures asked before, followed only where they went on; the "
                    + "rocks' rule ran in its game only (a second call refused)",
                    string.Join(", ", stages.Log) + " | rocks again " + session.StepRockGather(),
                    "before RockGather, before MovementLate, after MovementLate True | rocks again "
                    + (game.Game == UWGame.Uw1 ? "False" : "True"));
            }
        }

        /// <summary>The pending move: a dying player and a held frame keep it, the session's travel seat carries it out
        /// without a scene too.</summary>
        private void CheckTickNewPlayerPos(DataImport data)
        {
            if (data == null || data.Session.World.Levels == null)
            {
                Check.Pass("session tick: the pending move", "no data here: skipped");

                return;
            }

            UWGameSession session = new UWGameSession(UWGameProfiles.Uw2, 8);
            FakeTravelSeat seat = new FakeTravelSeat { Session = session, Levels = new List<UWLevel>(data.Session.World.Levels) };
            List<string> seen = new List<string>();

            Session = session;
            session.World.UseTravelSeatForChecks(seat);
            session.World.CurrentLevel = data.Session.World.Levels[0];
            session.Travel.Request(new UWTravelTarget { Level = 0, TileX = 9, TileY = 9 }, seat);
            seat.Take();

            session.BeginFrame(new UWFrameInput(0.125, false, false));
            session.Flow.BeginDeath();
            seen.Add("dying " + session.StepNewPlayerPos() + " " + session.Travel.HasPending);
            session.Flow.EndDeath();

            session.BeginFrame(new UWFrameInput(0.125, true, false));
            seen.Add("held " + session.StepNewPlayerPos() + " " + session.Travel.HasPending);

            session.BeginFrame(new UWFrameInput(0.125, false, false));
            seen.Add("no scene " + session.StepNewPlayerPos() + " " + session.Travel.HasPending + " [" + seat.Take() + "]");

            Check.Str("session tick: the pending move waits while dying and on a held frame; the session's travel seat carries "
                + "it out, without a scene too (G-f4c-1)", string.Join(" | ", seen),
                "dying False True | held False True | no scene True False [10/9 strict, place 11/9, setup]");
        }

        /// <summary>The death: without a level it waits; with one the session's seat takes it, for both games.</summary>
        private void CheckTickDeath()
        {
            foreach (IUWGameProfile game in new IUWGameProfile[] { UWGameProfiles.Uw1, UWGameProfiles.Uw2 })
            {
                UWGameSession session = new UWGameSession(game, 1);
                TickStub tick = new TickStub { Session = session };
                UWPlayerVitals vitals = WoundedVitals(new FakeVitalsHost());
                LoggingPresentation shown = new LoggingPresentation();

                Session = session;
                session.PlayerState.TakeVitals(vitals, null);
                session.World.LevelIndex = 2;
                vitals.ApplyConversationValues(vitals.Needs.Hunger, 0, vitals.CurrentMana, vitals.Poison);

                bool noLevel = session.StepDeath();
                bool pending = session.DeathWatch.IsPending;

                session.World.UseWorldForChecks(new FakeWorld(_context, new List<string>()) { SessionOf = session });
                session.Ports.Presentation = shown;
                session.Quests.Set(UWEndgameRules.TalismanQuestFlag, 8);

                bool taken = session.StepDeath();

                Check.Str("session tick, " + game.Game + ": the death waits without a level, then the session's seat takes it: the "
                    + "game's death theme at once, the final death's cutscene, the clock held",
                    noLevel + " " + pending + " | " + taken + " [" + string.Join(", ", shown.Log) + "] cutscene "
                    + session.Sequence.IsPlaying + " " + session.Sequence.Cutscene.ToString("X") + " "
                    + session.Program.ClockHolds.IsHeldBy(UWClockHolds.DeathHold),
                    "False True | True [theme " + game.Facts.Death.DeathTheme + "] cutscene True 103 True");
                session.Program.ClockHolds.Release(UWClockHolds.DeathHold);
                session.DeathWatch.Release();
                session.Flow.EndDeath();
            }
        }

        /// <summary>The second game's vitals begin at its stage from the session's data, not before the record and the data
        /// are there.</summary>
        private void CheckTickVitalsUw2(DataImport data)
        {
            if (data == null)
            {
                Check.Pass("session tick: the second game's vitals", "no data here: skipped");

                return;
            }

            UWGameSession session = new UWGameSession(UWGameProfiles.Uw2, 1);
            UWSessionPlayer player = session.PlayerState;
            List<string> seen = new List<string>();

            Session = session;
            session.BeginFrame(new UWFrameInput(0.125, false, false));
            seen.Add("no record " + session.StepVitalsUw2() + " " + (player.Vitals != null));

            player.Record.Replace(UWPlayerRecordUw2.NewCharacter(new UWNewCharacter(Session.Rules)
            {
                Name = "Selfcheck", CharacterClass = 5, Body = 3, Difficulty = 1, Strength = 25, Dexterity = 15, Intelligence = 14,
                Attack = 9, Defense = 7, Skills = new int[UWPlayerFile.SkillCount], MaxVitality = 35, MaxMana = 3
            }));
            seen.Add("no data " + session.StepVitalsUw2() + " " + (player.Vitals != null));

            session.World.Data = data;
            seen.Add("data " + session.StepVitalsUw2() + " " + (player.Vitals != null) + " " + player.IsSecondGameStartDue);

            Check.Str("session tick: the second game's vitals begin at its stage from the session's data, once the record is "
                + "there", string.Join(" | ", seen), "no record False False | no data False False | data True True False");
            player.Clear();
        }

        /// <summary>The first game's victory check acts: the end trap's victory plays the session's end; the counter at 0
        /// launches the journey on the session's world, through the port's camera.</summary>
        private void CheckTickVictory(DataImport data)
        {
            UWGameSession session = new UWGameSession(data.GameData, 0x1234);
            TickStub tick = new TickStub { Session = session };
            UWSessionWorld world = session.World;
            UWLevel level = data.Session.World.Levels[0];
            LoggingMoongatePort gate = new LoggingMoongatePort(new List<string>()) { HasCamera = false };
            List<string> seen = new List<string>();

            Session = session;
            world.EnterLevel(0, level, data);
            world.IsLevelBuilt = true;
            world.HasWorld = true;
            session.Quests.Set(UWEndgameRules.TalismanQuestFlag, 8);

            session.BeginFrame(new UWFrameInput(0.125, false, false));
            session.FlagEndGame(1);
            seen.Add("win " + session.StepVictoryAndAct() + " cutscene " + session.Sequence.Cutscene + " ending " + session.Flow.IsEnding);
            session.Sequence.End();
            seen.Add("no menu: ending " + session.Flow.IsEnding);
            session.Ports.Moongate = gate;

            session.Quests.Set(UWEndgameRules.TalismanQuestFlag, 0);
            session.FlagVictoryCheck();
            session.BeginFrame(new UWFrameInput(0.125, false, false));
            seen.Add("launch " + session.StepVictoryAndAct() + " " + session.Endgame.IsLaunching + " asked "
                + gate.Asked);

            Check.Str("session tick: the end trap's victory plays the session's end, which ends without a menu; the counter at 0 "
                + "launches on the session's world, the port asked for a camera, none given: the flight without one",
                string.Join(" | ", seen), "win Win cutscene 1 ending True | no menu: ending False | launch Launch True asked 1");
        }

        /// <summary>The attack's port, answering as set and writing down the blow's show, the let-go and the aim.</summary>
        private sealed class RecordingAttackPort : IUWAttackPort
        {
            public readonly List<string> Log = new List<string>();

            public UWStrikeResult Struck;

            public bool HoldsWeapon { get; set; }

            public bool HoldsAttack { get; set; }

            public bool IsBusy => false;

            public bool PressFree(in UWAttackFrameInput frame) => true;

            public bool CanBegin(in UWAttackFrameInput frame) => true;

            public void OnLetGo() { Log.Add("let go"); }

            public void WriteInput(UWSessionAttack attack) { Log.Add("devices"); }

            public void ShowStrike(UWStrikeResult result)
            {
                Struck = result;
                Log.Add("show " + result.Kind);
            }

            public void AimMissile(int speedByte, out int heading, out int pitch)
            {
                heading = 0x80;
                pitch = 2;
                Log.Add("aim");
            }

            public bool FightCommand { get; set; }

            public bool IsModal => false;
        }

        /// <summary>The weapon button as a run scripts it: down (the first frame), held, or up (the first frame up).</summary>
        private static UWAttackFrameInput AttackButton(bool down, bool held, bool up)
        {
            return new UWAttackFrameInput
            {
                WentDown = down, Held = held, WentUp = up, AimsAtWorld = true, PointerAimsAtWorld = true, PointerInWorld = true,
                Kind = AttackTypes.Slash, Column = UWAttackFrameInput.NoColumn
            };
        }

        /// <summary>One frame of the weapon's stages as the tick runs them: the attack, then the hand's steps.</summary>
        private static void AttackFrame(UWGameSession session)
        {
            session.BeginFrame(new UWFrameInput(1.0 / 30.0, false, false));
            session.Attack.Run();
            session.StepWeaponSteps();
        }

        /// <summary>
        /// THE ATTACK AS A STAGE OF THE SESSION: on a real first-game level without Unity - no vitals, no attack; the
        /// port's holds stop it (the weapon's hold the hand too); the written input takes its kind by the scheme's source at
        /// the run, a scripted frame in its place; then the fist drawn, pressed, held and let go beside a creature lands the
        /// blow on it through the port's show, and a bow with arrows aims at the hold and shoots on the release.
        /// </summary>
        private void CheckTickAttack(DataImport data)
        {
            UWLevel level = data.Session.World.Levels[0];
            UWGameSession session = new UWGameSession(data.GameData, 0x51A);
            UWSessionPlayer player = session.PlayerState;
            UWSessionWorld world = session.World;
            RecordingAttackPort port = new RecordingAttackPort();

            Session = session;
            session.Program.Script.Attack = null;

            bool noVitals = session.Attack.Run();

            world.Actors.BuildFrom(level, data.GameData.ObjectClassProperties, data.GameData.CommonObjectProperties, UWGame.Uw1,
                ActorWorld(data, level), session);
            world.EnterLevel(0, level, data);
            world.MakeMotion(data);
            world.Bodies.MakeAllFor(level, data.GameData.CommonObjectProperties);
            world.IsLevelBuilt = true;
            player.MakeMotion(world.Motion, data.GameData.CommonObjectProperties);
            player.Record.Replace(UWPlayerRecordUw1.NewCharacter(new UWNewCharacter(Session.Rules)
            {
                Name = "Selfcheck", Strength = 20, Dexterity = 18, Intelligence = 16, MaxVitality = 35, MaxMana = 4,
                Skills = new int[UWPlayerFile.SkillCount]
            }));

            UWPlayerVitals vitals = player.BeginFirstGame(data);

            vitals.Initialise(UWPlayerVitals.StartValues.Default, player.Record.FileUw1);
            vitals.Skills.SetSkillByNumber(StrikeAttackSkillNumber, StrikeAttackSkill);

            UWInventoryModel inventory = player.MakeInventory(() => data, () => level);

            // THE HOLDS: the weapon's stops the attack and the hand, the attack's only the attack.
            session.Ports.Attack = port;
            port.HoldsWeapon = true;
            session.BeginFrame(new UWFrameInput(1.0 / 30.0, false, false));

            string holds = "weapon " + session.Attack.Run() + " " + session.StepWeaponSteps();

            port.HoldsWeapon = false;
            port.HoldsAttack = true;
            holds += " | attack " + session.Attack.Run() + " " + session.StepWeaponSteps();
            port.HoldsAttack = false;

            Check.Str("session tick: no attack without the vitals; the port's weapon hold stops the attack and the hand, its "
                + "attack hold the attack only", noVitals + " | " + holds, "False | weapon False False | attack False True");

            // THE DEVICES are read once a frame, not under a hold.
            session.Attack.ReadInput();

            string read = string.Join(", ", port.Log);

            port.HoldsAttack = true;
            session.Attack.ReadInput();
            port.HoldsAttack = false;
            port.HoldsWeapon = true;
            session.Attack.ReadInput();
            port.HoldsWeapon = false;
            Check.Str("session tick: the port's devices are read, not while it holds the weapon or the attack",
                read + " | " + port.Log.Count, "devices | 1");
            port.Log.Clear();

            // THE INPUT: the kind by the scheme's source at the run (the view's pitch the session's), a scripted frame instead.
            session.Attack.TakeInput(AttackButton(true, true, false), UWAttackKindSource.ViewPitch, 0.5f, 0.5f, 0.5f);

            AttackTypes byPitch = session.Attack.Frame().Kind;

            session.Program.Script.Attack = new UWAttackFrameInput { Kind = AttackTypes.Stab };

            AttackTypes scripted = session.Attack.Frame().Kind;

            session.Program.Script.Attack = null;
            session.Attack.TakeNoInput();
            Check.Str("session tick: the written input's kind by the view's pitch at the run, a scripted frame in its place",
                byPitch + " " + scripted, UWPlayerAttackState.KindOfViewPitch(player.ViewPitch) + " " + AttackTypes.Stab);

            // THE BLOW: south of a creature, facing it, the fist drawn.
            UWNpc target = null;
            int x8 = 0;
            int y8 = 0;

            foreach (UWCreatureActor actor in world.Actors.Active)
            {
                UWNpc npc = actor.Npc;

                if (npc == null)
                    continue;

                x8 = (npc.RecordTileX << 3) + npc.FineX;
                y8 = (npc.RecordTileY << 3) + npc.FineY - 4;

                UWTile from = level.GetTile(x8 >> 3, y8 >> 3);

                if (y8 >= 0 && from != null && from.TileType != UWTile.TileTypeEnum.solid)
                {
                    target = npc;
                    break;
                }
            }

            Check.Bool("session tick: a creature with room south of it on level 1", target != null, true);

            if (target == null)
                return;

            player.Motion.PlaceInTile(x8 >> 3, y8 >> 3);
            player.Motion.Params.X = (x8 << 5) + 0x10;
            player.Motion.Params.Y = (y8 << 5) + 0x10;
            player.Motion.CameraYaw = 0;
            player.DrawWeapon(true);

            int frames = 0;

            while (!player.Swing.IsReady && frames++ < 120)
                AttackFrame(session);

            bool ready = player.Swing.IsReady;
            bool held = false;

            session.Program.Script.Attack = AttackButton(true, true, false);
            AttackFrame(session);
            session.Program.Script.Attack = AttackButton(false, true, false);

            for (frames = 0; frames < 120 && !held; frames++)
            {
                AttackFrame(session);
                held = player.Swing.Point == UWSwingPoint.Hold;
            }

            for (int charge = 0; charge < 10; charge++)
                AttackFrame(session);

            session.Program.Script.Attack = AttackButton(false, false, true);
            AttackFrame(session);
            session.Program.Script.Attack = AttackButton(false, false, false);

            for (frames = 0; frames < 120 && port.Struck == null; frames++)
                AttackFrame(session);

            UWStrikeResult struck = port.Struck;
            bool onTarget = struck != null && struck.Target != null && struck.Target.ID == target.ItemId
                && (struck.Kind == UWStrikeKind.Hit || struck.Kind == UWStrikeKind.Blocked);

            Check.Bool("session tick: the fist drawn (" + ready + "), pressed, held to the hold (" + held + "), charged and let "
                + "go lands the blow on the creature through the port's show (" + string.Join(", ", port.Log) + ")",
                ready && held && onTarget, true);

            // THE SHOT: a bow and arrows, pressed, held to the aim, let go with the pointer in the world: one flight, one arrow.
            int bow = -1;

            for (int id = UWObjectMechanics.FirstAmmunitionObjectId; id <= UWObjectMechanics.FirstAmmunitionObjectId + 0xF && bow < 0; id++)
            {
                if (data.Session.PlayerRangedRules.TryGetAmmunitionId(id, out int ammunition) && ammunition == UWObjectMechanics.FirstAmmunitionObjectId + 2)
                    bow = id;
            }

            UWObject arrows = new UWObject((ushort)(UWObjectMechanics.FirstAmmunitionObjectId + 2)) { Quality = 0x21, HasQuantity = true, Quantity = 3 };

            inventory.EquipSlots[(int)inventory.MainHandSlot] = new UWObject((ushort)bow);
            inventory.TryAddToBackpack(arrows);
            port.Log.Clear();
            player.Motion.CameraYaw = 0x8000;

            int flights = world.Motion.Mobile.FlightCount;

            session.Program.Script.Attack = AttackButton(true, true, false);
            AttackFrame(session);
            session.Program.Script.Attack = AttackButton(false, true, false);

            for (frames = 0; frames < 120 && !session.Attack.IsAiming; frames++)
                AttackFrame(session);

            bool aiming = session.Attack.IsAiming;

            session.Program.Script.Attack = AttackButton(false, false, true);
            AttackFrame(session);
            session.Program.Script.Attack = null;

            Check.Str("session tick: the bow aims at the hold and shoots on the release, the port's aim asked: a flight, an "
                + "arrow taken", aiming + " " + (world.Motion.Mobile.FlightCount - flights) + " " + arrows.Quantity + " ["
                + string.Join(", ", port.Log) + "]", "True 1 2 [aim, let go]");
            player.Clear();
        }

        /// <summary>The second game's hand at its late stage: no fight command - it stays put away; the session's fight
        /// command draws it to ready without a port; a port that puts it away (the
        /// modern conversation) sheathes it; it is the attack's hand.</summary>
        private void CheckTickHandUw2(DataImport data)
        {
            UWGameSession session = new UWGameSession(data.GameData, 1);
            UWWeaponStepsUw2 steps = session.PlayerState.StepsUw2;
            RecordingAttackPort port = new RecordingAttackPort { FightCommand = false };

            Session = session;
            session.World.Data = data;

            // A record: the drawn weapon is its bit (UWSessionPlayer.IsWeaponDrawn).
            session.Start.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Hand" });

            void Run(System.Func<bool> done)
            {
                for (int frame = 0; frame < 120 && !done(); frame++)
                {
                    session.BeginFrame(new UWFrameInput(1.0 / 30.0, false, false));
                    session.StepWeaponUw2();
                }
            }

            Run(() => false);

            string alone = steps.State.ToString();

            session.Command.PickFight();
            Run(() => steps.IsReady);

            string drawn = steps.State + " " + steps.Kind;

            session.Ports.Attack = port;
            Run(() => steps.IsHidden);

            Check.Str("session tick: the second game's hand stays put away without a fight command, the session's fight command "
                + "draws the fist ready without a port, a port that puts it away sheathes it; the attack swings it",
                alone + " " + session.Command.IsFight + " " + drawn + " " + steps.State + " "
                + ReferenceEquals(session.Attack.Hand, steps),
                "Hidden True Ready " + UWWeaponStepsUw2.FistKind + " Hidden True");

            // A BEGUN STRIKE ENDS with every change of the fight mode, the icon's and the weapon hand's.
            // The attack needs the vitals.
            session.PlayerState.BeginSecondGame(data);
            session.Ports.Attack = new RecordingAttackPort { FightCommand = true };

            string Swing(System.Action change)
            {
                session.Command.PickFight();
                Run(() => steps.IsReady);

                session.Program.Script.Attack = AttackButton(true, true, false);
                session.Attack.Run();
                session.Program.Script.Attack = AttackButton(false, true, false);
                session.Attack.Run();

                string under = session.Attack.Controller.Phase + " " + steps.IsSwinging;

                change();
                session.Program.Script.Attack = null;

                return under + " -> " + session.Attack.Controller.Phase + " " + steps.IsSwinging;
            }

            Check.Str("session tick: the second game's strike under way ends with the fight icon and with the weapon hand",
                Swing(() => session.Command.Choose(UWCommandMode.Look)) + ", " + Swing(session.Command.ToggleFight),
                "Raising True -> None False, Raising True -> None False");
        }
    }
}
