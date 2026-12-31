using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// A STEP THAT WATCHES A FLOW of the session frame by frame: a death, a night, the way to the jail.
    /// </summary>
    internal abstract class UWSmokeFlowStep : UWSmokeStep
    {
        protected UWSmokeFlowStep(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>
        /// WHAT A FLOW DID, FRAME BY FRAME: each move of the player (level and tile) with how black the view was in that frame
        /// and which holds stood, the most black the view reached, the sequences ended.
        /// </summary>
        protected sealed class FlowWatch
        {
            public readonly List<string> Moves = new List<string>();

            public int Sequences;

            public float MostBlack;

            public int LeastHitPoints = int.MaxValue;

            public string Text => (Moves.Count == 0 ? "no move" : "moves: " + string.Join("; ", Moves)) + ", the view at most "
                + MostBlack.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " black";
        }

        /// <summary>Frames until done answers (asked every half second from the first second on), the main menu opens or the
        /// time is up: the moves, the black and the sequences ended (each the regular way).</summary>
        protected IEnumerator WatchFlow(FlowWatch watch, float seconds, Func<bool> done)
        {
            float until = Time.realtimeSinceStartup + seconds;
            float nextAsk = Time.realtimeSinceStartup + 1f;
            int level = Scene.Level != null ? Scene.LevelIndex : -1;
            UWTilePos tile = PlayerTile();

            while (Time.realtimeSinceStartup < until && !Scene.Screens.IsMainMenuOpen)
            {
                yield return null;

                watch.MostBlack = Math.Max(watch.MostBlack, ViewBlack());

                UWPlayerVitals vitals = VitalsOfPlayer();

                if (vitals != null)
                    watch.LeastHitPoints = Math.Min(watch.LeastHitPoints, vitals.CurrentHP);

                if (WorldReady())
                {
                    int now = Scene.LevelIndex;
                    UWTilePos at = PlayerTile();

                    if (now != level || at.X != tile.X || at.Y != tile.Y)
                    {
                        watch.Moves.Add("to level " + (now + 1) + " " + at.X + "/" + at.Y + " with the view "
                            + ViewBlack().ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " black, holds ["
                            + Scene.Holds.HoldsText + "]");
                        level = now;
                        tile = at;
                    }
                }

                if (Time.realtimeSinceStartup >= nextAsk)
                {
                    nextAsk += 0.5f;

                    if (EndSequence())
                        watch.Sequences++;
                    else if (done())
                        yield break;
                }
            }
        }

        /// <summary>The running game's black over the view (UWSessionBlack), the flash aside.</summary>
        protected float ViewBlack()
        {
            return Scene.Session.Black.Alpha;
        }

        /// <summary>The player stands again after a flow: no death, night or blink running, hit points above zero, no sequence.</summary>
        protected bool BackOnTheFeet()
        {
            UWPlayerVitals vitals = VitalsOfPlayer();
            bool busy = IsUw2 ? (Scene.Session.Black.IsBlinking || Scene.Session.Black.IsNight) || Scene.Session.Flow.IsDying
                : Scene.Session.Flow.IsDying;
            UWLevelTravel travel = Scene.Session.Travel;

            busy |= travel != null && (travel.IsFading || travel.HasPending);

            return !busy && WorldReady() && vitals != null && vitals.CurrentHP > 0 && (Scene.IntroPlayer == null || !Scene.IntroPlayer.IsPlaying);
        }
    }
}
