#nullable enable

using UWDataImport.UWData;

// This file is a C# port of the YM3812 (OPL2) parts of ymfm by Aaron Giles
// (https://github.com/aaronsgiles/ymfm: ymfm.h, ymfm_fm.h, ymfm_fm.ipp,
// ymfm_opl.h, ymfm_opl.cpp). It is distributed under the original license:
//
// BSD 3-Clause License
//
// Copyright (c) 2021, Aaron Giles
// All rights reserved.
//
// Redistribution and use in source and binary forms, with or without
// modification, are permitted provided that the following conditions are met:
//
// 1. Redistributions of source code must retain the above copyright notice, this
//    list of conditions and the following disclaimer.
//
// 2. Redistributions in binary form must reproduce the above copyright notice,
//    this list of conditions and the following disclaimer in the documentation
//    and/or other materials provided with the distribution.
//
// 3. Neither the name of the copyright holder nor the names of its
//    contributors may be used to endorse or promote products derived from
//    this software without specific prior written permission.
//
// THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
// AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
// IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
// DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE
// FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
// DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
// SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
// CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY,
// OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
// OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.

namespace UWDataImport.Audio
{
    /// <summary>
    /// Emulation of the YM3812 (OPL2), the AdLib sound chip - the sound the original
    /// produces on a Sound Blaster: music from the AW*.XMI pieces with the instruments
    /// from UW.AD, and the sound effects it animates as TVFX programs on the same kind of
    /// chip (see UWTvfxVoice; UWAudioMixCore runs one instance for music, UWAdlibMusicDevice, and
    /// one for effects, UWEffectSynth). Ultima Underworld 1 has no sampled effects.
    ///
    /// PORT OF YMFM (see the license header): only the OPL2 path of ymfm's
    /// generic engine (fm_engine_base / fm_channel / fm_operator with
    /// opl_registers_base&lt;2&gt; and ym3812), specialised to nine two-operator channels
    /// and one output. The structure and the order of operations follow ymfm; names are
    /// given in the comments where they help to compare. Not ported: timers, status and
    /// IRQ (nobody reads them), therefore also CSM mode (it needs timer A), save/restore
    /// and the debug logging.
    ///
    /// DEVIATION FROM YMFM: a key-off write starts the release immediately instead of at
    /// the next sample. The driver writes key up and key down for a repeated note right
    /// after each other; on the real chip the delays of the register accesses lie in
    /// between, here nothing would, and the note would not be retriggered (the intro
    /// shows it: four notes in the original, two without this).
    ///
    /// The sample rate is the chip's, 49716 Hz (3.579545 MHz divided by prescale 4 and
    /// 18 operators). Anyone who needs a different one resamples - see UWAudioMixCore.
    /// </summary>
    public class UWOpl2
    {
        public const int SampleRate = 49716;

        public const int ChannelCount = 9;

        private const int OperatorCount = 18;

        private const int RegisterCount = 0x100;

        private const int WaveformLength = 0x400;

        private const int WaveformCount = 4;

        private const int RegMode = 0x04;

        private const uint AllChannels = (1u << ChannelCount) - 1;

        // envelope states (ymfm envelope_state; DEPRESS is OPLL only but keeps the indices)
        private const int EgDepress = 0;
        private const int EgAttack = 1;
        private const int EgDecay = 2;
        private const int EgSustain = 3;
        private const int EgRelease = 4;
        private const int EgStates = 5;

        // key-on sources (ymfm keyon_type)
        private const int KeyonNormal = 0;
        private const int KeyonRhythm = 1;

        /// <summary>"Quiet" envelope value, used to skip work (ymfm EG_QUIET).</summary>
        private const uint EgQuiet = 0x380;

        /// <summary>Set as phase step to recalculate it each sample when vibrato is on.</summary>
        private const uint PhaseStepDynamic = 1;

        /// <summary>
        /// Absolute value of sin over a quarter period, as 4.8 logarithmic attenuation
        /// (ymfm abs_sin_attenuation: "matches the internal format of the OPN chip,
        /// extracted from the die").
        /// </summary>
        private static readonly ushort[] s_sinTable =
        {
            0x859,0x6c3,0x607,0x58b,0x52e,0x4e4,0x4a6,0x471,0x443,0x41a,0x3f5,0x3d3,0x3b5,0x398,0x37e,0x365,
            0x34e,0x339,0x324,0x311,0x2ff,0x2ed,0x2dc,0x2cd,0x2bd,0x2af,0x2a0,0x293,0x286,0x279,0x26d,0x261,
            0x256,0x24b,0x240,0x236,0x22c,0x222,0x218,0x20f,0x206,0x1fd,0x1f5,0x1ec,0x1e4,0x1dc,0x1d4,0x1cd,
            0x1c5,0x1be,0x1b7,0x1b0,0x1a9,0x1a2,0x19b,0x195,0x18f,0x188,0x182,0x17c,0x177,0x171,0x16b,0x166,
            0x160,0x15b,0x155,0x150,0x14b,0x146,0x141,0x13c,0x137,0x133,0x12e,0x129,0x125,0x121,0x11c,0x118,
            0x114,0x10f,0x10b,0x107,0x103,0x0ff,0x0fb,0x0f8,0x0f4,0x0f0,0x0ec,0x0e9,0x0e5,0x0e2,0x0de,0x0db,
            0x0d7,0x0d4,0x0d1,0x0cd,0x0ca,0x0c7,0x0c4,0x0c1,0x0be,0x0bb,0x0b8,0x0b5,0x0b2,0x0af,0x0ac,0x0a9,
            0x0a7,0x0a4,0x0a1,0x09f,0x09c,0x099,0x097,0x094,0x092,0x08f,0x08d,0x08a,0x088,0x086,0x083,0x081,
            0x07f,0x07d,0x07a,0x078,0x076,0x074,0x072,0x070,0x06e,0x06c,0x06a,0x068,0x066,0x064,0x062,0x060,
            0x05e,0x05c,0x05b,0x059,0x057,0x055,0x053,0x052,0x050,0x04e,0x04d,0x04b,0x04a,0x048,0x046,0x045,
            0x043,0x042,0x040,0x03f,0x03e,0x03c,0x03b,0x039,0x038,0x037,0x035,0x034,0x033,0x031,0x030,0x02f,
            0x02e,0x02d,0x02b,0x02a,0x029,0x028,0x027,0x026,0x025,0x024,0x023,0x022,0x021,0x020,0x01f,0x01e,
            0x01d,0x01c,0x01b,0x01a,0x019,0x018,0x017,0x017,0x016,0x015,0x014,0x014,0x013,0x012,0x011,0x011,
            0x010,0x00f,0x00f,0x00e,0x00d,0x00d,0x00c,0x00c,0x00b,0x00a,0x00a,0x009,0x009,0x008,0x008,0x007,
            0x007,0x007,0x006,0x006,0x005,0x005,0x005,0x004,0x004,0x004,0x003,0x003,0x003,0x002,0x002,0x002,
            0x002,0x001,0x001,0x001,0x001,0x001,0x001,0x001,0x000,0x000,0x000,0x000,0x000,0x000,0x000,0x000
        };

        /// <summary>
        /// 10-bit mantissas of the attenuation-to-volume conversion (ymfm
        /// attenuation_to_volume), stored reversed and with the implied 0x400 bit, shifted
        /// left by 2 - built in the static constructor from these raw values.
        /// </summary>
        private static readonly ushort[] s_powerMantissas =
        {
            0x3fa,0x3f5,0x3ef,0x3ea,0x3e4,0x3df,0x3da,0x3d4,0x3cf,0x3c9,0x3c4,0x3bf,0x3b9,0x3b4,0x3ae,0x3a9,
            0x3a4,0x39f,0x399,0x394,0x38f,0x38a,0x384,0x37f,0x37a,0x375,0x370,0x36a,0x365,0x360,0x35b,0x356,
            0x351,0x34c,0x347,0x342,0x33d,0x338,0x333,0x32e,0x329,0x324,0x31f,0x31a,0x315,0x310,0x30b,0x306,
            0x302,0x2fd,0x2f8,0x2f3,0x2ee,0x2e9,0x2e5,0x2e0,0x2db,0x2d6,0x2d2,0x2cd,0x2c8,0x2c4,0x2bf,0x2ba,
            0x2b5,0x2b1,0x2ac,0x2a8,0x2a3,0x29e,0x29a,0x295,0x291,0x28c,0x288,0x283,0x27f,0x27a,0x276,0x271,
            0x26d,0x268,0x264,0x25f,0x25b,0x257,0x252,0x24e,0x249,0x245,0x241,0x23c,0x238,0x234,0x230,0x22b,
            0x227,0x223,0x21e,0x21a,0x216,0x212,0x20e,0x209,0x205,0x201,0x1fd,0x1f9,0x1f5,0x1f0,0x1ec,0x1e8,
            0x1e4,0x1e0,0x1dc,0x1d8,0x1d4,0x1d0,0x1cc,0x1c8,0x1c4,0x1c0,0x1bc,0x1b8,0x1b4,0x1b0,0x1ac,0x1a8,
            0x1a4,0x1a0,0x19c,0x199,0x195,0x191,0x18d,0x189,0x185,0x181,0x17e,0x17a,0x176,0x172,0x16f,0x16b,
            0x167,0x163,0x160,0x15c,0x158,0x154,0x151,0x14d,0x149,0x146,0x142,0x13e,0x13b,0x137,0x134,0x130,
            0x12c,0x129,0x125,0x122,0x11e,0x11b,0x117,0x114,0x110,0x10c,0x109,0x106,0x102,0x0ff,0x0fb,0x0f8,
            0x0f4,0x0f1,0x0ed,0x0ea,0x0e7,0x0e3,0x0e0,0x0dc,0x0d9,0x0d6,0x0d2,0x0cf,0x0cc,0x0c8,0x0c5,0x0c2,
            0x0be,0x0bb,0x0b8,0x0b5,0x0b1,0x0ae,0x0ab,0x0a8,0x0a4,0x0a1,0x09e,0x09b,0x098,0x094,0x091,0x08e,
            0x08b,0x088,0x085,0x082,0x07e,0x07b,0x078,0x075,0x072,0x06f,0x06c,0x069,0x066,0x063,0x060,0x05d,
            0x05a,0x057,0x054,0x051,0x04e,0x04b,0x048,0x045,0x042,0x03f,0x03c,0x039,0x036,0x033,0x030,0x02d,
            0x02a,0x028,0x025,0x022,0x01f,0x01c,0x019,0x016,0x014,0x011,0x00e,0x00b,0x008,0x006,0x003,0x000
        };

        private static readonly ushort[] s_powerTable = new ushort[256];

        /// <summary>Attenuation increments per 6-bit rate, 4 bits per step index
        /// (ymfm attenuation_increment).</summary>
        private static readonly uint[] s_incrementTable =
        {
            0x00000000, 0x00000000, 0x10101010, 0x10101010,  // 0-3    (0x00-0x03)
            0x10101010, 0x10101010, 0x11101110, 0x11101110,  // 4-7    (0x04-0x07)
            0x10101010, 0x10111010, 0x11101110, 0x11111110,  // 8-11   (0x08-0x0B)
            0x10101010, 0x10111010, 0x11101110, 0x11111110,  // 12-15  (0x0C-0x0F)
            0x10101010, 0x10111010, 0x11101110, 0x11111110,  // 16-19  (0x10-0x13)
            0x10101010, 0x10111010, 0x11101110, 0x11111110,  // 20-23  (0x14-0x17)
            0x10101010, 0x10111010, 0x11101110, 0x11111110,  // 24-27  (0x18-0x1B)
            0x10101010, 0x10111010, 0x11101110, 0x11111110,  // 28-31  (0x1C-0x1F)
            0x10101010, 0x10111010, 0x11101110, 0x11111110,  // 32-35  (0x20-0x23)
            0x10101010, 0x10111010, 0x11101110, 0x11111110,  // 36-39  (0x24-0x27)
            0x10101010, 0x10111010, 0x11101110, 0x11111110,  // 40-43  (0x28-0x2B)
            0x10101010, 0x10111010, 0x11101110, 0x11111110,  // 44-47  (0x2C-0x2F)
            0x11111111, 0x21112111, 0x21212121, 0x22212221,  // 48-51  (0x30-0x33)
            0x22222222, 0x42224222, 0x42424242, 0x44424442,  // 52-55  (0x34-0x37)
            0x44444444, 0x84448444, 0x84848484, 0x88848884,  // 56-59  (0x38-0x3B)
            0x88888888, 0x88888888, 0x88888888, 0x88888888   // 60-63  (0x3C-0x3F)
        };

        /// <summary>Key scale attenuation for the top 4 FNUM bits at block 7, in 0.75 dB
        /// units (ymfm opl_key_scale_atten).</summary>
        private static readonly byte[] s_fnumToAtten = { 0, 24, 32, 37, 40, 43, 45, 47, 48, 50, 51, 52, 53, 54, 55, 56 };

        /// <summary>Vibrato scale per PM LFO chunk, as a 1.3 value (ymfm pm_scale).</summary>
        private static readonly int[] s_pmScale = { 8, 4, 0, -4, -8, -4, 0, 4 };

        /// <summary>Fixed operator pairs per channel (ymfm operator_map for OPL/OPL2).</summary>
        private static readonly int[,] s_channelOperators =
        {
            { 0, 3 }, { 1, 4 }, { 2, 5 }, { 6, 9 }, { 7, 10 }, { 8, 11 }, { 12, 15 }, { 13, 16 }, { 14, 17 }
        };

        /// <summary>The four OPL2 waveforms as 4.8 attenuation with the sign in bit 15.</summary>
        private static readonly ushort[,] s_waveforms = new ushort[WaveformCount, WaveformLength];

        static UWOpl2()
        {
            for (int at = 0; at < 256; at++)
                s_powerTable[at] = (ushort)((s_powerMantissas[at] | 0x400) << 2);

            for (uint at = 0; at < WaveformLength; at++)
                s_waveforms[0, at] = (ushort)(AbsSinAttenuation(at) | (Bitfield(at, 9) << 15));

            ushort zero = s_waveforms[0, 0];

            for (uint at = 0; at < WaveformLength; at++)
            {
                ushort sine = s_waveforms[0, at];
                s_waveforms[1, at] = Bitfield(at, 9) != 0 ? zero : sine;
                s_waveforms[2, at] = (ushort)(sine & 0x7fff);
                s_waveforms[3, at] = Bitfield(at, 8) != 0 ? zero : (ushort)(sine & 0x7fff);
            }
        }

        /// <summary>Values computed once per register change (ymfm opdata_cache).</summary>
        private sealed class OperatorCache
        {
            public int Waveform;
            public uint PhaseStep;
            public uint TotalLevel;
            public uint BlockFreq;
            public uint Multiple;
            public uint EgSustain;
            public readonly byte[] EgRate = new byte[EgStates];
        }

        /// <summary>One operator ("slot"): phase, envelope and sine stage (ymfm fm_operator).</summary>
        private sealed class Operator
        {
            public readonly uint OpOffset;
            public uint ChOffset;
            public uint PhaseValue;
            public ushort EnvAttenuation = 0x3ff;
            public int EnvState = EgRelease;
            public byte KeyState;
            public byte KeyonLive;
            public readonly OperatorCache Cache = new OperatorCache();

            private readonly UWOpl2 _chip;

            public Operator(UWOpl2 chip, uint opOffset)
            {
                _chip = chip;
                OpOffset = opOffset;
            }

            public void Reset()
            {
                PhaseValue = 0;
                EnvAttenuation = 0x3ff;
                EnvState = EgRelease;
                KeyState = 0;
                KeyonLive = 0;
            }

            /// <summary>ymfm fm_operator::prepare - refresh the cache, clock the key state,
            /// return whether the operator still sounds.</summary>
            public bool Prepare()
            {
                _chip.CacheOperatorData(ChOffset, OpOffset, Cache);
                ClockKeystate(KeyonLive != 0 ? 1u : 0u);
                return EnvState != EgRelease || EnvAttenuation < EgQuiet;
            }

            public void Clock(uint envCounter, int lfoRawPm)
            {
                if (Bitfield(envCounter, 0, 2) == 0)
                    ClockEnvelope(envCounter >> 2);

                uint phaseStep = Cache.PhaseStep;

                if (phaseStep == PhaseStepDynamic)
                    phaseStep = _chip.ComputePhaseStep(OpOffset, Cache, lfoRawPm);

                PhaseValue += phaseStep;
            }

            public uint Phase
            {
                get { return PhaseValue >> 10; }
            }

            /// <summary>14-bit signed output for a phase and an AM offset
            /// (ymfm compute_volume).</summary>
            public int ComputeVolume(uint phase, uint amOffset)
            {
                if (EnvAttenuation > EgQuiet)
                    return 0;

                uint sinAttenuation = s_waveforms[Cache.Waveform, phase & (WaveformLength - 1)];
                uint envAttenuation = EnvelopeAttenuation(amOffset) << 2;
                int result = (int)AttenuationToVolume((sinAttenuation & 0x7fff) + envAttenuation);

                return Bitfield(sinAttenuation, 15) != 0 ? -result : result;
            }

            public void KeyOnOff(uint on, int type)
            {
                KeyonLive = (byte)((KeyonLive & ~(1 << type)) | ((int)Bitfield(on, 0) << type));

                // Deviation from ymfm (see the class summary): a key-off takes effect at once,
                // so that key up and key down in the same sample still retrigger the note.
                if (KeyonLive == 0 && KeyState != 0)
                    ClockKeystate(0);
            }

            private void StartAttack()
            {
                if (EnvState == EgAttack)
                    return;

                EnvState = EgAttack;
                PhaseValue = 0;

                if (Cache.EgRate[EgAttack] >= 62)
                    EnvAttenuation = 0;
            }

            private void StartRelease()
            {
                if (EnvState >= EgRelease)
                    return;

                EnvState = EgRelease;
            }

            private void ClockKeystate(uint keystate)
            {
                if ((keystate ^ KeyState) != 0)
                {
                    KeyState = (byte)keystate;

                    if (keystate != 0)
                        StartAttack();
                    else
                        StartRelease();
                }
            }

            private void ClockEnvelope(uint envCounter)
            {
                if (EnvState == EgAttack && EnvAttenuation == 0)
                    EnvState = EgDecay;

                // immediately after attack->decay, in case the sustain level is 0
                if (EnvState == EgDecay && EnvAttenuation >= Cache.EgSustain)
                    EnvState = EgSustain;

                uint rate = Cache.EgRate[EnvState];

                // shift the counter so that it becomes a 5.11 fixed point number
                int rateShift = (int)(rate >> 2);
                envCounter <<= rateShift;

                if (Bitfield(envCounter, 0, 11) != 0)
                    return;

                uint relevantBits = Bitfield(envCounter, rateShift <= 11 ? 11 : rateShift, 3);
                uint increment = Bitfield(s_incrementTable[rate], (int)(4 * relevantBits), 4);

                if (EnvState == EgAttack)
                {
                    // attack rates 62/63 do not increment when changed after the key-on
                    if (rate < 62)
                        EnvAttenuation = (ushort)(EnvAttenuation + (unchecked((uint)~(int)EnvAttenuation * increment) >> 4));
                }
                else
                {
                    int attenuation = EnvAttenuation + (int)increment;
                    EnvAttenuation = (ushort)(attenuation >= 0x400 ? 0x3ff : attenuation);
                }
            }

            private uint EnvelopeAttenuation(uint amOffset)
            {
                uint result = EnvAttenuation;

                if (_chip.OpLfoAmEnable(OpOffset) != 0)
                    result += amOffset;

                result += Cache.TotalLevel;

                return result < 0x3ff ? result : 0x3ff;
            }
        }

        /// <summary>A two-operator channel (ymfm fm_channel).</summary>
        private sealed class Channel
        {
            public readonly uint ChOffset;
            public readonly Operator[] Op = new Operator[2];

            private readonly short[] _feedback = new short[2];
            private short _feedbackIn;
            private readonly UWOpl2 _chip;

            public Channel(UWOpl2 chip, uint chOffset)
            {
                _chip = chip;
                ChOffset = chOffset;
            }

            public void Reset()
            {
                _feedback[0] = _feedback[1] = 0;
                _feedbackIn = 0;
            }

            public void KeyOnOff(uint states, int type)
            {
                for (int op = 0; op < 2; op++)
                    Op[op].KeyOnOff(Bitfield(states, op), type);
            }

            public bool Prepare()
            {
                bool active = false;

                for (int op = 0; op < 2; op++)
                    if (Op[op].Prepare())
                        active = true;

                return active;
            }

            public void Clock(uint envCounter, int lfoRawPm)
            {
                _feedback[0] = _feedback[1];
                _feedback[1] = _feedbackIn;

                for (int op = 0; op < 2; op++)
                    Op[op].Clock(envCounter, lfoRawPm);
            }

            private int Operator1WithFeedback(uint amOffset)
            {
                int opMod = 0;
                uint feedback = _chip.ChFeedback(ChOffset);

                if (feedback != 0)
                    opMod = (_feedback[0] + _feedback[1]) >> (int)(10 - feedback);

                _feedbackIn = (short)Op[0].ComputeVolume(unchecked(Op[0].Phase + (uint)opMod), amOffset);
                return _feedbackIn;
            }

            /// <summary>ymfm output_2op with rshift and clipmax as for YM3812. OPL2 delays
            /// the modulator by one sample (MODULATOR_DELAY), so operator 2 is modulated by
            /// the previous operator 1 value.</summary>
            public int Output2Op(int rShift, int clipMax)
            {
                uint amOffset = _chip._lfoAm;
                Operator1WithFeedback(amOffset);

                int result;

                if (Bitfield(_chip.ChAlgorithm(ChOffset), 0) == 0)
                {
                    int opMod = _feedback[1] >> 1;
                    result = Op[1].ComputeVolume(unchecked(Op[1].Phase + (uint)opMod), amOffset) >> rShift;
                }
                else
                {
                    result = _feedback[1] >> rShift;
                    result += Op[1].ComputeVolume(Op[1].Phase, amOffset) >> rShift;
                    result = UWMath.Clamp(result, -clipMax - 1, clipMax);
                }

                return result;
            }

            /// <summary>Rhythm mode channel 6: bass drum (ymfm output_rhythm_ch6).</summary>
            public int OutputRhythmCh6(int rShift)
            {
                uint amOffset = _chip._lfoAm;
                int opOut1 = Operator1WithFeedback(amOffset);
                int opMod = Bitfield(_chip.ChAlgorithm(ChOffset), 0) != 0 ? 0 : (opOut1 >> 1);
                int result = Op[1].ComputeVolume(unchecked(Op[1].Phase + (uint)opMod), amOffset) >> rShift;
                return result * 2;
            }

            /// <summary>Rhythm mode channel 7: high hat and snare drum (ymfm output_rhythm_ch7).</summary>
            public int OutputRhythmCh7(uint phaseSelect, int rShift, int clipMax)
            {
                uint amOffset = _chip._lfoAm;
                uint noiseState = Bitfield(_chip._noiseLfsr >> 23, 0);

                uint phase = (phaseSelect << 9) | (0xd0u >> (int)(2 * (noiseState ^ phaseSelect)));
                int result = Op[0].ComputeVolume(phase, amOffset) >> rShift;

                uint op13Phase = Op[0].Phase;
                phase = (0x100u << (int)Bitfield(op13Phase, 8)) ^ (noiseState << 8);
                result += Op[1].ComputeVolume(phase, amOffset) >> rShift;
                result = UWMath.Clamp(result, -clipMax - 1, clipMax);

                return result * 2;
            }

            /// <summary>Rhythm mode channel 8: tom tom and top cymbal (ymfm output_rhythm_ch8).</summary>
            public int OutputRhythmCh8(uint phaseSelect, int rShift, int clipMax)
            {
                uint amOffset = _chip._lfoAm;
                int result = Op[0].ComputeVolume(Op[0].Phase, amOffset) >> rShift;

                uint phase = 0x100u | (phaseSelect << 9);
                result += Op[1].ComputeVolume(phase, amOffset) >> rShift;
                result = UWMath.Clamp(result, -clipMax - 1, clipMax);

                return result * 2;
            }
        }

        private readonly byte[] _registers = new byte[RegisterCount];
        private readonly Channel[] _channels = new Channel[ChannelCount];
        private readonly Operator[] _operators = new Operator[OperatorCount];

        private uint _envCounter;
        private uint _activeChannels = AllChannels;
        private uint _modifiedChannels = AllChannels;
        private uint _prepareCount;

        private ushort _lfoAmCounter;
        private ushort _lfoPmCounter;
        private uint _noiseLfsr = 1;
        private byte _lfoAm;

        public UWOpl2()
        {
            for (int op = 0; op < OperatorCount; op++)
                _operators[op] = new Operator(this, (uint)(op + 2 * (op / 6)));

            for (int ch = 0; ch < ChannelCount; ch++)
            {
                Channel channel = new Channel(this, (uint)ch);

                for (int index = 0; index < 2; index++)
                {
                    Operator op = _operators[s_channelOperators[ch, index]];
                    op.ChOffset = (uint)ch;
                    channel.Op[index] = op;
                }

                _channels[ch] = channel;
            }

            // ymfm leaves the register array uninitialised until reset(); start clean.
            Reset();
        }

        /// <summary>Back to the start: all registers zero, all notes off
        /// (ymfm fm_engine_base::reset; the LFO, noise and envelope counters keep running
        /// as in ymfm).</summary>
        public void Reset()
        {
            System.Array.Clear(_registers, 0, RegisterCount);
            _modifiedChannels = AllChannels;

            foreach (Channel channel in _channels)
                channel.Reset();

            foreach (Operator op in _operators)
                op.Reset();
        }

        /// <summary>A register write, as the original does it via port 0x388/0x389
        /// (ymfm ym3812::write_data -> fm_engine_base::write -> opl_registers_base::write).</summary>
        public void WriteRegister(int address, int value)
        {
            int index = address & 0xFF;
            byte data = (byte)(value & 0xFF);

            _modifiedChannels = AllChannels;

            // writes to the mode register with the high bit set ignore the low bits
            if (index == RegMode && Bitfield(data, 7) != 0)
                _registers[index] |= 0x80;
            else
                _registers[index] = data;

            if (index == 0xbd)
            {
                uint opMask = Bitfield(data, 5) != 0 ? Bitfield(data, 0, 5) : 0;
                _channels[6].KeyOnOff(Bitfield(opMask, 4) != 0 ? 3u : 0u, KeyonRhythm);
                _channels[7].KeyOnOff(Bitfield(opMask, 0) | (Bitfield(opMask, 3) << 1), KeyonRhythm);
                _channels[8].KeyOnOff(Bitfield(opMask, 2) | (Bitfield(opMask, 1) << 1), KeyonRhythm);
                return;
            }

            if ((index & 0xf0) == 0xb0)
            {
                int channel = index & 0x0f;

                if (channel < ChannelCount)
                    _channels[channel].KeyOnOff(Bitfield(data, 5) != 0 ? 15u : 0u, KeyonNormal);
            }
        }

        /// <summary>Fills the buffer with mono samples at 49716 Hz.</summary>
        public void Generate(short[] buffer, int count)
        {
            for (int at = 0; at < count; at++)
                buffer[at] = GenerateSample();
        }

        /// <summary>One sample, all nine channels mixed (ymfm ym3812::generate).</summary>
        public short GenerateSample()
        {
            Clock();
            int output = Output(1, 32767);

            // the YM3014 DAC receives a mantissa/exponent value; simulate the truncation
            return RoundtripFp(output);
        }

        /// <summary>ymfm fm_engine_base::clock.</summary>
        private void Clock()
        {
            // prepare when something was modified, and every 4096 samples to catch ending notes
            if (_modifiedChannels != 0 || _prepareCount++ >= 4096)
            {
                _activeChannels = 0;

                for (int ch = 0; ch < ChannelCount; ch++)
                    if (_channels[ch].Prepare())
                        _activeChannels |= 1u << ch;

                _modifiedChannels = 0;
                _prepareCount = 0;
            }

            // the OPL envelope clock divider is 1
            _envCounter += 4;

            int lfoRawPm = ClockNoiseAndLfo();

            for (int ch = 0; ch < ChannelCount; ch++)
                _channels[ch].Clock(_envCounter, lfoRawPm);
        }

        /// <summary>ymfm fm_engine_base::output for one output.</summary>
        private int Output(int rShift, int clipMax)
        {
            int sum = 0;
            uint chanMask = AllChannels & _activeChannels;

            if (RhythmEnable() != 0)
            {
                uint op13Phase = _operators[13].Phase;
                uint op17Phase = _operators[17].Phase;
                uint phaseSelect = (Bitfield(op13Phase, 2) ^ Bitfield(op13Phase, 7)) | Bitfield(op13Phase, 3)
                    | (Bitfield(op17Phase, 5) ^ Bitfield(op17Phase, 3));

                for (int ch = 0; ch < ChannelCount; ch++)
                {
                    if (Bitfield(chanMask, ch) == 0)
                        continue;

                    if (ch == 6)
                        sum += _channels[ch].OutputRhythmCh6(rShift);
                    else if (ch == 7)
                        sum += _channels[ch].OutputRhythmCh7(phaseSelect, rShift, clipMax);
                    else if (ch == 8)
                        sum += _channels[ch].OutputRhythmCh8(phaseSelect, rShift, clipMax);
                    else
                        sum += _channels[ch].Output2Op(rShift, clipMax);
                }
            }
            else
            {
                for (int ch = 0; ch < ChannelCount; ch++)
                    if (Bitfield(chanMask, ch) != 0)
                        sum += _channels[ch].Output2Op(rShift, clipMax);
            }

            return sum;
        }

        /// <summary>Noise LFSR and the two fixed-frequency LFOs; returns the raw PM value
        /// (ymfm opl_clock_noise_and_lfo).</summary>
        private int ClockNoiseAndLfo()
        {
            // 23-bit noise generator for the rhythm section
            _noiseLfsr <<= 1;
            _noiseLfsr |= Bitfield(_noiseLfsr, 23) ^ Bitfield(_noiseLfsr, 9) ^ Bitfield(_noiseLfsr, 8) ^ Bitfield(_noiseLfsr, 1);

            // AM LFO: 210*64 steps, a triangle; depth 0 divides by 2, depth 1 multiplies by 2
            uint amCounter = _lfoAmCounter++;

            if (amCounter >= 210 * 64 - 1)
                _lfoAmCounter = 0;

            int shift = 9 - 2 * (int)LfoAmDepth();
            _lfoAm = (byte)(((amCounter < 105 * 64) ? amCounter : (210 * 64 + 63 - amCounter)) >> shift);

            // PM LFO: 8192 steps in 8 chunks of 1024
            uint pmCounter = _lfoPmCounter++;
            return s_pmScale[Bitfield(pmCounter, 10, 3)] >> (int)(LfoPmDepth() ^ 1);
        }

        /// <summary>ymfm opl_registers_base::cache_operator_data.</summary>
        private void CacheOperatorData(uint chOffset, uint opOffset, OperatorCache cache)
        {
            cache.Waveform = (int)(OpWaveform(opOffset) % WaveformCount);

            uint blockFreq = cache.BlockFreq = ChBlockFreq(chOffset);

            // 4-bit keycode: the block plus one of the two top FNUM bits (by note select,
            // reversed from what the manual says)
            uint keycode = Bitfield(blockFreq, 10, 3) << 1;
            keycode |= Bitfield(blockFreq, 9 - (int)NoteSelect(), 1);

            // multiple as an x.1 value; 0 means 0.5, table 0,1,2,3,4,5,6,7,8,9,10,10,12,12,15,15
            uint multiple = OpMultiple(opOffset);
            cache.Multiple = ((multiple & 0xe) | Bitfield(0xc2aa, (int)multiple)) * 2;

            if (cache.Multiple == 0)
                cache.Multiple = 1;

            if (OpLfoPmEnable(opOffset) == 0)
                cache.PhaseStep = ComputePhaseStep(opOffset, cache, 0);
            else
                cache.PhaseStep = PhaseStepDynamic;

            cache.TotalLevel = OpTotalLevel(opOffset) << 3;

            uint ksl = OpKsl(opOffset);

            if (ksl != 0)
                cache.TotalLevel += KeyScaleAtten(Bitfield(blockFreq, 10, 3), Bitfield(blockFreq, 6, 4)) << (int)ksl;

            // 4-bit sustain level, but 15 means 31
            cache.EgSustain = OpSustainLevel(opOffset);
            cache.EgSustain |= (cache.EgSustain + 1) & 0x10;
            cache.EgSustain <<= 5;

            uint ksrVal = keycode >> (int)(2 * (OpKsr(opOffset) ^ 1));
            cache.EgRate[EgAttack] = EffectiveRate(OpAttackRate(opOffset) * 4, ksrVal);
            cache.EgRate[EgDecay] = EffectiveRate(OpDecayRate(opOffset) * 4, ksrVal);
            cache.EgRate[EgSustain] = OpEgSustain(opOffset) != 0 ? (byte)0 : EffectiveRate(OpReleaseRate(opOffset) * 4, ksrVal);
            cache.EgRate[EgRelease] = EffectiveRate(OpReleaseRate(opOffset) * 4, ksrVal);
            cache.EgRate[EgDepress] = 0x3f;
        }

        /// <summary>ymfm opl_compute_phase_step.</summary>
        private uint ComputePhaseStep(uint opOffset, OperatorCache cache, int lfoRawPm)
        {
            int activeLfoRawPm = OpLfoPmEnable(opOffset) != 0 ? lfoRawPm : 0;
            uint blockFreq = cache.BlockFreq;

            // frequency number as a 12-bit fraction, with the PM adjustment from its top bits
            uint fnum = Bitfield(blockFreq, 0, 10) << 2;
            fnum = unchecked(fnum + (((uint)activeLfoRawPm * Bitfield(blockFreq, 7, 3)) >> 1));
            fnum &= 0xfff;

            int block = (int)Bitfield(blockFreq, 10, 3);
            uint phaseStep = (fnum << block) >> 2;

            return (phaseStep * cache.Multiple) >> 1;
        }

        private static byte EffectiveRate(uint rawRate, uint ksr)
        {
            return rawRate == 0 ? (byte)0 : (byte)(rawRate + ksr < 63 ? rawRate + ksr : 63);
        }

        private static uint KeyScaleAtten(uint block, uint fnum4Msb)
        {
            int result = s_fnumToAtten[fnum4Msb] - 8 * (int)(block ^ 7);
            return result > 0 ? (uint)result : 0;
        }

        private static uint AbsSinAttenuation(uint input)
        {
            // the second half of the curve is a mirror image
            if (Bitfield(input, 8) != 0)
                input = ~input;

            return s_sinTable[input & 0xff];
        }

        /// <summary>5.8 logarithmic attenuation to 13-bit linear volume.</summary>
        private static uint AttenuationToVolume(uint input)
        {
            int shift = (int)(input >> 8);
            return shift < 32 ? (uint)s_powerTable[input & 0xff] >> shift : 0;
        }

        /// <summary>ymfm roundtrip_fp: the value after the YM3014 floating-point
        /// encode/decode.</summary>
        private static short RoundtripFp(int value)
        {
            if (value < -32768)
                return -32768;

            if (value > 32767)
                return 32767;

            int scanValue = value ^ (value >> 31);
            int exponent = 7 - CountLeadingZeros(unchecked((uint)(scanValue << 17)));

            if (exponent < 1)
                exponent = 1;

            exponent -= 1;
            int mask = (1 << exponent) - 1;
            return (short)(value & ~mask);
        }

        private static int CountLeadingZeros(uint value)
        {
            if (value == 0)
                return 32;

            int count = 0;

            while ((value & 0x80000000u) == 0)
            {
                value <<= 1;
                count++;
            }

            return count;
        }

        private static uint Bitfield(uint value, int start, int length = 1)
        {
            return (value >> start) & ((1u << length) - 1);
        }

        // register accessors (ymfm opl_registers_base, OPL2 variant)
        private uint Byte(uint offset, int start, int count, uint extraOffset = 0)
        {
            return Bitfield(_registers[offset + extraOffset], start, count);
        }

        private uint WaveformEnable() { return Byte(0x01, 5, 1); }
        private uint NoteSelect() { return Byte(0x08, 6, 1); }
        private uint LfoAmDepth() { return Byte(0xbd, 7, 1); }
        private uint LfoPmDepth() { return Byte(0xbd, 6, 1); }
        private uint RhythmEnable() { return Byte(0xbd, 5, 1); }
        private uint ChBlockFreq(uint chOffset) { return (Byte(0xb0, 0, 5, chOffset) << 8) | Byte(0xa0, 0, 8, chOffset); }
        private uint ChFeedback(uint chOffset) { return Byte(0xc0, 1, 3, chOffset); }
        private uint ChAlgorithm(uint chOffset) { return Byte(0xc0, 0, 1, chOffset); }
        private uint OpLfoAmEnable(uint opOffset) { return Byte(0x20, 7, 1, opOffset); }
        private uint OpLfoPmEnable(uint opOffset) { return Byte(0x20, 6, 1, opOffset); }
        private uint OpEgSustain(uint opOffset) { return Byte(0x20, 5, 1, opOffset); }
        private uint OpKsr(uint opOffset) { return Byte(0x20, 4, 1, opOffset); }
        private uint OpMultiple(uint opOffset) { return Byte(0x20, 0, 4, opOffset); }
        private uint OpKsl(uint opOffset) { uint temp = Byte(0x40, 6, 2, opOffset); return Bitfield(temp, 1) | (Bitfield(temp, 0) << 1); }
        private uint OpTotalLevel(uint opOffset) { return Byte(0x40, 0, 6, opOffset); }
        private uint OpAttackRate(uint opOffset) { return Byte(0x60, 4, 4, opOffset); }
        private uint OpDecayRate(uint opOffset) { return Byte(0x60, 0, 4, opOffset); }
        private uint OpSustainLevel(uint opOffset) { return Byte(0x80, 4, 4, opOffset); }
        private uint OpReleaseRate(uint opOffset) { return Byte(0x80, 0, 4, opOffset); }
        private uint OpWaveform(uint opOffset) { return WaveformEnable() != 0 ? Byte(0xe0, 0, 2, opOffset) : 0; }
    }
}
