#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE STRAIGHT LINE ACROSS THE TILES: whether a sight line passes (TestBetweenPoints) and which sides of a tile are open
    /// (AllowsEdge). Pure questions on the tile data; the creatures' way round something is UWTileRoute's.
    /// </summary>
    public static class UWTilePath
    {
        private const int GridSize = UWWorldScale.TilesPerAxis;

        private const int CellCount = GridSize * GridSize;

        private static bool IsInside(int x, int y)
        {
            return x >= 0 && y >= 0 && x < GridSize && y < GridSize;
        }

        /// <summary>
        /// Whether one can step from a tile onto the adjacent one, as far as the TILE SHAPE
        /// is concerned - heights and water are checked by the creatures themselves.
        ///
        /// A diagonal tile is only half floor and therefore lets through only two of its four
        /// sides. Which ones is given by its type; the map draws with the same
        /// mapping.
        /// </summary>
        public static bool AllowsEdge(UWTile? tile, int side)
        {
            if (tile == null)
                return false;

            switch (tile.TileType)
            {
                case UWTile.TileTypeEnum.solid:
                    return false;

                case UWTile.TileTypeEnum.diagonal_se:
                    return side == SideEast || side == SideSouth;

                case UWTile.TileTypeEnum.diagonal_sw:
                    return side == SideSouth || side == SideWest;

                case UWTile.TileTypeEnum.diagonal_ne:
                    return side == SideNorth || side == SideEast;

                case UWTile.TileTypeEnum.diagonal_nw:
                    return side == SideNorth || side == SideWest;
            }

            return true;
        }

        /// <summary>The longest sight line, in tile steps along its major axis (line_of_sight).</summary>
        public const int MaxSightTiles = 10;

        /// <summary>
        /// THE SIGHT LINE on the tile map - TestBetweenPoints_seg006_1477_1BD1 (44792-45426) with
        /// TestTileTraversal_seg006_1056 (43103-43485). A line in eighths from one point to the
        /// other with the height interpolated; doors are objects and do not stop it, which is how
        /// the goblin in front of the storage room notices a theft through a closed door. What stops it:
        ///
        ///   a solid tile anywhere on the line
        ///   the line below the floor of a tile it is in (zpos / 8 against the floor height)
        ///   AT EVERY TILE CHANGE the side it leaves by and the side it enters by, when closed
        ///   a line of more than MaxSightTiles tile steps along its major axis
        ///
        /// The closed sides come from the original's table TileTraverseFlags_dseg_5c99_1D8A, one
        /// byte per tile type: 0x02 west, 0x04 east, 0x08 south, 0x10 north closed - solid 0x1E,
        /// open 0, the four diagonals 0x13, 0x15, 0x0B, 0x0D (plus bit 0 for "diagonal"), the
        /// slopes 0x20 with no side closed. That is exactly what AllowsEdge already said for the
        /// path search, so the table is not repeated here. The diagonal wall INSIDE a tile is not
        /// tested by the original, only the sides: a line that enters and leaves a diagonal tile
        /// by its open sides passes.
        /// </summary>
        public static bool TestBetweenPoints(UWTile[] tiles, int x0, int y0, int z0,
            int x1, int y1, int z1)
        {
            if (tiles.Length < CellCount)
                return false;

            int dx = x1 - x0;
            int dy = y1 - y0;
            int steps = System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy));

            // NO SIGHT BEYOND TEN TILES (line_of_sight, UnderworldExhumed PATHFIND.C: "if (count >
            // 10) return 0", count the tile steps along the major axis, chosen by the eighth
            // deltas with the original's tie rule).
            bool majorX = (dx >= dy && dx >= -dy) || (dx < dy && dx < -dy);
            int majorTiles = majorX
                ? System.Math.Abs((x1 >> 3) - (x0 >> 3))
                : System.Math.Abs((y1 >> 3) - (y0 >> 3));

            if (majorTiles > MaxSightTiles)
                return false;

            int tileX = x0 >> 3;
            int tileY = y0 >> 3;

            for (int step = 1; step <= steps; step++)
            {
                int x = x0 + (dx * step / steps);
                int y = y0 + (dy * step / steps);
                int z = z0 + ((z1 - z0) * step / steps);

                int nextX = x >> 3;
                int nextY = y >> 3;

                UWTile? tile = GetTile(tiles, nextX, nextY);

                if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                    return false;

                if (nextX != tileX || nextY != tileY)
                {
                    if (!CanSightCross(tiles, tileX, tileY, nextX, nextY))
                        return false;

                    tileX = nextX;
                    tileY = nextY;
                }

                if ((z >> 3) < (tile.FloorHeight >> 4))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// One tile change of the sight line: out of the one tile by a side that is open, into
        /// the next by a side that is open (TestTileTraversal_seg006_1056, both halves). A step
        /// through a CORNER - both coordinates change at once, which the original splits into its
        /// two boundary crossings - passes if either way round the corner is open.
        /// </summary>
        private static bool CanSightCross(UWTile[] tiles, int fromX, int fromY, int toX, int toY)
        {
            if (fromX == toX || fromY == toY)
            {
                int side = GetSide(fromX, fromY, toX, toY);

                return AllowsEdge(GetTile(tiles, fromX, fromY), side)
                    && AllowsEdge(GetTile(tiles, toX, toY), GetOppositeSide(side));
            }

            return (CanSightCross(tiles, fromX, fromY, toX, fromY)
                    && CanSightCross(tiles, toX, fromY, toX, toY))
                || (CanSightCross(tiles, fromX, fromY, fromX, toY)
                    && CanSightCross(tiles, fromX, toY, toX, toY));
        }

        private static UWTile? GetTile(UWTile[] tiles, int x, int y)
        {
            return IsInside(x, y) ? tiles[(y * GridSize) + x] : null;
        }

        public const int SideNorth = 0;

        public const int SideEast = 1;

        public const int SideSouth = 2;

        public const int SideWest = 3;

        /// <summary>Which side of the from tile faces the to tile.</summary>
        public static int GetSide(int fromX, int fromY, int toX, int toY)
        {
            if (toY > fromY)
                return SideNorth;

            if (toY < fromY)
                return SideSouth;

            return toX > fromX ? SideEast : SideWest;
        }

        /// <summary>Which side of the neighbouring tile is the same edge.</summary>
        public static int GetOppositeSide(int side)
        {
            return (side + 2) % 4;
        }
    }
}
