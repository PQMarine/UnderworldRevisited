#nullable enable

using System;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S COMPRESSION (the first game has none):
    /// Haruhiko Okumura's LZSS of 1989, as Underworld Exhumed's docs/FORMATS.md ("Compression")
    /// describes the original's - a 4096-byte ring filled with spaces up to 4078, writing from 4078;
    /// groups of a flag byte, low bit first, then eight items: a 1 bit a literal byte, a 0 bit two
    /// bytes giving a ring position (b0 | (b1 &amp; 0xF0) &lt;&lt; 4) and a length ((b1 &amp; 0x0F) + 3).
    /// Like the original it stops when the compressed bytes run out, not at the expected length.
    ///
    /// ENCODING (the second game's archives are written compressed like DOS): Okumura's encoder with his
    /// binary search trees - the one 256 trees by the first byte, the
    /// longest match up to 18 and the latest of equal ones, a match of 2 or less written as a literal.
    /// It gives the shipped streams of BYT.ARK, CNV.ARK and LEV.ARK back byte for byte (the self-check
    /// holds it), so it is the original's choice of matches too.
    /// </summary>
    public static class UWLzss
    {
        private const int RingSize = 4096;

        private const int MaxMatch = 18;

        private const int Threshold = 2;

        /// <summary>Decodes count bytes of source from offset; expectedLength is the size the
        /// block says it decodes to (a hint for the buffer; the stream decides).</summary>
        public static byte[] Decode(byte[] source, int offset, int count, int expectedLength)
        {
            byte[] ring = new byte[RingSize];

            for (int at = 0; at < RingSize - MaxMatch; at++)
                ring[at] = 0x20;

            MemoryStream output = new MemoryStream(Math.Max(expectedLength, 0));
            int ringPosition = RingSize - MaxMatch;
            int end = Math.Min(source.Length, offset + count);
            int readAt = offset;
            int flags = 0;

            while (true)
            {
                flags >>= 1;

                if ((flags & 0x100) == 0)
                {
                    if (readAt >= end)
                        break;

                    // The high byte counts the eight items of the group.
                    flags = source[readAt++] | 0xFF00;
                }

                if ((flags & 1) != 0)
                {
                    if (readAt >= end)
                        break;

                    byte literal = source[readAt++];

                    output.WriteByte(literal);
                    ring[ringPosition] = literal;
                    ringPosition = (ringPosition + 1) & (RingSize - 1);
                }
                else
                {
                    if (readAt + 1 >= end)
                        break;

                    int first = source[readAt++];
                    int second = source[readAt++];
                    int position = first | ((second & 0xF0) << 4);
                    int length = (second & 0x0F) + Threshold + 1;

                    for (int step = 0; step < length; step++)
                    {
                        byte copied = ring[(position + step) & (RingSize - 1)];

                        output.WriteByte(copied);
                        ring[ringPosition] = copied;
                        ringPosition = (ringPosition + 1) & (RingSize - 1);
                    }
                }
            }

            return output.ToArray();
        }

        /// <summary>The LZSS stream of data (without the archive's length prefix); empty for no data.</summary>
        public static byte[] Encode(byte[] data)
        {
            return new Encoder(data).Run();
        }

        /// <summary>One encoding: the ring with its tail copy, and the trees over it - a node per ring
        /// position (NIL = RingSize) and 256 roots after them, one per first byte.</summary>
        private sealed class Encoder
        {
            private const int Nil = RingSize;

            private readonly byte[] _data;

            private readonly byte[] _ring = new byte[RingSize + MaxMatch - 1];

            private readonly int[] _left = new int[RingSize + 1];

            private readonly int[] _right = new int[RingSize + 257];

            private readonly int[] _parent = new int[RingSize + 1];

            private int _matchPosition;

            private int _matchLength;

            public Encoder(byte[] data)
            {
                _data = data ?? new byte[0];
            }

            public byte[] Run()
            {
                MemoryStream output = new MemoryStream();

                for (int at = RingSize + 1; at <= RingSize + 256; at++)
                    _right[at] = Nil;

                for (int at = 0; at < RingSize; at++)
                    _parent[at] = Nil;

                byte[] group = new byte[17];
                int groupLength = 1;
                int mask = 1;
                int start = 0;
                int ahead = RingSize - MaxMatch;
                int readAt = 0;
                int length = 0;

                for (int at = start; at < ahead; at++)
                    _ring[at] = 0x20;

                while (length < MaxMatch && readAt < _data.Length)
                    _ring[ahead + length++] = _data[readAt++];

                if (length == 0)
                    return output.ToArray();

                for (int at = 1; at <= MaxMatch; at++)
                    Insert(ahead - at);

                Insert(ahead);

                do
                {
                    if (_matchLength > length)
                        _matchLength = length;

                    if (_matchLength <= Threshold)
                    {
                        _matchLength = 1;
                        group[0] |= (byte)mask;
                        group[groupLength++] = _ring[ahead];
                    }
                    else
                    {
                        group[groupLength++] = (byte)_matchPosition;
                        group[groupLength++] = (byte)(((_matchPosition >> 4) & 0xF0) | (_matchLength - (Threshold + 1)));
                    }

                    mask = (mask << 1) & 0xFF;

                    if (mask == 0)
                    {
                        output.Write(group, 0, groupLength);
                        group[0] = 0;
                        groupLength = 1;
                        mask = 1;
                    }

                    int last = _matchLength;
                    int step = 0;

                    for (; step < last && readAt < _data.Length; step++)
                    {
                        byte nextByte = _data[readAt++];

                        Delete(start);
                        _ring[start] = nextByte;

                        // The copy of the ring's start after its end, so a match may run past it.
                        if (start < MaxMatch - 1)
                            _ring[start + RingSize] = nextByte;

                        start = (start + 1) & (RingSize - 1);
                        ahead = (ahead + 1) & (RingSize - 1);
                        Insert(ahead);
                    }

                    // The input has ended: the rest of the look-ahead is used up.
                    while (step++ < last)
                    {
                        Delete(start);
                        start = (start + 1) & (RingSize - 1);
                        ahead = (ahead + 1) & (RingSize - 1);

                        if (--length != 0)
                            Insert(ahead);
                    }
                }
                while (length > 0);

                if (groupLength > 1)
                    output.Write(group, 0, groupLength);

                return output.ToArray();
            }

            /// <summary>Puts the string at at into its tree and finds the longest match for it; a match of
            /// the full length replaces the older node.</summary>
            private void Insert(int at)
            {
                int compare = 1;
                int node = RingSize + 1 + _ring[at];

                _right[at] = Nil;
                _left[at] = Nil;
                _matchLength = 0;

                while (true)
                {
                    if (compare >= 0)
                    {
                        if (_right[node] != Nil)
                            node = _right[node];
                        else
                        {
                            _right[node] = at;
                            _parent[at] = node;

                            return;
                        }
                    }
                    else
                    {
                        if (_left[node] != Nil)
                            node = _left[node];
                        else
                        {
                            _left[node] = at;
                            _parent[at] = node;

                            return;
                        }
                    }

                    int length = 1;

                    for (; length < MaxMatch; length++)
                    {
                        compare = _ring[at + length] - _ring[node + length];

                        if (compare != 0)
                            break;
                    }

                    if (length > _matchLength)
                    {
                        _matchPosition = node;
                        _matchLength = length;

                        if (length >= MaxMatch)
                            break;
                    }
                }

                _parent[at] = _parent[node];
                _left[at] = _left[node];
                _right[at] = _right[node];
                _parent[_left[node]] = at;
                _parent[_right[node]] = at;

                if (_right[_parent[node]] == node)
                    _right[_parent[node]] = at;
                else
                    _left[_parent[node]] = at;

                _parent[node] = Nil;
            }

            /// <summary>Takes the node at at out of its tree.</summary>
            private void Delete(int at)
            {
                if (_parent[at] == Nil)
                    return;

                int node;

                if (_right[at] == Nil)
                    node = _left[at];
                else if (_left[at] == Nil)
                    node = _right[at];
                else
                {
                    node = _left[at];

                    if (_right[node] != Nil)
                    {
                        do
                        {
                            node = _right[node];
                        }
                        while (_right[node] != Nil);

                        _right[_parent[node]] = _left[node];
                        _parent[_left[node]] = _parent[node];
                        _left[node] = _left[at];
                        _parent[_left[at]] = node;
                    }

                    _right[node] = _right[at];
                    _parent[_right[at]] = node;
                }

                _parent[node] = _parent[at];

                if (_right[_parent[at]] == at)
                    _right[_parent[at]] = node;
                else
                    _left[_parent[at]] = node;

                _parent[at] = Nil;
            }
        }
    }
}
