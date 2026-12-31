#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE GERMAN LETTERS IN THE ORIGINAL FONTS: the classic interface gets new pixel glyphs for a-, o-, u-umlaut, their
    /// capitals and the sharp s in the style of each original font, built at run time - the player's FONT*.SYS
    /// stay untouched. The six fonts hold ASCII only (32 to 126 at most; FONT4X5P and FONTBUTN have no
    /// lowercase), so the new glyphs go beyond the font's own (UWFont.AddGlyph), under their Unicode
    /// code - which is their Latin-1 byte as well.
    ///
    /// THE UMLAUTS are the font's own a o u A O U with two dots:
    ///   - THE DOT is the ink of the font's full stop (one pixel in the small fonts, two by two in
    ///     FONTBIG and FONTCHAR); a font whose full stop is empty (FONTBUTN) takes one row as wide as
    ///     the stem of its I.
    ///   - ONE BLANK ROW between dots and letter where the font has the room above the letter. Where it
    ///     has not, the letter gives up rows that repeat the row above them (a straight stretch: the
    ///     u's stems, the O's sides; the longest stretch first), at most a third of its rows, so the
    ///     gap still fits. Else the dots sit right on the letter where there is room for them alone. A
    ///     capital that reaches the font's top gives up the rows that differ least from a neighbour
    ///     (repeated rows first, the middle one on a tie, the upper of two): for dots and blank row
    ///     where a third of its rows suffice, else for the dots alone. The letter's foot (its
    ///     baseline) stays where it is.
    ///   - THE DOTS stand over the outer ends of the letter's top row, or of its top two rows when the
    ///     top row is too narrow for two dots and a blank column between them; one column further in
    ///     where there is room for that and two blank columns. Where the dots sit right on the letter,
    ///     the placement that touches fewer of its pixels from above is taken - and where even that
    ///     rests half the dots on it (the U's stems would only grow taller), a straight stretch may
    ///     give up to half the letter's rows for the blank row after all.
    /// THE SHARP S is drawn on its own per font (s_sharpS), on the height of the font's b and h, in
    /// its stroke: no font of the game has a letter it could be built from. The fonts without lowercase
    /// get none, as they draw no a, o or u either.
    ///
    /// Nothing of the game's data is kept in the project: the self-check pins only the hashes of the
    /// results (Tools/UWSelfCheck/Pins/font-glyph-hashes.txt).
    /// </summary>
    public static class UWFontGlyphBuilder
    {
        /// <summary>The letters built, in the order of the previews and the pins.</summary>
        public static readonly char[] Characters = { '\u00E4', '\u00F6', '\u00FC', '\u00C4', '\u00D6', '\u00DC', '\u00DF' };

        /// <summary>The umlauts and the letters they are built from.</summary>
        private static readonly char[] s_umlauts = { '\u00E4', '\u00F6', '\u00FC', '\u00C4', '\u00D6', '\u00DC' };

        private static readonly char[] s_bases = { 'a', 'o', 'u', 'A', 'O', 'U' };

        public const char SharpS = '\u00DF';

        /// <summary>
        /// THE SHARP S per font, drawn for the purpose (not from the game): '#' a pixel. Each as tall as
        /// its font and as wide as its b, the stem where the font's b and h have theirs, the top like
        /// their ascender (FONTBIG's flag, FONTCHAR's hook), the lower bow ending in a stroke that
        /// leaves the stem free; the italic one leans like the italic B.
        /// </summary>
        private static readonly Dictionary<UWFonts.FontType, string[]> s_sharpS = new Dictionary<UWFonts.FontType, string[]>
        {
            {
                UWFonts.FontType.Normal, new[]
                {
                    ".##..",
                    "#..#.",
                    "#.#..",
                    "#..#.",
                    "#.##.",
                    "....."
                }
            },
            {
                UWFonts.FontType.Italic, new[]
                {
                    "..##.",
                    ".#..#",
                    ".#.#.",
                    "#...#",
                    "#.##.",
                    ".....",
                    "....."
                }
            },
            {
                UWFonts.FontType.Big, new[]
                {
                    ".####....",
                    "##..##...",
                    "##...##..",
                    "##...##..",
                    "##..##...",
                    "##.##....",
                    "##..##...",
                    "##...##..",
                    "##....##.",
                    "##....##.",
                    "##.####..",
                    ".........",
                    ".........",
                    ".........",
                    "........."
                }
            },
            {
                UWFonts.FontType.CharacterGeneration, new[]
                {
                    "........",
                    "..###...",
                    ".##..#..",
                    ".##..#..",
                    ".##.##..",
                    ".##..##.",
                    ".##..##.",
                    "##.##...",
                    "........",
                    "........"
                }
            }
        };

        /// <summary>Adds the German letters to a loaded font (see the class comment); how many were
        /// added.</summary>
        public static int AddGerman(UWFont font, UWFonts.FontType type)
        {
            if (!font.IsLoaded)
                return 0;

            int added = 0;

            for (int at = 0; at < s_umlauts.Length; at++)
            {
                if (TryBuildUmlaut(font, s_bases[at], out UWFont.Glyph glyph) && font.AddGlyph(s_umlauts[at], glyph))
                    added++;
            }

            if (TryBuildSharpS(font, type, out UWFont.Glyph sharpS) && font.AddGlyph(SharpS, sharpS))
                added++;

            return added;
        }

        /// <summary>The sharp s of this font (s_sharpS), or false for a font without lowercase or
        /// whose height is not the drawing's.</summary>
        public static bool TryBuildSharpS(UWFont font, UWFonts.FontType type, out UWFont.Glyph glyph)
        {
            glyph = default;

            if (!font.IsLoaded || !HasInk(font, 'a') || !s_sharpS.TryGetValue(type, out string[] rows)
                || rows.Length != font.Height)
                return false;

            int width = rows[0].Length;
            byte[] pixels = new byte[width * font.Height];

            for (int y = 0; y < rows.Length; y++)
            {
                if (rows[y].Length != width)
                    throw new InvalidOperationException("UWFontGlyphBuilder: the sharp s of " + type + " has rows of different lengths");

                for (int x = 0; x < width; x++)
                    pixels[(y * width) + x] = rows[y][x] == '#' ? (byte)1 : (byte)0;
            }

            glyph = new UWFont.Glyph { Width = width, Pixels = pixels };
            return true;
        }

        /// <summary>The umlaut over a letter of the font (see the class comment), or false when the
        /// font has no such letter.</summary>
        public static bool TryBuildUmlaut(UWFont font, char baseLetter, out UWFont.Glyph glyph)
        {
            glyph = default;

            if (!font.IsLoaded || !font.TryGetGlyph(baseLetter, out UWFont.Glyph baseGlyph) || !HasInk(baseGlyph))
                return false;

            byte[][] rows = Rows(baseGlyph, font.Height);
            int top = TopRow(rows);
            int body = BottomRow(rows) - top + 1;
            byte[][] dot = Dot(font);
            int dotHeight = dot.Length;
            byte[][]? dropped;

            // The room above the letter: a blank row and the dots - rows the letter repeats may give
            // way for it -, else the dots alone; a capital at the font's top gives way rows that
            // differ least, for the blank row too where a third of its rows suffice.
            if (top >= dotHeight + 1)
                return Compose(rows, baseGlyph.Width, dot, 1, out glyph) >= 0;

            if ((dropped = DropRepeated(rows, dotHeight + 1 - top, body / 3)) != null)
                return Compose(dropped, baseGlyph.Width, dot, 1, out glyph) >= 0;

            if (top >= dotHeight)
                dropped = rows;
            else if (dotHeight + 1 - top <= body / 3)
                return Compose(DropNearest(rows, dotHeight + 1 - top, body / 3), baseGlyph.Width, dot, 1, out glyph) >= 0;
            else
                dropped = DropRepeated(rows, dotHeight - top, body / 3) ?? DropNearest(rows, dotHeight - top, body / 3);

            int touches = Compose(dropped, baseGlyph.Width, dot, 0, out glyph);

            // Dots resting with half their foot or more on the letter merge with it (the U's stems
            // grow taller instead): then a straight stretch may give up to half the letter's rows
            // for the blank row.
            if (touches * 2 >= FootPixels(dot) && (dropped = DropRepeated(rows, dotHeight + 1 - top, body / 2)) != null)
                Compose(dropped, baseGlyph.Width, dot, 1, out glyph);

            return true;
        }

        /// <summary>
        /// The letter's rows with the dots laid on, gap blank rows above its top (as many as fit);
        /// how many of the dots' pixels rest right on the letter's top row (0 with a gap).
        /// </summary>
        private static int Compose(byte[][] rows, int baseWidth, byte[][] dot, int gap, out UWFont.Glyph glyph)
        {
            int height = rows.Length;
            int top = TopRow(rows);
            int dotHeight = dot.Length;
            int dotWidth = dot[0].Length;
            int dotTop = Math.Max(0, top - gap - dotHeight);

            // The dots' columns: over the top row, or the top two rows where the top row is too
            // narrow; sitting right on the letter, the placement touching fewer of its pixels.
            Extent(rows[top], out int left0, out int right0);

            int left1 = left0, right1 = right0;

            if (top + 1 < height && Extent(rows[top + 1], out int nextLeft, out int nextRight))
            {
                left1 = Math.Min(left0, nextLeft);
                right1 = Math.Max(right0, nextRight);
            }

            bool topWide = right0 - left0 + 1 >= (2 * dotWidth) + 1;
            PlaceDots(topWide ? left0 : left1, topWide ? right0 : right1, dotWidth, out int first, out int second);

            int touches = 0;

            if (dotTop + dotHeight == top)
            {
                PlaceDots(topWide ? left1 : left0, topWide ? right1 : right0, dotWidth, out int otherFirst, out int otherSecond);

                touches = Touches(rows[top], dot, first, second);

                int otherTouches = Touches(rows[top], dot, otherFirst, otherSecond);

                if (otherTouches < touches)
                {
                    first = otherFirst;
                    second = otherSecond;
                    touches = otherTouches;
                }
            }

            int width = Math.Max(baseWidth, second + dotWidth);
            byte[] pixels = new byte[width * height];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < baseWidth; x++)
                    pixels[(y * width) + x] = rows[y][x];
            }

            foreach (int dotLeft in new[] { first, second })
            {
                for (int y = 0; y < dotHeight; y++)
                {
                    for (int x = 0; x < dotWidth; x++)
                    {
                        if (dot[y][x] != 0 && dotTop + y < height && dotLeft + x >= 0)
                            pixels[((dotTop + y) * width) + dotLeft + x] = 1;
                    }
                }
            }

            glyph = new UWFont.Glyph { Width = width, Pixels = pixels };
            return touches;
        }

        /// <summary>The pixels of the dots' bottom row, both dots.</summary>
        private static int FootPixels(byte[][] dot)
        {
            int pixels = 0;

            foreach (byte pixel in dot[dot.Length - 1])
            {
                if (pixel != 0)
                    pixels += 2;
            }

            return pixels;
        }

        /// <summary>The two dots' left columns over the columns left to right: at the ends, one
        /// column in where two blank columns stay between them, at least one blank column apart.</summary>
        private static void PlaceDots(int left, int right, int dotWidth, out int first, out int second)
        {
            first = left;
            second = right - dotWidth + 1;

            if (right - left + 1 >= (2 * dotWidth) + 4)
            {
                first++;
                second--;
            }

            if (second - first < dotWidth + 1)
                second = first + dotWidth + 1;
        }

        /// <summary>How many of the dots' bottom pixels stand right above a pixel of the row.</summary>
        private static int Touches(byte[] row, byte[][] dot, int first, int second)
        {
            int touches = 0;
            byte[] bottom = dot[dot.Length - 1];

            foreach (int left in new[] { first, second })
            {
                for (int x = 0; x < bottom.Length; x++)
                {
                    int at = left + x;

                    if (bottom[x] != 0 && at >= 0 && at < row.Length && row[at] != 0)
                        touches++;
                }
            }

            return touches;
        }

        /// <summary>The font's dot (see the class comment): rows of its pixels, at least one.</summary>
        private static byte[][] Dot(UWFont font)
        {
            if (font.TryGetGlyph('.', out UWFont.Glyph stop) && HasInk(stop))
            {
                byte[][] rows = Rows(stop, font.Height);
                int top = TopRow(rows);
                int bottom = BottomRow(rows);
                int left = int.MaxValue, right = -1;

                for (int y = top; y <= bottom; y++)
                {
                    if (Extent(rows[y], out int rowLeft, out int rowRight))
                    {
                        left = Math.Min(left, rowLeft);
                        right = Math.Max(right, rowRight);
                    }
                }

                byte[][] dot = new byte[bottom - top + 1][];

                for (int y = 0; y < dot.Length; y++)
                {
                    dot[y] = new byte[right - left + 1];
                    Array.Copy(rows[top + y], left, dot[y], 0, dot[y].Length);
                }

                return dot;
            }

            // No full stop: one row as wide as the I's stem (its narrowest run of pixels).
            int stem = int.MaxValue;

            if (font.TryGetGlyph('I', out UWFont.Glyph i) && HasInk(i))
            {
                foreach (byte[] row in Rows(i, font.Height))
                {
                    int run = 0;

                    for (int x = 0; x <= row.Length; x++)
                    {
                        if (x < row.Length && row[x] != 0)
                        {
                            run++;
                            continue;
                        }

                        if (run > 0)
                            stem = Math.Min(stem, run);

                        run = 0;
                    }
                }
            }

            byte[] one = new byte[stem == int.MaxValue ? 1 : stem];

            for (int x = 0; x < one.Length; x++)
                one[x] = 1;

            return new[] { one };
        }

        /// <summary>The rows with count rows dropped that each repeat the row above them, or null when
        /// there are not that many (or more than most). A dropped row moves everything above it one
        /// row down; the most repeated stretch gives first.</summary>
        private static byte[][]? DropRepeated(byte[][] rows, int count, int most)
        {
            if (count > most)
                return null;

            byte[][] kept = rows;

            for (int drop = 0; drop < count; drop++)
            {
                int top = TopRow(kept);
                int bottom = BottomRow(kept);
                int best = -1, bestRun = 0;

                for (int y = top + 1; y <= bottom; y++)
                {
                    if (!Same(kept[y], kept[y - 1]))
                        continue;

                    // The length of the stretch of equal rows this one belongs to.
                    int from = y - 1;
                    int to = y;

                    while (from > top && Same(kept[from - 1], kept[y]))
                        from--;

                    while (to < bottom && Same(kept[to + 1], kept[y]))
                        to++;

                    if (to - from + 1 > bestRun)
                    {
                        bestRun = to - from + 1;
                        best = y;
                    }
                }

                if (best < 0)
                    return null;

                kept = DropRow(kept, best);
            }

            return kept;
        }

        /// <summary>The rows with up to count rows dropped, each the inner row that differs least
        /// from a neighbour (repeated rows count as differing by nothing); the middle one on a tie,
        /// the upper of two equally near it. At most most.</summary>
        private static byte[][] DropNearest(byte[][] rows, int count, int most)
        {
            byte[][] kept = rows;

            for (int drop = 0; drop < Math.Min(count, most); drop++)
            {
                int top = TopRow(kept);
                int bottom = BottomRow(kept);
                int best = -1, bestDifference = int.MaxValue, bestDistance = int.MaxValue;

                for (int y = top + 1; y < bottom; y++)
                {
                    int difference = Math.Min(Difference(kept[y], kept[y - 1]), Difference(kept[y], kept[y + 1]));
                    // Twice the distance to the middle, so a middle between two rows stays whole.
                    int distance = Math.Abs((2 * y) - (top + bottom));

                    if (difference < bestDifference || (difference == bestDifference && distance < bestDistance))
                    {
                        best = y;
                        bestDifference = difference;
                        bestDistance = distance;
                    }
                }

                if (best < 0)
                    break;

                kept = DropRow(kept, best);
            }

            return kept;
        }

        /// <summary>The rows without row row: everything above it one row down, a blank row on top.</summary>
        private static byte[][] DropRow(byte[][] rows, int row)
        {
            byte[][] result = new byte[rows.Length][];

            result[0] = new byte[rows[0].Length];

            for (int y = 1; y <= row; y++)
                result[y] = rows[y - 1];

            for (int y = row + 1; y < rows.Length; y++)
                result[y] = rows[y];

            return result;
        }

        private static byte[][] Rows(UWFont.Glyph glyph, int height)
        {
            byte[][] rows = new byte[height][];

            for (int y = 0; y < height; y++)
            {
                rows[y] = new byte[glyph.Width];
                Array.Copy(glyph.Pixels, y * glyph.Width, rows[y], 0, glyph.Width);
            }

            return rows;
        }

        private static bool HasInk(UWFont font, char letter)
        {
            return font.TryGetGlyph(letter, out UWFont.Glyph glyph) && HasInk(glyph);
        }

        private static bool HasInk(UWFont.Glyph glyph)
        {
            if (glyph.Width <= 0 || glyph.Pixels == null)
                return false;

            foreach (byte pixel in glyph.Pixels)
            {
                if (pixel != 0)
                    return true;
            }

            return false;
        }

        private static int TopRow(byte[][] rows)
        {
            for (int y = 0; y < rows.Length; y++)
            {
                if (Extent(rows[y], out _, out _))
                    return y;
            }

            return -1;
        }

        private static int BottomRow(byte[][] rows)
        {
            for (int y = rows.Length - 1; y >= 0; y--)
            {
                if (Extent(rows[y], out _, out _))
                    return y;
            }

            return -1;
        }

        /// <summary>The first and last column with a pixel; false for a blank row.</summary>
        private static bool Extent(byte[] row, out int left, out int right)
        {
            left = -1;
            right = -1;

            for (int x = 0; x < row.Length; x++)
            {
                if (row[x] == 0)
                    continue;

                if (left < 0)
                    left = x;

                right = x;
            }

            return left >= 0;
        }

        private static bool Same(byte[] a, byte[] b)
        {
            return Difference(a, b) == 0;
        }

        private static int Difference(byte[] a, byte[] b)
        {
            int difference = 0;

            for (int x = 0; x < a.Length; x++)
            {
                if ((a[x] != 0) != (b[x] != 0))
                    difference++;
            }

            return difference;
        }
    }
}
