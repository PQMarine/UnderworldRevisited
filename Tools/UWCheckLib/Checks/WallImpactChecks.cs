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
        /// THE BLOW'S WALL SPARK, THE CORE'S (cleanup plan 2, phase D2 step W10a, a fix on main 2026-12-02 per user):
        /// resolve_attack's terrain test on the blow's probe and find_wall_coll's walk (UWPlayerAttack.FindWallCollision,
        /// UnderworldExhumed uw1 combat/COMBAT.C:186-272). A sweep on every level of both games - from the centre of every
        /// open tile, eight headings, weapon sizes 1 and 2, the low swing - pinned in Pins/wall-impact.txt; and the rule on
        /// the first level of the first game: facing a solid tile east of a flat open tile from its centre, the spark sits
        /// in the last eighth before the wall at z + 8, the probe's terrain test alone decides whether a walk happens, and a
        /// walk along the open corridor makes none. Re-record with --only WallImpact --record when a change is meant.
        /// </summary>
        private static void fCheckWallImpact(CheckContext pOContext)
        {
            Check.Group("Wall impact (resolve_attack's terrain test and find_wall_coll on every level pinned; the spark's eighth)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (pOContext.Data != null && pOContext.Data.Levels != null)
                {
                    fWallImpactOf("uw1", pOContext.Data, UWGame.Uw1, lONow);
                    fWallImpactRule(pOContext.Data);
                }

                if (pOContext.Uw2DataPath != null)
                    fWallImpactOf("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2, lONow);
                else
                    Check.Pass("wall impact: uw2", "no second game here: skipped");

                fComparePins(pOContext, "wall-impact.txt", "wall impact", lONow, lsKey => lsKey.Substring(0, 3));
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>The blow from an eighth with the player's probe as the core builds it (UWPlayerStrikeRules.ProbeAt, the
        /// low swing, level; hand-built here until phase G step G-b6): its centre moved weapon size + 3 along the heading,
        /// height (2 * size + 1) * 4.</summary>
        private static bool fWallImpactAt(UWMobileWorld pOMobile, int piX8, int piY8, int piZ, int piSize, int piHeading,
            out int piSparkX8, out int piSparkY8, out int piSparkZ)
        {
            UWStrikeProbe lOProbe = UWPlayerStrikeRules.ProbeAt(new UWTilePos(piX8, piY8), piHeading, piZ, piSize,
                UWPlayerStrikeRules.FallbackAvatarHeight, LowSwingNinth, 0);

            return UWPlayerStrikeRules.FindWall(pOMobile, lOProbe, out piSparkX8, out piSparkY8, out piSparkZ);
        }

        /// <summary>A ninth of the bottom row: towhere / 3 is 0, the probe's bottom at the feet.</summary>
        private const int LowSwingNinth = 1;

        private static int fFloorZ(UWTile pOTile)
        {
            return (int)(pOTile.FloorHeight / UWWorldScale.ZPosStep);
        }

        private static void fWallImpactOf(string psGame, DataImport pOData, UWGame peGame, SortedDictionary<string, string> pONow)
        {
            int liBlows = 0;
            int liSparks = 0;

            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                if (lOLevel == null)
                    continue;

                MobileFixture lOFixture = fMobileFixture(pOData, lOLevel, peGame);
                UWMobileWorld lOMobile = lOFixture.Mobile;
                StringBuilder lOText = new StringBuilder();
                int liLevelBlows = 0;
                int liLevelSparks = 0;

                for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
                {
                    for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                    {
                        UWTile lOTile = lOLevel.GetTile(liX, liY);

                        if (lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid)
                            continue;

                        int liZ = fFloorZ(lOTile);

                        for (int liSize = 1; liSize <= 2; liSize++)
                        {
                            for (int liHeading = 0; liHeading < 0x100; liHeading += 0x20)
                            {
                                bool lbSpark = fWallImpactAt(lOMobile, (liX << 3) + 4, (liY << 3) + 4, liZ, liSize, liHeading,
                                    out int liSx, out int liSy, out int liSz);

                                liLevelBlows++;

                                if (lbSpark)
                                {
                                    liLevelSparks++;
                                    lOText.Append(liSx).Append(',').Append(liSy).Append(',').Append(liSz).Append(';');
                                }
                                else
                                {
                                    lOText.Append('-');
                                }
                            }
                        }
                    }
                }

                liBlows += liLevelBlows;
                liSparks += liLevelSparks;

                pONow[string.Format("{0} level {1:00}", psGame, liLevel + 1)] = string.Format("{0} blows, {1} sparks, {2}",
                    liLevelBlows, liLevelSparks, fGoldenHash(lOText.ToString()));
            }

            Check.Pass("wall impact: " + psGame, liBlows + " blows swept, " + liSparks + " sparks");
        }

        /// <summary>The rule on a flat open tile of the first level with a solid tile to its east and a flat open tile of the
        /// same height to its west.</summary>
        private static void fWallImpactRule(DataImport pOData)
        {
            UWLevel lOLevel = pOData.Levels[0];
            MobileFixture lOFixture = fMobileFixture(pOData, lOLevel, UWGame.Uw1);
            UWMobileWorld lOMobile = lOFixture.Mobile;

            for (int liY = 1; liY < UWWorldScale.TilesPerAxis - 1; liY++)
            {
                for (int liX = 2; liX < UWWorldScale.TilesPerAxis - 1; liX++)
                {
                    UWTile lOTile = lOLevel.GetTile(liX, liY);
                    UWTile lOEast = lOLevel.GetTile(liX + 1, liY);
                    UWTile lOWest = lOLevel.GetTile(liX - 1, liY);
                    UWTile lOFarWest = lOLevel.GetTile(liX - 2, liY);

                    if (lOTile == null || lOEast == null || lOWest == null || lOFarWest == null
                        || lOTile.TileType != UWTile.TileTypeEnum.open || lOEast.TileType != UWTile.TileTypeEnum.solid
                        || lOWest.TileType != UWTile.TileTypeEnum.open || lOFarWest.TileType != UWTile.TileTypeEnum.open
                        || lOWest.FloorHeight != lOTile.FloorHeight || lOFarWest.FloorHeight != lOTile.FloorHeight
                        || fHasLevelObjects(lOTile) || fHasLevelObjects(lOWest) || fHasLevelObjects(lOFarWest))
                        continue;

                    int liZ = fFloorZ(lOTile);
                    int liX8 = (liX << 3) + 4;
                    int liY8 = (liY << 3) + 4;
                    string lsWhere = string.Format("level 1, {0}/{1}", liX, liY);

                    // East into the wall: steps at x 4, 5, 6, 7 of the tile; the box of radius 1 touches the solid tile at 7.
                    bool lbEast = fWallImpactAt(lOMobile, liX8, liY8, liZ, 1, 0x40, out int liSx, out int liSy, out int liSz);

                    fWallThat(lbEast && liSx == (liX << 3) + 7 && liSy == liY8 && liSz == liZ + UWPlayerAttack.WallSparkRaise,
                        "wall impact: the blow east at the wall sparks in the last eighth before it, z + 8 (" + lsWhere + ")",
                        string.Format("spark {0} at {1},{2},{3}", lbEast, liSx, liSy, liSz));

                    // West along two open tiles: the probe touches no wall, so no walk and no spark.
                    bool lbWest = fWallImpactAt(lOMobile, liX8, liY8, liZ, 1, 0xC0, out liSx, out liSy, out liSz);

                    fWallThat(!lbWest, "wall impact: the blow west along the open tiles makes no spark (" + lsWhere + ")",
                        string.Format("spark at {0},{1},{2}", liSx, liSy, liSz));

                    // From the tile's eighth 2 the probe (centre 4 eighths ahead at 6, radius 2) touches the wall at 8, but the
                    // walk (five tests, eighths 2 to 6, radius 1) reaches only 7: a wall met at the probe alone makes no spark.
                    bool lbShort = fWallImpactAt(lOMobile, (liX << 3) + 2, liY8, liZ, 1, 0x40, out liSx, out liSy, out liSz);

                    fWallThat(!lbShort, "wall impact: a wall the walk does not reach makes no spark (" + lsWhere + ")",
                        string.Format("spark {0} at {1},{2},{3}", lbShort, liSx, liSy, liSz));

                    return;
                }
            }

            fWallThat(false, "wall impact: a flat open tile with a wall to its east on level 1", "none found");
        }

        private static void fWallThat(bool pbOk, string psName, string psDetail)
        {
            if (pbOk)
                Check.Pass(psName, psDetail);
            else
                Check.Fail(psName, psDetail);
        }

        private static bool fHasLevelObjects(UWTile pOTile)
        {
            return pOTile.ObjectsInTile != null && pOTile.ObjectsInTile.Count > 0;
        }
    }
}
