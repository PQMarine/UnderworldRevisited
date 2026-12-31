#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PLAYER TICK'S COUNT: the session clock's PIT ticks go in, whole
    /// player ticks come out, and the rest stays for the next call. UWTickClock's pattern in whole ticks.
    ///
    /// WHAT IS COUNTED is the caller's choice. Both games hand in the frame's game time
    /// (UWSessionClock.FrameTicks: a frame's ticks capped at 0x40, none while the game is held or a conversation is open).
    ///
    /// THE ORIGINALS COUNT OTHERWISE, and both are kept as they are here:
    ///   - The first game adds the raw timer's whole seconds since its last call (PlayerUpdateTick, see UWPlayerTick), so
    ///     the time of a conversation or a menu, where the main loop stands, arrives in one lump afterwards and brings
    ///     one tick at once. A candidate, to be verified apart.
    ///   - The second game counts the seconds of the saved game clock (display_scr, uw2 ui/INTERACT.C:111-121), which
    ///     also moves with every easy step and with the sleep.
    /// </summary>
    public sealed class UWPlayerTickCounter
    {
        /// <summary>PIT ticks per player tick. Zero or less never ticks.</summary>
        public int IntervalTicks { get; }

        /// <summary>The PIT ticks collected toward the next player tick, 0 to IntervalTicks.</summary>
        public int Collected { get; private set; }

        /// <summary>Every PIT tick handed in so far (Advance; not the preload) - for a check against the clock.</summary>
        public long Fed { get; private set; }

        public UWPlayerTickCounter(int intervalTicks)
        {
            IntervalTicks = intervalTicks;
        }

        /// <summary>Adds ticks and returns how many whole player ticks that completes (usually 0 or 1).</summary>
        public int Advance(int ticks)
        {
            if (IntervalTicks <= 0 || ticks <= 0)
                return 0;

            Fed += ticks;

            long collected = (long)Collected + ticks;
            int playerTicks = (int)(collected / IntervalTicks);

            Collected = (int)(collected % IntervalTicks);

            return playerTicks;
        }

        /// <summary>
        /// Starts with ticks already collected, at most one interval - so the next Advance brings at most one player tick
        /// at once. The first game's start of a scene: the time since the last tick counts on (UWProgramRun.TimerTicks
        /// and LastPlayerTickTimer).
        /// </summary>
        public void Preload(long ticks)
        {
            Collected = (int)Math.Max(0L, Math.Min(ticks, (long)Math.Max(0, IntervalTicks)));
        }
    }
}
