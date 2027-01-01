using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// TYBAL'S ORB, THE KEY, THE SPIKE, THE BONES AND THE TALISMANS IN THE CORE:
    /// - the orb rock from the hand and thrown (UWTybalOrbRules.UseOrbRock, SmashOrb, BreakOrb) on the first game's real
    ///   lair: the orb gone, its picture at its own spot, the mana back, every Tybal halved once and only once;
    /// - the spike on a closed, an open and a door-less door object and on no door (UWUseOn.ApplySpike);
    /// - the Key of Infinity on the first textured-door wall panel of the first game and on a plain one (UseKeyOfInfinity);
    /// - the bones (UWEndgameRules.ApplyBones): no grave, ordinary bones, Garamon's at another grave, Garamon's at his grave
    ///   with the talk, the bones gone before it and the burial trigger fired only after the conversation;
    /// - the talisman in the lava with the player's life from the world's player (TalismanInLava).
    /// Re-record with --only OrbAndEndgame --record when a change is meant.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckOrbAndEndgame(CheckContext context)
        {
            Check.Group("OrbAndEndgame (phase G step G-b2: orb, key, spike, bones, talismans in the core)");

            if (context.Data == null || context.Data.Session.World.Levels == null)
            {
                Check.Pass("orb and endgame", "no first game here: skipped");

                return;
            }

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession before = Session;

            try
            {
                OrbBreak(context, false, now);
                OrbBreak(context, true, now);
                OrbRockElsewhere(context);
                Spikes(context);
                KeyOfInfinity(context, now);
                Bones(context, now);
                Talismans(context);

                ComparePins(context, "orb-and-endgame.txt", "orb and endgame", now, key => key.Split(' ')[1]);
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>A fresh first-game world on a level: the fixture's session current, a fake world over it with a player.</summary>
        private FakeWorld EndgameWorld(CheckContext context, int level, List<string> log, out MobileFixture fixture)
        {
            DataImport data = new DataImport(context.DataPath, null, null, UWGameProfiles.Uw1);

            fixture = MakeMobileFixture(data, data.Session.World.Levels[level], UWGame.Uw1);
            Session = fixture.Session;

            FakeWorld world = new FakeWorld(_context, log)
            {
                Data = data, Level = data.Session.World.Levels[level], LevelIndex = level, SessionOf = fixture.Session,
                RemovesFromTiles = true
            };

            world.Body.Numbers = new UWPlayerVitals(null, Session);
            new RecordingUsePort(log) { RecordsTriggers = true }.Register(Session);

            return world;
        }

        /// <summary>The first object of an id on a level, or null.</summary>
        private static UWObject FirstObject(UWLevel level, Func<UWObject, bool> wanted)
        {
            for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
            {
                for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                {
                    UWTile tile = level.GetTile(x, y);

                    if (tile == null || tile.ObjectsInTile == null)
                        continue;

                    UWObject found = tile.ObjectsInTile.Find(o => o != null && wanted(o));

                    if (found != null)
                        return found;
                }
            }

            return null;
        }

        private void OrbBreak(CheckContext context, bool thrown, SortedDictionary<string, string> now)
        {
            string how = thrown ? "thrown" : "hand";
            string name = "orb and endgame: uw1 the orb rock " + (thrown ? "thrown" : "from the hand") + " ";
            int lair = UWTybalOrbRules.LairLevelIndex;
            List<string> log = new List<string>();
            FakeWorld world = EndgameWorld(context, lair, log, out MobileFixture fixture);
            UWObject orb = FirstObject(world.Level, o => o.ID == UWObjectMechanics.TyballOrbObjectId);
            UWCreatureActor tybal = MovedActor(fixture, a => a.IsTybal);

            if (orb == null || tybal == null)
            {
                Check.Fail(name, "no orb or no Tybal on level " + (lair + 1));

                return;
            }

            Session.Story.OrbManaBackup = 24;
            world.Body.Numbers.SetMana(0, 0);

            int hp = tybal.Npc.HitPoints;
            UWInventoryModel inventory = new UWInventoryModel(() => world.Data, () => world.Level, Session);
            UWObject rock = new UWObject(UWObjectMechanics.OrbRockObjectId);

            inventory.Backpack[0] = rock;

            if (thrown)
                Session.TybalOrbRules.SmashOrb(world, orb);
            else
                Session.TybalOrbRules.UseOrbRock(world, orb, rock, inventory);

            int weak = tybal.Npc.HitPoints;

            Check.Str(name + "breaks it: the orb out of its tile, its picture, the line; the mana back; Tybal halved plus one",
                Session.Story.OrbDestroyed + " " + world.Level.GetTile(orb.TileX, orb.TileY).ObjectsInTile.Contains(orb) + " "
                + world.Body.Numbers.CurrentMana + "/" + world.Body.Numbers.MaxMana + " " + weak + " " + tybal.Npc.NoLevelExitHealing,
                "True False 24/24 " + UWTybalOrbRules.WeakenedHitPoints(hp) + " True");
            Check.Bool(name + (thrown ? "keeps the rock" : "uses up the rock"), inventory.Backpack[0] == null, !thrown);

            // ONCE ONLY: a second strike (a thrown rock sweeps the orb again) neither breaks nor halves again.
            Check.Str(name + "a second time does nothing",
                Session.TybalOrbRules.BreakOrb(world, orb) + " " + tybal.Npc.HitPoints, "False " + weak);

            now["uw1 orb " + how] = "orb at " + orb.TileX + "," + orb.TileY + " Tybal " + hp + " to " + weak
                + " [" + string.Join("; ", log) + "]";
        }

        private void OrbRockElsewhere(CheckContext context)
        {
            List<string> log = new List<string>();
            FakeWorld world = EndgameWorld(context, 0, log, out MobileFixture fixture);
            UWInventoryModel inventory = new UWInventoryModel(() => world.Data, () => world.Level, Session);
            UWObject rock = new UWObject(UWObjectMechanics.OrbRockObjectId);
            UWObject barrel = new UWObject(0x15A);

            inventory.Backpack[0] = rock;
            Session.TybalOrbRules.UseOrbRock(world, barrel, rock, inventory);
            Session.TybalOrbRules.SmashOrb(world, barrel);

            Check.Str("orb and endgame: uw1 the orb rock on anything else: no effect from the hand, nothing thrown, the rock kept",
                "[" + string.Join("; ", log) + "] " + (inventory.Backpack[0] == rock) + " " + Session.Story.OrbDestroyed,
                "[say " + UWStringIds.NoEffectMessage + "] True False");
        }

        private void Spikes(CheckContext context)
        {
            const int SpikeId = 0x10F;
            string[] cases = { "closed door", "open door", "door without a door", "no door" };

            for (int caseNumber = 0; caseNumber < cases.Length; caseNumber++)
            {
                List<string> log = new List<string>();
                FakeWorld world = EndgameWorld(context, 0, log, out MobileFixture fixture);
                UWInventoryModel inventory = new UWInventoryModel(() => world.Data, () => world.Level, Session);
                UWObject spike = new UWObject(SpikeId);
                UWObject door = new UWObject((ushort)(caseNumber == 3 ? 0x15A : 0x140));

                inventory.Backpack[0] = spike;

                if (caseNumber < 2)
                    world.DoorList.Add(new FakeDoor(log, door, caseNumber == 0));

                Session.UseOn.ApplySpike(door, caseNumber != 3, world.Doors.Find(door), spike, inventory);

                bool spiked = caseNumber == 0 || caseNumber == 2;

                Check.Str("orb and endgame: uw1 the spike on a " + cases[caseNumber],
                    "[" + string.Join("; ", log) + "] spike " + (inventory.Backpack[0] != null ? "kept" : "used") + " owner " + door.Owner,
                    "[say " + (spiked ? 130 : 129) + "] spike " + (spiked ? "used" : "kept") + " owner "
                    + (spiked ? UWObjectMechanics.FreshDoorSpikeOwner : 0));
            }
        }

        private void KeyOfInfinity(CheckContext context, SortedDictionary<string, string> now)
        {
            DataImport data = context.Data;
            int level = -1;
            UWObject panel = null;
            UWObject plain = null;

            for (int at = 0; at < data.Session.World.Levels.Count && panel == null; at++)
            {
                if (data.Session.World.Levels[at] == null)
                    continue;

                panel = FirstObject(data.Session.World.Levels[at], o => o.ID == UWObjectIds.WallPanel && o.Texture != null
                    && data.GameData.Terrain.GetWallTerrain(o.Texture.Index) == UWTerrain.TerrainType.TexturedDoor);

                if (panel != null)
                    level = at;

                if (plain == null)
                    plain = FirstObject(data.Session.World.Levels[at], o => o.ID == UWObjectIds.WallPanel && o.Texture != null
                        && data.GameData.Terrain.GetWallTerrain(o.Texture.Index) != UWTerrain.TerrainType.TexturedDoor);
            }

            Check.Bool("orb and endgame: uw1 has a textured-door wall panel and a plain one", panel != null && plain != null, true);

            if (panel == null || plain == null)
                return;

            UWObject[] targets = { panel, plain };

            for (int caseNumber = 0; caseNumber < 2; caseNumber++)
            {
                List<string> log = new List<string>();
                RecordingUsePort port = new RecordingUsePort(log) { RecordsTriggers = true };
                UWInventoryModel inventory = new UWInventoryModel(() => data, () => null, Session);
                UWObject key = new UWObject(0xE7);

                inventory.Backpack[0] = key;
                port.Register(data.Session);
                data.Session.UseOn.UseKeyOfInfinity(targets[caseNumber], key, inventory);
                RecordingUsePort.Remove(data.Session);

                string logLine = "[" + string.Join("; ", log) + "] key " + (inventory.Backpack[0] != null ? "kept" : "used");

                Check.Str("orb and endgame: uw1 the Key of Infinity on a " + (caseNumber == 0 ? "textured-door panel" : "plain panel"), logLine,
                    caseNumber == 0 ? "[trigger] key used"
                        : "[say " + UWStringIds.NoEffectMessage + "] key kept");

                if (caseNumber == 0)
                    now["uw1 key panel"] = "level " + (level + 1) + " tile " + panel.TileX + "," + panel.TileY + " texture "
                        + panel.Texture.Index + " " + logLine;
            }
        }

        private void Bones(CheckContext context, SortedDictionary<string, string> now)
        {
            // Garamon's grave is on level 5 (UWEndgameRules.GaramonGrave), as is the burial's trigger tile.
            const int GraveLevel = 4;
            string[] cases = { "on no grave", "ordinary at a grave", "Garamon's at another grave", "Garamon's at his grave",
                "Garamon's at his grave from the cursor" };

            for (int caseNumber = 0; caseNumber < cases.Length; caseNumber++)
            {
                List<string> log = new List<string>();
                FakeWorld world = EndgameWorld(context, GraveLevel, log, out MobileFixture fixture);
                UWInventoryModel inventory = new UWInventoryModel(() => world.Data, () => world.Level, Session);
                UWObject his = FirstObject(world.Level, o => UWEndgameRules.GetGraveNumber(o) == UWEndgameRules.GaramonGrave);
                UWObject other = FirstObject(world.Level, o => o.ID == UWEndgameRules.GravestoneObjectId
                    && UWEndgameRules.GetGraveNumber(o) != UWEndgameRules.GaramonGrave);

                if (his == null || other == null)
                {
                    Check.Fail("orb and endgame: uw1 bones", "no Garamon grave or no other grave on level " + (GraveLevel + 1));

                    return;
                }

                UWObject bones = new UWObject(UWEndgameRules.FirstBonesObjectId);
                UWObject target = caseNumber == 0 ? new UWObject(0x15A) : caseNumber == 1 || caseNumber == 2 ? other : his;

                if (caseNumber >= 2)
                    bones.Owner = UWEndgameRules.GaramonBonesOwner;

                inventory.Backpack[0] = bones;

                if (caseNumber == 4)
                    inventory.BeginDragFromBackpack(0);

                Session.EndgameRules.ApplyBones(bones, target, world, inventory);

                string at = "[" + string.Join("; ", log) + "] bones " + (inventory.Backpack[0] != null || inventory.CursorItem != null
                    ? "kept" : "gone") + " buried " + Session.Story.GaramonBuried + " destroyable " + Session.Story.TalismansDestroyable;

                if (caseNumber < 3)
                {
                    string[] want = {
                        "[say " + UWStringIds.NoEffectMessage + "] bones kept buried False destroyable False",
                        "[say " + UWEndgameRules.FinalRestingPlaceMessage + "] bones gone buried False destroyable False",
                        "[say " + UWEndgameRules.NotAtRestMessage + "] bones kept buried False destroyable False" };

                    Check.Str("orb and endgame: uw1 bones " + cases[caseNumber], at, want[caseNumber]);

                    continue;
                }

                UWGameSession session = fixture.Session;
                int beforeRun = log.Count;

                session.Schedule.Run(true);

                bool waited = log.Count == beforeRun;

                // Read before the firing: the trigger works once and is gone with it.
                UWTile triggerTile = world.Level.GetTile(Session.Rules.Story.BurialTrigger.TileX, Session.Rules.Story.BurialTrigger.TileY);
                string trigger = "0x" + triggerTile.ObjectsInTile[0].ID.ToString("X");
                int creaturesBefore = world.Log.Count;

                session.World.UseWorldForChecks(world);
                session.Schedule.Run(true);
                session.World.UseWorldForChecks(null);

                // The trigger creates Garamon: the world was asked for something.
                bool fired = world.Log.Count > creaturesBefore;

                Check.Str("orb and endgame: uw1 bones " + cases[caseNumber] + ": bones gone before the talk, the grave set, the trigger after it",
                    at + " grave " + UWEndgameRules.GetGraveNumber(his) + " waited " + waited + " fired " + fired,
                    "[talk " + UWEndgameRules.GaramonConversation + "] bones gone buried True destroyable True grave "
                    + UWEndgameRules.GaramonBuriedGrave + " waited True fired True");

                if (caseNumber == 3)
                    now["uw1 bones burial"] = "grave at " + his.TileX + "," + his.TileY + " trigger " + trigger + " at "
                        + Session.Rules.Story.BurialTrigger.TileX + "," + Session.Rules.Story.BurialTrigger.TileY + " [" + string.Join("; ", log) + "]";
            }
        }

        private void Talismans(CheckContext context)
        {
            int volcano = UWEndgameRules.VolcanoLevelIndex;
            List<string> log = new List<string>();
            FakeWorld world = EndgameWorld(context, volcano, log, out MobileFixture fixture);

            Session.Story.TalismansDestroyable = true;
            Session.Quests.Set(UWEndgameRules.TalismanQuestFlag, 2);
            Session.QuestLog.Clear();

            UWPlayerVitals vitals = world.Body.Numbers;
            int hp = vitals.CurrentHP;

            vitals.ApplyConversationValues(vitals.Needs.Hunger, 0, vitals.CurrentMana, vitals.Poison);

            UWEndgameRules.TalismanOutcome dead = Session.EndgameRules.TalismanInLava(world, new UWObject(10), 32, 32, out int left);

            vitals.ApplyConversationValues(vitals.Needs.Hunger, hp, vitals.CurrentMana, vitals.Poison);

            string deadNotes = string.Join("|", Session.QuestLog.Notes.Export());

            // No player's vitals counts as alive (the scene without a character before).
            world.Body.Numbers = null;

            UWEndgameRules.TalismanOutcome first = Session.EndgameRules.TalismanInLava(world, new UWObject(310), 32, 32, out int firstLeft);
            int linesBefore = log.Count;
            UWEndgameRules.TalismanOutcome last = Session.EndgameRules.TalismanInLava(world, new UWObject(10), 33, 31, out left);

            Check.Str("orb and endgame: uw1 a talisman in the lava: a dead player burns none, no vitals counts as alive; the last one's line",
                dead + " " + first + " " + firstLeft + " " + last + " " + Session.Quests.Get(UWEndgameRules.TalismanQuestFlag) + " ["
                + string.Join("; ", log.GetRange(linesBefore, log.Count - linesBefore)) + "]",
                "NotApplicable Flame 1 Last 0 [general "
                + UWEndgameSequence.RendingSoundMessage + "]");
            Check.Str("orb and endgame: uw1 the quest log's notes name the burned ones alone", "[" + deadNotes + "] " + string.Join("|", Session.QuestLog.Notes.Export()),
                "[] Destroyed 10|Destroyed 310");

            Session.Quests.Set(UWEndgameRules.TalismanQuestFlag, 0);
        }
    }
}
