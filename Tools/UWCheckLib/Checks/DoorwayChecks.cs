using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE PLAYER IN A CLOSING DOOR'S WAY, THE CORE'S ALONE:
        /// check_door asks can_place with the closed door at its own spot (UWMobileWorld.ClosedDoorBlocked, UnderworldExhumed
        /// uw1 obj/EFFECT.C:441), and the player is one of the bodies it meets. Every door of every level of both games with
        /// the player put from eight eighths before to eight behind the door's eighth along its facing, on the floor there -
        /// pinned in Pins/doorway.txt; and the rule seen in the original (level 1, the door on
        /// 21/15 at the west edge of its tile): the door shuts with the player at fine 192 of its tile, six eighths from it,
        /// and not with the player on its own spot. Re-record with --only Doorway --record when a change is meant.
        /// </summary>
        private void CheckDoorway(CheckContext context)
        {
            Check.Group("Doorway (check_door with the player before and behind every door pinned; the original's test at 21/15)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession before = Session;

            try
            {
                if (context.Data != null && context.Data.Session.World.Levels != null)
                {
                    DoorwayOf("uw1", context.Data, UWGame.Uw1, now);
                    DoorwayRule(context.Data);
                }

                if (context.Uw2DataPath != null)
                    DoorwayOf("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2, now);
                else
                    Check.Pass("doorway: uw2", "no second game here: skipped");

                ComparePins(context, "doorway.txt", "doorway", now, key => key.Substring(0, 3));
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>How far before and behind the door's eighth the player is put, in eighths.</summary>
        private const int DoorwaySpan = 8;

        /// <summary>The player along eighths along the door's facing from the door's eighth (negative: behind it), on the
        /// floor there: b the door is blocked, f it fits, # the spot is in rock.</summary>
        private static char DoorwayAt(MobileFixture fixture, UWLevel level, UWObject door, int along)
        {
            int x8 = (door.TileX << 3) + door.XPos;
            int y8 = (door.TileY << 3) + door.YPos;
            int facing = (door.Heading & 7) << 5;

            if (along > 0)
                UWAreaSpellRules.MoveAlong(ref x8, ref y8, facing, along);
            else if (along < 0)
                UWAreaSpellRules.MoveAlong(ref x8, ref y8, (facing + 0x80) & 0xFF, -along);

            UWTile tile = level.GetTile(x8 >> 3, y8 >> 3);

            if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                return '#';

            fixture.HasPlayer = true;
            fixture.PlayerX8 = x8;
            fixture.PlayerY8 = y8;
            fixture.PlayerZ = FloorZ(tile);

            bool blocked = fixture.Mobile.ClosedDoorBlocked(door);

            fixture.HasPlayer = false;

            return blocked ? 'b' : 'f';
        }

        private void DoorwayOf(string gameName, DataImport data, UWGame game, SortedDictionary<string, string> now)
        {
            int doors = 0;
            int onSpotFree = 0;
            int farBlocked = 0;
            Dictionary<int, int> reachCounts = new Dictionary<int, int>();

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null)
                    continue;

                MobileFixture fixture = MakeMobileFixture(data, level, game);
                StringBuilder text = new StringBuilder();
                int levelDoors = 0;

                fixture.HasPlayer = false;

                for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
                {
                    for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                    {
                        UWTile tile = level.GetTile(x, y);

                        if (tile == null || tile.ObjectsInTile == null)
                            continue;

                        foreach (UWObject door in tile.ObjectsInTile)
                        {
                            if (door == null || door.ID < 0x140 || door.ID > 0x14F)
                                continue;

                            levelDoors++;
                            text.Append(x).Append('/').Append(y).Append('h').Append(door.Heading & 7).Append(':');

                            // Something of the level stands in it already: the player changes nothing.
                            if (fixture.Mobile.ClosedDoorBlocked(door))
                            {
                                text.Append("B;");
                                continue;
                            }

                            int reach = 0;

                            for (int along = -DoorwaySpan; along <= DoorwaySpan; along++)
                            {
                                char at = DoorwayAt(fixture, level, door, along);

                                text.Append(at);

                                if (at == 'b' && Math.Abs(along) > reach)
                                    reach = Math.Abs(along);

                                if (along == 0 && at == 'f')
                                    onSpotFree++;

                                if (Math.Abs(along) == DoorwaySpan && at == 'b')
                                    farBlocked++;
                            }

                            reachCounts[reach] = reachCounts.TryGetValue(reach, out int count) ? count + 1 : 1;
                            text.Append(';');
                        }
                    }
                }

                doors += levelDoors;

                now[string.Format("{0} level {1:00}", gameName, levelIndex + 1)] = string.Format("{0} doors, {1}", levelDoors,
                    GoldenHash(text.ToString()));
            }

            StringBuilder summary = new StringBuilder();
            List<int> keys = new List<int>(reachCounts.Keys);

            keys.Sort();

            foreach (int key in keys)
                summary.Append(' ').Append(key).Append(":").Append(reachCounts[key]);

            Check.Pass("doorway: " + gameName, doors + " doors; the farthest eighth the player blocks from, by doors:" + summary);
            WallThat(farBlocked == 0, "doorway: " + gameName + ": the player a tile away blocks no door", farBlocked + " did");
            Check.Pass("doorway: " + gameName + ": doors the player on their own spot does not block (their floor apart)",
                onSpotFree.ToString());
        }

        /// <summary>The rule seen in the original (SAVE3): level 1, the door on 21/15 (fine 0/4, heading 2),
        /// opened, the player at fine 192/128 of its tile - it shuts; and it must not shut on the player on its own spot.</summary>
        private void DoorwayRule(DataImport data)
        {
            const int DoorTileX = 21;
            const int DoorTileY = 15;

            UWLevel level = data.Session.World.Levels[0];
            UWTile tile = level.GetTile(DoorTileX, DoorTileY);
            UWObject door = null;

            if (tile != null && tile.ObjectsInTile != null)
                foreach (UWObject obj in tile.ObjectsInTile)
                    if (obj != null && obj.ID >= 0x140 && obj.ID <= 0x14F)
                        door = obj;

            if (door == null)
            {
                WallThat(false, "doorway: the door on level 1, 21/15", "not found");
                return;
            }

            MobileFixture fixture = MakeMobileFixture(data, level, UWGame.Uw1);
            string doorText = string.Format("fine {0}/{1}, heading {2}", door.XPos, door.YPos, door.Heading & 7);

            fixture.HasPlayer = true;
            fixture.PlayerX8 = (DoorTileX << 3) + 6;
            fixture.PlayerY8 = (DoorTileY << 3) + 4;
            fixture.PlayerZ = FloorZ(tile);

            WallThat(!fixture.Mobile.ClosedDoorBlocked(door),
                "doorway: level 1, 21/15 shuts with the player at fine 192 of its tile, as in the original", doorText);

            fixture.PlayerX8 = (DoorTileX << 3) + door.XPos;
            fixture.PlayerY8 = (DoorTileY << 3) + door.YPos;

            WallThat(fixture.Mobile.ClosedDoorBlocked(door), "doorway: level 1, 21/15 does not shut on the player on its own spot",
                doorText);

            fixture.HasPlayer = false;
        }
    }
}
