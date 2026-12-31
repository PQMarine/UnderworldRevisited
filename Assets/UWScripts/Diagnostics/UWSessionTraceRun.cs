using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw2;
using UnityEngine;
using UnityEngine.SceneManagement;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE SESSION TRACE: started with
    ///
    ///   UR.exe -trace uw1|uw2 -smoke-save &lt;a save folder&gt; [-trace-report &lt;file&gt;]
    ///
    /// the game loads a copy of the save (as the smoke run does, never the player's slots) and plays a scripted minute FRAME BY
    /// FRAME: every frame is the same sixtieth of a second (Time.captureDeltaTime and UWRunScript.FrameSeconds),
    /// every session made in the run takes a fixed seed (UWRunScript.Seed), the motion is Original with 16 ticks a step,
    /// and the player's input is a script (UWInputScript.Movement). The minute: ten seconds standing while the
    /// creatures act, fifteen walking and turning with a jump, five of easy steps and turns, a level change down and ten
    /// seconds there, the way back, a save into the scratch slot, a blow into the air (the
    /// weapon drawn, the attack button held two seconds through UWRunScript.Attack, let go, the weapon put away), and the
    /// rest standing. Half a minute more follows, so the first minute keeps its lines:
    /// a night on the ground at 60 s, the first game's silver tree planted at 74 s, a death by a trap's damage at 75 s (the
    /// first game back at the tree, the second at the gem), every sequence ended after a second of playing. Every second a line: the clocks, the
    /// generator's rolls, the player's level, place, heading and vitals, the creatures (each one's record: id, place, height,
    /// heading, hit points, goal, target, attitude), the experience and the player's record, and a hash of all of it; after the save the hash of its PLAYER.DAT and
    /// LEV.ARK. The same build gives the same trace (Tools/Smoke/RunTrace.ps1 -Twice checks it); a change of the order or of a
    /// rule shows from the first second it moves a roll or a place.
    ///
    /// It writes the trace (default: trace-&lt;game&gt;.txt in the user data folder) and quits; the settings are not written.
    /// It runs on the settings' defaults, only the installations and the save folder the player's
    /// (UWUserSettings.UseDefaultsKeepingPlaces): the pictures would otherwise follow the player's minimap zoom and last played layout. The
    /// graphics too (UWRunScript.IgnoresGraphicsFile): graphics.json is not read, the palette mode of a first start.
    ///
    /// THE SCRIPT IS THE CORE'S: UWTraceScript plays the minute over the
    /// session - its input, its actions, its state lines; this run is its Unity part (IUWTraceScene): the start through the
    /// scene, the pictures, the sounds and the lines said, the easy step's body, the second game's fight music, the help's
    /// notes beside the save, and the file.
    /// </summary>
    public sealed class UWSessionTraceRun : MonoBehaviour, IUWTraceScene
    {
        private const string Switch = "-trace";

        private const string SaveSwitch = "-smoke-save";

        private const string ReportSwitch = "-trace-report";

        /// <summary>The control scheme of the run, "original" (the default) or "modern": the pictures do not follow the
        /// scheme the player chose last, and Tools/Smoke/RunTrace.ps1 runs both, whose traces must be the same.</summary>
        private const string SchemeSwitch = "-trace-scheme";

        private bool _modern;

        private UWSceneObjects Scene { get; set; }

        private UWSceneUw2 Uw2 => Scene.Uw2;

        /// <summary>The real time of every frame of the run (the core script's).</summary>
        public const float FrameSeconds = UWTraceScript.FrameSeconds;

        private const int FramesPerSecond = UWTraceScript.FramesPerSecond;

        private const int Seed = UWTraceScript.Seed;

        /// <summary>The script on the core; made once the world stands.</summary>
        private UWTraceScript _script;

        /// <summary>Frames the world may take to come up.</summary>
        private const int ReadyFrameLimit = 6000;

        /// <summary>Frames after the world stands before the trace begins (the start's last steps, the music).</summary>
        private const int SettleFrames = 60;

        private bool _isUw2;

        private string _source;

        private string _report;

        private string _root;

        /// <summary>The lines before the script begins (a failed start); the script's own lines follow (UWTraceScript.Lines).</summary>
        private readonly List<string> _lines = new List<string>();

        private readonly List<string> _errors = new List<string>();

        /// <summary>The sounds the game asked for since the last second's line (UWAudioService.Heard).</summary>
        private readonly List<string> _heard = new List<string>();

        /// <summary>
        /// THE MESSAGES: the lines the game wrote into its message list during a second, after the second's
        /// sounds ("said NN: ... | ..."). The same lines can show a message such as "You see a strange substance." in
        /// the pictures of one run and not of another, so the trace says it. Taken every frame from the running
        /// game's list (the first game's trims a line a frame), by its count of lines ever written.
        /// </summary>
        private readonly List<string> _said = new List<string>();

        private UWMessageLog _saidLog;

        private long _saidSeen;

        /// <summary>
        /// THE PICTURES: the screen at these seconds of the trace, written beside it as
        /// &lt;report&gt;-shots\sNN.png, so that Tools/Smoke/RunTrace.ps1 can lay them over an earlier run's (-Against) and name
        /// what changed. Standing, walking, the level below, back, the blow, after the water, after the death. The window is
        /// set to ShotWidth x ShotHeight for the run (not stored, the settings are not written), so the pictures of two runs
        /// have the same size whatever window the player last had. Taken at the frame's end by a coroutine of its own: the
        /// trace's frame loop and what it reads stay where they were.
        /// </summary>
        private static readonly int[] s_shotSeconds = { 5, 20, 32, 45, 53, 70, 85 };

        private const int ShotWidth = 960;

        private const int ShotHeight = 600;

        /// <summary>The run begins when the command line asks for it.</summary>
        internal static void Begin(UWSceneObjects scene)
        {
            string game = UWTestRunTools.Argument(Switch);

            if (game == null)
                return;

            // The settings' defaults, only the installations and the save folder the player's: the
            // pictures and the rules' switches do not follow what the player set last.
            scene.Settings.SaveSuspended = true;
            scene.Settings.UseDefaultsKeepingPlaces();
            scene.Program.Script.IgnoresGraphicsFile = true;

            // The run's clock from the first frame on, so a piece the menu starts before the run takes its start from it too.
            scene.Program.Script.Seconds = 0f;

            GameObject host = new GameObject("UWSessionTraceRun");
            DontDestroyOnLoad(host);

            UWSessionTraceRun run = host.AddComponent<UWSessionTraceRun>();

            run.Scene = scene;
            run._isUw2 = string.Equals(game, "uw2", StringComparison.OrdinalIgnoreCase);
            run._source = UWTestRunTools.Argument(SaveSwitch);
            run._modern = string.Equals(UWTestRunTools.Argument(SchemeSwitch), "modern", StringComparison.OrdinalIgnoreCase);
            run._report = UWTestRunTools.Argument(ReportSwitch)
                ?? Path.Combine(Application.persistentDataPath, "trace-" + (run._isUw2 ? "uw2" : "uw1") + ".txt");
        }

        private void Start()
        {
            Scene.Settings.SaveSuspended = true;
            Scene.Input.Script.KeepsLook = true;

            // THE RUN GOES ON WITHOUT THE FOCUS: the scripts start the player minimized, so no key or click of
            // whoever works at the computer meanwhile reaches it (the Input System turns keyboard and mouse off without the
            // focus); the player must not pause for it. Not stored: the settings are not written while it runs.
            Application.runInBackground = true;
            Application.logMessageReceived += OnLog;
            Time.captureDeltaTime = FrameSeconds;
            Screen.SetResolution(ShotWidth, ShotHeight, FullScreenMode.Windowed);
            Scene.Program.Script.Seed = Seed;
            Scene.Program.Script.FrameSeconds = FrameSeconds;
            StartCoroutine(Run());
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
        }

        private void OnLog(string text, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
                return;

            if (_errors.Count < 30)
                _errors.Add(type + ": " + text.Split('\n')[0] + (type == LogType.Exception ? " @ " + stack.Split('\n')[0] : ""));
        }

        private static IEnumerator Frames(int frames)
        {
            for (int frame = 0; frame < frames; frame++)
                yield return null;
        }

        private IEnumerator Run()
        {
            IEnumerator steps = Steps();

            while (true)
            {
                bool more;

                try
                {
                    more = steps.MoveNext();
                }
                catch (Exception error)
                {
                    Add("STOPPED by " + error.GetType().Name + ": " + error.Message);
                    more = false;
                }

                if (!more)
                    break;

                yield return steps.Current;
            }

            Scene.Input.Script.Movement = null;
            _script?.End();
            WriteAndQuit();
        }

        private IEnumerator Steps()
        {
            yield return Frames(30);

            // THE SCENE IS LOADED AGAIN EVERY RUN: reloading it only when the player's settings held the other game
            // would start the creature clock 4 ticks apart from a run that did not reload, so the same build would trace
            // differently depending on the game the player played last. Every run takes the reload, whatever game the
            // settings hold.
            Scene.Settings.Game = _isUw2 ? "Uw2" : string.Empty;
            Scene.Settings.ControlScheme = _modern ? (int)UWControlScheme.SchemeEnum.Modern : (int)UWControlScheme.SchemeEnum.Original;
            Scene.Program.Script.BuildsMinimapEveryFrame = true;
            Scene.Program.Script.Seconds = 0f;

            // The game's own pointer in a corner for the run: it followed the system's mouse wherever it stood on the
            // desktop, and the first game's classic screen drew it into the pictures there. The traces of the runs before,
            // with the mouse anywhere, were the same: its place reaches no rule.
            Scene.Input.Script.PointerAt = new Vector2(1f, 1f);
            Scene.GameStart.EndSession();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

            yield return Frames(90);

            if ((Scene.Installation.Game.Game == UWGame.Uw2) != _isUw2)
            {
                _lines.Add("FAILED: could not switch to " + (_isUw2 ? "UW2" : "UW1"));
                yield break;
            }

            if (string.IsNullOrEmpty(_source) || !File.Exists(Path.Combine(_source, "LEV.ARK")))
            {
                _lines.Add("FAILED: no save folder given or no LEV.ARK in it (" + SaveSwitch + " <folder>)");
                yield break;
            }

            // The same motion every run, whatever the player's settings say.
            Scene.Settings.MotionMode = 0;
            Scene.Settings.OriginalFrameTicks = 16;

            _root = Path.Combine(Application.temporaryCachePath, "trace", _isUw2 ? "uw2" : "uw1");

            if (Directory.Exists(_root))
                Directory.Delete(_root, true);

            UWTestRunTools.CopySaveFolder(_source, Path.Combine(_root, "SAVE1"));

            string shots = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(_report)), Path.GetFileNameWithoutExtension(_report) + "-shots");

            if (Directory.Exists(shots))
                Directory.Delete(shots, true);

            Scene.Holds.ReleaseAll();

            GameObject oldLevel = Scene.LevelObject;

            if (!Scene.GameStart.LoadSave(Path.Combine(_root, "SAVE1")))
            {
                _lines.Add("FAILED: the save was refused");
                yield break;
            }

            int waited = 0;

            // The scene loads anew: the menu's goes first.
            while ((Scene.LevelObject == oldLevel || !WorldReady()) && waited < ReadyFrameLimit)
            {
                waited++;
                yield return null;
            }

            if (!WorldReady())
            {
                _lines.Add("FAILED: the world did not come up within " + ReadyFrameLimit + " frames");
                yield break;
            }

            yield return Frames(SettleFrames);

            _script = new UWTraceScript(Scene.Session, _isUw2, _root, this);
            Add("world up after " + waited + " frames; " + _script.Begin());

            Scene.Holds.ReleaseAll();
            Scene.Input.Script.Movement = _script.Input;

            // THE SOUNDS: what the game asks the sound for, a line after each second that
            // heard any (Sounds) - the effects with their volume, the water, the music's pieces.
            _heard.Clear();
            Scene.Audio.Heard = _heard.Add;

            for (int frame = 0; frame < _script.Frames; frame++)
            {
                Scene.Program.Script.Seconds = (float)frame / FramesPerSecond;
                _script.BeforeFrame(frame);

                if (frame % FramesPerSecond == 0 && Array.IndexOf(s_shotSeconds, frame / FramesPerSecond) >= 0)
                    StartCoroutine(Shot(frame / FramesPerSecond));

                yield return null;

                WatchSaid();
                _script.AfterFrame(frame);
            }

            Scene.Audio.Heard = null;
        }

        /// <summary>The lines written since the last frame, from the running game's message list (_said).</summary>
        private void WatchSaid()
        {
            UWMessageLog log = Scene.Scroll;

            if (log != _saidLog)
            {
                _saidLog = log;
                _saidSeen = 0;
            }

            long unseen = log.SaidCount - _saidSeen;

            if (unseen <= 0)
                return;

            IReadOnlyList<string> lines = log.Lines;
            int from = Math.Max(0, lines.Count - (int)Math.Min(unseen, lines.Count));

            for (int at = from; at < lines.Count; at++)
                _said.Add(lines[at]);

            _saidSeen = log.SaidCount;
        }

        /// <summary>The second's messages ("said NN: a | b"); nothing when none came.</summary>
        private void Said(int second)
        {
            if (_said.Count == 0)
                return;

            Add("said " + second.ToString("D2") + ": " + string.Join(" | ", _said).Replace("\n", " ").Replace("\r", ""));
            _said.Clear();
        }

        /// <summary>The second's sounds in their order, a repeat counted ("e12@90 x3"); nothing when it heard none.</summary>
        private void Sounds(int second)
        {
            if (_heard.Count == 0)
                return;

            StringBuilder text = new StringBuilder("sounds ").Append(second.ToString("D2")).Append(':');

            for (int at = 0; at < _heard.Count;)
            {
                int run = 1;

                while (at + run < _heard.Count && _heard[at + run] == _heard[at])
                    run++;

                text.Append(' ').Append(_heard[at]);

                if (run > 1)
                    text.Append(" x").Append(run);

                at += run;
            }

            Add(text.ToString());
            _heard.Clear();
        }

        /// <summary>The screen at the end of this frame into &lt;report&gt;-shots\sNN.png.</summary>
        private IEnumerator Shot(int second)
        {
            yield return new WaitForEndOfFrame();

            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();

            try
            {
                string folder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(_report)),
                    Path.GetFileNameWithoutExtension(_report) + "-shots");

                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, "s" + second.ToString("D2") + ".png"), shot.EncodeToPNG());
                // Not a trace line: the trace stays comparable with the runs before the pictures.
                File.AppendAllText(Path.Combine(folder, "shots.txt"), "s" + second.ToString("D2") + " " + shot.width + "x" + shot.height
                    + " " + (_modern ? "modern" : "original")
                    + (Application.isFocused ? "" : " (without the focus)") + "\n");
            }
            catch (Exception error)
            {
                _errors.Add("shot s" + second.ToString("D2") + " not written: " + error.Message);
            }
            finally
            {
                Destroy(shot);
            }
        }

        /// <summary>A line of the run: the script's list once it is made, before it the run's own.</summary>
        private void Add(string line)
        {
            if (_script != null)
                _script.Lines.Add(line);
            else
                _lines.Add(line);
        }

        // ------------------------------------------------- IUWTraceScene: the script's Unity part

        /// <summary>The easy step's body at once, as UWPlayerMovement.TryEasyMovement showed it.</summary>
        void IUWTraceScene.PlayerPlaced()
        {
            Scene.PlayerMovement?.ShowMotionNow();
        }

        bool IUWTraceScene.WorldInputBlocked => Scene.PlayerMovement != null && Scene.PlayerMovement.IsWorldInputBlocked;

        bool IUWTraceScene.SoundEnabled => Scene.SoundOptions.SoundEnabled;

        bool IUWTraceScene.MusicEnabled => Scene.SoundOptions.MusicEnabled;

        /// <summary>Our own file beside the original's (the help's notes, UWR.json), as UWSavegameWriter.SaveTo writes it.</summary>
        void IUWTraceScene.SavedTo(string folder)
        {
            Scene.Modern.CaptureForSave();
            Scene.Game.Notes.SaveTo(folder, Scene.Session);
        }

        /// <summary>After the second's state line: its sounds and its lines said.</summary>
        void IUWTraceScene.SecondEnded(int second)
        {
            Sounds(second);
            Said(second);
        }

        private bool WorldReady()
        {
            if (Scene.Data == null)
                return false;

            if (_isUw2)
                return Scene.Game.IsSecondGameWorld && Uw2.WorldView != null && Uw2.Screen != null
                    && Uw2.Vitals != null;

            return Scene.Session.World.HasWorld && Scene.GameUi != null && Scene.Inventory != null;
        }

        private void WriteAndQuit()
        {
            Scene.Audio.Heard = null;

            StringBuilder text = new StringBuilder();

            text.Append("Underworld Revisited session trace, ").Append(_isUw2 ? "UW2" : "UW1").Append(", version ").Append(Application.version)
                .Append('\n');
            text.Append("Save: ").Append(_source ?? "(none)").Append('\n');

            foreach (string line in _lines)
                text.Append(line).Append('\n');

            if (_script != null)
                foreach (string line in _script.Lines)
                    text.Append(line).Append('\n');

            if (_errors.Count > 0)
            {
                text.Append("\nErrors in the log:\n");

                foreach (string error in _errors)
                    text.Append("  ").Append(error).Append('\n');
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_report));
                File.WriteAllText(_report, text.ToString());
                File.WriteAllText(_report + ".detail", string.Join("\n", _script != null ? _script.Detail : new List<string>()) + "\n");
            }
            catch (Exception error)
            {
                Debug.LogError("[Trace] The trace could not be written: " + error.Message);
            }

            Debug.Log("[Trace] " + _report);

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(_errors.Count == 0 ? 0 : 1);
#endif
        }
    }
}
