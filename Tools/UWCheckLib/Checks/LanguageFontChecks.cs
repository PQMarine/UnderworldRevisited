using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// A LANGUAGE'S OWN FONT AND INPUT METHOD, engine-free: the header
    /// (grammar.rule.font, grammar.rule.ime - UWLanguageFont) reads and is checked; the made-up language
    /// xz of Tools/Fixtures/i18n names a font and the input method and its text entries take what an input
    /// method commits; the rule that fits a rasterised character into an original font's rows
    /// (UWFallbackGlyphs) on a made-up font with a made-up rasteriser - an ideograph shrunk to the rows,
    /// a capital on the baseline at the capital height, a letter with a descender in the last row; the
    /// fonts' fallback (UWFont.Fallback) asked only beyond ASCII and once per character, forgotten when
    /// it changes; ASCII drawn pixel for pixel the same with and without it; and the wrapping between
    /// Chinese and Japanese characters. The Unity rasteriser (UWFallbackFont) is the editor's check
    /// (UW / Check font fallback).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckLanguageFont()
        {
            Check.Group("Language font and input method (UWLanguageFont, UWFallbackGlyphs - translation wave 6)");

            try
            {
                CheckLanguageFontHeader();
                CheckFallbackGlyphs();
            }
            finally
            {
                UWFont.Fallback = null;
                UWText.UseEnglish();
                UWTextLine.UseEnglish();
            }
        }

        private static void CheckLanguageFontHeader()
        {
            List<string> problems = new List<string>();
            List<UWLanguageFont.Source> sources = UWLanguageFont.Parse(" zh-TW.otf ,os:Microsoft JhengHei, a/b.ttf, x.png, os: ,font.TTC", problems);

            Check.Str("header: the entries in order", string.Join(" | ", sources), "zh-TW.otf | os:Microsoft JhengHei | font.TTC");
            ExpectInt("header: a path, a picture, an empty family left out", problems.Count, 3);
            ExpectInt("header: none is no font", UWLanguageFont.Parse("none", null).Count, 0);
            ExpectBool("English: no font, no input method, the original font", !UWLanguageFont.HasFont && !UWLanguageFont.ImeWanted
                && !UWLanguageFont.ModernClassicFontWanted && !UWLanguageFont.ClassicBoldWanted, true);
            Check.Str("header: ime neither yes nor no", string.Join("; ", UWLanguageFont.CheckHeader(id => id == UWLanguageFont.ImeRuleId ? "ja" : null)),
                "grammar.rule.ime: ja is neither yes nor no");
            Check.Str("header: classic.font neither original nor modern", string.Join("; ",
                UWLanguageFont.CheckHeader(id => id == UWLanguageFont.ClassicFontRuleId ? "yes" : null)),
                "grammar.rule.classic.font: yes is neither original nor modern");
            Check.Str("header: classic.bold neither yes nor no", string.Join("; ",
                UWLanguageFont.CheckHeader(id => id == UWLanguageFont.ClassicBoldRuleId ? "bold" : null)),
                "grammar.rule.classic.bold: bold is neither yes nor no");
            Check.Str("CJK characters: ideograph, kana, full-width mark, Hangul - and not a Latin letter, a digit, an umlaut",
                string.Concat(Array.ConvertAll("山カ。한Aä5".ToCharArray(), letter => UWLanguageFont.IsCjk(letter) ? '1' : '0')), "1111000");

            string root = CheckContext.ProjectRoot;
            string fixture = root == null ? null : Path.Combine(root, "Tools", "Fixtures", "i18n", "xz.tsv");

            if (fixture == null || !File.Exists(fixture))
            {
                Check.Pass("xz: the made-up language", "skipped - no source tree");

                return;
            }

            UWTextLanguageFile xz = UWText.LoadLanguage("xz", fixture);

            Check.Str("xz: every line read", xz == null ? "unreadable" : string.Join("; ", xz.Problems), string.Empty);
            Check.Str("xz: the header reads (no letter left out, no font missing)", string.Join("; ",
                UWGrammarGeneric.CheckHeader(id => xz != null && xz.Texts.TryGetValue(id, out string text) ? text : null)), string.Empty);
            Check.Str("xz: its fonts", string.Join(" | ", UWLanguageFont.Sources), "xz.otf | os:Microsoft JhengHei | os:Arial | os:Noto Sans CJK TC | os:DejaVu Sans");

            UWTextLine.UseLanguage(UWGrammar.For("xz"));

            ExpectBool("xz: the input method on", UWTextLine.ImeOn, true);
            ExpectBool("xz: an ideograph and a Cyrillic letter typeable", UWTextLine.IsTypeableInLanguage('山') && UWTextLine.IsTypeableInLanguage('Ж'), true);
            ExpectBool("xz: no control code, no half surrogate, not into a save", !UWTextLine.IsTypeableInLanguage('\u0085')
                && !UWTextLine.IsTypeableInLanguage('\uD83D') && !UWTextLine.IsTypeableAndStorable('山'), true);

            UWText.UseEnglish();
            UWTextLine.UseEnglish();

            ExpectBool("English again: no input method, no ideograph", !UWTextLine.ImeOn && !UWTextLine.IsTypeableInLanguage('山'), true);
        }

        /// <summary>A made-up font like the font glyphs' (six rows, 128 blank characters 4 wide), with an
        /// H whose five rows end above the last, the descenders' row.</summary>
        private static UWFont MadeUpFontWithH()
        {
            byte[] data = MadeUpFontBytes();
            string[] rows = { "#...#.", "#...#.", "#####.", "#...#.", "#...#.", "......" };
            int offset = 12 + ('H' * 7);

            for (int y = 0; y < 6; y++)
            {
                data[offset + y] = 0;

                for (int x = 0; x < 6; x++)
                {
                    if (rows[y][x] == '#')
                        data[offset + y] |= (byte)(0x80 >> x);
                }
            }

            data[offset + 6] = 6;

            return new UWFont(data);
        }

        /// <summary>A made-up rasteriser of a made-up font whose capitals are 0.75 of the size: an
        /// ideograph (U+5C71) a full box of the size, a capital (U+0416) at the capital height, a letter
        /// with a descender (U+0446), a full stop (U+3002); anything else it lacks.</summary>
        private static UWRasterGlyph MadeUpRaster(char letter, int size)
        {
            int width;
            int height;
            int bearingY;
            int advance;

            switch (letter)
            {
                case '山':
                    width = size - 1;
                    height = size;
                    bearingY = size - 1;
                    advance = size;
                    break;
                case 'Ж':
                    height = (int)Math.Round(0.75 * size, MidpointRounding.AwayFromZero);
                    width = (int)Math.Round(0.6 * size, MidpointRounding.AwayFromZero);
                    bearingY = height;
                    advance = width + 1;
                    break;
                case 'ц':
                    bearingY = (int)Math.Round(0.5 * size, MidpointRounding.AwayFromZero);
                    height = bearingY + 1;
                    width = 3;
                    advance = 4;
                    break;
                case '。':
                case '、':
                    width = 2;
                    height = 1;
                    bearingY = 1;
                    advance = 3;
                    break;
                default:
                    return new UWRasterGlyph();
            }

            byte[] pixels = new byte[width * height];

            // The comma vanishes below size 8, as a real one may at small sizes.
            for (int at = 0; at < pixels.Length; at++)
                pixels[at] = (byte)(letter == '、' && size < 8 ? 0 : 1);

            return new UWRasterGlyph
            {
                Found = true, Width = width, Height = height, BearingX = 0, BearingY = bearingY, Advance = advance, Pixels = pixels
            };
        }

        /// <summary>The made-up rasteriser as the fonts' fallback, counting what it is asked.</summary>
        private sealed class MadeUpGlyphSource : IUWGlyphPort
        {
            public int Asked;

            public bool TryGetGlyph(UWFont font, int code, out UWFont.Glyph glyph)
            {
                Asked++;

                return UWFallbackGlyphs.Build(font, 0.75f, size => MadeUpRaster((char)code, size), out glyph, code);
            }
        }

        private static string Rows(UWFont.Glyph glyph, int height)
        {
            StringBuilder rows = new StringBuilder();

            for (int y = 0; y < height; y++)
            {
                if (y > 0)
                    rows.Append('|');

                for (int x = 0; x < glyph.Width; x++)
                    rows.Append(glyph.Pixels[(y * glyph.Width) + x] != 0 ? '#' : '.');
            }

            return rows.ToString();
        }

        private static void CheckFallbackGlyphs()
        {
            UWFont font = MadeUpFontWithH();

            UWFallbackGlyphs.CapitalRows(font, out int top, out int baseline);
            Check.Str("fit: the H's rows give the capitals and the baseline", top + ".." + baseline, "0..5");
            ExpectInt("fit: the first size puts capitals of 0.75 at the H's five rows", UWFallbackGlyphs.StartSize(font, 0.75f), 7);

            ExpectBool("fit: an ideograph", UWFallbackGlyphs.Build(font, 0.75f, size => MadeUpRaster('山', size), out UWFont.Glyph ideograph), true);
            Check.Str("fit: the ideograph one size smaller, filling the rows, a free column", Rows(ideograph, 6),
                "#####.|#####.|#####.|#####.|#####.|#####.");
            UWFallbackGlyphs.Build(font, 0.75f, size => MadeUpRaster('Ж', size), out UWFont.Glyph capital);
            Check.Str("fit: a capital on the baseline at the H's height", Rows(capital, 6), "####.|####.|####.|####.|####.|.....");
            UWFallbackGlyphs.Build(font, 0.75f, size => MadeUpRaster('ц', size), out UWFont.Glyph descender);
            Check.Str("fit: a descender in the last row", Rows(descender, 6), "....|###.|###.|###.|###.|###.");
            UWFallbackGlyphs.Build(font, 0.75f, size => MadeUpRaster('、', size), out UWFont.Glyph comma);
            Check.Str("fit: a mark rasterised away at its size taken one size larger", Rows(comma, 6), "...|...|...|...|##.|...");
            ExpectBool("fit: a character the font lacks", UWFallbackGlyphs.Build(font, 0.75f, size => MadeUpRaster('ก', size), out _), false);

            // THE WIDTH'S LIMIT (the Greek eta with tonos): three ink columns, an advance of eight.
            UWRasterGlyph narrow = new UWRasterGlyph { Found = true, Width = 3, Height = 2, BearingX = 0, BearingY = 2, Advance = 8,
                Pixels = new byte[] { 1, 1, 1, 1, 0, 1 } };
            ExpectInt("width: a Greek letter keeps at most two free columns", UWFallbackGlyphs.Place(font, baseline, narrow, 'ή').Width, 5);
            ExpectInt("width: a Chinese or Japanese sign keeps its advance", UWFallbackGlyphs.Place(font, baseline, narrow, '。').Width, 8);
            ExpectInt("width: without the character the advance as it is", UWFallbackGlyphs.Place(font, baseline, narrow).Width, 8);
            narrow.Advance = 2;
            ExpectInt("width: at least the ink and one free column", UWFallbackGlyphs.Place(font, baseline, narrow, 'ή').Width, 4);

            // The fonts' fallback: beyond ASCII only, once per character, forgotten when it changes.
            MadeUpGlyphSource source = new MadeUpGlyphSource();
            UWFont plain = MadeUpFontWithH();
            string ascii = string.Empty;

            for (char letter = ' '; letter <= '~'; letter++)
                ascii += letter;

            UWPicture without = UWTextRaster.Render(plain, new List<string> { ascii }, 600, null, UWTextRaster.ColoursEnum.Codes, false);
            int version = UWFont.FallbackVersion;

            UWFont.Fallback = source;

            UWPicture with = UWTextRaster.Render(plain, new List<string> { ascii }, 600, null, UWTextRaster.ColoursEnum.Codes, false);

            ExpectBool("fallback: ASCII drawn pixel for pixel as without it", with != null && without != null
                && with.Width == without.Width && SamePixels(with, without), true);
            ExpectInt("fallback: ASCII never asks it", source.Asked, 0);
            ExpectInt("fallback: setting it is counted", UWFont.FallbackVersion, version + 1);
            ExpectBool("fallback: an ideograph from it", plain.TryGetGlyph('山', out UWFont.Glyph from) && Rows(from, 6) == Rows(ideograph, 6), true);
            plain.TryGetGlyph('山', out _);
            plain.TryGetGlyph('ก', out _);
            plain.TryGetGlyph('ก', out _);
            ExpectInt("fallback: asked once per character, a missing one too", source.Asked, 2);
            ExpectBool("fallback: never for the font's own glyph", plain.TryGetOwnGlyph('山', out _), false);
            ExpectInt("measure: two ideographs", plain.MeasureText("山山", 0, UWTextLayout.CharacterSpacing), 12);

            List<string> lines = UWTextLayout.WrapText(plain, "山山山山。山", 18);

            Check.Str("wrap: between ideographs, never before the full stop", string.Join("|", lines), "山山山|山。山");
            Check.Str("wrap: blanks and Latin words as before", string.Join("|", UWTextLayout.WrapText(plain, " ab cd 山山ef", 24)),
                " ab cd|山山ef");

            UWPicture ideographs = UWTextRaster.Render(plain, new List<string> { "山" }, 8, null, UWTextRaster.ColoursEnum.Codes, false);

            ExpectBool("draw: the ideograph inked in the text's colour", ideographs != null && ideographs.Get(0, 0).A == 255
                && ideographs.Get(4, 5).A == 255 && ideographs.Get(5, 0).A == 0, true);

            UWFont.Fallback = new MadeUpGlyphSource();
            ExpectBool("fallback: a new one is asked anew", plain.TryGetGlyph('ก', out _) == false && ((MadeUpGlyphSource)UWFont.Fallback).Asked == 1, true);

            UWFont.Fallback = null;
            ExpectBool("fallback: none - no ideograph", plain.TryGetGlyph('山', out _), false);
        }

        private static bool SamePixels(UWPicture a, UWPicture b)
        {
            if (a.Width != b.Width || a.Height != b.Height)
                return false;

            for (int at = 0; at < a.Pixels.Length; at++)
            {
                UWColor32 pixelA = a.Pixels[at];
                UWColor32 pixelB = b.Pixels[at];

                if (pixelA.R != pixelB.R || pixelA.G != pixelB.G || pixelA.B != pixelB.B || pixelA.A != pixelB.A)
                    return false;
            }

            return true;
        }
    }
}
