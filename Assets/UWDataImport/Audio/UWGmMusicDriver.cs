#nullable enable

using System;
using MeltySynth;

namespace UWDataImport.Audio
{
    /// <summary>
    /// The game's MT-32 music (UW*.XMI) on a General MIDI synthesizer: MeltySynth (MIT) with a
    /// soundfont - the one that ships with the game is cut from FluidR3_GM (MIT) by
    /// Tools/UWSoundFontTrim.
    ///
    /// THE PIECES ARE WRITTEN FOR THE MT-32, not for General MIDI: every
    /// TIMB chunk asks for bank 0 only, the MT-32's built-in timbres, by MT-32 program number;
    /// parts on channels 2-9, the rhythm on 10, no SysEx. So the program numbers go through
    /// Mt32ToGm, a table of our own made from the timbre names in the MT-32's control ROM -
    /// the result is close, not the original's sound. The rhythm keys of the pieces (35-75) lie
    /// where General MIDI put the same drums, so channel 10 passes unchanged.
    ///
    /// Two MT-32 habits are carried over (both from Munt's source, Part.cpp and Synth.cpp):
    /// its pan runs the other way round than General MIDI's, and its pitch bend spans twelve
    /// semitones, not two (only "Fleeing", UW13, bends at all).
    ///
    /// THE VELOCITY IS CONVERTED TOO: the pieces have whole parts at velocity 1, and the MT-32 plays them. Its loudness
    /// falls by 5 to 38 dB from the hardest to the softest note, by the timbre, a General MIDI synthesizer's by some 84
    /// (40 log10 of velocity / 127), so those parts were silent. ToGmVelocity gives the velocity that sounds as loud as
    /// the MT-32's note, from VelocitySpan and VelocityTrim, measured on Munt against the shipped soundfont.
    ///
    /// The XMIDI controllers 110-120 are the Miles driver's own and never reach the device -
    /// above all 120, which General MIDI reads as All Sound Off. UWXmiSequencer drops them, the
    /// one home of that rule (IsXmidiController).
    /// </summary>
    public class UWGmMusicDriver : IUWRenderingMidiDriver
    {
        private const int BendSemitones = 12;

        /// <summary>
        /// MT-32 program (the timbre names as the control ROM has them) to General MIDI
        /// program, both counted from 0. Our own choice by name; where the MT-32 has a sound
        /// General MIDI lacks, the nearest in character.
        /// </summary>
        public static readonly byte[] Mt32ToGm =
        {
            //  AcouPiano1-3, ElecPiano1-4, Honkytonk
            0, 1, 0, 4, 5, 4, 5, 3,
            //  Elec Org 1-4, Pipe Org 1-3, Accordion
            16, 17, 18, 16, 19, 19, 20, 21,
            //  Harpsi 1-3, Clavi 1-3, Celesta 1-2
            6, 6, 6, 7, 7, 7, 8, 8,
            //  Syn Brass1-4, Syn Bass 1-4
            62, 63, 62, 63, 38, 39, 38, 39,
            //  Fantasy, Harmo Pan, Chorale, Glasses, Soundtrack, Atmosphere, Warm Bell, Funny Vox
            88, 89, 52, 98, 97, 99, 98, 85,
            //  Echo Bell, Ice Rain, Oboe 2001, Echo Pan, DoctorSolo, Schooldaze, BellSinger, SquareWave
            102, 96, 68, 75, 80, 9, 91, 80,
            //  Str Sect 1-3, Pizzicato, Violin 1-2, Cello 1-2
            48, 49, 48, 45, 40, 40, 42, 42,
            //  Contrabass, Harp 1-2, Guitar 1-2, Elec Gtr 1-2, Sitar
            43, 46, 46, 24, 25, 26, 27, 104,
            //  Acou Bass1-2, Elec Bass1-2, Slap Bass1-2, Fretless 1-2
            32, 32, 33, 34, 36, 37, 35, 35,
            //  Flute 1-2, Piccolo 1-2, Recorder, Panpipes, Sax 1-2
            73, 73, 72, 72, 74, 75, 64, 65,
            //  Sax 3-4, Clarinet 1-2, Oboe, Engl Horn, Bassoon, Harmonica
            66, 67, 71, 71, 68, 69, 70, 22,
            //  Trumpet 1-2, Trombone 1-2, Fr Horn 1-2, Tuba, Brs Sect 1
            56, 56, 57, 57, 60, 60, 58, 61,
            //  Brs Sect 2, Vibe 1-2, Syn Mallet, Wind Bell, Glock, Tube Bell, Xylophone
            61, 11, 11, 98, 112, 9, 14, 13,
            //  Marimba, Koto, Sho, Shakuhachi, Whistle 1-2, BottleBlow, BreathPipe
            12, 107, 20, 77, 78, 78, 76, 76,
            //  Timpani, MelodicTom, Deep Snare, Elec Perc1-2, Taiko, Taiko Rim, Cymbal
            47, 117, 118, 118, 118, 116, 115, 119,
            //  Castanets, Triangle, Orche Hit, Telephone, Bird Tweet, OneNoteJam, WaterBells, JungleTune
            115, 112, 55, 124, 123, 118, 98, 108
        };

        /// <summary>By MT-32 program: how many dB the MT-32's note of velocity 1 lies under that of 127.</summary>
        public static readonly byte[] VelocitySpan =
        {
            30, 27, 23, 27, 26, 31, 27, 26,
            16, 15, 16, 15, 15, 16, 15, 15,
            17, 10, 10, 16, 15, 11, 7, 7,
            23, 15, 26, 24, 15, 15, 19, 15,
            14, 11, 16, 23, 15, 15, 16, 15,
            13, 25, 15, 12, 21, 19, 15, 17,
            22, 19, 22, 21, 30, 26, 27, 15,
            28, 20, 19, 28, 28, 27, 15, 19,
            17, 16, 15, 8, 19, 9, 10, 11,
            21, 22, 25, 9, 18, 15, 18, 14,
            18, 16, 13, 16, 14, 17, 10, 7,
            12, 12, 17, 9, 14, 15, 5, 14,
            8, 19, 19, 15, 12, 8, 15, 8,
            12, 13, 8, 10, 18, 11, 15, 13,
            10, 13, 18, 17, 16, 15, 7, 9,
            8, 16, 15, 7, 8, 18, 16, 14
        };

        /// <summary>By MT-32 program: how many dB the General MIDI instrument of Mt32ToGm is louder than the MT-32's at
        /// velocity 127, against a common level 3 dB under the MT-32's (UWGmMusicDevice.GeneralMidiGain gives that back).
        /// So the parts of a piece keep their balance.</summary>
        public static readonly sbyte[] VelocityTrim =
        {
            0, -4, 0, 0, 0, -1, -2, -2,
            1, 2, 5, 1, 3, 8, 3, 6,
            4, 9, 9, 3, 3, 9, 9, 15,
            1, 2, 1, -1, 3, 18, 1, 12,
            3, 6, 6, -1, 0, 8, -4, 15,
            0, 4, 6, 4, 2, 0, 8, 3,
            -1, 3, -5, 9, 2, 2, -2, 4,
            -3, 10, 5, 6, 5, 4, -2, 0,
            3, 6, 7, 6, 4, 14, 4, 8,
            6, 5, 9, 10, 3, 4, 1, 6,
            2, 5, 3, 5, 5, 3, 9, 5,
            2, 6, 4, 9, 3, 2, 4, 3,
            3, 0, 2, 5, 9, 12, 7, 6,
            6, 6, 3, 1, 9, -2, 6, 7,
            4, 10, 5, 7, 6, 1, 8, 6,
            2, 25, 2, 14, 21, 5, 3, 3
        };

        /// <summary>The first key of the rhythm tables.</summary>
        private const int FirstRhythmKey = 35;

        /// <summary>VelocitySpan of the rhythm part, by key from FirstRhythmKey; a key the MT-32 or the soundfont has no
        /// drum for has the usual 22.</summary>
        private static readonly byte[] s_rhythmSpan =
        {
            18, 18, 28, 22, 22, 20, 15, 38, 15, 25, 17, 25,
            17, 15, 24, 15, 26, 22, 22, 22, 22, 30, 22, 22,
            22, 22, 22, 22, 21, 21, 23, 21, 22, 22, 25, 23,
            21, 22, 22, 22, 22, 22, 22, 22, 22, 22, 22
        };

        /// <summary>VelocityTrim of the rhythm part, by key from FirstRhythmKey; the usual 7 without a drum.</summary>
        private static readonly sbyte[] s_rhythmTrim =
        {
            4, 4, 10, 5, 14, 5, 8, -2, 10, -4, 4, -4,
            5, 5, 4, 4, 2, 7, 7, 11, 7, 3, 7, 7,
            7, 8, 9, 7, 8, 9, 7, 9, 4, 3, 11, 15,
            8, 10, 9, 7, 7, 7, 7, 7, 7, 7, 7
        };

        private const int ChannelCount = 16;

        /// <summary>The MT-32 program of each channel.</summary>
        private readonly int[] _programs = new int[ChannelCount];

        private readonly Synthesizer _synth;

        public int SampleRate { get; }

        /// <summary>Loads the soundfont; throws if it cannot be read.</summary>
        public UWGmMusicDriver(string soundFontPath, int sampleRate)
        {
            SampleRate = sampleRate;
            _synth = new Synthesizer(soundFontPath, sampleRate);
            Reset();
        }

        /// <summary>Overall level, 1 = MeltySynth's own.</summary>
        public float MasterVolume
        {
            get { return _synth.MasterVolume; }
            set { _synth.MasterVolume = value; }
        }

        public void Reset()
        {
            _synth.Reset();
            Array.Clear(_programs, 0, _programs.Length);

            for (int channel = 0; channel < ChannelCount; channel++)
                SetBendRange(channel, BendSemitones);
        }

        public void AllNotesOff()
        {
            _synth.NoteOffAll(false);
        }

        public void Handle(int status, int data1, int data2)
        {
            int channel = status & 0x0F;
            int command = status & 0xF0;

            switch (command)
            {
                case 0xC0:
                    // The MT-32's rhythm part ignores a program change; General MIDI would switch kits.
                    if (channel == UWXmiSequencer.DrumChannel)
                        return;

                    _programs[channel] = data1 & 0x7F;
                    _synth.ProcessMidiMessage(channel, 0xC0, Mt32ToGm[data1 & 0x7F], 0);
                    return;

                case 0x90:
                    data2 = channel == UWXmiSequencer.DrumChannel
                        ? ToGmRhythmVelocity(data1, data2)
                        : ToGmVelocity(_programs[channel], data2);

                    break;

                case 0xB0:
                    if (data1 == 10)
                        data2 = 127 - data2;

                    break;
            }

            _synth.ProcessMidiMessage(channel, command, data1, data2);
        }

        /// <summary>The General MIDI velocity that sounds as loud as the MT-32 program's note at this velocity, 1 to 127;
        /// 0 (a note's end) stays.</summary>
        public static int ToGmVelocity(int program, int velocity)
        {
            return ConvertVelocity(velocity, VelocitySpan[program & 0x7F], VelocityTrim[program & 0x7F]);
        }

        /// <summary>ToGmVelocity for a key of the rhythm part.</summary>
        public static int ToGmRhythmVelocity(int key, int velocity)
        {
            int entry = Math.Max(0, Math.Min(s_rhythmSpan.Length - 1, key - FirstRhythmKey));

            return ConvertVelocity(velocity, s_rhythmSpan[entry], s_rhythmTrim[entry]);
        }

        /// <summary>The MT-32's loudness runs evenly in dB over the velocity, General MIDI's as 40 log10.</summary>
        private static int ConvertVelocity(int velocity, int span, int trim)
        {
            if (velocity <= 0)
                return 0;

            double decibels = -trim - (span * (127 - velocity) / 126.0);
            double converted = 127.0 * Math.Pow(10.0, decibels / 40.0);

            return Math.Max(1, Math.Min(127, (int)Math.Round(converted)));
        }

        /// <summary>The next count stereo samples into the two buffers, from their start.</summary>
        public void Render(float[] left, float[] right, int count)
        {
            _synth.Render(new Span<float>(left, 0, count), new Span<float>(right, 0, count));
        }

        /// <summary>RPN 0 (pitch bend sensitivity) to whole semitones, then the RPN closed again.</summary>
        private void SetBendRange(int channel, int semitones)
        {
            _synth.ProcessMidiMessage(channel, 0xB0, 101, 0);
            _synth.ProcessMidiMessage(channel, 0xB0, 100, 0);
            _synth.ProcessMidiMessage(channel, 0xB0, 6, semitones);
            _synth.ProcessMidiMessage(channel, 0xB0, 38, 0);
            _synth.ProcessMidiMessage(channel, 0xB0, 101, 127);
            _synth.ProcessMidiMessage(channel, 0xB0, 100, 127);
        }
    }
}
