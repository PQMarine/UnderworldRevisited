using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PLAYER'S BLOW IN THE CORE: per game on level 1 every creature with a
    /// record is struck with the fist from four eighths south of it, facing north, a full charge, a fixed seed - the result's
    /// kind, target, part, damage, sounds and the blows that reached the world, pinned as a digest and the first of each kind;
    /// then the fixed cases of the first game: a swing at the air, at a wall (the spark in the last eighth before it), at a
    /// door with a body, and a critical hit on the player wearing the piece its part picks (the line, the quality).
    /// Re-record with --only PlayerStrike --record when a change is meant.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const int StrikeSeed = 0x51A;

        /// <summary>Attack (skill number 0) of a seasoned fighter, so the second game's creatures are hit at all.</summary>
        private const int StrikeAttackSkillNumber = 0;

        private const int StrikeAttackSkill = 25;

        /// <summary>What the blow asks of the status: the lines and the status pass, logged.</summary>
        private sealed class LoggingStrikeHost : IUWStrikeHost
        {
            public readonly List<string> Log = new List<string>();

            public int MeleeAttackBonus => 0;

            public int PoisonWeaponShare => 0;

            public void EquipmentWorn() { Log.Add("worn"); }

            public void AddMessage(string message) { Log.Add("message " + message); }

            public void AddGeneralMessage(int index) { Log.Add("general " + index); }

            public string GetGeneralMessage(int index) => string.Empty;
        }

        /// <summary>The striker: a fixture level with the player's motion core, an empty hand (the fist), Attack 25, a full
        /// charge of a slash in the middle ninth.</summary>
        private sealed class StrikeRig
        {
            public MissileFixture Fixture;

            public UWPlayerMotion Motion;

            public UWInventoryModel Inventory;

            public UWPlayerVitals Vitals;

            public UWPlayerAttackState State;

            public LoggingStrikeHost Host;

            public DataImport Data;

            public UWLevel Level;
        }

        private StrikeRig MakeStrikeRig(DataImport data, UWLevel level, UWGame game)
        {
            StrikeRig rig = new StrikeRig { Data = data, Level = level };

            rig.Fixture = BuildMissileFixture(data, level, game);
            rig.Fixture.Session.World.Bodies.MakeAllFor(level, data.GameData.CommonObjectProperties);
            rig.Motion = new UWPlayerMotion(rig.Fixture, data.GameData.CommonObjectProperties);
            rig.Fixture.Session.PlayerState.TakeMotion(rig.Motion);
            rig.Inventory = new UWInventoryModel(() => data, () => level, Session);
            rig.Vitals = new UWPlayerVitals(null, Session);
            rig.Vitals.Skills.SetSkillByNumber(StrikeAttackSkillNumber, StrikeAttackSkill);
            rig.State = new UWPlayerAttackState();
            rig.Host = new LoggingStrikeHost();

            rig.State.SetKind(AttackTypes.Slash);
            rig.State.Begin(UWCombat.FullCharge);
            rig.State.StepCharge(0, 0);
            rig.State.StepCharge(UWSessionClock.FineTicksPerTick * UWPlayerAttackState.ChargeStepTicks * 4, 0);
            rig.State.Release(true);

            return rig;
        }

        /// <summary>The player's eighth cell (its centre) and heading (256ths).</summary>
        private static void StandAt(StrikeRig rig, int x8, int y8, int heading)
        {
            rig.Motion.PlaceInTile(x8 >> 3, y8 >> 3);
            rig.Motion.Params.X = (x8 << 5) + 0x10;
            rig.Motion.Params.Y = (y8 << 5) + 0x10;
            rig.Motion.CameraYaw = (heading & 0xFF) << 8;
        }

        private UWStrikeResult StrikeOnce(StrikeRig rig)
        {
            rig.Fixture.Fake.BlowLines.Clear();
            rig.Host.Log.Clear();
            Session = rig.Fixture.Session;

            return Session.PlayerStrikeRules.Strike(rig.Fixture.Fake, rig.Fixture.MobileWorld, null, rig.Data, rig.Inventory, rig.Vitals,
                rig.State, rig.Host);
        }

        private static string StrikeText(StrikeRig rig, UWStrikeResult result)
        {
            StringBuilder text = new StringBuilder();

            text.Append(result.Kind);

            if (result.Target != null)
                text.Append(" 0x").Append(result.Target.ID.ToString("X"));

            if (result.Kind == UWStrikeKind.Wall)
                text.Append(" spark ").Append(result.WallX8).Append(',').Append(result.WallY8).Append(',').Append(result.WallZ)
                    .Append(" sound ").Append(result.WallSound);

            if (result.Kind == UWStrikeKind.Hit)
                text.Append(" part ").Append(result.Part).Append(" damage ").Append(result.Damage).Append(result.Critical ? " critical" : "")
                    .Append(result.Bleeds ? " bleeds" : "").Append(" sound ").Append(result.HitSound).Append('@').Append(result.HitVolume);

            if (result.Kind == UWStrikeKind.Blocked)
                text.Append(" part ").Append(result.Part).Append(" sound ").Append(result.BlockedSound);

            text.Append(result.MissSound ? " miss" : "");
            text.Append(" [").Append(string.Join("; ", rig.Fixture.Fake.BlowLines)).Append(']');

            if (rig.Host.Log.Count > 0)
                text.Append(" {").Append(string.Join("; ", rig.Host.Log)).Append('}');

            return text.ToString();
        }

        private void CheckPlayerStrike(CheckContext context)
        {
            Check.Group("PlayerStrike (phase G step G-b6: the player's blow in the core)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession before = Session;

            try
            {
                if (context.Data != null && context.Data.Session.World.Levels != null)
                {
                    DataImport data = new DataImport(context.DataPath, null, null, UWGameProfiles.Uw1);

                    StrikeCreatures("uw1", data, 0, UWGame.Uw1, now);
                    StrikeCases(data, now);
                }

                if (context.Uw2DataPath != null)
                    StrikeCreatures("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGameProfileUw2.NewGameLevel - 1,
                        UWGame.Uw2, now);
                else
                    Check.Pass("player strike: uw2", "no second game here: skipped");

                ComparePins(context, "player-strike.txt", "player strike", now, key => key.Substring(0, 3));
            }
            finally
            {
                Session.Quirks.AltarasDaggerStrike = null;
                Session = before;
            }
        }

        private void StrikeCreatures(string gameName, DataImport data, int level, UWGame game, SortedDictionary<string, string> now)
        {
            UWLevel levelData = data.Session.World.Levels[level];
            StrikeRig rig = MakeStrikeRig(data, levelData, game);
            List<UWCreatureActor> actors = new List<UWCreatureActor>(rig.Fixture.Session.World.Actors.Active);
            StringBuilder all = new StringBuilder();
            Dictionary<UWStrikeKind, string> first = new Dictionary<UWStrikeKind, string>();
            int struck = 0;

            Session.Random.Reseed(StrikeSeed);

            foreach (UWCreatureActor actor in actors)
            {
                UWNpc npc = actor.Npc;

                if (npc == null)
                    continue;

                int x8 = (npc.RecordTileX << 3) + npc.FineX;
                int y8 = (npc.RecordTileY << 3) + npc.FineY - 4;
                UWTile from = levelData.GetTile(x8 >> 3, y8 >> 3);

                if (y8 < 0 || from == null || from.TileType == UWTile.TileTypeEnum.solid)
                    continue;

                StandAt(rig, x8, y8, 0);

                UWStrikeResult result = StrikeOnce(rig);
                string line = "#" + actor.Index + " 0x" + npc.ItemId.ToString("X") + " at " + npc.RecordTileX + "/" + npc.RecordTileY + ": "
                    + StrikeText(rig, result);

                all.Append(line).Append('\n');
                struck++;

                if (!first.ContainsKey(result.Kind))
                    first[result.Kind] = line;
            }

            Check.Bool("player strike: " + gameName + " level " + (level + 1) + " struck from south of " + struck + " creatures, a hit among them ("
                + string.Join(", ", first.Keys) + ")", first.ContainsKey(UWStrikeKind.Hit), true);

            now[gameName + " creatures"] = struck + " blows, digest " + BlastDigest(all.ToString());

            foreach (KeyValuePair<UWStrikeKind, string> entry in first)
                now[gameName + " first " + entry.Key] = entry.Value;
        }

        private void StrikeCases(DataImport data, SortedDictionary<string, string> now)
        {
            UWLevel level = data.Session.World.Levels[0];
            StrikeRig rig = MakeStrikeRig(data, level, UWGame.Uw1);

            // A flat open tile with a solid one east and two open ones west, nothing on them (the wall impact's tile).
            int wallX = -1;
            int wallY = -1;

            for (int y = 1; y < UWWorldScale.TilesPerAxis - 1 && wallX < 0; y++)
            {
                for (int x = 2; x < UWWorldScale.TilesPerAxis - 1 && wallX < 0; x++)
                {
                    UWTile tile = level.GetTile(x, y);
                    UWTile east = level.GetTile(x + 1, y);
                    UWTile west = level.GetTile(x - 1, y);
                    UWTile farWest = level.GetTile(x - 2, y);

                    if (tile != null && east != null && west != null && farWest != null && tile.TileType == UWTile.TileTypeEnum.open
                        && east.TileType == UWTile.TileTypeEnum.solid && west.TileType == UWTile.TileTypeEnum.open
                        && farWest.TileType == UWTile.TileTypeEnum.open && west.FloorHeight == tile.FloorHeight
                        && farWest.FloorHeight == tile.FloorHeight && !HasLevelObjects(tile) && !HasLevelObjects(west)
                        && !HasLevelObjects(farWest))
                    {
                        wallX = x;
                        wallY = y;
                    }
                }
            }

            if (wallX < 0)
            {
                Check.Fail("player strike: uw1 a flat open tile with a wall to its east", "none on level 1");

                return;
            }

            int x8 = (wallX << 3) + 4;
            int y8 = (wallY << 3) + 4;

            // West along the open tiles: the air, the miss sound, nothing struck.
            StandAt(rig, x8, y8, 0xC0);

            UWStrikeResult air = StrikeOnce(rig);

            Check.Str("player strike: uw1 a swing west along open tiles strikes the air (" + wallX + "/" + wallY + ")",
                air.Kind + " " + air.MissSound + " " + rig.Fixture.Fake.BlowLines.Count, "Air True 0");

            // East at the wall: the spark in the last eighth before it, the probe's bottom + 8.
            StandAt(rig, x8, y8, 0x40);

            UWStrikeResult wall = StrikeOnce(rig);
            int bottom = wall.Probe.BottomZ;

            Check.Str("player strike: uw1 a swing east at the wall sparks in the last eighth before it, at the probe's bottom + 8",
                wall.Kind + " " + wall.WallX8 + "," + wall.WallY8 + "," + wall.WallZ + " " + rig.Fixture.Fake.BlowLines.Count,
                "Wall " + ((wallX << 3) + 7) + "," + y8 + "," + (bottom + UWPlayerAttack.WallSparkRaise) + " 0");

            now["uw1 case wall"] = StrikeText(rig, wall);

            // A door with a body, struck from four eighths south of it facing north.
            UWObject door = null;

            for (int at = 0; at < UWWorldScale.TilesPerAxis * UWWorldScale.TilesPerAxis && door == null; at++)
            {
                UWTile tile = level.GetTile(at % UWWorldScale.TilesPerAxis, at / UWWorldScale.TilesPerAxis);
                UWTile south = level.GetTile(at % UWWorldScale.TilesPerAxis, (at / UWWorldScale.TilesPerAxis) - 1);

                if (tile == null || south == null || tile.TileType != UWTile.TileTypeEnum.open || south.TileType != UWTile.TileTypeEnum.open
                    || tile.ObjectsInTile == null)
                    continue;

                door = tile.ObjectsInTile.Find(o => o != null && UWObjectIds.IsDoor(o.ID) && !o.DoorDirection
                    && rig.Fixture.Session.World.Bodies.Of(o, rig.Fixture.Session.World.Actors, level) != null);
            }

            if (door != null)
            {
                StandAt(rig, (door.TileX << 3) + door.XPos, (door.TileY << 3) + door.YPos - 4, 0);
                Session.Random.Reseed(StrikeSeed);

                UWStrikeResult doorBlow = StrikeOnce(rig);
                string doorText = StrikeText(rig, doorBlow);

                Check.Bool("player strike: uw1 a door with a body is the target, the blow lands on its body without armour (" + doorText + ")",
                    doorBlow.Target == door && doorBlow.Actor == null
                    && (doorBlow.Kind == UWStrikeKind.Hit ? rig.Fixture.Fake.BlowLines.Count == 1 && rig.Fixture.Fake.BlowLines[0].StartsWith("object")
                        : doorBlow.Kind == UWStrikeKind.Blocked && rig.Fixture.Fake.BlowLines.Count == 0), true);

                now["uw1 case door"] = "0x" + door.ID.ToString("X") + " at " + door.TileX + "/" + door.TileY + ": " + doorText;
            }
            else
                Check.Fail("player strike: uw1 a door with a body on level 1", "none found");

            // A critical hit on the player wears the piece its part picks: armour in every place that takes it.
            UWArmorItemMap.BodySlot[] slots =
            {
                UWArmorItemMap.BodySlot.Helmet, UWArmorItemMap.BodySlot.Chest, UWArmorItemMap.BodySlot.Gloves, UWArmorItemMap.BodySlot.Legs,
                UWArmorItemMap.BodySlot.Boots
            };
            int[] pieces = { 0x2C, 0x20, 0x26, 0x23, 0x29 };

            for (int slotIndex = 0; slotIndex < slots.Length; slotIndex++)
                rig.Inventory.EquipSlots[(int)slots[slotIndex]] = new UWObject((ushort)pieces[slotIndex]) { Quality = 3 };

            StringBuilder wear = new StringBuilder();

            Session.Random.Reseed(StrikeSeed);

            for (int part = 0; part < 4; part++)
            {
                rig.Host.Log.Clear();
                Session.PlayerStrikeRules.WearOnCriticalHit(null, data, rig.Inventory, rig.Host, part);
                wear.Append("part ").Append(part).Append(": ").Append(string.Join("; ", rig.Host.Log)).Append(" | ");
            }

            foreach (UWArmorItemMap.BodySlot slot in slots)
            {
                UWObject piece = rig.Inventory.GetEquipped(slot);

                wear.Append(slot).Append(' ').Append(piece != null ? piece.Quality.ToString() : "gone").Append(' ');
            }

            string wearText = wear.ToString().Trim();

            Check.Bool("player strike: uw1 critical hits on the player wear what their parts pick (" + wearText + ")", wearText.Contains("message "), true);

            now["uw1 case wear"] = wearText;
        }
    }
}
