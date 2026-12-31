using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PLAYER'S RANGED COMBAT IN THE CORE: per game the launcher-to-ammunition table of the projectile range (pinned); the classic aim from a pointer
    /// against hand-computed values and as a pinned sweep, and from the session player's motion yaw and look pitch; the shot over a fixture level with the player in the motion core - no launcher (no shot, the caller strikes),
    /// no ammunition (the line at the start and at the release, no flight), a shot (the flight the same as LaunchFromPlayer
    /// from the feet, the missile Skill's base, the piece's Life, one piece taken, the twang by the game), and no room
    /// facing a wall (the game's line and sound, the piece kept, the first game's twang).
    /// Re-record with --only PlayerRanged --record when a change is meant.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckPlayerRanged(CheckContext context)
        {
            Check.Group("PlayerRanged (phase G step G-b5: bow, crossbow and sling in the core)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession before = Session;

            try
            {
                RangedAim(now);

                if (context.Data != null && context.Data.Session.World.Levels != null)
                    RangedGame("uw1", new DataImport(context.DataPath, null, null, UWGameProfiles.Uw1), UWGame.Uw1, now);

                if (context.Uw2DataPath != null)
                    RangedGame("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2, now);
                else
                    Check.Pass("player ranged: uw2", "no second game here: skipped");

                ComparePins(context, "player-ranged.txt", "player ranged", now, key => key.Substring(0, 3));
            }
            finally
            {
                Session = before;
            }
        }

        private static void RangedAim(SortedDictionary<string, string> now)
        {
            int cx = UWPlayerRangedRules.ViewCentreX;
            int cy = UWPlayerRangedRules.ViewCentreY;

            UWPlayerRangedRules.AimFromPointer(cx, cy, cx, cy, 0x4000, 0, out int h1, out int p1);
            // 13 to the left: 1 + (-13 * 5) / 13 = -4; 12 down: -12 / 6 = -2; the view 0xC00 up is 4.
            UWPlayerRangedRules.AimFromPointer(cx - 13, cy - 12, cx, cy, 0x0080, 0xC00, out int h2, out int p2);
            // idiv truncates towards zero: 1 + (7 * 5) / 13 = 3, 5 / 6 = 0; the field clamps 0x7000 / 0x300 = 37 to 15.
            UWPlayerRangedRules.AimFromPointer(cx + 7, cy + 5, cx, cy, 0xFF00, 0x7000, out int h3, out int p3);
            // -0x1000 / 0x300 = -5 (towards zero), -40 / 6 = -6.
            UWPlayerRangedRules.AimFromPointer(cx, cy - 40, cx, cy, 0, -0x1000, out int h4, out int p4);

            Check.Str("player ranged: the classic aim (centre, left and down, wrap and clamp, both truncations)",
                h1 + "/" + p1 + " " + h2 + "/" + p2 + " " + h3 + "/" + p3 + " " + h4 + "/" + p4,
                0x41 + "/0 " + 0xFC + "/2 " + 2 + "/15 " + 1 + "/-11");

            System.Text.StringBuilder sweep = new System.Text.StringBuilder();

            for (int x = 0; x <= 0xAC; x += 9)
            {
                for (int y = 0; y <= 0x71; y += 7)
                {
                    foreach (int pitch in new[] { -0x1000, -0x400, 0, 0x300, 0xC00 })
                    {
                        UWPlayerRangedRules.AimFromPointer(x, y, cx, cy, 0x2345, pitch, out int h, out int p);
                        sweep.Append(h).Append(',').Append(p).Append(';');
                    }
                }
            }

            now["all aim sweep"] = BlastDigest(sweep.ToString());
        }

        private void RangedGame(string gameName, DataImport data, UWGame game, SortedDictionary<string, string> now)
        {
            string name = "player ranged: " + gameName + " ";

            // The launcher table of the projectile range.
            List<string> table = new List<string>();
            int bow = -1;

            for (int id = UWObjectMechanics.FirstAmmunitionObjectId; id <= UWObjectMechanics.FirstAmmunitionObjectId + 0xF; id++)
            {
                if (!data.Session.PlayerRangedRules.TryGetAmmunitionId(id, out int ammunition))
                    continue;

                table.Add("0x" + id.ToString("X") + ">0x" + ammunition.ToString("X"));

                if (ammunition == UWObjectMechanics.FirstAmmunitionObjectId + 2 && bow < 0)
                    bow = id;
            }

            now[gameName + " launchers"] = string.Join(" ", table);
            Check.Bool(name + "has a bow (a launcher of arrows): " + string.Join(" ", table), bow >= 0, true);

            if (bow < 0)
                return;

            int arrow = UWObjectMechanics.FirstAmmunitionObjectId + 2;
            UWLevel level = data.Session.World.Levels[game == UWGame.Uw2 ? UWGameProfileUw2.NewGameLevel - 1 : 0];

            // An open square with a solid one north of it: north for the shot, south against the wall for no room.
            int openX = -1;
            int openY = -1;

            for (int at = UWWorldScale.TilesPerAxis; at < UWWorldScale.TilesPerAxis * (UWWorldScale.TilesPerAxis - 2) && openX < 0; at++)
            {
                int x = at % UWWorldScale.TilesPerAxis;
                int y = at / UWWorldScale.TilesPerAxis;
                UWTile here = level.GetTile(x, y);
                UWTile south = level.GetTile(x, y - 1);
                UWTile farSouth = level.GetTile(x, y - 2);
                UWTile north = level.GetTile(x, y + 1);

                if (here != null && south != null && farSouth != null && north != null && here.TileType == UWTile.TileTypeEnum.open
                    && south.TileType == UWTile.TileTypeEnum.open && farSouth.TileType == UWTile.TileTypeEnum.open
                    && north.TileType == UWTile.TileTypeEnum.solid && here.FloorHeight == south.FloorHeight
                    && south.FloorHeight == farSouth.FloorHeight)
                {
                    openX = x;
                    openY = y;
                }
            }

            Check.Bool(name + "has an open square against a wall to its north at " + openX + "/" + openY, openX >= 0, true);

            if (openX < 0)
                return;

            const int Skill = 6;
            const int Life = 0x21;

            MissileFixture fixture = BuildMissileFixture(data, level, game);
            UWPlayerMotion motion = new UWPlayerMotion(fixture, data.GameData.CommonObjectProperties);
            UWPlayerVitals vitals = new UWPlayerVitals(null, Session);
            UWInventoryModel inventory = new UWInventoryModel(() => data, () => level, Session);
            List<string> log = new List<string>();
            LoggingPresentation show = new LoggingPresentation(log);
            UWObject arrows = new UWObject((ushort)arrow) { Quality = Life, HasQuantity = true, Quantity = 3 };

            motion.PlaceInTile(openX, openY);
            fixture.Session.PlayerState.TakeMotion(motion);
            vitals.Skills.SetSkillByNumber((int)UWSkill.Missile + UWPlayerSkills.FirstNamedSkillNumber, Skill);

            // No launcher in hand: no shot, the caller strikes; the start is free.
            inventory.EquipSlots[(int)inventory.MainHandSlot] = new UWObject(0x00);

            bool none = Session.PlayerRangedRules.Shoot(inventory, vitals, fixture.Missiles, show, show, RangedAimAt(0x80, 0));

            Check.Str(name + "without a launcher: no shot, the start free, nothing said",
                none + " " + Session.PlayerRangedRules.CheckAmmunitionToBegin(inventory, show) + " " + log.Count, "False True 0");

            // The bow without arrows: the line at the start and at the release, no flight.
            inventory.EquipSlots[(int)inventory.MainHandSlot] = new UWObject((ushort)bow);

            bool begins = Session.PlayerRangedRules.CheckAmmunitionToBegin(inventory, show);
            bool empty = Session.PlayerRangedRules.Shoot(inventory, vitals, fixture.Missiles, show, show, RangedAimAt(0x80, 0));
            string noArrows = data.GameData.Texts.Items.NoAmmunition(arrow);

            Check.Str(name + "the bow without arrows: no start, the release says it too and fires nothing",
                begins + " " + empty + " " + string.Join("; ", log) + " | " + fixture.MobileWorld.FlightCount,
                "False True message " + noArrows + "; message " + noArrows + " | 0");

            // The shot north, away from the wall? North is the wall: the shot goes south (heading 0x80).
            log.Clear();
            inventory.TryAddToBackpack(arrows);

            UWSpot feet = UWMissileWorld.FeetOf(motion);
            bool shot = Session.PlayerRangedRules.Shoot(inventory, vitals, fixture.Missiles, show, show, RangedAimAt(0x80, 2));
            UWFlight flight = null;

            // FlightAt takes the record's transient index; the record is the level's one thing in flight.
            if (fixture.MobileWorld.FlightCount == 1 && level.InFlight.Count > 0)
                flight = fixture.MobileWorld.FlightAt(level.InFlight[level.InFlight.Count - 1].Index);
            int speed = data.GameData.ObjectProperties.GetRangedSpeed(arrow);

            MissileFixture other = BuildMissileFixture(data, level, game);
            UWFlight expected = other.Missiles.LaunchFromPlayer(null, arrow, feet, 0, 0x80, 2, speed,
                Session.PlayerAttack.GetMissileBaseDamage(arrow, Skill), UWDamageTypes.Missile, -1, Life,
                other.Session.Game.Combat.ShotSound(bow));

            Session = fixture.Session;

            bool same = flight != null && expected != null && flight.Record.TileX == expected.Record.TileX
                && flight.Record.TileY == expected.Record.TileY && flight.Record.FineX == expected.Record.FineX
                && flight.Record.FineY == expected.Record.FineY && flight.Record.FineZ == expected.Record.FineZ
                && flight.Record.HeadingByte == expected.Record.HeadingByte && flight.BaseDamage == expected.BaseDamage
                && flight.DamageType == expected.DamageType && flight.Record.Hp == Life;
            bool twangs = fixture.Session.Game.Combat.Twangs(bow, true);

            Check.Bool(name + "the shot flies from the feet as LaunchFromPlayer, with the skill's base and the piece's life ("
                + RangedFlight(flight) + " against " + RangedFlight(expected) + ")", shot && same, true);
            Check.Int(name + "the skill reached the vitals", vitals.Skills.GetSkill(UWSkill.Missile), Skill);
            Check.Str(name + "the shot takes one piece and twangs",
                arrows.Quantity + " " + string.Join("; ", log), "2" + (twangs ? " sound " + UWSoundEffectId.BowTwang : " "));

            now[gameName + " shot"] = (flight != null ? "flight " + flight.Record.TileX + "," + flight.Record.TileY + " " + flight.Record.FineX
                + "/" + flight.Record.FineY + "/" + flight.Record.FineZ + " heading " + flight.Record.HeadingByte + " base " + flight.BaseDamage
                + " hp " + flight.Record.Hp : "no flight") + " | " + string.Join("; ", log);

            // No room: the player at the wall's foot facing it.
            MissileFixture wall = BuildMissileFixture(data, level, game);
            UWPlayerMotion atWall = new UWPlayerMotion(wall, data.GameData.CommonObjectProperties);

            atWall.PlaceInTile(openX, openY);
            atWall.Params.Y = (openY << 8) + 0xF0;
            wall.Session.PlayerState.TakeMotion(atWall);
            log.Clear();

            bool blocked = Session.PlayerRangedRules.Shoot(inventory, vitals, wall.Missiles, show, show, RangedAimAt(0x00, 0));
            IUWCombatVariant combat = wall.Session.Game.Combat;
            UWCombatFacts combatFacts = wall.Session.Game.Facts.Combat;
            string want = (combatFacts.NoRoomSound != UWAttackResolution.NoSound ? "sound " + combatFacts.NoRoomSound + "; " : "")
                + "general " + combatFacts.NoRoomToFireString + (combat.Twangs(bow, false) ? "; sound " + UWSoundEffectId.BowTwang : "");

            Check.Str(name + "facing the wall: no flight, the game's line and sound, the piece kept",
                blocked + " " + wall.MobileWorld.FlightCount + " " + arrows.Quantity + " | " + string.Join("; ", log), "True 0 2 | " + want);

            now[gameName + " no room"] = string.Join("; ", log);

            // The session player's aim: the motion core's yaw and the look's pitch.
            atWall.CameraYaw = 0x4000;
            wall.Session.PlayerState.Pitch.Take(0xC00);
            Session.PlayerRangedRules.AimOfSessionPlayer(UWPlayerRangedRules.ViewCentreX, UWPlayerRangedRules.ViewCentreY, UWPlayerRangedRules.ViewCentreX,
                UWPlayerRangedRules.ViewCentreY, out int heading, out int pitch);
            wall.Session.PlayerState.Pitch.Take(0);

            Check.Str(name + "the session player's aim takes the motion's yaw and the look's pitch", heading + "/" + pitch, 0x41 + "/4");
        }

        private static string RangedFlight(UWFlight flight)
        {
            return flight == null ? "none" : flight.Record.TileX + "," + flight.Record.TileY + " " + flight.Record.FineX + "/" + flight.Record.FineY
                + "/" + flight.Record.FineZ + " h" + flight.Record.HeadingByte + " b" + flight.BaseDamage + " t" + flight.DamageType + " hp"
                + flight.Record.Hp;
        }

        /// <summary>A fixed aim, as the modern scheme's ray or the classic pointer would hand it.</summary>
        private static UWMissileAimer RangedAimAt(int heading, int pitch)
        {
            return (int speedByte, out int outHeading, out int outPitch) =>
            {
                outHeading = heading;
                outPitch = pitch;
            };
        }
    }
}
