using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Cleanup plan 2 phase E2 step E10e (2026-12-12): the end once (UWEndFlow) with each game's rows - what it asks of the
    /// scene in order, the end marked once, the menu or, without one, the clock let go.
    /// </summary>
    public static partial class SelfChecks
    {
        /// <summary>An end's seat that writes each call; the cutscenes and the screens end at once.</summary>
        private sealed class RecordingEndSeat : IUWEndSeat
        {
            public readonly List<string> Calls = new List<string>();

            public bool HasMenu = true;

            public void Log(string psLine) => Calls.Add("log");

            public void HoldClock() => Calls.Add("hold");

            public void ReleaseClock() => Calls.Add("release");

            public void MenuTheme() => Calls.Add("theme");

            public void PlayCutscene(int piCutscene, Action pOThen)
            {
                Calls.Add("cutscene " + piCutscene);
                pOThen();
            }

            public void PlayScreens(Action pOThen)
            {
                Calls.Add("screens");
                pOThen();
            }

            public bool LeaveToMenu()
            {
                Calls.Add(HasMenu ? "menu" : "no menu");

                return HasMenu;
            }
        }

        private static string fRunEnd(IUWGameProfile pIGame, RecordingEndSeat pOSeat, out UWGameSession pOSession)
        {
            pOSession = new UWGameSession(pIGame, 1);

            bool lbRan = new UWEndFlow(pOSession, pIGame.End, pOSeat).Run();

            return lbRan + ": " + string.Join(", ", pOSeat.Calls) + (pOSession.Flow.IsEnding ? " (ending)" : "");
        }

        private static void fCheckEndFlow()
        {
            Check.Group("The end once (UWEndFlow, IUWEndSeat, UWEndRows - cleanup plan 2 E10e)");

            RecordingEndSeat lOSeat = new RecordingEndSeat();

            Check.Str("end, UW1: the world stands, cutscene 1, the two screens, the menu; no credits, no theme",
                fRunEnd(UWGameProfiles.Uw1, lOSeat, out UWGameSession lOSession), "True: log, hold, cutscene 1, screens, menu (ending)");

            lOSeat.Calls.Clear();
            Check.Str("end, UW1: a second end while one runs does nothing",
                new UWEndFlow(lOSession, UWGameProfiles.Uw1.End, lOSeat).Run() + " " + lOSeat.Calls.Count, "False 0");

            Check.Str("end, UW1: without a menu the clock is let go and the end ends",
                fRunEnd(UWGameProfiles.Uw1, new RecordingEndSeat { HasMenu = false }, out lOSession),
                "True: log, hold, cutscene 1, screens, no menu, release");

            Check.Str("end, UW2: the menu's theme, cutscene 2, the two screens, the credits (10), the menu",
                fRunEnd(UWGameProfiles.Uw2, new RecordingEndSeat(), out lOSession),
                "True: log, hold, theme, cutscene 2, screens, cutscene 10, menu (ending)");
        }
    }
}
