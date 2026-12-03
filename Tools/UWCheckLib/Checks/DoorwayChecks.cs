using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public static partial class SelfChecks
    {
        /// <summary>
        /// THE PLAYER IN A CLOSING DOOR'S WAY, THE CORE'S ALONE (cleanup plan 2, phase D2 step W11a, a fix on main 2026-12-02):
        /// check_door asks can_place with the closed door at its own spot (UWMobileWorld.ClosedDoorBlocked, UnderworldExhumed
        /// uw1 obj/EFFECT.C:441), and the player is one of the bodies it meets. Every door of every level of both games with
        /// the player put from eight eighths before to eight behind the door's eighth along its facing, on the floor there -
        /// pinned in Pins/doorway.txt; and the rule the user watched in the original on 2026-12-02 (level 1, the door on
        /// 21/15 at the west edge of its tile): the door shuts with the player at fine 192 of its tile, six eighths from it,
        /// and not with the player on its own spot. Re-record with --only Doorway --record when a change is meant.
        /// </summary>
        private static void fCheckDoorway(CheckContext pOContext)
        {
            Check.Group("Doorway (check_door with the player before and behind every door pinned; the original's test at 21/15)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (pOContext.Data != null && pOContext.Data.Levels != null)
                {
                    fDoorwayOf("uw1", pOContext.Data, UWGame.Uw1, lONow);
                    fDoorwayRule(pOContext.Data);
                }

                if (pOContext.Uw2DataPath != null)
                    fDoorwayOf("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2, lONow);
                else
                    Check.Pass("doorway: uw2", "no second game here: skipped");

                fComparePins(pOContext, "doorway.txt", "doorway", lONow, lsKey => lsKey.Substring(0, 3));
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>How far before and behind the door's eighth the player is put, in eighths.</summary>
        private const int DoorwaySpan = 8;

        /// <summary>The player piAlong eighths along the door's facing from the door's eighth (negative: behind it), on the
        /// floor there: b the door is blocked, f it fits, # the spot is in rock.</summary>
        private static char fDoorwayAt(MobileFixture pOFixture, UWLevel pOLevel, UWObject pODoor, int piAlong)
        {
            int liX8 = (pODoor.TileX << 3) + pODoor.XPos;
            int liY8 = (pODoor.TileY << 3) + pODoor.YPos;
            int liFacing = (pODoor.Heading & 7) << 5;

            if (piAlong > 0)
                UWAreaSpellRules.MoveAlong(ref liX8, ref liY8, liFacing, piAlong);
            else if (piAlong < 0)
                UWAreaSpellRules.MoveAlong(ref liX8, ref liY8, (liFacing + 0x80) & 0xFF, -piAlong);

            UWTile lOTile = pOLevel.GetTile(liX8 >> 3, liY8 >> 3);

            if (lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid)
                return '#';

            pOFixture.HasPlayer = true;
            pOFixture.PlayerX8 = liX8;
            pOFixture.PlayerY8 = liY8;
            pOFixture.PlayerZ = fFloorZ(lOTile);

            bool lbBlocked = pOFixture.Mobile.ClosedDoorBlocked(pODoor);

            pOFixture.HasPlayer = false;

            return lbBlocked ? 'b' : 'f';
        }

        private static void fDoorwayOf(string psGame, DataImport pOData, UWGame peGame, SortedDictionary<string, string> pONow)
        {
            int liDoors = 0;
            int liOnSpotFree = 0;
            int liFarBlocked = 0;
            Dictionary<int, int> lOReach = new Dictionary<int, int>();

            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                if (lOLevel == null)
                    continue;

                MobileFixture lOFixture = fMobileFixture(pOData, lOLevel, peGame);
                StringBuilder lOText = new StringBuilder();
                int liLevelDoors = 0;

                lOFixture.HasPlayer = false;

                for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
                {
                    for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                    {
                        UWTile lOTile = lOLevel.GetTile(liX, liY);

                        if (lOTile == null || lOTile.ObjectsInTile == null)
                            continue;

                        foreach (UWObject lODoor in lOTile.ObjectsInTile)
                        {
                            if (lODoor == null || lODoor.ID < 0x140 || lODoor.ID > 0x14F)
                                continue;

                            liLevelDoors++;
                            lOText.Append(liX).Append('/').Append(liY).Append('h').Append(lODoor.Heading & 7).Append(':');

                            // Something of the level stands in it already: the player changes nothing.
                            if (lOFixture.Mobile.ClosedDoorBlocked(lODoor))
                            {
                                lOText.Append("B;");
                                continue;
                            }

                            int liReach = 0;

                            for (int liAlong = -DoorwaySpan; liAlong <= DoorwaySpan; liAlong++)
                            {
                                char lcAt = fDoorwayAt(lOFixture, lOLevel, lODoor, liAlong);

                                lOText.Append(lcAt);

                                if (lcAt == 'b' && Math.Abs(liAlong) > liReach)
                                    liReach = Math.Abs(liAlong);

                                if (liAlong == 0 && lcAt == 'f')
                                    liOnSpotFree++;

                                if (Math.Abs(liAlong) == DoorwaySpan && lcAt == 'b')
                                    liFarBlocked++;
                            }

                            lOReach[liReach] = lOReach.TryGetValue(liReach, out int liCount) ? liCount + 1 : 1;
                            lOText.Append(';');
                        }
                    }
                }

                liDoors += liLevelDoors;

                pONow[string.Format("{0} level {1:00}", psGame, liLevel + 1)] = string.Format("{0} doors, {1}", liLevelDoors,
                    fGoldenHash(lOText.ToString()));
            }

            StringBuilder lOSummary = new StringBuilder();
            List<int> lOKeys = new List<int>(lOReach.Keys);

            lOKeys.Sort();

            foreach (int liKey in lOKeys)
                lOSummary.Append(' ').Append(liKey).Append(":").Append(lOReach[liKey]);

            Check.Pass("doorway: " + psGame, liDoors + " doors; the farthest eighth the player blocks from, by doors:" + lOSummary);
            fWallThat(liFarBlocked == 0, "doorway: " + psGame + ": the player a tile away blocks no door", liFarBlocked + " did");
            Check.Pass("doorway: " + psGame + ": doors the player on their own spot does not block (their floor apart)",
                liOnSpotFree.ToString());
        }

        /// <summary>The user's test in the original (SAVE3, 2026-12-02): level 1, the door on 21/15 (fine 0/4, heading 2),
        /// opened, the player at fine 192/128 of its tile - it shuts; and it must not shut on the player on its own spot.</summary>
        private static void fDoorwayRule(DataImport pOData)
        {
            const int DoorTileX = 21;
            const int DoorTileY = 15;

            UWLevel lOLevel = pOData.Levels[0];
            UWTile lOTile = lOLevel.GetTile(DoorTileX, DoorTileY);
            UWObject lODoor = null;

            if (lOTile != null && lOTile.ObjectsInTile != null)
                foreach (UWObject lOObject in lOTile.ObjectsInTile)
                    if (lOObject != null && lOObject.ID >= 0x140 && lOObject.ID <= 0x14F)
                        lODoor = lOObject;

            if (lODoor == null)
            {
                fWallThat(false, "doorway: the door on level 1, 21/15", "not found");
                return;
            }

            MobileFixture lOFixture = fMobileFixture(pOData, lOLevel, UWGame.Uw1);
            string lsDoor = string.Format("fine {0}/{1}, heading {2}", lODoor.XPos, lODoor.YPos, lODoor.Heading & 7);

            lOFixture.HasPlayer = true;
            lOFixture.PlayerX8 = (DoorTileX << 3) + 6;
            lOFixture.PlayerY8 = (DoorTileY << 3) + 4;
            lOFixture.PlayerZ = fFloorZ(lOTile);

            fWallThat(!lOFixture.Mobile.ClosedDoorBlocked(lODoor),
                "doorway: level 1, 21/15 shuts with the player at fine 192 of its tile, as in the original", lsDoor);

            lOFixture.PlayerX8 = (DoorTileX << 3) + lODoor.XPos;
            lOFixture.PlayerY8 = (DoorTileY << 3) + lODoor.YPos;

            fWallThat(lOFixture.Mobile.ClosedDoorBlocked(lODoor), "doorway: level 1, 21/15 does not shut on the player on its own spot",
                lsDoor);

            lOFixture.HasPlayer = false;
        }
    }
}
