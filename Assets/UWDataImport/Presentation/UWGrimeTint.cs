#nullable enable

using System;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// THE COLOUR OF THE PALETTE RENDERER'S GRIME: for every palette index the palette's own colour nearest to that colour
    /// mixed towards a dirt tone - so a grimy pixel stays a colour of the palette, and the shading by levels still
    /// applies on top. The shader dithers between a pixel's own index and this one by how much
    /// grime lies there (UWPaletteEffects.hlsl).
    ///
    /// Candidates are the palette's ordinary colours: not 0 (transparent in the sprites), not the
    /// rotating water and lava ranges (they would make the dirt flow), not the top sixteen (the
    /// translucency markers and the interface's fixed colours).
    /// </summary>
    public static class UWGrimeTint
    {
        public enum ToneEnum
        {
            /// <summary>No colour: the grime only darkens.</summary>
            None = 0,

            Dirt = 1,

            Moss = 2,

            Soot = 3
        }

        public const int ToneCount = 4;

        public const int PaletteSize = 256;

        /// <summary>How far a colour moves towards the tone before the nearest palette colour is
        /// looked for.</summary>
        public const float Mix = 0.45f;

        private const int LastCandidate = 239;

        /// <summary>The tones in RGB.</summary>
        public static void GetTone(ToneEnum tone, out int r, out int g, out int b)
        {
            switch (tone)
            {
                case ToneEnum.Dirt: r = 92; g = 64; b = 34; return;
                case ToneEnum.Moss: r = 52; g = 78; b = 30; return;
                case ToneEnum.Soot: r = 22; g = 20; b = 18; return;
                default: r = 0; g = 0; b = 0; return;
            }
        }

        /// <summary>The table for one tone: index to the grimy index (None: every index itself); the rotating banks of the
        /// game game keep their index.</summary>
        public static byte[] Build(UWPalette palette, UWGame game, ToneEnum tone)
        {
            byte[] table = new byte[PaletteSize];

            for (int index = 0; index < PaletteSize; index++)
                table[index] = (byte)index;

            if (palette == null || tone == ToneEnum.None)
                return table;

            GetTone(tone, out int toneR, out int toneG, out int toneB);

            for (int index = 1; index <= LastCandidate; index++)
            {
                if (UWPaletteRotation.IsRotatingIndex(game, index))
                    continue;

                UWColor32 colour = palette.GetUWColor(index);
                float r = colour.R + ((toneR - colour.R) * Mix);
                float g = colour.G + ((toneG - colour.G) * Mix);
                float b = colour.B + ((toneB - colour.B) * Mix);

                table[index] = (byte)Nearest(palette, game, r, g, b, index);
            }

            return table;
        }

        /// <summary>The candidate colour nearest to the given one, weighted as the eye weighs
        /// the channels; fallback when none is nearer than it.</summary>
        private static int Nearest(UWPalette palette, UWGame game, float r, float g, float b, int fallback)
        {
            int best = fallback;
            float bestDistance = float.MaxValue;

            for (int at = 1; at <= LastCandidate; at++)
            {
                if (UWPaletteRotation.IsRotatingIndex(game, at))
                    continue;

                UWColor32 colour = palette.GetUWColor(at);
                float deltaR = colour.R - r;
                float deltaG = colour.G - g;
                float deltaB = colour.B - b;
                float distance = (0.30f * deltaR * deltaR) + (0.59f * deltaG * deltaG) + (0.11f * deltaB * deltaB);

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = at;
                }
            }

            return best;
        }
    }
}
