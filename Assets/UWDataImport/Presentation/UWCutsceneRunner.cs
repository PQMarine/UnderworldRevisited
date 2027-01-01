#nullable enable

using System;
using System.Collections.Generic;
using UWDataImport.Audio;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>THE PORT OF A CUTSCENE of the first game: what the interpreter (UWCutsceneRunner) needs from outside, the picture,
    /// the sound, the text.</summary>
    public interface IUWCutscenePort
    {
        /// <summary>Opens animation file fileName from the CUTS folder, shows its frame 0
        /// and returns it - or null if it is missing or unreadable (then the picture track
        /// pauses and the last frame stays up).</summary>
        UWCutscene OpenAnimation(string fileName);

        /// <summary>Shows frame frame of the open file; numbers outside it leave the last
        /// frame up.</summary>
        void ShowFrame(int frame);

        /// <summary>Brightness of the picture track, 0 dark to 1 bright - for the fades.
        /// </summary>
        void SetBrightness(float brightness);

        /// <summary>Starts speech recording voice; returns its length in seconds, or a
        /// negative value if there is no such recording.</summary>
        float StartSpeech(int voice);

        /// <summary>A line starts: stringIndex is its entry in the speech block (game
        /// numbering, UWCutsceneScript.NoText for none), subtitle its text, or null when the
        /// recording speaks it (or it has none); colourIndex is the script's palette index;
        /// seconds how long the line lasts (the recording, or the reading time).</summary>
        void ShowLine(int stringIndex, string? subtitle, int colourIndex, float seconds);

        /// <summary>The "Chime" sound of the intro.</summary>
        void PlayChime();

        /// <summary>Opcode 1 (cutsop_erase): the running line's subtitle goes; a recording
        /// plays on.</summary>
        void EraseLine();
    }

    /// <summary>
    /// THE CUTSCENE INTERPRETER without an engine: it
    /// walks the control script CSxxx.N00 (UWCutsceneScript) and decides which frame, which line,
    /// which fade step, which chime and which animation file comes when. What it decides it hands
    /// to an IUWCutscenePort - the Unity player draws and plays it, the self-check records it.
    ///
    /// The script is a command list in which each entry carries a FRAME NUMBER - i.e. the
    /// moment at which it is triggered. So the timing comes from the picture track (6 or 10
    /// frames per second, noted in the header of each animation file), not from seconds. On
    /// every open-file the count starts over, because a new file is then running.
    ///
    /// SEGMENT MODEL (see Run): the script is cut into segments at each frame-set, and the
    /// frame number of the frame-set is the LENGTH of the segment. The segment's frame counter
    /// drives both picture and speech; a line does not wait for the previous recording to end.
    ///
    /// If the picture track is missing - say because the CUTS folder is incomplete -, sound and text
    /// still run, then timed by the same frame counter at the fallback frame rate.
    ///
    /// THE CLOCK is the time the host passes to Tick, in seconds; every wait is measured from the
    /// moment it is reached, as UW.EXE CutsceneDataProcessing_ovr105_869 measures each frame from
    /// the moment the last one ended (frame_start = now). The rates are fixed (the frame rate of the
    /// file, 1/32 second per fade step, seconds for the holds); the host's frames only decide how
    /// finely they are polled, as the original's PIT polling did. It is driven once per Unity frame with
    /// the unscaled delta.
    ///
    /// THE CLICK RULES ARE THE ORIGINAL'S (UW.EXE show_anm with
    /// cutsop_skip, cutsop_jump, cutsop_loop, cutsop_pause and cutsop_wait in UnderworldExhumed's
    /// CUTS.C): opcode 4 sets the frame a click skips to (frame3B), a click after a frame's wait
    /// with that target still ahead runs the frames up to it HIDDEN - their commands still execute,
    /// as show_anm runs the opcodes of every frame - and the picture goes on from the target; a
    /// click breaks a hold; opcode 0x0B jumps by itself; mouse buttons count only 0x40 PIT ticks
    /// after the last accepted one. ONE DELIBERATE DEVIATION: the original takes no input while a
    /// recording plays (speech43 != -1); ours does, and the click acts as one without speech would -
    /// the host's StartSpeech stops the running recording when the next line starts, so two voices
    /// never overlap.
    /// </summary>
    public sealed class UWCutsceneRunner
    {
        /// <summary>The tuning of lines and pictures - the player's Inspector values.</summary>
        public sealed class Timing
        {
            /// <summary>Frame rate if an animation file does not specify its own.</summary>
            public int FallbackFrameRate = 6;

            /// <summary>Seconds per character for lines without a speech recording.</summary>
            public float SecondsPerCharacter = 0.06f;

            /// <summary>Minimum duration of a line without a speech recording, in seconds.</summary>
            public float MinimumLineDuration = 1.5f;

            /// <summary>Seconds per character of a subtitle shown with its recording (SubtitlesWithSpeech): 0.08,
            /// twelve and a half characters a second, as subtitles are usually timed, so that translated lines can be
            /// read.</summary>
            public float SubtitleSecondsPerCharacter = 0.08f;

            /// <summary>The least reading time of such a subtitle.</summary>
            public float SubtitleMinimumDuration = 2f;

            /// <summary>Is there speech output? The original's flag b5 (speech_available): without
            /// it a line shows its text instead of starting its recording, and opcode 4 also holds
            /// the frame before its target (cutsop_skip). Our player always has it; false only in
            /// the self-check.</summary>
            public bool SpeechOutput = true;

            /// <summary>The subtitle while the recording speaks too (the setting
            /// CutsceneSubtitles): the original draws a line's text only without speech output; a player
            /// of another language wants to read what the recording says in English.</summary>
            public bool SubtitlesWithSpeech;
        }

        /// <summary>Cutscenes from this number on play inside the 3D viewport, the game UI stays
        /// visible (reference cutsplayer: CutsceneNo >= 256 is not full screen, CutsSmall) - the
        /// death cutscenes 0x102 and 0x103 among them.</summary>
        public const int FirstViewportCutscene = 0x100;

        /// <summary>Cutscenes with their own music, and the theme they load - see
        /// GetMusicTheme.</summary>
        public const int FirstMusicCutscene = 1;

        public const int LastMusicCutscene = 3;

        public const int CutsceneMusicTheme = 4;

        /// <summary>The frame number with which a command belongs AFTER the segment.</summary>
        public const int AfterSegmentFrame = 999;

        /// <summary>The picture track starts with this extension: .N01.</summary>
        public const int FirstAnimationExtension = 1;

        /// <summary>Palette steps per unit of fade rate (the rate is shifted left by three).</summary>
        public const int FadeStepsPerRate = 8;

        /// <summary>The PIT ticks each fade step waits at least.</summary>
        public const float FadeStepPitTicks = 8f;

        /// <summary>A mouse button counts only this many PIT ticks (256 a second) after the last
        /// accepted input or the start of the file: show_anm's GAME_TIME() - input_time > 0x40.
        /// Keys count at once there; our cutscenes take mouse buttons only (Escape ends them).
        /// </summary>
        public const int ClickDebouncePitTicks = 0x40;

        /// <summary>No skip target, no hold frame.</summary>
        private const int NoFrame = -1;

        /// <summary>Does cutscene cutscene play inside the viewport? See FirstViewportCutscene.
        /// </summary>
        public static bool PlaysInViewport(int cutscene)
        {
            return cutscene >= FirstViewportCutscene;
        }

        /// <summary>
        /// The music theme a cutscene starts, or -1 for none. Cutscenes 1 to 3 (the end sequence
        /// is 1) bring their own music: UW.EXE PlayCutscene_ovr105_1402 calls LoadXMIFILE(4, 1)
        /// for them, theme 4 (AW04.XMI). LoadXMIFILE keeps a piece that is already playing, and so
        /// does UWAudioService.
        /// </summary>
        public static int GetMusicTheme(int cutscene)
        {
            return cutscene >= FirstMusicCutscene && cutscene <= LastMusicCutscene ? CutsceneMusicTheme : -1;
        }

        /// <summary>The control script of a cutscene: CSxxx.N00 - the file names are octal, see
        /// UWCutscene.FileName.</summary>
        public static string GetScriptFile(int cutscene)
        {
            return UWCutscene.FileName(cutscene, 0);
        }

        /// <summary>What a sequence starts with before the first open-file comes: according to the
        /// file list in uw-formats.txt the .N01 is the black screen.</summary>
        public static string GetFirstAnimationFile(int cutscene)
        {
            return UWCutscene.FileName(cutscene, FirstAnimationExtension);
        }

        /// <summary>The string block of the subtitles is at 0x0C00 plus the sequence number.
        /// </summary>
        public static int GetSpeechBlock(int cutscene)
        {
            return UWSound.SpeechStringBlock + cutscene;
        }

        /// <summary>Does the script contain a fade-in? See Run.</summary>
        public static bool ScriptFadesIn(UWCutsceneScript script)
        {
            if (script == null)
                return false;

            for (int at = 0; at < script.Entries.Count; at++)
            {
                if (script.Entries[at].Command == UWCutsceneScript.Command.FadeIn)
                    return true;
            }

            return false;
        }

        /// <summary>The kinds of wait Run can stand in.</summary>
        private enum WaitKind
        {
            /// <summary>A frame of the picture track; no click shortens it.</summary>
            Frame,

            /// <summary>A hold of the script, cut short by a click; the click is used up by it, as
            /// show_anm's hold loop clears b1.</summary>
            HoldOrClick,

            /// <summary>Command 0x0E while a recording plays: until it has ended, or a click.
            /// </summary>
            SpeechOrClick,

            /// <summary>Before the next line, while the subtitle shown with its recording has not had its
            /// reading time (Timing.SubtitlesWithSpeech): until it has, or a click.</summary>
            ReadOrClick,

            /// <summary>One step of a palette fade: until the host's time since it began reaches
            /// the step - summed from the deltas, as the fade coroutine summed them.</summary>
            FadeStep
        }

        private readonly int _cutscene;

        private readonly UWCutsceneScript _script;

        private readonly UWGameTexts _texts;

        private readonly IUWCutscenePort _host;

        private readonly Timing _timing;

        private readonly IEnumerator<bool> _steps;

        /// <summary>The open animation file, null while the picture track pauses.</summary>
        private UWCutscene _animation;

        /// <summary>The host's time since Start, in seconds.</summary>
        private double _now;

        private bool _waiting;

        private WaitKind _wait;

        /// <summary>Until when a Frame or HoldOrClick wait lasts.</summary>
        private double _waitUntil;

        /// <summary>FadeStep: how long the step must last, and how long it has.</summary>
        private float _waitSeconds;

        private float _waited;

        /// <summary>Brightness of the picture track, 0 dark to 1 bright - for the fades.</summary>
        private float _brightness = 1f;

        /// <summary>Did the running line start a speech recording? Then its subtitle is not
        /// drawn, and command 0x0E waits for the recording to end (see Execute).</summary>
        private bool _speechPlaying;

        /// <summary>Time at which the running recording ends - reference point for 0x0E.</summary>
        private double _speechEndsAt;

        /// <summary>Until when the subtitle shown with its recording needs to stay to be read (StartLine).</summary>
        private double _readUntil;

        /// <summary>
        /// Set as soon as a mouse click happened; cleared as soon as the next line starts.
        ///
        /// Both buttons count. It matters at the points where the sequence is WAITING
        /// for something - for the end of a spoken line or for a pause from the script. The
        /// rest of the sequence runs on as before; whoever wants to skip everything uses Escape.
        ///
        /// The original's flag b1: after a frame's wait it starts the jump to
        /// _skipTarget (StartJump), a hold uses it up, and the commands that set a target or a
        /// hold clear it (cutsop_skip, cutsop_pause, cutsop_wait, cutsop_loop), as does the
        /// start of a file.
        /// </summary>
        private bool _advanceRequested;

        /// <summary>A click during a fade step. The original fades after the opcodes of the frame
        /// and polls the input only after the fade, so such a click meets the target or hold those
        /// opcodes set; ours fades while it runs the opcodes, so the click waits here until they
        /// are done (PromoteFadeClick).</summary>
        private bool _clickInFade;

        /// <summary>When the last click was accepted, or the running file started - the time
        /// the debounce counts from (show_anm's input_time).</summary>
        private double _lastInput;

        /// <summary>The frame a click skips to (frame3B), NoFrame for none: set by opcode 4,
        /// by 0x0B and by a repeat (the frame after it).</summary>
        private int _skipTarget = NoFrame;

        /// <summary>Opcode 4's hold without speech output: the frame it holds (frame3D) and for
        /// how long (frame3F, seconds).</summary>
        private int _holdFrame = NoFrame;

        private float _holdSeconds;

        /// <summary>Are the frames running hidden towards _skipTarget? The original's b0 cleared:
        /// no frame is shown or waited for, the holds and the skip commands are ignored, and a
        /// fade-in waits until the picture shows again (_pendingFadeIn); every other command runs.
        /// </summary>
        private bool _hidden;

        /// <summary>The rate of a fade-in met while hidden, -1 for none.</summary>
        private int _pendingFadeIn = -1;

        /// <summary>Has the picture been faded in (and not out since)? Only then does a click
        /// jump: show_anm drops it while fade47 is -2 - before the first fade-in, after a fade-out,
        /// and always in the viewport cutscenes, whose fades the original ignores.</summary>
        private bool _fadedIn;

        /// <summary>The game in play, which keeps the lines shown or spoken (UWGameSession.SawLine).</summary>
        private readonly UWGameSession _session;

        /// <summary>animation is the file the player opened before the start (the .N01, see
        /// GetFirstAnimationFile), or null if it is missing.</summary>
        public UWCutsceneRunner(int cutscene, UWCutsceneScript script, UWCutscene animation, UWGameTexts texts,
            IUWCutscenePort host, Timing timing, UWGameSession session)
        {
            _cutscene = cutscene;
            _script = script;
            _animation = animation;
            _texts = texts;
            _host = host;
            _timing = timing;
            _session = session;
            _steps = Run();
        }

        /// <summary>Has the script run to its end?</summary>
        public bool IsFinished { get; private set; }

        /// <summary>May Escape end the cutscene? The original's flag b4: set at the start, opcode
        /// 0x0C (cutsop_punt) sets it to its argument - the title CS011 clears it. With it clear
        /// show_anm takes Escape as any other key, a click.</summary>
        public bool EscapeEnds { get; private set; } = true;

        /// <summary>The host's time since Start, in seconds.</summary>
        public double Now => _now;

        /// <summary>A click: see _advanceRequested. It counts only ClickDebouncePitTicks after
        /// the last one that counted or the start of the running file.</summary>
        public void RequestAdvance()
        {
            if (_now - _lastInput <= ClickDebouncePitTicks / (double)UWPlayerTick.PitTicksPerSecond)
                return;

            _lastInput = _now;

            if (_waiting && _wait == WaitKind.FadeStep)
                _clickInFade = true;
            else
                _advanceRequested = true;
        }

        /// <summary>Runs the script up to its first wait, without time passing - what starting
        /// the coroutine did. False if it ended there already.</summary>
        public bool Start()
        {
            return Advance();
        }

        /// <summary>Lets deltaSeconds pass and runs everything that falls due. False once the
        /// script has ended.</summary>
        public bool Tick(float deltaSeconds)
        {
            if (IsFinished)
                return false;

            _now += deltaSeconds;

            if (_waiting && _wait == WaitKind.FadeStep)
                _waited += deltaSeconds;

            return Advance();
        }

        private bool Advance()
        {
            while (true)
            {
                if (_waiting && Blocks())
                    return true;

                _waiting = false;

                if (!_steps.MoveNext())
                {
                    IsFinished = true;

                    return false;
                }

                _waiting = true;
            }
        }

        /// <summary>Does the current wait still hold? Asked the moment it is reached and after
        /// every Tick, as the coroutine asked its loop conditions each frame.</summary>
        private bool Blocks()
        {
            switch (_wait)
            {
                case WaitKind.Frame:
                    return _now < _waitUntil;

                case WaitKind.HoldOrClick:
                    return _now < _waitUntil && !_advanceRequested;

                case WaitKind.SpeechOrClick:
                    return _now < _speechEndsAt && !_advanceRequested;

                case WaitKind.ReadOrClick:
                    return _now < _readUntil && !_advanceRequested;

                default:
                    return _waited < _waitSeconds;
            }
        }

        private void Wait(WaitKind kind, float seconds)
        {
            _wait = kind;
            _waitUntil = _now + seconds;
            _waitSeconds = seconds;
            _waited = 0f;
        }

        private IEnumerator<bool> Run()
        {
            // Start dark: the script's first command is a fade-in, which would otherwise
            // have no effect.
            // ONLY IF THE SCRIPT FADES IN AT ALL. The death cutscenes (CS402, CS403) have no fade-in
            // command - starting dark would leave them completely black.
            _brightness = ScriptFadesIn(_script) ? 0f : 1f;
            _host.SetBrightness(_brightness);
            _speechPlaying = false;

            List<UWCutsceneScript.Entry> segment = new List<UWCutsceneScript.Entry>();
            List<UWCutsceneScript.Entry> after = new List<UWCutsceneScript.Entry>();

            int at = 0;
            int extension = FirstAnimationExtension;
            bool firstSegment = true;
            bool fileChanged = false;

            while (at < _script.Entries.Count)
            {
                // AFTER EACH SEGMENT the next animation file - unless the segment has
                // opened one itself. That is how the intro gets from CS000.N01 via N02 to N03,
                // without the script having to say so every time.
                if (!firstSegment && !fileChanged)
                {
                    extension++;
                    OpenAnimation(UWCutscene.FileName(_cutscene, extension));
                }

                firstSegment = false;
                fileChanged = false;

                // EVERY FILE STARTS WITHOUT A TARGET, A HOLD OR A CLICK, and the debounce counts from
                // its start (show_anm per LPF file: input_time = now, b1 and frame3D cleared). The
                // original keeps frame3B and b0 across files; ours ends a jump with its segment - the
                // debounce keeps a click from reaching the old target in the first frame anyway.
                if (_hidden)
                {
                    foreach (bool step in ShowAgain())
                        yield return step;
                }

                _advanceRequested = false;
                _clickInFade = false;
                _lastInput = _now;
                _skipTarget = NoFrame;
                _holdFrame = NoFrame;

                segment.Clear();
                after.Clear();

                int length = 0;
                bool hasLength = false;
                bool end = false;

                // The segment extends to the next frame-set. ITS FRAME NUMBER IS THE
                // LENGTH, not a point in time - see class comment.
                while (at < _script.Entries.Count)
                {
                    UWCutsceneScript.Entry entry = _script.Entries[at++];

                    if (entry.Command == UWCutsceneScript.Command.SetStaticFrame)
                    {
                        length = entry.Frame;
                        hasLength = true;

                        break;
                    }

                    if (entry.Command == UWCutsceneScript.Command.EndCutscene)
                    {
                        // An end command without a preceding frame-set sets the length
                        // itself - that is how the title screen keeps its palette animation going.
                        if (!hasLength && entry.Frame > 0)
                        {
                            length = entry.Frame;
                            hasLength = true;
                        }

                        end = true;

                        break;
                    }

                    segment.Add(entry);
                }

                // Commands with frame number 999 belong AFTER the segment.
                while (at < _script.Entries.Count
                    && _script.Entries[at].Frame == AfterSegmentFrame)
                    after.Add(_script.Entries[at++]);

                if (hasLength && length > 0)
                {
                    float delay = 1f / Math.Max(1, GetFrameRate());

                    // Does this segment speak or write? That decides what a click does - see
                    // the frame loop below.
                    bool hasLine = false;

                    for (int entry = 0; entry < segment.Count; entry++)
                    {
                        if (segment[entry].Command == UWCutsceneScript.Command.ShowText
                            || segment[entry].Command == UWCutsceneScript.Command.TextAndPlay)
                            hasLine = true;
                    }

                    // Repeats left per repeat-segment entry of this segment (index -> count).
                    Dictionary<int, int> repeats = new Dictionary<int, int>();

                    // A jump ends the repeats for good (show_anm: repeat41 = 0).
                    bool noMoreRepeats = false;

                    // The last frame a repeat has gone back from: on the passes after it the
                    // commands up to that frame do not run again (show_anm runs no opcode while
                    // repeat41 is set, and its script pointer is past them by then).
                    int replayedUpTo = -1;

                    // UP TO AND INCLUDING the length: on this number sits the open-file
                    // that fetches the file for the next segment. In the script it is placed
                    // directly before the frame-set and carries the same frame number.
                    for (int frame = 0; frame <= length; frame++)
                    {
                        // THE END OF A JUMP: at its target the picture shows again, before the
                        // target's commands (show_anm: cur_frame == frame3B while not drawing).
                        if (_hidden && frame == _skipTarget)
                        {
                            foreach (bool step in ShowAgain())
                                yield return step;
                        }

                        bool repeat = false;

                        for (int entry = 0; entry < segment.Count; entry++)
                        {
                            if (segment[entry].Frame != frame)
                                continue;

                            // REPEAT-SEGMENT (0x07, cutsop_loop): plays the segment from its start up
                            // to this frame argument + 1 times in all - show_anm sets repeat41 to the
                            // argument and goes back to frame 1 while it is above 0, counting it down.
                            // The final death's skulls (CS403, argument 10) flash 11 times in the
                            // original. The passes after the first run
                            // none of the commands again (replayedUpTo).
                            if (segment[entry].Command != UWCutsceneScript.Command.RepeatSegment
                                && segment[entry].Frame <= replayedUpTo)
                                continue;

                            if (segment[entry].Command == UWCutsceneScript.Command.RepeatSegment)
                            {
                                // cutsop_loop also makes the frame after it the skip target, ends a
                                // hold and clears the click - once, when it is first met. Hidden, the
                                // original replays the file unseen; ours does not replay.
                                if (!repeats.ContainsKey(entry))
                                {
                                    repeats[entry] = Math.Max(0, segment[entry].Arguments[0]);
                                    _skipTarget = frame + 1;
                                    _holdFrame = NoFrame;
                                    _advanceRequested = false;
                                }

                                if (repeats[entry] > 0 && !_hidden && !noMoreRepeats)
                                {
                                    repeats[entry]--;
                                    repeat = true;
                                    replayedUpTo = Math.Max(replayedUpTo, frame);
                                    break;
                                }

                                continue;
                            }

                            if (segment[entry].Command == UWCutsceneScript.Command.OpenFile)
                                fileChanged = true;

                            foreach (bool step in Execute(segment[entry]))
                                yield return step;
                        }

                        PromoteFadeClick();

                        if (repeat)
                        {
                            _host.ShowFrame(frame);

                            frame = -1;

                            Wait(WaitKind.Frame, delay);
                            yield return true;

                            if (StartJump(0, hasLine))
                                noMoreRepeats = true;

                            // A segment without a line that is not faded in - the final death's
                            // skulls in the viewport: the click ends it (StartJump left it).
                            if (_advanceRequested && !hasLine && !_fadedIn)
                            {
                                _advanceRequested = false;

                                break;
                            }

                            continue;
                        }

                        // Opcode 4's hold without speech output, after the frame's commands as
                        // show_anm's hold loop (cur_frame == frame3D).
                        if (!_hidden && frame == _holdFrame)
                        {
                            Wait(WaitKind.HoldOrClick, _holdSeconds);
                            yield return true;

                            _advanceRequested = false;
                        }

                        if (frame >= length)
                            break;

                        if (_hidden)
                            continue;

                        _host.ShowFrame(frame);

                        // A CLICK. In a segment WITH a line it skips the rest of it, and the
                        // next line clears the flag (StartLine). In a segment WITHOUT one -
                        // the title, the anvil - nothing would ever clear it, so the frames
                        // would race past with no wait at all and the picture would be gone
                        // before it was seen. There a click means what the viewer means by it: away with it.
                        //
                        // The original's jump decides first (StartJump
                        // after the wait below); this rule stays for a segment without a line where
                        // the original has no skip target - the anvil, the deaths, the title before
                        // its repeat sets one.
                        if (_advanceRequested && !hasLine && (frame + 1 >= _skipTarget || !_fadedIn))
                        {
                            _advanceRequested = false;

                            break;
                        }

                        Wait(WaitKind.Frame, delay);
                        yield return true;

                        if (StartJump(frame + 1, hasLine))
                            noMoreRepeats = true;
                    }
                }
                else
                {
                    for (int entry = 0; entry < segment.Count; entry++)
                    {
                        if (segment[entry].Command == UWCutsceneScript.Command.OpenFile)
                            fileChanged = true;

                        foreach (bool step in Execute(segment[entry]))
                            yield return step;
                    }
                }

                for (int entry = 0; entry < after.Count; entry++)
                {
                    foreach (bool step in Execute(after[entry]))
                        yield return step;
                }

                if (end)
                    break;
            }
        }

        /// <summary>
        /// A single script command.
        ///
        /// NOT INCLUDED: frame-set, which is the segment separator and is consumed in Run, and
        /// repeat-segment, which Run also handles itself. To-frame (0x04) does not set the playing
        /// time (the segment length does that); it is the original's skip (cutsop_skip).
        /// </summary>
        private IEnumerable<bool> Execute(UWCutsceneScript.Entry entry)
        {
            switch (entry.Command)
            {
                case UWCutsceneScript.Command.OpenFile:
                    OpenAnimation(UWCutscene.FileName(entry.Arguments[0], entry.Arguments[1]));
                    break;

                // While hidden the fade-in waits for the picture (show_anm applies fade45 only
                // while drawing).
                case UWCutsceneScript.Command.FadeIn:
                    if (_hidden)
                    {
                        _pendingFadeIn = entry.Arguments[0];

                        break;
                    }

                    foreach (bool step in Fade(1f, entry.Arguments[0]))
                        yield return step;

                    _fadedIn = true;

                    break;

                case UWCutsceneScript.Command.FadeOut:
                    foreach (bool step in Fade(0f, entry.Arguments[0]))
                        yield return step;

                    _fadedIn = false;

                    break;

                // SKIP (0x04), UW.EXE cutsop_skip: a click from here on skips to frame argument 1
                // (StartJump); without speech output the frame before it also holds for argument 2
                // seconds. In the dreams, the intro and the end sequence the target is mostly the
                // segment's end. Ignored while hidden, as the original ignores it while not drawing.
                case UWCutsceneScript.Command.ToFrame:
                    if (_hidden)
                        break;

                    _advanceRequested = false;
                    _skipTarget = entry.Arguments[0];

                    if (!_timing.SpeechOutput)
                    {
                        _holdFrame = entry.Arguments[0] - 1;
                        _holdSeconds = entry.Arguments[1];
                    }

                    break;

                // JUMP (0x0B), UW.EXE cutsop_jump: runs on hidden to the frame before argument 1
                // at once, unless that is the next frame anyway - so the picture goes on with frame
                // argument 1. The intro has one (CS000.N13, frames 1 to 4), CS400 and CS401 begin
                // with one.
                case UWCutsceneScript.Command.Unknown0B:
                    if (entry.Frame != entry.Arguments[0] - 1)
                    {
                        _skipTarget = entry.Arguments[0] - 1;
                        _holdFrame = NoFrame;
                        _advanceRequested = false;
                        _hidden = true;
                    }

                    break;

                case UWCutsceneScript.Command.TextAndPlay:
                    foreach (bool step in LetLastLineBeRead())
                        yield return step;

                    StartLine(entry.Arguments[0], entry.Arguments[1], entry.Arguments[2]);
                    break;

                // ERASE (0x01), cutsop_erase: the subtitle goes, the recording plays on. Only the
                // intro has it (CS000, frames 24 and 100); it shows only when a recording is missing,
                // as no subtitle is drawn while one speaks.
                //
                // With subtitles shown with the recordings an erase while the subtitle's reading time
                // runs is left out: the subtitle goes by itself when its time is up (the host's due time). The
                // intro's two erases would take the hounds' line and the creature's line from under the reader, where the
                // picture pans on without text.
                case UWCutsceneScript.Command.SetFlag:
                    if (!_timing.SubtitlesWithSpeech || _now >= _readUntil)
                        _host.EraseLine();
                    break;

                // PUNT (0x0C), cutsop_punt: whether Escape may end the cutscene. Only the title
                // CS011 has it, with 0.
                case UWCutsceneScript.Command.Unknown0C:
                    EscapeEnds = entry.Arguments[0] != 0;
                    break;

                case UWCutsceneScript.Command.ShowText:
                    foreach (bool step in LetLastLineBeRead())
                        yield return step;

                    StartLine(entry.Arguments[0], entry.Arguments[1], -1);
                    break;

                // The "Chime" sound in the intro (reference: cutsplayer, SoundEffectKlang).
                case UWCutsceneScript.Command.Chime:
                    _host.PlayChime();
                    break;

                // 0x0E HOLDS THE PICTURE at its frame. UW.EXE Cutscene_14_Wait_ovr105_5FA: with
                // speech output the hold lasts until the recording has ended (flag 0x80, cleared in
                // CutsceneDataProcessing_ovr105_869 once seg014_1DC5_1C78 reports the sound done) and
                // then argument 2 seconds more; without speech it lasts argument 1 seconds. The unit is
                // seconds: the loop compares (PIT timer - frame time) >> 8, and the timer counts 256 per
                // second (the frame delay is 0x100 / frame rate). In the intro the arguments are 3 1,
                // 5 1 and mostly 2 1.
                //
                // As in cutsop_wait and show_anm's hold loop: ignored while hidden; it
                // clears an earlier click and replaces opcode 4's hold; a click ends the whole hold,
                // the recording's part and the seconds after it, and is used up by it. A click while
                // the recording plays counts - the deliberate deviation, see the class comment.
                case UWCutsceneScript.Command.Unknown0E:
                    if (_hidden)
                        break;

                    StartHold();

                    if (_speechPlaying)
                    {
                        Wait(WaitKind.SpeechOrClick, 0f);
                        yield return true;

                        if (!_advanceRequested)
                        {
                            Wait(WaitKind.HoldOrClick, entry.Arguments[1]);
                            yield return true;
                        }
                    }
                    else
                    {
                        Wait(WaitKind.HoldOrClick, entry.Arguments[0]);
                        yield return true;
                    }

                    _advanceRequested = false;

                    break;

                // Pause holds the picture for argument 1 SECONDS, the same hold as 0x0E
                // (UW.EXE Cutscene_3_Pause_ovr105_5CD). Handled as 0x0E above (cutsop_pause): ignored while hidden, a
                // click ends the hold and is used up by it.
                case UWCutsceneScript.Command.Pause:
                    if (_hidden)
                        break;

                    StartHold();

                    Wait(WaitKind.HoldOrClick, entry.Arguments[0]);
                    yield return true;

                    _advanceRequested = false;

                    break;
            }
        }

        /// <summary>A pause or 0x0E begins its hold: the click from before it no longer counts and
        /// opcode 4's hold is replaced (cutsop_pause, cutsop_wait: b1 = 0, frame3D = this frame);
        /// a click during a fade of this frame does count, as the original polls it in the hold.
        /// </summary>
        private void StartHold()
        {
            _advanceRequested = false;
            _holdFrame = NoFrame;
            PromoteFadeClick();
        }

        /// <summary>See _clickInFade.</summary>
        private void PromoteFadeClick()
        {
            if (!_clickInFade)
                return;

            _clickInFade = false;
            _advanceRequested = true;
        }

        /// <summary>
        /// After a frame's wait, with next the frame that comes next: a click with the skip
        /// target still ahead starts the hidden run to it (show_anm: cur_frame &lt; frame3B with b1
        /// set clears b0, frame3D, frame3F and repeat41) - or, with the picture not faded in, is
        /// dropped (fade47 == -2). True if the run started; with no target ahead the click stays.
        ///
        /// DEVIATION: in a segment WITHOUT a line the dropped click is kept
        /// instead, so it ends the segment as a click does where the original has no target - the
        /// final death's skull repeat in the viewport, never faded in, ended on a click before the
        /// original's rules came in and does so again (Docs/DEVIATIONS.md).
        /// </summary>
        private bool StartJump(int next, bool hasLine)
        {
            if (!_advanceRequested || next >= _skipTarget)
                return false;

            if (!_fadedIn)
            {
                if (hasLine)
                    _advanceRequested = false;

                return false;
            }

            _advanceRequested = false;

            _hidden = true;
            _holdFrame = NoFrame;

            return true;
        }

        /// <summary>The hidden run has reached its target (or its file ended): the picture shows
        /// again, target, hold and click are cleared, and a fade-in met on the way runs now.
        /// </summary>
        private IEnumerable<bool> ShowAgain()
        {
            _hidden = false;
            _skipTarget = NoFrame;
            _holdFrame = NoFrame;
            _advanceRequested = false;

            if (_pendingFadeIn < 0)
                yield break;

            int rate = _pendingFadeIn;

            _pendingFadeIn = -1;

            foreach (bool step in Fade(1f, rate))
                yield return step;

            _fadedIn = true;
        }


        /// <summary>The frame rate of the running file; it is in its header. Only if nothing
        /// usable is there does the fallback value from the Inspector apply.</summary>
        private int GetFrameRate()
        {
            return _animation != null && _animation.FrameRate > 0
                ? _animation.FrameRate
                : _timing.FallbackFrameRate;
        }

        /// <summary>
        /// Fades the picture track to the target brightness. The fade commands only
        /// store the rate; CutsceneDataProcessing hands it to the palette fades ovr114_2B9 in and
        /// ovr114_1B3 out: rate 0 switches at once; otherwise the palette runs through rate * 8
        /// equal steps, and each waits for at least 8 PIT ticks (256 a second) before it is set -
        /// so a fade takes rate / 4 seconds, in steps of 1/32 second, while the script stands still.
        /// Fading in shows 1/n to n/n of the palette, fading out (n-1)/n down to 0.
        /// </summary>
        private IEnumerable<bool> Fade(float target, int rate)
        {
            if (rate <= 0)
            {
                _brightness = target;
                _host.SetBrightness(_brightness);
                yield break;
            }

            int steps = rate * FadeStepsPerRate;
            float start = _brightness;
            float stepSeconds = FadeStepPitTicks / (float)UWPlayerTick.PitTicksPerSecond;

            for (int step = 1; step <= steps; step++)
            {
                Wait(WaitKind.FadeStep, stepSeconds);
                yield return true;

                _brightness = start + ((target - start) * (step / (float)steps));
                _host.SetBrightness(_brightness);
            }
        }

        private void OpenAnimation(string fileName)
        {
            _animation = _host.OpenAnimation(fileName);
        }

        /// <summary>
        /// THE NEXT LINE WAITS FOR THE LAST ONE TO BE READ: with subtitles shown with the
        /// recordings, a line that starts while the last one's reading time runs holds the picture until it
        /// has run, or a click (used up by it). The intro starts many lines without a hold between them
        /// ("With a sickening sense of deja vu" ran into "You try to wake", the hounds' line into the creature's)
        /// - the original waits only for its recordings, which are shorter than the reading of a translation.
        /// The scripts stay as they are.
        /// </summary>
        private IEnumerable<bool> LetLastLineBeRead()
        {
            if (!_timing.SubtitlesWithSpeech || _hidden || _now >= _readUntil)
                yield break;

            Wait(WaitKind.ReadOrClick, 0f);
            yield return true;

            _advanceRequested = false;
        }

        private void StartLine(int colour, int stringIndex, int voiceNumber)
        {
            _advanceRequested = false;

            string? text = GetLine(stringIndex);

            _speechPlaying = false;

            // Lines without a recording get a reading time based on text length, so they too are not
            // immediately overwritten by the next one.
            float duration = Math.Max(_timing.MinimumLineDuration,
                (text == null ? 0 : text.Length) * _timing.SecondsPerCharacter);

            if (voiceNumber >= 0 && _timing.SpeechOutput)
            {
                float length = _host.StartSpeech(voiceNumber);

                if (length >= 0f)
                {
                    // THE READING TIME WITH SUBTITLES: a subtitle shown with the
                    // recording lasts as long as the recording or its
                    // reading time, whichever is longer, and the holds that wait for the recording (0x0E)
                    // wait for it too - the recording itself is not touched.
                    float reading = text == null ? 0f
                        : Math.Max(_timing.SubtitleMinimumDuration, text.Length * _timing.SubtitleSecondsPerCharacter);

                    duration = _timing.SubtitlesWithSpeech ? Math.Max(length, reading) : length;
                    _speechPlaying = true;

                    if (_timing.SubtitlesWithSpeech && text != null)
                        _readUntil = _now + reading;
                }
            }

            // NO SUBTITLE WHILE SPEECH PLAYS. UW.EXE Cutscene_13_TextAndSound_ovr105_719 only draws
            // the text when speech output is off; with speech it just queues the recording. In the
            // original intro no subtitles appear. Show-text (0x00), as in the
            // end sequence, and a line whose recording is missing still show their text.
            //
            // The subtitle disappears with the end of the recording, not only when the
            // next line replaces it (the host holds it for seconds and a little more).
            //
            // The subtitle can show with the recording too (Timing.SubtitlesWithSpeech, the
            // setting CutsceneSubtitles: by default when the language translates the cutscene's texts).
            //
            // With the recording, the subtitle says what the recording says where its English text differs
            // (UWCutsceneSpoken); a translation keeps its own.
            string? shown = _speechPlaying && _timing.SubtitlesWithSpeech ? UWCutsceneSpoken.Subtitle(_script.Game, _cutscene, stringIndex, text) : text;

            // Our numbering is one higher.
            if (stringIndex != UWCutsceneScript.NoText)
                _session.SawLine(GetSpeechBlock(_cutscene), stringIndex + 1, null);

            _host.ShowLine(stringIndex, _speechPlaying && !_timing.SubtitlesWithSpeech ? null : shown, colour, duration);

            _speechEndsAt = _now + duration;
        }

        private string? GetLine(int stringIndex)
        {
            if (stringIndex == UWCutsceneScript.NoText)
                return null;

            // The usual project +1: our parsed string blocks are one entry
            // above the game numbering (as with GetObjectDescription or the partner names
            // of the conversations). Without it the subtitle lags one line behind the
            // sound.
            //
            // Evidence in the data itself: entry 0 is a truncated fragment
            // ("s brought you starting..."), whose complete version is
            // entry 2. A clean block does not start mid-sentence.
            string? raw = _texts.Block(GetSpeechBlock(_cutscene), stringIndex + 1, null);

            return raw == null ? null : UWTextLayout.CleanText(raw);
        }
    }
}
