using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The debug panel's engine-free report (UWDebugReport from a
    /// UWDebugSnapshot), the folded sections' text (UWDebugFolds), the light of a changed value
    /// (UWDebugFlash) and the columns (UWDebugColumns). Data-free.
    ///
    /// NO LINE OF THE OLD OVERLAY LOST: LegacyOverlayText below is the F1 overlay's text as the
    /// old overlay wrote it, format for format, on the same
    /// snapshot; every word and number of it must appear in the new report (its titles, labels,
    /// values and footer), for fixture snapshots that switch on every optional line between them.
    /// The few words that changed on purpose are listed in s_renamedWords.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>Words of the old text the report says otherwise: the section "Creature" for the
        /// old "Enemy", "Trap log" for "Traps:", and the "on" of "floor on tile (3,4)", which the
        /// surface's rows say as Surface and Tile.</summary>
        private static readonly HashSet<string> s_renamedWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "enemy", "traps", "on"
        };

        private static void CheckDebugReport()
        {
            Check.Group("Debug report (UWDebugReport, UWDebugFolds, UWDebugFlash, UWDebugColumns - cleanup step 8c)");

            CheckDebugReportCoverage();
            CheckDebugReportRows();
            CheckDebugFolds();
            CheckDebugFlash();
            CheckDebugColumns();
            CheckTestMarks();
        }

        /// <summary>The test marks of test-focus.json (UWTestMarks): the file read, the marks numbered in
        /// their order, matched by game, level and square, the direction in words, and the report's Test section on top
        /// with the marked lines tagged.</summary>
        private static void CheckTestMarks()
        {
            UWTestMarks marks = UWTestMarks.Parse("{ \"test\": \"44.8\", \"title\": \"Creatures\", \"marks\": ["
                + "{ \"game\": \"uw2\", \"level\": 1, \"x\": 29, \"y\": 46, \"label\": \"edge\", \"expect\": \"goal 1\" },"
                + "{ \"level\": 1, \"x\": 30, \"y\": 46, \"label\": \"edge 2\" } ] }", out string error);

            Check.Str("test marks: read, numbered in order, game optional",
                error + "|" + marks.Test + " " + marks.Marks.Count + " " + marks.Marks[0].Number + marks.Marks[0].Game + " "
                + marks.Marks[1].Number + (marks.Marks[1].Game ?? "any") + " " + marks.Marks[0].Expect,
                "|44.8 2 1uw2 2any goal 1");

            List<int> numbers = new List<int>();

            marks.Collect(true, 1, 29, 46, numbers);
            marks.Collect(false, 1, 29, 46, numbers);
            marks.Collect(false, 1, 30, 46, numbers);
            marks.Collect(true, 2, 30, 46, numbers);

            Check.Str("test marks: matched by game, level and square (mark 2 in both games)", string.Join(",", numbers), "1,2");

            UWTestMarks.Parse("{ \"marks\": 3 }", out string bad);

            Check.Str("test marks: a file without a list of marks is refused", bad, "no \"marks\" list");

            Check.Str("test marks: the direction in words (north is +y)",
                UWTestMarks.Direction(29, 45, 29, 46, 0) + " | " + UWTestMarks.Direction(31, 50, 29, 46, -1) + " | "
                + UWTestMarks.Direction(5, 5, 5, 5, 0) + " | " + UWTestMarks.Direction(5, 5, 8, 2, 2),
                "1 north | 4 south, 2 west, 1 down | here | 3 south, 3 east, 2 up");

            UWDebugSnapshot snapshot = DebugFull();

            snapshot.Test = "44.8: Creatures";
            snapshot.TestMarks.Add(new UWDebugTestMark { Number = 1, Label = "edge", Expect = "goal 1", Where = "1 north", IsHere = true });
            snapshot.Traps.Add(new UWTrapLog.Entry { Time = 99.5f, Text = "hack trap (q 62, own 1)  <- enter trigger on 29/46 target 29/53 by Miranda", Marks = new[] { 1 } });
            snapshot.MarkedTraps.Add(snapshot.Traps[snapshot.Traps.Count - 1]);

            UWDebugReport report = UWDebugReport.Build(snapshot);
            UWDebugSection test = report.Find(UWDebugReport.TestId);
            UWDebugSection traps = report.Find(UWDebugReport.TrapsId);

            Check.Str("test marks: the Test section comes first, the mark with where and what to expect, the marked line under it",
                DebugSectionIds(report).Split(',')[0] + " | " + test.Title + " | " + DebugRow(report, "test", "mark:1") + " | "
                + DebugRow(report, "test", "mark:1:expect") + " | " + test.Rows[test.Rows.Count - 1].Value,
                "test | Test 44.8: Creatures | [1]: edge - 1 north | : expect: goal 1 | [1] hack trap (q 62, own 1)  <- enter trigger on 29/46 target 29/53 by Miranda");

            Check.Str("test marks: the trap log tags the marked line and sets it off", traps.Rows[0].Value.Substring(0, 4) + " " + traps.Rows[0].Emphasis,
                "[1]  Accent");

            Check.Str("test marks: without a file there is no Test section", DebugSectionIds(UWDebugReport.Build(DebugFull())), "place,player,look,creature,variables,traps");
        }

        // ------------------------------------------------- Fixtures

        /// <summary>Everything on: the motion core with two records, two traps on the tile (one linked),
        /// poisoned, a typed hit with a shake, every armour extra and two enchantments, an object looked
        /// at, a creature with its stats, alarm, a collided step and a trace, variables and three traps.</summary>
        private static UWDebugSnapshot DebugFull()
        {
            UWDebugSnapshot snapshot = new UWDebugSnapshot
            {
                Level = 3,
                HideKey = "Shift+F1",
                Now = 100f,
                HasPlace = true,
                X = 2020.4f,
                Y = 212.6f,
                Z = 128f,
                TileX = 31,
                TileZ = 2,
                HasTile = true,
                TileType = "open",
                FloorHeight = 16,
                Yaw = 93.7f,
                OriginalX = 0x1F35,
                OriginalY = 0x0214,
                OriginalZ = 0x0060,
                OriginalHeading = 0x4000,
                Motion = new UWDebugMotion
                {
                    X = 0x1F35, Y = 0x214, Z = 96, Speed = 12, Vz = -3, Gravity = 4, Contact = 0x21, State = "Walking", Precise = true, FineTicks = true,
                    Flags = 0x3, AllFlags = 0x13, CentreFloor = 12, MaxFloor = 14, Count = 2, Overlap = 1, First = -1
                },
                HasBackpack = true,
                BackpackCount = 5,
                BackpackSize = 8,
                Player = new UWDebugPlayer
                {
                    HitPoints = 27, MaxHitPoints = 30, Mana = 12, MaxMana = 20, Poison = 4,
                    HasLastHit = true, LastDamage = 3, LastDamageType = UWDamageTypes.PlainFire, LastHitAge = 1.25f, Shook = true, ShakeLevel = 2,
                    DefenceCheck = 17, Defence = 12, DefenceSkill = "Sword", Resistance = 2, Proof = 0x03 | UWDamageTypes.Poison, Stealth = 0x6,
                    DragonSkinBoots = true
                },
                Look = new UWDebugLook
                {
                    Kind = UWDebugLookKind.Object, ObjectId = 0x0123, Category = "Weapon", Texture = "Object 12", TileX = 30, TileY = 3, Height = 24,
                    Heading = 5, Description = "a longsword"
                },
                CreatureCount = 4,
                Creature = new UWDebugCreature
                {
                    Name = "giant rat (7)", LookedAt = true, Distance = 130.2f, State = "Pursuing", AttackKind = "Melee", HasRecord = true,
                    Goal = 5, GTarg = 1, BackupGoal = 2, Attitude = 0, HitPoints = 9, Index = 7, IsAlly = false, IsPassive = true, NoiseRange = 6, Kind = 11,
                    HasAlarm = true, AlarmVictim = 9, AlarmKind = 2, AlarmTileX = 30, AlarmTileY = 4, AlarmAge = 37, AlarmFresh = true, AlarmManhattan = 3,
                    DueSlot = 3, Phase = 1, Interval = 4, Animation = 0x0A, Frame = 2, Speed = 13, FineHeading = 77, FacingEighth = 2, FacingResidual = 13,
                    Confirmed = true, Heard = false, Blocked = true, HasPath = false, Straight = true, Stand = false, Relentless = true, Charge = 1, Pitch = -2,
                    DestinationX = 29, DestinationY = 5, DestinationHeight = 8, TileX = 30, TileY = 3, FineX = 4, FineY = 6, ZPos = 16, Shots = 0,
                    HasStats = true, Vitality = 15, Morale = 20, Initiative = 3, SightRange = 8, DoorSkill = 1, Mover = "walker", IsCaster = true,
                    Collided = true, HitObjectIndex = 412, HitObjectItemId = 0x141, HitClosedDoor = true,
                    BodyY = 64.4f, TileFloor = 16, PictureSlot = 0x21, PictureFrame = 3, LastEvent = "attack rolled 7 of 12"
                }
            };

            snapshot.Motion.Records.Add(new UWDebugMotion.Record { ItemId = 0x141, Index = 412, Dx = 3, Dy = -2, Bottom = 0, Top = 24, Flags = 0x5 });
            snapshot.Motion.Records.Add(new UWDebugMotion.Record { ItemId = 0x0BF, Index = 9, Dx = 0, Dy = 7, Bottom = 8, Top = 16, Flags = 0 });
            snapshot.TileTraps.Add(new UWDebugTileTrap { Name = "move trigger", Quality = 1, Owner = 2, LinkedName = "damage trap" });
            snapshot.TileTraps.Add(new UWDebugTileTrap { Name = "a_look trigger", Quality = 0, Owner = 0 });

            int[] armour = { 3, 1, 2, 4 };
            int[] protection = { 2, 0, 0, 1 };

            Array.Copy(armour, snapshot.Player.Armour, 4);
            Array.Copy(protection, snapshot.Player.Protection, 4);
            snapshot.Player.Enchantments.Add(new UWDebugEnchantment { Slot = "Helmet", ObjectId = 0x51, Major = 2, Minor = 0x1F, Protection = 2 });
            snapshot.Player.Enchantments.Add(new UWDebugEnchantment { Slot = "LeftRing", ObjectId = 0x38, Major = 1, Minor = 0x4 });

            snapshot.Creature.Trace.Add("88.1s goal 5 -> 6");
            snapshot.Creature.Trace.Add("99.9s attack rolled 7 of 12");

            snapshot.Variables.Add(new KeyValuePair<int, int>(0, 0));
            snapshot.Variables.Add(new KeyValuePair<int, int>(12, 3));
            snapshot.Variables.Add(new KeyValuePair<int, int>(40, -1));

            snapshot.Traps.Add(new UWTrapLog.Entry { Time = 40f, Text = "damage trap (q 4, own 0)  <- move trigger target 31/2  [repeatable]  damage 4" });
            snapshot.Traps.Add(new UWTrapLog.Entry { Time = 88.6f, Text = "text string trap (q 1, own 0)  [one-shot]" });
            snapshot.Traps.Add(new UWTrapLog.Entry { Time = 99.2f, Text = "camera trap (q 0, own 0)  NOT BUILT" });

            return snapshot;
        }

        /// <summary>The other branches: each look kind, no creature on the level, a creature without a
        /// record, no place, an untyped hit without a shake, the CritterTrace mode.</summary>
        private static List<KeyValuePair<string, UWDebugSnapshot>> DebugFixtures()
        {
            List<KeyValuePair<string, UWDebugSnapshot>> fixtures = new List<KeyValuePair<string, UWDebugSnapshot>>();

            fixtures.Add(new KeyValuePair<string, UWDebugSnapshot>("full", DebugFull()));

            UWDebugSnapshot surface = DebugFull();

            surface.Motion = null;
            surface.TileTraps.Clear();
            surface.HasTile = false;
            surface.Player.Poison = 0;
            surface.Player.LastDamageType = UWDamageTypes.None;
            surface.Player.Shook = false;
            surface.Player.Resistance = 0;
            surface.Player.Proof = 0;
            surface.Player.Stealth = 0;
            surface.Player.DragonSkinBoots = false;
            surface.Look = new UWDebugLook { Kind = UWDebugLookKind.Surface, Surface = "wall", TileX = 32, TileY = 2, TextureIndex = 41, TileType = "diag_se" };
            surface.Creature.HasRecord = false;
            surface.Creature.LookedAt = false;
            surface.Variables.Clear();
            surface.Traps.Clear();
            fixtures.Add(new KeyValuePair<string, UWDebugSnapshot>("surface", surface));

            UWDebugSnapshot collider = DebugFull();

            collider.Look = new UWDebugLook { Kind = UWDebugLookKind.Collider, ColliderName = "Door 12", HasEntity = true, Description = "a door" };
            collider.Creature.HasStats = false;
            collider.Creature.HasAlarm = false;
            collider.Creature.Collided = false;
            collider.Creature.IsCaster = false;
            collider.Player.HasLastHit = false;
            fixtures.Add(new KeyValuePair<string, UWDebugSnapshot>("collider", collider));

            UWDebugSnapshot bare = DebugFull();

            bare.Look = new UWDebugLook { Kind = UWDebugLookKind.Collider, ColliderName = "Bridge" };
            bare.CreatureCount = 0;
            bare.Creature = null;
            fixtures.Add(new KeyValuePair<string, UWDebugSnapshot>("bare collider, no creature", bare));

            UWDebugSnapshot nothing = new UWDebugSnapshot { Level = 1, HideKey = "Shift+F1", Now = 3f, CreatureCount = 2 };

            nothing.Look.Kind = UWDebugLookKind.Nothing;
            fixtures.Add(new KeyValuePair<string, UWDebugSnapshot>("no place, nothing looked at", nothing));

            UWDebugSnapshot noCamera = new UWDebugSnapshot { Level = 9, HideKey = "Shift+F1", HasBackpack = true, BackpackCount = 0, BackpackSize = 8 };

            noCamera.Look.Kind = UWDebugLookKind.NoCamera;
            fixtures.Add(new KeyValuePair<string, UWDebugSnapshot>("no camera", noCamera));

            UWDebugSnapshot trace = DebugFull();

            trace.CritterTrace = true;
            fixtures.Add(new KeyValuePair<string, UWDebugSnapshot>("critter trace", trace));

            UWDebugSnapshot traceNone = DebugFull();

            traceNone.CritterTrace = true;
            traceNone.CreatureCount = 0;
            traceNone.Creature = null;
            fixtures.Add(new KeyValuePair<string, UWDebugSnapshot>("critter trace, no creature", traceNone));

            return fixtures;
        }

        // ------------------------------------------------- The old overlay's text

        private static string LegacyF(string format, params object[] arguments)
        {
            return string.Format(CultureInfo.InvariantCulture, format, arguments);
        }

        /// <summary>The F1 overlay's text as the old overlay wrote it, format for format, from the snapshot's values.</summary>
        private static string LegacyOverlayText(UWDebugSnapshot snapshot)
        {
            StringBuilder text = new StringBuilder();

            if (snapshot.CritterTrace)
            {
                text.Append(LegacyF("Level {0}", snapshot.Level));
                LegacyCritter(text, snapshot);
                text.Append(LegacyF("\n[{0}] hides", snapshot.HideKey));

                return text.ToString();
            }

            text.Append(LegacyF("Level {0}", snapshot.Level));

            if (snapshot.HasBackpack)
                text.Append(LegacyF("   Backpack {0}/{1}", snapshot.BackpackCount, snapshot.BackpackSize));

            if (snapshot.HasPlace)
            {
                text.Append(LegacyF("   Tile ({0},{1})", snapshot.TileX, snapshot.TileZ));
                text.Append(LegacyF("\nPosition {0:F0} / {1:F0} / {2:F0}", snapshot.X, snapshot.Y, snapshot.Z));

                if (snapshot.HasTile)
                    text.Append(LegacyF("   {0}, floor {1}", snapshot.TileType, snapshot.FloorHeight));

                LegacyCharacter(text, snapshot);

                foreach (UWDebugTileTrap trap in snapshot.TileTraps)
                {
                    text.Append(LegacyF("\n  on this tile: {0} (q {1}, own {2})", trap.Name, trap.Quality, trap.Owner));

                    if (trap.LinkedName != null)
                        text.Append(LegacyF(" -> {0}", trap.LinkedName));
                }

                text.Append(LegacyF("\nHeading {0:F0} degrees ({1})", snapshot.Yaw, UWDebugReport.Compass(snapshot.Yaw)));
                text.Append(LegacyF("\nOriginal  x {0} (0x54={0:X4})  y {1} (0x56={1:X4})", snapshot.OriginalX, snapshot.OriginalY));
                text.Append(LegacyF("\n          zpos {0} (0x58={1:X4})  heading {2} (0x5A={2:X4})",
                    snapshot.OriginalZ >> 3, snapshot.OriginalZ, snapshot.OriginalHeading));

                UWDebugMotion motion = snapshot.Motion;

                if (motion != null)
                {
                    text.Append(LegacyF("\nCore      x {0} y {1} z {2} (fine)  speed {3} vz {4} gravity {5}  contact 0x{6:X}  state {7}{8}",
                        motion.X, motion.Y, motion.Z, motion.Speed, motion.Vz, motion.Gravity, motion.Contact, motion.State,
                        motion.Precise ? (motion.FineTicks ? "  precise, fine ticks" : "  precise") : string.Empty));
                    text.Append(LegacyF("\n          flags 0x{0:X} all 0x{1:X}  centre floor {2}  max floor {3}  records {4} (overlap {5} from {6})",
                        motion.Flags, motion.AllFlags, motion.CentreFloor, motion.MaxFloor, motion.Count, motion.Overlap, motion.First));

                    for (int at = 0; at < motion.Records.Count; at++)
                    {
                        UWDebugMotion.Record record = motion.Records[at];

                        text.Append(LegacyF("\n          record {0}: item 0x{1:X3} index {2} at {3}/{4} z {5}..{6} flags 0x{7:X}",
                            at, record.ItemId, record.Index, record.Dx, record.Dy, record.Bottom, record.Top, record.Flags));
                    }
                }
            }

            text.Append("\n");
            text.Append(LegacyLook(snapshot.Look));

            LegacyCritter(text, snapshot);

            bool any = false;

            foreach (KeyValuePair<int, int> pair in snapshot.Variables)
            {
                if (pair.Value == 0)
                    continue;

                if (!any)
                {
                    text.Append("\nVariables:");
                    any = true;
                }

                text.Append(LegacyF(" {0}={1}", pair.Key, pair.Value));
            }

            if (snapshot.Traps.Count > 0)
            {
                text.Append("\nTraps:");

                for (int at = snapshot.Traps.Count - 1; at >= 0; at--)
                    text.Append(LegacyF("\n  {0:F0}s ago  {1}", snapshot.Now - snapshot.Traps[at].Time, snapshot.Traps[at].Text));
            }

            text.Append(LegacyF("\n[{0}] hides", snapshot.HideKey));

            return text.ToString();
        }

        private static void LegacyCharacter(StringBuilder text, UWDebugSnapshot snapshot)
        {
            UWDebugPlayer player = snapshot.Player;

            if (player == null)
                return;

            text.Append(LegacyF("\nHealth {0}/{1}   Mana {2:F0}/{3:F0}", player.HitPoints, player.MaxHitPoints, player.Mana, player.MaxMana));

            if (player.Poison > 0)
                text.Append(LegacyF("   POISONED {0}", player.Poison));

            if (player.HasLastHit)
            {
                string type = player.LastDamageType == UWDamageTypes.None ? "untyped" : UWDebugReport.DescribeDamageTypes(player.LastDamageType);

                text.Append(LegacyF("\nLast hit {0} ({1}) {2:F1}s ago", player.LastDamage, type, player.LastHitAge));
                text.Append(player.Shook ? LegacyF(", shake level {0}", player.ShakeLevel) : ", no shake");
            }

            text.Append(LegacyF("\nArmour  body {0}/{1}  hands {2}/{3}  legs {4}/{5}  head {6}/{7}   (armour/protection)",
                player.Armour[0], player.Protection[0], player.Armour[1], player.Protection[1],
                player.Armour[2], player.Protection[2], player.Armour[3], player.Protection[3]));
            text.Append(LegacyF("   Defence {0} (skill {1} + half of {2})", player.DefenceCheck, player.Defence, player.DefenceSkill));

            if (player.Resistance > 0)
                text.Append(LegacyF("   Resistance +{0}", player.Resistance));

            if (player.Proof != 0)
                text.Append(LegacyF("   Immune to {0}", UWDebugReport.DescribeDamageTypes(player.Proof)));

            if (player.Stealth != 0)
                text.Append(LegacyF("   Stealth 0x{0:X}", player.Stealth));

            if (player.DragonSkinBoots)
                text.Append("   Dragon skin boots (lava-proof)");

            if (!snapshot.HasBackpack)
                return;

            foreach (UWDebugEnchantment enchantment in player.Enchantments)
            {
                text.Append(LegacyF("\n  {0}: object {1}, spell {2}-{3:X}", enchantment.Slot, enchantment.ObjectId, enchantment.Major, enchantment.Minor));

                if (enchantment.Protection > 0)
                    text.Append(LegacyF("  Protection +{0}", enchantment.Protection));
            }
        }

        private static string LegacyLook(UWDebugLook look)
        {
            switch (look.Kind)
            {
                case UWDebugLookKind.NoCamera:
                    return "Look target: no camera";

                case UWDebugLookKind.Nothing:
                    return "Look target: nothing";

                case UWDebugLookKind.Object:
                    return LegacyF("Look target: object 0x{0:X4} ({1}), texture {2}\n   tile ({3},{4}), height {5}, heading {6}, {7}",
                        look.ObjectId, look.Category, look.Texture, look.TileX, look.TileY, look.Height, look.Heading, look.Description);

                case UWDebugLookKind.Surface:
                    return LegacyF("Look target: {0} on tile ({1},{2}), texture {3}, {4}",
                        look.Surface, look.TileX, look.TileY, look.TextureIndex, look.TileType);

                default:
                    return look.HasEntity
                        ? LegacyF("Look target: {0} ({1})", look.ColliderName, look.Description)
                        : "Look target: " + look.ColliderName;
            }
        }

        /// <summary>The nearest creature's lines of the old overlay, with the creature's combat stats and trace.</summary>
        private static void LegacyCritter(StringBuilder text, UWDebugSnapshot snapshot)
        {
            if (snapshot.CreatureCount == 0)
            {
                text.Append("\nEnemy: none on this level");

                return;
            }

            UWDebugCreature creature = snapshot.Creature;

            if (creature == null)
                return;

            text.Append(LegacyF("\nEnemy {0} ({1} of {2})  {3:F0} away ({4:F1} tiles)  {5}  attack {6}",
                creature.Name, creature.LookedAt ? "looked at" : "nearest", snapshot.CreatureCount,
                creature.Distance, creature.Distance / UWWorldScale.TileSize, creature.State, creature.AttackKind));

            if (!creature.HasRecord)
                text.Append("  (no record)");
            else
            {
                text.Append(LegacyF("\n  Goal {0}  gtarg {1}  backup {2}  attitude {3}  hp {4}  index {5}",
                    creature.Goal, creature.GTarg, creature.BackupGoal, creature.Attitude, creature.HitPoints, creature.Index));
                text.Append(LegacyF("\n  Ally {0}  passive {1}  hearing {2}  kind {3}",
                    creature.IsAlly ? 1 : 0, creature.IsPassive ? 1 : 0, creature.NoiseRange, creature.Kind));

                if (creature.HasAlarm)
                    text.Append(LegacyF("\n  Alarm: victim {0} kind {1} at {2}/{3}, age {4} of {5}, fresh {6}, manhattan {7}",
                        creature.AlarmVictim, creature.AlarmKind, creature.AlarmTileX, creature.AlarmTileY, creature.AlarmAge,
                        UWCritterRules.KinAlarmPitTicks, creature.AlarmFresh ? 1 : 0, creature.AlarmManhattan));
                else
                    text.Append("\n  Alarm: none");

                text.Append(LegacyF("\n  Slot {0} of phase {1}  interval {2}  anim 0x{3:X2} frame {4}  speed {5}  heading {6}  facing {7}+{8}",
                    creature.DueSlot, creature.Phase, creature.Interval, creature.Animation, creature.Frame,
                    creature.Speed, creature.FineHeading, creature.FacingEighth, creature.FacingResidual));
                text.Append(LegacyF("\n  Confirmed {0}  heard {1}  blocked {2}  path {3}  straight {4}  stand {5}  relentless {6}  charge {7}  pitch {8}",
                    creature.Confirmed ? 1 : 0, creature.Heard ? 1 : 0, creature.Blocked ? 1 : 0, creature.HasPath ? 1 : 0,
                    creature.Straight ? 1 : 0, creature.Stand ? 1 : 0, creature.Relentless ? 1 : 0, creature.Charge, creature.Pitch));
                text.Append(LegacyF("\n  Destination {0}/{1} h{2}  tile {3}/{4} fine {5}/{6} z {7}  shots {8}",
                    creature.DestinationX, creature.DestinationY, creature.DestinationHeight, creature.TileX, creature.TileY,
                    creature.FineX, creature.FineY, creature.ZPos, creature.Shots));

                if (creature.HasStats)
                    text.Append(LegacyF("\n  Vitality {0}  morale {1}  initiative {2}  hear {3}  see {4}  door skill {5}  {6}{7}",
                        creature.Vitality, creature.Morale, creature.Initiative, creature.NoiseRange, creature.SightRange,
                        creature.DoorSkill, creature.Mover + " ", creature.IsCaster ? "caster" : ""));

                if (creature.Collided)
                    text.Append(LegacyF("\n  Last step collided: object {0} item 0x{1:X3}{2}",
                        creature.HitObjectIndex, creature.HitObjectItemId, creature.HitClosedDoor ? " (closed door)" : ""));

                text.Append(LegacyF("\n  y {0:F0}  tile floor {1}  picture slot 0x{2:X2} frame {3}  last event: {4}",
                    creature.BodyY, creature.TileFloor, creature.PictureSlot, creature.PictureFrame, creature.LastEvent));
            }

            foreach (string line in creature.Trace)
                text.Append("\n    ").Append(line);
        }

        // ------------------------------------------------- Coverage and rows

        /// <summary>The words and numbers of a text: its runs of letters and digits, lower case.</summary>
        private static HashSet<string> DebugTokens(string text)
        {
            HashSet<string> tokens = new HashSet<string>(StringComparer.Ordinal);
            StringBuilder token = new StringBuilder();

            foreach (char ch in text + " ")
            {
                if (char.IsLetterOrDigit(ch))
                {
                    token.Append(char.ToLowerInvariant(ch));
                    continue;
                }

                if (token.Length > 0)
                {
                    tokens.Add(token.ToString());
                    token.Clear();
                }
            }

            return tokens;
        }

        private static void CheckDebugReportCoverage()
        {
            foreach (KeyValuePair<string, UWDebugSnapshot> fixture in DebugFixtures())
            {
                string legacy = LegacyOverlayText(fixture.Value);
                UWDebugReport report = UWDebugReport.Build(fixture.Value);
                HashSet<string> newTokens = DebugTokens(report.ToText());
                List<string> missing = new List<string>();

                foreach (string token in DebugTokens(legacy))
                {
                    if (!newTokens.Contains(token) && !s_renamedWords.Contains(token))
                        missing.Add(token);
                }

                missing.Sort(StringComparer.Ordinal);
                Check.Str("report: every word and number of the old overlay (" + fixture.Key + ")", string.Join(" ", missing), string.Empty);
            }

            // The old overlay's lines, one by one, each into the rows that carry it now: the coverage
            // check above holds for the words; these say where they went.
            UWDebugReport full = UWDebugReport.Build(DebugFull());

            Check.Str("report: the six sections in order", DebugSectionIds(full), "place,player,look,creature,variables,traps");
            Check.Str("report: the footer", full.Footer, "Shift+F1 hides");
        }

        private static string DebugSectionIds(UWDebugReport report)
        {
            List<string> ids = new List<string>();

            foreach (UWDebugSection section in report.Sections)
                ids.Add(section.Id);

            return string.Join(",", ids);
        }

        private static string DebugRow(UWDebugReport report, string section, string key)
        {
            UWDebugSection debugSection = report.Find(section);
            UWDebugRow row = debugSection != null ? debugSection.Find(key) : null;

            return row == null ? "<missing>" : row.Label + ": " + row.Value;
        }

        private static void CheckDebugReportRows()
        {
            UWDebugReport full = UWDebugReport.Build(DebugFull());

            // "Level 3   Backpack 5/8   Tile (31,2)", "Position 2020 / 213 / 128   open, floor 16"
            Check.Str("place: level", DebugRow(full, "place", "Level"), "Level: 3");
            Check.Str("place: tile", DebugRow(full, "place", "Tile"), "Tile: 31, 2");
            Check.Str("place: position", DebugRow(full, "place", "Position"), "Position: 2020 / 213 / 128");
            Check.Str("place: tile type", DebugRow(full, "place", "Tile type"), "Tile type: open");
            Check.Str("place: floor", DebugRow(full, "place", "Floor"), "Floor: 16");
            Check.Str("player: backpack", DebugRow(full, "player", "Backpack"), "Backpack: 5/8");

            // "Heading 94 degrees (East)" and the original's units.
            Check.Str("place: heading", DebugRow(full, "place", "Heading"), "Heading: 94 degrees");
            Check.Str("place: compass", DebugRow(full, "place", "Compass"), "Compass: East");
            Check.Str("place: original x", DebugRow(full, "place", "orig-x"), "x: 7989 (0x54=1F35)");
            Check.Str("place: original zpos", DebugRow(full, "place", "orig-z"), "zpos: 12 (0x58=0060)");
            Check.Str("place: original heading", DebugRow(full, "place", "orig-heading"), "heading: 16384 (0x5A=4000)");
            Check.Str("place: core state", DebugRow(full, "place", "core-state"), "State: Walking, precise, fine ticks");
            Check.Str("place: core records", DebugRow(full, "place", "core-records"), "Records: 2 (overlap 1 from -1)");
            Check.Str("place: a core record", DebugRow(full, "place", "record 0"), "record 0: item 0x141 index 412 at 3/-2 z 0..24 flags 0x5");
            Check.Str("place: a trap on the tile", DebugRow(full, "place", "tiletrap0"), "On this tile: move trigger (q 1, own 2) -> damage trap");

            // "Health 27/30   Mana 12/20   POISONED 4", "Last hit 3 (Fire) 1.2s ago, shake level 2" - whole
            // numbers, the health shown without a fraction.
            Check.Str("player: health", DebugRow(full, "player", "Health"), "Health: 27/30");
            Check.Str("player: mana", DebugRow(full, "player", "Mana"), "Mana: 12/20");
            Check.Str("player: poisoned", DebugRow(full, "player", "Poisoned"), "Poisoned: 4");
            Check.Str("player: last hit", DebugRow(full, "player", "Last hit"), "Last hit: 3 (Fire), shake level 2");
            Check.Str("player: armour", DebugRow(full, "player", "Head"), "Head: 4 / 1");
            Check.Str("player: defence", DebugRow(full, "player", "Defence"), "Defence: 17 (skill 12 + half of Sword)");
            Check.Str("player: immunity", DebugRow(full, "player", "Immune to"), "Immune to: Magic 3/3, Poison");
            Check.Str("player: enchantment", DebugRow(full, "player", "enchant:Helmet"), "Helmet: object 81, spell 2-1F, Protection +2");

            Check.Str("look: object", DebugRow(full, "look", "Object"), "Object: 0x0123 (Weapon)");
            Check.Str("creature: chosen", DebugRow(full, "creature", "Chosen"), "Chosen: looked at of 4 on the level");
            Check.Str("creature: distance", DebugRow(full, "creature", "Distance"), "Distance: 130 away (2.0 tiles)");
            Check.Str("creature: anim", DebugRow(full, "creature", "Anim"), "Anim: 0x0A");
            Check.Str("creature: mover", DebugRow(full, "creature", "Mover"), "Mover: walker caster");
            Check.Str("creature: last step", DebugRow(full, "creature", "Last step"), "Last step: collided: object 412 item 0x141 (closed door)");
            Check.Bool("creature: the record's numbers are grid cells", full.Find("creature").Find("Goal").Is(UWDebugRowFlags.Cell), true);

            Check.Str("variables: a grid of the set ones", DebugRow(full, "variables", "12") + "; " + DebugRow(full, "variables", "40")
                + "; " + DebugRow(full, "variables", "0"), "12: 3; 40: -1; <missing>");

            UWDebugSection traps = full.Find("traps");

            Check.Str("traps: latest first, with their age", traps.Rows[0].Label + " | " + traps.Rows[2].Label, "1s ago | 60s ago");
            Check.Bool("traps: a trap not built is a warning", traps.Rows[0].Emphasis == UWDebugEmphasis.Warning, true);
            Check.Bool("traps: the lines are log lines", traps.Rows[1].Is(UWDebugRowFlags.Log), true);

            UWDebugReport trace = UWDebugReport.Build(DebugFixtures()[6].Value);

            Check.Str("critter trace: its own view, one section", DebugSectionIds(trace), "critter");
            Check.Str("critter trace: the level first", trace.Sections[0].Rows[0].Label, "Level");

            UWDebugReport empty = UWDebugReport.Build(new UWDebugSnapshot { Level = 1, HideKey = "Shift+F1" });

            Check.Str("empty: the variables say none", DebugRow(empty, "variables", "Variables"), "Variables: none set");
            Check.Str("empty: the trap log says none", DebugRow(empty, "traps", "Traps"), "Traps: none fired yet");
        }

        // ------------------------------------------------- Folds, light, columns

        private static void CheckDebugFolds()
        {
            Check.Int("folds: an older file folds nothing", UWDebugFolds.Parse("").Count, 0);
            Check.Int("folds: null folds nothing", UWDebugFolds.Parse(null).Count, 0);
            Check.Str("folds: sorted, blanks and empties dropped", UWDebugFolds.Format(UWDebugFolds.Parse(" traps, ,creature,traps")), "creature,traps");
            Check.Str("folds: folding one adds it", UWDebugFolds.Toggle("creature", "place"), "creature,place");
            Check.Str("folds: folding it again takes it away", UWDebugFolds.Toggle("creature,place", "place"), "creature");
            Check.Str("folds: an unknown section (UW2's) is kept", UWDebugFolds.Toggle("uw2-section", "traps"), "traps,uw2-section");
            Check.Str("folds: nothing folded writes empty", UWDebugFolds.Format(new string[0]), string.Empty);
        }

        private static UWDebugReport FlashReport(string value, string live, params string[] log)
        {
            UWDebugReport report = new UWDebugReport();
            UWDebugSection section = new UWDebugSection("s", "S");

            section.Add("Value", value);
            section.Live("Live", live);

            foreach (string logLine in log)
                section.Add(logLine, "text", UWDebugEmphasis.Normal, UWDebugRowFlags.Log, "log:" + logLine);

            report.Sections.Add(section);

            return report;
        }

        private static float FlashOf(UWDebugFlash flash, UWDebugReport report, string key, float now)
        {
            UWDebugSection section = report.Sections[0];

            return flash.Strength(section, section.Find(key), now);
        }

        private static void CheckDebugFlash()
        {
            UWDebugFlash flash = new UWDebugFlash();
            UWDebugReport first = FlashReport("1", "a", "t1");

            flash.Note(first, 10f);
            Check.Near("light: the first report lights nothing", FlashOf(flash, first, "Value", 10f), 0, 0.0001);
            Check.Near("light: not even its log lines", FlashOf(flash, first, "log:t1", 10f), 0, 0.0001);

            UWDebugReport same = FlashReport("1", "b", "t1");

            flash.Note(same, 10.1f);
            Check.Near("light: a live row that changes stays dark", FlashOf(flash, same, "Live", 10.1f), 0, 0.0001);
            Check.Near("light: an unchanged value stays dark", FlashOf(flash, same, "Value", 10.1f), 0, 0.0001);

            UWDebugReport changed = FlashReport("2", "c", "t1", "t2");

            flash.Note(changed, 11f);
            Check.Near("light: a changed value lights fully", FlashOf(flash, changed, "Value", 11f), 1, 0.0001);
            Check.Near("light: a new log line lights", FlashOf(flash, changed, "log:t2", 11f), 1, 0.0001);
            Check.Near("light: an old log line does not", FlashOf(flash, changed, "log:t1", 11f), 0, 0.0001);

            // Fading by the clock, however many frames come between.
            for (int frame = 1; frame <= 30; frame++)
                flash.Note(FlashReport("2", "d", "t1", "t2"), 11f + (frame * 0.01f));

            Check.Near("light: half faded after half the time, whatever the frames", FlashOf(flash, changed, "Value", 11.5f), 0.5, 0.0001);
            Check.Near("light: gone after FadeSeconds", FlashOf(flash, changed, "Value", 11f + UWDebugFlash.FadeSeconds), 0, 0.0001);

            flash.Reset();
            flash.Note(FlashReport("3", "e", "t3"), 20f);
            Check.Near("light: after a reset the next report lights nothing", FlashOf(flash, FlashReport("3", "e", "t3"), "Value", 20f), 0, 0.0001);
        }

        private static void CheckDebugColumns()
        {
            Check.Int("columns: two when both fit", UWDebugColumns.Count(800f, 380f, 12f), 2);
            Check.Int("columns: one when narrow", UWDebugColumns.Count(700f, 380f, 12f), 1);

            int[] columnOf = new int[5];
            float taller = UWDebugColumns.Split(new[] { 100f, 200f, 50f, 150f, 80f }, 2, columnOf);

            Check.Seq("columns: in order, the taller column lowest", columnOf, new[] { 0, 0, 1, 1, 1 });
            Check.Near("columns: its height", taller, 300, 0.0001);

            taller = UWDebugColumns.Split(new[] { 100f, 200f, 50f, 150f, 80f }, 1, columnOf);

            Check.Seq("columns: one column takes all", columnOf, new[] { 0, 0, 0, 0, 0 });
            Check.Near("columns: one column's height is the sum", taller, 580, 0.0001);
        }
    }
}
