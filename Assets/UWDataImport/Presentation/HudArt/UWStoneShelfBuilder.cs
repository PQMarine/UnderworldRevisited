#nullable enable

using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// THE STONE SHELF as a deco panel, quilted and grown from the ledge (MAIN.BYT). UWHudArt
    /// forwards to this builder. Build reads MAIN.BYT, Compose works on the frame picture given.
    /// </summary>
    public static class UWStoneShelfBuilder
    {
        // ------------------------------------------------- The stone shelf (MAIN.BYT)

        /// <summary>The narrowest stone shelf: its two ends and a piece.</summary>
        public const int StoneShelfMinWidth = 24;

        /// <summary>The seeds of the pieces' sequence and of the band's (UWSeededRandom).</summary>
        private const uint StonePieceSeed = 0x2545F491u;

        private const uint StoneBandSeed = 0x9E3779B9u;

        /// <summary>
        /// THE STONE SHELF AS A DECO PANEL: to bring over some of the original's look, a stone shelf
        /// freely placed and sized, without a function; one can put the power gem or the flasks on it
        /// as one likes. Plain tiling or random pieces side by side would repeat patterns and break
        /// the top rows' dither (two dark or two lit pixels side by side) and the brightness at the
        /// seams, so:
        ///   - the WHOLE LEDGE under the flasks is the source (81 columns), the flasks' places filled
        ///     with the plain middle's stone: their bluish glass, the gold feet, the frame's wood and,
        ///     on the top surface (rows 150 to 156), the feet's black outline;
        ///   - the shelf is put together from PIECES of it, 10 to 18 columns long, each laid 3 columns
        ///     over the shelf so far ("image quilting"): of all pieces (also mirrored) that keep the
        ///     dither's checkerboard (source and shelf column of the same parity) one that matches
        ///     the overlap closely is picked by a fixed seeded sequence (not the one just used), and
        ///     the seam runs through the overlap along the path of the least difference, row by row;
        ///   - the ledge's right end (6 columns) at the right, joined the same way, and mirrored at
        ///     the left. The same shelf every time; a wider one only grows on the right.
        /// No flood from the border: the rows are all stone, with the original's dithered top edge.
        /// </summary>
        public static UWPicture Build(UWTextures textures, int width)
        {
            return UWClassicLayouts.LayoutOf(textures).BuildStoneShelf(textures, width);
        }

        // ------------------------------------------------- The second game's ledge (UW2 plan stage U6 step 2)

        /// <summary>The second game's narrowest shelf: its two ends and a few columns between.</summary>
        public const int Uw2MinWidth = UWClassicLayoutUw2.Ledge.LeftCap + UWClassicLayoutUw2.Ledge.RightCap + 4;

        private const uint Uw2LedgeSeed = 0x7F4A7C15u;

        /// <summary>
        /// THE SECOND GAME'S STONE SHELF, from its marble ledge (UWClassicLayoutUw2.Ledge): its two bevelled ends as they
        /// are, the marble between grown anew pixel by pixel, column by column from the left (UWTextureSynth.GrowFrom, as
        /// the first game's band), each pixel taking the ledge's pixel of the same row whose surroundings match best -
        /// drawn only from its plain marble, never from the three hollows (spells, compass, runes) nor the ends. The
        /// ledge between its hollows is only a few columns wide each time, too little for the first game's pieces; grown
        /// row by row it keeps the top's light rim and the marble's veins. The same shelf every time; a wider one grows on
        /// the right.
        /// </summary>
        public static UWPicture ComposeUw2(UWPicture main, int width)
        {
            UWPicture ledge = main.Crop(UWClassicLayoutUw2.Ledge.Place);
            int sourceWidth = ledge.Width;
            int rows = ledge.Height;
            int leftCap = UWClassicLayoutUw2.Ledge.LeftCap;
            int rightCap = UWClassicLayoutUw2.Ledge.RightCap;
            UWMask usable = new UWMask(sourceWidth, rows);
            List<int> columns = new List<int>();

            UWPixelOps.MakeOpaque(ledge);

            // The plain marble: not the ends, not a hollow (the compass's by its mask, raised rim and all).
            for (int x = leftCap; x < sourceWidth - rightCap; x++)
            {
                bool any = false;

                for (int y = 0; y < rows; y++)
                {
                    int ledgeX = UWClassicLayoutUw2.Ledge.Left + x;
                    int ledgeY = UWClassicLayoutUw2.Ledge.Top + y;
                    bool hollow = In(UWClassicLayoutUw2.SpellHollow.Place, ledgeX, ledgeY) || In(UWClassicLayoutUw2.RuneHollow.Place, ledgeX, ledgeY)
                        || (In(UWClassicLayoutUw2.CompassRecess.Place, ledgeX, ledgeY)
                            && UWHudMasks.CompassRecessUw2.Is(ledgeX - UWClassicLayoutUw2.CompassRecess.Left, ledgeY - UWClassicLayoutUw2.CompassRecess.Top, 'X'));

                    usable[x, y] = !hollow;
                    any |= !hollow;
                }

                // Two columns off each side of the picture's edge, so the surroundings stay in it.
                if (any && x >= 2 && x < sourceWidth - 2)
                    columns.Add(x);
            }

            int shelfWidth = Math.Max(Uw2MinWidth, width);
            UWPicture shelf = new UWPicture(shelfWidth, rows);
            UWMask known = new UWMask(shelfWidth, rows);

            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < leftCap; x++)
                {
                    shelf.Set(x, y, ledge.Get(x, y));
                    known[x, y] = true;
                }

                for (int x = 0; x < rightCap; x++)
                {
                    shelf.Set(shelfWidth - rightCap + x, y, ledge.Get(sourceWidth - rightCap + x, y));
                    known[shelfWidth - rightCap + x, y] = true;
                }
            }

            UWTextureSynth.GrowFrom(shelf, known, leftCap, shelfWidth - rightCap, 0, rows, 0, rows, ledge, usable, 0,
                columns.ToArray(), 4, new UWSeededRandom(Uw2LedgeSeed));

            return shelf;
        }

        private static bool In(UWRectInt rect, int x, int y)
        {
            return x >= rect.X && y >= rect.Y && x < rect.X + rect.Width && y < rect.Y + rect.Height;
        }

        public static UWPicture Compose(UWPicture main, int width)
        {
            UWPicture ledge = main.Crop(UWMainFrame.StoneLedge);
            int sourceWidth = ledge.Width;
            int rows = ledge.Height;
            UWMask stone = new UWMask(sourceWidth, rows);

            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < sourceWidth; x++)
                {
                    UWColor32 colour = ledge.Get(x, y);
                    int sum = UWPixelRules.Sum(colour);
                    bool hole = sum < UWPixelRules.OutlineBlackSum
                        ? y >= UWHudTuning.StoneShelf.HoleTop && y <= UWHudTuning.StoneShelf.HoleBottom
                        : colour.B > colour.R + UWHudTuning.StoneShelf.HoleBlueOverRed || Math.Abs(colour.R - colour.G) > UWHudTuning.StoneShelf.HoleSpread
                            || Math.Abs(colour.G - colour.B) > UWHudTuning.StoneShelf.HoleSpread;

                    // The back edge's dark dither shade (28/28/36) is bluish too, but stone.
                    stone[x, y] = !hole || (y < UWHudTuning.StoneShelf.DitherShadeRows && sum >= UWPixelRules.OutlineBlackSum
                        && sum < UWHudTuning.StoneShelf.DitherShadeSum);

                    if (!hole)
                        continue;

                    int from = UWMainFrame.StoneMiddleX
                        + (((x - UWMainFrame.StoneMiddleX) % UWMainFrame.StoneMiddleWidth) + UWMainFrame.StoneMiddleWidth) % UWMainFrame.StoneMiddleWidth;

                    ledge.Set(x, y, ledge.Get(from, y));
                }
            }

            // All opaque: the frame picture's black (palette index 0) comes transparent, and on the
            // stone it is the original's dark specks.
            UWPixelOps.MakeOpaque(ledge);

            int shelfWidth = Math.Max(StoneShelfMinWidth, width);
            UWPicture shelf = new UWPicture(shelfWidth, rows);
            UWSeededRandom random = new UWSeededRandom(StonePieceSeed);

            // The left end: the ledge's right end mirrored (the ledge is 81 columns wide, so the
            // mirrored columns keep their parity).
            for (int x = 0; x < UWMainFrame.StoneCapWidth; x++)
            {
                for (int y = 0; y < rows; y++)
                    shelf.Set(x, y, ledge.Get(sourceWidth - 1 - x, y));
            }

            int filled = UWMainFrame.StoneCapWidth;
            int end = shelfWidth - UWMainFrame.StoneCapWidth;
            int lastStart = -UWHudTuning.StoneShelf.PieceMin;
            bool lastMirrored = false;
            List<int> candidates = new List<int>();
            List<long> costs = new List<long>();

            while (filled < end)
            {
                int length = UWHudTuning.StoneShelf.PieceMin + random.Below(UWHudTuning.StoneShelf.PieceRange);
                int at = filled - UWHudTuning.StoneShelf.Overlap;

                candidates.Clear();
                costs.Clear();

                for (int start = UWMainFrame.StoneCapWidth; start + length <= sourceWidth - UWMainFrame.StoneCapWidth; start++)
                {
                    for (int mirror = 0; mirror < 2; mirror++)
                    {
                        bool mirrored = mirror == 1;
                        int first = mirrored ? start + length - 1 : start;

                        if (((first - at) & 1) != 0
                            || (mirrored == lastMirrored && Math.Abs(start - lastStart) < UWHudTuning.StoneShelf.PieceMin))
                            continue;

                        long cost = 0;

                        for (int k = 0; k < UWHudTuning.StoneShelf.Overlap; k++)
                        {
                            int source = mirrored ? first - k : first + k;

                            for (int y = 0; y < rows; y++)
                                cost += UWPixelRules.Distance(shelf.Get(at + k, y), ledge.Get(source, y));
                        }

                        candidates.Add((start * 2) + mirror);
                        costs.Add(cost);
                    }
                }

                // Any of the close matches, so the same overlap does not always call the same piece.
                long best = long.MaxValue;

                foreach (long cost in costs)
                    best = Math.Min(best, cost);

                long limit = best + (best / UWHudTuning.StoneShelf.CloseMatchDivisor);
                int close = 0;

                foreach (long cost in costs)
                    close += cost <= limit ? 1 : 0;

                int pick = random.Below(close);
                int chosen = 0;

                for (int i = 0; i < costs.Count; i++)
                {
                    if (costs[i] <= limit && pick-- == 0)
                    {
                        chosen = candidates[i];
                        break;
                    }
                }

                lastStart = chosen / 2;
                lastMirrored = (chosen & 1) != 0;

                QuiltPiece(shelf, ledge, at, lastMirrored ? lastStart + length - 1 : lastStart,
                    lastMirrored ? -1 : 1, length);
                filled = at + length;
            }

            // The right end as the ledge has it, with the overlap before it; for a shelf whose width
            // has the other parity than the ledge's the ledge's last column is left off.
            int capFirst = sourceWidth - UWMainFrame.StoneCapWidth - UWHudTuning.StoneShelf.Overlap - ((sourceWidth - shelfWidth) & 1);

            QuiltPiece(shelf, ledge, end - UWHudTuning.StoneShelf.Overlap, capFirst, 1, UWHudTuning.StoneShelf.Overlap + UWMainFrame.StoneCapWidth);
            SynthesiseBand(shelf, ledge, stone);

            return shelf;
        }

        /// <summary>
        /// Grows the upper band between the shelf's ends anew pixel by pixel (texture synthesis by
        /// neighbourhood): column by column from the left, each column from the bottom up, every
        /// pixel takes the ledge pixel of the same row (and column parity, for the dither) whose
        /// surroundings - the pixels already in place within two columns and rows - match best,
        /// one of the three best by a fixed seeded sequence of its own. So the band joins the
        /// pieces below and the ends seamlessly, recombines the little stone there is without a
        /// period, and a wider shelf still only grows on the right. Only the ledge's REAL stone
        /// (stone) is drawn from and compared with: the flasks' places are filled with copies of the
        /// middle, which would make the middle's pattern repeat again and again.
        /// </summary>
        private static void SynthesiseBand(UWPicture shelf, UWPicture ledge, UWMask stone)
        {
            int width = shelf.Width;
            int rows = shelf.Height;
            int sourceWidth = ledge.Width;
            UWMask known = new UWMask(width, rows);
            UWSeededRandom random = new UWSeededRandom(StoneBandSeed);
            int[] columns = new int[Math.Max(0, sourceWidth - 4)];

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < rows; y++)
                    known[x, y] = y >= UWMainFrame.StoneBandRows || x < UWMainFrame.StoneCapWidth || x >= width - UWMainFrame.StoneCapWidth;
            }

            // The ledge's columns but the two at each side (their surroundings would leave it); at least
            // four pixels compared.
            for (int at = 0; at < columns.Length; at++)
                columns[at] = 2 + at;

            UWTextureSynth.GrowFrom(shelf, known, UWMainFrame.StoneCapWidth, width - UWMainFrame.StoneCapWidth, 0, UWMainFrame.StoneBandRows,
                0, rows, ledge, stone, 0, columns, 4, random);
        }

        /// <summary>Lays length source columns (from first, in step direction) onto the shelf
        /// at at; in the first UWHudTuning.StoneShelf.Overlap columns it takes the new pixels only
        /// from the path of
        /// the least difference on (one column per row, moving at most one column from row to
        /// row).</summary>
        private static void QuiltPiece(UWPicture shelf, UWPicture ledge, int at, int first, int step, int length)
        {
            int rows = shelf.Height;
            long[,] path = new long[rows, UWHudTuning.StoneShelf.Overlap];

            for (int y = 0; y < rows; y++)
            {
                for (int k = 0; k < UWHudTuning.StoneShelf.Overlap; k++)
                {
                    long above = 0;

                    if (y > 0)
                    {
                        above = path[y - 1, k];

                        if (k > 0)
                            above = Math.Min(above, path[y - 1, k - 1]);

                        if (k < UWHudTuning.StoneShelf.Overlap - 1)
                            above = Math.Min(above, path[y - 1, k + 1]);
                    }

                    path[y, k] = above + UWPixelRules.Distance(shelf.Get(at + k, y), ledge.Get(first + (k * step), y));
                }
            }

            int seam = 0;

            for (int k = 1; k < UWHudTuning.StoneShelf.Overlap; k++)
            {
                if (path[rows - 1, k] < path[rows - 1, seam])
                    seam = k;
            }

            for (int y = rows - 1; y >= 0; y--)
            {
                for (int k = seam; k < length && at + k < shelf.Width; k++)
                    shelf.Set(at + k, y, ledge.Get(first + (k * step), y));

                if (y == 0)
                    break;

                int next = seam;

                if (seam > 0 && path[y - 1, seam - 1] < path[y - 1, next])
                    next = seam - 1;

                if (seam < UWHudTuning.StoneShelf.Overlap - 1 && path[y - 1, seam + 1] < path[y - 1, next])
                    next = seam + 1;

                seam = next;
            }
        }
    }
}
