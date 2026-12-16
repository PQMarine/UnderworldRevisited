using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE LAYOUT EDITOR'S RULES, PINNED (cleanup plan 2 step F-i, 2026-12-15): UWLayoutEditRules against
    /// Pins/layout-edit.txt, which step F2-0 wrote from a transcription of UWModernLayoutEditor's private fNearest, fSnap,
    /// fWiden and the size handle before the rules left the editor. Four families: nearest (the own points against the
    /// lines), snap (the screen, the UI size, the other parts, the dragged part), size (the percent at the drag's start,
    /// the width then, the pointer's way; clamped as UWHudLayout clamps) and widen (the stone shelf's edge, free and
    /// snapped). The cases below are the generator's, one for one; "others 2" are the two parts (20,20,200,100) and
    /// (600,400,150,150) in that order.
    ///
    /// NEVER RECORDED: the pins are the editor's numbers from before the move, not the new class's, so --record leaves
    /// this file alone.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckLayoutEdit(CheckContext pOContext)
        {
            Check.Group("The layout editor's rules (snap, size handle, stone shelf edge)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            int liCase;

            (float[] Own, float[] Lines)[] lONearest =
            {
                (new[] { 100f }, new[] { 105f }), (new[] { 100f }, new[] { 110f }), (new[] { 100f }, new[] { 109.9f }),
                (new[] { 100f }, new[] { 90f, 110f }), (new[] { 100f }, new[] { 95f, 105f }),
                (new[] { 100f, 150f }, new[] { 152f, 97f }), (new[] { 0f, 50f, 100f }, new[] { -3f, 47f, 104f }),
                (new[] { 10f }, new float[0]), (new[] { 33.3f, 66.6f }, new[] { 70f, 30f }),
                (new[] { 500f }, new[] { 491f, 509f, 500.5f })
            };

            liCase = 0;

            foreach ((float[] Own, float[] Lines) lOCase in lONearest)
            {
                float lfShift = UWLayoutEditRules.Nearest(lOCase.Own, lOCase.Lines, out float lfGuide);

                lONow["nearest." + (liCase++).ToString("00")] = "own [" + string.Join(",", lOCase.Own.Select(fPinFloat))
                    + "] lines [" + string.Join(",", lOCase.Lines.Select(fPinFloat)) + "] -> shift " + fPinFloat(lfShift)
                    + " guide " + fPinFloat(lfGuide);
            }

            UWRect[] lONone = new UWRect[0];
            UWRect[] lOOthers = { new UWRect(20f, 20f, 200f, 100f), new UWRect(600f, 400f, 150f, 150f) };
            (float Width, float Height, float Scale, UWRect[] Others, UWRect Rect)[] lOSnaps =
            {
                (1920f, 1080f, 3f, lONone, new UWRect(5f, 7f, 100f, 50f)),
                (1920f, 1080f, 3f, lONone, new UWRect(905f, 520f, 100f, 50f)),
                (1920f, 1080f, 3f, lONone, new UWRect(1805f, 1020f, 100f, 50f)),
                (1920f, 1080f, 3f, lONone, new UWRect(400f, 300f, 100f, 50f)),
                (1920f, 1080f, 3f, lOOthers, new UWRect(225f, 125f, 80f, 40f)),
                (1920f, 1080f, 3f, lOOthers, new UWRect(70f, 128f, 100f, 60f)),
                (1920f, 1080f, 3f, lOOthers, new UWRect(633f, 545f, 90f, 90f)),
                (1024f, 768f, 2f, lOOthers, new UWRect(14f, 10f, 64f, 64f)),
                (1024f, 768f, 2f, lOOthers, new UWRect(478f, 350f, 64f, 64f)),
                (1280f, 720f, 2.5f, lOOthers, new UWRect(752f, 551.5f, 33.3f, 20f)),
                (3840f, 2160f, 6f, lOOthers, new UWRect(3810f, 2130f, 10f, 10f)),
                (1366f, 768f, 2f, lOOthers, new UWRect(219.5f, 119.5f, 1f, 1f))
            };

            liCase = 0;

            foreach ((float Width, float Height, float Scale, UWRect[] Others, UWRect Rect) lOCase in lOSnaps)
            {
                UWRect lORect = UWLayoutEditRules.Snap(lOCase.Rect, lOCase.Width, lOCase.Height, lOCase.Scale, lOCase.Others,
                    out float lfGuideX, out float lfGuideY);

                lONow["snap." + (liCase++).ToString("00")] = "screen " + fPinFloat(lOCase.Width) + "x" + fPinFloat(lOCase.Height)
                    + " scale " + fPinFloat(lOCase.Scale) + " others " + lOCase.Others.Length + " rect " + fPinRect(lOCase.Rect)
                    + " -> " + fPinRect(lORect) + " guides " + fPinFloat(lfGuideX) + " " + fPinFloat(lfGuideY);
            }

            (int Percent, float Width, float Delta)[] lOSizes =
            {
                (100, 200f, 0f), (100, 200f, 25f), (100, 200f, 35f), (100, 200f, 5f), (100, 200f, 4f), (100, 200f, -100f),
                (100, 200f, -1000f), (150, 300f, 300f), (80, 160f, 7f), (100, 0.5f, 3f), (200, 400f, 400f), (55, 123f, -11f)
            };

            liCase = 0;

            foreach ((int Percent, float Width, float Delta) lOCase in lOSizes)
            {
                int liPercent = UWLayoutEditRules.SizePercent(lOCase.Percent, lOCase.Width, lOCase.Delta);

                lONow["size." + (liCase++).ToString("00")] = "start " + lOCase.Percent + " width " + fPinFloat(lOCase.Width)
                    + " dx " + fPinFloat(lOCase.Delta) + " -> " + liPercent + " clamped "
                    + UWMath.Clamp(liPercent, UWHudLayout.MinPercent, UWHudLayout.MaxPercent);
            }

            UWRect lOShelf = new UWRect(500f, 900f, 480f, 60f);
            (int Side, float Delta, bool Snap, float Width, float Scale, UWRect[] Others, float Pixel, int Max)[] lOWidens =
            {
                (1, 0f, false, 1920f, 3f, lONone, 3f, 640),
                (1, 31f, false, 1920f, 3f, lONone, 3f, 640),
                (1, 32f, false, 1920f, 3f, lONone, 3f, 640),
                (-1, -100f, false, 1920f, 3f, lONone, 3f, 640),
                (1, -500f, false, 1920f, 3f, lONone, 3f, 640),
                (1, 2000f, false, 1920f, 3f, lONone, 3f, 640),
                (1, -15f, true, 1920f, 3f, lONone, 3f, 640),
                (1, 932f, true, 1920f, 3f, lONone, 3f, 640),
                (-1, -495f, true, 1920f, 3f, lONone, 3f, 640),
                (1, -255f, true, 1920f, 3f, lOOthers, 3f, 640),
                (-1, 115f, true, 1024f, 2f, lOOthers, 2f, 512),
                (1, 4.5f, false, 1920f, 3f, lONone, 3f, 640)
            };

            liCase = 0;

            foreach ((int Side, float Delta, bool Snap, float Width, float Scale, UWRect[] Others, float Pixel, int Max) lOCase in lOWidens)
            {
                UWRect lORect = UWLayoutEditRules.Widen(lOShelf, lOCase.Side, lOCase.Delta, lOCase.Snap, lOCase.Width, lOCase.Scale,
                    lOCase.Others, lOCase.Pixel, UWDataImport.Presentation.UWHudArt.StoneShelfMinWidth, lOCase.Max,
                    out int liWidth, out float lfGuide);

                lONow["widen." + (liCase++).ToString("00")] = "side " + lOCase.Side + " dx " + fPinFloat(lOCase.Delta)
                    + (lOCase.Snap ? " snap" : " free") + " screen " + fPinFloat(lOCase.Width) + " scale " + fPinFloat(lOCase.Scale)
                    + " others " + lOCase.Others.Length + " pixel " + fPinFloat(lOCase.Pixel) + " max " + lOCase.Max
                    + " shelf " + fPinRect(lOShelf) + " -> width " + liWidth + " " + fPinRect(lORect) + " guide " + fPinFloat(lfGuide);
            }

            Check.Bool("the shelf's minimum is the generator's 24", UWDataImport.Presentation.UWHudArt.StoneShelfMinWidth == 24, true);

            if (pOContext.Record)
            {
                Check.Pass("layout edit: pins", "never recorded - the editor's numbers from before the move (step F2-0)");

                return;
            }

            fComparePins(pOContext, "layout-edit.txt", "layout edit", lONow, psKey => psKey.Substring(0, psKey.IndexOf('.')));
        }

        private static string fPinFloat(float pfValue)
        {
            return pfValue.ToString("R", CultureInfo.InvariantCulture);
        }

        private static string fPinRect(UWRect pORect)
        {
            return "(" + fPinFloat(pORect.X) + "," + fPinFloat(pORect.Y) + "," + fPinFloat(pORect.Width) + ","
                + fPinFloat(pORect.Height) + ")";
        }
    }
}
