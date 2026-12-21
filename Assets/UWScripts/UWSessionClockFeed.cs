using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// THE ONE PLACE UNITY'S TIME ENTERS THE GAME'S RULES (cleanup plan 2, phase E step E1a, 2026-12-04): as every frame
/// begins, before any rule loop (UWUpdateOrder.Clock), the frame's real time is handed to the session's clock
/// (UWSessionClock.BeginFrame), together with whether the game clock is held (UWGameClock - a menu, the map, a death)
/// and whether a conversation is open. The clock makes whole PIT ticks of it and decides the frame's game time; the
/// creatures' clock, the scheduler and, step by step in phase E, every other rule read it there.
///
/// THE REAL TIME, not the scaled one: a hold sets Unity's time scale to 0 for what is drawn on it, but the rules no
/// longer learn of a hold through a frame time of 0 - the clock is told. (The engine's scaled time is also clamped to
/// a third of a second a frame; the game clock's own cap is a quarter, so that never showed.)
///
/// One object for the whole run, made before the first scene loads and kept across the scene's reloads; it feeds
/// whatever session is the current one.
///
/// SINCE STEP E4-0 (2026-12-06) the frame's input goes to the session (UWGameSession.BeginFrame with a UWFrameInput)
/// and the gates come from the tick's host (UWEngineTickHost), both put in place here with the stage hook, which
/// forwards each stage's name to UWFrameOrder. Nothing moved: the same call at the same slot.
/// </summary>
[DefaultExecutionOrder(UWUpdateOrder.Clock)]
public sealed class UWSessionClockFeed : MonoBehaviour
{
    private static UWSessionClockFeed msInstance;

    /// <summary>A fixed real time for every frame (the session trace, phase E step E4b-0: the same run frame by frame); 0
    /// takes the frame's own.</summary>
    public static float FixedFrameSeconds;

    /// <summary>The frame's real time as the blacks and flashes over the view count it: the fixed one in the session trace
    /// (E10-0: the second game's death blink took one frame more or less from run to run on the frame's own), else the
    /// frame's unscaled time.</summary>
    public static float ViewFrameSeconds => FixedFrameSeconds > 0f ? FixedFrameSeconds : Time.unscaledDeltaTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void fCreate()
    {
        if (msInstance != null)
            return;

        GameObject lOHost = new GameObject("UWSessionClockFeed");

        DontDestroyOnLoad(lOHost);
        msInstance = lOHost.AddComponent<UWSessionClockFeed>();
        lOHost.AddComponent<UWGameTickDriver>();

        UWProgramRun.Current.TickHost = UWEngineTickHost.Instance;
        UWProgramRun.Current.BlackPresentation = UWViewBlack.Presentation;
        UWProgramRun.Current.StageMarked = UWFrameOrder.Mark;
        fCombatLogSwitch();
    }

    /// <summary>The combat log's switch from the settings (Todo 11.11, step L2), before the first scene and as every frame
    /// begins, so a load already records its marker; the smoke run's force keeps it on.</summary>
    private static void fCombatLogSwitch()
    {
        UWProgramRun lORun = UWProgramRun.Current;

        lORun.CombatLogOn = lORun.CombatLogForced || UWUserSettings.CombatLog;
    }

    private void Update()
    {
        UWGameSession.MarkStage("UWSessionClockFeed.Update");
        fCombatLogSwitch();

        UWGameSession lOSession = UWGameSession.Current;

        if (lOSession == null)
            return;

        lOSession.BeginFrame(new UWFrameInput(FixedFrameSeconds > 0f ? FixedFrameSeconds : Time.unscaledDeltaTime, UWClockHolds.IsHeld,
            UWClockHolds.IsTalking, UWPointer.HasMouse && UWPointer.AnyHeld));

        // The program's timer, which outlives the session (step E1b): the same real ticks.
        UWProgramRun.Current.TimerTicks += lOSession.Clock.FrameRawTicks;

        fCombatLogTick(lOSession.Clock.FrameRawTicks);
    }

    /// <summary>The combat log's working file is written every this many seconds of real time (Todo 11.11, IN
    /// INTERVALS: not at every line, to spare the disk; a crash loses at most this much).</summary>
    public const int CombatLogIntervalSeconds = 120;

    /// <summary>The folder of the combat log's working files beside settings.json.</summary>
    public const string CombatLogFolderName = "CombatLogs";

    private long mlCombatLogTicks;

    /// <summary>Real time towards the next write of the combat log's working file, the frame's real ticks (the session
    /// clock's Raw, 256 a second); with the option off nothing counts. A write with no new line touches no file
    /// (UWCombatLog.AppendTo).</summary>
    private void fCombatLogTick(int piRawTicks)
    {
        // The working files' folder beside settings.json, named here on the main thread (the user folder asks Unity).
        if (UWProgramRun.Current.CombatLogFolder == null)
            UWProgramRun.Current.CombatLogFolder = System.IO.Path.Combine(UWUserFolder.Path, CombatLogFolderName);

        if (!UWCombatLog.IsOn)
        {
            mlCombatLogTicks = 0;

            return;
        }

        mlCombatLogTicks += piRawTicks;

        if (mlCombatLogTicks < (long)CombatLogIntervalSeconds * UWPlayerTick.PitTicksPerSecond)
            return;

        mlCombatLogTicks = 0;
        UWCombatLog.FlushWorkingFile(UWGameSession.Current);
    }

    /// <summary>On quitting the combat log's last lines go into the working file at once (Todo 11.11).</summary>
    private void OnApplicationQuit()
    {
        UWCombatLog.FlushWorkingFile(UWGameSession.Current);
    }
}
