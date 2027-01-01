using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The cutscene interpreter without an engine, UWCutsceneRunner. The data-free group plays small scripts written
    /// here and states what the segment model does with them (lengths, 999 entries, repeats, the
    /// click rules, the holds, the fades, the file increment); the data group plays the game's own
    /// scripts at a steady 60 frames a second and pins what comes when.
    ///
    /// The click rules are the original's (skip targets, hidden frames, 0x0B, the debounce; a click
    /// while a recording plays counts). Clicked runs of the intro, the first dream and the end
    /// sequence are pinned as well.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const float CutsceneTickSeconds = 1f / 60f;

        private const int CutsceneCueLineLimit = 400;

        /// <summary>FNV-1a, 64 bits, over the characters.</summary>
        private static string CutsceneDigest(string text)
        {
            ulong hash = 14695981039346656037UL;

            for (int at = 0; at < text.Length; at++)
            {
                hash ^= text[at];
                hash *= 1099511628211UL;
            }

            return hash.ToString("x16");
        }

        /// <summary>A control script from words: frame, command, arguments, ... - written to a
        /// scratch file because UWCutsceneScript reads files only.</summary>
        private static UWCutsceneScript CutsceneScript(params int[] words)
        {
            string file = Path.GetTempFileName();

            try
            {
                byte[] bytes = new byte[words.Length * 2];

                for (int at = 0; at < words.Length; at++)
                {
                    bytes[at * 2] = (byte)(words[at] & 0xFF);
                    bytes[(at * 2) + 1] = (byte)((words[at] >> 8) & 0xFF);
                }

                File.WriteAllBytes(file, bytes);

                return new UWCutsceneScript(file, UWGame.Uw1);
            }
            finally
            {
                File.Delete(file);
            }
        }

        /// <summary>Plays a script as UWIntroPlayer does: the first animation file is opened
        /// before the start (Prepare), then one Tick per 60th of a second; a click arrives
        /// before the Tick of its frame, as Update collects it before the coroutine runs.
        /// Returns the frame the script ended in, or -1 if it ran past maxTicks.</summary>
        private static int PlayCutscene(CutsceneRecorder recorder, int cutscene, UWCutsceneScript script,
            UWStrings strings, int maxTicks, params int[] clickTicks)
        {
            UWCutscene first = recorder.OpenAnimation(UWCutsceneRunner.GetFirstAnimationFile(cutscene));
            UWCutsceneRunner runner = new UWCutsceneRunner(cutscene, script, first, new UWGameTexts(strings, UWGameProfiles.Uw1), recorder,
                recorder.Timing ?? new UWCutsceneRunner.Timing(), new UWGameSession(UWGameProfiles.Uw1, 7));

            recorder.Runner = runner;

            bool running = runner.Start();
            int tick = 0;

            while (running && tick < maxTicks)
            {
                tick++;

                if (Array.IndexOf(clickTicks, tick) >= 0)
                    runner.RequestAdvance();

                running = runner.Tick(CutsceneTickSeconds);
            }

            return running ? -1 : tick;
        }

        // Commands as the script stores them (UWCutsceneScript.Command).
        private const int CsShowText = 0x00, CsPause = 0x03, CsSkip = 0x04, CsSetFrame = 0x05, CsEnd = 0x06, CsRepeat = 0x07,
            CsOpen = 0x08, CsFadeOut = 0x09, CsFadeIn = 0x0A, CsJump = 0x0B, CsTextAndPlay = 0x0D, CsHold = 0x0E, CsChime = 0x0F;

        private static void CheckCutsceneRunner()
        {
            Check.Group("Cutscene runner (UWCutsceneRunner - cleanup step 8.7)");

            // Where and with what a cutscene plays.
            Check.Int("cutscene: the intro brings no music of its own", UWCutsceneRunner.GetMusicTheme(0), -1);
            Check.Int("cutscene: the end sequence starts theme 4", UWCutsceneRunner.GetMusicTheme(1), 4);
            Check.Int("cutscene: ... and so does 3", UWCutsceneRunner.GetMusicTheme(3), 4);
            Check.Int("cutscene: the title does not", UWCutsceneRunner.GetMusicTheme(9), -1);
            Check.Bool("cutscene: 0xFF full screen", UWCutsceneRunner.PlaysInViewport(0xFF), false);
            Check.Bool("cutscene: 0x100 in the viewport", UWCutsceneRunner.PlaysInViewport(0x100), true);
            Check.Str("cutscene: the first dream's script is CS030.N00 (octal)", UWCutsceneRunner.GetScriptFile(24), "CS030.N00");
            Check.Str("cutscene: the final death starts with CS403.N01", UWCutsceneRunner.GetFirstAnimationFile(0x103), "CS403.N01");
            Check.Int("cutscene: the subtitles of the end sequence are block 0xC01", UWCutsceneRunner.GetSpeechBlock(1), 0xC01);

            // Without animation files every segment runs at the fallback rate, six a second.
            CutsceneRecorder recorder = new CutsceneRecorder();
            int end = PlayCutscene(recorder, 0x20,
                CutsceneScript(0, CsShowText, 240, 5, 3, CsSetFrame, 0, 0, CsEnd), null, 1000);

            Check.Int("segment: the frame-set's number is its length, 3 frames at 6 a second end at tick 30", end, 30);
            Check.Seq("segment: frames 0 to 2 shown, no frame 3", recorder.Frames.ToArray(), new[] { 0, 1, 2 });
            Check.Str("segment: the line at once, the next file after the segment",
                recorder.CueLine, "miss CS040.N01@0 | line 5 c240 1.5s@0 | miss CS040.N02@500");
            Check.Bool("segment: no fade-in in the script, so it starts bright",
                recorder.Brightness.Count == 1 && recorder.Brightness[0] == 1f, true);

            // THE CLICK RULES, the original's: a frame wait is never cut
            // short. Without a skip target ahead, a click in a segment WITHOUT a line ends it there
            // (the title, the anvil); in one WITH a line it does nothing outside a hold.
            // Clicks count 0x40 PIT ticks (15 ticks here) after the start.
            recorder = new CutsceneRecorder();
            end = PlayCutscene(recorder, 0x20,
                CutsceneScript(0, CsShowText, 240, 5, 3, CsSetFrame, 0, 3, CsSetFrame, 0, 0, CsEnd), null, 1000, 17);
            Check.Int("click: a line segment without a target plays on, the next one too", end, 60);
            Check.Seq("click: ... frames 0, 1, 2 twice", recorder.Frames.ToArray(), new[] { 0, 1, 2, 0, 1, 2 });

            recorder = new CutsceneRecorder();
            end = PlayCutscene(recorder, 0x20,
                CutsceneScript(0, CsChime, 3, CsSetFrame, 0, 3, CsSetFrame, 0, 0, CsEnd), null, 1000, 17);
            Check.Int("click: a silent segment ends at the next frame, the next one plays in full", end, 50);
            Check.Seq("click: ... frames 0, 1, 2 then 0, 1, 2", recorder.Frames.ToArray(), new[] { 0, 1, 2, 0, 1, 2 });

            recorder = new CutsceneRecorder();
            end = PlayCutscene(recorder, 0x20,
                CutsceneScript(0, CsChime, 3, CsSetFrame, 0, 3, CsSetFrame, 0, 0, CsEnd), null, 1000, 5);
            Check.Int("click: debounce, a click 5 ticks after the start does not count", end, 60);

            // Opcode 4 sets the skip target: a click after a frame's wait runs the frames up to it
            // hidden - no frame, no wait, but their commands (the chime, the line) - and the picture
            // goes on from the target. The fade-in (rate 0) opens the gate.
            int[] skipScript = { 0, CsFadeIn, 0, 1, CsShowText, 240, 5, 1, CsSkip, 6, 3, 3, CsChime, 5, CsShowText, 240, 6,
                8, CsSetFrame, 0, 0, CsEnd };

            recorder = new CutsceneRecorder();
            end = PlayCutscene(recorder, 0x20, CutsceneScript(skipScript), null, 1000);
            Check.Int("skip: no click, no change (speech output, so no hold)", end, 80);
            Check.Seq("skip: ... frames 0 to 7", recorder.Frames.ToArray(), new[] { 0, 1, 2, 3, 4, 5, 6, 7 });

            recorder = new CutsceneRecorder();
            end = PlayCutscene(recorder, 0x20, CutsceneScript(skipScript), null, 1000, 25);
            Check.Int("skip: a click in frame 2's wait jumps to frame 6 after it", end, 50);
            Check.Seq("skip: ... frames 0, 1, 2 then 6, 7", recorder.Frames.ToArray(), new[] { 0, 1, 2, 6, 7 });
            Check.Str("skip: ... the hidden frames' chime and line still run, at the jump", recorder.CueLine,
                "miss CS040.N01@0 | line 5 c240 1.5s@167 | chime@500 | line 6 c240 1.5s@500 | miss CS040.N02@833");

            int[] skipUnfaded = new int[skipScript.Length - 3];

            Array.Copy(skipScript, 3, skipUnfaded, 0, skipUnfaded.Length);
            recorder = new CutsceneRecorder();
            end = PlayCutscene(recorder, 0x20, CutsceneScript(skipUnfaded), null, 1000, 25);
            Check.Int("skip: never faded in, the click is dropped (show_anm: fade47 == -2)", end, 80);

            recorder = new CutsceneRecorder();
            recorder.Timing = new UWCutsceneRunner.Timing { SpeechOutput = false };
            end = PlayCutscene(recorder, 0x20,
                CutsceneScript(0, CsFadeIn, 0, 1, CsSkip, 6, 2, 8, CsSetFrame, 0, 0, CsEnd), null, 1000);
            Check.Int("skip: without speech output frame 5 also holds 2 seconds (80 + 120 ticks)", end, 200);

            // A click during a fade-in counts for the target set after it in the same frame: the
            // original fades after the frame's opcodes and polls the input after the fade.
            recorder = new CutsceneRecorder();
            end = PlayCutscene(recorder, 0x20,
                CutsceneScript(1, CsFadeIn, 1, 1, CsSkip, 5, 0, 7, CsSetFrame, 0, 0, CsEnd), null, 1000, 20);
            Check.Seq("skip: a click during the fade-in jumps after frame 1", recorder.Frames.ToArray(), new[] { 0, 1, 5, 6 });

            // A click while a recording plays counts (the deliberate deviation): the jump as without
            // speech.
            recorder = new CutsceneRecorder();
            PlayCutscene(recorder, 0x20,
                CutsceneScript(0, CsFadeIn, 0, 1, CsTextAndPlay, 241, 1, 4, 1, CsSkip, 5, 0, 7, CsSetFrame, 0, 0, CsEnd), null, 1000, 25);
            Check.Seq("speech: a click while the recording plays jumps all the same", recorder.Frames.ToArray(), new[] { 0, 1, 2, 5, 6 });

            // SUBTITLES WITH THE RECORDINGS (the setting CutsceneSubtitles): Auto where the
            // language's game texts hold a row of the cutscene's block (0x0C00 + its number).
            UWGameTextPack introPack = UWGameTextPack.Parse("3072\t1\tEndlich schläfst du.\n");
            UWGameTextPack otherPack = UWGameTextPack.Parse("3073\t1\tAnders.\n");

            Check.Str("subtitles: Auto with the intro translated, with another cutscene's, without a pack; Off; On",
                UWCutsceneSubtitles.WithSpeech(UWCutsceneSubtitlesEnum.Auto, 0, introPack) + " "
                + UWCutsceneSubtitles.WithSpeech(UWCutsceneSubtitlesEnum.Auto, 0, otherPack) + " "
                + UWCutsceneSubtitles.WithSpeech(UWCutsceneSubtitlesEnum.Auto, 0, null) + " "
                + UWCutsceneSubtitles.WithSpeech(UWCutsceneSubtitlesEnum.Off, 0, introPack) + " "
                + UWCutsceneSubtitles.WithSpeech(UWCutsceneSubtitlesEnum.On, 0, null), "True False False False True");

            // A repeat makes the frame after it the target: a click ends the repeats and runs on.
            recorder = new CutsceneRecorder();
            PlayCutscene(recorder, 0x20, CutsceneScript(0, CsFadeIn, 0, 2, CsRepeat, 3, 4, CsSetFrame, 0, 0, CsEnd), null, 1000, 25);
            Check.Seq("repeat: a click in the first repeat skips the rest to frame 3", recorder.Frames.ToArray(), new[] { 0, 1, 2, 3 });

            // 0x0B jumps by itself: to the frame before its argument, hidden, so the picture goes on
            // with the argument's frame - unless that is the next frame anyway.
            recorder = new CutsceneRecorder();
            end = PlayCutscene(recorder, 0x20, CutsceneScript(1, CsJump, 5, 3, CsChime, 7, CsSetFrame, 0, 0, CsEnd), null, 1000);
            Check.Int("jump: from frame 1 to 5, three frames fewer", end, 40);
            Check.Seq("jump: ... frames 0, then 4 to 6", recorder.Frames.ToArray(), new[] { 0, 4, 5, 6 });
            Check.Str("jump: ... the hidden frame's chime runs", recorder.CueLine, "miss CS040.N01@0 | chime@167 | miss CS040.N02@667");

            recorder = new CutsceneRecorder();
            end = PlayCutscene(recorder, 0x20, CutsceneScript(1, CsJump, 2, 7, CsSetFrame, 0, 0, CsEnd), null, 1000);
            Check.Int("jump: to the next frame does nothing", end, 70);

            // Pause holds the picture for its argument in seconds; a click cuts it short and is used
            // up by it, so even a silent segment plays on.
            recorder = new CutsceneRecorder();
            end = PlayCutscene(recorder, 0x20,
                CutsceneScript(1, CsPause, 2, 3, CsSetFrame, 0, 0, CsEnd), null, 1000);
            Check.Int("pause: 2 seconds at frame 1, before it is shown (10 + 120 + 20 ticks)", end, 150);

            recorder = new CutsceneRecorder();
            end = PlayCutscene(recorder, 0x20,
                CutsceneScript(1, CsPause, 2, 3, CsSetFrame, 0, 0, CsEnd), null, 1000, 40);
            Check.Int("pause: a click ends the hold and is used up, the silent segment plays on", end, 60);

            // The debounce counts from the last click that counted: 10 ticks after it nothing, 20
            // ticks after it the next hold breaks.
            int[] twoPauses = { 0, CsShowText, 240, 5, 1, CsPause, 2, 2, CsPause, 2, 3, CsSetFrame, 0, 0, CsEnd };

            recorder = new CutsceneRecorder();
            end = PlayCutscene(recorder, 0x20, CutsceneScript(twoPauses), null, 1000, 20, 30);
            Check.Int("debounce: the second click 10 ticks later does not count", end, 160);

            recorder = new CutsceneRecorder();
            end = PlayCutscene(recorder, 0x20, CutsceneScript(twoPauses), null, 1000, 20, 40);
            Check.Int("debounce: ... 20 ticks later it does", end, 50);

            // 0x0E: with a recording the hold lasts until it has ended and then argument 2 seconds;
            // without one, argument 1 seconds.
            recorder = new CutsceneRecorder();
            end = PlayCutscene(recorder, 0x20,
                CutsceneScript(0, CsTextAndPlay, 241, 1, 4, 1, CsHold, 3, 1, 2, CsSetFrame, 0, 0, CsEnd), null, 1000);
            Check.Int("hold 0x0E: the recording's 2.5 s, then 1 s, then frame 1 (210 + 10 ticks)", end, 220);
            Check.Str("hold 0x0E: no subtitle while the recording speaks", recorder.CueLine,
                "miss CS040.N01@0 | voice 4@0 | line 1 c241 2.5s@0 | miss CS040.N02@3667");

            recorder = new CutsceneRecorder();
            end = PlayCutscene(recorder, 0x20,
                CutsceneScript(0, CsTextAndPlay, 241, 1, 5, 1, CsHold, 3, 1, 2, CsSetFrame, 0, 0, CsEnd), null, 1000);
            Check.Int("hold 0x0E: without a recording, 3 s (10 + 180 + 10 ticks)", end, 200);
            Check.Bool("hold 0x0E: ... the missing recording leaves the reading time", recorder.CueLine.Contains("voice 5 none@0 | line 1 c241 1.5s"), true);

            // Commands numbered 999 run after the segment's frames.
            recorder = new CutsceneRecorder();
            PlayCutscene(recorder, 0x20, CutsceneScript(2, CsSetFrame, 0, 999, CsChime, 0, CsEnd), null, 1000);
            Check.Str("999: the chime after both frames", recorder.CueLine, "miss CS040.N01@0 | chime@333 | miss CS040.N02@333");

            // Repeat-segment: from the segment's start up to its frame, argument + 1 times in total
            // (show_anm; the skulls of CS403 count 11 for 10 in DOSBox).
            recorder = new CutsceneRecorder();
            PlayCutscene(recorder, 0x20, CutsceneScript(2, CsRepeat, 3, 4, CsSetFrame, 0, 0, CsEnd), null, 1000);
            Check.Seq("repeat: four times 0 to 2, then on", recorder.Frames.ToArray(), new[] { 0, 1, 2, 0, 1, 2, 0, 1, 2, 0, 1, 2, 3 });

            // ... and the commands before it run once: the chime on frame 1 sounds on the first pass only.
            recorder = new CutsceneRecorder();
            PlayCutscene(recorder, 0x20, CutsceneScript(1, CsChime, 2, CsRepeat, 1, 4, CsSetFrame, 0, 0, CsEnd), null, 1000);
            Check.Int("repeat: a command before the repeat runs once", recorder.Cues.FindAll(cue => cue.StartsWith("chime")).Count, 1);

            // A fade-in: rate * 8 steps of at least 8 PIT ticks (1/32 s), so two ticks each here.
            recorder = new CutsceneRecorder();
            end = PlayCutscene(recorder, 0x20, CutsceneScript(0, CsFadeIn, 1, 1, CsSetFrame, 0, 0, CsEnd), null, 1000);
            Check.Int("fade: starts dark, 8 steps up to bright", recorder.Brightness.Count, 9);
            Check.Bool("fade: ... 0 first, 1 last", recorder.Brightness[0] == 0f && recorder.Brightness[8] == 1f, true);
            Check.Int("fade: 16 ticks of steps, then the frame (10 ticks)", end, 26);

            recorder = new CutsceneRecorder();
            PlayCutscene(recorder, 0x20, CutsceneScript(0, CsFadeOut, 0, 1, CsSetFrame, 0, 0, CsEnd), null, 1000);
            Check.Bool("fade: rate 0 switches at once", recorder.Brightness.Count == 2 && recorder.Brightness[1] == 0f, true);

            // Open-file names its file (octal); after a segment that opened one, no increment.
            recorder = new CutsceneRecorder();
            PlayCutscene(recorder, 0x20, CutsceneScript(1, CsOpen, 0x103, 2, 1, CsSetFrame, 0, 1, CsSetFrame, 0, 0, CsEnd),
                null, 1000);
            Check.Str("open-file: CS403.N02 by the script, then this one's N02", recorder.CueLine,
                "miss CS040.N01@0 | miss CS403.N02@167 | miss CS040.N02@333");

            // The automatic increment counts in octal: after .N07 come .N10, .N11 and .N12.
            List<int> words = new List<int>();

            for (int segment = 0; segment < 9; segment++)
                words.AddRange(new[] { 1, CsSetFrame, 0 });

            words.AddRange(new[] { 0, CsEnd });
            recorder = new CutsceneRecorder();
            PlayCutscene(recorder, 0x20, CutsceneScript(words.ToArray()), null, 1000);
            Check.Bool("open-file: ... N07, N10, N11, N12", recorder.CueLine.EndsWith(
                "miss CS040.N07@1000 | miss CS040.N10@1167 | miss CS040.N11@1333 | miss CS040.N12@1500"), true);
        }

        /// <summary>The CUTS folder with the control scripts: next to DATA, or in the save folder's
        /// installation (the GOG image holds the animations, UNDEROM1\CUTS the .N00 files).</summary>
        private static string FindCutsceneScripts(CheckContext context, string animations)
        {
            if (animations != null && File.Exists(Path.Combine(animations, UWCutsceneRunner.GetScriptFile(0))))
                return animations;

            string saves = string.IsNullOrEmpty(context.SavesPath) ? null : Path.Combine(context.SavesPath, "CUTS");

            return saves != null && File.Exists(Path.Combine(saves, UWCutsceneRunner.GetScriptFile(0))) ? saves : null;
        }

        private static void CheckCutsceneRunnerData(CheckContext context)
        {
            Check.Group("Cutscene runner on the game's scripts (UWCutsceneRunner - cleanup step 8.7)");

            string animations = DataPath.FindSiblingFolder(context.DataPath, "CUTS");
            string scripts = FindCutsceneScripts(context, animations);

            if (animations == null || scripts == null)
            {
                Check.Pass("cutscene scripts", "no CUTS folder with CS000.N00 next to DATA or under --saves");

                return;
            }

            UWStrings strings = context.Data.GameData.Strings;

            // What the recordings say (UWCutsceneSpoken): each change's check value is the game's string's,
            // its words to change are found, and the subtitle differs; raw and cleaned alike, a translated
            // line kept. No line of the game is written here - they come from the player's data.
            System.Collections.Generic.List<string> spokenWrong = new System.Collections.Generic.List<string>();
            int spoken = 0;
            string ghost = null;

            foreach (UWCutsceneSpoken.Change change in UWCutsceneSpoken.Changes)
            {
                // The second game's lines are checked against its strings (Uw2CutsceneChecks).
                if (change.Game != UWGame.Uw1)
                    continue;

                spoken++;

                string game = strings.Line(UWCutsceneRunner.GetSpeechBlock(change.Cutscene), change.Index + 1, string.Empty).Trim();
                string raw = UWCutsceneSpoken.Subtitle(UWGame.Uw1, change.Cutscene, change.Index, game);
                string clean = UWCutsceneSpoken.Subtitle(UWGame.Uw1, change.Cutscene, change.Index, UWTextLayout.CleanText(game));

                if (UWCutsceneSpoken.Check(game) != change.WrittenCheck)
                    spokenWrong.Add(change.Cutscene + ":" + change.Index + " check " + UWCutsceneSpoken.Check(game).ToString("X8"));
                else if (raw == game || clean == UWTextLayout.CleanText(game) || UWTextLayout.CleanText(raw) != clean)
                    spokenWrong.Add(change.Cutscene + ":" + change.Index + " not changed alike");

                if (change.Index == 5)
                    ghost = game;
            }

            Check.Str("spoken lines: each (" + spoken + ") matches the game's string and is changed raw and cleaned alike",
                string.Join(", ", spokenWrong), string.Empty);
            Check.Str("spoken lines: the ghost's line loses its last words; a translation kept",
                ghost == null ? "no line" : (UWCutsceneSpoken.Subtitle(UWGame.Uw1, 0, 5, ghost) == ghost.Replace(" upon us", string.Empty)) + " | "
                + UWCutsceneSpoken.Subtitle(UWGame.Uw1, 0, 5, "Mein Bruder."),
                "True | Mein Bruder.");

            Check.Bool("intro: the script fades in, so it starts dark",
                UWCutsceneRunner.ScriptFadesIn(new UWCutsceneScript(Path.Combine(scripts, "CS000.N00"), UWGame.Uw1)), true);
            Check.Bool("death: CS402 has no fade-in (it starts bright)",
                UWCutsceneRunner.ScriptFadesIn(new UWCutsceneScript(Path.Combine(scripts, "CS402.N00"), UWGame.Uw1)), false);

            // The intro without a click: the 0x0B jump hides frames 1 to 4 of CS000.N13 (it runs from frame 1 to 4 hidden),
            // and the erase (0x01, CS000 frames 24 and 100) adds its two cues.
            CheckCutscenePin(animations, scripts, strings, "intro", 0, null, 13947,
                "122 cues 0490cb2f52f3889e", "c01b260e49572be7");
            // The loop's count (argument + 1 passes, no command run again on the passes after the
            // first): the end sequence's line 12 starts once, the title's fade-in does not run on every
            // pass, the skulls flash 11 times.
            CheckCutscenePin(animations, scripts, strings, "end sequence", 1, null, 6375,
                "38 cues e567addb2067c017", "0fcf5e1e736ee146");

            // Clicked through with the original's rules: to the skip targets, the
            // frames between hidden. The intro's clicks fall in line 11 (to frame 67 of CS000.N10)
            // and in the silent CS000.N20 (to its end, then CS000.N22); the dream's in line 0 (to the
            // segment's end) and line 2 (to frame 13); the end sequence's in line 0 and line 12 (the
            // click ends its repeat, so line 12 starts once instead of twice: 38 cues).
            CheckCutscenePin(animations, scripts, strings, "intro clicked", 0, new[] { 2970, 11936 }, 13307,
                "122 cues 0ae939e4e713d18b", "851f8ae74111b7dd");
            CheckCutscenePin(animations, scripts, strings, "first dream clicked", 24, new[] { 396, 760 }, 904,
                "miss CS030.N01@0 | open CS000.N02@0 | open CS000.N05@2733 | line 0 c32 5.4s text@2900 | open CS000.N05@6733"
                + " | line 1 c32 4.8s text@6900 | open CS000.N04@11567 | line 2 c32 3.18s text@11733 | open CS000.N06@14067",
                "bce47eb23fb0bb39");
            CheckCutscenePin(animations, scripts, strings, "end sequence clicked", 1, new[] { 145, 4178 }, 5975,
                "38 cues 5ce5763794a13f48", "a374cf2fae3b30b3");
            CheckCutscenePin(animations, scripts, strings, "title", 9, null, 912,
                "open CS011.N01@0", "1fb2a977a2b8b800");
            CheckCutscenePin(animations, scripts, strings, "title clicked away", 9, new[] { 30 }, 60,
                "open CS011.N01@0", "3c224f09ae162504");
            CheckCutscenePin(animations, scripts, strings, "first dream", 24, null, 1014,
                "miss CS030.N01@0 | open CS000.N02@0 | open CS000.N05@2733 | line 0 c32 5.4s text@2900 | open CS000.N05@7567"
                + " | line 1 c32 4.8s text@7733 | open CS000.N04@12400 | line 2 c32 3.18s text@12567 | open CS000.N06@15900",
                "da86da135cc44495");
            CheckCutscenePin(animations, scripts, strings, "death", 0x102, null, 576,
                "open CS402.N01@0", "27692539083ea79c");
            CheckCutscenePin(animations, scripts, strings, "final death", 0x103, null, 816,
                "open CS403.N01@0 | open CS403.N02@3600", "79744ade70816ed9");
            // A click during the skulls' repeat ends the final death (a deviation: the original
            // drops it, the viewport cutscenes are never faded in).
            CheckCutscenePin(animations, scripts, strings, "final death clicked in the skulls", 0x103, new[] { 300 }, 300,
                "open CS403.N01@0 | open CS403.N02@3600", "090f55449267a743");
            CheckCutscenePin(animations, scripts, strings, "anvil", 0x104, null, 216,
                "open CS404.N01@0 | chime@400 | chime@1300 | chime@2200 | chime@3100", "ccc883c6bc03d20c");

            // The painted block of the viewport cutscenes (UWCutscene.MeasurePaintedBlock):
            // what UWCutsceneView cuts out of the 320x200 canvas and
            // places in the view window or the leather frame. CS402.N01 also fixes the canvas offset
            // of all of them (UWCutsceneView.GetViewportCanvasOffset).
            CheckPaintedBlock(animations, "CS402.N01", "148 88 172 112");
            CheckPaintedBlock(animations, "CS403.N01", "148 76 172 124");
            CheckPaintedBlock(animations, "CS403.N02", "146 76 174 124");
            CheckPaintedBlock(animations, "CS404.N01", "148 88 172 112");
        }

        private static void CheckPaintedBlock(string animations, string file, string expected)
        {
            string path = Path.Combine(animations, file);

            if (!File.Exists(path))
            {
                Check.Fail("painted block of " + file, "file missing");

                return;
            }

            UWCutscene.MeasurePaintedBlock(path, out int x, out int y, out int width, out int height);
            Check.Str("painted block of " + file + " (x y width height)", x + " " + y + " " + width + " " + height, expected);
        }

        /// <summary>Plays one of the game's cutscenes and compares the tick it ends in, its cues
        /// and the digest of the whole log against the pinned values.</summary>
        private static void CheckCutscenePin(string animations, string scripts, UWStrings strings, string name,
            int cutscene, int[] clicks, int endTick, string cues, string digest)
        {
            UWCutsceneScript script = new UWCutsceneScript(Path.Combine(scripts, UWCutsceneRunner.GetScriptFile(cutscene)), UWGame.Uw1);

            if (!script.IsLoaded)
            {
                Check.Fail("cutscene " + name, UWCutsceneRunner.GetScriptFile(cutscene) + " not found");

                return;
            }

            CutsceneRecorder recorder = new CutsceneRecorder();

            recorder.AnimationsFolder = animations;

            int end = PlayCutscene(recorder, cutscene, script, strings, 200000, clicks ?? new int[0]);

            // A long cue line (the intro, the end sequence) is pinned by its count and digest.
            string cueLine = recorder.CueLine;

            if (cueLine.Length > CutsceneCueLineLimit)
                cueLine = recorder.Cues.Count + " cues " + CutsceneDigest(cueLine);

            Check.Int("cutscene " + name + ": ends at tick", end, endTick);
            Check.Str("cutscene " + name + ": cues", cueLine, cues);
            Check.Str("cutscene " + name + ": every frame and fade step (digest)", recorder.Digest, digest);
        }
    }
}
