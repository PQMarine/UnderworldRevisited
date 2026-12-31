#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHERE A THING OF THE LEVEL IS DRAWN, in world space (x east, y up, z north, our units): a free-lying object, a
    /// thing on a wall, a 3D model and a door each have their own rule on top of the spot of an eighth (UWUnits,
    /// UWPlacement). Engine-free: the engine side converts (UWViewpoint.ToEngine), and the core can tell where a drawn
    /// thing stands (the picker). The places are pinned by the self-check group DrawnPlace.
    /// </summary>
    public static class UWDrawnPlace
    {
        /// <summary>The tiny offset against z-fighting, on both ground axes. It belongs to CREATING a visible body, not
        /// to the conversion - that is why Spot is without it; for a camera or a projectile start it would only be
        /// noise.</summary>
        public const float DrawOffset = 0.1f;

        /// <summary>
        /// For everything that hangs ON A WALL: writing plaques, wall decoration, switches, pillars, force fields - i.e.
        /// everything that goes through SpawnDecal.
        ///
        /// They need the other scale because their highest value has to reach the TILE EDGE: a writing plaque belongs on the
        /// wall, not eight units in front of it in the air. Nine times seven is 63, so practically the edge, and the scant
        /// remaining unit keeps it out of the wall surface.
        ///
        /// Free-lying items need exactly the opposite (see UWWorldScale.SubTileStep) - they must NOT reach the edge,
        /// otherwise they get stuck in the neighbouring wall. Same number range, two purposes.
        ///
        /// Example: a writing plaque on level 3, tile 23/8 has ypos 7 with a solid neighbour tile to the north. With the
        /// scale for free items it would float in front of the wall.
        /// </summary>
        public const float DecalSubTileScale = 9f;

        /// <summary>
        /// A 3D MODEL WHERE THE ORIGINAL'S DRAWING PUTS IT (example: the bridge on level 7 by SAVE3, which rests on a pillar
        /// and must not reach into the next tile at its near end): the renderer places an object at (tile &lt;&lt; 8) + (xpos
        /// &lt;&lt; 5) + 16 (UnderworldExhumed GAMESORT.C, objxloc and objzloc), one unit further than the 0xF of the game's
        /// rules (UWWorldScale.SubTileOffset). The bridge model, 256 units from -112 to +144, covers exactly its tile there;
        /// a quarter unit off it would stick out on one side and fall short on the other, in the plane of a floor at its
        /// height. Only the models move (to 4 of our units within the eighth, the 0.1 draw offset included); the sprites and
        /// the rules keep their place.
        /// </summary>
        public const float ModelShift = (16f * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.SubTileOffset - DrawOffset;

        /// <summary>
        /// Where an object with this tile, sub-tile position and height lies in the world.
        ///
        /// THE ONE PLACE where this formula lives, so that a change cannot miss a copy.
        /// </summary>
        public static UWVector3 Spot(int tileX, int tileZ, UWObject obj)
        {
            return new UWVector3(
                UWUnits.SubTileToWorldAxis(tileX, obj.XPos),
                UWUnits.ZPosToWorld(obj.ZPos),
                UWUnits.SubTileToWorldAxis(tileZ, obj.YPos));
        }

        /// <summary>Like Spot, but with its own scale for the sub-tile position, counted from the tile's lower corner
        /// without the offset within the eighth - wall things need it, see DecalSubTileScale.</summary>
        public static UWVector3 Spot(int tileX, int tileZ, UWObject obj, float subScale)
        {
            return new UWVector3(
                UWUnits.TileToWorldAxis(tileX) + (obj.XPos * subScale),
                UWUnits.ZPosToWorld(obj.ZPos),
                UWUnits.TileToWorldAxis(tileZ) + (obj.YPos * subScale));
        }

        /// <summary>Where a free-lying object is drawn: its spot, with the draw offset.</summary>
        public static UWVector3 Object(int tileX, int tileZ, UWObject obj)
        {
            return Spot(tileX, tileZ, obj) + new UWVector3(DrawOffset, 0f, DrawOffset);
        }

        /// <summary>Where a thing on a wall is drawn.
        ///
        /// ALONG THE WALL the object stands where every object stands, with the offset within its eighth (see
        /// UWWorldScale.SubTileOffset) - the wall plate in front of Drog is 4 to 5 units along the wall from the tile's
        /// middle. ACROSS the wall the decal scale stays, so a plaque at 7 keeps touching the wall. Facing 0 and 4
        /// turn the quad to face along Z (wall runs along X), 2 and 6 along X; diagonal
        /// facings keep both axes as they were.</summary>
        public static UWVector3 Decal(int tileX, int tileZ, UWObject obj)
        {
            UWVector3 at = Spot(tileX, tileZ, obj, DecalSubTileScale);

            if (obj.Heading == 0 || obj.Heading == 4)
                at.X = UWUnits.SubTileToWorldAxis(tileX, obj.XPos);
            else if (obj.Heading == 2 || obj.Heading == 6)
                at.Z = UWUnits.SubTileToWorldAxis(tileZ, obj.YPos);

            return at + new UWVector3(DrawOffset, 0f, DrawOffset);
        }

        /// <summary>Where a 3D model is drawn, before a tile-wide one is centred on its tile (the spawner's
        /// AlignFullTileModel): the object's place moved by ModelShift.</summary>
        public static UWVector3 Model(int tileX, int tileZ, UWObject obj)
        {
            return Object(tileX, tileZ, obj) + new UWVector3(ModelShift, 0f, ModelShift);
        }

        /// <summary>The middle of the eight sub-tiles, the reference point a door's sub-tile position counts from
        /// (measured in the original, see Door).</summary>
        public const float DefaultDoorSubTileReference = 3.5f;

        /// <summary>
        /// The world position of a door. The object's sub-tile position counts: some doors do not sit centred at all. On
        /// level 1, 19 of 33 are at 3/3, the rest at 0/4, 3/0, 3/1, 3/2, 3/5, 4/6, 4/7 and similar - one in three of the
        /// secret doors sit at the side of the tile instead of in the middle in the original.
        ///
        /// The shift is only ACROSS the door face, not sideways - a door sits further forward or further back in its tile,
        /// but always centred in the opening. Which axis that is follows from the facing direction.
        ///
        /// The reference point is 3.5, i.e. the middle of the eight sub-tiles - measured in the original: the secret door on
        /// tile 35/58 has sub-tile 0 and stands exactly four wall texture pixels away from the tile edge. A wall texture is
        /// 64 pixels over 64 world units, so one pixel is one unit, and (0 - 3.5) times eight gives minus 28 - four units
        /// before the edge at 32. This also makes clear that the sub-tile number means the centre of an eighth-cell and not
        /// its edge.
        ///
        /// useSubTile false leaves the door on the tile's centre, reference is the reference point
        /// (DefaultDoorSubTileReference; both the editor's switches, UWSettings), halfDepth half the thickness of the
        /// thickest door part, which keeps a door at the edge inside its tile.
        /// </summary>
        public static UWVector3 Door(int tileX, int tileZ, UWObject door, bool useSubTile, float reference, float halfDepth)
        {
            UWVector3 translation = new UWVector3(UWUnits.TileCentreToWorldAxis(tileX), 0f, UWUnits.TileCentreToWorldAxis(tileZ));

            if (!useSubTile)
                return translation;

            // Facing 2 and 6 means: the door face lies across the X axis, so the
            // X sub-tile position decides. Otherwise the Z axis.
            bool alongX = door.Heading == 2 || door.Heading == 6;

            float offset = ((alongX ? door.XPos : door.YPos) - reference) * UWWorldScale.SubTileStep;

            // Safeguard in case the reference point is set to 4: then an edge door would lie
            // exactly on the tile edge and stick out beyond it by half its thickness.
            // With the measured value 3.5 the clamp never kicks in.
            float limit = (UWWorldScale.TileSize * 0.5f) - halfDepth;

            if (offset < -limit)
                offset = -limit;
            else if (offset > limit)
                offset = limit;

            if (alongX)
                translation.X += offset;
            else
                translation.Z += offset;

            return translation;
        }
    }
}
