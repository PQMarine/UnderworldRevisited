#nullable enable

using System;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// THE CLOUD LEATHER'S NOISE, shared by the leather
    /// (UWLeatherBuilder) and the modern parts' backs (UWBackdropArt).
    /// Value noise in floats: every value comes from its coordinates alone (Hash), so a
    /// picture that grows shows more of the same field. The window themes'
    /// grounds (UWThemeGround) have a noise of their own in whole numbers - another algorithm, kept
    /// apart so their pinned bytes stay.
    /// </summary>
    public static class UWNoise
    {
        /// <summary>The layer of the grain the clouds get on top.</summary>
        public const int GrainLayer = 99;

        /// <summary>The cloud octaves' cell sizes and weights.</summary>
        private static readonly float[] s_cloudCells = { 24f, 10f, 4f };

        private static readonly float[] s_cloudWeights = { 0.55f, 0.3f, 0.15f };

        /// <summary>A value from 0 to 1 that depends on the point and the layer alone.</summary>
        public static float Hash(int x, int y, int layer)
        {
            unchecked
            {
                uint hash = ((uint)x * 73856093u) ^ ((uint)y * 19349663u) ^ ((uint)layer * 83492791u);

                hash ^= hash >> 13;
                hash *= 0x5bd1e995u;
                hash ^= hash >> 15;

                return (hash & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>The lattice of Hash at whole coordinates, eased between them (smoothstep).</summary>
        public static float Smooth(int layer, float x, float y)
        {
            int cellX = (int)Math.Floor(x);
            int cellY = (int)Math.Floor(y);
            float easeX = SmoothStep(x - cellX);
            float easeY = SmoothStep(y - cellY);
            float top = Lerp(Hash(cellX, cellY, layer), Hash(cellX + 1, cellY, layer), easeX);
            float bottom = Lerp(Hash(cellX, cellY + 1, layer), Hash(cellX + 1, cellY + 1, layer), easeX);

            return Lerp(top, bottom, easeY);
        }

        /// <summary>The clouds at a point: the three octaves (cells 24, 10 and 4, weights 0.55, 0.3
        /// and 0.15) of Smooth, from layer layer on; about 0.2 to 0.8.</summary>
        public static float Clouds(int x, int y, int layer)
        {
            float value = 0f;

            for (int octave = 0; octave < s_cloudCells.Length; octave++)
                value += s_cloudWeights[octave] * Smooth(layer + octave, x / s_cloudCells[octave], y / s_cloudCells[octave]);

            return value;
        }

        private static float SmoothStep(float t)
        {
            return t * t * (3f - (2f * t));
        }

        /// <summary>As Unity's Mathf.Lerp: t kept to 0..1.</summary>
        private static float Lerp(float a, float b, float t)
        {
            return a + ((b - a) * UWMath.Clamp(t, 0f, 1f));
        }
    }
}
