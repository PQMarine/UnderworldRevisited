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
/// </summary>
public sealed class UWSessionTraceRun : MonoBehaviour
{
    private const string Switch = "-trace";

    private const string SaveSwitch = "-smoke-save";

    private const string ReportSwitch = "-trace-report";

    /// <summary>The control scheme of the run, "original" (the default) or "modern" (T3): the pictures do not follow the
    /// scheme the player chose last, and Tools/Smoke/RunTrace.ps1 runs both, whose traces must be the same.</summary>
    private const string SchemeSwitch = "-trace-scheme";

    private bool mbModern;

    /// <summary>The real time of every frame of the run.</summary>
    public const float FrameSeconds = 1f / 60f;

    private const int FramesPerSecond = 60;

    private const int Seconds = 90;

    /// <summary>E10-0 (D58): the night, the tree and the death, after the first minute.</summary>
    private const int SleepFrame = 3600;

    private const int TreeFrame = 4440;

    private const int DeathFrame = 4500;

    /// <summary>
    /// ONE PLAYER HOST, STEP H0 (2026-12-15): what the two games' player hosts answer and wire, before they become one - a
    /// spell into the active spells (Speed, a short stability: it begins here and ends on a later tick), a creature killed
    /// by the player, and four seconds in the nearest open water and back (the swim check, the noise's motion state).
    /// The vitals' kill, spell and five-minute events are written as lines when they fire (fWatchVitals).
    /// </summary>
    private const int SpellFrame = 3480;

    private const int KillFrame = 3540;

    private const int WaterFrame = 3900;

    private const int WaterBackFrame = 4140;

    /// <summary>The Speed spell's stability: a few player ticks.</summary>
    private const int SpellStability = 2;

    /// <summary>The vitals whose events are written (fWatchVitals); another when the session's vitals are another.</summary>
    private UWPlayerVitals mOWatchedVitals;

    /// <summary>Where the player stood before the water (WaterFrame), to be put back at WaterBackFrame.</summary>
    private int miBeforeWaterX = -1;

    private int miBeforeWaterY = -1;

    /// <summary>A sequence (a dream's, the death's) is ended after this many frames of playing.</summary>
    private const int SequenceFrames = 60;

    private int miSequenceFrames;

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

    /// <summary>The sounds the game asked for since the last second's line (UWAudioService.Heard, T4).</summary>
    private readonly List<string> mOHeard = new List<string>();

    private readonly TraceInput mOInput = new TraceInput();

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

    /// <summary>The blows that reached their hit frame (a pending blow taken), and the run's fine tick of the last (E5-0).</summary>
    private int miStrikes;

    private long mlLastStrike = -1;

    private bool mbBlowWasPending;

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
        UWGameClock.ReleaseAll();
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

        // THE SOUNDS (fewer hand tests T4, 2026-12-16): what the game asks the sound for, a line after each second that
        // heard any (fSounds) - the effects with their volume, the water, the music's pieces.
        mOHeard.Clear();
        UWAudioService.Heard = mOHeard.Add;

        for (int liFrame = 0; liFrame < Seconds * FramesPerSecond; liFrame++)
        {
            UWMessageLog.ScriptedNow = (float)liFrame / FramesPerSecond;
            fWatchVitals();
            fScript(liFrame, liNext, liStartLevel, liStartX, liStartY);

            if (liFrame % FramesPerSecond == 0 && Array.IndexOf(ShotSeconds, liFrame / FramesPerSecond) >= 0)
                StartCoroutine(fShot(liFrame / FramesPerSecond));
            fEndLongSequence();

            yield return null;

            fWatchAttack();

            if ((liFrame + 1) % FramesPerSecond == 0)
            {
                mOLines.Add(fSecond((liFrame + 1) / FramesPerSecond));
                fSounds((liFrame + 1) / FramesPerSecond);
            }
        }

        UWAudioService.Heard = null;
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

        mOLines.Add(lOText.ToString());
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
        else if (piFrame == 3060 || piFrame == 3420)
        {
            // A BLOW INTO THE AIR (E5-0): the weapon drawn at 3060 (51 s), put away at 3420 (57 s).
            if (piFrame == 3420)
                UWAttackFrameScript.Scripted = null;

            mOLines.Add(piFrame == 3060 ? "draw the weapon" : "put the weapon away");
            fToggleWeapon();
        }
        else if (piFrame == SleepFrame)
            mOLines.Add(fSleep());
        else if (piFrame == TreeFrame && !mbUw2)
            mOLines.Add("plant a silver tree: " + (UWSilverTree.TreeLevel != 0 ? "one stands on level " + UWSilverTree.TreeLevel
                : (UWScene.LevelLoader != null ? UWSmokeRun.PlantTree(UWScene.LevelLoader) : "") + " level " + UWSilverTree.TreeLevel));
        else if (piFrame == SpellFrame)
            mOLines.Add(fSpell());
        else if (piFrame == KillFrame)
            mOLines.Add(fKill());
        else if (piFrame == WaterFrame)
            mOLines.Add(fIntoWater());
        else if (piFrame == WaterBackFrame)
            mOLines.Add(fOutOfWater());
        else if (piFrame == DeathFrame)
        {
            mOLines.Add("a trap's damage of 0x7FFF to the player");

            if (UWScene.World != null)
                UWScene.World.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Trap(0x7FFF)));
        }
        else if (piFrame >= 3120 && piFrame < 3420)
        {
            // Pressed at 3120 (52 s), held two seconds through the wind-up and the hold, let go at 3240, then up.
            UWAttackFrameInput lOFrame = new UWAttackFrameInput
            {
                WentDown = piFrame == 3120,
                Held = piFrame < 3240,
                WentUp = piFrame == 3240,
                AimsAtWorld = piFrame == 3120,
                PointerAimsAtWorld = true,
                PointerInWorld = true,
                Kind = AttackTypes.Slash,
                Column = UWAttackFrameInput.NoColumn
            };

            UWAttackFrameScript.Scripted = lOFrame;
        }
    }

    /// <summary>A night on the ground through each game's entry (E10-0).</summary>
    private string fSleep()
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (lOLoader == null)
            return "sleep: no world";

        if (mbUw2)
        {
            if (UWSleepUw2.Current == null)
                return "sleep: no night";

            UWSleepUw2.Current.OnTheGround();

            return "sleep on the ground: " + (UWSleepUw2.Current.Black.IsNight ? "the night" : "refused");
        }

        return "sleep on the ground: " + (UWSleep.Sleep(lOLoader.UWDataImporter, UWScene.Character, UWScene.Interaction, lOLoader) ? "slept" : "refused");
    }

    /// <summary>The session's vitals' kill, spell and five-minute events as lines (step H0): watched anew when the vitals
    /// are another (the second game makes new vitals with a new record).</summary>
    private void fWatchVitals()
    {
        UWGameSession lOSession = UWGameSession.Current;
        UWPlayerVitals lOVitals = lOSession != null ? lOSession.PlayerState.Vitals : null;

        if (lOVitals == mOWatchedVitals)
            return;

        if (mOWatchedVitals != null)
        {
            mOWatchedVitals.KillRewarded -= fOnKillRewarded;
            mOWatchedVitals.ActiveSpellsChanged -= fOnActiveSpellsChanged;
            mOWatchedVitals.FiveMinuteBlockDue -= fOnFiveMinuteBlock;
        }

        mOWatchedVitals = lOVitals;

        if (lOVitals == null)
            return;

        lOVitals.KillRewarded += fOnKillRewarded;
        lOVitals.ActiveSpellsChanged += fOnActiveSpellsChanged;
        lOVitals.FiveMinuteBlockDue += fOnFiveMinuteBlock;
    }

    private void fOnKillRewarded(bool pbRewarded)
    {
        mOLines.Add("the vitals: a kill" + (pbRewarded ? ", rewarded" : ""));
    }

    private void fOnActiveSpellsChanged(bool pbHastened, bool pbRoamingSight, bool pbTimeFrozen, bool pbTelekinesis)
    {
        mOLines.Add("the vitals: the active spells changed, hastened " + pbHastened + ", roaming " + pbRoamingSight
            + ", frozen " + pbTimeFrozen + ", telekinesis " + pbTelekinesis);
    }

    private void fOnFiveMinuteBlock()
    {
        mOLines.Add("the vitals: the five-minute block");
    }

    /// <summary>Speed into the active spells, as a cast puts it there (step H0).</summary>
    private string fSpell()
    {
        UWPlayerVitals lOVitals = UWGameSession.Current != null ? UWGameSession.Current.PlayerState.Vitals : null;

        if (lOVitals == null)
            return "a spell: no vitals";

        return "a spell: Speed " + (lOVitals.TryAddActiveSpell(UWMiscSpellRules.MajorClass, UWMiscSpellRules.SpeedEffectMinor,
            SpellStability) ? "begins" : "refused");
    }

    /// <summary>The living creature nearest to the player killed by the player's blow (step H0).</summary>
    private string fKill()
    {
        UWCritter lOBest = null;
        float lfBest = float.MaxValue;
        Vector3 lOFrom = UWScene.Player != null ? UWScene.Player.transform.position : Vector3.zero;

        foreach (UWCritter lOCritter in UWCritter.Active)
        {
            if (lOCritter == null || lOCritter.IsDead)
                continue;

            float lfDistance = Vector3.Distance(lOFrom, lOCritter.BodyPosition);

            if (lfDistance < lfBest)
            {
                lfBest = lfDistance;
                lOBest = lOCritter;
            }
        }

        if (lOBest == null || UWScene.World == null)
            return "a kill: no living creature";

        string lsName = lOBest.Record != null && lOBest.Record.Npc != null ? "id 0x" + lOBest.Record.Npc.ID.ToString("X") : "?";

        UWScene.World.Damage(lOBest.DamageTarget, UWBlow.PlayerBlow(0x7FFF));

        return "a kill: " + lsName + (lOBest.IsDead ? " dead" : " alive");
    }

    /// <summary>The player into the nearest open water tile of the level (step H0); nothing when the level has none.</summary>
    private string fIntoWater()
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWPlayerMotion lOMotion = UWGameSession.Current != null ? UWGameSession.Current.PlayerState.Motion : null;
        UWLevel lOLevel = lOLoader != null ? lOLoader.CurrentLevel : null;

        if (lOLevel == null || lOMotion == null)
            return "into the water: no level or motion";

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
            return "into the water: none on level " + (lOLoader.CurrentLevelIndex + 1);

        miBeforeWaterX = lOMotion.TileX;
        miBeforeWaterY = lOMotion.TileY;
        lOMotion.PlaceInTile(liBestX, liBestY);

        return "into the water at " + liBestX + "/" + liBestY;
    }

    /// <summary>Back to the tile before the water (step H0).</summary>
    private string fOutOfWater()
    {
        UWPlayerMotion lOMotion = UWGameSession.Current != null ? UWGameSession.Current.PlayerState.Motion : null;

        if (miBeforeWaterX < 0 || lOMotion == null)
            return "out of the water: was not in it";

        lOMotion.PlaceInTile(miBeforeWaterX, miBeforeWaterY);

        return "out of the water to " + miBeforeWaterX + "/" + miBeforeWaterY
            + (UWGameSession.Current.Terrain.IsSwimming ? ", still swimming" : "");
    }

    /// <summary>A sequence that played SequenceFrames frames is ended the regular way, so what waits for it goes on.</summary>
    private void fEndLongSequence()
    {
        UWIntroPlayer lOPlayer = UWScene.IntroPlayer;

        if (lOPlayer == null || !lOPlayer.IsPlaying)
        {
            miSequenceFrames = 0;
            return;
        }

        if (++miSequenceFrames < SequenceFrames)
            return;

        miSequenceFrames = 0;
        mOLines.Add("a sequence ended");
        lOPlayer.Finish();
    }

    private void fToggleWeapon()
    {
        if (mbUw2)
        {
            if (UWGameScreenUw2.Current != null)
                UWGameScreenUw2.Current.ModernToggleFight();
        }
        else if (UWScene.Interaction != null)
            UWScene.Interaction.ToggleCombatMode();
    }

    /// <summary>The attack's state after a frame: a pending blow taken counts a strike at the run's fine tick.</summary>
    private void fWatchAttack()
    {
        UWPlayerAttackState lOState = fAttackState();
        bool lbPending = lOState != null && lOState.BlowPending;

        if (mbBlowWasPending && !lbPending)
        {
            miStrikes++;
            mlLastStrike = UWGameSession.Current.Clock.RunFineTicks;
        }

        mbBlowWasPending = lbPending;
    }

    private UWPlayerAttackState fAttackState()
    {
        if (mbUw2)
            return UWAttackUw2.Current != null ? UWAttackUw2.Current.AttackState : null;

        return UWScene.Interaction != null ? UWScene.Interaction.AttackState : null;
    }

    /// <summary>The weapon hand as the line shows it: the first game's swing state and picture count, the second game's
    /// weapon state and swing step's flag. Empty while nothing is drawn, nothing attacks and nothing struck yet, so the
    /// lines before the blow keep their hashes.</summary>
    private string fAttackPart()
    {
        UWPlayerAttackState lOState = fAttackState();
        string lsHand;
        bool lbAway;

        if (mbUw2)
        {
            UWGameScreenUw2 lOScreen = UWGameScreenUw2.Current;

            lbAway = lOScreen == null || lOScreen.IsWeaponHidden;
            lsHand = lOScreen == null ? "-" : lOScreen.IsWeaponHidden ? "h" : lOScreen.IsWeaponReady ? "r"
                : lOScreen.IsSwinging ? "s" + lOScreen.SwingFlag : "m";
        }
        else
        {
            UWWeaponView lOWeapon = UWScene.Character != null ? UWScene.Character.Weapon : null;

            lbAway = lOWeapon == null || lOWeapon.Swing.State == UWWeaponSwing.AttackStatusEnum.Seathed;
            lsHand = lOWeapon == null ? "-" : (int)lOWeapon.Swing.State + ":" + lOWeapon.Swing.FrameVersion;
        }

        if (lbAway && miStrikes == 0 && (lOState == null || !lOState.IsAttacking))
            return string.Empty;

        return " A" + lsHand + "," + (lOState != null ? lOState.PlayPow + "," + lOState.IsAttacking + "," + lOState.BlowPending : "-")
            + "," + miStrikes + "," + mlLastStrike;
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

        lOLoader.Travel(UWTravelTarget.NowTo(piLevel + 1, piTileX, piTileY));
    }

    /// <summary>
    /// The save at 50 s into the scratch slot SAVE2, and the hash of EVERY FILE the save left there, by name (one save path
    /// for both games, step S0, 2026-12-15: the net before the two games' saves are joined - PLAYER.DAT, LEV.ARK,
    /// BGLOBALS.DAT, DESC, the second game's SCD.ARK, the first game's .bak copies; until then PLAYER.DAT and LEV.ARK
    /// alone). The scratch root is made anew for every run, so the slot is empty before.
    /// </summary>
    private string fSave()
    {
        string lsSlot = Path.Combine(msRoot, "SAVE2");

        Directory.CreateDirectory(lsSlot);

        string lsError = UWSavegameWriter.SaveTo(lsSlot, "trace");

        if (lsError != null)
            return "save FAILED: " + lsError;

        List<string> lsFiles = new List<string>();

        foreach (string lsFile in Directory.GetFiles(lsSlot))
            lsFiles.Add(Path.GetFileName(lsFile));

        lsFiles.Sort(StringComparer.Ordinal);

        StringBuilder lOLine = new StringBuilder("save");

        foreach (string lsName in lsFiles)
            lOLine.Append(' ').Append(lsName).Append(' ').Append(fFileHash(Path.Combine(lsSlot, lsName)));

        return lOLine.ToString();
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

        lOAll.Append(fAttackPart());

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

        return string.Format("second {0:D2} level {1} tile {2} hp {3} xp {4} rolls {5} creatures {6} clock {7}{8} = {9}",
            piSecond, liLevel + 1, lOMotion != null ? lOMotion.TileX + "/" + lOMotion.TileY : "-",
            lOVitals != null ? lOVitals.CurrentHP.ToString() : "-", lOVitals != null ? lOVitals.Experience.ToString() : "-",
            lOSession.Random.Draws, liCreatures, lOSession.Schedule.Now, miStrikes > 0 ? " strikes " + miStrikes + " last " + mlLastStrike : "",
            lsHash);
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

    private void fWriteAndQuit()
    {
        UWAudioService.Heard = null;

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
