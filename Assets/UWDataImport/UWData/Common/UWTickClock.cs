#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// A regular tick driven by elapsed time.
    ///
    /// THE CLOCK IS Advance(elapsedSeconds), not "seconds since start": the
    /// host tells how much time has passed, the tick counts how many whole intervals that
    /// completes and keeps the rest. In the game Unity hands over the real frame time, a test
    /// driver always the same slice, which makes a run repeatable without the rules knowing.
    ///
    /// The remainder is kept: a 20-second tick reached after 20.3 seconds starts the
    /// next one at 0.3, so over a long session the ticks do not drift later.
    /// </summary>
    public sealed class UWTickClock
    {
        private double _accumulated;

        /// <summary>Seconds per tick. Zero or less never ticks.</summary>
        public float IntervalSeconds;

        public UWTickClock(float intervalSeconds)
        {
            IntervalSeconds = intervalSeconds;
        }

        /// <summary>Time collected towards the next tick.</summary>
        public double AccumulatedSeconds
        {
            get { return _accumulated; }
        }

        /// <summary>Adds elapsed time and returns how many whole ticks it completed (usually 0 or
        /// 1; more after a long pause of the host).</summary>
        public int Advance(float elapsedSeconds)
        {
            if (IntervalSeconds <= 0f || elapsedSeconds <= 0f)
                return 0;

            _accumulated += elapsedSeconds;

            int ticks = UWRounding.Floor(_accumulated / IntervalSeconds);

            _accumulated -= ticks * (double)IntervalSeconds;

            return ticks;
        }

        /// <summary>Starts with this much time already collected (at most one interval, so the
        /// first Advance gives at most one tick at once).</summary>
        public void Preload(double seconds)
        {
            _accumulated = System.Math.Max(0d, System.Math.Min(seconds, IntervalSeconds));
        }

        /// <summary>Starts counting from zero again.</summary>
        public void Reset()
        {
            _accumulated = 0d;
        }
    }
}
