#nullable enable

using System;

namespace UWDataImport.Audio
{
    /// <summary>
    /// Plays MIDI events on the OPL2 - what the AdLib driver of the
    /// Miles library does for the game's music: nine voices, one per chip channel,
    /// the timbres from UW.AD, channel 10 is the percussion from bank 127.
    ///
    /// VOLUME as in the Miles driver: the velocity goes through the sixteen-step
    /// curve (UWTvfxVoice.VelocityGraph), plus channel volume and expression, and the
    /// timbre's carrier level is scaled linearly by that and then converted back into the
    /// chip's attenuation. For additive timbres the modulator likewise.
    ///
    /// PITCH via the chip's frequency number: fnum = f * 2^(20 - block) / 49716. The
    /// block is chosen so that the number stays below 1024. Pitch bend spans
    /// two semitones, as usual.
    ///
    /// Voices are allocated in order; if all are busy, the oldest gives way.
    /// </summary>
    public class UWAdlibMusicDriver : IUWMidiDriver
    {
        public const int VoiceCount = UWOpl2.ChannelCount;

        private const int BendSemitones = 2;

        private static readonly int[] s_modulatorOffsets = { 0x00, 0x01, 0x02, 0x08, 0x09, 0x0A, 0x10, 0x11, 0x12 };

        private static readonly int[] s_carrierOffsets = { 0x03, 0x04, 0x05, 0x0B, 0x0C, 0x0D, 0x13, 0x14, 0x15 };

        private class Voice
        {
            public bool Active;

            public int MidiChannel = -1;

            public int Note;

            public double Pitch;

            public int Velocity;

            public bool Held;

            public long Started;

            public UWAdlibBank.MelodicPatch? Patch;
        }

        private class MidiChannel
        {
            public int Program;

            public int Volume = 127;

            public int Expression = 127;

            public int Bend;

            public bool Sustain;
        }

        private readonly UWOpl2 _chip;

        private readonly UWAdlibBank _bank;

        private readonly Voice[] _voices = new Voice[VoiceCount];

        private readonly MidiChannel[] _channels = new MidiChannel[16];

        private long _clock;

        /// <summary>Master volume 0 to 127, acts like an additional expression controller.</summary>
        public int MasterVolume { get; set; } = 127;

        public UWAdlibMusicDriver(UWOpl2 chip, UWAdlibBank bank)
        {
            _chip = chip;
            _bank = bank;

            for (int at = 0; at < VoiceCount; at++)
                _voices[at] = new Voice();

            for (int at = 0; at < _channels.Length; at++)
                _channels[at] = new MidiChannel();

            Reset();
        }

        /// <summary>All notes off, channels reset, chip to its initial state: waveforms
        /// enabled, deep tremolo and vibrato like the Miles driver.</summary>
        public void Reset()
        {
            _chip.Reset();
            _chip.WriteRegister(0x01, 0x20);
            _chip.WriteRegister(0xBD, 0xC0);

            foreach (Voice voice in _voices)
            {
                voice.Active = false;
                voice.Held = false;
                voice.MidiChannel = -1;
            }

            foreach (MidiChannel channel in _channels)
            {
                channel.Program = 0;
                channel.Volume = 127;
                channel.Expression = 127;
                channel.Bend = 0;
                channel.Sustain = false;
            }
        }

        public void AllNotesOff()
        {
            for (int at = 0; at < VoiceCount; at++)
            {
                if (_voices[at].Active)
                    KeyOff(at);
            }
        }

        /// <summary>One MIDI event from the sequencer.</summary>
        public void Handle(int status, int data1, int data2)
        {
            int channel = status & 0x0F;

            switch (status & 0xF0)
            {
                case 0x90:
                    if (data2 == 0)
                        NoteOff(channel, data1);
                    else
                        NoteOn(channel, data1, data2);
                    break;

                case 0x80:
                    NoteOff(channel, data1);
                    break;

                case 0xB0:
                    Controller(channel, data1, data2);
                    break;

                case 0xC0:
                    _channels[channel].Program = data1 & 0x7F;
                    break;

                case 0xE0:
                    _channels[channel].Bend = ((data2 << 7) | data1) - 8192;
                    RefreshChannelPitch(channel);
                    break;
            }
        }

        public void NoteOn(int channel, int note, int velocity)
        {
            MidiChannel channelState = _channels[channel];
            UWAdlibBank.MelodicPatch? patch;
            double pitch;

            if (channel == UWXmiSequencer.DrumChannel)
            {
                patch = _bank.GetDrum(note);

                if (patch == null)
                    return;

                // For percussion the transpose value says WHICH note is played.
                pitch = patch.Transpose;
            }
            else
            {
                patch = _bank.GetMelodic(channelState.Program);

                if (patch == null)
                    return;

                pitch = note + patch.Transpose;
            }

            // The same note on the same channel again: end it first.
            for (int at = 0; at < VoiceCount; at++)
            {
                Voice same = _voices[at];

                if (same.Active && same.MidiChannel == channel && same.Note == note)
                    KeyOff(at);
            }

            int voice = AllocateVoice();
            Voice voiceState = _voices[voice];

            voiceState.Active = true;
            voiceState.Held = false;
            voiceState.MidiChannel = channel;
            voiceState.Note = note;
            voiceState.Pitch = pitch;
            voiceState.Velocity = velocity;
            voiceState.Started = ++_clock;
            voiceState.Patch = patch;

            WritePatch(voice, patch);
            WriteVolume(voice);
            WriteFrequency(voice, true);
        }

        public void NoteOff(int channel, int note)
        {
            for (int at = 0; at < VoiceCount; at++)
            {
                Voice voice = _voices[at];

                if (!voice.Active || voice.MidiChannel != channel || voice.Note != note || voice.Held)
                    continue;

                if (_channels[channel].Sustain)
                    voice.Held = true;
                else
                    KeyOff(at);
            }
        }

        public void Controller(int channel, int controller, int value)
        {
            MidiChannel channelState = _channels[channel];

            switch (controller)
            {
                case 7:
                    channelState.Volume = value;
                    RefreshChannelVolume(channel);
                    break;

                case 11:
                    channelState.Expression = value;
                    RefreshChannelVolume(channel);
                    break;

                case 64:
                    channelState.Sustain = value >= 64;

                    if (!channelState.Sustain)
                    {
                        for (int at = 0; at < VoiceCount; at++)
                        {
                            if (_voices[at].Active && _voices[at].MidiChannel == channel && _voices[at].Held)
                                KeyOff(at);
                        }
                    }
                    break;

                case 121:
                    channelState.Volume = 127;
                    channelState.Expression = 127;
                    channelState.Bend = 0;
                    channelState.Sustain = false;
                    break;

                case 120:
                case 123:
                    for (int at = 0; at < VoiceCount; at++)
                    {
                        if (_voices[at].Active && _voices[at].MidiChannel == channel)
                            KeyOff(at);
                    }
                    break;
            }
        }

        /// <summary>After a change of the master volume, update all active
        /// voices.</summary>
        public void RefreshVolume()
        {
            for (int at = 0; at < VoiceCount; at++)
            {
                if (_voices[at].Active)
                    WriteVolume(at);
            }
        }

        private int AllocateVoice()
        {
            int oldest = 0;
            long oldestStart = long.MaxValue;

            for (int at = 0; at < VoiceCount; at++)
            {
                if (!_voices[at].Active)
                    return at;

                if (_voices[at].Started < oldestStart)
                {
                    oldestStart = _voices[at].Started;
                    oldest = at;
                }
            }

            KeyOff(oldest);

            return oldest;
        }

        private void KeyOff(int voice)
        {
            Voice voiceState = _voices[voice];

            voiceState.Active = false;
            voiceState.Held = false;

            WriteFrequency(voice, false);
        }

        private void WritePatch(int voice, UWAdlibBank.MelodicPatch patch)
        {
            int modulator = s_modulatorOffsets[voice];
            int carrier = s_carrierOffsets[voice];

            _chip.WriteRegister(0x20 + modulator, patch.Modulator[0]);
            _chip.WriteRegister(0x60 + modulator, patch.Modulator[2]);
            _chip.WriteRegister(0x80 + modulator, patch.Modulator[3]);
            _chip.WriteRegister(0xE0 + modulator, patch.Modulator[4]);

            _chip.WriteRegister(0x20 + carrier, patch.Carrier[0]);
            _chip.WriteRegister(0x60 + carrier, patch.Carrier[2]);
            _chip.WriteRegister(0x80 + carrier, patch.Carrier[3]);
            _chip.WriteRegister(0xE0 + carrier, patch.Carrier[4]);

            _chip.WriteRegister(0xC0 + voice, patch.FeedbackConnection & 0x0F);
        }

        private void WriteVolume(int voice)
        {
            Voice voiceState = _voices[voice];
            MidiChannel channel = _channels[voiceState.MidiChannel];
            UWAdlibBank.MelodicPatch? patch = voiceState.Patch;

            if (patch == null)
                return;

            int composite = UWTvfxVoice.VelocityGraph[(voiceState.Velocity & 0x7F) >> 3];
            composite = composite * channel.Volume / 127;
            composite = composite * channel.Expression / 127;
            composite = composite * MasterVolume / 127;

            _chip.WriteRegister(0x40 + s_carrierOffsets[voice], ScaleLevel(patch.Carrier[1], composite));

            _chip.WriteRegister(0x40 + s_modulatorOffsets[voice], patch.IsAdditive
                ? ScaleLevel(patch.Modulator[1], composite)
                : patch.Modulator[1]);
        }

        /// <summary>Register value 0x40 (KSL and level) with a linearly scaled level.</summary>
        private static int ScaleLevel(int register, int composite)
        {
            int volumeIn = (~register) & 0x3F;
            int scaled = (volumeIn * composite) / 127;

            return (register & 0xC0) | ((~scaled) & 0x3F);
        }

        private void WriteFrequency(int voice, bool keyOn)
        {
            Voice voiceState = _voices[voice];
            double note = voiceState.Pitch;

            if (voiceState.MidiChannel >= 0)
                note += _channels[voiceState.MidiChannel].Bend * BendSemitones / 8192.0;

            double frequency = 440.0 * Math.Pow(2.0, (note - 69.0) / 12.0);
            double exactFNumber = frequency * 1048576.0 / UWOpl2.SampleRate;
            int block = 0;

            while (exactFNumber >= 1024.0 && block < 7)
            {
                exactFNumber /= 2.0;
                block++;
            }

            int fNumber = UWDataImport.UWData.UWRounding.HalfToEven(exactFNumber);

            if (fNumber > 1023)
                fNumber = 1023;

            if (fNumber < 0)
                fNumber = 0;

            _chip.WriteRegister(0xA0 + voice, fNumber & 0xFF);
            _chip.WriteRegister(0xB0 + voice, (keyOn ? 0x20 : 0) | (block << 2) | (fNumber >> 8));
        }

        private void RefreshChannelPitch(int channel)
        {
            for (int at = 0; at < VoiceCount; at++)
            {
                if (_voices[at].Active && _voices[at].MidiChannel == channel)
                    WriteFrequency(at, true);
            }
        }

        private void RefreshChannelVolume(int channel)
        {
            for (int at = 0; at < VoiceCount; at++)
            {
                if (_voices[at].Active && _voices[at].MidiChannel == channel)
                    WriteVolume(at);
            }
        }
    }
}
