using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>A small thing and a container for the sweep: a coin and a sack.</summary>
        private static readonly int[] s_dropFitItems = { 0xA0, UWObjectIds.FirstContainer };

        /// <summary>
        /// THE PLAYER'S DROP, THE CORE'S:
        /// ReturnObject's two can_place tests (UWMobileWorld.FindDropSpot, UnderworldExhumed uw1 combat/MISSILE.C:169-232). A
        /// sweep on every level of both games - from the centre of every open tile at its floor, eight headings, a coin and
        /// a sack - pinned in Pins/drop-fit.txt; and the rule on the first game: along an open corridor the thing lands
        /// exactly dist + 3 eighths ahead on the floor, against a wall it does not fit, onto a bridge it rests on the
        /// planks, onto a solid thing with a height it does not fit. Re-record with --only DropFit --record when a change
        /// is meant.
        /// </summary>
        private void CheckDropFit(CheckContext context)
        {
            Check.Group("Drop fit (ReturnObject's can_place on every level pinned; corridor, wall, bridge, things in the way)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession before = Session;

            try
            {
                if (context.Data != null && context.Data.Session.World.Levels != null)
                {
                    DropFitOf("uw1", context.Data, UWGame.Uw1, now);
                    DropFitRule(context.Data);
                }

                if (context.Uw2DataPath != null)
                    DropFitOf("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2, now);
                else
                    Check.Pass("drop fit: uw2", "no second game here: skipped");

                ComparePins(context, "drop-fit.txt", "drop fit", now, key => key.Substring(0, 3));
            }
            finally
            {
                Session = before;
            }
        }

        private static int DropRadius(DataImport data, int itemId)
        {
            return data.GameData.CommonObjectProperties != null && data.GameData.CommonObjectProperties.TryGet(itemId, out UWCommonObjectProperties.Entry entry)
                ? entry.Radius
                : 0;
        }

        private void DropFitOf(string gameLabel, DataImport data, UWGame game, SortedDictionary<string, string> now)
        {
            int drops = 0;
            int fits = 0;
            int rests = 0;
            int playerRadius = DropRadius(data, UWObjectMechanics.AdventurerObjectId);

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null)
                    continue;

                MobileFixture fixture = MakeMobileFixture(data, level, game);
                UWMobileWorld mobile = fixture.Mobile;
                StringBuilder text = new StringBuilder();
                int levelDrops = 0;
                int levelFits = 0;
                int levelRests = 0;

                for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
                {
                    for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                    {
                        UWTile tile = level.GetTile(x, y);

                        if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                            continue;

                        int z = FloorZ(tile);

                        foreach (int item in s_dropFitItems)
                        {
                            int itemRadius = DropRadius(data, item);

                            for (int heading = 0; heading < 0x100; heading += 0x20)
                            {
                                bool fitsHere = mobile.FindDropSpot(item, playerRadius, itemRadius, (x << 3) + 4,
                                    (y << 3) + 4, z, heading, out int sx, out int sy, out int rest);

                                levelDrops++;

                                if (fitsHere)
                                {
                                    levelFits++;

                                    if (rest >= 0)
                                        levelRests++;

                                    text.Append(sx).Append(',').Append(sy).Append(',').Append(rest).Append(';');
                                }
                                else
                                {
                                    text.Append('-');
                                }
                            }
                        }
                    }
                }

                drops += levelDrops;
                fits += levelFits;
                rests += levelRests;

                now[string.Format("{0} level {1:00}", gameLabel, levelIndex + 1)] = string.Format("{0} drops, {1} fit, {2} rest on a thing, {3}",
                    levelDrops, levelFits, levelRests, GoldenHash(text.ToString()));
            }

            Check.Pass("drop fit: " + gameLabel, drops + " drops swept, " + fits + " fit, " + rests + " rest on a thing");
        }

        /// <summary>The rule on the first game: heading east and west move_along moves exactly the distance on x.</summary>
        private void DropFitRule(DataImport data)
        {
            const int Coin = 0xA0;
            const int East = 0x40;
            const int West = 0xC0;

            int playerRadius = DropRadius(data, UWObjectMechanics.AdventurerObjectId);
            int coinRadius = DropRadius(data, Coin);
            int distance = playerRadius + coinRadius + 1;
            int ahead = distance + UWMobileWorld.DropFurther;

            DropFitCorridor(data, playerRadius, coinRadius, ahead, Coin, East, West);

            // Onto a bridge from dist + 3 eighths west of it, at its top: it rests on the planks. Onto a solid thing with a
            // height at the floor, from as far west of it: no space.
            int bridges = 0;
            int onPlanks = 0;
            int blockers = 0;
            int refused = 0;
            string bridgeWrong = null;
            string blockerWrong = null;

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null)
                    continue;

                MobileFixture fixture = null;

                for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
                {
                    for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                    {
                        UWTile tile = level.GetTile(x, y);

                        if (tile == null || tile.ObjectsInTile == null || tile.TileType != UWTile.TileTypeEnum.open)
                            continue;

                        foreach (UWObject obj in tile.ObjectsInTile)
                        {
                            if (obj == null || obj.IsHidden
                                || !data.GameData.CommonObjectProperties.TryGet(obj.ID, out UWCommonObjectProperties.Entry entry))
                                continue;

                            int ox = (x << 3) + obj.XPos;
                            int oy = (y << 3) + obj.YPos;
                            bool bridge = obj.ID == UWObjectIds.Bridge;
                            bool blocker = !bridge && entry.Height > 0 && entry.IsSolid && obj.ZPos == FloorZ(tile);

                            if (!bridge && !blocker)
                                continue;

                            if (fixture == null)
                                fixture = MakeMobileFixture(data, level, UWGame.Uw1);

                            int top = (obj.ZPos + entry.Height + (entry.Height == 0 ? 1 : 0)) & 0xFF;
                            int z = bridge ? top : obj.ZPos;

                            bool fits = fixture.Mobile.FindDropSpot(Coin, playerRadius, coinRadius, ox - ahead, oy, z, East,
                                out int sx, out int sy, out int rest);

                            string where = string.Format("level {0}, {1}/{2} eighth {3},{4}", levelIndex + 1, x, y, obj.XPos,
                                obj.YPos);

                            if (bridge)
                            {
                                bridges++;

                                if (fits && sx == ox && sy == oy && rest == top)
                                    onPlanks++;
                                else if (bridgeWrong == null)
                                    bridgeWrong = string.Format("{5} bridge {0}: rest {1}, top {2}, spot {3},{4}", where, rest, top, sx, sy,
                                        fits ? "fits, but" : "no space at the");
                            }
                            else
                            {
                                blockers++;

                                if (!fits)
                                    refused++;
                                else if (blockerWrong == null)
                                    blockerWrong = string.Format("0x{0:X3} {1}: fits at {2},{3}", obj.ID, where, sx, sy);
                            }
                        }
                    }
                }
            }

            // Not every bridge can be reached so: a wall or another bridge's end may lie on the way.
            WallThat(onPlanks > 0, "drop fit: a thing put onto a bridge rests on its planks",
                string.Format("{0} of {1} bridges, first other: {2}", onPlanks, bridges, bridgeWrong ?? "none"));

            WallThat(blockers > 0 && refused == blockers, "drop fit: onto a solid thing with a height there is no space",
                string.Format("{0} of {1} refused{2}", refused, blockers, blockerWrong != null ? ", " + blockerWrong : string.Empty));
        }

        /// <summary>A flat open tile of the first level, a solid tile east of it, two flat open tiles west, no objects.</summary>
        private void DropFitCorridor(DataImport data, int playerRadius, int coinRadius, int ahead, int coin, int east,
            int west)
        {
            UWLevel level = data.Session.World.Levels[0];
            MobileFixture fixture = MakeMobileFixture(data, level, UWGame.Uw1);

            for (int y = 1; y < UWWorldScale.TilesPerAxis - 1; y++)
            {
                for (int x = 2; x < UWWorldScale.TilesPerAxis - 1; x++)
                {
                    UWTile tile = level.GetTile(x, y);
                    UWTile eastTile = level.GetTile(x + 1, y);
                    UWTile westTile = level.GetTile(x - 1, y);
                    UWTile farWest = level.GetTile(x - 2, y);

                    if (tile == null || eastTile == null || westTile == null || farWest == null
                        || tile.TileType != UWTile.TileTypeEnum.open || eastTile.TileType != UWTile.TileTypeEnum.solid
                        || westTile.TileType != UWTile.TileTypeEnum.open || farWest.TileType != UWTile.TileTypeEnum.open
                        || westTile.FloorHeight != tile.FloorHeight || farWest.FloorHeight != tile.FloorHeight
                        || HasLevelObjects(tile) || HasLevelObjects(westTile) || HasLevelObjects(farWest))
                        continue;

                    int z = FloorZ(tile);
                    int x8 = (x << 3) + 4;
                    int y8 = (y << 3) + 4;
                    string where = string.Format("level 1, {0}/{1}", x, y);

                    bool westFits = fixture.Mobile.FindDropSpot(coin, playerRadius, coinRadius, x8, y8, z, west,
                        out int sx, out int sy, out int rest);

                    WallThat(westFits && sx == x8 - ahead && sy == y8 && rest == -1,
                        "drop fit: along the open tiles the thing lands dist + 3 eighths ahead, on the floor (" + where + ")",
                        string.Format("fits {0} at {1},{2} rest {3}, expected x {4}", westFits, sx, sy, rest, x8 - ahead));

                    bool eastFits = fixture.Mobile.FindDropSpot(coin, playerRadius, coinRadius, x8, y8, z, east,
                        out sx, out sy, out rest);

                    WallThat(!eastFits, "drop fit: towards the wall there is no space (" + where + ")",
                        string.Format("fits {0} at {1},{2}", eastFits, sx, sy));

                    return;
                }
            }

            WallThat(false, "drop fit: a flat open tile with a wall to its east on level 1", "none found");
        }
    }
}
