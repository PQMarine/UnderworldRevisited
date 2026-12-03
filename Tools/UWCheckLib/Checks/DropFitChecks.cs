using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public static partial class SelfChecks
    {
        /// <summary>A small thing and a container for the sweep: a coin and a sack.</summary>
        private static readonly int[] DropFitItems = { 0xA0, UWObjectIds.FirstContainer };

        /// <summary>
        /// THE PLAYER'S DROP, THE CORE'S (cleanup plan 2, phase D2 step W10b, a fix on main 2026-12-02 per user):
        /// ReturnObject's two can_place tests (UWPlacement.FindDropSpot, UnderworldExhumed uw1 combat/MISSILE.C:169-232). A
        /// sweep on every level of both games - from the centre of every open tile at its floor, eight headings, a coin and
        /// a sack - pinned in Pins/drop-fit.txt; and the rule on the first game: along an open corridor the thing lands
        /// exactly dist + 3 eighths ahead on the floor, against a wall it does not fit, onto a bridge it rests on the
        /// planks, onto a solid thing with a height it does not fit. Re-record with --only DropFit --record when a change
        /// is meant.
        /// </summary>
        private static void fCheckDropFit(CheckContext pOContext)
        {
            Check.Group("Drop fit (ReturnObject's can_place on every level pinned; corridor, wall, bridge, things in the way)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (pOContext.Data != null && pOContext.Data.Levels != null)
                {
                    fDropFitOf("uw1", pOContext.Data, UWGame.Uw1, lONow);
                    fDropFitRule(pOContext.Data);
                }

                if (pOContext.Uw2DataPath != null)
                    fDropFitOf("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2, lONow);
                else
                    Check.Pass("drop fit: uw2", "no second game here: skipped");

                fComparePins(pOContext, "drop-fit.txt", "drop fit", lONow, lsKey => lsKey.Substring(0, 3));
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        private static int fDropRadius(DataImport pOData, int piItemId)
        {
            return pOData.CommonObjectProperties != null && pOData.CommonObjectProperties.TryGet(piItemId, out UWCommonObjectProperties.Entry lOEntry)
                ? lOEntry.Radius
                : 0;
        }

        private static void fDropFitOf(string psGame, DataImport pOData, UWGame peGame, SortedDictionary<string, string> pONow)
        {
            int liDrops = 0;
            int liFits = 0;
            int liRests = 0;
            int liPlayerRadius = fDropRadius(pOData, UWObjectMechanics.AdventurerObjectId);

            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                if (lOLevel == null)
                    continue;

                MobileFixture lOFixture = fMobileFixture(pOData, lOLevel, peGame);
                UWMobileWorld lOMobile = lOFixture.Mobile;
                StringBuilder lOText = new StringBuilder();
                int liLevelDrops = 0;
                int liLevelFits = 0;
                int liLevelRests = 0;

                for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
                {
                    for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                    {
                        UWTile lOTile = lOLevel.GetTile(liX, liY);

                        if (lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid)
                            continue;

                        int liZ = fFloorZ(lOTile);

                        foreach (int liItem in DropFitItems)
                        {
                            int liItemRadius = fDropRadius(pOData, liItem);

                            for (int liHeading = 0; liHeading < 0x100; liHeading += 0x20)
                            {
                                bool lbFits = lOMobile.FindDropSpot(liItem, liPlayerRadius, liItemRadius, (liX << 3) + 4,
                                    (liY << 3) + 4, liZ, liHeading, out int liSx, out int liSy, out int liRest);

                                liLevelDrops++;

                                if (lbFits)
                                {
                                    liLevelFits++;

                                    if (liRest >= 0)
                                        liLevelRests++;

                                    lOText.Append(liSx).Append(',').Append(liSy).Append(',').Append(liRest).Append(';');
                                }
                                else
                                {
                                    lOText.Append('-');
                                }
                            }
                        }
                    }
                }

                liDrops += liLevelDrops;
                liFits += liLevelFits;
                liRests += liLevelRests;

                pONow[string.Format("{0} level {1:00}", psGame, liLevel + 1)] = string.Format("{0} drops, {1} fit, {2} rest on a thing, {3}",
                    liLevelDrops, liLevelFits, liLevelRests, fGoldenHash(lOText.ToString()));
            }

            Check.Pass("drop fit: " + psGame, liDrops + " drops swept, " + liFits + " fit, " + liRests + " rest on a thing");
        }

        /// <summary>The rule on the first game: heading east and west move_along moves exactly the distance on x.</summary>
        private static void fDropFitRule(DataImport pOData)
        {
            const int Coin = 0xA0;
            const int East = 0x40;
            const int West = 0xC0;

            int liPlayerRadius = fDropRadius(pOData, UWObjectMechanics.AdventurerObjectId);
            int liCoinRadius = fDropRadius(pOData, Coin);
            int liDistance = liPlayerRadius + liCoinRadius + 1;
            int liAhead = liDistance + UWPlacement.DropFurther;

            fDropFitCorridor(pOData, liPlayerRadius, liCoinRadius, liAhead, Coin, East, West);

            // Onto a bridge from dist + 3 eighths west of it, at its top: it rests on the planks. Onto a solid thing with a
            // height at the floor, from as far west of it: no space.
            int liBridges = 0;
            int liOnPlanks = 0;
            int liBlockers = 0;
            int liRefused = 0;
            string lsBridgeWrong = null;
            string lsBlockerWrong = null;

            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                if (lOLevel == null)
                    continue;

                MobileFixture lOFixture = null;

                for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
                {
                    for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                    {
                        UWTile lOTile = lOLevel.GetTile(liX, liY);

                        if (lOTile == null || lOTile.ObjectsInTile == null || lOTile.TileType != UWTile.TileTypeEnum.open)
                            continue;

                        foreach (UWObject lOObject in lOTile.ObjectsInTile)
                        {
                            if (lOObject == null || lOObject.IsHidden
                                || !pOData.CommonObjectProperties.TryGet(lOObject.ID, out UWCommonObjectProperties.Entry lOEntry))
                                continue;

                            int liOx = (liX << 3) + lOObject.XPos;
                            int liOy = (liY << 3) + lOObject.YPos;
                            bool lbBridge = lOObject.ID == UWObjectIds.Bridge;
                            bool lbBlocker = !lbBridge && lOEntry.Height > 0 && lOEntry.IsSolid && lOObject.ZPos == fFloorZ(lOTile);

                            if (!lbBridge && !lbBlocker)
                                continue;

                            if (lOFixture == null)
                                lOFixture = fMobileFixture(pOData, lOLevel, UWGame.Uw1);

                            int liTop = (lOObject.ZPos + lOEntry.Height + (lOEntry.Height == 0 ? 1 : 0)) & 0xFF;
                            int liZ = lbBridge ? liTop : lOObject.ZPos;

                            bool lbFits = lOFixture.Mobile.FindDropSpot(Coin, liPlayerRadius, liCoinRadius, liOx - liAhead, liOy, liZ, East,
                                out int liSx, out int liSy, out int liRest);

                            string lsWhere = string.Format("level {0}, {1}/{2} eighth {3},{4}", liLevel + 1, liX, liY, lOObject.XPos,
                                lOObject.YPos);

                            if (lbBridge)
                            {
                                liBridges++;

                                if (lbFits && liSx == liOx && liSy == liOy && liRest == liTop)
                                    liOnPlanks++;
                                else if (lsBridgeWrong == null)
                                    lsBridgeWrong = string.Format("{5} bridge {0}: rest {1}, top {2}, spot {3},{4}", lsWhere, liRest, liTop, liSx, liSy,
                                        lbFits ? "fits, but" : "no space at the");
                            }
                            else
                            {
                                liBlockers++;

                                if (!lbFits)
                                    liRefused++;
                                else if (lsBlockerWrong == null)
                                    lsBlockerWrong = string.Format("0x{0:X3} {1}: fits at {2},{3}", lOObject.ID, lsWhere, liSx, liSy);
                            }
                        }
                    }
                }
            }

            // Not every bridge can be reached so: a wall or another bridge's end may lie on the way.
            fWallThat(liOnPlanks > 0, "drop fit: a thing put onto a bridge rests on its planks",
                string.Format("{0} of {1} bridges, first other: {2}", liOnPlanks, liBridges, lsBridgeWrong ?? "none"));

            fWallThat(liBlockers > 0 && liRefused == liBlockers, "drop fit: onto a solid thing with a height there is no space",
                string.Format("{0} of {1} refused{2}", liRefused, liBlockers, lsBlockerWrong != null ? ", " + lsBlockerWrong : string.Empty));
        }

        /// <summary>A flat open tile of the first level, a solid tile east of it, two flat open tiles west, no objects.</summary>
        private static void fDropFitCorridor(DataImport pOData, int piPlayerRadius, int piCoinRadius, int piAhead, int piCoin, int piEast,
            int piWest)
        {
            UWLevel lOLevel = pOData.Levels[0];
            MobileFixture lOFixture = fMobileFixture(pOData, lOLevel, UWGame.Uw1);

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

                    bool lbWest = lOFixture.Mobile.FindDropSpot(piCoin, piPlayerRadius, piCoinRadius, liX8, liY8, liZ, piWest,
                        out int liSx, out int liSy, out int liRest);

                    fWallThat(lbWest && liSx == liX8 - piAhead && liSy == liY8 && liRest == -1,
                        "drop fit: along the open tiles the thing lands dist + 3 eighths ahead, on the floor (" + lsWhere + ")",
                        string.Format("fits {0} at {1},{2} rest {3}, expected x {4}", lbWest, liSx, liSy, liRest, liX8 - piAhead));

                    bool lbEast = lOFixture.Mobile.FindDropSpot(piCoin, piPlayerRadius, piCoinRadius, liX8, liY8, liZ, piEast,
                        out liSx, out liSy, out liRest);

                    fWallThat(!lbEast, "drop fit: towards the wall there is no space (" + lsWhere + ")",
                        string.Format("fits {0} at {1},{2}", lbEast, liSx, liSy));

                    return;
                }
            }

            fWallThat(false, "drop fit: a flat open tile with a wall to its east on level 1", "none found");
        }
    }
}
