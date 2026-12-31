#nullable enable

using System.Collections.Generic;
using System.IO;
using UWDataImport.UWData;

namespace UWDataImport.Audio
{
    /// <summary>
    /// The AdLib timbre library UW.AD in the format of the Miles Sound library (AIL 2.0).
    ///
    /// LAYOUT: at the front a directory of six-byte entries - patch number, bank,
    /// file offset -, terminated by FF FF. Each entry points to a record that starts with
    /// its length. The length tells the kind:
    ///
    ///   Bank 0, 128 records of 14 bytes    melodic instruments 0 to 127 (General MIDI numbers)
    ///   Bank 127, 24 records of 14 bytes   drums, number = note of MIDI channel 10
    ///   Bank 1, 23 records of 194 to 354   TVFX effect programs (see UWTvfxVoice)
    ///
    /// ONE 14-BYTE RECORD (length, transpose, then eleven register values): modulator 0x20,
    /// 0x40, 0x60, 0x80, 0xE0, then feedback/connection 0xC0, then the carrier in
    /// the same order. The order is checked against the data: that way attack rates
    /// (0xF1) and waveforms (0 to 3) sit where they belong. For drums the
    /// transpose is the absolute note at which the sound is played.
    /// </summary>
    public class UWAdlibBank
    {
        public class MelodicPatch
        {
            public sbyte Transpose;

            /// <summary>0x20, 0x40, 0x60, 0x80, 0xE0 of the modulator.</summary>
            public byte[] Modulator = new byte[5];

            /// <summary>Register 0xC0: feedback in bits 1-3, bit 0 additive.</summary>
            public byte FeedbackConnection;

            /// <summary>0x20, 0x40, 0x60, 0x80, 0xE0 of the carrier.</summary>
            public byte[] Carrier = new byte[5];

            public bool IsAdditive => (FeedbackConnection & 1) != 0;
        }

        /// <summary>One of the eight animated quantities of an effect program.</summary>
        public struct TvfxParameter
        {
            public ushort InitialValue;

            public ushort KeyOnOffset;

            public ushort ReleaseOffset;
        }

        public enum TvfxType : byte
        {
            BankInstrument = 0,
            TvInstrument = 1,
            TvEffect = 2,
            Opl3Instrument = 3
        }

        /// <summary>
        /// A TVFX program (bank 1): 54-byte header with eight parameter triples (initial value,
        /// offset of the key-on stream, offset of the release stream), then optionally eight bytes
        /// of envelopes (present if the first key-on offset is not 0x34), then the
        /// streams themselves - bytecode for the state machine in UWTvfxVoice.
        ///
        /// Layout after the reference (UnderworldGodot, TvfxPatch.cs, which cites the Miles
        /// AIL driver source for it; the driver code itself ships with the game as
        /// SOUND\ADLIB.ADV).
        /// </summary>
        public class TvfxPatch
        {
            public byte[] Raw;

            public int Size;

            public sbyte Transpose;

            public TvfxType Type;

            public int Duration;

            public TvfxParameter[] Parameters = new TvfxParameter[8];

            public bool HasEnvelopeBlock;

            public byte KeyOnAdCarrier, KeyOnSrCarrier, KeyOnAdModulator, KeyOnSrModulator;

            public byte ReleaseAdCarrier, ReleaseSrCarrier, ReleaseAdModulator, ReleaseSrModulator;

            public TvfxPatch(byte[] raw)
            {
                Raw = raw;
                Size = UWBinary.Read16(raw, 0);
                Transpose = (sbyte)raw[2];
                Type = (TvfxType)raw[3];
                Duration = UWBinary.Read16(raw, 4);

                for (int at = 0; at < 8; at++)
                {
                    int offset = 6 + (at * 6);

                    Parameters[at] = new TvfxParameter
                    {
                        InitialValue = (ushort)UWBinary.Read16(raw, offset),
                        KeyOnOffset = (ushort)UWBinary.Read16(raw, offset + 2),
                        ReleaseOffset = (ushort)UWBinary.Read16(raw, offset + 4)
                    };
                }

                HasEnvelopeBlock = Parameters[0].KeyOnOffset != 0x34;

                if (HasEnvelopeBlock && raw.Length >= 0x3E)
                {
                    // In each pair the SR register comes first, the AD register after it.
                    KeyOnSrCarrier = raw[0x36];
                    KeyOnAdCarrier = raw[0x37];
                    KeyOnSrModulator = raw[0x38];
                    KeyOnAdModulator = raw[0x39];
                    ReleaseSrCarrier = raw[0x3A];
                    ReleaseAdCarrier = raw[0x3B];
                    ReleaseSrModulator = raw[0x3C];
                    ReleaseAdModulator = raw[0x3D];
                }
                else
                {
                    KeyOnAdCarrier = KeyOnAdModulator = ReleaseAdCarrier = ReleaseAdModulator = 0xFF;
                    KeyOnSrCarrier = KeyOnSrModulator = ReleaseSrCarrier = ReleaseSrModulator = 0x0F;
                }
            }
        }

        private const int MelodicPatchSize = 14;

        private const int Mt32PatchSize = 248;

        private const int DrumBank = 127;

        private const int EffectBank = 1;

        private readonly Dictionary<int, MelodicPatch> _melodic = new Dictionary<int, MelodicPatch>();

        private readonly Dictionary<int, MelodicPatch> _drums = new Dictionary<int, MelodicPatch>();

        private readonly Dictionary<int, TvfxPatch> _effects = new Dictionary<int, TvfxPatch>();

        public bool IsLoaded { get; private set; }

        public int MelodicCount => _melodic.Count;

        public int DrumCount => _drums.Count;

        public int EffectCount => _effects.Count;

        public UWAdlibBank(string fileName)
        {
            if (!File.Exists(fileName))
                return;

            byte[] data = File.ReadAllBytes(fileName);
            int cursor = 0;

            while (cursor + 6 <= data.Length)
            {
                int patchNumber = data[cursor];
                int bank = data[cursor + 1];

                if (patchNumber == 0xFF && bank == 0xFF)
                    break;

                int offset = data[cursor + 2] | (data[cursor + 3] << 8)
                    | (data[cursor + 4] << 16) | (data[cursor + 5] << 24);

                cursor += 6;

                if (offset < 0 || offset + 2 > data.Length)
                    continue;

                int size = UWBinary.Read16(data, offset);

                if (size < 2 || offset + size > data.Length)
                    continue;

                if (size == MelodicPatchSize)
                {
                    MelodicPatch patch = new MelodicPatch
                    {
                        Transpose = (sbyte)data[offset + 2]
                    };

                    for (int at = 0; at < 5; at++)
                    {
                        patch.Modulator[at] = data[offset + 3 + at];
                        patch.Carrier[at] = data[offset + 9 + at];
                    }

                    patch.FeedbackConnection = data[offset + 8];

                    if (bank == DrumBank)
                        _drums[patchNumber] = patch;
                    else if (bank == 0)
                        _melodic[patchNumber] = patch;

                    continue;
                }

                if (size == Mt32PatchSize)
                    continue;

                if (bank == EffectBank)
                {
                    byte[] raw = new byte[size];
                    System.Array.Copy(data, offset, raw, 0, size);
                    _effects[patchNumber] = new TvfxPatch(raw);
                }
            }

            IsLoaded = _melodic.Count > 0 || _effects.Count > 0;
        }

        public MelodicPatch? GetMelodic(int patch)
        {
            MelodicPatch found;

            return _melodic.TryGetValue(patch, out found) ? found : null;
        }

        /// <summary>The drum for a note on channel 10.</summary>
        public MelodicPatch? GetDrum(int note)
        {
            MelodicPatch patch;

            return _drums.TryGetValue(note, out patch) ? patch : null;
        }

        public TvfxPatch? GetEffect(int patch)
        {
            TvfxPatch found;

            return _effects.TryGetValue(patch, out found) ? found : null;
        }
    }
}
