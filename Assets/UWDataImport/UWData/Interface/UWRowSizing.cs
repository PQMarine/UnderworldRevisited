#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE WINDOWS' ROWS SIZED BY THEIR TEXT: a label column, a row of choices and the setup bar's items take the
    /// room their text needs in the language in force, so a longer language does not clip. Fixed widths would run out
    /// in a longer language: the Game window's Scheme label would run into "Original", the bar items into
    /// each other, Motion's Strength labels and the Graphics view-angle label over their sliders.
    ///
    /// THE RULE: the widths the windows were laid out with stay the least a piece gets - in English
    /// nothing moves - and a text wider than that widens its piece by what it lacks plus a margin. The
    /// widths are layout units (720 lines high, UWGuiTheme); the text widths come in measured with the
    /// font in use (UWKitRows), so the rule itself needs no engine.
    /// </summary>
    public static class UWRowSizing
    {
        /// <summary>Between a label's text and what stands right of it.</summary>
        public const float Margin = 10f;

        /// <summary>Left and right of a text inside a button, a bar item or a choice (the list rows'
        /// padding, UWGuiTheme.SetupListPadding).</summary>
        public const float Padding = 10f;

        /// <summary>The width a button or a bar item gets: the one it was laid out with, or its text and
        /// the padding on both sides where that is more.</summary>
        public static float Fit(float textWidth, float nominal)
        {
            return Math.Max(nominal, textWidth + (2f * Padding));
        }

        /// <summary>How far a label column has to grow for a text of textWidth: its text and the margin
        /// less the room it was laid out with, never below 0.</summary>
        public static float LabelShift(float textWidth, float room)
        {
            return Math.Max(0f, textWidth + Margin - room);
        }

        /// <summary>
        /// The widths of a row of choices over area, written into widths (as long as the texts): an
        /// even share each while every text with its padding fits its share - the look the windows were
        /// laid out with; otherwise each choice its text and padding and what is left shared out evenly;
        /// where even that does not fit, each choice its text and padding and the row runs over its area.
        /// Returns the row's whole width.
        /// </summary>
        public static float SegmentWidths(float area, float[] textWidths, float[] widths)
        {
            int count = textWidths.Length;

            if (count == 0)
                return 0f;

            float share = area / count;
            float needed = 0f;
            bool fits = true;

            for (int at = 0; at < count; at++)
            {
                float need = textWidths[at] + (2f * Padding);

                needed += need;

                if (need > share)
                    fits = false;
            }

            if (fits)
            {
                for (int at = 0; at < count; at++)
                    widths[at] = share;

                return area;
            }

            float spare = Math.Max(0f, (area - needed) / count);
            float total = 0f;

            for (int at = 0; at < count; at++)
            {
                widths[at] = textWidths[at] + (2f * Padding) + spare;
                total += widths[at];
            }

            return total;
        }

        /// <summary>
        /// A ROW OF CHOICES THAT NO LONGER FITS WRAPS (with long texts the last
        /// choices of a row would run out of the window, out of reach): SegmentWidths while the row fits its
        /// area, one line; else as many choices on a line as fit it, each its text and padding, a choice
        /// wider than the area alone on its line. lines gets each choice's line; returns the lines.
        /// </summary>
        public static int SegmentLines(float area, float[] textWidths, float[] widths, int[] lines)
        {
            float total = SegmentWidths(area, textWidths, widths);

            Array.Clear(lines, 0, textWidths.Length);

            if (total <= area + 0.5f)
                return 1;

            int line = 0;
            float x = 0f;

            for (int at = 0; at < textWidths.Length; at++)
            {
                if (x > 0f && x + widths[at] > area)
                {
                    line++;
                    x = 0f;
                }

                lines[at] = line;
                x += widths[at];
            }

            return line + 1;
        }

        /// <summary>
        /// NAMED SEGMENTS SIZED BY THEIR NAMES (the layout editor's Preset row: "Classic Modular" would not fit a
        /// third): each its name and an even share of
        /// what is left of area, written into widths. Where the
        /// names do not fit at all, each keeps its name and the row runs over its area instead of
        /// squeezing them (the window widens to SpreadNeeded beforehand). Returns the row's width.
        /// </summary>
        public static float SpreadWidths(float area, float[] textWidths, float[] widths)
        {
            int count = textWidths.Length;

            if (count == 0)
                return 0f;

            float texts = 0f;

            for (int at = 0; at < count; at++)
                texts += textWidths[at];

            float spare = Math.Max(0f, (area - texts) / count);
            float total = 0f;

            for (int at = 0; at < count; at++)
            {
                widths[at] = textWidths[at] + spare;
                total += widths[at];
            }

            return total;
        }

        /// <summary>The room named segments want (SpreadWidths): their names and a margin each - the
        /// English Preset row keeps its laid-out width with it, a longer language widens the window.</summary>
        public static float SpreadNeeded(float[] textWidths)
        {
            float needed = 0f;

            foreach (float text in textWidths)
                needed += text + Margin;

            return needed;
        }
    }
}
