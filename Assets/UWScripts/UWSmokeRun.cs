using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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

    private float mfStartedAt;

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
        Application.logMessageReceived += fOnLog;
        mfStartedAt = Time.realtimeSinceStartup;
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
            UWGameClock.ReleaseAll();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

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

        fCopyFolder(msSource, Path.Combine(msRoot, "SAVE1"));

        // 3. LOAD it.
        yield return fLoad(Path.Combine(msRoot, "SAVE1"), 1, "load");

        if (!fWorldReady())
            yield break;

        int liStartLevel = UWScene.LevelLoader.CurrentLevelIndex;
        UWTilePos lOStart = fPlayerTile();

        fOk("start", "level " + (liStartLevel + 1) + ", tile " + lOStart.X + "/" + lOStart.Y);
        fActors("actors after the load");

        yield return fWalk();
        yield return fCast();
        fPick();
        fThrowAim();
        yield return fFight();
        fActors("actors after the fight");
        yield return fWear();
        yield return fFlight();
        yield return fCreate();
        yield return fTakeAndPutDown();
        yield return fTalk();
        yield return fInterface();
        yield return fDoor();
        yield return fLevelChange(liStartLevel, lOStart);
        fActors("actors after the level change");
        yield return fSaveAndLoad();
        fActors("actors after save and load");
        yield return fLeave();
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
                && UWVitalsUw2.Current != null && UWSleepUw2.Current != null;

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

        int[] liCommands = { UWEasyMovement.CommandStepForward, UWEasyMovement.CommandStepForward, UWEasyMovement.CommandTurnRight,
            UWEasyMovement.CommandStepForward, UWEasyMovement.CommandTurnRight, UWEasyMovement.CommandTurnRight,
            UWEasyMovement.CommandStepForward, UWEasyMovement.CommandStepForward, UWEasyMovement.CommandTurnLeft,
            UWEasyMovement.CommandStepForward };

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
    }

    private IEnumerator fCast()
    {
        bool lbCast;

        if (mbUw2)
            lbCast = UWGameScreenUw2.Current != null && UWGameScreenUw2.Current.CastSpellFromObject(0);
        else
            lbCast = UWScene.GameUi != null && UWScene.GameUi.Runes.CastSpellFromObject(0, true);

        yield return new WaitForSecondsRealtime(1f);

        if (lbCast)
            fOk("cast", "the spell list's first spell");
        else
            fFail("cast", "the spell list's first spell was refused");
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
            int liPart = fAimFromTheMiddle(lOCamera.transform, out _);

            liLowest = Mathf.Min(liLowest, liLook);
            liHighest = Mathf.Max(liHighest, liLook);
            lsSeen += (lsSeen.Length > 0 ? " " : "") + liLook + ":" + liPart;

            if (liPart != Mathf.Clamp(liLook / 0x300, -16, 15))
            {
                liOff++;
                lsOff += (lsOff.Length > 0 ? ", " : "") + "at " + liLook + " part " + liPart + " for " + (liLook / 0x300);
            }
        }

        // The aim's heading at the eight eighths, the body turned and turned back within the frame.
        Transform lOBody = lOLook.transform;
        Quaternion lOFacing = lOBody.rotation;
        int liShort = 0;
        string lsHeadings = "";

        for (int liEighth = 0; liEighth < 8; liEighth++)
        {
            lOBody.rotation = Quaternion.Euler(0f, liEighth * 45f, 0f);
            fAimFromTheMiddle(lOCamera.transform, out int liHeading);

            // The middle of the view aims one 256th to the right (1 + (X - 86) * 5 / 13).
            int liFacing = (liHeading - 1) & 0xFF;

            lsHeadings += (lsHeadings.Length > 0 ? " " : "") + liFacing;

            if (liFacing != liEighth * 32)
                liShort++;
        }

        lOBody.rotation = lOFacing;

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
    private int fAimFromTheMiddle(Transform pOCamera, out int piHeading)
    {
        int liPitch;

        if (mbUw2)
            UWPlayerThrow.GetMissileAimUw2(UWClassicLayoutUw2.MissileAim.CentreX, UWClassicLayoutUw2.MissileAim.CentreY, pOCamera, out piHeading, out liPitch);
        else
            UWPlayerThrow.GetMissileAim(0x56, 0x38, pOCamera, out piHeading, out liPitch);

        return liPitch;
    }

    private IEnumerator fFight()
    {
        UWCritter lOTarget = fNearestCreature(c => !c.IsDead);

        if (lOTarget == null)
        {
            fSkip("fight", "no living creature on this level");
            yield break;
        }

        UWPlayerVitals lOVitals = UWScene.World != null ? UWScene.World.Avatar.Vitals : null;
        int liExperienceBefore = lOVitals != null ? lOVitals.Experience : 0;
        string lsName = lOTarget.Record != null && lOTarget.Record.Npc != null ? "id 0x" + lOTarget.Record.Npc.ID.ToString("X") : "?";

        for (int liBlow = 0; liBlow < 8 && !lOTarget.IsDead; liBlow++)
        {
            UWScene.World.Damage(lOTarget.DamageTarget, UWBlow.PlayerBlow(60));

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
        UWMissiles lOMissiles = lOLoader != null ? UWMissiles.Ensure(lOLoader) : null;

        if (lOMovement == null || !lOMovement.UsesMotionCore || lOMissiles == null || UWMotionHost.Instance == null)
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
        UWProjectileFlight lOFlight = lOMissiles.LaunchFromSpot(Arrow, liX8 >> 3, liY8 >> 3, liX8 & 7, liY8 & 7, lOMotion.FeetZPos + 8,
            liHeading, 0, liSpeed, 0, UWDamageTypes.Physical, -1);

        if (lOFlight == null)
        {
            fFail("flight", "the arrow was not launched (no picture or no room)");
            yield break;
        }

        int liIndex = lOFlight.Record.Index;
        bool lbListed = UWMotionHost.Instance.FlightAt(liIndex) != null;
        float lfStarted = Time.realtimeSinceStartup;

        while (UWMotionHost.Instance.FlightAt(liIndex) != null && Time.realtimeSinceStartup - lfStarted < 10f)
            yield return new WaitForSecondsRealtime(0.1f);

        float lfSeconds = Time.realtimeSinceStartup - lfStarted;

        if (!lbListed)
            fFail("flight", "the arrow was launched but is not on the flights' list");
        else if (UWMotionHost.Instance.FlightAt(liIndex) != null)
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
        UWMotionHost lOHost = lOLoader != null ? UWMotionHost.Ensure(lOLoader) : null;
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
            UWInventoryModel lOInventory = UWGameScreenUw2.Current != null ? UWGameScreenUw2.Current.Inventory : null;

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

                UWScene.LevelLoader.Uw2Teleport(new UWTeleportUw2.Target { Level = 0, TileX = lOAt.X, TileY = lOAt.Y });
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

        Interaction lOInteraction = UWScene.Interaction;
        UWInventory lOPack = UWScene.Inventory;

        if (!UWWorldPickup.Take(lOInteraction, lOThing, UWWorldPickup.WholeStack, UWWorldPickup.Destination.Pointer, true))
        {
            fFail("take", lsName + " was not taken");
            yield break;
        }

        yield return new WaitForSecondsRealtime(0.3f);

        bool lbDropped = lOPack.CursorItem != null
            && UWPlayerThrow.TryDropOrThrowAtView(86, 0, Camera.main.transform, lOPack, UWScene.LevelLoader, lOInteraction);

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

    private IEnumerator fTalk()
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

        lOScreen.TalkTo(lOEntity);

        yield return new WaitForSecondsRealtime(1f);

        UWConversationScreenUw2 lOConversation = UWConversationScreenUw2.Current;

        if (!UWConversationScreenUw2.IsOpen || lOConversation == null)
        {
            fSkip("talk", "whoami " + liWhoami + " did not answer (hostile or busy)");
            yield break;
        }

        yield return fShot("talk");

        UWConversationSession lOSession = lOConversation.View != null ? lOConversation.View.Session : null;
        string lsAnswer = "no answers";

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
        yield return fCount();
        yield return fMap();
        yield return fOptions();
        yield return fSaveName();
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

    /// <summary>A yes/no question holds the clock (wyorn) and lets it go after the answer.</summary>
    private IEnumerator fYesNoHold()
    {
        bool? lbAnswer = null;
        string lsHold;

        if (mbUw2)
        {
            UWGameScreenUw2 lOScreen = UWGameScreenUw2.Current;

            if (lOScreen == null || !lOScreen.AskYesNo("Smoke run?", b => lbAnswer = b))
            {
                fFail("yes/no", "the question was refused");
                yield break;
            }

            lsHold = UWGameScreenUw2.YesNoHoldName;
        }
        else
        {
            if (UWScene.Interaction == null)
            {
                fFail("yes/no", "no interaction");
                yield break;
            }

            UWScene.Interaction.AskYesNo("Smoke run?", b => lbAnswer = b);
            lsHold = UWGameClock.PromptHold;
        }

        for (int liFrame = 0; liFrame < 3; liFrame++)
            yield return null;

        bool lbHeld = UWGameClock.IsHeldBy(lsHold);
        bool lbInputHeld = !mbUw2 || (UWControlScheme.Shared != null && UWControlScheme.Shared.IsInputHeld);

        if (mbUw2)
            UWGameScreenUw2.Current.ModernAnswerYesNo(false);
        else
            UWScene.Interaction.AnswerYesNo(false);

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
        long llBefore = mbUw2 ? UWGameScreenUw2.ScrollSaid : UWScene.Interaction.ActiveStringsSaid;

        if (mbUw2)
            UWWorldViewUw2.Current.LookAtThing(lOThing);
        else
            UWScene.Interaction.LookAtTarget(lOThing, null);

        yield return new WaitForSecondsRealtime(0.5f);

        if (mbUw2 ? UWGameScreenUw2.IsAskingYesNo : UWScene.Interaction.IsAskingYesNo)
        {
            if (mbUw2)
                UWGameScreenUw2.Current.ModernAnswerYesNo(false);
            else
                UWScene.Interaction.AnswerYesNo(false);

            yield return new WaitForSecondsRealtime(0.3f);
        }

        long llAfter = mbUw2 ? UWGameScreenUw2.ScrollSaid : UWScene.Interaction.ActiveStringsSaid;

        if (llAfter <= llBefore)
            fFail("look", lsName + ": nothing was said");
        else if (fClockFree("look"))
            fOk("look", lsName + ", " + (llAfter - llBefore) + " line(s) said");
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

            if (lOScreen != null && lOScreen.Inventory != null)
            {
                foreach (UWObject lOItem in lOScreen.Inventory.EnumerateAll())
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

            lsHold = UWCountAskUw2.HoldNameForSmoke;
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

            string lsRefused = UWScene.ItemDrag != null ? UWScene.ItemDrag.WorldDragRefusal() : "no item drag";

            if (UWScene.ItemDrag == null || !UWScene.ItemDrag.TryBeginWorldDrag(lOStackThing) || !UWScene.ItemDrag.IsAskingCount)
            {
                fFail("count", lsWhat + ": the prompt did not come (" + (lsRefused ?? "the drag began without asking") + ")");
                yield break;
            }

            lsHold = UWGameClock.PromptHold;
        }

        for (int liFrame = 0; liFrame < 3; liFrame++)
            yield return null;

        bool lbHeld = UWGameClock.IsHeldBy(lsHold);
        bool lbInputHeld = !mbUw2 || (UWControlScheme.Shared != null && UWControlScheme.Shared.IsInputHeld);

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
            fOk("count", lsWhat + ", held the clock" + (mbUw2 ? " and the input" : "") + ", one taken" + (mbUw2 ? "" : " into the pack"));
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
            lOLoader.Uw2Teleport(new UWTeleportUw2.Target { Level = 0, TileX = lOStand.X, TileY = lOStand.Y });
        else
            lOLoader.TravelTo(lOLoader.CurrentLevelIndex, lOStand.X, lOStand.Y);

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
        yield return new WaitForSecondsRealtime(2.5f);

        bool lbShut = lOTarget.IsClosed && !lOTarget.IsMoving;
        string lsSaidShut = fSaidCount() > llSaidBefore ? fLastSaid() : "nothing said";
        string lsStepBack = "";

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
                    lOLoader.Uw2Teleport(new UWTeleportUw2.Target { Level = 0, TileX = lOBack.X, TileY = lOBack.Y });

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
        else if (!lbShut)
            fFail("door", lsWhere + ": opened, but did not shut again (moving " + lOTarget.IsMoving + ", heading closed "
                + lOTarget.IsHeadingClosed + "; \"" + lsSaidShut + "\")" + lsStepBack);
        else if (fClockFree("door"))
            fOk("door", lsWhere + " opened and shut" + lsStepBack);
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
        return mbUw2 ? UWGameScreenUw2.ScrollSaid : UWScene.Interaction.ActiveStringsSaid;
    }

    private string fLastSaid()
    {
        IReadOnlyList<string> lOLines = mbUw2 ? UWGameScreenUw2.SaidLines : UWScene.Interaction.ActiveStrings;

        return lOLines != null && lOLines.Count > 0 ? lOLines[lOLines.Count - 1] : "";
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
            fFail("modern", "no easy turn was taken");

        yield return fSavePage();
        yield return fGameWindow();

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

        fTravel(liNext, 32, 32);
        yield return new WaitForSecondsRealtime(2f);

        int liThere = lOLoader.CurrentLevelIndex;

        fTravel(piStartLevel, pOStart.X, pOStart.Y);
        yield return new WaitForSecondsRealtime(2f);

        if (liThere == liNext && lOLoader.CurrentLevelIndex == piStartLevel)
            fOk("level change", "to level " + (liNext + 1) + " and back to " + (piStartLevel + 1));
        else
            fFail("level change", "wanted " + (liNext + 1) + " and back to " + (piStartLevel + 1) + ", was on " + (liThere + 1)
                + " and then " + (lOLoader.CurrentLevelIndex + 1));

        fCheckWear("wear after the level change");
    }

    private void fTravel(int piLevel, int piTileX, int piTileY)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (mbUw2)
            lOLoader.Uw2Teleport(new UWTeleportUw2.Target { Level = piLevel + 1, TileX = piTileX, TileY = piTileY });
        else
            lOLoader.TravelTo(piLevel, piTileX, piTileY);
    }

    private IEnumerator fSaveAndLoad()
    {
        string lsSlot = Path.Combine(msRoot, "SAVE2");
        int liLevel = UWScene.LevelLoader.CurrentLevelIndex;
        UWTilePos lOTile = fPlayerTile();

        Directory.CreateDirectory(lsSlot);

        string lsError = mbUw2 ? UWWorldViewUw2.SaveTo(lsSlot, "smoke") : UWSavegameWriter.SaveTo(lsSlot, "smoke");

        if (lsError != null)
        {
            fFail("save", lsError);
            yield break;
        }

        fOk("save", "into the scratch slot at level " + (liLevel + 1) + ", tile " + lOTile.X + "/" + lOTile.Y);

        yield return fLoad(lsSlot, 2, "load the save");

        if (!fWorldReady())
            yield break;

        int liLoadedLevel = UWScene.LevelLoader.CurrentLevelIndex;
        UWTilePos lOLoaded = fPlayerTile();

        if (liLoadedLevel == liLevel && Math.Abs(lOLoaded.X - lOTile.X) <= 1 && Math.Abs(lOLoaded.Y - lOTile.Y) <= 1)
            fOk("save and load", "back at level " + (liLoadedLevel + 1) + ", tile " + lOLoaded.X + "/" + lOLoaded.Y);
        else
            fFail("save and load", "saved at level " + (liLevel + 1) + " " + lOTile.X + "/" + lOTile.Y + ", loaded at level "
                + (liLoadedLevel + 1) + " " + lOLoaded.X + "/" + lOLoaded.Y);

        fCheckWear("wear after save and load");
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

        UWScene.World.Damage(UWWorld.TargetOf(lOBody), UWBlow.PlayerBlow(2 << lOBody.QualityClass));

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
    private IEnumerator fLeave()
    {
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

    private static void fCopyFolder(string psFrom, string psTo)
    {
        Directory.CreateDirectory(psTo);

        foreach (string lsFile in Directory.GetFiles(psFrom))
            File.Copy(lsFile, Path.Combine(psTo, Path.GetFileName(lsFile)), true);
    }
}
