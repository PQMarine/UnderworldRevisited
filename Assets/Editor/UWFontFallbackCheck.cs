using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnderworldRevisited.Shared;
using UnityEditor;
using UnityEngine;
using UWDataImport.Install;
using UWDataImport.UWData;

/// <summary>
/// THE LANGUAGE'S FONT IN UNITY: what the engine-free self-check
/// (LanguageFont) cannot see - UWFallbackFont rasterising through TextCore and the modern fonts falling
/// back through Unity's dynamic fonts. With the made-up language xz of Tools/Fixtures/i18n in force
/// (its font list: xz.otf, which is nowhere, then os:Microsoft JhengHei for the ideographs and os:Arial
/// for the Cyrillic, which Windows 11 has):
///   - the list as UWFallbackFont found it (the file left out, the family loaded);
///   - every character of xz's texts beyond ASCII drawn in a made-up six-row font with an H: a glyph of
///     the font's rows with ink, monochrome; ASCII the font's own;
///   - the modern font (Lexend Exa) gets the family behind its own name and draws an ideograph with it
///     (its character info equals that of the family made as an OS font);
///   - English again: no fallback, Lexend Exa's own names back.
/// Without Microsoft JhengHei (another system) the checks that need it are skipped, not failed.
///
/// UW_GAME=&lt;the GOG installation or game.gog&gt; adds the player's FONT5X6P and FONTBIG and, with
/// UW_FONT_PREVIEW_OUT=&lt;folder&gt;, a preview PNG of xz's texts in each (four times enlarged) - for the
/// eye; nothing of it is kept in the project.
///
/// Menu: UW / Check font fallback. Batch: -executeMethod UWFontFallbackCheck.Run (exit 1 on a failure).
/// The language in force before is put back; nothing is saved.
/// </summary>
public static class UWFontFallbackCheck
{
    private const string Fixture = "Tools/Fixtures/i18n/xz.tsv";

    private const string Family = "Microsoft JhengHei";

    private static int s_failures;

    private static readonly StringBuilder s_report = new StringBuilder();

    [MenuItem("UW/Check font fallback")]
    public static void Run()
    {
        s_failures = 0;
        s_report.Length = 0;

        try
        {
            RunChecks();
        }
        catch (Exception error)
        {
            Fail("the check threw - " + error);
        }
        finally
        {
            UWText.UseEnglish();
            UWTextLine.UseEnglish();
            UWFallbackFont.Apply();
        }

        string report = "Font fallback: " + (s_failures == 0 ? "every check passed" : s_failures + " failed") + "\n" + s_report;

        if (s_failures == 0)
            Debug.Log(report);
        else
            Debug.LogError(report);

        if (Application.isBatchMode)
            EditorApplication.Exit(s_failures == 0 ? 0 : 1);
    }

    private static void RunChecks()
    {
        string root = Directory.GetParent(Application.dataPath).FullName;
        string fixture = Path.Combine(root, Fixture.Replace('/', Path.DirectorySeparatorChar));
        bool installed = Array.IndexOf(Font.GetOSInstalledFontNames(), Family) >= 0;

        UWTextLanguageFile file = UWText.LoadLanguage("xz", fixture);

        Expect("xz read without a skipped line", file != null && file.Problems.Count == 0, file == null ? "unreadable" : string.Join("; ", file.Problems));

        UWTextLine.UseLanguage(UWGrammar.For("xz"));
        UWFallbackFont.Apply();

        Expect("xz: the input method wanted", UWTextLine.ImeOn, UWTextLine.ImeOn.ToString());

        string found = UWFallbackFont.Describe();

        Note("the list as found: " + found);
        Expect("xz.otf left out (no font file in the project)", found.Contains("xz.otf (not found)"), found);

        if (!installed)
        {
            Note(Family + " is not installed here - the rasteriser and the modern fallback are not checked");

            return;
        }

        Expect(Family + " loaded", found.Contains("os:" + Family) && !found.Contains("os:" + Family + " (not found)"), found);

        // The classic fonts: every character of xz's texts beyond ASCII from the language's font.
        StringBuilder characters = new StringBuilder();

        foreach (string text in file.Texts.Values)
        {
            foreach (char letter in text)
            {
                if (letter > '~' && characters.ToString().IndexOf(letter) < 0)
                    characters.Append(letter);
            }
        }

        UWFont madeUp = MadeUpFont();
        List<string> bad = new List<string>();

        foreach (char letter in characters.ToString())
        {
            if (!madeUp.TryGetGlyph(letter, out UWFont.Glyph glyph))
                bad.Add("U+" + ((int)letter).ToString("X4") + " not in the language's fonts");
            else if (glyph.Width <= 0 || glyph.Pixels.Length != glyph.Width * madeUp.Height || NotMonochrome(glyph.Pixels))
                bad.Add("U+" + ((int)letter).ToString("X4") + " malformed");
            else if (Array.IndexOf(glyph.Pixels, (byte)1) < 0)
                bad.Add("U+" + ((int)letter).ToString("X4") + " without ink, " + glyph.Width + " wide");
        }

        Expect("made-up 6-row font: " + characters.Length + " characters of xz drawn from the list, inked, monochrome",
            bad.Count == 0, string.Join(", ", bad));
        Expect("made-up font: ASCII its own", madeUp.TryGetGlyph('A', out UWFont.Glyph a) && madeUp.TryGetOwnGlyph('A', out UWFont.Glyph ownA)
            && a.Pixels == ownA.Pixels, "A");

        foreach (char letter in "山、Б")
        {
            madeUp.TryGetGlyph(letter, out UWFont.Glyph shown);
            Note("U+" + ((int)letter).ToString("X4") + " rasterised at " + UWFallbackGlyphs.StartSize(madeUp, 0.8f) + " (about): "
                + UWFallbackFont.DescribeRaster(letter, UWFallbackGlyphs.StartSize(madeUp, 0.8f)) + "\nin the made-up font:\n" + Rows(shown, madeUp.Height));
        }

        // The modern font: the family behind Lexend Exa's own name, and an ideograph drawn with it.
        Font modern = UWInterfaceFont.Modern;

        if (modern == null)
        {
            Fail("no Lexend Exa under Resources");

            return;
        }

        Expect("Lexend Exa falls back to " + Family, Array.IndexOf(modern.fontNames, Family) > 0, string.Join(", ", modern.fontNames));

        Font osFont = Font.CreateDynamicFontFromOSFont(Family, 64);
        string lexend = Info(modern, '雲', 64);
        string os = Info(osFont, '雲', 64);

        Expect("Lexend Exa draws U+96F2 as " + Family + " does (" + os + ")", lexend == os, lexend);

        Preview(file);

        UWText.UseEnglish();
        UWTextLine.UseEnglish();
        UWFallbackFont.Apply();

        Expect("English again: no fallback", UWFont.Fallback == null && !madeUp.TryGetGlyph('山', out _), "still one");
        Expect("English again: Lexend Exa's own names", modern.fontNames.Length > 0 && Array.IndexOf(modern.fontNames, Family) < 0,
            string.Join(", ", modern.fontNames));
        Expect("English again: no input method", !UWTextLine.ImeOn, "on");
    }

    /// <summary>A six-row font of 128 blank characters, four wide, with an H of five rows (the original's
    /// font5x6p has its capitals so) - made up, nothing of the game.</summary>
    private static UWFont MadeUpFont()
    {
        const int Height = 6;
        byte[] data = new byte[12 + (128 * (Height + 1))];
        string[] h = { "#...#.", "#...#.", "#####.", "#...#.", "#...#.", "......" };

        data[0] = 1;
        data[2] = Height;
        data[4] = 3;
        data[6] = Height;
        data[8] = 1;
        data[10] = 6;

        for (int code = 0; code < 128; code++)
            data[12 + (code * (Height + 1)) + Height] = 4;

        int offset = 12 + ('H' * (Height + 1));

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < 6; x++)
            {
                if (h[y][x] == '#')
                    data[offset + y] |= (byte)(0x80 >> x);
            }
        }

        data[offset + Height] = 6;

        return new UWFont(data);
    }

    private static bool NotMonochrome(byte[] pixels)
    {
        foreach (byte pixel in pixels)
        {
            if (pixel > 1)
                return true;
        }

        return false;
    }

    private static string Info(Font font, char letter, int size)
    {
        font.RequestCharactersInTexture(letter.ToString(), size);

        if (!font.GetCharacterInfo(letter, out CharacterInfo info, size))
            return "none";

        return "advance " + info.advance + ", x " + info.minX + ".." + info.maxX + ", y " + info.minY + ".." + info.maxY;
    }

    private static string Rows(UWFont.Glyph glyph, int height)
    {
        StringBuilder rows = new StringBuilder();

        for (int y = 0; y < height && glyph.Pixels != null; y++)
        {
            for (int x = 0; x < glyph.Width; x++)
                rows.Append(glyph.Pixels[(y * glyph.Width) + x] != 0 ? '#' : '.');

            rows.Append('\n');
        }

        return rows.ToString();
    }

    /// <summary>xz's texts in the player's FONT5X6P and FONTBIG (UW_GAME), as PNGs in UW_FONT_PREVIEW_OUT.</summary>
    private static void Preview(UWTextLanguageFile file)
    {
        string image = UWGogInstall.FindImage(Environment.GetEnvironmentVariable("UW_GAME"));
        string outputFolder = Environment.GetEnvironmentVariable("UW_FONT_PREVIEW_OUT");

        if (image == null)
        {
            Note("UW_GAME not set or no game.gog there - the player's fonts not tried");

            return;
        }

        foreach (UWFonts.FontType type in new[] { UWFonts.FontType.Normal, UWFonts.FontType.Big })
        {
            byte[] bytes = UWGogInstall.ReadDataFile(image, UWGameProfiles.Uw1, UWFonts.FileName(type));

            if (bytes == null)
            {
                Fail(UWFonts.FileName(type) + " not in " + image);

                continue;
            }

            UWFont font = new UWFont(bytes);
            List<string> lines = new List<string>();

            foreach (KeyValuePair<string, string> pair in file.Texts)
            {
                if (!pair.Key.StartsWith("grammar.rule.", StringComparison.Ordinal))
                    lines.AddRange(UWTextLayout.WrapText(font, pair.Value.Replace("{0}", "Hxy"), 160));
            }

            UWPicture picture = UWTextRaster.Render(font, lines, 170, new[] { new UWColor32(60, 40, 20, 255) },
                UWTextRaster.ColoursEnum.Codes, false);

            Expect(UWFonts.FileName(type) + ": xz's texts drawn, " + lines.Count + " lines", picture != null, "nothing drawn");

            if (picture == null || string.IsNullOrEmpty(outputFolder))
                continue;

            const int Scale = 4;
            Texture2D texture = new Texture2D(picture.Width * Scale, picture.Height * Scale, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[texture.width * texture.height];

            for (int y = 0; y < texture.height; y++)
            {
                for (int x = 0; x < texture.width; x++)
                {
                    UWColor32 colour = picture.Get(x / Scale, y / Scale);

                    // Paper behind the ink; the texture's rows run bottom-up.
                    pixels[((texture.height - 1 - y) * texture.width) + x] = colour.A > 0
                        ? new Color32(colour.R, colour.G, colour.B, 255) : new Color32(222, 205, 170, 255);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            Directory.CreateDirectory(outputFolder);

            string pngPath = Path.Combine(outputFolder, "xz-" + type + ".png");

            File.WriteAllBytes(pngPath, ImageConversion.EncodeToPNG(texture));
            UnityEngine.Object.DestroyImmediate(texture);
            Note("preview " + pngPath);
        }
    }

    private static void Expect(string name, bool ok, string detail)
    {
        if (ok)
            s_report.Append("  OK   ").Append(name).Append('\n');
        else
            Fail(name + ": " + detail);
    }

    private static void Fail(string what)
    {
        s_failures++;
        s_report.Append("  FAIL ").Append(what).Append('\n');
    }

    private static void Note(string what)
    {
        s_report.Append("  note ").Append(what).Append('\n');
    }
}
