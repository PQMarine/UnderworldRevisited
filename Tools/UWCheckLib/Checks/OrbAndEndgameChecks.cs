using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// TYBAL'S ORB, THE KEY, THE SPIKE, THE BONES AND THE TALISMANS IN THE CORE (cleanup plan 2, phase G step G-b2,
    /// 2026-12-17; UWItemTargetUse and UWEndgame on the Unity side until then):
    /// - the orb rock from the hand and thrown (UWTybalOrbRules.UseOrbRock, SmashOrb, BreakOrb) on the first game's real
    ///   lair: the orb gone, its picture at its own spot, the mana back, every Tybal halved once and only once;
    /// - the spike on a closed, an open and a door-less door object and on no door (UWItemApplications.ApplySpike);
    /// - the Key of Infinity on the first textured-door wall panel of the first game and on a plain one (UseKeyOfInfinity);
    /// - the bones (UWEndgameRules.ApplyBones): no grave, ordinary bones, Garamon's at another grave, Garamon's at his grave
    ///   with the talk, the bones gone before it and the burial trigger fired only after the conversation;
    /// - the talisman in the lava with the player's life from the world's player (TalismanInLava).
    /// Re-record with --only OrbAndEndgame --record when a change is meant.
    /// </summary>
    public static partial class SelfChecks
    {
        /// <summary>What the core's item actions asked of the game, in order.</summary>
        private sealed class LoggingItemActionHost : IUWItemActionHost
        {
            public readonly List<string> Log;

            public LoggingItemActionHost(List<string> pOLog)
            {
                Log = pOLog;
            }

            public void Say(int piGeneralString) { Log.Add("say " + piGeneralString); }

            public bool SetOff(UWTriggerKind peKind, UWObject pOThing)
            {
                Log.Add("set off " + peKind + " 0x" + (pOThing != null ? pOThing.ID.ToString("X") : "-"));

                return true;
            }

            public bool FireTrigger(UWObject pOTrigger)
            {
                Log.Add("fire 0x" + (pOTrigger != null ? pOTrigger.ID.ToString("X") : "-"));

                return true;
            }

            public void TalkTo(UWNpc pOPartner, int piConversation)
            {
                Log.Add("talk 0x" + pOPartner.ID.ToString("X") + " attitude " + pOPartner.NPCAttitude + " or conversation " + piConversation);
            }
        }

        private static void fCheckOrbAndEndgame(CheckContext pOContext)
        {
            Check.Group("OrbAndEndgame (phase G step G-b2: orb, key, spike, bones, talismans in the core)");

            if (pOContext.Data == null || pOContext.Data.Levels == null)
            {
                Check.Pass("orb and endgame", "no first game here: skipped");

                return;
            }

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                fOrbBreak(pOContext, false, lONow);
                fOrbBreak(pOContext, true, lONow);
                fOrbRockElsewhere(pOContext);
                fSpikes(pOContext);
                fKeyOfInfinity(pOContext, lONow);
                fBones(pOContext, lONow);
                fTalismans(pOContext);

                fComparePins(pOContext, "orb-and-endgame.txt", "orb and endgame", lONow, psKey => psKey.Split(' ')[1]);
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>A fresh first-game world on a level: the fixture's session current, a fake world over it with a player.</summary>
        private static FakeWorld fEndgameWorld(CheckContext pOContext, int piLevel, List<string> pOLog, out MobileFixture pOFixture)
        {
            DataImport lOData = new DataImport(pOContext.DataPath, null, null, UWGameProfiles.Uw1);

            pOFixture = fMobileFixture(lOData, lOData.Levels[piLevel], UWGame.Uw1);
            UWGameSession.MakeCurrent(pOFixture.Session);

            FakeWorld lOWorld = new FakeWorld(pOLog)
            {
                Data = lOData, Level = lOData.Levels[piLevel], LevelIndex = piLevel, SessionOf = pOFixture.Session,
                RemovesFromTiles = true
            };

            lOWorld.Body.Numbers = new UWPlayerVitals(null);

            return lOWorld;
        }

        /// <summary>The first object of an id on a level, or null.</summary>
        private static UWObject fFirstObject(UWLevel pOLevel, Func<UWObject, bool> pfWanted)
        {
            for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
            {
                for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                {
                    UWTile lOTile = pOLevel.GetTile(liX, liY);

                    if (lOTile == null || lOTile.ObjectsInTile == null)
                        continue;

                    UWObject lOFound = lOTile.ObjectsInTile.Find(o => o != null && pfWanted(o));

                    if (lOFound != null)
                        return lOFound;
                }
            }

            return null;
        }

        private static void fOrbBreak(CheckContext pOContext, bool pbThrown, SortedDictionary<string, string> pONow)
        {
            string lsHow = pbThrown ? "thrown" : "hand";
            string lsName = "orb and endgame: uw1 the orb rock " + (pbThrown ? "thrown" : "from the hand") + " ";
            int liLair = UWTybalOrbRules.LairLevelIndex;
            List<string> lOLog = new List<string>();
            FakeWorld lOWorld = fEndgameWorld(pOContext, liLair, lOLog, out MobileFixture lOFixture);
            LoggingItemActionHost lOHost = new LoggingItemActionHost(lOLog);
            UWObject lOOrb = fFirstObject(lOWorld.Level, o => o.ID == UWObjectMechanics.TyballOrbObjectId);
            UWCreatureActor lOTybal = fMovedActor(lOFixture, a => a.IsTybal);

            if (lOOrb == null || lOTybal == null)
            {
                Check.Fail(lsName, "no orb or no Tybal on level " + (liLair + 1));

                return;
            }

            UWGameFlags.OrbManaBackup = 24;
            lOWorld.Body.Numbers.SetMana(0, 0);

            int liHp = lOTybal.Record.HitPoints;
            UWInventoryModel lOInventory = new UWInventoryModel(() => lOWorld.Data, () => lOWorld.Level);
            UWObject lORock = new UWObject(UWObjectMechanics.OrbRockObjectId);

            lOInventory.Backpack[0] = lORock;

            if (pbThrown)
                UWTybalOrbRules.SmashOrb(lOWorld, lOOrb, lOHost);
            else
                UWTybalOrbRules.UseOrbRock(lOWorld, lOOrb, lORock, lOInventory, lOHost);

            int liWeak = lOTybal.Record.HitPoints;

            Check.Str(lsName + "breaks it: the orb out of its tile, its picture, the line; the mana back; Tybal halved plus one",
                UWGameFlags.OrbDestroyed + " " + lOWorld.Level.GetTile(lOOrb.TileX, lOOrb.TileY).ObjectsInTile.Contains(lOOrb) + " "
                + lOWorld.Body.Numbers.CurrentMana + "/" + lOWorld.Body.Numbers.MaxMana + " " + liWeak + " " + lOTybal.Record.NoLevelExitHealing,
                "True False 24/24 " + UWTybalOrbRules.WeakenedHitPoints(liHp) + " True");
            Check.Bool(lsName + (pbThrown ? "keeps the rock" : "uses up the rock"), lOInventory.Backpack[0] == null, !pbThrown);

            // ONCE ONLY: a second strike (a thrown rock sweeps the orb again) neither breaks nor halves again.
            Check.Str(lsName + "a second time does nothing",
                UWTybalOrbRules.BreakOrb(lOWorld, lOOrb) + " " + lOTybal.Record.HitPoints, "False " + liWeak);

            pONow["uw1 orb " + lsHow] = "orb at " + lOOrb.TileX + "," + lOOrb.TileY + " Tybal " + liHp + " to " + liWeak
                + " [" + string.Join("; ", lOLog) + "]";
        }

        private static void fOrbRockElsewhere(CheckContext pOContext)
        {
            List<string> lOLog = new List<string>();
            FakeWorld lOWorld = fEndgameWorld(pOContext, 0, lOLog, out MobileFixture lOFixture);
            LoggingItemActionHost lOHost = new LoggingItemActionHost(lOLog);
            UWInventoryModel lOInventory = new UWInventoryModel(() => lOWorld.Data, () => lOWorld.Level);
            UWObject lORock = new UWObject(UWObjectMechanics.OrbRockObjectId);
            UWObject lOBarrel = new UWObject(0x15A);

            lOInventory.Backpack[0] = lORock;
            UWTybalOrbRules.UseOrbRock(lOWorld, lOBarrel, lORock, lOInventory, lOHost);
            UWTybalOrbRules.SmashOrb(lOWorld, lOBarrel, lOHost);

            Check.Str("orb and endgame: uw1 the orb rock on anything else: no effect from the hand, nothing thrown, the rock kept",
                "[" + string.Join("; ", lOLog) + "] " + (lOInventory.Backpack[0] == lORock) + " " + UWGameFlags.OrbDestroyed,
                "[say " + UWStringIds.NoEffectMessage + "] True False");
        }

        private static void fSpikes(CheckContext pOContext)
        {
            const int liSpikeId = 0x10F;
            string[] lsCases = { "closed door", "open door", "door without a door", "no door" };

            for (int liCase = 0; liCase < lsCases.Length; liCase++)
            {
                List<string> lOLog = new List<string>();
                FakeWorld lOWorld = fEndgameWorld(pOContext, 0, lOLog, out MobileFixture lOFixture);
                LoggingItemActionHost lOHost = new LoggingItemActionHost(lOLog);
                UWInventoryModel lOInventory = new UWInventoryModel(() => lOWorld.Data, () => lOWorld.Level);
                UWObject lOSpike = new UWObject(liSpikeId);
                UWObject lODoor = new UWObject((ushort)(liCase == 3 ? 0x15A : 0x140));

                lOInventory.Backpack[0] = lOSpike;

                if (liCase < 2)
                    lOWorld.DoorList.Add(new FakeDoor(lOLog, lODoor, liCase == 0));

                UWItemApplications.ApplySpike(lODoor, liCase != 3, lOWorld.Doors, lOSpike, lOInventory, lOHost);

                bool lbSpiked = liCase == 0 || liCase == 2;

                Check.Str("orb and endgame: uw1 the spike on a " + lsCases[liCase],
                    "[" + string.Join("; ", lOLog) + "] spike " + (lOInventory.Backpack[0] != null ? "kept" : "used") + " owner " + lODoor.Owner,
                    "[say " + (lbSpiked ? 130 : 129) + "] spike " + (lbSpiked ? "used" : "kept") + " owner "
                    + (lbSpiked ? UWObjectMechanics.FreshDoorSpikeOwner : 0));
            }
        }

        private static void fKeyOfInfinity(CheckContext pOContext, SortedDictionary<string, string> pONow)
        {
            DataImport lOData = pOContext.Data;
            int liLevel = -1;
            UWObject lOPanel = null;
            UWObject lOPlain = null;

            for (int liAt = 0; liAt < lOData.Levels.Count && lOPanel == null; liAt++)
            {
                if (lOData.Levels[liAt] == null)
                    continue;

                lOPanel = fFirstObject(lOData.Levels[liAt], o => o.ID == UWObjectIds.WallPanel && o.Texture != null
                    && lOData.Terrain.GetWallTerrain(o.Texture.Index) == UWTerrain.TerrainType.TexturedDoor);

                if (lOPanel != null)
                    liLevel = liAt;

                if (lOPlain == null)
                    lOPlain = fFirstObject(lOData.Levels[liAt], o => o.ID == UWObjectIds.WallPanel && o.Texture != null
                        && lOData.Terrain.GetWallTerrain(o.Texture.Index) != UWTerrain.TerrainType.TexturedDoor);
            }

            Check.Bool("orb and endgame: uw1 has a textured-door wall panel and a plain one", lOPanel != null && lOPlain != null, true);

            if (lOPanel == null || lOPlain == null)
                return;

            UWObject[] lOTargets = { lOPanel, lOPlain };

            for (int liCase = 0; liCase < 2; liCase++)
            {
                List<string> lOLog = new List<string>();
                LoggingItemActionHost lOHost = new LoggingItemActionHost(lOLog);
                UWInventoryModel lOInventory = new UWInventoryModel(() => lOData, () => null);
                UWObject lOKey = new UWObject(0xE7);

                lOInventory.Backpack[0] = lOKey;
                UWItemApplications.UseKeyOfInfinity(lOTargets[liCase], lOData, lOKey, lOInventory, lOHost);

                string lsLog = "[" + string.Join("; ", lOLog) + "] key " + (lOInventory.Backpack[0] != null ? "kept" : "used");

                Check.Str("orb and endgame: uw1 the Key of Infinity on a " + (liCase == 0 ? "textured-door panel" : "plain panel"), lsLog,
                    liCase == 0 ? "[set off Open 0x" + UWObjectIds.WallPanel.ToString("X") + "] key used"
                        : "[say " + UWStringIds.NoEffectMessage + "] key kept");

                if (liCase == 0)
                    pONow["uw1 key panel"] = "level " + (liLevel + 1) + " tile " + lOPanel.TileX + "," + lOPanel.TileY + " texture "
                        + lOPanel.Texture.Index + " " + lsLog;
            }
        }

        private static void fBones(CheckContext pOContext, SortedDictionary<string, string> pONow)
        {
            // Garamon's grave is on level 5 (UWEndgameRules.GaramonGrave), as is the burial's trigger tile.
            const int liGraveLevel = 4;
            string[] lsCases = { "on no grave", "ordinary at a grave", "Garamon's at another grave", "Garamon's at his grave",
                "Garamon's at his grave from the cursor" };

            for (int liCase = 0; liCase < lsCases.Length; liCase++)
            {
                List<string> lOLog = new List<string>();
                FakeWorld lOWorld = fEndgameWorld(pOContext, liGraveLevel, lOLog, out MobileFixture lOFixture);
                LoggingItemActionHost lOHost = new LoggingItemActionHost(lOLog);
                UWInventoryModel lOInventory = new UWInventoryModel(() => lOWorld.Data, () => lOWorld.Level);
                UWObject lOHis = fFirstObject(lOWorld.Level, o => UWEndgameRules.GetGraveNumber(o) == UWEndgameRules.GaramonGrave);
                UWObject lOOther = fFirstObject(lOWorld.Level, o => o.ID == UWEndgameRules.GravestoneObjectId
                    && UWEndgameRules.GetGraveNumber(o) != UWEndgameRules.GaramonGrave);

                if (lOHis == null || lOOther == null)
                {
                    Check.Fail("orb and endgame: uw1 bones", "no Garamon grave or no other grave on level " + (liGraveLevel + 1));

                    return;
                }

                UWObject lOBones = new UWObject(UWEndgameRules.FirstBonesObjectId);
                UWObject lOTarget = liCase == 0 ? new UWObject(0x15A) : liCase == 1 || liCase == 2 ? lOOther : lOHis;

                if (liCase >= 2)
                    lOBones.Owner = UWEndgameRules.GaramonBonesOwner;

                lOInventory.Backpack[0] = lOBones;

                if (liCase == 4)
                    lOInventory.BeginDragFromBackpack(0);

                UWEndgameRules.ApplyBones(lOBones, lOTarget, lOWorld, lOInventory, lOHost);

                string lsAt = "[" + string.Join("; ", lOLog) + "] bones " + (lOInventory.Backpack[0] != null || lOInventory.CursorItem != null
                    ? "kept" : "gone") + " buried " + UWGameFlags.GaramonBuried + " destroyable " + UWGameFlags.TalismansDestroyable;

                if (liCase < 3)
                {
                    string[] lsWant = {
                        "[say " + UWStringIds.NoEffectMessage + "] bones kept buried False destroyable False",
                        "[say " + UWEndgameRules.FinalRestingPlaceMessage + "] bones gone buried False destroyable False",
                        "[say " + UWEndgameRules.NotAtRestMessage + "] bones kept buried False destroyable False" };

                    Check.Str("orb and endgame: uw1 bones " + lsCases[liCase], lsAt, lsWant[liCase]);

                    continue;
                }

                UWGameSession lOSession = lOFixture.Session;
                int liBeforeRun = lOLog.Count;

                lOSession.Schedule.Run(true);

                bool lbWaited = lOLog.Count == liBeforeRun;

                lOSession.Schedule.Run(true);

                UWTile lOTriggerTile = lOWorld.Level.GetTile(UWRules.Current.Story.BurialTrigger.TileX, UWRules.Current.Story.BurialTrigger.TileY);
                string lsTrigger = "0x" + lOTriggerTile.ObjectsInTile[0].ID.ToString("X");

                Check.Str("orb and endgame: uw1 bones " + lsCases[liCase] + ": bones gone before the talk, the grave set, the trigger after it",
                    lsAt + " grave " + UWEndgameRules.GetGraveNumber(lOHis) + " waited " + lbWaited + " then " + lOLog[lOLog.Count - 1],
                    "[talk 0x7E attitude 3 or conversation " + UWEndgameRules.GaramonConversation + "] bones gone buried True destroyable True grave "
                    + UWEndgameRules.GaramonBuriedGrave + " waited True then fire " + lsTrigger);

                if (liCase == 3)
                    pONow["uw1 bones burial"] = "grave at " + lOHis.TileX + "," + lOHis.TileY + " trigger " + lsTrigger + " at "
                        + UWRules.Current.Story.BurialTrigger.TileX + "," + UWRules.Current.Story.BurialTrigger.TileY + " [" + string.Join("; ", lOLog) + "]";
            }
        }

        private static void fTalismans(CheckContext pOContext)
        {
            int liVolcano = UWEndgameRules.VolcanoLevelIndex;
            List<string> lOLog = new List<string>();
            FakeWorld lOWorld = fEndgameWorld(pOContext, liVolcano, lOLog, out MobileFixture lOFixture);

            UWGameFlags.TalismansDestroyable = true;
            UWQuestFlags.Set(UWEndgameRules.TalismanQuestFlag, 2);

            UWPlayerVitals lOVitals = lOWorld.Body.Numbers;
            int liHp = lOVitals.CurrentHP;

            lOVitals.ApplyConversationValues(lOVitals.Hunger, 0, lOVitals.CurrentMana, lOVitals.Poison);

            UWEndgameRules.TalismanOutcome leDead = UWEndgameRules.TalismanInLava(lOWorld, new UWObject(10), 32, 32, out int liLeft);

            lOVitals.ApplyConversationValues(lOVitals.Hunger, liHp, lOVitals.CurrentMana, lOVitals.Poison);

            // No player's vitals counts as alive (the scene without a character before).
            lOWorld.Body.Numbers = null;

            UWEndgameRules.TalismanOutcome leFirst = UWEndgameRules.TalismanInLava(lOWorld, new UWObject(310), 32, 32, out int liFirstLeft);
            int liLinesBefore = lOLog.Count;
            UWEndgameRules.TalismanOutcome leLast = UWEndgameRules.TalismanInLava(lOWorld, new UWObject(10), 33, 31, out liLeft);

            Check.Str("orb and endgame: uw1 a talisman in the lava: a dead player burns none, no vitals counts as alive; the last one's line",
                leDead + " " + leFirst + " " + liFirstLeft + " " + leLast + " " + UWQuestFlags.Get(UWEndgameRules.TalismanQuestFlag) + " ["
                + string.Join("; ", lOLog.GetRange(liLinesBefore, lOLog.Count - liLinesBefore)) + "]",
                "NotApplicable Flame 1 Last 0 [general "
                + UWEndgameSequence.RendingSoundMessage + "]");

            UWQuestFlags.Set(UWEndgameRules.TalismanQuestFlag, 0);
        }
    }
}
