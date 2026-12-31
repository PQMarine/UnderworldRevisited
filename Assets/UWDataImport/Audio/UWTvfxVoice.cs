#nullable enable

namespace UWDataImport.Audio
{
    /// <summary>
    /// One voice of the TVFX effect engine ("time-varying effects") of the Miles AdLib driver.
    ///
    /// This is how the game's sound effects sound: not a sample, but a small program per
    /// effect (UW.AD, bank 1) that updates eight parameters of an OPL2 channel sixty times per
    /// second - pitch, two levels, priority, feedback, two multipliers,
    /// waveform. Each parameter has its own bytecode stream of steps (counter,
    /// increment per tick), set commands (FFFF value, FFFE base register) and jumps (0000
    /// offset). On key-on the key-on stream runs, after the program's duration the
    /// release stream, until both levels have fallen below 0x400.
    ///
    /// Rebuilt after the reference (UnderworldGodot, TvfxVoice.cs), including its corrections:
    /// the stream offsets lie two bytes behind the header value, jumps are signed,
    /// the change flags are ORed together, the release end counts unsigned.
    ///
    /// Driver constants are checked against the AdLib driver shipped with the game,
    /// SOUND\ADLIB.ADV (AIL 2.0 real-mode driver, "Copyright (C) 1991 John Miles", code
    /// offsets = file offsets; SBFM/SBPFM/PASFM.ADV contain the same code):
    /// velocity table at 0x0DD5 (looked up with velocity >> 3 at 0x261A), release clamp at
    /// 0x0739 (level 1) and 0x0794 (level 2), release end below 0x400 at 0x086C, volume
    /// composite at 0x207E. (The AIL 2.0 source was also released by John Miles on
    /// 2000-05-26 as "open-source freeware, usable by anyone for any purpose".)
    /// </summary>
    public class UWTvfxVoice
    {
        public enum PhaseEnum
        {
            Idle,
            KeyOn,
            Release
        }

        /// <summary>
        /// The velocity curve of the Miles driver (ADLIB.ADV file offset 0x0DD5, sixteen values,
        /// identical in the other FM drivers): the upper four bits of a velocity become a volume
        /// factor between 82 and 127.
        /// Completely quiet does not exist - silence comes from distance alone.
        /// </summary>
        public static readonly byte[] VelocityGraph =
        {
            82, 85, 88, 91, 94, 97, 100, 103, 106, 109, 112, 115, 118, 121, 124, 127
        };

        /// <summary>The factor for a velocity plus offset, both 0 to 127.</summary>
        public static byte ComputeVolumeScale(int baseVelocity, int velocityOffset)
        {
            int effective = baseVelocity + velocityOffset;

            if (effective < 0)
                effective = 0;

            if (effective > 0x7F)
                effective = 0x7F;

            return VelocityGraph[effective >> 3];
        }

        private static readonly int[] s_modulatorOffsets = { 0x00, 0x01, 0x02, 0x08, 0x09, 0x0A, 0x10, 0x11, 0x12 };

        private static readonly int[] s_carrierOffsets = { 0x03, 0x04, 0x05, 0x0B, 0x0C, 0x0D, 0x13, 0x14, 0x15 };

        public int Channel { get; private set; }

        public PhaseEnum Phase { get; private set; } = PhaseEnum.Idle;

        public UWAdlibBank.TvfxPatch? Patch { get; private set; }

        private readonly ushort[] _accumulator = new ushort[8];

        private readonly ushort[] _counter = new ushort[8];

        private readonly short[] _increment = new short[8];

        private readonly int[] _cursorWord = new int[8];

        private byte _blockBase;

        private byte _kslModulator, _kslCarrier;

        private byte _feedbackBase;

        private byte _avekmModulatorBase, _avekmCarrierBase;

        private byte _adModulator, _srModulator, _adCarrier, _srCarrier;

        private int _updateMask;

        private bool _envelopeDirty;

        private int _phaseTicks;

        private int _lifetimeTicks;

        private byte _volumeScale = 127;

        public UWTvfxVoice(int channel)
        {
            Channel = channel;
        }

        /// <summary>
        /// Starts the program on this voice. lifetimeTicks in sixtieths of a second, -1 for
        /// unlimited (the sound then ends through its own program).
        /// </summary>
        public void StartKeyOn(UWAdlibBank.TvfxPatch patch, int lifetimeTicks, byte volumeScale)
        {
            Patch = patch;
            Phase = PhaseEnum.KeyOn;
            _phaseTicks = 0;
            _lifetimeTicks = lifetimeTicks;
            _volumeScale = volumeScale;

            for (int at = 0; at < 8; at++)
            {
                _accumulator[at] = patch.Parameters[at].InitialValue;
                _counter[at] = 1;
                _increment[at] = 0;
                _cursorWord[at] = (patch.Parameters[at].KeyOnOffset / 2) + 1;
            }

            ResetBases(patch);

            _adModulator = patch.KeyOnAdModulator;
            _srModulator = patch.KeyOnSrModulator;
            _adCarrier = patch.KeyOnAdCarrier;
            _srCarrier = patch.KeyOnSrCarrier;
            _envelopeDirty = true;
            _updateMask = 0xFF;
        }

        private void ResetBases(UWAdlibBank.TvfxPatch patch)
        {
            _blockBase = patch.Type == UWAdlibBank.TvfxType.TvInstrument ? (byte)0x20 : (byte)0x28;
            _kslModulator = _kslCarrier = 0;
            _feedbackBase = 0;
            _avekmModulatorBase = _avekmCarrierBase = 0x20;
        }

        /// <summary>One sixtieth further: advance all eight streams, switch phases.</summary>
        public void ServiceTick()
        {
            UWAdlibBank.TvfxPatch? patch = Patch;

            if (Phase == PhaseEnum.Idle || patch == null)
                return;

            for (int at = 0; at < 8; at++)
            {
                bool changed = false;

                if (_increment[at] != 0)
                {
                    ushort previous = _accumulator[at];
                    ushort next = (ushort)(previous + (ushort)_increment[at]);

                    // During release a level must not wrap around below zero: if the
                    // top bit flips and the new value lies on the same side as the increment,
                    // it stays at zero (ADLIB.ADV 0x0739 / 0x0794).
                    if (Phase == PhaseEnum.Release && (at == 1 || at == 2))
                    {
                        int flipped = (previous ^ next) & 0x8000;
                        int sameSide = (next ^ (ushort)_increment[at]) & 0x8000;

                        if (flipped != 0 && sameSide == 0)
                            next = 0;
                    }

                    _accumulator[at] = next;
                    changed = true;
                }

                if (_counter[at] > 0)
                    _counter[at]--;

                if (_counter[at] == 0)
                {
                    AdvanceSegment(patch, at);
                    changed = true;
                }

                if (changed)
                    _updateMask |= 1 << at;
            }

            _phaseTicks++;

            // After duration plus one ticks the key goes up; a TV instrument holds until
            // someone cuts it off.
            int trigger = patch.Type == UWAdlibBank.TvfxType.TvInstrument ? 0x10000 : patch.Duration + 1;

            if (Phase == PhaseEnum.KeyOn && _phaseTicks >= trigger)
                EnterRelease(patch);

            if (Phase == PhaseEnum.Release && _phaseTicks > 0
                && _accumulator[1] < 0x400 && _accumulator[2] < 0x400)
                Phase = PhaseEnum.Idle;

            if (_lifetimeTicks > 0)
            {
                _lifetimeTicks--;

                if (_lifetimeTicks == 0)
                    Phase = PhaseEnum.Idle;
            }
        }

        /// <summary>
        /// Cuts a HELD sound off: the original keeps the water sound going while one is in it
        /// and ends it by hand when one leaves (SurfaceFootsteps_seg034_2F89_713 keeps the
        /// handle in dseg_5c99_77E and gives it back through seg014_1DC5_BFD). Without this a
        /// voice can only end by its own program or by its lifetime.
        /// </summary>
        public void Release()
        {
            if (Phase == PhaseEnum.KeyOn && Patch != null)
                EnterRelease(Patch);
        }

        private void EnterRelease(UWAdlibBank.TvfxPatch patch)
        {
            Phase = PhaseEnum.Release;
            _phaseTicks = 0;

            for (int at = 0; at < 8; at++)
            {
                _cursorWord[at] = (patch.Parameters[at].ReleaseOffset / 2) + 1;
                _counter[at] = 1;
                _increment[at] = 0;
            }

            ResetBases(patch);

            _adModulator = patch.ReleaseAdModulator;
            _srModulator = patch.ReleaseSrModulator;
            _adCarrier = patch.ReleaseAdCarrier;
            _srCarrier = patch.ReleaseSrCarrier;
            _envelopeDirty = true;
            _updateMask = 0xFF;
        }

        /// <summary>Reads the stream of one parameter up to the next step (at most ten
        /// entries).</summary>
        private void AdvanceSegment(UWAdlibBank.TvfxPatch patch, int index)
        {
            byte[] raw = patch.Raw;

            for (int iteration = 0; iteration < 10; iteration++)
            {
                int bytePos = _cursorWord[index] * 2;

                if (bytePos < 0 || bytePos + 4 > raw.Length)
                {
                    _counter[index] = 0xFFFF;
                    _increment[index] = 0;
                    return;
                }

                int word0 = raw[bytePos] | (raw[bytePos + 1] << 8);
                int word1 = raw[bytePos + 2] | (raw[bytePos + 3] << 8);

                if (word0 == 0x0000)
                {
                    // Jump by a signed byte offset.
                    _cursorWord[index] += ((short)word1) / 2;
                    continue;
                }

                _cursorWord[index] += 2;

                if (word0 == 0xFFFF)
                {
                    _accumulator[index] = (ushort)word1;
                    continue;
                }

                if (word0 == 0xFFFE)
                {
                    ApplySetBase(patch, index, word1);
                    continue;
                }

                _counter[index] = (ushort)word0;
                _increment[index] = (short)word1;
                return;
            }

            _counter[index] = 0xFFFF;
            _increment[index] = 0;
        }

        private void ApplySetBase(UWAdlibBank.TvfxPatch patch, int index, int data)
        {
            switch (index)
            {
                case 0:
                {
                    byte block = (byte)((data >> 8) & 0xFF);

                    if (patch.Type == UWAdlibBank.TvfxType.TvInstrument)
                        block &= 0xE0;

                    _blockBase = block;
                    break;
                }

                case 1: _kslModulator = (byte)(data & 0xFF); break;
                case 2: _kslCarrier = (byte)(data & 0xFF); break;
                case 4: _feedbackBase = (byte)((data >> 8) & 0xFF); break;
                case 5: _avekmModulatorBase = (byte)(data & 0xFF); break;
                case 6: _avekmCarrierBase = (byte)(data & 0xFF); break;
            }
        }

        /// <summary>
        /// Writes whatever has changed since last time to the chip. If the voice has
        /// just ended, the key goes up - otherwise the note would sound forever.
        /// </summary>
        public void EmitRegisters(UWOpl2 chip)
        {
            int modulator = s_modulatorOffsets[Channel];
            int carrier = s_carrierOffsets[Channel];

            if (_envelopeDirty)
            {
                chip.WriteRegister(0x60 + modulator, _adModulator);
                chip.WriteRegister(0x60 + carrier, _adCarrier);
                chip.WriteRegister(0x80 + modulator, _srModulator);
                chip.WriteRegister(0x80 + carrier, _srCarrier);
                _envelopeDirty = false;
            }

            if ((_updateMask & (1 << 5)) != 0)
                chip.WriteRegister(0x20 + modulator, (_accumulator[5] >> 12) | _avekmModulatorBase);

            if ((_updateMask & (1 << 6)) != 0)
                chip.WriteRegister(0x20 + carrier, (_accumulator[6] >> 12) | _avekmCarrierBase);

            if ((_updateMask & (1 << 1)) != 0)
            {
                // AN ADDITIVE VOICE IS HEARD THROUGH BOTH OPERATORS, so the modulator has to be
                // scaled by the volume as well - otherwise it stays at full level and the effect
                // hardly gets quieter. The driver does exactly this (ADLIB.ADV 0x207E), and so does our
                // music path (UWAdlibMusicDriver, IsAdditive).
                // With FM connection the modulator only bends the carrier and its level is a
                // timbre, not a volume - it stays untouched.
                int levelIn = (_accumulator[1] >> 10) & 0x3F;

                if ((_feedbackBase & 1) != 0)
                    levelIn = (levelIn * _volumeScale) / 127;

                chip.WriteRegister(0x40 + modulator, ((~levelIn) & 0x3F) | _kslModulator);
            }

            if ((_updateMask & (1 << 2)) != 0)
            {
                // The carrier level is scaled linearly by the volume factor and then converted
                // back into the chip's attenuation (ADLIB.ADV 0x207E). Channel volume and
                // expression do not come in here: an effect is started directly and has no
                // controllers - the music path composes them (UWAdlibMusicDriver).
                int volumeIn = (_accumulator[2] >> 10) & 0x3F;
                int scaled = (volumeIn * _volumeScale) / 127;
                int tl = (~scaled) & 0x3F;

                chip.WriteRegister(0x40 + carrier, tl | _kslCarrier);
            }

            if ((_updateMask & (1 << 4)) != 0)
                chip.WriteRegister(0xC0 + Channel, ((_accumulator[4] >> 12) & 0x0E) | (_feedbackBase & 1));

            if ((_updateMask & (1 << 7)) != 0)
            {
                chip.WriteRegister(0xE0 + modulator, (_accumulator[7] >> 8) & 0x07);
                chip.WriteRegister(0xE0 + carrier, _accumulator[7] & 0x07);
            }

            bool writeFrequency = (_updateMask & 1) != 0 || Phase == PhaseEnum.Idle;

            if (writeFrequency)
            {
                int frequency = _accumulator[0] >> 6;

                chip.WriteRegister(0xA0 + Channel, frequency & 0xFF);

                int b0 = (frequency >> 8) | _blockBase;

                if (Phase == PhaseEnum.Idle)
                    b0 &= ~0x20;

                chip.WriteRegister(0xB0 + Channel, b0);
            }

            _updateMask = 0;
        }
    }
}
