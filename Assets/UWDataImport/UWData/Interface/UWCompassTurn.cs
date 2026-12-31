#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE COMPASS TURNING TOWARDS ITS GOAL, BOTH GAMES': adjust_compass of uw1 and uw2 ui/PANELS.C - the view's step
    /// (or a frozen one) is only the goal; the face and the needle follow it one of sixteen steps the short way on each
    /// slow update, so a quick turn or a teleport swings the needle round. The first game's classic compass
    /// (UWHudCompass) and the second game's (UWHudCompassUw2.Update) share this loop. On the game clock: held,
    /// it stands. What differs stays with the callers - the goal (the first game's frozen Void step, the second game's
    /// still world) and how the step is drawn.
    /// </summary>
    public sealed class UWCompassTurn
    {
        /// <summary>The compass's steps, a full turn.</summary>
        public const int Steps = 16;

        /// <summary>The step shown, -1 before the first update (it starts on its goal).</summary>
        public int Shown { get; private set; } = -1;

        /// <summary>The time towards the next step.</summary>
        private float _time;

        /// <summary>One update with the game clock's seconds since the last: the step shown afterwards. Steps by
        /// stepSeconds while it is not on its goal; on the goal the time starts again.</summary>
        public int Advance(int goal, float deltaSeconds, float stepSeconds)
        {
            int step = Shown < 0 ? goal : Shown;

            _time += deltaSeconds;

            if (step == goal)
                _time = 0f;

            while (step != goal && _time >= stepSeconds)
            {
                _time -= stepSeconds;

                int ahead = (goal - step + Steps) & (Steps - 1);

                step = (step + (ahead <= Steps / 2 ? 1 : -1) + Steps) & (Steps - 1);
            }

            Shown = step;

            return step;
        }
    }
}
