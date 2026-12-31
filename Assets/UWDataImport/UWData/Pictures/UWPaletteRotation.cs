#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// The palette rotation the original uses to move lava and water (uw-formats.txt
    /// 3.1.4). What is animated there is not the texture but palette 0: certain
    /// colour ranges travel through the palette, and every texture that uses these indices
    /// moves along with them.
    ///
    /// Literally from the documentation:
    ///   Indices 16 to 23 - lava/fire. The first five rotate together, the
    ///   next three together. The colours travel UPWARDS, i.e. from low to
    ///   high indices.
    ///   Indices 48 to 63 - water. Four groups of four each, each group on its own. The
    ///   colours travel DOWNWARDS, from high to low indices.
    ///
    /// This class only converts indices; it knows neither Unity nor textures.
    /// </summary>
    public static class UWPaletteRotation
    {
        public const int LavaFirstIndex = 16;

        public const int LavaLastIndex = 23;

        /// <summary>First lava group: indices 16 to 20.</summary>
        public const int LavaGroupOneLength = 5;

        /// <summary>Second lava group: indices 21 to 23.</summary>
        public const int LavaGroupTwoLength = 3;

        public const int WaterFirstIndex = 48;

        public const int WaterLastIndex = 63;

        public const int WaterGroupLength = 4;

        /// <summary>After this many steps the lava is back to how it started - the
        /// least common multiple of the two group lengths 5 and 3.</summary>
        public const int LavaCycleLength = 15;

        /// <summary>All water groups are four long; after four steps the cycle is
        /// closed.</summary>
        public const int WaterCycleLength = 4;

        public static bool IsLavaIndex(UWGame game, int paletteIndex)
        {
            return FirstGame(game) && paletteIndex >= LavaFirstIndex && paletteIndex <= LavaLastIndex;
        }

        public static bool IsWaterIndex(UWGame game, int paletteIndex)
        {
            return FirstGame(game) && paletteIndex >= WaterFirstIndex && paletteIndex <= WaterLastIndex;
        }

        /// <summary>
        /// LAVA AND WATER ARE THE FIRST GAME'S: what
        /// glows and shines as lava or water (UWLookupTables.MaterialLookup, UWRemasterLights) asks these two,
        /// and nothing does in the second game (its colours 16 to 23 are no lava). WHAT ROTATES is IsUpIndex and IsDownIndex, by game.
        ///
        /// THE GAME IS PASSED: this class reads no session's
        /// game, which is not the game of the data a table is built from where no session of that data is current - the
        /// editor's level window has none (the lazy session is the first game's). Every caller names the game of the
        /// data it builds for.
        /// </summary>
        private static bool FirstGame(UWGame game) => game == UWGame.Uw1;

        // ------------------------------------------------- What rotates, by game

        /// <summary>
        /// THE SECOND GAME'S BANKS (cycle_colors, Underworld Exhumed uw2 gfx/COLCYCLE.C:49; the flam and tym runes
        /// move in the original): rotate_bank(3, 5, 1)
        /// and rotate_bank(8, 3, 1) move 3 to 7 and 8 to 10 one place up, rotate_bank(0xE0..0xEC, 4, 0) the four
        /// banks of four at 0xE0 to 0xEF one place down - the first game's shape (a five and a three going up as
        /// its lava, four fours going down as its water) at other places of the palette. It rotates whenever the
        /// time byte's bit 6 changes, every 64 ticks, the first game's four steps a second.
        /// </summary>
        public const int SecondGameUpFirstIndex = 3;

        public const int SecondGameDownFirstIndex = 0xE0;

        private static int UpFirst(UWGame game) => FirstGame(game) ? LavaFirstIndex : SecondGameUpFirstIndex;

        private static int DownFirst(UWGame game) => FirstGame(game) ? WaterFirstIndex : SecondGameDownFirstIndex;

        /// <summary>An index of the banks that travel UPWARDS: the first game's lava, the second game's 3 to 10.</summary>
        public static bool IsUpIndex(UWGame game, int paletteIndex)
        {
            int first = UpFirst(game);

            return paletteIndex >= first && paletteIndex < first + LavaGroupOneLength + LavaGroupTwoLength;
        }

        /// <summary>An index of the banks that travel DOWNWARDS: the first game's water, the second game's 0xE0 to 0xEF.</summary>
        public static bool IsDownIndex(UWGame game, int paletteIndex)
        {
            int first = DownFirst(game);

            return paletteIndex >= first && paletteIndex < first + (4 * WaterGroupLength);
        }

        public static bool IsRotatingIndex(UWGame game, int paletteIndex)
        {
            return IsUpIndex(game, paletteIndex) || IsDownIndex(game, paletteIndex);
        }

        /// <summary>
        /// Which palette index is visible at position paletteIndex in step step of the game game.
        /// Indices outside the two ranges stay unchanged.
        /// </summary>
        public static int GetSourceIndex(UWGame game, int paletteIndex, int step)
        {
            if (IsUpIndex(game, paletteIndex))
            {
                int upFirst = UpFirst(game);
                bool firstGroup = paletteIndex < upFirst + LavaGroupOneLength;

                int groupStart = firstGroup
                    ? upFirst
                    : upFirst + LavaGroupOneLength;

                int groupLength = firstGroup ? LavaGroupOneLength : LavaGroupTwoLength;

                // Upwards: the colour at this position came from further down.
                return groupStart + Wrap(paletteIndex - groupStart - step, groupLength);
            }

            if (IsDownIndex(game, paletteIndex))
            {
                int downFirst = DownFirst(game);
                int offset = paletteIndex - downFirst;
                int groupStart = downFirst + ((offset / WaterGroupLength) * WaterGroupLength);

                // Downwards: the colour at this position came from further up.
                return groupStart + Wrap(paletteIndex - groupStart + step, WaterGroupLength);
            }

            return paletteIndex;
        }

        /// <summary>
        /// How many distinct states a texture that uses these ranges has. Neither
        /// of the two ranges used means no state change (returns 1).
        /// </summary>
        public static int GetCycleLength(bool usesLava, bool usesWater)
        {
            if (usesLava && usesWater)
                return LavaCycleLength * WaterCycleLength / GreatestCommonDivisor(LavaCycleLength, WaterCycleLength);

            if (usesLava)
                return LavaCycleLength;

            if (usesWater)
                return WaterCycleLength;

            return 1;
        }

        private static int Wrap(int value, int length)
        {
            int result = value % length;

            return result < 0 ? result + length : result;
        }

        private static int GreatestCommonDivisor(int left, int right)
        {
            while (right != 0)
            {
                int temp = right;
                right = left % right;
                left = temp;
            }

            return left;
        }
    }
}
