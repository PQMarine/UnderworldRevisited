#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE CREATURE'S TILE TESTS of UW.EXE, engine-free: the straight tile line seg006_1477_1938 with its helper
    /// seg006_1477_2041, and the breadth-first path search PathFindBetweenTiles_seg006_1477_12BB with the path
    /// walk seg006_1477_1843. Both test every tile as the MIDDLE of a triple (previous, tile,
    /// next) through one routine (see TraverseMultipleTiles_seg006_1477_6F6 in UWTileTraverse),
    /// which the host hands in as the Triple delegate. Reading aid: the private notes
    /// motion-path.md.
    ///
    /// The straight line walks the tiles of the line and tests each as it becomes the middle;
    /// the destination is tested last, with no next tile, and the budget is zero. The path
    /// search tests the start tile as the middle in its first wave and accepts a goal that is
    /// a direct neighbour of the start WITHOUT testing it; a goal reached in a later wave is
    /// tested as the middle of the final triple.
    /// </summary>
    public sealed class UWTileRoute
    {
        /// <summary>
        /// TraverseMultipleTiles: is the middle tile B passable from A towards C? A.x == 0 means
        /// no previous tile (the start), C.x == 0 no next tile (the destination). heightIn is
        /// the floor level the mover arrives with; heightOut the level it stands at in B; the
        /// cost accumulates drops and terrain against the budget (UWTileRoute.Budget while the
        /// test runs). climb is the routine's dseg_244F: the step is a climb.
        /// </summary>
        public delegate bool TripleDelegate(int ax, int ay, int bx, int by, int cx, int cy,
            int heightIn, ref int heightOut, ref int cost, out bool climb);

        /// <summary>The straight line's result: the line is clear.</summary>
        public const int LineClear = 1;

        public const int LineBlocked = 0;

        /// <summary>The straight line from a tile to itself.</summary>
        public const int LineSameTile = -1;

        /// <summary>The tile list seg056 has 0x40 entries; a line that long is blocked (2041).</summary>
        public const int MaxLineTiles = 0x3F;

        /// <summary>The search box reaches 5 tiles beyond the smaller and the larger coordinate,
        /// clamped to 1..0x40 (12BB, lines 43551-43678).</summary>
        public const int SearchMargin = 5;

        /// <summary>Two alternating wave lists of 64 entries (seg058, seg059): a wave stops
        /// expanding once the next list holds 64 tiles (flood_path's nnext &lt; 0x40), the tile
        /// that reached it still adding all its neighbours.</summary>
        public const int MaxWaveWidth = 64;

        /// <summary>The depth limit of the search (line 44239: depth 0x20). A creature sent home from further away (Biden
        /// on level 4, home at 3/16, from 18/43 at least 42 steps) never gets there in the original: the search fails, the
        /// blocked bit comes and the wander step with it. Leaving the level sends it home (UWLevelExit), which the original
        /// evidently relies on.</summary>
        public const int MaxDepth = 0x20;

        /// <summary>dseg_2476: the cost budget of the running test - 0 for the straight line,
        /// the creature's range for the path search.</summary>
        public int Budget { get; private set; }

        /// <summary>The tiles of the last straight line or path, start first.</summary>
        public readonly List<UWTilePos> Tiles = new List<UWTilePos>();

        /// <summary>
        /// The jump flag of every tile of the last PATH (FindPath), in step with Tiles: the
        /// original's pathsq[i].flag (make_path_from_flood_data, UnderworldExhumed PATHFIND.C) -
        /// the jump the triple test reported when tile i was the middle of a step (the cell's
        /// climb bit, overwritten by its last accepted neighbour as flood_path's rec->pathflag),
        /// 0 for the start. A stored path makes the step into a flagged tile a leap. A path of
        /// one step keeps no flag of its own in the original (stale memory); ours gives it none.
        /// </summary>
        public readonly List<bool> Jumps = new List<bool>();

        /// <summary>
        /// The height the last PATH SEARCH (FindPath) left for a tile, in floor levels: the original's
        /// STILES[x][y].height (flood_path, UnderworldExhumed PATHFIND.C:637, :686) - the level the mover has on
        /// that square, which over a bridge is the bridge's and not the floor's below; the start has the height
        /// the search began with. The sleep ambush sets its creature down at this height (wander_that_monster,
        /// CRITTIME.C:348). 0 off the grid and for a tile the search never took; not kept for the goal of a path
        /// of one step.
        /// </summary>
        public int HeightAt(int x, int y)
        {
            return InGrid(x, y) ? _cells[x, y].Height : 0;
        }

        /// <summary>A cell of the search grid seg049 (5 bytes: prev x, prev y, height, cost &lt;&lt; 1 |
        /// climb, depth). Visited = prev x != 0 (the original's test, line 44077), which is why the
        /// box starts at 1.</summary>
        private struct Cell
        {
            public int PrevX;

            public int PrevY;

            public int Height;

            public int Cost;

            public bool Climb;

            public int Depth;
        }

        private readonly Cell[,] _cells = new Cell[65, 65];

        private readonly List<UWTilePos> _wave = new List<UWTilePos>(MaxWaveWidth);

        private readonly List<UWTilePos> _next = new List<UWTilePos>(MaxWaveWidth);

        /// <summary>The four neighbour offsets of the search in the original's order, +y, +x, -y,
        /// -x (PathingOffset, DS:00AC, UnderworldExhumed PATHFIND.C, used by flood_path). Between
        /// equally short routes the order decides which one a creature takes.</summary>
        public static readonly int[] NeighbourDx = { 0, 1, 0, -1 };

        public static readonly int[] NeighbourDy = { 1, 0, -1, 0 };

        // ------------------------------------------------- seg006_1477_1938 (line 44397)

        /// <summary>
        /// The straight tile line from (x0, y0) to (x1, y1): a DDA over the dominant axis with
        /// the minor axis carried by a 1/128 slope accumulator that starts at 0x40, every tile
        /// appended and tested as it becomes the middle of a triple, the destination tested last
        /// against no next tile. The budget is 0: any cost blocks. Returns LineClear, LineBlocked
        /// or LineSameTile.
        /// </summary>
        public int StraightLine(int x0, int y0, int x1, int y1, int startHeight, TripleDelegate triple)
        {
            Budget = 0;
            Tiles.Clear();
            _heights.Clear();

            int dx = (sbyte)(x1 - x0);
            int dy = (sbyte)(y1 - y0);

            if (dx == 0 && dy == 0)
                return LineSameTile;

            // The quadrant: which axis is dominant and its direction, the minor's slope in 1/128
            // and its direction (lines 44430-44560).
            bool dominantX;
            int dominantStep;
            int minorStep;
            int slope;

            if (dx >= dy)
            {
                if (dx >= -dy)
                {
                    dominantX = true;
                    dominantStep = 1;
                    slope = (dy << 7) / dx;
                    minorStep = dy > 0 ? 1 : -1;
                }
                else
                {
                    dominantX = false;
                    dominantStep = -1;
                    slope = (dx << 7) / dy;
                    minorStep = dx > 0 ? 1 : -1;
                }
            }
            else
            {
                if (dx >= -dy)
                {
                    dominantX = false;
                    dominantStep = 1;
                    slope = (dx << 7) / dy;
                    minorStep = dx > 0 ? 1 : -1;
                }
                else
                {
                    dominantX = true;
                    dominantStep = -1;
                    slope = (dy << 7) / dx;
                    minorStep = dy > 0 ? 1 : -1;
                }
            }

            int x = x0;
            int y = y0;
            int accumulator = 0x40;

            Append(x, y, startHeight);

            for (;;)
            {
                if (dominantX)
                    x += dominantStep;
                else
                    y += dominantStep;

                if (!AppendAndTest(x, y, triple))
                    return LineBlocked;

                // The byte accumulator: bit 7 carries one minor step (lines 44600-44640).
                accumulator = (accumulator + slope) & 0xFF;

                if ((accumulator & 0x80) != 0)
                {
                    accumulator &= 0x7F;

                    if (dominantX)
                        y += minorStep;
                    else
                        x += minorStep;

                    if (!AppendAndTest(x, y, triple))
                        return LineBlocked;
                }

                if (x == x1 && y == y1)
                    break;
            }

            // The destination as the middle of the last triple, no next tile (lines 44700-44780).
            int count = Tiles.Count;
            int heightOut = _heights[count - 2];
            int cost = 0;
            bool climb;
            UWTilePos prev = Tiles[count - 2];
            UWTilePos dest = Tiles[count - 1];

            return triple(prev.X, prev.Y, dest.X, dest.Y, 0, 0, _heights[count - 2], ref heightOut, ref cost, out climb)
                ? LineClear : LineBlocked;
        }

        /// <summary>The heights the triple test writes per tile (seg056 byte 2).</summary>
        private readonly List<int> _heights = new List<int>();

        private void Append(int x, int y, int height)
        {
            Tiles.Add(new UWTilePos(x, y));
            _heights.Add(height);
        }

        /// <summary>seg006_1477_2041 (line 45432): appends the tile and tests the previous one as
        /// the middle of the last three (the second tile tests the start against no previous).
        /// A climb step fails the line (dseg_244F).</summary>
        private bool AppendAndTest(int x, int y, TripleDelegate triple)
        {
            Append(x, y, 0);

            int count = Tiles.Count;

            if (count > MaxLineTiles)
                return false;

            int cost = 0;
            bool climb;
            bool ok;

            if (count == 2)
            {
                int heightOut = _heights[1];

                ok = triple(0, 0, Tiles[0].X, Tiles[0].Y, Tiles[1].X, Tiles[1].Y, _heights[0], ref heightOut, ref cost, out climb);
                _heights[1] = heightOut;
            }
            else
            {
                int heightOut = _heights[count - 2];

                ok = triple(Tiles[count - 3].X, Tiles[count - 3].Y, Tiles[count - 2].X, Tiles[count - 2].Y,
                    Tiles[count - 1].X, Tiles[count - 1].Y, _heights[count - 3], ref heightOut, ref cost, out climb);
                _heights[count - 2] = heightOut;
            }

            return ok && !climb;
        }

        // ------------------------------------------------- PathFindBetweenTiles_seg006_1477_12BB (line 43491)

        /// <summary>
        /// The breadth-first search from the start to the goal within the box, at most 32 waves;
        /// a wave's tiles are expanded only while the next wave holds fewer than 64 (the tiles
        /// after that are not expanded at all). The first wave tests the start as the middle towards each
        /// neighbour and returns at once when a neighbour IS the goal - untested. Later waves
        /// test each wave tile as the middle towards its neighbours (never back to its own
        /// previous tile); a neighbour already visited is taken over only from a shallower
        /// depth with a height nearer the target's; the goal, once reached, is tested as the
        /// middle of the final triple with no next tile. Tiles holds the path, start first.
        /// </summary>
        public bool FindPath(int x0, int y0, int startHeight, int x1, int y1, int targetHeight, int range,
            TripleDelegate triple)
        {
            Budget = range & 0xFF;
            Tiles.Clear();
            Jumps.Clear();
            Array.Clear(_cells, 0, _cells.Length);

            int minX = Math.Max(1, Math.Min(x0, x1) - SearchMargin);
            int maxX = Math.Min(0x40, Math.Max(x0, x1) + SearchMargin);
            int minY = Math.Max(1, Math.Min(y0, y1) - SearchMargin);
            int maxY = Math.Min(0x40, Math.Max(y0, y1) + SearchMargin);

            if (!InGrid(x0, y0) || !InGrid(x1, y1))
                return false;

            _cells[x0, y0] = new Cell { PrevX = x0, Height = startHeight };

            _wave.Clear();
            _next.Clear();

            // The first wave (lines 43700-43760).
            for (int at = 0; at < 4; at++)
            {
                int nx = x0 + NeighbourDx[at];
                int ny = y0 + NeighbourDy[at];

                if (!InGrid(nx, ny))
                    continue;

                int heightOut = _cells[nx, ny].Height;
                int cost = 0;
                bool climb;

                if (!triple(0, 0, x0, y0, nx, ny, startHeight, ref heightOut, ref cost, out climb))
                    continue;

                if (nx == x1 && ny == y1)
                {
                    // THE UNTESTED GOAL: a neighbour of the start is the whole path.
                    Tiles.Add(new UWTilePos(x0, y0));
                    Tiles.Add(new UWTilePos(x1, y1));
                    Jumps.Add(false);
                    Jumps.Add(false);

                    return true;
                }

                _cells[nx, ny] = new Cell { PrevX = x0, PrevY = y0, Height = heightOut, Cost = cost & 0x7F, Depth = 1 };

                if (_next.Count < MaxWaveWidth)
                    _next.Add(new UWTilePos(nx, ny));
            }

            int depth = 1;

            while (_next.Count > 0 && depth < MaxDepth)
            {
                _wave.Clear();
                _wave.AddRange(_next);
                _next.Clear();

                for (int at = 0; at < _wave.Count && _next.Count < MaxWaveWidth; at++)
                {
                    UWTilePos cur = _wave[at];
                    Cell curCell = _cells[cur.X, cur.Y];

                    for (int n = 0; n < 4; n++)
                    {
                        int nx = cur.X + NeighbourDx[n];
                        int ny = cur.Y + NeighbourDy[n];

                        if (nx < minX || nx > maxX || ny < minY || ny > maxY || !InGrid(nx, ny))
                            continue;

                        // Never back to the tile this one came from.
                        if (curCell.PrevX == nx && curCell.PrevY == ny)
                            continue;

                        int heightOut = 0;
                        int cost = curCell.Cost;
                        bool climb;

                        if (!triple(curCell.PrevX, curCell.PrevY, cur.X, cur.Y, nx, ny, curCell.Height,
                            ref heightOut, ref cost, out climb))
                            continue;

                        Cell nCell = _cells[nx, ny];
                        bool fresh = nCell.PrevX == 0;

                        if (!fresh && !(curCell.Depth < nCell.Depth
                            && Math.Abs(targetHeight - heightOut) < Math.Abs(targetHeight - nCell.Height)))
                            continue;

                        _cells[nx, ny] = new Cell { PrevX = cur.X, PrevY = cur.Y, Height = heightOut, Cost = cost & 0x7F, Depth = depth + 1 };
                        curCell.Climb = climb;
                        _cells[cur.X, cur.Y] = curCell;

                        if (fresh)
                            _next.Add(new UWTilePos(nx, ny));

                        if (nx == x1 && ny == y1)
                        {
                            // The goal as the middle of the final triple, no next tile.
                            int goalHeight = heightOut;
                            int goalCost = cost;
                            bool goalClimb;

                            if (!triple(cur.X, cur.Y, x1, y1, 0, 0, heightOut, ref goalHeight, ref goalCost, out goalClimb))
                                continue;

                            BuildPath(x1, y1, depth);

                            return true;
                        }
                    }
                }

                depth++;
            }

            return false;
        }

        /// <summary>seg006_1477_1843: the path from the goal back along the previous pointers, start first.</summary>
        private void BuildPath(int goalX, int goalY, int depth)
        {
            Tiles.Clear();
            Jumps.Clear();

            int x = goalX;
            int y = goalY;

            for (int at = 0; at <= depth + 1 && at < MaxLineTiles; at++)
            {
                Tiles.Insert(0, new UWTilePos(x, y));

                Cell cell = _cells[x, y];

                Jumps.Insert(0, cell.Climb);

                if (cell.Depth == 0)
                    break;

                x = cell.PrevX;
                y = cell.PrevY;
            }

            // make_path_from_flood_data: pathsq[0].flag = 0.
            if (Jumps.Count > 0)
                Jumps[0] = false;
        }

        private bool InGrid(int x, int y)
        {
            return x >= 0 && y >= 0 && x < 65 && y < 65;
        }
    }
}
