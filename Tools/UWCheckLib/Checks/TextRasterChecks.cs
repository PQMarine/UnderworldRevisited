using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Text in the original fonts is drawn engine-free (UWTextRaster) and only uploaded by Unity (UWTextTextures). The
    /// earlier renderer (a new texture, cleared, one SetPixel per glyph pixel, rows bottom up), the conversation's
    /// line-by-line composition and the prompt cursor drawn into the finished texture are kept here as reference loops;
    /// every font and a set of lines - colour codes across lines, centring, clipping, characters the font lacks - must come
    /// out byte for byte the same after the upload rows (UWUploadPixels.FromColours, Keep, no colour help). Plus the
    /// measures the labels size themselves by: the height formula, the tight width, the cursor box.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static readonly UWColor32 s_rasterBrown = new UWColor32(0x3C, 0x28, 0x20, 255);

        private static readonly UWColor32[] s_rasterTable =
        {
            new UWColor32(0x3C, 0x28, 0x20, 255), new UWColor32(10, 20, 30, 255), new UWColor32(40, 50, 60, 255),
            new UWColor32(255, 255, 255, 255), new UWColor32(200, 0, 0, 255), new UWColor32(0, 0, 200, 255),
            new UWColor32(0, 180, 0, 255)
        };

        private static void CheckTextRaster(DataImport data)
        {
            Check.Group("Text raster (UWTextRaster - cleanup step 5.5)");

            int fonts = 0;

            foreach (UWFonts.FontType type in (UWFonts.FontType[])Enum.GetValues(typeof(UWFonts.FontType)))
            {
                UWFont font = data != null && data.GameData.Fonts != null ? data.GameData.Fonts.Get(type) : null;

                if (font == null || !font.IsLoaded)
                    continue;

                fonts++;
                CheckTextRasterFont(type.ToString(), font);
            }

            if (fonts == 0)
            {
                // The GOG archive the check unpacks carries no FONT*.SYS.
                Check.Pass("text: the fonts", "no FONT*.SYS in this data folder, not compared");

                return;
            }

            UWFont normal = data.GameData.Fonts.Get(UWFonts.FontType.Normal);

            if (normal == null || !normal.IsLoaded)
                return;

            // The measures.
            List<string> two = new List<string> { "abc", "de" };

            ExpectInt("text: the height of two lines", UWTextRaster.Height(normal, 2),
                (2 * (normal.Height + UWTextLayout.LineSpacing)) - UWTextLayout.LineSpacing);
            ExpectInt("text: the tight width is the measured width less one spacing",
                UWTextRaster.TightWidth(normal, "[MORE]"), normal.MeasureText("[MORE]", 0, UWTextLayout.CharacterSpacing) - UWTextLayout.CharacterSpacing);
            ExpectInt("text: the tight width of nothing is one pixel", UWTextRaster.TightWidth(normal, string.Empty), 1);
            ExpectBool("text: no lines, no picture", UWTextRaster.Render(normal, new List<string>(), 20, null, UWTextRaster.ColoursEnum.Codes, false) == null, true);
            ExpectBool("text: no width, no picture", UWTextRaster.Render(normal, two, 0, null, UWTextRaster.ColoursEnum.Codes, false) == null, true);

            UWPicture picture = UWTextRaster.Render(normal, two, 40, null, UWTextRaster.ColoursEnum.Codes, false);

            ExpectBool("text: the picture is as wide as asked and as tall as its lines",
                picture.Width == 40 && picture.Height == UWTextRaster.Height(normal, 2), true);

            // The glyph's place: the first line's 'a' at x 0, the second line's 'd' one line lower.
            int firstInk = FirstInk(picture, 0, normal.Height, out UWColor32 ink);

            ExpectBool("text: the first glyph sits at the line's left edge, white without colours",
                firstInk >= 0 && firstInk < normal.MeasureText("a", 0, UWTextLayout.CharacterSpacing) && ink.R == 255 && ink.A == 255, true);
            ExpectBool("text: the second line starts one line height down",
                FirstInk(picture, normal.Height + UWTextLayout.LineSpacing, normal.Height, out _) >= 0, true);

            // Centring: "I" in a picture 21 wide starts at (21 - its width) / 2.
            int i = normal.MeasureText("I", 0, UWTextLayout.CharacterSpacing);
            UWPicture centred = UWTextRaster.Render(normal, new List<string> { "I" }, 21, null, UWTextRaster.ColoursEnum.Codes, true);
            int firstColumn = FirstInkColumn(centred);

            ExpectBool("text: a centred line starts at (width - line width) / 2",
                firstColumn >= (21 - i) / 2 && firstColumn < ((21 - i) / 2) + i, true);

            // Colours: a code switches and holds into the next line; the line colours report it.
            List<UWColor32> lineColours = new List<UWColor32>();

            UWTextRaster.Render(normal, new List<string> { "a\\4b", "c", "\\0d" }, 60, s_rasterTable, UWTextRaster.ColoursEnum.Codes, false,
                false, lineColours);

            ExpectBool("text: the colour at each line's start (a code holds across lines)",
                lineColours.Count == 3 && Same(lineColours[0], s_rasterTable[0]) && Same(lineColours[1], s_rasterTable[4])
                && Same(lineColours[2], s_rasterTable[4]), true);

            lineColours.Clear();
            UWTextRaster.Render(normal, new List<string> { "a\\4b", "c" }, 60, new[] { s_rasterTable[5], s_rasterTable[6] },
                UWTextRaster.ColoursEnum.PerLine, false, false, lineColours);

            ExpectBool("text: per line, every line starts in its own colour",
                lineColours.Count == 2 && Same(lineColours[0], s_rasterTable[5]) && Same(lineColours[1], s_rasterTable[6]), true);

            // The cursor box behind the last line.
            UWRectInt box = UWTextRaster.CursorBox(normal, two, 40, picture.Height);

            ExpectBool("text: the cursor box stands right after the last line's text, a line down",
                box.X == normal.MeasureText("de", 0, UWTextLayout.CharacterSpacing) && box.Y == normal.Height + UWTextLayout.LineSpacing
                && box.Width == Math.Max(2, normal.SpaceWidth) && box.Height == normal.Height, true);
            ExpectInt("text: a cursor box past the right edge is cut away",
                UWTextRaster.CursorBox(normal, new List<string> { "WWWWWWWW" }, 3, normal.Height).Width, 0);
        }

        /// <summary>One font against the old loops.</summary>
        private static void CheckTextRasterFont(string fontName, UWFont font)
        {
            System.Text.StringBuilder all = new System.Text.StringBuilder();

            for (int code = 32; code < 127; code++)
                all.Append((char)code);

            List<string>[] cases =
            {
                new List<string> { "Ab" },
                new List<string> { "9674" },
                new List<string> { all.ToString() },
                new List<string> { "  leading spaces", "and a second line", string.Empty, "after an empty one" },
                new List<string> { "\\4Save Game Failed." },
                new List<string> { "\\6     Please enter a save file description:", "typed name", "\\0back to normal" },
                new List<string> { "codes \\1one \\2two \\9beyond the table \\3three" },
                new List<string> { "a character the font lacks: \u00E9\u00E7\u20AC end" },
                new List<string> { "the added German letters: \u00E4\u00F6\u00FC \u00C4\u00D6\u00DC \u00DF end" },
                new List<string> { "[MORE]" },
                new List<string> { "a line much too long for the narrow picture it is drawn into" }
            };

            int[] widths = { 1, 7, 40, 159, 291, 320 };
            int compared = 0;
            int differing = 0;
            string firstDiffering = null;

            foreach (List<string> lines in cases)
            {
                foreach (int width in widths)
                {
                    foreach (bool centred in new[] { false, true })
                    {
                        foreach (UWColor32[] colours in new[] { new[] { s_rasterBrown }, s_rasterTable, null })
                        {
                            List<UWColor32> newColours = new List<UWColor32>();
                            List<UWColor32> oldColours = new List<UWColor32>();
                            UWPicture rendered = UWTextRaster.Render(font, lines, width, colours, UWTextRaster.ColoursEnum.Codes, centred,
                                false, newColours);
                            byte[] old = OldRenderLines(font, lines, width, colours, centred, oldColours);

                            compared++;

                            if (!SameUpload(rendered, old) || !SameColours(newColours, oldColours))
                            {
                                differing++;
                                firstDiffering = firstDiffering ?? ("'" + lines[0] + "' width " + width + (centred ? " centred" : ""));
                            }
                        }
                    }

                    // The conversation: each line in its own colour, left-aligned.
                    UWColor32[] perLine = new UWColor32[lines.Count];

                    for (int line = 0; line < perLine.Length; line++)
                        perLine[line] = s_rasterTable[line % s_rasterTable.Length];

                    compared++;

                    if (!SameUpload(UWTextRaster.Render(font, lines, width, perLine, UWTextRaster.ColoursEnum.PerLine, false),
                        OldConversationLines(font, lines, perLine, width)))
                    {
                        differing++;
                        firstDiffering = firstDiffering ?? ("per line '" + lines[0] + "' width " + width);
                    }

                    // The message log with its blinking box.
                    List<UWColor32> logColours = new List<UWColor32>();
                    byte[] log = OldRenderLines(font, lines, width, s_rasterTable, false, logColours);

                    if (log != null)
                        OldDrawPromptCursor(log, width, UWTextRaster.Height(font, lines.Count), font, lines, logColours[logColours.Count - 1]);

                    compared++;

                    if (!SameUpload(UWTextRaster.Render(font, lines, width, s_rasterTable, UWTextRaster.ColoursEnum.Codes, false, true), log))
                    {
                        differing++;
                        firstDiffering = firstDiffering ?? ("cursor '" + lines[0] + "' width " + width);
                    }
                }
            }

            if (differing == 0)
                Check.Pass("text: " + fontName + " as the old renderer drew it", compared + " pictures byte for byte");
            else
                Check.Fail("text: " + fontName + " as the old renderer drew it", differing + " of " + compared + " differ, first " + firstDiffering);
        }

        /// <summary>Reference loop of the earlier font renderer: rows bottom up, RGBA.</summary>
        private static byte[] OldRenderLines(UWFont font, List<string> lines, int width, UWColor32[] colourTable, bool centred,
            List<UWColor32> lineColours)
        {
            if (font == null || !font.IsLoaded || lines == null || lines.Count == 0)
                return null;

            UWColor32 colour = colourTable != null && colourTable.Length > 0 ? colourTable[0] : new UWColor32(255, 255, 255, 255);
            int lineHeight = font.Height + UWTextLayout.LineSpacing;
            int height = (lineHeight * lines.Count) - UWTextLayout.LineSpacing;
            byte[] pixels = new byte[width * height * 4];

            for (int lineIndex = 0; lineIndex < lines.Count; lineIndex++)
            {
                string line = lines[lineIndex];
                int lineWidth = font.MeasureText(line, 0, UWTextLayout.CharacterSpacing);
                int cursor = centred ? Math.Max(0, (width - lineWidth) / 2) : 0;
                int top = lineIndex * lineHeight;

                lineColours?.Add(colour);

                for (int at = 0; at < line.Length; at++)
                {
                    char ch = line[at];

                    if (UWFont.IsColourCode(line, at))
                    {
                        int code = line[at + 1] - '0';

                        if (colourTable != null && code < colourTable.Length)
                            colour = colourTable[code];

                        at++;
                        continue;
                    }

                    if (ch == ' ')
                    {
                        cursor += font.SpaceWidth + UWTextLayout.CharacterSpacing;
                        continue;
                    }

                    if (!font.TryGetGlyph(ch, out UWFont.Glyph glyph))
                        continue;

                    for (int y = 0; y < font.Height; y++)
                    {
                        for (int x = 0; x < glyph.Width; x++)
                        {
                            if (glyph.Pixels[(y * glyph.Width) + x] == 0)
                                continue;

                            int targetX = cursor + x;
                            int targetY = height - 1 - (top + y);

                            if (targetX >= 0 && targetX < width && targetY >= 0 && targetY < height)
                                Put(pixels, width, targetX, targetY, colour);
                        }
                    }

                    cursor += glyph.Width + UWTextLayout.CharacterSpacing;
                }
            }

            return pixels;
        }

        /// <summary>Reference loop of the conversation's composition: every line rendered on its own in its colour, its
        /// visible pixels stacked into one picture.</summary>
        private static byte[] OldConversationLines(UWFont font, List<string> lines, UWColor32[] colours, int width)
        {
            int lineHeight = font.Height + UWTextLayout.LineSpacing;
            int height = Math.Max(1, lines.Count * lineHeight);
            byte[] pixels = new byte[width * height * 4];

            for (int lineIndex = 0; lineIndex < lines.Count; lineIndex++)
            {
                byte[] line = OldRenderLines(font, new List<string> { lines[lineIndex] }, width, new[] { colours[lineIndex] }, false, null);

                if (line == null)
                    continue;

                int lineRows = line.Length / 4 / width;
                int targetTop = height - ((lineIndex + 1) * lineHeight);

                for (int y = 0; y < lineRows && y < lineHeight; y++)
                {
                    int targetY = targetTop + y;

                    if (targetY < 0 || targetY >= height)
                        continue;

                    for (int x = 0; x < width; x++)
                    {
                        int from = ((y * width) + x) * 4;

                        if (line[from + 3] > 0)
                            Array.Copy(line, from, pixels, ((targetY * width) + x) * 4, 4);
                    }
                }
            }

            return pixels;
        }

        /// <summary>Reference loop of the prompt cursor, drawn into the finished picture.</summary>
        private static void OldDrawPromptCursor(byte[] pixels, int width, int height, UWFont font, List<string> lines, UWColor32 colour)
        {
            int last = lines.Count - 1;
            int left = font.MeasureText(lines[last], 0, UWTextLayout.CharacterSpacing);
            int top = last * (font.Height + UWTextLayout.LineSpacing);
            int wide = Math.Max(2, font.SpaceWidth);

            for (int y = 0; y < font.Height; y++)
            {
                int targetY = height - 1 - (top + y);

                for (int x = 0; x < wide; x++)
                {
                    int targetX = left + x;

                    if (targetX >= 0 && targetX < width && targetY >= 0 && targetY < height)
                        Put(pixels, width, targetX, targetY, colour);
                }
            }
        }

        private static void Put(byte[] pixels, int width, int x, int bottomUpY, UWColor32 colour)
        {
            int at = ((bottomUpY * width) + x) * 4;

            pixels[at] = colour.R;
            pixels[at + 1] = colour.G;
            pixels[at + 2] = colour.B;
            pixels[at + 3] = colour.A;
        }

        /// <summary>The new picture as Unity receives it (UWTextTextures: Keep, no colour help) against
        /// the old bytes.</summary>
        private static bool SameUpload(UWPicture rendered, byte[] old)
        {
            if (rendered == null || old == null)
                return rendered == null && old == null;

            byte[] uploaded = UWUploadPixels.FromColours(rendered.Pixels, rendered.Width, rendered.Height, null, UWUploadPixels.TransparentEnum.Keep);

            return System.Linq.Enumerable.SequenceEqual(uploaded, old);
        }

        private static bool SameColours(List<UWColor32> newColours, List<UWColor32> old)
        {
            if (newColours.Count != old.Count)
                return false;

            for (int at = 0; at < newColours.Count; at++)
            {
                if (!Same(newColours[at], old[at]))
                    return false;
            }

            return true;
        }

        private static bool Same(UWColor32 left, UWColor32 right)
        {
            return left.R == right.R && left.G == right.G && left.B == right.B && left.A == right.A;
        }

        /// <summary>The first column with a visible pixel in rows top.. top + rows - 1, its colour
        /// out; -1 for none.</summary>
        private static int FirstInk(UWPicture picture, int top, int rows, out UWColor32 ink)
        {
            for (int x = 0; x < picture.Width; x++)
            {
                for (int y = top; y < Math.Min(picture.Height, top + rows); y++)
                {
                    if (picture.Get(x, y).A != 0)
                    {
                        ink = picture.Get(x, y);

                        return x;
                    }
                }
            }

            ink = default;

            return -1;
        }

        private static int FirstInkColumn(UWPicture picture)
        {
            return FirstInk(picture, 0, picture.Height, out _);
        }
    }
}
