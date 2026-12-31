using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE ONE PLACE UNITY'S TIME ENTERS THE GAME'S RULES: as every frame
    /// begins, before any rule loop (UWUpdateOrder.Clock), the frame's real time is handed to the session's clock
    /// (UWSessionClock.BeginFrame), together with whether the game clock is held (UWClockHolds - a menu, the map, a death)
    /// and whether a conversation is open. The clock makes whole PIT ticks of it and decides the frame's game time; the
    /// creatures' clock, the scheduler and every other rule read it there.
    ///
    /// THE REAL TIME, not the scaled one: a hold sets Unity's time scale to 0 for what is drawn on it, but the rules do not
    /// learn of a hold through a frame time of 0 - the clock is told. (The engine's scaled time is also clamped to
    /// a third of a second a frame; the game clock's own cap is a quarter, so that never shows.)
    ///
    /// One object for the whole run, made by the program's start before the first scene loads (UWProgramStart) and kept across
    /// the scene's reloads; it feeds whatever session is the current one.
    ///
    /// The frame's input goes to the session (UWGameSession.BeginFrame with a UWFrameInput).
    /// </summary>
    [DefaultExecutionOrder(UWUpdateOrder.Clock)]
    public sealed class UWSessionClockFeed : UWSceneBehaviour
    {
        /// <summary>The combat log's switch from the settings, before the first scene and as every frame
        /// begins, so a load already records its marker; a test run may keep it on (UWRunScript.KeepsCombatLog).</summary>
        public static void CombatLogSwitch(UWProgramRun run, UWUserSettings settings)
        {
            run.CombatLogOn = run.Script.KeepsCombatLog || settings.CombatLog;
        }

        private void Update()
        {
            Scene.Program.MarkStage("UWSessionClockFeed.Update");
            CombatLogSwitch(Scene.Program, Settings);

            UWGameSession session = Scene.Session;

            if (session == null)
                return;

            // The frame's own real time, or a test run's fixed one.
            float seconds = Scene.Program.Script.FrameSeconds > 0f ? Scene.Program.Script.FrameSeconds : Time.unscaledDeltaTime;

            session.BeginFrame(new UWFrameInput(seconds, Scene.Holds.IsHeld,
                Scene.Holds.IsTalking, Input.Pointer.HasMouse && Input.Pointer.AnyHeld));

            // The program's timer, which outlives the session: the same real ticks.
            Scene.Program.TimerTicks += session.Clock.FrameRawTicks;

            CombatLogTick(session.Clock.FrameRawTicks);
        }

        /// <summary>The combat log's working file is written every this many seconds of real time (IN
        /// INTERVALS: not at every line, to spare the disk; a crash loses at most this much).</summary>
        public const int CombatLogIntervalSeconds = 120;

        /// <summary>The folder of the combat log's working files beside settings.json.</summary>
        public const string CombatLogFolderName = "CombatLogs";

        private long _combatLogTicks;

        /// <summary>Real time towards the next write of the combat log's working file, the frame's real ticks (the session
        /// clock's Raw, 256 a second); with the option off nothing counts. A write with no new line touches no file
        /// (UWCombatLog.AppendTo).</summary>
        private void CombatLogTick(int rawTicks)
        {
            // The working files' folder beside settings.json, named here on the main thread (the user folder asks Unity).
            if (Scene.Program.CombatLogFolder == null)
                Scene.Program.CombatLogFolder = System.IO.Path.Combine(Scene.UserFolder.Path, CombatLogFolderName);

            if (!Scene.Program.CombatLogOn)
            {
                _combatLogTicks = 0;

                return;
            }

            _combatLogTicks += rawTicks;

            if (_combatLogTicks < (long)CombatLogIntervalSeconds * UWPlayerTick.PitTicksPerSecond)
                return;

            _combatLogTicks = 0;
            Scene.Session?.CombatLog.FlushWorkingFile();
        }

        /// <summary>On quitting the combat log's last lines go into the working file at once.</summary>
        private void OnApplicationQuit()
        {
            Scene.Session?.CombatLog.FlushWorkingFile();
        }
    }
}
