using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The scripted random sources (IUWRandom) the checks hand to UWRandom.Use or to a rule:
    /// each answers in its own way, which is why they stay apart.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>A random source stuck at one end: every roll the lowest value, or every roll
        /// the highest - for testing the bounds of a roll without waiting for them.</summary>
        private sealed class FixedRandomSource : IUWRandom
        {
            private readonly bool _highest;

            public FixedRandomSource(bool highest)
            {
                _highest = highest;
            }

            public int Next(int maxExclusive)
            {
                return _highest ? Math.Max(0, maxExclusive - 1) : 0;
            }

            public int Next(int min, int maxExclusive)
            {
                return _highest ? Math.Max(min, maxExclusive - 1) : min;
            }
        }

        /// <summary>A scripted source: the values in order, then the highest of each range; every
        /// range asked for is noted.</summary>
        private sealed class ScriptedAreaRandom : IUWRandom
        {
            private readonly Queue<int> _values;

            public readonly List<int> Ranges = new List<int>();

            public ScriptedAreaRandom(params int[] values)
            {
                _values = new Queue<int>(values);
            }

            public int Next(int maxExclusive)
            {
                Ranges.Add(maxExclusive);

                return _values.Count > 0 ? _values.Dequeue() : System.Math.Max(0, maxExclusive - 1);
            }

            public int Next(int min, int maxExclusive)
            {
                return min + Next(maxExclusive - min);
            }
        }

        /// <summary>A generator that counts its draws.</summary>
        private sealed class CountingRandomSource : IUWRandom
        {
            public int Draws;

            public int Next(int maxExclusive)
            {
                Draws++;

                return 0;
            }

            public int Next(int min, int maxExclusive)
            {
                Draws++;

                return min;
            }
        }

        /// <summary>Answers the given values in turn and remembers each range asked for.</summary>
        private sealed class RecordingRandom : IUWRandom
        {
            private readonly Queue<int> _values;

            public readonly List<string> Ranges = new List<string>();

            public RecordingRandom(params int[] values)
            {
                _values = new Queue<int>(values);
            }

            public int Next(int maxExclusive)
            {
                Ranges.Add(maxExclusive.ToString());

                return _values.Count > 0 ? _values.Dequeue() % Math.Max(1, maxExclusive) : 0;
            }

            public int Next(int min, int maxExclusive)
            {
                Ranges.Add(min + ".." + maxExclusive);

                return _values.Count > 0 ? min + (_values.Dequeue() % Math.Max(1, maxExclusive - min)) : min;
            }
        }

        /// <summary>A scripted source that always answers the same value (modulo the range).</summary>
        private sealed class ConstantRandom : IUWRandom
        {
            private readonly int _value;

            public ConstantRandom(int value)
            {
                _value = value;
            }

            public int Next(int maxExclusive) => maxExclusive <= 0 ? 0 : _value % maxExclusive;

            public int Next(int min, int maxExclusive) => min + Next(maxExclusive - min);
        }
    }
}
