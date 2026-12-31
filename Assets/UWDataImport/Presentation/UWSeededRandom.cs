#nullable enable

namespace UWDataImport.Presentation
{
    /// <summary>
    /// A SMALL FIXED RANDOM SEQUENCE (xorshift32: 13, 17, 5), the same on every run and engine, for
    /// the HUD art's texture synthesis. Each builder names its own seed; a picture is the same only as
    /// long as its draws come in the same order from the same seed - Classic Wide's bands share one
    /// sequence, so the instance is passed on, not a copy.
    ///
    /// Not the game's random source (UWSessionRandom, the rules') and not the original's (UWOriginalRandom).
    /// </summary>
    public sealed class UWSeededRandom
    {
        private uint _state;

        public UWSeededRandom(uint seed)
        {
            _state = seed;
        }

        /// <summary>The next value of the sequence.</summary>
        public uint Next()
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;

            return _state;
        }

        /// <summary>The next value below count (the remainder; count must be over 0).</summary>
        public int Below(int count)
        {
            return (int)(Next() % (uint)count);
        }
    }
}
