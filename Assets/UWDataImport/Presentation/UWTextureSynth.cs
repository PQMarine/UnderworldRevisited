#nullable enable

using System;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// THE HUD ART'S TEXTURE SYNTHESIS BY NEIGHBOURHOOD:
    /// the stone shelf's band (UWStoneShelfBuilder), the Classic Wide strips (UWClassicWideBuilder)
    /// and the compass disc's F pixels (UWCompassDiscBuilder) grow a pixel by taking a source pixel
    /// whose surroundings match the pixels already in place - one of the three best by a seeded
    /// sequence. The top-3 insertion is shared here.
    ///
    /// A picture stays the same only as long as the candidates come in the same order and the draws
    /// from the same sequence: of equal costs the one found first stays ahead.
    /// </summary>
    public static class UWTextureSynth
    {
        /// <summary>How many of the best candidates a pixel picks from.</summary>
        public const int Best = 3;

        /// <summary>Offers a candidate to the best so far (costs and candidates, Best long,
        /// cheapest first; found the candidates offered before, counted on here). A candidate goes
        /// before the ones that cost more, not before the ones that cost the same.</summary>
        public static void PickBest3(long[] costs, int[] candidates, ref int found, long cost, int candidate)
        {
            // Keep the three cheapest, cheapest first.
            int slot = Math.Min(found, Best);

            while (slot > 0 && costs[slot - 1] > cost)
            {
                if (slot < Best)
                {
                    costs[slot] = costs[slot - 1];
                    candidates[slot] = candidates[slot - 1];
                }

                slot--;
            }

            if (slot < Best)
            {
                costs[slot] = cost;
                candidates[slot] = candidate;
            }

            found++;
        }

        /// <summary>One of the best candidates kept (found over 0), by the next draw of the
        /// sequence.</summary>
        public static int PickOne(int[] candidates, int found, UWSeededRandom random)
        {
            return candidates[random.Below(Math.Min(found, Best))];
        }

        /// <summary>
        /// How well the source pixel (sourceX, sourceY) fits the target pixel (x, y): the
        /// colour distances between the pixels around both, within two columns and rows - only where
        /// the target's pixel is known (known), lies in the target's rows top to bottom
        /// (exclusive) and inside its width, and the source's may be drawn from (usable, its rows
        /// counted from usableTop; outside it nothing may). The average over the pixels compared
        /// (their number differs at the edges), times 24, so few compared pixels do not look like a
        /// good match; false when fewer than minCompared were compared. The source may be the
        /// target itself (the compass disc grows from its own granite).
        /// </summary>
        public static bool MatchCost(UWPicture target, UWMask known, int x, int y, int top, int bottom,
            UWPicture source, UWMask usable, int usableTop, int sourceX, int sourceY, int minCompared, out long cost)
        {
            long totalCost = 0;
            int compared = 0;

            for (int dy = -2; dy <= 2; dy++)
            {
                int neighbourY = y + dy;
                int sy = sourceY + dy - usableTop;

                if (neighbourY < top || neighbourY >= bottom || sy < 0 || sy >= usable.Height)
                    continue;

                for (int dx = -2; dx <= 2; dx++)
                {
                    int neighbourX = x + dx;
                    int sx = sourceX + dx;

                    if ((dx == 0 && dy == 0) || neighbourX < 0 || neighbourX >= target.Width || !known[neighbourX, neighbourY]
                        || sx < 0 || sx >= usable.Width || !usable[sx, sy])
                        continue;

                    totalCost += UWPixelRules.Distance(target.Get(neighbourX, neighbourY), source.Get(sx, sourceY + dy));
                    compared++;
                }
            }

            if (compared < minCompared)
            {
                cost = 0;

                return false;
            }

            cost = totalCost * 24 / compared;

            return true;
        }

        /// <summary>
        /// GROWS COLUMNS of the target (x0 to x1, exclusive) pixel by pixel, column by column from
        /// the left, each from row row1 - 1 up to row0: every pixel takes the source pixel of the
        /// same row from one of columns of the same column parity (for the dither) whose pixel may
        /// be drawn from (usable, rows from usableTop) and whose surroundings match best
        /// (MatchCost within the rows top to bottom, at least minCompared pixels compared) - one
        /// of the three best by random, in the order of columns. Every pixel visited counts as
        /// known afterwards, also one nothing matched (it keeps what it had). The stone shelf's band
        /// and the Classic Wide strips; the compass disc's F pixels go in another order (an onion from
        /// the edge in) and from anywhere on the disc's top, so it uses MatchCost and PickBest3 alone.
        /// </summary>
        public static void GrowFrom(UWPicture target, UWMask known, int x0, int x1, int row0, int row1, int top, int bottom,
            UWPicture source, UWMask usable, int usableTop, int[] columns, int minCompared, UWSeededRandom random)
        {
            long[] bestCosts = new long[Best];
            int[] best = new int[Best];

            for (int x = x0; x < x1; x++)
            {
                for (int y = row1 - 1; y >= row0; y--)
                {
                    int found = 0;

                    foreach (int sourceColumn in columns)
                    {
                        if (((sourceColumn - x) & 1) != 0 || !usable[sourceColumn, y - usableTop])
                            continue;

                        if (!MatchCost(target, known, x, y, top, bottom, source, usable, usableTop, sourceColumn, y, minCompared,
                            out long cost))
                            continue;

                        PickBest3(bestCosts, best, ref found, cost, sourceColumn);
                    }

                    if (found > 0)
                        target.Set(x, y, source.Get(PickOne(best, found, random), y));

                    known[x, y] = true;
                }
            }
        }
    }
}
