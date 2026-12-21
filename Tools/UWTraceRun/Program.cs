using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SESSION TRACE WITHOUT UNITY (cleanup plan 2, phase G step G-f4c-2, 2026-12-20; D177 (a), D178 (a)): the same
    /// minute and a half the player's run plays (UWSessionTraceRun), here over the game facade (UWGameFacade) alone - a copy
    /// of the save started after the program time the player's run spends in its menus, the frames it lets pass before
    /// its script (the world's first frame and the 60 to settle), the holds let go, then the core's script (UWTraceScript) frame by frame at the fixed sixtieth.
    ///
    /// THE FILE: trace-&lt;game&gt;.txt in the player's form - the header, the start, the state line of every second and the
    /// lines said ("said NN: ... | ..."), and the .detail beside it. What only the player's run has is not here (D181
    /// (a)): the frames the world took to come up (written as 0), the sounds, the pictures and UWR.json beside the save.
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

        public static int Main(string[] psArgs)
        {
            if (psArgs.Length < 3)
            {
                Console.Error.WriteLine("Usage: uwtracerun <installation or DATA folder> <uw1|uw2> <save folder> [<report file>]");
                return 2;
            }

            bool lbUw2 = string.Equals(psArgs[1], "uw2", StringComparison.OrdinalIgnoreCase);
            IUWGameProfile lOGame = lbUw2 ? UWGameProfiles.Uw2 : UWGameProfiles.Uw1;
            string lsSource = psArgs[2];
            string lsReport = psArgs.Length > 3 ? psArgs[3]
                : Path.Combine(Path.GetTempPath(), "UnderworldRevisitedTrace", "trace-" + (lbUw2 ? "uw2" : "uw1") + "-headless.txt");
            string lsData = DataPath.Resolve(psArgs[0], lOGame, out string lsError);

            if (lsData == null)
            {
                Console.Error.WriteLine(lsError);
                return 2;
            }

            Run lORun = new Run(lbUw2, lsSource);
            lORun.Play(lsData, lOGame);
            lORun.Write(lsReport);
            Console.WriteLine(lsReport);

            return lORun.Failed ? 1 : 0;
        }

        /// <summary>One game's run: the facade, the script, the lines said, the file.</summary>
        private sealed class Run : IUWTraceScene
        {
            private readonly bool mbUw2;

            private readonly string msSource;

            private readonly List<string> mOLines = new List<string>();

            private readonly List<string> mOSaid = new List<string>();

            private UWGameFacade mOFacade;

            private UWTraceScript mOScript;

            public Run(bool pbUw2, string psSource)
            {
                mbUw2 = pbUw2;
                msSource = psSource;
            }

            public bool Failed { get; private set; }

            public void Play(string psData, IUWGameProfile pOGame)
            {
                string lsRoot = Path.Combine(Path.GetTempPath(), "UnderworldRevisitedTraceRun", mbUw2 ? "uw2" : "uw1");

                if (Directory.Exists(lsRoot))
                    Directory.Delete(lsRoot, true);

                string lsSave = Path.Combine(lsRoot, "SAVE1");

                if (string.IsNullOrEmpty(msSource) || !File.Exists(Path.Combine(msSource, "LEV.ARK")))
                {
                    fFail("FAILED: no save folder given or no LEV.ARK in it");
                    return;
                }

                fCopySave(msSource, lsSave);

                // The combat log on, as the player's run has it (its COMBAT.GZ is in the save).
                UWProgramRun.Current.CombatLogOn = true;
                UWProgramRun.Current.CombatLogForced = true;

                // The program's timer before the load: the player's run spends MenuFrames in its menus first, and the first
                // game's player tick counts the program's time since its last tick (UWProgramRun.TimerTicks; PlayerUpdateTick
                // keeps it in a global of the program).
                UWSessionClock lOMenuClock = new UWSessionClock();

                for (int liFrame = 0; liFrame < MenuFrames; liFrame++)
                {
                    lOMenuClock.BeginFrame(UWTraceScript.FrameSeconds, false, false);
                    UWProgramRun.Current.TimerTicks += lOMenuClock.FrameRawTicks;
                }

                mOFacade = UWGameFacade.Start(psData, lsSave, pOGame, UWTraceScript.Seed, mOSaid.Add, out string lsError);

                if (mOFacade == null)
                {
                    fFail("FAILED: " + lsError);
                    return;
                }

                try
                {
                    for (int liFrame = 0; liFrame < FramesBeforeScript; liFrame++)
                        mOFacade.Frame(UWTraceScript.FrameSeconds, null);

                    mOScript = new UWTraceScript(mOFacade.Session, mbUw2, lsRoot, this);
                    mOLines.Add("world up after 0 frames; " + mOScript.Begin());
                    UWClockHolds.ReleaseAll();

                    for (int liFrame = 0; liFrame < mOScript.Frames; liFrame++)
                    {
                        mOScript.BeforeFrame(liFrame);
                        mOFacade.Frame(UWTraceScript.FrameSeconds, mOScript.Input);
                        mOScript.AfterFrame(liFrame);
                    }
                }
                catch (Exception lOError)
                {
                    fAdd("STOPPED by " + lOError.GetType().Name + ": " + lOError.Message);
                    Console.Error.WriteLine(lOError);
                    Failed = true;
                }
                finally
                {
                    mOScript?.End();
                    mOFacade.End();
                }
            }

            private void fFail(string psLine)
            {
                mOLines.Add(psLine);
                Failed = true;
            }

            private void fAdd(string psLine)
            {
                if (mOScript != null)
                    mOScript.Lines.Add(psLine);
                else
                    mOLines.Add(psLine);
            }

            /// <summary>The save's files, those with a tilde first (UWSmokeRun.CopySaveFolder).</summary>
            private static void fCopySave(string psFrom, string psTo)
            {
                Directory.CreateDirectory(psTo);

                string[] lsFiles = Directory.GetFiles(psFrom);

                foreach (bool lbTilde in new[] { true, false })
                    foreach (string lsFile in lsFiles)
                    {
                        string lsName = Path.GetFileName(lsFile);

                        if (lsName.IndexOf('~') >= 0 == lbTilde)
                            File.Copy(lsFile, Path.Combine(psTo, lsName), true);
                    }
            }

            public void Write(string psReport)
            {
                StringBuilder lOText = new StringBuilder();

                lOText.Append("Underworld Revisited session trace, ").Append(mbUw2 ? "UW2" : "UW1").Append(", without Unity\n");
                lOText.Append("Save: ").Append(msSource ?? "(none)").Append('\n');

                foreach (string lsLine in mOLines)
                    lOText.Append(lsLine).Append('\n');

                if (mOScript != null)
                    foreach (string lsLine in mOScript.Lines)
                        lOText.Append(lsLine).Append('\n');

                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(psReport)));
                File.WriteAllText(psReport, lOText.ToString());
                File.WriteAllText(psReport + ".detail", string.Join("\n", mOScript != null ? mOScript.Detail : new List<string>()) + "\n");
            }

            // ------------------------------------------------- IUWTraceScene: nothing drawn, nothing heard

            void IUWTraceScene.PlayerPlaced()
            {
            }

            bool IUWTraceScene.WorldInputBlocked => false;

            void IUWTraceScene.FightChanged(bool pbFight)
            {
            }

            /// <summary>The save's switches, as the player's start hands them to its options (UWSoundOptions.ApplyFromSave).</summary>
            bool IUWTraceScene.SoundEnabled => mbUw2 ? UWPlayerRecordUw2.SoundOn(mOFacade.Session.PlayerState.Record.FileUw2)
                : mOFacade.Session.PlayerState.Record.CharacterUw1.SoundEnabled;

            bool IUWTraceScene.MusicEnabled => mbUw2 ? UWPlayerRecordUw2.MusicOn(mOFacade.Session.PlayerState.Record.FileUw2)
                : mOFacade.Session.PlayerState.Record.CharacterUw1.MusicEnabled;

            void IUWTraceScene.SavedTo(string psFolder)
            {
            }

            void IUWTraceScene.SecondEnded(int piSecond)
            {
                if (mOSaid.Count == 0)
                    return;

                fAdd("said " + piSecond.ToString("D2") + ": " + string.Join(" | ", mOSaid).Replace("\n", " ").Replace("\r", ""));
                mOSaid.Clear();
            }
        }
    }
}
