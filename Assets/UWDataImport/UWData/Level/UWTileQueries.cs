#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Questions about the tiles of a level that the rules ask: which tile a point lies in, how
    /// high the floor is there, whether it is water or lava, whether an item sinks, how far an item
    /// has to keep from edges and steps, and how far objects reach. Engine-free;
    /// UWSessionWorld keeps one per level.
    ///
    /// All positions are in our world units on the horizontal axes X (east) and Z (north).
    /// </summary>
    public sealed class UWTileQueries
    {
        private readonly UWLevel? _level;
        private readonly DataImport? _data;

        /// <summary>The player object; its radius is part of every trigger reach.</summary>
        public const int PlayerObjectId = 63;

        /// <summary>From this much higher floor at the neighbour an edge counts as a step, in world
        /// units - smaller than any real height step, larger than rounding errors.</summary>
        private const float StepEdgeTolerance = 0.5f;

        /// <summary>Nothing in the game is nested deeper than this; beyond it a container counts as
        /// unsinkable, so that nothing runs in circles.</summary>
        private const int MaxContainerDepth = 8;

        public UWTileQueries(UWLevel? level, DataImport? data, UWGameSession session)
        {
            _level = level;
            _data = data;
            Session = session;
        }

        /// <summary>The session the questions belong to: its random source rolls the culling range.</summary>
        public UWGameSession Session { get; }

        public UWLevel? Level => _level;

        /// <summary>The tile at these coordinates, null outside the map or without data -
        /// UWLevel.GetTile, tolerating a missing level.</summary>
        public UWTile? GetTile(int tileX, int tileZ)
        {
            return _level != null ? _level.GetTile(tileX, tileZ) : null;
        }

        /// <summary>
        /// Which tile a world point lies in, clamped to the map: UWUnits.WorldAxisToTile per axis,
        /// the FLOOR of the original's units (pos &gt;&gt; 8, as the motion core takes a tile),
        /// so a point exactly on a tile boundary belongs to the tile it starts. One conversion, the floor.
        /// </summary>
        public static UWTilePos WorldToTile(float worldX, float worldZ)
        {
            int last = UWWorldScale.TilesPerAxis - 1;

            return new UWTilePos(UWMath.Clamp(UWUnits.WorldAxisToTile(worldX), 0, last),
                UWMath.Clamp(UWUnits.WorldAxisToTile(worldZ), 0, last));
        }

        /// <summary>Which of the eight fixed spots (0..7) within the tile is closest to a world
        /// coordinate - the inverse of the object placement (sub-tile step, offset and the 0.1 draw
        /// offset of the spawner).</summary>
        public static ushort WorldToSubTile(float worldCoordinate, int tileIndex)
        {
            float withinTile = worldCoordinate - (tileIndex * UWWorldScale.TileSize) + UWWorldScale.TileHalfSize
                - 0.1f - UWWorldScale.SubTileOffset;

            int spot = UWUnits.RoundToInt(withinTile / UWWorldScale.SubTileStep);

            return (ushort)(spot < 0 ? 0 : (spot > 7 ? 7 : spot));
        }

        /// <summary>A world coordinate in eighths of a tile - tile times eight plus the sub-tile
        /// spot, the unit the original measures reach and closeness in (UWReachRules,
        /// UWCritterRules). One axis at a time: x for X, z for Y. THE STORED SPOT'S INVERSE:
        /// the spot an object at this coordinate was placed at (WorldToSubTile, nearest); the
        /// eighth cell a point lies in is WorldToEighthFloor. Its own inverse is
        /// UWUnits.EighthsToWorldAxis (the one eighth-spot formula).</summary>
        public static int WorldToEighths(float worldCoordinate)
        {
            int tile = UWMath.Clamp(UWUnits.RoundToInt(worldCoordinate / UWWorldScale.TileSize), 0,
                UWWorldScale.TilesPerAxis - 1);

            return UWReachRules.ToEighths(tile, WorldToSubTile(worldCoordinate, tile));
        }

        /// <summary>THE EIGHTH CELL A POINT LIES IN (0 to 7 within its tile), the original's
        /// (pos &gt;&gt; 5) &amp; 7 - how set_phys_data and the player's motion (PHYSICS.C) write a
        /// fine position from an exact one, and what the trespass trap reads for the player.
        /// The FLOOR of the point's position in the tile: a point 7.99 units past the tile's
        /// corner is still cell 0, where WorldToSubTile (the stored spot an object was placed at,
        /// nearest) would answer 1. Both stay, each named for its purpose.
        /// Pairs with UWUnits.WorldAxisToTile for the tile.</summary>
        public static int WorldToEighthFloor(float worldCoordinate)
        {
            return UWRounding.Floor((worldCoordinate + UWWorldScale.TileHalfSize) / UWWorldScale.SubTileStep) & 7;
        }

        /// <summary>Whether the culling test (the liquids' range 0x0A, rolled anew) takes this
        /// object - what UWScatterRules does with an object no spot was found for.</summary>
        public bool Culls(int objectId, int quantity)
        {
            return SinksAtRange(objectId, quantity, UWLiquidCulling.RollRange(Session.Random));
        }

        /// <summary>Whether this tile holds water: its floor texture is water in TERRAIN.DAT
        /// (uw-formats.txt 4.9, value 0x0010; in UW1 floor textures 16 and 17).</summary>
        public bool IsWaterTile(UWTile tile)
        {
            return _data != null
                && _data.GameData.Terrain.IsWaterFloor(tile.TextureFloor);
        }

        /// <summary>Whether this tile carries lava - TERRAIN.DAT value 0x0020, in UW1 the floor
        /// textures 23 to 25 on levels 6 to 9.</summary>
        public bool IsLavaTile(UWTile tile)
        {
            return _data != null
                && _data.GameData.Terrain.IsLavaFloor(tile.TextureFloor);
        }

        /// <summary>Floor that can swallow a dropped item.</summary>
        public bool IsDestructiveTile(UWTile tile)
        {
            return IsWaterTile(tile) || IsLavaTile(tile);
        }

        /// <summary>The first and last wall picture object (0x16D-0x16F, "special tmap obj").</summary>
        public const int FirstWallPictureId = 0x16D;

        public const int LastWallPictureId = 0x16F;

        /// <summary>
        /// Whether the map marks this tile as a stair (automap display 0xC). In the original the
        /// object renderer sets the marker (dseg_54F = 3) while it draws a wall picture 0x16D-0x16F
        /// whose wall texture is stairs up or down in TERRAIN.DAT (3 or 4, table 720C) - nothing
        /// else does (render type 3, minor class 2, see render-order.md). Only such pictures are looked at, so a
        /// move trigger with a teleport to another level is no stair: the water hole on
        /// level 1 at 47/53 (a trigger into level 2, no picture) shows no stair marker.
        /// A hidden picture is not drawn and marks nothing.
        /// </summary>
        public bool HasStairMarker(UWTile tile)
        {
            if (tile == null || _data == null)
                return false;

            foreach (UWObject obj in tile.ObjectsInTile)
            {
                if (obj == null || obj.IsHidden || obj.Texture == null
                    || obj.ID < FirstWallPictureId || obj.ID > LastWallPictureId)
                    continue;

                // The second game: the texture's terrain word, bits 0-2, 3 or 4 (Underworld Exhumed uw2
                // 3d/DRAWOBJ.C:251, TxmTerr[owner] & 7; UW2 plan phase 2 step 4).
                if (_data.GameData.Terrain.Uw2 != null)
                {
                    int mark = _data.GameData.Terrain.Uw2.Mark(obj.Texture.Index);

                    if (mark == UWAutomapCode.Uw2StairsMarkUp || mark == UWAutomapCode.Uw2StairsMarkDown)
                        return true;

                    continue;
                }

                UWTerrain.TerrainType terrain = _data.GameData.Terrain.GetWallTerrain(obj.Texture.Index);

                if (terrain == UWTerrain.TerrainType.StairsUp || terrain == UWTerrain.TerrainType.StairsDown)
                    return true;
            }

            return false;
        }

        /// <summary>Whether this kind of item sinks in water or lava, with its OWN roll of the
        /// culling range (UWLiquidCulling). If COMOBJ.DAT does not know the object, it stays -
        /// better one item too many in the world than one lost for good.</summary>
        public bool SinksInLiquid(int objectId)
        {
            return SinksAtRange(objectId, 1, UWLiquidCulling.RollRange(Session.Random));
        }

        /// <summary>One object against an already rolled range - see UWLiquidCulling.</summary>
        private bool SinksAtRange(int objectId, int quantity, int range)
        {
            UWCommonObjectProperties.Entry entry;

            return _data != null
                && _data.GameData.CommonObjectProperties.TryGet(objectId, out entry)
                && UWLiquidCulling.Swallows(entry.CullingPriority, quantity, range);
        }

        /// <summary>Whether lava spares this object before any culling (UWLiquidCulling.SparedByLava):
        /// quality class 3 or fire-resistant. An unknown object is spared too.</summary>
        public bool SparedByLava(int objectId)
        {
            UWCommonObjectProperties.Entry entry;

            return _data == null
                || !_data.GameData.CommonObjectProperties.TryGet(objectId, out entry)
                || UWLiquidCulling.SparedByLava(entry.QualityClass, entry.Resistances);
        }

        /// <summary>Whether the floor of this tile takes this object placed there: lava first spares
        /// what SparedByLava says, then both liquids cull (SinksInLiquid). A THROWN object is not
        /// decided here: its landing and the collisions after it each roll on the motion
        /// core (UWMobileObjectMotion, the value rule UWLiquidCulling.Swallows).</summary>
        public bool TileSwallows(UWTile tile, UWObject obj)
        {
            if (obj == null || !IsDestructiveTile(tile))
                return false;

            if (IsLavaTile(tile))
                return !SparedByLava(obj.ID) && SinksInLiquid(obj);

            return SinksInLiquid(obj);
        }

        /// <summary>
        /// Like SinksInLiquid(id), but with contents: a container only sinks if everything in it
        /// sinks too, containers inside included. A bag with a talisman stays out of the
        /// lava, as in the original, whose test walks the contents chain
        /// (ObjectCullingTest_seg027_2861_1A6 through RunCodeOnObjectChain_seg027_117).
        ///
        /// THE RANGE IS ROLLED ONCE for the whole landing and handed down, as the original keeps
        /// it in GlobalCullingRange for the whole test.
        /// </summary>
        public bool SinksInLiquid(UWObject obj, int depth = 0)
        {
            return SinksWithContentsAtRange(obj, UWLiquidCulling.RollRange(Session.Random), depth);
        }

        private bool SinksWithContentsAtRange(UWObject obj, int range, int depth)
        {
            // WORD 0 BIT 13 PROTECTS OUTRIGHT, the object and anything holding it: chkTenacious
            // (UnderworldExhumed obj/OBJECTS.C) asks it first, Obj_Elem_Fate for the object and its
            // chain.
            // The count only where the quantity field is one (chkTenacious: is_quant and not LINK_SPECIAL). A special
            // property (512 and up: a potion's spell, a scroll's text) is no pile, so such a thing put down in water or lava
            // still sinks by its own rule (the djinn quest's basilisk oil in the mud).
            if (obj.DoorDirection
                || !SinksAtRange(obj.ID, obj.StackCount, range))
                return false;

            if (depth > MaxContainerDepth)
                return false;

            foreach (UWObject item in obj.Contents)
            {
                if (item != null && !SinksWithContentsAtRange(item, range, depth + 1))
                    return false;
            }

            return true;
        }

        /// <summary>Floor height under a world point, interpolated on a slope; zero outside the level
        /// or without a tile.</summary>
        public float FloorHeightAt(float worldX, float worldZ)
        {
            if (_level == null)
                return 0f;

            UWTilePos tile = WorldToTile(worldX, worldZ);
            UWTile? at = GetTile(tile.X, tile.Y);

            return at == null ? 0f : FloorHeightAt(at, worldX, worldZ, tile.X, tile.Y);
        }

        /// <summary>
        /// Floor height at a world point within a given tile - on a slope linearly between
        /// FloorHeight (low edge) and FloorHeight + Slope (high edge) across the tile, as the floor
        /// mesh does. A thrown item placed at the flat FloorHeight would otherwise stick in a slope
        /// (confirmed from the original).
        /// </summary>
        public static float FloorHeightAt(UWTile tile, float worldX, float worldZ, int tileX, int tileZ)
        {
            if (tile.Slope == 0)
                return tile.FloorHeight;

            float localX = Math.Clamp((worldX - UWUnits.TileToWorldAxis(tileX)) / UWWorldScale.TileSize, 0f, 1f);
            float localZ = Math.Clamp((worldZ - UWUnits.TileToWorldAxis(tileZ)) / UWWorldScale.TileSize, 0f, 1f);

            switch (tile.TileType)
            {
                case UWTile.TileTypeEnum.slope_n: return tile.FloorHeight + (tile.Slope * localZ);
                case UWTile.TileTypeEnum.slope_s: return tile.FloorHeight + (tile.Slope * (1f - localZ));
                case UWTile.TileTypeEnum.slope_e: return tile.FloorHeight + (tile.Slope * localX);
                case UWTile.TileTypeEnum.slope_w: return tile.FloorHeight + (tile.Slope * (1f - localX));
                default: return tile.FloorHeight;
            }
        }

        /// <summary>Whether a sub-tile spot (0..7 each) lies on the open half of its tile - every
        /// spot of an open tile or a slope, none of a solid one, and on a diagonal the side named
        /// by its type (y counts north). The same halves the random roll of a spot used
        /// scatters into.</summary>
        public static bool IsSubTileInOpenHalf(UWTile.TileTypeEnum type, int x, int y)
        {
            switch (type)
            {
                case UWTile.TileTypeEnum.solid: return false;
                case UWTile.TileTypeEnum.diagonal_ne: return y >= 7 - x;
                case UWTile.TileTypeEnum.diagonal_se: return y < x;
                case UWTile.TileTypeEnum.diagonal_nw: return y >= x;
                case UWTile.TileTypeEnum.diagonal_sw: return y < 8 - x;
                default: return true;
            }
        }

        /// <summary>Slopes and diagonals: floors on which an item cannot simply lie flat.</summary>
        public static bool IsUnevenFloor(UWTile.TileTypeEnum type)
        {
            switch (type)
            {
                case UWTile.TileTypeEnum.slope_n:
                case UWTile.TileTypeEnum.slope_e:
                case UWTile.TileTypeEnum.slope_s:
                case UWTile.TileTypeEnum.slope_w:
                case UWTile.TileTypeEnum.diagonal_se:
                case UWTile.TileTypeEnum.diagonal_sw:
                case UWTile.TileTypeEnum.diagonal_ne:
                case UWTile.TileTypeEnum.diagonal_nw:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Pulls a sub-tile spot (0..7) away from blocked edges by the item radius in eighths: a
        /// solid neighbour, and with includeSteps also a neighbour whose floor is higher at the
        /// shared edge (a ramp that joins flush does not count). If a corner reaches into a blocked
        /// diagonal neighbour, the spot moves aside on the X axis, like the original does for
        /// creatures.
        /// </summary>
        public void KeepClearOfEdges(int tileX, int tileZ, ref int x, ref int y, int radius, bool includeSteps)
        {
            if (_level == null)
                return;

            if (IsEdgeBlocked(tileX, tileZ, -1, 0, includeSteps))
                x = Math.Max(x, radius);

            if (IsEdgeBlocked(tileX, tileZ, 1, 0, includeSteps))
                x = Math.Min(x, 7 - radius);

            if (IsEdgeBlocked(tileX, tileZ, 0, -1, includeSteps))
                y = Math.Max(y, radius);

            if (IsEdgeBlocked(tileX, tileZ, 0, 1, includeSteps))
                y = Math.Min(y, 7 - radius);

            for (int cornerY = -1; cornerY <= 1; cornerY += 2)
            {
                bool reachesY = cornerY < 0 ? y - radius < 0 : y + radius > 7;

                if (!reachesY)
                    continue;

                if (x - radius < 0 && IsEdgeBlocked(tileX, tileZ, -1, cornerY, includeSteps))
                    x = radius;

                if (x + radius > 7 && IsEdgeBlocked(tileX, tileZ, 1, cornerY, includeSteps))
                    x = 7 - radius;
            }

            x = x < 0 ? 0 : (x > 7 ? 7 : x);
            y = y < 0 ? 0 : (y > 7 ? 7 : y);
        }

        /// <summary>Whether something is in the way behind the edge (or corner) in direction
        /// dx/dz - see KeepClearOfEdges.</summary>
        public bool IsEdgeBlocked(int tileX, int tileZ, int dx, int dz, bool includeSteps)
        {
            int neighbourX = tileX + dx;
            int neighbourZ = tileZ + dz;

            // Outside the map counts as blocked, like a solid tile.
            UWTile? neighbour = GetTile(neighbourX, neighbourZ);

            if (neighbour == null || neighbour.TileType == UWTile.TileTypeEnum.solid)
                return true;

            if (!includeSteps)
                return false;

            UWTile? own = GetTile(tileX, tileZ);

            if (own == null)
                return false;

            // The point on the shared edge (or corner), measured in both tiles.
            float edgeX = UWUnits.TileToWorldAxis(tileX)
                + (dx < 0 ? 0f : dx > 0 ? UWWorldScale.TileSize : UWWorldScale.TileHalfSize);
            float edgeZ = UWUnits.TileToWorldAxis(tileZ)
                + (dz < 0 ? 0f : dz > 0 ? UWWorldScale.TileSize : UWWorldScale.TileHalfSize);

            float neighbourFloor = FloorHeightAt(neighbour, edgeX, edgeZ, neighbourX, neighbourZ);
            float ownFloor = FloorHeightAt(own, edgeX, edgeZ, tileX, tileZ);

            return neighbourFloor > ownFloor + StepEdgeTolerance;
        }

        /// <summary>The game data the queries read.</summary>
        public DataImport? Data => _data;

        /// <summary>
        /// Removes an object from its tile list WITHOUT touching any display - for a creature that
        /// dies: its death animation may still run, but in the data it is gone. Otherwise it would
        /// be back on re-entering the level and in the save game. The tile lists change in
        /// UWWorldEdit alone; this is its data half, without the
        /// slot release of UWWorldEdit.Forget.
        /// </summary>
        public bool ForgetObjectData(UWObject obj)
        {
            return UWWorldEdit.Unlink(this, obj);
        }

        /// <summary>
        /// Moves an object into the list of another tile - when a creature has walked on. If it
        /// stays on its tile, the order stays as well. Whatever is in no list is not re-inserted.
        /// UWWorldEdit.Relink, the data half of UWWorldEdit.Move.
        /// </summary>
        public void MoveObjectData(UWObject obj, int tileX, int tileZ)
        {
            UWWorldEdit.Relink(this, obj, tileX, tileZ);
        }

        /// <summary>The tile in whose list an object is. First the one it records itself, then all -
        /// a creature may have walked on without its data knowing.</summary>
        public UWTile? FindTileHolding(UWObject obj)
        {
            if (obj == null || _level == null)
                return null;

            UWTile? own = GetTile(obj.TileX, obj.TileY);

            if (own != null && own.ObjectsInTile.Contains(obj))
                return own;

            foreach (UWTile tile in _level.TileData)
            {
                if (tile != null && tile.ObjectsInTile != null && tile.ObjectsInTile.Contains(obj))
                    return tile;
            }

            return null;
        }

        /// <summary>The distance an object kind keeps from edges (UWPlacement.ClampRadius of its COMOBJ radius);
        /// UWPlacement.MinRadius for an unknown kind or no kind at all (objectId below zero).</summary>
        public int PlacementRadius(int objectId)
        {
            return UWPlacement.ClampRadius(objectId >= 0 ? ObjectRadius(objectId) : 0);
        }

        /// <summary>
        /// The original's scatter around a point in eighths (UWScatterRules.TryPickSpot: up to 24
        /// rolls within the radius, the first that fits) with the tile fit of UWPlacement.FootprintFits for
        /// an object of this radius, and an optional further condition of the host (the
        /// clearance from world containers a spilled barrel keeps). False when none of the rolls
        /// fits - x and y are then the point itself, and the caller lets the culling test
        /// decide (Culls).
        /// </summary>
        public bool TryScatter(int centreX, int centreY, int radiusEighths, int objectRadius, float pointHeight,
            Func<int, int, bool>? alsoFits, out int x, out int y, bool stayCentered = false)
        {
            return Session.ScatterRules.TryPickSpot(centreX, centreY, radiusEighths,
                (atX, atY) => UWPlacement.FootprintFits(_level, atX, atY, objectRadius, pointHeight)
                    && (alsoFits == null || alsoFits(atX, atY)),
                out x, out y, stayCentered);
        }

        /// <summary>Radius of an object in eighths of a tile from COMOBJ.DAT, 0 if unknown.</summary>
        public int ObjectRadius(int objectId)
        {
            UWCommonObjectProperties.Entry entry;

            if (_data == null
                || !_data.GameData.CommonObjectProperties.TryGet(objectId, out entry))
                return 0;

            return entry.Radius;
        }

        /// <summary>
        /// How far a trigger reaches, per axis in world units: its own radius plus that of the
        /// player, in eighths. For the a_move trigger (2 + 2) * 8 = 32, half a tile in each
        /// direction. Without an entry half a tile - better too generous than a trigger that never
        /// fires.
        /// </summary>
        public float TriggerReach(int objectId)
        {
            int radius = ObjectRadius(objectId);

            if (radius <= 0)
                return UWWorldScale.TileHalfSize;

            return (radius + ObjectRadius(PlayerObjectId)) * UWWorldScale.SubTileStep;
        }

        /// <summary>
        /// THE ORIGINAL'S CONTACT TEST, in eighth cells (see ScanForCollisions_seg026_BF6 in UWMotionCore, and
        /// see CreateColllisionRecord_seg026_A60 in UWMotionCore): the trigger's box is its
        /// cell +- its radius, the player's his cell +- (his radius - 1) - a creature mover is taken
        /// one eighth narrower - and they touch when the boxes overlap on both axes, i.e. when the
        /// cells differ by at most radius + player radius - 1 per axis: 3 for the a_move trigger.
        /// The world reach above (4 eighths) is the generous pre-filter the volume uses; the
        /// test itself counts cells.
        /// </summary>
        public int TriggerReachCells(int objectId)
        {
            int radius = ObjectRadius(objectId);

            if (radius <= 0)
                return 4;

            int player = ObjectRadius(PlayerObjectId);

            return radius + (player > 0 ? player - 1 : 0);
        }
    }
}
