using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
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
/// seconds there, the way back, a save into the scratch slot, and the rest standing. Every second a line: the clocks, the
/// generator's rolls, the player's level, place, heading and vitals, the creatures (each one's record: id, place, height,
/// heading, hit points, goal, target, attitude), the experience and the player's record (since 2026-12-07, a candidate of E4b-6),
/// and a hash of all of it; after the save the hash of its PLAYER.DAT and
/// LEV.ARK. The same build gives the same trace (Tools/Smoke/RunTrace.ps1 -Twice checks it); a change of the order or of a
/// rule shows from the first second it moves a roll or a place.
///
/// It writes the trace (default: trace-&lt;game&gt;.txt in the user data folder) and quits; the settings are not written.
/// </summary>
public sealed class UWSessionTraceRun : MonoBehaviour
{
    private const string Switch = "-trace";

    private const string SaveSwitch = "-smoke-save";

    private const string ReportSwitch = "-trace-report";

    /// <summary>The real time of every frame of the run.</summary>
    public const float FrameSeconds = 1f / 60f;

    private const int FramesPerSecond = 60;

    private const int Seconds = 60;

    private const int Seed = 0x5EED;

    /// <summary>Frames the world may take to come up.</summary>
    private const int ReadyFrameLimit = 6000;

    /// <summary>Frames after the world stands before the trace begins (the loader's last steps, the music).</summary>
    private const int SettleFrames = 60;

    private static bool msStarted;

    private bool mbUw2;

    private string msSource;

    private string msReport;

    private string msRoot;

    private readonly List<string> mOLines = new List<string>();

    private readonly List<string> mOErrors = new List<string>();

    /// <summary>Every second's whole state as hashed, written beside the trace (.detail) to find where two runs part.</summary>
    private readonly List<string> mODetail = new List<string>();

    private readonly TraceInput mOInput = new TraceInput();

    /// <summary>The script's input: walk at a run, turn, one jump.</summary>
    private sealed class TraceInput : IUWMovementInput
    {
        public bool Walk;

        public int Turn;

        public bool Jump;

        public bool ReadEasyMovement()
        {
            return false;
        }

        public void BuildCommand(UWPlayerMotion pOMotion, bool pbEasyHeld, UWMotionStepper pOStepper)
        {
            if (Jump)
            {
                pOStepper.PressJump(UWPlayerMotion.Command.Jump);
                Jump = false;
            }

            if (Walk)
            {
                pOMotion.MotionCommand = UWPlayerMotion.Command.Walk;
                pOMotion.Walk = UWPlayerMotion.WalkRun;
            }

            pOMotion.TurnInput = Turn;
        }

        public void EndWalk()
        {
        }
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

        GameObject lOHost = new GameObject("UWSessionTraceRun");
        DontDestroyOnLoad(lOHost);

        UWSessionTraceRun lORun = lOHost.AddComponent<UWSessionTraceRun>();

        lORun.mbUw2 = string.Equals(lsGame, "uw2", StringComparison.OrdinalIgnoreCase);
        lORun.msSource = fArgument(lsArgs, SaveSwitch);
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
                mOLines.Add("STOPPED by " + lOError.GetType().Name + ": " + lOError.Message);
                lbMore = false;
            }

            if (!lbMore)
                break;

            yield return lOSteps.Current;
        }

        UWPlayerMovement.ScriptedInput = null;
        fWriteAndQuit();
    }

    private IEnumerator fSteps()
    {
        yield return fFrames(30);

        if (UnderworldRevisited.UWSettings.Game == null || (UnderworldRevisited.UWSettings.Game.Game == UWGame.Uw2) != mbUw2)
        {
            UWUserSettings.Game = mbUw2 ? "Uw2" : string.Empty;
            UWGameClock.ReleaseAll();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

            yield return fFrames(90);
        }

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

        fCopyFolder(msSource, Path.Combine(msRoot, "SAVE1"));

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

        UWGameSession lOSession = UWGameSession.Current;
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWPlayerMotion lOStartMotion = lOSession.PlayerState.Motion;
        int liStartLevel = lOLoader.CurrentLevelIndex;
        int liStartX = lOStartMotion != null ? lOStartMotion.TileX : 32;
        int liStartY = lOStartMotion != null ? lOStartMotion.TileY : 32;
        int liLevels = mbUw2 ? UWLevArkFile.Uw2LevelCount : UWLevArkFile.Uw1.LevelCount;
        int liNext = liStartLevel + 1 < liLevels && (mbUw2 || liStartLevel + 1 < 8) ? liStartLevel + 1 : liStartLevel - 1;

        mOLines.Add("world up after " + liWaited + " frames; start level " + (liStartLevel + 1) + " tile " + liStartX + "/" + liStartY
            + "; seed " + Seed.ToString("X") + ", " + FramesPerSecond + " frames a second, Original motion of 16 ticks");

        UWGameClock.ReleaseAll();
        UWPlayerMovement.ScriptedInput = mOInput;

        for (int liFrame = 0; liFrame < Seconds * FramesPerSecond; liFrame++)
        {
            fScript(liFrame, liNext, liStartLevel, liStartX, liStartY);

            yield return null;

            if ((liFrame + 1) % FramesPerSecond == 0)
                mOLines.Add(fSecond((liFrame + 1) / FramesPerSecond));
        }
    }

    /// <summary>What the script does before frame piFrame (counted from the trace's start).</summary>
    private void fScript(int piFrame, int piNext, int piStartLevel, int piStartX, int piStartY)
    {
        mOInput.Walk = false;
        mOInput.Turn = 0;

        if (piFrame >= 600 && piFrame < 1500)
        {
            int liInSegment = (piFrame - 600) % 150;

            mOInput.Walk = liInSegment < 120;
            mOInput.Turn = liInSegment >= 120 ? UWPlayerMotion.TurnInputStep : 0;

            if (piFrame == 900)
                mOInput.Jump = true;
        }
        else if (piFrame >= 1500 && piFrame < 1800 && (piFrame - 1500) % 30 == 0)
        {
            UWPlayerMovement lOMovement = UWScene.Player != null ? UWScene.Player.GetComponent<UWPlayerMovement>() : null;
            int liCommand = ((piFrame - 1500) / 30) % 3 == 2 ? UWEasyMovement.CommandTurnRight : UWEasyMovement.CommandStepForward;

            if (lOMovement != null)
                lOMovement.TryEasyMovement(liCommand);
        }
        else if (piFrame == 1800)
        {
            UWTilePos lOThere = fOpenTileNearMiddle(piNext);

            mOLines.Add("travel to level " + (piNext + 1) + " tile " + lOThere.X + "/" + lOThere.Y);
            fTravel(piNext, lOThere.X, lOThere.Y);
        }
        else if (piFrame == 2400)
        {
            mOLines.Add("travel back to level " + (piStartLevel + 1) + " tile " + piStartX + "/" + piStartY);
            fTravel(piStartLevel, piStartX, piStartY);
        }
        else if (piFrame == 3000)
        {
            mOLines.Add(fSave());
        }
    }

    /// <summary>The open tile nearest the level's middle whose eight neighbours are open too and none of the nine carries water
    /// or lava (a closed place would kill the player on arrival, lava a few seconds later, and a death's flow runs on real
    /// time).</summary>
    private static UWTilePos fOpenTileNearMiddle(int piLevel)
    {
        List<UWLevel> lOLevels = UWGameSession.Current.World.Levels;
        UWLevel lOLevel = lOLevels != null && piLevel >= 0 && piLevel < lOLevels.Count ? lOLevels[piLevel] : null;
        UWTilePos lOBest = new UWTilePos(32, 32);
        int liBest = int.MaxValue;

        if (lOLevel == null || lOLevel.TileData == null)
            return lOBest;

        UWTileQueries lOTiles = new UWTileQueries(lOLevel, UWScene.LevelLoader != null ? UWScene.LevelLoader.UWDataImporter : null);

        for (int liAt = 0; liAt < lOLevel.TileData.Length; liAt++)
        {
            int liX = liAt % UWWorldScale.TilesPerAxis;
            int liY = liAt / UWWorldScale.TilesPerAxis;
            bool lbSafe = true;

            for (int liDy = -1; liDy <= 1 && lbSafe; liDy++)
            {
                for (int liDx = -1; liDx <= 1 && lbSafe; liDx++)
                {
                    UWTile lOTile = lOTiles.GetTile(liX + liDx, liY + liDy);

                    lbSafe = lOTile != null && lOTile.TileType == UWTile.TileTypeEnum.open && !lOTiles.IsDestructiveTile(lOTile);
                }
            }

            if (!lbSafe)
                continue;

            int liDistance = (liX - 32) * (liX - 32) + (liY - 32) * (liY - 32);

            if (liDistance < liBest)
            {
                liBest = liDistance;
                lOBest = new UWTilePos(liX, liY);
            }
        }

        return lOBest;
    }

    private void fTravel(int piLevel, int piTileX, int piTileY)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (lOLoader == null)
            return;

        if (mbUw2)
            lOLoader.Uw2Teleport(new UWTeleportUw2.Target { Level = piLevel + 1, TileX = piTileX, TileY = piTileY });
        else
            lOLoader.TravelTo(piLevel, piTileX, piTileY);
    }

    private string fSave()
    {
        string lsSlot = Path.Combine(msRoot, "SAVE2");

        Directory.CreateDirectory(lsSlot);

        string lsError = mbUw2 ? UWWorldViewUw2.SaveTo(lsSlot, "trace") : UWSavegameWriter.SaveTo(lsSlot, "trace");

        if (lsError != null)
            return "save FAILED: " + lsError;

        return "save PLAYER.DAT " + fFileHash(Path.Combine(lsSlot, "PLAYER.DAT")) + " LEV.ARK " + fFileHash(Path.Combine(lsSlot, "LEV.ARK"));
    }

    private static string fFileHash(string psFile)
    {
        if (!File.Exists(psFile))
            return "(none)";

        using (SHA1 lOSha = SHA1.Create())
            return fHex(lOSha.ComputeHash(File.ReadAllBytes(psFile)));
    }

    private static string fHex(byte[] pyHash)
    {
        StringBuilder lOText = new StringBuilder();

        for (int liAt = 0; liAt < 12; liAt++)
            lOText.Append(pyHash[liAt].ToString("X2"));

        return lOText.ToString();
    }

    /// <summary>The second's line: the summary, and the hash of the whole state.</summary>
    private string fSecond(int piSecond)
    {
        UWGameSession lOSession = UWGameSession.Current;
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWPlayerMotion lOMotion = lOSession.PlayerState.Motion;
        UWPlayerVitals lOVitals = lOSession.PlayerState.Vitals;
        StringBuilder lOAll = new StringBuilder();
        int liLevel = lOLoader != null ? lOLoader.CurrentLevelIndex : -1;

        lOAll.Append(lOSession.Schedule.Now).Append(' ').Append(lOSession.Schedule.RunTicks).Append(' ')
            .Append(lOSession.CritterClock.Clock).Append(' ').Append(lOSession.Random.Draws).Append(" L").Append(liLevel);

        if (lOMotion != null)
            lOAll.Append(" P").Append(lOMotion.Params.X).Append(',').Append(lOMotion.Params.Y).Append(',').Append(lOMotion.Params.Z)
                .Append(',').Append(lOMotion.CameraYaw);

        if (lOVitals != null)
            lOAll.Append(" V").Append(lOVitals.CurrentHP).Append(',').Append(lOVitals.CurrentMana).Append(',').Append(lOVitals.Hunger)
                .Append(',').Append(lOVitals.Poison).Append(" X").Append(lOVitals.Experience);

        // The player's record as a whole (both games keep it live, E11a): its numbers - experience, skill points, the
        // counters - moved without the second's line showing it once (E4b-6 found 6 experience that way).
        UWPlayerFile lOFile = lOSession.PlayerState.Record.File;

        if (lOFile != null && lOFile.Record != null)
        {
            using (SHA1 lORecordSha = SHA1.Create())
                lOAll.Append(" R").Append(fHex(lORecordSha.ComputeHash(lOFile.Record)));
        }

        int liCreatures = 0;

        foreach (UWCreatureActor lOActor in lOSession.World.Actors.Active)
        {
            UWCritterRecord lORecord = lOActor != null ? lOActor.Record : null;

            if (lORecord == null)
                continue;

            liCreatures++;
            lOAll.Append(" C").Append(lORecord.ItemId).Append(',').Append(lORecord.X).Append(',').Append(lORecord.Y).Append(',')
                .Append(lORecord.ZPos).Append(',').Append(lORecord.FineHeading).Append(',').Append(lORecord.HitPoints).Append(',')
                .Append(lORecord.Goal).Append(',').Append(lORecord.GTarg).Append(',').Append(lORecord.Attitude);
        }

        string lsHash;

        mODetail.Add(piSecond.ToString("D2") + " " + lOAll);

        using (SHA1 lOSha = SHA1.Create())
            lsHash = fHex(lOSha.ComputeHash(Encoding.ASCII.GetBytes(lOAll.ToString())));

        return string.Format("second {0:D2} level {1} tile {2} hp {3} xp {4} rolls {5} creatures {6} clock {7} = {8}",
            piSecond, liLevel + 1, lOMotion != null ? lOMotion.TileX + "/" + lOMotion.TileY : "-",
            lOVitals != null ? lOVitals.CurrentHP.ToString() : "-", lOVitals != null ? lOVitals.Experience.ToString() : "-",
            lOSession.Random.Draws, liCreatures, lOSession.Schedule.Now, lsHash);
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

    private static void fCopyFolder(string psFrom, string psTo)
    {
        Directory.CreateDirectory(psTo);

        foreach (string lsFile in Directory.GetFiles(psFrom))
            File.Copy(lsFile, Path.Combine(psTo, Path.GetFileName(lsFile)), true);
    }

    private void fWriteAndQuit()
    {
        StringBuilder lOText = new StringBuilder();

        lOText.Append("Underworld Revisited session trace, ").Append(mbUw2 ? "UW2" : "UW1").Append(", version ").Append(Application.version)
            .Append('\n');
        lOText.Append("Save: ").Append(msSource ?? "(none)").Append('\n');

        foreach (string lsLine in mOLines)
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
            File.WriteAllText(msReport + ".detail", string.Join("\n", mODetail) + "\n");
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
