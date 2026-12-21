using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PLAYER'S USE IN THE WORLD (cleanup plan 2, phase G step G-f3e-2, 2026-12-20; D164 to D166 (a)): player_3duse and
    /// UseObj from the world, one core path for both games (UWSessionUse with UWUseDispatch and the game's IUWUseVariant) on a
    /// real level of each game. A plain thing used with its tail; too far with the game's line, a texture map object silent;
    /// the handlers through the seat (container, barrel, use mode, the light's line, the fountain's line, the switch, the
    /// game's own: the first game's shrine, glowing rock and incense, the second game's bed and rune); the things without a
    /// tail (wand, food, book, the second game's potion); and the session's sight band (UWSightBand) by its rows. Since
    /// G-f3e-3a the carried use through the same session and seat (fCheckCarriedUseOfGame).
    /// </summary>
    public static partial class SelfChecks
    {
        /// <summary>The seat: what the use asks of the scene, written down.</summary>
        private sealed class RecordingUseScene : IUWUseScene
        {
            public readonly List<string> Log = new List<string>();

            public void Say(int piGeneralString) => Log.Add("say " + piGeneralString);

            public void SayLine(string psLine) => Log.Add("line");

            public void PlaySoundAt(int piEffect, UWObject pOThing) => Log.Add("sound " + piEffect);

            /// <summary>Whether the trap hosts are handed out (they write "trigger" and fire nothing); none until a check
            /// asks for them.</summary>
            public bool RecordsTriggers;

            public IUWTrapHosts TrapHosts => RecordsTriggers ? new RecordingTrapHosts(Log) : null;

            public void UseDoor(UWObject pODoor) => Log.Add("door");

            public void UseContainer(UWObject pOBag) => Log.Add("container");

            public void Chant(string psMantra) => Log.Add("chant " + psMantra);

            public void Camp(bool pbBedroll) => Log.Add(pbBedroll ? "camp bedroll" : "camp ground");

            public void BeginUseOn(UWObject pOTool) => Log.Add("useon");

            public void Sleep() => Log.Add("sleep");

            public void RectLook(UWObject pOPicture) => Log.Add("look");

            public void BurnIncense(UWObject pOIncense) => Log.Add("incense");

            public bool TakeSilverTree(UWObject pOTree)
            {
                Log.Add("tree");

                return true;
            }

            public void TouchRune(UWObject pORune) => Log.Add("rune");

            public void CastOnPlayer(int piMajor, int piMinor) => Log.Add("cast " + piMajor + "/" + piMinor);

            public void CheckSpell(UWObject pOThing) => Log.Add("spell");

            /// <summary>The first game's item host for the carried bodies; null leaves them undone.</summary>
            public IUWItemUseHost Host;

            public bool CastsOnUse;

            public void OpenContainer(UWObject pOBag) => Log.Add("open");

            public void OpenRuneBag(UWObject pORuneBag) => Log.Add("runes");

            public void ToggleLight(UWObject pOLight) => Log.Add("light");

            public void BeginUseOnCarried(UWObject pOTool) => Log.Add("useon carried");

            public bool CheckCarriedSpell(UWObject pOThing)
            {
                Log.Add("carried spell");

                return CastsOnUse;
            }

            public void OpenMap() => Log.Add("map");

            public bool ReadBook(UWObject pOBook)
            {
                Log.Add("read");

                return true;
            }

            public void ShowReading(UWObject pOBook, UWReadRulesUw2.Reading pORead) => Log.Add("reading " + pORead.Kind);

            public IUWItemUseHost CarriedHost(UWObject pOThing) => Host;

            public void SleepInBedroll() => Log.Add("bedroll");

            public void UseTool(UWObject pOTool) => Log.Add("tool");

            public void PassOut() => Log.Add("pass out");

            public bool CastFromThing(int piMajor, int piEffect)
            {
                Log.Add("cast " + piMajor + "/" + piEffect);

                return true;
            }

            public void ShowRunes() => Log.Add("runes shown");

            public void UseOnEnded() => Log.Add("ended");

            public IUWItemActionHost ActionHost => new RecordingActionHost(Log);

            public void Repair(UWObject pOThing) => Log.Add("repair");

            public void BreakRock(UWObject pOBoulder, UWToolRows pORows, List<UWToolRules.RockPiece> pOPieces) => Log.Add("rock pieces");

            public void Shake(int piRounds) => Log.Add("shake " + piRounds);

            public void PlaySoundVolume(int piEffect, int piVolume) => Log.Add("sound " + piEffect + "/" + piVolume);

            public void SayLook(UWObject pOThing) => Log.Add("look line");

            public void SayCarriedLook(UWObject pOThing) => Log.Add("carried look");

            public void DisarmTrap(UWObject pOThing, int piSkill) => Log.Add("disarm");

            public bool OpenConversation(UWNpc pOPartner, int piSlot)
            {
                Log.Add("talk " + piSlot);

                return true;
            }
        }

        /// <summary>The trap hosts: a set-off that reaches them writes "trigger"; they fire nothing.</summary>
        private sealed class RecordingTrapHosts : IUWTrapHosts
        {
            private readonly List<string> mOLog;

            public RecordingTrapHosts(List<string> pOLog)
            {
                mOLog = pOLog;
            }

            public IUWTrapHost ThroughInteraction()
            {
                mOLog.Add("trigger");

                return null;
            }

            public IUWTrapHost IntoScroll(UWTrapRules.Setter peSetter)
            {
                mOLog.Add("trigger");

                return null;
            }
        }

        /// <summary>The first game's item applications' host, written into the seat's log.</summary>
        private sealed class RecordingActionHost : IUWItemActionHost
        {
            private readonly List<string> mOLog;

            public RecordingActionHost(List<string> pOLog)
            {
                mOLog = pOLog;
            }

            public void Say(int piGeneralString) => mOLog.Add("say " + piGeneralString);

            public bool SetOff(UWTriggerKind peKind, UWObject pOThing)
            {
                mOLog.Add("set off " + peKind);

                return false;
            }

            public bool FireTrigger(UWObject pOTrigger)
            {
                mOLog.Add("trigger");

                return false;
            }

            public void TalkTo(UWNpc pONpc, int piConversation) => mOLog.Add("talk " + piConversation);
        }

        private static void fCheckSessionUse(CheckContext pOContext)
        {
            Check.Group("Session use (G-f3e-2 to G-f3e-4b: use in the world, from the pack and on another thing, the questions, look and talk, the command mode and camp, one core path for both games)");

            fCheckSightBandRows();

            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (pOContext.Data != null && pOContext.Data.Levels != null)
                    fCheckUseOfGame(new DataImport(pOContext.DataPath, null, null, UWGameProfiles.Uw1));
                else
                    Check.Pass("session use: the first game", "no data here: skipped");

                if (pOContext.Uw2DataPath != null)
                    fCheckUseOfGame(new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2));
                else
                    Check.Pass("session use: the second game", "no second game here: skipped");
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>The band by its rows: the quadrant snapped from the yaw, the rows ahead counted against the distance,
        /// what lies behind always in it.</summary>
        private static void fCheckSightBandRows()
        {
            UWSightEye lONorth = new UWSightEye(new UWTilePos(10, 10), 0);
            UWSightEye lOEast = new UWSightEye(new UWTilePos(10, 10), 0x4000);

            Check.Str("sight band: the quadrant of north, a hair east of north, east, south, west, a hair west of north",
                UWSightBand.QuadrantOf(0) + " " + UWSightBand.QuadrantOf(0x1FFF) + " " + UWSightBand.QuadrantOf(0x4000) + " "
                + UWSightBand.QuadrantOf(0x8000) + " " + UWSightBand.QuadrantOf(0xC000) + " " + UWSightBand.QuadrantOf(0xF000),
                "0 0 1 2 3 0");
            Check.Str("sight band: north, three rows ahead in a band of three, four not, behind always",
                UWSightBand.Reaches(lONorth, new UWTilePos(10, 13), 3) + " " + UWSightBand.Reaches(lONorth, new UWTilePos(10, 14), 3) + " "
                + UWSightBand.Reaches(lONorth, new UWTilePos(10, 2), 3), "True False True");
            Check.Str("sight band: east counts the columns, a tile far to the side in the first row",
                UWSightBand.Reaches(lOEast, new UWTilePos(14, 10), 4) + " " + UWSightBand.Reaches(lOEast, new UWTilePos(15, 10), 4) + " "
                + UWSightBand.Reaches(lOEast, new UWTilePos(11, 30), 4), "True False True");
        }

        private static void fCheckUseOfGame(DataImport pOData)
        {
            IUWGameProfile lOGame = pOData.GameData.Profile;
            bool lbUw2 = lOGame.Game == UWGame.Uw2;
            string lsGame = lbUw2 ? "UW2" : "UW1";
            UWLevel lOLevel = pOData.Levels[0];
            UWGameSession lOSession = pOData.Session ?? new UWGameSession(pOData.GameData, 0x4A2);
            UWSessionPlayer lOPlayer = lOSession.PlayerState;
            UWSessionWorld lOWorld = lOSession.World;
            RecordingUseScene lOScene = new RecordingUseScene();
            IUWUseVariant lIUse = lOGame.Use;

            UWGameSession.MakeCurrent(lOSession);
            lOWorld.Actors.BuildFrom(lOLevel, pOData.ObjectClassProperties, pOData.CommonObjectProperties, lOGame.Game,
                fActorWorld(pOData, lOLevel), lOSession);
            lOWorld.EnterLevel(0, lOLevel, pOData);
            lOWorld.MakeMotion(lOSession, pOData);
            lOWorld.Bodies.MakeAllFor(lOLevel, pOData.CommonObjectProperties);
            lOWorld.IsLevelBuilt = true;
            lOPlayer.MakeMotion(lOWorld.Motion, pOData.CommonObjectProperties);

            UWPlayerData.NewCharacter lONew = new UWPlayerData.NewCharacter
            {
                Name = "Selfcheck", CharacterClass = 5, Body = 3, Difficulty = 1, Strength = 10, Dexterity = 18, Intelligence = 16,
                Attack = 9, Defense = 7, MaxVitality = 35, MaxMana = 4, Skills = new int[UWPlayerData.SkillCount]
            };

            if (lbUw2)
            {
                lOPlayer.Record.Replace(UWPlayerRecordUw2.NewCharacter(lONew));
                lOPlayer.BeginSecondGame(pOData);
            }
            else
            {
                lOPlayer.Record.TakeFirstGame(UWPlayerData.FromPlain(UWPlayerData.BuildNewCharacter(lONew)));
                lOPlayer.BeginFirstGame(pOData).Initialise(pOData, UWPlayerVitals.StartValues.Default, lOPlayer.Record.CharacterUw1);
            }

            UWInventoryModel lOInventory = lOPlayer.MakeInventory(() => pOData, () => lOLevel);

            bool lbRoom = fFindHandRoom(lOWorld, lOLevel, out int liRoomX, out int liRoomY);
            bool lbWall = fFindHandWall(lOWorld, lOLevel, out int liWallX, out int liWallY);

            Check.Bool("session use " + lsGame + ": a room and a wall on level 1", lbRoom && lbWall, true);

            if (!lbRoom || !lbWall)
                return;

            // A coin put down in front by the hand: the spot every other thing below is used at.
            fStandHand(lOPlayer, liRoomX, liRoomY);

            UWObject lOCoin = new UWObject((ushort)HandCoinId) { Quality = 0x28 };

            lOInventory.PickUpToCursor(lOCoin);
            lOSession.Hand.DropOrThrow(HandDropX, 0);

            UWSessionUse lOUse = lOSession.Use;

            // WITHOUT A SEAT the rules run, nothing is shown.
            Check.Str("session use " + lsGame + ": without a seat a plain thing is used", lOUse.Use(lOCoin).ToString(), "Used");

            lOUse.UseScene(lOScene);

            string lsPlain = fUseLog(lOUse, lOScene, lOCoin);

            Check.Str("session use " + lsGame + ": a plain thing does nothing, its tail runs (the spell)", lsPlain, "Used [spell]");

            // TOO FAR: the game's line; the texture map objects say nothing.
            fStandHand(lOPlayer, liWallX, liWallY);

            string lsFar = fUseLog(lOUse, lOScene, lOCoin);
            string lsMap = fUseLog(lOUse, lOScene, fUseThingAt(UWUseDispatch.TextureMapObjectId, lOCoin));

            Check.Str("session use " + lsGame + ": too far, the game's line (" + lIUse.UnableToUseString + "); a texture map object silent",
                lsFar + " | " + lsMap, "Refused [say " + lIUse.UnableToUseString + "] | Refused []");

            fStandHand(lOPlayer, liRoomX, liRoomY);

            // FROM AFAR (a rule that works it, the second game's pole): no reach measured.
            fStandHand(lOPlayer, liWallX, liWallY);
            lOScene.Log.Clear();

            UWUseOutcome leAfar = lOUse.Use(lOCoin, false);

            Check.Str("session use " + lsGame + ": worked from afar, the reach is not asked", leAfar + " [" + string.Join(", ", lOScene.Log) + "]",
                "Used [spell]");

            fStandHand(lOPlayer, liRoomX, liRoomY);

            // THE HANDLERS through the seat, each with its tail.
            Check.Str("session use " + lsGame + ": a sack is the container's, a barrel too, a door the door's",
                fUseLog(lOUse, lOScene, fUseThingAt(0x80, lOCoin)) + " | " + fUseLog(lOUse, lOScene, fUseThingAt(UWUseDispatch.BarrelId, lOCoin))
                + " | " + fUseLog(lOUse, lOScene, fUseThingAt(0x140, lOCoin)),
                "Used [container, spell] | Used [container, spell] | Used [door, spell]");
            Check.Str("session use " + lsGame + ": an anvil begins the use mode, a torch says the light's line",
                fUseLog(lOUse, lOScene, fUseThingAt(UWObjectMechanics.AnvilObjectId, lOCoin)) + " | "
                + fUseLog(lOUse, lOScene, fUseThingAt(UWObjectMechanics.TorchObjectId, lOCoin)),
                "Used [useon, spell] | Used [say " + lIUse.LightsOnlyEquippedString + ", spell]");
            Check.Str("session use " + lsGame + ": wand, food and book have no tail",
                fUseLog(lOUse, lOScene, fUseThingAt(0x98, lOCoin)) + " | " + fUseLog(lOUse, lOScene, fUseThingAt(0xB0, lOCoin)) + " | "
                + fUseLog(lOUse, lOScene, fUseThingAt(0x130, lOCoin)), "Used [] | Used [] | Used []");

            // A FOUNTAIN without a spell: its line, nothing cast.
            UWObject lOFountain = fUseThingAt(lbUw2 ? UWToolRulesUw2.Fountain : UWObjectMechanics.FountainObjectId, lOCoin);
            int liFountainLine = lIUse.FountainLine(lOFountain, lOLevel.Masterlist, out bool lbCast, out int liMajor, out int liMinor);

            Check.Str("session use " + lsGame + ": a fountain without a spell says its line (" + liFountainLine + ") and casts nothing",
                fUseLog(lOUse, lOScene, lOFountain) + " " + lbCast, "Used [say " + liFountainLine + ", spell] False");

            if (lbUw2)
            {
                Check.Str("session use UW2: a fountain without a spell is dry (the line is one)", (liFountainLine >= 0).ToString(), "True");
                Check.Str("session use UW2: a bed sleeps, a rune is touched without its tail, a potion has no tail, a gravestone looks",
                    fUseLog(lOUse, lOScene, fUseThingAt(0x167, lOCoin)) + " | " + fUseLog(lOUse, lOScene, fUseThingAt(UWRuneRulesUw2.FlameRuneId, lOCoin)) + " | "
                    + fUseLog(lOUse, lOScene, fUseThingAt(0xE1, lOCoin)) + " | " + fUseLog(lOUse, lOScene, fUseThingAt(0x165, lOCoin)),
                    "Used [sleep, spell] | Used [rune] | Used [] | Used [look, spell]");
                Check.Str("session use UW2: a switch with no hosts moves nothing and runs its tail",
                    fUseLog(lOUse, lOScene, fUseThingAt(0x170, lOCoin)), "Used [spell]");
            }
            else
            {
                Check.Str("session use UW1: the fountain refreshes (no spell)", liFountainLine.ToString(),
                    UWObjectMechanics.FountainRefreshMessageIndex.ToString());
                string lsShrine = fUseLog(lOUse, lOScene, fUseThingAt(UWShrineRules.ShrineObjectId, lOCoin)) + " "
                    + lOSession.Prompt.IsTyping + " " + lOSession.Prompt.TextPrompt.Length;

                lOSession.Prompt.DropText();

                Check.Str("session use UW1: the shrine asks the mantra (the session's text question)", lsShrine,
                    "Used [spell] True " + UWShrineRules.Prompt.Length);
                Check.Str("session use UW1: the cauldron its line, the incense burns, a gravestone looks",
                    fUseLog(lOUse, lOScene, fUseThingAt(UWObjectMechanics.CauldronObjectId, lOCoin)) + " | "
                    + fUseLog(lOUse, lOScene, fUseThingAt(UWItemUse.BurningIncenseObjectId, lOCoin)) + " | "
                    + fUseLog(lOUse, lOScene, fUseThingAt(UWEndgameRules.GravestoneObjectId, lOCoin)),
                    "Used [say " + UWObjectMechanics.CauldronMessageIndex + ", spell] | Used [incense, spell] | Used [look, spell]");
                Check.Str("session use UW1: a button clicks and runs its tail, the silver tree taken has none, a bed does nothing",
                    fUseLog(lOUse, lOScene, fUseThingAt(0x170, lOCoin)) + " | " + fUseLog(lOUse, lOScene, fUseThingAt(UWSilverTreeRules.TreeObjectId, lOCoin))
                    + " | " + fUseLog(lOUse, lOScene, fUseThingAt(0x167, lOCoin)),
                    "Used [sound " + UWSoundEffectId.Lockpick + ", spell] | Used [tree] | Used [spell]");

                // THE GLOWING ROCK with none carried stays; with one carried it joins it and leaves its tile.
                UWObject lORock = new UWObject((ushort)UWGlowingRockRules.GlowingRockId);

                lOInventory.PickUpToCursor(lORock);
                lOSession.Hand.DropOrThrow(HandDropX, 0);

                string lsAlone = fUseLog(lOUse, lOScene, lORock) + " " + fLiesInWorld(lOLevel, lORock);

                Check.Str("session use UW1: a glowing rock with none carried stays", lsAlone, "Used [spell] True");

                UWObject lOCarried = new UWObject((ushort)UWGlowingRockRules.GlowingRockId);

                lOInventory.PickUpToCursor(lOCarried);
                lOInventory.DropCursorItemInFirstFreeBackpackSlot();

                string lsJoined = fUseLog(lOUse, lOScene, lORock) + " " + fLiesInWorld(lOLevel, lORock);

                Check.Str("session use UW1: with one carried it joins it and leaves its tile", lsJoined, "Used [spell] False");
            }

            fCheckCarriedUseOfGame(lOUse, lOScene, lbUw2, lsGame);
            fCheckUseOnOfGame(lOSession, lOScene, lOLevel, lOCoin, lbUw2, lsGame, () => fStandHand(lOPlayer, liWallX, liWallY),
                () => fStandHand(lOPlayer, liRoomX, liRoomY));
            fCheckLookAndTalkOfGame(lOSession, lOScene, lOLevel, lOCoin, pOData, lbUw2, lsGame);
            fCheckQuestionsAndCommandOfGame(lOSession, lOScene, lsGame);

            lOUse.LeaveScene(lOScene);

            Check.Bool("session use " + lsGame + ": the seat leaves with its scene", lOUse.Scene == null, true);
        }

        /// <summary>
        /// THE CARRIED USE (G-f3e-3a, D167 (a)): UseObj with how 1 through the same session and seat - the container, the
        /// rune bag, the light, the two-object use, each with its tail (no trap hosts here: the tail shows as the spell);
        /// a plain thing Plain with its tail, a broken wand without; the map; in a conversation only a container; a spell
        /// cast on use makes the plain thing Used; each game's own bodies.
        /// </summary>
        private static void fCheckCarriedUseOfGame(UWSessionUse pOUse, RecordingUseScene pOScene, bool pbUw2, string psGame)
        {
            string lsPre = "session carried use " + psGame + ": ";

            Check.Str(lsPre + "a sack opens, the rune bag shows its runes, a torch is lit, a lockpick waits for its lock",
                fCarriedLog(pOUse, pOScene, 0x80) + " | " + fCarriedLog(pOUse, pOScene, UWObjectIds.RuneBag) + " | "
                + fCarriedLog(pOUse, pOScene, UWObjectMechanics.TorchObjectId) + " | " + fCarriedLog(pOUse, pOScene, UWObjectMechanics.LockpickObjectId),
                "Used [open, carried spell] | Used [runes, carried spell] | Used [light, carried spell] | Used [useon carried, carried spell]");
            Check.Str(lsPre + "a coin and the lock have no use of their own (the tail runs), a broken wand nothing at all",
                fCarriedLog(pOUse, pOScene, HandCoinId) + " | " + fCarriedLog(pOUse, pOScene, UWObjectMechanics.LockObjectId) + " | "
                + fCarriedLog(pOUse, pOScene, 0x9C), "Plain [carried spell] | Plain [carried spell] | Plain []");
            Check.Str(lsPre + "the anvil and the bones wait for their target",
                fCarriedLog(pOUse, pOScene, UWObjectMechanics.AnvilObjectId) + " | " + fCarriedLog(pOUse, pOScene, 0xC2),
                "Used [useon carried, carried spell] | Used [useon carried, carried spell]");

            pOScene.CastsOnUse = true;

            Check.Str(lsPre + "a coin casting its spell on use is used", fCarriedLog(pOUse, pOScene, HandCoinId), "Used [carried spell]");

            pOScene.CastsOnUse = false;

            UWClockHolds.SetTalking(true);

            try
            {
                Check.Str(lsPre + "in a conversation only a container answers (not the rune bag)",
                    fCarriedLog(pOUse, pOScene, HandCoinId) + " | " + fCarriedLog(pOUse, pOScene, 0x80) + " | "
                    + fCarriedLog(pOUse, pOScene, UWObjectIds.RuneBag), "Refused [] | Used [open, carried spell] | Refused []");
            }
            finally
            {
                UWClockHolds.SetTalking(false);
            }

            Check.Str(lsPre + "null is refused", pOUse.UseCarried(null).ToString(), "Refused");

            if (pbUw2)
            {
                Check.Str(lsPre + "the map unrolls (" + (UWReadRulesUw2.UnrollString + 1) + "), a book is read, class 0xD does nothing",
                    fCarriedLog(pOUse, pOScene, UWReadRulesUw2.Map) + " | " + fCarriedLog(pOUse, pOScene, 0x130) + " | "
                    + fCarriedLog(pOUse, pOScene, 0x13D), "Used [say " + (UWReadRulesUw2.UnrollString + 1) + ", map] | Used [reading "
                    + UWReadRulesUw2.Use(new UWObject(0x130), true).Kind + "] | Plain []");
                Check.Str(lsPre + "the watch and the crystal speak, the bottle and the horn are tools, the bedroll sleeps, a key gem waits",
                    fCarriedLog(pOUse, pOScene, UWReadRulesUw2.Pocketwatch) + " | " + fCarriedLog(pOUse, pOScene, UWReadRulesUw2.StorageCrystal)
                    + " | " + fCarriedLog(pOUse, pOScene, UWToolRulesUw2.StopperedBottle) + " | " + fCarriedLog(pOUse, pOScene, UWToolRulesUw2.Horn)
                    + " | " + fCarriedLog(pOUse, pOScene, UWSleepRules.BedrollObjectId) + " | " + fCarriedLog(pOUse, pOScene, 0x118),
                    "Used [line, carried spell] | Used [line, carried spell] | Used [tool, carried spell] | Used [tool, carried spell]"
                    + " | Used [bedroll, carried spell] | Used [useon carried, carried spell]");
                Check.Str(lsPre + "a potion of UseReag and an apple are eaten without the tail, a plant with it",
                    fCarriedLog(pOUse, pOScene, 0xE1) + " | " + fCarriedLog(pOUse, pOScene, 0xB0) + " | " + fCarriedLog(pOUse, pOScene, 0xCE),
                    "Used [sound 30, line] | Used [line] | Used [sound 37, line, carried spell]");
            }
            else
            {
                pOScene.Host = new BookHost();

                Check.Str(lsPre + "the map opens without a word, a book is read, the bedroll without sleep is plain",
                    fCarriedLog(pOUse, pOScene, UWObjectMechanics.MapObjectId) + " | " + fCarriedLog(pOUse, pOScene, 0x130) + " | "
                    + fCarriedLog(pOUse, pOScene, UWItemUse.BedrollObjectId), "Used [map] | Used [read] | Plain [carried spell]");
                Check.Str(lsPre + "an apple is eaten without the tail, the dead rotworm with it",
                    fCarriedLog(pOUse, pOScene, 0xB0) + " | " + fCarriedLog(pOUse, pOScene, 0xD9), "Used [] | Used [carried spell]");

                pOScene.Host = null;
            }
        }

        /// <summary>A carried thing of piId used, with what the seat was asked.</summary>
        /// <summary>
        /// USE-ON (G-f3e-3b, D170 to D172 (a)): UseThing's wait and ObjectActor in the core for both games - the line, the
        /// cancel, a click in reach, too far with the game's line for every waiting thing (the anvil too), a click on
        /// nothing, the pole staying after a carried target and its switch used from afar with the tail, the anvil's repair,
        /// the rock hammer by the core's rule, a door's lock from the session's doors.
        /// </summary>
        private static void fCheckUseOnOfGame(UWGameSession pOSession, RecordingUseScene pOScene, UWLevel pOLevel, UWObject pOCoin,
            bool pbUw2, string psGame, System.Action pfStandFar, System.Action pfStandNear)
        {
            UWSessionUse lOUse = pOSession.Use;
            string lsPre = "session use-on " + psGame + ": ";
            int liFar = pOSession.Game.Objects.CannotReachToTakeString;
            UWObject lOKey = new UWObject(0x102);
            UWObject lOPole = new UWObject((ushort)UWObjectMechanics.PoleObjectId);
            UWObject lOAnvil = new UWObject((ushort)UWObjectMechanics.AnvilObjectId);

            pOScene.Log.Clear();
            lOUse.BeginUseOn(lOKey);

            string lsBegin = fLogOf(pOScene) + " " + (lOUse.Waiting == lOKey);

            lOUse.CancelUseOn();
            Check.Str(lsPre + "the key waits with its line, a cancel ends it", lsBegin + " | " + fLogOf(pOScene) + " " + (lOUse.Waiting == null),
                "[line] True | [line, ended] True");

            Check.Str(lsPre + "the key on a thing in reach (no lock), on nothing, too far (the game's line)",
                fUseOnWorldLog(lOUse, pOScene, lOKey, pOCoin) + " | " + fUseOnWorldLog(lOUse, pOScene, lOKey, null) + " | "
                + fFar(pfStandFar, pfStandNear, () => fUseOnWorldLog(lOUse, pOScene, lOKey, pOCoin)),
                "[line, ended, say 4] | [line, ended] | [line, ended, say " + liFar + "]");
            Check.Str(lsPre + "the anvil in the view: nothing in reach, the reach's line too far; on a carried thing the repair",
                fUseOnWorldLog(lOUse, pOScene, lOAnvil, pOCoin) + " | "
                + fFar(pfStandFar, pfStandNear, () => fUseOnWorldLog(lOUse, pOScene, lOAnvil, pOCoin)) + " | "
                + fUseOnCarriedLog(lOUse, pOScene, lOAnvil, new UWObject(0x04)),
                "[line, ended] | [line, ended, say " + liFar + "] | [line, ended, repair]");

            pOScene.Log.Clear();
            lOUse.BeginUseOn(lOPole);
            lOUse.ApplyOnCarried(pOCoin);

            string lsPoleStays = fLogOf(pOScene) + " " + (lOUse.Waiting == lOPole);

            pOScene.Log.Clear();
            lOUse.ApplyOnCarried(null);
            Check.Str(lsPre + "the pole on a carried thing refuses and stays (both games), an empty place ends it",
                lsPoleStays + " | " + fLogOf(pOScene) + " " + (lOUse.Waiting == null),
                "[line, say " + (pbUw2 ? UWToolRulesUw2.PoleCannotString : UWItemTargetRules.PoleCannotBeUsedMessage) + "] True | [ended] True");
            Check.Str(lsPre + "the pole on a switch: the line, then the switch used from afar with its tail",
                fUseOnWorldLog(lOUse, pOScene, lOPole, fUseThingAt(0x170, pOCoin)), pbUw2
                    ? "[line, ended, say " + UWToolRulesUw2.PoleTriggersString + ", spell]"
                    : "[line, ended, say " + UWItemTargetRules.PoleTriggersSwitchMessage + ", sound " + UWSoundEffectId.Lockpick + ", spell]");
            Check.Str(lsPre + "the rock hammer: no effect on a coin, a boulder breaks (the core's rule, the pieces the seat's)",
                fUseOnWorldLog(lOUse, pOScene, new UWObject((ushort)UWObjectMechanics.RockHammerObjectId), pOCoin) + " | "
                + fUseOnWorldLog(lOUse, pOScene, new UWObject((ushort)UWObjectMechanics.RockHammerObjectId),
                    fUseThingAt(UWObjectIds.MediumBoulder, pOCoin)),
                "[line, ended, say " + fRows(pbUw2).NoEffectLine + "] | [line, ended, say " + fRows(pbUw2).RockBreaksLine + ", rock pieces]");
            Check.Str(lsPre + "the oil flask on a carried coin, the bones on a coin",
                fUseOnCarriedLog(lOUse, pOScene, new UWObject((ushort)UWObjectMechanics.OilFlaskObjectId), new UWObject(0xA0)) + " | "
                + fUseOnWorldLog(lOUse, pOScene, new UWObject((ushort)UWEndgameRules.FirstBonesObjectId), pOCoin),
                "[line, ended, say " + (pbUw2 ? 193 : 178) + "] | [line, ended, say " + fRows(pbUw2).NoEffectLine + "]");

            // A DOOR from the session's doors: the key and the spike find it there.
            UWObject lODoor = fUseThingAt(0x140, pOCoin);

            pOSession.World.Doors.Add(new UWDoorActor(lODoor, UWDoorMotion.Door(), null,
                new FakeDoorHost { Level = pOLevel, Session = pOSession }));
            Check.Str(lsPre + "a closed door from the session's doors: the key, the spike",
                fUseOnWorldLog(lOUse, pOScene, lOKey, lODoor) + " | "
                + fUseOnWorldLog(lOUse, pOScene, new UWObject((ushort)UWObjectMechanics.SpikeObjectId), lODoor),
                pbUw2 ? "[line, ended, say 4] | [line, ended]" : "[line, ended, say 4] | [line, ended, say 130]");
        }

        /// <summary>
        /// THE QUESTION, THE LOOK AND THE TALK (G-f3e-4a, D173 to D174 (a)): the session's yes or no question holds the game
        /// until the frame after its answer and takes one at a time; the bridge's use speaks (the core's RectLook), the
        /// second game's bottle and horn work from the world; the look in the world says its lines and then sets off the
        /// look trigger, in the pack the trigger first; TalkTo for both games - nothing, a thing, the game's own (the first
        /// game's shrine and silent decal, the second game's wisp), a creature turned against the player, one that answers
        /// on its slot.
        /// </summary>
        private static void fCheckLookAndTalkOfGame(UWGameSession pOSession, RecordingUseScene pOScene, UWLevel pOLevel, UWObject pOCoin,
            DataImport pOData, bool pbUw2, string psGame)
        {
            UWSessionUse lOUse = pOSession.Use;
            UWSessionPrompt lOPrompt = pOSession.Prompt;
            bool? lbAnswer = null;

            // THE QUESTION: one at a time, the game held until the frame after the answer.
            bool lbFirst = lOPrompt.Ask("Smoke? ", pbYes => lbAnswer = pbYes);
            bool lbSecond = lOPrompt.Ask("Again? ", null);
            string lsShown = lOPrompt.Question.PromptText;
            bool lbHeld = UWClockHolds.IsHeldBy(UWClockHolds.QuestionHold);

            lOPrompt.Answer(false);

            bool lbHeldInFrame = UWClockHolds.IsHeldBy(UWClockHolds.QuestionHold);

            pOSession.BeginFrame(new UWFrameInput(0.01, false, false));

            Check.Str("session question " + psGame + ": asked once, the second refused, \"Yes\" shown, the game held, the answer no",
                lbFirst + " " + lbSecond + " " + lsShown + " " + lbHeld + " " + lbAnswer, "True False Smoke? Yes True False");
            Check.Str("session question " + psGame + ": still held in the answer's frame, free from the next",
                lbHeldInFrame + " " + UWClockHolds.IsHeldBy(UWClockHolds.QuestionHold), "True False");

            // THE BRIDGE'S USE (RectLook with -1): "You see a bridge.", with flags of 2 and more the floor they name.
            UWObject lOBridge = fUseThingAt(0x164, pOCoin);
            UWObject lOFloorBridge = fUseThingAt(0x164, pOCoin);

            lOFloorBridge.Flags = 2;

            Check.Str("session use " + psGame + ": a bridge says its line (" + pOSession.Game.Use.BridgeString + "), one with flags 2 its floor",
                fUseLog(lOUse, pOScene, lOBridge) + " | " + fUseLog(lOUse, pOScene, lOFloorBridge),
                "Used [say " + pOSession.Game.Use.BridgeString + ", spell] | Used [line, spell]");

            if (pbUw2)
                Check.Str("session use UW2: the stoppered bottle and the horn work from the world (UseUnique asks no how)",
                    fUseLog(lOUse, pOScene, fUseThingAt(UWToolRulesUw2.StopperedBottle, pOCoin)) + " | "
                    + fUseLog(lOUse, pOScene, fUseThingAt(UWToolRulesUw2.Horn, pOCoin)), "Used [tool, spell] | Used [tool, spell]");

            // THE LOOK: in the world the lines, then the trigger (no trap on a coin); in the pack the trigger first.
            UWSessionLook lOLook = pOSession.Look;

            pOScene.RecordsTriggers = true;
            pOScene.Log.Clear();
            lOLook.LookAtWorld(pOCoin, true);

            string lsWorld = fLogOf(pOScene);

            pOScene.Log.Clear();
            lOLook.LookAtCarried(pOCoin);

            string lsCarried = fLogOf(pOScene);

            pOScene.RecordsTriggers = false;

            Check.Str("session look " + psGame + ": in the world the lines and then the trigger, in the pack the trigger first",
                lsWorld + " | " + lsCarried, "[look line, trigger] | [trigger, carried look]");

            // THE TALK: nothing, a thing, the game's own, a creature against the player, one that answers.
            UWSessionTalk lOTalk = pOSession.Talk;
            IUWConversationVariant lIVariant = pOSession.Game.Conversation;
            string lsNothing = lIVariant.NothingToTalkString > 0 ? "say " + lIVariant.NothingToTalkString : "line";

            Check.Str("session talk " + psGame + ": nothing and a coin cannot be talked to", fTalkLog(lOTalk, pOScene, null) + " | "
                + fTalkLog(lOTalk, pOScene, pOCoin), "False [" + lsNothing + "] | False [line]");

            if (pbUw2)
                Check.Str("session talk UW2: a wisp talks through its stand-in (slot 0x30)",
                    fTalkLog(lOTalk, pOScene, new UWObject((ushort)UWTalkRulesUw2.WispId)), "True [talk " + UWTalkRulesUw2.WispWhoami + "]");
            else
            {
                string lsShrine = fTalkLog(lOTalk, pOScene, new UWObject((ushort)UWShrineRules.ShrineObjectId)) + " " + pOSession.Prompt.IsTyping;

                // The mantra typed and answered: the seat chants it.
                foreach (char lcLetter in "Ra")
                    pOSession.Prompt.Type(lcLetter);

                pOSession.Prompt.AnswerText();

                Check.Str("session talk UW1: the shrine asks the mantra and chants the answer, the decal without the princess says nothing",
                    lsShrine + " " + fLogOf(pOScene) + " | " + fTalkLog(lOTalk, pOScene, new UWObject((ushort)UWClickRules.SpecialDecorationObjectId)),
                    "False [] True [chant Ra] | False []");
            }

            UWNpc lOAgainst = new UWNpc(0x44) { ID = 0x44, NPCwhoami = 0, NPCGoal = 5, NPCGTarg = 1, NPCAttitude = 1 };

            Check.Str("session talk " + psGame + ": a creature fighting the player gives no response", fTalkLog(lOTalk, pOScene, lOAgainst),
                "False [line]");

            UWNpc lOPartner = null;
            int liSlot = 0;

            foreach (UWObject lOThing in pOLevel.Masterlist)
            {
                if (lOThing is UWNpc lONpc && lONpc.NPCwhoami != 0 && UWTalkRules.Answer(lONpc, pOData.Conversations, false, lIVariant,
                    out liSlot) == UWTalkRules.AnswerEnum.Talks)
                {
                    lOPartner = lONpc;
                    break;
                }
            }

            Check.Str("session talk " + psGame + ": the first willing creature of level 1 talks on its whoami's slot",
                lOPartner != null ? fTalkLog(lOTalk, pOScene, lOPartner) + " " + (liSlot == lOPartner.NPCwhoami) : "none",
                "True [talk " + liSlot + "] True");
            Check.Str("session talk: the slot of a creature without whoami is its class's", UWTalkRules.SlotOf(new UWNpc(0x4A) { ID = 0x4A })
                .ToString("X"), "10A");
        }

        /// <summary>
        /// THE COUNT, THE TEXT, THE HOLD, THE COMMAND AND THE CAMP (G-f3e-4b, D174 (b), D175 (a)): "Move how many?" and the
        /// typed text are the session's questions beside the yes or no one, one at a time; the input stays the question's
        /// through the answer's frame and, when a mouse button answered, until the buttons are up, the clock with it; the
        /// command mode is deal_with_icons for both games (the lit icon off again, the fight the record's drawn weapon, any
        /// other icon sheathes it, the weapon hand's toggle); camp sleeps in a carried bedroll, else on the ground, and not
        /// while a night is shown.
        /// </summary>
        private static void fCheckQuestionsAndCommandOfGame(UWGameSession pOSession, RecordingUseScene pOScene, string psGame)
        {
            UWSessionPrompt lOPrompt = pOSession.Prompt;
            int liCounted = -1;

            // THE COUNT: one at a time, the number clamped to the stack, a cancel takes nothing.
            bool lbAsked = lOPrompt.AskCount(5, piCount => liCounted = piCount);
            bool lbOther = lOPrompt.Ask("Smoke? ", null);

            lOPrompt.AnswerCount(9);

            int liClamped = liCounted;

            lOPrompt.AskCount(5, piCount => liCounted = piCount);
            lOPrompt.AnswerCount(0);

            Check.Str("session question " + psGame + ": the count asked, a yes or no refused meanwhile, 9 of 5 takes 5, a cancel none",
                lbAsked + " " + lbOther + " " + liClamped + " " + liCounted, "True False 5 0");

            // THE TEXT: ten letters at most, backspace, the empty answer, the drop tells nobody.
            string lsTyped = null;

            lOPrompt.AskText("Chant: ", 3, psText => lsTyped = psText);

            foreach (char lcLetter in "Ohm!")
                lOPrompt.Type(lcLetter);

            string lsFull = lOPrompt.Text;

            lOPrompt.Backspace();
            lOPrompt.AnswerText();

            string lsAnswered = lsTyped;

            lOPrompt.AskText("Chant: ", 3, psText => lsTyped = psText);
            lOPrompt.Type('X');
            lOPrompt.AnswerText(true);

            string lsEmpty = lsTyped;

            lsTyped = "untouched";
            lOPrompt.AskText("Chant: ", 3, psText => lsTyped = psText);
            lOPrompt.DropText();

            Check.Str("session question " + psGame + ": the text keeps three of four letters, backspace, the empty answer, a drop answers nothing",
                lsFull + " " + lsAnswered + " [" + lsEmpty + "] " + lsTyped, "Ohm Oh [] untouched");

            // THE HOLD: through the answer's frame; answered by a button, until the buttons are up.
            pOSession.BeginFrame(new UWFrameInput(0.01, false, false));
            lOPrompt.Ask("Smoke? ", null);

            bool lbAsking = lOPrompt.HoldsInput && UWClockHolds.IsHeldBy(UWClockHolds.QuestionHold);

            lOPrompt.Answer(true, true);

            bool lbAnswerFrame = lOPrompt.HoldsInput;

            pOSession.BeginFrame(new UWFrameInput(0.01, false, false, true));

            bool lbButtonHeld = lOPrompt.HoldsInput && UWClockHolds.IsHeldBy(UWClockHolds.QuestionHold);

            pOSession.BeginFrame(new UWFrameInput(0.01, false, false, false));

            bool lbFree = !lOPrompt.HoldsInput && !UWClockHolds.IsHeldBy(UWClockHolds.QuestionHold);

            lOPrompt.AskCount(3, null);
            lOPrompt.AnswerCount(1);

            bool lbKeyFrame = lOPrompt.HoldsInput;

            pOSession.BeginFrame(new UWFrameInput(0.01, false, false, true));

            Check.Str("session question " + psGame + ": asked held, the answer's frame held, a button answer held while the button is, then free; a key answer free the next frame",
                lbAsking + " " + lbAnswerFrame + " " + lbButtonHeld + " " + lbFree + " " + lbKeyFrame + " " + lOPrompt.HoldsInput,
                "True True True True True False");

            // THE COMMAND MODE.
            UWSessionCommand lOCommand = pOSession.Command;
            List<string> lOChanges = new List<string>();
            System.Action<UWCommandMode> lFChanged = peBefore => lOChanges.Add(peBefore + ">" + lOCommand.Mode);

            lOCommand.Reset();
            lOCommand.Changed += lFChanged;

            try
            {
                lOCommand.Choose(UWCommandMode.Look);

                string lsLook = lOCommand.Mode + " " + lOCommand.ShowsRedX;

                lOCommand.Choose(UWCommandMode.Look);
                lOCommand.Choose(UWCommandMode.Talk);
                lOCommand.Choose(UWCommandMode.Fight);

                string lsFight = lOCommand.Mode + " " + pOSession.PlayerState.IsWeaponDrawn;

                lOCommand.Choose(UWCommandMode.Use);

                string lsUse = lOCommand.Mode + " " + pOSession.PlayerState.IsWeaponDrawn;

                lOCommand.Choose(UWCommandMode.Options);
                lOCommand.ToggleFight();
                lOCommand.ToggleFight();

                Check.Str("session command " + psGame + ": look lit (the red X), off again, talk, the fight draws, use sheathes, options nothing, the hand toggles",
                    lsLook + " | " + lsFight + " | " + lsUse + " | " + lOCommand.Mode + " | " + string.Join(" ", lOChanges),
                    "Look True | Fight True | Use False | None | None>Look Look>None None>Talk Talk>Fight Fight>Use Use>Fight Fight>None");
            }
            finally
            {
                lOCommand.Changed -= lFChanged;
                lOCommand.Reset();
            }

            // CAMP: on the ground, with a bedroll in it, not while a night is shown.
            UWInventoryModel lOInventory = pOSession.PlayerState.Inventory;

            pOScene.Log.Clear();
            pOSession.Use.Camp();

            UWObject lOBedroll = new UWObject((ushort)UWSleepRules.BedrollObjectId);

            lOInventory.PickUpToCursor(lOBedroll);
            lOInventory.DropCursorItemInFirstFreeBackpackSlot();
            pOSession.Use.Camp();
            UWClockHolds.Hold(UWClockHolds.NightHold);

            bool lbNight;

            try
            {
                lbNight = pOSession.Use.Camp();
            }
            finally
            {
                UWClockHolds.Release(UWClockHolds.NightHold);
            }

            Check.Str("session camp " + psGame + ": on the ground, in a carried bedroll, refused while a night is shown",
                fLogOf(pOScene) + " " + lbNight, "[camp ground, camp bedroll] False");
        }

        private static string fTalkLog(UWSessionTalk pOTalk, RecordingUseScene pOScene, UWObject pOThing)
        {
            pOScene.Log.Clear();

            bool lbTalks = pOTalk.TalkTo(pOThing);

            return lbTalks + " " + fLogOf(pOScene);
        }

        private static UWToolRows fRows(bool pbUw2)
        {
            return pbUw2 ? UWToolRows.Uw2 : UWToolRows.Uw1;
        }

        private static string fLogOf(RecordingUseScene pOScene)
        {
            return "[" + string.Join(", ", pOScene.Log) + "]";
        }

        /// <summary>pOThing waits and the click in the view names pOTarget (null: nothing).</summary>
        private static string fUseOnWorldLog(UWSessionUse pOUse, RecordingUseScene pOScene, UWObject pOThing, UWObject pOTarget)
        {
            pOScene.Log.Clear();
            pOUse.BeginUseOn(pOThing);
            pOUse.ApplyOnWorld(pOTarget);

            return fLogOf(pOScene);
        }

        /// <summary>pOThing waits and the click in the pack names pOTarget; the mode ended after, or not.</summary>
        private static string fUseOnCarriedLog(UWSessionUse pOUse, RecordingUseScene pOScene, UWObject pOThing, UWObject pOTarget)
        {
            pOScene.Log.Clear();
            pOUse.BeginUseOn(pOThing);
            pOUse.ApplyOnCarried(pOTarget);

            string lsLog = fLogOf(pOScene);

            pOUse.CancelUseOn();

            return lsLog;
        }

        private static string fFar(System.Action pfStandFar, System.Action pfStandNear, System.Func<string> pfDo)
        {
            pfStandFar();

            try
            {
                return pfDo();
            }
            finally
            {
                pfStandNear();
            }
        }

        private static string fCarriedLog(UWSessionUse pOUse, RecordingUseScene pOScene, int piId)
        {
            pOScene.Log.Clear();

            UWUseOutcome leOutcome = pOUse.UseCarried(new UWObject((ushort)piId));

            return leOutcome + " [" + string.Join(", ", pOScene.Log) + "]";
        }

        /// <summary>A thing of piId lying where pOAt lies (the record's tile and spot: what the reach measures).</summary>
        private static UWObject fUseThingAt(int piId, UWObject pOAt)
        {
            return new UWObject((ushort)piId)
            {
                TileX = pOAt.TileX, TileY = pOAt.TileY, XPos = pOAt.XPos, YPos = pOAt.YPos, ZPos = pOAt.ZPos
            };
        }

        private static string fUseLog(UWSessionUse pOUse, RecordingUseScene pOScene, UWObject pOThing)
        {
            pOScene.Log.Clear();

            UWUseOutcome leOutcome = pOUse.Use(pOThing);

            return leOutcome + " [" + string.Join(", ", pOScene.Log) + "]";
        }
    }
}
