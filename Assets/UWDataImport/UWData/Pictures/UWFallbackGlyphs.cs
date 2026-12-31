#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Where the original fonts get a character they lack: asked by
    /// UWFont.TryGetGlyph for a character beyond ASCII that is neither the font's own nor added
    /// (UWFontGlyphBuilder's German letters). The Unity layer gives one (UWFallbackFont: the language's
    /// font, grammar.rule.font, rasterised); without one - English, German - nothing is asked.
    /// </summary>
    public interface IUWGlyphPort
    {
        /// <summary>A glyph of code for font - its height, in its style of rows (UWFallbackGlyphs.Build)
        /// - or false when no font of the language has the character.</summary>
        bool TryGetGlyph(UWFont font, int code, out UWFont.Glyph glyph);
    }

    /// <summary>One character rasterised by a font at a size, monochrome, as a rasteriser gives it.</summary>
    public struct UWRasterGlyph
    {
        /// <summary>Whether the font has the character at all.</summary>
        public bool Found;

        /// <summary>The bitmap's size; 0 for a character without ink (a blank).</summary>
        public int Width;

        public int Height;

        /// <summary>From the pen position to the bitmap's left edge, in pixels.</summary>
        public int BearingX;

        /// <summary>From the baseline up to the bitmap's top row, in pixels.</summary>
        public int BearingY;

        /// <summary>How far the pen moves on, in pixels.</summary>
        public int Advance;

        /// <summary>Width*Height values, rows top-down, not 0 where there is ink.</summary>
        public byte[] Pixels;
    }

    /// <summary>
    /// A CHARACTER OF THE LANGUAGE'S FONT IN AN ORIGINAL FONT'S ROWS: the rule that
    /// fits a rasterised character into a glyph of a FONT*.SYS - engine-free, so it is checked with a
    /// made-up rasteriser in the self-check; the Unity layer only rasterises (UWFallbackFont).
    ///
    ///   - THE SIZE: the language's font is asked at the size where its capitals are as tall as the
    ///     original font's 'H' (StartSize: the capital rows over the font's capital height per size,
    ///     CapRatio) - a Cyrillic or Greek capital stands on the original's baseline at the original's
    ///     capital height. A character taller than the original font's rows (an ideograph is about as
    ///     tall as the whole size) is asked again one size smaller until it fits; a mark without ink at
    ///     that size (a small comma rasterised away) up to two sizes larger.
    ///   - THE PLACE: on the baseline below the 'H' (the rows under it are the descenders'), moved up or
    ///     down only as far as needed to stay inside the rows; from the pen position at its bearing.
    ///   - THE WIDTH: the font's advance, at least the ink and one free column - the original's glyphs
    ///     carry their spacing in their width (UWTextLayout.CharacterSpacing is 0). At most MaxFreeColumns
    ///     free columns right of the ink, though (a Greek eta with tonos in Segoe UI is 15 rows tall, six pixels
    ///     of ink and an advance of nine) - except a
    ///     Chinese, Japanese or Korean character (UWLanguageFont.IsCjk), whose punctuation takes its full width
    ///     on purpose.
    /// The colour is the original's: a glyph is ink or not, UWTextRaster colours it.
    /// </summary>
    public static class UWFallbackGlyphs
    {
        /// <summary>The capital height per size where a font does not say (most Latin fonts are near it).</summary>
        public const float DefaultCapRatio = 0.7f;

        /// <summary>The first row of the original font's capitals (the 'H') and the row below its last -
        /// the baseline. Without an 'H': the font's top and its last row (the descenders' row).</summary>
        public static void CapitalRows(UWFont font, out int top, out int baseline)
        {
            top = 0;
            baseline = font.Height > 1 ? font.Height - 1 : font.Height;

            if (!font.TryGetOwnGlyph('H', out UWFont.Glyph h) || h.Pixels == null || h.Width <= 0)
                return;

            int first = -1;
            int last = -1;

            for (int y = 0; y < font.Height; y++)
            {
                for (int x = 0; x < h.Width; x++)
                {
                    if (h.Pixels[(y * h.Width) + x] == 0)
                        continue;

                    if (first < 0)
                        first = y;

                    last = y;
                }
            }

            if (first < 0)
                return;

            top = first;
            baseline = last + 1;
        }

        /// <summary>The size the language's font is asked at first: its capitals as tall as the original's
        /// (capRatio: the font's capital height per size).</summary>
        public static int StartSize(UWFont font, float capRatio)
        {
            CapitalRows(font, out int top, out int baseline);

            float ratio = capRatio > 0.05f && capRatio < 2f ? capRatio : DefaultCapRatio;

            return Math.Max(1, UWRounding.HalfAwayFromZero((baseline - top) / ratio));
        }

        /// <summary>
        /// The glyph of a character for font (see the class): rasterAt rasterises the character at a
        /// size. False when the language's font does not have it.
        /// </summary>
        public static bool Build(UWFont font, float capRatio, Func<int, UWRasterGlyph> rasterAt, out UWFont.Glyph glyph,
            int code = -1)
        {
            glyph = default;

            if (!font.IsLoaded || font.Height <= 0)
                return false;

            CapitalRows(font, out int top, out int baseline);

            UWRasterGlyph raster = default;
            int start = StartSize(font, capRatio);
            int size = start;

            for (; size >= 1; size--)
            {
                raster = rasterAt(size);

                if (!raster.Found)
                    return false;

                if (raster.Height <= font.Height)
                    break;
            }

            // A small mark can vanish at a small size (the ideographic comma at 6 pixels in
            // Microsoft JhengHei): it is asked up to two sizes larger while it still fits.
            for (int largerSize = size + 1; !HasInk(raster) && raster.Width > 0 && largerSize <= size + 2; largerSize++)
            {
                UWRasterGlyph larger = rasterAt(largerSize);

                if (larger.Found && larger.Height <= font.Height && HasInk(larger))
                    raster = larger;
            }

            glyph = Place(font, baseline, raster, code);

            return true;
        }

        private static bool HasInk(UWRasterGlyph glyph)
        {
            if (glyph.Pixels == null)
                return false;

            foreach (byte pixel in glyph.Pixels)
            {
                if (pixel != 0)
                    return true;
            }

            return false;
        }

        /// <summary>The most free columns right of a character's ink (see the class, THE WIDTH).</summary>
        public const int MaxFreeColumns = 2;

        /// <summary>A rasterised character on the original font's baseline (see the class); rows beyond the
        /// font's are cut. code: the character, for the width's limit (-1: the advance as it is).</summary>
        public static UWFont.Glyph Place(UWFont font, int baseline, UWRasterGlyph glyph, int code = -1)
        {
            int height = font.Height;
            byte[] drawn = glyph.Pixels ?? Array.Empty<byte>();
            bool ink = glyph.Width > 0 && glyph.Height > 0 && drawn.Length >= glyph.Width * glyph.Height;
            int left = Math.Max(0, glyph.BearingX);
            int inkEnd = left + glyph.Width;
            bool keepAdvance = code < 0 || code > char.MaxValue || UWLanguageFont.IsCjk((char)code);
            int advance = keepAdvance ? glyph.Advance : Math.Min(glyph.Advance, inkEnd + MaxFreeColumns);
            int width = ink ? Math.Max(advance, inkEnd + 1) : Math.Max(1, glyph.Advance);
            byte[] pixels = new byte[width * height];

            if (ink)
            {
                int rowTop = baseline - glyph.BearingY;

                if (glyph.Height <= height)
                    rowTop = Math.Min(Math.Max(rowTop, 0), height - glyph.Height);

                for (int y = 0; y < glyph.Height; y++)
                {
                    int row = rowTop + y;

                    if (row < 0 || row >= height)
                        continue;

                    for (int x = 0; x < glyph.Width; x++)
                    {
                        if (drawn[(y * glyph.Width) + x] != 0)
                            pixels[(row * width) + left + x] = 1;
                    }
                }
            }

            return new UWFont.Glyph { Width = width, Pixels = pixels };
        }
    }
}
