#nullable enable

using System.Collections.Generic;
using System.IO;

namespace UWDataImport.Audio
{
    /// <summary>
    /// A sound effect in Creative Voice format (*.VOC) from the "sound" folder. The format
    /// is not an Underworld invention but the standard format of the Sound Blaster era; the
    /// game documentation explicitly refers to it.
    ///
    /// Structure: a 26-byte header with the Signature "Creative Voice File", followed by
    /// a chain of blocks. Each block starts with a type byte and a 24-bit length.
    /// For Underworld five types are enough - everything else is skipped instead of guessed.
    ///
    /// The sample rate is stored as a "time constant" in the data and results in
    /// 1000000 / (256 - time constant). The game's files are thus at around 12 kHz,
    /// 8 bit, mono, uncompressed.
    /// </summary>
    public class UWVoc
    {
        private const int HeaderSize = 0x1A;

        private const int BlockSoundData = 1;

        private const int BlockSoundContinue = 2;

        private const int BlockSilence = 3;

        private const int BlockExtended = 8;

        private const int BlockNewSoundData = 9;

        private const int BlockTerminator = 0;

        /// <summary>Sample rate in hertz.</summary>
        public int SampleRate { get; private set; }

        /// <summary>The samples, normalised to -1 to 1 - that is how a Unity
        /// AudioClip expects them.</summary>
        public float[] Samples { get; private set; }

        public int Channels { get; private set; }

        public bool IsLoaded { get; private set; }

        public UWVoc(string fileName)
        {
            Channels = 1;
            Samples = new float[0];

            if (!File.Exists(fileName))
                return;

            byte[] data = File.ReadAllBytes(fileName);

            if (data.Length < HeaderSize || !HasSignature(data))
                return;

            // The header size is stored in the file itself - do not use the constant,
            // in case a file has a different header.
            int cursor = data[0x14] | (data[0x15] << 8);
            List<float> samples = new List<float>();

            while (cursor < data.Length)
            {
                int type = data[cursor];

                if (type == BlockTerminator)
                    break;

                if (cursor + 3 >= data.Length)
                    break;

                int length = data[cursor + 1]
                    | (data[cursor + 2] << 8)
                    | (data[cursor + 3] << 16);

                int payload = cursor + 4;

                switch (type)
                {
                    case BlockSoundData:
                        if (payload + 1 < data.Length)
                        {
                            SetSampleRateFromTimeConstant(data[payload]);
                            AppendUnsigned8(samples, data, payload + 2, length - 2);
                        }

                        break;

                    case BlockSoundContinue:
                        AppendUnsigned8(samples, data, payload, length);
                        break;

                    case BlockSilence:
                        // The length in samples is stored in the block, not in the block length.
                        if (payload + 2 < data.Length)
                        {
                            int silence = data[payload] | (data[payload + 1] << 8);
                            SetSampleRateFromTimeConstant(data[payload + 2]);

                            for (int index = 0; index <= silence; index++)
                                samples.Add(0f);
                        }

                        break;

                    case BlockExtended:
                        // Stereo and higher rates - does not occur in uw1, only read
                        // along so that the channel count is correct.
                        if (payload + 3 < data.Length)
                            Channels = data[payload + 3] + 1;

                        break;

                    case BlockNewSoundData:
                        if (payload + 11 < data.Length)
                        {
                            SampleRate = data[payload]
                                | (data[payload + 1] << 8)
                                | (data[payload + 2] << 16)
                                | (data[payload + 3] << 24);
                            Channels = data[payload + 5];
                            AppendUnsigned8(samples, data, payload + 12, length - 12);
                        }

                        break;
                }

                cursor = payload + length;
            }

            Samples = samples.ToArray();
            IsLoaded = Samples.Length > 0 && SampleRate > 0;
        }

        private void SetSampleRateFromTimeConstant(byte timeConstant)
        {
            // 256 minus time constant must not become 0.
            int divisor = 256 - timeConstant;

            if (divisor > 0)
                SampleRate = 1000000 / divisor;
        }

        private static void AppendUnsigned8(List<float> target, byte[] data, int start, int count)
        {
            for (int index = 0; index < count; index++)
            {
                int position = start + index;

                if (position >= data.Length)
                    break;

                // 8-bit VOC data is unsigned, 0x80 is the rest position.
                target.Add((data[position] - 128) / 128f);
            }
        }

        private static bool HasSignature(byte[] data)
        {
            const string Signature = "Creative Voice File";

            for (int index = 0; index < Signature.Length; index++)
            {
                if (data[index] != Signature[index])
                    return false;
            }

            return true;
        }
    }
}
