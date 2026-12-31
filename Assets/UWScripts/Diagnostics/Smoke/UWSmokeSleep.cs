using System;
using System.Collections;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE NIGHT: sleep, the second game's dream, and passing out.
    /// </summary>
    internal sealed class UWSmokeSleep : UWSmokeFlowStep
    {
        public UWSmokeSleep(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>
        /// THE DREAM PLANT'S NIGHT (the second game): sleepbits set as the plant sets them, a night on the ground. go_void's
        /// move must be made in the night's black, one black from the night into the Void, the clock held; then punt_void back
        /// to where the player lay, in its own black.
        /// </summary>
        internal IEnumerator Dream()
        {
            UWPlayerRecordUw2 file = Scene.Session.PlayerState.Record.FileUw2;

            if (file == null || Uw2.WorldView == null)
            {
                Skip("dream", "no second game's player to sleep");
                yield break;
            }

            int start = Scene.LevelIndex;
            UWLevelTravel travel = Scene.Session.Travel;

            Scene.Holds.ReleaseAll();
            file.Void.SetSleepBits(2);
            Scene.Session.Sleep.Night(false, false, false);

            if (!Scene.Session.Black.IsNight && !travel.HasPending)
            {
                file.Void.SetSleepBits(0);
                Skip("dream", "the night was refused");
                yield break;
            }

            string into = null;
            bool intoRight = false;

            yield return WatchTravel(pi => pi + 1 == UWVoidRulesUw2.VoidLevel, 15f, (ps, pb) => { into = ps; intoRight = pb; });

            if (Scene.LevelIndex + 1 != UWVoidRulesUw2.VoidLevel)
            {
                file.Void.Wake();
                Fail("dream", "the dream plant's night did not reach the Void (level " + (Scene.LevelIndex + 1) + "): " + into);
                yield break;
            }

            // The night's black, which took the move, fully done first: a request while a move's black runs is not taken.
            yield return Settled();

            // The compass stands still in the Void while the view turns, the modern one and its heading too.
            UWPlayerMovement movement = Scene.PlayerMovement;
            int still = Modern.Session != null ? Modern.Session.World.CompassStep : -1;
            int facing = Scene.Session.PlayerState.HeadingByte;
            int turned = 0;

            // One step, an eighth of the circle: eight in a row would end where they began. A second one when the player stood
            // between two eighths, where the first only turns him to the next.
            for (int turn = 0; turn < 2 && turned < 32; turn++)
            {
                yield return Until("a turn taken", () => movement == null || movement.TryEasyMovement(UWEasyMovement.CommandTurnRight), 2f);
                yield return Frames();

                turned = (Scene.Session.PlayerState.HeadingByte - facing) & 0xFF;
            }

            int afterTurn = Modern.Session != null ? Modern.Session.World.CompassStep : -2;

            // Two of the compass's sixteen steps at least, so a following compass would show another one.
            if (turned >= 32 && turned <= 224 && still == afterTurn)
                Ok("void compass", "step " + still + " before and after a turn of " + turned + " of 256");
            else
                Fail("void compass", "step " + still + " before, " + afterTurn + " after a turn of " + turned + " of 256");

            Scene.Session.World.SleepSeat.WakeFromVoid();

            string back = null;
            bool backRight = false;

            yield return WatchTravel(pi => pi == start, 5f, (ps, pb) => { back = ps; backRight = pb; });

            string way = "into the Void " + into + "; back to level " + (Scene.LevelIndex + 1) + " " + back;

            if (intoRight && backRight && Scene.LevelIndex == start)
                Ok("dream", way);
            else
                Fail("dream", "the dream's moves are not inside their own black: " + way);
        }

        /// <summary>Frames until the level answers arrived or the time is up: in which black the move was made. Right when
        /// it was inside the travel's black with the clock held, and the view, once fully black, did not show again before it.</summary>
        private IEnumerator WatchTravel(Func<int, bool> arrived, float seconds, Action<string, bool> result)
        {
            UWLevelTravel travel = Scene.Session.Travel;
            float until = Time.realtimeSinceStartup + seconds;
            bool full = false;
            int openFrames = 0;

            while (Time.realtimeSinceStartup < until)
            {
                if (arrived(Scene.LevelIndex))
                {
                    bool fading = travel.IsFading;
                    bool held = Scene.Holds.IsHeldBy(UWClockHolds.TravelHold);

                    result("made " + (fading ? "inside the travel's black" : "WITHOUT THE TRAVEL'S BLACK") + ", "
                        + (!full ? "THE VIEW NEVER FULLY BLACK" : openFrames > 0 ? "THE BLACK OPENED FOR " + openFrames + " FRAME(S) BEFORE IT" : "one black")
                        + ", the clock " + (held ? "held" : "NOT HELD"), fading && held && full && openFrames == 0);
                    yield break;
                }

                // One black up to the move: once full, the view must not show again before it (in the original after the dream
                // plant one black alone leads from the night into the Void).
                float alpha = Scene.Session.Black.Alpha;

                if (alpha >= 0.999f)
                    full = true;
                else if (full)
                    openFrames++;

                yield return null;
            }

            result("not made in " + seconds.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " s", false);
        }

        /// <summary>
        /// A NIGHT ON THE GROUND (UWSleepRules.Sleep through each game's own entry): the game clock must have moved on by the
        /// night, the world must stand afterwards. A night the rules refuse (a foe near, the hunger) is told as skipped -
        /// the dice are the session's, so the night is not the same in every run. A dream's sequence is ended.
        /// </summary>
        internal IEnumerator Sleep()
        {
            UWPlayerVitals vitals = VitalsOfPlayer();

            if (vitals == null || (IsUw2 && Uw2.WorldView == null))
            {
                Fail("sleep", "no player to sleep");
                yield break;
            }

            int clock = vitals.ClockValue;
            int hitPoints = vitals.CurrentHP;
            int creatures = Scene.Session.World.Actors.Count;

            Scene.Holds.ReleaseAll();

            bool slept = Scene.Session.Sleep.Night(false, false, false);

            Func<bool> isNight = () => (IsUw2 && Scene.Session.Black.IsNight) || (Scene.IntroPlayer != null && Scene.IntroPlayer.IsPlaying);
            float until = Time.realtimeSinceStartup + 12f;
            int sequences = 0;

            yield return UpTo(1f, isNight);

            while (Time.realtimeSinceStartup < until && isNight())
            {
                if (EndSequence())
                    sequences++;

                yield return UpTo(0.5f, () => !isNight());
            }

            yield return Settled();

            vitals = VitalsOfPlayer();

            if (!WorldReady() || vitals == null)
            {
                Fail("sleep", "no world after the night");
                yield break;
            }

            int passed = vitals.ClockValue - clock;
            string night = (passed / (float)UWDataImport.UWData.UWGameClock.UnitsPerHour).ToString("F1") + " hours of game time, hit points "
                + hitPoints + " to " + vitals.CurrentHP + ", creatures " + creatures + " to " + Scene.Session.World.Actors.Count
                + (sequences > 0 ? ", a dream's sequence ended" : "");

            if (passed >= UWDataImport.UWData.UWGameClock.UnitsPerHour)
                Ok("sleep", "a night on the ground: " + night);
            else if (!slept || passed == 0)
                Skip("sleep", "the night was refused (" + night + ")");
            else
                Fail("sleep", "slept, but the clock moved less than an hour: " + night);
        }

        /// <summary>
        /// PASSING OUT (E10-0; both games): player_sleep with how below zero (UWSessionSleep.Night passed out).
        /// The night's hours, the hit points, the moves and the black recorded as they are.
        /// </summary>
        internal IEnumerator PassOut()
        {
            UWPlayerVitals vitals = VitalsOfPlayer();

            if (!WorldReady() || vitals == null)
            {
                Skip("pass out", "no player to pass out");
                yield break;
            }

            int clock = vitals.ClockValue;
            int hitPoints = vitals.CurrentHP;

            Scene.Holds.ReleaseAll();

            bool slept = Scene.Session.Sleep.Night(true, false, false);

            FlowWatch watch = new FlowWatch();

            yield return WatchFlow(watch, 12f, BackOnTheFeet);

            vitals = VitalsOfPlayer();

            if (!WorldReady() || vitals == null)
            {
                Fail("pass out", "no world after passing out; " + watch.Text);
                yield break;
            }

            int passed = vitals.ClockValue - clock;
            string night = (passed / (float)UWDataImport.UWData.UWGameClock.UnitsPerHour).ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
                + " hours of game time, hit points " + hitPoints + " to " + vitals.CurrentHP + "; " + watch.Text;

            if (passed > 0)
                Ok("pass out", "passed out: " + night);
            else if (!slept)
                Skip("pass out", "refused (" + night + ")");
            else
                Fail("pass out", "passed out, but the clock did not move: " + night);
        }
    }
}
