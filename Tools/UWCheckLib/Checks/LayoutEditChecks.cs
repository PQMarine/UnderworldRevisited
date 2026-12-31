using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE LAYOUT EDITOR'S RULES, PINNED: UWLayoutEditRules against
    /// Pins/layout-edit.txt, which holds the numbers of UWModernLayoutEditor's private Nearest, Snap,
    /// Widen and the size handle from before the rules left the editor. Four families: nearest (the own points against the
    /// lines), snap (the screen, the UI size, the other parts, the dragged part), size (the percent at the drag's start,
    /// the width then, the pointer's way; clamped as UWHudLayout clamps) and widen (the stone shelf's edge, free and
    /// snapped). The cases below are the generator's, one for one; "others 2" are the two parts (20,20,200,100) and
    /// (600,400,150,150) in that order.
    ///
    /// NEVER RECORDED: the pins are the editor's numbers from before the move, not the new class's, so --record leaves
    /// this file alone.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckLayoutEdit(CheckContext context)
        {
            Check.Group("The layout editor's rules (snap, size handle, stone shelf edge)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            int caseNumber;

            (float[] Own, float[] Lines)[] nearest =
            {
                (new[] { 100f }, new[] { 105f }), (new[] { 100f }, new[] { 110f }), (new[] { 100f }, new[] { 109.9f }),
                (new[] { 100f }, new[] { 90f, 110f }), (new[] { 100f }, new[] { 95f, 105f }),
                (new[] { 100f, 150f }, new[] { 152f, 97f }), (new[] { 0f, 50f, 100f }, new[] { -3f, 47f, 104f }),
                (new[] { 10f }, new float[0]), (new[] { 33.3f, 66.6f }, new[] { 70f, 30f }),
                (new[] { 500f }, new[] { 491f, 509f, 500.5f })
            };

            caseNumber = 0;

            foreach ((float[] Own, float[] Lines) testCase in nearest)
            {
                float shift = UWLayoutEditRules.Nearest(testCase.Own, testCase.Lines, out float guide);

                now["nearest." + (caseNumber++).ToString("00")] = "own [" + string.Join(",", testCase.Own.Select(PinFloat))
                    + "] lines [" + string.Join(",", testCase.Lines.Select(PinFloat)) + "] -> shift " + PinFloat(shift)
                    + " guide " + PinFloat(guide);
            }

            UWRect[] none = new UWRect[0];
            UWRect[] others = { new UWRect(20f, 20f, 200f, 100f), new UWRect(600f, 400f, 150f, 150f) };
            (float Width, float Height, float Scale, UWRect[] Others, UWRect Rect)[] snaps =
            {
                (1920f, 1080f, 3f, none, new UWRect(5f, 7f, 100f, 50f)),
                (1920f, 1080f, 3f, none, new UWRect(905f, 520f, 100f, 50f)),
                (1920f, 1080f, 3f, none, new UWRect(1805f, 1020f, 100f, 50f)),
                (1920f, 1080f, 3f, none, new UWRect(400f, 300f, 100f, 50f)),
                (1920f, 1080f, 3f, others, new UWRect(225f, 125f, 80f, 40f)),
                (1920f, 1080f, 3f, others, new UWRect(70f, 128f, 100f, 60f)),
                (1920f, 1080f, 3f, others, new UWRect(633f, 545f, 90f, 90f)),
                (1024f, 768f, 2f, others, new UWRect(14f, 10f, 64f, 64f)),
                (1024f, 768f, 2f, others, new UWRect(478f, 350f, 64f, 64f)),
                (1280f, 720f, 2.5f, others, new UWRect(752f, 551.5f, 33.3f, 20f)),
                (3840f, 2160f, 6f, others, new UWRect(3810f, 2130f, 10f, 10f)),
                (1366f, 768f, 2f, others, new UWRect(219.5f, 119.5f, 1f, 1f))
            };

            caseNumber = 0;

            foreach ((float Width, float Height, float Scale, UWRect[] Others, UWRect Rect) testCase in snaps)
            {
                UWRect rect = UWLayoutEditRules.Snap(testCase.Rect, testCase.Width, testCase.Height, testCase.Scale, testCase.Others,
                    out float guideX, out float guideY);

                now["snap." + (caseNumber++).ToString("00")] = "screen " + PinFloat(testCase.Width) + "x" + PinFloat(testCase.Height)
                    + " scale " + PinFloat(testCase.Scale) + " others " + testCase.Others.Length + " rect " + PinRect(testCase.Rect)
                    + " -> " + PinRect(rect) + " guides " + PinFloat(guideX) + " " + PinFloat(guideY);
            }

            (int Percent, float Width, float Delta)[] sizes =
            {
                (100, 200f, 0f), (100, 200f, 25f), (100, 200f, 35f), (100, 200f, 5f), (100, 200f, 4f), (100, 200f, -100f),
                (100, 200f, -1000f), (150, 300f, 300f), (80, 160f, 7f), (100, 0.5f, 3f), (200, 400f, 400f), (55, 123f, -11f)
            };

            caseNumber = 0;

            foreach ((int Percent, float Width, float Delta) testCase in sizes)
            {
                int percent = UWLayoutEditRules.SizePercent(testCase.Percent, testCase.Width, testCase.Delta);

                now["size." + (caseNumber++).ToString("00")] = "start " + testCase.Percent + " width " + PinFloat(testCase.Width)
                    + " dx " + PinFloat(testCase.Delta) + " -> " + percent + " clamped "
                    + UWMath.Clamp(percent, UWHudLayout.MinPercent, UWHudLayout.MaxPercent);
            }

            UWRect shelf = new UWRect(500f, 900f, 480f, 60f);
            (int Side, float Delta, bool Snap, float Width, float Scale, UWRect[] Others, float Pixel, int Max)[] widens =
            {
                (1, 0f, false, 1920f, 3f, none, 3f, 640),
                (1, 31f, false, 1920f, 3f, none, 3f, 640),
                (1, 32f, false, 1920f, 3f, none, 3f, 640),
                (-1, -100f, false, 1920f, 3f, none, 3f, 640),
                (1, -500f, false, 1920f, 3f, none, 3f, 640),
                (1, 2000f, false, 1920f, 3f, none, 3f, 640),
                (1, -15f, true, 1920f, 3f, none, 3f, 640),
                (1, 932f, true, 1920f, 3f, none, 3f, 640),
                (-1, -495f, true, 1920f, 3f, none, 3f, 640),
                (1, -255f, true, 1920f, 3f, others, 3f, 640),
                (-1, 115f, true, 1024f, 2f, others, 2f, 512),
                (1, 4.5f, false, 1920f, 3f, none, 3f, 640)
            };

            caseNumber = 0;

            foreach ((int Side, float Delta, bool Snap, float Width, float Scale, UWRect[] Others, float Pixel, int Max) testCase in widens)
            {
                UWRect rect = UWLayoutEditRules.Widen(shelf, testCase.Side, testCase.Delta, testCase.Snap, testCase.Width, testCase.Scale,
                    testCase.Others, testCase.Pixel, UWDataImport.Presentation.UWHudArt.StoneShelfMinWidth, testCase.Max,
                    out int width, out float guide);

                now["widen." + (caseNumber++).ToString("00")] = "side " + testCase.Side + " dx " + PinFloat(testCase.Delta)
                    + (testCase.Snap ? " snap" : " free") + " screen " + PinFloat(testCase.Width) + " scale " + PinFloat(testCase.Scale)
                    + " others " + testCase.Others.Length + " pixel " + PinFloat(testCase.Pixel) + " max " + testCase.Max
                    + " shelf " + PinRect(shelf) + " -> width " + width + " " + PinRect(rect) + " guide " + PinFloat(guide);
            }

            Check.Bool("the shelf's minimum is the generator's 24", UWDataImport.Presentation.UWHudArt.StoneShelfMinWidth == 24, true);

            if (context.Record)
            {
                Check.Pass("layout edit: pins", "never recorded - the editor's numbers from before the move (step F2-0)");

                return;
            }

            ComparePins(context, "layout-edit.txt", "layout edit", now, key => key.Substring(0, key.IndexOf('.')));
        }

        private static string PinFloat(float value)
        {
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        private static string PinRect(UWRect rect)
        {
            return "(" + PinFloat(rect.X) + "," + PinFloat(rect.Y) + "," + PinFloat(rect.Width) + ","
                + PinFloat(rect.Height) + ")";
        }
    }
}
