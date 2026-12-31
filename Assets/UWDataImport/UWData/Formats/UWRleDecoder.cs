#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Run-length decoder for the compressed images of Ultima Underworld
    /// (uw-formats.txt 3.2.2). The word size depends on the compression type:
    ///
    ///   Type 08 -> 4 bits per word
    ///   Type 06 -> 5 bits per word
    ///
    /// Why this exists next to the decoder already in UWTexture: that one works on
    /// nibbles only and can therefore only do type 08. The critter animations use type 06,
    /// i.e. 5-bit words that do not sit on byte boundaries - that needs a real
    /// bitstream reader. This class is kept general and could replace the older decoder
    /// later.
    ///
    /// The resulting words are NOT palette indices yet, but indices into an
    /// auxiliary palette (16 or 32 entries) that only then maps to the real 256 colours.
    /// </summary>
    public static class UWRleDecoder
    {
        private class Bitstream
        {
            private readonly byte[] _data;

            private readonly int _wordSize;

            private int _bitPosition;

            public Bitstream(byte[] data, int start, int wordSize)
            {
                _data = data;
                _bitPosition = start * 8;
                _wordSize = wordSize;
            }

            public bool AtEnd => (_bitPosition + _wordSize) > (_data.Length * 8);

            /// <summary>Reads one word, most significant bit first, across byte boundaries.</summary>
            public int ReadWord()
            {
                int result = 0;

                for (int bit = 0; bit < _wordSize; bit++)
                {
                    int byteIndex = _bitPosition >> 3;

                    if (byteIndex >= _data.Length)
                        return result << (_wordSize - bit - 1);

                    int shift = 7 - (_bitPosition & 7);
                    result = (result << 1) | ((_data[byteIndex] >> shift) & 1);
                    _bitPosition++;
                }

                return result;
            }

            /// <summary>A number made of one, three or six words: a first word of zero is
            /// followed by two more, and if those are zero too, by three more. Even at word size 5 the words are only shifted by 4 bits - that is
            /// what the format description says, so the words overlap
            /// arithmetically.</summary>
            public int ReadCount()
            {
                int word = ReadWord();

                if (word != 0)
                    return word;

                int count = (ReadWord() << 4) | ReadWord();

                if (count != 0)
                    return count;

                return (((ReadWord() << 4) | ReadWord()) << 4) | ReadWord();
            }
        }

        /// <summary>
        /// Decodes up to maxWords words. Returns the raw words, not yet translated through
        /// the auxiliary palette.
        /// </summary>
        public static byte[] Decode(byte[] data, int start, int wordSize, int maxWords)
        {
            List<byte> result = new List<byte>(maxWords);
            Bitstream stream = new Bitstream(data, start, wordSize);

            // The decoder alternates between repeat records and raw data records. It starts with
            // a repeat record; a count of 1 there skips it (see below).
            bool repeatStage = true;

            while (result.Count < maxWords && !stream.AtEnd)
            {
                int count = stream.ReadCount();

                if (repeatStage)
                {
                    if (count == 1)
                    {
                        // Record skipped - the next one is a raw data record again.
                        // Happens at the start of a file when the image should begin
                        // directly with raw data.
                        repeatStage = false;
                        continue;
                    }

                    if (count == 2)
                    {
                        // Multiple repeat: the next number says how many
                        // repeat records follow in a row.
                        int repeats = stream.ReadCount();

                        for (int index = 0; index < repeats && result.Count < maxWords && !stream.AtEnd; index++)
                        {
                            int innerCount = stream.ReadCount();
                            byte innerWord = (byte)stream.ReadWord();

                            Append(result, innerWord, innerCount, maxWords);
                        }

                        repeatStage = false;
                        continue;
                    }

                    byte word = (byte)stream.ReadWord();
                    Append(result, word, count, maxWords);
                    repeatStage = false;
                }
                else
                {
                    for (int index = 0; index < count && result.Count < maxWords && !stream.AtEnd; index++)
                        result.Add((byte)stream.ReadWord());

                    repeatStage = true;
                }
            }

            // Pad images whose data stream ends early with 0 instead of returning
            // fewer words - the caller expects width*height.
            while (result.Count < maxWords)
                result.Add(0);

            return result.ToArray();
        }

        private static void Append(List<byte> target, byte word, int count, int maxWords)
        {
            for (int index = 0; index < count && target.Count < maxWords; index++)
                target.Add(word);
        }
    }
}
