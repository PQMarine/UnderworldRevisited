#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The light colour of an item, derived from its own image: the average of its brightest
    /// pixels (the coloured ones, if there are enough of them), pulled up to full brightness. A
    /// campfire thus glows orange, a glowing mushroom greenish, an orb bluish - without a colour
    /// table anywhere. An almost white result means "no colour information", and the caller uses
    /// its fallback.
    ///
    /// Engine-free; UWLightColour on the Unity side
    /// turns the result into a Color.
    /// </summary>
    public sealed class UWObjectLightColour
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.ObjectLightColour).</summary>
        public UWObjectLightColour(UWGameSession session)
        {
            _session = session;
        }

        internal struct Entry
        {
            public bool Found;
            public float Red;
            public float Green;
            public float Blue;
        }

        /// <summary>The colours worked out so far, keyed by the object id only. One per session
        /// (UWGameSession.LightColours), so a new game or a loaded one
        /// starts empty.</summary>
        public sealed class Cache
        {
            internal readonly Dictionary<int, Entry> _entries = new Dictionary<int, Entry>();

            public int Count
            {
                get { return _entries.Count; }
            }

            public void Clear()
            {
                _entries.Clear();
            }
        }

        /// <summary>Forgets every colour, for a data set loaded anew (the cache is keyed by the
        /// object id only).</summary>
        public void ClearCache()
        {
            _session.LightColours.Clear();
        }

        /// <summary>Which fraction of the highest brightness still counts towards the "brightest
        /// pixels".</summary>
        private const float BrightShare = 0.75f;

        /// <summary>From which fraction of the highest brightness a coloured pixel counts - lower
        /// than for the grey ones, because a flame may be darker than its wax.</summary>
        private const float ColouredShare = 0.45f;

        private const float MinSaturation = 0.3f;

        /// <summary>If even the weakest channel is above this, the colour is practically white.</summary>
        private const float NoColourInformation = 0.85f;

        private const int MinColouredPixels = 3;

        /// <summary>The light colour of object id as channels 0 to 1; false when the image gives no
        /// colour (missing, empty, or practically white).</summary>
        public bool TryGet(int id, out float red, out float green, out float blue)
        {
            Entry entry;
            Dictionary<int, Entry> cache = _session.LightColours._entries;

            if (!cache.TryGetValue(id, out entry))
            {
                entry = Compute(id);
                cache[id] = entry;
            }

            red = entry.Red;
            green = entry.Green;
            blue = entry.Blue;

            return entry.Found;
        }

        private Entry Compute(int id)
        {
            Entry result = new Entry();

            List<UWTexture>? objects = _session.Data != null
                ? _session.Data.Textures.GetTexturesByType(UWTexture.TextureTypes.OBJECTS)
                : null;

            UWColor32[]? pixels = null;

            if (objects != null && id >= 0 && id < objects.Count)
            {
                try
                {
                    pixels = objects[id].GetUWColor32();
                }
                catch
                {
                    pixels = null;
                }
            }

            if (pixels == null || pixels.Length == 0)
                return result;

            float best = 0f;

            for (int at = 0; at < pixels.Length; at++)
            {
                if (pixels[at].A != 0)
                    best = Math.Max(best, Luminance(pixels[at]));
            }

            if (best <= 0f)
                return result;

            float red = 0f;
            float green = 0f;
            float blue = 0f;
            int taken = 0;

            // COLOURED bright pixels first. With the candle the white wax is brighter than the
            // flame, and the brightest pixels gave a bluish white instead of candlelight. If there
            // are enough saturated bright pixels, only those count.
            bool colouredOnly = CountColouredBright(pixels, best * ColouredShare) >= MinColouredPixels;

            for (int at = 0; at < pixels.Length; at++)
            {
                if (pixels[at].A == 0)
                    continue;

                if (colouredOnly)
                {
                    if (Luminance(pixels[at]) < best * ColouredShare
                        || Saturation(pixels[at]) < MinSaturation)
                        continue;
                }
                else if (Luminance(pixels[at]) < best * BrightShare)
                    continue;

                red += pixels[at].R;
                green += pixels[at].G;
                blue += pixels[at].B;
                taken++;
            }

            if (taken == 0)
                return result;

            float peak = Math.Max(1f, Math.Max(red, Math.Max(green, blue)));

            result.Red = red / peak;
            result.Green = green / peak;
            result.Blue = blue / peak;

            // An almost WHITE result says nothing about the light colour - the image then has no
            // coloured bright pixels, only white like the candle's wax.
            result.Found = Math.Min(result.Red, Math.Min(result.Green, result.Blue)) <= NoColourInformation;

            return result;
        }

        private static int CountColouredBright(UWColor32[] pixels, float threshold)
        {
            int count = 0;

            for (int at = 0; at < pixels.Length; at++)
            {
                if (pixels[at].A != 0 && Luminance(pixels[at]) >= threshold
                    && Saturation(pixels[at]) >= MinSaturation)
                    count++;
            }

            return count;
        }

        private static float Saturation(UWColor32 pixel)
        {
            int max = Math.Max(pixel.R, Math.Max(pixel.G, pixel.B));
            int min = Math.Min(pixel.R, Math.Min(pixel.G, pixel.B));

            return max <= 0 ? 0f : (float)(max - min) / max;
        }

        private static float Luminance(UWColor32 pixel)
        {
            return (pixel.R * 0.299f) + (pixel.G * 0.587f) + (pixel.B * 0.114f);
        }
    }
}
