#nullable enable

namespace UWDataImport.UWData
{
    public class UWPalette : IPalette
    {
        public byte[] Red = new byte[256];

        public byte[] Green = new byte[256];

        public byte[] Blue = new byte[256];

        public byte[] Alpha = new byte[256];

        public UWPalette(byte[] paletteData)
        {
            for (int i = 0; i < paletteData.Length; i += 3)
            {
                byte r = paletteData[i];
                byte g = paletteData[i + 1];
                byte b = paletteData[i + 2];

                Red[i / 3] = (byte)(r << 2);
                Green[i / 3] = (byte)(g << 2);
                Blue[i / 3] = (byte)(b << 2);

                // The transparency marker is NOT "red channel == 0" (that also applies to
                // real, deliberately drawn black, e.g. the black outline of
                // item/UI icons - both had red==0 and so far became equally
                // transparent, which swallowed the outline). Confirmed by user pixel
                // inspection: the actual marker colour is an extremely dark blue
                // (HSV hue 240 degrees, saturation 100%) - with red=green=0 EVERY positive
                // blue value automatically has exactly this hue/saturation, regardless of the exact
                // blue value, so "red=0 AND green=0 AND blue>0" suffices as a test without
                // knowing the exact blue value. Real black (red=green=blue=0) stays
                // opaque.
                Alpha[i / 3] = (byte)((r == 0 && g == 0 && b != 0) ? 0u : 255u);
            }
        }

        /// <summary>
        /// The palette slot whose colour comes closest to the given one.
        ///
        /// Needed where a computed blend colour has to go back onto a palette slot
        /// - the palette renderer only has slots, no in-between colours. This is
        /// an approximation; the original blends onto what is already in the image (XFER.DAT,
        /// see UWTransparencyTables), and would land on a different slot depending on the background.
        ///
        /// The transparency marker is excluded, it is not a colour.
        /// </summary>
        public byte GetNearestIndex(byte red, byte green, byte blue)
        {
            int key = (red << 16) | (green << 8) | blue;

            if (_nearest == null)
                _nearest = new System.Collections.Generic.Dictionary<int, byte>();

            byte cached;

            if (_nearest.TryGetValue(key, out cached))
                return cached;

            int best = 0;
            int bestDistance = int.MaxValue;

            for (int at = 0; at < 256; at++)
            {
                if (Alpha[at] == 0)
                    continue;

                int redDelta = Red[at] - red;
                int greenDelta = Green[at] - green;
                int blueDelta = Blue[at] - blue;

                int distance = (redDelta * redDelta) + (greenDelta * greenDelta) + (blueDelta * blueDelta);

                if (distance >= bestDistance)
                    continue;

                bestDistance = distance;
                best = at;
            }

            _nearest[key] = (byte)best;

            return (byte)best;
        }

        private System.Collections.Generic.Dictionary<int, byte>? _nearest;

        public byte[] GetARGB(int index)
        {
            return new byte[4]
            {
                Alpha[index],
                Red[index],
                Green[index],
                Blue[index]
            };
        }

        public byte[] GetBGRA(int index)
        {
            byte[] array = new byte[4];
            array[3] = Alpha[index];
            array[2] = Red[index];
            array[1] = Green[index];
            array[0] = Blue[index];
            return array;
        }

        public byte[] GetRGB(int index)
        {
            return new byte[3]
            {
                Red[index],
                Green[index],
                Blue[index]
            };
        }

        public UWColor32 GetUWColor(int index)
        {
            return new UWColor32(Red[index], Green[index], Blue[index], Alpha[index]);
        }

        public override string ToString()
        {
            return $"R:{Red[0]} G:{Green[0]} B:{Blue[0]} A:{Alpha[0]}";
        }
    }
}
