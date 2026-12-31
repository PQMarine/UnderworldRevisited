using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The end once (UWEndFlow) with each game's rows - what it asks of the front end's ports in order, the end marked once,
    /// the menu or, without one, the clock let go; without a port the end runs through.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The end's port that writes each call; the screens end at once.</summary>
        private sealed class RecordingEndPort : IUWEndPort
        {
            private readonly List<string> _log;

            private readonly UWProgramRun _program;

            public RecordingEndPort(List<string> log, UWProgramRun program)
            {
                _log = log;
                _program = program;
            }

            public bool HasMenu = true;

            public void ShowEndScreens(Action then)
            {
                _log.Add("screens" + (_program.ClockHolds.IsHeldBy(UWClockHolds.VictoryHold) ? " held" : ""));
                then();
            }

            public bool LeaveToMenu()
            {
                _log.Add(HasMenu ? "menu" : "no menu");

                return HasMenu;
            }
        }

        /// <summary>The cutscene's port that writes each call; a cutscene ends at once.</summary>
        private sealed class RecordingSequencePort : IUWSequencePort
        {
            private readonly List<string> _log;

            public RecordingSequencePort(List<string> log)
            {
                _log = log;
            }

            public bool CanShow { get; set; } = true;

            public void Show(int cutscene, Action ended)
            {
                _log.Add("cutscene " + cutscene.ToString("X"));
                ended();
            }

            public void Stop(int cutscene)
            {
            }
        }

        private static string RunEnd(IUWGameProfile game, bool withPorts, bool hasMenu, List<string> log, out UWGameSession session)
        {
            session = new UWGameSession(game, 1);

            if (withPorts)
            {
                session.Ports.Presentation = new LoggingPresentation(log);
                session.Ports.Sequence = new RecordingSequencePort(log);
                session.Ports.End = new RecordingEndPort(log, session.Program) { HasMenu = hasMenu };
            }

            bool ran = session.PlayEnd();

            // Without a port the cutscenes are the session's until someone ends them.
            while (session.Sequence.IsPlaying)
            {
                log.Add("plays " + session.Sequence.Cutscene.ToString("X"));
                session.Sequence.End();
            }

            string report = ran + ": " + string.Join(", ", log) + (session.Flow.IsEnding ? " (ending)" : "")
                + (session.Program.ClockHolds.IsHeldBy(UWClockHolds.VictoryHold) ? " held" : "");

            return report;
        }

        private static void CheckEndFlow()
        {
            Check.Group("The end once (UWEndFlow, IUWEndPort, UWEndRows)");

            List<string> log = new List<string>();

            Check.Str("end, UW1: the world stands, cutscene 1, the two screens, the menu; no credits, no theme",
                RunEnd(UWGameProfiles.Uw1, true, true, log, out UWGameSession session), "True: cutscene 1, screens held, menu (ending) held");

            log.Clear();
            Check.Str("end, UW1: a second end while one runs does nothing", session.PlayEnd() + " " + log.Count, "False 0");

            Check.Str("end, UW1: without a menu the clock is let go and the end ends",
                RunEnd(UWGameProfiles.Uw1, true, false, new List<string>(), out session),
                "True: cutscene 1, screens held, no menu");

            Check.Str("end, UW2: the menu's theme, cutscene 2, the two screens, the credits (10), the menu",
                RunEnd(UWGameProfiles.Uw2, true, true, new List<string>(), out session),
                "True: theme 1, cutscene 2, screens held, cutscene A, menu (ending) held");

            Check.Str("end, UW2: without a front end the two cutscenes and the game goes on",
                RunEnd(UWGameProfiles.Uw2, false, true, new List<string>(), out session), "True: plays 2, plays A");
        }
    }
}
