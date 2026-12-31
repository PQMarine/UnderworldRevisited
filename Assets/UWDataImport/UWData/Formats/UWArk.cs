#nullable enable

using System;
using System.Collections.Generic;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE ARCHIVES OF BOTH GAMES: LEV.ARK,
    /// CNV.ARK, and the second game's BYT.ARK and SCD.ARK, read and written whole, block by block.
    ///
    /// THE FIRST GAME'S LAYOUT: a word n, then n longs of block offsets (0 for an absent block); a
    /// block runs to the next block's start or the file's end. Blocks are stored plain.
    ///
    /// THE SECOND GAME'S LAYOUT (Underworld Exhumed, docs/FORMATS.md "Archives"; sys/ARC.C): a word n,
    /// a long the game never uses, then n longs each of the offsets, the flags (bit 0 compress when
    /// writing, bit 1 stored compressed, bit 2 keep room), the stored lengths and the room on disk. A
    /// compressed block is a long, the length it decodes to, and an LZSS stream (UWLzss).
    ///
    /// WRITING follows put_arc (ARC.C:203): a block flagged for compression is compressed and kept so
    /// only when the stream is shorter than the data (ac_shrink_disk, CompressLZW_disk); it keeps its
    /// room when it still fits (with bit 2 up to the room, else exactly), and grows to its length plus
    /// 15% with bit 2 otherwise. The file is written whole, each block in its room - after it what lay
    /// there in the file read (put_arc overwrites a block in place and leaves the rest), zeros in a fresh
    /// room - in the order the blocks lay in the file read - a new block, and one that outgrew its room, at
    /// the end, as put_arc appends them (a save game's LEV.ARK whose map notes came later lies so). A
    /// block not written since it was read keeps its bytes as they were, so a read and a write give
    /// the file back byte for byte; Okumura's encoder (UWLzss.Encode) gives the shipped streams back
    /// byte for byte too (the self-check holds both).
    /// </summary>
    public sealed class UWArk
    {
        public enum LayoutEnum
        {
            /// <summary>Offsets only.</summary>
            Uw1 = 1,

            /// <summary>Offsets, flags, lengths and room; LZSS.</summary>
            Uw2 = 2
        }

        /// <summary>Flag bit 0: compress the block when writing it.</summary>
        public const int CompressFlag = 1;

        /// <summary>Flag bit 1: the block is stored compressed.</summary>
        public const int CompressedFlag = 2;

        /// <summary>Flag bit 2: the block keeps room to grow into.</summary>
        public const int RoomFlag = 4;

        /// <summary>The room a growing block with RoomFlag gets beyond its length, in percent (ARC.C:290).</summary>
        public const int RoomPercent = 15;

        /// <summary>The bytes of the second game's compressed block's length prefix.</summary>
        public const int LengthPrefixSize = 4;

        private sealed class Block
        {
            public bool Present;

            public int Flags;

            /// <summary>The bytes allotted on disk (the second game's).</summary>
            public int Room;

            /// <summary>The bytes on disk: a compressed block with its prefix.</summary>
            public byte[]? Stored;

            /// <summary>The stored bytes, none for an empty block.</summary>
            public byte[] StoredOrNone => Stored ?? Array.Empty<byte>();

            /// <summary>The second game's whole room as it lay on disk after the block: what an earlier,
            /// longer copy left there (put_arc writes a block that fits over the start of its room and
            /// leaves the rest as it was - 70 blocks of a DOS save's LEV.ARK carry such bytes). Null for a
            /// fresh room, which is zeros.</summary>
            public byte[]? Leftover;

            /// <summary>Decoded, on first use.</summary>
            public byte[]? Data;

            /// <summary>Where it goes in the file: its offset as read, after every other block once
            /// it is new or has outgrown its room.</summary>
            public long Order;
        }

        private readonly List<Block> _blocks = new List<Block>();

        /// <summary>The next order key at the file's end.</summary>
        private long _nextOrder = 1;

        public LayoutEnum Layout { get; }

        /// <summary>The second game's long at 2, kept as read (0 in every shipped archive).</summary>
        public uint Unused { get; private set; }

        private UWArk(LayoutEnum layout)
        {
            Layout = layout;
        }

        /// <summary>An archive of count absent blocks.</summary>
        public static UWArk Create(LayoutEnum layout, int count)
        {
            UWArk ark = new UWArk(layout);

            for (int at = 0; at < count; at++)
                ark._blocks.Add(new Block());

            return ark;
        }

        public static UWArk Read(string path, LayoutEnum layout)
        {
            return Read(File.ReadAllBytes(path), layout);
        }

        public static UWArk Read(byte[] file, LayoutEnum layout)
        {
            if (file == null)
                throw new ArgumentNullException(nameof(file));

            UWArk ark = new UWArk(layout);
            int count = BitConverter.ToUInt16(file, 0);

            if (layout == LayoutEnum.Uw1)
                ark.ReadUw1(file, count);
            else
                ark.ReadUw2(file, count);

            return ark;
        }

        private void ReadUw1(byte[] file, int count)
        {
            long[] offsets = new long[count];

            for (int at = 0; at < count; at++)
                offsets[at] = BitConverter.ToUInt32(file, 2 + (4 * at));

            for (int at = 0; at < count; at++)
            {
                Block block = new Block { Present = offsets[at] != 0 };

                if (block.Present)
                {
                    // To the nearest later start, or the file's end.
                    long end = file.Length;

                    foreach (long other in offsets)
                    {
                        if (other > offsets[at] && other < end)
                            end = other;
                    }

                    block.Stored = Slice(file, offsets[at], (int)(end - offsets[at]));
                    block.Room = block.Stored.Length;
                }

                block.Order = offsets[at];
                _nextOrder = System.Math.Max(_nextOrder, block.Order + 1);
                _blocks.Add(block);
            }
        }

        private void ReadUw2(byte[] file, int count)
        {
            Unused = BitConverter.ToUInt32(file, 2);

            for (int at = 0; at < count; at++)
            {
                long offset = BitConverter.ToUInt32(file, 6 + (4 * at));
                int length = (int)BitConverter.ToUInt32(file, 6 + (8 * count) + (4 * at));

                Block block = new Block
                {
                    Present = offset != 0,
                    Flags = (int)BitConverter.ToUInt32(file, 6 + (4 * count) + (4 * at)),
                    Room = (int)BitConverter.ToUInt32(file, 6 + (12 * count) + (4 * at))
                };

                if (block.Present)
                {
                    block.Stored = offset + length <= file.Length ? Slice(file, offset, length) : new byte[0];

                    if (block.Room > block.Stored.Length && offset + block.Room <= file.Length)
                        block.Leftover = Slice(file, offset, block.Room);
                }

                block.Order = offset;
                _nextOrder = System.Math.Max(_nextOrder, offset + 1);
                _blocks.Add(block);
            }
        }

        public int BlockCount => _blocks.Count;

        /// <summary>Whether the block has a place in the file (a present block may be empty, as
        /// BYT.ARK's 3 and 10).</summary>
        public bool IsPresent(int block) => _blocks[block].Present;

        public int FlagsOf(int block) => _blocks[block].Flags;

        public bool IsCompressed(int block) => (_blocks[block].Flags & CompressedFlag) != 0;

        /// <summary>The bytes the block takes on disk (a compressed block with its prefix).</summary>
        public int StoredLength(int block) => _blocks[block].StoredOrNone.Length;

        public int RoomOf(int block) => _blocks[block].Room;

        /// <summary>The length a compressed block says it decodes to (its prefix); -1 for a block
        /// stored plain, absent or empty. The original reads it and does not use it (FORMATS.md).</summary>
        public int DeclaredLength(int block)
        {
            Block entry = _blocks[block];

            if (!IsCompressed(block) || entry.Stored == null || entry.Stored.Length < LengthPrefixSize)
                return -1;

            return (int)BitConverter.ToUInt32(entry.Stored, 0);
        }

        /// <summary>The stream of a compressed block as stored, without its prefix; null for any other.</summary>
        public byte[]? StoredStream(int block)
        {
            Block entry = _blocks[block];

            if (!IsCompressed(block) || entry.Stored == null || entry.Stored.Length < LengthPrefixSize)
                return null;

            return Slice(entry.Stored, LengthPrefixSize, entry.Stored.Length - LengthPrefixSize);
        }

        /// <summary>The block's bytes, decoded when it is stored compressed - a copy; empty for an absent
        /// or empty block, as the original reads one.</summary>
        public byte[] ReadBlock(int block)
        {
            Block entry = _blocks[block];

            if (!entry.Present || entry.Stored == null || entry.Stored.Length == 0)
                return new byte[0];

            if (entry.Data == null)
            {
                entry.Data = IsCompressed(block) && entry.Stored.Length >= LengthPrefixSize
                    ? UWLzss.Decode(entry.Stored, LengthPrefixSize, entry.Stored.Length - LengthPrefixSize, DeclaredLength(block))
                    : entry.Stored;
            }

            return (byte[])entry.Data.Clone();
        }

        /// <summary>
        /// Puts data into the block as put_arc does (see the class): compressed when its flags ask for
        /// it and the stream is shorter, the room kept when it fits, else grown. A new block takes the
        /// flags given (the second game's; ignored for the first).
        /// </summary>
        public void WriteBlock(int block, byte[] data, int flagsForNew = 0)
        {
            Block entry = _blocks[block];

            if (!entry.Present && Layout == LayoutEnum.Uw2)
                entry.Flags = flagsForNew;

            bool firstWrite = !entry.Present;
            byte[] stored = data;

            if (Layout == LayoutEnum.Uw2)
            {
                byte[]? stream = (entry.Flags & CompressFlag) != 0 && data.Length > 0 ? UWLzss.Encode(data) : null;

                if (stream != null && stream.Length < data.Length)
                {
                    stored = new byte[LengthPrefixSize + stream.Length];
                    BitConverter.GetBytes((uint)data.Length).CopyTo(stored, 0);
                    stream.CopyTo(stored, LengthPrefixSize);
                    entry.Flags |= CompressedFlag;
                }
                else
                {
                    entry.Flags &= ~CompressedFlag;
                }

                bool room = (entry.Flags & RoomFlag) != 0;
                bool fits = !firstWrite && ((room && stored.Length <= entry.Room) || stored.Length == entry.Room);

                if (!fits)
                {
                    entry.Room = stored.Length + (room ? RoomPercent * stored.Length / 100 : 0);
                    entry.Order = _nextOrder++;
                    entry.Leftover = null;
                }
            }
            else
            {
                if (firstWrite || stored.Length != entry.Room)
                    entry.Order = _nextOrder++;

                entry.Room = stored.Length;
            }

            // Written in place, the block covers the start of its room; the rest keeps what lay there.
            if (entry.Leftover != null && entry.Leftover.Length >= stored.Length)
                stored.CopyTo(entry.Leftover, 0);

            entry.Present = true;
            entry.Stored = (byte[])stored.Clone();
            entry.Data = (byte[])data.Clone();
        }

        /// <summary>
        /// Makes a block absent: it has no place in the file any more (offset 0) and what followed it moves up. Written
        /// again, it is a new block and goes to the file's end.
        /// NOT put_arc's: the original cannot take a block away. This is the first game's emptied note page as our writer
        /// has always left it (UWSaveCodec.BuildMapNoteBlock, a deliberate deviation: without lines the block does not
        /// exist).
        /// </summary>
        public void RemoveBlock(int block)
        {
            Block entry = _blocks[block];

            entry.Present = false;
            entry.Flags = 0;
            entry.Room = 0;
            entry.Stored = null;
            entry.Leftover = null;
            entry.Data = null;
        }

        /// <summary>The whole file: the header, then the present blocks in block order, each in its room.</summary>
        public byte[] ToBytes()
        {
            int count = _blocks.Count;
            int header = Layout == LayoutEnum.Uw1 ? 2 + (4 * count) : 6 + (16 * count);
            long size = header;

            foreach (Block entry in _blocks)
            {
                if (entry.Present)
                    size += Layout == LayoutEnum.Uw1 ? entry.StoredOrNone.Length : Math.Max(entry.Room, entry.StoredOrNone.Length);
            }

            byte[] file = new byte[size];
            int at = header;

            BitConverter.GetBytes((ushort)count).CopyTo(file, 0);

            if (Layout == LayoutEnum.Uw2)
                BitConverter.GetBytes(Unused).CopyTo(file, 2);

            // Where each present block starts, in the file's order.
            List<int> order = new List<int>();

            for (int block = 0; block < count; block++)
            {
                if (_blocks[block].Present)
                    order.Add(block);
            }

            order.Sort((one, other) => _blocks[one].Order != _blocks[other].Order
                ? _blocks[one].Order.CompareTo(_blocks[other].Order) : one.CompareTo(other));

            int[] starts = new int[count];

            foreach (int block in order)
            {
                Block entry = _blocks[block];

                starts[block] = at;
                (Layout == LayoutEnum.Uw2 && entry.Leftover != null ? entry.Leftover : entry.StoredOrNone).CopyTo(file, at);
                at += Layout == LayoutEnum.Uw1 ? entry.StoredOrNone.Length : Math.Max(entry.Room, entry.StoredOrNone.Length);
            }

            for (int block = 0; block < count; block++)
            {
                Block entry = _blocks[block];
                int offset = entry.Present ? starts[block] : 0;

                if (Layout == LayoutEnum.Uw1)
                {
                    BitConverter.GetBytes((uint)offset).CopyTo(file, 2 + (4 * block));
                }
                else
                {
                    BitConverter.GetBytes((uint)offset).CopyTo(file, 6 + (4 * block));
                    BitConverter.GetBytes((uint)entry.Flags).CopyTo(file, 6 + (4 * count) + (4 * block));
                    BitConverter.GetBytes((uint)entry.StoredOrNone.Length).CopyTo(file, 6 + (8 * count) + (4 * block));
                    BitConverter.GetBytes((uint)entry.Room).CopyTo(file, 6 + (12 * count) + (4 * block));
                }
            }

            return file;
        }

        private static byte[] Slice(byte[] from, long offset, int length)
        {
            byte[] slice = new byte[Math.Max(0, length)];

            Array.Copy(from, offset, slice, 0, slice.Length);

            return slice;
        }
    }
}
