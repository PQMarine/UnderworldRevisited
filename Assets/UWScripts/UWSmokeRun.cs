using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UWDataImport.UWData;

/// <summary>
/// THE SMOKE RUN (cleanup plan 2, phase A, per user 2026-11-28: "Gibt es eine Möglichkeit das irgendwie automatisiert machen
/// zu lassen?"): started with
///
///   UR.exe -smoke uw1|uw2 -smoke-save &lt;a save folder&gt; [-smoke-report &lt;file&gt;]
///
/// the game copies the save into a scratch root (never the player's slots), loads it and drives a fixed sequence through
/// the game's own calls - not through simulated input: walk with easy steps, cast a spell, kill the nearest creature
/// with the player's blow (death, experience), take a thing and put it down again, talk to someone and answer (the first
/// game), go to the next level and back, save into a scratch slot, load it again and compare. Every error and exception
/// in the log counts as a failure.
///
/// THE INTERFACE (2026-11-29, per user: "Erweitere noch den smoke Test um Sachen die immer wieder getestet werden müssen"):
/// in the classic scheme the panel's pages (the chain to the statistics and back, the rune bag to the runes and back,
/// each at rest), the compass reaching its goal after two turns, a yes/no question holding the clock and letting it go
/// after the answer, a look that says something, the map, the options and the help window open and closed; then the
/// modern scheme with Classic Wide's page turn, and the scheme as it was. After each the clock must stand free. The
/// second game's conversation is opened, answered and closed too (UWConversationScreenUw2.Close). Later the same day:
/// a stack split through the count prompt (its hold, a scripted answer of one), the save name typed and aborted (nothing
/// saved), and the nearest free door opened and closed from a tile beside it.
/// 2026-12-02 (decision D14 of cleanup plan 2): the pick step - rays through single pixels of the nearest creature's
/// frame, every drawn pixel must give the creature, beside its body's box too, and no empty one (fPick).
///
/// Without a save given, Tools/Smoke/RunSmoke.ps1 takes each game's fixed smoke save (SaveArchive\smoke), so the run
/// does not change with the test slots.
///
/// SCREENSHOTS (-smoke-shots &lt;folder&gt;, 2026-11-29: to look at instead of playing, and the material for the filtered
/// interface's mockup): the classic screen with the inventory page, the map, the conversation, the modern scheme and
/// Classic Wide, as &lt;game&gt;-&lt;name&gt;.png at the window's size, the pointer hidden. It writes a report (default: smoke-&lt;game&gt;.txt in the user data folder) and quits.
/// The settings are never written while it runs (UWUserSettings.SaveSuspended).
///
/// What it cannot see stays the smoke list's in the test list: whether music, sound and pictures are right.
/// </summary>
public sealed class UWSmokeRun : MonoBehaviour
{
    private const string Switch = "-smoke";

    private const string SaveSwitch = "-smoke-save";

    private const string ReportSwitch = "-smoke-report";

    private const string ShotsSwitch = "-smoke-shots";

    /// <summary>The folder for the screenshots, null for none.</summary>
    private string msShots;

    /// <summary>The whole run's limit in real seconds; after it the report says so and the game quits.</summary>
    private const float RunLimitSeconds = 240f;

    private static bool msStarted;

    private bool mbUw2;

    private string msSource;

    private string msReport;

    private string msRoot;

    private readonly List<string> mOLines = new List<string>();

    private readonly List<string> mOErrors = new List<string>();

    private int miFailures;

    /// <summary>The second game's death flow's line, one a death (UWDeathUw2.fDie); counted for the E10-0 steps.</summary>
    private const string DeathLogLine = "[Session] The player dies";

    private int miDeathsLogged;

    private float mfStartedAt;

    /// <summary>
    /// THE HELP ON ITS FIRST TAB (2026-12-14, the smoke failed after test 388.1): the help keeps the tab it was left on
    /// and reads it while the first scene loads (UWHelpWindow), and its Manual tab looks for the game's documents in the
    /// usual GOG and Steam folders (UWManual.fFolders), which the start search step counts against the start. Before the
    /// first scene the run puts the help on Stats and stops the settings' writing (as Start does again), so the
    /// player's own tab stays as it was.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void fBeforeFirstScene()
    {
        if (fArgument(Environment.GetCommandLineArgs(), Switch) == null)
            return;

        UWUserSettings.SaveSuspended = true;
        UWUserSettings.HelpTab = (int)UWHelpTabId.Stats;

        // THE OPENING ON FOR THE RUN (fewer hand tests T2, 2026-12-16; the smoke list's S1 and S4 by hand until then): the
        // step 'opening' watches the logos, the title and the main menu whatever the player chose. Not stored, as above.
        UWUserSettings.ShowOpeningSequence = true;
    }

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

        GameObject lOHost = new GameObject("UWSmokeRun");
        DontDestroyOnLoad(lOHost);

        UWSmokeRun lORun = lOHost.AddComponent<UWSmokeRun>();

        lORun.mbUw2 = string.Equals(lsGame, "uw2", StringComparison.OrdinalIgnoreCase);
        lORun.msSource = fArgument(lsArgs, SaveSwitch);
        lORun.msShots = fArgument(lsArgs, ShotsSwitch);
        lORun.msReport = fArgument(lsArgs, ReportSwitch)
            ?? Path.Combine(Application.persistentDataPath, "smoke-" + (lORun.mbUw2 ? "uw2" : "uw1") + ".txt");

        // THE COMBAT LOG ON FOR THE RUN (Todo 11.11, CHECKS): every hook runs, the fight step reads its lines; the working
        // files go beside the report, not into the player's folder.
        UWProgramRun.Current.CombatLogOn = true;
        UWProgramRun.Current.CombatLogForced = true;
        UWProgramRun.Current.CombatLogFolder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(lORun.msReport)), "CombatLogs");
    }

    /// <summary>The value after psSwitch, or null.</summary>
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
        Application.focusChanged += fOnFocus;
        mfStartedAt = Time.realtimeSinceStartup;
        StartCoroutine(fWatchOpening());
        StartCoroutine(fRun());
    }

    private void OnDestroy()
    {
        Application.logMessageReceived -= fOnLog;
        Application.focusChanged -= fOnFocus;
    }

    /// <summary>
    /// THE FOCUS AND THE KEYS (2026-12-16): one UW2 run of about six missed presses in four steps (menu load, paging talk,
    /// count, options), with nothing in the log. The report's head says how often the window's focus changed and how
    /// many presses fPress had to repeat, so the next such run says whether the focus was the cause.
    /// </summary>
    private static int msiFocusChanges;

    private static int msiPressesRepeated;

    private static void fOnFocus(bool pbFocused)
    {
        msiFocusChanges++;
    }

    private void fOnLog(string psText, string psStack, LogType peType)
    {
        if (psText != null && psText.StartsWith(DeathLogLine, StringComparison.Ordinal))
            miDeathsLogged++;

        if (peType != LogType.Error && peType != LogType.Exception && peType != LogType.Assert)
            return;

        if (mOErrors.Count < 30)
            mOErrors.Add(peType + ": " + psText.Split('\n')[0] + (peType == LogType.Exception ? " @ " + psStack.Split('\n')[0] : ""));
        else if (mOErrors.Count == 30)
            mOErrors.Add("(more errors left out)");
    }

    // ------------------------------------------------- Report

    private void fOk(string psStep, string psDetail)
    {
        mOLines.Add("OK    " + psStep + (string.IsNullOrEmpty(psDetail) ? "" : " - " + psDetail));
        Debug.Log("[Smoke] OK " + psStep + " " + psDetail);
    }

    private void fFail(string psStep, string psDetail)
    {
        miFailures++;
        mOLines.Add("FAIL  " + psStep + (string.IsNullOrEmpty(psDetail) ? "" : " - " + psDetail));
        Debug.LogWarning("[Smoke] FAIL " + psStep + " " + psDetail);
    }

    private void fSkip(string psStep, string psWhy)
    {
        mOLines.Add("SKIP  " + psStep + " - " + psWhy);
    }

    private void fWriteReportAndQuit()
    {
        StringBuilder lOText = new StringBuilder();
        int liErrors = mOErrors.Count;

        lOText.Append("Underworld Revisited smoke run, ").Append(mbUw2 ? "UW2" : "UW1").Append(", ")
            .Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append(", version ").Append(Application.version).Append('\n');
        lOText.Append("Save: ").Append(msSource ?? "(none)").Append('\n');
        lOText.Append("Focus changes: ").Append(msiFocusChanges).Append(", presses repeated: ").Append(msiPressesRepeated).Append('\n');
        lOText.Append(string.Format("Result: {0} ({1} step(s) failed, {2} error(s) in the log, {3:F0} s)\n\n",
            miFailures == 0 && liErrors == 0 ? "PASSED" : "FAILED", miFailures, liErrors, Time.realtimeSinceStartup - mfStartedAt));

        foreach (string lsLine in mOLines)
            lOText.Append(lsLine).Append('\n');

        if (liErrors > 0)
        {
            lOText.Append("\nErrors in the log:\n");

            foreach (string lsError in mOErrors)
                lOText.Append("  ").Append(lsError).Append('\n');
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(msReport));
            File.WriteAllText(msReport, lOText.ToString());
        }
        catch (Exception lOError)
        {
            Debug.LogError("[Smoke] The report could not be written: " + lOError.Message);
        }

        Debug.Log("[Smoke] Report: " + msReport);

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit(miFailures == 0 && liErrors == 0 ? 0 : 1);
#endif
    }

    // ------------------------------------------------- The run

    private bool fTimedOut => Time.realtimeSinceStartup - mfStartedAt > RunLimitSeconds;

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
                fFail("the run", "stopped by " + lOError.GetType().Name + ": " + lOError.Message);
                lbMore = false;
            }

            if (!lbMore)
                break;

            if (fTimedOut)
            {
                fFail("the run", "over its limit of " + RunLimitSeconds + " s");
                break;
            }

            yield return lOSteps.Current;
        }

        fWriteReportAndQuit();
    }

    private IEnumerator fSteps()
    {
        // 1. THE GAME: the one asked for, chosen without writing the settings.
        yield return new WaitForSecondsRealtime(0.5f);

        if (UnderworldRevisited.UWSettings.Game == null || (UnderworldRevisited.UWSettings.Game.Game == UWGame.Uw2) != mbUw2)
        {
            UWUserSettings.Game = mbUw2 ? "Uw2" : string.Empty;
            UWGameStart.EndSession();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

            // The other game's opening seen so far does not count (fWatchOpening).
            mOOpening = new OpeningWatch();

            yield return new WaitForSecondsRealtime(1.5f);
        }

        if (UnderworldRevisited.UWSettings.Game == null || (UnderworldRevisited.UWSettings.Game.Game == UWGame.Uw2) != mbUw2)
        {
            fFail("game", "could not switch to " + (mbUw2 ? "UW2" : "UW1") + " (is it installed?)");
            yield break;
        }

        fOk("game", UnderworldRevisited.UWSettings.Game.Title);
        fStartSearch();

        // 2. THE SAVE, copied into a scratch root: SAVE1 is the start, SAVE2 the run's own save.
        if (string.IsNullOrEmpty(msSource) || !File.Exists(Path.Combine(msSource, "LEV.ARK")))
        {
            fFail("save", "no save folder given or no LEV.ARK in it (" + SaveSwitch + " <folder>)");
            yield break;
        }

        msRoot = Path.Combine(Application.temporaryCachePath, "smoke", mbUw2 ? "uw2" : "uw1");

        if (Directory.Exists(msRoot))
            Directory.Delete(msRoot, true);

        CopySaveFolder(msSource, Path.Combine(msRoot, "SAVE1"));

        // 3. THE OPENING to the main menu, which lists the scratch root's saves (UWSettings.ScriptedSavegameRoot, set before
        // the menu counts its buttons), and LOAD the save from there as a player does (T2); straight when the menu fails.
        UnderworldRevisited.UWSettings.ScriptedSavegameRoot = msRoot;

        try
        {
            yield return fOpening();
            yield return fMenuLoad();
        }
        finally
        {
            UnderworldRevisited.UWSettings.ScriptedSavegameRoot = null;
        }

        if (!mbMenuLoaded)
            yield return fLoad(Path.Combine(msRoot, "SAVE1"), 1, "load");

        if (!fWorldReady())
            yield break;

        int liStartLevel = UWScene.LevelLoader.CurrentLevelIndex;
        UWTilePos lOStart = fPlayerTile();

        fOk("start", "level " + (liStartLevel + 1) + ", tile " + lOStart.X + "/" + lOStart.Y);
        fHeadingAfterLoad("heading after the load", -1);
        fActors("actors after the load");

        // The rule loops' order is recorded from here to the leave (fFrameOrder).
        UWFrameOrder.Begin();

        // What the rules see of the player against the motion core's own state, in every frame up to the leave (fEyeReport).
        StartCoroutine(fEyeMeasure());

        yield return fWalk();
        yield return fHop();
        yield return fTurn();

        UWTilePos lOWalked = fPlayerTile();

        yield return fCast();
        yield return fSpellAim();
        yield return fCastWays();
        yield return fRoamingSight();
        fPick();
        fThrowAim();
        fDefender();
        yield return fFight();
        yield return fFlasksAndShake();
        fActors("actors after the fight");
        yield return fWear();
        yield return fFlight();
        yield return fCreate();
        yield return fTakeAndPutDown();
        yield return fTheft();
        yield return fUse();
        yield return fTalk();
        yield return fInterface();
        yield return fDoor();
        yield return fLevelChange(liStartLevel, lOStart);
        fActors("actors after the level change");
        yield return fTeleport(liStartLevel, lOWalked);

        if (!mbUw2)
            yield return fStairs(liStartLevel, fPlayerTile());

        yield return fSleep();

        if (mbUw2)
        {
            yield return fDream();
            yield return fDoorArrival(liStartLevel, fPlayerTile());
        }

        yield return fPassOut();
        yield return fQuickSlot();
        yield return fSaveAndLoad();
        fActors("actors after save and load");
        yield return fWeaponDraw();
        yield return fSwing();
        yield return fDeath();
        fEyeReport();
        fPitchReport();
        fSessionPlayerReport();
        fAvatarReport();
        fFirstGameCharacterReport();

        if (mbUw2)
            fRecordTakesReport();
        fFrameOrder();

        // After the per-frame reports: noclip turns the body's object off and on, and Unity then runs its components'
        // updates in another order ('frame order' pins the one order; one loop of the game's own is step E4), and the
        // first game's character is off for those frames ('session player').
        yield return fNoclip();
        yield return fFlashThroughNoclip();

        if (!mbUw2)
            yield return fRockGather();

        yield return fWater();

        if (mbUw2)
        {
            // E10-0: the second game's other deaths, from the start's level beyond Britannia; then back where the water
            // step left the player, so the end step finds the place it knew.
            int liBackLevel = UWScene.LevelLoader != null ? UWScene.LevelLoader.CurrentLevelIndex : liStartLevel;
            UWTilePos lOBack = fPlayerTile();

            yield return fVoidDeath(liStartLevel, lOStart);
            yield return fKillornNight(liStartLevel, lOStart);
            yield return fJail();
            yield return fGoTo(liBackLevel, lOBack);
        }

        // The game's end last: it leaves for the main menu, which the leave step then finds open.
        yield return fEnding();
        yield return fLeave();

        // From that menu the introduction and a new character to the entry (T2).
        yield return fIntroduction();
        yield return fNewCharacter();
    }

    /// <summary>The core's creature list (UWSessionWorld.Actors) holds the scene's creatures, each once, each view showing
    /// its actor (cleanup plan 2, phase D step W2; the comparison with the scene's former list passed in both games) - and
    /// every creature object of the tiles answers by its index as by its picture (phase D2 step W13d,
    /// UWWorld.CheckCreaturesByIndex: the world's creature members go by the index).</summary>
    private void fActors(string psStep)
    {
        string lsDiffers = UWCritter.CheckCoreActors();
        int liByIndex = 0;
        int liPictures = 0;
        int liPicturesWithoutSlot = 0;
        int liBodies = 0;
        int liBodiesWithoutSlot = 0;

        if (lsDiffers == null)
            lsDiffers = UWScene.World != null ? UWScene.World.CheckCreaturesByIndex(out liByIndex) : "no world";

        // The pictures and the bodies of what lies in the level are kept under their object's slot (phase D2 step W13e).
        if (lsDiffers == null)
            lsDiffers = UWScene.World.CheckSlotTables(out liPictures, out liPicturesWithoutSlot, out liBodies, out liBodiesWithoutSlot);

        if (lsDiffers == null)
            fOk(psStep, UWGameSession.Current.World.Actors.Count + " creatures, the core's list holds the scene's; "
                + liByIndex + " in the tiles answer by index as by picture; " + liPictures + " pictures by their object's slot ("
                + liPicturesWithoutSlot + " without a slot), " + liBodies + " bodies (" + liBodiesWithoutSlot + " without)");
        else
            fFail(psStep, lsDiffers);
    }

    // ------------------------------------------------- Steps

    /// <summary>A screenshot of what stands now (with -smoke-shots), the pointer hidden for it.</summary>
    private IEnumerator fShot(string psName)
    {
        if (string.IsNullOrEmpty(msShots))
            yield break;

        bool lbPointer = UWPointer.IsShown;

        UWPointer.IsShown = false;

        yield return new WaitForSecondsRealtime(0.4f);
        yield return new WaitForEndOfFrame();

        Directory.CreateDirectory(msShots);

        string lsPath = Path.Combine(msShots, (mbUw2 ? "uw2" : "uw1") + "-" + psName + ".png");

        ScreenCapture.CaptureScreenshot(lsPath);

        yield return new WaitForSecondsRealtime(0.3f);

        UWPointer.IsShown = lbPointer;
        mOLines.Add("SHOT  " + psName + " - " + lsPath + " (" + Screen.width + "x" + Screen.height + ")");
    }

    private IEnumerator fLoad(string psFolder, int piSlot, string psStep)
    {
        UWGameClock.ReleaseAll();

        if (!UWGameStart.LoadSave(psFolder))
        {
            fFail(psStep, "Restore refused " + psFolder);
            yield break;
        }

        yield return fAwaitWorld(psStep);
    }

    /// <summary>The world after a restart: up within 30 s, settled, and shown (fLoad, fQuickSlot).</summary>
    private IEnumerator fAwaitWorld(string psStep)
    {
        float lfUntil = Time.realtimeSinceStartup + 30f;

        yield return new WaitForSecondsRealtime(1f);

        while (!fWorldReady() && Time.realtimeSinceStartup < lfUntil)
            yield return new WaitForSecondsRealtime(0.25f);

        if (fWorldReady())
        {
            // Give the world a moment to settle (the creatures, the motion, the music).
            yield return new WaitForSecondsRealtime(1.5f);

            // The black loading cover must be gone, or the game is black with a working pointer (per user 2026-11-28).
            if (UWScreenUi.IsLoadingCoverShown)
                fFail(psStep, "the world is up, but the black loading cover still stands");
            else
                fOk(psStep, "the world is up and shown");
        }
        else
        {
            fFail(psStep, "the world did not come up within 30 s");
        }
    }

    private bool fWorldReady()
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (lOLoader == null)
            return false;

        if (mbUw2)
            return UWGameRun.IsSecondGameWorld && UWWorldViewUw2.Current != null && UWGameScreenUw2.Current != null
                && UWPlayerPolicyUw2.Current != null && UWSleepUw2.Current != null;

        return lOLoader.HasWorld && UWScene.Interaction != null && UWScene.Inventory != null;
    }

    private static UWTilePos fPlayerTile()
    {
        Camera lOCamera = Camera.main;

        return lOCamera != null && UWScene.LevelLoader != null ? UWScene.LevelLoader.WorldPositionToTile(lOCamera.transform.position)
            : new UWTilePos(0, 0);
    }

    private IEnumerator fWalk()
    {
        UWPlayerMovement lOMovement = UWScene.Player != null ? UWScene.Player.GetComponent<UWPlayerMovement>() : null;

        if (lOMovement == null)
        {
            fFail("walk", "no player movement");
            yield break;
        }

        Vector3 lOBefore = Camera.main.transform.position;
        int liSteps = 0;

        // THE GAME CLOCK over the walk (cleanup plan 2 decision D20, 2026-12-04): the scheduler's clock and the creatures'
        // are fed in two places and must move by the same ticks, the easy steps' 0x40 included.
        UWGameSession lOSession = UWGameSession.Current;
        long llNow = lOSession.Schedule.Now;
        long llRun = lOSession.Schedule.RunTicks;
        long llCreatures = lOSession.CritterClock.Clock;

        // THE PLAYER TICK counts the frames' game time (phase E step E1b): what it was handed over the walk is what the
        // frames gave the clock, without the easy steps.
        long llTickFed = fPlayerTickFed();

        // THE SAVED GAME TIME (PLAYER.DAT 0xCE; the second game's record) is the original's very game clock: since phase
        // E step E1c it runs with the session clock, the frames' ticks and the easy steps' 0x40 alike.
        long llSaved = fSavedGameTime();

        // THE MOTION AND THE DOORS take the frame's time in fine ticks from the clock (phase E step E1d). Since step E4b-1
        // the doors take theirs first in the game tick, before this coroutine's turn, as the motion does (until then they
        // stood one frame behind here, in LateUpdate).
        long llFine = lOSession.Clock.RunFineTicks;
        long llMotionFed = lOMovement.MotionFed;
        long llDoorsFed = lOSession.World.Doors is UWDoorActors lODoorsBefore ? lODoorsBefore.Fed : -1;

        int[] liCommands = { UWEasyMovement.CommandStepForward, UWEasyMovement.CommandStepForward, UWEasyMovement.CommandTurnRight,
            UWEasyMovement.CommandStepForward, UWEasyMovement.CommandTurnRight, UWEasyMovement.CommandTurnRight,
            UWEasyMovement.CommandStepForward, UWEasyMovement.CommandStepForward, UWEasyMovement.CommandTurnLeft,
            UWEasyMovement.CommandStepForward };

        // THE FOOTSTEPS (phase E2 step E9-0, a net for D48): an easy step or turn sounds a step at once on foot (make_noise
        // with easy, both games); make_noise in the core for both games since E9d (the first game's were the engine's
        // UWPlayerFootsteps until then).
        int liHeardBefore = fStepsHeard();

        foreach (int liCommand in liCommands)
        {
            float lfUntil = Time.realtimeSinceStartup + 2f;

            while (!lOMovement.TryEasyMovement(liCommand) && Time.realtimeSinceStartup < lfUntil)
                yield return null;

            if (Time.realtimeSinceStartup < lfUntil)
                liSteps++;

            yield return new WaitForSecondsRealtime(0.15f);
        }

        float lfMoved = Vector3.Distance(lOBefore, Camera.main.transform.position);

        if (liSteps > 0)
            fOk("walk", liSteps + " of " + liCommands.Length + " easy steps and turns taken, " + lfMoved.ToString("F2") + " units moved");
        else
            fFail("walk", "no easy step or turn was taken");

        int liHeard = fStepsHeard() - liHeardBefore;
        string lsHeard = liHeard + " footsteps heard over the walk for " + liSteps + " easy steps and turns taken";

        if (liSteps == 0 || liHeard > 0)
            fOk("footsteps", lsHeard);
        else
            fFail("footsteps", lsHeard + ": none");

        long llGame = lOSession.Schedule.Now - llNow;
        long llFrames = lOSession.Schedule.RunTicks - llRun;
        long llBeside = lOSession.CritterClock.Clock - llCreatures;
        long llStepTicks = llGame - llFrames;
        string lsClock = llGame + " ticks of game clock over the walk, " + llFrames + " from the frames and " + llStepTicks + " from "
            + (llStepTicks / UWWorldScheduler.EasyStepTicks) + " easy steps; the creatures' clock moved " + llBeside;

        if (UWGameSession.Current == lOSession && llGame == llBeside && llStepTicks % UWWorldScheduler.EasyStepTicks == 0
            && (liSteps == 0 || llStepTicks > 0))
            fOk("game clock", lsClock);
        else
            fFail("game clock", lsClock);

        long llTick = fPlayerTickFed() - llTickFed;
        string lsTick = llTick + " ticks handed to the player tick over the walk, the frames gave the clock " + llFrames;

        if (llTickFed >= 0 && llTick == llFrames && llFrames > 0)
            fOk("player tick", lsTick);
        else
            fFail("player tick", lsTick);

        // Measured before step E1c: the first game 512 of 1959 (the frames' share came with the player tick), the second
        // game 0 of 1067 (its easy steps were lost too).
        long llSavedMoved = fSavedGameTime() - llSaved;
        string lsSaved = "the saved game time moved " + llSavedMoved + " over the walk, the game clock " + llGame + " (" + llFrames
            + " from the frames, " + llStepTicks + " from the easy steps)";

        if (llSaved >= 0 && llSavedMoved == llGame && llGame > 0)
            fOk("saved time", lsSaved);
        else
            fFail("saved time", lsSaved);

        long llFineRan = lOSession.Clock.RunFineTicks - llFine;
        long llMotionGot = lOMovement.MotionFed - llMotionFed;
        long llDoorsGot = lOSession.World.Doors is UWDoorActors lODoorsAfter && llDoorsFed >= 0 ? lODoorsAfter.Fed - llDoorsFed : -1;
        string lsFine = "the clock gave " + llFineRan + " fine ticks over the walk, the motion was handed " + llMotionGot + ", the doors "
            + llDoorsGot;

        if (llFineRan > 0 && llMotionGot == llFineRan && llDoorsGot == llFineRan)
            fOk("motion and door time", lsFine);
        else
            fFail("motion and door time", lsFine);
    }

    /// <summary>
    /// A HOP on the spot (phase E step E2b): the motion's jump with no way made, as the second game's jump trap gives it
    /// (IUWPlayerAvatar.Jump), so that the run has frames off the ground - the walk has none - for the comparison of the
    /// two avatars and of what the rules see of the player. Counted in frames, no clock of its own.
    /// </summary>
    private IEnumerator fHop()
    {
        UWWorld lOWorld = UWScene.World;

        if (lOWorld == null || !lOWorld.Player.HasBody)
        {
            fFail("hop", "no body to hop with");
            yield break;
        }

        const int liForce = 8;
        const int liMostFrames = 900;
        UWSpot lOBefore = lOWorld.Player.FeetSpot;
        bool lbJumped = lOWorld.Player.Jump(liForce, true, 0);
        int liOff = 0;
        int liFrames = 0;
        int liHighest = lOBefore.ZPos;

        do
        {
            yield return null;

            liFrames++;

            if (!lOWorld.Player.IsOnGround)
                liOff++;

            liHighest = Mathf.Max(liHighest, lOWorld.Player.FeetSpot.ZPos);
        }
        while (liFrames < liMostFrames && (liOff == 0 || !lOWorld.Player.IsOnGround));

        UWSpot lOAfter = lOWorld.Player.FeetSpot;
        string lsText = "a jump of force " + liForce + " on the spot: " + liOff + " frames off the ground of " + liFrames + ", the feet from zpos "
            + lOBefore.ZPos + " up to " + liHighest + " and back to " + lOAfter.ZPos + " on " + lOAfter.EighthsX + "/" + lOAfter.EighthsY
            + " (from " + lOBefore.EighthsX + "/" + lOBefore.EighthsY + ")";

        if (lbJumped && liOff > 0 && lOWorld.Player.IsOnGround && lOAfter.ZPos == lOBefore.ZPos)
            fOk("hop", lsText);
        else
            fFail("hop", lsText + (lbJumped ? "" : "; the motion took no jump"));
    }

    /// <summary>
    /// THE HEADING AFTER A LOAD (phase E step E2c): the motion core's heading is the save's to the unit - the loader
    /// sets it in the core (UWPlayerMovement.SetHeading; until this step it turned the transform and the core read it
    /// back on its next frame) - and the body is drawn with it. piSavedWith: the core's heading when the run itself
    /// saved, -1 for a save that is not the run's own.
    /// </summary>
    private void fHeadingAfterLoad(string psStep, int piSavedWith)
    {
        UWPlayerMovement lOMovement = UWScene.Player != null ? UWScene.Player.GetComponent<UWPlayerMovement>() : null;
        UWGameSession lOSession = UWGameSession.Current;
        int liSaved = mbUw2 ? (lOSession.PlayerState.Record.FileUw2 != null ? UWPlayerRecordUw2.Heading(lOSession.PlayerState.Record.FileUw2) : -1)
            : (lOSession.Player != null ? lOSession.Player.Heading & 0xFFFF : -1);

        if (lOMovement == null || !lOMovement.UsesMotionCore || liSaved < 0)
        {
            fFail(psStep, "no body with a motion core, or no heading in the save");
            return;
        }

        int liCore = lOMovement.Motion.CameraYaw;
        int liDrawn = UWHeadings.DegreesToAngleUnits(lOMovement.transform.eulerAngles.y);
        string lsText = "the save's heading " + liSaved + ", the core's " + liCore + ", the body drawn with " + liDrawn
            + (piSavedWith >= 0 ? "; saved with the core's at " + piSavedWith : "");

        if (liCore == liSaved && liDrawn == liSaved && (piSavedWith < 0 || piSavedWith == liSaved))
            fOk(psStep, lsText);
        else
            fFail(psStep, lsText);
    }

    /// <summary>The core's heading, the avatar's and the drawn body's, in the original's units.</summary>
    private static string fHeadings(UWWorld pOWorld, UWPlayerMovement pOMovement)
    {
        return "core " + pOMovement.Motion.CameraYaw + ", avatar " + UWHeadings.DegreesToAngleUnits(pOWorld.Player.ViewYawDegrees) + ", drawn "
            + UWHeadings.DegreesToAngleUnits(pOMovement.transform.eulerAngles.y);
    }

    private static bool fHeadingsAre(UWWorld pOWorld, UWPlayerMovement pOMovement, int piYaw)
    {
        return pOMovement.Motion.CameraYaw == piYaw && UWHeadings.DegreesToAngleUnits(pOWorld.Player.ViewYawDegrees) == piYaw
            && UWHeadings.DegreesToAngleUnits(pOMovement.transform.eulerAngles.y) == piYaw;
    }

    /// <summary>
    /// THE TURN AND THE TILT (phase E step E2c). THE TURN: the look's turn (UWPlayerMovement.TurnBy) is in the motion
    /// core at once, the avatar answers it and the body is drawn with it; it stays as it is over the next frames -
    /// nobody reads a heading back from the transform and adds it again; the loader's heading (SetHeading) then sets
    /// the old one to the unit. THE TILT: the look's pitch swung up and down by the original's steps (UWPlayerLook.Swing)
    /// is the session's player's at once (UWSessionPlayer.ViewPitch) and comes back to where it began. Beside it a
    /// MEASURE, no check: what the throw reads from the camera for the same pitch (decision D21 - the readers move to
    /// the look's pitch only after the difference is known). Counted in frames, no clock of its own.
    /// </summary>
    private IEnumerator fTurn()
    {
        UWWorld lOWorld = UWScene.World;
        UWPlayerMovement lOMovement = UWScene.Player != null ? UWScene.Player.GetComponent<UWPlayerMovement>() : null;

        if (lOWorld == null || lOMovement == null || !lOMovement.UsesMotionCore)
        {
            fFail("turn", "no body with a motion core to turn");
            yield break;
        }

        const float lfDegrees = 30f;
        int liBefore = lOMovement.Motion.CameraYaw;
        int liTurned = (liBefore + Mathf.RoundToInt(lfDegrees * UWWorldScale.FullCircleUnits / 360f)) & 0xFFFF;

        int liHeardBefore = fStepsHeard();

        lOMovement.TurnBy(lfDegrees);

        bool lbAtOnce = fHeadingsAre(lOWorld, lOMovement, liTurned);
        string lsAtOnce = fHeadings(lOWorld, lOMovement);

        for (int liFrame = 0; liFrame < 3; liFrame++)
            yield return null;

        bool lbStays = fHeadingsAre(lOWorld, lOMovement, liTurned);
        string lsLater = fHeadings(lOWorld, lOMovement);

        lOMovement.SetHeading(liBefore);

        bool lbBack = fHeadingsAre(lOWorld, lOMovement, liBefore);

        yield return null;

        lbBack &= fHeadingsAre(lOWorld, lOMovement, liBefore);

        // Turning on the spot makes no footsteps (per user 2026-09-11; phase E2 step E9-0, a net for D48).
        int liHeardTurning = fStepsHeard() - liHeardBefore;
        string lsText = "from " + liBefore + " by " + lfDegrees + " degrees to " + liTurned + ": at once " + lsAtOnce + "; three frames later " + lsLater
            + "; set back: " + fHeadings(lOWorld, lOMovement) + "; " + liHeardTurning + " footsteps heard";

        if (liHeardTurning > 0)
            fFail("turn", lsText + "; turning on the spot made footsteps");
        else if (lbAtOnce && lbStays && lbBack)
            fOk("turn", lsText);
        else
            fFail("turn", lsText + (lbAtOnce ? "" : "; not everywhere at once") + (lbStays ? "" : "; it did not stay (or the mouse turned the view)")
                + (lbBack ? "" : "; the set heading is not the old one"));

        // THE TILT.
        UWPlayerLook lOLook = lOMovement.GetComponent<UWPlayerLook>();
        Camera lOCamera = Camera.main;

        if (lOLook == null || lOCamera == null)
        {
            fFail("tilt", "no look or no camera");
            yield break;
        }

        UWSessionPlayer lOState = UWGameSession.Current.PlayerState;
        int liStart = lOState.ViewPitch;
        int[] liSwings = { 1, 1, 1, -1, -1, -1, -1, -1, -1, -1, 1, 1, 1, 1 };
        bool lbHeld = true;
        int liHighest = liStart;
        int liLowest = liStart;
        int liMost = 0;
        int liParts = 0;
        string lsSeen = "";
        string lsParts = "";

        foreach (int liSwing in liSwings)
        {
            lOLook.Swing(liSwing);

            int liLook = lOState.ViewPitch;
            int liCamera = UWPlayerThrow.GetOriginalCameraPitch(lOCamera.transform);

            lbHeld &= liLook == UWPlayerLook.PitchToOriginal(lOLook.Pitch);
            liHighest = Mathf.Max(liHighest, liLook);
            liLowest = Mathf.Min(liLowest, liLook);
            liMost = Mathf.Max(liMost, Mathf.Abs(liLook - liCamera));
            lsSeen += (lsSeen.Length > 0 ? " " : "") + liLook;

            if ((liLook / 0x300) != (liCamera / 0x300))
            {
                liParts++;
                lsParts += (lsParts.Length > 0 ? ", " : "") + "at " + liLook + " the camera gives " + liCamera + " (part " + (liLook / 0x300) + " against "
                    + (liCamera / 0x300) + ")";
            }
        }

        string lsTilt = "the look's pitch from " + liStart + " through " + lsSeen + "; MEASURE: the camera as the throw reads it is at most " + liMost
            + " units off the look's, the throw's part (a 0x300th) differs at " + liParts + " of " + liSwings.Length + " pitches"
            + (lsParts.Length > 0 ? " - " + lsParts : "");

        if (lbHeld && lOState.ViewPitch == liStart && liHighest > liStart && liLowest < liStart)
            fOk("tilt", lsTilt);
        else
            fFail("tilt", lsTilt + (lbHeld ? "" : "; the session's player did not have the look's pitch at once")
                + (lOState.ViewPitch == liStart ? "" : "; it did not come back to where it began") + (liHighest > liStart && liLowest < liStart ? "" : "; it did not swing both ways"));
    }

    /// <summary>The footsteps heard so far: make_noise in the core, both games (E9d).</summary>
    private int fStepsHeard()
    {
        return UWGameSession.Current != null ? UWGameSession.Current.Terrain.NoisesMade : 0;
    }

    /// <summary>The saved game time as the save would hold it now: the first game's vitals, the second game's record.</summary>
    private long fSavedGameTime()
    {
        if (mbUw2)
            return UWPlayerStore.CurrentFileUw2 != null ? UWPlayerRecordUw2.GameClock(UWPlayerStore.CurrentFileUw2) : -1;

        return UWScene.Character != null && UWSessionPlayer.CurrentVitals != null ? UWSessionPlayer.CurrentVitals.ClockValue : -1;
    }

    /// <summary>The PIT ticks handed to the game's player tick so far (-1: no player).</summary>
    private long fPlayerTickFed()
    {
        if (mbUw2)
            return UWPlayerPolicyUw2.Current != null ? UWPlayerPolicyUw2.Current.PlayerTickFed : -1;

        UWPlayerHost lOHost = UWSessionPlayer.Current != null ? UWSessionPlayer.Current.Host : null;

        return UWScene.Character != null && lOHost != null ? lOHost.TicksFed : -1;
    }

    /// <summary>
    /// ROAMING SIGHT BY ITS SPELL (one player host, step H3, 2026-12-15: the net before the games' starts of the view
    /// become one): the effect into the active spells as a cast puts it, the view must leave within a second (the first
    /// game at once, the second at its next frame's ticks); the effect ended, the view must come back. The start without
    /// a spell (a cast with every slot taken) is not driven here: only Escape or a level change ends it.
    /// </summary>
    private IEnumerator fRoamingSight()
    {
        UWPlayerVitals lOVitals = UWGameSession.Current != null ? UWGameSession.Current.PlayerState.Vitals : null;

        if (lOVitals == null || UWRoamingSight.IsAnyRunning)
        {
            fFail("roaming sight", lOVitals == null ? "no vitals" : "a view roams already");
            yield break;
        }

        UWGameClock.ReleaseAll();

        if (!lOVitals.TryAddActiveSpell(UWMiscSpellRules.MajorClass, UWMiscSpellRules.RoamingSightEffectMinor, 3))
        {
            fSkip("roaming sight", "no free slot for the effect");
            yield break;
        }

        float lfUntil = Time.realtimeSinceStartup + 1f;

        while (!UWRoamingSight.IsAnyRunning && Time.realtimeSinceStartup < lfUntil)
            yield return null;

        bool lbLeft = UWRoamingSight.IsAnyRunning;

        // THE VIEW TRAVELS, THE BODY STAYS (fewer hand tests T1, 2026-12-16; test 391.4 by hand until then): half a second of
        // scripted forward travel (UWRoamingSight.ScriptedForward, added to the keys' in both schemes) moves the view.
        if (lbLeft)
            yield return fRoamingSightMoves();

        lOVitals.EndSpellEffect(UWMiscSpellRules.MajorClass, UWMiscSpellRules.RoamingSightEffectMinor);
        lfUntil = Time.realtimeSinceStartup + 1f;

        while (UWRoamingSight.IsAnyRunning && Time.realtimeSinceStartup < lfUntil)
            yield return null;

        bool lbBack = !UWRoamingSight.IsAnyRunning;

        if (lbLeft && lbBack && !lOVitals.HasRoamingSight)
            fOk("roaming sight", "the view left with the effect and came back when it ended");
        else
            fFail("roaming sight", "left " + lbLeft + ", back " + lbBack + ", effect still on " + lOVitals.HasRoamingSight);
    }

    private IEnumerator fRoamingSightMoves()
    {
        UWRoamingSight lOSight = FindAnyObjectByType<UWRoamingSight>();
        GameObject lOBody = UWScene.Player;

        if (lOSight == null || lOBody == null || !lOSight.TryGetViewPosition(out Vector3 lOViewBefore))
        {
            fFail("roaming sight moves", "no roaming view to move");
            yield break;
        }

        Vector3 lOBodyBefore = lOBody.transform.position;

        UWRoamingSight.ScriptedForward = 1f;

        try
        {
            yield return new WaitForSecondsRealtime(0.5f);
        }
        finally
        {
            UWRoamingSight.ScriptedForward = 0f;
        }

        lOSight.TryGetViewPosition(out Vector3 lOViewAfter);

        float lfView = Vector3.Distance(lOViewBefore, lOViewAfter);
        float lfBody = Vector3.Distance(lOBodyBefore, lOBody.transform.position);
        string lsText = "the view travelled " + lfView.ToString("0.00") + ", the body " + lfBody.ToString("0.000");

        if (lfView > 0.1f && lfBody < 0.01f)
            fOk("roaming sight moves", lsText);
        else
            fFail("roaming sight moves", lsText);
    }

    /// <summary>
    /// THE FLASKS AND THE SHAKE AFTER A BLOW (fewer hand tests T1, 2026-12-16; test 391.5 by hand until then, both through
    /// the player host since H2): a creature's blow through the damage pipeline must shake the view and bring the health
    /// flask down to the vitals' level (UWFlasks.GetLevel) within three seconds of its steps; the hit points set back, the
    /// flask must climb back. The first game's flask view, the second game's gauge (which reads the record the host writes).
    /// </summary>
    private IEnumerator fFlasksAndShake()
    {
        UWPlayerVitals lOVitals = UWSessionPlayer.CurrentVitals;

        if (lOVitals == null || lOVitals.CurrentHP < 12)
        {
            fSkip("flasks and shake", "no vitals or too few hit points");
            yield break;
        }

        UWGameClock.ReleaseAll();

        int liBefore = lOVitals.CurrentHP;
        UWDamageOutcome lOOutcome = UWDamagePipeline.Apply(lOVitals, UWDamageRequest.CreatureBlow(Math.Min(liBefore - 2, 24), 0, false));
        UWScreenShake lOShake = UWScreenShake.Ensure();
        bool lbShook = false;

        for (int liFrame = 0; liFrame < 10 && !lbShook; liFrame++)
        {
            yield return null;
            lbShook = lOShake != null && lOShake.IsShaking;
        }

        int liHurt = lOVitals.CurrentHP;
        bool lbDown = false;

        yield return fFlaskReaches(lOVitals, liHurt, pbReached => lbDown = pbReached);

        int liShownDown = fShownHealthLevel();

        lOVitals.ApplyConversationValues(lOVitals.Hunger, liBefore, lOVitals.CurrentMana, lOVitals.Poison);

        bool lbUp = false;

        yield return fFlaskReaches(lOVitals, liBefore, pbReached => lbUp = pbReached);

        string lsText = "a blow of " + lOOutcome.Requested + " (" + lOOutcome.Applied + " after the armour, shake level " + lOOutcome.ShakeLevel
            + "): hit points " + liBefore + " -> " + liHurt + " of " + lOVitals.MaxHP + ", the flask showed " + liShownDown + " (wanted "
            + UWFlasks.GetLevel(liHurt, lOVitals.MaxHP) + "), back up to " + fShownHealthLevel() + " (wanted "
            + UWFlasks.GetLevel(liBefore, lOVitals.MaxHP) + "), the view shook " + lbShook;

        if (lOOutcome.Applied <= 0)
            fSkip("flasks and shake", lsText + "; the armour took the whole blow");
        else if (lbDown && lbUp && (lbShook || lOOutcome.ShakeLevel <= 0))
            fOk("flasks and shake", lsText);
        else
            fFail("flasks and shake", lsText);
    }

    /// <summary>Waits up to three seconds for the health flask to show the level of piHitPoints.</summary>
    private IEnumerator fFlaskReaches(UWPlayerVitals pOVitals, int piHitPoints, Action<bool> pfReached)
    {
        int liWanted = UWFlasks.GetLevel(piHitPoints, pOVitals.MaxHP);
        float lfUntil = Time.realtimeSinceStartup + 3f;

        while (fShownHealthLevel() != liWanted && Time.realtimeSinceStartup < lfUntil)
            yield return null;

        pfReached(fShownHealthLevel() == liWanted);
    }

    /// <summary>The health level the flask shows: the first game's flask view, the second game's gauge.</summary>
    private int fShownHealthLevel()
    {
        if (mbUw2)
            return UWSessionControllerUw2.Current != null ? UWSessionControllerUw2.Current.FlaskGauge.ShownHealthLevel : -1;

        return UWScene.Character != null ? UWScene.Character.Flasks.ShownHealthLevel : -1;
    }

    private IEnumerator fCast()
    {
        // The first game's step always fired a missile at once; the second game's let it wait.
        bool lbCast = UWPlayerCasting.FromObject(0, !mbUw2);

        yield return new WaitForSecondsRealtime(1f);

        if (lbCast)
            fOk("cast", "the spell list's first spell");
        else
            fFail("cast", "the spell list's first spell was refused");
    }

    /// <summary>
    /// THE PLAYER'S WAYS TO CAST (cleanup plan 2 phase E2, E6d-0, the safety net before they become one for both games):
    /// a heal by its classes (the fountain's, the spell trap's and an item's class spell) and a heal by its number in the
    /// spell list on the player (an item's rune spell; the second game's inanimate_spell with a major of -1), each on a
    /// wounded player through the entry of today; each must heal and leave the mana alone (no rune cast pays). The
    /// vitality is set back afterwards. The runes are not cast here: their skill check is a die.
    /// </summary>
    private IEnumerator fCastWays()
    {
        UWPlayerVitals lOVitals = UWSessionPlayer.CurrentVitals;
        int liByNumber = -1;

        for (int liAt = 0; liAt < UWRunicMagic.AllSpells.Count && liByNumber < 0; liAt++)
        {
            UWRunicMagic.Spell lOSpell = UWRunicMagic.AllSpells[liAt];

            if (lOSpell.MajorClass == SmokeHealClass && lOSpell.MinorClass > 0 && lOSpell.MinorClass < SmokeFullHealMinor)
                liByNumber = liAt;
        }

        if (lOVitals == null || lOVitals.MaxHP < 4 || liByNumber < 0)
        {
            fFail("cast ways", "no vitals, too few hit points or no heal in the spell list");
            yield break;
        }

        int liHp = lOVitals.CurrentHP;
        int liMana = lOVitals.CurrentMana;
        List<string> lOProblems = new List<string>();

        // By class.
        fSmokeWound(lOVitals);
        int liBefore = lOVitals.CurrentHP;
        bool lbByClass = UWPlayerCasting.ByClass(SmokeHealClass, SmokeHealMinor);

        bool lbHealedClass = lOVitals.CurrentHP > liBefore;

        yield return new WaitForSecondsRealtime(0.5f);

        if (!lbByClass)
            lOProblems.Add("the heal by class was refused");
        else if (!lbHealedClass)
            lOProblems.Add("the heal by class did not heal");

        // By number, on the player.
        fSmokeWound(lOVitals);
        liBefore = lOVitals.CurrentHP;
        bool lbByNumber = UWPlayerCasting.OnPlayer(-1, liByNumber);

        bool lbHealedNumber = lOVitals.CurrentHP > liBefore;

        yield return new WaitForSecondsRealtime(0.5f);

        if (!lbByNumber)
            lOProblems.Add("the heal by number was refused");
        else if (!lbHealedNumber)
            lOProblems.Add("the heal by number did not heal");

        if (lOVitals.CurrentMana != liMana)
            lOProblems.Add("the mana moved by " + (lOVitals.CurrentMana - liMana));

        lOVitals.ApplyConversationValues(lOVitals.Hunger, liHp, lOVitals.CurrentMana, lOVitals.Poison);

        string lsSaid = "a heal by class (" + SmokeHealClass + ", " + SmokeHealMinor + ") and spell " + liByNumber
            + " by number on the player healed, the mana left alone";

        if (lOProblems.Count == 0)
            fOk("cast ways", lsSaid);
        else
            fFail("cast ways", string.Join("; ", lOProblems));
    }

    /// <summary>The heal spells' class (SPELLC_HEAL) and a small heal's minor (two dice); 15 heals fully.</summary>
    private const int SmokeHealClass = 4;

    private const int SmokeHealMinor = 2;

    private const int SmokeFullHealMinor = 15;

    /// <summary>The player down to a quarter of the hit points, so a heal shows.</summary>
    private static void fSmokeWound(UWPlayerVitals pOVitals)
    {
        pOVitals.ApplyConversationValues(pOVitals.Hunger, Math.Max(1, pOVitals.MaxHP / 4), pOVitals.CurrentMana, pOVitals.Poison);
    }

    /// <summary>
    /// A SPELL WAITING IN THE HAND (cleanup plan 2 phase E2, E6-0, the safety net before the waiting spell and the spell
    /// host become one for both games): the game's first missile (the magic variant's projectile of minor 1) begins to
    /// wait with a mana cost of 1 - waiting, the mana is not paid; released, the missile flies and the mana is paid, or
    /// there is no room in front and nothing is paid (release_missile in both games). The body is turned through the eight
    /// eighths until one release finds room (the walk may end facing a wall), then back. The modern scheme with the look
    /// locked sends the second game's missile off at once, as the original's aim has no pointer then. Then a target spell
    /// (the first game's class 11, the second game's class 7 with its mana held) waits and Escape lets it go, the second
    /// game's mana unpaid. Through each game's own calls of today (Interaction, UWAttackUw2); E6b moves them onto one.
    /// </summary>
    private IEnumerator fSpellAim()
    {
        UWPlayerVitals lOVitals = UWSessionPlayer.CurrentVitals;
        UWDataImport.DataImport lOData = UWScene.LevelLoader != null ? UWScene.LevelLoader.UWDataImporter : null;
        UWPendingSpell lOSpell = UWPendingSpell.Current;

        if (lOVitals == null || lOData == null || lOData.ObjectProperties == null || lOSpell == null)
        {
            fFail("spell aim", "no vitals, data or waiting spell");
            yield break;
        }

        if (lOVitals.CurrentMana < 2)
            lOVitals.SetMana(Math.Max(lOVitals.MaxMana, 2), Math.Max(lOVitals.MaxMana, 2));

        int liProjectile = UWGameSession.Current.Game.Magic.GetProjectileId(1);
        int liDamage = lOData.ObjectProperties.GetRangedDamage(liProjectile);
        int liSpeed = lOData.ObjectProperties.GetRangedSpeed(liProjectile);
        List<string> lOProblems = new List<string>();
        string lsWaited = "did not wait";
        UWPlayerMovement lOMovement = UWScene.Player != null ? UWScene.Player.GetComponent<UWPlayerMovement>() : null;
        int liHeadingBefore = lOMovement != null && lOMovement.Motion != null ? lOMovement.Motion.CameraYaw : 0;
        int liNoRoom = 0;
        int liPaid = 0;

        // The second game's classic missile aims by the pointer in player_settr's window: the middle of it, straight
        // ahead, whatever the desktop's mouse does while the run goes minimized (it failed now and then, three runs in a
        // row on 2026-12-12: the mouse stood high, the missile rose into the low ceiling of the walk's end).
        if (mbUw2 && UWGameScreenUw2.Current != null)
            UWPointer.ScriptedPosition = UWGameScreenUw2.Current.ScreenOfMissileWindow(UWClassicLayoutUw2.MissileAim.CentreX,
                UWClassicLayoutUw2.MissileAim.CentreY);

        for (int liEighth = 0; liEighth < 8 && liPaid == 0; liEighth++)
        {
            if (lOMovement != null && lOMovement.Motion != null)
                lOMovement.SetHeading(liHeadingBefore + (liEighth << 13));

            int liManaBefore = lOVitals.CurrentMana;

            // The second game's spell host follows its begin with the modern aim (UWPlayerSpellHost.BeginProjectileSpell),
            // the first game's runes and items do it after the cast (UWHudRunes), which this step leaves out.
            lOSpell.BeginProjectile(liProjectile, liDamage, liSpeed, 1);

            if (mbUw2)
                lOSpell.AfterModernCast();

            if (lOSpell.IsProjectileWaiting)
            {
                lsWaited = "waited with its mana unpaid";

                if (lOVitals.CurrentMana != liManaBefore)
                    lOProblems.Add("the waiting missile paid its mana already");

                lOSpell.Fire();
            }
            else if (mbUw2 && UWGameScreenUw2.IsModernScheme && UWPointer.IsLookLocked)
                lsWaited = "flew at once (modern, the look locked)";
            else
                lOProblems.Add("the missile did not wait for its aim");

            if (lOSpell.IsTargeting)
                lOProblems.Add("the missile still waits after its release");

            liPaid = liManaBefore - lOVitals.CurrentMana;

            if (liPaid == 0)
                liNoRoom++;
            else if (liPaid != 1)
                lOProblems.Add("the release paid " + liPaid + " mana for a cost of 1");

            if (lOProblems.Count > 0)
                break;
        }

        UWPointer.ScriptedPosition = null;

        if (lOMovement != null && lOMovement.Motion != null)
            lOMovement.SetHeading(liHeadingBefore);

        string lsReleased = (liPaid == 1 ? "flew with 1 mana paid" : "found no room in eight eighths") + " after " + liNoRoom
            + " eighth(s) without room, nothing paid there";

        if (liPaid != 1 && lOProblems.Count == 0)
            lOProblems.Add("no eighth had room for the missile");

        yield return new WaitForSecondsRealtime(0.5f);

        // The target spell: begins, waits, Escape lets it go.
        int liManaTarget = lOVitals.CurrentMana;

        if (mbUw2)
            lOSpell.BeginTarget(UWSpellCasting.TargetMajorClass, 0, 1,
                UWPlayerSpellHost.Current);
        else
            lOSpell.BeginTarget(UWMiscSpell.MajorClass, 0);

        bool lbTargetWaits = lOSpell.IsTargetSpellPending;

        if (!lbTargetWaits)
            lOProblems.Add("the target spell did not wait");

        lOSpell.Cancel();

        if (lOSpell.IsTargeting)
            lOProblems.Add("the target spell still waits after Escape");

        if (lOVitals.CurrentMana != liManaTarget)
            lOProblems.Add("the target spell let go paid " + (liManaTarget - lOVitals.CurrentMana) + " mana");

        string lsSaid = "missile 0x" + liProjectile.ToString("X") + " " + lsWaited + ", " + lsReleased + "; a target spell ("
            + (mbUw2 ? "class 7, mana held" : "class 11") + ") " + (lbTargetWaits ? "waited" : "did not wait") + ", Escape let it go";

        if (lOProblems.Count == 0)
            fOk("spell aim", lsSaid);
        else
            fFail("spell aim", lsSaid + "; " + string.Join("; ", lOProblems));
    }

    /// <summary>
    /// THE THROW'S AIM READS THE VIEW'S PITCH TO THE UNIT (2026-12-04): the look is swung through every step of the
    /// classic look, three up, four down and back (UWPlayerLook.Swing, the original's steps of 0x400), and at each the
    /// aim of a missile from the middle of the view (UWPlayerThrow.GetMissileAim) has the pitch part the original's
    /// division gives: the look's pitch in its units / 0x300. Until this day the camera's angle was truncated, and
    /// three steps down gave part -3 where the original has -4. All within one frame, the view ends where it began.
    /// THE AIM'S HEADING with the body turned to each of the eight eighths is on the eighth (a check since the same
    /// day: UWHeadings.DegreesToHeadingByte shifts the 16-bit facing; it truncated the camera's degrees, and south-west
    /// read 159 for 160).
    /// </summary>
    private void fThrowAim()
    {
        UWPlayerLook lOLook = UWScene.Player != null ? UWScene.Player.GetComponent<UWPlayerLook>() : null;
        Camera lOCamera = Camera.main;

        if (lOLook == null || lOCamera == null)
        {
            fFail("throw aim", "no look or no camera");
            return;
        }

        float lfStart = lOLook.Pitch;
        int[] liSwings = { 1, 1, 1, -1, -1, -1, -1, -1, -1, -1, 1, 1, 1, 1 };
        int liOff = 0;
        int liLowest = 0;
        int liHighest = 0;
        string lsSeen = "";
        string lsOff = "";

        foreach (int liSwing in liSwings)
        {
            lOLook.Swing(liSwing);

            int liLook = -Mathf.RoundToInt(lOLook.Pitch * UWWorldScale.FullCircleUnits / 360f);
            int liPart = fAimFromTheMiddle(out _);

            liLowest = Mathf.Min(liLowest, liLook);
            liHighest = Mathf.Max(liHighest, liLook);
            lsSeen += (lsSeen.Length > 0 ? " " : "") + liLook + ":" + liPart;

            if (liPart != Mathf.Clamp(liLook / 0x300, -16, 15))
            {
                liOff++;
                lsOff += (lsOff.Length > 0 ? ", " : "") + "at " + liLook + " part " + liPart + " for " + (liLook / 0x300);
            }
        }

        // The aim's heading at the eight eighths, the body turned through the motion core (the aim's yaw since G-b5) and
        // turned back within the frame.
        UWPlayerMovement lOBody = lOLook.GetComponent<UWPlayerMovement>();
        int liCameraYaw = lOBody != null && lOBody.Motion != null ? lOBody.Motion.CameraYaw : 0;
        int liMotionYaw = lOBody != null && lOBody.Motion != null ? lOBody.Motion.MotionYaw : 0;
        int liShort = 0;
        string lsHeadings = "";

        if (lOBody == null || lOBody.Motion == null)
        {
            fFail("throw aim", "no motion core to turn");
            return;
        }

        for (int liEighth = 0; liEighth < 8; liEighth++)
        {
            lOBody.SetHeading(liEighth * 0x2000);
            fAimFromTheMiddle(out int liHeading);

            // The middle of the view aims one 256th to the right (1 + (X - 86) * 5 / 13).
            int liFacing = (liHeading - 1) & 0xFF;

            lsHeadings += (lsHeadings.Length > 0 ? " " : "") + liFacing;

            if (liFacing != liEighth * 32)
                liShort++;
        }

        lOBody.SetHeading(liCameraYaw);
        lOBody.Motion.MotionYaw = liMotionYaw;

        string lsText = "the look's pitch and the aim's part at every step: " + lsSeen + "; the aim's heading at the eight eighths " + lsHeadings
            + ", " + liShort + " not on the eighth";
        bool lbBack = Mathf.Approximately(lOLook.Pitch, lfStart);

        if (liOff == 0 && liShort == 0 && lbBack && liLowest < 0 && liHighest > 0)
            fOk("throw aim", lsText);
        else
            fFail("throw aim", lsText + (liOff > 0 ? "; WRONG: " + lsOff : "") + (lbBack ? "" : "; the view did not come back to where it began")
                + (liLowest < 0 && liHighest > 0 ? "" : "; the view did not swing both ways"));
    }

    /// <summary>The aim of a missile from the middle of the game's view: its pitch part, and its heading.</summary>
    private int fAimFromTheMiddle(out int piHeading)
    {
        int liPitch;

        if (mbUw2)
            UWPlayerThrow.GetMissileAimUw2(UWClassicLayoutUw2.MissileAim.CentreX, UWClassicLayoutUw2.MissileAim.CentreY, out piHeading, out liPitch);
        else
            UWPlayerThrow.GetMissileAim(UWPlayerRangedRules.ViewCentreX, UWPlayerRangedRules.ViewCentreY, out piHeading, out liPitch);

        return liPitch;
    }

    /// <summary>
    /// THE PLAYER AS A BLOW'S DEFENDER IS THE SESSION'S (phase E step E3a, 2026-12-04): what a flight is handed for the
    /// player (UWSessionMotion.TryGetPlayerDefender, as a creature's blow gets it) is the session's player's one defender,
    /// its check value is Defence and half the skill of the weapon in hand from the session's vitals and status, its
    /// armour of every part the status's, and the game has given it the wear of a critical hit.
    /// </summary>
    private void fDefender()
    {
        UWSessionMotion lOMissiles = UWMotionHost.Motion;
        UWSessionPlayer lOState = UWGameSession.Current.PlayerState;

        if (lOMissiles == null || lOState.Vitals == null || lOState.Status == null)
        {
            fFail("defender", "no flights, no vitals or no status");
            return;
        }

        if (!lOMissiles.TryGetPlayerDefender(out IUWAttackDefender lIDefender, out int liFeet, out int liHeight))
        {
            fFail("defender", "the flights find no player to defend");
            return;
        }

        int liDefence = UWPlayerCritterRow.GetDefence(lOState.Vitals.Defence, lOState.Vitals.GetSkill(lOState.Status.WeaponSkill));
        string lsArmour = "";
        bool lbArmour = true;

        for (int liPart = 0; liPart < lOState.Status.Armour.Length; liPart++)
        {
            lsArmour += (liPart > 0 ? "/" : "") + lIDefender.ArmourAt(liPart);
            lbArmour &= lIDefender.ArmourAt(liPart) == lOState.Status.Armour[liPart] && lIDefender.ProtectionAt(liPart) == lOState.Status.Protection[liPart];
        }

        string lsText = "check value " + lIDefender.Defence + " (Defence " + lOState.Vitals.Defence + ", the weapon's skill " + lOState.Status.WeaponSkill
            + "), armour " + lsArmour + ", feet at " + liFeet + ", " + liHeight + " high";

        if (ReferenceEquals(lIDefender, lOState.Defender) && lIDefender.Defence == liDefence && lbArmour && lOState.Defender.WearOnCriticalHit != null)
            fOk("defender", lsText);
        else
            fFail("defender", lsText + (ReferenceEquals(lIDefender, lOState.Defender) ? "" : "; not the session's defender")
                + (lIDefender.Defence == liDefence ? "" : "; the check value should be " + liDefence) + (lbArmour ? "" : "; not the status's armour")
                + (lOState.Defender.WearOnCriticalHit != null ? "" : "; no wear given"));
    }

    private IEnumerator fFight()
    {
        UWCritter lOTarget = fNearestCreature(c => !c.IsDead);

        if (lOTarget == null)
        {
            fSkip("fight", "no living creature on this level");
            yield break;
        }

        UWPlayerVitals lOVitals = UWScene.World != null ? UWGameSession.Current.World.LevelWorld.Player.Vitals : null;
        int liExperienceBefore = lOVitals != null ? lOVitals.Experience : 0;
        string lsName = lOTarget.Record != null && lOTarget.Record.Npc != null ? "id 0x" + lOTarget.Record.Npc.ID.ToString("X") : "?";

        UWCombatLog lOLog = UWGameSession.Current.CombatLog;
        int liLinesBefore = lOLog.Count;
        int liTargetIndex = lOTarget.Actor != null ? lOTarget.Actor.Index : -1;

        for (int liBlow = 0; liBlow < 8 && !lOTarget.IsDead; liBlow++)
        {
            UWGameSession.Current.World.LevelWorld.Damage(lOTarget.DamageTarget, UWBlow.PlayerBlow(60));

            yield return new WaitForSecondsRealtime(0.3f);
        }

        float lfUntil = Time.realtimeSinceStartup + 5f;

        while (!lOTarget.IsDead && Time.realtimeSinceStartup < lfUntil)
            yield return new WaitForSecondsRealtime(0.25f);

        // The death animation runs, then the corpse and the belongings: until the creature has left the world (its view
        // gone from the core's list), at most 10 s - the time it took is reported.
        float lfDiedAt = Time.realtimeSinceStartup;
        UWCreatureActor lODying = lOTarget != null ? lOTarget.Actor : null;

        while (lODying != null && UWGameSession.Current != null && UWGameSession.Current.World.Actors.Contains(lODying)
            && Time.realtimeSinceStartup - lfDiedAt < 10f)
            yield return new WaitForSecondsRealtime(0.1f);

        float lfGoneAfter = Time.realtimeSinceStartup - lfDiedAt;
        bool lbGone = lODying == null || UWGameSession.Current == null || !UWGameSession.Current.World.Actors.Contains(lODying);

        yield return new WaitForSecondsRealtime(0.5f);

        int liExperienceAfter = lOVitals != null ? lOVitals.Experience : 0;

        // A dying creature ends only on its own updates, and the distance cull freezes one more than ten tiles from the player
        // and the view (UWCritterRules.IsFarFromBoth, the original's rule): such a one stays dying, as in the original.
        UWCritterRecord lODyingRecord = lODying != null ? lODying.Record : null;
        UWTilePos lOPlayerTile = UWScene.PlayerMovement != null && UWScene.PlayerMovement.UsesMotionCore
            ? new UWTilePos(UWScene.PlayerMovement.Motion.TileX, UWScene.PlayerMovement.Motion.TileY) : fPlayerTile();
        int liDx = lODyingRecord != null ? lODyingRecord.TileX - lOPlayerTile.X : 0;
        int liDy = lODyingRecord != null ? lODyingRecord.TileY - lOPlayerTile.Y : 0;
        bool lbCulled = lODyingRecord != null && UWCritterRules.IsFarFromBoth(liDx, liDy, liDx, liDy);

        if (lOTarget.IsDead && !lbGone && lbCulled)
            fOk("fight", lsName + " killed by the player's blows, experience " + liExperienceBefore + " -> " + liExperienceAfter
                + ", stays dying " + liDx + "/" + liDy + " tiles away (beyond the distance cull, as in the original)");
        else if (lOTarget.IsDead && !lbGone)
            fFail("fight", lsName + " died but was still in the world 10 s later, " + liDx + "/" + liDy + " tiles from the player");
        else if (lOTarget.IsDead)
            fOk("fight", lsName + " killed by the player's blows, experience " + liExperienceBefore + " -> " + liExperienceAfter
                + ", gone from the world " + lfGoneAfter.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " s after its death");
        else
            fFail("fight", lsName + " did not die from eight blows of 60");

        fCombatLogOfFight(lOLog, liLinesBefore, liTargetIndex, lOTarget.IsDead);
    }

    /// <summary>THE COMBAT LOG TOOK THE FIGHT'S BLOWS (Todo 11.11, CHECKS): the player's lines on the creature since the
    /// fight began, with their damage, and the death in one of them when it died.</summary>
    private void fCombatLogOfFight(UWCombatLog pOLog, int piLinesBefore, int piTargetIndex, bool pbDied)
    {
        int liBlows = 0;
        int liDamage = 0;
        bool lbDeath = false;

        for (int liAt = piLinesBefore; liAt < pOLog.Count; liAt++)
        {
            UWCombatEntry lOEntry = pOLog.Entries[liAt];

            if (lOEntry.Kind != UWCombatKind.PlayerBlow || lOEntry.Target.Index != piTargetIndex)
                continue;

            liBlows++;
            liDamage += System.Math.Max(0, lOEntry.Damage);
            lbDeath |= lOEntry.Death;
        }

        string lsText = liBlows + " line(s) of the player's blows on it, " + liDamage + " damage" + (lbDeath ? ", the death" : "")
            + "; " + (pOLog.Count - piLinesBefore) + " line(s) in all";

        if (liBlows > 0 && liDamage > 0 && lbDeath == pbDied)
            fOk("combat log", lsText);
        else
            fFail("combat log", lsText + (pbDied ? "; it died" : "; it lived"));
    }

    /// <summary>
    /// SOMETHING FLIES (cleanup plan 2, phase D step W5): an arrow launched as an arrow trap launches it (UWMissiles.LaunchFromSpot,
    /// nobody's) from the player's eighth at his feet, along his facing, with the ammunition table's speed - the flight is on
    /// the host's list, ends (it comes to rest or leaves the world) within 10 s, and is off the list then.
    /// </summary>
    private IEnumerator fFlight()
    {
        UWPlayerMovement lOMovement = UWScene.PlayerMovement;
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWSessionMotion lOMotionWorld = UWMotionHost.Motion;
        UWMissileWorld lOMissiles = lOMotionWorld != null ? lOMotionWorld.Missiles : null;

        if (lOMovement == null || !lOMovement.UsesMotionCore || lOMissiles == null)
        {
            fFail("flight", "no player motion or no missiles");
            yield break;
        }

        const int Arrow = 0x12;

        UWPlayerMotion lOMotion = lOMovement.Motion;
        int liX8 = lOMotion.Params.X >> 5;
        int liY8 = lOMotion.Params.Y >> 5;
        int liHeading = (lOMotion.MotionYaw >> 8) & 0xFF;
        int liSpeed = lOLoader.UWDataImporter.ObjectProperties.GetRangedSpeed(Arrow);
        UWFlight lOFlight = lOMissiles.LaunchFromSpot(Arrow, liX8 >> 3, liY8 >> 3, liX8 & 7, liY8 & 7, lOMotion.FeetZPos + 8,
            liHeading, 0, liSpeed, 0, UWDamageTypes.Physical, -1);

        if (lOFlight == null)
        {
            fFail("flight", "the arrow was not launched (no room)");
            yield break;
        }

        int liIndex = lOFlight.Record.Index;
        bool lbListed = lOMotionWorld.Mobile.FlightAt(liIndex) != null;
        float lfStarted = Time.realtimeSinceStartup;

        while (lOMotionWorld.Mobile.FlightAt(liIndex) != null && Time.realtimeSinceStartup - lfStarted < 10f)
            yield return new WaitForSecondsRealtime(0.1f);

        float lfSeconds = Time.realtimeSinceStartup - lfStarted;

        if (!lbListed)
            fFail("flight", "the arrow was launched but is not on the flights' list");
        else if (lOMotionWorld.Mobile.FlightAt(liIndex) != null)
            fFail("flight", "the arrow still flies after 10 s");
        else
            fOk("flight", "an arrow from " + (liX8 >> 3) + "/" + (liY8 >> 3) + " heading " + liHeading + " ended after "
                + lfSeconds.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " s, off the flights' list");
    }

    /// <summary>
    /// A CREATURE PUT INTO THE WORLD JOINS AT ONCE (cleanup plan 2, phase D step W6): a copy of the nearest living creature,
    /// put as a creation trap puts its copy (UWObject.Clone, UWLevelLoader.PutAtTemplatePosition with put_at's range 4) on the
    /// nearest open tile within three of it with no body in it (a trap's template lies out of the way; the living one would
    /// fill every spot in reach), is in the core's actor list and among the motion world's bodies of its tile in the same frame - the gap the bridge
    /// UWMotionHost.NoteJustPlaced stood in for until W6 (the next copy of the same press found the spot free). Taken out
    /// again, it leaves the list.
    /// </summary>
    private IEnumerator fCreate()
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWSessionMotion lOHost = lOLoader != null ? UWMotionHost.Motion : null;
        UWCritter lOTemplate = fNearestCreature(c => !c.IsDead && c.Record != null && c.Record.Npc != null);

        if (lOTemplate == null || lOHost == null || lOLoader.CurrentLevel == null)
        {
            fSkip("create", "no living creature on this level");
            yield break;
        }

        UWNpc lONpc = lOTemplate.Record.Npc;
        UWTilePos lOFree = UWSpot.Nowhere.Tile;
        int liFloor = 0;
        List<UWMotionBody> lOInTile = new List<UWMotionBody>();

        for (int liRing = 1; liRing <= 3 && !lOFree.IsOnMap; liRing++)
        {
            for (int liDy = -liRing; liDy <= liRing && !lOFree.IsOnMap; liDy++)
            {
                for (int liDx = -liRing; liDx <= liRing && !lOFree.IsOnMap; liDx++)
                {
                    int liX = lONpc.TileX + liDx;
                    int liY = lONpc.TileY + liDy;

                    lOInTile.Clear();
                    lOHost.Mobile.GetBodiesInTile(liX, liY, lOInTile);

                    if (lOInTile.Count == 0 && lOHost.Mobile.TryGetTile(liX, liY, out int liType, out int liNibble, out int liTerrain)
                        && liType == 1 && liTerrain == 0)
                    {
                        lOFree = new UWTilePos(liX, liY);
                        liFloor = liNibble << 3;
                    }
                }
            }
        }

        if (!lOFree.IsOnMap)
        {
            fSkip("create", "no empty open tile within three of 0x" + lONpc.ID.ToString("X") + " on " + lONpc.TileX + "/" + lONpc.TileY);
            yield break;
        }

        UWObject lOCopy = UWObject.Clone(lONpc, lOLoader.CurrentLevel.Masterlist);

        if (lOCopy == null)
        {
            fFail("create", "no copy of 0x" + lONpc.ID.ToString("X"));
            yield break;
        }

        lOCopy.XPos = 4;
        lOCopy.YPos = 4;
        lOCopy.ZPos = liFloor;

        if (!lOLoader.PutAtTemplatePosition(lOCopy, lOFree.X, lOFree.Y, 4))
        {
            fFail("create", "the copy of 0x" + lONpc.ID.ToString("X") + " found no spot on the empty tile " + lOFree.X + "/" + lOFree.Y);
            yield break;
        }

        UWLevelActors lOActors = UWGameSession.Current.World.Actors;
        UWCreatureActor lOActor = lOActors.ActorOf(lOCopy);
        List<UWMotionBody> lOBodies = new List<UWMotionBody>();

        lOHost.Mobile.GetBodiesInTile(lOCopy.TileX, lOCopy.TileY, lOBodies);

        bool lbBody = lOActor != null && lOBodies.Exists(b => b.IsCreature && b.Index == lOActor.Index);
        string lsWhere = "0x" + lOCopy.ID.ToString("X") + " on " + lOCopy.TileX + "/" + lOCopy.TileY;

        lOLoader.RemoveObjectFromWorld(lOCopy);

        yield return null;
        yield return null;

        bool lbLeft = lOActor == null || !lOActors.Contains(lOActor);

        if (lOActor == null)
            fFail("create", lsWhere + " was placed but is not in the core's actor list in the same frame");
        else if (!lbBody)
            fFail("create", lsWhere + " is in the actor list but not among the bodies of its tile");
        else if (!lbLeft)
            fFail("create", lsWhere + " was taken out again but is still in the actor list");
        else
            fOk("create", lsWhere + " joined the actors and the tile's bodies in the same frame, left them when taken out");
    }

    /// <summary>How many of the nearest creatures the pick step tries until one's picture reaches beside its body.</summary>
    private const int PickCandidates = 8;

    /// <summary>The most pixels across and up that the pick step aims at in one frame.</summary>
    private const int PickSamplesPerAxis = 24;

    /// <summary>
    /// THE POINTER PICKS A CREATURE BY ITS PICTURE (decision D14 of cleanup plan 2, 2026-12-02; UWWorldPicker.
    /// fAddCreaturesByPicture): the camera turned level towards one of the nearest living creatures, rays from the eye
    /// through single pixels of its current frame as drawn. Every opaque pixel must give the creature among the
    /// measurement's hits - also where the ray passes beside its body's box, which is the rule's point - and no
    /// transparent pixel may. The pixels are read here from the frame itself, not through the picker. Nothing moves:
    /// the camera's rotation is put back in the same frame.
    /// </summary>
    private void fPick()
    {
        Camera lOCamera = Camera.main;

        if (lOCamera == null)
        {
            fFail("pick", "no camera");
            return;
        }

        List<UWCritter> lONear = new List<UWCritter>();

        foreach (UWCritter lOCritter in UWCritter.Active)
        {
            if (lOCritter != null && !lOCritter.IsDead)
                lONear.Add(lOCritter);
        }

        if (lONear.Count == 0)
        {
            fSkip("pick", "no living creature on this level");
            return;
        }

        Vector3 lOEye = lOCamera.transform.position;

        lONear.Sort((lOA, lOB) => Vector3.Distance(lOEye, lOA.BodyPosition).CompareTo(Vector3.Distance(lOEye, lOB.BodyPosition)));

        Quaternion lOBefore = lOCamera.transform.rotation;
        string lsLast = "none of the nearest " + Mathf.Min(PickCandidates, lONear.Count) + " shows a picture";

        try
        {
            for (int liAt = 0; liAt < lONear.Count && liAt < PickCandidates; liAt++)
            {
                UWCritterAnimator lOPicture = lONear[liAt].GetComponent<UWCritterAnimator>();

                if (lOPicture == null || !lOPicture.IsShown || lOPicture.Body == null || !lOPicture.Body.Met || lOPicture.Entity == null)
                    continue;

                Vector3 lOTowards = lOPicture.transform.position - lOEye;

                lOTowards.y = 0f;

                if (lOTowards.sqrMagnitude < 1f)
                    continue;

                lOCamera.transform.rotation = Quaternion.LookRotation(lOTowards);

                string lsName = lOPicture.Entity.ObjectData != null ? "id 0x" + lOPicture.Entity.ObjectData.ID.ToString("X") : "?";

                if (!fPickPixels(lOCamera, lOPicture, out int liDrawn, out int liDrawnMissed, out int liBeside, out int liEmpty,
                        out int liEmptyPicked))
                {
                    lsLast = lsName + ": its frame could not be read";
                    continue;
                }

                if (liDrawnMissed > 0 || liEmptyPicked > 0)
                {
                    fFail("pick", lsName + ": " + liDrawnMissed + " of " + liDrawn + " drawn pixels not picked, " + liEmptyPicked + " of "
                        + liEmpty + " empty pixels picked");
                    return;
                }

                lsLast = lsName + ": " + liDrawn + " drawn pixels picked, but none of them beside its body's box";

                if (liBeside > 0)
                {
                    if (!fPickShortcutsHold(out string lsShortcuts))
                    {
                        fFail("pick", lsShortcuts);
                        return;
                    }

                    fOk("pick", lsName + ": " + liDrawn + " drawn pixels all picked, " + liBeside + " of them beside its body's box; "
                        + liEmpty + " empty pixels, none picked; " + lsShortcuts + "; " + fPickCost());
                    return;
                }
            }
        }
        finally
        {
            lOCamera.transform.rotation = lOBefore;
        }

        fFail("pick", lsLast);
    }

    /// <summary>Rays through a grid of the frame's pixels; false when the frame cannot be read.</summary>
    private static bool fPickPixels(Camera pOCamera, UWCritterAnimator pOPicture, out int piDrawn, out int piDrawnMissed,
        out int piBeside, out int piEmpty, out int piEmptyPicked)
    {
        piDrawn = 0;
        piDrawnMissed = 0;
        piBeside = 0;
        piEmpty = 0;
        piEmptyPicked = 0;

        MeshFilter lOFilter = pOPicture.GetComponent<MeshFilter>();
        MeshRenderer lORenderer = pOPicture.GetComponent<MeshRenderer>();
        Material lOMaterial = lORenderer != null ? lORenderer.sharedMaterial : null;

        if (lOFilter == null || lOFilter.sharedMesh == null || lOMaterial == null)
            return false;

        Texture2D lOTexture = lOMaterial.HasProperty(UWShaderIds.MainTex) ? lOMaterial.mainTexture as Texture2D : null;

        if (lOTexture == null && lOMaterial.HasProperty(UWShaderIds.IndexTex))
            lOTexture = lOMaterial.GetTexture(UWShaderIds.IndexTex) as Texture2D;

        Vector3[] laVertices = lOFilter.sharedMesh.vertices;
        Vector2[] laUvs = lOFilter.sharedMesh.uv;

        if (lOTexture == null || !lOTexture.isReadable || laVertices.Length < 4 || laUvs.Length < 4)
            return false;

        // The frame's place in the atlas, in its pixels: 0 bottom left, 1 bottom right, 3 top left (UWCritterAnimator.fBuildMesh).
        int liLeft = Mathf.RoundToInt(laUvs[0].x * lOTexture.width);
        int liRight = Mathf.RoundToInt(laUvs[1].x * lOTexture.width);
        int liBottom = Mathf.RoundToInt(laUvs[0].y * lOTexture.height);
        int liTop = Mathf.RoundToInt(laUvs[3].y * lOTexture.height);

        if (liRight <= liLeft || liTop <= liBottom)
            return false;

        float lfCutoff = lOMaterial.HasProperty(UWShaderIds.Cutoff) ? lOMaterial.GetFloat(UWShaderIds.Cutoff) : 0.5f;
        int liStepX = Mathf.Max(1, (liRight - liLeft) / PickSamplesPerAxis);
        int liStepY = Mathf.Max(1, (liTop - liBottom) / PickSamplesPerAxis);
        Vector3 lOEye = pOCamera.transform.position;
        UWPickTarget lOTarget = pOPicture.GetComponent<UWPickTarget>();

        for (int liY = liBottom; liY < liTop; liY += liStepY)
        {
            for (int liX = liLeft; liX < liRight; liX += liStepX)
            {
                bool lbDrawn = lOTexture.GetPixel(liX, liY).a >= lfCutoff;

                // The pixel's middle on the quad, and where the shader draws it.
                float lfAcross = Mathf.Lerp(laVertices[0].x, laVertices[1].x, (liX + 0.5f - liLeft) / (liRight - liLeft));
                float lfUp = Mathf.Lerp(laVertices[0].y, laVertices[3].y, (liY + 0.5f - liBottom) / (liTop - liBottom));

                if (!UWWorldPicker.TryGetSpritePoint(pOPicture.transform, lfAcross, lfUp, out Vector3 lOWorld))
                    return false;

                Ray lORay = new Ray(lOEye, lOWorld - lOEye);
                bool lbPicked = false;

                foreach (UWWorldPicker.Hit lOHit in UWWorldPicker.Measure(lORay).Hits)
                {
                    if (lOHit.Entity == pOPicture.Entity)
                    {
                        lbPicked = true;
                        break;
                    }
                }

                if (lbDrawn)
                {
                    piDrawn++;

                    if (!lbPicked)
                        piDrawnMissed++;
                    else if (lOTarget != null && !UWPicker.MeetBody(lOTarget.Body, new UWVector3(lORay.origin.x, lORay.origin.y, lORay.origin.z),
                        new UWVector3(lORay.direction.x, lORay.direction.y, lORay.direction.z), UWWorldPicker.Range, out UWPickHit _))
                        piBeside++;
                }
                else
                {
                    piEmpty++;

                    if (lbPicked)
                        piEmptyPicked++;
                }
            }
        }

        return true;
    }

    private static UWCritter fNearestCreature(Predicate<UWCritter> pfWhich)
    {
        Camera lOCamera = Camera.main;
        UWCritter lOBest = null;
        float lfBest = float.MaxValue;

        if (lOCamera == null)
            return null;

        foreach (UWCritter lOCritter in UWCritter.Active)
        {
            if (lOCritter == null || !pfWhich(lOCritter))
                continue;

            float lfDistance = Vector3.Distance(lOCamera.transform.position, lOCritter.BodyPosition);

            if (lfDistance < lfBest)
            {
                lfBest = lfDistance;
                lOBest = lOCritter;
            }
        }

        return lOBest;
    }

    /// <summary>
    /// THE USE FROM THE PACK AND THE USE-ON MODE (cleanup plan 2 phase E2, E7-0, 2026-12-10; the safety net before the
    /// use paths of both games become one): a torch put into the pack is used through the game's carried use of today (the
    /// first game's UWCarriedItemUse from the classic panel or the modern bags, the second game's classic page through
    /// ModernUse) - one piece of it burns in a free hand and the unlit one is used up; used again the burning one goes out;
    /// then it leaves the inventory (a full pack lends its last slot for the step). A lockpick put into the pack is used the
    /// same way: the use-on mode waits for its target (the first game's use mode, the second game's UseThing, or the
    /// modern bags' use in either), Escape's way lets it go, and the lockpick is still carried; then it leaves too. The
    /// key on a locked door is not here: the automatic key is the modern scheme's and the player's switch, and the lock
    /// rules have their self-checks.
    /// </summary>
    private IEnumerator fUse()
    {
        UWInventoryModel lOModel = mbUw2
            ? (UWSessionControllerUw2.Current.Inventory)
            : (UWScene.Inventory != null ? UWScene.Inventory.Model : null);

        if (lOModel == null)
        {
            fFail("use", "no inventory");
            yield break;
        }

        // A full pack lends its last slot for the step and gets it back at the end.
        int liLent = lOModel.Backpack.Length - 1;
        UWObject lOLent = null;

        if (Array.IndexOf(lOModel.Backpack, null) < 0)
        {
            lOLent = lOModel.Backpack[liLent];
            lOModel.Backpack[liLent] = null;
        }

        List<string> lOProblems = new List<string>();
        string lsLight = "the torch was not lit";

        // The light: lit, ONE piece of it goes burning into a free hand (UWItemUse.ToggleLight) and the unlit one is used
        // up; used again the burning one goes out where it lies.
        UWObject lOTorch = new UWObject((ushort)UWObjectIds.Torch) { Quality = SmokeTorchQuality };
        HashSet<UWObject> lOWorn = new HashSet<UWObject>(lOModel.EquipSlots.Where(pOItem => pOItem != null));

        lOModel.TryAddToBackpack(lOTorch);

        bool lbUsed = fSmokeUseCarried(lOTorch);

        yield return new WaitForSecondsRealtime(0.3f);

        UWObject lOLit = lOModel.EquipSlots.FirstOrDefault(pOItem => pOItem != null && !lOWorn.Contains(pOItem)
            && pOItem.ID == UWObjectIds.Torch + UWObjectIds.LitLightOffset);

        if (!lbUsed)
            lOProblems.Add("the torch's use was refused");
        else if (lOLit == null)
            lOProblems.Add("no burning torch came into a hand");
        else if (Array.IndexOf(lOModel.Backpack, lOTorch) >= 0)
            lOProblems.Add("the unlit torch was not used up");

        if (lOLit != null)
        {
            fSmokeUseCarried(lOLit);

            yield return new WaitForSecondsRealtime(0.3f);

            if (lOLit.ID != UWObjectIds.Torch)
                lOProblems.Add("the torch did not go out (id 0x" + lOLit.ID.ToString("X") + ")");
            else
                lsLight = "a torch from the pack lit into a hand and put out";

            if (!lOModel.RemoveItem(lOLit))
                lOProblems.Add("the torch in the hand was not carried any more");
        }

        lOModel.RemoveItem(lOTorch);

        // The use-on mode.
        UWObject lOPick = new UWObject((ushort)UWObjectMechanics.LockpickObjectId);
        string lsOnCarried = "nothing said";

        if (!lOModel.TryAddToBackpack(lOPick))
            lOProblems.Add("the pack had no free slot for a lockpick");
        else
        {
            // The player's mouse must not reach the run: a click elsewhere ends the wait (fKeys).
            string lsDevicesOn = fBackgroundDevicesOn();

            if (lsDevicesOn.Length > 0)
                lOProblems.Add("the system's devices ran without the focus (" + lsDevicesOn + ")");

            fSmokeUseCarried(lOPick);

            yield return new WaitForSecondsRealtime(0.3f);

            bool lbWaits = fSmokeUseOnWaits();

            fSmokeLetUseOnGo();

            yield return new WaitForSecondsRealtime(0.3f);

            if (!lbWaits)
                lOProblems.Add("the lockpick's use did not wait for a target");

            if (fSmokeUseOnWaits())
                lOProblems.Add("the use-on mode still waits after Escape's way");

            // THE CLICK ON A CARRIED THING (cleanup plan 2 E7d: UWPlayerUseOn's sequence and the game's row): the pick
            // on itself finds no lock, says so and the mode ends.
            fSmokeUseCarried(lOPick);

            yield return new WaitForSecondsRealtime(0.3f);

            long llSaidBefore = fSaidCount();

            UWPlayerUseOn.Current.ApplyOnCarried(lOPick);

            if (fSmokeUseOnWaits())
                lOProblems.Add("the use-on mode still waits after its click on a carried thing");

            if (fSaidCount() > llSaidBefore)
                lsOnCarried = fLastSaid();
            else
                lOProblems.Add("the lockpick on a carried thing said nothing");

            if (!lOModel.RemoveItem(lOPick))
                lOProblems.Add("the lockpick was not carried after the mode");
        }

        // THE ANVIL'S REPAIR (cleanup plan 2 E7e: UWPlayerUse.Repair over the game's seat): a worn hand axe in the pack is
        // estimated and the question is up; the no ends it with the axe as it was. The attempt itself is not made here: it
        // passes game time and may destroy the axe (its rolls have their self-checks).
        UWObject lOAxe = new UWObject(SmokeAxeId) { Quality = SmokeAxeQuality };
        string lsRepair = "nothing asked";

        if (!lOModel.TryAddToBackpack(lOAxe))
            lOProblems.Add("the pack had no free slot for an axe");
        else
        {
            long llSaidBefore = fSaidCount();

            UWPlayerUse.Current.Repair(lOAxe);

            yield return new WaitForSecondsRealtime(0.3f);

            if (fSmokeIsAsking())
            {
                lsRepair = "the anvil asked '" + fSmokeQuestion() + "'";

                fSmokeAnswerNo();

                yield return new WaitForSecondsRealtime(0.3f);

                if (fSmokeIsAsking())
                    lOProblems.Add("the repair's question stayed up after the no");
            }
            else
                lOProblems.Add("the anvil asked nothing for a worn axe"
                    + (fSaidCount() > llSaidBefore ? " and said '" + fLastSaid() + "'" : ""));

            if (lOAxe.Quality != SmokeAxeQuality)
                lOProblems.Add("the axe's quality changed after the no (" + lOAxe.Quality + ")");

            if (!lOModel.RemoveItem(lOAxe))
                lOProblems.Add("the axe was not carried after the no");
        }

        if (lOLent != null)
        {
            lOModel.Backpack[liLent] = lOLent;
            lOModel.NotifyChanged();
        }

        // THE REACH FROM THE MOTION CORE (cleanup plan 2 E7f, D41: UWPlayerReach): the player's own spot is reached, a spot
        // thirteen eighths away is out of the hand's range and within the pole's, and the spot is the core's (its tile).
        UWGameSession lOSession = UWGameSession.Current;
        string lsReach = "no motion core";

        if (!UWPlayerReach.TryGetPlayerGrid(lOSession, out int liReachX, out int liReachY, out int liReachZ))
            lOProblems.Add("the reach found no motion core");
        else
        {
            UWPlayerMotion lOCore = lOSession.PlayerState.Motion;

            lsReach = "the reach measures from " + (liReachX >> 3) + "/" + (liReachY >> 3) + " eighth " + (liReachX & 7) + "/" + (liReachY & 7)
                + " at zpos " + liReachZ;

            if ((liReachX >> 3) != lOCore.TileX || (liReachY >> 3) != lOCore.TileY || liReachZ != lOCore.FeetZPos)
                lOProblems.Add("the reach's place is not the motion core's (" + lsReach + ")");

            if (UWPlayerReach.ForUse(lOSession, liReachX, liReachY, liReachZ, false) != UWPlayerReach.Result.Reached)
                lOProblems.Add("the player's own spot is not within the hand's reach");

            if (!UWPlayerReach.HasTelekinesis(lOSession))
            {
                if (UWPlayerReach.ForUse(lOSession, liReachX + 13, liReachY, liReachZ, false) != UWPlayerReach.Result.OutOfRange)
                    lOProblems.Add("thirteen eighths away is within the hand's reach");

                if (UWPlayerReach.ForUse(lOSession, liReachX + 13, liReachY, liReachZ, true) == UWPlayerReach.Result.OutOfRange)
                    lOProblems.Add("thirteen eighths away is out of the pole's reach");

                if (UWPlayerReach.ForTake(lOSession, liReachX + 13, liReachY, liReachZ) != UWPlayerReach.Result.OutOfRange)
                    lOProblems.Add("thirteen eighths away is within the take's reach");
            }
        }

        string lsSaid = lsLight + "; a lockpick's use-on mode waited and was let go; on a carried thing it said '" + lsOnCarried + "'; "
            + lsRepair + "; " + lsReach
            + (lOLent != null ? " (a full pack lent a slot)" : "");

        if (lOProblems.Count == 0)
            fOk("use", lsSaid);
        else
            fFail("use", string.Join("; ", lOProblems));
    }

    /// <summary>A torch's quality with light left (0 is burned out).</summary>
    private const int SmokeTorchQuality = 40;

    /// <summary>The hand axe, object 0 of both games, and a worn quality for the repair's estimate.</summary>
    private const ushort SmokeAxeId = 0;

    private const int SmokeAxeQuality = 20;

    /// <summary>The game's yes/no question: up, its text, and the no.</summary>
    private bool fSmokeIsAsking()
    {
        return mbUw2 ? UWGameScreenUw2.IsAskingYesNo : UWScene.Interaction.IsAskingYesNo;
    }

    private string fSmokeQuestion()
    {
        return mbUw2 ? (UWGameScreenUw2.Current != null ? UWGameScreenUw2.Current.ModernYesNoQuestion : null) : UWScene.Interaction.YesNoQuestion;
    }

    /// <summary>The no as a key gives it (G-f5, D185): a mouse answer waits for every real button to be up, and one held
    /// down at that moment (or let go while the window was out of focus) kept the question's hold and failed every later
    /// step. The buttons' rule is the self-check's (SessionUseChecks).</summary>
    private void fSmokeAnswerNo()
    {
        if (mbUw2)
            UWGameScreenUw2.Current.ModernAnswerYesNo(false, false);
        else
            UWScene.Interaction.AnswerYesNo(false, false);
    }

    /// <summary>The game's carried use of today: the first game's from the classic panel or the modern bags by the scheme,
    /// the second game's as from its classic page.</summary>
    private bool fSmokeUseCarried(UWObject pOItem)
    {
        if (mbUw2)
            return UWGameScreenUw2.Current != null && UWGameScreenUw2.Current.ModernUse(pOItem);

        return UWCarriedItemUse.Use(UWScene.ItemDrag, pOItem, UWControlScheme.Ui.Policy.InventoryOnFrame
            ? UWCarriedItemUse.Context.ClassicPanel : UWCarriedItemUse.Context.ModernBags);
    }

    /// <summary>A carried thing waits for what it is used on (UWPlayerUseOn: in the modern bags or on the game's pointer).</summary>
    private bool fSmokeUseOnWaits()
    {
        return UWPlayerUseOn.Current.IsWaiting;
    }

    /// <summary>Escape's way out of the use-on mode.</summary>
    private void fSmokeLetUseOnGo()
    {
        UWPlayerUseOn.Current.Cancel();
    }

    private IEnumerator fTakeAndPutDown()
    {
        UWEntityInfo lOThing = fNearestPickable();

        if (lOThing == null)
        {
            fSkip("take", "nothing to pick up on this level");
            yield break;
        }

        string lsName = lOThing.ObjectData != null ? "id 0x" + lOThing.ObjectData.ID.ToString("X") : "?";

        if (mbUw2)
        {
            UWWorldViewUw2 lOView = UWWorldViewUw2.Current;
            UWInventoryModel lOInventory = UWSessionControllerUw2.Current.Inventory;

            if (lOView == null || lOInventory == null)
            {
                fFail("take", "no world view or inventory");
                yield break;
            }

            // The second game measures the reach from the view: out of it, the player goes to the thing's tile first.
            bool lbTaken = lOView.TakeToPointer(lOThing);

            if (!lbTaken)
            {
                UWTilePos lOAt = UWScene.LevelLoader.WorldPositionToTile(lOThing.transform.position);

                UWScene.LevelLoader.Travel(UWTravelTarget.NowTo(0, lOAt.X, lOAt.Y));
                yield return new WaitForSecondsRealtime(1f);

                lbTaken = lOThing != null && lOView.TakeToPointer(lOThing);
            }

            if (!lbTaken)
            {
                fFail("take", lsName + " was not taken, also from its own tile (weight or a count asked)");
                yield break;
            }

            yield return new WaitForSecondsRealtime(0.3f);

            // Into the pack or a bag in it (a full pack has eight things in its slots).
            UWObject lOCarried = lOInventory.TakeCursorItem();

            if (lOCarried != null && lOInventory.TryStoreAnywhere(lOCarried))
                fOk("take", lsName + " taken and put into the pack");
            else
                fFail("take", lsName + " taken, but it could not go into the pack or a bag");

            yield break;
        }

        UWInventory lOPack = UWScene.Inventory;

        // The session's hand measures the reach (UWSessionHand.Take, G-f3e-1): out of it, the player goes to the thing's
        // tile first, as the second game's.
        bool lbTakenUw1 = UWHandSceneUw1.TakeWithoutAsking(lOThing, UWSessionHand.WholeStack, UWTakeDestination.Pointer);

        if (!lbTakenUw1)
        {
            UWTilePos lOAt = UWScene.LevelLoader.WorldPositionToTile(lOThing.transform.position);

            UWScene.LevelLoader.Travel(UWTravelTarget.NowTo(0, lOAt.X, lOAt.Y));
            yield return new WaitForSecondsRealtime(1f);

            lbTakenUw1 = lOThing != null && UWHandSceneUw1.TakeWithoutAsking(lOThing, UWSessionHand.WholeStack, UWTakeDestination.Pointer);
        }

        if (!lbTakenUw1)
        {
            fFail("take", lsName + " was not taken, also from its own tile");
            yield break;
        }

        yield return new WaitForSecondsRealtime(0.3f);

        // Put down from the bottom of the view window's middle (UWSessionHand.DropOrThrow: below the throw row).
        UWDropOutcome leDropped = lOPack.CursorItem != null && UWHandSceneUw1.Hand != null
            ? UWHandSceneUw1.Hand.DropOrThrow(86, 0) : UWDropOutcome.Nothing;
        bool lbDropped = leDropped == UWDropOutcome.Dropped || leDropped == UWDropOutcome.Thrown;

        if (lbDropped)
        {
            fOk("take", lsName + " taken and put down again in front of the player");
            yield break;
        }

        // No room ahead (a wall): into the pack or a bag in it instead.
        UWObject lOHeld = lOPack.TakeCursorItem();

        if (UWScene.ItemDrag != null)
            UWScene.ItemDrag.SmokeEndEmptyDrag();

        if (lOHeld != null && lOPack.TryStoreAnywhere(lOHeld))
            fOk("take", lsName + " taken; no room ahead to put it down, so into the pack");
        else
            fFail("take", lsName + " taken, but it could neither be put down nor stored" + (lOHeld != null && lOPack.CursorItem == null ? " (lost from the pointer)" : ""));
    }

    /// <summary>
    /// A THEFT SEEN (phase E2 step E9-0, the net for E9a): a thing in the world that can have an owner, owned for the step by
    /// the race of a creature that sees its spot (not hostile, its attitude not locked), reported as grabbed through the
    /// game's own entry (UWPlayerUse.ReportGrabbed, as the pickup does): the witness loses one step of goodwill and the
    /// owner is cleared (the race is within both games' limits, 0x1B and 0x1D). The second game also its player_did_bad: a
    /// creature that sees the player's spot, angered by its race as the owner. Everything is set back afterwards (the
    /// owner, every creature's attitude), so the steps after it meet the level as it was.
    /// </summary>
    private IEnumerator fTheft()
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWDataImport.DataImport lOData = lOLoader != null ? lOLoader.UWDataImporter : null;

        if (lOData == null || lOData.CommonObjectProperties == null || lOData.ObjectClassProperties == null || UWPlayerUse.Current == null)
        {
            fSkip("theft", "no world");
            yield break;
        }

        UWObject lOThing = null;
        UWCritter lOWitness = null;
        int liRace = 0;

        foreach (UWEntityInfo lOEntity in lOLoader.GetWorldEntities())
        {
            UWObject lOObject = lOEntity != null ? lOEntity.ObjectData : null;

            if (lOObject == null || !lOEntity.CanBePickedUp
                || !lOData.CommonObjectProperties.TryGet(lOObject.ID, out UWCommonObjectProperties.Entry lOEntry) || !lOEntry.CanHaveOwner)
                continue;

            lOWitness = fTheftWitness(lOData, (lOObject.TileX << 3) + lOObject.XPos, (lOObject.TileY << 3) + lOObject.YPos,
                UWCritterRules.GetTheftSightZ(lOObject.ZPos, lOEntry.Height), out liRace);

            if (lOWitness != null)
            {
                lOThing = lOObject;
                break;
            }
        }

        if (lOThing == null)
        {
            fSkip("theft", "no ownable thing that a creature sees");
            yield break;
        }

        Dictionary<UWCritter, int> lOAttitudes = fAttitudes();
        int liOwnerBefore = lOThing.Owner;
        int liWitnessBefore = lOWitness.Actor.Attitude;

        lOThing.Owner = (ushort)liRace;
        UWPlayerUse.Current.ReportGrabbed(lOThing);
        yield return null;

        int liWitnessAfter = lOWitness.Actor.Attitude;
        int liOwnerAfter = lOThing.Owner;
        int liLowered = fLowered(lOAttitudes);

        lOThing.Owner = (ushort)liOwnerBefore;
        fSetAttitudes(lOAttitudes);

        string lsTheft = "id 0x" + lOThing.ID.ToString("X") + " at " + lOThing.TileX + "/" + lOThing.TileY + " owned by race " + liRace
            + ", seen by a creature at " + lOWitness.Record.TileX + "/" + lOWitness.Record.TileY + ": its attitude " + liWitnessBefore + " to "
            + liWitnessAfter + ", " + liLowered + " angered, the owner afterwards " + liOwnerAfter;

        if (liWitnessAfter != liWitnessBefore - 1 || liOwnerAfter != 0)
        {
            fFail("theft", lsTheft);
            yield break;
        }

        if (!mbUw2)
        {
            fOk("theft", lsTheft);
            yield break;
        }

        // player_did_bad: the player is the stolen thing, seen at his spot.
        UWSpot lOPlayer = UWScene.World != null ? UWGameSession.Current.World.LevelWorld.Player.FloorSpot : UWSpot.Nowhere;
        UWCommonObjectProperties.Entry lOAdventurer;
        int liPlayerHeight = lOData.CommonObjectProperties.TryGet(UWObjectMechanics.AdventurerObjectId, out lOAdventurer) ? lOAdventurer.Height : 0;
        int liPlayerRace = 0;
        UWCritter lOSeesPlayer = lOPlayer.IsOnMap
            ? fTheftWitness(lOData, lOPlayer.EighthsX, lOPlayer.EighthsY, UWCritterRules.GetTheftSightZ(lOPlayer.ZPos, liPlayerHeight), out liPlayerRace)
            : null;

        if (lOSeesPlayer == null)
        {
            fOk("theft", lsTheft + "; player_did_bad not tried, no creature sees the player");
            yield break;
        }

        lOAttitudes = fAttitudes();
        liWitnessBefore = lOSeesPlayer.Actor.Attitude;
        UWTheftRules.PlayerDidBad(UWGameSession.Current.World.LevelWorld, liPlayerRace, UWGameScreenUw2.Say);
        yield return null;
        liWitnessAfter = lOSeesPlayer.Actor.Attitude;
        liLowered = fLowered(lOAttitudes);
        fSetAttitudes(lOAttitudes);

        string lsBad = "; player_did_bad by race " + liPlayerRace + ": a creature at " + lOSeesPlayer.Record.TileX + "/" + lOSeesPlayer.Record.TileY
            + " from " + liWitnessBefore + " to " + liWitnessAfter + ", " + liLowered + " angered";

        if (liWitnessAfter == liWitnessBefore - 1)
            fOk("theft", lsTheft + lsBad);
        else
            fFail("theft", lsTheft + lsBad);
    }

    /// <summary>A creature that would mind a theft of its race at the spot and sees it: alive, not hostile, its attitude not
    /// locked, a race an owner can name (not the first game's knights, who forgive the player one of theirs).</summary>
    private UWCritter fTheftWitness(UWDataImport.DataImport pOData, int piX8, int piY8, int piZ, out int piRace)
    {
        piRace = 0;

        foreach (UWCritter lOCritter in UWCritter.Active)
        {
            UWCreatureActor lOActor = lOCritter != null ? lOCritter.Actor : null;
            UWEntityInfo lOInfo = lOCritter != null ? lOCritter.GetComponent<UWEntityInfo>() : null;

            if (lOActor == null || lOActor.IsDead || lOActor.IsAttitudeLocked || lOActor.Attitude == 0 || lOInfo == null || lOInfo.ObjectData == null
                || !pOData.ObjectClassProperties.TryGetCritter(lOInfo.ObjectData.ID, out UWObjectClassProperties.Critter lOKind))
                continue;

            int liRace = lOKind.GenericNameIndex;

            if (liRace <= 0 || liRace > UWCritterRules.TheftOwnerRaceMask || (!mbUw2 && liRace == UWCritterRules.TheftKnightOwner)
                || !lOActor.CanSeeTheftAt(piX8, piY8, piZ))
                continue;

            piRace = liRace;

            return lOCritter;
        }

        return null;
    }

    private static Dictionary<UWCritter, int> fAttitudes()
    {
        Dictionary<UWCritter, int> lOAttitudes = new Dictionary<UWCritter, int>();

        foreach (UWCritter lOCritter in UWCritter.Active)
            if (lOCritter != null && lOCritter.Actor != null && lOCritter.Record != null)
                lOAttitudes[lOCritter] = lOCritter.Record.Attitude;

        return lOAttitudes;
    }

    private static int fLowered(Dictionary<UWCritter, int> pOBefore)
    {
        int liLowered = 0;

        foreach (KeyValuePair<UWCritter, int> lOPair in pOBefore)
            if (lOPair.Key != null && lOPair.Key.Record != null && lOPair.Key.Record.Attitude < lOPair.Value)
                liLowered++;

        return liLowered;
    }

    private static void fSetAttitudes(Dictionary<UWCritter, int> pOAttitudes)
    {
        foreach (KeyValuePair<UWCritter, int> lOPair in pOAttitudes)
            if (lOPair.Key != null && lOPair.Key.Record != null && lOPair.Key.Record.Attitude != lOPair.Value)
                lOPair.Key.Record.Attitude = lOPair.Value;
    }

    private static UWEntityInfo fNearestPickable()
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        Camera lOCamera = Camera.main;
        UWEntityInfo lOBest = null;
        float lfBest = float.MaxValue;

        if (lOLoader == null || lOCamera == null)
            return null;

        foreach (UWEntityInfo lOEntity in lOLoader.GetWorldEntities())
        {
            if (lOEntity == null || !lOEntity.CanBePickedUp || lOEntity.ObjectData == null || lOEntity.ObjectData.HasQuantity)
                continue;

            float lfDistance = Vector3.Distance(lOCamera.transform.position, lOEntity.transform.position);

            if (lfDistance < lfBest)
            {
                lfBest = lfDistance;
                lOBest = lOEntity;
            }
        }

        return lOBest;
    }

    /// <summary>The conversation in the classic scheme (phase F step F-0: the classic answer scroll pages a long text with
    /// [MORE], the modern answers show it whole), then the scheme as it was.</summary>
    private IEnumerator fTalk()
    {
        UWControlScheme lOScheme = UWControlScheme.Shared;
        UWControlScheme.SchemeEnum leBefore = lOScheme != null ? lOScheme.Current : UWControlScheme.SchemeEnum.Original;

        if (lOScheme != null && leBefore != UWControlScheme.SchemeEnum.Original)
        {
            lOScheme.Choose(UWControlScheme.SchemeEnum.Original);
            yield return new WaitForSecondsRealtime(1.5f);
        }

        yield return fTalkInClassic();

        if (lOScheme != null && lOScheme.Current != leBefore)
        {
            lOScheme.Choose(leBefore);
            yield return new WaitForSecondsRealtime(1.5f);
        }
    }

    private IEnumerator fTalkInClassic()
    {
        if (mbUw2)
        {
            yield return fTalkUw2();
            yield break;
        }

        UWCritter lOPartner = fNearestCreature(c => !c.IsDead && c.Record != null && c.Record.Npc != null
            && c.Record.Npc.NPCwhoami > 0 && c.Record.Npc.NPCwhoami < 255);

        if (lOPartner == null)
        {
            fSkip("talk", "nobody with a conversation on this level");
            yield break;
        }

        int liWhoami = lOPartner.Record.Npc.NPCwhoami;

        if (!UWScene.Interaction.TryTalkToNpcData(lOPartner.Record.Npc) || !UWConversationController.IsAnyOpen)
        {
            fSkip("talk", "whoami " + liWhoami + " did not answer (hostile or busy)");
            yield break;
        }

        yield return new WaitForSecondsRealtime(1f);
        yield return fShot("talk");
        yield return fConversationPaging(() => UWScene.ConversationController != null && UWScene.ConversationController.IsLookPaging);

        UWConversationController lOController = UWScene.ConversationController;
        UWConversationSession lOSession = lOController != null ? lOController.Session : null;
        string lsAnswer = "no answers";

        if (lOSession != null && lOSession.Choices.Count > 0 && !lOSession.IsAskingText)
        {
            lOSession.Choose(1);
            lsAnswer = "answer 1 chosen";

            yield return new WaitForSecondsRealtime(0.5f);
        }

        string lsError = lOSession != null ? lOSession.Error : null;

        if (lOController != null)
            lOController.Close();

        yield return new WaitForSecondsRealtime(0.5f);

        if (!string.IsNullOrEmpty(lsError))
            fFail("talk", "whoami " + liWhoami + ": " + lsError);
        else if (UWConversationController.IsAnyOpen)
            fFail("talk", "whoami " + liWhoami + ": the conversation did not close");
        else
            fOk("talk", "whoami " + liWhoami + ", " + lsAnswer + ", closed");
    }

    /// <summary>The second game's conversation: opened with the nearest partner who talks, the first answer chosen,
    /// closed at once (UWConversationScreenUw2.Close), its hold gone a moment later.</summary>
    /// <summary>
    /// A BARTER IN THE SECOND GAME (fewer hand tests T1, 2026-12-16; the smoke list's S5 by hand until then): in the open
    /// conversation the partner lays out his goods (setup_to_barter, as his conversation calls it), a good from the
    /// backpack is dropped on the player's first slot as the screen's drag does (DropOnPlayerSlot), the partner's first good
    /// marked, and the offer made (do_offer, its lines the conversation's string 0). Whatever the partner decides it must
    /// hold together: taken - the deal is carried out at once and the good leaves the slot for his chain (or stays marked
    /// when he refuses it); refused - the good is still in the slot. A good still in the slot goes back to the backpack, so nothing drops
    /// when the conversation closes. The partner's own goods go back to him on the close, as in play.
    /// </summary>
    private IEnumerator fBarterUw2(UWConversationSession pOSession)
    {
        UWConversationTrade lOTrade = pOSession != null ? pOSession.Trade : null;
        UWInventoryModel lOModel = UWSessionControllerUw2.Current != null ? UWSessionControllerUw2.Current.Inventory : null;

        if (lOTrade == null || lOModel == null || pOSession.Npc == null)
        {
            fSkip("barter", "no trade or no inventory");
            yield break;
        }

        pOSession.CallUnknown("setup_to_barter", 0, Array.Empty<int>(), Array.Empty<int>(), null);

        yield return new WaitForSecondsRealtime(0.3f);

        int liHis = Array.FindIndex(lOTrade.NpcItems, pOItem => pOItem != null);
        UWObject lOGood = null;

        for (int liSlot = 0; liSlot < lOModel.Backpack.Length && lOGood == null; liSlot++)
        {
            UWObject lOCandidate = lOModel.Backpack[liSlot];

            if (lOCandidate == null || !lOModel.RemoveItem(lOCandidate))
                continue;

            if (lOTrade.DropOnPlayerSlot(0, lOCandidate) == null)
                lOGood = lOCandidate;
            else
                lOModel.TryAddToBackpack(lOCandidate);
        }

        if (lOGood == null)
        {
            pOSession.CallUnknown("do_decline", 0, Array.Empty<int>(), Array.Empty<int>(), null);
            fSkip("barter", "no good in the backpack a trade slot takes");
            yield break;
        }

        if (liHis >= 0 && !lOTrade.NpcSelected[liHis])
            lOTrade.ToggleNpcSelected(liHis);

        yield return fShot("barter");

        // An accepted deal is carried out at once (CallUnknown swaps right after a trade function, as the original does).
        int liTaken = pOSession.CallUnknown("do_offer", 0, new[] { 0, 0, 0, 0, 0 }, Array.Empty<int>(), null);

        yield return new WaitForSecondsRealtime(0.5f);

        string lsText = "his goods " + lOTrade.NpcItems.Count(pOItem => pOItem != null) + ", offered id 0x" + lOGood.ID.ToString("X")
            + (liHis >= 0 ? " for his id 0x" + lOTrade.NpcItems[liHis].ID.ToString("X") : " for nothing");
        string lsWrong = null;

        if (liTaken == 1)
        {
            lsText += ", taken";

            bool lbHis = pOSession.Npc.Contents != null && pOSession.Npc.Contents.Contains(lOGood);
            bool lbKept = lOTrade.PlayerItems[0] == lOGood && lOTrade.PlayerSelected[0];

            if (lOTrade.PendingSwap)
                lsWrong = "taken, but the swap still waits";
            else if (!lbHis && !lbKept)
                lsWrong = "taken, but the good is neither his nor left marked in the slot";
            else
                lsText += lbHis ? ", the good is his" : ", the good stayed (he does not take it)";
        }
        else
        {
            lsText += ", refused (" + liTaken + ")";

            if (lOTrade.PlayerItems[0] != lOGood)
                lsWrong = "refused, but the good left the slot";
        }

        if (lOTrade.PlayerItems[0] == lOGood)
        {
            lOTrade.TakeFromPlayerSlot(0);
            lOModel.TryAddToBackpack(lOGood);
        }

        if (!string.IsNullOrEmpty(pOSession.Error))
            lsWrong = (lsWrong != null ? lsWrong + "; " : "") + pOSession.Error;

        if (lsWrong != null)
            fFail("barter", lsText + "; " + lsWrong);
        else
            fOk("barter", lsText);
    }

    private IEnumerator fTalkUw2()
    {
        UWGameScreenUw2 lOScreen = UWGameScreenUw2.Current;
        UWCritter lOPartner = fNearestCreature(c => !c.IsDead && c.Record != null && c.Record.Npc != null
            && c.Record.Npc.NPCwhoami > 0 && c.Record.Npc.NPCwhoami < 255);

        if (lOScreen == null || lOPartner == null)
        {
            fSkip("talk", "nobody with a conversation on this level");
            yield break;
        }

        int liWhoami = lOPartner.Record.Npc.NPCwhoami;
        UWEntityInfo lOEntity = null;

        foreach (UWEntityInfo lOCandidate in UWScene.LevelLoader.GetWorldEntities())
        {
            if (lOCandidate != null && lOCandidate.ObjectData == lOPartner.Record.Npc)
            {
                lOEntity = lOCandidate;
                break;
            }
        }

        if (lOEntity == null)
        {
            fSkip("talk", "whoami " + liWhoami + " has no world thing");
            yield break;
        }

        UWSessionControllerUw2.Current.TalkTo(lOEntity);

        yield return new WaitForSecondsRealtime(1f);

        UWConversationScreenUw2 lOConversation = UWConversationScreenUw2.Current;

        if (!UWConversationScreenUw2.IsOpen || lOConversation == null)
        {
            fSkip("talk", "whoami " + liWhoami + " did not answer (hostile or busy)");
            yield break;
        }

        yield return fShot("talk");
        yield return fConversationPaging(() => UWConversationScreenUw2.IsLookPaging);

        UWConversationSession lOSession = lOConversation.View != null ? lOConversation.View.Session : null;
        string lsAnswer = "no answers";

        yield return fBarterUw2(lOSession);

        if (lOSession != null && lOSession.Choices.Count > 0 && !lOSession.IsAskingText)
        {
            lOSession.Choose(1);
            lsAnswer = "answer 1 chosen";

            yield return new WaitForSecondsRealtime(0.5f);
        }

        string lsError = lOSession != null ? lOSession.Error : null;

        lOConversation.Close();

        yield return new WaitForSecondsRealtime(0.5f);

        if (!string.IsNullOrEmpty(lsError))
            fFail("talk", "whoami " + liWhoami + ": " + lsError);
        else if (UWConversationScreenUw2.IsOpen)
            fFail("talk", "whoami " + liWhoami + ": the conversation did not close");
        else if (UWGameClock.IsHeldBy(UWGameClock.ConversationHold))
            fFail("talk", "whoami " + liWhoami + ": closed, but its hold on the clock stands");
        else
            fOk("talk", "whoami " + liWhoami + ", " + lsAnswer + ", closed");
    }

    // ------------------------------------------------- The interface

    /// <summary>The interface's pieces in the classic scheme, then the modern one, then the scheme as it was.</summary>
    private IEnumerator fInterface()
    {
        UWControlScheme lOScheme = UWControlScheme.Shared;

        if (lOScheme == null)
        {
            fFail("interface", "no control scheme");
            yield break;
        }

        UWControlScheme.SchemeEnum leBefore = lOScheme.Current;

        if (leBefore != UWControlScheme.SchemeEnum.Original)
        {
            lOScheme.Choose(UWControlScheme.SchemeEnum.Original);
            yield return new WaitForSecondsRealtime(1.5f);
        }

        yield return fPanel();
        yield return fCompass();
        yield return fYesNoHold();
        yield return fLook();
        yield return fPaging("paging");
        yield return fBackToTileAfter(fCount());
        yield return fMap();
        yield return fOptions();
        yield return fSaveName();

        if (mbUw2)
            yield return fSaveTypedUw2();

        yield return fHelp();
        yield return fModern();

        if (lOScheme.Current != leBefore)
        {
            lOScheme.Choose(leBefore);
            yield return new WaitForSecondsRealtime(1.5f);
        }

        if (lOScheme.Current == leBefore)
            fOk("scheme", "back to " + leBefore);
        else
            fFail("scheme", "wanted " + leBefore + " back, is " + lOScheme.Current);
    }

    /// <summary>The clock stands free after a step, or the step failed (a hold left behind freezes the world).</summary>
    /// <summary>One paragraph, about three pages of the classic scroll at the original's 320.</summary>
    private const string PagedParagraph = "The smoke run reads a long text to see the scroll wait. It tells of a gate, a stair and a hall, "
        + "of a lantern that went out, of a door that would not open and of a key found under a stone. It goes on about the "
        + "water that ran along the walls, the bats above, the rats below and the long way back to the light, and it ends "
        + "only when everything has been said twice over, the gate, the stair, the hall and the lantern once more. ";

    /// <summary>
    /// The paragraph four times, its last word marking the end: several pages in any window (2026-12-14). Classic Wide
    /// widens the first game's scroll by the window's shape, not its pixels (UWClassicWide: columns = width / height x
    /// 240 - 320, 4K at 16:9 as 1080p) - 1.4 times at 16:9, 2.8 at 32:9 -, and with the user's Classic Wide on the single
    /// paragraph fit in less than two pages there and never waited with [MORE] (the steps 'paging' and 'paging modern'
    /// failed though the game was right).
    /// </summary>
    private const string PagedText = PagedParagraph + PagedParagraph + PagedParagraph + PagedParagraph + "PAGEEND";

    private void fShowPaged(string psText)
    {
        if (mbUw2)
            UWGameScreenUw2.SayPaged(psText);
        else
            UWScene.Interaction.Log.ShowPagedText(psText);
    }

    private bool fPageWaiting() => mbUw2 ? UWGameScreenUw2.Scroll.IsWaitingForPage : UWScene.Interaction.IsWaitingForPage;

    private string fLastShownLine()
    {
        IReadOnlyList<string> lOLines = mbUw2 ? UWGameScreenUw2.Scroll.Lines : UWScene.Interaction.ActiveStrings;

        return lOLines != null && lOLines.Count > 0 ? lOLines[lOLines.Count - 1] : "";
    }

    /// <summary>
    /// [MORE] (cleanup plan 2, phase F step F-0, the net before the second game's message sink moves, D68): a long text
    /// stops with [MORE] in the scroll shown (the classic box, or the modern scroll), the clock stands while it waits,
    /// one scripted press a frame pages on (UWPageInput.ScriptedPress, the routine's own way in), the text's last line
    /// comes on the last page, and the clock stands free once the buttons are up.
    /// </summary>
    private IEnumerator fPaging(string psStep)
    {
        fShowPaged(PagedText);
        yield return null;

        if (!fPageWaiting())
        {
            fFail(psStep, "the long text did not wait with [MORE] (last line '" + fLastShownLine() + "')");
            yield break;
        }

        if (!UWGameClock.IsHeldBy(UWGameClock.PagingHold))
        {
            fFail(psStep, "[MORE] waits but the clock does not stand: " + UWGameClock.HoldsText);
            yield break;
        }

        int[] liPages = { 1 };
        bool[] lbUntaken = { false };

        yield return fPressPages(fPageWaiting, liPages, lbUntaken);

        if (fPageWaiting())
            fFail(psStep, "still waiting after " + liPages[0] + " pages" + (lbUntaken[0] ? ", the last press not taken" : string.Empty));
        else if (!fLastShownLine().Contains("PAGEEND"))
            fFail(psStep, "the last page did not end the text (last line '" + fLastShownLine() + "')");
        else if (liPages[0] < 2)
            fFail(psStep, "the text came in one page");
        else if (fClockFree(psStep))
            fOk(psStep, liPages[0] + " pages, the clock held while [MORE] waited and free after");
    }

    /// <summary>[MORE] in a conversation's answer scroll (F-0): the long text joins the answer scroll there and pages with
    /// scripted presses until pbPaging says the look's paging is over.</summary>
    private IEnumerator fConversationPaging(Func<bool> pbPaging)
    {
        fShowPaged(PagedText);
        yield return null;

        if (!pbPaging())
        {
            fFail("paging talk", "the long text did not wait with [MORE] in the conversation");
            yield break;
        }

        int[] liPages = { 1 };
        bool[] lbUntaken = { false };

        yield return fPressPages(pbPaging, liPages, lbUntaken);

        if (pbPaging())
            fFail("paging talk", "still paging after " + liPages[0] + " pages" + (lbUntaken[0] ? ", the last press not taken" : string.Empty));
        else if (liPages[0] < 2)
            fFail("paging talk", "the text came in one page");
        else
            fOk("paging talk", liPages[0] + " pages in the answer scroll");
    }

    /// <summary>
    /// Pages with scripted presses while pbWaiting holds, at most ten seconds and 60 pages: a page is counted when the
    /// press was taken (UWPageInput.ScriptedPress cleared by TryConfirm). Until 2026-12-13 a page was counted per frame
    /// whether a press was taken or not, and 60 frames were the limit - the conversation's step failed once in each game
    /// with the text still waiting. piPages[0] counts on from the first page; pbUntaken[0] says whether the last press lay
    /// untaken when the wait ended; then five quiet frames.
    /// </summary>
    private static IEnumerator fPressPages(Func<bool> pbWaiting, int[] piPages, bool[] pbUntaken)
    {
        float lfUntil = Time.realtimeSinceStartup + 10f;

        while (pbWaiting() && piPages[0] < 60 && Time.realtimeSinceStartup < lfUntil)
        {
            UWPageInput.ScriptedPress = true;
            yield return null;

            if (!UWPageInput.ScriptedPress)
                piPages[0]++;
        }

        pbUntaken[0] = UWPageInput.ScriptedPress;
        UWPageInput.ScriptedPress = false;

        for (int liFrame = 0; liFrame < 5; liFrame++)
            yield return null;
    }

    private bool fClockFree(string psStep)
    {
        if (!UWGameClock.IsHeld)
            return true;

        fFail(psStep, "the clock is still held afterwards: " + UWGameClock.HoldsText);

        return false;
    }

    /// <summary>Waits until the panel stands still (a turn of eight steps, a slide of twenty frames), at most five seconds.</summary>
    private static IEnumerator fWaitForPanel(Func<bool> pfTurning)
    {
        float lfUntil = Time.realtimeSinceStartup + 5f;

        yield return null;

        while (pfTurning() && Time.realtimeSinceStartup < lfUntil)
            yield return new WaitForSecondsRealtime(0.1f);
    }

    /// <summary>The panel's pages as the chain and the rune bag turn them: the statistics, the inventory, the runes, the
    /// inventory, each at rest (the first game's turn, the second game's slide).</summary>
    private IEnumerator fPanel()
    {
        UWPanelTurn.SideEnum[] leWanted = { UWPanelTurn.SideEnum.Stats, UWPanelTurn.SideEnum.Inventory,
            UWPanelTurn.SideEnum.Runes, UWPanelTurn.SideEnum.Inventory };
        UWHudPanel lOPanel = mbUw2 || UWScene.GameUi == null ? null : UWScene.GameUi.Panel;
        UWGameScreenUw2 lOScreen = mbUw2 ? UWGameScreenUw2.Current : null;
        UWPanelTurn lOTurn = mbUw2 ? (lOScreen != null ? lOScreen.PanelSlide : null) : (lOPanel != null ? lOPanel.Turn : null);

        if (lOTurn == null)
        {
            fFail("panel", "no classic panel");
            yield break;
        }

        StringBuilder lOShown = new StringBuilder();

        for (int liAt = 0; liAt < leWanted.Length; liAt++)
        {
            UWPanelTurn.SideEnum leSide = leWanted[liAt];

            if (mbUw2)
                lOScreen.SlideTo(leSide);
            else if (leSide == UWPanelTurn.SideEnum.Runes || lOTurn.Side == UWPanelTurn.SideEnum.Runes)
                lOPanel.ToggleRunePanel();
            else
                lOPanel.TogglePanelSide();

            yield return fWaitForPanel(() => lOTurn.IsTurning);

            lOShown.Append(liAt > 0 ? ", " : "").Append(lOTurn.Side);

            if (!lOTurn.IsAtRestOn(leSide))
            {
                fFail("panel", "wanted " + leSide + " at rest, is " + lOTurn.Side + (lOTurn.IsTurning ? " still turning" : ""));
                yield break;
            }
        }

        if (fClockFree("panel"))
            fOk("panel", lOShown + ", each at rest");

        yield return fShot("classic");
    }

    /// <summary>Two turns to the right, then the compass shows its goal (adjust_compass, both games).</summary>
    private IEnumerator fCompass()
    {
        UWPlayerMovement lOMovement = UWScene.Player != null ? UWScene.Player.GetComponent<UWPlayerMovement>() : null;

        if (lOMovement == null)
        {
            fFail("compass", "no player movement");
            yield break;
        }

        for (int liTurn = 0; liTurn < 2; liTurn++)
        {
            float lfUntil = Time.realtimeSinceStartup + 2f;

            while (!lOMovement.TryEasyMovement(UWEasyMovement.CommandTurnRight) && Time.realtimeSinceStartup < lfUntil)
                yield return null;

            yield return new WaitForSecondsRealtime(0.3f);
        }

        // Sixteen steps at most, a sixteenth of a turn each a quarter second.
        yield return new WaitForSecondsRealtime(2.5f);

        int liShown;
        int liGoal;

        if (mbUw2)
        {
            UWGameScreenUw2 lOScreen = UWGameScreenUw2.Current;

            liShown = lOScreen != null ? lOScreen.CompassShown : -1;
            liGoal = lOScreen != null ? lOScreen.CompassGoal : -2;
        }
        else
        {
            UWHudCompass lOCompass = UWScene.GameUi != null ? UWScene.GameUi.Compass : null;

            liShown = lOCompass != null ? lOCompass.ShownStep : -1;
            liGoal = lOCompass != null ? lOCompass.CurrentStep : -2;
        }

        if (liShown >= 0 && liShown == liGoal)
            fOk("compass", "shows step " + liShown + ", its goal");
        else
            fFail("compass", "shows " + liShown + ", goal " + liGoal);
    }

    /// <summary>A yes/no question holds the clock (wyorn, the session's question since G-f3e-4a) and lets it go after the
    /// answer.</summary>
    private IEnumerator fYesNoHold()
    {
        bool? lbAnswer = null;

        if (mbUw2)
        {
            UWGameScreenUw2 lOScreen = UWGameScreenUw2.Current;

            if (lOScreen == null || !lOScreen.AskYesNo("Smoke run?", b => lbAnswer = b))
            {
                fFail("yes/no", "the question was refused");
                yield break;
            }
        }
        else
        {
            if (UWScene.Interaction == null)
            {
                fFail("yes/no", "no interaction");
                yield break;
            }

            UWScene.Interaction.AskYesNo("Smoke run?", b => lbAnswer = b);
        }

        for (int liFrame = 0; liFrame < 3; liFrame++)
            yield return null;

        bool lbHeld = UWClockHolds.IsHeldBy(UWClockHolds.QuestionHold);
        bool lbInputHeld = !mbUw2 || (UWControlScheme.Shared != null && UWControlScheme.Shared.IsInputHeld);

        if (mbUw2)
            UWGameScreenUw2.Current.ModernAnswerYesNo(false, false);
        else
            UWScene.Interaction.AnswerYesNo(false, false);

        for (int liFrame = 0; liFrame < 4; liFrame++)
            yield return null;

        if (!lbHeld || !lbInputHeld)
            fFail("yes/no", "the question did not hold the " + (!lbHeld ? "clock" : "input"));
        else if (lbAnswer != false)
            fFail("yes/no", "the answer no did not arrive (" + (lbAnswer.HasValue ? lbAnswer.Value.ToString() : "none") + ")");
        else if (fClockFree("yes/no"))
            fOk("yes/no", "held the clock" + (mbUw2 ? " and the input" : "") + ", answered no, let go");
    }

    /// <summary>A look at the nearest thing says something (a trap's question, if any, answered no).</summary>
    private IEnumerator fLook()
    {
        UWEntityInfo lOThing = fNearestPickable();

        if (lOThing == null)
        {
            fSkip("look", "nothing to look at on this level");
            yield break;
        }

        string lsName = lOThing.ObjectData != null ? "id 0x" + lOThing.ObjectData.ID.ToString("X") : "?";
        long llBefore = mbUw2 ? UWGameScreenUw2.Scroll.SaidCount : UWScene.Interaction.ActiveStringsSaid;

        if (mbUw2)
            UWWorldViewUw2.Current.LookAtThing(lOThing);
        else
            UWScene.Interaction.LookAtTarget(lOThing, null);

        yield return new WaitForSecondsRealtime(0.5f);

        if (mbUw2 ? UWGameScreenUw2.IsAskingYesNo : UWScene.Interaction.IsAskingYesNo)
        {
            if (mbUw2)
                UWGameScreenUw2.Current.ModernAnswerYesNo(false, false);
            else
                UWScene.Interaction.AnswerYesNo(false, false);

            yield return new WaitForSecondsRealtime(0.3f);
        }

        long llAfter = mbUw2 ? UWGameScreenUw2.Scroll.SaidCount : UWScene.Interaction.ActiveStringsSaid;

        if (llAfter <= llBefore)
            fFail("look", lsName + ": nothing was said");
        else if (fClockFree("look"))
            fOk("look", lsName + ", " + (llAfter - llBefore) + " line(s) said");
    }

    /// <summary>A step that may walk the player elsewhere, and back to the tile it began on (the first game's count step
    /// walks to its stack since G-f3e-1: the steps after it then stood elsewhere, and the door step took door 54/40
    /// beside a creature, two smoke failures 2026-12-19).</summary>
    private IEnumerator fBackToTileAfter(IEnumerator pOStep)
    {
        UWPlayerMotion lOMotion = UWSessionPlayer.Current != null ? UWSessionPlayer.Current.Motion : null;
        int liFromX = lOMotion != null ? lOMotion.Params.X >> 8 : -1;
        int liFromY = lOMotion != null ? lOMotion.Params.Y >> 8 : -1;

        yield return pOStep;

        if (lOMotion == null || UWScene.LevelLoader == null
            || ((lOMotion.Params.X >> 8) == liFromX && (lOMotion.Params.Y >> 8) == liFromY))
            yield break;

        UWScene.LevelLoader.Travel(UWTravelTarget.NowTo(0, liFromX, liFromY));
        yield return new WaitForSecondsRealtime(1f);
    }

    /// <summary>A stack split through the count prompt: it holds the clock (the second game's the input too), the
    /// scripted answer one ends it, the clock stands free; the first game's one taken from the world goes into the pack.</summary>
    private IEnumerator fCount()
    {
        int liTaken = -1;
        string lsHold;
        string lsWhat;

        if (mbUw2)
        {
            UWGameScreenUw2 lOScreen = UWGameScreenUw2.Current;
            UWObject lOStack = null;

            if (lOScreen != null && UWSessionControllerUw2.Current.Inventory != null)
            {
                foreach (UWObject lOItem in UWSessionControllerUw2.Current.Inventory.EnumerateAll())
                {
                    if (lOItem != null && UWStackRules.IsStack(lOItem) && UWStackRules.Count(lOItem) > 1)
                    {
                        lOStack = lOItem;
                        break;
                    }
                }
            }

            if (lOStack == null)
            {
                foreach (UWEntityInfo lOEntity in UWScene.LevelLoader.GetWorldEntities())
                {
                    if (lOEntity != null && lOEntity.ObjectData != null && UWStackRules.IsStack(lOEntity.ObjectData)
                        && UWStackRules.Count(lOEntity.ObjectData) > 1)
                    {
                        lOStack = lOEntity.ObjectData;
                        break;
                    }
                }
            }

            if (lOStack == null)
            {
                fSkip("count", "no stack in the pack or on this level");
                yield break;
            }

            if (!lOScreen.AskCount(lOStack, c => liTaken = c))
            {
                fFail("count", "the prompt was refused");
                yield break;
            }

            lsHold = UWClockHolds.QuestionHold;
            lsWhat = "id 0x" + lOStack.ID.ToString("X") + " x" + UWStackRules.Count(lOStack);
        }
        else
        {
            UWEntityInfo lOStackThing = null;
            float lfBest = float.MaxValue;

            foreach (UWEntityInfo lOEntity in UWScene.LevelLoader.GetWorldEntities())
            {
                if (lOEntity == null || !lOEntity.CanBePickedUp || lOEntity.ObjectData == null || !UWStackRules.IsStack(lOEntity.ObjectData)
                    || UWStackRules.Count(lOEntity.ObjectData) < 2)
                    continue;

                float lfDistance = Vector3.Distance(Camera.main.transform.position, lOEntity.transform.position);

                if (lfDistance < lfBest)
                {
                    lfBest = lfDistance;
                    lOStackThing = lOEntity;
                }
            }

            if (lOStackThing == null)
            {
                fSkip("count", "no stack on this level");
                yield break;
            }

            lsWhat = "id 0x" + lOStackThing.ObjectData.ID.ToString("X") + " x" + UWStackRules.Count(lOStackThing.ObjectData);

            // The hand measures the reach before it asks (UWSessionHand.Take, player_3dget's InPickRange before AskHowMany;
            // G-f3e-1): out of it, the player goes to the stack's tile first, as the take step does.
            if (UWReachMeasure.TakeRefusal(lOStackThing) >= 0)
            {
                UWTilePos lOAt = UWScene.LevelLoader.WorldPositionToTile(lOStackThing.transform.position);

                UWScene.LevelLoader.Travel(UWTravelTarget.NowTo(0, lOAt.X, lOAt.Y));
                yield return new WaitForSecondsRealtime(1f);
            }

            string lsRefused = UWScene.ItemDrag != null ? UWScene.ItemDrag.WorldDragRefusal() : "no item drag";

            if (UWScene.ItemDrag == null || !UWScene.ItemDrag.TryBeginWorldDrag(lOStackThing) || !UWScene.ItemDrag.IsAskingCount)
            {
                fFail("count", lsWhat + ": the prompt did not come (" + (lsRefused ?? (UWScene.ItemDrag.IsDragging
                    ? "the drag began without asking" : "the take was refused")) + ")");
                yield break;
            }

            lsHold = UWClockHolds.QuestionHold;
        }

        for (int liFrame = 0; liFrame < 3; liFrame++)
            yield return null;

        bool lbHeld = UWGameClock.IsHeldBy(lsHold);
        // The session's question holds the input of both games (G-f3e-4b).
        bool lbInputHeld = UWControlScheme.Shared != null && UWControlScheme.Shared.IsInputHeld;

        if (mbUw2)
            UWGameScreenUw2.Current.ScriptCountAnswer(1);
        else
            UWScene.ItemDrag.ScriptCountAnswer(1);

        for (int liFrame = 0; liFrame < 4; liFrame++)
            yield return null;

        string lsAfter = "";

        if (!mbUw2)
        {
            UWInventory lOPack = UWScene.Inventory;
            UWObject lOHeld = lOPack != null ? lOPack.TakeCursorItem() : null;

            liTaken = lOHeld != null ? UWStackRules.CountAtLeastOne(lOHeld) : -1;

            if (lOHeld != null && !lOPack.TryStoreAnywhere(lOHeld))
                lsAfter = ", but the one taken could not go into the pack";
        }

        if (!lbHeld || !lbInputHeld)
            fFail("count", lsWhat + ": the prompt did not hold the " + (!lbHeld ? "clock" : "input"));
        else if (liTaken != 1)
            fFail("count", lsWhat + ": answered one, taken " + liTaken);
        else if (lsAfter.Length > 0)
            fFail("count", lsWhat + lsAfter);
        else if (fClockFree("count"))
            fOk("count", lsWhat + ", held the clock and the input, one taken" + (mbUw2 ? "" : " into the pack"));
    }

    /// <summary>The save name typed in the classic options and aborted as Escape does: the slot's name first, the first
    /// character replacing it (the second game refusing a backslash), the options closed, nothing saved.</summary>
    private IEnumerator fSaveName()
    {
        const int liSlot = 4;
        string lsFirst;
        string lsTyped;
        bool lbStillTyping;
        bool lbStillOpen;

        if (mbUw2)
        {
            UWGameScreenUw2 lOScreen = UWGameScreenUw2.Current;

            lOScreen.OpenOptions();
            yield return new WaitForSecondsRealtime(0.3f);

            lOScreen.BeginSaveName(liSlot);
            yield return null;

            lsFirst = lOScreen.SaveNameText;
            lOScreen.TypeSaveName('S');
            lOScreen.TypeSaveName('m');
            lOScreen.TypeSaveName('\\');
            lsTyped = lOScreen.SaveNameText;

            lOScreen.AbortSaveName();
            yield return new WaitForSecondsRealtime(0.5f);

            lbStillTyping = lOScreen.IsTypingSaveName;
            lbStillOpen = UWGameScreenUw2.IsOptionsOpen;
        }
        else
        {
            UWHudOptions lOOptions = UWScene.GameUi.Options;

            lOOptions.OpenByKey();
            yield return new WaitForSecondsRealtime(0.3f);

            lOOptions.BeginSaveName(liSlot);
            yield return null;

            lsFirst = lOOptions.SaveNameText;
            lOOptions.TypeSaveName('S');
            lOOptions.TypeSaveName('m');
            lsTyped = lOOptions.SaveNameText;

            lOOptions.AbortSaveName();
            yield return new WaitForSecondsRealtime(0.5f);

            lbStillTyping = lOOptions.IsTypingSaveName;
            lbStillOpen = lOOptions.IsOpen;
        }

        if (string.IsNullOrEmpty(lsFirst))
            fFail("save name", "the line did not start with the slot's name");
        else if (lsTyped != "Sm")
            fFail("save name", "typed S, m" + (mbUw2 ? " and a backslash" : "") + ", the line is \"" + lsTyped + "\"");
        else if (lbStillTyping || lbStillOpen)
            fFail("save name", "after the abort still " + (lbStillTyping ? "typing" : "in the options"));
        else if (fClockFree("save name"))
            fOk("save name", "slot " + liSlot + " \"" + lsFirst + "\" replaced by \"Sm\"" + (mbUw2 ? " (backslash refused)" : "")
                + ", aborted, nothing saved");
    }

    /// <summary>
    /// THE SECOND GAME'S CLASSIC SAVE (cleanup plan 2, phase F step F-0, the net before the save write leaves the screen,
    /// D69): the options opened, slot 3's name typed and Enter's save taken (UWGameScreenUw2.ConfirmSaveName, fSaveTyped)
    /// - written through the screen's own path into the run's scratch root (UWSettings.ScriptedSavegameRoot for this
    /// step only, never the player's slots). The slot holds the save with the name typed, the scroll says the outcome
    /// alone, the options are closed and the clock is free.
    /// </summary>
    private IEnumerator fSaveTypedUw2()
    {
        const int liSlot = 3;
        const string lsName = "Typed";
        UWGameScreenUw2 lOScreen = UWGameScreenUw2.Current;

        UnderworldRevisited.UWSettings.ScriptedSavegameRoot = msRoot;

        try
        {
            lOScreen.OpenOptions();
            yield return new WaitForSecondsRealtime(0.3f);

            lOScreen.BeginSaveName(liSlot);
            yield return null;

            foreach (char lcChar in lsName)
                lOScreen.TypeSaveName(lcChar);

            lOScreen.ConfirmSaveName();
            yield return new WaitForSecondsRealtime(0.5f);
        }
        finally
        {
            UnderworldRevisited.UWSettings.ScriptedSavegameRoot = null;
        }

        string lsSaved = UWSavegameSlots.GetName(msRoot, liSlot);
        int liLines = UWGameScreenUw2.Scroll.Lines != null ? UWGameScreenUw2.Scroll.Lines.Count : -1;

        if (!UWSavegameSlots.Exists(msRoot, liSlot))
            fFail("save typed", "nothing in the scratch slot " + liSlot);
        else if (lsSaved != lsName)
            fFail("save typed", "the slot's name is \"" + lsSaved + "\", typed \"" + lsName + "\"");
        else if (lOScreen.IsTypingSaveName || UWGameScreenUw2.IsOptionsOpen)
            fFail("save typed", "after the save still " + (lOScreen.IsTypingSaveName ? "typing" : "in the options"));
        else if (liLines != 1)
            fFail("save typed", "the scroll holds " + liLines + " line(s), not the outcome alone");
        else if (fClockFree("save typed"))
            fOk("save typed", "slot " + liSlot + " saved as \"" + lsName + "\" through the screen, the outcome said, the options closed");
    }

    /// <summary>The nearest plain door (no portcullis, no secret door) that is shut, unlocked and without spikes, used
    /// from an open tile beside it: it opens, and used again it shuts. A level without one (the second game's smoke save
    /// stands on such a level): the next level with a plain door in its data first - the level change after this step
    /// brings the player back.</summary>
    private IEnumerator fDoor()
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (lOLoader == null || lOLoader.CurrentLevel == null)
        {
            fFail("door", "no level");
            yield break;
        }

        // Clear of the transition cooldown.
        yield return new WaitForSecondsRealtime(1f);

        if (!fChooseDoor(out UWTilePos lODoorTile, out UWTilePos lOStand))
        {
            int liLevels = lOLoader.UWDataImporter.Levels.Count;
            bool lbFound = false;
            int liTravels = 0;

            // At most four levels tried (a door found in the data may be locked when it stands).
            for (int liStep = 1; liStep < liLevels && !lbFound && liTravels < 4; liStep++)
            {
                int liLevel = (lOLoader.CurrentLevelIndex + liStep) % liLevels;

                if (!mbUw2 && liLevel >= 8)
                    continue;

                UWLevel lOOther = lOLoader.UWDataImporter.Levels[liLevel];

                if (lOOther == null || !fDataDoor(lOOther, out UWTilePos lOOtherStand))
                    continue;

                fTravel(liLevel, lOOtherStand.X, lOOtherStand.Y);
                liTravels++;
                yield return new WaitForSecondsRealtime(2f);

                lbFound = fChooseDoor(out lODoorTile, out lOStand);
            }

            if (!lbFound)
            {
                fSkip("door", "no free plain door with an open tile beside it");
                yield break;
            }

            yield return new WaitForSecondsRealtime(1f);
        }

        // Beside the door (the first game builds the level anew: find it again).
        if (mbUw2)
            lOLoader.Travel(UWTravelTarget.NowTo(0, lOStand.X, lOStand.Y));
        else
            lOLoader.Travel(UWTravelTarget.NowTo(0, lOStand.X, lOStand.Y));

        yield return new WaitForSecondsRealtime(1.5f);

        UWDoor lOTarget = null;

        foreach (UWDoor lODoor in UWDoor.All)
        {
            if (lODoor != null && lOLoader.WorldPositionToTile(lODoor.Centre).X == lODoorTile.X && lOLoader.WorldPositionToTile(lODoor.Centre).Y == lODoorTile.Y)
                lOTarget = lODoor;
        }

        string lsWhere = "door at level " + (lOLoader.CurrentLevelIndex + 1) + ", " + lODoorTile.X + "/" + lODoorTile.Y + " from "
            + lOStand.X + "/" + lOStand.Y;

        if (lOTarget == null)
        {
            fFail("door", lsWhere + ": not found again after the move");
            yield break;
        }

        long llSaidBefore = fSaidCount();

        fUseDoor(lOTarget);
        yield return new WaitForSecondsRealtime(2.5f);

        bool lbOpened = !lOTarget.IsClosed && !lOTarget.IsMoving;
        string lsSaid = fSaidCount() > llSaidBefore ? fLastSaid() : "nothing said";

        llSaidBefore = fSaidCount();

        fUseDoor(lOTarget);

        // For a failure's text: whether the second use set the door off at all (2026-12-04, once it stood open at rest
        // afterwards and nothing told whether the use was lost or the leaf sent back).
        yield return new WaitForSecondsRealtime(0.3f);

        bool lbShutBegan = lOTarget.IsMoving || lOTarget.IsClosed;
        string lsNearAtUse = fNearestToDoor(lOTarget, out bool _);

        yield return new WaitForSecondsRealtime(2.2f);

        bool lbShut = lOTarget.IsClosed && !lOTarget.IsMoving;
        string lsSaidShut = fSaidCount() > llSaidBefore ? fLastSaid() : "nothing said";
        string lsStepBack = "";
        bool lbCreatureInDoorway = false;

        // THE FIRST GAME: A CREATURE IN THE DOORWAY sends the closing leaf back, as in the original (check_door,
        // UWMobileWorld.ClosedDoorBlocked). Found 2026-12-04: the giant rat two tiles behind level 1's door on 24/7 comes
        // into the open doorway in about one run of ten, and the step failed for it. So the door is used once more; and
        // where the doorway is still blocked with a creature at the door and the player on the stand tile (seven eighths
        // from this door's spot, free from six), the rule has worked and the step says so.
        if (!mbUw2 && lbOpened && !lbShut && lbShutBegan && !lOTarget.IsHeadingClosed)
        {
            string lsBlocker = fNearestToDoor(lOTarget, out bool _);

            yield return new WaitForSecondsRealtime(1f);

            fUseDoor(lOTarget);
            yield return new WaitForSecondsRealtime(2.5f);

            lbShut = lOTarget.IsClosed && !lOTarget.IsMoving;

            if (lbShut)
            {
                lsStepBack = "; sent back open once (" + lsBlocker + " as it stood open again), shut at the next use";
            }
            else
            {
                string lsNow = fNearestToDoor(lOTarget, out bool lbBeside);
                UWTilePos lOPlayer = fPlayerTile();

                lbCreatureInDoorway = lbBeside && lOTarget.Actor != null && lOTarget.Actor.ClosedLeafBlocked()
                    && lOPlayer.X == lOStand.X && lOPlayer.Y == lOStand.Y;

                if (lbCreatureInDoorway)
                    lsStepBack = "; shutting it was sent back open twice, the doorway is blocked and the player stands clear on "
                        + lOStand.X + "/" + lOStand.Y + ": " + lsNow + " (the first time " + lsBlocker + "), as in the original";
            }
        }

        // Sent back open (DoorMover: whoever stands in its tile or something in the doorway). AS IN THE ORIGINAL (per user
        // 2026-11-29, the second game's door at level 41, 11/33: used again from 10/33 it swings open again, a little to
        // the west it shuts): a step further away, then the door toggled as the use would.
        if (lbOpened && !lbShut && !lOTarget.IsHeadingClosed)
        {
            UWTilePos lOBack = new UWTilePos(lOStand.X + (lOStand.X - lODoorTile.X), lOStand.Y + (lOStand.Y - lODoorTile.Y));
            UWTile lOBackTile = lOLoader.CurrentLevel.GetTile(lOBack.X, lOBack.Y);

            if (lOBackTile != null && lOBackTile.TileType == UWTile.TileTypeEnum.open)
            {
                if (mbUw2)
                    lOLoader.Travel(UWTravelTarget.NowTo(0, lOBack.X, lOBack.Y));

                yield return new WaitForSecondsRealtime(1f);

                if (mbUw2)
                {
                    lOTarget.Toggle(UWTrapRules.Setter.Player);
                    yield return new WaitForSecondsRealtime(2.5f);

                    lbShut = lOTarget.IsClosed && !lOTarget.IsMoving;
                    lsStepBack = lbShut ? "; from beside it sent back open as in the original, toggled from " + lOBack.X + "/" + lOBack.Y + " it shut"
                        : "; toggled from " + lOBack.X + "/" + lOBack.Y + " it did not shut either";
                }
            }
        }

        if (!lbOpened)
            fFail("door", lsWhere + ": did not open (moving " + lOTarget.IsMoving + ", closed " + lOTarget.IsClosed + "; \"" + lsSaid + "\")");
        else if (!lbShut && !lbCreatureInDoorway)
        {
            Vector3 lOAt = Camera.main != null ? Camera.main.transform.position : Vector3.zero;

            fFail("door", lsWhere + ": opened, but did not shut again (moving " + lOTarget.IsMoving + ", heading closed "
                + lOTarget.IsHeadingClosed + "; \"" + lsSaidShut + "\"; the second use " + (lbShutBegan ? "set it off" : "did not set it off")
                + ", the shut leaf is " + (lOTarget.Actor != null && lOTarget.Actor.ClosedLeafBlocked() ? "blocked" : "free")
                + " now, the player in tile " + fPlayerTile().X + "/" + fPlayerTile().Y + " at " + lOAt.x.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "/"
                + lOAt.z.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "; as it set off: " + lsNearAtUse + ", now: "
                + fNearestToDoor(lOTarget, out bool _) + ")" + lsStepBack);
        }
        else if (fClockFree("door"))
            fOk("door", lsWhere + (lbShut ? " opened and shut" : " opened") + lsStepBack);
    }

    /// <summary>The nearest plain door of the level shown that is shut, unlocked, without spikes and with an open tile
    /// beside it.</summary>
    private bool fChooseDoor(out UWTilePos pODoorTile, out UWTilePos pOStand)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWLevel lOLevel = lOLoader.CurrentLevel;
        float lfBest = float.MaxValue;

        pODoorTile = new UWTilePos(0, 0);
        pOStand = new UWTilePos(0, 0);

        foreach (UWDoor lODoor in UWDoor.All)
        {
            if (lODoor == null || lODoor.Data == null || !fIsPlainDoor(lODoor.Data.ID) || !lODoor.IsClosed || lODoor.IsMoving
                || lODoor.IsLocked || lODoor.IsSpiked)
                continue;

            UWTilePos lOTile = lOLoader.WorldPositionToTile(lODoor.Centre);

            if (!fOpenNeighbour(lOLevel, lOTile, lODoor.Data, out UWTilePos lONeighbour))
                continue;

            float lfDistance = Vector3.Distance(Camera.main.transform.position, lODoor.Centre);

            if (lfDistance < lfBest)
            {
                lfBest = lfDistance;
                pODoorTile = lOTile;
                pOStand = lONeighbour;
            }
        }

        return lfBest < float.MaxValue;
    }

    /// <summary>A shut plain door in a level's data with an open tile beside it - where the run goes when its level has
    /// none.</summary>
    private static bool fDataDoor(UWLevel pOLevel, out UWTilePos pOStand)
    {
        pOStand = new UWTilePos(0, 0);

        if (pOLevel.TileData == null)
            return false;

        foreach (UWTile lOTile in pOLevel.TileData)
        {
            if (lOTile == null || lOTile.ObjectsInTile == null)
                continue;

            foreach (UWObject lOObject in lOTile.ObjectsInTile)
            {
                if (lOObject != null && fIsPlainDoor(lOObject.ID)
                    && fOpenNeighbour(pOLevel, new UWTilePos(lOObject.TileX, lOObject.TileY), lOObject, out pOStand))
                    return true;
            }
        }

        return false;
    }

    /// <summary>A shut door that opens by hand: neither the portcullis nor the secret door.</summary>
    private static bool fIsPlainDoor(int piId)
    {
        return piId >= UWObjectIds.FirstDoor && piId < UWObjectIds.Portcullis;
    }

    /// <summary>The lines said so far and the last of them (the scroll of either game).</summary>
    private long fSaidCount()
    {
        return mbUw2 ? UWGameScreenUw2.Scroll.SaidCount : UWScene.Interaction.ActiveStringsSaid;
    }

    private string fLastSaid()
    {
        IReadOnlyList<string> lOLines = mbUw2 ? UWGameScreenUw2.Scroll.Lines : UWScene.Interaction.ActiveStrings;

        return lOLines != null && lOLines.Count > 0 ? lOLines[lOLines.Count - 1] : "";
    }

    /// <summary>
    /// THE WEAPON'S DRAW COUNTS THE GAME CLOCK (cleanup plan 2, phase E step E1e): the weapon is drawn, the game held for
    /// more than the draw's whole length - it must not come up meanwhile - and from the release on it is ready after the
    /// draw's ticks of running game time: half a second in the first game (UWWeaponSwing.DrawPitTicks), three steps of 32
    /// ticks in the second (adjust_weapon). Then it is put away again. The second game's weapon counted the engine's
    /// unscaled time until E1e and went on under a hold.
    /// </summary>
    private IEnumerator fWeaponDraw()
    {
        const string Hold = "smoke weapon draw";

        UWSessionClock lOClock = UWGameSession.Current.Clock;
        UWGameScreenUw2 lOScreen = mbUw2 ? UWGameScreenUw2.Current : null;
        Interaction lOInteraction = mbUw2 ? null : UWScene.Interaction;
        UWCharacter lOCharacter = mbUw2 ? null : UWScene.Character;

        if (mbUw2 ? lOScreen == null : lOInteraction == null || lOCharacter == null)
        {
            fSkip("weapon draw", "no screen or no character");
            yield break;
        }

        Func<bool> lfReady = () => mbUw2 ? lOScreen.IsWeaponReady : lOCharacter.Weapon.CanAttack;
        Func<bool> lfAway = () => mbUw2 ? lOScreen.IsWeaponHidden : !lOInteraction.IsCombatModeActive && !lOCharacter.Weapon.CanAttack;
        Action lfToggle = () =>
        {
            if (mbUw2)
                lOScreen.ModernToggleFight();
            else
                lOInteraction.ToggleCombatMode();
        };
        long llExpected = mbUw2
            ? UWClassicLayoutUw2.Weapon.DrawSteps * UWClassicLayoutUw2.Weapon.StepPitTicks * (long)UWSessionClock.FineTicksPerTick
            : UWWeaponSwing.DrawPitTicks * (long)UWSessionClock.FineTicksPerTick;

        if (!lfAway() || UWGameClock.IsHeld)
        {
            fSkip("weapon draw", "the weapon is not put away or the clock is held (" + UWGameClock.HoldsText + ")");
            yield break;
        }

        lfToggle();

        long llFrom = lOClock.RunFineTicks;
        int liMostFrame = 0;

        yield return null;

        liMostFrame = Mathf.Max(liMostFrame, lOClock.FrameFineTicks);

        // THE HOLD: longer than the whole draw in real time.
        bool lbReadyBeforeHold = lfReady();

        UWGameClock.Hold(Hold);
        yield return new WaitForSecondsRealtime(1f);

        bool lbReadyInHold = lfReady();
        long llInHold = lOClock.RunFineTicks - llFrom;

        UWGameClock.Release(Hold);

        float lfGiveUp = Time.realtimeSinceStartup + 5f;

        while (!lfReady() && Time.realtimeSinceStartup < lfGiveUp)
        {
            yield return null;

            liMostFrame = Mathf.Max(liMostFrame, lOClock.FrameFineTicks);
        }

        bool lbReady = lfReady();
        long llTook = lOClock.RunFineTicks - llFrom;

        // Away again, whatever came of it.
        if (!lfAway())
            lfToggle();

        lfGiveUp = Time.realtimeSinceStartup + 5f;

        while (!lfAway() && Time.realtimeSinceStartup < lfGiveUp)
            yield return null;

        string lsText = "ready after " + llTook + " fine ticks of running game time (the draw is " + llExpected + ", a frame at most "
            + liMostFrame + "), " + llInHold + " of them before a hold of a second";

        if (!lbReady)
            fSkip("weapon draw", "the weapon did not come up within five seconds (nothing to draw, or the draw is refused here)");
        else if (lbReadyBeforeHold)
            fSkip("weapon draw", "the weapon was up after one frame, before the hold could begin");
        else if (lbReadyInHold)
            fFail("weapon draw", "the weapon came up while the game was held; " + lsText);
        else if (llTook < llExpected - (2L * liMostFrame) || llTook > llExpected + (2L * liMostFrame))
            fFail("weapon draw", lsText);
        else if (!lfAway())
            fFail("weapon draw", "the weapon was not put away again within five seconds; " + lsText);
        else if (fClockFree("weapon draw"))
            fOk("weapon draw", lsText);
    }

    /// <summary>
    /// A BLOW FROM THE BUTTON (cleanup plan 2 phase E2, E5-0, D34): the weapon drawn, the attack button scripted through
    /// UWAttackFrameScript.Scripted - pressed and held past the wind-up into the hold, held there for half a second of game
    /// time, let go - and the blow followed to its hit frame: the hold reached, the charge gathered there, the hold's
    /// noise (10), the hit frame's time after the release, the weapon ready again. A slash into the air before the player;
    /// what it hits is not asked here. The numbers are the net E5's steps are compared by.
    /// </summary>
    private IEnumerator fSwing()
    {
        const string Step = "swing";

        UWSessionClock lOClock = UWGameSession.Current.Clock;
        UWGameScreenUw2 lOScreen = mbUw2 ? UWGameScreenUw2.Current : null;
        Interaction lOInteraction = mbUw2 ? null : UWScene.Interaction;
        UWCharacter lOCharacter = mbUw2 ? null : UWScene.Character;
        UWPlayerAttackState lOState = mbUw2 ? (UWAttackUw2.Current != null ? UWAttackUw2.Current.AttackState : null)
            : (lOInteraction != null ? lOInteraction.AttackState : null);
        UWPlayerVitals lOVitals = UWSessionPlayer.CurrentVitals;

        if ((mbUw2 ? lOScreen == null : lOInteraction == null || lOCharacter == null) || lOState == null || lOVitals == null)
        {
            fSkip(Step, "no screen, no character or no attack");
            yield break;
        }

        Func<bool> lfReady = () => mbUw2 ? lOScreen.IsWeaponReady : lOCharacter.Weapon.CanAttack;
        Func<bool> lfAway = () => mbUw2 ? lOScreen.IsWeaponHidden : !lOInteraction.IsCombatModeActive && !lOCharacter.Weapon.CanAttack;
        Func<bool> lfAtHold = () => mbUw2 ? lOScreen.IsSwinging && lOScreen.SwingFlag == UWClassicLayoutUw2.Weapon.HoldFlag
            : lOCharacter.Weapon.IsWindupComplete;
        Action lfToggle = () =>
        {
            if (mbUw2)
                lOScreen.ModernToggleFight();
            else
                lOInteraction.ToggleCombatMode();
        };

        if (!lfAway() || UWGameClock.IsHeld)
        {
            fSkip(Step, "the weapon is not put away or the clock is held (" + UWGameClock.HoldsText + ")");
            yield break;
        }

        lfToggle();

        float lfGiveUp = Time.realtimeSinceStartup + 5f;

        while (!lfReady() && Time.realtimeSinceStartup < lfGiveUp)
            yield return null;

        if (!lfReady())
        {
            if (!lfAway())
                lfToggle();

            fSkip(Step, "the weapon did not come up within five seconds");
            yield break;
        }

        UWAttackFrameInput lOHeld = new UWAttackFrameInput
        {
            Held = true,
            AimsAtWorld = true,
            PointerAimsAtWorld = true,
            PointerInWorld = true,
            Kind = AttackTypes.Slash,
            Column = UWAttackFrameInput.NoColumn
        };
        UWAttackFrameInput lOPress = lOHeld;
        UWAttackFrameInput lOLetGo = lOHeld;
        UWAttackFrameInput lOUp = lOHeld;

        lOPress.WentDown = true;
        lOLetGo.Held = false;
        lOLetGo.WentUp = true;
        lOUp.Held = false;

        string lsFailed = null;
        long llPress = lOClock.RunFineTicks;
        long llHold = -1;
        long llRelease = -1;
        long llStrike = -1;
        int liPlayPow = 0;
        int liQuietAtHold = -1;
        bool lbPending = false;

        try
        {
            // The press: one frame down, then held.
            UWAttackFrameScript.Scripted = lOPress;
            yield return null;

            UWAttackFrameScript.Scripted = lOHeld;

            lfGiveUp = Time.realtimeSinceStartup + 5f;

            while (!lfAtHold() && Time.realtimeSinceStartup < lfGiveUp)
                yield return null;

            if (!lfAtHold())
                lsFailed = "the press did not reach the hold within five seconds (attacking " + lOState.IsAttacking + ")";
            else
            {
                llHold = lOClock.RunFineTicks;

                // Half a second of game time in the hold: the charge gathers, the hold is loud.
                while (lOClock.RunFineTicks - llHold < UWSessionClock.FineTicksPerSecond / 2 && Time.realtimeSinceStartup < lfGiveUp + 5f)
                {
                    yield return null;

                    liQuietAtHold = Mathf.Max(liQuietAtHold, lOVitals.Quietness);
                }

                liPlayPow = lOState.PlayPow;

                // The release: one frame up, then nothing.
                UWAttackFrameScript.Scripted = lOLetGo;
                llRelease = lOClock.RunFineTicks;
                yield return null;

                UWAttackFrameScript.Scripted = lOUp;
                lbPending = lOState.BlowPending;

                lfGiveUp = Time.realtimeSinceStartup + 5f;

                while (lOState.BlowPending && Time.realtimeSinceStartup < lfGiveUp)
                    yield return null;

                if (!lOState.BlowPending)
                    llStrike = lOClock.RunFineTicks;

                while (!lfReady() && Time.realtimeSinceStartup < lfGiveUp)
                    yield return null;
            }
        }
        finally
        {
            UWAttackFrameScript.Scripted = null;
        }

        bool lbReadyAgain = lfReady();

        if (!lfAway())
            lfToggle();

        lfGiveUp = Time.realtimeSinceStartup + 5f;

        while (!lfAway() && Time.realtimeSinceStartup < lfGiveUp)
            yield return null;

        string lsText = "the hold " + (llHold - llPress) + " fine ticks after the press, a charge of " + liPlayPow
            + " after half a second there, the noise " + liQuietAtHold + " in it, the hit frame " + (llStrike - llRelease)
            + " fine ticks after the release";

        if (lsFailed != null)
            fFail(Step, lsFailed);
        else if (!lbPending)
            fFail(Step, "the release left no blow waiting for its hit frame; " + lsText);
        else if (llStrike < 0)
            fFail(Step, "no hit frame within five seconds of the release; " + lsText);
        else if (liPlayPow <= 0)
            fFail(Step, "nothing charged in the hold; " + lsText);
        else if (liQuietAtHold < UWPlayerVitals.ChargingNoise)
            fFail(Step, "the hold was not loud; " + lsText);
        else if (!lbReadyAgain)
            fFail(Step, "the weapon was not ready again after the blow; " + lsText);
        else if (fClockFree(Step))
            fOk(Step, lsText);
    }

    /// <summary>For the door step: the living creature nearest to a door and its tile; pbBeside when it stands in the
    /// door's tile or one beside it.</summary>
    private static string fNearestToDoor(UWDoor pODoor, out bool pbBeside)
    {
        UWCritter lOBest = null;

        pbBeside = false;
        float lfBest = float.MaxValue;

        foreach (UWCritter lOCritter in UWCritter.Active)
        {
            if (lOCritter == null || lOCritter.IsDead)
                continue;

            float lfDistance = Vector3.Distance(pODoor.Centre, lOCritter.BodyPosition);

            if (lfDistance < lfBest)
            {
                lfBest = lfDistance;
                lOBest = lOCritter;
            }
        }

        if (lOBest == null)
            return "none";

        UWTilePos lOTile = UWScene.LevelLoader.WorldPositionToTile(lOBest.BodyPosition);
        UWTilePos lODoorTile = UWScene.LevelLoader.WorldPositionToTile(pODoor.Centre);
        string lsName = lOBest.Record != null && lOBest.Record.Npc != null ? "0x" + lOBest.Record.Npc.ID.ToString("X") : "?";

        pbBeside = Mathf.Abs(lOTile.X - lODoorTile.X) <= 1 && Mathf.Abs(lOTile.Y - lODoorTile.Y) <= 1;

        return "creature " + lsName + " in tile " + lOTile.X + "/" + lOTile.Y;
    }

    private void fUseDoor(UWDoor pODoor)
    {
        if (mbUw2)
            UWWorldViewUw2.Current.UseDoor(pODoor);
        else
            UWScene.Interaction.UseTarget(pODoor.GetComponentInParent<UWEntityInfo>());
    }

    /// <summary>The open tile beside a door's tile nearest to the door's own place in its tile (a door stands at one
    /// edge: from the far side its use is out of reach).</summary>
    private static bool fOpenNeighbour(UWLevel pOLevel, UWTilePos pOTile, UWObject pODoor, out UWTilePos pONeighbour)
    {
        int[] liDx = { 0, 0, 1, -1 };
        int[] liDy = { 1, -1, 0, 0 };
        float lfDoorX = pOTile.X + ((pODoor != null ? pODoor.XPos : 3) + 0.5f) / 8f;
        float lfDoorY = pOTile.Y + ((pODoor != null ? pODoor.YPos : 3) + 0.5f) / 8f;
        float lfBest = float.MaxValue;

        pONeighbour = pOTile;

        for (int liAt = 0; liAt < 4; liAt++)
        {
            int liX = pOTile.X + liDx[liAt];
            int liY = pOTile.Y + liDy[liAt];

            if (liX < 0 || liY < 0 || liX >= UWWorldScale.TilesPerAxis || liY >= UWWorldScale.TilesPerAxis)
                continue;

            UWTile lOTile = pOLevel.GetTile(liX, liY);

            if (lOTile == null || lOTile.TileType != UWTile.TileTypeEnum.open)
                continue;

            float lfDistance = ((liX + 0.5f - lfDoorX) * (liX + 0.5f - lfDoorX)) + ((liY + 0.5f - lfDoorY) * (liY + 0.5f - lfDoorY));

            if (lfDistance < lfBest)
            {
                lfBest = lfDistance;
                pONeighbour = new UWTilePos(liX, liY);
            }
        }

        return lfBest < float.MaxValue;
    }

    /// <summary>The map opened and closed (the second game's only when the map is carried).</summary>
    private IEnumerator fMap()
    {
        if (mbUw2)
        {
            UWGameScreenUw2 lOScreen = UWGameScreenUw2.Current;

            if (lOScreen == null || !lOScreen.ModernCarriesMap)
            {
                fSkip("map", "no map carried");
                yield break;
            }

            bool lbOpened = lOScreen.ModernOpenMap();

            yield return new WaitForSecondsRealtime(0.5f);
            yield return fShot("map");

            bool lbShown = UWMapScreenUw2.IsOpen;
            bool lbHeldUw2 = UWGameClock.IsHeld;
            UWMapScreenUw2 lOMap = lOScreen.GetComponent<UWMapScreenUw2>();

            if (lOMap != null)
                lOMap.Close();

            yield return new WaitForSecondsRealtime(0.5f);

            if (!lbOpened || !lbShown)
                fFail("map", "did not open");
            else if (!lbHeldUw2)
                fFail("map", "the world ran on while the map lay open (the original's map screen runs no physics)");
            else if (UWMapScreenUw2.IsOpen)
                fFail("map", "did not close");
            else if (fClockFree("map"))
                fOk("map", "opened (the world held) and closed");

            yield break;
        }

        UWHudMap lOHudMap = UWScene.GameUi != null ? UWScene.GameUi.Map : null;

        if (lOHudMap == null)
        {
            fFail("map", "no classic map");
            yield break;
        }

        bool lbFirstShown = lOHudMap.ShowMap(UWScene.LevelLoader.CurrentLevelIndex);

        yield return new WaitForSecondsRealtime(0.5f);
        yield return fShot("map");

        bool lbVisible = lOHudMap.IsMapVisible;
        bool lbHeld = UWGameClock.IsHeldBy(UWGameClock.MapHold);

        lOHudMap.HideMap();

        yield return new WaitForSecondsRealtime(0.5f);

        if (!lbFirstShown || !lbVisible)
            fFail("map", "did not open");
        else if (!lbHeld)
            fFail("map", "the world ran on while the map lay open (the original's map screen runs no physics)");
        else if (lOHudMap.IsMapVisible)
            fFail("map", "did not close");
        else if (fClockFree("map"))
            fOk("map", "opened (the world held) and closed");
    }

    /// <summary>The classic options opened and closed.</summary>
    private IEnumerator fOptions()
    {
        bool lbOpen;

        if (mbUw2)
        {
            UWGameScreenUw2 lOScreen = UWGameScreenUw2.Current;

            lOScreen.OpenOptions();
            yield return new WaitForSecondsRealtime(0.5f);
            lbOpen = UWGameScreenUw2.IsOptionsOpen;
            lOScreen.CloseOptions();
        }
        else
        {
            UWHudOptions lOOptions = UWScene.GameUi.Options;

            lOOptions.OpenByKey();
            yield return new WaitForSecondsRealtime(0.5f);
            lbOpen = lOOptions.IsOpen;
            lOOptions.CloseForSchemeChange();
        }

        yield return new WaitForSecondsRealtime(0.5f);

        bool lbStillOpen = mbUw2 ? UWGameScreenUw2.IsOptionsOpen : UWScene.GameUi.Options.IsOpen;

        if (!lbOpen)
            fFail("options", "did not open");
        else if (lbStillOpen)
            fFail("options", "did not close");
        else if (fClockFree("options"))
            fOk("options", "opened and closed");
    }

    /// <summary>The help window slid open and closed.</summary>
    private IEnumerator fHelp()
    {
        UWHelpWindow lOHelp = UWScene.GameUi != null ? UWScene.GameUi.GetComponent<UWHelpWindow>() : null;

        if (lOHelp == null)
        {
            fFail("help", "no help window");
            yield break;
        }

        lOHelp.SetOpenFromPanel(true);
        yield return new WaitForSecondsRealtime(1f);

        bool lbOpen = UWHelpLayout.IsOpen;

        lOHelp.SetOpenFromPanel(false);
        yield return new WaitForSecondsRealtime(1f);

        if (!lbOpen)
            fFail("help", "did not open");
        else if (UWHelpLayout.IsOpen)
            fFail("help", "did not close");
        else if (fClockFree("help"))
            fOk("help", "opened and closed");
    }

    /// <summary>
    /// THE BAG MENU OF A THING IN THE WORLD (cleanup plan 2 step F2-0, the net for step F-g, D82: the contract carries
    /// the thing's record, and the game finds its picture). With the free pointer, at the nearest thing to take (the
    /// player put onto its square first, in reach): the menu's entries for a thing to take; LOOK from the menu says
    /// something; PICK UP from the menu puts it onto the pointer (and it goes into the pack); and a menu opened at the next
    /// thing CLOSES ON ITS OWN when that thing leaves the world while it is open (taken past the menu through the game's
    /// own take). The menu's USE is not here: the second game's use from the menu goes by the press the world view kept
    /// (UWWorldViewUw2.UseFromMenu), which the run has none of - F-h's hand test takes it. The pointer and the bags as
    /// they were afterwards.
    /// </summary>
    private IEnumerator fWorldMenu()
    {
        UWModernBags lOBags = UWModernBags.Instance;
        IUWModernSession lOGame = UWModernUi.Session;

        if (lOBags == null || lOGame == null || lOGame.World == null)
        {
            fSkip("world menu", "no modern bags in this game");
            yield break;
        }

        UWEntityInfo lOThing = null;

        yield return fToNearestPickable(lOFound => lOThing = lOFound);

        if (lOThing == null)
        {
            fSkip("world menu", "nothing to pick up on this level");
            yield break;
        }

        bool lbWasFree = UWModernPointer.IsFree;
        bool lbBagsWereOpen = lOBags.IsOpen;
        Vector2 lOAt = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        string lsName = "id 0x" + lOThing.ObjectData.ID.ToString("X");
        List<string> lOProblems = new List<string>();

        if (!lbWasFree)
        {
            UWModernPointer.Free();
            yield return null;
            yield return null;
        }

        // The entries, and Look.
        lOBags.OpenWorldMenu(lOThing.ObjectData, null, false, true, lOAt);
        yield return null;

        string lsEntries = lOBags.Menu.EntriesText;

        if (!lOBags.Menu.IsWorldMenu)
            lOProblems.Add("the menu did not open (pointer " + (UWModernPointer.IsFree ? "free" : "locked") + ")");
        else if (lsEntries != "WorldUse, WorldPickUp, WorldLook, Cancel")
            lOProblems.Add("entries " + lsEntries);

        long llSaidBefore = fSaidCount();
        bool lbLookChosen = lOBags.Menu.ChooseForSmoke("WorldLook");

        yield return new WaitForSecondsRealtime(0.5f);

        if (mbUw2 ? UWGameScreenUw2.IsAskingYesNo : UWScene.Interaction.IsAskingYesNo)
        {
            if (mbUw2)
                UWGameScreenUw2.Current.ModernAnswerYesNo(false, false);
            else
                UWScene.Interaction.AnswerYesNo(false, false);

            yield return new WaitForSecondsRealtime(0.3f);
        }

        if (!lbLookChosen)
            lOProblems.Add("Look could not be chosen");
        else if (fSaidCount() <= llSaidBefore)
            lOProblems.Add("Look said nothing");

        if (lOBags.Menu.IsOpen)
            lOProblems.Add("the menu stayed open after Look");

        // Pick up.
        lOBags.OpenWorldMenu(lOThing.ObjectData, null, false, true, lOAt);
        yield return null;

        bool lbTakeChosen = lOBags.Menu.ChooseForSmoke("WorldPickUp");

        yield return new WaitForSecondsRealtime(0.3f);

        UWObject lOOnPointer = fWorldMenuPointerItem();

        if (!lbTakeChosen)
            lOProblems.Add("Pick up could not be chosen");
        else if (lOOnPointer == null)
            lOProblems.Add(lsName + " was not taken (reach or weight)");

        string lsStored = fWorldMenuStore();

        if (lsStored != null)
            lOProblems.Add(lsStored);

        // The next thing, gone while its menu is open.
        UWEntityInfo lONext = null;

        yield return fToNearestPickable(lOFound => lONext = lOFound);

        string lsGone = "no second thing on this level";

        if (lONext != null)
        {
            if (!UWModernPointer.IsFree)
            {
                UWModernPointer.Free();
                yield return null;
                yield return null;
            }

            lOBags.OpenWorldMenu(lONext.ObjectData, null, false, true, lOAt);
            yield return null;

            bool lbOpened = lOBags.Menu.IsWorldMenu;
            string lsNext = "id 0x" + lONext.ObjectData.ID.ToString("X");
            bool lbTakenPast = lOGame.World.TakeToPointer(lONext.ObjectData);

            yield return null;
            yield return null;

            // Its picture is gone with it now (Unity's null): the name was taken before.
            lsGone = lsNext + " taken past its menu closed the menu";

            if (!lbOpened)
                lOProblems.Add("the second menu did not open");
            else if (!lbTakenPast)
                lOProblems.Add("the second thing was not taken (reach or weight)");
            else if (lOBags.Menu.IsOpen)
                lOProblems.Add("the menu stayed open with its thing gone");

            lsStored = fWorldMenuStore();

            if (lsStored != null)
                lOProblems.Add(lsStored);
        }

        lOBags.Menu.Close();

        if (!lbBagsWereOpen && lOBags.IsOpen)
            lOBags.Close();

        if (!lbWasFree && UWModernPointer.IsFree)
            UWModernPointer.Lock();

        yield return new WaitForSecondsRealtime(0.3f);

        if (lOProblems.Count > 0)
            fFail("world menu", lsName + ": " + string.Join("; ", lOProblems));
        else if (fClockFree("world menu"))
            fOk("world menu", lsName + ": entries " + lsEntries + ", Look said something, Pick up took it into the pack; " + lsGone);
    }

    /// <summary>The player onto the square of the nearest thing to take, then that thing (the first game builds the
    /// level anew there: found again), null when none.</summary>
    private IEnumerator fToNearestPickable(Action<UWEntityInfo> pOFound)
    {
        UWEntityInfo lOThing = fNearestPickable();

        if (lOThing == null)
        {
            pOFound(null);
            yield break;
        }

        UWTilePos lOAt = UWScene.LevelLoader.WorldPositionToTile(lOThing.transform.position);

        UWScene.LevelLoader.Travel(UWTravelTarget.NowTo(0, lOAt.X, lOAt.Y));
        yield return new WaitForSecondsRealtime(1.5f);

        pOFound(fNearestPickable());
    }

    /// <summary>What hangs on the pointer of either game.</summary>
    private UWObject fWorldMenuPointerItem()
    {
        UWInventoryModel lOInventory = UWModernUi.Inventory;

        return lOInventory != null ? lOInventory.CursorItem : null;
    }

    /// <summary>The thing on the pointer into the pack or a bag in it, as the take step stores it; null when done (or
    /// nothing hung there), else what went wrong.</summary>
    private string fWorldMenuStore()
    {
        if (fWorldMenuPointerItem() == null)
            return null;

        if (mbUw2)
        {
            UWInventoryModel lOInventory = UWSessionControllerUw2.Current.Inventory;
            UWObject lOCarried = lOInventory.TakeCursorItem();

            return lOCarried != null && lOInventory.TryStoreAnywhere(lOCarried) ? null : "the taken thing could not go into the pack";
        }

        UWInventory lOPack = UWScene.Inventory;
        UWObject lOHeld = lOPack.TakeCursorItem();

        if (UWScene.ItemDrag != null)
            UWScene.ItemDrag.SmokeEndEmptyDrag();

        return lOHeld != null && lOPack.TryStoreAnywhere(lOHeld) ? null : "the taken thing could not go into the pack";
    }

    /// <summary>THE COMBAT LOG'S WINDOW (Todo 11.11, step L2): opened as the game menu opens it, on the screen with the run's lines
    /// (the log is on for the run), closed again; the help's Combat tab is on offer.</summary>
    private IEnumerator fCombatLogWindow()
    {
        UWModernCombatLog lOWindow = UWModernCombatLog.Instance;

        if (lOWindow == null)
        {
            fFail("combat log window", "none in the scene");
            yield break;
        }

        if (!lOWindow.IsOpen)
            lOWindow.Toggle();

        yield return new WaitForSecondsRealtime(0.5f);

        bool lbShown = lOWindow.IsShown;
        int liLines = UWCombatLog.Current.Count;

        yield return fShot("combatlog");

        // Its settings unfolded at half the ground, only for the shot (not saved).
        bool lbSettings = UWUserSettings.CombatLogSettingsOpen;
        int liOpacity = UWUserSettings.CombatLogOpacity;

        UWUserSettings.CombatLogSettingsOpen = true;
        UWUserSettings.CombatLogOpacity = 50;

        // The title bar as the pointer on the window shows it (the smoke's pointer may be anywhere).
        lOWindow.ShowTitleForShot = true;

        yield return new WaitForSecondsRealtime(0.3f);
        yield return fShot("combatlog-settings");

        bool lbTitleShown = lOWindow.IsTitleShown;

        UWUserSettings.CombatLogSettingsOpen = lbSettings;
        UWUserSettings.CombatLogOpacity = liOpacity;
        lOWindow.ShowTitleForShot = false;

        lOWindow.Close();

        yield return null;
        yield return null;

        if (!lbShown)
            fFail("combat log window", "not shown");
        else if (!lbTitleShown)
            fFail("combat log window", "no title bar for the shot");
        else if (lOWindow.IsShown)
            fFail("combat log window", "did not close");
        else if (!new UWHelpCombatTab().IsOffered)
            fFail("combat log window", "the help's Combat tab is not offered");
        else
            fOk("combat log window", "shown with " + liLines + " line(s) in the log, closed; the help's tab offered");
    }

    /// <summary>What the easy movement's gates say now (UWSessionMovement.EasyMove): the scheme's holds, the motion's
    /// gravity, speed and weight (MayEasyMove: no gravity and a speed below the weight), its state.</summary>
    private static string fEasyMoveGates(UWPlayerMovement pOMovement)
    {
        UWControlScheme lOScheme = UWControlScheme.Shared;
        UWPlayerMotion lOMotion = pOMovement != null ? pOMovement.Motion : null;
        string lsScheme = lOScheme != null ? "world input " + (lOScheme.IsWorldInputBlocked ? "BLOCKED" : "free") + " (" + lOScheme.HoldsText + ")"
            : "no scheme";
        string lsMotion = lOMotion != null ? "the motion " + lOMotion.CurrentState + ", gravity " + lOMotion.Params.Gravity + ", speed "
            + lOMotion.Params.Speed + " of weight " + lOMotion.MotionWeight + (lOMotion.MayEasyMove ? "" : ", MAY NOT EASY MOVE")
            : "no motion";

        return lsScheme + "; " + lsMotion + "; the clock's holds [" + UWGameClock.HoldsText + "]";
    }

    /// <summary>The modern scheme: switched to, an easy step, Classic Wide's page turn to the statistics and back, its
    /// preset as it was.</summary>
    private IEnumerator fModern()
    {
        UWControlScheme lOScheme = UWControlScheme.Shared;

        lOScheme.Choose(UWControlScheme.SchemeEnum.Modern);
        yield return new WaitForSecondsRealtime(1.5f);

        if (!UWControlScheme.IsModern)
        {
            fFail("modern", "the scheme did not switch");
            yield break;
        }

        UWPlayerMovement lOMovement = UWScene.Player != null ? UWScene.Player.GetComponent<UWPlayerMovement>() : null;
        float lfUntil = Time.realtimeSinceStartup + 2f;
        bool lbStepped = false;

        while (lOMovement != null && !(lbStepped = lOMovement.TryEasyMovement(UWEasyMovement.CommandTurnLeft)) && Time.realtimeSinceStartup < lfUntil)
            yield return null;

        yield return new WaitForSecondsRealtime(0.5f);

        yield return fShot("modern");

        if (lbStepped && fClockFree("modern"))
            fOk("modern", "switched, a turn taken");
        else if (!lbStepped)
            fFail("modern", "no easy turn was taken: " + fEasyMoveGates(lOMovement));

        yield return fPaging("paging modern");

        yield return fSavePage();
        yield return fGameWindow();
        yield return fCombatLogWindow();
        yield return fWorldMenu();

        int liPresetBefore = UWUserSettings.InterfacePreset;

        UWModernLayout.ChoosePreset(UWModernLayout.PresetEnum.Classic);
        yield return new WaitForSecondsRealtime(1f);

        if (!UWModernClassicFrame.IsActive)
        {
            fSkip("classic wide", "the preset is not active in this game");
        }
        else
        {
            yield return fShot("classicwide");

            UWModernClassicFrame.TurnTo(UWModernClassicFrame.PageEnum.Stats);
            yield return fWaitForPanel(() => UWModernClassicFrame.IsTurning);

            UWModernClassicFrame.PageEnum leFirst = UWModernClassicFrame.Page;

            UWModernClassicFrame.TurnTo(UWModernClassicFrame.PageEnum.Inventory);
            yield return fWaitForPanel(() => UWModernClassicFrame.IsTurning);

            if (leFirst != UWModernClassicFrame.PageEnum.Stats || UWModernClassicFrame.Page != UWModernClassicFrame.PageEnum.Inventory)
                fFail("classic wide", "turned to " + leFirst + " and back to " + UWModernClassicFrame.Page);
            else if (fClockFree("classic wide"))
                fOk("classic wide", "the frame's panel to the statistics and back");
        }

        UWModernLayout.ChoosePreset(liPresetBefore >= 0 && liPresetBefore <= (int)UWModernLayout.PresetEnum.Classic
            ? (UWModernLayout.PresetEnum)liPresetBefore : UWModernLayout.PresetEnum.Modern);
        yield return new WaitForSecondsRealtime(0.5f);
    }

    /// <summary>
    /// A START SEARCHES NO DRIVE (issue 49 follow-up, 2026-12-05): with a folder chosen in the Game window the game is
    /// found there, the Game window's installation list waits for the window, and Steam's libraries are not looked for.
    /// Skipped without a chosen folder: a first start searches once and keeps the find (UWUserSettings.FoundInstallPath).
    /// </summary>
    private void fStartSearch()
    {
        int liCandidates = UnderworldRevisited.UWSettings.CandidateSearches;
        int liSteam = UWDataImport.Install.UWGogInstall.SteamLibrarySearches;
        int liSaveWalks = UnderworldRevisited.UWSettings.OtherSaveSearches;
        string lsText = "the common folders searched " + liCandidates + " times, the drives for Steam " + liSteam + " times";

        // The second game started from the first game's installation, without a folder of its own (issue 49, second
        // follow-up): its saves are looked for once per run, Steam's libraries with them - named, not failed.
        if (liSaveWalks > 0)
            lsText += ", " + liSaveWalks + " of them for the saves of a game without a folder of its own";

        if (string.IsNullOrEmpty(UWUserSettings.GogInstallPath))
            fSkip("start search", "no folder chosen in the Game window (" + lsText + ")");
        else if (liCandidates != 0 || liSteam > liSaveWalks || liSaveWalks > 1)
            fFail("start search", lsText);
        else
            fOk("start search", lsText);
    }

    /// <summary>
    /// THE SAVE PAGE ASKS ONCE (issue 49, 2026-12-05: the game froze for seconds whenever the modern save or load page
    /// opened): the page stays open for sixty frames; the save folder is worked out once per slot as it opens, not every
    /// frame, and the drives are not searched for Steam's libraries again.
    /// </summary>
    private IEnumerator fSavePage()
    {
        UWModernHud lOHud = UWModernHud.Instance;

        if (lOHud == null || lOHud.Menu == null)
        {
            fSkip("save page", "no modern menu in this game");
            yield break;
        }

        int liAsksBefore = UnderworldRevisited.UWSettings.SavegameRootAsks;
        int liSearchesBefore = UWDataImport.Install.UWGogInstall.SteamLibrarySearches;

        lOHud.Menu.OpenMenu(UWModernGameMenu.PageEnum.Save);

        int liFrames = 0;

        for (; liFrames < 60 && lOHud.Menu.Page == UWModernGameMenu.PageEnum.Save; liFrames++)
            yield return null;

        UWModernGameMenu.PageEnum lePage = lOHud.Menu.Page;

        lOHud.Menu.CloseMenu();
        yield return null;

        int liAsks = UnderworldRevisited.UWSettings.SavegameRootAsks - liAsksBefore;
        int liSearches = UWDataImport.Install.UWGogInstall.SteamLibrarySearches - liSearchesBefore;
        string lsText = liFrames + " frames open, the save folder worked out " + liAsks + " times, the drives searched " + liSearches + " times";

        if (liFrames < 60)
            fFail("save page", "the page did not stay open (" + lePage + "): " + lsText);
        else if (liAsks > UWSavegameSlots.SlotCount || liSearches != 0)
            fFail("save page", lsText);
        else
            fOk("save page", lsText);
    }

    /// <summary>
    /// NOCLIP LEAVES THE BODY WHERE IT WAS FOR THE CREATURES AND THE SOUNDS (hand test 337, 2026-12-05: the second game's
    /// creatures followed the flying camera, and every creature's steps of the level played at full volume): the camera
    /// three tiles east of the body, then for ten frames the creatures' snapshot of the player, their view tile, the
    /// defender and the place the sounds are measured from must be the session's player's, which does not move. Back to
    /// the body's place, out of noclip.
    /// </summary>
    private IEnumerator fNoclip()
    {
        DebugFunctions lODebug = FindAnyObjectByType<DebugFunctions>();
        GameObject lOBody = UWScene.Player;
        UWWorld lOWorld = UWScene.World;
        UWPlayerMotion lOMotion = UWGameSession.Current.PlayerState.Motion;

        if (lODebug == null || lOBody == null || lOWorld == null || lOMotion == null || lODebug.IsSpectating)
        {
            fSkip("noclip", "no debug functions, body, world or motion core");
            yield break;
        }

        Vector3 lOBodyAt = lOBody.transform.position;
        int liX = lOMotion.Params.X;
        int liY = lOMotion.Params.Y;
        string lsOff = "";
        int liFrames = 0;

        lODebug.EnterSpectator(lOBodyAt + new Vector3(3f * UWWorldScale.TileSize, 0f, 0f));

        for (; liFrames < 10; liFrames++)
        {
            yield return null;

            ICreatureWorld lOCreatures = UWGameSession.Current.World.Creatures;
            CritterTarget lOSeen = lOCreatures.SnapshotPlayer();
            int liCoreX = (lOMotion.TileX << 3) | ((lOMotion.Params.X >> 5) & 7);
            int liCoreY = (lOMotion.TileY << 3) | ((lOMotion.Params.Y >> 5) & 7);
            Vector3 lOFeet = UWPlayerMovement.FeetPointOf(lOMotion);

            if (lOMotion.Params.X != liX || lOMotion.Params.Y != liY)
                lsOff += " the core moved (frame " + liFrames + ")";

            if (!lOSeen.Exists || lOSeen.X != liCoreX || lOSeen.Y != liCoreY || lOSeen.TileX != lOMotion.TileX || lOSeen.TileY != lOMotion.TileY)
                lsOff += " seen at " + lOSeen.X + "/" + lOSeen.Y + " (core " + liCoreX + "/" + liCoreY + ", frame " + liFrames + ")";

            UWTilePos lOView = lOCreatures.ViewTile;

            if (lOView.X != lOMotion.TileX || lOView.Y != lOMotion.TileY)
                lsOff += " view tile " + lOView.X + "/" + lOView.Y;

            if (!lOCreatures.TryGetPlayerAsDefender(out IUWAttackDefender lIDefender, out int liFeet, out int _) || lIDefender == null
                || liFeet != lOMotion.FeetZPos)
                lsOff += " no defender";

            if (!UWAudioService.TryGetListenerPosition(out Vector3 lOHeard) || Mathf.Abs(lOHeard.x - lOFeet.x) > 0.01f || Mathf.Abs(lOHeard.z - lOFeet.z) > 0.01f)
                lsOff += " heard from " + lOHeard.x.ToString("0.0") + "/" + lOHeard.z.ToString("0.0");

            if (lsOff.Length > 0)
                break;
        }

        // NO SAVE IN NOCLIP (one save path S3, D91 (a); fewer hand tests T1, 2026-12-16, test 391.3 by hand until then):
        // with the body switched off the save refuses with the game's message and writes nothing.
        string lsNoclipSlot = Path.Combine(msRoot, "NOCLIP");
        string lsNoclipSave = UWSavegameWriter.SaveTo(lsNoclipSlot, "noclip");
        int liNoclipFiles = Directory.Exists(lsNoclipSlot) ? Directory.GetFiles(lsNoclipSlot).Length : 0;
        string lsNoclipText = "the save said \"" + (lsNoclipSave ?? "nothing") + "\", " + liNoclipFiles + " file(s) written";

        if (lsNoclipSave == UWSavegameWriter.NoGameMessage && liNoclipFiles == 0)
            fOk("noclip save", lsNoclipText);
        else
            fFail("noclip save", lsNoclipText);

        lODebug.EnterSpectator(lOBodyAt);
        lODebug.LeaveSpectator();

        for (int liWait = 0; liWait < 5; liWait++)
            yield return null;

        if (!lOBody.activeInHierarchy)
            lsOff += " the body not back";

        string lsText = liFrames + " frames with the camera three tiles away: the creatures saw the player, the defender and the"
            + " sounds' place at the core's tile " + lOMotion.TileX + "/" + lOMotion.TileY;

        if (lsOff.Length > 0)
            fFail("noclip", lsText + "; WRONG:" + lsOff);
        else
            fOk("noclip", lsText);
    }

    /// <summary>
    /// A FLASH THROUGH NOCLIP (per user 2026-12-13: in the first game a hit's red flash caught by noclip stayed on the
    /// screen after it, until a load - the UI's coroutine that stepped the black died with the body's object): a flash of
    /// half a second, noclip for ten frames inside it, then the flash must end within three seconds.
    /// </summary>
    private IEnumerator fFlashThroughNoclip()
    {
        DebugFunctions lODebug = FindAnyObjectByType<DebugFunctions>();
        UWSessionBlack lOBlack = UWGameSession.Current.Black;
        GameObject lOBody = UWScene.Player;

        // A black or flash left from the step before ends first.
        for (int liWait = 0; liWait < 180 && lOBlack != null && lOBlack.IsActive; liWait++)
            yield return null;

        string lsMissing = lODebug == null ? "no debug functions" : lOBlack == null ? "no view black" : lOBody == null ? "no body"
            : lODebug.IsSpectating ? "noclip is on" : lOBlack.IsActive ? "a black still runs" : null;

        if (lsMissing != null)
        {
            fSkip("flash through noclip", lsMissing);
            yield break;
        }

        lOBlack.Flash(0xA8, 0.5f);

        if (!lOBlack.IsActive)
        {
            fSkip("flash through noclip", "the flash was refused");
            yield break;
        }

        yield return null;

        Vector3 lOBodyAt = lOBody.transform.position;

        lODebug.EnterSpectator(lOBodyAt + new Vector3(3f * UWWorldScale.TileSize, 0f, 0f));

        for (int liFrame = 0; liFrame < 10; liFrame++)
            yield return null;

        lODebug.EnterSpectator(lOBodyAt);
        lODebug.LeaveSpectator();

        float lfFrom = Time.realtimeSinceStartup;
        float lfWaited = 0f;

        while (lOBlack.IsActive && lfWaited < 3f)
        {
            yield return null;

            lfWaited = Time.realtimeSinceStartup - lfFrom;
        }

        if (lOBlack.IsActive)
            fFail("flash through noclip", "the flash still runs three seconds after noclip ended (alpha " + lOBlack.Alpha.ToString("0.00") + ")");
        else
            fOk("flash through noclip", "the flash ended " + lfWaited.ToString("0.00") + " s after noclip ended");
    }

    /// <summary>
    /// THE GAME WINDOW SEARCHES NO DRIVE (issue 49, second follow-up, 2026-12-05: in the first game, after the second had
    /// run once, every opening of the Game window over the game menu froze the game): the window stays open for three
    /// seconds over the modern menu; its installation list is made without a search, the save line's folder without the
    /// walk over the common folders beyond the one a run may make, and Steam's libraries are not looked for again.
    /// </summary>
    private IEnumerator fGameWindow()
    {
        UWModernHud lOHud = UWModernHud.Instance;

        if (lOHud == null || lOHud.Menu == null)
        {
            fSkip("game window", "no modern menu in this game");
            yield break;
        }

        int liInstallationsBefore = UWSetupMenu.InstallationSearches;
        int liSteamBefore = UWDataImport.Install.UWGogInstall.SteamLibrarySearches;
        int liWalksBefore = UnderworldRevisited.UWSettings.OtherSaveSearches;
        int liAsksBefore = UnderworldRevisited.UWSettings.SavegameRootAsks;

        lOHud.Menu.OpenMenu(UWModernGameMenu.PageEnum.Main);
        yield return null;
        UWSetupMenu.OpenGameWindow();

        int liFrames = 0;
        bool lbShown = false;
        // Three seconds, so an ask once a second would show (2026-12-05).
        float lfUntil = Time.realtimeSinceStartup + 3f;

        for (; Time.realtimeSinceStartup < lfUntil; liFrames++)
        {
            yield return null;
            lbShown |= UWSetupMenu.IsGameWindowShown;
        }

        UWSetupMenu.CloseWindow();
        lOHud.Menu.CloseMenu();
        yield return null;

        int liInstallations = UWSetupMenu.InstallationSearches - liInstallationsBefore;
        int liSteam = UWDataImport.Install.UWGogInstall.SteamLibrarySearches - liSteamBefore;
        int liWalks = UnderworldRevisited.UWSettings.OtherSaveSearches - liWalksBefore;
        int liAsks = UnderworldRevisited.UWSettings.SavegameRootAsks - liAsksBefore;
        string lsText = liFrames + " frames (three seconds) open, installations searched " + liInstallations + " times, the common folders walked for the saves "
            + liWalks + " times (" + UnderworldRevisited.UWSettings.OtherSaveSearches + " in the run), the drives searched for Steam " + liSteam + " times, "
            + "the save folder worked out " + liAsks + " times";

        if (!lbShown)
            fFail("game window", "the window did not show: " + lsText);
        // The save folder at most twice: the list's installation of the saves, the save line - once per opening, not once a
        // second (2026-12-05).
        else if (liInstallations != 0 || UnderworldRevisited.UWSettings.OtherSaveSearches > 1 || (liSteam != 0 && liWalks == 0) || liAsks > 2)
            fFail("game window", lsText);
        else
            fOk("game window", lsText);
    }

    private IEnumerator fLevelChange(int piStartLevel, UWTilePos pOStart)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        int liLevels = mbUw2 ? UWLevArkFile.Uw2LevelCount : UWLevArkFile.Uw1.LevelCount;
        int liNext = piStartLevel + 1 < liLevels && (mbUw2 || piStartLevel + 1 < 8) ? piStartLevel + 1 : piStartLevel - 1;

        // Clear of the transition cooldown, on a running clock.
        UWGameClock.ReleaseAll();
        yield return new WaitForSecondsRealtime(1f);

        // THE CARRIED THINGS OVER THE CHANGE (phase E2 step E8-0): as many after as before, and which of them hold a
        // number of the level they are on (UWCarriedSlots): after each change every one of them, in both games (E8e,
        // D46; before it the second game's took none). Before the first change a thing the smoke made is unnumbered.
        string lsCarriedBefore = fCarriedReport(out int liCarriedBefore);

        // THE USE-ON MODE ENDS WITH THE LEVEL (ChangeLevel: GameInputMode 2 with a thing at the pointer is left; E8d
        // candidate 4): a lockpick waits for its target when the level changes.
        UWInventoryModel lOModel = mbUw2
            ? (UWSessionControllerUw2.Current.Inventory)
            : (UWScene.Inventory != null ? UWScene.Inventory.Model : null);
        UWObject lOPick = new UWObject((ushort)UWObjectMechanics.LockpickObjectId);
        bool lbPicked = lOModel != null && lOModel.TryAddToBackpack(lOPick);
        bool lbWaitedBefore = false;

        if (lbPicked)
        {
            fSmokeUseCarried(lOPick);
            yield return new WaitForSecondsRealtime(0.3f);
            lbWaitedBefore = fSmokeUseOnWaits();
        }

        // THE SECOND GAME'S CHANGE OF LEVEL CAPS THE MANA (restore_mana(ThePlayer, 0), E8f, D47): a conversation's value
        // above the maximum stays until then (CONVVARS.C), the change brings it down to the maximum. Not on the Academy's
        // levels; the smoke's levels are outside them. The first game has no such call.
        UWPlayerVitals lOVitals = UWSessionPlayer.CurrentVitals;
        int liManaBefore = lOVitals != null ? lOVitals.CurrentMana : -1;

        if (mbUw2 && lOVitals != null)
            lOVitals.ApplyConversationValues(lOVitals.Hunger, lOVitals.CurrentHP, lOVitals.MaxMana + 5, lOVitals.Poison);

        int liManaRaised = lOVitals != null ? lOVitals.CurrentMana : -1;

        fTravel(liNext, 32, 32);
        yield return new WaitForSecondsRealtime(2f);

        int liManaAfter = lOVitals != null ? lOVitals.CurrentMana : -1;
        bool lbManaCapped = lOVitals != null && liManaAfter == lOVitals.MaxMana;
        string lsMana = !mbUw2 || lOVitals == null ? string.Empty
            : "; mana raised to " + liManaRaised + " of " + lOVitals.MaxMana + ", after the change " + liManaAfter;

        if (mbUw2 && lOVitals != null)
            lOVitals.ApplyConversationValues(lOVitals.Hunger, lOVitals.CurrentHP, Mathf.Min(liManaBefore, lOVitals.MaxMana), lOVitals.Poison);

        bool lbWaitsAfter = fSmokeUseOnWaits();
        string lsUseOn = !lbPicked ? "; no room for the lockpick, the use-on mode not tried"
            : "; the lockpick's use-on mode " + (lbWaitedBefore ? "waited" : "DID NOT WAIT") + " and " + (lbWaitsAfter ? "STILL WAITS" : "ended")
                + " with the level";

        if (lbWaitsAfter)
            fSmokeLetUseOnGo();

        if (lbPicked)
            lOModel.RemoveItem(lOPick);

        int liThere = lOLoader.CurrentLevelIndex;
        string lsCarriedThere = fCarriedReport(out int liCarriedThere, out bool lbAllThere);

        fTravel(piStartLevel, pOStart.X, pOStart.Y);
        yield return new WaitForSecondsRealtime(2f);

        string lsCarriedBack = fCarriedReport(out int liCarriedBack, out bool lbAllBack);
        string lsCarried = "; carried " + lsCarriedBefore + ", there " + lsCarriedThere + ", back " + lsCarriedBack;

        if (liCarriedThere != liCarriedBefore || liCarriedBack != liCarriedBefore)
            fFail("level change", "the carried things changed over the level change" + lsCarried);
        else if (!lbAllThere || !lbAllBack)
            fFail("level change", "a carried thing holds no number of the level it is on" + lsCarried);
        else if (lbPicked && (!lbWaitedBefore || lbWaitsAfter))
            fFail("level change", "the use-on mode is not ended by the level change" + lsUseOn);
        else if (mbUw2 && lOVitals != null && !lbManaCapped)
            fFail("level change", "the mana above the maximum is not capped by the level change" + lsMana);
        else if (liThere == liNext && lOLoader.CurrentLevelIndex == piStartLevel)
            fOk("level change", "to level " + (liNext + 1) + " and back to " + (piStartLevel + 1) + lsCarried + lsUseOn + lsMana);
        else
            fFail("level change", "wanted " + (liNext + 1) + " and back to " + (piStartLevel + 1) + ", was on " + (liThere + 1)
                + " and then " + (lOLoader.CurrentLevelIndex + 1));

        fCheckWear("wear after the level change");
    }

    /// <summary>What the player carries, counted with the contents (UWObjectLimitRules.CountObjects), and of the things
    /// carried themselves how many have a number and how many of those numbers the level they are on now still has
    /// on its free list.</summary>
    private static string fCarriedReport(out int piCount)
    {
        return fCarriedReport(out piCount, out bool _);
    }

    /// <summary>fCarriedReport, and whether every thing carried holds a number this level has taken (E8e: both games'
    /// carried things take their numbers on every change of level).</summary>
    private static string fCarriedReport(out int piCount, out bool pbAllHere)
    {
        pbAllHere = false;

        UWInventoryModel lOModel = UWSessionPlayer.Current != null ? UWSessionPlayer.Current.Inventory : null;
        UWLevel lOLevel = UWScene.LevelLoader != null ? UWScene.LevelLoader.CurrentLevel : null;

        piCount = 0;

        if (lOModel == null)
            return "no inventory";

        List<UWObject> lORoots = new List<UWObject>();

        lORoots.AddRange(lOModel.EquipSlots);
        lORoots.AddRange(lOModel.Backpack);
        lORoots.Add(lOModel.CursorItem);

        int liNumbered = 0;
        int liOthers = 0;
        int liThings = 0;

        foreach (UWObject lOThing in lORoots)
        {
            if (lOThing != null)
                liThings++;

            if (lOThing == null || lOThing.SlotIndex <= 0)
                continue;

            liNumbered++;

            // A number still on the level's free list was not taken there (a thing carried in from another level).
            if (lOLevel != null && lOLevel.IsStaticSlotFree(lOThing.SlotIndex))
                liOthers++;
        }

        piCount = UWObjectLimitRules.CountObjects(lORoots);
        pbAllHere = liNumbered == liThings && liOthers == 0;

        return piCount + " (" + liNumbered + " numbered, " + liOthers + " of them a number this level has free)";
    }

    private void fTravel(int piLevel, int piTileX, int piTileY)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        lOLoader.Travel(UWTravelTarget.NowTo(piLevel + 1, piTileX, piTileY));
    }

    /// <summary>
    /// WHAT ONLY THE SAVE'S CAPTURE WRITES (cleanup plan 2 E11b-0, a measure; A CHECK SINCE E12a, D66: nothing but a
    /// creature's fine place beside a wall, D64): the current level's objects as
    /// LEV.ARK writes them (the eight bytes, a creature's record bytes) and the tiles' lists, before and after the world's
    /// capture that the save runs first (UWLevelLoader.CaptureWorld, the core's UWWorldCapture.CaptureLevel since E11b-1). The save that follows captures again and finds it done.
    /// </summary>
    private void fCaptureMeasure()
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWLevel lOLevel = lOLoader != null ? lOLoader.CurrentLevel : null;

        if (lOLevel == null || lOLevel.Masterlist == null || lOLevel.TileData == null)
        {
            fSkip("capture measure", "no level");
            return;
        }

        Dictionary<UWObject, int> lOIndex = new Dictionary<UWObject, int>();

        for (int liAt = 0; liAt < lOLevel.Masterlist.Count; liAt++)
        {
            if (lOLevel.Masterlist[liAt] != null && !lOIndex.ContainsKey(lOLevel.Masterlist[liAt]))
                lOIndex[lOLevel.Masterlist[liAt]] = liAt;
        }

        string[] lsBefore = fObjectImages(lOLevel, lOIndex, out string[] lsListsBefore);

        lOLoader.CaptureWorld();

        string[] lsAfter = fObjectImages(lOLevel, lOIndex, out string[] lsListsAfter);
        Dictionary<string, int> lOKinds = new Dictionary<string, int>();
        int liChanged = 0;

        for (int liAt = 0; liAt < lsBefore.Length; liAt++)
        {
            if (lsBefore[liAt] == lsAfter[liAt])
                continue;

            UWObject lOObject = lOLevel.Masterlist[liAt];
            string lsKind = fCaptureKind(lOObject, lsBefore[liAt], lsAfter[liAt]);

            liChanged++;
            lOKinds[lsKind] = (lOKinds.TryGetValue(lsKind, out int liHad) ? liHad : 0) + 1;
        }

        int liLists = 0;

        for (int liTile = 0; liTile < lsListsBefore.Length; liTile++)
        {
            if (lsListsBefore[liTile] != lsListsAfter[liTile])
                liLists++;
        }

        string lsKinds = lOKinds.Count == 0 ? "none" : string.Join(", ", lOKinds.OrderBy(p => p.Key).Select(p => p.Key + " " + p.Value));
        string lsText = "the save's capture on level " + (lOLoader.CurrentLevelIndex + 1) + " changed " + liChanged
            + " of " + lsBefore.Length + " objects (" + lsKinds + ") and " + liLists + " tile list(s); " + (UWGameSession.Current != null ? UWGameSession.Current.World.Actors.Count : -1)
            + " creature actor(s) in the core's list";

        // A CHECK SINCE E12a (D66): everything is written through the moment it changes; only a creature's fine place beside
        // a wall is the save's own (D64).
        if (liLists == 0 && lOKinds.Keys.All(psKind => psKind == "creature fine place"))
            fOk("capture measure", lsText);
        else
            fFail("capture measure", lsText + "; a writer no longer writes through");
    }

    /// <summary>Every master-list object as the writer sees it: its eight bytes, a creature's record bytes, its tile; and
    /// every tile's list by master-list index.</summary>
    private static string[] fObjectImages(UWLevel pOLevel, Dictionary<UWObject, int> pOIndex, out string[] psLists)
    {
        string[] lsImages = new string[pOLevel.Masterlist.Count];
        byte[] lyRecord = new byte[UWObjectRecordCodec.RecordSize];

        for (int liAt = 0; liAt < lsImages.Length; liAt++)
        {
            UWObject lOObject = pOLevel.Masterlist[liAt];

            if (lOObject == null)
            {
                lsImages[liAt] = "-";
                continue;
            }

            UWObjectRecordCodec.Write(lyRecord, 0, lOObject);

            // The fine place (word 1's bits 10-15) apart: the one thing only a save may write (the wall clearance, D64).
            lyRecord[3] &= 0x03;

            string lsImage = BitConverter.ToString(lyRecord) + "|" + lOObject.TileX + "/" + lOObject.TileY + "|";

            if (lOObject is UWNpc lONpc)
                lsImage += (lONpc.RawNpcBytes != null ? BitConverter.ToString(lONpc.RawNpcBytes) : "-") + " hp" + lONpc.HitPoints
                    + " a" + lONpc.NPCAttitude + " g" + lONpc.NPCGoal;

            lsImage += "|" + lOObject.XPos + "/" + lOObject.YPos;

            lsImages[liAt] = lsImage;
        }

        psLists = new string[pOLevel.TileData.Length];

        for (int liTile = 0; liTile < psLists.Length; liTile++)
        {
            UWTile lOTile = pOLevel.TileData[liTile];

            psLists[liTile] = lOTile == null || lOTile.ObjectsInTile == null ? ""
                : string.Join(",", lOTile.ObjectsInTile.Select(o => o != null && pOIndex.TryGetValue(o, out int liIndex) ? liIndex : -1));
        }

        return lsImages;
    }

    private static string fCaptureKind(UWObject pOObject, string psBefore, string psAfter)
    {
        if (pOObject is UWNpc)
        {
            string[] lsWas = psBefore.Split('|');
            string[] lsIs = psAfter.Split('|');
            List<string> lsParts = new List<string>();

            if (lsWas[0] != lsIs[0])
                lsParts.Add("bytes");

            if (lsWas[1] != lsIs[1])
                lsParts.Add("tile");

            if (lsWas[2] != lsIs[2])
                lsParts.Add("record");

            if (lsWas[3] != lsIs[3])
                lsParts.Add("fine place");

            return "creature " + string.Join("+", lsParts);
        }

        if (pOObject.ID >= UWObjectIds.FirstClosedDoor && pOObject.ID <= UWObjectIds.LastOpenDoor)
            return "door";

        if (pOObject.ID == UWObjectMechanics.LockObjectId)
            return "lock";

        return "other 0x" + pOObject.ID.ToString("X3");
    }

    /// <summary>
    /// THE QUICK SAVE AND LOAD (D85-D88, 2026-12-15), through UWQuickSlot as the keys run it, into the run's scratch root
    /// (UWSettings.ScriptedSavegameRoot for this step only): the quick load with the slot empty loads nothing, the quick
    /// save writes SAVE5 under the quick name and leaves the four slots as they were, the quick load brings the world
    /// back from SAVE5 at the place saved.
    /// </summary>
    private IEnumerator fQuickSlot()
    {
        const string lsStep = "quick save and load";
        int liQuick = UWSavegameSlots.QuickSlot;
        string lsQuick = Path.Combine(msRoot, "SAVE" + liQuick);
        int liLevel = UWScene.LevelLoader.CurrentLevelIndex;
        UWTilePos lOTile = fPlayerTile();

        if (Directory.Exists(lsQuick))
            Directory.Delete(lsQuick, true);

        string lsFour = fFourSlots();
        string lsLoadedBefore = UWGameStart.SavePath;
        bool lbTaken;

        UnderworldRevisited.UWSettings.ScriptedSavegameRoot = msRoot;

        try
        {
            lbTaken = UWQuickSlot.Load();
        }
        finally
        {
            UnderworldRevisited.UWSettings.ScriptedSavegameRoot = null;
        }

        yield return new WaitForSecondsRealtime(0.3f);

        if (!lbTaken || UWGameStart.SavePath != lsLoadedBefore || !fWorldReady())
        {
            fFail(lsStep, "the quick load of an empty slot " + (!lbTaken ? "was not taken" : "loaded or left no world"));
            yield break;
        }

        UnderworldRevisited.UWSettings.ScriptedSavegameRoot = msRoot;

        try
        {
            lbTaken = UWQuickSlot.Save();
        }
        finally
        {
            UnderworldRevisited.UWSettings.ScriptedSavegameRoot = null;
        }

        string lsName = UWSavegameSlots.GetName(msRoot, liQuick);

        if (!lbTaken || !UWSavegameSlots.Exists(msRoot, liQuick))
        {
            fFail(lsStep, "the quick save wrote nothing into " + lsQuick);
            yield break;
        }

        if (lsName != UWQuickSlot.Name)
            fFail(lsStep, "the quick slot is named \"" + lsName + "\", not \"" + UWQuickSlot.Name + "\"");

        if (fFourSlots() != lsFour)
            fFail(lsStep, "the four slots changed with the quick save: " + lsFour + " -> " + fFourSlots());

        UnderworldRevisited.UWSettings.ScriptedSavegameRoot = msRoot;

        try
        {
            lbTaken = UWQuickSlot.Load();
        }
        finally
        {
            UnderworldRevisited.UWSettings.ScriptedSavegameRoot = null;
        }

        if (!lbTaken)
        {
            fFail(lsStep, "the quick load of SAVE" + liQuick + " was not taken");
            yield break;
        }

        yield return fAwaitWorld("quick load");

        if (!fWorldReady())
            yield break;

        int liLoadedLevel = UWScene.LevelLoader.CurrentLevelIndex;
        UWTilePos lOLoaded = fPlayerTile();
        string lsFrom = UWGameStart.SavePath != null ? Path.GetFileName(UWGameStart.SavePath.TrimEnd('\\', '/')) : "(none)";

        if (lsFrom == "SAVE" + liQuick && liLoadedLevel == liLevel && Math.Abs(lOLoaded.X - lOTile.X) <= 1 && Math.Abs(lOLoaded.Y - lOTile.Y) <= 1)
            fOk(lsStep, "empty slot loaded nothing, saved as \"" + lsName + "\" (the four slots untouched), loaded from " + lsFrom
                + " at level " + (liLoadedLevel + 1) + ", tile " + lOLoaded.X + "/" + lOLoaded.Y);
        else
            fFail(lsStep, "saved at level " + (liLevel + 1) + " " + lOTile.X + "/" + lOTile.Y + ", loaded from " + lsFrom + " at level "
                + (liLoadedLevel + 1) + " " + lOLoaded.X + "/" + lOLoaded.Y);
    }

    /// <summary>The scratch root's four slots as one line: each slot's PLAYER.DAT time, or "-" for none.</summary>
    private string fFourSlots()
    {
        StringBuilder lOLine = new StringBuilder();

        for (int liSlot = 1; liSlot <= UWSavegameSlots.SlotCount; liSlot++)
        {
            string lsFile = Path.Combine(msRoot, "SAVE" + liSlot, "PLAYER.DAT");

            lOLine.Append(liSlot == 1 ? "" : " ").Append(File.Exists(lsFile) ? File.GetLastWriteTimeUtc(lsFile).Ticks.ToString() : "-");
        }

        return lOLine.ToString();
    }

    private IEnumerator fSaveAndLoad()
    {
        string lsSlot = Path.Combine(msRoot, "SAVE2");
        int liLevel = UWScene.LevelLoader.CurrentLevelIndex;
        UWTilePos lOTile = fPlayerTile();

        Directory.CreateDirectory(lsSlot);

        fCaptureMeasure();

        string lsError = UWSavegameWriter.SaveTo(lsSlot, "smoke");

        if (lsError != null)
        {
            fFail("save", lsError);
            yield break;
        }

        fOk("save", "into the scratch slot at level " + (liLevel + 1) + ", tile " + lOTile.X + "/" + lOTile.Y);
        fCheckAnotherSlot(lsSlot);

        // THE SAVED GAME TIME'S ROUND TRIP (phase E step E1c): what the save holds comes back, and from there the loaded
        // game's clock moves it on.
        long llSavedAt = fSavedGameTime();
        UWPlayerMovement lOSavedBody = UWScene.Player != null ? UWScene.Player.GetComponent<UWPlayerMovement>() : null;
        int liSavedYaw = lOSavedBody != null && lOSavedBody.UsesMotionCore ? lOSavedBody.Motion.CameraYaw : -1;

        yield return fLoad(lsSlot, 2, "load the save");

        if (!fWorldReady())
            yield break;

        fHeadingAfterLoad("heading after loading the save", liSavedYaw);

        long llLoadedTime = fSavedGameTime();
        long llSinceLoad = UWGameSession.Current.Clock.Now;
        string lsRoundTrip = "saved at " + llSavedAt + ", " + (llLoadedTime - llSavedAt) + " further on after the load, and the loaded game's clock has run "
            + llSinceLoad;

        // The second game's vitals can be made a frame after the clock was first fed; they take that frame's time with
        // their first (UWRunTicksReader). Told, no check: until 2026-12-04 this was the 4 ticks the step failed by.
        if (mbUw2 && UWPlayerPolicyUw2.Current != null)
            lsRoundTrip += "; of it the vitals took " + UWPlayerPolicyUw2.Current.FrameTimeCaughtUp + " from frames before their first";

        if (llSavedAt >= 0 && llLoadedTime - llSavedAt == llSinceLoad)
            fOk("saved time after the load", lsRoundTrip);
        else
            fFail("saved time after the load", lsRoundTrip);

        int liLoadedLevel = UWScene.LevelLoader.CurrentLevelIndex;
        UWTilePos lOLoaded = fPlayerTile();

        if (liLoadedLevel == liLevel && Math.Abs(lOLoaded.X - lOTile.X) <= 1 && Math.Abs(lOLoaded.Y - lOTile.Y) <= 1)
            fOk("save and load", "back at level " + (liLoadedLevel + 1) + ", tile " + lOLoaded.X + "/" + lOLoaded.Y);
        else
            fFail("save and load", "saved at level " + (liLevel + 1) + " " + lOTile.X + "/" + lOTile.Y + ", loaded at level "
                + (liLoadedLevel + 1) + " " + lOLoaded.X + "/" + lOLoaded.Y);

        fCheckWear("wear after save and load");

        yield return fSaveTwice(lsSlot, liLevel, lOTile);
    }

    /// <summary>The files a save replaces in its slot and backs up once (UWSaveCodec, D97 (b)).</summary>
    private string[] fReplacedFiles()
    {
        return mbUw2 ? new[] { "PLAYER.DAT", "LEV.ARK", "BGLOBALS.DAT", "SCD.ARK" } : new[] { "PLAYER.DAT", "LEV.ARK", "BGLOBALS.DAT" };
    }

    /// <summary>
    /// A SAVE INTO ANOTHER SLOT (fewer hand tests T1, 2026-12-16; tests 391.1 and 391.2 by hand until then): the game
    /// loaded from SAVE1 saved into the empty SAVE2 - the slot becomes the loaded save (one save codec C3, D98 (a)) and,
    /// empty before, gets no .bak copy (D97 (b)).
    /// </summary>
    private void fCheckAnotherSlot(string psSlot)
    {
        string lsLoaded = UWGameSession.Current != null ? UWGameSession.Current.World.SavegamePath : null;
        bool lbAdopted = lsLoaded != null && string.Equals(Path.GetFullPath(lsLoaded).TrimEnd('\\', '/'),
            Path.GetFullPath(psSlot).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
        string[] lsBackups = Directory.GetFiles(psSlot, "*.bak");
        string lsText = "the loaded save is now " + (lsLoaded != null ? Path.GetFileName(lsLoaded) : "none") + ", .bak copies in the slot: "
            + lsBackups.Length;

        if (lbAdopted && lsBackups.Length == 0)
            fOk("another slot", lsText);
        else
            fFail("another slot", lsText);
    }

    /// <summary>
    /// TWICE INTO THE SAME SLOT (fewer hand tests T1, 2026-12-16; test 391.1 and 391.2 by hand until then): the first save's
    /// files kept aside, a level further on saved into SAVE2 again - each replaced file gets a .bak holding the first save's,
    /// the player's file itself moves on; a third save leaves the .bak as they are. SAVE2 then loads on the second level,
    /// and the first save's copy brings the game back to where the following steps expect it.
    /// </summary>
    private IEnumerator fSaveTwice(string psSlot, int piLevel, UWTilePos pOTile)
    {
        string lsFirst = Path.Combine(msRoot, "FIRST");

        if (Directory.Exists(lsFirst))
            Directory.Delete(lsFirst, true);

        CopySaveFolder(psSlot, lsFirst);

        int liLevels = mbUw2 ? UWLevArkFile.Uw2LevelCount : UWLevArkFile.Uw1.LevelCount;
        int liNext = piLevel + 1 < liLevels && (mbUw2 || piLevel + 1 < 8) ? piLevel + 1 : piLevel - 1;

        // THE SECOND SAVE ON LEVEL 5 (2026-12-16): one UW2 run saved on level 34 and loaded on 5, where the second game
        // wakes after a death; the step now waits for the arrival instead of two seconds and says on a failure what
        // the slot's PLAYER.DAT holds, the deaths since the travel and the hit points.
        int liDeathsBefore = miDeathsLogged;
        UWPlayerVitals lOVitals = fVitalsOfPlayer();
        int liHitPointsBefore = lOVitals != null ? lOVitals.CurrentHP : -1;

        UWGameClock.ReleaseAll();
        fTravel(liNext, 32, 32);

        float lfArriveBy = Time.realtimeSinceStartup + 10f;

        while (Time.realtimeSinceStartup < lfArriveBy && !(fWorldReady() && UWScene.LevelLoader.CurrentLevelIndex == liNext))
            yield return null;

        yield return new WaitForSecondsRealtime(0.25f);

        lOVitals = fVitalsOfPlayer();

        string lsFacts = (miDeathsLogged - liDeathsBefore) + " death(s) since the travel, hit points " + liHitPointsBefore + " before it and "
            + (lOVitals != null ? lOVitals.CurrentHP : -1) + " at the save";
        int liThere = UWScene.LevelLoader.CurrentLevelIndex;
        List<string> lOWrong = new List<string>();

        for (int liSave = 2; liSave <= 3; liSave++)
        {
            string lsError = UWSavegameWriter.SaveTo(psSlot, "smoke " + liSave);

            if (lsError != null)
            {
                lOWrong.Add("save " + liSave + ": " + lsError);
                break;
            }

            foreach (string lsFile in fReplacedFiles())
            {
                string lsBackup = Path.Combine(psSlot, lsFile + ".bak");
                string lsKept = Path.Combine(lsFirst, lsFile);

                if (!File.Exists(lsBackup))
                    lOWrong.Add("save " + liSave + ": no " + lsFile + ".bak");
                else if (!File.Exists(lsKept) || !File.ReadAllBytes(lsBackup).SequenceEqual(File.ReadAllBytes(lsKept)))
                    lOWrong.Add("save " + liSave + ": " + lsFile + ".bak is not the first save's");
            }
        }

        if (File.ReadAllBytes(Path.Combine(psSlot, "PLAYER.DAT")).SequenceEqual(File.ReadAllBytes(Path.Combine(lsFirst, "PLAYER.DAT"))))
            lOWrong.Add("PLAYER.DAT did not move on");

        string lsText = fReplacedFiles().Length + " files each with a .bak of the first save after the second and the third save,"
            + " saved on level " + (liThere + 1);

        if (lOWrong.Count == 0)
            fOk("save twice", lsText);
        else
            fFail("save twice", string.Join("; ", lOWrong));

        yield return fLoad(psSlot, 2, "load the second save");

        if (!fWorldReady())
            yield break;

        int liLoaded = UWScene.LevelLoader.CurrentLevelIndex;

        if (liLoaded == liThere)
            fOk("load the second save", "on level " + (liLoaded + 1) + " as saved");
        else
            fFail("load the second save", "saved on level " + (liThere + 1) + ", loaded on " + (liLoaded + 1) + "; the slot's PLAYER.DAT says level "
                + fSavedLevel(psSlot) + "; " + lsFacts);

        yield return fLoad(lsFirst, 3, "back to the first save");

        if (!fWorldReady())
            yield break;

        UWTilePos lOBack = fPlayerTile();

        if (UWScene.LevelLoader.CurrentLevelIndex == piLevel && Math.Abs(lOBack.X - pOTile.X) <= 1 && Math.Abs(lOBack.Y - pOTile.Y) <= 1)
            fOk("back to the first save", "level " + (piLevel + 1) + ", tile " + lOBack.X + "/" + lOBack.Y);
        else
            fFail("back to the first save", "wanted level " + (piLevel + 1) + " " + pOTile.X + "/" + pOTile.Y + ", is on level "
                + (UWScene.LevelLoader.CurrentLevelIndex + 1) + " " + lOBack.X + "/" + lOBack.Y);
    }

    /// <summary>The dungeon level a slot's PLAYER.DAT holds, as the save wrote it (-1 unread).</summary>
    private int fSavedLevel(string psSlot)
    {
        try
        {
            if (!mbUw2)
                return new UWPlayerData(psSlot).DungeonLevel;

            UWPlayerFile lOFile = UWPlayerFile.Read(File.ReadAllBytes(Path.Combine(psSlot, "PLAYER.DAT")), UWGame.Uw2);

            return lOFile != null ? UWPlayerRecordUw2.Level(lOFile) : -1;
        }
        catch (Exception)
        {
            return -1;
        }
    }

    // ------------------------------------------------- The wear of a thing (2026-12-02)

    /// <summary>The thing the wear step hit: its level, id, record position and the quality the blow left; no thing
    /// when the step found none.</summary>
    private int miWornLevel = -1;
    private UWObject mOWorn;
    private int miWornQuality;

    /// <summary>
    /// A THING KEEPS ITS WEAR (2026-12-02, damage_object writes it into the quality; ours did for doors only, and the
    /// condition of a barrel or chest cannot be seen, so the user could not test it by hand): the first thing with a
    /// body on the level (a barrel, chest, bench - the master list's order) that can take two points of damage and
    /// survive is hit for exactly two after its class shift; its quality must drop by two at once. The level change and
    /// the save and load check it again (fCheckWear): the quality in the data and the hit points its new body got.
    /// </summary>
    private IEnumerator fWear()
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWLevel lOLevel = lOLoader != null ? lOLoader.CurrentLevel : null;
        UWDamageable lOBody = null;

        if (lOLevel != null)
        {
            foreach (UWObject lOObject in lOLevel.Masterlist)
            {
                if (lOObject == null || UWObjectIds.IsCreature(lOObject.ID) || UWObjectIds.IsDoor(lOObject.ID)
                    || !lOLoader.TryGetEntity(lOObject, out UWEntityInfo lOEntity) || lOEntity == null
                    || lOEntity.GetComponentInParent<UWContainerDamage>() == null)
                    continue;

                UWDamageable lOCandidate = lOEntity.GetComponentInParent<UWDamageable>();

                if (lOCandidate != null && !lOCandidate.IsIndestructible && lOCandidate.TakesBlows && lOCandidate.Resistances == 0
                    && lOCandidate.QualityClass <= 2 && lOCandidate.CurrentHealth >= 4 && lOObject.Quality == lOCandidate.CurrentHealth)
                {
                    lOBody = lOCandidate;
                    mOWorn = lOObject;

                    break;
                }
            }
        }

        if (lOBody == null)
        {
            fSkip("wear", "no thing with a body that survives two points on this level");
            yield break;
        }

        int liBefore = mOWorn.Quality;

        UWGameSession.Current.World.LevelWorld.Damage(UWWorld.TargetOf(lOBody), UWBlow.PlayerBlow(2 << lOBody.QualityClass));

        yield return new WaitForSecondsRealtime(0.3f);

        miWornLevel = lOLoader.CurrentLevelIndex;
        miWornQuality = mOWorn.Quality;

        string lsWhat = "id 0x" + mOWorn.ID.ToString("X") + " at " + mOWorn.TileX + "/" + mOWorn.TileY;

        if (miWornQuality == liBefore - 2 && lOBody.CurrentHealth == miWornQuality)
            fOk("wear", lsWhat + " hit, quality " + liBefore + " -> " + miWornQuality + " in the data at once");
        else
            fFail("wear", lsWhat + " hit, quality " + liBefore + " -> " + miWornQuality + ", hit points " + lOBody.CurrentHealth
                + " (wanted " + (liBefore - 2) + " in both)");
    }

    /// <summary>The worn thing after a rebuild: found again by id and record position on its level, its quality and its
    /// new body's hit points still the worn ones.</summary>
    private void fCheckWear(string psStep)
    {
        if (mOWorn == null)
        {
            fSkip(psStep, "the wear step found no thing");
            return;
        }

        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWLevel lOLevel = lOLoader != null ? lOLoader.CurrentLevel : null;

        if (lOLevel == null || lOLoader.CurrentLevelIndex != miWornLevel)
        {
            fFail(psStep, "not on level " + (miWornLevel + 1) + " any more");
            return;
        }

        UWObject lOFound = null;

        foreach (UWObject lOObject in lOLevel.Masterlist)
        {
            if (lOObject != null && lOObject.ID == mOWorn.ID && lOObject.TileX == mOWorn.TileX && lOObject.TileY == mOWorn.TileY
                && lOObject.XPos == mOWorn.XPos && lOObject.YPos == mOWorn.YPos && lOObject.ZPos == mOWorn.ZPos)
            {
                lOFound = lOObject;
                break;
            }
        }

        UWDamageable lOBody = lOFound != null && lOLoader.TryGetEntity(lOFound, out UWEntityInfo lOEntity) && lOEntity != null
            ? lOEntity.GetComponentInParent<UWDamageable>()
            : null;
        string lsWhat = "id 0x" + mOWorn.ID.ToString("X") + " at " + mOWorn.TileX + "/" + mOWorn.TileY;

        if (lOFound == null)
            fFail(psStep, lsWhat + " not found again");
        else if (lOFound.Quality == miWornQuality && lOBody != null && lOBody.CurrentHealth == miWornQuality)
            fOk(psStep, lsWhat + " still at quality " + miWornQuality + ", its body at " + lOBody.CurrentHealth + " hit points");
        else
            fFail(psStep, lsWhat + " quality " + lOFound.Quality + ", hit points " + (lOBody != null ? lOBody.CurrentHealth.ToString() : "none")
                + " (wanted " + miWornQuality + ")");

        mOWorn = lOFound ?? mOWorn;
    }

    /// <summary>
    /// THE PICKER'S SHORT CUTS CHANGE NO ANSWER, IN THE RUNNING GAME (the first look by a body's ball and the squares
    /// along the ray, UWPicker.Shortcuts; 2026-12-03): a fan of rays from the eye all round and up and down, each
    /// measured with the short cuts and without - the same hits to the bit, the same two answers.
    /// </summary>
    private static bool fPickShortcutsHold(out string psText)
    {
        Camera lOCamera = Camera.main;

        if (lOCamera == null)
        {
            psText = "no camera for the short cuts' comparison";
            return false;
        }

        Vector3 lOEye = lOCamera.transform.position;
        int liRays = 0;
        int liHits = 0;

        // What a body keeps from an earlier frame (its pose, box and ball, set anew only when the object changed) is
        // what a full reading gives now.
        UWWorldPicker.Invalidate();
        UWWorldPicker.Measure(new Ray(lOEye, Vector3.down));

        int liKept = 0;
        string lsStale = null;
        string lsShapeless = null;

        foreach (UWPickTarget lOTarget in UWPickTarget.Live)
        {
            if (lOTarget == null)
                continue;

            liKept++;

            if (!lOTarget.IsCurrent() && lsStale == null)
                lsStale = lOTarget.name;

            if (!lOTarget.HasShape && lsShapeless == null)
                lsShapeless = lOTarget.name;
        }

        if (lsStale != null)
        {
            psText = "a pick body is not where its object stands: " + lsStale;
            return false;
        }

        if (lsShapeless != null)
        {
            psText = "a pick body without a shape: " + lsShapeless;
            return false;
        }

        // THE ENGINE'S PHYSICS HAS NOTHING TO WORK ON (W10f, 2026-12-03): every shape is a pick body's own. A collider
        // that comes back would be met by nothing and read by nobody.
        Collider[] laColliders = FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        if (laColliders.Length > 0)
        {
            psText = laColliders.Length + " engine colliders in the scene, the first on " + laColliders[0].name;
            return false;
        }

        try
        {
            for (int liYaw = 0; liYaw < 360; liYaw += 9)
            {
                for (int liPitch = -70; liPitch <= 70; liPitch += 14)
                {
                    Ray lORay = new Ray(lOEye, Quaternion.Euler(liPitch + 0.37f, liYaw + 0.61f, 0f) * Vector3.forward);

                    UWWorldPicker.Shortcuts = true;

                    UWWorldPicker.Measurement lOShort = UWWorldPicker.Measure(lORay);

                    UWWorldPicker.Shortcuts = false;

                    UWWorldPicker.Measurement lOLong = UWWorldPicker.Measure(lORay);
                    bool lbSame = lOShort.Hits.Count == lOLong.Hits.Count && lOShort.HasFrontmost == lOLong.HasFrontmost
                        && lOShort.Frontmost == lOLong.Frontmost && lOShort.Pickable == lOLong.Pickable;

                    for (int liAt = 0; lbSame && liAt < lOShort.Hits.Count; liAt++)
                    {
                        UWWorldPicker.Hit lOA = lOShort.Hits[liAt];
                        UWWorldPicker.Hit lOB = lOLong.Hits[liAt];

                        lbSame = lOA.Body == lOB.Body && lOA.Kind == lOB.Kind && lOA.Distance == lOB.Distance && lOA.Raw.Triangle == lOB.Raw.Triangle
                            && lOA.Raw.Point == lOB.Raw.Point;
                    }

                    liRays++;
                    liHits += lOShort.Hits.Count;

                    if (!lbSame)
                    {
                        psText = "the picker's short cuts change an answer: from " + lOEye.ToString("F2") + " along " + lORay.direction.ToString("F4")
                            + " " + lOShort.Hits.Count + " hits with them, " + lOLong.Hits.Count + " without";
                        return false;
                    }
                }
            }
        }
        finally
        {
            UWWorldPicker.Shortcuts = true;
        }

        psText = liKept + " bodies, each with its shape, stand where their objects stand, no engine collider in the scene; " + liRays + " rays all round (" + liHits
            + " hits) the same with the picker's short cuts and without";

        return true;
    }

    /// <summary>
    /// What the pointer's ray costs, for the report (the core's picker brings every body up to date once a frame and runs
    /// its own ray over them, since W10e): the crosshair's ray with the state read anew, the quickest of five, and the same
    /// ray again within the frame.
    /// </summary>
    private static string fPickCost()
    {
        Ray lORay = UWWorldPicker.CrosshairRay();
        double ldAnew = double.MaxValue;
        double ldAgain = double.MaxValue;

        for (int liAt = 0; liAt < 5; liAt++)
        {
            System.Diagnostics.Stopwatch lOWatch = System.Diagnostics.Stopwatch.StartNew();

            UWWorldPicker.Invalidate();
            UWWorldPicker.Measure(lORay);
            ldAnew = Math.Min(ldAnew, lOWatch.Elapsed.TotalMilliseconds);
            lOWatch.Restart();
            UWWorldPicker.Measure(lORay);
            ldAgain = Math.Min(ldAgain, lOWatch.Elapsed.TotalMilliseconds);
        }

        return "a ray over " + UWWorldPicker.Bodies.Count + " bodies takes " + ldAnew.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)
            + " ms with their state read anew, " + ldAgain.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " ms again within the frame";
    }

    /// <summary>To the main menu: the game's session ends, the menu stands with none of the game's world behind it
    /// (UWGameStart.LeaveToMainMenu; per user 2026-11-28).</summary>
    // ------------------------------------------------- Teleport, sleep, death, the loops' order (phase E step E0, 2026-12-04)

    /// <summary>
    /// A TELEPORT ON THE LEVEL THROUGH THE WORLD'S ENTRY, the way a teleport trap and a spell take (IUWWorld.Travel with a
    /// faded target; the second game's with its blink) - the level change step calls the loader
    /// directly. From the start tile, where the level change left the player, to the tile the walk step had reached.
    /// </summary>
    private IEnumerator fTeleport(int piLevel, UWTilePos pOTarget)
    {
        UWWorld lOWorld = UWScene.World;
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWTilePos lOFrom = fPlayerTile();

        if (lOWorld == null || lOLoader == null || lOLoader.CurrentLevelIndex != piLevel)
        {
            fSkip("teleport", "not on the start level");
            yield break;
        }

        if (Math.Abs(pOTarget.X - lOFrom.X) + Math.Abs(pOTarget.Y - lOFrom.Y) == 0)
        {
            fSkip("teleport", "the walk step reached no second tile");
            yield break;
        }

        // On a running clock (and clear of the level change's lockout until E8d candidate 2).
        UWGameClock.ReleaseAll();
        yield return new WaitForSecondsRealtime(1f);

        // A trap's teleport is RECORDED and made at the next frame's start (new_player_pos, phase E step E4b-7; the second
        // game's too since E8c): right after the call the player still stands where he was, with the move pending.
        string lsDeferred = "";
        bool lbDeferredWrong = false;

        // HOW OFTEN THE LEVEL IS BUILT FOR A MOVE WITHIN IT (phase E2 step E8-0): the original loads nothing there; the
        // first game's path builds the level anew today (E8 candidate 1), told here as it stands.
        int liBuiltBefore = lOLoader.GeometryRevision;

        UWTilePos lOBefore = fPlayerTile();

        lOWorld.Travel(UWTravelTarget.Faded(piLevel + 1, pOTarget.X, pOTarget.Y));

        UWTilePos lOAtCall = fPlayerTile();

        lbDeferredWrong = !lOLoader.IsTeleportPending || lOAtCall.X != lOBefore.X || lOAtCall.Y != lOBefore.Y;
        lsDeferred = "; at the call " + (lOLoader.IsTeleportPending ? "pending" : "NOT pending") + ", still at "
            + lOAtCall.X + "/" + lOAtCall.Y + (lOAtCall.X == lOBefore.X && lOAtCall.Y == lOBefore.Y ? "" : " (MOVED AT ONCE from "
            + lOBefore.X + "/" + lOBefore.Y + ")");

        // THE MOVE'S BLACK (phase E2 step E8c; D43, D44, D45): both games' move is made at the next tick's start between
        // a fade out and a fade in, the clock held from the one to the other.
        UWLevelTravel lOTravel = UWGameSession.Current.Travel;
        float lfFrom = Time.realtimeSinceStartup;
        float lfBlackFrom = -1f;
        float lfBlack = 0f;
        int liBlackFrames = 0;
        bool lbHeldThroughout = true;
        bool lbMovedInBlack = false;

        while (Time.realtimeSinceStartup - lfFrom < 2f)
        {
            if (lOTravel.IsFading)
            {
                if (lfBlackFrom < 0f)
                    lfBlackFrom = Time.realtimeSinceStartup;

                liBlackFrames++;
                lbHeldThroughout &= UWGameClock.IsHeldBy(UWGameClock.TravelHold);
                lfBlack = Time.realtimeSinceStartup - lfBlackFrom;

                UWTilePos lOIn = fPlayerTile();

                lbMovedInBlack |= lOIn.X != lOBefore.X || lOIn.Y != lOBefore.Y;
            }

            yield return null;
        }

        bool lbBlackWrong = liBlackFrames == 0 || !lbHeldThroughout || !lbMovedInBlack || UWGameClock.IsHeldBy(UWGameClock.TravelHold);

        lsDeferred += "; the black " + lfBlack.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s over " + liBlackFrames
            + " frames, the clock " + (lbHeldThroughout ? "held" : "NOT HELD") + " in it and "
            + (UWGameClock.IsHeldBy(UWGameClock.TravelHold) ? "STILL HELD" : "free") + " after, the move "
            + (lbMovedInBlack ? "inside it" : "NOT INSIDE IT");

        UWTilePos lONow = fPlayerTile();

        // A move within the level builds nothing (new_player_pos changes the level only when it differs; E8d candidate 1).
        int liBuilt = lOLoader.GeometryRevision - liBuiltBefore;

        lsDeferred += "; the level built " + liBuilt + " times for it";

        if (liBuilt != 0)
            fFail("teleport", "a move within the level built it anew" + lsDeferred);
        else if (!lbDeferredWrong && !lbBlackWrong && !lOLoader.IsTeleportPending
            && lOLoader.CurrentLevelIndex == piLevel && Math.Abs(lONow.X - pOTarget.X) <= 1 && Math.Abs(lONow.Y - pOTarget.Y) <= 1)
            fOk("teleport", "on level " + (piLevel + 1) + " from " + lOFrom.X + "/" + lOFrom.Y + " to " + lONow.X + "/" + lONow.Y
                + " (asked " + pOTarget.X + "/" + pOTarget.Y + ")" + lsDeferred);
        else if (lbDeferredWrong)
            fFail("teleport", "the trap's move was not recorded for the next frame" + lsDeferred);
        else if (lbBlackWrong)
            fFail("teleport", "the move's black is not as it should be" + lsDeferred);
        else
            fFail("teleport", "asked " + pOTarget.X + "/" + pOTarget.Y + " on level " + (piLevel + 1) + ", stands at " + lONow.X + "/" + lONow.Y
                + " on level " + (lOLoader.CurrentLevelIndex + 1));
    }

    /// <summary>
    /// A REAL STAIR AND ITS WAY BACK (the first game; E8d candidate 2, 2026-12-11): the stair of level 1 to level 2 at
    /// 35/20 (trap #0985, pinned in Pins/teleports.txt), whose square lies beside the move trigger of the way back. Right
    /// on arrival the player turns to that trigger and steps onto it: it must fire and take him back to level 1 - the
    /// first game's lockout of 192 ticks dropped such a move until candidate 2. Arrived there, he stands still for a
    /// second beside level 1's trigger: no move may come by itself. Then back to where the step began.
    /// </summary>
    private IEnumerator fStairs(int piStartLevel, UWTilePos pOStart)
    {
        const int liUpper = 1;
        const int liLower = 2;
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWPlayerMovement lOMovement = UWScene.Player != null ? UWScene.Player.GetComponent<UWPlayerMovement>() : null;
        UWLevelTravel lOTravel = UWGameSession.Current != null ? UWGameSession.Current.Travel : null;

        if (lOLoader == null || lOMovement == null || lOTravel == null || piStartLevel != liUpper - 1)
        {
            fSkip("stairs", "not on level 1 with a player");
            yield break;
        }

        UWGameClock.ReleaseAll();
        UWGameSession.Current.World.LevelWorld.Travel(UWTravelTarget.Faded(liLower, 35, 20));

        float lfUntil = Time.realtimeSinceStartup + 5f;

        while (Time.realtimeSinceStartup < lfUntil && (lOLoader.CurrentLevelIndex != liLower - 1 || lOTravel.IsFading || lOTravel.HasPending))
            yield return null;

        if (lOLoader.CurrentLevelIndex != liLower - 1)
        {
            fFail("stairs", "the stair did not reach level 2");
            yield break;
        }

        UWTilePos lOArrived = fPlayerTile();

        if (!fWayBackBeside(lOArrived, liUpper, out UWTilePos lOTrigger))
        {
            fFail("stairs", "on level 2 at " + lOArrived.X + "/" + lOArrived.Y + ", but no trigger of the way back beside the square");
            yield break;
        }

        // Turned to the trigger's square (0 north = +y, clockwise), steps until a move is asked or two seconds pass.
        float lfArrivedAt = Time.realtimeSinceStartup;
        double ldAngle = Math.Atan2(lOTrigger.X - lOArrived.X, lOTrigger.Y - lOArrived.Y);

        lOMovement.SetHeading((int)Math.Round(ldAngle * 65536.0 / (2.0 * Math.PI)) & 0xFFFF);
        lfUntil = Time.realtimeSinceStartup + 2f;

        while (Time.realtimeSinceStartup < lfUntil && !lOTravel.HasPending && !lOTravel.IsFading && lOLoader.CurrentLevelIndex == liLower - 1)
        {
            lOMovement.TryEasyMovement(UWEasyMovement.CommandStepForward);
            yield return null;
        }

        float lfAsked = Time.realtimeSinceStartup - lfArrivedAt;

        lfUntil = Time.realtimeSinceStartup + 3f;

        while (Time.realtimeSinceStartup < lfUntil && (lOTravel.HasPending || lOTravel.IsFading))
            yield return null;

        string lsBack = "on level 2 at " + lOArrived.X + "/" + lOArrived.Y + ", the way back's trigger at " + lOTrigger.X + "/" + lOTrigger.Y;

        if (lOLoader.CurrentLevelIndex != liUpper - 1)
        {
            fFail("stairs", lsBack + ": stepped onto it right after the arrival, but not taken back to level 1 (still on "
                + (lOLoader.CurrentLevelIndex + 1) + ")");
            fTravel(piStartLevel, pOStart.X, pOStart.Y);
            yield return new WaitForSecondsRealtime(1f);
            yield break;
        }

        lsBack += ", taken back " + lfAsked.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s after the arrival";

        // Still for a second beside level 1's trigger: nothing may move him.
        UWTilePos lOUp = fPlayerTile();
        int liCount = lOTravel.Count;

        yield return new WaitForSecondsRealtime(1f);

        bool lbStill = lOTravel.Count == liCount && !lOTravel.HasPending && lOLoader.CurrentLevelIndex == liUpper - 1;
        string lsStill = "; on level 1 at " + lOUp.X + "/" + lOUp.Y + " a second without a move " + (lbStill ? "asked" : "- A MOVE CAME BY ITSELF");

        fTravel(piStartLevel, pOStart.X, pOStart.Y);
        yield return new WaitForSecondsRealtime(1f);

        if (lbStill)
            fOk("stairs", lsBack + lsStill);
        else
            fFail("stairs", lsBack + lsStill);
    }

    /// <summary>
    /// A TELEPORT ONTO A SHUT DOOR OF LEVEL 1 (the second game; E8d candidate 3, 2026-12-11): the trap L02 #1010 asks for
    /// 37/40 of level 1, where a shut door stands (Pins/teleports.txt). do_level_hacks(1, 0) opens it inside ChangeLevel,
    /// before the arrival's search, so the player arrives ON the door's square and the door is open; until candidate 3
    /// the search ran first and he stood beside a door that stayed shut. Then back to where the step began.
    /// E8f (2026-12-12): the schedules catch up after the hacks and before the search, as the original's ChangeLevel; when
    /// a due row closed the doors on this change (3 in 10 each, the opened one too), a shut door with the player beside
    /// it is the original's outcome as well - then only level 1 is asked for.
    /// </summary>
    private IEnumerator fDoorArrival(int piStartLevel, UWTilePos pOStart)
    {
        const int liX = 37;
        const int liY = 40;
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWLevelTravel lOTravel = UWGameSession.Current != null ? UWGameSession.Current.Travel : null;

        if (lOLoader == null || lOTravel == null || UWScene.World == null)
        {
            fSkip("door arrival", "no world");
            yield break;
        }

        // The last step's move fully done first: a request while a move's black runs is not taken (UWLevelTravel.Request).
        float lfUntil = Time.realtimeSinceStartup + 3f;

        while (Time.realtimeSinceStartup < lfUntil && (lOTravel.IsFading || lOTravel.HasPending))
            yield return null;

        UWGameClock.ReleaseAll();

        int liClosingsBefore = UWScheduleRulesUw2.ClosingDoorsRuns;

        if (!UWGameSession.Current.World.LevelWorld.Travel(UWTravelTarget.Faded(1, liX, liY)))
        {
            fFail("door arrival", "the request to level 1 " + liX + "/" + liY + " was not taken");
            yield break;
        }

        lfUntil = Time.realtimeSinceStartup + 5f;

        while (Time.realtimeSinceStartup < lfUntil && (lOLoader.CurrentLevelIndex != 0 || lOTravel.IsFading || lOTravel.HasPending))
            yield return null;

        UWTilePos lOAt = fPlayerTile();
        IUWDoor lODoor = null;

        if (lOLoader.CurrentLevelIndex == 0)
        {
            foreach (IUWDoor lOOne in UWGameSession.Current.World.Doors.All)
            {
                if (lOOne != null && lOOne.Data != null && lOOne.Data.TileX == liX && lOOne.Data.TileY == liY)
                    lODoor = lOOne;
            }
        }

        bool lbClosingRan = UWScheduleRulesUw2.ClosingDoorsRuns != liClosingsBefore;
        string lsWay = "to level 1 " + liX + "/" + liY + ": on level " + (lOLoader.CurrentLevelIndex + 1) + " at " + lOAt.X + "/" + lOAt.Y
            + ", the door there " + (lODoor == null ? "NOT FOUND" : lODoor.IsClosed ? "SHUT" : "open")
            + (lbClosingRan ? "; a schedule's closing doors ran on the change (the door may be shut again, as the original's)" : string.Empty);
        bool lbOnOpenDoor = lOAt.X == liX && lOAt.Y == liY && lODoor != null && !lODoor.IsClosed;
        bool lbRight = lOLoader.CurrentLevelIndex == 0 && (lbOnOpenDoor || (lbClosingRan && lODoor != null));

        fTravel(piStartLevel, pOStart.X, pOStart.Y);
        yield return new WaitForSecondsRealtime(1f);

        if (lbRight)
            fOk("door arrival", lsWay);
        else
            fFail("door arrival", "not on the door's square with the door open: " + lsWay);
    }

    /// <summary>A move trigger on one of the four squares beside pOAt (else the diagonals) whose trap is a teleport to
    /// piLevel.</summary>
    private static bool fWayBackBeside(UWTilePos pOAt, int piLevel, out UWTilePos pOTrigger)
    {
        UWLevel lOLevel = UWGameSession.Current.World.CurrentLevel;
        IUWTrapVariant lITraps = UWGameSession.Current.Game.Traps;
        int[,] liAround = { { 0, 1 }, { 1, 0 }, { 0, -1 }, { -1, 0 }, { 1, 1 }, { 1, -1 }, { -1, -1 }, { -1, 1 } };

        for (int liAt = 0; liAt < liAround.GetLength(0); liAt++)
        {
            int liX = pOAt.X + liAround[liAt, 0];
            int liY = pOAt.Y + liAround[liAt, 1];
            UWTile lOTile = lOLevel != null ? lOLevel.GetTile(liX, liY) : null;

            if (lOTile == null || lOTile.ObjectsInTile == null)
                continue;

            foreach (UWObject lOThing in lOTile.ObjectsInTile)
            {
                if (lOThing == null || !lITraps.IsMoveTrigger(lOThing.ID) || lOThing.Quantity <= 0 || lOThing.Quantity >= lOLevel.Masterlist.Count)
                    continue;

                UWObject lOTrap = lOLevel.Masterlist[lOThing.Quantity];

                if (lOTrap != null && lOTrap.ID == UWTeleportUw2.TrapId && lOTrap.ZPos == piLevel)
                {
                    pOTrigger = new UWTilePos(liX, liY);

                    return true;
                }
            }
        }

        pOTrigger = pOAt;

        return false;
    }

    /// <summary>
    /// THE DREAM PLANT'S NIGHT (the second game; hand test 374, 2026-12-11): sleepbits set as the plant sets them, a night
    /// on the ground. go_void's move must be made in the night's black, one black from the night into the Void, the
    /// clock held (the Void showed for a frame before the night while it moved at once, in the night's first, still
    /// clear frame; then the camp showed between the night's black and the move's own); then punt_void back to where
    /// the player lay, in its own black.
    /// </summary>
    private IEnumerator fDream()
    {
        UWPlayerFile lOFile = UWPlayerStore.CurrentFileUw2;
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (lOFile == null || lOLoader == null || UWSleepUw2.Current == null || UWGameSession.Current == null)
        {
            fSkip("dream", "no second game's player to sleep");
            yield break;
        }

        int liStart = lOLoader.CurrentLevelIndex;
        UWLevelTravel lOTravel = UWGameSession.Current.Travel;

        UWGameClock.ReleaseAll();
        UWVoidRulesUw2.SetSleepBits(lOFile, 2);
        UWSleepUw2.Current.OnTheGround();

        if (!UWGameSession.Current.Black.IsNight && !lOTravel.HasPending)
        {
            UWVoidRulesUw2.SetSleepBits(lOFile, 0);
            fSkip("dream", "the night was refused");
            yield break;
        }

        string lsInto = null;
        bool lbIntoRight = false;

        yield return fWatchTravel(pi => pi + 1 == UWVoidRulesUw2.VoidLevel, 15f, (ps, pb) => { lsInto = ps; lbIntoRight = pb; });

        if (lOLoader.CurrentLevelIndex + 1 != UWVoidRulesUw2.VoidLevel)
        {
            UWVoidRulesUw2.Wake(lOFile);
            fFail("dream", "the dream plant's night did not reach the Void (level " + (lOLoader.CurrentLevelIndex + 1) + "): " + lsInto);
            yield break;
        }

        // The night's black, which took the move, fully done first: a request while a move's black runs is not taken.
        float lfIdle = Time.realtimeSinceStartup + 5f;

        while (Time.realtimeSinceStartup < lfIdle && (lOTravel.IsFading || lOTravel.HasPending))
            yield return null;

        yield return new WaitForSecondsRealtime(0.5f);

        UWSleepUw2.WakeFromVoid();

        string lsBack = null;
        bool lbBackRight = false;

        yield return fWatchTravel(pi => pi == liStart, 5f, (ps, pb) => { lsBack = ps; lbBackRight = pb; });

        string lsWay = "into the Void " + lsInto + "; back to level " + (lOLoader.CurrentLevelIndex + 1) + " " + lsBack;

        if (lbIntoRight && lbBackRight && lOLoader.CurrentLevelIndex == liStart)
            fOk("dream", lsWay);
        else
            fFail("dream", "the dream's moves are not inside their own black: " + lsWay);
    }

    /// <summary>Frames until the level answers pfArrived or the time is up: in which black the move was made. Right when
    /// it was inside the travel's black with the clock held, and the view, once fully black, did not show again before it.</summary>
    private IEnumerator fWatchTravel(Func<int, bool> pfArrived, float pfSeconds, Action<string, bool> pfResult)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWLevelTravel lOTravel = UWGameSession.Current.Travel;
        float lfUntil = Time.realtimeSinceStartup + pfSeconds;
        bool lbFull = false;
        int liOpenFrames = 0;

        while (Time.realtimeSinceStartup < lfUntil)
        {
            if (lOLoader != null && pfArrived(lOLoader.CurrentLevelIndex))
            {
                bool lbFading = lOTravel.IsFading;
                bool lbHeld = UWGameClock.IsHeldBy(UWGameClock.TravelHold);

                pfResult("made " + (lbFading ? "inside the travel's black" : "WITHOUT THE TRAVEL'S BLACK") + ", "
                    + (!lbFull ? "THE VIEW NEVER FULLY BLACK" : liOpenFrames > 0 ? "THE BLACK OPENED FOR " + liOpenFrames + " FRAME(S) BEFORE IT" : "one black")
                    + ", the clock " + (lbHeld ? "held" : "NOT HELD"), lbFading && lbHeld && lbFull && liOpenFrames == 0);
                yield break;
            }

            // One black up to the move: once full, the view must not show again before it (hand test 374, per user: in
            // the original after the dream plant one black alone leads from the night into the Void).
            float lfAlpha = UWGameSession.Current.Black.Alpha;

            if (lfAlpha >= 0.999f)
                lbFull = true;
            else if (lbFull)
                liOpenFrames++;

            yield return null;
        }

        pfResult("not made in " + pfSeconds.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " s", false);
    }

    /// <summary>The session's player's vitals (phase E step E3f); the frame check compares them with the components'.</summary>
    private static UWPlayerVitals fVitalsOfPlayer()
    {
        return UWSessionPlayer.CurrentVitals;
    }

    /// <summary>Ends a running sequence (a dream, the death's) the regular way, so what waits for it goes on.</summary>
    private static bool fEndSequence()
    {
        UWIntroPlayer lOPlayer = UWScene.IntroPlayer;

        if (lOPlayer == null || !lOPlayer.IsPlaying)
            return false;

        lOPlayer.Finish();

        return true;
    }

    /// <summary>
    /// A NIGHT ON THE GROUND (UWSleepRules.Sleep through each game's own entry): the game clock must have moved on by the
    /// night, the world must stand afterwards. A night the rules refuse (a foe near, the hunger) is told as skipped -
    /// the dice are the session's, so the night is not the same in every run. A dream's sequence is ended.
    /// </summary>
    private IEnumerator fSleep()
    {
        UWPlayerVitals lOVitals = fVitalsOfPlayer();
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (lOVitals == null || lOLoader == null || (mbUw2 && UWSleepUw2.Current == null))
        {
            fFail("sleep", "no player to sleep");
            yield break;
        }

        int liClock = lOVitals.ClockValue;
        int liHitPoints = lOVitals.CurrentHP;
        int liCreatures = UWGameSession.Current.World.Actors.Count;
        bool lbSlept = true;

        UWGameClock.ReleaseAll();

        if (mbUw2)
            UWSleepUw2.Current.OnTheGround();
        else
            lbSlept = UWSleep.Sleep(lOLoader.UWDataImporter, UWScene.Character, UWScene.Interaction, lOLoader);

        float lfUntil = Time.realtimeSinceStartup + 12f;
        int liSequences = 0;

        yield return new WaitForSecondsRealtime(1f);

        while (Time.realtimeSinceStartup < lfUntil && ((mbUw2 && UWGameSession.Current.Black.IsNight)
            || (UWScene.IntroPlayer != null && UWScene.IntroPlayer.IsPlaying)))
        {
            if (fEndSequence())
                liSequences++;

            yield return new WaitForSecondsRealtime(0.5f);
        }

        yield return new WaitForSecondsRealtime(0.5f);

        lOVitals = fVitalsOfPlayer();

        if (!fWorldReady() || lOVitals == null)
        {
            fFail("sleep", "no world after the night");
            yield break;
        }

        int liPassed = lOVitals.ClockValue - liClock;
        string lsNight = (liPassed / (float)UWDataImport.UWData.UWGameClock.UnitsPerHour).ToString("F1") + " hours of game time, hit points "
            + liHitPoints + " to " + lOVitals.CurrentHP + ", creatures " + liCreatures + " to " + UWGameSession.Current.World.Actors.Count
            + (liSequences > 0 ? ", a dream's sequence ended" : "");

        if (liPassed >= UWDataImport.UWData.UWGameClock.UnitsPerHour)
            fOk("sleep", "a night on the ground: " + lsNight);
        else if (!lbSlept || liPassed == 0)
            fSkip("sleep", "the night was refused (" + lsNight + ")");
        else
            fFail("sleep", "slept, but the clock moved less than an hour: " + lsNight);
    }

    /// <summary>
    /// A DEATH AND WHAT FOLLOWS IT: the player takes a trap's damage beyond his hit points (the damage pipeline, as a
    /// damage trap deals it) and each game's death flow runs, its sequence ended the regular way. The first game: with
    /// a silver tree the return to it - the step plants one when none stands, by the seed's own rule on the level's
    /// first soil that takes it (PlantTree) -, without one the end, which is the main menu (the leave step then finds
    /// it open). The second game: the waking near the blackrock gem (UWDeathRulesUw2), from a level beyond Britannia.
    /// </summary>
    private IEnumerator fDeath()
    {
        UWWorld lOWorld = UWScene.World;
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWPlayerVitals lOVitals = fVitalsOfPlayer();

        if (!fWorldReady() || lOWorld == null || lOVitals == null)
        {
            fFail("death", "no world to die in");
            yield break;
        }

        int liLevel = lOLoader.CurrentLevelIndex;
        string lsTree = "";

        UWGameClock.ReleaseAll();
        yield return new WaitForSecondsRealtime(1f);

        if (!mbUw2)
        {
            if (UWSilverTree.TreeLevel == 0)
                lsTree = PlantTree(lOLoader);

            lsTree = UWSilverTree.TreeLevel != 0 ? "a silver tree on level " + UWSilverTree.TreeLevel + lsTree : "no silver tree";

            yield return new WaitForSecondsRealtime(0.5f);
        }

        // E10-0: what the flow does to the player, recorded before it runs.
        lOVitals = fVitalsOfPlayer();

        int liExperience = lOVitals.Experience;
        string lsCursor = fCursorText();
        string lsAt = fFinePlace();
        HashSet<UWObject> lOBonesBefore = fBonesOnLevel();
        long llScheduleFrom = UWGameSession.Current.Schedule.Now;

        lOWorld.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Trap(0x7FFF)));

        yield return null;

        if (fVitalsOfPlayer() != null && fVitalsOfPlayer().CurrentHP > 0)
        {
            fFail("death", "a trap's damage of 0x7FFF left " + fVitalsOfPlayer().CurrentHP + " hit points");
            yield break;
        }

        // The bones are laid as the flow starts, before any move (the first game).
        string lsBones = mbUw2 ? "" : ", " + fNewBones(lOBonesBefore, lsAt);
        FlowWatch lOWatch = new FlowWatch();

        yield return fWatchFlow(lOWatch, 25f, fBackOnTheFeet);

        lOVitals = fVitalsOfPlayer();

        bool lbBack = fBackOnTheFeet();
        string lsSequences = lOWatch.Sequences > 0 ? ", " + lOWatch.Sequences + " sequence(s) ended" : "";
        string lsRecord = "; experience " + liExperience + (lOVitals != null ? " to " + lOVitals.Experience : "") + lsBones
            + ", the cursor " + lsCursor + (lbBack ? " then " + fCursorText() : "") + "; " + lOWatch.Text
            + (lbBack && UWGameSession.Current != null ? ", the schedule " + (UWGameSession.Current.Schedule.Now - llScheduleFrom) + " ticks on" : "");

        if (lbBack && fWorldReady())
        {
            UWTilePos lOTile = fPlayerTile();
            int liNow = UWScene.LevelLoader.CurrentLevelIndex + 1;

            // The return's place is the rule's: the tree's level, the gem's level within move_along's reach of the gem.
            if (!mbUw2 && liNow != UWSilverTree.TreeLevel)
            {
                fFail("death", lsTree + ", but returned on level " + liNow + " at " + lOTile.X + "/" + lOTile.Y + lsRecord);
                yield break;
            }

            if (mbUw2 && liLevel + 1 > UWDeathRulesUw2.LastBritanniaLevel && (liNow != UWDeathRulesUw2.GemLevel
                || Math.Abs(lOTile.X - UWDeathRulesUw2.GemTileX) > UWDeathRulesUw2.GemDistance + 1
                || Math.Abs(lOTile.Y - UWDeathRulesUw2.GemTileY) > UWDeathRulesUw2.GemDistance + 1))
            {
                fFail("death", "from level " + (liLevel + 1) + " woken on level " + liNow + " at " + lOTile.X + "/" + lOTile.Y
                    + ", not within " + UWDeathRulesUw2.GemDistance + " tiles of the gem on level " + UWDeathRulesUw2.GemLevel + lsRecord);
                yield break;
            }

            fOk("death", (mbUw2 ? "from level " + (liLevel + 1) + " woken" : lsTree + ", returned") + " on level "
                + (UWScene.LevelLoader.CurrentLevelIndex + 1) + " at " + lOTile.X + "/" + lOTile.Y + " with " + lOVitals.CurrentHP
                + " hit points and " + lOVitals.CurrentMana + " mana" + lsSequences + lsRecord);
        }
        else if (UWMainMenu.IsOpen)
            fOk("death", (mbUw2 ? "from level " + (liLevel + 1) : lsTree) + ": the end, the main menu" + lsSequences + lsRecord);
        else
            fFail("death", "neither back on the feet nor at the main menu after 25 seconds" + lsSequences + lsRecord);
    }

    // ------------------------------------------------- The death's, the night's and the jail's flows (E10-0)

    /// <summary>
    /// WHAT A FLOW DID, FRAME BY FRAME (cleanup plan 2 step E10-0, the nets before the death, the nights and the end move
    /// onto the world scheduler): each move of the player (level and tile) with how black the view was in that frame
    /// and which holds stood, the most black the view reached, the sequences ended. Recorded as it is today; E10's
    /// steps and decisions D51-D57 change what it says on purpose.
    /// </summary>
    private sealed class FlowWatch
    {
        public readonly List<string> Moves = new List<string>();

        public int Sequences;

        public float MostBlack;

        public int LeastHitPoints = int.MaxValue;

        public string Text => (Moves.Count == 0 ? "no move" : "moves: " + string.Join("; ", Moves)) + ", the view at most "
            + MostBlack.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " black";
    }

    /// <summary>Frames until pfDone answers (asked every half second from the first second on), the main menu opens or the
    /// time is up: the moves, the black and the sequences ended (each the regular way).</summary>
    private IEnumerator fWatchFlow(FlowWatch pOWatch, float pfSeconds, Func<bool> pfDone)
    {
        float lfUntil = Time.realtimeSinceStartup + pfSeconds;
        float lfNextAsk = Time.realtimeSinceStartup + 1f;
        int liLevel = UWScene.LevelLoader != null ? UWScene.LevelLoader.CurrentLevelIndex : -1;
        UWTilePos lOTile = fPlayerTile();

        while (Time.realtimeSinceStartup < lfUntil && !UWMainMenu.IsOpen)
        {
            yield return null;

            pOWatch.MostBlack = Math.Max(pOWatch.MostBlack, fViewBlack());

            UWPlayerVitals lOVitals = fVitalsOfPlayer();

            if (lOVitals != null)
                pOWatch.LeastHitPoints = Math.Min(pOWatch.LeastHitPoints, lOVitals.CurrentHP);

            if (fWorldReady())
            {
                int liNow = UWScene.LevelLoader.CurrentLevelIndex;
                UWTilePos lOAt = fPlayerTile();

                if (liNow != liLevel || lOAt.X != lOTile.X || lOAt.Y != lOTile.Y)
                {
                    pOWatch.Moves.Add("to level " + (liNow + 1) + " " + lOAt.X + "/" + lOAt.Y + " with the view "
                        + fViewBlack().ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " black, holds ["
                        + UWGameClock.HoldsText + "]");
                    liLevel = liNow;
                    lOTile = lOAt;
                }
            }

            if (Time.realtimeSinceStartup >= lfNextAsk)
            {
                lfNextAsk += 0.5f;

                if (fEndSequence())
                    pOWatch.Sequences++;
                else if (pfDone())
                    yield break;
            }
        }
    }

    /// <summary>The running game's black over the view (UWViewBlack, E10a), the flash aside.</summary>
    private float fViewBlack()
    {
        return UWGameSession.Current.Black.Alpha;
    }

    /// <summary>The player stands again after a flow: no death, night or blink running, hit points above zero, no sequence.</summary>
    private bool fBackOnTheFeet()
    {
        UWPlayerVitals lOVitals = fVitalsOfPlayer();
        bool lbBusy = mbUw2 ? (UWGameSession.Current.Black.IsBlinking || UWGameSession.Current.Black.IsNight) || UWGameSession.Current.Flow.IsDying
            : UWGameSession.Current.Flow.IsDying;
        UWLevelTravel lOTravel = UWGameSession.Current != null ? UWGameSession.Current.Travel : null;

        lbBusy |= lOTravel != null && (lOTravel.IsFading || lOTravel.HasPending);

        return !lbBusy && fWorldReady() && lOVitals != null && lOVitals.CurrentHP > 0 && (UWScene.IntroPlayer == null || !UWScene.IntroPlayer.IsPlaying);
    }

    /// <summary>What the cursor holds: the thing's id, or "empty".</summary>
    private string fCursorText()
    {
        UWObject lOThing = mbUw2 ? (UWSessionControllerUw2.Current.Inventory != null ? UWSessionControllerUw2.Current.Inventory.CursorItem : null)
            : (UWScene.Inventory != null ? UWScene.Inventory.CursorItem : null);

        return lOThing != null ? "holding 0x" + lOThing.ID.ToString("X") : "empty";
    }

    /// <summary>The player's place to the original's eighth of a tile: level, tile, fine x/y (0-7).</summary>
    private static string fFinePlace()
    {
        UWPlayerMotion lOMotion = UWGameSession.Current != null ? UWGameSession.Current.PlayerState.Motion : null;

        if (lOMotion == null)
            return "-";

        return lOMotion.TileX + "/" + lOMotion.TileY + " fine " + ((lOMotion.Params.X & 0xFF) >> 5) + "/" + ((lOMotion.Params.Y & 0xFF) >> 5);
    }

    /// <summary>The bones lying on the current level (the first game's death leaves some).</summary>
    private static HashSet<UWObject> fBonesOnLevel()
    {
        HashSet<UWObject> lOBones = new HashSet<UWObject>();
        UWLevel lOLevel = UWScene.LevelLoader != null ? UWScene.LevelLoader.CurrentLevel : null;

        if (lOLevel == null)
            return lOBones;

        foreach (UWObject lOObject in lOLevel.Masterlist)
        {
            if (lOObject != null && lOObject.ID >= UWObjectIds.FirstBones && lOObject.ID <= UWObjectIds.LastBones)
                lOBones.Add(lOObject);
        }

        return lOBones;
    }

    /// <summary>The bones the death laid: id, tile, fine place and owner of each, against where the player died.</summary>
    private static string fNewBones(HashSet<UWObject> pOBefore, string psPlayerAt)
    {
        List<string> lONew = new List<string>();

        foreach (UWObject lOObject in fBonesOnLevel())
        {
            if (!pOBefore.Contains(lOObject))
                lONew.Add("0x" + lOObject.ID.ToString("X") + " at " + lOObject.TileX + "/" + lOObject.TileY + " fine " + lOObject.XPos + "/"
                    + lOObject.YPos + " owner " + lOObject.Owner);
        }

        return (lONew.Count == 0 ? "NO BONES" : "bones " + string.Join(", ", lONew)) + " (died at " + psPlayerAt + ")";
    }

    /// <summary>A move at once (NowTo) once no other move runs, and the frames until it is made.</summary>
    private IEnumerator fGoTo(int piLevel, UWTilePos pOTile)
    {
        UWLevelTravel lOTravel = UWGameSession.Current != null ? UWGameSession.Current.Travel : null;
        float lfUntil = Time.realtimeSinceStartup + 5f;

        while (Time.realtimeSinceStartup < lfUntil && lOTravel != null && (lOTravel.IsFading || lOTravel.HasPending))
            yield return null;

        UWGameClock.ReleaseAll();

        if (UWScene.LevelLoader == null)
            yield break;

        fTravel(piLevel, pOTile.X, pOTile.Y);

        lfUntil = Time.realtimeSinceStartup + 5f;

        while (Time.realtimeSinceStartup < lfUntil && (!fWorldReady() || UWScene.LevelLoader.CurrentLevelIndex != piLevel
            || (lOTravel != null && (lOTravel.IsFading || lOTravel.HasPending))))
            yield return null;

        yield return new WaitForSecondsRealtime(0.5f);
    }

    /// <summary>
    /// PASSING OUT (E10-0; both games): player_sleep with how below zero - UWSleep.Sleep passed out, UWSleepUw2.PassOut.
    /// The night's hours, the hit points, the moves and the black recorded as they are.
    /// </summary>
    private IEnumerator fPassOut()
    {
        UWPlayerVitals lOVitals = fVitalsOfPlayer();
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (!fWorldReady() || lOVitals == null || UWGameSession.Current == null)
        {
            fSkip("pass out", "no player to pass out");
            yield break;
        }

        int liClock = lOVitals.ClockValue;
        int liHitPoints = lOVitals.CurrentHP;
        bool lbSlept = true;

        UWGameClock.ReleaseAll();

        if (mbUw2)
            UWSleepUw2.Current.PassOut();
        else
            lbSlept = UWSleep.Sleep(lOLoader.UWDataImporter, UWScene.Character, UWScene.Interaction, lOLoader, pbPassedOut: true);

        FlowWatch lOWatch = new FlowWatch();

        yield return fWatchFlow(lOWatch, 12f, fBackOnTheFeet);

        lOVitals = fVitalsOfPlayer();

        if (!fWorldReady() || lOVitals == null)
        {
            fFail("pass out", "no world after passing out; " + lOWatch.Text);
            yield break;
        }

        int liPassed = lOVitals.ClockValue - liClock;
        string lsNight = (liPassed / (float)UWDataImport.UWData.UWGameClock.UnitsPerHour).ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
            + " hours of game time, hit points " + liHitPoints + " to " + lOVitals.CurrentHP + "; " + lOWatch.Text;

        if (liPassed > 0)
            fOk("pass out", "passed out: " + lsNight);
        else if (!lbSlept)
            fSkip("pass out", "refused (" + lsNight + ")");
        else
            fFail("pass out", "passed out, but the clock did not move: " + lsNight);
    }

    /// <summary>
    /// A DEATH IN THE VOID (E10-0, the second game; candidate 8 recorded as it is): the dream plant's night into the Void
    /// (as the step 'dream'), then a trap's damage beyond the hit points there. The flow wakes the player from the Void
    /// (punt_void) and arms the death again; the death comes back where the player lay. The deaths the flow counted, the
    /// moves and their black, the end.
    /// </summary>
    private IEnumerator fVoidDeath(int piStartLevel, UWTilePos pOStart)
    {
        UWPlayerFile lOFile = UWPlayerStore.CurrentFileUw2;
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (lOFile == null || lOLoader == null || UWSleepUw2.Current == null || UWGameSession.Current == null || UWScene.World == null)
        {
            fSkip("void death", "no second game's player");
            yield break;
        }

        yield return fGoTo(piStartLevel, pOStart);

        UWLevelTravel lOTravel = UWGameSession.Current.Travel;

        UWVoidRulesUw2.SetSleepBits(lOFile, 2);
        UWSleepUw2.Current.OnTheGround();

        if (!UWGameSession.Current.Black.IsNight && !lOTravel.HasPending)
        {
            UWVoidRulesUw2.SetSleepBits(lOFile, 0);
            fSkip("void death", "the night was refused");
            yield break;
        }

        float lfUntil = Time.realtimeSinceStartup + 15f;

        while (Time.realtimeSinceStartup < lfUntil && (lOLoader.CurrentLevelIndex + 1 != UWVoidRulesUw2.VoidLevel
            || lOTravel.IsFading || lOTravel.HasPending || UWGameSession.Current.Black.IsNight))
        {
            fEndSequence();
            yield return null;
        }

        if (lOLoader.CurrentLevelIndex + 1 != UWVoidRulesUw2.VoidLevel)
        {
            UWVoidRulesUw2.Wake(lOFile);
            fFail("void death", "the night did not reach the Void (level " + (lOLoader.CurrentLevelIndex + 1) + ")");
            yield break;
        }

        yield return new WaitForSecondsRealtime(0.5f);

        int liDeaths = miDeathsLogged;

        UWGameSession.Current.World.LevelWorld.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Trap(0x7FFF)));

        FlowWatch lOWatch = new FlowWatch();

        yield return fWatchFlow(lOWatch, 25f, fBackOnTheFeet);

        UWPlayerVitals lOVitals = fVitalsOfPlayer();
        string lsWay = (miDeathsLogged - liDeaths) + " death(s) in the flow; " + lOWatch.Text
            + (lOWatch.Sequences > 0 ? ", " + lOWatch.Sequences + " sequence(s) ended" : "");

        if (fBackOnTheFeet())
        {
            UWTilePos lOTile = fPlayerTile();

            fOk("void death", "on the feet on level " + (lOLoader.CurrentLevelIndex + 1) + " at " + lOTile.X + "/" + lOTile.Y + " with "
                + lOVitals.CurrentHP + " hit points; " + lsWay);
        }
        else if (UWMainMenu.IsOpen)
            fFail("void death", "the end, the main menu; " + lsWay);
        else
            fFail("void death", "not on the feet after 25 seconds; " + lsWay);
    }

    /// <summary>
    /// A NIGHT WHILE KILLORN KEEP FALLS (E10-0, the second game; candidate 7 recorded as it is): quest 50 set, 54 clear,
    /// a night on the ground on the start's level. The keep crashes (UWVoidRulesUw2.KeepCrashesInSleep), the player takes
    /// its damage and dies; the death flow wakes him at the gem. What the night did before the crash shows in the hit
    /// points and the lines.
    /// </summary>
    private IEnumerator fKillornNight(int piStartLevel, UWTilePos pOStart)
    {
        UWPlayerFile lOFile = UWPlayerStore.CurrentFileUw2;

        if (lOFile == null || UWSleepUw2.Current == null || UWGameSession.Current == null)
        {
            fSkip("killorn night", "no second game's player");
            yield break;
        }

        yield return fGoTo(piStartLevel, pOStart);

        UWPlayerVitals lOVitals = fVitalsOfPlayer();
        int liFalls = UWPlayerRecordUw2.GetQuest(lOFile, UWLevelHacksUw2.KeepFallsQuest);
        int liCrashed = UWPlayerRecordUw2.GetQuest(lOFile, UWLevelHacksUw2.KeepCrashedQuest);
        int liHitPoints = lOVitals != null ? lOVitals.CurrentHP : -1;
        int liDeaths = miDeathsLogged;

        UWPlayerRecordUw2.SetQuest(lOFile, UWLevelHacksUw2.KeepFallsQuest, 1);
        UWPlayerRecordUw2.SetQuest(lOFile, UWLevelHacksUw2.KeepCrashedQuest, 0);
        UWGameClock.ReleaseAll();
        UWSleepUw2.Current.OnTheGround();

        // The crash comes right after the first hours since E10f D54 and ends the night before its black: a death pending is
        // the night's too.
        if (!UWGameSession.Current.Black.IsNight && miDeathsLogged == liDeaths && !UWGameSession.Current.DeathWatch.IsPending)
        {
            UWPlayerRecordUw2.SetQuest(lOFile, UWLevelHacksUw2.KeepFallsQuest, liFalls);
            UWPlayerRecordUw2.SetQuest(lOFile, UWLevelHacksUw2.KeepCrashedQuest, liCrashed);
            fSkip("killorn night", "the night was refused");
            yield break;
        }

        FlowWatch lOWatch = new FlowWatch();

        yield return fWatchFlow(lOWatch, 30f, fBackOnTheFeet);

        lOVitals = fVitalsOfPlayer();

        string lsWay = "hit points " + liHitPoints + ", at least " + lOWatch.LeastHitPoints + " in the flow, "
            + (miDeathsLogged - liDeaths) + " death(s), quest 54 now " + UWPlayerRecordUw2.GetQuest(lOFile, UWLevelHacksUw2.KeepCrashedQuest)
            + "; " + lOWatch.Text + (lOWatch.Sequences > 0 ? ", " + lOWatch.Sequences + " sequence(s) ended" : "");

        if (fBackOnTheFeet() && miDeathsLogged > liDeaths)
            fOk("killorn night", "the keep crashed in the night, the player died and woke on level " + (UWScene.LevelLoader.CurrentLevelIndex + 1)
                + " with " + lOVitals.CurrentHP + " hit points; " + lsWay);
        else
            fFail("killorn night", (UWMainMenu.IsOpen ? "the end, the main menu" : miDeathsLogged == liDeaths ? "no death" : "not on the feet after 30 seconds")
                + "; " + lsWay);
    }

    /// <summary>
    /// KILLED BY THE CASTLE'S PEOPLE (E10-0, the second game; candidate 6 recorded as it is): on level 1, the player
    /// object's last_hit set to a castle person whose blow jails (UWDeathRulesUw2.Decide), a trap's damage beyond the hit
    /// points. put_player_in_jail: the cell, the hit points the strength, a ninth of the experience, the clock on, quest
    /// 112, the move's black and the cursor.
    /// </summary>
    private IEnumerator fJail()
    {
        UWPlayerFile lOFile = UWPlayerStore.CurrentFileUw2;

        if (lOFile == null || UWScene.World == null || UWGameSession.Current == null)
        {
            fSkip("jail", "no second game's player");
            yield break;
        }

        // The door arrival's place, an open one on level 1; arriving on level 1 clears last_hit, so it is set after.
        yield return fGoTo(UWDeathRulesUw2.JailLevel - 1, new UWTilePos(37, 40));

        UWLevel lOLevel = UWScene.LevelLoader != null ? UWScene.LevelLoader.CurrentLevel : null;
        int liKiller = -1;

        for (int liAt = 1; lOLevel != null && liAt < lOLevel.Masterlist.Count && liKiller < 0; liAt++)
        {
            if (lOLevel.Masterlist[liAt] is UWNpc lONpc && UWDeathRulesUw2.Decide(UWDeathRulesUw2.JailLevel, lONpc) == UWDeathRulesUw2.OutcomeEnum.Jail)
                liKiller = liAt;
        }

        if (lOLevel == null || UWScene.LevelLoader.CurrentLevelIndex + 1 != UWDeathRulesUw2.JailLevel || liKiller < 0)
        {
            fFail("jail", "no castle person on level 1 to jail the player (level " + (UWScene.LevelLoader != null ? UWScene.LevelLoader.CurrentLevelIndex + 1 : 0) + ")");
            yield break;
        }

        UWPlayerVitals lOVitals = fVitalsOfPlayer();
        int liExperience = lOVitals.Experience;
        int liClock = UWPlayerRecordUw2.GameClock(lOFile);
        int liDeaths = miDeathsLogged;
        string lsCursor = fCursorText();

        UWDeathRulesUw2.SetPlayerLastHit(lOFile, liKiller);
        UWGameSession.Current.World.LevelWorld.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Trap(0x7FFF)));

        FlowWatch lOWatch = new FlowWatch();

        yield return fWatchFlow(lOWatch, 15f, fBackOnTheFeet);

        lOVitals = fVitalsOfPlayer();

        UWTilePos lOTile = fPlayerTile();
        bool lbInCell = UWScene.LevelLoader.CurrentLevelIndex + 1 == UWDeathRulesUw2.JailLevel && lOTile.Y == UWDeathRulesUw2.JailTileY
            && lOTile.X >= UWDeathRulesUw2.JailTileX && lOTile.X <= UWDeathRulesUw2.JailCellLastX;
        string lsWay = "killed by record " + liKiller + " (whoami " + ((UWNpc)lOLevel.Masterlist[liKiller]).NPCwhoami + "); on level "
            + (UWScene.LevelLoader.CurrentLevelIndex + 1) + " at " + lOTile.X + "/" + lOTile.Y + ", hit points " + lOVitals.CurrentHP
            + " (strength " + lOVitals.Strength + "), experience " + liExperience + " to " + lOVitals.Experience + ", the clock "
            + (UWPlayerRecordUw2.GameClock(lOFile) - liClock) + " on, quest 112 " + UWPlayerRecordUw2.GetQuest(lOFile, UWDeathRulesUw2.JailedQuest)
            + ", the cursor " + lsCursor + " then " + fCursorText() + ", " + (miDeathsLogged - liDeaths) + " death(s); " + lOWatch.Text;

        if (lbInCell && fBackOnTheFeet())
            fOk("jail", lsWay);
        else
            fFail("jail", (lbInCell ? "in the cell, but not on the feet" : "not in the cell") + ": " + lsWay);
    }

    /// <summary>
    /// A SILVER TREE FOR THE DEATH STEP, by the seed's own rule from its spot on (UWSilverTreeRules.PlantAt, the core's
    /// plant_seed after the spot ahead): the spot is the centre eighth of a soil tile, for the level's first soil tiles
    /// until one takes the tree, each try's line said as the seed says it. Tells where it stands, or nothing when the level
    /// has no soil that takes it. Until phase G step G-b7 a stand-in viewer stood 11/8 of a tile south of the centre.
    /// </summary>
    internal static string PlantTree(UWLevelLoader pOLoader)
    {
        const int MaxTries = 8;

        UWLevel lOLevel = pOLoader.CurrentLevel;
        UWWorldPlacement lOPlacement = pOLoader.LevelPlacement;

        if (lOLevel == null || lOPlacement == null)
            return "";

        int liTries = 0;
        string lsPlanted = "";

        for (int liY = 0; liY < 64 && lsPlanted.Length == 0 && liTries < MaxTries; liY++)
        {
            for (int liX = 0; liX < 64 && lsPlanted.Length == 0 && liTries < MaxTries; liX++)
            {
                if (!UWSilverTreeRules.CanTakeRoot(lOLevel, new UWTilePos(liX, liY)))
                    continue;

                liTries++;

                UWSilverTreeRules.PlantOutcome leOutcome = UWSilverTreeRules.PlantAt(lOLevel, lOPlacement,
                    new UWTilePos((liX << 3) + 4, (liY << 3) + 4), pOLoader.CurrentLevelIndex + 1);

                if (UWScene.Interaction != null)
                    UWScene.Interaction.AddGeneralMessage(UWSilverTreeRules.MessageOf(leOutcome));

                if (leOutcome == UWSilverTreeRules.PlantOutcome.Planted && UWSilverTree.TreeLevel != 0)
                    lsPlanted = " (planted at " + liX + "/" + liY + ")";
            }
        }

        return lsPlanted;
    }

    /// <summary>
    /// THE ORDER THE RULE LOOPS RAN IN OVER THE RUN (UWFrameOrder), against the order recorded on 2026-12-04 (cleanup plan
    /// 2, phase E step E0; decision D19: pinned, nothing moves): what phase E's one tick must reproduce. The loops
    /// without an execution order of their own stand where the engine put them in the player - if a build ever orders
    /// them otherwise, this step says so. A step of phase E that moves a loop on purpose (E4b) changes the list here.
    /// Since step E1a the session clock's feed stands first: the frame's time is there before any rule. Since step E4-0
    /// (2026-12-06) the second game's list names UWGameScreenUw2.LateUpdate, the weapon's swing step, which the E4 survey
    /// found running unmarked; recorded where it stood, after UWMotionHost.LateUpdate. E4b-1 (2026-12-07): the doors'
    /// stage (named UWLevelLoader.Doors; it was UWLevelLoader.LateUpdate) first after the clock's feed, as the original's
    /// update_animobj runs before the player's move. E4b-3 (2026-12-07): the attack after the physics - the first game's
    /// weapon (UWCharacter.Weapon, out of UWCharacter.Update) and UWAttackUw2.Update after UWPlayerTerrain.Update. E4b-4
    /// (2026-12-07): UWDeathUw2.Update after UWAttackUw2.Update, the death test after the attack. E4b-5 (2026-12-07):
    /// the player's step last - UWCharacter.Update after UWDeath.Update, UWVitalsUw2.Update after UWDeathUw2.Update. E4b-6
    /// (2026-12-07): the input last - Interaction.Update, UWWorldViewUw2.Input (the world view's keys and door; its light
    /// stays as UWWorldViewUw2.Update after the movement) and UWGameScreenUw2.Update after the player's step. E4b-7
    /// (2026-12-07): UWLevelLoader.NewPlayerPos first after the clock's feed, the pending teleport (new_player_pos). E4b-8
    /// (2026-12-07): UWLevelLoader.Victory after it, the victory check only when flagged (out of UWCritterDriver.Update).
    /// After E4b (2026-12-07): UWVoidEffects.Update after UWCharacter.Update, as display_scr runs the Void after duration_check.
    /// E5c (2026-12-09, D31): UWCharacter.WeaponSteps after the Void, before Interaction - update_screen's adjust_weapon.
    /// </summary>
    private const string FrameOrderUw1 = "UWSessionClockFeed.Update, UWLevelLoader.NewPlayerPos, UWLevelLoader.Victory, UWLevelLoader.Doors, UWPlayerMovement.Update, "
        + "UWCritterDriver.Update, UWProjectileFlight.Update, UWPlayerTerrain.Update, UWCharacter.Weapon, UWDeath.Update, UWCharacter.Update, UWVoidEffects.Update, "
        + "UWCharacter.WeaponSteps, Interaction.Update, UWRoamingSight.Update, "
        + "UWPlayerMovement.LateUpdate, UWMotionHost.LateUpdate, UWPlayerTerrain.LateUpdate, UWScreenShake.LateUpdate";

    // UWRoamingSight.Update in both orders since one player host H3 (2026-12-15): the step 'roaming sight' puts the view's
    // component on the player, where it stays as after a first Roaming Sight in play.

    /// <summary>The second game's order. Hand test 374 (2026-12-11): the step 'dream' visits the Void (level 69), whose
    /// things 0x129 carry the rock gather (UWTouchGather, stage RockGather after the flights) - seen in those frames only.
    /// G-f3a (2026-12-18): UWSleepUw2.Update is gone - its stage only stepped the view's black, which is the core's stage
    /// Black now, for both games and without a loop.</summary>
    private const string FrameOrderUw2 = "UWSessionClockFeed.Update, UWLevelLoader.NewPlayerPos, UWLevelLoader.Victory, UWLevelLoader.Doors, UWPlayerMovement.Update, UWWorldViewUw2.Update, "
        + "UWCritterDriver.Update, "
        + "UWProjectileFlight.Update, UWTouchGather.Update, UWPlayerTerrain.Update, UWAttackUw2.Update, UWDeathUw2.Update, UWVitalsUw2.Update, "
        + "Interaction.Update, UWWorldViewUw2.Input, UWGameScreenUw2.Update, UWRoamingSight.Update, UWPlayerMovement.LateUpdate, "
        + "UWMotionHost.LateUpdate, UWGameScreenUw2.LateUpdate, UWPlayerTerrain.LateUpdate, UWScreenShake.LateUpdate";

    // ------------------------------------------------- The eye and the core (phase E step E2, decision D21)

    private bool mbEyeStop;

    /// <summary>Index 0 the original's motion (Original and Smooth), 1 the modern motor.</summary>
    private readonly int[] miEyeFrames = new int[2];

    private readonly int[] miEyeTileDiffers = new int[2];

    private readonly int[] miEyeCellDiffers = new int[2];

    private readonly int[] miEyeCellMost = new int[2];

    private readonly int[] miEyeFeetDiffers = new int[2];

    private readonly int[] miEyeFeetMost = new int[2];

    private readonly int[] miEyeOctantDiffers = new int[2];

    private readonly int[] miEyeYawMost = new int[2];

    /// <summary>Frames in which the body's drawn yaw (its transform's) was not the core's, and the most it was off.</summary>
    private readonly int[] miEyeDrawnDiffers = new int[2];

    private readonly int[] miEyeDrawnMost = new int[2];

    private int miPitchFrames;

    private int miPitchMost;

    private int miPitchParts;

    private int miPitchKinds;

    private string msPitchFirst;

    private string msEyeFirst;

    /// <summary>The largest flat distance between the eye and the core's place, in fine units (256 a tile).</summary>
    private readonly float[] mfEyeApartMost = new float[2];

    /// <summary>The most the avatar's place (GetEyePosition) was off the core's on an axis, in fine units.</summary>
    private readonly float[] mfEyePlaceMost = new float[2];

    /// <summary>Frames in which the cell differed while the core's place was the last frame's.</summary>
    private readonly int[] miEyeCellDiffersStanding = new int[2];

    /// <summary>Frames in which the culling's centre (UWWorldEdit.PlayerTile, the loader's) was not the core's tile.</summary>
    private readonly int[] miEyeCullDiffers = new int[2];

    /// <summary>Frames in which the vitals' host's tile column (IUWVitalsHost.PlayerTileX, the Academy's mana) was not the core's.</summary>
    private readonly int[] miEyeManaColumnDiffers = new int[2];

    /// <summary>A measure: frames in which the tile under the camera was not the core's (what the culling's centre, the
    /// blast's tile and the ward's direction read until 2026-12-04).</summary>
    private readonly int[] miEyeCameraTileDiffers = new int[2];

    private float mfEyeLastFineX = float.NaN;

    private float mfEyeLastFineY = float.NaN;

    /// <summary>
    /// WHAT THE RULES SEE OF THE EYE (cleanup plan 2 phase E, decision D21; step E2's measure before anything moves): the
    /// rules ask IUWPlayerAvatar, which reads the camera - the view, which glides between the motion's steps and carries
    /// the bob, the swimming view and the shake. The core's own state is the motion's params (PLAYER.DAT's position) and
    /// its camera yaw. At the end of every frame with a body and a running game: the tile and the eighth cell under the
    /// eye against the params', the feet's zpos against the params', the view's yaw against the motion's.
    /// </summary>
    private IEnumerator fEyeMeasure()
    {
        WaitForEndOfFrame lOEnd = new WaitForEndOfFrame();

        while (!mbEyeStop)
        {
            yield return lOEnd;

            UWWorld lOWorld = UWScene.World;
            UWPlayerMovement lOMovement = UWScene.Player != null ? UWScene.Player.GetComponent<UWPlayerMovement>() : null;

            fSessionPlayerFrame(lOMovement);
            fAvatarFrame(lOWorld);
            fFirstGameCharacterFrame();
            fRecordFrame();

            if (lOWorld == null || lOMovement == null || !lOMovement.UsesMotionCore || UWGameClock.IsHeld || !lOWorld.Player.HasBody)
                continue;

            UWPlayerMotion lOMotion = lOMovement.Motion;
            UWSpot lOFloor = lOWorld.Player.FloorSpot;
            UWSpot lOFeet = lOWorld.Player.FeetSpot;
            int liKind = lOMotion.Modern ? 1 : 0;
            int liCoreX = ((lOMotion.TileX << 3) + ((lOMotion.Params.X >> 5) & 7));
            int liCoreY = ((lOMotion.TileY << 3) + ((lOMotion.Params.Y >> 5) & 7));
            int liCell = Mathf.Max(Mathf.Max(Mathf.Abs(lOFloor.EighthsX - liCoreX), Mathf.Abs(lOFloor.EighthsY - liCoreY)),
                Mathf.Max(Mathf.Abs(lOFeet.EighthsX - liCoreX), Mathf.Abs(lOFeet.EighthsY - liCoreY)));
            int liFeet = Mathf.Abs(lOFeet.ZPos - lOMotion.FeetZPos);
            int liViewYaw = UWHeadings.DegreesToAngleUnits(lOWorld.Player.ViewYawDegrees);
            int liYaw = Mathf.Abs((short)(liViewYaw - lOMotion.CameraYaw));
            bool lbTile = lOFloor.Tile.X != lOMotion.TileX || lOFloor.Tile.Y != lOMotion.TileY
                || lOFeet.Tile.X != lOMotion.TileX || lOFeet.Tile.Y != lOMotion.TileY;

            // The place the summons measure from, in the core's fine units.
            lOWorld.Player.GetEyePosition(out float lfPlaceX, out float lfPlaceZ);

            float lfPlaceOff = Mathf.Max(
                Mathf.Abs(((lfPlaceX + UWWorldScale.TileHalfSize) / UWWorldScale.UnitsPerOriginalUnit) - lOMotion.FineX),
                Mathf.Abs(((lfPlaceZ + UWWorldScale.TileHalfSize) / UWWorldScale.UnitsPerOriginalUnit) - lOMotion.FineY));

            mfEyePlaceMost[liKind] = Mathf.Max(mfEyePlaceMost[liKind], lfPlaceOff);

            // The eye's place in the core's fine units (the inverse of UWPlayerMovement.fFineToWorld).
            Vector3 lOEye = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            float lfEyeFineX = (lOEye.x + UWWorldScale.TileHalfSize) / UWWorldScale.UnitsPerOriginalUnit;
            float lfEyeFineY = (lOEye.z + UWWorldScale.TileHalfSize) / UWWorldScale.UnitsPerOriginalUnit;
            float lfApart = Mathf.Sqrt(((lfEyeFineX - lOMotion.FineX) * (lfEyeFineX - lOMotion.FineX))
                + ((lfEyeFineY - lOMotion.FineY) * (lfEyeFineY - lOMotion.FineY)));
            bool lbStanding = lOMotion.FineX == mfEyeLastFineX && lOMotion.FineY == mfEyeLastFineY;

            mfEyeLastFineX = lOMotion.FineX;
            mfEyeLastFineY = lOMotion.FineY;
            mfEyeApartMost[liKind] = Mathf.Max(mfEyeApartMost[liKind], lfApart);

            if (liCell != 0 && lbStanding)
                miEyeCellDiffersStanding[liKind]++;

            miEyeFrames[liKind]++;

            if (lbTile)
                miEyeTileDiffers[liKind]++;

            // The culling's centre is the core's tile (2026-12-04); beside it what the camera's tile would have been.
            UWLevelLoader lOCullLoader = UWScene.LevelLoader;

            if (lOCullLoader != null)
            {
                UWTilePos lOCentre = lOCullLoader.WorldEdit.PlayerTile();
                UWTilePos lOCameraTile = lOCullLoader.WorldPositionToTile(lOEye);

                if (lOCentre.X != lOMotion.TileX || lOCentre.Y != lOMotion.TileY)
                    miEyeCullDiffers[liKind]++;

                if (lOCameraTile.X != lOMotion.TileX || lOCameraTile.Y != lOMotion.TileY)
                    miEyeCameraTileDiffers[liKind]++;
            }

            // The mana's column is the core's too (2026-12-04): the host of the game's vitals.
            IUWVitalsHost lIVitalsHost = UWGameSession.Current.PlayerState.Host;

            if (lIVitalsHost != null && lIVitalsHost.PlayerTileX != lOMotion.TileX)
                miEyeManaColumnDiffers[liKind]++;

            if (liCell != 0)
                miEyeCellDiffers[liKind]++;

            miEyeCellMost[liKind] = Mathf.Max(miEyeCellMost[liKind], liCell);

            if (liFeet != 0)
                miEyeFeetDiffers[liKind]++;

            miEyeFeetMost[liKind] = Mathf.Max(miEyeFeetMost[liKind], liFeet);

            if (((liViewYaw >> 13) & 7) != ((lOMotion.CameraYaw >> 13) & 7))
                miEyeOctantDiffers[liKind]++;

            miEyeYawMost[liKind] = Mathf.Max(miEyeYawMost[liKind], liYaw);

            // THE DRAWN HEADING (phase E step E2c): the body's transform is turned from the core's yaw and by nobody else.
            int liDrawn = Mathf.Abs((short)(UWHeadings.DegreesToAngleUnits(lOMovement.transform.eulerAngles.y) - lOMotion.CameraYaw));

            if (liDrawn != 0)
                miEyeDrawnDiffers[liKind]++;

            miEyeDrawnMost[liKind] = Mathf.Max(miEyeDrawnMost[liKind], liDrawn);
            fPitchFrame();

            if (msEyeFirst == null && (lbTile || liCell != 0 || liFeet != 0 || liYaw != 0 || lfPlaceOff != 0f))
                msEyeFirst = "the avatar over eighth " + lOFloor.EighthsX + "/" + lOFloor.EighthsY + " with the feet over " + lOFeet.EighthsX + "/"
                    + lOFeet.EighthsY + " at zpos " + lOFeet.ZPos + " and yaw " + liViewYaw + " against " + lOMotion.CameraYaw
                    + ", the core on " + liCoreX + "/" + liCoreY + " at " + lOMotion.FeetZPos + (lOMotion.Modern ? " (modern motor)" : "")
                    + ", fine " + lfEyeFineX.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + "/"
                    + lfEyeFineY.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + " against "
                    + lOMotion.FineX.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + "/"
                    + lOMotion.FineY.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + (lbStanding ? ", standing" : ", moving")
                    + fEyeRig(lOMovement);
        }
    }

    /// <summary>
    /// THE CAMERA'S PITCH AS THE RULES READ IT TODAY against the look's own (UWSessionPlayer.ViewPitch; phase E step E2c,
    /// a measure for decision D21): the throw takes the camera's pitch in the original's units and of it the 0x300th
    /// part, the modern scheme's attack kind the camera's pitch against a threshold. The camera carries the shake and
    /// the swimmer's view on top of the look's pitch.
    /// </summary>
    private void fPitchFrame()
    {
        Camera lOCamera = Camera.main;

        if (lOCamera == null)
            return;

        int liLook = UWGameSession.Current.PlayerState.ViewPitch;
        int liCamera = UWPlayerThrow.GetOriginalCameraPitch(lOCamera.transform);
        bool lbPart = (liLook / 0x300) != (liCamera / 0x300);
        bool lbKind = UWPlayerAttackState.KindOfPitch(liLook * 360f / UWWorldScale.FullCircleUnits)
            != UWPlayerAttackState.KindOfPitch(-Mathf.DeltaAngle(0f, lOCamera.transform.eulerAngles.x));

        miPitchFrames++;
        miPitchMost = Mathf.Max(miPitchMost, Mathf.Abs(liLook - liCamera));

        if (lbPart)
            miPitchParts++;

        if (lbKind)
            miPitchKinds++;

        if (msPitchFirst == null && (lbPart || lbKind))
            msPitchFirst = "frame " + miPitchFrames + ": the look's " + liLook + ", the camera's " + liCamera;
    }

    private void fPitchReport()
    {
        fOk("view pitch", "measure only: in " + miPitchFrames + " frames the camera's pitch as the throw reads it was at most " + miPitchMost
            + " units off the look's own; the throw's part differed in " + miPitchParts + ", the attack kind by the view in " + miPitchKinds
            + (msPitchFirst != null ? " (first: " + msPitchFirst + ")" : ""));
    }

    /// <summary>
    /// THE RULES' AVATAR IS THE SESSION'S (the switch of phase E step E2, 2026-12-04): in every frame of a running world
    /// the world's Player is the core's avatar of the CURRENT session - the world lives as long as the scene, the session
    /// changes under it at a load - it has a body exactly when the session's player has a motion core, and its vitals
    /// and inventory are the session's player's. Until the switch this step compared the core's avatar with the Unity
    /// one in every frame (step E2b: never a difference); that one is gone. What the avatar answers of the place and
    /// the heading is checked against the core by 'eye and core'.
    /// </summary>
    private void fAvatarFrame(UWWorld pOWorld)
    {
        if (pOWorld == null || !UWGameRun.IsWorldRunning)
            return;

        IUWPlayerAvatar lIPlayer = pOWorld.Player;
        UWSessionAvatar lOAvatar = lIPlayer as UWSessionAvatar;
        UWSessionPlayer lOState = UWGameSession.Current.PlayerState;
        string lsOff = "";

        if (lOAvatar == null)
            lsOff += " not the core's avatar";
        else if (!ReferenceEquals(lOAvatar.Session, UWGameSession.Current))
            lsOff += " another session's";

        if (lIPlayer.HasBody != (lOState.Motion != null))
            lsOff += " body";

        if (!ReferenceEquals(lIPlayer.Vitals, lOState.Vitals))
            lsOff += " vitals";

        if (!ReferenceEquals(lIPlayer.Inventory, lOState.Inventory))
            lsOff += " inventory";

        miAvatarFrames++;

        if (!lIPlayer.HasBody)
            miAvatarNoBody++;
        else
        {
            if (lIPlayer.IsSwimming)
                miAvatarSwimming++;

            if (!lIPlayer.IsOnGround)
                miAvatarOffGround++;
        }

        if (lsOff.Length == 0)
            return;

        miAvatarOff++;

        if (msAvatarFirst == null)
            msAvatarFirst = "frame " + miAvatarFrames + ":" + lsOff;
    }

    /// <summary>
    /// THE FIRST GAME'S CHARACTER IS NOT IN THE SECOND GAME'S WORLD (phase E step E2d, 2026-12-04): in every frame of a
    /// running world of the second game the scene holds no UWCharacter - but for the frame a scene starts in, at whose
    /// end the loader's Destroy takes effect (UWLevelLoader.fRemoveFirstGameCharacter). In the first game it is there
    /// in every frame. AND THE MODERN WINDOWS' SESSION IS THE RUNNING GAME'S HOST (2026-12-04, a measure until then: the
    /// first game's host was the session in the second game's classic scheme for the whole game): in the second game
    /// the first game's host is the session in no frame but the one a scene starts in, before the screen is there
    /// (UWGameScreenUw2.fInit); in the first game in every frame.
    /// </summary>
    private void fFirstGameCharacterFrame()
    {
        if (!UWGameRun.IsWorldRunning)
            return;

        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (!ReferenceEquals(lOLoader, mOCharacterScene))
        {
            mOCharacterScene = lOLoader;
            miCharacterScenes++;
        }

        miCharacterFrames++;

        if (FindAnyObjectByType<UWCharacter>(FindObjectsInactive.Include) != null)
            miCharacterThere++;

        if (UWModernUi.Session is UWModernSessionUw1)
            miCharacterHost++;
    }

    private int miRecordFrames;

    private int miRecordDiffers;

    private string msRecordFirst;

    /// <summary>The second game's record against the vitals at the end of a frame of a running world, read only
    /// (UWPlayerRecordVitals.Difference; E12a, D65).</summary>
    private void fRecordFrame()
    {
        UWPlayerPolicyUw2 lOVitals = UWPlayerPolicyUw2.Current;
        UWPlayerFile lOFile = UWPlayerStore.CurrentFileUw2;

        if (!mbUw2 || !UWGameRun.IsWorldRunning || lOVitals == null || lOVitals.Vitals == null || lOFile == null)
            return;

        miRecordFrames++;

        string lsDifference = UWPlayerRecordVitals.Difference(lOFile, lOVitals.Vitals);

        if (lsDifference == null)
            return;

        miRecordDiffers++;

        if (msRecordFirst == null)
            msRecordFirst = "frame " + miRecordFrames + ": " + lsDifference;
    }

    /// <summary>
    /// THE SECOND GAME'S RECORD REACHES THE VITALS AT NAMED MOMENTS (phase E step E3d, 2026-12-04): at the end of every frame
    /// of a running world the record and the vitals agree - the writers hand the vitals their values, the conversation's
    /// hand-back takes them at once. Until E12a (D65) the host's guard compared the two at every frame's start and took
    /// what it found (UWVitalsUw2.fGuardRecord); it took nothing in any run since E3d and went.
    /// </summary>
    private void fRecordTakesReport()
    {
        string lsText = "in " + miRecordFrames + " frames of a running world the record and the vitals differed in " + miRecordDiffers
            + (msRecordFirst != null ? " (first: " + msRecordFirst + ")" : "");

        if (miRecordFrames > 0 && miRecordDiffers == 0)
            fOk("record at named moments", lsText);
        else
            fFail("record at named moments", lsText);
    }

    private void fFirstGameCharacterReport()
    {
        string lsText = miCharacterFrames + " frames of a running world in " + miCharacterScenes + " scenes: the first game's character was in the scene in "
            + miCharacterThere + "; the modern windows' session was the first game's host in " + miCharacterHost;
        bool lbRight = mbUw2 ? miCharacterThere <= miCharacterScenes && miCharacterHost <= miCharacterScenes
            : miCharacterThere == miCharacterFrames && miCharacterHost == miCharacterFrames;

        if (miCharacterFrames > 0 && lbRight)
            fOk("first game's character", lsText);
        else
            fFail("first game's character", lsText + (mbUw2 ? " - more than the one frame a scene starts in" : " - not in every frame"));
    }

    private UWLevelLoader mOCharacterScene;

    private int miCharacterScenes;

    private int miCharacterFrames;

    private int miCharacterThere;

    private int miCharacterHost;

    private int miAvatarFrames;

    private int miAvatarOff;

    private int miAvatarNoBody;

    private int miAvatarSwimming;

    private int miAvatarOffGround;

    private string msAvatarFirst;

    private void fAvatarReport()
    {
        string lsText = miAvatarFrames + " frames of a running world: in " + miAvatarOff + " the world's player was not the current session's core avatar"
            + (msAvatarFirst != null ? " (first: " + msAvatarFirst + ")" : "") + "; without a body in " + miAvatarNoBody + ", swimming in "
            + miAvatarSwimming + ", off the ground in " + miAvatarOffGround;

        if (miAvatarFrames > 0 && miAvatarOff == 0 && miAvatarNoBody < miAvatarFrames)
            fOk("core avatar", lsText);
        else
            fFail("core avatar", lsText);
    }

    /// <summary>
    /// THE SESSION'S PLAYER (phase E step E2a): in every frame of a running world the session holds the very objects
    /// the scene's components run - the vitals with the worn status, the inventory, the motion core and the light -
    /// and its light's rule level is the lighting's. The second game's session controller reads the session's inventory
    /// itself since 2026-12-21; here it must listen to it once its screen has followed the record (the frame of a load,
    /// before the screen's update, is not counted: a reference kept there stood apart for that frame, the flake).
    /// </summary>
    private void fSessionPlayerFrame(UWPlayerMovement pOMovement)
    {
        if (!UWGameRun.IsWorldRunning)
            return;

        UWSessionPlayer lOState = UWGameSession.Current.PlayerState;
        UWInventory lOInventory = UWScene.Inventory;
        UWLighting lOLighting = UWScene.Lighting;
        // The vitals and the status are the session's own since G-f2: its policy's vitals and its host's status.
        UWPlayerVitals lOVitals = lOState.Policy != null ? lOState.Policy.Vitals : null;
        UWArmourProtection.Status lOStatus = lOState.Host != null && lOVitals != null ? lOState.Host.Status : null;
        UWSessionControllerUw2 lOController = mbUw2 ? UWSessionControllerUw2.Current : null;
        bool lbFollowed = lOController == null || lOController.Player == lOState.Record.FileUw2;
        UWInventoryModel lOCarried = !mbUw2 ? (lOInventory != null ? lOInventory.Model : null)
            : lbFollowed ? lOController.ListenedInventory : lOState.Inventory;
        string lsOff = "";

        if (!ReferenceEquals(lOState.Vitals, lOVitals))
            lsOff += " vitals";

        if (!ReferenceEquals(lOState.Status, lOStatus))
            lsOff += " status";

        // The host the component runs is the session's player's, its status the one above (step E3c).
        if (lOStatus != null && (lOState.Host == null || !ReferenceEquals(lOState.Host.Status, lOStatus)))
            lsOff += " host";

        if (!ReferenceEquals(lOState.Inventory, lOCarried))
            lsOff += " inventory";

        // Without the player object (noclip) there is no movement to compare with.
        if (pOMovement != null && !ReferenceEquals(lOState.Motion, pOMovement.Motion))
            lsOff += " motion";

        if (lOLighting != null && (!ReferenceEquals(lOState.Light, lOLighting.PlayerLightState) || lOState.Light.RuleLevel != lOLighting.GameLightLevel))
            lsOff += " light";

        // THE LIGHT AS THE PLAYER'S STATUS (step E3g): the light holds the status's brightness and the active spells'
        // Roaming Sight in every frame, whoever made them anew.
        if (lOState.Light != null && lOStatus != null && lOState.Light.MagicBrightness != lOStatus.Brightness)
            lsOff += " light-status";

        if (lOState.Light != null && lOVitals != null && lOState.Light.RoamingSight != lOVitals.HasRoamingSight)
            lsOff += " light-roaming";

        // The view's pitch is the look's own (step E2c).
        UWPlayerLook lOLook = pOMovement != null ? pOMovement.GetComponent<UWPlayerLook>() : null;

        if (lOLook != null && lOState.ViewPitch != UWPlayerLook.PitchToOriginal(lOLook.Pitch))
            lsOff += " pitch";

        miStateFrames++;

        if (lOState.Vitals != null && lOState.Inventory != null && lOState.Motion != null && lOState.Light != null)
            miStateWhole++;

        if (lsOff.Length == 0)
            return;

        miStateOff++;

        if (msStateFirst == null)
            msStateFirst = "frame " + miStateFrames + ":" + lsOff;
    }

    private int miStateFrames;

    private int miStateWhole;

    private int miStateOff;

    private string msStateFirst;

    private void fSessionPlayerReport()
    {
        UWSessionPlayer lOState = UWGameSession.Current.PlayerState;
        string lsText = miStateFrames + " frames of a running world, in " + miStateWhole + " the session's player had vitals, inventory, motion and light; "
            + "in " + miStateOff + " one of them or the view's pitch was not the scene's" + (msStateFirst != null ? " (first: " + msStateFirst + ")" : "")
            + "; the light's rule level now " + (lOState.Light != null ? lOState.Light.RuleLevel.ToString() : "none");

        if (miStateFrames > 0 && miStateOff == 0 && miStateWhole > 0)
            fOk("session player", lsText);
        else
            fFail("session player", lsText);
    }

    /// <summary>Where the camera hangs, for the first differing frame's text: its parent, its local place and the body's
    /// transform in the core's fine units.</summary>
    private static string fEyeRig(UWPlayerMovement pOMovement)
    {
        Camera lOCamera = Camera.main;

        if (lOCamera == null)
            return "";

        Transform lOEye = lOCamera.transform;
        Vector3 lOBody = pOMovement.transform.position;
        System.Globalization.CultureInfo lOPlain = System.Globalization.CultureInfo.InvariantCulture;

        return "; the camera '" + lOCamera.name + "' under '" + (lOEye.parent != null ? lOEye.parent.name : "nothing") + "' at local "
            + lOEye.localPosition.x.ToString("F3", lOPlain) + "/" + lOEye.localPosition.y.ToString("F3", lOPlain) + "/"
            + lOEye.localPosition.z.ToString("F3", lOPlain) + ", the body's transform at fine "
            + ((lOBody.x + UWWorldScale.TileHalfSize) / UWWorldScale.UnitsPerOriginalUnit).ToString("F3", lOPlain) + "/"
            + ((lOBody.z + UWWorldScale.TileHalfSize) / UWWorldScale.UnitsPerOriginalUnit).ToString("F3", lOPlain);
    }

    /// <summary>
    /// A CHECK since phase E step E2 (2026-12-04): the avatar's place and heading are the motion core's in every
    /// frame. MEASURED BEFORE, when the avatar read the camera (both games on the modern motor): the tile, the feet's
    /// zpos and the yaw never differed, the eighth cell by one in uw1 10 frames and uw2 704 of 3817 - the camera
    /// hangs 8 fine units beside the body, the view's offset (UWPlayerTerrain).
    /// </summary>
    private void fEyeReport()
    {
        mbEyeStop = true;

        string lsText = "";
        bool lbSame = true;
        int liFrames = 0;

        for (int liKind = 0; liKind < 2; liKind++)
        {
            if (miEyeFrames[liKind] == 0)
                continue;

            liFrames += miEyeFrames[liKind];
            lbSame &= miEyeTileDiffers[liKind] == 0 && miEyeCellDiffers[liKind] == 0 && miEyeFeetDiffers[liKind] == 0 && miEyeYawMost[liKind] == 0
                && mfEyePlaceMost[liKind] == 0f && miEyeCullDiffers[liKind] == 0 && miEyeManaColumnDiffers[liKind] == 0;

            // The drawn heading: a check on the modern motor; the original motion's even picture draws between two steps.
            lbSame &= liKind == 0 || miEyeDrawnDiffers[liKind] == 0;

            lsText += (lsText.Length > 0 ? "; " : "") + (liKind == 1 ? "modern motor" : "original motion") + ", " + miEyeFrames[liKind]
                + " frames: the avatar's tile is not the core's in " + miEyeTileDiffers[liKind] + ", its eighth cell in " + miEyeCellDiffers[liKind]
                + " (at most " + miEyeCellMost[liKind] + " eighths; " + miEyeCellDiffersStanding[liKind] + " of them standing), the feet's zpos in "
                + miEyeFeetDiffers[liKind] + " (at most " + miEyeFeetMost[liKind] + "), the yaw at most " + miEyeYawMost[liKind]
                + " units off, the place at most " + mfEyePlaceMost[liKind].ToString("F3", System.Globalization.CultureInfo.InvariantCulture)
                + " fine units; the camera hangs at most " + mfEyeApartMost[liKind].ToString("F3", System.Globalization.CultureInfo.InvariantCulture)
                + " fine units beside the core's place; the body's drawn yaw is not the core's in " + miEyeDrawnDiffers[liKind] + " (at most "
                + miEyeDrawnMost[liKind] + " units); the culling's centre is not the core's tile in " + miEyeCullDiffers[liKind]
                + ", the mana's column not the core's in " + miEyeManaColumnDiffers[liKind] + " (MEASURE: the tile under the camera in " + miEyeCameraTileDiffers[liKind] + ")";
        }

        if (liFrames == 0)
            fFail("eye and core", "no frame with a body and a motion core was compared");
        else if (lbSame)
            fOk("eye and core", lsText);
        else
            fFail("eye and core", lsText + (msEyeFirst != null ? "; first: " + msEyeFirst : ""));
    }

    private void fFrameOrder()
    {
        string lsOrder = UWFrameOrder.End(out bool lbOneOrder, out int liFrames);

        Debug.Log("[Smoke] frame order over " + liFrames + " frames: " + lsOrder);

        if (!lbOneOrder)
        {
            fFail("frame order", "not one order over " + liFrames + " frames: " + lsOrder);

            return;
        }

        string lsNames = System.Text.RegularExpressions.Regex.Replace(lsOrder, @" \(\d+\)", "");
        string lsPinned = mbUw2 ? FrameOrderUw2 : FrameOrderUw1;

        if (lsNames == lsPinned)
            fOk("frame order", "one order over " + liFrames + " frames, as pinned (frames a loop ran in): " + lsOrder);
        else
            fFail("frame order", "one order over " + liFrames + " frames, but not the pinned one: " + lsOrder + " - pinned: " + lsPinned);
    }

    /// <summary>
    /// THE GLOWING ROCKS GATHERED BY TOUCH (phase E step E4-7b, 2026-12-07; the first game's UWGlowingRockRules): a rock
    /// goes into the pack, another is put down at the still player's feet - a rock that came near him since the last step
    /// counts as walked over, so the session's step gathers it into the carried one at once (the old test of each rock
    /// beside it until the compare goes). After the frame order's report: the rock's own loop is not in the pinned order.
    /// </summary>
    private IEnumerator fRockGather()
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWInventory lOPack = UWScene.Inventory;
        UWPlayerMotion lOMotion = UWSessionPlayer.Current != null ? UWSessionPlayer.Current.Motion : null;

        if (!fWorldReady() || lOLoader == null || lOPack == null || lOMotion == null)
        {
            fFail("rock gather", "no world, pack or motion core");
            yield break;
        }

        UWGameSession lOSession = UWGameSession.Current;
        UWObject lOCarried = lOLoader.BuildObject(UWGlowingRockRules.GlowingRockId, 1, -1);

        if (lOCarried == null || !lOPack.TryStoreAnywhere(lOCarried))
        {
            fFail("rock gather", "no glowing rock could go into the pack");
            yield break;
        }

        int liCarriedBefore = lOCarried.Quantity;
        UWTilePos lOTile = fPlayerTile();

        if (!lOLoader.SpawnObjectById(UWGlowingRockRules.GlowingRockId, lOTile.X, lOTile.Y, 2, -1, UWPlayerMovement.FeetPointOf(lOMotion),
            UWWorldEdit.Arrival.PutDown))
        {
            fFail("rock gather", "no glowing rock could be put down at the feet on " + lOTile.X + "/" + lOTile.Y);
            yield break;
        }

        // The step's list holds what its last run gathered until it runs again (only while a rock lies in the world).
        HashSet<UWObject> lOGathered = new HashSet<UWObject>();
        float lfUntil = Time.realtimeSinceStartup + 1f;

        while (Time.realtimeSinceStartup < lfUntil)
        {
            yield return null;
            lOGathered.UnionWith(lOSession.RocksGathered);
        }

        int liGathered = lOGathered.Count;

        string lsText = "a rock put down at the still player's feet on " + lOTile.X + "/" + lOTile.Y + ": " + liGathered
            + " gathered, the carried one from " + liCarriedBefore + " to " + lOCarried.Quantity;

        if (liGathered == 1 && lOCarried.Quantity == liCarriedBefore + 2)
            fOk("rock gather", lsText);
        else
            fFail("rock gather", lsText);
    }

    /// <summary>
    /// THE WATER (phase E step E4-9, 2026-12-07; the session's terrain step, UWSessionTerrain): the motion core is put on
    /// the open water tile nearest to the player, and for a second the step must see him swim with the swim counter at
    /// 0x60 (entering sets it), the view's component must answer the same, and the automap must hold the tile (the second
    /// game's only with its automap on). Then the core goes back where it stood. A level without water says so.
    /// </summary>
    private IEnumerator fWater()
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWPlayerMotion lOMotion = UWSessionPlayer.Current != null ? UWSessionPlayer.Current.Motion : null;
        UWLevel lOLevel = lOLoader != null ? lOLoader.CurrentLevel : null;

        if (!fWorldReady() || lOLevel == null || lOMotion == null)
        {
            fFail("water", "no world, level or motion core");
            yield break;
        }

        int liBestX = -1;
        int liBestY = -1;
        int liBest = int.MaxValue;

        for (int liY = 1; liY < UWWorldScale.TilesPerAxis - 1; liY++)
        {
            for (int liX = 1; liX < UWWorldScale.TilesPerAxis - 1; liX++)
            {
                UWTile lOTile = lOLevel.GetTile(liX, liY);

                if (lOTile == null || lOTile.TileType != UWTile.TileTypeEnum.open || !lOLoader.IsWaterTile(lOTile))
                    continue;

                int liDistance = ((liX - lOMotion.TileX) * (liX - lOMotion.TileX)) + ((liY - lOMotion.TileY) * (liY - lOMotion.TileY));

                if (liDistance < liBest)
                {
                    liBest = liDistance;
                    liBestX = liX;
                    liBestY = liY;
                }
            }
        }

        if (liBestX < 0)
        {
            fOk("water", "no open water tile on level " + (lOLoader.CurrentLevelIndex + 1) + ", nothing to swim in");
            yield break;
        }

        UWGameSession lOSession = UWGameSession.Current;
        UWPlayerTerrain lOView = UWScene.PlayerTerrain;
        int liFromX = lOMotion.Params.X;
        int liFromY = lOMotion.Params.Y;
        int liFromZ = lOMotion.Params.Z;
        int liFromYaw = lOMotion.CameraYaw;
        int liSwimming = 0;
        int liViewAgrees = 0;
        int liFrames = 0;
        int liCounter = 0;
        float lfUntil = Time.realtimeSinceStartup + 1f;

        UWGameClock.ReleaseAll();
        lOMotion.PlaceInTile(liBestX, liBestY);

        while (Time.realtimeSinceStartup < lfUntil)
        {
            yield return null;
            liFrames++;

            // THE COUNTER ON ENTERING, read in the first swimming frame (T1, 2026-12-16): the swim check on the player tick
            // may add its dice later in the second (a failed skill roll), which made the step fail by chance with 0x67.
            if (lOSession.Terrain.IsSwimming && liSwimming == 0)
                liCounter = lOSession.Terrain.SwimCounter;

            if (lOSession.Terrain.IsSwimming)
                liSwimming++;

            if (lOView != null && lOView.IsSwimming == lOSession.Terrain.IsSwimming && lOView.SwimCounter == lOSession.Terrain.SwimCounter)
                liViewAgrees++;
        }

        UWTilePos lOAt = new UWTilePos(liBestX, liBestY);
        int liMapByte = lOLevel.AutomapTiles != null ? lOLevel.AutomapTiles[lOAt.Index] : 0;
        UWPlayerFile lOFileUw2 = lOSession.PlayerState.Record.FileUw2;
        bool lbMapOn = UWAutomapStateUw2.IsOn(lOFileUw2);
        // The second game's record holds no counter for a session without one (UWSessionTerrain: only with its record).
        bool lbCounterOk = liCounter == UWPlayerTerrainRules.SwimCounterOnEntering || (mbUw2 && lOFileUw2 == null);

        lOMotion.PlaceAt(liFromX, liFromY, liFromZ, liFromYaw);
        yield return null;

        string lsText = "on water tile " + liBestX + "/" + liBestY + " for " + liFrames + " frames: swimming in " + liSwimming
            + ", the view's answer the same in " + liViewAgrees + ", the counter 0x" + liCounter.ToString("X")
            + ", the map's byte 0x" + liMapByte.ToString("X2") + (lbMapOn ? "" : " (the automap off)") + "; back at the core's "
            + lOMotion.TileX + "/" + lOMotion.TileY;

        if (liSwimming > 0 && liSwimming >= liFrames - 2 && liViewAgrees == liFrames && lbCounterOk && (liMapByte != 0 || !lbMapOn))
            fOk("water", lsText);
        else
            fFail("water", lsText);
    }

    /// <summary>
    /// THE GAME'S END (per user, 2026-12-06: "Endsequenz kommt bei beiden Spielen"), each game's own way in, its
    /// sequences ended the regular way (fEndSequence) until the main menu stands.
    ///   - The first game: the talisman counter to 0 (nothing for a second unflagged), the check flagged as the last
    ///     talisman flags it, and the next frame's victory check (check_victory, UWGameSession.StepVictory) launches - the moongate, the flight into it, the journey to the Ethereal Void with
    ///     the counter at 0xFF; there the victory as the Void's end trap flags it (UWGameSession.FlagEndGame): cutscene 1, the two
    ///     victory screens, the main menu.
    ///   - The second game: a conversation opened, the end left in quest 143 as a script leaves it, the conversation
    ///     closed - cs_check plays the end (UWEndSeat.PlayEnd, UWEndFlow): cutscene 2, the end screens, the credits, the main menu. With
    ///     nobody to talk to the end is played as cs_check plays it, and the step says so.
    /// </summary>
    private IEnumerator fEnding()
    {
        if (!fWorldReady())
        {
            fFail("ending", "no world to end");
            yield break;
        }

        UWGameClock.ReleaseAll();
        yield return new WaitForSecondsRealtime(0.5f);

        string lsWay;

        if (mbUw2)
        {
            yield return fEndingWayUw2();
            lsWay = msEndingWay;
        }
        else
        {
            yield return fEndingWayUw1();
            lsWay = msEndingWay;
        }

        if (lsWay == null)
            yield break;

        float lfUntil = Time.realtimeSinceStartup + 40f;
        int liSequences = 0;

        while (Time.realtimeSinceStartup < lfUntil && !UWMainMenu.IsOpen)
        {
            if (fEndSequence())
                liSequences++;

            yield return new WaitForSecondsRealtime(0.5f);
        }

        if (UWMainMenu.IsOpen && liSequences > 0)
            fOk("ending", lsWay + "; " + liSequences + " sequence(s) ended, the main menu");
        else
            fFail("ending", lsWay + "; after 40 seconds " + liSequences + " sequence(s) ended, main menu open " + UWMainMenu.IsOpen);
    }

    /// <summary>The way into the end the ending step took, null when it failed (the step's failure told).</summary>
    private string msEndingWay;

    /// <summary>The first game's way: the counter to 0, the launch, the journey to the Void, the victory played.</summary>
    private IEnumerator fEndingWayUw1()
    {
        msEndingWay = null;

        UWGameSession lOSession = UWGameSession.Current;
        int liVoid = lOSession.Rules.Levels.Void;
        bool lbLaunched = false;
        bool lbArrived = false;
        float lfUntil = Time.realtimeSinceStartup + 30f;

        UWQuestFlags.Set(UWEndgameRules.TalismanQuestFlag, 0);

        // ONLY WHEN FLAGGED (phase E step E4b-8): the counter at 0 alone launches nothing; the last talisman flags the check
        // (editchng(0x400)), as FlagVictoryCheck does here.
        float lfUnflaggedUntil = Time.realtimeSinceStartup + 1f;

        while (Time.realtimeSinceStartup < lfUnflaggedUntil)
        {
            if (lOSession.Endgame.IsLaunching)
            {
                fFail("ending", "the talisman counter at 0 launched without the victory check flagged");
                yield break;
            }

            yield return null;
        }

        lOSession.FlagVictoryCheck();
        lfUntil = Time.realtimeSinceStartup + 30f;

        while (Time.realtimeSinceStartup < lfUntil)
        {
            lbLaunched |= UWGameSession.Current.Endgame.IsLaunching;

            if (lbLaunched && !UWGameSession.Current.Endgame.IsLaunching && fWorldReady() && UWScene.LevelLoader.CurrentLevelIndex == liVoid
                && UWQuestFlags.Get(UWEndgameRules.TalismanQuestFlag) == UWEndgameRules.TalismansAfterVictory)
            {
                lbArrived = true;
                break;
            }

            yield return new WaitForSecondsRealtime(0.25f);
        }

        if (!lbLaunched)
        {
            fFail("ending", "the talisman counter at 0 launched nothing in 30 seconds");
            yield break;
        }

        if (!lbArrived)
        {
            fFail("ending", "launched, but not in the Void (level " + (liVoid + 1) + ") with the counter at 0xFF after 30 seconds: level "
                + (UWScene.LevelLoader != null ? UWScene.LevelLoader.CurrentLevelIndex + 1 : 0) + ", counter "
                + UWQuestFlags.Get(UWEndgameRules.TalismanQuestFlag));
            yield break;
        }

        UWTilePos lOTile = fPlayerTile();

        // Three seconds in the Void: its step runs its ticks (about 32 a second) and now and then an effect (E4-6).
        int liVoidTicks = 0;
        int liVoidEffects = 0;
        Action<UWVoidRules.Effect> lOCount = pOEffect => liVoidEffects++;

        lOSession.VoidEffectDue += lOCount;

        float lfVoidUntil = Time.realtimeSinceStartup + 3f;

        while (Time.realtimeSinceStartup < lfVoidUntil)
        {
            yield return null;
            liVoidTicks += lOSession.VoidTicks;
        }

        lOSession.VoidEffectDue -= lOCount;

        if (liVoidTicks == 0)
        {
            fFail("ending", "in the Void, but its step ran no tick in three seconds");
            yield break;
        }

        // The end trap's way (TRIGGER.C, trap 0x3F): EndGameMode and the flag; the next frame's check plays the victory.
        UWGameSession.Current.FlagEndGame(1);

        float lfWinUntil = Time.realtimeSinceStartup + 2f;

        while (!UWGameSession.Current.Flow.IsEnding && Time.realtimeSinceStartup < lfWinUntil)
            yield return null;

        if (!UWGameSession.Current.Flow.IsEnding)
        {
            fFail("ending", "in the Void, but the end trap's flag played no victory in two seconds");
            yield break;
        }

        msEndingWay = "unflagged nothing for a second, flagged the counter at 0 launched, through the moongate to level " + (liVoid + 1) + " at " + lOTile.X + "/" + lOTile.Y
            + " with the counter at 0xFF, " + liVoidTicks + " Void tick(s) and " + liVoidEffects + " effect(s) in three seconds, the victory played by the end trap's flag";
    }

    /// <summary>The second game's way: a conversation closed with the end left in quest 143 (cs_check).</summary>
    private IEnumerator fEndingWayUw2()
    {
        msEndingWay = null;

        UWPlayerFile lOFile = UWPlayerStore.CurrentFileUw2;
        UWGameScreenUw2 lOScreen = UWGameScreenUw2.Current;

        if (lOFile == null || lOScreen == null)
        {
            fFail("ending", "no record or no game screen");
            yield break;
        }

        UWCritter lOPartner = fNearestCreature(c => !c.IsDead && c.Record != null && c.Record.Npc != null
            && c.Record.Npc.NPCwhoami > 0 && c.Record.Npc.NPCwhoami < 255);
        UWEntityInfo lOEntity = null;

        if (lOPartner != null)
        {
            foreach (UWEntityInfo lOCandidate in UWScene.LevelLoader.GetWorldEntities())
            {
                if (lOCandidate != null && lOCandidate.ObjectData == lOPartner.Record.Npc)
                {
                    lOEntity = lOCandidate;
                    break;
                }
            }
        }

        if (lOEntity != null)
        {
            UWSessionControllerUw2.Current.TalkTo(lOEntity);

            yield return new WaitForSecondsRealtime(1f);
        }

        UWConversationScreenUw2 lOConversation = UWConversationScreenUw2.Current;

        if (!UWConversationScreenUw2.IsOpen || lOConversation == null)
        {
            // Nobody to talk to here: the end as cs_check plays it.
            UWEndSeat.PlayEnd();
            msEndingWay = "nobody to talk to on level " + (UWScene.LevelLoader.CurrentLevelIndex + 1) + ", the end played as cs_check plays it";

            yield break;
        }

        int liWhoami = lOPartner.Record.Npc.NPCwhoami;

        UWPlayerRecordUw2.SetQuest(lOFile, UWStoryRulesUw2.PendingCutsceneQuest, UWStoryRulesUw2.EndingCutscene + 1);
        lOConversation.Close();

        float lfUntil = Time.realtimeSinceStartup + 5f;

        while (Time.realtimeSinceStartup < lfUntil && !UWGameSession.Current.Flow.IsEnding)
            yield return null;

        if (!UWGameSession.Current.Flow.IsEnding)
        {
            fFail("ending", "whoami " + liWhoami + "'s conversation closed with the end in quest " + UWStoryRulesUw2.PendingCutsceneQuest
                + ", but the end did not start");
            yield break;
        }

        msEndingWay = "whoami " + liWhoami + "'s conversation closed with the end in quest " + UWStoryRulesUw2.PendingCutsceneQuest
            + ", cs_check played it";
    }

    // ------------------------------------------------- The way in: the opening, the main menu, a new character (T2)

    /// <summary>
    /// THE RUN'S OWN KEYBOARD (fewer hand tests T2, 2026-12-16): a keyboard device the run adds to the Input System and
    /// presses through it, so the menus and the creation read their keys the way they read a player's (Keyboard.current,
    /// wasPressedThisFrame, the text events). The run goes minimized, without the focus, where the Input System turns a
    /// keyboard off.
    /// ONLY THIS KEYBOARD RUNS IN THE BACKGROUND (2026-12-16): its own layout, a keyboard marked runInBackground, which the
    /// Input System's default (ResetAndDisableNonBackgroundDevices) leaves on without the focus. From T2 to 2026-12-16 the
    /// run set BackgroundBehavior.IgnoreFocus instead, which counts the game as focused for every device (InputManager's
    /// gameShouldGetInputRegardlessOfFocus) and turns none off: the player's mouse and keyboard reached the run, and on
    /// 2026-12-16 the second game's use step failed once ("the lockpick's use did not wait for a target") - a click
    /// elsewhere ends that wait. The use step checks that the system's devices are off (fBackgroundDevicesOn).
    /// </summary>
    private static UnityEngine.InputSystem.Keyboard msOKeys;

    private const string KeysLayout = "UWSmokeKeyboard";

    private static bool msbKeysLayout;

    private static UnityEngine.InputSystem.Keyboard fKeys()
    {
        if (msOKeys == null || !msOKeys.added)
        {
            if (!msbKeysLayout)
            {
                UnityEngine.InputSystem.InputSystem.RegisterLayout(
                    "{ \"name\": \"" + KeysLayout + "\", \"extend\": \"Keyboard\", \"runInBackground\": \"enabled\" }");
                msbKeysLayout = true;
            }

            msOKeys = (UnityEngine.InputSystem.Keyboard)UnityEngine.InputSystem.InputSystem.AddDevice(KeysLayout);
        }

        if (!msOKeys.enabled)
            UnityEngine.InputSystem.InputSystem.EnableDevice(msOKeys);

        msOKeys.MakeCurrent();

        return msOKeys;
    }

    /// <summary>The system's own devices (not this run's keyboard, not the game's pad mouse) left on while the run has no
    /// focus, by name; empty when none is, or when the run has the focus (a player who clicked its window).</summary>
    private static string fBackgroundDevicesOn()
    {
        if (Application.isFocused)
            return string.Empty;

        System.Text.StringBuilder lOOn = new System.Text.StringBuilder();

        foreach (UnityEngine.InputSystem.InputDevice lODevice in UnityEngine.InputSystem.InputSystem.devices)
        {
            if (lODevice.native && lODevice.enabled && !lODevice.canRunInBackground
                && (lODevice is UnityEngine.InputSystem.Pointer || lODevice is UnityEngine.InputSystem.Keyboard))
                lOOn.Append(lOOn.Length > 0 ? ", " : string.Empty).Append(lODevice.name);
        }

        return lOOn.ToString();
    }

    /// <summary>
    /// One key down for a frame, then up: the frame after the press reads it as pressed this frame. A press the keyboard
    /// does not hold in that frame (its state reset between the event and the frame, the way the Input System resets a
    /// device on a change of the focus) is queued again, up to three times (msiPressesRepeated; 2026-12-16). Checked
    /// after the frame's updates, where the game has read its keys: down then means the game saw the press.
    /// </summary>
    private static IEnumerator fPress(UnityEngine.InputSystem.Key peKey)
    {
        UnityEngine.InputSystem.Keyboard lOKeys = fKeys();

        for (int liTry = 0; ; liTry++)
        {
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(lOKeys, new UnityEngine.InputSystem.LowLevel.KeyboardState(peKey));
            yield return null;

            if (lOKeys[peKey].isPressed || liTry >= 3)
                break;

            msiPressesRepeated++;
            lOKeys = fKeys();
        }

        UnityEngine.InputSystem.InputSystem.QueueStateEvent(lOKeys, new UnityEngine.InputSystem.LowLevel.KeyboardState());
        yield return null;
        yield return null;
    }

    /// <summary>Typed text, a character a frame, as the text events bring a player's typing.</summary>
    private static IEnumerator fType(string psText)
    {
        foreach (char lcChar in psText)
        {
            UnityEngine.InputSystem.InputSystem.QueueTextEvent(fKeys(), lcChar);
            yield return null;
        }

        yield return null;
    }

    /// <summary>A main menu button by the keys (UWMainMenu.StepByKeys, both games): Home, Down to it, Enter.</summary>
    private static IEnumerator fMenuButton(int piButton)
    {
        yield return fPress(UnityEngine.InputSystem.Key.Home);

        for (int liStep = 0; liStep < piButton; liStep++)
            yield return fPress(UnityEngine.InputSystem.Key.DownArrow);

        yield return fPress(UnityEngine.InputSystem.Key.Enter);
    }

    /// <summary>The main menu stands with its buttons: open, no sequence over it, the loading cover gone.</summary>
    private static bool fMenuButtonsUp()
    {
        UWIntroPlayer lOPlayer = UWScene.IntroPlayer;

        return UWMainMenu.IsOpen && UWMainMenu.AcceptsMenuBar && !UWMainMenu.IsScreenOnly && !UWScreenUi.IsLoadingCoverShown
            && (lOPlayer == null || !lOPlayer.IsPlaying) && !UWCharacterCreationScreenBase.IsAnyOpen;
    }

    /// <summary>Up to five seconds for the menu's buttons (a switch of game or a sequence may still be settling); the state
    /// told when they do not come.</summary>
    private static IEnumerator fAwaitMenu(string[] psState)
    {
        float lfUntil = Time.realtimeSinceStartup + 5f;

        while (!fMenuButtonsUp() && Time.realtimeSinceStartup < lfUntil)
            yield return null;

        UWIntroPlayer lOPlayer = UWScene.IntroPlayer;

        psState[0] = fMenuButtonsUp() ? null : "no main menu with its buttons: open " + UWMainMenu.IsOpen + ", taking the bar "
            + UWMainMenu.AcceptsMenuBar + ", screen only " + UWMainMenu.IsScreenOnly + ", loading cover " + UWScreenUi.IsLoadingCoverShown
            + ", a sequence " + (lOPlayer != null && lOPlayer.IsPlaying) + ", a creation " + fCreationOpen();
    }

    /// <summary>The pointer kept in the corner while the keys drive a menu: the menus light what the pointer moves over,
    /// and the system's mouse stands wherever it stood on the desktop.</summary>
    private static readonly Vector2 PointerOutOfTheWay = new Vector2(1f, 1f);

    /// <summary>What the opening showed, frame by frame from the run's start (fWatchOpening); a new one after the switch of
    /// game in the first step.</summary>
    private sealed class OpeningWatch
    {
        public readonly List<UWTexture.TextureTypes> Logos = new List<UWTexture.TextureTypes>();

        /// <summary>The frames each of Logos was seen in (2026-12-16: one UW2 run saw no PRES1).</summary>
        public readonly List<int> LogoFrames = new List<int>();

        public int ThemeUnderLogos = -1;

        public int TitleFrames;

        public bool Done;
    }

    private OpeningWatch mOOpening = new OpeningWatch();

    /// <summary>The logos in their order, the music under them, the title's frames - until the step 'opening' has read it.</summary>
    private IEnumerator fWatchOpening()
    {
        while (!mOOpening.Done)
        {
            OpeningWatch lOWatch = mOOpening;
            UWIntroPlayer lOPlayer = UWScene.IntroPlayer;
            UWTexture.TextureTypes? leLogo = UWSplashSequence.ShownLogo;

            if (leLogo.HasValue)
            {
                if (lOWatch.Logos.Count == 0 || lOWatch.Logos[lOWatch.Logos.Count - 1] != leLogo.Value)
                {
                    lOWatch.Logos.Add(leLogo.Value);
                    lOWatch.LogoFrames.Add(0);
                }

                lOWatch.LogoFrames[lOWatch.LogoFrames.Count - 1]++;

                if (UWAudioService.IsMusicPlaying)
                    lOWatch.ThemeUnderLogos = UWAudioService.CurrentTheme;
            }
            else if (lOPlayer != null && lOPlayer.IsPlaying && lOPlayer.Cutscene == UWSplashSequence.TitleCutscene)
            {
                lOWatch.TitleFrames++;
            }

            yield return null;
        }
    }

    /// <summary>
    /// THE OPENING TO THE MAIN MENU (T2; the smoke list's S1 and S4 by hand until then): switched on for the run, it must
    /// show the two logos in their order (PRES1, PRES2), the first game's Introduction theme under them (the second game's
    /// opening starts none itself; its menu, standing behind the opening, asks for its theme 1, which the runs saw under
    /// the logos too - told, not judged), the animated title (CS011), then the main menu with its buttons and its music,
    /// within 45 s.
    /// </summary>
    private IEnumerator fOpening()
    {
        float lfStart = Time.realtimeSinceStartup;

        while (!fMenuButtonsUp() && Time.realtimeSinceStartup - lfStart < 45f)
            yield return new WaitForSecondsRealtime(0.25f);

        float lfMenuAt = Time.realtimeSinceStartup - lfStart;

        // The menu's theme a moment to start.
        yield return new WaitForSecondsRealtime(1f);

        OpeningWatch lOWatch = mOOpening;

        lOWatch.Done = true;

        bool lbMenu = fMenuButtonsUp();
        bool lbLogos = lOWatch.Logos.Count == 2 && lOWatch.Logos[0] == UWTexture.TextureTypes.PRES1
            && lOWatch.Logos[1] == UWTexture.TextureTypes.PRES2;
        bool lbMusic = mbUw2 || lOWatch.ThemeUnderLogos == UWMusicSelector.IntroTheme;
        bool lbMenuMusic = UWAudioService.IsMusicPlaying;
        string lsText = "logos " + (lOWatch.Logos.Count > 0
                ? string.Join(", ", lOWatch.Logos.Select((peLogo, piAt) => peLogo + " (" + lOWatch.LogoFrames[piAt] + " frames)")) : "none")
            + ", music under them " + (lOWatch.ThemeUnderLogos >= 0 ? "theme " + lOWatch.ThemeUnderLogos : "none")
            + ", the title " + lOWatch.TitleFrames + " frames, "
            + (lbMenu ? "the main menu " + lfMenuAt.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s after the step began"
                : "no main menu after 45 s")
            + ", its music " + (lbMenuMusic ? "theme " + UWAudioService.CurrentTheme : "silent");

        yield return fShot("main menu");

        if (lbMenu && lbLogos && lbMusic && lOWatch.TitleFrames > 0 && lbMenuMusic)
            fOk("opening", lsText);
        else
            fFail("opening", lsText);
    }

    /// <summary>The run's save was loaded from the main menu (fMenuLoad); else the run loads it straight.</summary>
    private bool mbMenuLoaded;

    /// <summary>
    /// JOURNEY ONWARD (T2; S1 and S4 by hand until then): the main menu's button by the keys, the save list of the scratch
    /// root, its first save chosen with Enter - the save the run copied to SAVE1 - and the world up as after any load.
    /// </summary>
    private IEnumerator fMenuLoad()
    {
        string[] lsMenu = new string[1];

        yield return fAwaitMenu(lsMenu);

        if (lsMenu[0] != null)
        {
            fFail("menu load", lsMenu[0]);
            yield break;
        }

        UWPointer.ScriptedPosition = PointerOutOfTheWay;

        try
        {
            yield return null;
            yield return fMenuButton(UWMainMenu.JourneyOnwardButton);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return fShot("save list");
            yield return fPress(UnityEngine.InputSystem.Key.Home);
            yield return fPress(UnityEngine.InputSystem.Key.Enter);

            float lfUntil = Time.realtimeSinceStartup + 3f;

            while (UWGameStart.StartedFrom != UWGameStart.KindEnum.Save && Time.realtimeSinceStartup < lfUntil)
                yield return null;
        }
        finally
        {
            UWPointer.ScriptedPosition = null;
        }

        string lsWanted = Path.GetFullPath(Path.Combine(msRoot, "SAVE1"));

        if (UWGameStart.StartedFrom != UWGameStart.KindEnum.Save || string.IsNullOrEmpty(UWGameStart.SavePath)
            || !string.Equals(Path.GetFullPath(UWGameStart.SavePath).TrimEnd('\\', '/'), lsWanted.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
        {
            fFail("menu load", "Journey Onward and Enter on the first save started " + UWGameStart.StartedFrom
                + (UWGameStart.SavePath != null ? " from " + UWGameStart.SavePath : "") + ", wanted the save from " + lsWanted);
            yield break;
        }

        mbMenuLoaded = true;
        fOk("menu load", "Journey Onward, the first save of the list, " + lsWanted);

        yield return fAwaitWorld("load");
    }

    /// <summary>
    /// THE INTRODUCTION FROM THE MAIN MENU (T2; S2 by hand until then): the button by the keys; the first sequence must play
    /// for three seconds, Escape ends it as a player ends it - in the second game the introduction's second part follows
    /// (MAINMENU.C:211-212), watched and ended the same way -, and the menu's buttons stand again.
    /// </summary>
    private IEnumerator fIntroduction()
    {
        string[] lsMenu = new string[1];

        yield return fAwaitMenu(lsMenu);

        if (lsMenu[0] != null)
        {
            fFail("introduction", lsMenu[0]);
            yield break;
        }

        UWIntroPlayer lOPlayer = UWScene.IntroPlayer;
        List<int> liSeen = new List<int>();
        string lsProblem = null;

        UWPointer.ScriptedPosition = PointerOutOfTheWay;

        try
        {
            yield return null;
            yield return fMenuButton(UWMainMenu.IntroductionButton);

            foreach (int liWanted in mbUw2 ? new[] { 0, 1 } : new[] { 0 })
            {
                float lfUntil = Time.realtimeSinceStartup + 5f;

                while ((lOPlayer == null || !lOPlayer.IsPlaying || lOPlayer.Cutscene != liWanted) && Time.realtimeSinceStartup < lfUntil)
                {
                    yield return null;
                    lOPlayer = UWScene.IntroPlayer;
                }

                if (lOPlayer == null || !lOPlayer.IsPlaying || lOPlayer.Cutscene != liWanted)
                {
                    lsProblem = "sequence " + liWanted + " did not start";
                    break;
                }

                liSeen.Add(liWanted);
                yield return new WaitForSecondsRealtime(3f);

                if (!lOPlayer.IsPlaying || lOPlayer.Cutscene != liWanted)
                {
                    lsProblem = "sequence " + liWanted + " ended within three seconds";
                    break;
                }

                if (liWanted == 0)
                    yield return fShot("introduction");

                // Escape as a player cancels; the second game's player ends where its script lets it, so a press a second.
                lfUntil = Time.realtimeSinceStartup + 8f;

                while (lOPlayer.IsPlaying && lOPlayer.Cutscene == liWanted && Time.realtimeSinceStartup < lfUntil)
                {
                    yield return fPress(UnityEngine.InputSystem.Key.Escape);
                    yield return new WaitForSecondsRealtime(1f);
                }

                if (lOPlayer.IsPlaying && lOPlayer.Cutscene == liWanted)
                {
                    lsProblem = "Escape did not end sequence " + liWanted;
                    break;
                }
            }

            float lfMenuUntil = Time.realtimeSinceStartup + 10f;

            while (lsProblem == null && !fMenuButtonsUp() && Time.realtimeSinceStartup < lfMenuUntil)
                yield return null;
        }
        finally
        {
            UWPointer.ScriptedPosition = null;
        }

        string lsText = "sequence(s) " + (liSeen.Count > 0 ? string.Join(", ", liSeen) : "none") + " played three seconds each, ended by Escape";

        if (lsProblem == null && !fMenuButtonsUp())
            lsProblem = "the menu's buttons did not come back";

        if (lsProblem == null)
            fOk("introduction", lsText + ", the menu back");
        else
            fFail("introduction", lsText + "; " + lsProblem);
    }

    /// <summary>The name the run gives its new character.</summary>
    private const string NewCharacterName = "Smoke";

    private static bool fCreationOpen() => UWCharacterCreationScreenBase.IsAnyOpen;

    private static bool fTypingName() => UWCharacterCreationScreenBase.IsTypingName;

    /// <summary>
    /// A NEW CHARACTER TO THE ENTRY (T2; S2 by hand until then): Create Character by the keys, every question answered
    /// with its first answer (Home, Enter - "Keep this character?" too, whose first answer is yes), the name typed through
    /// the text events, and the world must come up with that name. The first game starts at once, without a sequence
    /// (per user, 2026-09-14); the step fails on one there.
    /// </summary>
    private IEnumerator fNewCharacter()
    {
        string[] lsMenu = new string[1];

        yield return fAwaitMenu(lsMenu);

        if (lsMenu[0] != null)
        {
            fFail("new character", lsMenu[0]);
            yield break;
        }

        int liAnswers = 0;
        bool lbNamed = false;
        bool lbOpened = false;

        UWPointer.ScriptedPosition = PointerOutOfTheWay;

        try
        {
            yield return null;
            yield return fMenuButton(UWMainMenu.CreateCharacterButton);

            float lfUntil = Time.realtimeSinceStartup + 3f;

            while (!fCreationOpen() && Time.realtimeSinceStartup < lfUntil)
                yield return null;

            lbOpened = fCreationOpen();

            if (lbOpened)
                yield return fShot("creation");

            lfUntil = Time.realtimeSinceStartup + 40f;

            while (lbOpened && UWGameStart.StartedFrom != UWGameStart.KindEnum.NewCharacter && Time.realtimeSinceStartup < lfUntil)
            {
                if (fTypingName())
                {
                    if (!lbNamed)
                    {
                        yield return fType(NewCharacterName);
                        lbNamed = true;
                    }

                    yield return fPress(UnityEngine.InputSystem.Key.Enter);
                }
                else if (fCreationOpen())
                {
                    yield return fPress(UnityEngine.InputSystem.Key.Home);
                    yield return fPress(UnityEngine.InputSystem.Key.Enter);
                    liAnswers++;
                }

                yield return null;
            }
        }
        finally
        {
            UWPointer.ScriptedPosition = null;
        }

        if (!lbOpened)
        {
            fFail("new character", "Create Character did not open the creation");
            yield break;
        }

        if (UWGameStart.StartedFrom != UWGameStart.KindEnum.NewCharacter)
        {
            fFail("new character", liAnswers + " answers" + (lbNamed ? ", the name typed" : ", no name asked") + ", but no game started in 40 s");
            yield break;
        }

        yield return fAwaitWorld("new character");

        if (!fWorldReady())
            yield break;

        // The first game's world comes without a sequence; watched for two seconds.
        int liSequenceFrames = 0;
        float lfWatch = Time.realtimeSinceStartup + 2f;

        while (Time.realtimeSinceStartup < lfWatch)
        {
            if (UWScene.IntroPlayer != null && UWScene.IntroPlayer.IsPlaying)
                liSequenceFrames++;

            yield return null;
        }

        UWPlayerFile lOFile = UWGameSession.Current.PlayerState.Record.File;
        string lsName = lOFile != null ? lOFile.Name : null;
        UWPlayerVitals lOVitals = fVitalsOfPlayer();
        UWTilePos lOAt = fPlayerTile();
        string lsText = liAnswers + " answers, the name typed, the world of \"" + lsName + "\" on level "
            + (UWScene.LevelLoader.CurrentLevelIndex + 1) + ", tile " + lOAt.X + "/" + lOAt.Y + ", hit points "
            + (lOVitals != null ? lOVitals.CurrentHP + " of " + lOVitals.MaxHP : "?")
            + (liSequenceFrames > 0 ? ", a sequence played " + liSequenceFrames + " frames" : ", no sequence");

        yield return fShot("new character");

        if (lsName == NewCharacterName && lbNamed && lOVitals != null && lOVitals.CurrentHP > 0 && (mbUw2 || liSequenceFrames == 0))
            fOk("new character", lsText);
        else
            fFail("new character", lsText);
    }

    private IEnumerator fLeave()
    {
        // The death step may have ended the game already (the first game without a silver tree).
        if (!UWMainMenu.IsOpen)
            UWGameStart.LeaveToMainMenu();

        float lfUntil = Time.realtimeSinceStartup + 15f;

        yield return new WaitForSecondsRealtime(1f);

        while (!UWMainMenu.IsOpen && Time.realtimeSinceStartup < lfUntil)
            yield return new WaitForSecondsRealtime(0.25f);

        bool lbWorldGone = UWScene.LevelLoader != null && !UWGameRun.IsWorldRunning;
        int liCreatures = UWCritter.Active.Count;

        if (UWMainMenu.IsOpen && lbWorldGone && liCreatures == 0)
            fOk("leave", "the main menu with no world behind it");
        else
            fFail("leave", "menu open " + UWMainMenu.IsOpen + ", world gone " + lbWorldGone + ", creatures still active " + liCreatures);

        yield return fShot("menu");
        fSwitchLine();
        yield return fMenuAsks();

        yield return fSwitchBothWays();
    }

    /// <summary>
    /// THE SWITCH BOTH WAYS (per user, 2026-12-05: to the first game took longer than to the second, the second showed the
    /// system arrow over the black, the first put the pointer in the middle): UWGameSwitch.Switch as the corner's click
    /// does, to the other game and back, each timed until its menu stands. Fails when a menu does not come, when the
    /// system pointer shows over the loading cover, when the pointer is captured on the way, or when it moves.
    /// The opening is switched on for the step (and back after it): a switch must not play it (per user, 2026-12-05,
    /// "Beim Wechsel Intros überspringen"), which the step fails on as well.
    /// </summary>
    private IEnumerator fSwitchBothWays()
    {
        IUWGameProfile lOHere = UnderworldRevisited.UWSettings.Game;
        IUWGameProfile lOOther = null;

        foreach (IUWGameProfile lOGame in UWGameSwitch.Offered())
        {
            if (lOGame != lOHere)
                lOOther = lOGame;
        }

        if (lOOther == null)
        {
            fSkip("switch both ways", "the installation holds one game only");
            yield break;
        }

        StringBuilder lOText = new StringBuilder();
        string lsProblem = null;
        bool lbOpeningWas = UWUserSettings.ShowOpeningSequence;

        UWUserSettings.ShowOpeningSequence = true;

        foreach (IUWGameProfile lOTarget in new[] { lOOther, lOHere })
        {
            Vector2 lOBefore = UWPointer.Position;
            float lfStart = Time.realtimeSinceStartup;
            int liArrowFrames = 0;
            int liLockedFrames = 0;
            int liOpeningFrames = 0;

            UWGameSwitch.Switch(lOTarget);
            yield return null;

            while ((UnderworldRevisited.UWSettings.Game != lOTarget || !UWMainMenu.IsOpen || UWScreenUi.IsLoadingCoverShown)
                && Time.realtimeSinceStartup - lfStart < 15f)
            {
                if (Cursor.visible && UWScreenUi.IsLoadingCoverShown)
                    liArrowFrames++;

                if (Cursor.lockState == CursorLockMode.Locked)
                    liLockedFrames++;

                if (UWScene.IntroPlayer != null && UWScene.IntroPlayer.IsPlaying)
                    liOpeningFrames++;

                yield return null;
            }

            int liMs = Mathf.RoundToInt((Time.realtimeSinceStartup - lfStart) * 1000f);
            float lfMoved = (UWPointer.Position - lOBefore).magnitude;
            string lsName = lOTarget == UWGameProfiles.Uw1 ? "to UW1" : "to UW2";

            lOText.Append((lOText.Length > 0 ? "; " : string.Empty) + lsName + " " + liMs + " ms, the arrow over the black in "
                + liArrowFrames + " frames, captured in " + liLockedFrames + ", the pointer moved " + lfMoved.ToString("0") + " px, the opening in "
                + liOpeningFrames + " frames");

            if (UnderworldRevisited.UWSettings.Game != lOTarget || UWScreenUi.IsLoadingCoverShown)
                lsProblem = lsProblem ?? lsName + ": no menu after 15 s";
            else if (liOpeningFrames > 0)
                lsProblem = lsProblem ?? lsName + ": the opening played";
            else if (liArrowFrames > 0 || liLockedFrames > 0 || lfMoved > 1f)
                lsProblem = lsProblem ?? lsName + ": the pointer";
        }

        UWUserSettings.ShowOpeningSequence = lbOpeningWas;
        UWUserSettings.Save();

        if (lsProblem == null)
            fOk("switch both ways", lOText.ToString());
        else
            fFail("switch both ways", lsProblem + " - " + lOText);
    }

    /// <summary>
    /// THE MAIN MENU LOOKS FOR NO SAVE WHILE IT STANDS (2026-12-05, file accesses reviewed per user: the second game's menu
    /// worked out the save folder and checked the slots several times a frame): sixty frames of the menu, no ask of the save
    /// folder.
    /// </summary>
    private IEnumerator fMenuAsks()
    {
        int liBefore = UnderworldRevisited.UWSettings.SavegameRootAsks;
        int liLookupsBefore = UWGameSwitch.Lookups;
        int liFrames = 0;

        for (; liFrames < 60 && UWMainMenu.IsOpen; liFrames++)
            yield return null;

        // The games offered are asked again as a menu shown or a scene started asks: from the settings, not the disk.
        UWGameSwitch.Offered();

        int liAsks = UnderworldRevisited.UWSettings.SavegameRootAsks - liBefore;
        int liLookups = UWGameSwitch.Lookups - liLookupsBefore;
        string lsText = liFrames + " frames of the menu, the save folder worked out " + liAsks + " times, the games offered looked up "
            + liLookups + " times (" + UWGameSwitch.Lookups + " in the run)";

        if (liFrames < 60)
            fFail("menu asks", "the menu did not stay: " + lsText);
        else if (liAsks != 0 || liLookups != 0)
            fFail("menu asks", lsText);
        else
            fOk("menu asks", lsText);
    }

    /// <summary>
    /// THE OTHER GAME ON THE MAIN MENU (per user, 2026-12-05): the bottom left corner names the other game where the
    /// installation holds it, as the other game's title picture read from its image (the text "> Ultima Underworld II"
    /// stands in only where it cannot be read, a failure here); skipped where it holds one game only.
    /// </summary>
    private void fSwitchLine()
    {
        IUWGameProfile lOOther = null;

        foreach (IUWGameProfile lOGame in UWGameSwitch.Offered())
        {
            if (lOGame != UnderworldRevisited.UWSettings.Game)
                lOOther = lOGame;
        }

        string lsWanted = lOOther == null ? null : mbUw2 ? "title picture of Ultima Underworld" : "title picture of Ultima Underworld II";

        if (lOOther == null)
            fSkip("switch line", "the installation holds one game only");
        else if (UWMainMenu.SwitchLine == lsWanted)
            fOk("switch line", "the main menu offers \"" + UWMainMenu.SwitchLine + "\"");
        else
            fFail("switch line", "wanted \"" + lsWanted + "\", shown \"" + (UWMainMenu.SwitchLine ?? "nothing") + "\"");
    }

    /// <summary>
    /// A save folder's files into another folder, for the smoke run and the session trace (UWSessionTraceRun). THE NAMES
    /// WITH A TILDE FIRST (fewer hand tests T3, 2026-12-16): the fixed smoke save of the first game holds old files named
    /// like short names (UWR~1.JSO beside UWR.json). Copied in the folder's order onto a drive with short names on, the
    /// new UWR.json got the short name UWR~1.JSO and the next copy wrote the old file over it - every run loaded the
    /// help's file of 2026-11-27, without its action bar. A name with a tilde copied first is taken as it is, and the
    /// long names after it get short names still free.
    /// </summary>
    internal static void CopySaveFolder(string psFrom, string psTo)
    {
        Directory.CreateDirectory(psTo);

        string[] lsFiles = Directory.GetFiles(psFrom);

        foreach (bool lbTilde in new[] { true, false })
        {
            foreach (string lsFile in lsFiles)
            {
                string lsName = Path.GetFileName(lsFile);

                if (lsName.IndexOf('~') >= 0 == lbTilde)
                    File.Copy(lsFile, Path.Combine(psTo, lsName), true);
            }
        }
    }
}
