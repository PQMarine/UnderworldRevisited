#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE RANDOM SOURCE OF ONE SESSION (UWGameSession.Random): the one seeded generator every rule draws from - combat,
    /// loot, the creature brain (ICritterServices.Random), the motion core (IUWMotionWorld.Random), the conversation's random
    /// (UWConversationVM.IHost.Random) and everything else that rolls. It is reproducible, and not shared between the
    /// games of a process.
    ///
    /// THE GENERATOR IS THE ORIGINAL'S (UWOriginalRandom: Borland's rand, the 32-bit seed times
    /// 0x015A4E35 plus 1, 0 to 0x7FFF from its upper word; the decompilation's game has this one
    /// rand for every roll and seeds it only around the barter). The sequence of a running game is
    /// not the original's - that depends on every roll the original makes, in its order - but
    /// the generator is a few lines any port can mirror exactly, where System.Random's algorithm
    /// belongs to the .NET runtime. Ranges are taken the way the original takes them: rand() % n,
    /// which for a power of two is its rand() &amp; (n - 1).
    ///
    /// The session's seed decides the whole sequence: the game seeds a new session from the clock
    /// (as the barter reseeds from the wall time), a test or a replay passes its own (Reseed). A test
    /// may also put a scripted source in front (Use); the generator then waits underneath and
    /// continues where it was when the script is taken away again.
    /// </summary>
    public sealed class UWSessionRandom : IUWRandom
    {
        private UWOriginalRandom _generator;

        private IUWRandom? _script;

        /// <summary>The seed the generator was last started with; the generator takes its lower
        /// word, as the original's InitRNG does.</summary>
        public int Seed { get; private set; }

        /// <summary>The generator's rolls since the last seed (the session trace): a roll the scripted source answers is not
        /// one.</summary>
        public long Draws { get; private set; }

        public UWSessionRandom(int seed)
        {
            Seed = seed;
            _generator = new UWOriginalRandom(seed);
        }

        /// <summary>A seed from the clock, for a game that should not repeat the previous one.</summary>
        public static int ClockSeed()
        {
            return Environment.TickCount;
        }

        /// <summary>Starts the generator anew from seed and drops a scripted source.</summary>
        public void Reseed(int seed)
        {
            Seed = seed;
            _generator = new UWOriginalRandom(seed);
            _script = null;
            Draws = 0;
        }

        /// <summary>Draws from script until it is taken away again (null, or this generator
        /// itself, takes it away).</summary>
        public void Use(IUWRandom script)
        {
            _script = ReferenceEquals(script, this) ? null : script;
        }

        /// <summary>What the draws come from: the scripted source if there is one, else this.</summary>
        public IUWRandom Active
        {
            get { return _script ?? this; }
        }

        /// <summary>0 up to (excluding) maxExclusive: rand() % n. Every call is one roll, as it
        /// was with System.Random (a range of 0 or 1 rolls too and gives 0); a range beyond the
        /// original's 0x8000 takes a second roll for 15 more bits.</summary>
        public int Next(int maxExclusive)
        {
            if (_script != null)
                return _script.Next(maxExclusive);

            if (maxExclusive < 0)
                throw new ArgumentOutOfRangeException(nameof(maxExclusive));

            int roll = _generator.Next();

            Draws++;

            if (maxExclusive <= UWOriginalRandom.Range)
                return maxExclusive == 0 ? 0 : roll % maxExclusive;

            long wide = ((long)roll << 15) | (long)_generator.Next();

            Draws++;

            return (int)(wide % maxExclusive);
        }

        /// <summary>min up to (excluding) maxExclusive; an empty range gives min.</summary>
        public int Next(int min, int maxExclusive)
        {
            if (_script != null)
                return _script.Next(min, maxExclusive);

            if (min > maxExclusive)
                throw new ArgumentOutOfRangeException(nameof(min));

            return min + Next(maxExclusive - min);
        }

        /// <summary>
        /// The game's usual dice (rollem, Underworld Exhumed sys/UTIL.C:72 in both games): count plus
        /// count rolls of 0 to range - 1, each one draw SCALED, rand() * range / 0x8000. A range of zero
        /// or less adds nothing. The scaled draw matches the original's vectors (UW2.EXE rollem.csv); a plain
        /// rand() % range would spread the same but give another value for the same generator state.
        /// </summary>
        public int RollDice(int count, int range)
        {
            int total = count;

            if (range <= 0)
                return total;

            for (int at = 0; at < count; at++)
                total += (int)(((long)Next(UWOriginalRandom.Range) * range) / UWOriginalRandom.Range);

            return total;
        }
    }
}
