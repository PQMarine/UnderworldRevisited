#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// TEXT IN THE ORIGINAL FONTS AS PIXELS: the interface must not hang on Unity. The lines are drawn into our own
    /// picture (UWPicture, rows top down, the background 0,0,0,0) from the font's glyphs; an engine
    /// only uploads the finished picture (UWTextTextures through UWTextureFactory on the Unity
    /// side).
    ///
    /// A line starts at x 0, or centred at (width - line width) / 2
    /// but never left of 0; a space advances SpaceWidth, a glyph its width, both plus
    /// UWTextLayout.CharacterSpacing; a glyph the font lacks draws nothing and does not advance;
    /// whatever falls outside the picture is cut off. The lines lie Height + LineSpacing apart and the
    /// picture is that times the line count, less one LineSpacing, tall.
    ///
    /// TWO WAYS TO COLOUR:
    ///   Codes   - the colour codes of the game texts (UWFont.IsColourCode): a backslash and a digit
    ///             switch to table[digit], 0 the normal colour, and the switch holds across lines,
    ///             as in the original ("\\6     Please enter a save file description:" also colours
    ///             the typed line below it); a digit beyond the table changes nothing. A table of
    ///             one colour draws everything in it.
    ///   PerLine - every line in its own colour (the conversation's history and answers): a code is skipped, \0 means the
    ///             line's colour, the others change nothing.
    /// Either way the codes are never drawn, and the colour at the start of each line is reported -
    /// the modern font (UWTextLabel) colours its lines with it.
    /// </summary>
    public static class UWTextRaster
    {
        public enum ColoursEnum
        {
            Codes = 0,
            PerLine = 1
        }

        /// <summary>The colour of the lines when no colour is given.</summary>
        public static readonly UWColor32 White = new UWColor32(255, 255, 255, 255);

        /// <summary>The distance from one line's top to the next one's.</summary>
        public static int LineHeight(UWFont font)
        {
            return font.Height + UWTextLayout.LineSpacing;
        }

        /// <summary>The picture's height for so many lines (the old renderer's formula).</summary>
        public static int Height(UWFont font, int lines)
        {
            return (LineHeight(font) * lines) - UWTextLayout.LineSpacing;
        }

        /// <summary>
        /// A picture exactly as wide as one line of text, at least one pixel: MeasureText counts one
        /// CharacterSpacing after the last character too, which is taken off - otherwise one pixel of
        /// padding would remain (the stats lines, the map's level number and notes, [MORE]).
        /// </summary>
        public static int TightWidth(UWFont font, string text)
        {
            return Math.Max(1, font.MeasureText(text, 0, UWTextLayout.CharacterSpacing) - UWTextLayout.CharacterSpacing);
        }

        /// <summary>
        /// The lines drawn into a new picture width wide (see the class comment), or null when
        /// there is nothing to draw (no font, no lines, no width). colours is the code table or the
        /// colour per line (the last one for the lines beyond it); null or empty draws white.
        /// lineColours, if given, receives the colour at the start of each line. cursor adds
        /// the blinking input box behind the last line (see CursorBox).
        /// </summary>
        public static UWPicture? Render(UWFont font, IReadOnlyList<string> lines, int width, UWColor32[] colours,
            ColoursEnum colourMode, bool centred, bool cursor = false, List<UWColor32>? lineColours = null)
        {
            if (!font.IsLoaded || lines == null || lines.Count == 0 || width <= 0)
                return null;

            int height = Height(font, lines.Count);

            if (height <= 0)
                return null;

            UWPicture picture = new UWPicture(width, height);
            UWColor32[]? one = colourMode == ColoursEnum.PerLine ? new UWColor32[1] : null;
            UWColor32 colour = colours != null && colours.Length > 0 ? colours[0] : White;
            UWColor32 lastLineColour = colour;

            for (int lineIndex = 0; lineIndex < lines.Count; lineIndex++)
            {
                UWColor32[]? table = colours;

                if (one != null)
                {
                    colour = colours != null && colours.Length > 0 ? colours[Math.Min(lineIndex, colours.Length - 1)] : White;
                    one[0] = colour;
                    table = one;
                }

                string line = lines[lineIndex] ?? string.Empty;
                int left = centred ? Math.Max(0, (width - font.MeasureText(line, 0, UWTextLayout.CharacterSpacing)) / 2) : 0;

                lineColours?.Add(colour);
                lastLineColour = colour;

                DrawLine(picture, font, line, left, lineIndex * LineHeight(font), table, ref colour);
            }

            if (cursor)
            {
                UWRectInt box = CursorBox(font, lines, width, height);

                Fill(picture, box, lastLineColour);
            }

            return picture;
        }

        /// <summary>
        /// One line into a picture, its top-left corner at left / top; runningColour is the
        /// colour in effect and comes back as the colour at the line's end (a code switches it to
        /// table[digit]; null or a digit beyond the table leaves it).
        /// </summary>
        public static void DrawLine(UWPicture target, UWFont font, string line, int left, int top, UWColor32[]? table,
            ref UWColor32 runningColour)
        {
            int cursor = left;

            for (int at = 0; at < line.Length; at++)
            {
                char ch = line[at];

                if (UWFont.IsColourCode(line, at))
                {
                    int code = line[at + 1] - '0';

                    if (table != null && code < table.Length)
                        runningColour = table[code];

                    at++;
                    continue;
                }

                if (ch == ' ')
                {
                    cursor += font.SpaceWidth + UWTextLayout.CharacterSpacing;
                    continue;
                }

                // The character set starts at ASCII 0 - see UWFont.
                if (!font.TryGetGlyph(ch, out UWFont.Glyph glyph))
                    continue;

                for (int y = 0; y < font.Height; y++)
                {
                    int targetY = top + y;

                    if (targetY < 0 || targetY >= target.Height)
                        continue;

                    for (int x = 0; x < glyph.Width; x++)
                    {
                        if (glyph.Pixels[(y * glyph.Width) + x] == 0)
                            continue;

                        int targetX = cursor + x;

                        if (targetX >= 0 && targetX < target.Width)
                            target.Set(targetX, targetY, runningColour);
                    }
                }

                cursor += glyph.Width + UWTextLayout.CharacterSpacing;
            }
        }

        /// <summary>
        /// The blinking box behind a running input (the font has no character for it, so it is filled by hand, its size
        /// estimated): right after the last line's text, Max(2, SpaceWidth) wide and the font's
        /// height tall, cut to the picture. It is drawn as part of the picture - a texture handed
        /// out is never changed afterwards.
        /// </summary>
        public static UWRectInt CursorBox(UWFont font, IReadOnlyList<string> lines, int width, int height)
        {
            if (lines.Count == 0)
                return new UWRectInt(0, 0, 0, 0);

            int last = lines.Count - 1;
            int left = font.MeasureText(lines[last] ?? string.Empty, 0, UWTextLayout.CharacterSpacing);
            int top = last * LineHeight(font);
            int right = Math.Min(width, left + Math.Max(2, font.SpaceWidth));
            int bottom = Math.Min(height, top + font.Height);

            return new UWRectInt(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
        }

        /// <summary>A rectangle of the picture in one colour (nothing outside the picture).</summary>
        public static void Fill(UWPicture target, UWRectInt rect, UWColor32 colour)
        {
            for (int y = Math.Max(0, rect.Y); y < Math.Min(target.Height, rect.Y + rect.Height); y++)
            {
                for (int x = Math.Max(0, rect.X); x < Math.Min(target.Width, rect.X + rect.Width); x++)
                    target.Set(x, y, colour);
            }
        }
    }
}
