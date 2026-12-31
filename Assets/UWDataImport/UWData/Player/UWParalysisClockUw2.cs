#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S PARALYSIS RUNNING DOWN: the frame
    /// loop takes the record's counter down by one whenever the clock's second changes (uw2 ui/INTERACT.C:111-121: the
    /// game_clock >> 8, 256 units a real second) - so 4 to 19 seconds for the tym rune. On the frame's game time
    /// (UWSessionClock.FrameTicks): nothing while the world is held - the options panel among the holds, so it needs
    /// no test of its own. The original's own second is the saved game clock's, which the easy steps move too.
    /// The session player's (UWSessionPlayer.ParalysisUw2); the player host's frame runs it through the second game's
    /// policy after the clock advanced.
    /// </summary>
    public sealed class UWParalysisClockUw2
    {
        /// <summary>The PIT ticks toward the next step down, 256 a second.</summary>
        private int _ticks;

        public void Advance(UWPlayerRecordUw2 file, int frameTicks)
        {
            int left = file.Paralysis;

            if (left <= 0)
            {
                _ticks = 0;

                return;
            }

            _ticks += frameTicks;

            while (_ticks >= UWPlayerTick.PitTicksPerSecond && left > 0)
            {
                _ticks -= UWPlayerTick.PitTicksPerSecond;
                left--;
            }

            file.SetParalysis(left);
        }
    }
}
