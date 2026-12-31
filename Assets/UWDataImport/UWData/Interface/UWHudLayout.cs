#nullable enable

using System;
using System.Globalization;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE MODERN HUD'S LAYOUT RULES, engine-free (reusable for UW2 or another engine). The parts
    /// of a HUD, by number, each either left
    /// at its default place or moved, and each with its own size in percent:
    ///
    ///   - a moved part is kept as an ANCHOR - the nearest corner, edge or the centre of the
    ///     screen, per axis by thirds - and its distance from it in original pixels at the UI
    ///     size, so the layout keeps its sense at another resolution or aspect;
    ///   - Place puts it back there, kept on the screen and on whole pixels;
    ///   - the whole layout is one line of text ("element:anchorX:anchorY:offsetX:offsetY:percent;"
    ///     per part that was changed, an anchor X of -1 for a part only sized);
    ///   - a DOCKED part (a panel at a screen edge with its handle) moved along its edge keeps the
    ///     handle's height alone, anchored by thirds like a moved part, and stays docked - anchor X -2
    ///     in the text (the collapsed panel's handle dragged up or down in the layout editor); a
    ///     version that does not know it reads that as "only sized" and keeps the default height.
    ///
    /// Screen pixels count from the bottom left. The engine side keeps the instance, the screen's
    /// size and the UI size, and where the parts were drawn (UWModernLayout).
    /// </summary>
    public sealed class UWHudLayout
    {
        public const int MinPercent = 50;

        public const int MaxPercent = 200;

        public sealed class Placement
        {
            public bool Placed;

            public UWVector2 Anchor;

            /// <summary>From the screen's anchor point to the part's own, original pixels at the UI size.</summary>
            public UWVector2 Offset;

            public int Percent = 100;

            /// <summary>Docked, its handle moved along the edge: Anchor.Y and Offset.Y say where.</summary>
            public bool Docked;
        }

        private readonly Placement[] _placements;

        public UWHudLayout(int count)
        {
            _placements = new Placement[count];

            for (int at = 0; at < count; at++)
                _placements[at] = new Placement();
        }

        public int Count => _placements.Length;

        public Placement Get(int element)
        {
            return _placements[element];
        }

        /// <summary>Where the part goes: its default rect (screen pixels from the bottom left,
        /// already at its own size) unless it was moved; kept on the screen.</summary>
        public UWRect Place(int element, UWRect defaultRect, float screenWidth, float screenHeight, float pixelScale)
        {
            Placement placement = _placements[element];

            if (!placement.Placed)
                return defaultRect;

            float anchorX = (placement.Anchor.X * screenWidth) + (placement.Offset.X * pixelScale);
            float anchorY = (placement.Anchor.Y * screenHeight) + (placement.Offset.Y * pixelScale);
            float x = anchorX - (placement.Anchor.X * defaultRect.Width);
            float y = anchorY - (placement.Anchor.Y * defaultRect.Height);

            x = UWMath.Clamp(x, 0f, Math.Max(0f, screenWidth - defaultRect.Width));
            y = UWMath.Clamp(y, 0f, Math.Max(0f, screenHeight - defaultRect.Height));

            return new UWRect((float)UWRounding.HalfToEvenWhole(x), (float)UWRounding.HalfToEvenWhole(y), defaultRect.Width, defaultRect.Height);
        }

        /// <summary>The part moved to this rect: its anchor by thirds, its distance from it.</summary>
        public void Move(int element, UWRect rect, float screenWidth, float screenHeight, float pixelScale)
        {
            Placement placement = _placements[element];
            float anchorX = Third(rect.CenterX, screenWidth);
            float anchorY = Third(rect.CenterY, screenHeight);
            float ownX = rect.X + (anchorX * rect.Width);
            float ownY = rect.Y + (anchorY * rect.Height);
            float scale = Math.Max(0.01f, pixelScale);

            placement.Placed = true;
            placement.Docked = false;
            placement.Anchor = new UWVector2(anchorX, anchorY);
            placement.Offset = new UWVector2((ownX - (anchorX * screenWidth)) / scale, (ownY - (anchorY * screenHeight)) / scale);
        }

        /// <summary>A docked part's handle moved along its edge to this rect: its height by thirds, the
        /// part stays docked (it is not placed freely).</summary>
        public void MoveDock(int element, UWRect handle, float screenHeight, float pixelScale)
        {
            Placement placement = _placements[element];
            float anchorY = Third(handle.CenterY, screenHeight);
            float ownY = handle.Y + (anchorY * handle.Height);

            placement.Placed = false;
            placement.Docked = true;
            placement.Anchor = new UWVector2(0f, anchorY);
            placement.Offset = new UWVector2(0f, (ownY - (anchorY * screenHeight)) / Math.Max(0.01f, pixelScale));
        }

        /// <summary>Where a docked part's handle of this height lies (its bottom, screen pixels from the
        /// bottom), kept between minY and maxY; false when its handle was never moved.</summary>
        public bool TryPlaceDock(int element, float handleHeight, float screenHeight, float pixelScale, float minY, float maxY,
            out float bottom)
        {
            Placement placement = _placements[element];

            bottom = 0f;

            if (!placement.Docked || placement.Placed)
                return false;

            float anchorY = (placement.Anchor.Y * screenHeight) + (placement.Offset.Y * pixelScale);

            bottom = (float)UWRounding.HalfToEvenWhole(UWMath.Clamp(anchorY - (placement.Anchor.Y * handleHeight), minY, Math.Max(minY, maxY)));

            return true;
        }

        /// <summary>A new size: the part stays at its anchor point (where it was drawn when it had
        /// none yet) and grows away from it.</summary>
        public void SetPercent(int element, int percent, UWRect current, float screenWidth, float screenHeight, float pixelScale)
        {
            Placement placement = _placements[element];

            // A docked part whose handle was moved keeps its edge and its height.
            if (!placement.Placed && !placement.Docked)
                Move(element, current, screenWidth, screenHeight, pixelScale);

            placement.Percent = Math.Min(Math.Max(percent, MinPercent), MaxPercent);
        }

        public void Reset(int element)
        {
            _placements[element] = new Placement();
        }

        public void ResetAll()
        {
            for (int at = 0; at < _placements.Length; at++)
                _placements[at] = new Placement();
        }

        private static float Third(float at, float length)
        {
            if (at < length / 3f)
                return 0f;

            return at > length * 2f / 3f ? 1f : 0.5f;
        }

        // ------------------------------------------------- As text

        /// <summary>A layout of count parts from its text; what does not parse is left at the
        /// default.</summary>
        public static UWHudLayout Parse(string text, int count)
        {
            UWHudLayout layout = new UWHudLayout(count);

            foreach (string entry in (text ?? string.Empty).Split(';'))
            {
                string[] parts = entry.Split(':');

                if (parts.Length != 6 || !int.TryParse(parts[0], out int element) || element < 0 || element >= count)
                    continue;

                float[] values = new float[4];
                bool valid = true;

                for (int at = 0; at < 4; at++)
                    valid &= float.TryParse(parts[at + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out values[at]);

                if (!valid || !int.TryParse(parts[5], out int percent))
                    continue;

                Placement placement = layout._placements[element];

                placement.Placed = values[0] >= 0f;
                placement.Docked = values[0] < -1.5f;
                placement.Anchor = new UWVector2(UWMath.Clamp(values[0], 0f, 1f), UWMath.Clamp(values[1], 0f, 1f));
                placement.Offset = new UWVector2(values[2], values[3]);
                placement.Percent = Math.Min(Math.Max(percent, MinPercent), MaxPercent);
            }

            return layout;
        }

        public override string ToString()
        {
            StringBuilder text = new StringBuilder();

            for (int at = 0; at < _placements.Length; at++)
            {
                Placement placement = _placements[at];

                if (!placement.Placed && !placement.Docked && placement.Percent == 100)
                    continue;

                text.Append(at).Append(':')
                    .Append((placement.Placed ? placement.Anchor.X : placement.Docked ? -2f : -1f).ToString(CultureInfo.InvariantCulture)).Append(':')
                    .Append(placement.Anchor.Y.ToString(CultureInfo.InvariantCulture)).Append(':')
                    .Append(placement.Offset.X.ToString("0.##", CultureInfo.InvariantCulture)).Append(':')
                    .Append(placement.Offset.Y.ToString("0.##", CultureInfo.InvariantCulture)).Append(':')
                    .Append(placement.Percent).Append(';');
            }

            return text.ToString();
        }
    }
}
