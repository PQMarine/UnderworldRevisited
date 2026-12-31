#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S CUTSCENE SUBTITLE (UW2 plan phase 5 part C): cutsop_txt's lines and cuts_draw_text's place,
    /// drawn into the indexed screen in FONT_BIG (show_cutscene sets it). The text is split at its newlines, at most six,
    /// and each to lines of 320 pixels at its spaces (a word measured with the space after it); at most six lines in
    /// all. Each line is centred on the window ((x + w - width) / 2), the first at y - h + height * lines + 2 counted up
    /// from the bottom, each next one a font height lower: the block ends two rows above the window's bottom.
    /// </summary>
    public static class UWCutsceneTextUw2
    {
        public const int LineWidth = 320;

        public const int MaxLines = 6;

        /// <summary>The lines of text as cutsop_txt splits them.</summary>
        public static List<string> Split(UWFont font, string text)
        {
            List<string> lines = new List<string>();

            if (font == null || string.IsNullOrEmpty(text))
                return lines;

            string[] parts = text.Split('\n');

            for (int part = 0; part < parts.Length && part < MaxLines && lines.Count < MaxLines; part++)
            {
                string[] words = parts[part].Split(' ');
                string line = string.Empty;
                int used = 0;

                for (int word = 0; word < words.Length; word++)
                {
                    bool last = word == words.Length - 1;
                    string piece = last ? words[word] : words[word] + " ";
                    int width = font.MeasureText(piece, 0, UWTextLayout.CharacterSpacing);

                    if (used + width > LineWidth && line.Length > 0)
                    {
                        lines.Add(line.TrimEnd(' '));
                        line = string.Empty;
                        used = 0;

                        if (lines.Count >= MaxLines)
                            break;
                    }

                    line += piece;
                    used += width;
                }

                if (line.Length > 0 && lines.Count < MaxLines)
                    lines.Add(line);
            }

            return lines;
        }

        /// <summary>cuts_draw_text into the screen: the lines centred in the full-screen window, in palette index
        /// colour (the glyphs' set pixels only).</summary>
        public static void Draw(UWCutsceneScreenUw2 screen, UWFont font, string text, int colour)
        {
            List<string> lines = Split(font, text);

            if (lines.Count == 0)
                return;

            int height = font.Height;

            // y - h + height * lines + 2 bottom-up for the window 0, 199, 320, 200: the first line's top row.
            int topBottomUp = (UWCutsceneScreenUw2.ScreenHeight - 1) - UWCutsceneScreenUw2.ScreenHeight + (height * lines.Count) + 2;

            for (int line = 0; line < lines.Count; line++)
            {
                int width = font.MeasureText(lines[line], 0, UWTextLayout.CharacterSpacing);
                int x = (UWCutsceneScreenUw2.ScreenWidth - width) / 2;
                int top = (UWCutsceneScreenUw2.ScreenHeight - 1) - (topBottomUp - (line * height));

                DrawLine(screen, font, lines[line], x, top, (byte)colour);
            }
        }

        private static void DrawLine(UWCutsceneScreenUw2 screen, UWFont font, string line, int x, int top, byte colour)
        {
            int cursorX = x;

            for (int at = 0; at < line.Length; at++)
            {
                if (UWFont.IsColourCode(line, at))
                {
                    at++;
                    continue;
                }

                char letter = line[at];

                if (letter == ' ')
                {
                    cursorX += font.SpaceWidth + UWTextLayout.CharacterSpacing;
                    continue;
                }

                if (!font.TryGetGlyph(letter, out UWFont.Glyph glyph) || glyph.Pixels == null)
                    continue;

                for (int y = 0; y < font.Height; y++)
                {
                    for (int gx = 0; gx < glyph.Width; gx++)
                    {
                        int pixel = (y * glyph.Width) + gx;

                        if (pixel < glyph.Pixels.Length && glyph.Pixels[pixel] != 0)
                            screen.Put(cursorX + gx, top + y, colour);
                    }
                }

                cursorX += glyph.Width + UWTextLayout.CharacterSpacing;
            }
        }
    }
}
