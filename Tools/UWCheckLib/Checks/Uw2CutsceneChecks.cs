using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S CUTSCENES (UWCutsceneRunnerUw2): every shipped script read to its end
    /// by the second game's table, and every cutscene run headless to its end - the files it opens, the records it
    /// draws, how long it takes, as uw2 gfx/CUTS.C's player gives them.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>A host that reads the CUTS folder and PALS.DAT, speaks nothing and notes the subtitles.</summary>
        private sealed class CutsceneHostUw2 : IUWCutscenePortUw2
        {
            public string CutsPath;

            public string DataPath;

            public readonly List<string> Log = new List<string>();

            public UWCutscene OpenAnimation(string fileName)
            {
                string path = Path.Combine(CutsPath, fileName);

                return File.Exists(path) ? new UWCutscene(path) : null;
            }

            public byte[] LoadBack(int number)
            {
                string path = Path.Combine(CutsPath, "LBACK" + System.Convert.ToString(number, 8).PadLeft(3, '0') + ".BYT");

                return File.Exists(path) ? File.ReadAllBytes(path) : null;
            }

            public byte[] LoadQuickPalette(int number)
            {
                string path = Path.Combine(DataPath, "PALS.DAT");

                if (!File.Exists(path))
                    return null;

                byte[] all = File.ReadAllBytes(path);

                if ((number + 1) * 0x300 > all.Length)
                    return null;

                byte[] palette = new byte[0x300];

                System.Array.Copy(all, number * 0x300, palette, 0, 0x300);

                return palette;
            }

            public bool StartSpeech(int voice)
            {
                Log.Add("speech " + voice);

                return false;
            }

            public bool IsSpeechPlaying => false;

            public void StopSpeech()
            {
            }

            public void Music(int theme)
            {
                Log.Add("music " + theme);
            }

            public void DrawText(UWCutsceneScreenUw2 screen, string text, int colour)
            {
                Log.Add("text " + colour);
            }
        }

        private void CheckUw2Cutscenes(CheckContext context)
        {
            Check.Group("UW2 cutscenes: the scripts by the second game's table, every cutscene run to its end");

            // dream (SKILLS.C): the latest due castle dream not yet seen; none due, the roll; a seen one rolls nothing.
            UWPlayerRecordUw2 file = UWPlayerRecordUw2.NewWithoutSave();
            int none = file.Story.PickDream(0, n => 1);
            file.SetXClock(UWStoryRulesUw2.CastleClock, 10);
            int due = file.Story.PickDream(0, n => 1);
            file.Story.MarkDreamShown(due);
            int next = file.Story.PickDream(0, n => 1);
            file.Story.MarkDreamShown(1);
            file.Story.MarkDreamShown(0);
            List<int> asked = new List<int>();
            int rolled = file.Story.PickDream(1, n => { asked.Add(n); return asked.Count == 1 ? 0 : 1; });
            file.Story.MarkDreamShown(rolled);
            int seen = file.Story.PickDream(1, n => n == 8 ? 0 : 1);

            Check.Str("dreams: none due, roll missed | castle clock 10: dream 2, then 1, | none due: the roll of 8 hits, dream 5 | 5 seen: none | flags",
                none + " | " + due + " " + next + " | " + string.Join(",", asked) + " " + rolled + " | " + seen + " | "
                + file.Record[UWStoryRulesUw2.DreamFlagsOffset].ToString("X2"),
                "-1 | 2 1 | 8,3 5 | -1 | 27");

            // cs_check: quest 143 holds the cutscene plus one, taken once.
            file.SetQuest(UWStoryRulesUw2.PendingCutsceneQuest, 3);
            int taken = file.Story.TakePendingCutscene();
            int again = file.Story.TakePendingCutscene();

            Check.Str("cs_check: quest 143 = 3 gives the ending (2), then nothing", taken + " " + again, "2 -1");

            string data = context.Uw2DataPath;

            if (data == null)
                return;

            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);
            string cuts = Path.Combine(Path.GetDirectoryName(import.GameData.DataPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)), "CUTS");
            List<string> bad = new List<string>();
            int scripts = 0;

            foreach (string scriptPath in Directory.GetFiles(cuts, "CS*.N00"))
            {
                UWCutsceneScript script = new UWCutsceneScript(scriptPath, UWGame.Uw2);

                scripts++;

                if (!script.IsLoaded || script.UnreadBytes != 0)
                    bad.Add(Path.GetFileName(scriptPath) + ":" + script.UnreadBytes);
            }

            Check.Str("the shipped scripts read to their end | the ones that do not", scripts + " | " + string.Join(" ", bad), "18 | ");

            // What the second game's recordings say (UWCutsceneSpoken, UW2 entries): each check value is the game's
            // string's and the subtitle changes; the first castle dream's last line and the fourth's two.
            List<string> spokenWrong = new List<string>();
            int spoken = 0;

            foreach (UWCutsceneSpoken.Change change in UWCutsceneSpoken.Changes)
            {
                if (change.Game != UWGame.Uw2)
                    continue;

                spoken++;

                string game = import.GameData.Strings.Line(UWDataImport.Audio.UWSound.SpeechStringBlock + change.Cutscene, change.Index + 1, string.Empty).Trim();

                if (UWCutsceneSpoken.Check(game) != change.WrittenCheck)
                    spokenWrong.Add(change.Cutscene + ":" + change.Index + " check " + UWCutsceneSpoken.Check(game).ToString("X8"));
                else if (UWCutsceneSpoken.Subtitle(UWGame.Uw2, change.Cutscene, change.Index, game) == game)
                    spokenWrong.Add(change.Cutscene + ":" + change.Index + " not changed");
            }

            string wish = UWCutsceneSpoken.Subtitle(UWGame.Uw2, 24, 3, import.GameData.Strings.Line(UWDataImport.Audio.UWSound.SpeechStringBlock + 24, 4, string.Empty).Trim());
            string patience = UWCutsceneSpoken.Subtitle(UWGame.Uw2, 27, 0, import.GameData.Strings.Line(UWDataImport.Audio.UWSound.SpeechStringBlock + 27, 1, string.Empty).Trim());
            string away = UWCutsceneSpoken.Subtitle(UWGame.Uw2, 27, 1, import.GameData.Strings.Line(UWDataImport.Audio.UWSound.SpeechStringBlock + 27, 2, string.Empty).Trim());

            Check.Str("UW2 spoken lines (" + spoken + "): each matches the game's string and is changed | the dreams' changed lines; the first game's cutscene 24 untouched",
                string.Join(", ", spokenWrong) + " | " + wish.StartsWith("As it is said on your world, wish thou") + " "
                + patience.StartsWith("Patience, Avatar, I shall") + " [" + away + "] " + (UWCutsceneSpoken.Subtitle(UWGame.Uw1, 24, 3, "Wish thou wert here") == "Wish thou wert here"),
                " | True True [] True");

            // Each cutscene headless, a 60th of a second a step, at most ten minutes.
            int[] cutscenes = { 9, 0, 1, 10, 24, 28, 0x103 };
            List<string> runs = new List<string>();

            foreach (int cutscene in cutscenes)
            {
                UWCutsceneScript script = new UWCutsceneScript(Path.Combine(cuts, UWCutscene.FileName(cutscene, 0)), UWGame.Uw2);
                CutsceneHostUw2 host = new CutsceneHostUw2 { CutsPath = cuts, DataPath = import.GameData.DataPath };
                Session.Random.Reseed(7);
                UWCutsceneRunnerUw2 runner = new UWCutsceneRunnerUw2(cutscene, script, import.GameData.Texts, host, new byte[0x300], true, false, Session.PresentationRandom);
                bool running = runner.Start();
                int steps = 0;

                while (running && steps < 60 * 600)
                {
                    running = runner.Tick(1f / 60f);
                    steps++;
                }

                if (cutscene == 0)
                    Check.Pass("UW2 intro's files", string.Join(" ", runner.FilesOpened));

                runs.Add(cutscene.ToString("X") + ": " + runner.FilesOpened.Count + " files " + runner.RecordsDrawn + " records "
                    + (int)(runner.Ticks / UWCutsceneRunnerUw2.TicksPerSecond) + "s" + (running ? " NOT ENDED" : string.Empty));
            }

            // Reasoned against the scripts: the title 37 frames at 4 a second with its fades, the intro's 13 files, the credits' 48
            // frames at 1 a second, a dream's 40 frames at 3, the final death's first file and its second eleven times over (the
            // loop of 10) and once to its end.
            Check.Str("UW2 cutscene runs: files opened, records drawn, seconds", string.Join(" | ", runs),
                "9: 1 files 25 records 10s | 0: 13 files 354 records 90s | 1: 5 files 57 records 14s | A: 1 files 22 records 49s | 18: 1 files 1 records 17s | 1C: 1 files 1 records 8s | 103: 12 files 95 records 12s");
        }
    }
}
