using System;
using System.Collections.Generic;
using System.Globalization;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The windows' theme table (UWWindowThemes), its two settings
    /// (UWUserSettingsTable.WindowTheme, WindowBackground) and the carved grounds' generator
    /// (UWThemeGround). Data-free.
    ///
    /// PLAIN IS THE PLAIN LOOK: every float of the Plain theme against the literals of UWGuiTheme, UWKitRows,
    /// UWKitKeyNav, UWLetterGrid and UWModernPalette, bit for bit, and Plain flat - no
    /// picture, no edge, no glow - so the kit's drawers lay exactly the pieces they always laid
    /// (UWKitRows.Ground fills a flat theme's ground with the one fill it always drew).
    ///
    /// THE GENERATOR: the same bytes twice, the clouds and the grain tiling, and a hash of each picture
    /// at a small and at its real size pinned in Pins/window-theme-hashes.txt.
    ///
    /// READABLE TEXT: the contrast (WCAG's ratio of relative luminances, the windows blending in gamma
    /// space as the project does) of each text role over the brightest spot either ground can show -
    /// the gradient's brightest texel, or the clouds' brightest under the light's brightest, with the
    /// grain's lightest speck on top - and over the faces drawn on the ground.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The least contrast of the running text and of every other text role (WCAG AAA for
        /// the text, AA for the dim lines, the accent and the faces).</summary>
        private const double TextContrast = 7.0;

        private const double RoleContrast = 4.5;

        private static void CheckWindowThemes(CheckContext context)
        {
            Check.Group("Window themes (UWWindowThemes, UWThemeGround, the theme settings - cleanup phase 8d)");

            CheckPlainIsToday();
            CheckThemeSettings();
            CheckThemeGrounds(context);
            CheckThemeContrast();
        }

        // ------------------------------------------------- Plain is the look the windows always had

        private static void CheckPlainIsToday()
        {
            UWWindowTheme plain = UWWindowThemes.Plain;
            List<string> problems = new List<string>();

            // The literals of the plain look (UWGuiTheme's palette; Text and Accent
            // are UWModernPalette.HudText and Accent; Thumb and Focus are the palette's own
            // Thumb and Focus (UWGuiTheme.Palette); the letter grid's panel, key and focus colours, with focus =
            // UWModernPalette.Gold, and UWGuiTheme.LetterGridHint).
            SameColour(problems, "Background", plain.Background, 0.05f, 0.05f, 0.06f, 1f);
            SameColour(problems, "Bar", plain.Bar, 0.11f, 0.11f, 0.13f, 1f);
            SameColour(problems, "Panel", plain.Panel, 0.14f, 0.14f, 0.16f, 1f);
            SameColour(problems, "Hover", plain.Hover, 0.22f, 0.22f, 0.26f, 1f);
            SameColour(problems, "ButtonHover", plain.ButtonHover, 0.30f, 0.30f, 0.35f, 1f);
            SameColour(problems, "Separator", plain.Separator, 0.30f, 0.30f, 0.34f, 1f);
            SameColour(problems, "Text", plain.Text, 0.86f, 0.86f, 0.84f, 1f);
            SameColour(problems, "DimText", plain.DimText, 0.55f, 0.55f, 0.55f, 1f);
            SameColour(problems, "Accent", plain.Accent, 0.80f, 0.64f, 0.34f, 1f);
            SameColour(problems, "Overlay", plain.Overlay, 0.08f, 0.08f, 0.09f, 0.96f);
            SameColour(problems, "ReadingShade", plain.ReadingShade, 0.03f, 0.03f, 0.04f, 0.94f);
            SameColour(problems, "Error", plain.Error, 0.9f, 0.4f, 0.35f, 1f);
            SameColour(problems, "Thumb", plain.Thumb, 0.62f, 0.62f, 0.66f, 1f);
            SameColour(problems, "Focus", plain.Focus, 1f, 0.82f, 0.3f, 1f);
            SameColour(problems, "LetterGridPanel", plain.LetterGridPanel, 0.11f, 0.08f, 0.05f, 0.94f);
            SameColour(problems, "LetterGridKey", plain.LetterGridKey, 0.25f, 0.19f, 0.12f, 1f);
            SameColour(problems, "LetterGridFocus", plain.LetterGridFocus, 0.925f, 0.77f, 0.44f, 1f);
            SameColour(problems, "LetterGridHint", plain.LetterGridHint, 0.85f, 0.8f, 0.7f, 1f);

            Check.Str("plain: every role the colour of before 8d, bit for bit", string.Join("; ", problems), string.Empty);
            Check.Str("plain: the rich text's accent", plain.AccentHex, "CCA357");
            Check.Bool("plain: flat - no stone, no edges, no glow (the drawers add no piece)",
                !plain.IsCarved && plain.EdgeWidth == 0f && plain.FocusGlow.A == 0f, true);

            // The grounds are the fills the windows drew: a dialog and the editor's window Panel, the bar
            // Bar, the help and the game menu Overlay, the first-run screen Background, the letter grid
            // its panel.
            Check.Bool("plain: each ground the fill of before",
                Same(plain.GroundColour(UWWindowGroundEnum.Dialog), plain.Panel)
                && Same(plain.GroundColour(UWWindowGroundEnum.Bar), plain.Bar)
                && Same(plain.GroundColour(UWWindowGroundEnum.Overlay), plain.Overlay)
                && Same(plain.GroundColour(UWWindowGroundEnum.Screen), plain.Background)
                && Same(plain.GroundColour(UWWindowGroundEnum.LetterGrid), plain.LetterGridPanel), true);
            Check.Bool("plain: the first theme, and what an unknown one reads",
                UWWindowThemes.All[0] == plain && UWWindowThemes.Get((UWWindowThemeEnum)7) == plain
                && UWWindowThemes.Get((UWWindowThemeEnum)(-1)) == plain, true);
            Check.Bool("stone: carved, the second theme", UWWindowThemes.Stone.IsCarved && UWWindowThemes.All[1] == UWWindowThemes.Stone
                && UWWindowThemes.Get(UWWindowThemeEnum.Stone) == UWWindowThemes.Stone, true);
        }

        private static void SameColour(List<string> problems, string role, UWThemeColour colour, float r, float g, float b, float a)
        {
            if (!Same(colour, new UWThemeColour(r, g, b, a)))
                problems.Add(string.Format(CultureInfo.InvariantCulture, "{0} is {1},{2},{3},{4}", role, colour.R, colour.G, colour.B, colour.A));
        }

        private static bool Same(UWThemeColour a, UWThemeColour b)
        {
            return BitConverter.SingleToInt32Bits(a.R) == BitConverter.SingleToInt32Bits(b.R)
                && BitConverter.SingleToInt32Bits(a.G) == BitConverter.SingleToInt32Bits(b.G)
                && BitConverter.SingleToInt32Bits(a.B) == BitConverter.SingleToInt32Bits(b.B)
                && BitConverter.SingleToInt32Bits(a.A) == BitConverter.SingleToInt32Bits(b.A);
        }

        // ------------------------------------------------- The settings

        private static void CheckThemeSettings()
        {
            UWIntSettingDef theme = UWUserSettingsTable.WindowTheme;
            UWIntSettingDef ground = UWUserSettingsTable.WindowBackground;
            UWUserData data = new UWUserData();

            // Stone is the default.
            Check.Int("settings: a file without the keys reads Stone", theme.Read(data), (int)UWWindowThemeEnum.Stone);
            Check.Int("settings: ... and the gradient", ground.Read(data), (int)UWWindowBackgroundEnum.Gradient);
            Check.Bool("settings: the ground not greyed under Stone", ground.IsEnabled(data), true);

            data.WindowTheme = (int)UWWindowThemeEnum.Plain;
            Check.Bool("settings: Plain stored reads Plain, the ground greyed",
                theme.Read(data) == (int)UWWindowThemeEnum.Plain && !ground.IsEnabled(data), true);

            data.WindowTheme = (int)UWWindowThemeEnum.Stone;
            data.WindowBackground = (int)UWWindowBackgroundEnum.Clouds;
            Check.Bool("settings: Stone and Clouds read as stored, the ground not greyed",
                theme.Read(data) == (int)UWWindowThemeEnum.Stone && ground.Read(data) == (int)UWWindowBackgroundEnum.Clouds
                && ground.IsEnabled(data), true);

            data.WindowTheme = 9;
            data.WindowBackground = -3;
            Check.Bool("settings: a theme or ground the table does not know reads Stone and the gradient",
                theme.Read(data) == (int)UWWindowThemeEnum.Stone && ground.Read(data) == (int)UWWindowBackgroundEnum.Gradient, true);

            Check.Str("settings: the choices", string.Join(",", theme.ChoiceLabels) + " / " + string.Join(",", ground.ChoiceLabels),
                "Plain,Stone / Gradient,Clouds");
            Check.Int("settings: a choice per theme", theme.ChoiceIds.Length, UWWindowThemes.All.Length);
            // The last two of the file: the Language setting comes after them.
            int themeIndex = Array.IndexOf(UWUserSettingsTable.All, theme);

            Check.Str("settings: the two after the pointer speed in the file", themeIndex < 1 || themeIndex + 1 >= UWUserSettingsTable.All.Length
                ? "not found"
                : UWUserSettingsTable.All[themeIndex - 1].Key + "," + theme.Key + "," + UWUserSettingsTable.All[themeIndex + 1].Key,
                "PointerSpeed,WindowTheme,WindowBackground");
        }

        // ------------------------------------------------- The generator

        private static void CheckThemeGrounds(CheckContext context)
        {
            UWStoneLook look = UWWindowThemes.Stone.Stone;
            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);

            UWPicture gradient = UWThemeGround.Gradient(look, UWThemeGround.GradientSize);
            UWPicture clouds = UWThemeGround.Clouds(look, UWThemeGround.CloudTileSize);
            UWPicture light = UWThemeGround.Light(look, UWThemeGround.LightSize);
            UWPicture grain = UWThemeGround.Grain(look, UWThemeGround.GrainSize);

            Check.Bool("grounds: the same bytes twice", Crc32(gradient) == Crc32(UWThemeGround.Gradient(look, UWThemeGround.GradientSize))
                && Crc32(clouds) == Crc32(UWThemeGround.Clouds(look, UWThemeGround.CloudTileSize))
                && Crc32(light) == Crc32(UWThemeGround.Light(look, UWThemeGround.LightSize))
                && Crc32(grain) == Crc32(UWThemeGround.Grain(look, UWThemeGround.GrainSize)), true);
            Check.Bool("grounds: the gradient and the clouds opaque", AllOpaque(gradient) && AllOpaque(clouds), true);
            Check.Bool("grounds: the clouds tile without a seam", Tiles(clouds), true);
            Check.Bool("grounds: the grain at most its strength", MaxAlpha(grain) <= look.GrainAlpha && MaxAlpha(grain) > 0, true);
            Check.Bool("grounds: the light darkest towards the far corner, torch-warm at the near",
                light.Get(light.Width - 1, light.Height - 1).A > light.Get(light.Width / 2, light.Height / 2).A
                && light.Get(light.Width / 5, light.Height / 6).R > light.Get(light.Width / 5, light.Height / 6).B, true);

            PinPicture(now, "stone: gradient", gradient);
            PinPicture(now, "stone: clouds", clouds);
            PinPicture(now, "stone: light", light);
            PinPicture(now, "stone: grain", grain);
            PinPicture(now, "stone: gradient small", UWThemeGround.Gradient(look, 32));
            PinPicture(now, "stone: clouds small", UWThemeGround.Clouds(look, 64));
            PinPicture(now, "stone: light small", UWThemeGround.Light(look, 32));
            PinPicture(now, "stone: grain small", UWThemeGround.Grain(look, 32));

            ComparePins(context, "window-theme-hashes.txt", "window grounds", now, name => name.Substring(0, name.IndexOf(':')));
        }

        private static void PinPicture(SortedDictionary<string, string> now, string name, UWPicture picture)
        {
            now[name] = string.Format("{0}x{1} {2:X8}", picture.Width, picture.Height, Crc32(picture));
        }

        private static bool AllOpaque(UWPicture picture)
        {
            foreach (UWColor32 colour in picture.Pixels)
                if (colour.A != 255)
                    return false;

            return true;
        }

        private static int MaxAlpha(UWPicture picture)
        {
            int max = 0;

            foreach (UWColor32 colour in picture.Pixels)
                max = Math.Max(max, colour.A);

            return max;
        }

        /// <summary>The step across the tile's edges (the last column to the first, the last row to the
        /// first) is no larger than the largest step between neighbours inside it.</summary>
        private static bool Tiles(UWPicture picture)
        {
            int inside = 0;
            int seam = 0;
            int size = picture.Width;

            for (int a = 0; a < size; a++)
            {
                for (int b = 0; b + 1 < size; b++)
                {
                    inside = Math.Max(inside, Step(picture.Get(b, a), picture.Get(b + 1, a)));
                    inside = Math.Max(inside, Step(picture.Get(a, b), picture.Get(a, b + 1)));
                }

                seam = Math.Max(seam, Step(picture.Get(size - 1, a), picture.Get(0, a)));
                seam = Math.Max(seam, Step(picture.Get(a, size - 1), picture.Get(a, 0)));
            }

            return seam <= inside;
        }

        private static int Step(UWColor32 a, UWColor32 b)
        {
            return Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)));
        }

        // ------------------------------------------------- Contrast

        private static void CheckThemeContrast()
        {
            foreach (UWWindowTheme theme in UWWindowThemes.All)
            {
                if (!theme.IsCarved)
                {
                    // Plain's own numbers, for the record: its text on its dialog ground.
                    double[] panel = Rgb(theme.Panel);

                    Check.Pass("contrast: plain, for comparison", string.Format(CultureInfo.InvariantCulture,
                        "text {0:0.0}, dim {1:0.0}, accent {2:0.0} on the dialog's ground",
                        Contrast(Rgb(theme.Text), panel), Contrast(Rgb(theme.DimText), panel), Contrast(Rgb(theme.Accent), panel)));
                    continue;
                }

                foreach (UWWindowBackgroundEnum ground in new[] { UWWindowBackgroundEnum.Gradient, UWWindowBackgroundEnum.Clouds })
                    CheckContrastOn(theme, ground);
            }
        }

        private static void CheckContrastOn(UWWindowTheme theme, UWWindowBackgroundEnum ground)
        {
            double[] brightest = BrightestGround(theme.Stone, ground);
            string name = theme.Id.ToString().ToLowerInvariant() + "/" + ground.ToString().ToLowerInvariant();
            List<string> low = new List<string>();
            double least = double.MaxValue;

            // Text straight on the ground: the rows, the hints, titles and the current choice, a failure.
            Need(low, ref least, "text", theme.Text, brightest, TextContrast);
            Need(low, ref least, "dim", theme.DimText, brightest, RoleContrast);
            Need(low, ref least, "accent", theme.Accent, brightest, RoleContrast);
            Need(low, ref least, "error", theme.Error, brightest, RoleContrast);
            Need(low, ref least, "letter grid hint", theme.LetterGridHint, brightest, RoleContrast);

            // Text on the faces drawn on the ground: a row or tab under the pointer, a button, the game
            // menu's and the help's buttons, the current tab, a held button's dark text on the accent.
            double[] hover = Over(brightest, Rgb(theme.Hover), theme.Hover.A);
            double[] buttonHover = Over(brightest, Rgb(theme.ButtonHover), theme.ButtonHover.A);
            double[] panel = Over(brightest, Rgb(theme.Panel), theme.Panel.A);

            Need(low, ref least, "text on hover", theme.Text, hover, RoleContrast);
            Need(low, ref least, "accent on hover", theme.Accent, hover, RoleContrast);
            Need(low, ref least, "text on a lit button", theme.Text, buttonHover, RoleContrast);
            Need(low, ref least, "accent on a lit button", theme.Accent, buttonHover, RoleContrast);
            Need(low, ref least, "text on a panel face", theme.Text, panel, RoleContrast);
            Need(low, ref least, "accent on a panel face", theme.Accent, panel, RoleContrast);
            Need(low, ref least, "held button", theme.Background, Rgb(theme.Accent), RoleContrast);
            Need(low, ref least, "text in a field", theme.Text, Rgb(theme.Background), TextContrast);
            Need(low, ref least, "letter grid key", new UWThemeColour(1f, 1f, 1f), Rgb(theme.LetterGridKey), RoleContrast);
            Need(low, ref least, "letter grid focus", new UWThemeColour(0f, 0f, 0f), Rgb(theme.LetterGridFocus), RoleContrast);

            Check.Str(string.Format(CultureInfo.InvariantCulture, "contrast: {0}, every text role over the brightest spot (ground luminance {1:0.000}, least {2:0.0})",
                name, Luminance(brightest), least), string.Join("; ", low), string.Empty);
        }

        private static void Need(List<string> low, ref double least, string role, UWThemeColour text, double[] ground, double needed)
        {
            double contrast = Contrast(Rgb(text), ground);

            least = Math.Min(least, contrast);

            if (contrast < needed)
                low.Add(string.Format(CultureInfo.InvariantCulture, "{0} {1:0.00} < {2:0.0}", role, contrast, needed));
        }

        /// <summary>The brightest colour the carved ground can show under a text (0 to 1, gamma space):
        /// the gradient's brightest texel, or the clouds' brightest under the light's brightest; with
        /// the grain's lightest speck over it.</summary>
        private static double[] BrightestGround(UWStoneLook look, UWWindowBackgroundEnum ground)
        {
            double[] best = null;

            if (ground == UWWindowBackgroundEnum.Gradient)
            {
                foreach (UWColor32 colour in UWThemeGround.Gradient(look, UWThemeGround.GradientSize).Pixels)
                    best = Brighter(best, Rgb(colour));
            }
            else
            {
                double[] cloud = null;

                foreach (UWColor32 colour in UWThemeGround.Clouds(look, UWThemeGround.CloudTileSize).Pixels)
                    cloud = Brighter(cloud, Rgb(colour));

                foreach (UWColor32 colour in UWThemeGround.Light(look, UWThemeGround.LightSize).Pixels)
                    best = Brighter(best, Over(cloud, Rgb(colour), colour.A / 255.0));
            }

            return Over(best, new[] { 1.0, 1.0, 1.0 }, look.GrainAlpha / 255.0);
        }

        private static double[] Brighter(double[] best, double[] colour)
        {
            return best == null || Luminance(colour) > Luminance(best) ? colour : best;
        }

        private static double[] Rgb(UWThemeColour colour)
        {
            return new double[] { colour.R, colour.G, colour.B };
        }

        private static double[] Rgb(UWColor32 colour)
        {
            return new double[] { colour.R / 255.0, colour.G / 255.0, colour.B / 255.0 };
        }

        /// <summary>over at alpha over under, blended in gamma space (the project's colour space).</summary>
        private static double[] Over(double[] under, double[] over, double alpha)
        {
            return new[]
            {
                (under[0] * (1.0 - alpha)) + (over[0] * alpha),
                (under[1] * (1.0 - alpha)) + (over[1] * alpha),
                (under[2] * (1.0 - alpha)) + (over[2] * alpha)
            };
        }

        /// <summary>WCAG 2's relative luminance of a colour in sRGB, 0 to 1.</summary>
        private static double Luminance(double[] colour)
        {
            return (0.2126 * Linear(colour[0])) + (0.7152 * Linear(colour[1])) + (0.0722 * Linear(colour[2]));
        }

        private static double Linear(double channel)
        {
            return channel <= 0.03928 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
        }

        private static double Contrast(double[] a, double[] b)
        {
            double luminanceA = Luminance(a);
            double luminanceB = Luminance(b);

            return (Math.Max(luminanceA, luminanceB) + 0.05) / (Math.Min(luminanceA, luminanceB) + 0.05);
        }
    }
}
