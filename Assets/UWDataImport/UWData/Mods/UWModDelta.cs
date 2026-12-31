#nullable enable

using System;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A DELTA OF THE UNDERWORLD EDITOR'S MOD FORMAT 2 (.uwd inside a .uwmod; the editor's docs/mod-format.md, "The
    /// delta"; Docs/MOD-SUPPORT-PLAN.md): how to make an edited file from one exact original -
    /// COPY runs of the original, ADD the mod's own bytes, and for the second game's archives BLOCK, one block
    /// of the original unpacked, changed by a nested delta and packed again. Written here from the format's
    /// description; his Delta.Apply (MIT) was read for the cases the description leaves open.
    ///
    ///   "UWD2"  v:baseLength  v:targetLength  op*  0x00
    ///   0x01 COPY   z:offset from the end of the previous COPY, v:length
    ///   0x02 ADD    v:length, the bytes
    ///   0x03 BLOCK  v:block of the original archive, a mode byte (1 LZSS with its length prefix, 0 plain),
    ///               a nested delta of COPY and ADD from the block's start, ending with 0x00
    ///
    /// Numbers are unsigned LEB128 (v), signed ones zigzag-coded (z). A delta is untrusted: reading outside
    /// the original, a wrong length or an unknown op is refused with InvalidDataException.
    /// </summary>
    public static class UWModDelta
    {
        private const byte OpEnd = 0x00;

        private const byte OpCopy = 0x01;

        private const byte OpAdd = 0x02;

        private const byte OpBlock = 0x03;

        private const byte BlockPlain = 0;

        private const byte BlockLzss = 1;

        private static readonly byte[] s_magic = { (byte)'U', (byte)'W', (byte)'D', (byte)'2' };

        /// <summary>The edited file from its original and the delta; InvalidDataException where the delta does not fit.</summary>
        public static byte[] Apply(byte[] original, byte[] delta)
        {
            if (original == null || delta == null)
                throw new InvalidDataException("no original or no delta");

            Reader reader = new Reader(delta);

            foreach (byte magic in s_magic)
            {
                if (reader.Byte() != magic)
                    throw new InvalidDataException("not a delta (UWD2)");
            }

            long baseLength = reader.Unsigned();
            long target = reader.Unsigned();

            if (baseLength != original.Length)
                throw new InvalidDataException("made from a file of " + baseLength + " bytes, not " + original.Length);

            byte[] output = new byte[target];
            int pos = 0;

            Run(reader, original, output, ref pos);

            if (!reader.AtEnd)
                throw new InvalidDataException("bytes after the delta's end");

            if (pos != output.Length)
                throw new InvalidDataException("gives " + pos + " bytes, not the " + target + " it promises");

            return output;
        }

        private static void Run(Reader reader, byte[] source, byte[] output, ref int pos)
        {
            long previousEnd = 0;

            while (true)
            {
                byte op = reader.Byte();

                if (op == OpEnd)
                    return;

                if (op == OpCopy)
                {
                    long offset = previousEnd + reader.Signed();
                    long length = reader.Unsigned();

                    if (offset < 0 || offset + length > source.Length)
                        throw new InvalidDataException("copies from outside the original");

                    if (pos + length > output.Length)
                        throw new InvalidDataException("writes past its promised length");

                    Array.Copy(source, offset, output, pos, length);
                    pos += (int)length;
                    previousEnd = offset + length;
                }
                else if (op == OpAdd)
                {
                    long length = reader.Unsigned();

                    if (pos + length > output.Length)
                        throw new InvalidDataException("writes past its promised length");

                    reader.Bytes(output, pos, (int)length);
                    pos += (int)length;
                }
                else if (op == OpBlock)
                {
                    int block = (int)reader.Unsigned();
                    byte mode = reader.Byte();
                    byte[] content = ReadBlock(source, block);
                    MemoryStream editedStream = new MemoryStream();

                    RunNested(reader, content, editedStream, Math.Max(1L << 20, (output.Length - pos) * 16L));

                    byte[] edited = editedStream.ToArray();
                    byte[] stored;

                    if (mode == BlockLzss)
                    {
                        // The length prefix and the stream, as the game stores a packed block (UWArk, UWLzss).
                        byte[] stream = UWLzss.Encode(edited);

                        stored = new byte[stream.Length + 4];
                        stored[0] = (byte)edited.Length;
                        stored[1] = (byte)(edited.Length >> 8);
                        stored[2] = (byte)(edited.Length >> 16);
                        stored[3] = (byte)(edited.Length >> 24);
                        Array.Copy(stream, 0, stored, 4, stream.Length);
                    }
                    else if (mode == BlockPlain)
                        stored = edited;
                    else
                        throw new InvalidDataException("unknown block mode " + mode);

                    if (pos + stored.Length > output.Length)
                        throw new InvalidDataException("writes past its promised length");

                    Array.Copy(stored, 0, output, pos, stored.Length);
                    pos += stored.Length;
                }
                else
                    throw new InvalidDataException("unknown op 0x" + op.ToString("X2"));
            }
        }

        /// <summary>A nested delta (COPY and ADD) into a stream of unknown length, capped by cap.</summary>
        private static void RunNested(Reader reader, byte[] source, MemoryStream output, long cap)
        {
            long previousEnd = 0;

            while (true)
            {
                byte op = reader.Byte();

                if (op == OpEnd)
                    return;

                if (op == OpCopy)
                {
                    long offset = previousEnd + reader.Signed();
                    long length = reader.Unsigned();

                    if (offset < 0 || offset + length > source.Length)
                        throw new InvalidDataException("copies from outside the original block");

                    if (output.Length + length > cap)
                        throw new InvalidDataException("a block grows past any sensible size");

                    output.Write(source, (int)offset, (int)length);
                    previousEnd = offset + length;
                }
                else if (op == OpAdd)
                {
                    long length = reader.Unsigned();

                    if (output.Length + length > cap)
                        throw new InvalidDataException("a block grows past any sensible size");

                    byte[] bytes = new byte[length];

                    reader.Bytes(bytes, 0, (int)length);
                    output.Write(bytes, 0, bytes.Length);
                }
                else
                    throw new InvalidDataException("op 0x" + op.ToString("X2") + " is not allowed inside a block");
            }
        }

        /// <summary>
        /// A block of a second-game archive as the game reads it: the count at 0, then per block its offset,
        /// flags, stored length and room (four bytes each); a block flagged packed (2) is the length prefix and
        /// the LZSS stream (UWArk).
        /// </summary>
        private static byte[] ReadBlock(byte[] archive, int block)
        {
            if (archive.Length < 6)
                throw new InvalidDataException("reads a block, but the original is no archive");

            int count = archive[0] | (archive[1] << 8);

            if (count == 0 || 6 + (16L * count) > archive.Length)
                throw new InvalidDataException("reads a block, but the original is no archive of the second game");

            if (block < 0 || block >= count)
                throw new InvalidDataException("reads block " + block + ", which the original lacks");

            uint offset = U32(archive, 6 + (4 * block));
            uint flags = U32(archive, 6 + (4 * count) + (4 * block));
            uint length = U32(archive, 6 + (8 * count) + (4 * block));

            if (offset == 0 || (ulong)offset + length > (ulong)archive.Length)
                throw new InvalidDataException("reads block " + block + ", which the original lacks");

            if ((flags & UWArk.CompressedFlag) == 0)
            {
                byte[] plain = new byte[length];

                Array.Copy(archive, offset, plain, 0, length);

                return plain;
            }

            if (length < 4)
                throw new InvalidDataException("block " + block + " of the original cannot be read");

            int expected = (int)U32(archive, (int)offset);

            return UWLzss.Decode(archive, (int)offset + 4, (int)length - 4, expected);
        }

        private static uint U32(byte[] data, int at)
        {
            return (uint)(data[at] | (data[at + 1] << 8) | (data[at + 2] << 16) | (data[at + 3] << 24));
        }

        private sealed class Reader
        {
            private readonly byte[] _data;

            private int _pos;

            public Reader(byte[] data)
            {
                _data = data;
            }

            public bool AtEnd => _pos == _data.Length;

            public byte Byte()
            {
                if (_pos >= _data.Length)
                    throw new InvalidDataException("the delta ends early");

                return _data[_pos++];
            }

            public long Unsigned()
            {
                ulong value = Varint();

                if (value > int.MaxValue)
                    throw new InvalidDataException("a number in the delta is too large");

                return (long)value;
            }

            public long Signed()
            {
                ulong raw = Varint();
                long value = (long)(raw >> 1) ^ -(long)(raw & 1);

                if (value > int.MaxValue || value < -(long)int.MaxValue)
                    throw new InvalidDataException("a number in the delta is too large");

                return value;
            }

            private ulong Varint()
            {
                ulong value = 0;

                for (int shift = 0; ; shift += 7)
                {
                    if (shift > 63)
                        throw new InvalidDataException("a number in the delta is too long");

                    byte nextByte = Byte();

                    value |= (ulong)(nextByte & 0x7F) << shift;

                    if ((nextByte & 0x80) == 0)
                        return value;
                }
            }

            public void Bytes(byte[] target, int at, int length)
            {
                if (length < 0 || _pos + length > _data.Length)
                    throw new InvalidDataException("the delta ends early");

                Array.Copy(_data, _pos, target, at, length);
                _pos += length;
            }
        }
    }
}
