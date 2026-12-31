#nullable enable

using System.Collections.Generic;

namespace UWDataImport.Audio
{
    /// <summary>
    /// Plays an XMI sequence: sends the events to the sound driver
    /// (IUWMidiDriver: AdLib, General MIDI or MT-32) at the right time.
    ///
    /// TIME: XMI runs at a FIXED 120 ticks per second. The pieces do carry tempo events
    /// (meta 0x51, AW10 even two), but they do not count - the converter of the
    /// Miles library has already folded the tempo into the tick times, the events
    /// are just a leftover of that. In the original "Armed"
    /// lasts 46 seconds, which is the 5469 ticks at 120 per second; with the
    /// tempo value of 100 beats it would be 55. So the sequencer ignores the tempo.
    ///
    /// LOOPS: controllers 116 and 117 of the XMIDI extension (FOR/NEXT) - AW01 and UW01 use
    /// them - are executed: 116 remembers the position together with a counter (0 means endless),
    /// 117 with a value of 64 or more jumps back as long as the counter has not run out; BELOW 64 IT
    /// BREAKS the loop and the piece goes on (GitHub issue 34: the Introduction's NEXT
    /// carries 0, so in the original it ends after about 2:08 and the game moves on). Whether the whole piece repeats is set
    /// by Loop.
    ///
    /// THE MILES DRIVER'S OWN CONTROLLERS 110-120: XMIDI uses them
    /// for channel locks, patch banks, callbacks, branches and the loops above; they are meant for
    /// the driver, never for a device. They stop here (IsXmidiController) and no music driver sees them
    /// (General MIDI and the MT-32 would otherwise get 110-120, above all 120, which General MIDI reads as All Sound Off),
    /// and the instrument path of UWAudioMixCore asks the same rule. The game's pieces carry 116/117 (AW01, UW01) and 120
    /// (UW11, UW13); the AdLib pieces have no other, so no device hears a
    /// different event.
    ///
    /// The sequencer is driven by the sound thread per sample (Advance).
    /// </summary>
    public class UWXmiSequencer
    {
        /// <summary>The rhythm part, MIDI channel 10 counted from 0 - the AdLib driver plays it
        /// from the percussion bank, General MIDI passes it unchanged.</summary>
        public const int DrumChannel = 9;

        /// <summary>The first and last of the XMIDI controllers - see the class comment.</summary>
        public const int FirstXmidiController = 110;

        public const int LastXmidiController = 120;

        /// <summary>Is this controller one of the Miles driver's own (110-120), which never
        /// reach a device? The one home of that rule.</summary>
        public static bool IsXmidiController(int controller)
        {
            return controller >= FirstXmidiController && controller <= LastXmidiController;
        }

        private const int TicksPerQuarter = 60;

        /// <summary>A NEXT (controller 117) with a value below this breaks its FOR loop instead of jumping
        /// back (XMIDI; see the class comment).</summary>
        private const int BreakBelow = 64;

        private const int DefaultTempo = 500000;

        private struct LoopFrame
        {
            public int StartIndex;

            public int Remaining;

            public bool Infinite;
        }

        private readonly List<UWXmi.Event> _events;

        private readonly int _sampleRate;

        private double _ticksPerSample;

        private double _tickPosition;

        private int _next;

        private readonly Stack<LoopFrame> _loops = new Stack<LoopFrame>();

        public bool Loop { get; set; }

        public bool IsFinished { get; private set; }

        /// <summary>
        /// HOW LONG A PIECE PLAYS: the piece run through a driver that plays nothing, in
        /// steps of a hundredth of a second, until it ends - its loops and breaks as the sound thread takes them, without
        /// Loop. capSeconds when it has not ended by then (an endless FOR). The session trace lets a piece end on its own clock
        /// after these seconds: the sound thread ends it in real time, and the director's next theme (with a roll of the
        /// game's generator) would come a second apart from run to run.
        /// </summary>
        public static double PlayedSeconds(UWXmi.Sequence sequence, double capSeconds)
        {
            const int SampleRate = 100;

            UWXmiSequencer sequencer = new UWXmiSequencer(sequence, SampleRate);
            SilentDriver driver = new SilentDriver();
            int steps = 0;
            int cap = (int)(capSeconds * SampleRate);

            while (!sequencer.IsFinished && steps < cap)
            {
                sequencer.Advance(1, driver);
                steps++;
            }

            return sequencer.IsFinished ? (double)steps / SampleRate : capSeconds;
        }

        /// <summary>A driver that plays nothing (PlayedSeconds).</summary>
        private sealed class SilentDriver : IUWMidiDriver
        {
            public void Handle(int status, int data1, int data2)
            {
            }

            public void AllNotesOff()
            {
            }

            public void Reset()
            {
            }
        }

        public UWXmiSequencer(UWXmi.Sequence sequence, int sampleRate)
        {
            _sampleRate = sampleRate;
            _events = sequence.Events;
            SetTempo(DefaultTempo);
            IsFinished = _events.Count == 0;
        }

        private void SetTempo(int tempo)
        {
            if (tempo <= 0)
                tempo = DefaultTempo;

            double ticksPerSecond = TicksPerQuarter * 1000000.0 / tempo;
            _ticksPerSample = ticksPerSecond / _sampleRate;
        }

        /// <summary>Advance by this many samples; events that are due go to the driver.</summary>
        public void Advance(int samples, IUWMidiDriver driver)
        {
            if (IsFinished)
                return;

            _tickPosition += samples * _ticksPerSample;

            int guard = 0;

            while (_next < _events.Count && _events[_next].Tick <= _tickPosition && guard++ < 10000)
            {
                UWXmi.Event xmiEvent = _events[_next];
                _next++;

                if (xmiEvent.Status == 0xFF)
                {
                    // Tempo (0x51) deliberately ignored - see class comment.
                    if (xmiEvent.Data1 == 0x2F)
                        break;

                    continue;
                }

                if ((xmiEvent.Status & 0xF0) == 0xB0 && xmiEvent.Data1 == 116)
                {
                    _loops.Push(new LoopFrame
                    {
                        StartIndex = _next,
                        Remaining = xmiEvent.Data2,
                        Infinite = xmiEvent.Data2 == 0
                    });

                    continue;
                }

                if ((xmiEvent.Status & 0xF0) == 0xB0 && xmiEvent.Data1 == 117)
                {
                    if (_loops.Count > 0)
                    {
                        LoopFrame loop = _loops.Pop();

                        // A NEXT below 64 is a BREAK: the loop is left (the frame stays popped).
                        if (xmiEvent.Data2 >= BreakBelow && (loop.Infinite || --loop.Remaining > 0))
                        {
                            _loops.Push(loop);
                            _next = loop.StartIndex;
                            _tickPosition = _events[_next < _events.Count ? _next : _events.Count - 1].Tick;
                        }
                    }

                    continue;
                }

                if ((xmiEvent.Status & 0xF0) == 0xB0 && IsXmidiController(xmiEvent.Data1))
                    continue;

                driver.Handle(xmiEvent.Status, xmiEvent.Data1, xmiEvent.Data2);
            }

            if (_next >= _events.Count)
            {
                if (Loop && _events.Count > 0)
                {
                    driver.AllNotesOff();
                    _next = 0;
                    _tickPosition = 0;
                    _loops.Clear();
                    SetTempo(DefaultTempo);
                }
                else
                {
                    IsFinished = true;
                    driver.AllNotesOff();
                }
            }
        }
    }
}
