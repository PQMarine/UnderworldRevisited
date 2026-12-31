#nullable enable

using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// CLASSIC WIDE: the original's frame pulled to a wider screen (MAIN.BYT, COMPASS.GR). Build reads the pictures,
    /// Compose works on the frame picture and the compass's disc picture given. The bands, cuts,
    /// sources and hole are the game's (UWClassicWideGeometry, also for the second game's frame); the static members
    /// below are the first game's. UWHudArt forwards to this builder.
    /// </summary>
    public static class UWClassicWideBuilder
    {
        // ------------------------------------------------- The classic frame widened (Classic Wide)

        /// <summary>
        /// THE ORIGINAL'S FRAME (MAIN.BYT) PULLED TO A WIDER SCREEN, "Classic Wide": the picture cut at fixed places and columns put in, half of
        /// them left of the middle, half right, so the left command column, the right panel with
        /// the flasks, the gargoyle, the compass, the rune hollow and both side bars (the dragons
        /// wind round them, UWHudDragons) keep their look, and the view's hole, the ledge and the
        /// message scroll grow. The cuts, by band of rows:
        ///   - the top bar (rows 0 to 18) at x 78 and 198: in the plain bar only, between the
        ///     corner ornaments and the gargoyle's claws;
        ///   - the view (rows 19 to 127): the hole, nothing to draw;
        ///   - the ledge (rows 128 to 167) at x 100 (the left stone, right of the active spell
        ///     icons' places, x 52 to 99, left of the compass base's outline at 104) and at x 173
        ///     (between the compass base's outline and the rune hollow: the hollow, the right
        ///     dragon's head lying over its right end and the bar move together - a cut
        ///     right of the hollow would split the head);
        ///   - the message scroll (rows 168 to 199) at x 82 and 223, the dark paper being uniform.
        /// THE COLUMNS PUT IN ARE GROWN PIXEL BY PIXEL as the stone shelf's band (SynthesiseBand):
        /// every pixel takes a pixel of the same row from the band's plain source (the left stone,
        /// x 56 to 103; the bar, x 72 to 82 and 194 to 203; the paper, x 40 to 109 and 170 to 229)
        /// whose surroundings match the pixels already in place best - one of the three best by a
        /// seeded sequence -, of the same column parity. The RUST MARKS are left out of the source
        /// (a whole wood row, the ledge's edges, stays): copied blocks with their
        /// rust show every shape that comes twice; grown stone has no period and no
        /// shape to recognise. The picture's black is opaque (the screen is black there); only the
        /// hole is transparent.
        /// </summary>
        public sealed class ClassicWideFrame
        {
            /// <summary>The widened picture, (320 + Extra) x 200.</summary>
            public readonly UWPicture Picture;

            /// <summary>The columns put in, and how many of them left of the middle part.</summary>
            public int Extra;

            public int Left;

            /// <summary>The view's hole in the widened picture.</summary>
            public UWRectInt Hole;

            public ClassicWideFrame(UWPicture picture)
            {
                Picture = picture;
            }
        }

        /// <summary>Where an original pixel column lies in a frame widened by extra columns (half of
        /// them left of the middle): unchanged left of its band's first cut, half of extra further
        /// between the cuts, extra further right of the second cut.</summary>
        public static int ClassicWideShiftX(int x, int y, int extra)
        {
            return UWClassicWideGeometry.Uw1.ShiftX(x, y, extra);
        }

        /// <summary>The bands' first rows (the top bar from row 0) and the view's hole
        /// (UWClassicLayout.ClassicWide).</summary>
        public const int ClassicWideTopRows = UWClassicLayout.ClassicWide.TopRows;

        public const int ClassicWideLedgeTop = UWClassicLayout.ClassicWide.LedgeTop;

        public const int ClassicWideScrollTop = UWClassicLayout.ClassicWide.ScrollTop;

        public static readonly UWRectInt ClassicWideHole = UWClassicLayout.ClassicWide.Hole;

        /// <summary>The camera's area in the classic scheme (UWGameUI: x 50 to 226, rows 17 to 138),
        /// the hole's flood bounded by it.</summary>
        public const int ClassicWideCameraLeft = UWClassicLayout.Frame.WindowHoleLeft;

        public const int ClassicWideCameraRight = UWClassicLayout.Frame.WindowHoleRight;

        public const int ClassicWideCameraTop = UWClassicLayout.Frame.WindowHoleTop;

        public const int ClassicWideCameraBottom = UWClassicLayout.Frame.WindowHoleBottom;

        /// <summary>The band of the view (rows TopRows to LedgeTop), the hole between its cuts.</summary>
        private const int ViewBand = 1;

        /// <summary>A band's first (0) or second (1) cut, by a row from the top.</summary>
        public static int ClassicWideCut(int row, int which)
        {
            return UWClassicWideGeometry.Uw1.Cut(row, which);
        }

        /// <summary>The seed of the grown columns' sequence, one for all bands (UWSeededRandom).</summary>
        private const uint ClassicWideSeed = 0xC0FFEE11u;

        public static ClassicWideFrame Build(UWTextures textures, int extra)
        {
            UWClassicWideGeometry geometry = UWClassicWideGeometry.Of(textures);
            UWTexture? compassDisc = geometry.CoversBakedNeedle ? textures.GetTextureByType(UWTexture.TextureTypes.COMPASS, 0) : null;

            return Compose(UWMainFrame.Picture(textures), compassDisc != null ? UWPicture.From(compassDisc) : null, extra, geometry);
        }

        /// <summary>The widened frame from the frame picture and the compass's disc picture
        /// (COMPASS.GR 0; null: the baked needle stays), cut as the game's geometry says (the first game's when none).</summary>
        public static ClassicWideFrame Compose(UWPicture main, UWPicture? compassDisc, int extra, UWClassicWideGeometry? geometry = null)
        {
            UWClassicWideGeometry resolvedGeometry = geometry ?? UWClassicWideGeometry.Uw1;
            UWPicture mainPicture = main;
            int extraWidth = Math.Max(0, extra);
            int left = extraWidth / 2;
            int width = mainPicture.Width + extraWidth;
            int height = mainPicture.Height;
            UWPicture widePicture = new UWPicture(width, height);
            UWMask known = new UWMask(width, height);
            int[] bandTops = { 0, resolvedGeometry.TopRows, resolvedGeometry.LedgeTop, resolvedGeometry.ScrollTop, height };
            UWSeededRandom random = new UWSeededRandom(ClassicWideSeed);

            for (int band = 0; band < 4; band++)
            {
                int y0 = bandTops[band];
                int y1 = bandTops[band + 1];
                int[] cuts = resolvedGeometry.Cuts[band];
                int cutCount = cuts.Length;

                for (int y = y0; y < y1; y++)
                {
                    // THE VIEW'S RIM STAYS WITH ITS SIDE (GitHub issue 15): in rows 118 to 122 the one-pixel black rim steps in to
                    // x 53 and 222, onto the view band's cuts, and would move with the middle into the view as black dots in the
                    // view of Classic Wide. A cut lying on an opaque
                    // pixel moves past it, row by row; the table (ClassicWideShiftX) stays as it is. The second game's
                    // frame: past a pixel that is not its window's black. The band's first and last cut.
                    int rowCutLeft = cuts[0];
                    int rowCutRight = cuts[cutCount - 1];

                    if (band == ViewBand)
                    {
                        while (rowCutLeft < rowCutRight && !resolvedGeometry.IsHolePixel(mainPicture.Get(rowCutLeft, y)))
                            rowCutLeft++;

                        while (rowCutRight > rowCutLeft && !resolvedGeometry.IsHolePixel(mainPicture.Get(rowCutRight - 1, y)))
                            rowCutRight--;
                    }

                    for (int x = 0; x < mainPicture.Width; x++)
                    {
                        int passed = 0;

                        while (passed < cutCount
                            && x >= (passed == 0 ? rowCutLeft : passed == cutCount - 1 ? rowCutRight : cuts[passed]))
                            passed++;

                        int to = x + UWClassicWideGeometry.Share(extraWidth, passed, cutCount);

                        widePicture.Set(to, y, mainPicture.Get(x, y));
                        known[to, y] = true;
                    }
                }

                int[] sources = resolvedGeometry.Sources[band];

                if (sources.Length == 0)
                    continue;

                // At each cut its share, from the left (two cuts: half at the first, the rest at the second).
                for (int cut = 0; cut < cutCount; cut++)
                {
                    int before = UWClassicWideGeometry.Share(extraWidth, cut, cutCount);

                    GrowClassicWideStrip(widePicture, known, mainPicture, cuts[cut] + before,
                        UWClassicWideGeometry.Share(extraWidth, cut + 1, cutCount) - before, y0, y1, sources, random);
                }
            }

            // The compass without its needle: MAIN.BYT has the north needle baked in, which the
            // classic scheme covers with the disc pictures (COMPASS.GR 0 to 3, UWHudCompass); the
            // compass element lies on it with its own.
            if (compassDisc != null)
                widePicture.Overlay(compassDisc,
                    UWClassicLayout.Compass.Left + resolvedGeometry.ShiftX(UWClassicLayout.Compass.Left, UWClassicLayout.Compass.Top, extraWidth),
                    UWClassicLayout.Compass.Top);

            // The hole: MAIN.BYT's transparent pixels reached from the view's middle, within the
            // camera's area (the classic scheme's, x 50 to 226 and rows 17 to 138, widened) - not the
            // frame's black outlines on the ledge, which a plain rect would take. All else opaque.
            // The first game's flood passes only clear pixels (IsHolePixel), not every black one: that would take the
            // view's one-pixel black rim (x 51 and 224, rows 18 and 131) and a few outline pixels at the vines and the
            // ledge, so the view would show through there, unlike the original's frame at 4:3.
            // The second game's frame has no clear pixel: there the flood runs over its window's black (the columns put
            // in are unset, black as well), the gargoyle's teeth over the view's first rows staying.
            UWRectInt hole = new UWRectInt(resolvedGeometry.Hole.X, resolvedGeometry.Hole.Y, resolvedGeometry.Hole.Width + extraWidth, resolvedGeometry.Hole.Height);
            int start = ((hole.Y + (hole.Height / 2)) * width) + hole.X + (hole.Width / 2);
            UWMask holeMask = UWMask.Flood(width, height, new[] { start }, (x, y) =>
                x >= resolvedGeometry.CameraLeft && x < resolvedGeometry.CameraRight + extraWidth && y >= resolvedGeometry.CameraTop && y < resolvedGeometry.CameraBottom
                && resolvedGeometry.IsHolePixel(widePicture.Get(x, y)));

            UWPixelOps.Clear(widePicture, holeMask);
            UWPixelOps.MakeOpaque(widePicture, holeMask);

            return new ClassicWideFrame(widePicture) { Extra = extraWidth, Left = left, Hole = hole };
        }

        /// <summary>
        /// Grows count columns at at of the widened picture, rows y0 to y1, from the
        /// original's source ranges: column by column, each from the bottom up, every pixel the
        /// source pixel of the same row and column parity whose known surroundings (within two
        /// columns and rows, the rust left out) match best - one of the three best.
        /// </summary>
        private static void GrowClassicWideStrip(UWPicture widePicture, UWMask known, UWPicture main, int at, int count, int y0, int y1,
            int[] sources, UWSeededRandom random)
        {
            if (count <= 0)
                return;

            List<int> columns = new List<int>();

            for (int range = 0; range < sources.Length; range += 2)
            {
                for (int x = sources[range]; x < sources[range + 1]; x++)
                    columns.Add(x);
            }

            // The source's mask: the rust left out, except in rows that are mostly rust (the
            // ledge's wooden edges) - there everything counts.
            int rows = y1 - y0;
            UWMask stone = new UWMask(main.Width, rows);

            for (int y = 0; y < rows; y++)
            {
                int rust = 0;

                foreach (int x in columns)
                    rust += UWPixelRules.IsRust(main.Get(x, y0 + y)) ? 1 : 0;

                bool woodRow = rust * 10 > columns.Count * UWHudTuning.ClassicWide.WoodRowTenths;

                foreach (int x in columns)
                    stone[x, y] = woodRow || !UWPixelRules.IsRust(main.Get(x, y0 + y));
            }

            // Only the source's columns are set in the mask, so a neighbour outside the ranges is never
            // compared; at least four pixels compared.
            UWTextureSynth.GrowFrom(widePicture, known, at, at + count, y0, y1, y0, y1, main, stone, y0, columns.ToArray(), 4,
                random);
        }
    }
}
