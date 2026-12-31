#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Where an object goes down in a tile: the spot of an
    /// eighth, the roll of a spot within a tile, the fit test of the original's scatter and the
    /// radius an object keeps from walls and containers. One formula serves every placement of
    /// the eighth (the +3.75 of a level's objects, the spawner's draw offset in the snap out
    /// of rock, the drop in front of the player), and the COMOBJ radius clamp is in one place. Every roll here is on the session's generator, so that a run can be repeated.
    ///
    /// THE SPOT OF AN EIGHTH is the original's: a resting object's exact position is
    /// (tile &lt;&lt; 8) + (xpos &lt;&lt; 5) + 0xF - mob_init and the missile launch write it that
    /// way (OBJPHYS.C, MISSILE.C), set_phys_data reads it back with (pos &gt;&gt; 5) &amp; 7 - so
    /// 0xF of the 32 units of a step, 3.75 of our 8 (UWWorldScale.SubTileOffset). One formula,
    /// UWUnits.SubTileToWorldAxis, for everything that is placed: a creature's remains, a
    /// spilled barrel, a barter drop, the item put down in front of the player.
    /// </summary>
    public static class UWPlacement
    {
        /// <summary>The least radius an object keeps from a blocked edge, in eighths: even a coin
        /// (COMOBJ radius 0) stays one eighth off a wall, as a thrown item does.</summary>
        public const int MinRadius = 1;

        /// <summary>The most an object keeps from an edge: three eighths, so that a large thing
        /// still finds a spot in a one-tile corridor (7 - 3 leaves 1 to 4).</summary>
        public const int MaxRadius = 3;

        /// <summary>World units a floor may lie above the point and still count as not higher -
        /// rounding between a body's height and the floor's (the scatter's fit test).</summary>
        public const float FloorHeightTolerance = 1f;

        /// <summary>A COMOBJ radius as the distance kept from edges, MinRadius to MaxRadius.</summary>
        public static int ClampRadius(int radius)
        {
            return radius < MinRadius ? MinRadius : (radius > MaxRadius ? MaxRadius : radius);
        }

        /// <summary>The tile part of the original's item-fit test, which runs the whole motion
        /// scan (see CheckIfItemFitsInTile_seg026_1008 in UWMotionCore), for one eighth cell
        /// (tile times 8 plus the spot, per axis): inside the level, not solid, in the open half
        /// of a diagonal, and a floor no higher than the point plus FloorHeightTolerance (a step
        /// up refuses it). See UWScatterRules for what the original tests beyond the tile.</summary>
        public static bool FitsAtEighths(UWLevel? level, int x, int y, float pointHeight)
        {
            int tileX = x >> 3;
            int tileY = y >> 3;

            // Off the map there is no tile, and nothing fits.
            UWTile? tile = level != null ? level.GetTile(tileX, tileY) : null;

            if (tile == null || !UWTileQueries.IsSubTileInOpenHalf(tile.TileType, x & 7, y & 7))
                return false;

            float floor = UWTileQueries.FloorHeightAt(tile, UWUnits.EighthsToWorldAxis(x),
                UWUnits.EighthsToWorldAxis(y), tileX, tileY);

            return floor <= pointHeight + FloorHeightTolerance;
        }

        /// <summary>
        /// THE OBJECT'S FOOTPRINT, not only its point: the original's fit test runs the motion test with the
        /// object's own radius (COMOBJ, in eighths of a tile), so a wall or a higher floor within
        /// that radius refuses the spot. Every eighth of the square the radius spans has to pass
        /// FitsAtEighths; whether the original draws the line one eighth nearer or further is
        /// not read.
        /// </summary>
        public static bool FootprintFits(UWLevel? level, int x, int y, int radius, float pointHeight)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (!FitsAtEighths(level, x + dx, y + dy, pointHeight))
                        return false;
                }
            }

            return true;
        }
    }
}
