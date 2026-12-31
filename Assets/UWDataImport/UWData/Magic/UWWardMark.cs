#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE MARK OF A LAID RUNE OF WARDING, an aid of the modern scheme (UWUiSchemePolicy.WardRunesMarked,
    /// UWUserSettings.ShowWardRunes): trigger and trap of the spell are invisible in the original, so a player forgets where
    /// the rune lies. The mark is only drawn; no rule and no save knows of it. Only the first game has the spell: the second
    /// game's runes of flame and stasis are things one sees.
    ///
    /// Here is which object the mark belongs to and what it looks like: a ring on the floor of the rune's square, which is
    /// the ground the rune watches, in the texel size of a floor picture.
    /// </summary>
    public static class UWWardMark
    {
        /// <summary>The picture's side in texels.</summary>
        public const int Size = 32;

        /// <summary>The mark's side as a part of the square's.</summary>
        public const float PartOfTile = 0.875f;

        private const float RingRadius = 14f;

        private const float RingHalfWidth = 1.1f;

        private const float InnerRadius = 10f;

        private const byte RingStrength = 255;

        private const byte InnerRingStrength = 120;

        private const byte GroundStrength = 36;

        /// <summary>The rune's strokes in the middle, a row per string from the north, each letter two texels wide and high.</summary>
        private static readonly string[] s_rune =
        {
            "..#..",
            "#.#.#",
            ".###.",
            "..#..",
            "..#.."
        };

        /// <summary>Whether the object is a rune the spell laid: its trap, for any creature. No level of the first game's
        /// data holds one.</summary>
        public static bool IsLaidRune(UWObject? obj)
        {
            return obj != null && obj.ID == UWObjectMechanics.WardTrapId && obj.Quality == UWObjectMechanics.WardTrapAnyClass;
        }

        /// <summary>How strongly each texel glows, row by row from the south.</summary>
        public static byte[] Picture()
        {
            byte[] picture = new byte[Size * Size];

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                    picture[(y * Size) + x] = Strength(x, y);
            }

            return picture;
        }

        private static byte Strength(int x, int y)
        {
            float east = x + 0.5f - (Size / 2f);
            float north = y + 0.5f - (Size / 2f);
            float radius = (float)System.Math.Sqrt((east * east) + (north * north));

            if (System.Math.Abs(radius - RingRadius) <= RingHalfWidth || IsStroke(x, y))
                return RingStrength;

            if (System.Math.Abs(radius - InnerRadius) <= 0.5f)
                return InnerRingStrength;

            return radius < RingRadius ? GroundStrength : (byte)0;
        }

        private static bool IsStroke(int x, int y)
        {
            int side = s_rune.Length * 2;
            int column = x - ((Size - side) / 2);
            int row = y - ((Size - side) / 2);

            return column >= 0 && row >= 0 && column < side && row < side
                && s_rune[s_rune.Length - 1 - (row / 2)][column / 2] == '#';
        }
    }
}
