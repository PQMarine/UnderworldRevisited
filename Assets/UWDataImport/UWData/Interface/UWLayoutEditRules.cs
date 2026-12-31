#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE LAYOUT EDITOR'S RULES, engine-free (UWModernLayoutEditor only draws and hands the screen and the parts in):
    /// where a dragged part snaps, what percent the size handle gives, how wide the stone shelf's dragged edge makes it,
    /// and the wheel's percent step.
    ///
    ///   - NEAREST: of the part's own points against the lines, the nearest within SnapDistance, strictly closer, so
    ///     the first of equals wins (the own points in order, the lines in order) - the shift and the line as the guide,
    ///     -1 for none;
    ///   - SNAP: per axis the part's edges and centre against the screen's margins (four original pixels at the UI
    ///     size) and middle, then the other parts' edges and centres in the order given;
    ///   - THE SIZE HANDLE: the percent at the drag's start times the width's factor (floored at 0.1), rounded to whole
    ///     5 % halfway to even (UWRounding.HalfToEven, Unity's Mathf.RoundToInt); UWHudLayout clamps it to 50..200;
    ///   - THE STONE SHELF'S EDGE: the other edge stays, the dragged edge (snapped to the screen's sides, margins and
    ///     middle and the other parts' edges and centres) gives the width in the shelf's own pixels, held to
    ///     minimum..maximum; the width rounds to whole shelf pixels, so the edge can end one screen pixel past the
    ///     screen.
    ///
    /// Floats throughout as the editor computes them. Held against Tools/UWSelfCheck/Pins/layout-edit.txt (group
    /// LayoutEdit).
    /// </summary>
    public static class UWLayoutEditRules
    {
        /// <summary>How near a line must be to snap to it, in screen pixels.</summary>
        public const float SnapDistance = 10f;

        /// <summary>The size handle's step in percent.</summary>
        public const int SizeStepPercent = 5;

        /// <summary>The wheel's and the inspector's step of a part's size in percent.</summary>
        public const int PercentStep = 10;

        /// <summary>The size handle's factor never goes below this.</summary>
        public const float MinSizeFactor = 0.1f;

        /// <summary>The screen's margin for snapping: four original pixels at the UI size.</summary>
        public static float Margin(float pixelScale)
        {
            return 4f * pixelScale;
        }

        /// <summary>The nearest of the own points to the lines within SnapDistance: the shift to it, and the line as
        /// guide (-1 for none, shift 0).</summary>
        public static float Nearest(IReadOnlyList<float> own, IReadOnlyList<float> lines, out float guide)
        {
            float best = SnapDistance;
            float shift = 0f;

            guide = -1f;

            for (int ownIndex = 0; ownIndex < own.Count; ownIndex++)
            {
                float ownPoint = own[ownIndex];

                for (int lineIndex = 0; lineIndex < lines.Count; lineIndex++)
                {
                    float line = lines[lineIndex];
                    float distance = Math.Abs(line - ownPoint);

                    if (distance < best)
                    {
                        best = distance;
                        shift = line - ownPoint;
                        guide = line;
                    }
                }
            }

            return shift;
        }

        /// <summary>The dragged part snapped per axis to the screen's margins and middle and to the other parts' edges
        /// and centres (others in their order, the dragged part not among them); the guides -1 where nothing was near.</summary>
        public static UWRect Snap(UWRect rect, float screenWidth, float screenHeight, float pixelScale,
            IReadOnlyList<UWRect> others, out float guideX, out float guideY)
        {
            float margin = Margin(pixelScale);
            List<float> linesX = new List<float> { margin, screenWidth * 0.5f, screenWidth - margin };
            List<float> linesY = new List<float> { margin, screenHeight * 0.5f, screenHeight - margin };

            for (int at = 0; at < others.Count; at++)
            {
                UWRect other = others[at];

                linesX.Add(other.XMin);
                linesX.Add(other.CenterX);
                linesX.Add(other.XMax);
                linesY.Add(other.YMin);
                linesY.Add(other.CenterY);
                linesY.Add(other.YMax);
            }

            float shiftX = Nearest(new[] { rect.XMin, rect.CenterX, rect.XMax }, linesX, out guideX);
            float shiftY = Nearest(new[] { rect.YMin, rect.CenterY, rect.YMax }, linesY, out guideY);

            return new UWRect(rect.X + shiftX, rect.Y + shiftY, rect.Width, rect.Height);
        }

        /// <summary>The size handle dragged by deltaX from a part startPercent large and startWidth wide: the new
        /// percent in whole steps of SizeStepPercent, not yet clamped (UWHudLayout.SetPercent clamps).</summary>
        public static int SizePercent(int startPercent, float startWidth, float deltaX)
        {
            float factor = Math.Max(MinSizeFactor, (startWidth + deltaX) / Math.Max(1f, startWidth));

            return UWRounding.HalfToEven(startPercent * factor / SizeStepPercent) * SizeStepPercent;
        }

        /// <summary>The stone shelf's edge dragged by deltaX (side 1 the right edge, -1 the left): the rect with the
        /// other edge kept, the width in shelf pixels as width (minWidth..maxWidth) and, with snap, the line the
        /// edge snapped to as guide (-1 for none). The lines are the screen's sides, margins and middle and the other
        /// parts' edges and centres in the order given.</summary>
        public static UWRect Widen(UWRect dragRect, int side, float deltaX, bool snap, float screenWidth,
            float pixelScale, IReadOnlyList<UWRect> others, float shelfPixel, int minWidth, int maxWidth,
            out int width, out float guide)
        {
            float edge = (side > 0 ? dragRect.XMax : dragRect.XMin) + deltaX;

            guide = -1f;

            if (snap)
            {
                float margin = Margin(pixelScale);
                List<float> lines = new List<float>
                {
                    0f, margin, screenWidth * 0.5f, screenWidth - margin, screenWidth
                };

                for (int at = 0; at < others.Count; at++)
                {
                    UWRect other = others[at];

                    lines.Add(other.XMin);
                    lines.Add(other.CenterX);
                    lines.Add(other.XMax);
                }

                edge += Nearest(new[] { edge }, lines, out guide);
            }

            float pixels = side > 0 ? edge - dragRect.XMin : dragRect.XMax - edge;

            width = UWMath.Clamp(UWRounding.HalfToEven(pixels / Math.Max(0.01f, shelfPixel)), minWidth, maxWidth);

            float rectWidth = width * shelfPixel;

            return new UWRect(side > 0 ? dragRect.XMin : dragRect.XMax - rectWidth, dragRect.Y, rectWidth, dragRect.Height);
        }
    }
}
