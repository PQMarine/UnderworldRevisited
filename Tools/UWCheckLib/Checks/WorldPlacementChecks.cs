using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// PLACEMENT IN EIGHTHS (cleanup plan 2, phase G step G-a3, 2026-12-17): UWWorldPlacement decides where a thing put into
    /// the world lies - tile, eighth spot, zpos, sunk or not - from tiles and eighths; until G-a3 the loader's spawn family
    /// took world points and turned them into eighths and zpos (UWLevelLoader.fSpawnObjectAt). Per level of both games the
    /// old world-unit rule (fOldSpawnAt, kept here only for the comparison) against the class on every tile: the tile's
    /// centre (SpawnObjectInTile), every eighth spot (the scatter's spots, PlaceRestingObject), the template's spot with a
    /// height above the floor and one below (SpawnObjectInTileAtTemplatePosition), at rest (no sinking), CanDropAt flat and
    /// not, and points between the spots (a drop's, PlaceAtFloor). A digest of every outcome per level pinned
    /// (Pins/world-placement.txt). Then fixed cases on the first game's level 1 that really place, with the motion world of a
    /// session: SpawnById, PlaceAtTemplate, PutAtTemplate, ScatterAround, refusals - their spots pinned too.
    /// Re-record with --only WorldPlacement --record when a change is meant.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckWorldPlacement(CheckContext pOContext)
        {
            Check.Group("WorldPlacement (phase G step G-a3: tile, eighths, zpos, sunk or not; the world-unit rule against the class)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (pOContext.Data != null && pOContext.Data.Levels != null)
                {
                    fWorldPlacementOf("uw1", pOContext.Data, lONow);
                    fWorldPlacementCases(pOContext.Data, lONow);
                }

                if (pOContext.Uw2DataPath != null)
                    fWorldPlacementOf("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), lONow);
                else
                    Check.Pass("world placement: uw2", "no second game here: skipped");

                fComparePins(pOContext, "world-placement.txt", "world placement", lONow, psKey => psKey.Substring(0, 3));
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>
        /// THE LOADER'S fSpawnObjectAt UNTIL G-a3, for the comparison only: the tile given, refused when solid or (flat
        /// wanted) uneven; the floor's zpos at the world point (FloorHeightAt, WorldToZPos); a minimum above it kept, and
        /// then no sinking; the eighth spot the point rounds to (WorldToSubTile).
        /// </summary>
        private static bool fOldSpawnAt(UWLevel pOLevel, int piTileX, int piTileY, float pfWorldX, float pfWorldZ, bool pbFlat,
            bool pbCanSink, int piMinimumZPos, out UWWorldPlacement.Spot pOSpot)
        {
            pOSpot = default(UWWorldPlacement.Spot);

            UWTile lOTile = pOLevel.GetTile(piTileX, piTileY);

            if (lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid)
                return false;

            if (pbFlat && UWTileQueries.IsUnevenFloor(lOTile.TileType))
                return false;

            int liZPos = UWUnits.WorldToZPos(UWTileQueries.FloorHeightAt(lOTile, pfWorldX, pfWorldZ, piTileX, piTileY));
            bool lbAbove = piMinimumZPos > liZPos;

            pOSpot = new UWWorldPlacement.Spot
            {
                TileX = piTileX,
                TileY = piTileY,
                XPos = UWTileQueries.WorldToSubTile(pfWorldX, piTileX),
                YPos = UWTileQueries.WorldToSubTile(pfWorldZ, piTileY),
                ZPos = lbAbove ? piMinimumZPos : liZPos,
                CanSink = pbCanSink && !lbAbove
            };

            return true;
        }

        /// <summary>The template heights the comparison tries: one below every floor, one above most.</summary>
        private static readonly int[] PlacementTemplateZ = { 0, 24, 100 };

        /// <summary>Spots the template and rest cases try in every tile (all 64 for the plain spot).</summary>
        private static readonly int[] PlacementSampleSpots = { 0, 3, 7, 2 * 8 + 5, 6 * 8 + 1 };

        /// <summary>Points between the spots for PlaceAtFloor, in world units from the tile's lower corner.</summary>
        private static readonly float[] PlacementDropPoints = { 0.5f, 13.3f, 31.9f, 32.1f, 47.7f, 63.5f };

        private static void fWorldPlacementOf(string psGame, DataImport pOData, SortedDictionary<string, string> pONow)
        {
            int liCompared = 0;
            int liDiffering = 0;
            string lsFirstDiff = null;

            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                if (lOLevel == null || lOLevel.TileData == null)
                    continue;

                UWWorldPlacement lOPlacement = new UWWorldPlacement(new UWWorldEdit(new UWTileQueries(lOLevel, pOData)));
                uint luHash = 2166136261u;
                int liOpen = 0;
                int liFlatRefused = 0;
                int liAbove = 0;

                void lCompare(string psWhat, int piX, int piY, bool pbOld, UWWorldPlacement.Spot pOOld, bool pbNew, UWWorldPlacement.Spot pONew)
                {
                    liCompared++;

                    string lsOld = pbOld ? pOOld.ToString() : "refused";
                    string lsNew = pbNew ? pONew.ToString() : "refused";

                    luHash = fFnv(luHash, lsNew);

                    if (lsOld == lsNew)
                        return;

                    liDiffering++;

                    if (lsFirstDiff == null)
                        lsFirstDiff = psGame + " level " + (liLevel + 1) + " tile " + piX + "," + piY + " " + psWhat + ": old " + lsOld
                            + ", new " + lsNew;
                }

                for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
                {
                    for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                    {
                        UWTile lOTile = lOLevel.GetTile(liX, liY);

                        if (lOTile != null && lOTile.TileType != UWTile.TileTypeEnum.solid)
                            liOpen++;

                        // The tile's centre (SpawnObjectInTile).
                        float lfCx = UWUnits.TileCentreToWorldAxis(liX);
                        float lfCz = UWUnits.TileCentreToWorldAxis(liY);

                        lCompare("centre", liX, liY, fOldSpawnAt(lOLevel, liX, liY, lfCx, lfCz, false, true, -1, out UWWorldPlacement.Spot lOOld),
                            lOOld, lOPlacement.ResolveInTile(liX, liY, out UWWorldPlacement.Spot lONew), lONew);

                        // Every eighth spot (the scatter's spot, PlaceAt).
                        for (int liSpot = 0; liSpot < 64; liSpot++)
                        {
                            int liSx = liSpot >> 3;
                            int liSy = liSpot & 7;
                            float lfX = UWUnits.SubTileToWorldAxis(liX, liSx);
                            float lfZ = UWUnits.SubTileToWorldAxis(liY, liSy);

                            lCompare("spot " + liSx + "/" + liSy, liX, liY, fOldSpawnAt(lOLevel, liX, liY, lfX, lfZ, false, true, -1, out lOOld),
                                lOOld, lOPlacement.Resolve(liX, liY, liSx, liSy, UWWorldPlacement.FloorAtSpot, false, true, -1, out lONew), lONew);
                        }

                        // The template's spot and height (put_at's first spot, place_object), and at rest (no sinking).
                        foreach (int liSpot in PlacementSampleSpots)
                        {
                            int liSx = liSpot >> 3;
                            int liSy = liSpot & 7;
                            float lfX = UWUnits.SubTileToWorldAxis(liX, liSx);
                            float lfZ = UWUnits.SubTileToWorldAxis(liY, liSy);

                            foreach (int liZ in PlacementTemplateZ)
                            {
                                bool lbOld = fOldSpawnAt(lOLevel, liX, liY, lfX, lfZ, false, true, liZ, out lOOld);

                                lCompare("template z" + liZ, liX, liY, lbOld, lOOld,
                                    lOPlacement.Resolve(liX, liY, liSx, liSy, UWWorldPlacement.FloorAtSpot, false, true, liZ, out lONew), lONew);

                                if (lbOld && !lOOld.CanSink && liZ > 0)
                                    liAbove++;

                                lCompare("rest z" + liZ, liX, liY, fOldSpawnAt(lOLevel, liX, liY, lfX, lfZ, false, false, liZ, out lOOld), lOOld,
                                    lOPlacement.Resolve(liX, liY, liSx, liSy, UWWorldPlacement.FloorAtSpot, false, false, liZ, out lONew), lONew);
                            }
                        }

                        // A drop's point between the spots (PlaceAtFloor with the floor measured there), flat wanted and not.
                        foreach (float lfDx in PlacementDropPoints)
                        {
                            float lfX = UWUnits.TileToWorldAxis(liX) + lfDx;
                            float lfZ = UWUnits.TileToWorldAxis(liY) + (UWWorldScale.TileSize - lfDx);

                            for (int liFlat = 0; liFlat < 2; liFlat++)
                            {
                                bool lbFlat = liFlat == 1;
                                bool lbOld = fOldSpawnAt(lOLevel, liX, liY, lfX, lfZ, lbFlat, true, -1, out lOOld);

                                lCompare("drop " + lfDx + (lbFlat ? " flat" : ""), liX, liY, lbOld, lOOld,
                                    lOPlacement.Resolve(liX, liY, UWTileQueries.WorldToSubTile(lfX, liX), UWTileQueries.WorldToSubTile(lfZ, liY),
                                        lOPlacement.FloorZPosAtPoint(liX, liY, lfX, lfZ), lbFlat, true, -1, out lONew), lONew);

                                if (lbFlat && !lbOld && lOTile != null && lOTile.TileType != UWTile.TileTypeEnum.solid)
                                    liFlatRefused++;
                            }
                        }

                        // CanDropAt: the tile tests alone.
                        for (int liFlat = 0; liFlat < 2; liFlat++)
                        {
                            bool lbOld = fOldSpawnAt(lOLevel, liX, liY, lfCx, lfCz, liFlat == 1, true, -1, out lOOld);

                            liCompared++;

                            if (lbOld != lOPlacement.CanDropAt(liX, liY, liFlat == 1))
                            {
                                liDiffering++;

                                if (lsFirstDiff == null)
                                    lsFirstDiff = psGame + " level " + (liLevel + 1) + " tile " + liX + "," + liY + " CanDropAt"
                                        + (liFlat == 1 ? " flat" : "") + ": old " + lbOld;
                            }
                        }
                    }
                }

                pONow[psGame + " level " + (liLevel + 1).ToString("00")] = liOpen + " open tiles, " + liFlatRefused / PlacementDropPoints.Length
                    + " uneven, " + liAbove + " template spots above the floor, outcomes " + luHash.ToString("X8");
            }

            Check.Int("world placement: " + psGame + " outcomes where the class differs from the world-unit rule", liDiffering, 0);

            if (lsFirstDiff != null)
                Check.Fail("world placement: " + psGame + " first difference", lsFirstDiff);
            else
                Check.Pass("world placement: " + psGame, liCompared + " outcomes compared, every one the same");
        }

        private static uint fFnv(uint puHash, string psText)
        {
            foreach (char lcAt in psText)
            {
                puHash ^= lcAt;
                puHash *= 16777619u;
            }

            puHash ^= '|';

            return puHash * 16777619u;
        }

        /// <summary>
        /// THE FIXED CASES on the first game's level 1, really placed (UWWorldEdit with the session's motion world for the
        /// fit tests, the session's random numbers seeded): a new coin in a tile's centre, a template at its spot and
        /// height, put_at around a template, a scatter around a point, a solid tile and an uneven one refused. Every thing
        /// placed is taken out again (the level is the shared data).
        /// </summary>
        private static void fWorldPlacementCases(DataImport pOData, SortedDictionary<string, string> pONow)
        {
            UWLevel lOLevel = pOData.Levels.Count > 0 ? pOData.Levels[0] : null;
            UWTilePos lOOpen = lOLevel != null ? fFirstOpenTile(lOLevel, 32, 32) : new UWTilePos(-1, -1);

            if (!lOOpen.IsOnMap)
            {
                Check.Fail("world placement: cases", "no open tile on the first game's level 1");

                return;
            }

            MobileFixture lOFixture = fMobileFixture(pOData, lOLevel, UWGame.Uw1);
            UWWorldEdit lOEdit = new UWWorldEdit(new UWTileQueries(lOLevel, pOData)) { Bodies = lOFixture.Session.World.Bodies };
            UWWorldPlacement lOPlacement = new UWWorldPlacement(lOEdit) { MotionWorld = () => lOFixture };
            UWCommonObjectProperties lOCommon = pOData.CommonObjectProperties;
            List<UWObject> lOPlaced = new List<UWObject>();
            UWObject lONew = null;

            lOEdit.ObjectPlaced += (pOObject, piX, piY) => { lONew = pOObject; lOPlaced.Add(pOObject); };

            string fWhere(bool pbDone, UWObject pOObject)
            {
                return !pbDone ? "refused"
                    : pOObject.TileX + "," + pOObject.TileY + " " + pOObject.XPos + "/" + pOObject.YPos + " z" + pOObject.ZPos;
            }

            try
            {
                UWRandom.UseSeed(0x5A3);

                // A new coin in the tile's centre (SpawnNewObject).
                lONew = null;

                bool lbDone = lOPlacement.SpawnById(0xA0, lOOpen.X, lOOpen.Y, UWWorldEdit.Arrival.Created);

                pONow["uw1 case spawn by id"] = fWhere(lbDone, lONew);

                UWWorldPlacement.Spot lOCentre;

                Check.Bool("world placement: a new coin lies at the tile's centre spot", lbDone && lOPlacement.ResolveInTile(lOOpen.X, lOOpen.Y, out lOCentre)
                    && lONew.XPos == lOCentre.XPos && lONew.YPos == lOCentre.YPos && lONew.ZPos == lOCentre.ZPos, true);

                // A template at its spot, above the floor (SpawnObjectInTileAtTemplatePosition: Garamon's ghost floats).
                UWObject lOTemplate = UWObjectFactory.Create(0xA0, lOCommon);

                lOTemplate.XPos = 2;
                lOTemplate.YPos = 5;
                lOTemplate.ZPos = 100;
                lbDone = lOPlacement.PlaceAtTemplate(lOTemplate, lOOpen.X, lOOpen.Y);
                pONow["uw1 case template above the floor"] = fWhere(lbDone, lOTemplate);
                Check.Bool("world placement: a template above the floor keeps its spot and height", lbDone && lOTemplate.XPos == 2 && lOTemplate.YPos == 5
                    && lOTemplate.ZPos == 100, true);

                // put_at around a template (TRAP_CREATE_OBJECT), range 4: the first spot is the template's own.
                UWObject lOCopy = UWObjectFactory.Create(UWObjectMechanics.BarrelObjectId, lOCommon, UWObjectFactory.Unset, 20);

                lOCopy.XPos = 3;
                lOCopy.YPos = 3;
                lOCopy.ZPos = lOLevel.GetTile(lOOpen.X, lOOpen.Y).FloorHeight * 8;
                lbDone = lOPlacement.PutAtTemplate(lOCopy, lOOpen.X, lOOpen.Y, 4);
                pONow["uw1 case put_at a barrel, range 4"] = fWhere(lbDone, lOCopy);

                // A second copy on the same template: the first is in its way now.
                UWObject lOCopy2 = UWObjectFactory.Create(UWObjectMechanics.BarrelObjectId, lOCommon, UWObjectFactory.Unset, 20);

                lOCopy2.XPos = 3;
                lOCopy2.YPos = 3;
                lOCopy2.ZPos = lOCopy.ZPos;
                lbDone = lOPlacement.PutAtTemplate(lOCopy2, lOOpen.X, lOOpen.Y, 4);
                pONow["uw1 case put_at a second barrel, range 4"] = fWhere(lbDone, lOCopy2);
                Check.Bool("world placement: put_at's second barrel does not stand on the first", !lbDone || lOCopy2.TileX != lOCopy.TileX
                    || lOCopy2.TileY != lOCopy.TileY || lOCopy2.XPos != lOCopy.XPos || lOCopy2.YPos != lOCopy.YPos, true);

                // A scatter around the tile's centre, radius 5 (a creature's loot).
                UWObject lOLoot = UWObjectFactory.Create(0xA0, lOCommon);
                int liCx = (lOOpen.X << 3) + 3;
                int liCy = (lOOpen.Y << 3) + 3;

                lbDone = lOPlacement.ScatterAround(lOLoot, liCx, liCy, UWUnits.ZPosToWorld(lOCopy.ZPos), 5, lOOpen);
                pONow["uw1 case scatter a coin, radius 5"] = fWhere(lbDone, lOLoot);
                Check.Bool("world placement: the scattered coin lies within the radius", lbDone
                    && Math.Abs(((lOLoot.TileX << 3) + lOLoot.XPos) - liCx) <= 5 && Math.Abs(((lOLoot.TileY << 3) + lOLoot.YPos) - liCy) <= 5, true);

                // Refusals: a solid tile, an uneven floor when flat is wanted.
                UWObject lORefused = UWObjectFactory.Create(0xA0, lOCommon);
                UWTilePos lOSolid = fFirstTileOf(lOLevel, UWTile.TileTypeEnum.solid);
                UWTilePos lOSlope = fFirstUnevenTile(lOLevel);

                Check.Bool("world placement: a solid tile refuses", lOSolid.IsOnMap
                    && !lOPlacement.PlaceAt(lORefused, lOSolid.X, lOSolid.Y, 3, 3, UWWorldEdit.Arrival.Created), true);
                Check.Bool("world placement: an uneven floor refuses when flat is wanted", lOSlope.IsOnMap
                    && !lOPlacement.PlaceAt(lORefused, lOSlope.X, lOSlope.Y, 3, 3, UWWorldEdit.Arrival.Created, true), true);
                Check.Bool("world placement: nothing placed by a refusal", !lOPlaced.Contains(lORefused), true);
            }
            finally
            {
                foreach (UWObject lOObject in lOPlaced)
                    lOEdit.Remove(lOObject);
            }
        }

        private static UWTilePos fFirstTileOf(UWLevel pOLevel, UWTile.TileTypeEnum peType)
        {
            for (int liAt = 0; liAt < UWLevArkLayout.TileCount; liAt++)
            {
                UWTile lOTile = pOLevel.GetTile(liAt % UWWorldScale.TilesPerAxis, liAt / UWWorldScale.TilesPerAxis);

                if (lOTile != null && lOTile.TileType == peType)
                    return new UWTilePos(liAt % UWWorldScale.TilesPerAxis, liAt / UWWorldScale.TilesPerAxis);
            }

            return new UWTilePos(-1, -1);
        }

        private static UWTilePos fFirstUnevenTile(UWLevel pOLevel)
        {
            for (int liAt = 0; liAt < UWLevArkLayout.TileCount; liAt++)
            {
                UWTile lOTile = pOLevel.GetTile(liAt % UWWorldScale.TilesPerAxis, liAt / UWWorldScale.TilesPerAxis);

                if (lOTile != null && lOTile.TileType != UWTile.TileTypeEnum.solid && UWTileQueries.IsUnevenFloor(lOTile.TileType))
                    return new UWTilePos(liAt % UWWorldScale.TilesPerAxis, liAt / UWWorldScale.TilesPerAxis);
            }

            return new UWTilePos(-1, -1);
        }
    }
}
