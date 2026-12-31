using System;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PLACEMENT OF AN OBJECT INTO A TILE: the one eighth-spot
    /// formula against the original's numbers (the +0xF of mob_init in OBJPHYS.C), the roll of a
    /// spot within a tile on the open half of a diagonal, the radius clamp, the scatter's tile
    /// fit, and the conversions: the floor from world to tile and to the eighth cell, the heading byte by truncation, the
    /// compass step, the rounded 16-bit angle. Needs no game data: the maps are synthetic.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckPlacement()
        {
            Check.Group("Placement (UWPlacement, the eighth spot of the original)");

            CheckEighthSpot();
            CheckSpotRolls();
            CheckScatterFit();
            CheckFloorConversions();
            CheckHeadingByte();
        }

        /// <summary>Decision 23: the 256-step heading from the yaw by truncation, the original's
        /// PlayerFacing &gt;&gt; 8 (PHYSICS.C), for the throw and the compass alike; then the
        /// compass step by the original's (v + 8 &amp; 0xFF) &gt;&gt; 4 (INTERACT.C).</summary>
        private static void CheckHeadingByte()
        {
            float step = 360f / UWHeadings.HeadingBytesPerTurn;

            Check.Int("heading: north is 0", UWHeadings.DegreesToHeadingByte(0f), 0);
            Check.Int("heading: east is 64", UWHeadings.DegreesToHeadingByte(90f), 64);
            Check.Int("heading: exactly one step is 1", UWHeadings.DegreesToHeadingByte(step), 1);
            Check.Int("heading: a hair short of one step truncates to 0", UWHeadings.DegreesToHeadingByte(step - 0.01f), 0);
            Check.Int("heading: ... where a rounding would say 1", UWUnits.RoundToInt((step - 0.01f) / step), 1);
            // The shift is of the 16-bit facing, so an angle the transform gives back a hair short is on its step.
            // Truncating the degrees would read 44.99998 as 31, and in the game south-west as 159.
            Check.Int("heading: the transform's 44.99998 for 45 degrees is step 32, the facing 8192 shifted", UWHeadings.DegreesToHeadingByte(44.99998f), 32);

            for (int eighth = 0; eighth < 8; eighth++)
            {
                Check.Int("heading: the eighth " + eighth + " a hair short is still on its step",
                    UWHeadings.DegreesToHeadingByte((eighth * 45f) - 0.00002f), eighth * 32);
                Check.Int("heading: the eighth " + eighth + " a hair past is on its step",
                    UWHeadings.DegreesToHeadingByte((eighth * 45f) + 0.00002f), eighth * 32);
            }

            Check.Int("heading: half a unit of the facing before a step is not yet on it", UWHeadings.DegreesToHeadingByte(45f - 0.004f), 31);
            Check.Int("heading: the last step before north", UWHeadings.DegreesToHeadingByte(359.99f), 255);
            Check.Int("heading: a full turn is north again", UWHeadings.DegreesToHeadingByte(360f), 0);
            Check.Int("heading: a negative yaw wraps", UWHeadings.DegreesToHeadingByte(-90f), 192);
            Check.Int("heading: the original's shift of the 16-bit facing agrees",
                UWHeadings.DegreesToHeadingByte(123.4f), ((UWUnits.DegreesToAngle(123.4f) & 0xFFFF) >> 8) & 0xFF);

            Check.Int("compass: north is step 0", UWHeadings.HeadingByteToCompassStep(0), 0);
            Check.Int("compass: heading 7 still points north", UWHeadings.HeadingByteToCompassStep(7), 0);
            Check.Int("compass: heading 8 is the first step past it", UWHeadings.HeadingByteToCompassStep(8), 1);
            Check.Int("compass: east is step 4", UWHeadings.HeadingByteToCompassStep(64), 4);
            Check.Int("compass: heading 247 is the last step", UWHeadings.HeadingByteToCompassStep(247), 15);
            Check.Int("compass: heading 248 wraps to north", UWHeadings.HeadingByteToCompassStep(248), 0);
            Check.Int("compass: ... as does 255", UWHeadings.HeadingByteToCompassStep(255), 0);
            Check.Int("compass: the camera at 11.25 degrees (step 8 exactly) turns the needle",
                UWHeadings.HeadingByteToCompassStep(UWHeadings.DegreesToHeadingByte(11.25f)), 1);
            Check.Int("compass: ... a hair before it does not",
                UWHeadings.HeadingByteToCompassStep(UWHeadings.DegreesToHeadingByte(11.24f)), 0);

            // Decision 24: the 16-bit angle the creature animator reads the camera with rounds
            // like the player's movement, so the transform's 44.99998 is the eighth itself.
            Check.Int("angle: the transform's 44.99998 rounds to the eighth 8192", UWHeadings.DegreesToAngleUnits(44.99998f), 8192);
            Check.Int("angle: ... which the view table takes as the fourth 32nd", UWHeadings.DegreesToAngleUnits(44.99998f) >> 11, 4);
            Check.Int("angle: a floor would have stayed a unit short", (int)Math.Floor(44.99998f * 65536f / 360f), 8191);
            Check.Int("angle: a creature facing the camera, seen with the camera turned 45 degrees, shows a front diagonal",
                UWCritterAnimations.GetViewDirection(4, UWHeadings.DegreesToAngleUnits(44.99998f)), 3);
        }

        /// <summary>Decision 20: world to tile is the floor, the original's pos &gt;&gt; 8 - a
        /// point on a tile boundary belongs to the tile it starts, where a rounding (halves to
        /// even) had sent every second boundary to the tile before.</summary>
        private static void CheckFloorConversions()
        {
            float tile = UWWorldScale.TileSize;
            float half = UWWorldScale.TileHalfSize;

            Check.Int("tile: the map's corner is tile 0", UWUnits.WorldAxisToTile(-half), 0);
            Check.Int("tile: just before it is off the map", UWUnits.WorldAxisToTile(-half - 0.01f), -1);
            Check.Int("tile: the boundary of tiles 0 and 1 belongs to tile 1", UWUnits.WorldAxisToTile(half), 1);
            Check.Int("tile: ... a hair before it to tile 0", UWUnits.WorldAxisToTile(half - 0.01f), 0);
            Check.Int("tile: the boundary of tiles 1 and 2 belongs to tile 2 as well", UWUnits.WorldAxisToTile(tile + half), 2);
            Check.Int("tile: a tile centre is its tile", UWUnits.WorldAxisToTile(5 * tile), 5);
            Check.Int("tile: the original's shift agrees on a boundary",
                UWUnits.WorldAxisToTile(half), UWUnits.WorldAxisToOriginal(half) >> 8);
            Check.Int("tile: ... and inside a tile",
                UWUnits.WorldAxisToTile((5 * tile) + 17f), UWUnits.WorldAxisToOriginal((5 * tile) + 17f) >> 8);

            UWTilePos at = UWTileQueries.WorldToTile(half, (2 * tile) + half);

            Check.Int("tile: WorldToTile floors both axes", (at.X * 100) + at.Y, 103);

            at = UWTileQueries.WorldToTile(-500f, 9000f);

            Check.Int("tile: ... and clamps to the map", (at.X * 100) + at.Y, 63);

            // Decision 21: the cell a point lies in (the original's (pos >> 5) & 7) against the
            // nearest stored spot - they part at the cell boundaries.
            float step = UWWorldScale.SubTileStep;
            float corner = UWUnits.TileToWorldAxis(5);

            Check.Int("cell: the tile's corner is cell 0", UWTileQueries.WorldToEighthFloor(corner), 0);
            Check.Int("cell: just short of one step in is still cell 0", UWTileQueries.WorldToEighthFloor(corner + step - 0.01f), 0);
            Check.Int("cell: ... where the nearest stored spot is already 1",
                UWTileQueries.WorldToSubTile(corner + step - 0.01f, 5), 1);
            Check.Int("cell: one step in is cell 1", UWTileQueries.WorldToEighthFloor(corner + step), 1);
            Check.Int("cell: the last unit of the tile is cell 7", UWTileQueries.WorldToEighthFloor(corner + tile - 0.01f), 7);
            Check.Int("cell: the next tile's corner is cell 0 again", UWTileQueries.WorldToEighthFloor(corner + tile), 0);
            Check.Int("cell: the original's shift agrees on a stored spot",
                UWTileQueries.WorldToEighthFloor(UWUnits.SubTileToWorldAxis(5, 6)), (UWUnits.WorldAxisToOriginal(UWUnits.SubTileToWorldAxis(5, 6)) >> 5) & 7);
            Check.Int("cell: a stored spot is its own cell", UWTileQueries.WorldToEighthFloor(UWUnits.SubTileToWorldAxis(5, 6)), 6);
        }

        /// <summary>The spot of an eighth: (tile &lt;&lt; 8) + (xpos &lt;&lt; 5) + 0xF in the
        /// original's units, 3.75 of ours into the step - and its inverses.</summary>
        private void CheckEighthSpot()
        {
            Check.Near("spot: tile 5, eighth 3 is the original's 0x50F in our units",
                UWUnits.SubTileToWorldAxis(5, 3), UWUnits.OriginalToWorldAxis((5 << 8) + (3 << 5) + 0xF), 0.0);
            Check.Near("spot: ... 315.75 world units", UWUnits.SubTileToWorldAxis(5, 3), 315.75, 0.0);
            Check.Near("spot: eighths 43 is the same spot", UWUnits.EighthsToWorldAxis(43), 315.75, 0.0);
            Check.Near("spot: eighth 0 of tile 0 lies 3.75 past the map's corner", UWUnits.EighthsToWorldAxis(0), -28.25, 0.0);
            Check.Near("spot: eighth 7 stays 4.25 short of the tile edge",
                UWUnits.SubTileToWorldAxis(0, 7), UWUnits.TileToWorldAxis(1) - 4.25, 0.0);

            bool roundTrip = true;

            for (int eighths = 0; eighths < 512; eighths++)
            {
                if (UWTileQueries.WorldToEighths(UWUnits.EighthsToWorldAxis(eighths)) != eighths)
                    roundTrip = false;
            }

            Check.Bool("spot: every spot of the map reads back as its eighths", roundTrip, true);
            Check.Int("spot: the stored sub-tile reads back", UWTileQueries.WorldToSubTile(UWUnits.SubTileToWorldAxis(5, 3), 5), 3);
            Check.Int("spot: ... with the spawner's 0.1 draw offset on top too",
                UWTileQueries.WorldToSubTile(UWUnits.SubTileToWorldAxis(5, 7) + 0.1f, 5), 7);
            Check.Int("spot: ... and 0.1 short of it", UWTileQueries.WorldToSubTile(UWUnits.SubTileToWorldAxis(5, 0) - 0.1f, 5), 0);

            Check.Int("radius: a coin keeps one eighth", UWPlacement.ClampRadius(0), 1);
            Check.Int("radius: two stay two", UWPlacement.ClampRadius(2), 2);
            Check.Int("radius: nothing keeps more than three", UWPlacement.ClampRadius(9), 3);
            Check.Int("radius: no kind at all is one", new UWTileQueries(null, null, Session).PlacementRadius(-1), 1);
        }

        /// <summary>drop_around_place's stay_centered: the centre is the first try, and it is taken
        /// when it fits; without it the 24 tries roll around the centre (the original never makes a random roll
        /// of a spot within a tile).</summary>
        private void CheckSpotRolls()
        {
            int x;
            int y;

            bool found = Session.ScatterRules.TryPickSpot(85, 85, 6, (atX, atY) => true, out x, out y, true);

            Check.Bool("stay_centered: the centre is tried first and taken", found && x == 85 && y == 85, true);

            bool away = Session.ScatterRules.TryPickSpot(85, 85, 6, (atX, atY) => atX != 85 || atY != 85,
                out x, out y, true);

            Check.Bool("stay_centered: a refused centre goes on to the rolls", away && (x != 85 || y != 85), true);

            bool none = Session.ScatterRules.TryPickSpot(85, 85, 6, (atX, atY) => false, out x, out y, true);

            Check.Bool("no spot fits: false, and the centre is handed back (put_at's own point)",
                !none && x == 85 && y == 85, true);
        }

        /// <summary>The scatter's tile fit: open, not solid, on the map, no higher floor; the
        /// footprint of a radius; and the scatter itself finding a fitting spot.</summary>
        private void CheckScatterFit()
        {
            UWLevel level = new UWLevel(0) { TileData = SightMap(UWTile.TileTypeEnum.open, 2) };
            UWTileQueries queries = new UWTileQueries(level, null, Session);
            float floor = 2 << 4;

            Check.Bool("fit: an open cell at the floor's height fits", UWPlacement.FitsAtEighths(level, (11 << 3) + 4, (10 << 3) + 4, floor), true);
            Check.Bool("fit: a solid tile refuses", UWPlacement.FitsAtEighths(level, (11 << 3) + 4, (11 << 3) + 4, floor), false);
            Check.Bool("fit: off the map refuses", UWPlacement.FitsAtEighths(level, -1, (10 << 3) + 4, floor), false);
            Check.Bool("fit: a floor within the tolerance above the point still fits",
                UWPlacement.FitsAtEighths(level, (11 << 3) + 4, (10 << 3) + 4, floor - UWPlacement.FloorHeightTolerance), true);
            Check.Bool("fit: ... a hair more refuses it",
                UWPlacement.FitsAtEighths(level, (11 << 3) + 4, (10 << 3) + 4, floor - UWPlacement.FloorHeightTolerance - 0.1f), false);
            Check.Bool("fit: the open half of a diagonal fits",
                UWPlacement.FitsAtEighths(new UWLevel(0) { TileData = SightMap(UWTile.TileTypeEnum.diagonal_ne, 2) }, (11 << 3) + 7, (10 << 3) + 7, floor), true);
            Check.Bool("fit: ... its solid half not",
                UWPlacement.FitsAtEighths(new UWLevel(0) { TileData = SightMap(UWTile.TileTypeEnum.diagonal_ne, 2) }, (11 << 3) + 0, (10 << 3) + 0, floor), false);

            Check.Bool("footprint: the last cell before the wall fits a radius of 0",
                UWPlacement.FootprintFits(level, (11 << 3) + 4, (10 << 3) + 0, 0, floor), true);
            Check.Bool("footprint: ... a radius of 1 reaches into the wall",
                UWPlacement.FootprintFits(level, (11 << 3) + 4, (10 << 3) + 0, 1, floor), false);
            Check.Bool("footprint: one cell in, a radius of 1 fits",
                UWPlacement.FootprintFits(level, (11 << 3) + 4, (10 << 3) + 1, 1, floor), true);
            Check.Bool("footprint: the corridor's open end takes a radius of 1 at the tile edge",
                UWPlacement.FootprintFits(level, (11 << 3) + 0, (10 << 3) + 4, 1, floor), true);

            bool found = queries.TryScatter((11 << 3) + 4, (10 << 3) + 4, UWScatterRules.LootRadius, 1, floor, null,
                out int spotX, out int spotY);

            Check.Bool("scatter: the loot finds a spot in the corridor", found, true);
            Check.Bool("scatter: ... which fits its footprint", UWPlacement.FootprintFits(level, spotX, spotY, 1, floor), true);
            Check.Bool("scatter: ... in a corridor tile", (spotY >> 3) == 10 && (spotX >> 3) >= 10 && (spotX >> 3) <= 12, true);
            Check.Bool("scatter: the host's condition can refuse every spot",
                queries.TryScatter((11 << 3) + 4, (10 << 3) + 4, UWScatterRules.LootRadius, 1, floor, (x, y) => false, out spotX, out spotY), false);
            Check.Int("scatter: ... and the point itself comes back", (spotX * 1000) + spotY, (((11 << 3) + 4) * 1000) + (10 << 3) + 4);
            Check.Bool("scatter: in solid rock nothing fits",
                queries.TryScatter((30 << 3) + 4, (30 << 3) + 4, UWScatterRules.LootRadius, 0, floor, null, out spotX, out spotY), false);
        }
    }
}
