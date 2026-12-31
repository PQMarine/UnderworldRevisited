#nullable enable

using System;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// THE MODERN MESSAGE SCROLL'S PAPER (MAIN.BYT, SCRLEDGE.GR). It is engine-free. Build reads the
    /// pictures, Compose works on the frame picture and the two edge pictures given; UWModernScroll
    /// keeps the texture, the text and where the scroll goes, and the colour help is applied when the
    /// picture is uploaded (UWUploadPixels), as for the other builders' pictures.
    ///
    /// The frame picture (MAIN.BYT) only draws the scroll's OUTLINE - the wooden rollers at both
    /// ends with their knobs, the rims above and below; the paper between them the game fills with
    /// one colour, #8C6854 (UWHudMessageLog). So the picture here is the frame's rows 167-199 over
    /// its whole width, the frame's dark ground around the ends left transparent, the paper filled -
    /// and TALLER on request: a row of the rollers' plain middle (183) is repeated, and the rolling
    /// edges (SCRLEDGE.GR, 4x29 at x 11 and 306) get the same rows in their middle.
    /// </summary>
    public static class UWScrollPaperBuilder
    {
        /// <summary>The frame picture's rows of the scroll, the rim's top to the bottom. Row 166 above
        /// it belongs to the frame hanging over the scroll - the view's wooden bar and the compass's
        /// pedestal - so it is not part of the scroll.</summary>
        public const int SourceTop = 167;

        public const int SourceRows = 33;

        /// <summary>Where the pedestal's outline still lies on the rim's top row (x 131 to 145): the rim
        /// there is taken from the same row this far to the left.</summary>
        private const int PedestalLeft = 131;

        private const int PedestalRight = 145;

        private const int PedestalPatch = 15;

        /// <summary>The upper rods' knobs (rows 167 to 175, x 0-8 and 310-319) lie under the shelves'
        /// dithered shadow; they are drawn as the lower knobs, this many rows down, which are clean
        /// and of the same shape.</summary>
        private const int UpperKnobLast = 175;

        private const int KnobLeftEnd = 8;

        private const int KnobRightStart = 310;

        private const int LowerKnobOffset = 22;

        /// <summary>The frame's dark ground around the scroll's ends (0/0/4) - not black, which outlines
        /// the rods' knobs: the ground is made transparent, and the knobs' black outline (palette index 0)
        /// must stay opaque.</summary>
        private static bool IsGround(UWColor32 colour)
        {
            return colour.R == 0 && colour.G == 0 && colour.B == 4;
        }

        /// <summary>The row of the plain middle that is repeated to make it taller.</summary>
        private const int RepeatRow = 183;

        /// <summary>The paper (the classic box): from x 15, rows 169-198.</summary>
        public const int PaperLeft = 15;

        public const int PaperTop = 169;

        public const int PaperWidth = 291;

        private const int PaperRows = 30;

        private const int EdgeLeftX = 11;

        private const int EdgeRightX = 306;

        /// <summary>The edge strips' row repeated for a taller scroll - their middle.</summary>
        private const int EdgeRepeatRow = 14;

        /// <summary>The paper's colour, as the game fills the classic box (UWHudMessageLog).</summary>
        public static readonly UWColor32 Paper = new UWColor32(0x8C, 0x68, 0x54, 255);

        /// <summary>
        /// The scroll's picture, extra rows taller than the frame's (fewer for a negative one), the
        /// edges at their frame edgeFrame (UWScrollEdgeRules). wideFrame: CLASSIC WIDE's widened
        /// frame picture, whose own bottom rows are taken - the right knobs, the right edge and the
        /// pedestal's patch lie where its parts moved; null: MAIN.BYT itself. Null when MAIN.BYT is
        /// missing or not the frame's size.
        /// </summary>
        public static UWPicture? Build(UWTextures textures, UWPicture wideFrame, int extra, int edgeFrame, int widen = 0)
        {
            return UWClassicLayouts.LayoutOf(textures).BuildScrollPaper(textures, wideFrame, extra, edgeFrame, widen);
        }

        /// <summary>The first game's scroll, and either game's on CLASSIC WIDE's widened frame (Build, through the layout;
        /// the second game takes its own, BuildUw2, without one).</summary>
        public static UWPicture? BuildFromFrame(UWTextures textures, UWPicture wideFrame, int extra, int edgeFrame, int widen)
        {
            UWPicture frame = wideFrame;
            int? pedestalShift = null;

            if (frame == null)
            {
                UWTexture main;

                try
                {
                    main = textures.GetTextureByType(UWTexture.TextureTypes.MAIN, 0);
                }
                catch
                {
                    return null;
                }

                if (main == null || main.Width != UWClassicLayout.Screen.Width || main.Height < SourceTop + SourceRows)
                    return null;

                frame = UWMainFrame.Picture(textures);

                if (widen > 0)
                {
                    frame = Widen(frame, widen);
                    pedestalShift = 0;
                }
                else if (widen < 0)
                {
                    frame = Narrow(frame, -widen, out int narrowShift);
                    pedestalShift = narrowShift;
                }
            }

            return Compose(frame, Edge(textures, UWScrollEdgeRules.GetMainLeftImage(edgeFrame)),
                Edge(textures, UWScrollEdgeRules.GetMainRightImage(edgeFrame)), extra, wideFrame != null, pedestalShift);
        }

        // ------------------------------------------------- The second game's scroll (UW2 plan stage U6 step 2b)

        /// <summary>
        /// THE SECOND GAME'S SCROLL (UWClassicLayoutUw2.MessageLog, ScrollPicture): the frame's rows 167 to 199 from the
        /// left knobs to the right ones - the rods above and below, the knobs at both ends -, the frame's dark ground
        /// (0, 0, 4) and the pillars' bluish stone beside the knobs left transparent, everything else opaque; the paper
        /// filled in its colour (palette 0x71) over the rows the classic screen fills (169 to 197, its last row the rod's);
        /// the rolling edges (SCRLEDGE.GR, the left from 0, the right from 5, by the frame of edgeFrame) laid on at 12
        /// and 224, opaque as that screen draws them. Taller by the first game's rule (a row of the plain middle repeated,
        /// the edges' middle row too); wider or narrower by a plain column of the rods (Uw2WidenColumn), the knobs and the
        /// edges keeping their shape.
        /// </summary>
        public static UWPicture? BuildUw2(UWTextures textures, int extra, int edgeFrame, int widen = 0)
        {
            UWTexture main;

            try
            {
                main = textures.GetTextureByType(UWTexture.TextureTypes.MAIN, 0);
            }
            catch
            {
                return null;
            }

            if (main == null || main.Width != UWClassicLayout.Screen.Width || main.Height < SourceTop + SourceRows)
                return null;

            // The frame picture's own palettes (palette 0, as the classic screen fills the paper).
            UWPalette? palette = main.Palettes.GetPalette(0);
            UWColor32 paper = palette != null ? UWPixelOps.Opaque(palette.GetUWColor(UWClassicLayoutUw2.MessageLog.PaperColour)) : Paper;
            int frames = UWClassicLayoutUw2.MessageLog.EdgeFrames;
            int frame = ((edgeFrame % frames) + frames) % frames;

            return ComposeUw2(UWMainFrame.Picture(textures), Edge(textures, UWClassicLayoutUw2.MessageLog.EdgeLeftFirst + frame),
                Edge(textures, UWClassicLayoutUw2.MessageLog.EdgeRightFirst + frame), paper, extra, widen);
        }

        /// <summary>The rods' plain column repeated to widen the second game's scroll, and the run taken out to narrow it.</summary>
        public const int Uw2WidenColumn = 120;

        private const int Uw2NarrowFirst = 32;

        /// <summary>The most columns the second game's scroll can be narrowed.</summary>
        public const int Uw2MaxNarrow = 160;

        /// <summary>The second game's scroll's own width (from its left knobs to its right ones) and where its paper begins
        /// in it.</summary>
        public static int Uw2Width => UWClassicLayoutUw2.ScrollPicture.Width;

        public static int Uw2PaperLeft => UWClassicLayoutUw2.MessageLog.Left - UWClassicLayoutUw2.ScrollPicture.Left;

        public static UWPicture ComposeUw2(UWPicture main, UWPicture? leftEdge, UWPicture? rightEdge, UWColor32 paper, int extra, int widen)
        {
            UWRectInt place = UWClassicLayoutUw2.ScrollPicture.Place;
            int clampedWiden = Math.Max(-Uw2MaxNarrow, widen);
            int width = place.Width + clampedWiden;
            int height = SourceRows + extra;
            UWPicture result = new UWPicture(width, height);

            for (int row = 0; row < height; row++)
            {
                int source = SourceRow(row, SourceTop, RepeatRow, extra);

                for (int x = 0; x < width; x++)
                {
                    UWColor32 colour = main.Get(place.X + Uw2SourceColumn(x, clampedWiden), source);

                    // The ground and the pillars' stone beside the knobs (bluish) stay clear; rods and knobs are brown.
                    if (IsGround(colour) || colour.B > colour.R)
                        continue;

                    result.Set(x, row, UWPixelOps.Opaque(colour));
                }
            }

            int paperLeft = Uw2PaperLeft;
            int paperWidth = UWClassicLayoutUw2.MessageLog.Width + clampedWiden;

            for (int row = PaperTop - SourceTop; row < PaperTop - SourceTop + UWClassicLayoutUw2.MessageLog.Height - 1 + extra; row++)
            {
                for (int x = paperLeft; x < paperLeft + paperWidth; x++)
                    result.Set(x, row, paper);
            }

            LayEdge(result, Top(leftEdge, UWClassicLayoutUw2.MessageLog.EdgeHeight), UWClassicLayoutUw2.MessageLog.EdgeLeft - place.X, extra);
            LayEdge(result, Top(rightEdge, UWClassicLayoutUw2.MessageLog.EdgeHeight), UWClassicLayoutUw2.MessageLog.EdgeRight - place.X + clampedWiden, extra);

            return result;
        }

        /// <summary>The scroll picture's column taken from the frame (columns from the scroll's left), widened or narrowed.</summary>
        private static int Uw2SourceColumn(int x, int widen)
        {
            int widenColumn = Uw2WidenColumn - UWClassicLayoutUw2.ScrollPicture.Left;
            int narrow = Uw2NarrowFirst - UWClassicLayoutUw2.ScrollPicture.Left;

            if (widen >= 0)
                return x < widenColumn ? x : x < widenColumn + widen ? widenColumn : x - widen;

            return x < narrow ? x : x - widen;
        }

        /// <summary>An edge picture's top rows, all opaque (the classic screen draws them so, cut to EdgeHeight).</summary>
        private static UWPicture? Top(UWPicture? edge, int rows)
        {
            if (edge == null)
                return null;

            UWPicture result = new UWPicture(edge.Width, Math.Min(rows, edge.Height));

            for (int y = 0; y < result.Height; y++)
            {
                for (int x = 0; x < result.Width; x++)
                    result.Set(x, y, UWPixelOps.Opaque(edge.Get(x, y)));
            }

            return result;
        }

        /// <summary>The column of the frame repeated to widen the scroll: right of the compass's pedestal, where the
        /// rims above and below the paper run plain.</summary>
        public const int WidenColumn = 220;

        /// <summary>
        /// THE SCROLL WIDER IN THE MODERN SCHEME (GitHub issue 29): the frame picture extra columns wider,
        /// column WidenColumn repeated - the rims stay rims, the rollers, knobs and edges keep their shape and move to
        /// the right end; the pedestal stays where it is. Classic Wide has its own widened frame instead.
        /// </summary>
        public static UWPicture Widen(UWPicture frame, int extra)
        {
            int width = frame.Width + extra;
            UWPicture result = new UWPicture(width, frame.Height);

            for (int y = 0; y < frame.Height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int from = x < WidenColumn ? x : x < WidenColumn + extra ? WidenColumn : x - extra;

                    result.Set(x, y, frame.Get(from, y));
                }
            }

            return result;
        }

        /// <summary>The plain runs of the frame's scroll rows (every column of them the same, read from MAIN.BYT):
        /// taken out to narrow the scroll, the right one first - right of the compass's pedestal, then left of it.</summary>
        private const int NarrowRightFirst = 160;

        private const int NarrowRightLast = 241;

        private const int NarrowLeftFirst = 36;

        private const int NarrowLeftLast = 115;

        /// <summary>The most columns Narrow can take out.</summary>
        public const int MaxNarrow = (NarrowRightLast - NarrowRightFirst + 1) + (NarrowLeftLast - NarrowLeftFirst + 1);

        /// <summary>
        /// THE SCROLL NARROWER IN THE MODERN SCHEME (GitHub issue 29: the scroll took too much room): the frame
        /// picture less columns narrower (up to MaxNarrow), columns taken out of the plain runs
        /// of its rims - first right of the compass's pedestal, then left of it, so no seam shows; the rollers, knobs
        /// and edges keep their shape. pedestalShift: how far the pedestal moved left (Compose).
        /// </summary>
        public static UWPicture Narrow(UWPicture frame, int less, out int pedestalShift)
        {
            int clampedLess = Math.Max(0, Math.Min(less, MaxNarrow));
            int right = Math.Min(clampedLess, NarrowRightLast - NarrowRightFirst + 1);
            int left = clampedLess - right;
            int width = frame.Width - clampedLess;
            UWPicture result = new UWPicture(width, frame.Height);

            pedestalShift = -left;

            for (int y = 0; y < frame.Height; y++)
            {
                int to = 0;

                for (int x = 0; x < frame.Width; x++)
                {
                    if ((x >= NarrowLeftFirst && x < NarrowLeftFirst + left) || (x >= NarrowRightFirst && x < NarrowRightFirst + right))
                        continue;

                    result.Set(to++, y, frame.Get(x, y));
                }
            }

            return result;
        }

        /// <summary>An edge picture (SCRLEDGE.GR), null when it is missing or empty.</summary>
        private static UWPicture? Edge(UWTextures textures, int image)
        {
            UWTexture edge;

            try
            {
                edge = textures.GetTextureByType(UWTexture.TextureTypes.SCRLEDGE, image);
            }
            catch
            {
                return null;
            }

            if (edge == null || edge.Width <= 0 || edge.Height <= 0)
                return null;

            return UWPicture.From(edge);
        }

        /// <summary>
        /// The scroll from the frame picture (MAIN.BYT or Classic Wide's, 320 or more columns wide)
        /// and the left and right edge pictures (null: none laid on): the frame's rows 167-199 over the
        /// full width with the middle row repeated, the ground transparent, everything else opaque,
        /// the paper filled, the edge strips laid on, their middle row repeated as well.
        /// keepUpperKnobs: the upper knobs as the frame has them, with the chains hanging behind
        /// them - in CLASSIC WIDE, where the scroll lies in its own frame and the shelves' shadow is
        /// the frame's too; elsewhere the lower knobs' clean shape.
        /// </summary>
        public static UWPicture Compose(UWPicture frame, UWPicture? leftEdge, UWPicture? rightEdge, int extra,
            bool keepUpperKnobs = false, int? pedestalShift = null)
        {
            int width = frame.Width;
            int wide = width - UWClassicLayout.Screen.Width;
            // Classic Wide moved the pedestal to the middle of its widened frame; a frame widened by Widen keeps it,
            // one narrowed by Narrow says where it went.
            int shift = pedestalShift ?? wide / 2;
            int height = SourceRows + extra;
            UWPicture result = new UWPicture(width, height);

            for (int row = 0; row < height; row++)
            {
                int source = SourceRow(row, SourceTop, RepeatRow, extra);

                for (int x = 0; x < width; x++)
                {
                    int from = source == SourceTop && x >= PedestalLeft + shift && x <= PedestalRight + shift ? x - PedestalPatch : x;
                    int fromRow = !keepUpperKnobs && source <= UpperKnobLast && (x <= KnobLeftEnd || x >= KnobRightStart + wide)
                        ? source + LowerKnobOffset : source;
                    UWColor32 colour = frame.Get(from, fromRow);

                    if (IsGround(colour))
                        continue;

                    result.Set(x, row, UWPixelOps.Opaque(colour));
                }
            }

            for (int row = PaperTop - SourceTop; row < PaperTop - SourceTop + PaperRows + extra; row++)
            {
                for (int x = PaperLeft; x < PaperLeft + PaperWidth + wide; x++)
                    result.Set(x, row, Paper);
            }

            LayEdge(result, leftEdge, EdgeLeftX, extra);
            LayEdge(result, rightEdge, EdgeRightX + wide, extra);

            return result;
        }

        /// <summary>Output row to source row: up to the repeated row as they are, then that row for
        /// the extra ones, then the rest shifted.</summary>
        private static int SourceRow(int row, int top, int repeat, int extra)
        {
            int repeatAt = repeat - top;

            if (row <= repeatAt)
                return top + row;

            if (row <= repeatAt + extra)
                return repeat;

            return top + row - extra;
        }

        /// <summary>Lays an edge strip's visible pixels, opaque, at column x from the paper's top row,
        /// its middle row repeated extra times; what would fall outside the picture is left out.</summary>
        private static void LayEdge(UWPicture paper, UWPicture? edge, int x, int extra)
        {
            if (edge == null)
                return;

            int top = PaperTop - SourceTop;

            for (int row = 0; row < edge.Height + extra; row++)
            {
                int source = SourceRow(row, 0, Math.Min(EdgeRepeatRow, edge.Height - 1), extra);

                for (int edgeX = 0; edgeX < edge.Width; edgeX++)
                {
                    UWColor32 pixel = edge.Get(edgeX, source);

                    if (pixel.A == 0)
                        continue;

                    // As a run through the rows, as the paper was always laid (a column past the right
                    // edge would continue in the next row).
                    int target = ((top + row) * paper.Width) + x + edgeX;

                    if (target >= 0 && target < paper.Pixels.Length)
                        paper.Pixels[target] = UWPixelOps.Opaque(pixel);
                }
            }
        }
    }
}
