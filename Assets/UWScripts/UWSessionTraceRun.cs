using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UWDataImport.UWData;

/// <summary>
/// THE SESSION TRACE (cleanup plan 2, phase E step E4b-0, 2026-12-07; the trace E0 (d) planned for E12, brought forward per
/// user so that every move of E4b onto the original's pass is recorded before and after): started with
///
///   UR.exe -trace uw1|uw2 -smoke-save &lt;a save folder&gt; [-trace-report &lt;file&gt;]
///
/// the game loads a copy of the save (as the smoke run does, never the player's slots) and plays a scripted minute FRAME BY
/// FRAME: every frame is the same sixtieth of a second (Time.captureDeltaTime and UWSessionClockFeed.FixedFrameSeconds),
/// every session made in the run takes a fixed seed (UWSessionRandom.FixedSeed), the motion is Original with 16 ticks a step,
/// and the player's input is a script (UWPlayerMovement.ScriptedInput). The minute: ten seconds standing while the
/// creatures act, fifteen walking and turning with a jump, five of easy steps and turns, a level change down and ten
/// seconds there, the way back, a save into the scratch slot, a blow into the air (since 2026-12-09, cleanup plan 2 E5-0: the
/// weapon drawn, the attack button held two seconds through UWAttackFrameScript, let go, the weapon put away), and the
/// rest standing. SINCE E10-0 (2026-12-12, decision D58) half a minute more after it, so the first minute keeps its lines:
/// a night on the ground at 60 s, the first game's silver tree planted at 74 s, a death by a trap's damage at 75 s (the
/// first game back at the tree, the second at the gem), every sequence ended after a second of playing. Every second a line: the clocks, the
/// generator's rolls, the player's level, place, heading and vitals, the creatures (each one's record: id, place, height,
/// heading, hit points, goal, target, attitude), the experience and the player's record (since 2026-12-07, a candidate of E4b-6),
/// and a hash of all of it; after the save the hash of its PLAYER.DAT and
/// LEV.ARK. The same build gives the same trace (Tools/Smoke/RunTrace.ps1 -Twice checks it); a change of the order or of a
/// rule shows from the first second it moves a roll or a place.
///
/// It writes the trace (default: trace-&lt;game&gt;.txt in the user data folder) and quits; the settings are not written.
/// SINCE 2026-12-16 it runs on the settings' defaults, only the installations and the save folder the player's
/// (UWUserSettings.UseDefaultsKeepingPlaces): the pictures followed the player's minimap zoom and last played layout. The
/// graphics too since 2026-12-17 (UWGraphicsDetail.FileIgnored): graphics.json is not read, the palette mode of a first start.
///
/// THE SCRIPT IS THE CORE'S SINCE G-f4c-1 (cleanup plan 2, D177 (a), 2026-12-20): UWTraceScript plays the minute over the
/// session - its input, its actions, its state lines; this run is its Unity part (IUWTraceScene): the start through the
/// scene, the pictures, the sounds and the lines said, the easy step's body, the second game's fight music, the help's
/// notes beside the save, and the file.
/// </summary>
public sealed class UWSessionTraceRun : MonoBehaviour, IUWTraceScene
{
    private const string Switch = "-trace";

    private const string SaveSwitch = "-smoke-save";

    private const string ReportSwitch = "-trace-report";

    /// <summary>The control scheme of the run, "original" (the default) or "modern" (T3): the pictures do not follow the
    /// scheme the player chose last, and Tools/Smoke/RunTrace.ps1 runs both, whose traces must be the same.</summary>
    private const string SchemeSwitch = "-trace-scheme";

    private bool mbModern;

    /// <summary>The real time of every frame of the run (the core script's).</summary>
    public const float FrameSeconds = UWTraceScript.FrameSeconds;

    private const int FramesPerSecond = UWTraceScript.FramesPerSecond;

    private const int Seed = UWTraceScript.Seed;

    /// <summary>The script on the core (G-f4c-1); made once the world stands.</summary>
    private UWTraceScript mOScript;

    /// <summary>Frames the world may take to come up.</summary>
    private const int ReadyFrameLimit = 6000;

    /// <summary>Frames after the world stands before the trace begins (the loader's last steps, the music).</summary>
    private const int SettleFrames = 60;

    private static bool msStarted;

    private bool mbUw2;

    private string msSource;

    private string msReport;

    private string msRoot;

    /// <summary>The lines before the script begins (a failed start); the script's own lines follow (UWTraceScript.Lines).</summary>
    private readonly List<string> mOLines = new List<string>();

    private readonly List<string> mOErrors = new List<string>();

    /// <summary>The sounds the game asked for since the last second's line (UWAudioService.Heard, T4).</summary>
    private readonly List<string> mOHeard = new List<string>();

    /// <summary>
    /// THE MESSAGES (2026-12-16): the lines the game wrote into its message list during a second, after the second's
    /// sounds ("said NN: ... | ..."). One run of the second game's modern scheme showed "You see a strange substance." in
    /// its pictures and the other did not, with the same lines; the trace now says it. Taken every frame from the running
    /// game's list (the first game's trims a line a frame), by its count of lines ever written.
    /// </summary>
    private readonly List<string> mOSaid = new List<string>();

    private UWMessageLog mOSaidLog;

    private long mlSaidSeen;

    /// <summary>
    /// THE PICTURES (fewer hand tests T3, 2026-12-16): the screen at these seconds of the trace, written beside it as
    /// &lt;report&gt;-shots\sNN.png, so that Tools/Smoke/RunTrace.ps1 can lay them over an earlier run's (-Against) and name
    /// what changed. Standing, walking, the level below, back, the blow, after the water, after the death. The window is
    /// set to ShotWidth x ShotHeight for the run (not stored, the settings are not written), so the pictures of two runs
    /// have the same size whatever window the player last had. Taken at the frame's end by a coroutine of its own: the
    /// trace's frame loop and what it reads stay where they were.
    /// </summary>
    private static readonly int[] ShotSeconds = { 5, 20, 32, 45, 53, 70, 85 };

    private const int ShotWidth = 960;

    private const int ShotHeight = 600;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void fAutoStart()
    {
        if (msStarted)
            return;

        string[] lsArgs = Environment.GetCommandLineArgs();
        string lsGame = fArgument(lsArgs, Switch);

        if (lsGame == null)
            return;

        msStarted = true;

        // The settings' defaults, only the installations and the save folder the player's (2026-12-16, per user): the
        // pictures and the rules' switches no longer follow what the player set last.
        UWUserSettings.SaveSuspended = true;
        UWUserSettings.UseDefaultsKeepingPlaces();
        UWGraphicsDetail.FileIgnored = true;

        // A music piece ends on the trace's clock after as long as it plays (UWAudioService.ScriptedPieceEnds); the clock
        // runs from the first frame on, so a piece the menu starts before the run takes its start from it too.
        UWAudioService.ScriptedPieceEnds = true;
        UWMessageLog.ScriptedNow = 0f;

        GameObject lOHost = new GameObject("UWSessionTraceRun");
        DontDestroyOnLoad(lOHost);

        UWSessionTraceRun lORun = lOHost.AddComponent<UWSessionTraceRun>();

        lORun.mbUw2 = string.Equals(lsGame, "uw2", StringComparison.OrdinalIgnoreCase);
        lORun.msSource = fArgument(lsArgs, SaveSwitch);
        lORun.mbModern = string.Equals(fArgument(lsArgs, SchemeSwitch), "modern", StringComparison.OrdinalIgnoreCase);
        lORun.msReport = fArgument(lsArgs, ReportSwitch)
            ?? Path.Combine(Application.persistentDataPath, "trace-" + (lORun.mbUw2 ? "uw2" : "uw1") + ".txt");
    }

    private static string fArgument(string[] psArgs, string psSwitch)
    {
        for (int liAt = 0; liAt + 1 < psArgs.Length; liAt++)
            if (string.Equals(psArgs[liAt], psSwitch, StringComparison.OrdinalIgnoreCase))
                return psArgs[liAt + 1];

        return null;
    }

    private void Start()
    {
        UWUserSettings.SaveSuspended = true;
        UWPlayerLook.IgnoreDevices = true;

        // THE RUN GOES ON WITHOUT THE FOCUS (2026-12-07): the scripts start the player minimized, so no key or click of
        // whoever works at the computer meanwhile reaches it (the Input System turns keyboard and mouse off without the
        // focus); the player must not pause for it. Not stored: the settings are not written while it runs.
        Application.runInBackground = true;
        Application.logMessageReceived += fOnLog;
        Time.captureDeltaTime = FrameSeconds;
        Screen.SetResolution(ShotWidth, ShotHeight, FullScreenMode.Windowed);
        UWSessionRandom.FixedSeed = Seed;
        UWSessionClockFeed.FixedFrameSeconds = FrameSeconds;
        StartCoroutine(fRun());
    }

    private void OnDestroy()
    {
        Application.logMessageReceived -= fOnLog;
    }

    private void fOnLog(string psText, string psStack, LogType peType)
    {
        if (peType != LogType.Error && peType != LogType.Exception && peType != LogType.Assert)
            return;

        if (mOErrors.Count < 30)
            mOErrors.Add(peType + ": " + psText.Split('\n')[0] + (peType == LogType.Exception ? " @ " + psStack.Split('\n')[0] : ""));
    }

    private static IEnumerator fFrames(int piFrames)
    {
        for (int liFrame = 0; liFrame < piFrames; liFrame++)
            yield return null;
    }

    private IEnumerator fRun()
    {
        IEnumerator lOSteps = fSteps();

        while (true)
        {
            bool lbMore;

            try
            {
                lbMore = lOSteps.MoveNext();
            }
            catch (Exception lOError)
            {
                fAdd("STOPPED by " + lOError.GetType().Name + ": " + lOError.Message);
                lbMore = false;
            }

            if (!lbMore)
                break;

            yield return lOSteps.Current;
        }

        UWPlayerMovement.ScriptedInput = null;
        mOScript?.End();
        fWriteAndQuit();
    }

    private IEnumerator fSteps()
    {
        yield return fFrames(30);

        // THE SCENE IS LOADED AGAIN EVERY RUN (2026-12-10, E6-0): the switch to the traced game used to reload it only when
        // the player's settings held the other game, and the run that reloaded started its creature clock 4 ticks apart
        // from the one that did not - the same build traced differently after the player had played the other game last
        // (found when the trace of E6-0, a change of the smoke run alone, differed from E5e; with the settings' game set
        // back it was the same). Now every run takes the reload, whatever game the settings hold.
        UWUserSettings.Game = mbUw2 ? "Uw2" : string.Empty;
        UWUserSettings.ControlScheme = mbModern ? (int)UWControlScheme.SchemeEnum.Modern : (int)UWControlScheme.SchemeEnum.Original;
        UWModernMinimap.ScriptedRefresh = true;
        UWAutomapView.UseRunSeed((uint)Seed);
        UWMessageLog.ScriptedNow = 0f;

        // The game's own pointer in a corner for the run (T3): it followed the system's mouse wherever it stood on the
        // desktop, and the first game's classic screen drew it into the pictures there. The traces of the runs before,
        // with the mouse anywhere, were the same: its place reaches no rule.
        UWPointer.ScriptedPosition = new Vector2(1f, 1f);
        UWGameStart.EndSession();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

        yield return fFrames(90);

        if (UnderworldRevisited.UWSettings.Game == null || (UnderworldRevisited.UWSettings.Game.Game == UWGame.Uw2) != mbUw2)
        {
            mOLines.Add("FAILED: could not switch to " + (mbUw2 ? "UW2" : "UW1"));
            yield break;
        }

        if (string.IsNullOrEmpty(msSource) || !File.Exists(Path.Combine(msSource, "LEV.ARK")))
        {
            mOLines.Add("FAILED: no save folder given or no LEV.ARK in it (" + SaveSwitch + " <folder>)");
            yield break;
        }

        // The same motion every run, whatever the player's settings say.
        UWUserSettings.MotionMode = 0;
        UWUserSettings.OriginalFrameTicks = 16;

        msRoot = Path.Combine(Application.temporaryCachePath, "trace", mbUw2 ? "uw2" : "uw1");

        if (Directory.Exists(msRoot))
            Directory.Delete(msRoot, true);

        UWSmokeRun.CopySaveFolder(msSource, Path.Combine(msRoot, "SAVE1"));

        string lsShots = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(msReport)), Path.GetFileNameWithoutExtension(msReport) + "-shots");

        if (Directory.Exists(lsShots))
            Directory.Delete(lsShots, true);

        UWGameClock.ReleaseAll();

        UWLevelLoader lOOldLoader = UWScene.LevelLoader;

        if (!UWGameStart.LoadSave(Path.Combine(msRoot, "SAVE1")))
        {
            mOLines.Add("FAILED: the save was refused");
            yield break;
        }

        int liWaited = 0;

        // The scene loads anew: the loader of the menu goes first.
        while ((UWScene.LevelLoader == lOOldLoader || !fWorldReady()) && liWaited < ReadyFrameLimit)
        {
            liWaited++;
            yield return null;
        }

        if (!fWorldReady())
        {
            mOLines.Add("FAILED: the world did not come up within " + ReadyFrameLimit + " frames");
            yield break;
        }

        yield return fFrames(SettleFrames);

        mOScript = new UWTraceScript(UWGameSession.Current, mbUw2, msRoot, this);
        fAdd("world up after " + liWaited + " frames; " + mOScript.Begin());

        UWGameClock.ReleaseAll();
        UWPlayerMovement.ScriptedInput = mOScript.Input;

        // THE SOUNDS (fewer hand tests T4, 2026-12-16): what the game asks the sound for, a line after each second that
        // heard any (fSounds) - the effects with their volume, the water, the music's pieces.
        mOHeard.Clear();
        UWAudioService.Heard = mOHeard.Add;

        for (int liFrame = 0; liFrame < mOScript.Frames; liFrame++)
        {
            UWMessageLog.ScriptedNow = (float)liFrame / FramesPerSecond;
            mOScript.BeforeFrame(liFrame);

            if (liFrame % FramesPerSecond == 0 && Array.IndexOf(ShotSeconds, liFrame / FramesPerSecond) >= 0)
                StartCoroutine(fShot(liFrame / FramesPerSecond));

            yield return null;

            fWatchSaid();
            mOScript.AfterFrame(liFrame);
        }

        UWAudioService.Heard = null;
    }

    /// <summary>The lines written since the last frame, from the running game's message list (mOSaid).</summary>
    private void fWatchSaid()
    {
        UWMessageLog lOLog = mbUw2 ? UWGameScreenUw2.Scroll : UWScene.Interaction != null ? UWScene.Interaction.Log : null;

        if (lOLog == null)
            return;

        if (lOLog != mOSaidLog)
        {
            mOSaidLog = lOLog;
            mlSaidSeen = 0;
        }

        long llNew = lOLog.SaidCount - mlSaidSeen;

        if (llNew <= 0)
            return;

        IReadOnlyList<string> lOLines = lOLog.Lines;
        int liFrom = Math.Max(0, lOLines.Count - (int)Math.Min(llNew, lOLines.Count));

        for (int liAt = liFrom; liAt < lOLines.Count; liAt++)
            mOSaid.Add(lOLines[liAt]);

        mlSaidSeen = lOLog.SaidCount;
    }

    /// <summary>The second's messages ("said NN: a | b"); nothing when none came.</summary>
    private void fSaid(int piSecond)
    {
        if (mOSaid.Count == 0)
            return;

        fAdd("said " + piSecond.ToString("D2") + ": " + string.Join(" | ", mOSaid).Replace("\n", " ").Replace("\r", ""));
        mOSaid.Clear();
    }

    /// <summary>The second's sounds in their order, a repeat counted ("e12@90 x3"); nothing when it heard none.</summary>
    private void fSounds(int piSecond)
    {
        if (mOHeard.Count == 0)
            return;

        StringBuilder lOText = new StringBuilder("sounds ").Append(piSecond.ToString("D2")).Append(':');

        for (int liAt = 0; liAt < mOHeard.Count;)
        {
            int liRun = 1;

            while (liAt + liRun < mOHeard.Count && mOHeard[liAt + liRun] == mOHeard[liAt])
                liRun++;

            lOText.Append(' ').Append(mOHeard[liAt]);

            if (liRun > 1)
                lOText.Append(" x").Append(liRun);

            liAt += liRun;
        }

        fAdd(lOText.ToString());
        mOHeard.Clear();
    }

    /// <summary>The screen at the end of this frame into &lt;report&gt;-shots\sNN.png (T3).</summary>
    private IEnumerator fShot(int piSecond)
    {
        yield return new WaitForEndOfFrame();

        Texture2D lOShot = ScreenCapture.CaptureScreenshotAsTexture();

        try
        {
            string lsFolder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(msReport)),
                Path.GetFileNameWithoutExtension(msReport) + "-shots");

            Directory.CreateDirectory(lsFolder);
            File.WriteAllBytes(Path.Combine(lsFolder, "s" + piSecond.ToString("D2") + ".png"), lOShot.EncodeToPNG());
            // Not a trace line: the trace stays comparable with the runs before the pictures.
            File.AppendAllText(Path.Combine(lsFolder, "shots.txt"), "s" + piSecond.ToString("D2") + " " + lOShot.width + "x" + lOShot.height
                + " " + (mbModern ? "modern" : "original")
                + (Application.isFocused ? "" : " (without the focus)") + "\n");
        }
        catch (Exception lOError)
        {
            mOErrors.Add("shot s" + piSecond.ToString("D2") + " not written: " + lOError.Message);
        }
        finally
        {
            Destroy(lOShot);
        }
    }

    /// <summary>A line of the run: the script's list once it is made, before it the run's own.</summary>
    private void fAdd(string psLine)
    {
        if (mOScript != null)
            mOScript.Lines.Add(psLine);
        else
            mOLines.Add(psLine);
    }

    // ------------------------------------------------- IUWTraceScene: the script's Unity part (G-f4c-1)

    /// <summary>The easy step's body at once, as UWPlayerMovement.TryEasyMovement showed it.</summary>
    void IUWTraceScene.PlayerPlaced()
    {
        UWScene.PlayerMovement?.ShowMotionNow();
    }

    bool IUWTraceScene.WorldInputBlocked => UWScene.PlayerMovement != null && UWScene.PlayerMovement.IsWorldInputBlocked;

    /// <summary>The second game's fight theme follows the drawn weapon (UWSessionControllerUw2.Choose); the first game's weapon
    /// view hears its swing itself.</summary>
    void IUWTraceScene.FightChanged(bool pbFight)
    {
        if (mbUw2)
            UWAudioService.MusicUw2?.WeaponDrawn(pbFight);
    }

    bool IUWTraceScene.SoundEnabled => UWSoundOptions.SoundEnabled;

    bool IUWTraceScene.MusicEnabled => UWSoundOptions.MusicEnabled;

    /// <summary>Our own file beside the original's (the help's notes, UWR.json), as UWSavegameWriter.SaveTo writes it.</summary>
    void IUWTraceScene.SavedTo(string psFolder)
    {
        UWHelpNotes.SaveTo(psFolder);
    }

    /// <summary>After the second's state line: its sounds and its lines said.</summary>
    void IUWTraceScene.SecondEnded(int piSecond)
    {
        fSounds(piSecond);
        fSaid(piSecond);
    }

    private bool fWorldReady()
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (lOLoader == null)
            return false;

        if (mbUw2)
            return UWGameRun.IsSecondGameWorld && UWWorldViewUw2.Current != null && UWGameScreenUw2.Current != null
                && UWVitalsUw2.IsPresent && UWSleepUw2.Current != null;

        return lOLoader.HasWorld && UWScene.Interaction != null && UWScene.Inventory != null;
    }

    private void fWriteAndQuit()
    {
        UWAudioService.Heard = null;

        StringBuilder lOText = new StringBuilder();

        lOText.Append("Underworld Revisited session trace, ").Append(mbUw2 ? "UW2" : "UW1").Append(", version ").Append(Application.version)
            .Append('\n');
        lOText.Append("Save: ").Append(msSource ?? "(none)").Append('\n');

        foreach (string lsLine in mOLines)
            lOText.Append(lsLine).Append('\n');

        if (mOScript != null)
            foreach (string lsLine in mOScript.Lines)
                lOText.Append(lsLine).Append('\n');

        if (mOErrors.Count > 0)
        {
            lOText.Append("\nErrors in the log:\n");

            foreach (string lsError in mOErrors)
                lOText.Append("  ").Append(lsError).Append('\n');
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(msReport));
            File.WriteAllText(msReport, lOText.ToString());
            File.WriteAllText(msReport + ".detail", string.Join("\n", mOScript != null ? mOScript.Detail : new List<string>()) + "\n");
        }
        catch (Exception lOError)
        {
            Debug.LogError("[Trace] The trace could not be written: " + lOError.Message);
        }

        Debug.Log("[Trace] " + msReport);

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit(mOErrors.Count == 0 ? 0 : 1);
#endif
    }
}
