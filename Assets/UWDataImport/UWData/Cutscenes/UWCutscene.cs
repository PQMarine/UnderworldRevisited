#nullable enable

using System;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A cutscene animation from the CUTS folder (CS000.N01 and so on): a DeluxePaint
    /// Animation file ("LPF " with content type "ANIM"), 320x200, 256 colours.
    ///
    /// Read from the format description in Electronic Arts' "Programmer's Kit
    /// for DeluxePaint Animation" (1990, ANIMFILE.TXT and the kit's headers; the kit may be
    /// freely incorporated into programs). Layout,
    /// all numbers little-endian:
    ///   0x000  header: "LPF ", number of large pages (0x06), number of records (0x08),
    ///          "ANIM" (0x10), width/height (0x14/0x16), hasLastDelta (0x1A), number of
    ///          frames incl. the loop-back delta (0x40), frames per second (0x44);
    ///   0x080  16 colour cycles (not used here);
    ///   0x100  palette, 256 entries of B, G, R, 0 with full 8-bit values (the order is B,G,R
    ///          in the files, although the description says R,G,B);
    ///   0x500  large page table, 256 entries of baseRecord, recordCount (bits 14/15 are
    ///          continuation flags), byteCount;
    ///   0xB00 + page * 0x10000  a large page: the same three words, a word of continued bytes,
    ///          the size of each record, then the records one after another.
    /// Record n is frame n, a delta on the previous frame (size 0 = unchanged). A record starts
    /// with 'B' and a flag byte (extra data when non-zero, never in UW1), then a body type word:
    /// 0 = raw pixels, 1 = RunSkipDump. RunSkipDump opcodes, a cursor over the frame buffer:
    ///   00 count pixel: run; 01-7F: dump that many bytes; 81-FF: skip (op &amp; 7F);
    ///   80 word: 0 = end, 0001-7FFF skip, 8000-BFFF dump (w &amp; 3FFF), C000-FFFF run of
    ///   (w &amp; 3FFF) with the following pixel.
    /// With hasLastDelta the last record leads from the last frame back to the first; it is
    /// counted in FrameCount (callers rely on the header value).
    /// </summary>
    public class UWCutscene
    {
        private const int HeaderSize = 0xB00;

        private const int LargePageSize = 0x10000;

        private const int LargePageTable = 0x500;

        private const int PaletteOffset = 0x100;

        public int Width { get; private set; }

        public int Height { get; private set; }

        /// <summary>Number of frames as stored in the header, including the loop-back delta
        /// (whose result equals frame 0).</summary>
        public int FrameCount { get; private set; }

        /// <summary>Frames per second from the header.</summary>
        public int FrameRate { get; private set; }

        /// <summary>768 bytes, R, G, B per palette index.</summary>
        public byte[] PaletteRgb { get; private set; }

        private readonly byte[] _data;

        private int _largePages;

        private readonly byte[] _frame = Array.Empty<byte>();

        /// <summary>Index of the frame currently held in _frame, -1 before the first.</summary>
        private int _decodedFrame = -1;

        /// <summary>The file of a cutscene's page: "CS" and the cutscene number in three octal
        /// digits, ".N" and the page in two (uw-formats.txt on the command open-file) - 0x108
        /// page 1 is CS410.N01.</summary>
        public static string FileName(int cutscene, int page)
        {
            return string.Format("CS{0}.N{1}",
                System.Convert.ToString(cutscene, 8).PadLeft(3, '0'),
                System.Convert.ToString(page, 8).PadLeft(2, '0'));
        }

        public UWCutscene(string fileName) : this(File.ReadAllBytes(fileName))
        {
        }

        /// <summary>A cutscene from its file's bytes - read straight from the game's image, for the main menu's picture of
        /// the other game's title.</summary>
        public UWCutscene(byte[] data)
        {
            PaletteRgb = new byte[768];
            _data = data;

            if (_data.Length < HeaderSize || ReadTag(0) != "LPF " || ReadTag(0x10) != "ANIM")
                return;

            _largePages = U16(0x06);
            Width = U16(0x14);
            Height = U16(0x16);
            FrameCount = (int)U32(0x40);
            FrameRate = U16(0x44);

            for (int colour = 0; colour < 256; colour++)
            {
                int entry = PaletteOffset + (colour * 4);
                PaletteRgb[(colour * 3) + 0] = _data[entry + 2];
                PaletteRgb[(colour * 3) + 1] = _data[entry + 1];
                PaletteRgb[(colour * 3) + 2] = _data[entry + 0];
            }

            _frame = new byte[Width * Height];
        }

        /// <summary>Bounding box (top-down canvas pixels) of everything that differs from the
        /// top-left background colour in any frame of the file - the same background rule as
        /// UWHudPictures.MeasureWindowContent. The whole canvas when nothing is painted. Decodes its
        /// own copy of the file, so a playing one keeps its place. The viewport cutscenes are
        /// placed by it.</summary>
        public static void MeasurePaintedBlock(string path, out int x, out int y, out int width, out int height)
        {
            UWCutscene cutscene = new UWCutscene(path);
            int minX = cutscene.Width, minY = cutscene.Height, maxX = -1, maxY = -1;
            byte background = 0;

            for (int frame = 0; frame < cutscene.FrameCount; frame++)
            {
                byte[]? pixels = cutscene.GetFrame(frame);

                if (pixels == null)
                    continue;

                if (frame == 0 && pixels.Length > 0)
                    background = pixels[0];

                for (int row = 0; row < cutscene.Height; row++)
                {
                    for (int column = 0; column < cutscene.Width; column++)
                    {
                        if (pixels[(row * cutscene.Width) + column] == background)
                            continue;

                        if (column < minX) minX = column;
                        if (column > maxX) maxX = column;
                        if (row < minY) minY = row;
                        if (row > maxY) maxY = row;
                    }
                }
            }

            if (maxX < minX || maxY < minY)
            {
                x = 0;
                y = 0;
                width = cutscene.Width;
                height = cutscene.Height;

                return;
            }

            x = minX;
            y = minY;
            width = maxX - minX + 1;
            height = maxY - minY + 1;
        }

        /// <summary>
        /// The frame as palette indices, Width * Height bytes, row 0 at the top. Any order is
        /// allowed: later frames are decoded onwards from the current one, earlier frames from
        /// the start. Returns a copy; out-of-range numbers are clamped, null without frames.
        /// </summary>
        public byte[]? GetFrame(int frameNumber)
        {
            if (FrameCount <= 0)
                return null;

            int target = Math.Max(0, Math.Min(frameNumber, FrameCount - 1));

            if (target < _decodedFrame)
            {
                Array.Clear(_frame, 0, _frame.Length);
                _decodedFrame = -1;
            }

            while (_decodedFrame < target)
            {
                _decodedFrame++;
                ApplyRecord(_decodedFrame);
            }

            return (byte[])_frame.Clone();
        }

        /// <summary>Applies record record as a delta onto _frame.</summary>
        private void ApplyRecord(int record)
        {
            int recordStart;
            int recordSize;

            if (!FindRecord(record, out recordStart, out recordSize) || recordSize < 4)
                return;

            int end = Math.Min(recordStart + recordSize, _data.Length);
            int body = recordStart + 2;

            // a non-zero flag byte announces extra data (a word with its length, padded to even)
            if (_data[recordStart + 1] != 0)
                body = recordStart + 4 + ((U16(recordStart + 2) + 1) & ~1);

            if (body + 2 > end)
                return;

            int type = U16(body);
            int source = body + 2;

            if (type == 0)
            {
                int count = Math.Min(_frame.Length, end - source);

                if (count > 0)
                    Array.Copy(_data, source, _frame, 0, count);
            }
            else if (type == 1)
            {
                RunSkipDump(source, end);
            }
        }

        /// <summary>The RunSkipDump delta, bounded by the frame and the record end.</summary>
        private void RunSkipDump(int source, int end)
        {
            int target = 0;
            int pixels = _frame.Length;

            while (source < end && target < pixels)
            {
                int op = _data[source++];

                if (op == 0x00)
                {
                    if (source + 2 > end)
                        return;

                    int count = _data[source++];
                    byte pixel = _data[source++];
                    Fill(ref target, count, pixel);
                }
                else if (op < 0x80)
                {
                    Copy(ref source, end, ref target, op);
                }
                else if (op > 0x80)
                {
                    target += op & 0x7F;
                }
                else
                {
                    if (source + 2 > end)
                        return;

                    int word = U16(source);
                    source += 2;

                    if (word == 0)
                        return;

                    if (word < 0x8000)
                    {
                        target += word;
                    }
                    else if (word < 0xC000)
                    {
                        Copy(ref source, end, ref target, word & 0x3FFF);
                    }
                    else
                    {
                        if (source >= end)
                            return;

                        Fill(ref target, word & 0x3FFF, _data[source++]);
                    }
                }
            }
        }

        private void Fill(ref int target, int count, byte pixel)
        {
            int fillCount = Math.Min(count, _frame.Length - target);

            for (int at = 0; at < fillCount; at++)
                _frame[target + at] = pixel;

            target += count;
        }

        private void Copy(ref int source, int end, ref int target, int count)
        {
            int copyCount = Math.Min(Math.Min(count, _frame.Length - target), end - source);

            if (copyCount > 0)
                Array.Copy(_data, source, _frame, target, copyCount);

            source += count;
            target += count;
        }

        // ------------------------------------------------- The second game's player (UW2 plan phase 5 part C)

        /// <summary>A colour cycle of the header (0x80, 16 of 8 bytes): its rate as read_anmhdr keeps it, (word &gt;&gt; 8)
        /// &amp; 0x3F, which anm_cycle divides 0x38E by (0 is no cycle), and the entries it rotates.</summary>
        public struct ColourCycle
        {
            public int Rate;

            public int First;

            public int Last;
        }

        private const int CycleTable = 0x80;

        private const int CycleCount = 16;

        /// <summary>The header's 16 colour cycles.</summary>
        public ColourCycle[] Cycles
        {
            get
            {
                ColourCycle[] cycles = new ColourCycle[CycleCount];

                for (int at = 0; at < CycleCount && _data.Length >= HeaderSize; at++)
                {
                    int entry = CycleTable + (at * 8);

                    cycles[at] = new ColourCycle { Rate = (U16(entry + 2) >> 8) & 0x3F, First = _data[entry + 6], Last = _data[entry + 7] };
                }

                return cycles;
            }
        }

        /// <summary>Has the last record a delta back to the first (header 0x1A)? The second game's player leaves it out.</summary>
        public bool HasLastDelta => _data.Length >= HeaderSize && _data[0x1A] != 0;

        /// <summary>The records the second game's player plays: every large page's records, the last page's loop-back
        /// delta left out (cuts_process_lp's nrec).</summary>
        public int PlayedRecords
        {
            get
            {
                int records = 0;

                for (int page = 0; page < _largePages && page < 256; page++)
                    records += U16(LargePageTable + (page * 6) + 2) & 0x3FFF;

                return Math.Max(0, records - (HasLastDelta && records > 0 ? 1 : 0));
            }
        }

        /// <summary>The large pages (header 0x06).</summary>
        public int PageCount => _largePages;

        /// <summary>The records of large page page (its table entry's count).</summary>
        public int PageRecords(int page)
        {
            return page >= 0 && page < _largePages && page < 256 ? U16(LargePageTable + (page * 6) + 2) & 0x3FFF : 0;
        }

        /// <summary>The first record of large page page.</summary>
        public int PageFirstRecord(int page)
        {
            return page >= 0 && page < _largePages && page < 256 ? U16(LargePageTable + (page * 6)) : 0;
        }

        /// <summary>A record's size in its page's table (cuts_process_lp's sizes[i]), 0 when there is none.</summary>
        public int RecordSize(int record)
        {
            return FindRecord(record, out _, out int size) ? size : 0;
        }

        /// <summary>DrawRecord onto a buffer of its own, clipped to it.</summary>
        public bool DrawRecord(int record, byte[] target, int targetWidth, int targetHeight, int x, int y, int rows)
        {
            return DrawRecord(record, rows, (px, py, pixel) =>
            {
                int pixelX = x + px;
                int pixelY = y + py;

                if (pixelX >= 0 && pixelY >= 0 && pixelX < targetWidth && pixelY < targetHeight)
                    target[(pixelY * targetWidth) + pixelX] = pixel;
            });
        }

        /// <summary>
        /// DRAWS ONE RECORD (cuts_process_lp: show for a whole frame, draw_rsd for a delta; UW2 plan phase 5 part C): the
        /// record's picture is a frame 320 wide of which rows rows count; put gets each pixel it writes, at its place
        /// in that frame - a delta's skips write nothing, so what is there stays. A record of 4 bytes or fewer draws
        /// nothing (its size - 4 is 0). True when it drew.
        /// </summary>
        public bool DrawRecord(int record, int rows, Action<int, int, byte> put)
        {
            if (!FindRecord(record, out int start, out int size) || size <= 4)
                return false;

            int end = Math.Min(start + size, _data.Length);
            int body = start + 2;

            if (_data[start + 1] != 0)
                body = start + 4 + ((U16(start + 2) + 1) & ~1);

            if (body + 2 > end)
                return false;

            int type = _data[body];
            int source = body + 2;
            int frameWidth = Width > 0 ? Width : 320;
            int pixels = frameWidth * Math.Max(0, rows);

            if (type == 0)
            {
                for (int at = 0; at < pixels && source + at < end; at++)
                    put(at % frameWidth, at / frameWidth, _data[source + at]);

                return true;
            }

            if (type != 1)
                return false;

            int cursor = 0;

            while (source < end && cursor < pixels)
            {
                int op = _data[source++];

                if (op == 0x00)
                {
                    if (source + 2 > end)
                        break;

                    int count = _data[source++];

                    Run(put, frameWidth, pixels, ref cursor, count, _data[source++]);
                }
                else if (op < 0x80)
                    Dump(put, frameWidth, pixels, ref cursor, ref source, end, op);
                else if (op > 0x80)
                    cursor += op & 0x7F;
                else
                {
                    if (source + 2 > end)
                        break;

                    int word = U16(source);

                    source += 2;

                    if (word == 0)
                        break;

                    if (word < 0x8000)
                        cursor += word;
                    else if (word < 0xC000)
                        Dump(put, frameWidth, pixels, ref cursor, ref source, end, word & 0x3FFF);
                    else
                    {
                        if (source >= end)
                            break;

                        Run(put, frameWidth, pixels, ref cursor, word & 0x3FFF, _data[source++]);
                    }
                }
            }

            return true;
        }

        private static void Run(Action<int, int, byte> put, int frameWidth, int pixels, ref int cursor, int count, byte pixel)
        {
            for (int at = 0; at < count && cursor < pixels; at++, cursor++)
                put(cursor % frameWidth, cursor / frameWidth, pixel);
        }

        private void Dump(Action<int, int, byte> put, int frameWidth, int pixels, ref int cursor, ref int source, int end, int count)
        {
            for (int at = 0; at < count; at++, cursor++, source++)
            {
                if (source >= end)
                    return;

                if (cursor < pixels)
                    put(cursor % frameWidth, cursor / frameWidth, _data[source]);
            }
        }

        /// <summary>Finds the start and size of a record via the large page table.</summary>
        private bool FindRecord(int record, out int start, out int size)
        {
            start = 0;
            size = 0;

            for (int page = 0; page < _largePages && page < 256; page++)
            {
                int entry = LargePageTable + (page * 6);
                int firstRecord = U16(entry);
                int count = U16(entry + 2) & 0x3FFF;

                if (record < firstRecord || record >= firstRecord + count)
                    continue;

                int pageStart = HeaderSize + (page * LargePageSize);
                int sizes = pageStart + 8;
                int index = record - firstRecord;

                if (sizes + (count * 2) > _data.Length)
                    return false;

                int offset = sizes + (count * 2);

                for (int at = 0; at < index; at++)
                    offset += U16(sizes + (at * 2));

                start = offset;
                size = U16(sizes + (index * 2));
                return start + size <= _data.Length;
            }

            return false;
        }

        private string ReadTag(int offset)
        {
            return System.Text.Encoding.ASCII.GetString(_data, offset, 4);
        }

        private int U16(int offset)
        {
            return _data[offset] | (_data[offset + 1] << 8);
        }

        private uint U32(int offset)
        {
            return (uint)(U16(offset) | (U16(offset + 2) << 16));
        }
    }
}
