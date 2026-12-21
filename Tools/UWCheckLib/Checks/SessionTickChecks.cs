using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE STAGES RUN FROM THE SESSION (cleanup plan 2, phase G step G-f3d-1, 2026-12-19; D157 (a)): every rule stage of the
    /// running game runs its rule whether a picture joined or not, the pictures only follow (their Before is their own
    /// work, their After comes for those that went on); each game runs only its own stages. The calls that were the
    /// stages' engine parts are the session's steps: the pending move carried out through the session's travel seat (with
    /// or without a scene since G-f4c-1), the victory's end and the journey into the void (no scene: the flight without a camera), the
    /// death's flow started with the session's facts over the scene's death seat (none: the death waits), the second
    /// game's vitals begun from the session's data.
    /// </summary>
    public static partial class SelfChecks
    {
        /// <summary>Stages whose pictures are joined; Before answers as set, the calls are written down.</summary>
        private sealed class RecordingStages : IUWTickStages
        {
            public readonly Dictionary<UWTickStage, bool> Joined = new Dictionary<UWTickStage, bool>();

            public readonly List<string> Log = new List<string>();

            public bool Has(UWTickStage peStage) => Joined.ContainsKey(peStage);

            public bool Before(UWTickStage peStage)
            {
                Log.Add("before " + peStage);

                return Joined[peStage];
            }

            public void After(UWTickStage peStage, bool pbResult)
            {
                Log.Add("after " + peStage + " " + pbResult);
            }
        }

        private static void fCheckSessionTick(CheckContext pOContext)
        {
            Check.Group("Session tick (G-f3d: the stages run from the session's facts, the pictures follow; the attack a stage)");

            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                fCheckTickStagesOfGames();
                fCheckTickPicturesFollow();
                fCheckTickNewPlayerPos(pOContext.Data);
                fCheckTickDeath();
                fCheckTickVitalsUw2(pOContext.Data);

                if (pOContext.Data != null && pOContext.Data.Levels != null)
                {
                    fCheckTickVictory(pOContext.Data);
                    fCheckTickAttack(new DataImport(pOContext.DataPath, null, null, UWGameProfiles.Uw1));
                }
                else
                {
                    Check.Pass("session tick: the attack", "no data here: skipped");
                }

                if (pOContext.Uw2DataPath != null)
                    fCheckTickHandUw2(new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2));
                else
                    Check.Pass("session tick: the second game's hand", "no second game here: skipped");
            }
            finally
            {
                UWAttackFrameScript.Scripted = null;
                UWClockHolds.ReleaseAll();
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>The stages with a rule of the session, each game's in the tick's order.</summary>
        private static void fCheckTickStagesOfGames()
        {
            string fRules(UWGame peGame)
            {
                List<string> lORules = new List<string>();

                foreach (UWTickStage[] laPart in new[] { UWTickOrder.Early, UWTickOrder.Late })
                {
                    foreach (UWTickStage leStage in laPart)
                    {
                        if (UWTickOrder.HasRule(leStage) && UWTickOrder.IsStageOf(peGame, leStage))
                            lORules.Add(leStage.ToString());
                    }
                }

                return string.Join(" ", lORules);
            }

            Check.Str("session tick: the first game's rule stages in the tick's order", fRules(UWGame.Uw1),
                "NewPlayerPos Victory Doors AnimationExpiry Movement MovementTriggers Black Creatures Flights RockGather Terrain "
                + "Weapon Death Character Void WeaponSteps Interaction LateTriggers");
            Check.Str("session tick: the second game's rule stages in the tick's order", fRules(UWGame.Uw2),
                "NewPlayerPos Doors AnimationExpiry Movement MovementTriggers WorldViewUw2 Black Creatures Flights Terrain AttackUw2 DeathUw2 "
                + "VitalsUw2 LateTriggers GameScreenLateUw2");
        }

        /// <summary>A joined picture whose Before does not go on: the rule runs anyway, its After does not come; a picture
        /// of a stage without a rule follows with true; a stage of the other game does not run its rule.</summary>
        private static void fCheckTickPicturesFollow()
        {
            foreach (IUWGameProfile lOGame in new IUWGameProfile[] { UWGameProfiles.Uw1, UWGameProfiles.Uw2 })
            {
                UWGameSession lOSession = new UWGameSession(lOGame, 1);
                TickHostStub lOHost = new TickHostStub { Session = lOSession };
                RecordingStages lOStages = new RecordingStages();

                UWGameSession.MakeCurrent(lOSession);
                lOStages.Joined[UWTickStage.RockGather] = false;
                lOStages.Joined[UWTickStage.MovementLate] = true;
                lOSession.BeginFrame(new UWFrameInput(0.125, false, false));
                lOSession.Tick(lOHost, lOStages);

                // The late movement: a stage without a rule (since G-f4c-2 every early stage of the first game has one).
                lOSession.LateTick(lOHost, lOStages);

                Check.Str("session tick, " + lOGame.Game + ": the pictures asked before, followed only where they went on; the "
                    + "rocks' rule ran in its game only (a second call refused)",
                    string.Join(", ", lOStages.Log) + " | rocks again " + lOSession.StepRockGather(lOHost),
                    "before RockGather, before MovementLate, after MovementLate True | rocks again "
                    + (lOGame.Game == UWGame.Uw1 ? "False" : "True"));
            }
        }

        /// <summary>The pending move: a dying player and a held frame keep it, the session's travel seat carries it out
        /// without a scene too.</summary>
        private static void fCheckTickNewPlayerPos(DataImport pOData)
        {
            if (pOData == null || pOData.Levels == null)
            {
                Check.Pass("session tick: the pending move", "no data here: skipped");

                return;
            }

            UWGameSession lOSession = new UWGameSession(UWGameProfiles.Uw2, 8);
            FakeTravelSeat lOSeat = new FakeTravelSeat { Session = lOSession, Levels = new List<UWLevel>(pOData.Levels) };
            List<string> lOSeen = new List<string>();

            UWGameSession.MakeCurrent(lOSession);
            lOSession.World.UseTravelSeatForChecks(lOSeat);
            lOSession.World.CurrentLevel = pOData.Levels[0];
            lOSession.Travel.Request(lOSession, new UWTravelTarget { Level = 0, TileX = 9, TileY = 9 }, lOSeat);
            lOSeat.Take();

            lOSession.BeginFrame(new UWFrameInput(0.125, false, false));
            lOSession.Flow.BeginDeath();
            lOSeen.Add("dying " + lOSession.StepNewPlayerPos() + " " + lOSession.Travel.HasPending);
            lOSession.Flow.EndDeath();

            lOSession.BeginFrame(new UWFrameInput(0.125, true, false));
            lOSeen.Add("held " + lOSession.StepNewPlayerPos() + " " + lOSession.Travel.HasPending);

            lOSession.BeginFrame(new UWFrameInput(0.125, false, false));
            lOSeen.Add("no scene " + lOSession.StepNewPlayerPos() + " " + lOSession.Travel.HasPending + " [" + lOSeat.Take() + "]");

            Check.Str("session tick: the pending move waits while dying and on a held frame; the session's travel seat carries "
                + "it out, without a scene too (G-f4c-1)", string.Join(" | ", lOSeen),
                "dying False True | held False True | no scene True False [10/9 strict, place 11/9, setup]");
        }

        /// <summary>The death: no seat, the death waits; the scene's seat is told the session's facts and the flow runs
        /// over it.</summary>
        private static void fCheckTickDeath()
        {
            foreach (IUWGameProfile lOGame in new IUWGameProfile[] { UWGameProfiles.Uw1, UWGameProfiles.Uw2 })
            {
                UWGameSession lOSession = new UWGameSession(lOGame, 1);
                TickHostStub lOHost = new TickHostStub { Session = lOSession };
                UWPlayerVitals lOVitals = fWoundedVitals(new FakeVitalsHost());
                RecordingDeathSeat lOSeat = new RecordingDeathSeat();
                WorldSceneLog lOScene = new WorldSceneLog();

                UWGameSession.MakeCurrent(lOSession);
                lOSession.PlayerState.TakeVitals(lOVitals, null);
                lOSession.World.LevelIndex = 2;
                lOVitals.ApplyConversationValues(lOVitals.Hunger, 0, lOVitals.CurrentMana, lOVitals.Poison);

                bool lbNoScene = lOSession.StepDeath(lOHost);

                lOSession.World.Scene = lOScene;

                bool lbNoSeat = lOSession.StepDeath(lOHost);
                bool lbPending = lOSession.DeathWatch.IsPending;

                lOScene.DeathSeat = lOSeat;

                bool lbTaken = lOSession.StepDeath(lOHost);

                // The flow ran: the seat asked, or (the first game's spared death, no talisman counted) the vitality given back.
                bool lbActed = lOSeat.Calls.Count > 0 || lOVitals.CurrentHP > 0;

                Check.Str("session tick, " + lOGame.Game + ": the death waits without a scene and without a seat, then is taken; "
                    + "the seat told the session's facts and the flow acted",
                    lbNoScene + " " + lbNoSeat + " " + lbPending + " | " + lbTaken + " " + lOSeat.DyingAt + " " + lbActed,
                    "False False True | True level 3 of 0 True");
                lOSession.DeathWatch.Release();
                lOSession.Flow.EndDeath();
            }
        }

        /// <summary>The second game's vitals begin at its stage from the session's data, not before the record and the data
        /// are there.</summary>
        private static void fCheckTickVitalsUw2(DataImport pOData)
        {
            if (pOData == null)
            {
                Check.Pass("session tick: the second game's vitals", "no data here: skipped");

                return;
            }

            UWGameSession lOSession = new UWGameSession(UWGameProfiles.Uw2, 1);
            UWSessionPlayer lOPlayer = lOSession.PlayerState;
            List<string> lOSeen = new List<string>();

            UWGameSession.MakeCurrent(lOSession);
            lOSession.BeginFrame(new UWFrameInput(0.125, false, false));
            lOSeen.Add("no record " + lOSession.StepVitalsUw2() + " " + (lOPlayer.Vitals != null));

            lOPlayer.Record.Replace(UWPlayerRecordUw2.NewCharacter(new UWPlayerData.NewCharacter
            {
                Name = "Selfcheck", CharacterClass = 5, Body = 3, Difficulty = 1, Strength = 25, Dexterity = 15, Intelligence = 14,
                Attack = 9, Defense = 7, Skills = new int[UWPlayerData.SkillCount], MaxVitality = 35, MaxMana = 3
            }));
            lOSeen.Add("no data " + lOSession.StepVitalsUw2() + " " + (lOPlayer.Vitals != null));

            lOSession.World.Data = pOData;
            lOSeen.Add("data " + lOSession.StepVitalsUw2() + " " + (lOPlayer.Vitals != null) + " " + lOPlayer.IsSecondGameStartDue);

            Check.Str("session tick: the second game's vitals begin at its stage from the session's data, once the record is "
                + "there", string.Join(" | ", lOSeen), "no record False False | no data False False | data True True False");
            lOPlayer.Clear();
        }

        /// <summary>The first game's victory check acts: the end trap's victory is the scene's end; the counter at 0 launches
        /// the journey on the session's world, through the scene's camera or without one.</summary>
        private static void fCheckTickVictory(DataImport pOData)
        {
            UWGameSession lOSession = new UWGameSession(pOData.GameData, 0x1234);
            TickHostStub lOHost = new TickHostStub { Session = lOSession };
            UWSessionWorld lOWorld = lOSession.World;
            UWLevel lOLevel = pOData.Levels[0];
            WorldSceneLog lOScene = new WorldSceneLog();
            List<string> lOSeen = new List<string>();

            UWGameSession.MakeCurrent(lOSession);
            lOWorld.EnterLevel(0, lOLevel, pOData);
            lOWorld.IsLevelBuilt = true;
            lOWorld.HasWorld = true;
            lOSession.Quests.Set(UWEndgameRules.TalismanQuestFlag, 8);

            lOSession.BeginFrame(new UWFrameInput(0.125, false, false));
            lOSession.FlagEndGame(1);
            lOSeen.Add("win, no scene " + lOSession.StepVictoryAndAct(lOHost));

            lOWorld.Scene = lOScene;
            lOSession.BeginFrame(new UWFrameInput(0.125, false, false));
            lOSession.FlagEndGame(1);
            lOSeen.Add("win " + lOSession.StepVictoryAndAct(lOHost) + " [" + string.Join(", ", lOScene.Log) + "]");
            lOScene.Log.Clear();

            lOSession.Quests.Set(UWEndgameRules.TalismanQuestFlag, 0);
            lOSession.FlagVictoryCheck();
            lOSession.BeginFrame(new UWFrameInput(0.125, false, false));
            lOSeen.Add("launch " + lOSession.StepVictoryAndAct(lOHost) + " " + lOSession.Endgame.IsLaunching + " ["
                + string.Join(", ", lOScene.Log) + "]");

            Check.Str("session tick: the end trap's victory is the scene's end (none without a scene); the counter at 0 "
                + "launches on the session's world, the scene asked for a camera, none given: the flight without one",
                string.Join(" | ", lOSeen), "win, no scene Win | win Win [play end] | launch Launch True [endgame camera]");
        }

        /// <summary>The attack's seat, answering as set and writing down the blow's show, the let-go and the aim.</summary>
        private sealed class RecordingAttackScene : IUWAttackScene
        {
            public readonly List<string> Log = new List<string>();

            public readonly LoggingStrikeHost Host = new LoggingStrikeHost();

            public UWStrikeResult Struck;

            public bool HoldsWeapon { get; set; }

            public bool HoldsAttack { get; set; }

            public bool IsBusy => false;

            public bool PressFree(in UWAttackFrameInput pOFrame) => true;

            public bool CanBegin(in UWAttackFrameInput pOFrame) => true;

            public void OnLetGo() { Log.Add("let go"); }

            public IUWStrikeHost StrikeHost => Host;

            public void ShowStrike(UWStrikeResult pOResult)
            {
                Struck = pOResult;
                Log.Add("show " + pOResult.Kind);
            }

            public object Shooter { get; } = new object();

            public void AimMissile(int piSpeedByte, out int piHeading, out int piPitch)
            {
                piHeading = 0x80;
                piPitch = 2;
                Log.Add("aim");
            }

            public bool FightCommand { get; set; }

            public bool IsModal => false;
        }

        /// <summary>The weapon button as a run scripts it: down (the first frame), held, or up (the first frame up).</summary>
        private static UWAttackFrameInput fAttackButton(bool pbDown, bool pbHeld, bool pbUp)
        {
            return new UWAttackFrameInput
            {
                WentDown = pbDown, Held = pbHeld, WentUp = pbUp, AimsAtWorld = true, PointerAimsAtWorld = true, PointerInWorld = true,
                Kind = AttackTypes.Slash, Column = UWAttackFrameInput.NoColumn
            };
        }

        /// <summary>One frame of the weapon's stages as the tick runs them: the attack, then the hand's steps.</summary>
        private static void fAttackFrame(UWGameSession pOSession)
        {
            pOSession.BeginFrame(new UWFrameInput(1.0 / 30.0, false, false));
            pOSession.Attack.Run();
            pOSession.StepWeaponSteps();
        }

        /// <summary>
        /// THE ATTACK AS A STAGE OF THE SESSION (G-f3d-2): on a real first-game level without Unity - no vitals, no attack; the
        /// seat's holds stop it (the weapon's hold the hand too); the written input takes its kind by the scheme's source at
        /// the run, a scripted frame in its place; then the fist drawn, pressed, held and let go beside a creature lands the
        /// blow on it through the seat's show, and a bow with arrows aims at the hold and shoots on the release.
        /// </summary>
        private static void fCheckTickAttack(DataImport pOData)
        {
            UWLevel lOLevel = pOData.Levels[0];
            UWGameSession lOSession = new UWGameSession(pOData.GameData, 0x51A);
            UWSessionPlayer lOPlayer = lOSession.PlayerState;
            UWSessionWorld lOWorld = lOSession.World;
            RecordingAttackScene lOScene = new RecordingAttackScene();

            UWGameSession.MakeCurrent(lOSession);
            UWAttackFrameScript.Scripted = null;

            bool lbNoVitals = lOSession.Attack.Run();

            lOWorld.Actors.BuildFrom(lOLevel, pOData.ObjectClassProperties, pOData.CommonObjectProperties, UWGame.Uw1,
                fActorWorld(pOData, lOLevel), lOSession);
            lOWorld.EnterLevel(0, lOLevel, pOData);
            lOWorld.MakeMotion(lOSession, pOData);
            lOWorld.Bodies.MakeAllFor(lOLevel, pOData.CommonObjectProperties);
            lOWorld.IsLevelBuilt = true;
            lOPlayer.MakeMotion(lOWorld.Motion, pOData.CommonObjectProperties);
            lOPlayer.Record.TakeFirstGame(UWPlayerData.FromPlain(UWPlayerData.BuildNewCharacter(new UWPlayerData.NewCharacter
            {
                Name = "Selfcheck", Strength = 20, Dexterity = 18, Intelligence = 16, MaxVitality = 35, MaxMana = 4,
                Skills = new int[UWPlayerData.SkillCount]
            })));

            UWPlayerVitals lOVitals = lOPlayer.BeginFirstGame(pOData);

            lOVitals.Initialise(pOData, UWPlayerVitals.StartValues.Default, lOPlayer.Record.CharacterUw1);
            lOVitals.SetSkillByNumber(StrikeAttackSkillNumber, StrikeAttackSkill);

            UWInventoryModel lOInventory = lOPlayer.MakeInventory(() => pOData, () => lOLevel);

            // THE HOLDS: the weapon's stops the attack and the hand, the attack's only the attack.
            lOSession.Attack.UseScene(lOScene);
            lOScene.HoldsWeapon = true;
            lOSession.BeginFrame(new UWFrameInput(1.0 / 30.0, false, false));

            string lsHolds = "weapon " + lOSession.Attack.Run() + " " + lOSession.StepWeaponSteps();

            lOScene.HoldsWeapon = false;
            lOScene.HoldsAttack = true;
            lsHolds += " | attack " + lOSession.Attack.Run() + " " + lOSession.StepWeaponSteps();
            lOScene.HoldsAttack = false;

            Check.Str("session tick: no attack without the vitals; the seat's weapon hold stops the attack and the hand, its "
                + "attack hold the attack only", lbNoVitals + " | " + lsHolds, "False | weapon False False | attack False True");

            // THE INPUT: the kind by the scheme's source at the run (the view's pitch the session's), a scripted frame instead.
            lOSession.Attack.TakeInput(fAttackButton(true, true, false), UWAttackKindSource.ViewPitch, 0.5f, 0.5f, 0.5f);

            AttackTypes leByPitch = lOSession.Attack.Frame().Kind;

            UWAttackFrameScript.Scripted = new UWAttackFrameInput { Kind = AttackTypes.Stab };

            AttackTypes leScripted = lOSession.Attack.Frame().Kind;

            UWAttackFrameScript.Scripted = null;
            lOSession.Attack.TakeNoInput();
            Check.Str("session tick: the written input's kind by the view's pitch at the run, a scripted frame in its place",
                leByPitch + " " + leScripted, UWPlayerAttackState.KindOfViewPitch(lOPlayer.ViewPitch) + " " + AttackTypes.Stab);

            // THE BLOW: south of a creature, facing it, the fist drawn.
            UWCritterRecord lOTarget = null;
            int liX8 = 0;
            int liY8 = 0;

            foreach (UWCreatureActor lOActor in lOWorld.Actors.Active)
            {
                UWCritterRecord lORecord = lOActor.Record;

                if (lORecord == null)
                    continue;

                liX8 = (lORecord.TileX << 3) + lORecord.FineX;
                liY8 = (lORecord.TileY << 3) + lORecord.FineY - 4;

                UWTile lOFrom = lOLevel.GetTile(liX8 >> 3, liY8 >> 3);

                if (liY8 >= 0 && lOFrom != null && lOFrom.TileType != UWTile.TileTypeEnum.solid)
                {
                    lOTarget = lORecord;
                    break;
                }
            }

            Check.Bool("session tick: a creature with room south of it on level 1", lOTarget != null, true);

            if (lOTarget == null)
                return;

            lOPlayer.Motion.PlaceInTile(liX8 >> 3, liY8 >> 3);
            lOPlayer.Motion.Params.X = (liX8 << 5) + 0x10;
            lOPlayer.Motion.Params.Y = (liY8 << 5) + 0x10;
            lOPlayer.Motion.CameraYaw = 0;
            lOPlayer.DrawWeapon(true);

            int liFrames = 0;

            while (!lOPlayer.Swing.IsReady && liFrames++ < 120)
                fAttackFrame(lOSession);

            bool lbReady = lOPlayer.Swing.IsReady;
            bool lbHeld = false;

            UWAttackFrameScript.Scripted = fAttackButton(true, true, false);
            fAttackFrame(lOSession);
            UWAttackFrameScript.Scripted = fAttackButton(false, true, false);

            for (liFrames = 0; liFrames < 120 && !lbHeld; liFrames++)
            {
                fAttackFrame(lOSession);
                lbHeld = lOPlayer.Swing.Point == UWSwingPoint.Hold;
            }

            for (int liCharge = 0; liCharge < 10; liCharge++)
                fAttackFrame(lOSession);

            UWAttackFrameScript.Scripted = fAttackButton(false, false, true);
            fAttackFrame(lOSession);
            UWAttackFrameScript.Scripted = fAttackButton(false, false, false);

            for (liFrames = 0; liFrames < 120 && lOScene.Struck == null; liFrames++)
                fAttackFrame(lOSession);

            UWStrikeResult lOStruck = lOScene.Struck;
            bool lbOnTarget = lOStruck != null && lOStruck.Target != null && lOStruck.Target.ID == lOTarget.ItemId
                && (lOStruck.Kind == UWStrikeKind.Hit || lOStruck.Kind == UWStrikeKind.Blocked);

            Check.Bool("session tick: the fist drawn (" + lbReady + "), pressed, held to the hold (" + lbHeld + "), charged and let "
                + "go lands the blow on the creature through the seat's show (" + string.Join(", ", lOScene.Log) + ")",
                lbReady && lbHeld && lbOnTarget, true);

            // THE SHOT: a bow and arrows, pressed, held to the aim, let go with the pointer in the world: one flight, one arrow.
            int liBow = -1;

            for (int liId = UWObjectMechanics.FirstAmmunitionObjectId; liId <= UWObjectMechanics.FirstAmmunitionObjectId + 0xF && liBow < 0; liId++)
            {
                if (UWPlayerRangedRules.TryGetAmmunitionId(pOData, liId, out int liAmmunition) && liAmmunition == UWObjectMechanics.FirstAmmunitionObjectId + 2)
                    liBow = liId;
            }

            UWObject lOArrows = new UWObject((ushort)(UWObjectMechanics.FirstAmmunitionObjectId + 2)) { Quality = 0x21, HasQuantity = true, Quantity = 3 };

            lOInventory.EquipSlots[(int)lOInventory.MainHandSlot] = new UWObject((ushort)liBow);
            lOInventory.TryAddToBackpack(lOArrows);
            lOScene.Log.Clear();
            lOPlayer.Motion.CameraYaw = 0x8000;

            int liFlights = lOWorld.Motion.Mobile.FlightCount;

            UWAttackFrameScript.Scripted = fAttackButton(true, true, false);
            fAttackFrame(lOSession);
            UWAttackFrameScript.Scripted = fAttackButton(false, true, false);

            for (liFrames = 0; liFrames < 120 && !lOSession.Attack.IsAiming; liFrames++)
                fAttackFrame(lOSession);

            bool lbAiming = lOSession.Attack.IsAiming;

            UWAttackFrameScript.Scripted = fAttackButton(false, false, true);
            fAttackFrame(lOSession);
            UWAttackFrameScript.Scripted = null;

            Check.Str("session tick: the bow aims at the hold and shoots on the release, the seat's aim asked: a flight, an "
                + "arrow taken", lbAiming + " " + (lOWorld.Motion.Mobile.FlightCount - liFlights) + " " + lOArrows.Quantity + " ["
                + string.Join(", ", lOScene.Log) + "]", "True 1 2 [aim, let go]");
            lOPlayer.Clear();
        }

        /// <summary>The second game's hand at its late stage: no fight command - it stays put away; the session's fight
        /// command draws it to ready without a seat (G-f4c-2; the seat's alone until then); a seat that puts it away (the
        /// modern conversation) sheathes it; it is the attack's hand.</summary>
        private static void fCheckTickHandUw2(DataImport pOData)
        {
            UWGameSession lOSession = new UWGameSession(pOData.GameData, 1);
            UWWeaponStepsUw2 lOSteps = lOSession.PlayerState.StepsUw2;
            RecordingAttackScene lOScene = new RecordingAttackScene { FightCommand = false };

            UWGameSession.MakeCurrent(lOSession);
            lOSession.World.Data = pOData;

            // A record: the drawn weapon is its bit (UWSessionPlayer.IsWeaponDrawn).
            UWSaveCodec.StartNewCharacterUw2(lOSession, new UWPlayerData.NewCharacter { Name = "Hand" });

            void fRun(System.Func<bool> pfDone)
            {
                for (int liFrame = 0; liFrame < 120 && !pfDone(); liFrame++)
                {
                    lOSession.BeginFrame(new UWFrameInput(1.0 / 30.0, false, false));
                    lOSession.StepWeaponUw2();
                }
            }

            fRun(() => false);

            string lsAlone = lOSteps.State.ToString();

            lOSession.Command.PickFight();
            fRun(() => lOSteps.IsReady);

            string lsDrawn = lOSteps.State + " " + lOSteps.Kind;

            lOSession.Attack.UseScene(lOScene);
            fRun(() => lOSteps.IsHidden);

            Check.Str("session tick: the second game's hand stays put away without a fight command, the session's fight command "
                + "draws the fist ready without a seat, a seat that puts it away sheathes it; the attack swings it",
                lsAlone + " " + lOSession.Command.IsFight + " " + lsDrawn + " " + lOSteps.State + " "
                + ReferenceEquals(lOSession.Attack.Hand, lOSteps),
                "Hidden True Ready " + UWWeaponStepsUw2.FistKind + " Hidden True");
        }
    }
}
