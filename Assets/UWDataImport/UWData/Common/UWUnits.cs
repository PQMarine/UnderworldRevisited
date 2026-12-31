#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Conversions between the original's units, tiles and our world units, per axis and without
    /// any engine vector type. UWViewpoint builds its
    /// Unity vectors from these.
    ///
    /// THE AXES: the original counts X to the east and Y to the north; in our world north is +Z
    /// and height is +Y. The functions here are per axis, so the caller decides which world axis
    /// a value lands on.
    ///
    /// ROUNDING: to the nearest integer with halves to even, exactly what Unity's
    /// Mathf.RoundToInt does (Math.Round). A C++ port has to reproduce that on purpose,
    /// std::round rounds halves away from zero.
    /// </summary>
    public static class UWUnits
    {
        /// <summary>The world coordinate of the lower tile corner on one axis - the zero point from
        /// which the sub-tile position counts.</summary>
        public static float TileToWorldAxis(int tile)
        {
            return (tile * UWWorldScale.TileSize) - UWWorldScale.TileHalfSize;
        }

        /// <summary>The world coordinate of a tile centre on one axis.</summary>
        public static float TileCentreToWorldAxis(int tile)
        {
            return tile * UWWorldScale.TileSize;
        }

        /// <summary>Which tile a world coordinate lies in, on one axis: the FLOOR, the original's
        /// pos &gt;&gt; 8 (a point on a tile boundary belongs to the tile it starts). Not clamped to
        /// the map; UWTileQueries.WorldToTile is the clamped pair for both axes, and the
        /// one world-to-tile conversion.</summary>
        public static int WorldAxisToTile(float world)
        {
            return UWRounding.Floor((world + UWWorldScale.TileHalfSize) / UWWorldScale.TileSize);
        }

        /// <summary>Where an object with this tile and sub-tile position (0 to 7) stands on one
        /// axis, including the offset within its eighth: THE ONE eighth-spot formula, the
        /// original's (tile &lt;&lt; 8) + (xpos &lt;&lt; 5) + 0xF in our units (see UWPlacement).</summary>
        public static float SubTileToWorldAxis(int tile, int subTile)
        {
            return TileToWorldAxis(tile) + (subTile * UWWorldScale.SubTileStep) + UWWorldScale.SubTileOffset;
        }

        /// <summary>The same spot for a position in eighths of a tile (tile times eight plus the
        /// sub-tile spot, the unit the scatter and the reach rules count in) - the inverse of
        /// UWTileQueries.WorldToEighths.</summary>
        public static float EighthsToWorldAxis(int eighths)
        {
            return SubTileToWorldAxis(eighths >> 3, eighths & 7);
        }

        /// <summary>Height of a zpos value (0 to 127).</summary>
        public static float ZPosToWorld(int zPos)
        {
            return zPos * UWWorldScale.ZPosStep;
        }

        /// <summary>The zpos of a world height: the height divided by the zpos step, rounded
        /// (halves to even). NOT clamped to 0 to 127 - the caller decides whether a value above
        /// the ceiling or below the floor is an error or gets clamped (UWWorldCapture clamps,
        /// the trespass trap clamps, a dropped item takes the floor as it is).</summary>
        public static int WorldToZPos(float worldHeight)
        {
            return RoundToInt(worldHeight / UWWorldScale.ZPosStep);
        }

        /// <summary>A horizontal coordinate of the original (tile &lt;&lt; 8 plus fine position) on
        /// one axis.</summary>
        public static float OriginalToWorldAxis(int original)
        {
            return (original * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize;
        }

        /// <summary>A height of the original.</summary>
        public static float OriginalToWorldHeight(int original)
        {
            return original * UWWorldScale.UnitsPerOriginalUnit;
        }

        public static int WorldAxisToOriginal(float world)
        {
            return RoundToInt((world + UWWorldScale.TileHalfSize) / UWWorldScale.UnitsPerOriginalUnit);
        }

        public static int WorldHeightToOriginal(float world)
        {
            return RoundToInt(world / UWWorldScale.UnitsPerOriginalUnit);
        }

        /// <summary>A heading value of the original in degrees, read without sign: heading 4
        /// (4 &lt;&lt; 13) wraps to -32768 in a short, as an angle that is the same 180 degrees.</summary>
        public static float AngleToDegrees(int angle)
        {
            return ((ushort)angle) * 360f / UWWorldScale.FullCircleUnits;
        }

        public static short DegreesToAngle(float degrees)
        {
            return (short)UWRounding.Truncate(Repeat(degrees, 360f) * UWWorldScale.FullCircleUnits / 360f);
        }

        /// <summary>A pitch value of the original in degrees, sign inverted: the original looks up
        /// with a positive value, our camera looks down with a positive angle.</summary>
        public static float PitchToDegrees(int pitch)
        {
            return -pitch * 360f / UWWorldScale.FullCircleUnits;
        }

        /// <summary>Round to the nearest integer, halves to even - see class comment and
        /// UWRounding.HalfToEven.</summary>
        public static int RoundToInt(float value)
        {
            return UWRounding.HalfToEven(value);
        }

        /// <summary>Wraps a value into 0 to length, also for negative values.</summary>
        public static float Repeat(float value, float length)
        {
            float result = value - ((float)Math.Floor(value / length) * length);

            return result < 0f ? 0f : (result > length ? length : result);
        }
    }
}
