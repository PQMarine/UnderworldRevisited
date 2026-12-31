#nullable enable

using System;

namespace UWDataImport.Audio
{
    /// <summary>
    /// The sound of the game, engine-free: the music devices (UWMusicDeviceSelector), the effects
    /// chip (UWEffectSynth) and the mix into the output buffer. Its Unity side is UWAudioMixer, which
    /// owns the audio thread and the lock; this class owns the sound.
    ///
    /// NOT THREAD-SAFE BY ITSELF. The host serialises every call: UWAudioMixer holds one lock
    /// around each, the audio thread's Mix included, so whatever comes from the game thread - a
    /// sound effect, a new piece - lands between two buffers. Mix allocates nothing.
    ///
    /// The chips run at their 49716 Hz; conversion to the output rate is linear. The sequencer of
    /// the AdLib piece and the sixtieth-of-a-second ticks of the effect engine run along per chip
    /// sample, so that a hitch in the frame does not make the music stutter. General MIDI and the
    /// MT-32 render stereo at the output rate in blocks of MidiBlockFrames, the piece advanced
    /// block by block. The sound effects stay on the AdLib chip whatever the music device.
    /// </summary>
    public sealed class UWAudioMixCore : IDisposable
    {
        /// <summary>How many frames the MIDI synthesizers render at once; the sequencer's events land
        /// on these steps (64 frames, 1.3 ms at 48 kHz).</summary>
        public const int MidiBlockFrames = 64;

        /// <summary>MIDI channel for instruments - free alongside the music. UW.EXE obtains
        /// a free channel from the driver for this (PlayMusicalInstrument_seg014_1195).</summary>
        public const int InstrumentChannel = 14;

        private readonly UWMusicDeviceSelector _selector;

        private readonly UWAdlibMusicDevice _adlib;

        private UWEffectSynth _effects;

        private readonly float[] _midiLeft = new float[MidiBlockFrames];

        private readonly float[] _midiRight = new float[MidiBlockFrames];

        private int _midiBlockAt = MidiBlockFrames;

        private readonly double _ratio;

        private double _sourcePosition = 1.0;

        private float _previous;

        private float _current;

        /// <param name="bank">The timbres (UW.AD), for the music chip and the effects.</param>
        /// <param name="outputRate">The rate of the output buffer.</param>
        /// <param name="soundFontPath">The General MIDI soundfont (UWMusicDeviceSelector).</param>
        /// <param name="romFolder">Where the MT-32 ROMs are looked for.</param>
        /// <param name="log">A device started (may be null).</param>
        /// <param name="warn">A device could not start (may be null).</param>
        public UWAudioMixCore(UWAdlibBank bank, int outputRate, string soundFontPath,
            Func<string> romFolder, Action<string> log, Action<string> warn)
        {
            OutputRate = outputRate;
            _ratio = (double)UWOpl2.SampleRate / outputRate;
            _adlib = new UWAdlibMusicDevice(bank);
            _effects = new UWEffectSynth(bank);
            _selector = new UWMusicDeviceSelector(_adlib, outputRate, soundFontPath, romFolder, log, warn);
        }

        /// <summary>The timbres of the game now running: each game's UW.AD has its own, the second's effects go on to
        /// 0x24, and its pieces ask for its own melodic timbres. A piece playing on the chip stops.</summary>
        public void UseBank(UWAdlibBank bank)
        {
            _effects = new UWEffectSynth(bank);
            _adlib.UseBank(bank);
        }

        public int OutputRate { get; }

        /// <summary>The device the music plays on now.</summary>
        public UWMusicDeviceId MusicDevice => _selector.Current;

        /// <summary>Is a piece playing? One that has played to the end no longer counts.</summary>
        public bool IsMusicPlaying
        {
            get
            {
                for (int slot = 0; slot < _selector.SlotCount; slot++)
                {
                    IUWMusicDevice? device = _selector.GetDevice(slot);

                    if (device != null && device.IsPlaying)
                        return true;
                }

                return false;
            }
        }

        // ------------------------------------------------------------------
        // Music
        // ------------------------------------------------------------------

        /// <summary>The device a wish comes to, made now if needed (slow: a soundfont or ROMs are
        /// loaded) - call it OUTSIDE the audio lock, then SwitchDevice under it.</summary>
        public UWMusicDeviceId ResolveDevice(UWMusicDeviceId wanted)
        {
            return _selector.Resolve(wanted);
        }

        /// <summary>Switches the music to a device ResolveDevice gave; whatever was playing stops.
        /// True when the device changed.</summary>
        public bool SwitchDevice(UWMusicDeviceId device)
        {
            if (device == _selector.Current)
                return false;

            for (int slot = 0; slot < _selector.SlotCount; slot++)
                _selector.GetDevice(slot)?.OnDeviceSwitch();

            _selector.SetCurrent(device);

            return true;
        }

        /// <summary>
        /// The piece of a theme for the device now: the AdLib version "AW" plus the number, or on
        /// General MIDI and the MT-32 the MT-32 version "UW" (the AdLib one again if a game lacks
        /// it; that one then plays on the chip, PlayMusic). Null when there is none. Loads the
        /// file, so OUTSIDE the audio lock.
        /// </summary>
        public UWXmi.Sequence? SelectPiece(UWSound sound, string number, out UWXmiVersion version)
        {
            version = _selector.CurrentDevice.XmiVersion;

            if (sound == null)
                return null;

            UWXmi? xmi = null;

            if (version != UWXmiVersion.AdLib)
            {
                xmi = sound.GetMusic(number, false);

                if (xmi == null || !xmi.IsLoaded || xmi.Sequences.Count == 0)
                    version = UWXmiVersion.AdLib;
            }

            if (version == UWXmiVersion.AdLib)
                xmi = sound.GetMusic(number, true);

            if (xmi == null || !xmi.IsLoaded || xmi.Sequences.Count == 0)
                return null;

            return xmi.Sequences[0];
        }

        /// <summary>Plays an XMI sequence from the start; whatever was playing stops. The AdLib
        /// version plays on the chip whatever the device; the MT-32 version on the music device.</summary>
        public void PlayMusic(UWXmi.Sequence sequence, bool loop, UWXmiVersion version)
        {
            for (int slot = 0; slot < _selector.SlotCount; slot++)
                _selector.GetDevice(slot)?.Reset();

            IUWMusicDevice device = version == UWXmiVersion.AdLib ? _adlib : _selector.CurrentDevice;

            device.Prepare(sequence, loop);
        }

        public void StopMusic()
        {
            for (int slot = 0; slot < _selector.SlotCount; slot++)
                _selector.GetDevice(slot)?.Stop();
        }

        // ------------------------------------------------------------------
        // Effects
        // ------------------------------------------------------------------

        /// <summary>See UWEffectSynth.Play.</summary>
        public void PlayEffect(UWSound.Effect effect, int velocityOffset)
        {
            _effects.Play(effect, velocityOffset);
        }

        /// <summary>See UWEffectSynth.StartHeld.</summary>
        public int StartHeldEffect(UWSound.Effect effect, int velocityOffset)
        {
            return _effects.StartHeld(effect, velocityOffset);
        }

        public bool IsHeldEffectPlaying(int voice)
        {
            return _effects.IsSounding(voice);
        }

        public void StopHeldEffect(int voice)
        {
            _effects.Release(voice);
        }

        // ------------------------------------------------------------------
        // Instruments
        // ------------------------------------------------------------------

        /// <summary>
        /// Prepares the instrument channel like UW.EXE: timbre, all controllers reset,
        /// volume and expression full, centre pan. Sounds through the music device and
        /// thus at the music volume - as in the original, which uses the same driver.
        /// </summary>
        public void BeginInstrument(int program)
        {
            Instrument(0xB0 | InstrumentChannel, 0x72, 0);
            Instrument(0xC0 | InstrumentChannel, program & 0x7F, 0);
            Instrument(0xB0 | InstrumentChannel, 0x79, 0);
            Instrument(0xB0 | InstrumentChannel, 7, 0x7F);
            Instrument(0xB0 | InstrumentChannel, 11, 0x7F);
            Instrument(0xB0 | InstrumentChannel, 10, 0x40);
        }

        /// <summary>Strikes a note (velocity 127, like UW.EXE).</summary>
        public void PlayInstrumentNote(int note)
        {
            Instrument(0x90 | InstrumentChannel, note & 0x7F, 0x7F);
        }

        public void StopInstrumentNote(int note)
        {
            Instrument(0x80 | InstrumentChannel, note & 0x7F, 0);
        }

        /// <summary>The instrument is put down. On the MT-32 the part it borrowed goes back to the
        /// music (UWMt32MusicDriver.ReleaseLockedChannel); the other devices have a channel of
        /// their own for it.</summary>
        public void EndInstrument()
        {
            for (int slot = 0; slot < _selector.SlotCount; slot++)
                _selector.GetDevice(slot)?.ReleaseInstrumentChannel();
        }

        /// <summary>One instrument event to the music device. The bank select 0x72 UW.EXE sends is
        /// one of the Miles driver's own controllers and stops here, as it stopped in every driver
        /// before (UWXmiSequencer.IsXmidiController).</summary>
        private void Instrument(int status, int data1, int data2)
        {
            if ((status & 0xF0) == 0xB0 && UWXmiSequencer.IsXmidiController(data1))
                return;

            _selector.CurrentDevice.Handle(status, data1, data2);
        }

        // ------------------------------------------------------------------
        // Audio thread
        // ------------------------------------------------------------------

        /// <summary>Adds the sound to an interleaved output buffer (Unity's OnAudioFilterRead
        /// shape). The gains are the settings' (UWAudioSettings).</summary>
        public void Mix(float[] data, int channels, float music, float effects)
        {
            int frames = data.Length / channels;

            for (int frame = 0; frame < frames; frame++)
            {
                while (_sourcePosition >= 1.0)
                {
                    _previous = _current;
                    _current = NextSourceSample(music, effects);
                    _sourcePosition -= 1.0;
                }

                float value = _previous + ((_current - _previous) * (float)_sourcePosition);
                _sourcePosition += _ratio;

                int frameStart = frame * channels;

                for (int channel = 0; channel < channels; channel++)
                    data[frameStart + channel] += value;
            }

            if (_selector.Current != UWMusicDeviceId.AdLib)
            {
                IUWMusicDevice device = _selector.CurrentDevice;

                MixMidi(device, data, channels, frames, music * device.Gain);
            }
        }

        /// <summary>The General MIDI or MT-32 music, stereo at the output rate: each block of
        /// MidiBlockFrames is rendered by the device, which first advances its piece.</summary>
        private void MixMidi(IUWMusicDevice device, float[] data, int channels, int frames, float gain)
        {
            for (int frame = 0; frame < frames; frame++)
            {
                if (_midiBlockAt >= MidiBlockFrames)
                {
                    device.Render(_midiLeft, _midiRight, MidiBlockFrames);
                    _midiBlockAt = 0;
                }

                float left = _midiLeft[_midiBlockAt] * gain;
                float right = _midiRight[_midiBlockAt] * gain;
                int frameStart = frame * channels;

                _midiBlockAt++;

                if (channels == 1)
                {
                    data[frameStart] += (left + right) * 0.5f;
                }
                else
                {
                    data[frameStart] += left;
                    data[frameStart + 1] += right;
                }
            }
        }

        /// <summary>One sample at 49716 Hz: both chips run one sample (the AdLib piece and the effect
        /// ticks advancing inside), mixed.</summary>
        private float NextSourceSample(float music, float effects)
        {
            int musicSample = _adlib.NextSample();
            int effectsSample = _effects.NextSample();

            return ((musicSample * music) + (effectsSample * effects)) / 32768f;
        }

        public void Dispose()
        {
            _selector.Dispose();
        }
    }
}
