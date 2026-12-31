using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport.Install;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE GERMAN LETTERS IN THE ORIGINAL FONTS (UWFontGlyphBuilder).
    /// On a made-up font (drawn here, nothing of the game): the builder adds its seven letters beyond
    /// the font's own and only there, the font's own glyphs stay as they were, and measuring, wrapping
    /// and drawing Count the new ones. On the player's six fonts: every font's own glyphs exactly as a
    /// font read without the builder (English draws as before), and the new glyphs hashed against
    /// Pins/font-glyph-hashes.txt - the hashes of our results, not the fonts. The extracted cache may
    /// lack the FONT*.SYS the image holds (then the font checks of TextRaster, ConversationView and
    /// Vitals would compare nothing); then they are read from game.gog itself.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The accent keys (a backtick and then e): what the system
        /// composes passes as its plain letters where the filter refuses it as it stands.</summary>
        private static void CheckTypedBaseLetters()
        {
            Func<char, bool> plain = UWTextLine.IsTypeable;

            Check.Str("typed: plain ASCII as it is", UWBaseLetters.Typed('e', plain) ?? "(nothing)", "e");
            Check.Str("typed: e-grave is its e", UWBaseLetters.Typed('\u00E8', plain) ?? "(nothing)", "e");
            Check.Str("typed: A-circumflex keeps its case", UWBaseLetters.Typed('\u00C2', plain) ?? "(nothing)", "A");
            Check.Str("typed: the ligature is two letters", UWBaseLetters.Typed('\u0153', plain) ?? "(nothing)", "oe");
            Check.Str("typed: a filter that takes the letter keeps it", UWBaseLetters.Typed('\u00E8', letter => true) ?? "(nothing)", "\u00E8");
            Check.Str("typed: a sign without a plain letter stays out", UWBaseLetters.Typed('\u00D7', plain) ?? "(nothing)", "(nothing)");
            Check.Str("typed: plain letters the filter refuses stay out", UWBaseLetters.Typed('\u00E8', letter => false) ?? "(nothing)", "(nothing)");
        }

        /// <summary>A report from a player's French: a letter the font lacks vanished from the text. It is its plain
        /// letter now, or two of them; what has none stays out, and a font without lowercase gains none.</summary>
        private static void CheckBaseLetters(UWFont font, UWFonts.FontType type)
        {
            string name = "base letters: " + type;

            if (font.TryGetOwnGlyph('e', out UWFont.Glyph e) && e.Width > 0)
            {
                ExpectBool(name + ", e-acute is the e", font.TryGetGlyph('\u00E9', out UWFont.Glyph acute)
                    && acute.Width == e.Width && acute.Pixels != null && System.Linq.Enumerable.SequenceEqual(acute.Pixels, e.Pixels), true);
                ExpectInt(name + ", ... measured as one", font.MeasureText("\u00E9t\u00E9", 0, 0), font.MeasureText("ete", 0, 0));
            }

            if (font.TryGetOwnGlyph('o', out UWFont.Glyph o) && o.Width > 0 && e.Width > 0)
                ExpectInt(name + ", the oe ligature is o and e", font.MeasureText("\u0153", 0, 0), font.MeasureText("oe", 0, 0));

            if (font.TryGetOwnGlyph('E', out UWFont.Glyph capital) && capital.Width > 0)
                ExpectBool(name + ", E-circumflex is the E", font.TryGetGlyph('\u00CA', out UWFont.Glyph hat) && hat.Width == capital.Width, true);

            if (font.TryGetOwnGlyph('\'', out UWFont.Glyph quote) && quote.Width > 0)
                ExpectBool(name + ", the typographic apostrophe is the plain one", font.TryGetGlyph('\u2019', out UWFont.Glyph curly) && curly.Width == quote.Width, true);

            ExpectInt(name + ", the non-breaking space is a space", font.MeasureText("\u00A0", 0, 0), font.SpaceWidth);
            ExpectBool(name + ", a sign without a plain letter stays out", font.TryGetGlyph('\u00D7', out _), false);
            ExpectBool(name + ", so does an ideograph", font.TryGetGlyph('\u5C71', out _), false);
        }

        private static void CheckFontGlyphs(CheckContext context)
        {
            Check.Group("Font glyphs (UWFontGlyphBuilder - the German letters, translations wave 1)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);

            CheckFontGlyphsMadeUp(now);
            CheckTypedBaseLetters();

            int fonts = 0;
            string source = null;

            foreach (UWFonts.FontType type in (UWFonts.FontType[])Enum.GetValues(typeof(UWFonts.FontType)))
            {
                byte[] bytes = FontBytes(context, type, out string from);

                if (bytes == null)
                    continue;

                source = source ?? from;
                fonts++;

                UWFont plain = new UWFont(bytes);
                UWFont font = new UWFont(bytes);

                UWFontGlyphBuilder.AddGerman(font, type);
                ExpectBool("font glyphs: " + type + ", its own glyphs untouched", SameOwnGlyphs(plain, font), true);

                if (context.HasData && context.Data.GameData.Fonts != null && context.Data.GameData.Fonts.Get(type).IsLoaded)
                    ExpectBool("font glyphs: " + type + ", the data's font got them", SameAdded(font, context.Data.GameData.Fonts.Get(type)), true);

                RecordGlyphs("font glyphs: " + type, font, now);
                CheckBaseLetters(font, type);
            }

            if (fonts == 0)
            {
                Check.Pass("font glyphs: the player's fonts", "no FONT*.SYS in the data folder or an image, not compared");

                return;
            }

            Check.Pass("font glyphs: the player's fonts", fonts + " read from " + source);

            ComparePins(context, "font-glyph-hashes.txt", "font glyphs", now, name =>
            {
                string rest = name.Substring("font glyphs: ".Length);
                int at = rest.IndexOf(' ');

                return at > 0 ? rest.Substring(0, at) : rest;
            });
        }

        /// <summary>A font's bytes: the data folder's file, else the same file in the image the data
        /// came from; null when neither has it.</summary>
        private static byte[] FontBytes(CheckContext context, UWFonts.FontType type, out string from)
        {
            from = null;

            string name = UWFonts.FileName(type);

            if (!string.IsNullOrEmpty(context.DataPath) && File.Exists(Path.Combine(context.DataPath, name)))
            {
                from = "the data folder";

                return File.ReadAllBytes(Path.Combine(context.DataPath, name));
            }

            if (string.IsNullOrEmpty(context.ImagePath))
                return null;

            from = "game.gog (the extracted data folder lacks them)";

            return UWGogInstall.ReadDataFile(context.ImagePath, UWGameProfiles.Uw1, name);
        }

        /// <summary>The added letters as pins: size and hash, or "none".</summary>
        private static void RecordGlyphs(string prefix, UWFont font, SortedDictionary<string, string> now)
        {
            foreach (char letter in UWFontGlyphBuilder.Characters)
            {
                string name = prefix + " U+" + ((int)letter).ToString("X4");

                now[name] = font.TryGetGlyph(letter, out UWFont.Glyph glyph)
                    ? string.Format("{0}x{1} {2:X8}", glyph.Width, font.Height, Crc32(glyph.Pixels))
                    : "none";
            }
        }

        private static bool SameOwnGlyphs(UWFont plain, UWFont built)
        {
            if (plain.GlyphCount != built.GlyphCount || plain.Height != built.Height || plain.SpaceWidth != built.SpaceWidth)
                return false;

            for (int code = 0; code < plain.GlyphCount; code++)
            {
                plain.TryGetGlyph(code, out UWFont.Glyph plainGlyph);
                built.TryGetGlyph(code, out UWFont.Glyph builtGlyph);

                if (plainGlyph.Width != builtGlyph.Width || !SameBytes(plainGlyph.Pixels, builtGlyph.Pixels))
                    return false;
            }

            return true;
        }

        private static bool SameAdded(UWFont a, UWFont b)
        {
            foreach (char letter in UWFontGlyphBuilder.Characters)
            {
                bool hasA = a.TryGetGlyph(letter, out UWFont.Glyph glyphA);
                bool hasB = b.TryGetGlyph(letter, out UWFont.Glyph glyphB);

                if (hasA != hasB || (hasA && (glyphA.Width != glyphB.Width || !SameBytes(glyphA.Pixels, glyphB.Pixels))))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// A font made up here, six rows like font5x6p, 128 characters 4 pixels wide (blank), with
        /// a full stop, an I and the six base letters drawn plainly - shapes of our own, so the
        /// builder's rules are checked and pinned without the game.
        /// </summary>
        private static byte[] MadeUpFontBytes()
        {
            const int Height = 6;
            const int Count = 128;
            byte[] data = new byte[12 + (Count * (Height + 1))];

            data[0] = 1;
            data[2] = Height;
            data[4] = 3;
            data[6] = Height;
            data[8] = 1;
            data[10] = 5;

            Dictionary<char, string[]> drawn = new Dictionary<char, string[]>
            {
                { '.', new[] { "..", "..", "..", "..", "#.", ".." } },
                { 'I', new[] { "#####.", "..#...", "..#...", "..#...", "#####.", "......" } },
                { 'a', new[] { "......", ".###..", "....#.", ".####.", "#...#.", ".####." } },
                { 'o', new[] { "......", "......", ".###..", "#...#.", "#...#.", ".###.." } },
                { 'u', new[] { "......", "......", "#...#.", "#...#.", "#..##.", ".##.#." } },
                { 'A', new[] { "..#...", ".#.#..", "#...#.", "#####.", "#...#.", "......" } },
                { 'O', new[] { ".###..", "#...#.", "#...#.", "#...#.", ".###..", "......" } },
                { 'U', new[] { "#...#.", "#...#.", "#...#.", "#...#.", ".###..", "......" } }
            };

            for (int at = 0; at < Count; at++)
            {
                int offset = 12 + (at * (Height + 1));

                data[offset + Height] = 4;

                if (!drawn.TryGetValue((char)at, out string[] rows))
                    continue;

                data[offset + Height] = (byte)rows[0].Length;

                for (int y = 0; y < Height; y++)
                {
                    for (int x = 0; x < rows[y].Length; x++)
                    {
                        if (rows[y][x] == '#')
                            data[offset + y] |= (byte)(0x80 >> x);
                    }
                }
            }

            return data;
        }

        private static void CheckFontGlyphsMadeUp(SortedDictionary<string, string> now)
        {
            byte[] bytes = MadeUpFontBytes();
            UWFont plain = new UWFont(bytes);
            UWFont font = new UWFont(bytes);

            ExpectBool("made-up font: read from its bytes", font.IsLoaded && font.GlyphCount == 128 && font.Height == 6, true);
            ExpectInt("made-up font: the seven letters added", UWFontGlyphBuilder.AddGerman(font, UWFonts.FontType.Normal), 7);
            ExpectBool("made-up font: its own glyphs untouched", SameOwnGlyphs(plain, font), true);
            Check.Str("made-up font: the added codes", string.Join(" ", font.AddedCodes), "196 214 220 223 228 246 252");
            ExpectBool("made-up font: a code it has stays its own", font.AddGlyph('a', new UWFont.Glyph { Width = 1, Pixels = new byte[6] }), false);
            ExpectBool("made-up font: a glyph of the wrong height is refused",
                font.AddGlyph(0x100, new UWFont.Glyph { Width = 2, Pixels = new byte[6] }), false);
            ExpectBool("made-up font: without the builder no umlaut of its own", plain.TryGetOwnGlyph('\u00E4', out _), false);
            ExpectInt("a font without lowercase: only the capitals",
                UWFontGlyphBuilder.AddGerman(WithoutLowercase(bytes), UWFonts.FontType.Small), 3);

            // The letter keeps its foot; the dots stand above its top with a row between them.
            font.TryGetGlyph('u', out UWFont.Glyph u);
            font.TryGetGlyph('\u00FC', out UWFont.Glyph umlaut);

            ExpectBool("u-umlaut: the u's foot row kept", FormatRow(umlaut, 5) == FormatRow(u, 5) && FormatRow(umlaut, 4) == FormatRow(u, 4), true);
            Check.Str("u-umlaut: dots, a blank row, the u", FormatRow(umlaut, 0) + "|" + FormatRow(umlaut, 1) + "|" + FormatRow(umlaut, 2),
                "#...#.|......|#...#.");

            // A capital at the font's top: dots resting on the U's stems would only make them
            // taller, so the U gives up two of its straight rows for dots and a blank row; the A,
            // without a repeated row, gives up the one most like its neighbours (its middle) and
            // takes the dots right on its top, beside the apex.
            font.TryGetGlyph('\u00DC', out UWFont.Glyph uUmlaut);
            font.TryGetGlyph('\u00C4', out UWFont.Glyph aUmlaut);

            Check.Str("U-umlaut: dots, a blank row, the shortened U", FormatRow(uUmlaut, 0) + "|" + FormatRow(uUmlaut, 1) + "|" + FormatRow(uUmlaut, 2)
                + "|" + FormatRow(uUmlaut, 3) + "|" + FormatRow(uUmlaut, 4), "#...#.|......|#...#.|#...#.|.###..");
            Check.Str("A-umlaut: dots beside the apex, the A one row shorter", FormatRow(aUmlaut, 0) + "|" + FormatRow(aUmlaut, 1) + "|"
                + FormatRow(aUmlaut, 2) + "|" + FormatRow(aUmlaut, 3) + "|" + FormatRow(aUmlaut, 4), ".#.#..|..#...|.#.#..|#####.|#...#.");

            // Measuring, wrapping and drawing Count them.
            int umlautWidth = font.MeasureText("\u00E4", 0, UWTextLayout.CharacterSpacing);

            ExpectBool("measure: an umlaut has its glyph's width",
                umlautWidth > 0 && font.TryGetGlyph('\u00E4', out UWFont.Glyph a) && umlautWidth == a.Width + UWTextLayout.CharacterSpacing, true);
            ExpectInt("measure: a word of them", font.MeasureText("\u00E4\u00F6\u00FC\u00DF", 0, 0),
                Width(font, '\u00E4') + Width(font, '\u00F6') + Width(font, '\u00FC') + Width(font, '\u00DF'));
            ExpectInt("measure: without the builder they are their plain letters", plain.MeasureText("\u00E4\u00F6\u00FC\u00DF", 0, 0),
                plain.MeasureText("aouss", 0, 0));

            string word = "\u00C4\u00D6\u00DC\u00DF";
            List<string> lines = UWTextLayout.WrapText(font, word + " " + word, font.MeasureText(word, 0, UWTextLayout.CharacterSpacing));

            Check.Str("wrap: two words of umlauts as wide as one break", string.Join("|", lines), word + "|" + word);

            UWPicture picture = UWTextRaster.Render(font, new List<string> { "\u00FC" }, 8, null, UWTextRaster.ColoursEnum.Codes, false);

            ExpectBool("draw: the dots are drawn", picture != null && picture.Get(0, 0).A == 255 && picture.Get(4, 0).A == 255
                && picture.Get(1, 0).A == 0, true);

            RecordGlyphs("font glyphs: made-up", font, now);
        }

        /// <summary>The made-up font cut before the lowercase (as FONT4X5P ends at 96).</summary>
        private static UWFont WithoutLowercase(byte[] bytes)
        {
            byte[] cut = new byte[12 + (97 * 7)];

            Array.Copy(bytes, cut, cut.Length);

            return new UWFont(cut);
        }

        private static int Width(UWFont font, char letter)
        {
            return font.TryGetGlyph(letter, out UWFont.Glyph glyph) ? glyph.Width : -1;
        }

        private static string FormatRow(UWFont.Glyph glyph, int row)
        {
            char[] rowChars = new char[glyph.Width];

            for (int x = 0; x < glyph.Width; x++)
                rowChars[x] = glyph.Pixels[(row * glyph.Width) + x] != 0 ? '#' : '.';

            return new string(rowChars);
        }
    }
}
