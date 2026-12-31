#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE GENERATOR OF UW.EXE: RNG_seg005_DE7 is Borland's rand - the 32-bit
    /// seed times 0x015A4E35 plus 1, the result its upper word masked to 0 to 0x7FFF - and
    /// InitRNG_seg005_10B2_DD6 sets the seed's lower word and clears the upper one. Only for the
    /// places that seed it with a known value and then roll right away: the barter seeds with the
    /// partner's and each item's object number, so those rolls come out as in the original.
    /// </summary>
    public sealed class UWOriginalRandom
    {
        /// <summary>The largest result plus one - the original divides by it for a fraction.</summary>
        public const int Range = 0x8000;

        private uint _seed;

        /// <summary>InitRNG: the seed as a 16-bit word.</summary>
        public UWOriginalRandom(int seed)
        {
            _seed = (ushort)seed;
        }

        /// <summary>A generator at a whole 32-bit state - for replaying a recorded call of the
        /// original (UE's UW2.EXE vectors give the state before and after each, UW2 plan phase 1
        /// step 6).</summary>
        public static UWOriginalRandom FromState(uint state)
        {
            return new UWOriginalRandom(0) { _seed = state };
        }

        /// <summary>The whole 32-bit state.</summary>
        public uint State => _seed;

        /// <summary>RNG: 0 to 0x7FFF.</summary>
        public int Next()
        {
            _seed = unchecked((_seed * 0x015A4E35u) + 1u);

            return (int)((_seed >> 16) & 0x7FFF);
        }

        /// <summary>
        /// The barter's noise (ovr095_17B9, see UWConversationTrade.RandomOffset): the value
        /// moved by a percentage between lower and upper, the fraction RNG * (upper - lower) /
        /// 0x8000 in 32 bits; the product with the value is cut to 16 bits (CWD after the IMUL)
        /// before it is divided by 100 towards zero.
        /// </summary>
        public int Noise(int value, int lower, int upper)
        {
            int percent = (short)(lower + (int)(((long)Next() * (upper - lower)) / Range));

            return (short)(value + ((short)(value * percent) / 100));
        }
    }
}
