#nullable enable

using System;
using System.Collections.Generic;
using UWDataImport.Audio;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>THE PORT OF A CUTSCENE of the second game: what its player (UWCutsceneRunnerUw2) needs from outside.</summary>
    public interface IUWCutscenePortUw2
    {
        /// <summary>An LPF file of the CUTS folder, null when missing.</summary>
        UWCutscene OpenAnimation(string fileName);

        /// <summary>CUTS\LBACKnnn.BYT, 320 by 200 indices, null when missing.</summary>
        byte[] LoadBack(int number);

        /// <summary>Palette number of PALS.DAT, 768 bytes of 6 bits, null when missing (read_quikpal).</summary>
        byte[] LoadQuickPalette(int number);

        /// <summary>Starts SOUND\BSPnn.VOC; false when it cannot (big_speech_play's 0xFF).</summary>
        bool StartSpeech(int voice);

        bool IsSpeechPlaying { get; }

        /// <summary>cutoff_cutscene_speech.</summary>
        void StopSpeech();

        /// <summary>cutsop_music: set_new_music(theme), 0 stop_music.</summary>
        void Music(int theme);

        /// <summary>cuts_draw_text: the subtitle's lines into the screen (the bar already cleared), centred, the first
        /// at the top, in palette index colour; the host splits text at newlines and to lines of 320 pixels.</summary>
        void DrawText(UWCutsceneScreenUw2 screen, string text, int colour);
    }

    /// <summary>
    /// THE SECOND GAME'S CUTSCENE PLAYER, engine-free (UW2 plan phase 5 part C): uw2 gfx/CUTS.C's show_anm,
    /// cuts_process_anm, cuts_process_lp, cuts_process_opcodes and the cutsop_ handlers, over an indexed screen
    /// (UWCutsceneScreenUw2). The first game's UWCutsceneRunner and its segment model stay as they are: the second game
    /// plays a file's records to its end unless next or end comes, runs frame 997 before a file opens and 999 after it,
    /// replays a file with its script pointer where it is, fades its palette with timed tasks and cycles its colours.
    ///
    /// THE STATE is the original's CutsState: its flag bits (b0 skipping, b1 input, b2 keep this file, b3 keep the
    /// cutscene, b4 Escape ends it, b5 speech available, b6 speech playing, b7 the wait ignores keys), the subtitle,
    /// the targets of skip and pause (frame3B, frame3D, frame3F), the loop (repeat41, repeat43), speech and fades (fade45,
    /// fade47, fade49), the files (file4B, file4D), the virtual screen flag (vscr4F) and the pan.
    ///
    /// THE CLOCK is GAME_TIME, 256 ticks a second, from the host's seconds (Tick). The original's busy loops are waits
    /// that yield to the host: a frame lasts 0x100 / rate ticks from the last one's end, the fades step every 8 ticks,
    /// the palette tasks every 8, a colour cycle every 0x38E / rate. Input reaches the player where the original polls it
    /// (gobble_input_events).
    ///
    /// DEVIATIONS: data with a file other than 996 takes its argument (the original leaves the digits to whatever the
    /// stack held; CS040 asks for 40); palsimplefade starts at entry 0 (the original at 1 while Transparency is set, a
    /// flag of the rune and barter screens); the colour cycles start counting when their file opens (the original from
    /// the header's word).
    /// </summary>
    public sealed class UWCutsceneRunnerUw2
    {
        public const double TicksPerSecond = 256.0;

        /// <summary>The frames that run before a file opens and after its last record.</summary>
        public const int BeforeFileFrame = 997;

        public const int AfterFileFrame = 999;

        /// <summary>data's file that draws one of CS034 to CS037 (rand() % 4 + 0x1C).</summary>
        public const int RandomPictureFile = 996;

        public const int FirstRandomPicture = 0x1C;

        /// <summary>say's voices that are not one: text only, nothing.</summary>
        public const int TextOnlyVoice = 999;

        public const int NoVoice = 998;

        /// <summary>The cutscene whose Escape does not end it (gobble_input_events: the ending).</summary>
        public const int EndingCutscene = 2;

        /// <summary>cuts_perform_fadein's and cuts_draw_text's bar colour, cuts_do_fadein's.</summary>
        public const byte BarColour = 0xF0;

        public const byte FadeBarColour = 0x1B;

        public const int TaskCount = 16;

        /// <summary>The steps of a timed task and of a fade: 8 ticks.</summary>
        public const int TaskStepTicks = 8;

        /// <summary>anm_cycle's 0x38E divided by a cycle's rate: its interval in ticks.</summary>
        public const int CycleScale = 0x38E;

        private readonly int _cutscene;

        private readonly UWCutsceneScript _script;

        private readonly UWGameTexts _texts;

        private readonly IUWCutscenePortUw2 _host;

        private readonly IEnumerator<bool> _steps;

        private readonly bool _windowed;

        private readonly int _windowX;

        private readonly int _windowTop;

        private readonly int _windowWidth;

        private readonly int _windowHeight;

        /// <summary>The script pointer (STDAT.code).</summary>
        private int _code;

        private double _ticks;

        // ------------------------------------------------- CutsState

        private bool _b0Skipping, _b1Input, _b2File = true, _b3Cutscene = true, _b4Escape = true, _b5Speech, _b6Speaking, _b7IgnoreKeys;

        private int _textLines;

        private int _textColour;

        private string? _text;

        private int _frame3B, _frame3D, _frame3F;

        private int _repeat41, _repeat43;

        private int _fade45 = -1, _fade47 = -1, _fade49 = -2;

        private int _file4B, _file4D;

        private bool _vscr4F;

        private int _panX, _panY, _panDir, _panStep, _panRemaining;

        /// <summary>focus_x and focus_y as the original keeps them (the pan starts from them).</summary>
        private int _focusX, _focusY = UWCutsceneScreenUw2.ScreenHeight - 1;

        /// <summary>The name's cutscene and page (st-&gt;name, which data may change before a file opens).</summary>
        private int _nameFile, _nameExt;

        /// <summary>st-&gt;palette: the working palette, 6-bit.</summary>
        private readonly byte[] _palette = new byte[UWCutsceneScreenUw2.PaletteBytes];

        private UWCutscene? _file;

        private int _frame;

        private double _frameStart;

        private double _lastTasks;

        private int _pendingInput;

        private bool _pendingEscape;

        // ------------------------------------------------- The timed tasks (palette fades)

        private readonly bool[] _task = new bool[TaskCount];

        private readonly int[] _taskSoFar = new int[TaskCount], _taskResidue = new int[TaskCount], _taskPeriod = new int[TaskCount],
            _taskTotal = new int[TaskCount], _taskFirst = new int[TaskCount], _taskLast = new int[TaskCount];

        private double _taskClock;

        private int _taskClockResidue;

        /// <summary>start_pal and end_pal, shared by every task as in the original.</summary>
        private readonly byte[] _startPal = new byte[UWCutsceneScreenUw2.PaletteBytes], _endPal = new byte[UWCutsceneScreenUw2.PaletteBytes];

        private UWCutscene.ColourCycle[] _cycles = new UWCutscene.ColourCycle[0];

        private double[] _cycleStarted = new double[0];

        /// <summary>The game in play, which keeps the lines shown or spoken.</summary>
        private readonly UWGameSession _session;

        /// <summary>The presentation's generator, for the random picture.</summary>
        private readonly IUWRandom _random;

        /// <param name="startPalette">The palette shown when it starts (st.palette's copy of the DAC), 6-bit.</param>
        /// <param name="speech">speech_available: say starts its recording (else its text).</param>
        /// <param name="subtitlesWithSpeech">The port's subtitles beside a recording (CutsceneSubtitles).</param>
        public UWCutsceneRunnerUw2(int cutscene, UWCutsceneScript script, UWGameTexts texts, IUWCutscenePortUw2 host, byte[] startPalette,
            bool speech, bool subtitlesWithSpeech, UWGameSession session)
        {
            _session = session;
            _random = session.PresentationRandom;
            _cutscene = cutscene;
            _script = script;
            _texts = texts;
            _host = host;
            _b5Speech = speech;
            SubtitlesWithSpeech = subtitlesWithSpeech;

            // show_cutscene's window: the screen below 0x100, the 3D view's from it (0x103 a few rows taller).
            if (cutscene < UWCutsceneRunner.FirstViewportCutscene)
            {
                _windowX = 0;
                _windowTop = 0;
                _windowWidth = UWCutsceneScreenUw2.ScreenWidth;
                _windowHeight = UWCutsceneScreenUw2.ScreenHeight;
            }
            else
            {
                _windowX = 0x10;
                _windowTop = UWCutsceneScreenUw2.ScreenHeight - 1 - 0xB6;
                _windowWidth = 0xD0;
                _windowHeight = 0x7F;

                if (cutscene == FinalDeathCutscene)
                {
                    _windowTop -= 4;
                    _windowHeight += 5;
                }
            }

            _windowed = _windowX != 0 || _windowTop != 0 || _windowWidth != UWCutsceneScreenUw2.ScreenWidth
                || _windowHeight != UWCutsceneScreenUw2.ScreenHeight;

            if (startPalette != null)
                Array.Copy(startPalette, _palette, Math.Min(startPalette.Length, _palette.Length));

            Screen.SetPalette(_palette);
            _steps = ShowAnm();
        }

        /// <summary>The final death's cutscene, whose window is taller (show_cutscene).</summary>
        public const int FinalDeathCutscene = 0x103;

        /// <summary>The window it plays in, top-down (show_cutscene's x, y, w, h): the screen, or the 3D view's.</summary>
        public bool IsWindowed => _windowed;

        public int WindowX => _windowX;

        public int WindowTop => _windowTop;

        public int WindowWidth => _windowWidth;

        public int WindowHeight => _windowHeight;

        public UWCutsceneScreenUw2 Screen { get; } = new UWCutsceneScreenUw2();

        public bool SubtitlesWithSpeech { get; set; }

        public bool IsFinished { get; private set; }

        /// <summary>The time since Start, in ticks.</summary>
        public double Ticks => _ticks;

        /// <summary>The files opened, in order (for the checks).</summary>
        public List<string> FilesOpened { get; } = new List<string>();

        /// <summary>The records drawn (for the checks).</summary>
        public int RecordsDrawn { get; private set; }

        /// <summary>A key or a mouse button (mouse_get_input): taken where the original polls it.</summary>
        public void RequestInput()
        {
            _pendingInput++;
        }

        /// <summary>Escape: ends the cutscene where b4 allows it (not the ending), cuts off the speech, and counts as input.</summary>
        public void RequestEscape()
        {
            _pendingEscape = true;
        }

        public bool Start()
        {
            return Advance();
        }

        /// <summary>Lets deltaSeconds pass and runs what falls due; false once it has ended.</summary>
        public bool Tick(float deltaSeconds)
        {
            if (IsFinished)
                return false;

            _ticks += deltaSeconds * TicksPerSecond;

            return Advance();
        }

        private bool Advance()
        {
            if (_steps.MoveNext())
                return true;

            IsFinished = true;

            return false;
        }

        // ------------------------------------------------- show_anm

        private IEnumerator<bool> ShowAnm()
        {
            _pendingEscape = false;
            _pendingInput = 0;
            Focus(0, UWCutsceneScreenUw2.ScreenHeight - 1);

            if (!_windowed)
                Screen.Clear();

            // cuts_init_info
            if (_windowed)
                _fade49 = -1;

            if (!_windowed)
            {
                foreach (bool step in FadeOut(_palette, 2))
                    yield return step;
            }

            _file4B = _file4D = 1;

            while (_b3Cutscene)
            {
                _file4D = _file4B;
                _nameFile = _cutscene;
                _nameExt = _file4B;
                _file4B++;

                foreach (bool step in ProcessAnm())
                    yield return step;

                PuntTasks();
            }

            if (_fade45 != -1)
                _host.StopSpeech();

            if (!_windowed)
            {
                if (_fade49 != -2)
                {
                    foreach (bool step in FadeOut(_palette, 2))
                        yield return step;
                }

                Screen.Clear();
                Screen.SetVirtualScreen(UWCutsceneScreenUw2.ScreenWidth, UWCutsceneScreenUw2.ScreenHeight, UWCutsceneScreenUw2.NoSplit);
                Focus(0, UWCutsceneScreenUw2.ScreenHeight - 1);
            }
        }

        // ------------------------------------------------- cuts_process_anm

        private IEnumerable<bool> ProcessAnm()
        {
            _taskClock = -1;

            foreach (bool step in ProcessOpcodes(BeforeFileFrame))
                yield return step;

            string name = UWCutscene.FileName(_nameFile, _nameExt);

            _file = _host.OpenAnimation(name);

            if (_file == null || _file.PageCount <= 0)
            {
                _b3Cutscene = false;

                yield break;
            }

            FilesOpened.Add(name);

            if (!_windowed)
            {
                for (int at = 0; at < UWCutsceneScreenUw2.PaletteBytes; at++)
                    _palette[at] = (byte)(_file.PaletteRgb[at] >> 2);
            }

            _cycles = _file.Cycles;
            _cycleStarted = new double[_cycles.Length];

            for (int at = 0; at < _cycleStarted.Length; at++)
                _cycleStarted[at] = _ticks;

            _frame = 0;
            _b1Input = false;
            _b2File = true;

            if (_repeat41 == 0)
            {
                foreach (bool step in ProcessOpcodes(_frame))
                    yield return step;
            }

            // The large pages in the order of their first record (build_lptab).
            List<int> pages = new List<int>();

            for (int page = 0; page < _file.PageCount; page++)
                pages.Add(page);

            pages.Sort((a, b) => _file.PageFirstRecord(a).CompareTo(_file.PageFirstRecord(b)));

            bool looped = false;

            for (int at = 0; at < pages.Count && _b2File && _b3Cutscene && !looped; at++)
            {
                int page = pages[at];
                int records = _file.PageRecords(page) - (at == pages.Count - 1 && _file.HasLastDelta ? 1 : 0);
                int first = _file.PageFirstRecord(page);

                // cuts_process_lp's start of a page.
                _frameStart = _ticks;
                _frame3D = _frame3F = 0;
                _b1Input = false;

                for (int record = 0; record < records && _b2File && _b3Cutscene; record++)
                {
                    foreach (bool step in ProcessRecord(_file, first + record))
                        yield return step;

                    if (_loopNow)
                    {
                        _loopNow = false;
                        looped = true;

                        break;
                    }
                }
            }

            if (_repeat41 == 0)
            {
                // reset_inf_values_eof
                _b0Skipping = _b1Input = _b6Speaking = false;
                _b4Escape = _b2File = true;
                _textLines = _frame3B = _frame3D = _panRemaining = _frame3F = 0;
                _b7IgnoreKeys = false;

                foreach (bool step in ProcessOpcodes(AfterFileFrame))
                    yield return step;

                if (_fade49 == -2)
                    Screen.Clear();
            }
        }

        /// <summary>A loop's replay is due (cuts_process_lp returns 1).</summary>
        private bool _loopNow;

        // ------------------------------------------------- cuts_process_lp, one record

        private IEnumerable<bool> ProcessRecord(UWCutscene file, int record)
        {
            int size = file.RecordSize(record);
            bool firstPicture = !_vscr4F && _frame == 0 && _fade49 > -2 && !_windowed;

            if (firstPicture)
                Screen.Clear();

            if (!_b0Skipping && _panRemaining != 0)
                DoPan();

            if (size > 4 && !_b0Skipping)
            {
                if (file.DrawRecord(record, Screen.PictureRows, PutRecordPixel))
                    RecordsDrawn++;
            }

            if (firstPicture)
                Screen.SetPalette(_palette);

            _frame++;
            TimeCritical();
            Gobble();

            if (_repeat41 == 0)
            {
                foreach (bool step in ProcessOpcodes(_frame))
                    yield return step;
            }

            if (!_b0Skipping)
            {
                double duration = 0x100 / Math.Max(1, file.FrameRate);

                while (!_b0Skipping && _ticks - _frameStart < duration)
                {
                    yield return true;

                    TimeCritical();
                    Gobble();
                }
            }

            if (!_b0Skipping && _textLines > 0)
            {
                DrawText();
                _textLines = 0;
            }

            if (!_b0Skipping && _frame3F != 0 && _frame3D == _frame)
            {
                foreach (bool step in RunPause())
                    yield return step;
            }

            if (_frame3B == _frame)
            {
                _frame3B = 0;
                _b0Skipping = false;
            }

            if (_repeat41 > 0 && _repeat43 == _frame)
            {
                _repeat41--;
                _file4B = _file4D;
                _loopNow = true;
            }

            _frameStart = _ticks;
        }

        /// <summary>A record's pixel at the window's place (st-&gt;x + (focus_x &amp; 3), st-&gt;y: the view's first pixel). A
        /// window leaves out the frame's first 320 - w columns and 200 - h rows (show's and draw_rsd's skipx and skipy):
        /// the viewport cutscenes are painted at the frame's bottom right (CS403).</summary>
        private void PutRecordPixel(int x, int y, byte pixel)
        {
            int windowX = x - (UWCutsceneScreenUw2.ScreenWidth - _windowWidth);
            int windowY = y - (UWCutsceneScreenUw2.ScreenHeight - _windowHeight);

            if (windowX < 0 || windowY < 0)
                return;

            Screen.Put(_windowX + windowX, _windowTop + windowY, pixel);
        }

        /// <summary>do_pan: the focus step pixels a frame further in the pan's direction.</summary>
        private void DoPan()
        {
            int dx = _panDir == 1 ? 1 : _panDir == 3 ? -1 : 0;
            int dy = _panDir == 0 ? 1 : _panDir == 2 ? -1 : 0;

            Focus(_panX + ((_frame + 1) * _panStep * dx), _panY + ((_frame + 1) * _panStep * dy));
            _panRemaining--;
        }

        private void Focus(int x, int y)
        {
            _focusX = x;
            _focusY = y;
            Screen.Focus(x, y);
        }

        /// <summary>cuts_run_pause: the frame holds frame3F * 256 ticks from its start, until input (keys too while b7, which
        /// only keeps them from the state) or b1.</summary>
        private IEnumerable<bool> RunPause()
        {
            bool input = false;

            while (!input && !_b1Input && (int)(_ticks - _frameStart) >> 8 < _frame3F)
            {
                yield return true;

                input = _b7IgnoreKeys ? TakeInputQuietly() : Gobble();
                TimeCritical();
            }
        }

        // ------------------------------------------------- run_time_critical_things, gobble_input_events

        private void TimeCritical()
        {
            // anm_cycle
            for (int at = 0; at < _cycles.Length; at++)
            {
                if (_cycles[at].Rate == 0 || _ticks - _cycleStarted[at] < CycleScale / _cycles[at].Rate)
                    continue;

                Screen.RotateDown(_cycles[at].First, _cycles[at].Last - _cycles[at].First + 1);
                _cycleStarted[at] = _ticks;
            }

            // anm_sound: the music is the host's (change_music_maybe); the speech's end.
            if (_b6Speaking && _fade45 != -1 && !_host.IsSpeechPlaying)
            {
                _b6Speaking = false;
                _fade45 = -1;
                _spokenLines.Clear();
            }

            if (_spokenLines.Count > 0)
                ShowDueSpokenLines();

            if (_ticks - _lastTasks >= TaskStepTicks)
            {
                _lastTasks = _ticks;
                RunTasks();
            }
        }

        /// <summary>gobble_input_events(st): any input sets b1, Escape ends the cutscene where allowed and cuts off the
        /// speech, input with a skip target starts skipping. True when there was input.</summary>
        private bool Gobble()
        {
            bool escape = _pendingEscape;
            bool input = escape || _pendingInput > 0;

            _pendingEscape = false;
            _pendingInput = 0;

            if (escape)
            {
                if (_b4Escape && _cutscene != EndingCutscene)
                    _b3Cutscene = _b2File = false;

                _host.StopSpeech();
            }

            if (input)
                _b1Input = true;

            if (!_b0Skipping && _frame3B != 0 && _b1Input)
            {
                _b0Skipping = true;
                _repeat41 = 0;
            }

            return input;
        }

        /// <summary>gobble_input_events(0): the input taken, nothing set.</summary>
        private bool TakeInputQuietly()
        {
            bool input = _pendingEscape || _pendingInput > 0;

            _pendingEscape = false;
            _pendingInput = 0;

            return input;
        }

        // ------------------------------------------------- cuts_process_opcodes and the handlers

        private IEnumerable<bool> ProcessOpcodes(int frame)
        {
            while (_code < _script.Entries.Count && _script.Entries[_code].Frame == frame && _repeat41 == 0)
            {
                UWCutsceneScript.Entry entry = _script.Entries[_code++];

                foreach (bool step in Execute(entry))
                    yield return step;
            }
        }

        private IEnumerable<bool> Execute(UWCutsceneScript.Entry entry)
        {
            int[] arg = entry.Arguments;

            switch (entry.Command)
            {
                case UWCutsceneScript.Command.ShowText:
                    Txt(arg[0], arg[1]);
                    break;

                case UWCutsceneScript.Command.SetFlag:
                    _textLines = 0;
                    break;

                case UWCutsceneScript.Command.Pause:
                    if (_b0Skipping)
                        break;

                    _b1Input = false;
                    _frame3D = entry.Frame;
                    _frame3F = arg[0];
                    break;

                case UWCutsceneScript.Command.ToFrame:
                    if (_b0Skipping)
                        break;

                    _b1Input = false;
                    _frame3B = arg[0];

                    if (!_b5Speech)
                    {
                        _frame3F = arg[1];
                        _frame3D = arg[0] - 1;
                    }

                    break;

                case UWCutsceneScript.Command.SetStaticFrame:
                    _b2File = false;
                    break;

                case UWCutsceneScript.Command.EndCutscene:
                    _b2File = false;
                    _b3Cutscene = false;
                    break;

                case UWCutsceneScript.Command.RepeatSegment:
                    _repeat41 = arg[0];
                    _repeat43 = entry.Frame;
                    _frame3B = entry.Frame + 1;
                    _frame3D = 0;
                    _b1Input = false;
                    break;

                case UWCutsceneScript.Command.OpenFile:
                    // The random picture from the presentation's generator (the playback's timing).
                    _nameFile = arg[0] == RandomPictureFile ? FirstRandomPicture + _random.Next(4) : arg[0];
                    _nameExt = arg[1];
                    _file4B = arg[1];
                    break;

                case UWCutsceneScript.Command.FadeOut:
                    if (!_windowed && _fade49 > -2)
                        _fade49 = arg[0];

                    if (!_b0Skipping && _fade49 > -1)
                    {
                        foreach (bool step in PerformFadeOut())
                            yield return step;
                    }

                    break;

                case UWCutsceneScript.Command.FadeIn:
                    if (!_windowed && _fade47 > -2)
                        _fade47 = arg[0];

                    // cuts_do_fadein
                    Screen.FillBar(FadeBarColour);

                    if (!_b0Skipping)
                    {
                        if (_fade47 > -1)
                        {
                            foreach (bool step in PerformFadeIn())
                                yield return step;
                        }
                        else if (_frame == 0)
                            Screen.SetPalette(_palette);
                    }

                    break;

                case UWCutsceneScript.Command.Unknown0B:
                    if (entry.Frame != arg[0] - 1)
                    {
                        _frame3B = arg[0] - 1;
                        _frame3D = 0;
                        _frame3F = 0;
                        _b1Input = true;
                    }

                    break;

                case UWCutsceneScript.Command.Unknown0C:
                    _b4Escape = arg[0] != 0;
                    break;

                case UWCutsceneScript.Command.TextAndPlay:
                    Say(arg[0], arg[1], arg[2]);
                    break;

                case UWCutsceneScript.Command.Unknown0E:
                    if (_b0Skipping)
                        break;

                    _b1Input = false;
                    _frame3D = entry.Frame;

                    if (_b5Speech)
                    {
                        _b7IgnoreKeys = true;
                        _frame3F = arg[1];
                    }
                    else
                        _frame3F = arg[0];

                    break;

                case UWCutsceneScript.Command.PaletteRange:
                {
                    int first = arg[0] * 3;
                    int end = first + (arg[1] * 3);

                    for (int at = first; at < end && at < _palette.Length; at++)
                        _palette[at] = (byte)arg[at - first + 2];

                    break;
                }

                case UWCutsceneScript.Command.PaletteFade:
                {
                    int task = InstallTask(arg[0], arg[1]);

                    _taskFirst[task] = arg[2];
                    _taskLast[task] = arg[2] + arg[3];

                    int first = arg[2] * 3;
                    int end = first + (arg[3] * 3);

                    for (int at = first; at < end && at < _palette.Length; at++)
                    {
                        _startPal[at] = _palette[at];
                        _endPal[at] = (byte)arg[at - first + 4];
                    }

                    break;
                }

                case UWCutsceneScript.Command.PaletteSimpleFade:
                {
                    int task = InstallTask(arg[1], arg[2]);
                    byte[] end = _host.LoadQuickPalette(arg[0]);

                    _taskFirst[task] = 0;
                    _taskLast[task] = 0x100;

                    if (end == null)
                        _task[task] = false;
                    else
                    {
                        Array.Copy(end, _endPal, Math.Min(end.Length, _endPal.Length));
                        Array.Copy(_palette, _startPal, _palette.Length);
                    }

                    break;
                }

                case UWCutsceneScript.Command.VirtualScreen:
                    Screen.SetVirtualScreen(arg[0], arg[1], arg[2] == 999 ? UWCutsceneScreenUw2.NoSplit : arg[2] - 1);

                    if (arg[0] == UWCutsceneScreenUw2.ScreenWidth && arg[1] == UWCutsceneScreenUw2.ScreenHeight && arg[2] == 999)
                    {
                        if (!_windowed)
                            _vscr4F = false;
                    }
                    else
                        _vscr4F = true;

                    Screen.Focus(_focusX, _focusY);
                    break;

                case UWCutsceneScript.Command.Focus:
                    Focus(arg[0], arg[1]);
                    break;

                case UWCutsceneScript.Command.Back:
                    Screen.DrawBack(arg[0], arg[1], _host.LoadBack(arg[2]));
                    break;

                case UWCutsceneScript.Command.Pan:
                    _panX = _focusX;
                    _panY = _focusY;
                    _panDir = arg[0];
                    _panStep = arg[1];
                    _panRemaining = arg[2];
                    break;

                case UWCutsceneScript.Command.SplitY:
                    Screen.SplitY = arg[0] == 999 ? UWCutsceneScreenUw2.NoSplit : arg[0] - 1;
                    break;

                case UWCutsceneScript.Command.Music:
                    _host.Music(arg[0] & 0xFF);
                    break;

                case UWCutsceneScript.Command.WaitForSound:
                {
                    double until = _ticks + (arg[0] << 8);

                    while (_host.IsSpeechPlaying)
                    {
                        if (_ticks >= until)
                        {
                            _host.StopSpeech();

                            break;
                        }

                        yield return true;

                        if (_spokenLines.Count > 0)
                            ShowDueSpokenLines();
                    }

                    break;
                }
            }
        }

        /// <summary>A line was shown or spoken: the session keeps it (UWGameSession.SawLine; our numbering is one
        /// higher).</summary>
        private void Said(int stringNumber) => _session.SawLine(UWCutsceneRunner.GetSpeechBlock(_cutscene), stringNumber + 1, null);

        /// <summary>cutsop_txt: the subtitle to draw after this frame, or none (string 0xFFFF). spoken: shown beside its
        /// recording (the port's subtitles with speech), as the recording says it where that differs (UWCutsceneSpoken).</summary>
        private void Txt(int colour, int stringNumber, bool spoken = false)
        {
            if (_b0Skipping)
                return;

            if (stringNumber == UWCutsceneScript.NoText)
            {
                _textLines = 0;

                return;
            }

            Said(stringNumber);
            _textColour = colour & 0xFF;
            _text = _texts.Block(UWSound.SpeechStringBlock + _cutscene, stringNumber + 1, null);

            if (spoken)
                _text = UWCutsceneSpoken.Subtitle(UWGame.Uw2, _cutscene, stringNumber, _text);
            _textLines = string.IsNullOrEmpty(_text) ? 0 : 1;
        }

        /// <summary>cutsop_say: the recording BSPnn, or its text without speech or when it fails; 999 text only, 998
        /// nothing (with speech).</summary>
        private void Say(int colour, int stringNumber, int voice)
        {
            if (_b5Speech && !_b0Skipping && stringNumber != UWCutsceneScript.NoText)
                Said(stringNumber);

            if (!_b5Speech)
            {
                Txt(colour, stringNumber);

                return;
            }

            _fade45 = voice;

            if (_fade45 == TextOnlyVoice)
            {
                _fade45 = -1;
                Txt(colour, stringNumber);
            }
            else if (_fade45 != NoVoice)
            {
                if (!_host.StartSpeech(voice))
                    Txt(colour, stringNumber);
                else
                {
                    _b6Speaking = true;

                    if (SubtitlesWithSpeech)
                        StartSpokenSubtitles(colour, stringNumber);
                }
            }
            else if (SubtitlesWithSpeech && !IsTimed(stringNumber))
            {
                // 998: the line the running recording goes on to say (the dreams' later lines) - shown with the port's
                // subtitles, where the original, which shows none with speech, shows nothing; at the script's frame
                // unless its time in the recording is known (StartSpokenSubtitles).
                Txt(colour, stringNumber, true);
            }
        }

        // ------------------------------------------------- The port's subtitles with speech

        private sealed class SpokenLine
        {
            public double Due;

            public int String;

            public int Colour;
        }

        private readonly List<SpokenLine> _spokenLines = new List<SpokenLine>();

        /// <summary>A recording starts with the port's subtitles: its line at once (drawn now, so it fades in with the
        /// picture instead of after the fade), and the later lines it speaks at their times (UWCutsceneSpoken.Timing).</summary>
        private void StartSpokenSubtitles(int colour, int stringNumber)
        {
            _spokenLines.Clear();
            Txt(colour, stringNumber, true);

            if (_textLines > 0 && !_b0Skipping)
            {
                DrawText(true);
                _textLines = 0;
            }

            foreach (UWCutsceneSpoken.Timing timing in UWCutsceneSpoken.TimingsOf(UWGame.Uw2, _cutscene))
            {
                if (timing.Index > stringNumber)
                    _spokenLines.Add(new SpokenLine { Due = _ticks + (timing.Seconds * TicksPerSecond), String = timing.Index, Colour = colour });
            }
        }

        private bool IsTimed(int stringNumber)
        {
            foreach (UWCutsceneSpoken.Timing timing in UWCutsceneSpoken.TimingsOf(UWGame.Uw2, _cutscene))
            {
                if (timing.Index == stringNumber)
                    return true;
            }

            return false;
        }

        /// <summary>A spoken line whose time has come: drawn at once (in the time-critical round).</summary>
        private void ShowDueSpokenLines()
        {
            for (int at = 0; at < _spokenLines.Count; at++)
            {
                if (_spokenLines[at].Due > _ticks)
                    continue;

                SpokenLine line = _spokenLines[at];

                _spokenLines.RemoveAt(at);
                Txt(line.Colour, line.String, true);

                if (_textLines > 0)
                {
                    DrawText(true);
                    _textLines = 0;
                }

                return;
            }
        }

        /// <summary>cuts_draw_text: the bar cleared, the lines drawn - the port's subtitles with speech onto the overlay,
        /// which shows unfaded (UWCutsceneScreenUw2.Overlay).</summary>
        private void DrawText(bool spoken = false)
        {
            Screen.FillBar(BarColour);
            Screen.ClearOverlay();
            Array.Copy(_palette, Screen.Unfaded, _palette.Length);
            Screen.TextOverlay = spoken;
            _host.DrawText(Screen, _text ?? string.Empty, _textColour);
            Screen.TextOverlay = false;
        }

        // ------------------------------------------------- The fades

        private IEnumerable<bool> PerformFadeIn()
        {
            Screen.FillBar(BarColour);

            foreach (bool step in FadeIn(_palette, _fade47))
                yield return step;

            Gobble();
            _b1Input = false;
            _b0Skipping = false;
            _fade47 = -2;
            _fade49 = -1;
        }

        private IEnumerable<bool> PerformFadeOut()
        {
            foreach (bool step in FadeOut(_palette, _fade49))
                yield return step;

            Gobble();
            _b1Input = false;
            _b0Skipping = false;
            _fade49 = -2;
            _fade47 = -1;
        }

        /// <summary>fadeout (GRFX.C): to black in count * 8 steps, each 8 ticks after the last; 0 at once.</summary>
        private IEnumerable<bool> FadeOut(byte[] source, int count)
        {
            byte[] shown = new byte[UWCutsceneScreenUw2.PaletteBytes];

            // The port's subtitle layer does not fade: it goes as the picture fades out.
            Screen.ClearOverlay();

            if (count <= 0)
            {
                Screen.SetPalette(shown);

                yield break;
            }

            int scale = count << 3;
            int[] acc = new int[UWCutsceneScreenUw2.PaletteBytes];

            for (int at = 0; at < acc.Length; at++)
                acc[at] = scale * source[at];

            for (int step = 0; step < scale; step++)
            {
                double start = _ticks;

                for (int at = 0; at < acc.Length; at++)
                {
                    acc[at] -= source[at];
                    shown[at] = (byte)(acc[at] / scale);
                }

                while (_ticks - start < TaskStepTicks)
                {
                    yield return true;

                    // The port's spoken subtitles keep their times through a fade (the original pumps its speech there).
                    if (_spokenLines.Count > 0)
                        ShowDueSpokenLines();
                }

                Screen.SetPalette(shown);
            }
        }

        /// <summary>fadein: from black to the palette, the reverse of fadeout.</summary>
        private IEnumerable<bool> FadeIn(byte[] source, int count)
        {
            if (count <= 0)
            {
                Screen.SetPalette(source);

                yield break;
            }

            int scale = count << 3;
            int[] acc = new int[UWCutsceneScreenUw2.PaletteBytes];
            byte[] shown = new byte[UWCutsceneScreenUw2.PaletteBytes];

            for (int step = 0; step < scale; step++)
            {
                double start = _ticks;

                for (int at = 0; at < acc.Length; at++)
                {
                    acc[at] += source[at];
                    shown[at] = (byte)(acc[at] / scale);
                }

                while (_ticks - start < TaskStepTicks)
                {
                    yield return true;

                    // The port's spoken subtitles keep their times through a fade (the original pumps its speech there).
                    if (_spokenLines.Count > 0)
                        ShowDueSpokenLines();
                }

                Screen.SetPalette(shown);
            }
        }

        // ------------------------------------------------- The timed tasks (run_timebased_tasks)

        private int InstallTask(int period, int total)
        {
            for (int at = 0; at < TaskCount; at++)
            {
                if (_task[at])
                    continue;

                _task[at] = true;
                _taskSoFar[at] = _taskResidue[at] = 0;
                _taskPeriod[at] = Math.Max(1, period);
                _taskTotal[at] = Math.Max(1, total);

                return at;
            }

            return 0;
        }

        /// <summary>run_timebased_tasks(0): the steps of 8 ticks since the last call, counted against each task's period;
        /// a task runs when its count rises, a last time at its total and goes - and the round ends there.</summary>
        private void RunTasks()
        {
            int diff = 0;

            if (_taskClock >= 0)
                diff = (int)(_ticks - _taskClock);

            _taskClock = _ticks;

            int steps = diff >> 3;

            _taskClockResidue += diff & 7;

            if (_taskClockResidue > 7)
            {
                _taskClockResidue -= 8;
                steps++;
            }

            for (int at = 0; at < TaskCount; at++)
            {
                if (!_task[at])
                    continue;

                int old = _taskSoFar[at];

                _taskSoFar[at] += steps / _taskPeriod[at];
                _taskResidue[at] += steps % _taskPeriod[at];

                if (_taskResidue[at] >= _taskPeriod[at])
                {
                    _taskResidue[at] -= _taskPeriod[at];
                    _taskSoFar[at]++;
                }

                if (_taskSoFar[at] >= _taskTotal[at])
                {
                    PaletteFade(at, _taskTotal[at]);
                    _task[at] = false;

                    return;
                }

                if (_taskSoFar[at] > old)
                    PaletteFade(at, _taskSoFar[at]);
            }
        }

        /// <summary>punt_tasks: every task to its end.</summary>
        private void PuntTasks()
        {
            for (int at = 0; at < TaskCount; at++)
            {
                if (!_task[at])
                    continue;

                PaletteFade(at, _taskTotal[at]);
                _task[at] = false;
            }
        }

        /// <summary>palette_fade: entries first to last - 1 of the working palette step / total of the way from start_pal to
        /// end_pal (C's truncating division), shown at once.</summary>
        private void PaletteFade(int task, int step)
        {
            int from = _taskFirst[task] * 3;
            int end = Math.Min(UWCutsceneScreenUw2.PaletteBytes, _taskLast[task] * 3);

            for (int at = from; at < end; at++)
                _palette[at] = (byte)(_startPal[at] + (step * (_endPal[at] - _startPal[at]) / _taskTotal[task]));

            Screen.SetPaletteRange(_palette, _taskFirst[task], _taskLast[task] - _taskFirst[task]);
        }
    }
}
