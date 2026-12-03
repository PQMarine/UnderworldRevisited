namespace UWDataImport.UWData
{
	/// <summary>
	/// WHERE A THING OF THE LEVEL IS DRAWN, in world space (x east, y up, z north, our units): a free-lying object, a
	/// thing on a wall, a 3D model and a door each have their own rule on top of the spot of an eighth (UWUnits,
	/// UWPlacement). Engine-free since cleanup plan 2, phase D2 step W12b (2026-12-02; until then UWViewpoint.
	/// SubTileToWorld and four functions of UWObjectSpawner on the engine's vectors): the engine side converts
	/// (UWViewpoint.ToEngine), and the core can tell where a drawn thing stands (the picker, W10e). Every object of both
	/// games was compared value by value with the old functions in the running game before they went (smoke step
	/// 'placement'), and the places are pinned since (self-check group DrawnPlace).
	/// </summary>
	public static class UWDrawnPlace
	{
		/// <summary>The tiny offset against z-fighting, on both ground axes. It belongs to CREATING a visible body, not
		/// to the conversion - that is why Spot is without it; for a camera or a projectile start it would only be
		/// noise.</summary>
		public const float DrawOffset = 0.1f;

		/// <summary>
		/// For everything that hangs ON A WALL: writing plaques, wall decoration, switches,
		/// pillars, force fields - i.e. everything that goes through fSpawnDecal.
		///
		/// They need the other scale because their highest value has to reach the TILE EDGE:
		/// a writing plaque belongs on the wall, not eight units in front of it
		/// in the air. Nine times seven is 63, so practically the edge, and the scant
		/// remaining unit keeps it out of the wall surface.
		///
		/// Free-lying items need exactly the opposite (see UWWorldScale.SubTileStep) -
		/// they must NOT reach the edge, otherwise they get stuck in the neighbouring wall.
		/// Same number range, two purposes.
		///
		/// Confirmed by the user on a writing plaque on level 3, tile 23/8: it has
		/// ypos 7 with a solid neighbour tile to the north. With the scale for free
		/// items it floated in front of the wall (2026-09-06).
		/// </summary>
		public const float DecalSubTileScale = 9f;

		/// <summary>
		/// A 3D MODEL WHERE THE ORIGINAL'S DRAWING PUTS IT (per user 2026-11-19: a bridge on level 7 by SAVE3 flickered at
		/// its edge over the pillar it rests on, and reached into the next tile at its near end): the renderer places an
		/// object at (tile &lt;&lt; 8) + (xpos &lt;&lt; 5) + 16 (UnderworldExhumed GAMESORT.C, objxloc and objzloc), one unit
		/// further than the 0xF of the game's rules (UWWorldScale.SubTileOffset). The bridge model, 256 units from -112 to
		/// +144, covers exactly its tile there; a quarter unit off it stuck out on one side and fell short on the other, in
		/// the plane of a floor at its height. Only the models move (to 4 of our units within the eighth, the 0.1 draw offset
		/// included); the sprites and the rules keep their place.
		/// </summary>
		public const float ModelShift = (16f * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.SubTileOffset - DrawOffset;

		/// <summary>
		/// Where an object with this tile, sub-tile position and height lies in the world.
		///
		/// THE ONE PLACE where this formula lives. Until 2026-09-08 it was copied word for word
		/// in seven places - twice in the spawner, in the debugging code, twice in the level loader
		/// and twice in the trap system. The risk was not the scale, but
		/// the copies: whoever changes one of them does not change the others along with it.
		/// </summary>
		public static UWVector3 Spot(int piTileX, int piTileZ, UWObject pOObject)
		{
			return new UWVector3(
				UWUnits.SubTileToWorldAxis(piTileX, pOObject.XPos),
				UWUnits.ZPosToWorld(pOObject.ZPos),
				UWUnits.SubTileToWorldAxis(piTileZ, pOObject.YPos));
		}

		/// <summary>Like Spot, but with its own scale for the sub-tile position, counted from the tile's lower corner
		/// without the offset within the eighth - wall things need it, see DecalSubTileScale.</summary>
		public static UWVector3 Spot(int piTileX, int piTileZ, UWObject pOObject, float pfSubScale)
		{
			return new UWVector3(
				UWUnits.TileToWorldAxis(piTileX) + (pOObject.XPos * pfSubScale),
				UWUnits.ZPosToWorld(pOObject.ZPos),
				UWUnits.TileToWorldAxis(piTileZ) + (pOObject.YPos * pfSubScale));
		}

		/// <summary>Where a free-lying object is drawn: its spot, with the draw offset.</summary>
		public static UWVector3 Object(int piTileX, int piTileZ, UWObject pOObject)
		{
			return Spot(piTileX, piTileZ, pOObject) + new UWVector3(DrawOffset, 0f, DrawOffset);
		}

		/// <summary>Where a thing on a wall is drawn.
		///
		/// ALONG THE WALL the object stands where every object stands, with the offset
		/// within its eighth (see UWWorldScale.SubTileOffset) - the wall plate in front of Drog had to
		/// move 4 to 5 units along the wall (per user, 2026-09-17). ACROSS the wall the
		/// decal scale stays, so a plaque at 7 keeps touching the wall. Facing 0 and 4
		/// turn the quad to face along Z (wall runs along X), 2 and 6 along X; diagonal
		/// facings keep both axes as they were.</summary>
		public static UWVector3 Decal(int piTileX, int piTileZ, UWObject pOObject)
		{
			UWVector3 lOAt = Spot(piTileX, piTileZ, pOObject, DecalSubTileScale);

			if (pOObject.Heading == 0 || pOObject.Heading == 4)
				lOAt.X = UWUnits.SubTileToWorldAxis(piTileX, pOObject.XPos);
			else if (pOObject.Heading == 2 || pOObject.Heading == 6)
				lOAt.Z = UWUnits.SubTileToWorldAxis(piTileZ, pOObject.YPos);

			return lOAt + new UWVector3(DrawOffset, 0f, DrawOffset);
		}

		/// <summary>Where a 3D model is drawn, before a tile-wide one is centred on its tile (the spawner's
		/// fAlignFullTileModel): the object's place moved by ModelShift.</summary>
		public static UWVector3 Model(int piTileX, int piTileZ, UWObject pOObject)
		{
			return Object(piTileX, piTileZ, pOObject) + new UWVector3(ModelShift, 0f, ModelShift);
		}

		/// <summary>The middle of the eight sub-tiles, the reference point a door's sub-tile position counts from
		/// (measured in the original, see Door).</summary>
		public const float DefaultDoorSubTileReference = 3.5f;

		/// <summary>
		/// The world position of a door. Until now that was always the tile centre - doors were
		/// the only object type for which the object's sub-tile position was ignored.
		///
		/// That is noticeable because some doors do not sit centred at all: on level 1
		/// 19 of 33 are at 3/3, the rest at 0/4, 3/0, 3/1, 3/2, 3/5, 4/6, 4/7 and
		/// similar - one in three of the secret doors. The user reported it on the
		/// secret doors (2026-08-30): in the original some of them sit at the side of the tile
		/// instead of in the middle.
		///
		/// The shift is only ACROSS the door face, not sideways - a door sits further
		/// forward or further back in its tile, but always centred in the opening. Which
		/// axis that is follows from the facing direction.
		///
		/// The reference point is 3.5, i.e. the middle of the eight sub-tiles - measured
		/// in the original (user, 2026-08-30): the secret door on tile 35/58 has
		/// sub-tile 0 and stands exactly four wall texture pixels away from the tile edge.
		/// A wall texture is 64 pixels over 64 world units, so one pixel is one
		/// unit, and (0 - 3.5) times eight gives minus 28 - four units before the edge at
		/// 32. This also makes clear that the sub-tile number means the centre of an eighth-cell
		/// and not its edge.
		///
		/// pbUseSubTile false leaves the door on the tile's centre, pfReference is the reference point
		/// (DefaultDoorSubTileReference; both the editor's switches, UWSettings), pfHalfDepth half the thickness of the
		/// thickest door part, which keeps a door at the edge inside its tile.
		/// </summary>
		public static UWVector3 Door(int piTileX, int piTileZ, UWObject pOObject, bool pbUseSubTile, float pfReference, float pfHalfDepth)
		{
			UWVector3 lOTranslation = new UWVector3(UWUnits.TileCentreToWorldAxis(piTileX), 0f, UWUnits.TileCentreToWorldAxis(piTileZ));

			if (!pbUseSubTile)
				return lOTranslation;

			// Facing 2 and 6 means: the door face lies across the X axis, so the
			// X sub-tile position decides. Otherwise the Z axis.
			bool lbAlongX = pOObject.Heading == 2 || pOObject.Heading == 6;

			float lfOffset = ((lbAlongX ? pOObject.XPos : pOObject.YPos) - pfReference) * UWWorldScale.SubTileStep;

			// Safeguard in case the reference point is set to 4: then an edge door would lie
			// exactly on the tile edge and stick out beyond it by half its thickness.
			// With the measured value 3.5 the clamp never kicks in.
			float lfLimit = (UWWorldScale.TileSize * 0.5f) - pfHalfDepth;

			if (lfOffset < -lfLimit)
				lfOffset = -lfLimit;
			else if (lfOffset > lfLimit)
				lfOffset = lfLimit;

			if (lbAlongX)
				lOTranslation.X += lfOffset;
			else
				lOTranslation.Z += lfOffset;

			return lOTranslation;
		}
	}
}
