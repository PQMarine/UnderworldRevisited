#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE ORIGINAL'S VISIBILITY SWEEP (seg031_121A: seg031_5B4, seg031_115E with seg031_C99,
    /// seg031_1010, seg031_AF1 and the classification seg031_6CB). The renderer decides every frame which cells of a grid
    /// ahead of the player it draws, and the automap takes exactly that (seg017_1FDD_DBC, see
    /// UWExplorationRules.EvaluateSweep).
    ///
    /// THE GRID: 17 rows ahead (row 0 holds the player) times 33 columns (column 0 is the view
    /// axis, positive to the right), turned to the nearest of the four directions
    /// (PositionCamera_seg031_396: quadrant ((heading &gt;&gt; 13) + 1) &amp; 7 &gt;&gt; 1). The player's fine
    /// position inside the tile is turned into that frame too, and the heading becomes relative
    /// to the quadrant. Per cell: the "drawn" flags of table 4A5 and the shade level of
    /// seg031_4AB (the light level's table at the whole-tile distance, 15 beyond the light).
    ///
    /// TWO EDGES, ONE SPAN: seg031_5B4 starts a left and a right edge in the player's cell, with
    /// rays at the relative heading -0x2040 and +0x2040 (the sine table, see seg019_A38 in UWMotionTables, shifted
    /// right by 4). Row by row, seg031_C99 steps each edge sideways along its ray until the ray
    /// leaves the row at its far side, and stops it at a side wall (TileTraverseFlags 1D8A) or
    /// where the light ends. seg031_1010 classifies every cell between the two edges, slides an
    /// edge along a wall that closes the view ahead, and seg031_AF1 carries the span into the next
    /// row, moving each edge inwards past cells beyond the light and laying its ray anew through
    /// the corner it now stands at, with a small inset (|dx| / 50 + 2). The list holds one span
    /// only - nothing in the code splits one - so a pillar inside the view is not drawn itself
    /// but hides nothing behind it; only the span's two edges are clipped. The sweep ends when
    /// the edges cross, the light ends across the span, or after row 16.
    ///
    /// THE TILE MAP IS ADDRESSED LINEARLY (y * 64 + x): a column beyond the map's east or west
    /// edge lands in the next or previous row, as in UW.EXE. Tiles outside the 4096 are taken as
    /// solid here (the original reads whatever memory lies there).
    ///
    /// Not taken over: the faces the classification drops (0x10/0x20/0x08) and the height steps it
    /// marks - they only steer the drawing, never the "drawn" bit. The grid starts empty every
    /// sweep; the original's keeps the previous frame's values in cells no step reaches, which can
    /// only happen in row 16.
    /// </summary>
    public sealed class UWRenderSweep
    {
        public const int Rows = 17;

        public const int Columns = 33;

        public const int HalfWidth = 16;

        /// <summary>The shade level of a cell beyond the light.</summary>
        public const int ShadeBeyondLight = 15;

        /// <summary>The marker of an empty list (low nibble 0xF).</summary>
        private const int EndOfList = 0xF;

        /// <summary>Padding around the grid, so pointer steps past its edges read nothing.</summary>
        private const int GridPadding = Columns * 2;

        /// <summary>Table 464: the tile type turned into the view frame, per quadrant.</summary>
        private static readonly int[,] s_viewTileType =
        {
            { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 },
            { 0, 1, 4, 2, 5, 3, 9, 8, 6, 7 },
            { 0, 1, 5, 4, 3, 2, 7, 6, 9, 8 },
            { 0, 1, 3, 5, 2, 4, 8, 9, 7, 6 }
        };

        /// <summary>TileTraverseFlags 1D8A per view tile type: 0x10 far wall, 8 near wall, 4 right
        /// wall, 2 left wall, 1 diagonal, 0x20 slope.</summary>
        private static readonly int[] s_traverseFlags = { 0x1E, 0x00, 0x13, 0x15, 0x0B, 0x0D, 0x20, 0x20, 0x20, 0x20 };

        private const int FarWall = 0x10;

        private const int NearWall = 8;

        private const int Diagonal = 1;

        /// <summary>Table 539: the own side wall in the direction of a step (index 0 left, 1 right).</summary>
        private static readonly int[] s_sideWall = { 2, 4 };

        /// <summary>Table 53D: the diagonal whose wall a step meets at the row's far side.</summary>
        private static readonly int[] s_diagonalAhead = { 2, 3 };

        /// <summary>Table 541: the column step of a direction.</summary>
        private static readonly int[] s_step = { -1, 1 };

        /// <summary>Table 535.</summary>
        private static readonly int[] s_farWallOf = { FarWall, 0 };

        /// <summary>Tables 444 and 446 as linear tile steps: right and ahead per quadrant.</summary>
        private static readonly int[] s_rightStep = { 1, -64, -1, 64 };

        private static readonly int[] s_aheadStep = { 64, 1, -64, -1 };

        /// <summary>The sine table of seg063:4E0, 256 steps to the circle plus a quarter for the
        /// cosine: round(32768 * sin), 32767 at the top - checked against UW.EXE entry by entry.</summary>

        /// <summary>One edge record (0x11 bytes at 0x2D00).</summary>
        private sealed class Edge
        {
            public int Next;

            public bool IsLeft;

            public int Dx;

            public int Dy;

            public int Column;

            public int FineX;

            public int Row;

            public int FineY;

            public int Tile;

            public int Cell;

            public int Saved;

            public Edge Clone()
            {
                return (Edge)MemberwiseClone();
            }
        }

        private readonly Edge[] _edges = { new Edge(), new Edge() };

        private int _head;

        private readonly byte[] _flags = new byte[(Rows * Columns) + (GridPadding * 2)];

        private readonly byte[] _shade = new byte[(Rows * Columns) + (GridPadding * 2)];

        private UWTile[]? _tiles;

        private int _quadrant;

        private int _cameraX;

        private int _cameraY;

        /// <summary>The last row the sweep built (dseg 2CF2) - StartRendering walks rows 0 to this.</summary>
        public int Depth { get; private set; }

        /// <summary>The view quadrant of the last sweep: 0 north, 1 east, 2 south, 3 west.</summary>
        public int Quadrant
        {
            get { return _quadrant; }
        }

        /// <summary>The linear tile index (y * 64 + x) the last sweep started from.</summary>
        public int PlayerTileIndex { get; private set; }

        public int RightStep
        {
            get { return s_rightStep[_quadrant]; }
        }

        public int AheadStep
        {
            get { return s_aheadStep[_quadrant]; }
        }

        /// <summary>Whether the renderer draws the cell (bit 0x80 of its flags).</summary>
        public bool IsDrawn(int row, int column)
        {
            return (Flags(CellIndex(row, column)) & 0x80) != 0;
        }

        /// <summary>The shade level of the cell, 15 beyond the light.</summary>
        public int GetShade(int row, int column)
        {
            return Shade(CellIndex(row, column));
        }

        /// <summary>
        /// One sweep. x/y: the player's position in the original's units (tile &lt;&lt; 8 plus
        /// the fine position, UWUnits.WorldAxisToOriginal); heading: 0 north, clockwise, a full
        /// circle in 16 bits; shadeTable: the light level's table with the doubled distance
        /// (UWShades.GetShadeTable(level, true)), null for full light.
        /// </summary>
        public void Run(UWLevel level, int x, int y, int heading, byte[]? shadeTable)
        {
            _tiles = level != null ? level.TileData : null;

            int wrappedHeading = heading & 0xFFFF;

            _quadrant = (((wrappedHeading >> 13) + 1) & 7) >> 1;

            int fineX = x & 0xFF;
            int fineY = y & 0xFF;

            switch (_quadrant)
            {
                case 1: _cameraX = 0xFF - fineY; _cameraY = fineX; break;
                case 2: _cameraX = 0xFF - fineX; _cameraY = 0xFF - fineY; break;
                case 3: _cameraX = fineY; _cameraY = 0xFF - fineX; break;
                default: _cameraX = fineX; _cameraY = fineY; break;
            }

            int relative = (wrappedHeading - (_quadrant << 14)) & 0xFFFF;

            PlayerTileIndex = (((y >> 8) & 0xFF) * 64) + ((x >> 8) & 0xFF);

            FillShades(shadeTable);
            Array.Clear(_flags, 0, _flags.Length);

            Start(relative);
            BuildRows();
        }

        // --- seg031_4AB: the shade level per cell ---------------------------------------------

        private void FillShades(byte[]? shadeTable)
        {
            for (int row = 0; row < Rows; row++)
            {
                for (int column = -HalfWidth; column <= HalfWidth; column++)
                {
                    int shade = 0;

                    if (shadeTable != null)
                    {
                        int distance = UWVanillaMath.Sqrt((column * column) + (row * row));

                        shade = distance < shadeTable.Length ? shadeTable[distance] : ShadeBeyondLight;
                    }

                    _shade[GridPadding + CellIndex(row, column)] = (byte)shade;
                }
            }
        }

        // --- seg031_5B4: the two edges in the player's cell ----------------------------------

        private void Start(int relativeHeading)
        {
            if (TileType(PlayerTileIndex) == 0)
            {
                _head = EndOfList;
                return;
            }

            _head = 0;

            Edge left = _edges[0];
            Edge right = _edges[1];

            Place(left, true, 1);
            Place(right, false, EndOfList);

            SinCos(relativeHeading - 0x2040, out left.Dx, out left.Dy);
            SinCos(relativeHeading + 0x2040, out right.Dx, out right.Dy);

            left.Dx >>= 4;
            left.Dy >>= 4;
            right.Dx >>= 4;
            right.Dy >>= 4;
        }

        private void Place(Edge edge, bool left, int next)
        {
            edge.Next = next;
            edge.IsLeft = left;
            edge.Column = 0;
            edge.Row = 0;
            edge.FineX = _cameraX;
            edge.FineY = _cameraY;
            edge.Tile = PlayerTileIndex;
            edge.Cell = CellIndex(0, 0);
            edge.Saved = 0;
            edge.Dx = 0;
            edge.Dy = 0;
        }

        // --- seg031_115E: row by row ------------------------------------------------------------

        private void BuildRows()
        {
            Depth = -1;

            int rowCell = 0;

            do
            {
                Depth++;

                for (int at = _head; (at & 0xF) != EndOfList; at = _edges[at & 0xF].Next)
                    StepEdge(_edges[at & 0xF]);

                // -1 stands for the list head, otherwise the record whose Next leads on.
                int owner = -1;
                int rowEnd = rowCell + Columns;

                while ((NextOf(owner) & 0xF) != EndOfList)
                {
                    while (_edges[NextOf(owner) & 0xF].Saved > rowCell)
                    {
                        SetFlags(rowCell, 0);
                        rowCell++;
                    }

                    Span(ref owner, ref rowCell);
                }

                while (rowCell < rowEnd)
                {
                    SetFlags(rowCell, 0);
                    rowCell++;
                }
            }
            while ((_head & 0xF) != EndOfList);
        }

        private int NextOf(int owner)
        {
            return owner < 0 ? _head : _edges[owner].Next;
        }

        private void SetNextOf(int owner, int next)
        {
            if (owner < 0)
                _head = next;
            else
                _edges[owner].Next = next;
        }

        // --- seg031_C99: one edge along its ray, inside its row ---------------------------------

        private void StepEdge(Edge edge)
        {
            int dir = edge.Dx >= 0 ? 1 : 0;
            int step = s_step[dir];
            int back = (dir + 1) % 2;
            int distance = dir == 1 ? 0x100 - edge.FineX : edge.FineX;

            // The edge moves into its span (a left edge to the right, a right edge to the left):
            // the span in this row starts where the edge stands now, and every cell it leaves is
            // classified. Moving outwards, the span reaches to where the edge ends.
            bool inwards = (dir == 1) == edge.IsLeft;

            if (inwards)
                edge.Saved = edge.Cell;

            bool crossesSide = edge.Dy == 0 || (edge.Dx != 0 && CrossesSideFirst(edge, step, distance));

            // A ray with neither component cannot occur (the inset keeps a new ray off zero
            // sideways, and its forward part is zero only for a right edge in row 1, whose
            // sideways part is then at least 2); the guard only keeps the division safe.
            while (crossesSide && edge.Dx != 0)
            {
                int type = ViewType(edge.Tile);
                int neighbour = edge.Tile + (step * s_rightStep[_quadrant]);

                if ((s_traverseFlags[type] & s_sideWall[dir]) != 0
                    || (s_traverseFlags[ViewType(neighbour)] & s_sideWall[back]) != 0)
                {
                    // A side wall: the edge stays in this cell, at the row's far side.
                    edge.FineY = 0xFF;

                    if ((s_traverseFlags[type] & s_sideWall[dir]) == s_sideWall[dir]
                        && type == s_diagonalAhead[dir])
                        edge.FineX = back * 0xFF;
                    else
                        edge.FineX = dir * 0xFF;

                    if (!inwards)
                        edge.Saved = edge.Cell;

                    return;
                }

                edge.FineY = (edge.FineY + (int)(((long)edge.Dy * distance) / ((long)step * edge.Dx))) & 0xFF;
                edge.FineX = back * 0xFF;
                distance = 0x100;

                if (inwards)
                    Classify(edge, 0, 0);

                MoveSideways(edge, step);

                if (Shade(edge.Cell) == ShadeBeyondLight || Math.Abs(edge.Column) > HalfWidth)
                {
                    // Beyond the light or the grid: one back, at the row's far corner.
                    MoveSideways(edge, s_step[back]);
                    edge.FineX = dir * 0xFF;
                    edge.FineY = 0xFF;

                    if (!inwards)
                        edge.Saved = edge.Cell;

                    return;
                }

                crossesSide = edge.Dy == 0 || CrossesSideFirst(edge, step, distance);
            }

            // The ray leaves the row at its far side inside this cell.
            long across = ((long)step * edge.Dx) * (0xFF - edge.FineY);

            if (edge.Dy != 0)
                edge.FineX = (edge.FineX + (step * (int)(across / edge.Dy))) & 0xFF;
            edge.FineY = 0xFF;

            if (!inwards)
                edge.Saved = edge.Cell;
        }

        /// <summary>Whether the ray reaches the cell's side before the row's far side.</summary>
        private static bool CrossesSideFirst(Edge edge, int step, int distance)
        {
            long side = ((long)step * edge.Dx) * (0x100 - edge.FineY);
            long far = (long)distance * edge.Dy;

            return side > far;
        }

        // --- seg031_1010: one span ----------------------------------------------------------

        private void Span(ref int owner, ref int rowCell)
        {
            Edge left = _edges[NextOf(owner) & 0xF];
            int rightIndex = left.Next & 0xF;
            Edge right = _edges[rightIndex];

            rowCell = right.Saved + 1;

            while (Classify(left, 1, NearWall))
            {
                if (((short)((left.Column << 8) + left.FineX)) > ((short)((right.Column << 8) + right.FineX)))
                {
                    Unlink(owner, left, right);
                    return;
                }
            }

            if (left.Column < right.Column)
            {
                while (Classify(right, -1, NearWall))
                {
                }
            }

            Edge copy = left.Clone();

            if (!Advance(left, right))
            {
                Unlink(owner, left, right);
                return;
            }

            owner = rightIndex;

            if (left.Column == right.Column)
                return;

            // The cells between the edges, from the old left edge to the new right one - with
            // the two kinds of slide alternating, as the compiled loop has them.
            MoveSideways(copy, 1);

            while (right.Column > copy.Column)
            {
                if (Classify(copy, 1, 0))
                    continue;

                if (right.Column <= copy.Column)
                    break;

                MoveSideways(copy, 1);

                while (Classify(copy, 1, NearWall) && right.Column > copy.Column)
                {
                }

                MoveSideways(copy, 1);
            }
        }

        private void Unlink(int owner, Edge left, Edge right)
        {
            SetNextOf(owner, (NextOf(owner) & 0xF0) + (right.Next & 0xF));
            left.Next = 0;
            left.IsLeft = false;
            right.Next = 0;
            right.IsLeft = false;
        }

        // --- seg031_AF1: the span into the next row -----------------------------------------

        private bool Advance(Edge left, Edge right)
        {
            left.Row = (left.Row + 1) & 0xFF;

            if ((sbyte)left.Row > HalfWidth)
                return false;

            while (Shade(left.Cell + Columns) == ShadeBeyondLight)
            {
                MoveSideways(left, 1);
                left.FineX = 0;
                Classify(left, 0, 0);

                if (left.Column > right.Column)
                    return false;
            }

            if (Relays(left))
            {
                int dx = (short)((left.Column << 8) + left.FineX - _cameraX);

                left.Dx = (short)(dx - ((Math.Abs(dx) / 50) + 2));
                left.Dy = (short)(((sbyte)left.Row << 8) - _cameraY);
            }

            left.Tile += s_aheadStep[_quadrant];
            left.Cell += Columns;
            left.FineY = 0;

            right.Row = (right.Row + 1) & 0xFF;

            while (Shade(right.Cell + Columns) == ShadeBeyondLight)
            {
                MoveSideways(right, -1);
                right.FineX = 0xFF;
                Classify(right, 0, 0);

                if (left.Column > right.Column)
                    return false;
            }

            if (Relays(right))
            {
                int dx = (short)((right.Column << 8) + right.FineX - _cameraX);

                right.Dx = (short)(dx + ((Math.Abs(dx) / 50) + 2));
                right.Dy = (short)(((sbyte)right.Row << 8) - _cameraY - 1);
            }

            right.FineY = 0;
            right.Cell += Columns;
            right.Tile += s_aheadStep[_quadrant];

            return true;
        }

        /// <summary>An edge gets a new ray from row 2 on, or where it stands more than 16 fine
        /// units (Manhattan) from the player.</summary>
        private bool Relays(Edge edge)
        {
            return (sbyte)edge.Row > 1
                || Math.Abs(edge.FineX - _cameraX) + Math.Abs(edge.FineY - _cameraY) > 0x10;
        }

        // --- seg031_67F / seg031_6A5 -----------------------------------------------------------

        private void MoveSideways(Edge edge, int step)
        {
            edge.Column = (sbyte)(edge.Column + step);
            edge.Tile += step * s_rightStep[_quadrant];
            edge.Cell += step;
        }

        // --- seg031_6CB: classify the edge's cell, maybe slide along a wall ------------------

        /// <summary>Writes the cell's flags; with slide (+1 or -1) moves the edge one column
        /// along a wall and returns true where the tiles say so. aheadWall is 8 or 0: whether
        /// the slide is for a closed or an open tile ahead.</summary>
        private bool Classify(Edge edge, int slide, int aheadWall)
        {
            int type = ViewType(edge.Tile);
            int edgeClass = 0;

            if (edge.Column != 0)
            {
                int column = Math.Abs((int)(sbyte)edge.Column);
                int row = Math.Abs((int)(sbyte)edge.Row);

                edgeClass = edge.Column > 0 ? 2 : 1;

                if (column > row)
                    edgeClass += 2;

                if (column == row)
                    edgeClass += 4;
            }

            if (!IsDrawnType(type, edgeClass))
            {
                SetFlags(edge.Cell, 0);
                return false;
            }

            SetFlags(edge.Cell, 0x80);

            if (slide == 0)
                return false;

            int own = s_traverseFlags[type];
            int ahead = s_traverseFlags[ViewType(edge.Tile + s_aheadStep[_quadrant])] & NearWall;
            bool slides = ahead == aheadWall && s_farWallOf[aheadWall == NearWall ? 1 : 0] == (own & FarWall);

            if (!slides)
            {
                if ((own & Diagonal) != Diagonal)
                    return false;

                if (s_farWallOf[aheadWall == 0 ? 1 : 0] != (own & FarWall))
                    return false;
            }

            if (slide == 1)
            {
                MoveSideways(edge, 1);
                edge.FineX = 0;
            }
            else
            {
                MoveSideways(edge, -1);
                edge.FineX = 0xFF;
            }

            return true;
        }

        /// <summary>Table 4A5, zero or not: solid rock is never drawn, and the two diagonals whose
        /// open half points ahead are not drawn on the side they open to (classes 2, 4, 6 right,
        /// 1, 3, 5 left) - they show only their back.</summary>
        private static bool IsDrawnType(int viewType, int edgeClass)
        {
            switch (viewType)
            {
                case 0: return false;
                case 4: return edgeClass == 0 || (edgeClass & 1) != 0;
                case 5: return edgeClass == 0 || (edgeClass & 1) == 0;
                default: return true;
            }
        }

        // --- helpers ---------------------------------------------------------------------------

        private static int CellIndex(int row, int column)
        {
            return (row * Columns) + column + HalfWidth;
        }

        private int Flags(int cell)
        {
            int at = cell + GridPadding;

            return at >= 0 && at < _flags.Length ? _flags[at] : 0;
        }

        private void SetFlags(int cell, int flags)
        {
            int at = cell + GridPadding;

            if (at >= 0 && at < _flags.Length)
                _flags[at] = (byte)flags;
        }

        private int Shade(int cell)
        {
            int at = cell + GridPadding;

            return at >= 0 && at < _shade.Length ? _shade[at] : 0;
        }

        private int TileType(int tile)
        {
            if (_tiles == null || tile < 0 || tile >= _tiles.Length || _tiles[tile] == null)
                return 0;

            return (int)_tiles[tile].TileType;
        }

        private int ViewType(int tile)
        {
            return s_viewTileType[_quadrant, TileType(tile)];
        }

        /// <summary>The sine and cosine of a 16-bit angle, interpolated over the low byte - the
        /// binary's own table (UWMotionTables.SinCos).</summary>
        private static void SinCos(int angle, out int sin, out int cos)
        {
            UWMotionTables.SinCos(angle & 0xFFFF, out sin, out cos);
        }
    }
}
