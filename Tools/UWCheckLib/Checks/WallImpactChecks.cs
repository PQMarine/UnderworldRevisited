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
        /// THE BLOW'S WALL SPARK, THE CORE'S: resolve_attack's terrain test on the blow's probe and
        /// find_wall_coll's walk (UWPlayerAttack.FindWallCollision,
        /// UnderworldExhumed uw1 combat/COMBAT.C:186-272). A sweep on every level of both games - from the centre of every
        /// open tile, eight headings, weapon sizes 1 and 2, the low swing - pinned in Pins/wall-impact.txt; and the rule on
        /// the first level of the first game: facing a solid tile east of a flat open tile from its centre, the spark sits
        /// in the last eighth before the wall at z + 8, the probe's terrain test alone decides whether a walk happens, and a
        /// walk along the open corridor makes none. Re-record with --only WallImpact --record when a change is meant.
        /// </summary>
        private void CheckWallImpact(CheckContext context)
        {
            Check.Group("Wall impact (resolve_attack's terrain test and find_wall_coll on every level pinned; the spark's eighth)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession before = Session;

            try
            {
                if (context.Data != null && context.Data.Session.World.Levels != null)
                {
                    WallImpactOf("uw1", context.Data, UWGame.Uw1, now);
                    WallImpactRule(context.Data);
                }

                if (context.Uw2DataPath != null)
                    WallImpactOf("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2, now);
                else
                    Check.Pass("wall impact: uw2", "no second game here: skipped");

                ComparePins(context, "wall-impact.txt", "wall impact", now, key => key.Substring(0, 3));
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>The blow from an eighth with the player's probe as the core builds it (UWPlayerStrikeRules.ProbeAt, the
        /// low swing, level; hand-built here): its centre moved weapon size + 3 along the heading,
        /// height (2 * size + 1) * 4.</summary>
        private bool WallImpactAt(UWMobileWorld mobile, int x8, int y8, int z, int size, int heading,
            out int sparkX8, out int sparkY8, out int sparkZ)
        {
            UWStrikeProbe probe = UWPlayerStrikeRules.ProbeAt(new UWTilePos(x8, y8), heading, z, size,
                UWPlayerStrikeRules.FallbackAvatarHeight, LowSwingNinth, 0);

            return Session.PlayerStrikeRules.FindWall(mobile, probe, out sparkX8, out sparkY8, out sparkZ);
        }

        /// <summary>A ninth of the bottom row: towhere / 3 is 0, the probe's bottom at the feet.</summary>
        private const int LowSwingNinth = 1;

        private static int FloorZ(UWTile tile)
        {
            return (int)(tile.FloorHeight / UWWorldScale.ZPosStep);
        }

        private void WallImpactOf(string gameName, DataImport data, UWGame game, SortedDictionary<string, string> now)
        {
            int blows = 0;
            int sparks = 0;

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null)
                    continue;

                MobileFixture fixture = MakeMobileFixture(data, level, game);
                UWMobileWorld mobile = fixture.Mobile;
                StringBuilder text = new StringBuilder();
                int levelBlows = 0;
                int levelSparks = 0;

                for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
                {
                    for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                    {
                        UWTile tile = level.GetTile(x, y);

                        if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                            continue;

                        int z = FloorZ(tile);

                        for (int size = 1; size <= 2; size++)
                        {
                            for (int heading = 0; heading < 0x100; heading += 0x20)
                            {
                                bool spark = WallImpactAt(mobile, (x << 3) + 4, (y << 3) + 4, z, size, heading,
                                    out int sx, out int sy, out int sz);

                                levelBlows++;

                                if (spark)
                                {
                                    levelSparks++;
                                    text.Append(sx).Append(',').Append(sy).Append(',').Append(sz).Append(';');
                                }
                                else
                                {
                                    text.Append('-');
                                }
                            }
                        }
                    }
                }

                blows += levelBlows;
                sparks += levelSparks;

                now[string.Format("{0} level {1:00}", gameName, levelIndex + 1)] = string.Format("{0} blows, {1} sparks, {2}",
                    levelBlows, levelSparks, GoldenHash(text.ToString()));
            }

            Check.Pass("wall impact: " + gameName, blows + " blows swept, " + sparks + " sparks");
        }

        /// <summary>The rule on a flat open tile of the first level with a solid tile to its east and a flat open tile of the
        /// same height to its west.</summary>
        private void WallImpactRule(DataImport data)
        {
            UWLevel level = data.Session.World.Levels[0];
            MobileFixture fixture = MakeMobileFixture(data, level, UWGame.Uw1);
            UWMobileWorld mobile = fixture.Mobile;

            for (int y = 1; y < UWWorldScale.TilesPerAxis - 1; y++)
            {
                for (int x = 2; x < UWWorldScale.TilesPerAxis - 1; x++)
                {
                    UWTile tile = level.GetTile(x, y);
                    UWTile east = level.GetTile(x + 1, y);
                    UWTile west = level.GetTile(x - 1, y);
                    UWTile farWest = level.GetTile(x - 2, y);

                    if (tile == null || east == null || west == null || farWest == null
                        || tile.TileType != UWTile.TileTypeEnum.open || east.TileType != UWTile.TileTypeEnum.solid
                        || west.TileType != UWTile.TileTypeEnum.open || farWest.TileType != UWTile.TileTypeEnum.open
                        || west.FloorHeight != tile.FloorHeight || farWest.FloorHeight != tile.FloorHeight
                        || HasLevelObjects(tile) || HasLevelObjects(west) || HasLevelObjects(farWest))
                        continue;

                    int z = FloorZ(tile);
                    int x8 = (x << 3) + 4;
                    int y8 = (y << 3) + 4;
                    string where = string.Format("level 1, {0}/{1}", x, y);

                    // East into the wall: steps at x 4, 5, 6, 7 of the tile; the box of radius 1 touches the solid tile at 7.
                    bool sparkEast = WallImpactAt(mobile, x8, y8, z, 1, 0x40, out int sx, out int sy, out int sz);

                    WallThat(sparkEast && sx == (x << 3) + 7 && sy == y8 && sz == z + UWPlayerAttack.WallSparkRaise,
                        "wall impact: the blow east at the wall sparks in the last eighth before it, z + 8 (" + where + ")",
                        string.Format("spark {0} at {1},{2},{3}", sparkEast, sx, sy, sz));

                    // West along two open tiles: the probe touches no wall, so no walk and no spark.
                    bool sparkWest = WallImpactAt(mobile, x8, y8, z, 1, 0xC0, out sx, out sy, out sz);

                    WallThat(!sparkWest, "wall impact: the blow west along the open tiles makes no spark (" + where + ")",
                        string.Format("spark at {0},{1},{2}", sx, sy, sz));

                    // From the tile's eighth 2 the probe (centre 4 eighths ahead at 6, radius 2) touches the wall at 8, but the
                    // walk (five tests, eighths 2 to 6, radius 1) reaches only 7: a wall met at the probe alone makes no spark.
                    bool sparkShort = WallImpactAt(mobile, (x << 3) + 2, y8, z, 1, 0x40, out sx, out sy, out sz);

                    WallThat(!sparkShort, "wall impact: a wall the walk does not reach makes no spark (" + where + ")",
                        string.Format("spark {0} at {1},{2},{3}", sparkShort, sx, sy, sz));

                    return;
                }
            }

            WallThat(false, "wall impact: a flat open tile with a wall to its east on level 1", "none found");
        }

        private static void WallThat(bool ok, string name, string detail)
        {
            if (ok)
                Check.Pass(name, detail);
            else
                Check.Fail(name, detail);
        }

        private static bool HasLevelObjects(UWTile tile)
        {
            return tile.ObjectsInTile != null && tile.ObjectsInTile.Count > 0;
        }
    }
}
