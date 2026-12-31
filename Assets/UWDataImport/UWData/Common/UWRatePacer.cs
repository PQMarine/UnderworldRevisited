#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// SO MANY TIMES A SECOND, COUNTED OUT OF THE SESSION CLOCK'S FINE TICKS: what the original does once a pass of its
    /// main loop and the port at a fixed rate instead - the second game's make_noise and the swimming view's roll, both at
    /// the original's twenty frames a second. The fine ticks go in (UWSessionClock.FrameFineTicks, 65536 a second), whole
    /// calls come out. The count is exact for any whole rate: it gathers fine ticks times the rate, and a call is a
    /// second's worth of that.
    /// </summary>
    public sealed class UWRatePacer
    {
        /// <summary>Calls a second.</summary>
        public int PerSecond { get; }

        /// <summary>Fine ticks times the rate; a call is UWSessionClock.FineTicksPerSecond of it.</summary>
        private long _gathered;

        public UWRatePacer(int perSecond)
        {
            PerSecond = Math.Max(1, perSecond);
        }

        /// <summary>From the start: nothing gathered.</summary>
        public void Reset()
        {
            _gathered = 0;
        }

        /// <summary>
        /// The whole calls fineTicks complete, at most most; what is gathered beyond that many is dropped, so a long
        /// frame is not made up for later.
        /// </summary>
        public int Take(int fineTicks, int most)
        {
            if (fineTicks > 0)
                _gathered += (long)fineTicks * PerSecond;

            int calls = 0;

            while (_gathered >= UWSessionClock.FineTicksPerSecond && calls < most)
            {
                _gathered -= UWSessionClock.FineTicksPerSecond;
                calls++;
            }

            if (_gathered >= UWSessionClock.FineTicksPerSecond)
                _gathered = 0;

            return calls;
        }

        /// <summary>
        /// One call when it is due, at most one a frame: due at once from the start, then every interval, the time over
        /// the due moment counting towards the next. A frame longer than the interval makes the next frame's call due.
        /// </summary>
        public bool Due(int fineTicks)
        {
            if (fineTicks > 0)
                _gathered += (long)fineTicks * PerSecond;

            if (_gathered < 0)
                return false;

            _gathered -= UWSessionClock.FineTicksPerSecond;

            if (_gathered > 0)
                _gathered = 0;

            return true;
        }
    }
}
