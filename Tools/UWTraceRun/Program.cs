using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SESSION TRACE WITHOUT UNITY: the same
    /// minute and a half the player's run plays (UWSessionTraceRun), here over the game facade (UWGameFacade) alone - a copy
    /// of the save started after the program time the player's run spends in its menus, the frames it lets pass before
    /// its script (the world's first frame and the 60 to settle), the holds let go, then the core's script (UWTraceScript) frame by frame at the fixed sixtieth.
    ///
    /// THE FILE: trace-&lt;game&gt;.txt in the player's form - the header, the start, the state line of every second and the
    /// lines said ("said NN: ... | ..."), and the .detail beside it. What only the player's run has is not here:
    /// the frames the world took to come up (written as 0), the sounds, the pictures and UWR.json beside the save.
    ///
    /// Usage: uwtracerun &lt;installation or DATA folder&gt; &lt;uw1|uw2&gt; &lt;save folder&gt; [&lt;report file&gt;]
    /// </summary>
    public static class Program
    {
        /// <summary>The player's run waits this many frames after the world came up (UWSessionTraceRun.SettleFrames), and
        /// the world takes one frame there (its trace's "world up after 1 frames").</summary>
        private const int FramesBeforeScript = 1 + 60;

        /// <summary>The frames the player's run spends with a session before it loads the save (UWSessionTraceRun: 30, then
        /// 90 after the scene's reload, and the frame that asks for the load; found equal to the player's trace T10, whose
        /// first game's player tick wrote the record in the same frames then).</summary>
        private const int MenuFrames = 30 + 90 + 1;

        public static int Main(string[] args)
        {
            if (args.Length < 3)
            {
                Console.Error.WriteLine("Usage: uwtracerun <installation or DATA folder> <uw1|uw2> <save folder> [<report file>]");
                return 2;
            }

            bool isUw2 = string.Equals(args[1], "uw2", StringComparison.OrdinalIgnoreCase);
            IUWGameProfile game = isUw2 ? UWGameProfiles.Uw2 : UWGameProfiles.Uw1;
            string source = args[2];
            string report = args.Length > 3 ? args[3]
                : Path.Combine(Path.GetTempPath(), "UnderworldRevisitedTrace", "trace-" + (isUw2 ? "uw2" : "uw1") + "-headless.txt");
            string data = DataPath.Resolve(args[0], game, out string error);

            if (data == null)
            {
                Console.Error.WriteLine(error);
                return 2;
            }

            Run run = new Run(isUw2, source);
            run.Play(data, game);
            run.Write(report);
            Console.WriteLine(report);

            return run.Failed ? 1 : 0;
        }

        /// <summary>One game's run: the facade, the script, the lines said, the file.</summary>
        private sealed class Run : IUWTraceScene
        {
            private readonly bool _isUw2;

            private readonly string _source;

            private readonly List<string> _lines = new List<string>();

            private readonly List<string> _said = new List<string>();

            private UWGameFacade _facade;

            private UWTraceScript _script;

            public Run(bool isUw2, string source)
            {
                _isUw2 = isUw2;
                _source = source;
            }

            public bool Failed { get; private set; }

            public void Play(string data, IUWGameProfile game)
            {
                string root = Path.Combine(Path.GetTempPath(), "UnderworldRevisitedTraceRun", _isUw2 ? "uw2" : "uw1");

                if (Directory.Exists(root))
                    Directory.Delete(root, true);

                string save = Path.Combine(root, "SAVE1");

                if (string.IsNullOrEmpty(_source) || !File.Exists(Path.Combine(_source, "LEV.ARK")))
                {
                    Fail("FAILED: no save folder given or no LEV.ARK in it");
                    return;
                }

                CopySave(_source, save);

                // The combat log on, as the player's run has it (its COMBAT.GZ is in the save).
                UWProgramRun run = new UWProgramRun();

                run.CombatLogOn = true;
                run.Script.KeepsCombatLog = true;

                // The program's timer before the load: the player's run spends MenuFrames in its menus first, and the first
                // game's player tick counts the program's time since its last tick (UWProgramRun.TimerTicks; PlayerUpdateTick
                // keeps it in a global of the program).
                UWSessionClock menuClock = new UWSessionClock();

                for (int frame = 0; frame < MenuFrames; frame++)
                {
                    menuClock.BeginFrame(UWTraceScript.FrameSeconds, false, false);
                    run.TimerTicks += menuClock.FrameRawTicks;
                }

                _facade = UWGameFacade.Start(data, save, game, UWTraceScript.Seed, _said.Add, out string error, run);

                if (_facade == null)
                {
                    Fail("FAILED: " + error);
                    return;
                }

                try
                {
                    for (int frame = 0; frame < FramesBeforeScript; frame++)
                        _facade.Frame(UWTraceScript.FrameSeconds, null);

                    _script = new UWTraceScript(_facade.Session, _isUw2, root, this);
                    _lines.Add("world up after 0 frames; " + _script.Begin());
                    run.ClockHolds.ReleaseAll();

                    for (int frame = 0; frame < _script.Frames; frame++)
                    {
                        _script.BeforeFrame(frame);
                        _facade.Frame(UWTraceScript.FrameSeconds, _script.Input);
                        _script.AfterFrame(frame);
                    }
                }
                catch (Exception exception)
                {
                    Add("STOPPED by " + exception.GetType().Name + ": " + exception.Message);
                    Console.Error.WriteLine(exception);
                    Failed = true;
                }
                finally
                {
                    _script?.End();
                    _facade.End();
                }
            }

            private void Fail(string line)
            {
                _lines.Add(line);
                Failed = true;
            }

            private void Add(string line)
            {
                if (_script != null)
                    _script.Lines.Add(line);
                else
                    _lines.Add(line);
            }

            /// <summary>The save's files, those with a tilde first (UWTestRunTools.CopySaveFolder).</summary>
            private static void CopySave(string from, string to)
            {
                Directory.CreateDirectory(to);

                string[] files = Directory.GetFiles(from);

                foreach (bool tilde in new[] { true, false })
                    foreach (string file in files)
                    {
                        string name = Path.GetFileName(file);

                        if (name.IndexOf('~') >= 0 == tilde)
                            File.Copy(file, Path.Combine(to, name), true);
                    }
            }

            public void Write(string report)
            {
                StringBuilder text = new StringBuilder();

                text.Append("Underworld Revisited session trace, ").Append(_isUw2 ? "UW2" : "UW1").Append(", without Unity\n");
                text.Append("Save: ").Append(_source ?? "(none)").Append('\n');

                foreach (string line in _lines)
                    text.Append(line).Append('\n');

                if (_script != null)
                    foreach (string line in _script.Lines)
                        text.Append(line).Append('\n');

                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(report)));
                File.WriteAllText(report, text.ToString());
                File.WriteAllText(report + ".detail", string.Join("\n", _script != null ? _script.Detail : new List<string>()) + "\n");
            }

            // ------------------------------------------------- IUWTraceScene: nothing drawn, nothing heard

            void IUWTraceScene.PlayerPlaced()
            {
            }

            bool IUWTraceScene.WorldInputBlocked => false;

            /// <summary>The save's switches, as the player's start hands them to its options (UWSoundOptions.ApplyFromSave).</summary>
            bool IUWTraceScene.SoundEnabled => _facade.Session.PlayerState.Record.File.SoundOn;

            bool IUWTraceScene.MusicEnabled => _facade.Session.PlayerState.Record.File.MusicOn;

            void IUWTraceScene.SavedTo(string folder)
            {
            }

            void IUWTraceScene.SecondEnded(int second)
            {
                if (_said.Count == 0)
                    return;

                Add("said " + second.ToString("D2") + ": " + string.Join(" | ", _said).Replace("\n", " ").Replace("\r", ""));
                _said.Clear();
            }
        }
    }
}
