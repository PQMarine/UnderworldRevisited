using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.SceneManagement;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE SMOKE RUN: started with
    ///
    ///   UR.exe -smoke uw1|uw2 -smoke-save &lt;a save folder&gt; [-smoke-report &lt;file&gt;] [-smoke-shots &lt;folder&gt;]
    ///     [-smoke-only &lt;part,part&gt;]
    ///
    /// the game copies the save into a scratch root (never the player's slots), loads it from the main menu and drives a fixed
    /// sequence through the game's own calls, and through a keyboard and a pointer of the run's own where the way of an input
    /// is what is looked at. UWSmokePlan lists the steps; each part of the game has a class of its own here (UWSmokeStep). Every
    /// error and exception in the log counts as a failure.
    ///
    /// A STEP THAT THROWS ENDS THE RUN with the report and the step's name: what comes after it would start from a state nobody
    /// knows.
    ///
    /// ONE PART ALONE (-smoke-only talk,traps): the start as always, then the steps of the named parts (UWSmokePlan). For work on a
    /// part; before a merge the whole run counts.
    ///
    /// Without a save given, Tools/Smoke/RunSmoke.ps1 takes each game's fixed smoke save (SaveArchive\smoke), so the run
    /// does not change with the test slots.
    ///
    /// SCREENSHOTS (-smoke-shots): the classic screen with the inventory page, the map, the conversation, the modern scheme and
    /// Classic Wide, as &lt;game&gt;-&lt;name&gt;.png at the window's size, the pointer hidden. It writes a report (default:
    /// smoke-&lt;game&gt;.txt in the user data folder) and quits. The settings are never written while it runs
    /// (UWUserSettings.SaveSuspended).
    ///
    /// What it cannot see stays the smoke list's in the test list: whether music, sound and pictures are right.
    /// </summary>
    public sealed class UWSmokeRun : MonoBehaviour
    {
        private const string Switch = "-smoke";

        private const string SaveSwitch = "-smoke-save";

        private const string ReportSwitch = "-smoke-report";

        private const string ShotsSwitch = "-smoke-shots";

        private const string OnlySwitch = "-smoke-only";

        /// <summary>The whole run's limit in real seconds; after it the report says so and the game quits.</summary>
        private const float RunLimitSeconds = 280f;

        /// <summary>The same for the tour through every level (UWSmokeTour).</summary>
        private const float TourLimitSeconds = 1500f;

        /// <summary>The death flow's line, one per death (UWSessionDeathSeat); counted for the death flow's steps.</summary>
        private const string DeathLogLine = "[Session] The player dies";

        private string _reportPath;

        private string _only;

        private float _startedAt;

        /// <summary>The step of the plan that runs, for an error or the limit.</summary>
        internal string StepName { get; private set; } = "the run";

        /// <summary>Where within the step, for the log's errors; null for the step alone.</summary>
        internal string Place { get; set; }

        internal UWSceneObjects Scene { get; private set; }

        internal bool IsUw2 { get; private set; }

        /// <summary>The save the run starts from.</summary>
        internal string Source { get; private set; }

        /// <summary>The folder for the screenshots, null for none.</summary>
        internal string ShotsFolder { get; private set; }

        /// <summary>The scratch folder that stands for the installation's saves.</summary>
        internal string Root { get; private set; }

        internal UWSmokeReport Report { get; } = new UWSmokeReport();

        internal UWSmokeKeyboard Keyboard { get; } = new UWSmokeKeyboard();

        internal UWSmokeWaits Waits { get; private set; }

        internal UWSmokePlan Plan { get; private set; }

        internal int DeathsLogged { get; private set; }

        /// <summary>The ports of the session before the last load (UWSmokeStep.CheckPorts).</summary>
        internal UWSessionPorts PortsBefore { get; set; }

        /// <summary>The level the save stands on.</summary>
        internal int StartLevel { get; private set; }

        /// <summary>The tile the save stands on.</summary>
        internal UWTilePos StartTile { get; private set; }

        /// <summary>
        /// THE HELP CLOSED AND ON ITS FIRST TAB: left open by the player it would cover the inventory the steps click. It
        /// keeps the tab it was left on and reads it while the first scene loads (UWHelpWindow), and its Manual tab looks for the game's documents in the usual GOG and Steam folders
        /// (UWManual.Folders), which the start search step counts against the start. Before the first scene the run puts the
        /// help away and on Stats and stops the settings' writing (as Start does again), so the player's own tab stays as it was.
        /// </summary>
        internal static void BeforeFirstScene(UWSceneObjects scene)
        {
            if (UWTestRunTools.Argument(Switch) == null)
                return;

            scene.Settings.SaveSuspended = true;
            scene.Settings.HelpOpen = false;
            scene.Settings.HelpTab = (int)UWHelpTabId.Stats;

            // THE OPENING ON FOR THE RUN: the step 'opening' watches the logos, the title and the main menu whatever the
            // player chose. Not stored, as above.
            scene.Settings.ShowOpeningSequence = true;

            // The step 'new character' answers every question with its first answer, which deals no attribute points.
            scene.Settings.ManualAttributes = false;
        }

        /// <summary>The run begins when the command line asks for it.</summary>
        internal static void Begin(UWSceneObjects scene)
        {
            string game = UWTestRunTools.Argument(Switch);

            if (game == null)
                return;

            GameObject host = new GameObject("UWSmokeRun");
            DontDestroyOnLoad(host);

            UWSmokeRun run = host.AddComponent<UWSmokeRun>();

            run.Scene = scene;
            run.IsUw2 = string.Equals(game, "uw2", StringComparison.OrdinalIgnoreCase);
            run.Source = UWTestRunTools.Argument(SaveSwitch);
            run.ShotsFolder = UWTestRunTools.Argument(ShotsSwitch);
            run._only = UWTestRunTools.Argument(OnlySwitch);
            run._reportPath = UWTestRunTools.Argument(ReportSwitch)
                ?? Path.Combine(Application.persistentDataPath, "smoke-" + (run.IsUw2 ? "uw2" : "uw1") + ".txt");
            run.Waits = new UWSmokeWaits(run);
            run.Plan = new UWSmokePlan(run);

            // The tour's pictures do not follow what the player set: the settings' and the graphics' defaults.
            if (run.IsTour)
            {
                scene.Settings.SaveSuspended = true;
                scene.Settings.UseDefaultsKeepingPlaces();
                scene.Program.Script.IgnoresGraphicsFile = true;
            }

            // THE COMBAT LOG ON FOR THE RUN: every hook runs, the fight step reads its lines; the working
            // files go beside the report, not into the player's folder.
            scene.Program.CombatLogOn = true;
            scene.Program.Script.KeepsCombatLog = true;
            scene.Program.CombatLogFolder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(run._reportPath)), "CombatLogs");
        }

        private void Start()
        {
            Scene.Settings.SaveSuspended = true;

            // The steps press the built-in keys, not the player's own; nothing of it is written.
            Scene.Settings.KeyBindings.Clear();
            Scene.Input.ApplyKeyBindings();

            Scene.Input.Script.KeepsLook = true;

            // THE RUN GOES ON WITHOUT THE FOCUS: the scripts start the player minimized, so no key or click of whoever works
            // at the computer meanwhile reaches it (the Input System turns keyboard and mouse off without the focus); the
            // player must not pause for it. Not stored: the settings are not written while it runs.
            Application.runInBackground = true;
            Application.logMessageReceived += OnLog;
            Application.focusChanged += OnFocus;
            _startedAt = Time.realtimeSinceStartup;
            StartCoroutine(Plan.Menus.WatchOpening());
            StartCoroutine(Run());
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            Application.focusChanged -= OnFocus;
        }

        /// <summary>
        /// THE FOCUS: the report's head says how often the window's focus changed and how many presses the keyboard had to repeat
        /// (UWSmokeKeyboard), so a run with missed presses says whether the focus was the cause.
        /// </summary>
        private int _focusChanges;

        private void OnFocus(bool focused)
        {
            _focusChanges++;
        }

        /// <summary>
        /// A MOUSE BUTTON LEFT DOWN: a click of whoever works at the computer can reach the starting window, and its release
        /// goes elsewhere. The button then counts as held for the whole run, and what waits for the buttons to come up - the
        /// main menu's keys, the end of [MORE] and with it the count - waits for good. The run never uses the system's mouse, so
        /// no button of it is the run's: it is let go, WITH THE FOCUS TOO (a window started minimized while a button is held
        /// elsewhere says it has the focus), and the report's head says how often.
        /// </summary>
        private int _buttonsLetGo;

        private void Update()
        {
            foreach (UnityEngine.InputSystem.InputDevice device in UnityEngine.InputSystem.InputSystem.devices)
            {
                if (!device.native || !(device is UnityEngine.InputSystem.Mouse mouse)
                    || !(mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed))
                    continue;

                _buttonsLetGo++;
                Debug.Log("[Smoke] A button of " + mouse.name + " was held, let go.");
                UnityEngine.InputSystem.InputSystem.ResetDevice(mouse);

                return;
            }
        }

        private void OnLog(string text, string stack, LogType type)
        {
            if (text != null && text.StartsWith(DeathLogLine, StringComparison.Ordinal))
                DeathsLogged++;

            Report.ReadLog(text, stack, type, Place);
        }

        private void WriteReportAndQuit()
        {
            string head = "Underworld Revisited smoke run, " + (IsUw2 ? "UW2" : "UW1") + ", "
                + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ", version " + Application.version + "\n"
                + "Save: " + (Source ?? "(none)") + "\n"
                + (_only != null ? "Only: " + _only + "\n" : string.Empty)
                + "Focus changes: " + _focusChanges + ", presses repeated: " + Keyboard.PressesRepeated
                + ", mouse buttons let go: " + _buttonsLetGo + "\n";

            Report.Write(_reportPath, head, Time.realtimeSinceStartup - _startedAt);

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(Report.HasPassed ? 0 : 1);
#endif
        }

        private string WaitedFor => Waits.What != null ? ", while it waited for: " + Waits.What : string.Empty;

        private bool IsTour => string.Equals(_only, UWSmokeTour.Part, StringComparison.OrdinalIgnoreCase);

        private float LimitSeconds => IsTour ? TourLimitSeconds : RunLimitSeconds;

        private bool TimedOut => Time.realtimeSinceStartup - _startedAt > LimitSeconds;

        /// <summary>
        /// The steps, one after the other, and the steps they wait for inside them: the run goes through these itself and does not
        /// leave them to the engine, which would let a run hang whose inner step has thrown.
        /// </summary>
        private IEnumerator Run()
        {
            Stack<IEnumerator> running = new Stack<IEnumerator>();

            running.Push(Steps());

            while (running.Count > 0)
            {
                bool more;

                try
                {
                    more = running.Peek().MoveNext();
                }
                catch (Exception error)
                {
                    Debug.LogException(error);
                    Report.Fail(StepName, "stopped by " + error.GetType().Name + ": " + error.Message + WaitedFor + "; the steps after it did not run");

                    break;
                }

                if (!more)
                {
                    End(running.Pop());

                    continue;
                }

                if (TimedOut)
                {
                    Report.Fail(StepName, "the run is over its limit of " + LimitSeconds + " s" + WaitedFor);

                    break;
                }

                object next = running.Peek().Current;

                if (next is IEnumerator inner && !(next is CustomYieldInstruction))
                    running.Push(inner);
                else
                    yield return next;
            }

            while (running.Count > 0)
                End(running.Pop());

            WriteReportAndQuit();
        }

        /// <summary>A step that has ended or is given up: what it wants done at its end (finally) is done.</summary>
        private static void End(IEnumerator step)
        {
            (step as IDisposable)?.Dispose();
        }

        private IEnumerator Steps()
        {
            string unknown = Plan.Choose(_only);

            if (unknown != null)
            {
                Report.Fail("parts", "no part \"" + unknown + "\", there are: " + Plan.PartNames);

                yield break;
            }

            // 1. THE GAME: the one asked for, chosen without writing the settings.
            yield return Waits.Frames(10);

            if ((Scene.Installation.Game.Game == UWGame.Uw2) != IsUw2)
            {
                Scene.Settings.Game = IsUw2 ? "Uw2" : string.Empty;
                Scene.GameStart.EndSession();

                UnityEngine.SceneManagement.Scene left = SceneManager.GetActiveScene();

                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

                // The other game's opening seen so far does not count.
                Plan.Menus.WatchAnew();

                yield return Waits.Until("the scene loaded anew", () => SceneManager.GetActiveScene() != left && SceneManager.GetActiveScene().isLoaded, 15f);
                yield return Waits.Frames(5);
            }

            if ((Scene.Installation.Game.Game == UWGame.Uw2) != IsUw2)
            {
                Report.Fail("game", "could not switch to " + (IsUw2 ? "UW2" : "UW1") + " (is it installed?)");

                yield break;
            }

            Report.Ok("game", Scene.Installation.Game.Title);
            Plan.Menus.StartSearch();

            // 2. THE SAVE, copied into a scratch root: SAVE1 is the start, SAVE2 the run's own save.
            if (string.IsNullOrEmpty(Source) || !File.Exists(Path.Combine(Source, "LEV.ARK")))
            {
                Report.Fail("save", "no save folder given or no LEV.ARK in it (" + SaveSwitch + " <folder>)");

                yield break;
            }

            Root = Path.Combine(Application.temporaryCachePath, "smoke", IsUw2 ? "uw2" : "uw1");

            if (Directory.Exists(Root))
                Directory.Delete(Root, true);

            UWTestRunTools.CopySaveFolder(Source, Path.Combine(Root, "SAVE1"));

            // 3. THE OPENING to the main menu and the load from there.
            StepName = "opening and load";

            float began = Time.realtimeSinceStartup;

            yield return Plan.Menus.ToTheWorld();

            Report.Took(StepName, Time.realtimeSinceStartup - began);

            if (!Plan.Menus.IsWorldReady)
                yield break;

            StartLevel = Scene.LevelIndex;
            StartTile = Plan.Tile;
            Report.Ok("start", "level " + (StartLevel + 1) + ", tile " + StartTile.X + "/" + StartTile.Y);

            // 4. THE PLAN.
            foreach (UWSmokePlan.Entry entry in Plan.Chosen)
            {
                StepName = entry.Name;
                began = Time.realtimeSinceStartup;

                if (entry.Needs != null && !entry.Needs())
                {
                    Report.Skip(entry.Name, "what it stands on is not there: " + entry.NeedsText);

                    continue;
                }

                yield return entry.Step();

                Report.Took(entry.Name, Time.realtimeSinceStartup - began);
            }

            StepName = "the run";
        }
    }
}
