using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PLAYER'S BLOW IN THE CORE (cleanup plan 2, phase G step G-b6, 2026-12-18; UWPlayerMelee found the target, its body,
    /// the part and the facing through the pictures' components until then): per game on level 1 every creature with a
    /// record is struck with the fist from four eighths south of it, facing north, a full charge, a fixed seed - the result's
    /// kind, target, part, damage, sounds and the blows that reached the world, pinned as a digest and the first of each kind;
    /// then the fixed cases of the first game: a swing at the air, at a wall (the spark in the last eighth before it), at a
    /// door with a body, and a critical hit on the player wearing the piece its part picks (the line, the quality).
    /// Re-record with --only PlayerStrike --record when a change is meant.
    /// </summary>
    public static partial class SelfChecks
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

            public void AddMessage(string psMessage) { Log.Add("message " + psMessage); }

            public void AddGeneralMessage(int piIndex) { Log.Add("general " + piIndex); }

            public string GetGeneralMessage(int piIndex) => string.Empty;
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

        private static StrikeRig fStrikeRig(DataImport pOData, UWLevel pOLevel, UWGame peGame)
        {
            StrikeRig lORig = new StrikeRig { Data = pOData, Level = pOLevel };

            lORig.Fixture = fMissileFixture(pOData, pOLevel, peGame);
            lORig.Fixture.Session.World.Bodies.MakeAllFor(pOLevel, pOData.CommonObjectProperties);
            lORig.Motion = new UWPlayerMotion(lORig.Fixture, pOData.CommonObjectProperties);
            lORig.Fixture.Session.PlayerState.TakeMotion(lORig.Motion);
            lORig.Inventory = new UWInventoryModel(() => pOData, () => pOLevel);
            lORig.Vitals = new UWPlayerVitals(null);
            lORig.Vitals.SetSkillByNumber(StrikeAttackSkillNumber, StrikeAttackSkill);
            lORig.State = new UWPlayerAttackState();
            lORig.Host = new LoggingStrikeHost();

            lORig.State.SetKind(AttackTypes.Slash);
            lORig.State.Begin(UWCombat.FullCharge);
            lORig.State.StepCharge(0, 0);
            lORig.State.StepCharge(UWSessionClock.FineTicksPerTick * UWPlayerAttackState.ChargeStepTicks * 4, 0);
            lORig.State.Release(true);

            return lORig;
        }

        /// <summary>The player's eighth cell (its centre) and heading (256ths).</summary>
        private static void fStandAt(StrikeRig pORig, int piX8, int piY8, int piHeading)
        {
            pORig.Motion.PlaceInTile(piX8 >> 3, piY8 >> 3);
            pORig.Motion.Params.X = (piX8 << 5) + 0x10;
            pORig.Motion.Params.Y = (piY8 << 5) + 0x10;
            pORig.Motion.CameraYaw = (piHeading & 0xFF) << 8;
        }

        private static UWStrikeResult fStrikeOnce(StrikeRig pORig)
        {
            pORig.Fixture.Fake.Blows.Clear();
            pORig.Host.Log.Clear();
            UWGameSession.MakeCurrent(pORig.Fixture.Session);

            return UWPlayerStrikeRules.Strike(pORig.Fixture.Fake, pORig.Fixture.MobileWorld, null, pORig.Data, pORig.Inventory, pORig.Vitals,
                pORig.State, pORig.Host);
        }

        private static string fStrikeText(StrikeRig pORig, UWStrikeResult pOResult)
        {
            StringBuilder lOText = new StringBuilder();

            lOText.Append(pOResult.Kind);

            if (pOResult.Target != null)
                lOText.Append(" 0x").Append(pOResult.Target.ID.ToString("X"));

            if (pOResult.Kind == UWStrikeKind.Wall)
                lOText.Append(" spark ").Append(pOResult.WallX8).Append(',').Append(pOResult.WallY8).Append(',').Append(pOResult.WallZ)
                    .Append(" sound ").Append(pOResult.WallSound);

            if (pOResult.Kind == UWStrikeKind.Hit)
                lOText.Append(" part ").Append(pOResult.Part).Append(" damage ").Append(pOResult.Damage).Append(pOResult.Critical ? " critical" : "")
                    .Append(pOResult.Bleeds ? " bleeds" : "").Append(" sound ").Append(pOResult.HitSound).Append('@').Append(pOResult.HitVolume);

            if (pOResult.Kind == UWStrikeKind.Blocked)
                lOText.Append(" part ").Append(pOResult.Part).Append(" sound ").Append(pOResult.BlockedSound);

            lOText.Append(pOResult.MissSound ? " miss" : "");
            lOText.Append(" [").Append(string.Join("; ", pORig.Fixture.Fake.Blows)).Append(']');

            if (pORig.Host.Log.Count > 0)
                lOText.Append(" {").Append(string.Join("; ", pORig.Host.Log)).Append('}');

            return lOText.ToString();
        }

        private static void fCheckPlayerStrike(CheckContext pOContext)
        {
            Check.Group("PlayerStrike (phase G step G-b6: the player's blow in the core)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (pOContext.Data != null && pOContext.Data.Levels != null)
                {
                    DataImport lOData = new DataImport(pOContext.DataPath, null, null, UWGameProfiles.Uw1);

                    fStrikeCreatures("uw1", lOData, 0, UWGame.Uw1, lONow);
                    fStrikeCases(lOData, lONow);
                }

                if (pOContext.Uw2DataPath != null)
                    fStrikeCreatures("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGameProfileUw2.NewGameLevel - 1,
                        UWGame.Uw2, lONow);
                else
                    Check.Pass("player strike: uw2", "no second game here: skipped");

                fComparePins(pOContext, "player-strike.txt", "player strike", lONow, psKey => psKey.Substring(0, 3));
            }
            finally
            {
                UWSpecialDeathsUw2.AltarasDaggerStrike = null;
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        private static void fStrikeCreatures(string psGame, DataImport pOData, int piLevel, UWGame peGame, SortedDictionary<string, string> pONow)
        {
            UWLevel lOLevel = pOData.Levels[piLevel];
            StrikeRig lORig = fStrikeRig(pOData, lOLevel, peGame);
            List<UWCreatureActor> lOActors = new List<UWCreatureActor>(lORig.Fixture.Session.World.Actors.Active);
            StringBuilder lOAll = new StringBuilder();
            Dictionary<UWStrikeKind, string> lOFirst = new Dictionary<UWStrikeKind, string>();
            int liStruck = 0;

            UWRandom.UseSeed(StrikeSeed);

            foreach (UWCreatureActor lOActor in lOActors)
            {
                UWCritterRecord lORecord = lOActor.Record;

                if (lORecord == null)
                    continue;

                int liX8 = (lORecord.TileX << 3) + lORecord.FineX;
                int liY8 = (lORecord.TileY << 3) + lORecord.FineY - 4;
                UWTile lOFrom = lOLevel.GetTile(liX8 >> 3, liY8 >> 3);

                if (liY8 < 0 || lOFrom == null || lOFrom.TileType == UWTile.TileTypeEnum.solid)
                    continue;

                fStandAt(lORig, liX8, liY8, 0);

                UWStrikeResult lOResult = fStrikeOnce(lORig);
                string lsLine = "#" + lOActor.Index + " 0x" + lORecord.ItemId.ToString("X") + " at " + lORecord.TileX + "/" + lORecord.TileY + ": "
                    + fStrikeText(lORig, lOResult);

                lOAll.Append(lsLine).Append('\n');
                liStruck++;

                if (!lOFirst.ContainsKey(lOResult.Kind))
                    lOFirst[lOResult.Kind] = lsLine;
            }

            Check.Bool("player strike: " + psGame + " level " + (piLevel + 1) + " struck from south of " + liStruck + " creatures, a hit among them ("
                + string.Join(", ", lOFirst.Keys) + ")", lOFirst.ContainsKey(UWStrikeKind.Hit), true);

            pONow[psGame + " creatures"] = liStruck + " blows, digest " + fBlastDigest(lOAll.ToString());

            foreach (KeyValuePair<UWStrikeKind, string> lOEntry in lOFirst)
                pONow[psGame + " first " + lOEntry.Key] = lOEntry.Value;
        }

        private static void fStrikeCases(DataImport pOData, SortedDictionary<string, string> pONow)
        {
            UWLevel lOLevel = pOData.Levels[0];
            StrikeRig lORig = fStrikeRig(pOData, lOLevel, UWGame.Uw1);

            // A flat open tile with a solid one east and two open ones west, nothing on them (the wall impact's tile).
            int liWallX = -1;
            int liWallY = -1;

            for (int liY = 1; liY < UWWorldScale.TilesPerAxis - 1 && liWallX < 0; liY++)
            {
                for (int liX = 2; liX < UWWorldScale.TilesPerAxis - 1 && liWallX < 0; liX++)
                {
                    UWTile lOTile = lOLevel.GetTile(liX, liY);
                    UWTile lOEast = lOLevel.GetTile(liX + 1, liY);
                    UWTile lOWest = lOLevel.GetTile(liX - 1, liY);
                    UWTile lOFarWest = lOLevel.GetTile(liX - 2, liY);

                    if (lOTile != null && lOEast != null && lOWest != null && lOFarWest != null && lOTile.TileType == UWTile.TileTypeEnum.open
                        && lOEast.TileType == UWTile.TileTypeEnum.solid && lOWest.TileType == UWTile.TileTypeEnum.open
                        && lOFarWest.TileType == UWTile.TileTypeEnum.open && lOWest.FloorHeight == lOTile.FloorHeight
                        && lOFarWest.FloorHeight == lOTile.FloorHeight && !fHasLevelObjects(lOTile) && !fHasLevelObjects(lOWest)
                        && !fHasLevelObjects(lOFarWest))
                    {
                        liWallX = liX;
                        liWallY = liY;
                    }
                }
            }

            if (liWallX < 0)
            {
                Check.Fail("player strike: uw1 a flat open tile with a wall to its east", "none on level 1");

                return;
            }

            int liX8 = (liWallX << 3) + 4;
            int liY8 = (liWallY << 3) + 4;

            // West along the open tiles: the air, the miss sound, nothing struck.
            fStandAt(lORig, liX8, liY8, 0xC0);

            UWStrikeResult lOAir = fStrikeOnce(lORig);

            Check.Str("player strike: uw1 a swing west along open tiles strikes the air (" + liWallX + "/" + liWallY + ")",
                lOAir.Kind + " " + lOAir.MissSound + " " + lORig.Fixture.Fake.Blows.Count, "Air True 0");

            // East at the wall: the spark in the last eighth before it, the probe's bottom + 8.
            fStandAt(lORig, liX8, liY8, 0x40);

            UWStrikeResult lOWall = fStrikeOnce(lORig);
            int liBottom = lOWall.Probe.BottomZ;

            Check.Str("player strike: uw1 a swing east at the wall sparks in the last eighth before it, at the probe's bottom + 8",
                lOWall.Kind + " " + lOWall.WallX8 + "," + lOWall.WallY8 + "," + lOWall.WallZ + " " + lORig.Fixture.Fake.Blows.Count,
                "Wall " + ((liWallX << 3) + 7) + "," + liY8 + "," + (liBottom + UWPlayerAttack.WallSparkRaise) + " 0");

            pONow["uw1 case wall"] = fStrikeText(lORig, lOWall);

            // A door with a body, struck from four eighths south of it facing north.
            UWObject lODoor = null;

            for (int liAt = 0; liAt < UWWorldScale.TilesPerAxis * UWWorldScale.TilesPerAxis && lODoor == null; liAt++)
            {
                UWTile lOTile = lOLevel.GetTile(liAt % UWWorldScale.TilesPerAxis, liAt / UWWorldScale.TilesPerAxis);
                UWTile lOSouth = lOLevel.GetTile(liAt % UWWorldScale.TilesPerAxis, (liAt / UWWorldScale.TilesPerAxis) - 1);

                if (lOTile == null || lOSouth == null || lOTile.TileType != UWTile.TileTypeEnum.open || lOSouth.TileType != UWTile.TileTypeEnum.open
                    || lOTile.ObjectsInTile == null)
                    continue;

                lODoor = lOTile.ObjectsInTile.Find(o => o != null && UWObjectIds.IsDoor(o.ID) && !o.DoorDirection
                    && lORig.Fixture.Session.World.Bodies.Of(o, lORig.Fixture.Session.World.Actors, lOLevel) != null);
            }

            if (lODoor != null)
            {
                fStandAt(lORig, (lODoor.TileX << 3) + lODoor.XPos, (lODoor.TileY << 3) + lODoor.YPos - 4, 0);
                UWRandom.UseSeed(StrikeSeed);

                UWStrikeResult lODoorBlow = fStrikeOnce(lORig);
                string lsDoor = fStrikeText(lORig, lODoorBlow);

                Check.Bool("player strike: uw1 a door with a body is the target, the blow lands on its body without armour (" + lsDoor + ")",
                    lODoorBlow.Target == lODoor && lODoorBlow.Actor == null
                    && (lODoorBlow.Kind == UWStrikeKind.Hit ? lORig.Fixture.Fake.Blows.Count == 1 && lORig.Fixture.Fake.Blows[0].StartsWith("object")
                        : lODoorBlow.Kind == UWStrikeKind.Blocked && lORig.Fixture.Fake.Blows.Count == 0), true);

                pONow["uw1 case door"] = "0x" + lODoor.ID.ToString("X") + " at " + lODoor.TileX + "/" + lODoor.TileY + ": " + lsDoor;
            }
            else
                Check.Fail("player strike: uw1 a door with a body on level 1", "none found");

            // A critical hit on the player wears the piece its part picks: armour in every place that takes it.
            UWArmorItemMap.BodySlot[] leSlots =
            {
                UWArmorItemMap.BodySlot.Helmet, UWArmorItemMap.BodySlot.Chest, UWArmorItemMap.BodySlot.Gloves, UWArmorItemMap.BodySlot.Legs,
                UWArmorItemMap.BodySlot.Boots
            };
            int[] liPieces = { 0x2C, 0x20, 0x26, 0x23, 0x29 };

            for (int liSlot = 0; liSlot < leSlots.Length; liSlot++)
                lORig.Inventory.EquipSlots[(int)leSlots[liSlot]] = new UWObject((ushort)liPieces[liSlot]) { Quality = 3 };

            StringBuilder lOWear = new StringBuilder();

            UWRandom.UseSeed(StrikeSeed);

            for (int liPart = 0; liPart < 4; liPart++)
            {
                lORig.Host.Log.Clear();
                UWPlayerStrikeRules.WearOnCriticalHit(lORig.Fixture.Fake, null, pOData, lORig.Inventory, lORig.Host, liPart);
                lOWear.Append("part ").Append(liPart).Append(": ").Append(string.Join("; ", lORig.Host.Log)).Append(" | ");
            }

            foreach (UWArmorItemMap.BodySlot leSlot in leSlots)
            {
                UWObject lOPiece = lORig.Inventory.GetEquipped(leSlot);

                lOWear.Append(leSlot).Append(' ').Append(lOPiece != null ? lOPiece.Quality.ToString() : "gone").Append(' ');
            }

            string lsWear = lOWear.ToString().Trim();

            Check.Bool("player strike: uw1 critical hits on the player wear what their parts pick (" + lsWear + ")", lsWear.Contains("message "), true);

            pONow["uw1 case wear"] = lsWear;
        }
    }
}
