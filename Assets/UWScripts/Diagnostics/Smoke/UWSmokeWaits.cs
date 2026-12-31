using System;
using System.Collections;
using UnityEngine;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// HOW THE SMOKE RUN WAITS: a step waits for what it needs, with a limit, and goes on as soon as it is there. When the limit
    /// runs out the report says what was waited for (LATE) and the step judges what it finds. A fixed time stands only where the
    /// time itself is looked at: that something does NOT happen in it, or how long an input is held.
    /// </summary>
    internal sealed class UWSmokeWaits
    {
        private readonly UWSmokeRun _run;

        public UWSmokeWaits(UWSmokeRun run)
        {
            _run = run;
        }

        /// <summary>What the run waits for now, null when it does not wait: told when the run ends in the middle of it.</summary>
        public string What { get; private set; }

        /// <summary>Until a condition holds, asked once a frame and never again once it held (it may be an act, a step taken); the
        /// report says so when it does not in time.</summary>
        public IEnumerator Until(string what, Func<bool> holds, float seconds)
        {
            What = what;

            float until = Time.realtimeSinceStartup + seconds;

            while (!holds())
            {
                if (Time.realtimeSinceStartup >= until)
                {
                    _run.Report.Late(_run.StepName, what, seconds);

                    break;
                }

                yield return null;
            }

            What = null;
        }

        /// <summary>Until a condition holds, at most so long: for what may as well not come.</summary>
        public IEnumerator UpTo(float seconds, Func<bool> holds)
        {
            float until = Time.realtimeSinceStartup + seconds;

            while (!holds() && Time.realtimeSinceStartup < until)
                yield return null;
        }

        /// <summary>Some frames: what was done now shows in the next ones.</summary>
        public IEnumerator Frames(int count)
        {
            for (int frame = 0; frame < count; frame++)
                yield return null;
        }

        /// <summary>A fixed time, with what it is for.</summary>
        public IEnumerator Stay(float seconds, string why)
        {
            What = why;

            yield return new WaitForSecondsRealtime(seconds);

            What = null;
        }
    }
}
