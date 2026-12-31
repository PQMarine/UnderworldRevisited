#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A READER OF THE SESSION CLOCK'S RUNNING TIME THAT LOSES NO FRAME: Take
    /// hands over the game time the clock's running frames have counted since the last Take (UWSessionClock.RunTicks,
    /// so without the easy steps, which arrive by a call of their own) - and for a clock it has not read yet, all of it.
    ///
    /// WHY NOT THE FRAME'S OWN TICKS (UWSessionClock.FrameTicks): they are right only for a reader that runs in every
    /// frame the clock is fed. The second game's vitals do not: the scene's start makes the session current and the
    /// world running in its Start, the clock is fed in that very frame, and the vitals are added by the world view,
    /// which that start adds - whether their first Update falls into that frame or the next is the engine's order of
    /// the frame. When it is the next, the frame's ticks (4 at 60 frames a second) would never reach the saved game time,
    /// the paralysis or the player tick. With this the first Take brings them along.
    ///
    /// A NEW CLOCK IS READ FROM ITS START: a session's clock begins at 0 with the session, and what it has run before
    /// the reader's first Take is game time of that session. Held frames and frames in a conversation count nothing
    /// in the clock, so they bring nothing here either.
    /// </summary>
    public sealed class UWRunTicksReader
    {
        private UWSessionClock? _clock;
        private long _taken;

        /// <summary>Of everything Take handed over: what was not the frame's own time, frames this reader was not
        /// there for. For a check or a measure; 0 for a reader that runs in every frame of its clock.</summary>
        public long CaughtUp { get; private set; }

        /// <summary>
        /// The running frames' ticks of clock since the last Take, for another clock than the last one all it has
        /// run. Never negative; null gives 0.
        /// </summary>
        public int Take(UWSessionClock clock)
        {
            if (clock == null)
                return 0;

            if (!ReferenceEquals(clock, _clock))
            {
                _clock = clock;
                _taken = 0;
            }

            long due = clock.RunTicks - _taken;

            _taken = clock.RunTicks;

            if (due <= 0)
                return 0;

            int clampedDue = (int)Math.Min(int.MaxValue, due);

            if (clampedDue > clock.FrameTicks)
                CaughtUp += clampedDue - clock.FrameTicks;

            return clampedDue;
        }
    }
}
