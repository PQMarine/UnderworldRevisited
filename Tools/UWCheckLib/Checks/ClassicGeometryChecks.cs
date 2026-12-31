using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The classic screen's fit into the window (UWClassicGeometry): the original's point of a screen point
    /// with its row counted from the bottom (199 - r), the 3D view's rectangle at the hole's
    /// flood-filled edges (50/226 and 183/62 bottom up), the window picture's corner (52, 19 for
    /// the 172 x 112 block), a picture's screen rectangle, the fractions in the view, and the
    /// widened frame's columns mapped back to the original's (the inserted ones belong to no
    /// area).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckClassicGeometry()
        {
            Check.Group("Classic geometry (UWClassicGeometry - cleanup step 5.18)");

            // Square pixels, four screen pixels per original one, no bars.
            UWClassicGeometry plain = new UWClassicGeometry(4f, 1f, 0f, 0f, 0);

            Check.Near("geometry: a column is as wide as a row at square pixels", plain.ScaleX, 4f, 0.0001);
            ExpectInt("geometry: the frame's columns", plain.FrameColumns, 320);
            ExpectBool("point: the bottom-left screen pixel is column 0, row 0 from the bottom",
                plain.TryGetOriginalPoint(0f, 0f, out int x, out int y) && x == 0 && y == 0, true);
            ExpectBool("point: the top-right pixel is column 319, 199 from the bottom",
                plain.TryGetOriginalPoint(1279.5f, 799.5f, out x, out y) && x == 319 && y == 199, true);
            ExpectBool("point: the row r from the top is y = 199 - r (row 17, the hole's top edge)",
                plain.TryGetOriginalPoint(400f, (199 - 17) * 4f + 2f, out x, out y) && y == 182, true);
            ExpectBool("point: right of the frame is outside", plain.TryGetOriginalPoint(1280f, 10f, out x, out y), false);
            ExpectBool("point: above the frame is outside", plain.TryGetOriginalPoint(10f, 800f, out x, out y), false);
            ExpectBool("point: left of the frame is outside", plain.TryGetOriginalPoint(-0.5f, 10f, out x, out y), false);

            // The original's areas: both ends included, the position relative to the corner.
            UWClickRules.Area area = new UWClickRules.Area(10, 20, 30, 40);

            ExpectBool("area: the corner itself, at (0, 0) of the area",
                plain.IsPointerInOriginalArea(10 * 4f, 20 * 4f, area, out x, out y) && x == 0 && y == 0, true);
            ExpectBool("area: the far corner is still inside (both ends included)",
                plain.IsPointerInOriginalArea(30 * 4f + 3f, 40 * 4f + 3f, area, out x, out y) && x == 20 && y == 20, true);
            ExpectBool("area: one column further is outside", plain.IsPointerInOriginalArea(31 * 4f, 20 * 4f, area, out x, out y), false);

            // The 3D view's rectangle: the hole's flood-filled edges, bottom up 183 and 62.
            Check.Near("view: left edge at column 50", plain.GameAreaLeft, 50 * 4f, 0.0001);
            Check.Near("view: right edge at column 226", plain.GameAreaRight, 226 * 4f, 0.0001);
            Check.Near("view: top edge at row 183 from the bottom", plain.GameAreaTop, 183 * 4f, 0.0001);
            Check.Near("view: bottom edge at row 62 from the bottom", plain.GameAreaBottom, 62 * 4f, 0.0001);
            ExpectBool("view: a point inside", plain.IsInGameArea(400f, 400f), true);
            ExpectBool("view: the edge is outside for the strict test", plain.IsInGameArea(200f, 400f), false);
            ExpectBool("view: ... but inside for the pointer zones (per user, 2026-09-15)", plain.IsInGameAreaOrOnBorder(200f, 400f), true);
            ExpectBool("view: beyond the edge is outside for both", plain.IsInGameAreaOrOnBorder(199f, 400f) || plain.IsInGameArea(199f, 400f), false);
            Check.Near("view: the bottom edge is fraction 0", plain.VerticalFractionInGameArea(62 * 4f), 0f, 0.0001);
            Check.Near("view: the top edge is fraction 1", plain.VerticalFractionInGameArea(183 * 4f), 1f, 0.0001);
            Check.Near("view: the middle column is fraction 0.5", plain.HorizontalFractionInGameArea(138 * 4f), 0.5f, 0.0001);

            // The pointer scheme's movement area: the view window of place_3d_view (52/19,
            // 172 x 113), bottom up 181 and 68 in the original.
            Check.Near("movement area: left edge at column 52", plain.MovementAreaLeft, 52 * 4f, 0.0001);
            Check.Near("movement area: right edge at column 224", plain.MovementAreaRight, 224 * 4f, 0.0001);
            Check.Near("movement area: top edge at row 181 from the bottom", plain.MovementAreaTop, 181 * 4f, 0.0001);
            Check.Near("movement area: bottom edge at row 68 from the bottom, seven rows above the hole's", plain.MovementAreaBottom, 68 * 4f, 0.0001);
            ExpectBool("movement area: the border is inside for the pointer zones", plain.IsInMovementAreaOrOnBorder(52 * 4f, 68 * 4f), true);
            ExpectBool("movement area: the hole's bottom rows are outside", plain.IsInMovementAreaOrOnBorder(400f, 65 * 4f), false);
            ExpectBool("movement area: widened with the frame", new UWClassicGeometry(4f, 1f, 0f, 0f, 40).MovementAreaRight > plain.MovementAreaRight, true);
            Check.Near("view: beyond the right edge clamps to 1", plain.HorizontalFractionInGameArea(5000f), 1f, 0.0001);
            Check.Near("view: left of the left edge clamps to 0", plain.HorizontalFractionInGameArea(-5f), 0f, 0.0001);

            // The window picture's corner: the 172 x 112 block centred in the hole's inclusive
            // 177 columns, two rows below the hole's top.
            (float X, float Y) corner = UWClassicGeometry.ViewportPictureCorner(172f, 112f);

            Check.Near("picture: the window picture's column", corner.X, 52f, 0.0001);
            Check.Near("picture: the window picture's row", corner.Y, 19f, 0.0001);
            Check.Near("picture: an odd width rounds its centring down", UWClassicGeometry.ViewportPictureCorner(173f, 112f).X, 52f, 0.0001);

            // A picture's screen rectangle: bottom up, scaled, from the corner given top down.
            (float X, float Y, float Width, float Height) rect = plain.UiPictureScreenRect(52f, 19f, 172f, 112f);

            Check.Near("picture: screen x", rect.X, 52 * 4f, 0.0001);
            Check.Near("picture: screen y from the bottom (200 - 19 - 112 rows)", rect.Y, 69 * 4f, 0.0001);
            Check.Near("picture: screen width", rect.Width, 172 * 4f, 0.0001);
            Check.Near("picture: screen height", rect.Height, 112 * 4f, 0.0001);

            // At 4:3 with bars: a column is 5/6 of a row, the bars shift everything.
            UWClassicGeometry bars = new UWClassicGeometry(3f, 5f / 6f, 100f, 30f, 0);

            Check.Near("bars: a column at 4:3 is five sixths of a row", bars.ScaleX, 2.5f, 0.0001);
            ExpectBool("bars: the bar itself is outside the frame", bars.TryGetOriginalPoint(99f, 40f, out x, out y), false);
            ExpectBool("bars: the frame starts after the bar, column 0 row 0",
                bars.TryGetOriginalPoint(100f, 30f, out x, out y) && x == 0 && y == 0, true);
            ExpectBool("bars: column 50 lies 125 pixels into the frame",
                bars.TryGetOriginalPoint(100f + 125f, 30f + 62 * 3f, out x, out y) && x == 50 && y == 62, true);
            Check.Near("bars: the view's left edge follows the bar", bars.GameAreaLeft, 100f + 50 * 2.5f, 0.0001);
            Check.Near("bars: the view's bottom edge follows the bottom bar", bars.GameAreaBottom, 30f + 62 * 3f, 0.0001);
            Check.Near("bars: a picture's screen x follows the bar", bars.UiPictureScreenRect(52f, 19f, 172f, 112f).X, 100f + 52 * 2.5f, 0.0001);

            // Classic Wide: 100 columns put in, 50 at each cut of a band; the inserted columns belong
            // to no area, the right part maps back by the whole widening.
            UWClassicGeometry wideGeometry = new UWClassicGeometry(1f, 1f, 0f, 0f, 100);

            ExpectInt("wide: the frame's columns", wideGeometry.FrameColumns, 420);
            Check.Near("wide: the view's right edge moves by the widening", wideGeometry.GameAreaRight, 326f, 0.0001);
            ExpectInt("wide: a column before the view band's left cut (53) stays", wideGeometry.OriginalColumn(52, 60), 52);
            ExpectInt("wide: the first inserted column belongs to no area", wideGeometry.OriginalColumn(53, 60), -1);
            ExpectInt("wide: the last of the left insert belongs to no area", wideGeometry.OriginalColumn(102, 60), -1);
            ExpectInt("wide: the view's columns map back by half the widening", wideGeometry.OriginalColumn(103, 60), 53);
            ExpectInt("wide: the column before the right cut (223) maps back by half", wideGeometry.OriginalColumn(272, 60), 222);
            ExpectInt("wide: the right insert belongs to no area", wideGeometry.OriginalColumn(273, 60), -1);
            ExpectInt("wide: the last inserted column belongs to no area", wideGeometry.OriginalColumn(322, 60), -1);
            ExpectInt("wide: the right part maps back by the whole widening", wideGeometry.OriginalColumn(323, 60), 223);
            ExpectInt("wide: the last column is the original's last", wideGeometry.OriginalColumn(419, 60), 319);
            ExpectInt("wide: the top bar's cuts (78, 198) differ from the view's", wideGeometry.OriginalColumn(78, 5), -1);
            ExpectInt("wide: the top bar's column 77 stays", wideGeometry.OriginalColumn(77, 5), 77);

            // THE WAY BACK PER GAME (UW2 plan stage U8 step 2): the second game's view band (16, 224) and its ledge's four
            // cuts (13, 75, 165, 226, a quarter each).
            UWClassicWideGeometry uw2 = UWClassicWideGeometry.Uw2;

            ExpectInt("wide uw2: left of the view's cut stays", uw2.OriginalColumn(15, 60, 100), 15);
            ExpectInt("wide uw2: the view's left insert belongs to no area", uw2.OriginalColumn(16, 60, 100), -1);
            ExpectInt("wide uw2: the view maps back by half", uw2.OriginalColumn(66, 60, 100), 16);
            ExpectInt("wide uw2: the view's right insert belongs to no area", uw2.OriginalColumn(323, 60, 100), -1);
            ExpectInt("wide uw2: the right block maps back by all", uw2.OriginalColumn(324, 60, 100), 224);
            ExpectInt("wide uw2: the ledge's first insert", uw2.OriginalColumn(37, 150, 100), -1);
            ExpectInt("wide uw2: the spells' hollow by a quarter", uw2.OriginalColumn(38, 150, 100), 13);
            ExpectInt("wide uw2: the compass recess by half", uw2.OriginalColumn(125, 150, 100), 75);
            ExpectInt("wide uw2: the rune hollow by three quarters", uw2.OriginalColumn(240, 150, 100), 165);
            ExpectInt("wide uw2: the ledge's last insert", uw2.OriginalColumn(325, 150, 100), -1);
            ExpectInt("wide uw2: the ledge's right end by all", uw2.OriginalColumn(326, 150, 100), 226);

            CheckFitFromTop();

            // Both games, every band, several widths: every original column comes back from where ShiftX puts it, and
            // exactly the columns put in belong to no area.
            int roundTrips = 0;

            foreach (UWClassicWideGeometry game in new[] { UWClassicWideGeometry.Uw1, UWClassicWideGeometry.Uw2 })
            {
                foreach (int row in new[] { 5, 60, game.LedgeTop + 2, game.ScrollTop + 5 })
                {
                    foreach (int extra in new[] { 1, 3, 57, 100, 213 })
                    {
                        bool back = true;
                        int none = 0;

                        for (int column = 0; column < UWClassicLayout.Screen.Width; column++)
                            back &= game.OriginalColumn(column + game.ShiftX(column, row, extra), row, extra) == column;

                        for (int wide = 0; wide < UWClassicLayout.Screen.Width + extra; wide++)
                            none += game.OriginalColumn(wide, row, extra) < 0 ? 1 : 0;

                        roundTrips += back && none == extra ? 1 : 0;
                    }
                }
            }

            ExpectInt("wide: both games' columns come back, the inserted ones to none (2 games x 4 bands x 5 widths)", roundTrips, 40);

            // The first game's rule as it was before the geometry took it (two cuts, half at the first).
            bool asBefore = true;

            foreach (int row in new[] { 5, 60, UWClassicLayout.ClassicWide.LedgeTop + 2, UWClassicLayout.ClassicWide.ScrollTop + 5 })
            {
                foreach (int extra in new[] { 1, 57, 100 })
                {
                    int left = extra / 2;
                    int cutLeft = UWDataImport.Presentation.UWHudArt.ClassicWideCut(row, 0);
                    int cutRight = UWDataImport.Presentation.UWHudArt.ClassicWideCut(row, 1);

                    for (int wide = 0; wide < UWClassicLayout.Screen.Width + extra; wide++)
                    {
                        int old = wide < cutLeft ? wide : wide < cutLeft + left ? -1 : wide < cutRight + left ? wide - left
                            : wide < cutRight + extra ? -1 : wide - extra;

                        asBefore &= UWClassicGeometry.OriginalColumn(wide, row, extra) == old;
                    }
                }
            }

            ExpectBool("wide uw1: the way back as before the geometry took it", asBefore, true);
            ExpectBool("wide: a click into the inserted columns is no point of the original",
                wideGeometry.TryGetOriginalPoint(60.5f, 199 - 60 + 0.5f, out x, out y), false);
            ExpectBool("wide: a click right of the insert maps back",
                wideGeometry.TryGetOriginalPoint(323.5f, 199 - 60 + 0.5f, out x, out y) && x == 223 && y == 139, true);
            ExpectBool("wide: the widened frame's last column is inside",
                wideGeometry.TryGetOriginalPoint(419.5f, 0.5f, out x, out y) && x == 319, true);
            ExpectBool("wide: beyond the widened frame is outside", wideGeometry.TryGetOriginalPoint(420f, 0.5f, out x, out y), false);
            Check.Near("wide: the viewport picture moves with the hole's middle (half the widening)",
                wideGeometry.ViewportPictureScreenRect(172f, 112f).X, 52f + 50f, 0.0001);
            Check.Near("plain: the viewport picture stays at its column without widening",
                plain.ViewportPictureScreenRect(172f, 112f).X, 52 * 4f, 0.0001);

            // The pointer zones' borders as UWGameUI wrote them (57f / 172f and
            // the rest), now UWClassicLayout.PointerZones - the same floats.
            ExpectBool("zones: the left border is 57 of 172 columns", UWClassicLayout.PointerZones.LeftBorder == 57f / 172f, true);
            ExpectBool("zones: the right border is 115 of 172 columns", UWClassicLayout.PointerZones.RightBorder == 115f / 172f, true);
            ExpectBool("zones: the strafe band is the bottom 22 of 113 rows", UWClassicLayout.PointerZones.StrafeBorder == 1f - (22f / 113f), true);
            ExpectBool("zones: walking starts above 46 of 113 rows", UWClassicLayout.PointerZones.WalkBorder == 1f - (46f / 113f), true);
        }

        /// <summary>
        /// THE SECOND GAME'S FIT IN THE CORE: TryGetOriginalPointFromTop against the screen's
        /// own arithmetic, restated here (UWClassicScreenUw2.TryGetOriginalPoint: the fraction kept, rows from the
        /// top, the widened column back by the second game's cuts), over a grid of screen points for plain, barred and widened
        /// fits; and the first game's whole-pixel fit keeps the first game's cuts.
        /// </summary>
        private static void CheckFitFromTop()
        {
            int points = 0;
            int wrong = 0;
            string first = null;

            foreach (UWClassicGeometry fit in new[]
            {
                new UWClassicGeometry(3f, 1f, 0f, 0f, 0, UWClassicWideGeometry.Uw2),
                new UWClassicGeometry(3.6f, 5f / 6f, 117.5f, 12.25f, 0, UWClassicWideGeometry.Uw2),
                new UWClassicGeometry(2.7f, 1f, 33.3f, 0f, 100, UWClassicWideGeometry.Uw2),
                new UWClassicGeometry(4.5f, 5f / 6f, 0f, 7.5f, 44, UWClassicWideGeometry.Uw2)
            })
            {
                for (float x = -20f; x < 2200f; x += 3.7f)
                {
                    for (float y = -20f; y < 1000f; y += 4.3f)
                    {
                        points++;

                        bool newFits = fit.TryGetOriginalPointFromTop(x, y, out float column, out float row);
                        bool old = OldUw2Fit(fit, x, y, out float oldColumn, out float oldRow);

                        if (newFits == old && (!newFits || (column == oldColumn && row == oldRow)))
                            continue;

                        wrong++;
                        first = first ?? (x + "," + y + ": " + newFits + " " + column + "/" + row + " against " + old + " " + oldColumn + "/" + oldRow);
                    }
                }
            }

            Check.Str("fit from the top: the core's and the second game's screen's arithmetic agree (" + points + " points)",
                wrong == 0 ? "all" : wrong + " differ, first " + first, "all");
            ExpectInt("fit from the top: the first game's fit keeps the first game's cuts", new UWClassicGeometry(1f, 1f, 0f, 0f, 100).OriginalColumn(78, 5), -1);
        }

        /// <summary>UWClassicScreenUw2.TryGetOriginalPoint before F-d3, restated (its frame shown).</summary>
        private static bool OldUw2Fit(UWClassicGeometry fit, float x, float y, out float column, out float row)
        {
            float factor = fit.PixelFactor;
            float scale = fit.Scale;
            float wide = (x - fit.LeftMarginPixels) / (scale * factor);

            row = 200f - ((y - fit.BottomMarginPixels) / scale);
            column = wide;

            if (wide < 0f || wide >= 320f + fit.Extra || row < 0f || row >= 200f)
                return false;

            int wideColumn = (int)System.Math.Floor(wide);
            int originalColumn = UWClassicWideGeometry.Uw2.OriginalColumn(wideColumn, (int)System.Math.Floor(row), fit.Extra);

            column = originalColumn + (wide - wideColumn);

            return originalColumn >= 0;
        }
    }
}
