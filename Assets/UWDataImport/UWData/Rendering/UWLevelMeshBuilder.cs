#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Builds the static architecture of a level - floor, ceiling and
    /// walls - from its tile data as a handful of chunk meshes.
    ///
    /// Instead of one GameObject per face (with its own mesh, material, texture and
    /// MeshCollider, which meant roughly 6000 to 10000 objects per level with around 1800
    /// walkable tiles), 16 chunks remain.
    ///
    /// ENGINE-FREE: the streams of every level of both games are pinned by the self-check
    /// group ChunkGeometry. The engine only makes meshes from them (UWLevelAssembler); which
    /// chunks a change of the tiles touches is UWTileGeometrySignatures'.
    /// </summary>
    public sealed class UWLevelMeshBuilder
    {
        /// <summary>First slice with floor textures in the shared Texture2DArray.</summary>
        private readonly int _floorSliceOffset;

        private readonly UWLevel _level;

        /// <summary>The level has no ceiling (the second game's unlit levels, UWDarknessUw2.IsUnlitLevel).</summary>
        private readonly bool _noCeiling;
        private UWChunkGeometry[] _chunks = Array.Empty<UWChunkGeometry>();

        private int _currentTileIndex;
        private int _adjacentTileIndex;

        private UWTile CurrentTile
        {
            get { return _level.TileData[_currentTileIndex]; }
        }

        private UWTile AdjacentTile
        {
            get { return _level.TileData[_adjacentTileIndex]; }
        }

        private UWTile NorthTile
        {
            get { return Tile(CurrentTile.NorthTile); }
        }

        private UWTile EastTile
        {
            get { return Tile(CurrentTile.EastTile); }
        }

        private UWTile SouthTile
        {
            get { return Tile(CurrentTile.SouthTile); }
        }

        private UWTile WestTile
        {
            get { return Tile(CurrentTile.WestTile); }
        }

        private UWLevelMeshBuilder(IUWGameProfile game, UWLevel level, int floorSliceOffset)
        {
            _level = level;
            _noCeiling = game.Facts.Terrain.UnlitLevelsWithoutCeiling && UWDarknessUw2.IsUnlitLevel(level.LevelNumber);
            _floorSliceOffset = floorSliceOffset;
        }

        /// <param name="game">The game the level belongs to.</param>
        /// <param name="floorSliceOffset">First slice with floor textures, see UWTextureArrayBuilder.</param>
        public static UWChunkGeometry[] Build(IUWGameProfile game, UWLevel level, int floorSliceOffset)
        {
            return new UWLevelMeshBuilder(game, level, floorSliceOffset).BuildChunks(null);
        }

        /// <summary>Only the chunks marked (UWLevelPicture's rebuild after a floor change): every tile of
        /// them as a whole build makes it, the others left empty.</summary>
        public static UWChunkGeometry[] Build(IUWGameProfile game, UWLevel level, int floorSliceOffset, bool[] chunks)
        {
            return new UWLevelMeshBuilder(game, level, floorSliceOffset).BuildChunks(chunks);
        }

        /// <summary>The chunk a tile's faces go to, as an index into Build's array.</summary>
        public static int ChunkIndexOf(int tileX, int tileZ)
        {
            int chunksPerAxis = UWWorldScale.TilesPerAxis / UWChunkGeometry.ChunkSizeInTiles;

            return ((tileZ / UWChunkGeometry.ChunkSizeInTiles) * chunksPerAxis) + (tileX / UWChunkGeometry.ChunkSizeInTiles);
        }

        /// <summary>
        /// Neighbour access with range check. At the level edge the neighbour indices run out
        /// of the array; in the original this went unchecked, because the edge tiles are solid
        /// and the cases never occurred.
        /// </summary>
        private UWTile Tile(int tileIndex)
        {
            if (tileIndex < 0 || tileIndex >= _level.TileData.Length)
                return CurrentTile;

            return _level.TileData[tileIndex];
        }

        private UWChunkGeometry[] BuildChunks(bool[]? chunks)
        {
            int chunksPerAxis = UWWorldScale.TilesPerAxis / UWChunkGeometry.ChunkSizeInTiles;
            _chunks = new UWChunkGeometry[chunksPerAxis * chunksPerAxis];

            for (int z = 0; z < chunksPerAxis; z++)
            {
                for (int x = 0; x < chunksPerAxis; x++)
                    _chunks[z * chunksPerAxis + x] = new UWChunkGeometry(x, z);
            }

            for (int z = 0; z < UWWorldScale.TilesPerAxis; z++)
            {
                for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                {
                    if (chunks != null && !chunks[ChunkIndexOf(x, z)])
                        continue;

                    _currentTileIndex = new UWTilePos(x, z).Index;

                    if (CurrentTile.TileType == UWTile.TileTypeEnum.solid)
                        continue;

                    AddTile(x, z);
                }
            }

            return _chunks;
        }

        private UWChunkGeometry GetChunk(int xPos, int zPos)
        {
            int chunksPerAxis = UWWorldScale.TilesPerAxis / UWChunkGeometry.ChunkSizeInTiles;
            int chunkX = xPos / UWChunkGeometry.ChunkSizeInTiles;
            int chunkZ = zPos / UWChunkGeometry.ChunkSizeInTiles;

            return _chunks[chunkZ * chunksPerAxis + chunkX];
        }

        private void AddTile(int xPos, int zPos)
        {
            AddFloorAndCeiling(xPos, zPos);

            float top = float.NaN;
            float bottom = float.NaN;

            for (int side = 0; side < 4; side++)
            {
                if (CurrentTile.AdjacentTileIndices[side] >= 0 && CurrentTile.AdjacentTileIndices[side] < 4096)
                {
                    _adjacentTileIndex = CurrentTile.AdjacentTileIndices[side];

                    GetHeights(side, ref top, ref bottom);

                    if (top < bottom)
                        continue;

                    AddStraightWall(xPos, zPos, side, top, bottom);
                }
            }

            // Outside the side loop: the diagonal wall does not depend on the neighbours,
            // and a tile whose four sides are all skipped (map edge,
            // or top < bottom) would otherwise never get it.
            AddDiagonalWall(xPos, zPos);
        }

        private void GetHeights(int side, ref float top, ref float bottom)
        {
            top = UWWorldScale.CeilingHeight;
            bottom = CurrentTile.FloorHeight;

            if (AdjacentTile.TileType != UWTile.TileTypeEnum.solid && AdjacentTile.FloorHeight + AdjacentTile.Slope > CurrentTile.FloorHeight)
            {
                // A solid neighbour is already excluded by the condition above, so it is not tested again here.
                if ((AdjacentTile.TileType == UWTile.TileTypeEnum.diagonal_ne && (side == 0 || side == 1))
                    || (AdjacentTile.TileType == UWTile.TileTypeEnum.diagonal_nw && (side == 0 || side == 3))
                    || (AdjacentTile.TileType == UWTile.TileTypeEnum.diagonal_se && (side == 2 || side == 1))
                    || (AdjacentTile.TileType == UWTile.TileTypeEnum.diagonal_sw && (side == 2 || side == 3))
                    || ((CurrentTile.TileType == UWTile.TileTypeEnum.diagonal_ne || CurrentTile.TileType == UWTile.TileTypeEnum.diagonal_nw) && (AdjacentTile.TileType == UWTile.TileTypeEnum.diagonal_se || AdjacentTile.TileType == UWTile.TileTypeEnum.diagonal_sw))
                    )
                    return;

                if (CurrentTile.TileType == UWTile.TileTypeEnum.open &&
                    ((WestTile.TileType == UWTile.TileTypeEnum.slope_e && side == 3) ||
                    (SouthTile.TileType == UWTile.TileTypeEnum.slope_n && side == 2) ||
                    (NorthTile.TileType == UWTile.TileTypeEnum.slope_s && side == 0) ||
                    (EastTile.TileType == UWTile.TileTypeEnum.slope_w && side == 1)))
                {
                    top = AdjacentTile.FloorHeight + AdjacentTile.Slope;
                }
                else
                    top = AdjacentTile.FloorHeight;
            }
        }

        /// <summary>
        /// Floor and ceiling of a tile.
        ///
        /// THE FLOOR UVS ARE FLIPPED IN V (V=0 at the +z edge, V=1 at the -z edge). The ceiling
        /// uses the same V direction and differs only by a mirror in U. Reason: the textures are
        /// row-flipped when baked, because row 0 of the source is at the top and Unity starts
        /// at the bottom (see UWTextureArrayBuilder.GetPixels). For walls that is right, for
        /// floors it turns the texture upside down.
        ///
        /// Example: floor texture 39 on tile 7/52 of level 3 shows a shoreline and carries its
        /// water colours exclusively in image rows 16 to 31, i.e. at the bottom. The tile's
        /// surroundings slope down towards LARGER y - that is where the water is - while towards
        /// smaller y rock rises. Without the flip the water half ends up on the rock side.
        ///
        /// Most floor textures do not show this, they are too symmetrical.
        /// </summary>
        private void AddFloorAndCeiling(int xPos, int zPos)
        {
            UWVector3[]? verticesFloor = null;
            int[]? indicesFloor = null;
            UWVector2[]? uvsFloor = null;

            switch (CurrentTile.TileType)
            {
                case UWTile.TileTypeEnum.diagonal_se:
                    verticesFloor = new UWVector3[3];
                    verticesFloor[0] = CreateVertex(1, 1, CurrentTile.FloorHeight);
                    verticesFloor[1] = CreateVertex(1, -1, CurrentTile.FloorHeight);
                    verticesFloor[2] = CreateVertex(-1, -1, CurrentTile.FloorHeight);
                    indicesFloor = new int[] { 0, 1, 2 };
                    uvsFloor = new UWVector2[] { new UWVector2(1, 0), new UWVector2(1, 1), new UWVector2(0, 1) };
                    break;
                case UWTile.TileTypeEnum.diagonal_sw:
                    verticesFloor = new UWVector3[3];
                    verticesFloor[0] = CreateVertex(-1, 1, CurrentTile.FloorHeight);
                    verticesFloor[1] = CreateVertex(1, -1, CurrentTile.FloorHeight);
                    verticesFloor[2] = CreateVertex(-1, -1, CurrentTile.FloorHeight);
                    indicesFloor = new int[] { 0, 1, 2 };
                    uvsFloor = new UWVector2[] { new UWVector2(0, 0), new UWVector2(1, 1), new UWVector2(0, 1) };
                    break;
                case UWTile.TileTypeEnum.diagonal_ne:
                    verticesFloor = new UWVector3[3];
                    verticesFloor[0] = CreateVertex(-1, 1, CurrentTile.FloorHeight);
                    verticesFloor[1] = CreateVertex(1, 1, CurrentTile.FloorHeight);
                    verticesFloor[2] = CreateVertex(1, -1, CurrentTile.FloorHeight);
                    indicesFloor = new int[] { 0, 1, 2 };
                    uvsFloor = new UWVector2[] { new UWVector2(0, 0), new UWVector2(1, 0), new UWVector2(1, 1) };
                    break;
                case UWTile.TileTypeEnum.diagonal_nw:
                    verticesFloor = new UWVector3[3];
                    verticesFloor[0] = CreateVertex(-1, 1, CurrentTile.FloorHeight);
                    verticesFloor[1] = CreateVertex(1, 1, CurrentTile.FloorHeight);
                    verticesFloor[2] = CreateVertex(-1, -1, CurrentTile.FloorHeight);
                    indicesFloor = new int[] { 0, 1, 2 };
                    uvsFloor = new UWVector2[] { new UWVector2(0, 0), new UWVector2(1, 0), new UWVector2(0, 1) };
                    break;
                case UWTile.TileTypeEnum.slope_n:
                    verticesFloor = new UWVector3[4];
                    verticesFloor[0] = CreateVertex(-1, 1, CurrentTile.FloorHeight + CurrentTile.Slope);
                    verticesFloor[1] = CreateVertex(1, 1, CurrentTile.FloorHeight + CurrentTile.Slope);
                    verticesFloor[2] = CreateVertex(1, -1, CurrentTile.FloorHeight);
                    verticesFloor[3] = CreateVertex(-1, -1, CurrentTile.FloorHeight);
                    indicesFloor = new int[] { 0, 1, 2, 2, 3, 0 };
                    uvsFloor = new UWVector2[] { new UWVector2(0, 0), new UWVector2(1, 0), new UWVector2(1, 1), new UWVector2(0, 1) };
                    break;
                case UWTile.TileTypeEnum.slope_e:
                    verticesFloor = new UWVector3[4];
                    verticesFloor[0] = CreateVertex(-1, 1, CurrentTile.FloorHeight);
                    verticesFloor[1] = CreateVertex(1, 1, CurrentTile.FloorHeight + CurrentTile.Slope);
                    verticesFloor[2] = CreateVertex(1, -1, CurrentTile.FloorHeight + CurrentTile.Slope);
                    verticesFloor[3] = CreateVertex(-1, -1, CurrentTile.FloorHeight);
                    indicesFloor = new int[] { 0, 1, 2, 2, 3, 0 };
                    uvsFloor = new UWVector2[] { new UWVector2(0, 0), new UWVector2(1, 0), new UWVector2(1, 1), new UWVector2(0, 1) };
                    break;
                case UWTile.TileTypeEnum.slope_s:
                    verticesFloor = new UWVector3[4];
                    verticesFloor[0] = CreateVertex(-1, 1, CurrentTile.FloorHeight);
                    verticesFloor[1] = CreateVertex(1, 1, CurrentTile.FloorHeight);
                    verticesFloor[2] = CreateVertex(1, -1, CurrentTile.FloorHeight + CurrentTile.Slope);
                    verticesFloor[3] = CreateVertex(-1, -1, CurrentTile.FloorHeight + CurrentTile.Slope);
                    indicesFloor = new int[] { 0, 1, 2, 2, 3, 0 };
                    uvsFloor = new UWVector2[] { new UWVector2(0, 0), new UWVector2(1, 0), new UWVector2(1, 1), new UWVector2(0, 1) };
                    break;
                case UWTile.TileTypeEnum.slope_w:
                    verticesFloor = new UWVector3[4];
                    verticesFloor[0] = CreateVertex(-1, 1, CurrentTile.FloorHeight + CurrentTile.Slope);
                    verticesFloor[1] = CreateVertex(1, 1, CurrentTile.FloorHeight);
                    verticesFloor[2] = CreateVertex(1, -1, CurrentTile.FloorHeight);
                    verticesFloor[3] = CreateVertex(-1, -1, CurrentTile.FloorHeight + CurrentTile.Slope);
                    indicesFloor = new int[] { 0, 1, 2, 2, 3, 0 };
                    uvsFloor = new UWVector2[] { new UWVector2(0, 0), new UWVector2(1, 0), new UWVector2(1, 1), new UWVector2(0, 1) };
                    break;
                default:
                    verticesFloor = new UWVector3[4];
                    verticesFloor[0] = CreateVertex(-1, 1, CurrentTile.FloorHeight);
                    verticesFloor[1] = CreateVertex(1, 1, CurrentTile.FloorHeight);
                    verticesFloor[2] = CreateVertex(1, -1, CurrentTile.FloorHeight);
                    verticesFloor[3] = CreateVertex(-1, -1, CurrentTile.FloorHeight);
                    indicesFloor = new int[] { 0, 1, 2, 2, 3, 0 };
                    uvsFloor = new UWVector2[] { new UWVector2(0, 0), new UWVector2(1, 0), new UWVector2(1, 1), new UWVector2(0, 1) };
                    break;
            }

            UWVector3 origin = GetTileOrigin(xPos, zPos);
            UWChunkGeometry chunk = GetChunk(xPos, zPos);

            chunk.Append(_currentTileIndex, origin, verticesFloor, indicesFloor, uvsFloor, _floorSliceOffset + CurrentTile.TextureFloor,
                UWChunkGeometry.KindFloor);

            // NO CEILING on the second game's unlit levels, 65 to 72 but 68 (process_grid sets ciels 0 there, uw2
            // 3d/GRIDDB.C:202-249): the original shows black above. A ceiling there would cut off the big skull on level 72.
            if (_noCeiling)
                return;

            UWVector3[] verticesCeiling = new UWVector3[4];
            int[] indicesCeiling = new int[] { 3, 1, 0, 3, 2, 1 };
            UWVector2[] uvsCeiling = new UWVector2[] { new UWVector2(1, 0), new UWVector2(0, 0), new UWVector2(0, 1), new UWVector2(1, 1) };
            verticesCeiling[0] = CreateVertex(-1, 1, UWWorldScale.CeilingHeight);
            verticesCeiling[1] = CreateVertex(1, 1, UWWorldScale.CeilingHeight);
            verticesCeiling[2] = CreateVertex(1, -1, UWWorldScale.CeilingHeight);
            verticesCeiling[3] = CreateVertex(-1, -1, UWWorldScale.CeilingHeight);

            chunk.Append(_currentTileIndex, origin, verticesCeiling, indicesCeiling, uvsCeiling, _floorSliceOffset + CurrentTile.TextureCeiling,
                UWChunkGeometry.KindCeiling);
        }

        private void AddStraightWall(int xPos, int zPos, int side, float top, float bottom)
        {
            UWVector3[]? vertices = null;
            int[]? indices = null;
            UWVector2[]? uvs = null;

            if (AdjacentTile.FloorHeight + AdjacentTile.Slope > CurrentTile.FloorHeight || AdjacentTile.TileType == UWTile.TileTypeEnum.solid
                || (AdjacentTile.TileType == UWTile.TileTypeEnum.diagonal_ne && (side == 0 || side == 1))
                || (AdjacentTile.TileType == UWTile.TileTypeEnum.diagonal_nw && (side == 0 || side == 3))
                || (AdjacentTile.TileType == UWTile.TileTypeEnum.diagonal_se && (side == 2 || side == 1))
                || (AdjacentTile.TileType == UWTile.TileTypeEnum.diagonal_sw && (side == 2 || side == 3)))
            {
                if (CurrentTile.TileType == UWTile.TileTypeEnum.diagonal_ne && (side == 2 || side == 3))
                    return;

                if (CurrentTile.TileType == UWTile.TileTypeEnum.diagonal_se && (side == 0 || side == 3))
                    return;

                if (CurrentTile.TileType == UWTile.TileTypeEnum.diagonal_nw && (side == 1 || side == 2))
                    return;

                if (CurrentTile.TileType == UWTile.TileTypeEnum.diagonal_sw && (side == 0 || side == 1))
                    return;

                float vScale = 1f;

                // THE WALL FOLLOWS BOTH FLOORS CORNER BY CORNER. The floor heights of this tile and of the neighbour are
                // compared at the two corners of the shared edge; where the neighbour is higher, the wall fills exactly the
                // space in between - a quad when it is higher at both corners, a triangle up to the crossing point when only
                // at one. This covers a slope next to a slope running the other way (level 2, 58/14 rising north next to
                // 59/14 rising west), which would otherwise get a flat wall of zero height and leave a hole. A solid
                // neighbour, and a diagonal one whose closed half lies on this edge, get the full wall up to "top".
                int cornerX0, cornerZ0, cornerX1, cornerZ1, stepX, stepZ;
                float u0, u1;

                switch (side)
                {
                    case 0:
                        cornerX0 = -1; cornerZ0 = 1; cornerX1 = 1; cornerZ1 = 1; stepX = 0; stepZ = 1;
                        u0 = 0f; u1 = 1f;
                        indices = new int[] { 2, 1, 0, 0, 3, 2 };
                        break;
                    case 1:
                        cornerX0 = 1; cornerZ0 = 1; cornerX1 = 1; cornerZ1 = -1; stepX = 1; stepZ = 0;
                        u0 = 0f; u1 = 1f;
                        indices = new int[] { 2, 1, 0, 0, 3, 2 };
                        break;
                    case 2:
                        cornerX0 = -1; cornerZ0 = -1; cornerX1 = 1; cornerZ1 = -1; stepX = 0; stepZ = -1;
                        u0 = 1f; u1 = 0f;
                        indices = new int[] { 0, 1, 2, 2, 3, 0 };
                        break;
                    default:
                        cornerX0 = -1; cornerZ0 = -1; cornerX1 = -1; cornerZ1 = 1; stepX = -1; stepZ = 0;
                        u0 = 0f; u1 = 1f;
                        indices = new int[] { 1, 0, 3, 3, 2, 1 };
                        break;
                }

                bool fullWall = AdjacentTile.TileType == UWTile.TileTypeEnum.solid
                    || (AdjacentTile.TileType == UWTile.TileTypeEnum.diagonal_ne && (side == 0 || side == 1))
                    || (AdjacentTile.TileType == UWTile.TileTypeEnum.diagonal_nw && (side == 0 || side == 3))
                    || (AdjacentTile.TileType == UWTile.TileTypeEnum.diagonal_se && (side == 2 || side == 1))
                    || (AdjacentTile.TileType == UWTile.TileTypeEnum.diagonal_sw && (side == 2 || side == 3))
                    || top >= UWWorldScale.CeilingHeight;

                float bottomHeight0 = CornerHeight(CurrentTile, cornerX0, cornerZ0);
                float bottomHeight1 = CornerHeight(CurrentTile, cornerX1, cornerZ1);

                float topHeight0 = fullWall ? top : CornerHeight(AdjacentTile, cornerX0 - (2 * stepX), cornerZ0 - (2 * stepZ));
                float topHeight1 = fullWall ? top : CornerHeight(AdjacentTile, cornerX1 - (2 * stepX), cornerZ1 - (2 * stepZ));

                float rise0 = topHeight0 - bottomHeight0;
                float rise1 = topHeight1 - bottomHeight1;

                if (rise0 <= 0f && rise1 <= 0f)
                    return;

                // v0/v1 on the floor at corner 0/1, v2 above v1, v3 above v0 - the order and
                // winding of the former quads per side.
                UWVector3 bottom0 = CreateVertex(cornerX0, cornerZ0, bottomHeight0);
                UWVector3 bottom1 = CreateVertex(cornerX1, cornerZ1, bottomHeight1);
                UWVector3 top0 = CreateVertex(cornerX0, cornerZ0, topHeight0);
                UWVector3 top1 = CreateVertex(cornerX1, cornerZ1, topHeight1);

                vertices = new UWVector3[] { bottom0, bottom1, top1, top0 };
                uvs = new UWVector2[] { new UWVector2(u0, 0f), new UWVector2(u1, 0f), new UWVector2(u1, 0f), new UWVector2(u0, 0f) };

                // Higher at one corner only: the other corner collapses onto the point where the
                // two floors cross, which turns the quad into a triangle.
                if (rise0 <= 0f || rise1 <= 0f)
                {
                    float t = rise0 / (rise0 - rise1);
                    UWVector3 cross = UWVector3.Lerp(bottom0, bottom1, t);
                    UWVector2 crossUv = new UWVector2(Lerp(u0, u1, t), 0f);

                    if (rise0 <= 0f)
                    {
                        vertices[0] = cross;
                        vertices[3] = cross;
                        uvs[0] = crossUv;
                        uvs[3] = crossUv;
                    }
                    else
                    {
                        vertices[1] = cross;
                        vertices[2] = cross;
                        uvs[1] = crossUv;
                        uvs[2] = crossUv;
                    }
                }

                // The top edge may be sloped; we want its highest point.
                float highest = CurrentTile.FloorHeight;

                for (int i = 0; i < vertices.Length; i++)
                    highest = Math.Max(highest, vertices[i].Y);

                // Where two floors meet flush, a wall without height results.
                // It draws nothing and only costs vertices and triangles.
                if (highest <= CurrentTile.FloorHeight + 0.001f)
                    return;

                // V COMES FROM THE ABSOLUTE HEIGHT, not from the position within the wall piece.
                //
                // The original computes the vertical texture position from the world height of
                // the edge: in eighth-tiles that is uv = edge * 0.125, so in our units
                // simply height / 64 - one texture repeat per tile width. The
                // anchor is thus fixed in space and not at the floor of the respective tile.
                //
                // Counting from the tile's own FloorHeight would start every wall with the bottom edge of the
                // image at itself. On level floor that goes unnoticed, but at every step the pattern would
                // jump by the step height. Example: the secret wall on level 3 (48/55): the tile has floor
                // height 5, i.e. 80 world units, and 80 mod 64 = 16 pixels, so the fake wall (an object at
                // its own height) does not blend seamlessly into the wall behind it, as in the original.
                //
                // Whether the original counts from the bottom or from the ceiling does not matter:
                // the ceiling is at 256 units, i.e. exactly four full repeats.
                //
                // V=0 is the BOTTOM EDGE OF THE IMAGE and grows upwards. The textures are stored
                // row-flipped in the Texture2DArray, because Unity's SetPixels32 stores from bottom
                // to top, while the game data delivers row 0 = top. The sloped wall triangles use the
                // same mapping as the quads, which going through the world height guarantees.
                //
                // OPEN, deliberately left as is: on SLOPED FLOORS the pattern does not fit
                // yet. The world height is right there, but the texture runs along the
                // slope instead of vertically, and the seam to the adjoining wall sits
                // askew. The original does not look good there either.
                for (int i = 0; i < uvs.Length; i++)
                {
                    uvs[i].X = uvs[i].X * vScale;
                    // A STEP (a wall that ends below the ceiling, up to a higher floor) STARTS THE
                    // PICTURE AT ITS OWN TOP EDGE (as in the original: the sides of the Ring of Humility's
                    // pedestal on level 5, 16/59, floor 112 to 144). With the absolute height the
                    // step would show v 1.75 to 2.25, the image's top rows at the bottom and a seam in
                    // the middle. For a wall up to the ceiling both rules are the same - the
                    // ceiling lies on a whole repeat - which is why the secret wall of level 3
                    // fits either way.
                    if (fullWall)
                        uvs[i].Y = vertices[i].Y / 64f;
                    else
                        uvs[i].Y = 1f + ((vertices[i].Y - (i == 0 || i == 3 ? topHeight0 : topHeight1)) / 64f);
                }

                GetChunk(xPos, zPos).Append(_currentTileIndex, GetTileOrigin(xPos, zPos), vertices, indices, uvs, CurrentTile.TextureWall,
                    UWChunkGeometry.KindWall);
            }
        }

        private void AddDiagonalWall(int xPos, int zPos)
        {
            float top = UWWorldScale.CeilingHeight;
            float bottom = CurrentTile.FloorHeight;

            UWVector3[]? vertices = null;
            int[]? indices = null;
            UWVector2[]? uvs = null;
            // A diagonal tile always has a solid half, so its diagonal wall must
            // ALWAYS be drawn - regardless of what lies next to it.
            //
            // A list of neighbour cases (neighbour solid, neighbour higher, one of twelve
            // diagonal pairs) is not enough: on level 3 the diagonal tile (41,51) has four open
            // neighbours of the same floor height and no such case matches. The neighbours are
            // simply irrelevant for this face: the vertices come from the tile itself alone,
            // and so do the heights (bottom is the tile's own floor height, top the
            // ceiling height; GetHeights is not involved).
            if (CurrentTile.TileType == UWTile.TileTypeEnum.diagonal_ne
                || CurrentTile.TileType == UWTile.TileTypeEnum.diagonal_nw
                || CurrentTile.TileType == UWTile.TileTypeEnum.diagonal_se
                || CurrentTile.TileType == UWTile.TileTypeEnum.diagonal_sw)
            {
                top = UWWorldScale.CeilingHeight;
                float vScale = 1f;

                vertices = new UWVector3[4];

                if (CurrentTile.TileType == UWTile.TileTypeEnum.diagonal_ne)
                {
                    vertices[0] = CreateVertex(-1, 1, bottom);
                    vertices[1] = CreateVertex(1, -1, bottom);
                    vertices[2] = CreateVertex(1, -1, top);
                    vertices[3] = CreateVertex(-1, 1, top);
                    indices = new int[] { 0, 1, 2, 2, 3, 0 };
                    uvs = new UWVector2[] { new UWVector2(1, 1), new UWVector2(0, 1), new UWVector2(0, 0), new UWVector2(1, 0) };
                }
                else if (CurrentTile.TileType == UWTile.TileTypeEnum.diagonal_nw)
                {
                    vertices[0] = CreateVertex(1, 1, bottom);
                    vertices[1] = CreateVertex(-1, -1, bottom);
                    vertices[2] = CreateVertex(-1, -1, top);
                    vertices[3] = CreateVertex(1, 1, top);
                    indices = new int[] { 0, 3, 2, 2, 1, 0 };
                    uvs = new UWVector2[] { new UWVector2(0, 1), new UWVector2(1, 1), new UWVector2(1, 0), new UWVector2(0, 0) };
                }
                else if (CurrentTile.TileType == UWTile.TileTypeEnum.diagonal_se)
                {
                    vertices[0] = CreateVertex(1, 1, bottom);
                    vertices[1] = CreateVertex(-1, -1, bottom);
                    vertices[2] = CreateVertex(-1, -1, top);
                    vertices[3] = CreateVertex(1, 1, top);
                    indices = new int[] { 0, 1, 2, 2, 3, 0 };
                    uvs = new UWVector2[] { new UWVector2(1, 1), new UWVector2(0, 1), new UWVector2(0, 0), new UWVector2(1, 0) };
                }
                else if (CurrentTile.TileType == UWTile.TileTypeEnum.diagonal_sw)
                {
                    vertices[0] = CreateVertex(-1, 1, bottom);
                    vertices[1] = CreateVertex(1, -1, bottom);
                    vertices[2] = CreateVertex(1, -1, top);
                    vertices[3] = CreateVertex(-1, 1, top);
                    indices = new int[] { 2, 1, 0, 0, 3, 2 };
                    uvs = new UWVector2[] { new UWVector2(0, 1), new UWVector2(1, 1), new UWVector2(1, 0), new UWVector2(0, 0) };
                }

                if (indices == null || uvs == null)
                    return;

                // V comes from the absolute height: the same rule as in AddStraightWall above,
                // see there (a diagonal wall always reaches the ceiling, so no step case here).
                for (int i = 0; i < uvs.Length; i++)
                {
                    uvs[i].X = uvs[i].X * vScale;
                    uvs[i].Y = vertices[i].Y / 64f;
                }

                GetChunk(xPos, zPos).Append(_currentTileIndex, GetTileOrigin(xPos, zPos), vertices, indices, uvs, CurrentTile.TextureWall,
                    UWChunkGeometry.KindDiagonal);
            }
        }

        private static UWVector3 GetTileOrigin(int xPos, int zPos)
        {
            return new UWVector3(UWUnits.TileCentreToWorldAxis(xPos), 0f, UWUnits.TileCentreToWorldAxis(zPos));
        }

        /// <summary>Floor height of a tile at one of its corners (x and z -1 or 1): a slope is
        /// Slope higher along its rising edge, every other floor is flat.</summary>
        private static float CornerHeight(UWTile tile, int x, int z)
        {
            float floor = tile.FloorHeight;
            float high = floor + tile.Slope;

            switch (tile.TileType)
            {
                case UWTile.TileTypeEnum.slope_n: return z > 0 ? high : floor;
                case UWTile.TileTypeEnum.slope_s: return z < 0 ? high : floor;
                case UWTile.TileTypeEnum.slope_e: return x > 0 ? high : floor;
                case UWTile.TileTypeEnum.slope_w: return x < 0 ? high : floor;
                default: return floor;
            }
        }

        /// <summary>From a to b by t, which is held within 0 to 1.</summary>
        private static float Lerp(float a, float b, float t)
        {
            t = t < 0f ? 0f : t > 1f ? 1f : t;

            return a + ((b - a) * t);
        }

        private static UWVector3 CreateVertex(int x, int z, float height)
        {
            return new UWVector3(x * UWWorldScale.TileHalfSize, height, z * UWWorldScale.TileHalfSize);
        }
    }
}
