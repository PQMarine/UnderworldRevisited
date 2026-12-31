using UnityEngine;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Conversion between the original's units and our world measures, and the question of
    /// WHICH camera is currently rendering.
    ///
    /// THE ORIGINAL'S UNITS: a tile is 0x100 = 256 units wide, a
    /// sub-tile step 0x20 = 32, a zpos step 8, a full circle 65536. For us a
    /// tile is 64 world units, a sub-tile step 8 and a zpos step 2 - all four give the same
    /// factor: 64/256 = 8/32 = 2/8 = 1/4.
    ///
    /// The measures live in UWDataImport.UWData.UWWorldScale and the per-axis
    /// arithmetic in UWUnits; this class only builds Unity vectors
    /// from them and knows the rendering camera.
    ///
    /// THE AXES SWAP: the original counts X to the east and Y to the north, for us
    /// north is on +Z and height on +Y.
    ///
    /// THE ORIGIN SHIFTS: the original counts from the tile corner, our tile centre
    /// is at tileX * 64. Hence the subtraction of half a tile.
    /// </summary>
    public static class UWViewpoint
    {
        /// <summary>
        /// The world coordinate of the lower tile corner on one axis - the zero point from
        /// which the sub-tile position counts. Our tile centre is at tile times
        /// UWWorldScale.TileSize, so the corner is half a tile before it.
        /// </summary>
        public static float TileToWorldAxis(int tile)
        {
            return UWDataImport.UWData.UWUnits.TileToWorldAxis(tile);
        }

        /// <summary>A vector of the core as the engine's (both count x east, y up, z north in world space).</summary>
        public static Vector3 ToEngine(UWDataImport.UWData.UWVector3 vector)
        {
            return new Vector3(vector.X, vector.Y, vector.Z);
        }

        /// <summary>Where an object with this tile, sub-tile position and height lies in the world (the core's
        /// UWDrawnPlace.Spot) - WITHOUT the draw offset against z-fighting, which belongs to creating a visible body.</summary>
        public static Vector3 SubTileToWorld(int tileX, int tileZ, UWDataImport.UWData.UWObject obj)
        {
            return ToEngine(UWDataImport.UWData.UWDrawnPlace.Spot(tileX, tileZ, obj));
        }

        /// <summary>Like SubTileToWorld, but with its own scale for the
        /// sub-tile position - wall items need a different one, see UWDrawnPlace.DecalSubTileScale.
        /// </summary>
        public static Vector3 SubTileToWorld(int tileX, int tileZ,
            UWDataImport.UWData.UWObject obj, float subScale)
        {
            return ToEngine(UWDataImport.UWData.UWDrawnPlace.Spot(tileX, tileZ, obj, subScale));
        }

        /// <summary>A point in original units as a world position.</summary>
        public static Vector3 OriginalToWorld(int x, int y, int z)
        {
            return new Vector3(
                UWDataImport.UWData.UWUnits.OriginalToWorldAxis(x),
                UWDataImport.UWData.UWUnits.OriginalToWorldHeight(z),
                UWDataImport.UWData.UWUnits.OriginalToWorldAxis(y));
        }

        public static int WorldToOriginalX(float worldX)
        {
            return UWDataImport.UWData.UWUnits.WorldAxisToOriginal(worldX);
        }

        public static int WorldToOriginalY(float worldZ)
        {
            return UWDataImport.UWData.UWUnits.WorldAxisToOriginal(worldZ);
        }

        public static int WorldToOriginalZ(float worldY)
        {
            return UWDataImport.UWData.UWUnits.WorldHeightToOriginal(worldY);
        }

        /// <summary>A heading in 256ths of a turn (0 north, clockwise) as a horizontal unit
        /// direction - UWHeadings.HeadingByteToDirection as a Vector3.</summary>
        public static Vector3 HeadingByteToDirection(int heading)
        {
            (float x, float z) = UWDataImport.UWData.UWHeadings.HeadingByteToDirection(heading);

            return new Vector3(x, 0f, z);
        }

        /// <summary>A heading value of the original in degrees. It is read WITHOUT sign: the
        /// reference stores it in a short, where heading 4 (i.e. 4 &lt;&lt; 13) wraps to -32768
        /// - as an angle that is the same 180 degrees.</summary>
        public static float AngleToDegrees(int angle)
        {
            return UWDataImport.UWData.UWUnits.AngleToDegrees(angle);
        }

        public static short DegreesToAngle(float degrees)
        {
            return UWDataImport.UWData.UWUnits.DegreesToAngle(degrees);
        }

        /// <summary>
        /// A pitch value of the original in degrees, with inverted sign.
        ///
        /// The reference rotates about its right axis by +(pitch / 32767) * PI. In its
        /// right-handed system, where the view looks along -Z, a positive value makes it look
        /// UP - its Roaming Sight therefore sets -1024 to look down. In Unity
        /// looking down is a POSITIVE pitch angle. So flip the sign.
        /// </summary>
        public static float PitchToDegrees(int pitch)
        {
            return UWDataImport.UWData.UWUnits.PitchToDegrees(pitch);
        }
    }
}
