using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PLAYER'S RANGED COMBAT IN THE CORE (cleanup plan 2, phase G step G-b5, 2026-12-18; UWPlayerMissiles held it until
    /// then): per game the launcher-to-ammunition table of the projectile range (pinned); the classic aim from a pointer
    /// against hand-computed values and as a pinned sweep, and from the session player's motion yaw and look pitch (D121
    /// (b)); the shot over a fixture level with the player in the motion core - no launcher (no shot, the caller strikes),
    /// no ammunition (the line at the start and at the release, no flight), a shot (the flight the same as LaunchFromPlayer
    /// from the feet, the missile skill's base, the piece's life, one piece taken, the twang by the game), and no room
    /// facing a wall (the game's line and sound, the piece kept, the first game's twang).
    /// Re-record with --only PlayerRanged --record when a change is meant.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckPlayerRanged(CheckContext pOContext)
        {
            Check.Group("PlayerRanged (phase G step G-b5: bow, crossbow and sling in the core)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                fRangedAim(lONow);

                if (pOContext.Data != null && pOContext.Data.Levels != null)
                    fRangedGame("uw1", new DataImport(pOContext.DataPath, null, null, UWGameProfiles.Uw1), UWGame.Uw1, lONow);

                if (pOContext.Uw2DataPath != null)
                    fRangedGame("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2, lONow);
                else
                    Check.Pass("player ranged: uw2", "no second game here: skipped");

                fComparePins(pOContext, "player-ranged.txt", "player ranged", lONow, psKey => psKey.Substring(0, 3));
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        private static void fRangedAim(SortedDictionary<string, string> pONow)
        {
            int liCX = UWPlayerRangedRules.ViewCentreX;
            int liCY = UWPlayerRangedRules.ViewCentreY;

            UWPlayerRangedRules.AimFromPointer(liCX, liCY, liCX, liCY, 0x4000, 0, out int liH1, out int liP1);
            // 13 to the left: 1 + (-13 * 5) / 13 = -4; 12 down: -12 / 6 = -2; the view 0xC00 up is 4.
            UWPlayerRangedRules.AimFromPointer(liCX - 13, liCY - 12, liCX, liCY, 0x0080, 0xC00, out int liH2, out int liP2);
            // idiv truncates towards zero: 1 + (7 * 5) / 13 = 3, 5 / 6 = 0; the field clamps 0x7000 / 0x300 = 37 to 15.
            UWPlayerRangedRules.AimFromPointer(liCX + 7, liCY + 5, liCX, liCY, 0xFF00, 0x7000, out int liH3, out int liP3);
            // -0x1000 / 0x300 = -5 (towards zero), -40 / 6 = -6.
            UWPlayerRangedRules.AimFromPointer(liCX, liCY - 40, liCX, liCY, 0, -0x1000, out int liH4, out int liP4);

            Check.Str("player ranged: the classic aim (centre, left and down, wrap and clamp, both truncations)",
                liH1 + "/" + liP1 + " " + liH2 + "/" + liP2 + " " + liH3 + "/" + liP3 + " " + liH4 + "/" + liP4,
                0x41 + "/0 " + 0xFC + "/2 " + 2 + "/15 " + 1 + "/-11");

            System.Text.StringBuilder lOSweep = new System.Text.StringBuilder();

            for (int liX = 0; liX <= 0xAC; liX += 9)
            {
                for (int liY = 0; liY <= 0x71; liY += 7)
                {
                    foreach (int liPitch in new[] { -0x1000, -0x400, 0, 0x300, 0xC00 })
                    {
                        UWPlayerRangedRules.AimFromPointer(liX, liY, liCX, liCY, 0x2345, liPitch, out int liH, out int liP);
                        lOSweep.Append(liH).Append(',').Append(liP).Append(';');
                    }
                }
            }

            pONow["all aim sweep"] = fBlastDigest(lOSweep.ToString());
        }

        private static void fRangedGame(string psGame, DataImport pOData, UWGame peGame, SortedDictionary<string, string> pONow)
        {
            string lsName = "player ranged: " + psGame + " ";

            // The launcher table of the projectile range.
            List<string> lOTable = new List<string>();
            int liBow = -1;

            for (int liId = UWObjectMechanics.FirstAmmunitionObjectId; liId <= UWObjectMechanics.FirstAmmunitionObjectId + 0xF; liId++)
            {
                if (!UWPlayerRangedRules.TryGetAmmunitionId(pOData, liId, out int liAmmunition))
                    continue;

                lOTable.Add("0x" + liId.ToString("X") + ">0x" + liAmmunition.ToString("X"));

                if (liAmmunition == UWObjectMechanics.FirstAmmunitionObjectId + 2 && liBow < 0)
                    liBow = liId;
            }

            pONow[psGame + " launchers"] = string.Join(" ", lOTable);
            Check.Bool(lsName + "has a bow (a launcher of arrows): " + string.Join(" ", lOTable), liBow >= 0, true);

            if (liBow < 0)
                return;

            int liArrow = UWObjectMechanics.FirstAmmunitionObjectId + 2;
            UWLevel lOLevel = pOData.Levels[peGame == UWGame.Uw2 ? UWGameProfileUw2.NewGameLevel - 1 : 0];

            // An open square with a solid one north of it: north for the shot, south against the wall for no room.
            int liOpenX = -1;
            int liOpenY = -1;

            for (int liAt = UWWorldScale.TilesPerAxis; liAt < UWWorldScale.TilesPerAxis * (UWWorldScale.TilesPerAxis - 2) && liOpenX < 0; liAt++)
            {
                int liX = liAt % UWWorldScale.TilesPerAxis;
                int liY = liAt / UWWorldScale.TilesPerAxis;
                UWTile lOHere = lOLevel.GetTile(liX, liY);
                UWTile lOSouth = lOLevel.GetTile(liX, liY - 1);
                UWTile lOFarSouth = lOLevel.GetTile(liX, liY - 2);
                UWTile lONorth = lOLevel.GetTile(liX, liY + 1);

                if (lOHere != null && lOSouth != null && lOFarSouth != null && lONorth != null && lOHere.TileType == UWTile.TileTypeEnum.open
                    && lOSouth.TileType == UWTile.TileTypeEnum.open && lOFarSouth.TileType == UWTile.TileTypeEnum.open
                    && lONorth.TileType == UWTile.TileTypeEnum.solid && lOHere.FloorHeight == lOSouth.FloorHeight
                    && lOSouth.FloorHeight == lOFarSouth.FloorHeight)
                {
                    liOpenX = liX;
                    liOpenY = liY;
                }
            }

            Check.Bool(lsName + "has an open square against a wall to its north at " + liOpenX + "/" + liOpenY, liOpenX >= 0, true);

            if (liOpenX < 0)
                return;

            const int liSkill = 6;
            const int liLife = 0x21;
            object lOShooter = new object();

            MissileFixture lOFixture = fMissileFixture(pOData, lOLevel, peGame);
            UWPlayerMotion lOMotion = new UWPlayerMotion(lOFixture, pOData.CommonObjectProperties);
            UWPlayerVitals lOVitals = new UWPlayerVitals(null);
            UWInventoryModel lOInventory = new UWInventoryModel(() => pOData, () => lOLevel);
            List<string> lOLog = new List<string>();
            LoggingPresentation lOShow = new LoggingPresentation(lOLog);
            UWObject lOArrows = new UWObject((ushort)liArrow) { Quality = liLife, HasQuantity = true, Quantity = 3 };

            lOMotion.PlaceInTile(liOpenX, liOpenY);
            lOFixture.Session.PlayerState.TakeMotion(lOMotion);
            lOVitals.SetSkillByNumber((int)UWPlayerData.Skill.Missile + UWPlayerVitals.FirstNamedSkillNumber, liSkill);

            // No launcher in hand: no shot, the caller strikes; the start is free.
            lOInventory.EquipSlots[(int)lOInventory.MainHandSlot] = new UWObject(0x00);

            bool lbNone = UWPlayerRangedRules.Shoot(pOData, lOInventory, lOVitals, lOFixture.Missiles, lOShow, lOShow, fRangedAimAt(0x80, 0),
                lOShooter);

            Check.Str(lsName + "without a launcher: no shot, the start free, nothing said",
                lbNone + " " + UWPlayerRangedRules.CheckAmmunitionToBegin(pOData, lOInventory, lOShow) + " " + lOLog.Count, "False True 0");

            // The bow without arrows: the line at the start and at the release, no flight.
            lOInventory.EquipSlots[(int)lOInventory.MainHandSlot] = new UWObject((ushort)liBow);

            bool lbBegins = UWPlayerRangedRules.CheckAmmunitionToBegin(pOData, lOInventory, lOShow);
            bool lbEmpty = UWPlayerRangedRules.Shoot(pOData, lOInventory, lOVitals, lOFixture.Missiles, lOShow, lOShow, fRangedAimAt(0x80, 0),
                lOShooter);
            string lsNoArrows = UWItemMessages.NoAmmunition(pOData, liArrow);

            Check.Str(lsName + "the bow without arrows: no start, the release says it too and fires nothing",
                lbBegins + " " + lbEmpty + " " + string.Join("; ", lOLog) + " | " + lOFixture.MobileWorld.FlightCount,
                "False True message " + lsNoArrows + "; message " + lsNoArrows + " | 0");

            // The shot north, away from the wall? North is the wall: the shot goes south (heading 0x80).
            lOLog.Clear();
            lOInventory.TryAddToBackpack(lOArrows);

            UWSpot lOFeet = UWMissileWorld.FeetOf(lOMotion);
            bool lbShot = UWPlayerRangedRules.Shoot(pOData, lOInventory, lOVitals, lOFixture.Missiles, lOShow, lOShow, fRangedAimAt(0x80, 2),
                lOShooter);
            UWFlight lOFlight = null;

            // FlightAt takes the record's transient index; the record is the level's one thing in flight.
            if (lOFixture.MobileWorld.FlightCount == 1 && lOLevel.InFlight.Count > 0)
                lOFlight = lOFixture.MobileWorld.FlightAt(lOLevel.InFlight[lOLevel.InFlight.Count - 1].Index);
            int liSpeed = pOData.ObjectProperties.GetRangedSpeed(liArrow);

            MissileFixture lOOther = fMissileFixture(pOData, lOLevel, peGame);
            UWFlight lOExpected = lOOther.Missiles.LaunchFromPlayer(null, liArrow, lOFeet, 0, 0x80, 2, liSpeed,
                UWPlayerAttack.GetMissileBaseDamage(pOData, liArrow, liSkill), UWDamageTypes.Missile, -1, lOShooter, liLife,
                lOOther.Session.Game.Combat.ShotSound(liBow));

            UWGameSession.MakeCurrent(lOFixture.Session);

            bool lbSame = lOFlight != null && lOExpected != null && lOFlight.Record.TileX == lOExpected.Record.TileX
                && lOFlight.Record.TileY == lOExpected.Record.TileY && lOFlight.Record.FineX == lOExpected.Record.FineX
                && lOFlight.Record.FineY == lOExpected.Record.FineY && lOFlight.Record.FineZ == lOExpected.Record.FineZ
                && lOFlight.Record.HeadingByte == lOExpected.Record.HeadingByte && lOFlight.BaseDamage == lOExpected.BaseDamage
                && lOFlight.DamageType == lOExpected.DamageType && lOFlight.Record.Hp == liLife;
            bool lbTwangs = lOFixture.Session.Game.Combat.Twangs(liBow, true);

            Check.Bool(lsName + "the shot flies from the feet as LaunchFromPlayer, with the skill's base and the piece's life ("
                + fRangedFlight(lOFlight) + " against " + fRangedFlight(lOExpected) + ")", lbShot && lbSame, true);
            Check.Int(lsName + "the skill reached the vitals", lOVitals.GetSkill(UWPlayerData.Skill.Missile), liSkill);
            Check.Str(lsName + "the shot takes one piece and twangs",
                lOArrows.Quantity + " " + string.Join("; ", lOLog), "2" + (lbTwangs ? " sound " + UWSoundEffectId.BowTwang : " "));

            pONow[psGame + " shot"] = (lOFlight != null ? "flight " + lOFlight.Record.TileX + "," + lOFlight.Record.TileY + " " + lOFlight.Record.FineX
                + "/" + lOFlight.Record.FineY + "/" + lOFlight.Record.FineZ + " heading " + lOFlight.Record.HeadingByte + " base " + lOFlight.BaseDamage
                + " hp " + lOFlight.Record.Hp : "no flight") + " | " + string.Join("; ", lOLog);

            // No room: the player at the wall's foot facing it.
            MissileFixture lOWall = fMissileFixture(pOData, lOLevel, peGame);
            UWPlayerMotion lOAtWall = new UWPlayerMotion(lOWall, pOData.CommonObjectProperties);

            lOAtWall.PlaceInTile(liOpenX, liOpenY);
            lOAtWall.Params.Y = (liOpenY << 8) + 0xF0;
            lOWall.Session.PlayerState.TakeMotion(lOAtWall);
            lOLog.Clear();

            bool lbBlocked = UWPlayerRangedRules.Shoot(pOData, lOInventory, lOVitals, lOWall.Missiles, lOShow, lOShow, fRangedAimAt(0x00, 0),
                lOShooter);
            IUWCombatVariant lICombat = lOWall.Session.Game.Combat;
            string lsWant = (lICombat.NoRoomSound != UWAttackResolution.NoSound ? "sound " + lICombat.NoRoomSound + "; " : "")
                + "general " + lICombat.NoRoomToFireString + (lICombat.Twangs(liBow, false) ? "; sound " + UWSoundEffectId.BowTwang : "");

            Check.Str(lsName + "facing the wall: no flight, the game's line and sound, the piece kept",
                lbBlocked + " " + lOWall.MobileWorld.FlightCount + " " + lOArrows.Quantity + " | " + string.Join("; ", lOLog), "True 0 2 | " + lsWant);

            pONow[psGame + " no room"] = string.Join("; ", lOLog);

            // The session player's aim: the motion core's yaw and the look's pitch.
            lOAtWall.CameraYaw = 0x4000;
            lOWall.Session.PlayerState.Pitch.Take(0xC00);
            UWPlayerRangedRules.AimOfSessionPlayer(UWPlayerRangedRules.ViewCentreX, UWPlayerRangedRules.ViewCentreY, UWPlayerRangedRules.ViewCentreX,
                UWPlayerRangedRules.ViewCentreY, out int liHeading, out int liPitch);
            lOWall.Session.PlayerState.Pitch.Take(0);

            Check.Str(lsName + "the session player's aim takes the motion's yaw and the look's pitch", liHeading + "/" + liPitch, 0x41 + "/4");
        }

        private static string fRangedFlight(UWFlight pOFlight)
        {
            return pOFlight == null ? "none" : pOFlight.Record.TileX + "," + pOFlight.Record.TileY + " " + pOFlight.Record.FineX + "/" + pOFlight.Record.FineY
                + "/" + pOFlight.Record.FineZ + " h" + pOFlight.Record.HeadingByte + " b" + pOFlight.BaseDamage + " t" + pOFlight.DamageType + " hp"
                + pOFlight.Record.Hp;
        }

        /// <summary>A fixed aim, as the modern scheme's ray or the classic pointer would hand it.</summary>
        private static UWMissileAimer fRangedAimAt(int piHeading, int piPitch)
        {
            return (int piSpeedByte, out int piOutHeading, out int piOutPitch) =>
            {
                piOutHeading = piHeading;
                piOutPitch = piPitch;
            };
        }
    }
}
