using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// PLACEMENT IN EIGHTHS: UWWorldPlacement decides where a thing put into
    /// the world lies - tile, eighth spot, zpos, sunk or not - from tiles and eighths. Per level of both games the
    /// old world-unit rule (OldSpawnAt, kept here only for the comparison) against the class on every tile: the tile's
    /// centre (SpawnObjectInTile), every eighth spot (the scatter's spots, PlaceRestingObject), the template's spot with a
    /// height above the floor and one below (SpawnObjectInTileAtTemplatePosition), at rest (no sinking), CanDropAt flat and
    /// not, and points between the spots (a drop's, PlaceAtFloor). A digest of every outcome per level pinned
    /// (Pins/world-placement.txt). Then fixed cases on the first game's level 1 that really place, with the motion world of a
    /// session: SpawnById, PlaceAtTemplate, PutAtTemplate, ScatterAround, refusals - their spots pinned too.
    /// Re-record with --only WorldPlacement --record when a change is meant.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckWorldPlacement(CheckContext context)
        {
            Check.Group("WorldPlacement (phase G step G-a3: tile, eighths, zpos, sunk or not; the world-unit rule against the class)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession before = Session;

            try
            {
                if (context.Data != null && context.Data.Session.World.Levels != null)
                {
                    WorldPlacementOf("uw1", context.Data, now);
                    WorldPlacementCases(context.Data, now);
                }

                if (context.Uw2DataPath != null)
                    WorldPlacementOf("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), now);
                else
                    Check.Pass("world placement: uw2", "no second game here: skipped");

                ComparePins(context, "world-placement.txt", "world placement", now, key => key.Substring(0, 3));
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>
        /// AN OBJECT PLACED BY WORLD UNITS, for the comparison only: the tile given, refused when solid or (flat
        /// wanted) uneven; the floor's zpos at the world point (FloorHeightAt, WorldToZPos); a minimum above it kept, and
        /// then no sinking; the eighth spot the point rounds to (WorldToSubTile).
        /// </summary>
        private static bool OldSpawnAt(UWLevel level, int tileX, int tileY, float worldX, float worldZ, bool flat,
            bool canSink, int minimumZPos, out UWWorldPlacement.Spot spot)
        {
            spot = default(UWWorldPlacement.Spot);

            UWTile tile = level.GetTile(tileX, tileY);

            if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                return false;

            if (flat && UWTileQueries.IsUnevenFloor(tile.TileType))
                return false;

            int zPos = UWUnits.WorldToZPos(UWTileQueries.FloorHeightAt(tile, worldX, worldZ, tileX, tileY));
            bool above = minimumZPos > zPos;

            spot = new UWWorldPlacement.Spot
            {
                TileX = tileX,
                TileY = tileY,
                XPos = UWTileQueries.WorldToSubTile(worldX, tileX),
                YPos = UWTileQueries.WorldToSubTile(worldZ, tileY),
                ZPos = above ? minimumZPos : zPos,
                CanSink = canSink && !above
            };

            return true;
        }

        /// <summary>The template heights the comparison tries: one below every floor, one above most.</summary>
        private static readonly int[] s_placementTemplateZ = { 0, 24, 100 };

        /// <summary>Spots the template and rest cases try in every tile (all 64 for the plain spot).</summary>
        private static readonly int[] s_placementSampleSpots = { 0, 3, 7, 2 * 8 + 5, 6 * 8 + 1 };

        /// <summary>Points between the spots for PlaceAtFloor, in world units from the tile's lower corner.</summary>
        private static readonly float[] s_placementDropPoints = { 0.5f, 13.3f, 31.9f, 32.1f, 47.7f, 63.5f };

        private void WorldPlacementOf(string game, DataImport data, SortedDictionary<string, string> now)
        {
            int compared = 0;
            int differing = 0;
            string firstDiff = null;

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null || level.TileData == null)
                    continue;

                UWWorldPlacement placement = new UWWorldPlacement(new UWWorldEdit(new UWTileQueries(level, data, Session)));
                uint hash = 2166136261u;
                int open = 0;
                int flatRefused = 0;
                int above = 0;

                void LCompare(string what, int x, int y, bool oldPlaced, UWWorldPlacement.Spot oldSpot, bool newPlaced, UWWorldPlacement.Spot newSpot)
                {
                    compared++;

                    string oldText = oldPlaced ? oldSpot.ToString() : "refused";
                    string newText = newPlaced ? newSpot.ToString() : "refused";

                    hash = Fnv(hash, newText);

                    if (oldText == newText)
                        return;

                    differing++;

                    if (firstDiff == null)
                        firstDiff = game + " level " + (levelIndex + 1) + " tile " + x + "," + y + " " + what + ": old " + oldText
                            + ", new " + newText;
                }

                for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
                {
                    for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                    {
                        UWTile tile = level.GetTile(x, y);

                        if (tile != null && tile.TileType != UWTile.TileTypeEnum.solid)
                            open++;

                        // The tile's centre (SpawnObjectInTile).
                        float cx = UWUnits.TileCentreToWorldAxis(x);
                        float cz = UWUnits.TileCentreToWorldAxis(y);

                        LCompare("centre", x, y, OldSpawnAt(level, x, y, cx, cz, false, true, -1, out UWWorldPlacement.Spot oldSpot),
                            oldSpot, placement.ResolveInTile(x, y, out UWWorldPlacement.Spot newSpot), newSpot);

                        // Every eighth spot (the scatter's spot, PlaceAt).
                        for (int spot = 0; spot < 64; spot++)
                        {
                            int sx = spot >> 3;
                            int sy = spot & 7;
                            float worldX = UWUnits.SubTileToWorldAxis(x, sx);
                            float z = UWUnits.SubTileToWorldAxis(y, sy);

                            LCompare("spot " + sx + "/" + sy, x, y, OldSpawnAt(level, x, y, worldX, z, false, true, -1, out oldSpot),
                                oldSpot, placement.Resolve(x, y, sx, sy, UWWorldPlacement.FloorAtSpot, false, true, -1, out newSpot), newSpot);
                        }

                        // The template's spot and height (put_at's first spot, place_object), and at rest (no sinking).
                        foreach (int spot in s_placementSampleSpots)
                        {
                            int sx = spot >> 3;
                            int sy = spot & 7;
                            float worldX = UWUnits.SubTileToWorldAxis(x, sx);
                            float worldZ = UWUnits.SubTileToWorldAxis(y, sy);

                            foreach (int z in s_placementTemplateZ)
                            {
                                bool oldPlaced = OldSpawnAt(level, x, y, worldX, worldZ, false, true, z, out oldSpot);

                                LCompare("template z" + z, x, y, oldPlaced, oldSpot,
                                    placement.Resolve(x, y, sx, sy, UWWorldPlacement.FloorAtSpot, false, true, z, out newSpot), newSpot);

                                if (oldPlaced && !oldSpot.CanSink && z > 0)
                                    above++;

                                LCompare("rest z" + z, x, y, OldSpawnAt(level, x, y, worldX, worldZ, false, false, z, out oldSpot), oldSpot,
                                    placement.Resolve(x, y, sx, sy, UWWorldPlacement.FloorAtSpot, false, false, z, out newSpot), newSpot);
                            }
                        }

                        // A drop's point between the spots (PlaceAtFloor with the floor measured there), flat wanted and not.
                        foreach (float dx in s_placementDropPoints)
                        {
                            float worldX = UWUnits.TileToWorldAxis(x) + dx;
                            float z = UWUnits.TileToWorldAxis(y) + (UWWorldScale.TileSize - dx);

                            for (int flatPass = 0; flatPass < 2; flatPass++)
                            {
                                bool flat = flatPass == 1;
                                bool oldPlaced = OldSpawnAt(level, x, y, worldX, z, flat, true, -1, out oldSpot);

                                LCompare("drop " + dx + (flat ? " flat" : ""), x, y, oldPlaced, oldSpot,
                                    placement.Resolve(x, y, UWTileQueries.WorldToSubTile(worldX, x), UWTileQueries.WorldToSubTile(z, y),
                                        placement.FloorZPosAtPoint(x, y, worldX, z), flat, true, -1, out newSpot), newSpot);

                                if (flat && !oldPlaced && tile != null && tile.TileType != UWTile.TileTypeEnum.solid)
                                    flatRefused++;
                            }
                        }

                        // CanDropAt: the tile tests alone.
                        for (int flat = 0; flat < 2; flat++)
                        {
                            bool oldPlaced = OldSpawnAt(level, x, y, cx, cz, flat == 1, true, -1, out oldSpot);

                            compared++;

                            if (oldPlaced != placement.CanDropAt(x, y, flat == 1))
                            {
                                differing++;

                                if (firstDiff == null)
                                    firstDiff = game + " level " + (levelIndex + 1) + " tile " + x + "," + y + " CanDropAt"
                                        + (flat == 1 ? " flat" : "") + ": old " + oldPlaced;
                            }
                        }
                    }
                }

                now[game + " level " + (levelIndex + 1).ToString("00")] = open + " open tiles, " + flatRefused / s_placementDropPoints.Length
                    + " uneven, " + above + " template spots above the floor, outcomes " + hash.ToString("X8");
            }

            Check.Int("world placement: " + game + " outcomes where the class differs from the world-unit rule", differing, 0);

            if (firstDiff != null)
                Check.Fail("world placement: " + game + " first difference", firstDiff);
            else
                Check.Pass("world placement: " + game, compared + " outcomes compared, every one the same");
        }

        private static uint Fnv(uint hash, string text)
        {
            foreach (char at in text)
            {
                hash ^= at;
                hash *= 16777619u;
            }

            hash ^= '|';

            return hash * 16777619u;
        }

        /// <summary>
        /// THE FIXED CASES on the first game's level 1, really placed (UWWorldEdit with the session's motion world for the
        /// fit tests, the session's random numbers seeded): a new coin in a tile's centre, a template at its spot and
        /// height, put_at around a template, a scatter around a point, a solid tile and an uneven one refused. Every thing
        /// placed is taken out again (the level is the shared data).
        /// </summary>
        private void WorldPlacementCases(DataImport data, SortedDictionary<string, string> now)
        {
            UWLevel level = data.Session.World.Levels.Count > 0 ? data.Session.World.Levels[0] : null;
            UWTilePos open = level != null ? FirstOpenTile(level, 32, 32) : new UWTilePos(-1, -1);

            if (!open.IsOnMap)
            {
                Check.Fail("world placement: cases", "no open tile on the first game's level 1");

                return;
            }

            MobileFixture fixture = MakeMobileFixture(data, level, UWGame.Uw1);
            UWWorldEdit edit = new UWWorldEdit(new UWTileQueries(level, data, Session)) { Bodies = fixture.Session.World.Bodies };
            UWWorldPlacement placement = new UWWorldPlacement(edit) { MotionWorld = () => fixture };
            UWCommonObjectProperties common = data.GameData.CommonObjectProperties;
            List<UWObject> placed = new List<UWObject>();
            UWObject lastPlaced = null;

            edit.ObjectPlaced += (obj, x, y) => { lastPlaced = obj; placed.Add(obj); };

            string Where(bool done, UWObject obj)
            {
                return !done ? "refused"
                    : obj.TileX + "," + obj.TileY + " " + obj.XPos + "/" + obj.YPos + " z" + obj.ZPos;
            }

            try
            {
                Session.Random.Reseed(0x5A3);

                // A new coin in the tile's centre (SpawnNew).
                lastPlaced = null;

                bool done = placement.SpawnById(0xA0, open.X, open.Y, UWWorldEdit.Arrival.Created);

                now["uw1 case spawn by id"] = Where(done, lastPlaced);

                UWWorldPlacement.Spot centre;

                Check.Bool("world placement: a new coin lies at the tile's centre spot", done && placement.ResolveInTile(open.X, open.Y, out centre)
                    && lastPlaced.XPos == centre.XPos && lastPlaced.YPos == centre.YPos && lastPlaced.ZPos == centre.ZPos, true);

                // A template at its spot, above the floor (SpawnObjectInTileAtTemplatePosition: Garamon's ghost floats).
                UWObject template = new UWObjectFactory(common, null).Create(0xA0);

                template.XPos = 2;
                template.YPos = 5;
                template.ZPos = 100;
                done = placement.PlaceAtTemplate(template, open.X, open.Y);
                now["uw1 case template above the floor"] = Where(done, template);
                Check.Bool("world placement: a template above the floor keeps its spot and height", done && template.XPos == 2 && template.YPos == 5
                    && template.ZPos == 100, true);

                // put_at around a template (TRAP_CREATE_OBJECT), range 4: the first spot is the template's own.
                UWObject copy = new UWObjectFactory(common, null).Create(UWObjectMechanics.BarrelObjectId, UWObjectFactory.Unset, 20);

                copy.XPos = 3;
                copy.YPos = 3;
                copy.ZPos = level.GetTile(open.X, open.Y).FloorHeight * 8;
                done = placement.PutAtTemplate(copy, open.X, open.Y, 4);
                now["uw1 case put_at a barrel, range 4"] = Where(done, copy);

                // A second copy on the same template: the first is in its way now.
                UWObject copy2 = new UWObjectFactory(common, null).Create(UWObjectMechanics.BarrelObjectId, UWObjectFactory.Unset, 20);

                copy2.XPos = 3;
                copy2.YPos = 3;
                copy2.ZPos = copy.ZPos;
                done = placement.PutAtTemplate(copy2, open.X, open.Y, 4);
                now["uw1 case put_at a second barrel, range 4"] = Where(done, copy2);
                Check.Bool("world placement: put_at's second barrel does not stand on the first", !done || copy2.TileX != copy.TileX
                    || copy2.TileY != copy.TileY || copy2.XPos != copy.XPos || copy2.YPos != copy.YPos, true);

                // A scatter around the tile's centre, radius 5 (a creature's loot).
                UWObject loot = new UWObjectFactory(common, null).Create(0xA0);
                int cx = (open.X << 3) + 3;
                int cy = (open.Y << 3) + 3;

                done = placement.ScatterAround(loot, cx, cy, UWUnits.ZPosToWorld(copy.ZPos), 5, open);
                now["uw1 case scatter a coin, radius 5"] = Where(done, loot);
                Check.Bool("world placement: the scattered coin lies within the radius", done
                    && Math.Abs(((loot.TileX << 3) + loot.XPos) - cx) <= 5 && Math.Abs(((loot.TileY << 3) + loot.YPos) - cy) <= 5, true);

                // Refusals: a solid tile, an uneven floor when flat is wanted.
                UWObject refused = new UWObjectFactory(common, null).Create(0xA0);
                UWTilePos solid = FirstTileOf(level, UWTile.TileTypeEnum.solid);
                UWTilePos slope = FirstUnevenTile(level);

                Check.Bool("world placement: a solid tile refuses", solid.IsOnMap
                    && !placement.PlaceAt(refused, solid.X, solid.Y, 3, 3, UWWorldEdit.Arrival.Created), true);
                Check.Bool("world placement: an uneven floor refuses when flat is wanted", slope.IsOnMap
                    && !placement.PlaceAt(refused, slope.X, slope.Y, 3, 3, UWWorldEdit.Arrival.Created, true), true);
                Check.Bool("world placement: nothing placed by a refusal", !placed.Contains(refused), true);
            }
            finally
            {
                foreach (UWObject obj in placed)
                    edit.Remove(obj);
            }
        }

        private static UWTilePos FirstTileOf(UWLevel level, UWTile.TileTypeEnum type)
        {
            for (int at = 0; at < UWLevArkLayout.TileCount; at++)
            {
                UWTile tile = level.GetTile(at % UWWorldScale.TilesPerAxis, at / UWWorldScale.TilesPerAxis);

                if (tile != null && tile.TileType == type)
                    return new UWTilePos(at % UWWorldScale.TilesPerAxis, at / UWWorldScale.TilesPerAxis);
            }

            return new UWTilePos(-1, -1);
        }

        private static UWTilePos FirstUnevenTile(UWLevel level)
        {
            for (int at = 0; at < UWLevArkLayout.TileCount; at++)
            {
                UWTile tile = level.GetTile(at % UWWorldScale.TilesPerAxis, at / UWWorldScale.TilesPerAxis);

                if (tile != null && tile.TileType != UWTile.TileTypeEnum.solid && UWTileQueries.IsUnevenFloor(tile.TileType))
                    return new UWTilePos(at % UWWorldScale.TilesPerAxis, at / UWWorldScale.TilesPerAxis);
            }

            return new UWTilePos(-1, -1);
        }
    }
}
