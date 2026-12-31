#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// The measures of our world, in one engine-free place, so every rule that needs a tile size
    /// can use them without reaching into the Unity build code.
    ///
    /// OUR WORLD UNIT is a quarter of the original's: a tile is 64 of ours and 256 of the
    /// original, a sub-tile step 8 against 32, a zpos step 2 against 8. See UWUnits for the
    /// conversions.
    /// </summary>
    public static class UWWorldScale
    {
        /// <summary>Tiles per map axis.</summary>
        public const int TilesPerAxis = 64;

        /// <summary>Edge length of a tile, and distance between two tile centres.</summary>
        public const float TileSize = 64f;

        /// <summary>Half the edge length of a tile. Tile n has its centre at n * TileSize, so its
        /// lower corner lies half a tile before that.</summary>
        public const float TileHalfSize = 32f;

        /// <summary>Height of the ceiling above height zero.</summary>
        public const float CeilingHeight = 256f;

        /// <summary>One sub-tile step (xpos/ypos 0 to 7): an eighth of a tile. In the original a
        /// tile is 256 units and a step 32, so exactly one eighth; the collision code uses the
        /// same unit (obj.xpos + (tileX &lt;&lt; 3)).
        ///
        /// THE HIGHEST VALUE THEREFORE DOES NOT REACH THE TILE EDGE: 7 times 8 is 56 out of 64,
        /// leaving eight units of clearance. That is exactly the point - an item at the edge of
        /// its tile would otherwise have its image stuck in the neighbouring wall. Example: the axe
        /// on level 3, tile 48/55, has xpos 7 and ypos 7, and the tile is solid both to the east and to the
        /// north; it must not be stuck in the wall, as it is not in the original. Things that hang ON A
        /// WALL use the 9 (UWDrawnPlace.DecalSubTileScale): a plaque has to reach the
        /// wall face.</summary>
        public const float SubTileStep = 8f;

        /// <summary>Where an object stands within its eighth: 0xF of the 32 original units of a
        /// step, 3.75 of our 8. The original computes a position as
        /// (tile &lt;&lt; 8) + (xpos &lt;&lt; 5) + 0xF (UnderworldGodot, taken from UW.EXE: object
        /// creation, projectiles, spells), the same for x and y. An
        /// object at xpos 7 lies at 59.75 of 64, still clear of the neighbouring wall (see
        /// the axe under SubTileStep).</summary>
        public const float SubTileOffset = 3.75f;

        /// <summary>One zpos step (0 to 127). A floor height level is 8 zpos steps, 16 units.</summary>
        public const float ZPosStep = 2f;

        /// <summary>One unit of the original in our units.</summary>
        public const float UnitsPerOriginalUnit = 0.25f;

        /// <summary>A full circle in the original's angle measure.</summary>
        public const float FullCircleUnits = 65536f;

        /// <summary>The eye above the feet: 0xA4 of the original's units, 41 of ours (Underworld
        /// Exhumed uw1 motion/PLAYMOVE.C get_eye, cPlayer->z = PN.z + 0xA4; the same in uw2).</summary>
        public const float EyeHeight = 0xA4 * UnitsPerOriginalUnit;

        /// <summary>
        /// THE VIEW'S OWN OFFSET FROM THE EYE.
        /// The player's camera is head_view (Underworld Exhumed uw1 3d/CAMERA.ASM; the only camera the
        /// game uses, docs/FINDINGS.md "One camera"): it turns its view record's offset vector by the eye's
        /// matrix (mm3x9t) and adds it to the eye. That record is UW.EXE's seg051:0006 (the view
        /// description at seg051:0000, which 104h selects): -8 across and 11 up, 0 along the view, in
        /// the original's units; its distance word at +1Eh is 0, so the vector stays as stored. So the
        /// picture is seen from 2 of our units left of the eye and 2.75 above it, turned with the
        /// view's pitch, whichever way the player looks.
        /// </summary>
        public const float ViewOffsetAcross = -8 * UnitsPerOriginalUnit;

        public const float ViewOffsetUp = 11 * UnitsPerOriginalUnit;
    }
}
