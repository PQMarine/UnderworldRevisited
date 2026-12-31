#nullable enable

using System;
using System.IO;
using System.IO.Compression;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A PNG READER WITHOUT AN ENGINE: the mods' pictures are
    /// read the same in the game, in the self-check and in uwdump (pack-strip, pack-check), and the reader also
    /// gives the grAb chunk, the shift GZDoom's sprites and SLADE carry in the file, which Unity's LoadImage drops.
    ///
    /// Reads what painting programs write: grey, RGB, indexed, grey with alpha and RGBA; 1, 2, 4, 8 and 16 bits
    /// (16 is cut to its high byte); the transparency chunk tRNS; every row filter. Not read: interlaced files
    /// (Adam7) - the error says to save without interlacing. The pixels come out as RGBA, rows top-down.
    /// </summary>
    public static class UWPngReader
    {
        /// <summary>A picture read: its size, its pixels (rows top-down) and its grAb shift where it has one.</summary>
        public sealed class Image
        {
            public int Width;

            public int Height;

            public UWColor32[] Pixels = Array.Empty<UWColor32>();

            public bool HasGrab;

            public int GrabX;

            public int GrabY;
        }

        private static readonly byte[] s_signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        /// <summary>Largest side read: a weapon picture extended for a wide screen is a few hundred pixels.</summary>
        public const int MaxSide = 4096;

        /// <summary>The picture, or null with the reason in error.</summary>
        public static Image? Read(byte[] data, out string? error)
        {
            error = null;

            try
            {
                return ReadCore(data, out error);
            }
            catch (Exception exception) when (exception is InvalidDataException || exception is IOException || exception is IndexOutOfRangeException
                || exception is ArgumentException || exception is OverflowException)
            {
                error = "damaged (" + exception.Message + ")";

                return null;
            }
        }

        private static Image? ReadCore(byte[] data, out string? error)
        {
            error = null;

            if (data == null || data.Length < 8 + 25)
            {
                error = "not a PNG";

                return null;
            }

            for (int at = 0; at < s_signature.Length; at++)
            {
                if (data[at] != s_signature[at])
                {
                    error = "not a PNG";

                    return null;
                }
            }

            int width = 0, height = 0, depth = 0, colourType = -1, interlace = 0;
            byte[]? palette = null;
            byte[]? transparency = null;
            Image image = new Image();
            MemoryStream compressed = new MemoryStream();
            int pos = 8;
            bool header = false;

            while (pos + 8 <= data.Length)
            {
                int length = Int(data, pos);
                string type = System.Text.Encoding.ASCII.GetString(data, pos + 4, 4);
                int dataStart = pos + 8;

                if (length < 0 || dataStart + length > data.Length)
                {
                    error = "damaged (chunk " + type + " runs past the end)";

                    return null;
                }

                switch (type)
                {
                case "IHDR":
                    width = Int(data, dataStart);
                    height = Int(data, dataStart + 4);
                    depth = data[dataStart + 8];
                    colourType = data[dataStart + 9];
                    interlace = data[dataStart + 12];
                    header = true;
                    break;
                case "PLTE":
                    palette = new byte[length];
                    Array.Copy(data, dataStart, palette, 0, length);
                    break;
                case "tRNS":
                    transparency = new byte[length];
                    Array.Copy(data, dataStart, transparency, 0, length);
                    break;
                case "grAb":
                    if (length >= 8)
                    {
                        image.HasGrab = true;
                        image.GrabX = Int(data, dataStart);
                        image.GrabY = Int(data, dataStart + 4);
                    }

                    break;
                case "IDAT":
                    compressed.Write(data, dataStart, length);
                    break;
                }

                if (type == "IEND")
                    break;

                pos = dataStart + length + 4;
            }

            if (!header || width <= 0 || height <= 0 || width > MaxSide || height > MaxSide)
            {
                error = header ? "size " + width + " x " + height + " not read (largest side " + MaxSide + ")" : "no header";

                return null;
            }

            if (interlace != 0)
            {
                error = "interlaced - save it without interlacing";

                return null;
            }

            int channels;

            switch (colourType)
            {
            case 0: channels = 1; break;
            case 2: channels = 3; break;
            case 3: channels = 1; break;
            case 4: channels = 2; break;
            case 6: channels = 4; break;
            default:
                error = "colour type " + colourType + " unknown";

                return null;
            }

            bool depthOk = colourType == 0 ? (depth == 1 || depth == 2 || depth == 4 || depth == 8 || depth == 16)
                : colourType == 3 ? (depth == 1 || depth == 2 || depth == 4 || depth == 8)
                : (depth == 8 || depth == 16);

            if (!depthOk)
            {
                error = depth + " bits for colour type " + colourType + " not allowed";

                return null;
            }

            if (colourType == 3 && palette == null)
            {
                error = "indexed without a palette";

                return null;
            }

            int bitsPerPixel = channels * depth;
            int stride = ((width * bitsPerPixel) + 7) / 8;
            int step = Math.Max(1, bitsPerPixel / 8);
            byte[]? raw = Inflate(compressed.ToArray(), (stride + 1) * height);

            if (raw == null)
            {
                error = "damaged (the picture data is short)";

                return null;
            }

            byte[]? rows = Unfilter(raw, stride, height, step, out error);

            if (rows == null)
                return null;

            image.Width = width;
            image.Height = height;
            image.Pixels = new UWColor32[width * height];

            byte[] colours = palette ?? Array.Empty<byte>();

            for (int y = 0; y < height; y++)
            {
                int row = y * stride;

                for (int x = 0; x < width; x++)
                    image.Pixels[(y * width) + x] = Pixel(rows, row, x, colourType, depth, channels, colours, transparency);
            }

            return image;
        }

        private static UWColor32 Pixel(byte[] rows, int row, int x, int colourType, int depth, int channels, byte[] palette, byte[]? transparency)
        {
            if (depth < 8)
            {
                int bit = x * depth;
                int value = (rows[row + (bit >> 3)] >> (8 - depth - (bit & 7))) & ((1 << depth) - 1);

                if (colourType == 3)
                    return Indexed(value, palette, transparency);

                byte grey = (byte)(value * 255 / ((1 << depth) - 1));
                bool clear = transparency != null && transparency.Length >= 2 && ((transparency[0] << 8) | transparency[1]) == value;

                return new UWColor32(grey, grey, grey, clear ? (byte)0 : (byte)255);
            }

            int bytes = depth / 8;
            int at = row + (x * channels * bytes);

            // A sample: its high byte for the colour, its whole value for tRNS.
            int Sample(int channel) => rows[at + (channel * bytes)];
            int Full(int channel) => bytes == 1 ? rows[at + channel] : (rows[at + (channel * 2)] << 8) | rows[at + (channel * 2) + 1];

            switch (colourType)
            {
            case 3:
                return Indexed(rows[at], palette, transparency);
            case 0:
            {
                bool clear = transparency != null && transparency.Length >= 2 && ((transparency[0] << 8) | transparency[1]) == Full(0);
                byte grey = (byte)Sample(0);

                return new UWColor32(grey, grey, grey, clear ? (byte)0 : (byte)255);
            }
            case 2:
            {
                bool clear = transparency != null && transparency.Length >= 6
                    && ((transparency[0] << 8) | transparency[1]) == Full(0)
                    && ((transparency[2] << 8) | transparency[3]) == Full(1)
                    && ((transparency[4] << 8) | transparency[5]) == Full(2);

                return new UWColor32((byte)Sample(0), (byte)Sample(1), (byte)Sample(2), clear ? (byte)0 : (byte)255);
            }
            case 4:
                return new UWColor32((byte)Sample(0), (byte)Sample(0), (byte)Sample(0), (byte)Sample(1));
            default:
                return new UWColor32((byte)Sample(0), (byte)Sample(1), (byte)Sample(2), (byte)Sample(3));
            }
        }

        private static UWColor32 Indexed(int index, byte[] palette, byte[]? transparency)
        {
            if ((index * 3) + 2 >= palette.Length)
                return new UWColor32(0, 0, 0, 0);

            byte alpha = transparency != null && index < transparency.Length ? transparency[index] : (byte)255;

            return new UWColor32(palette[index * 3], palette[(index * 3) + 1], palette[(index * 3) + 2], alpha);
        }

        /// <summary>The zlib stream's deflate data unpacked (its two header bytes skipped, the checksum not checked);
        /// null when shorter than expected.</summary>
        private static byte[]? Inflate(byte[] zlib, int expected)
        {
            if (zlib.Length < 2)
                return null;

            byte[] inflated = new byte[expected];
            int read = 0;

            using (MemoryStream compressed = new MemoryStream(zlib, 2, zlib.Length - 2))
            using (DeflateStream deflate = new DeflateStream(compressed, CompressionMode.Decompress))
            {
                while (read < expected)
                {
                    int got = deflate.Read(inflated, read, expected - read);

                    if (got <= 0)
                        break;

                    read += got;
                }
            }

            return read == expected ? inflated : null;
        }

        /// <summary>The rows without their filter bytes and filters undone (None, Sub, Up, Average, Paeth).</summary>
        private static byte[]? Unfilter(byte[] raw, int stride, int height, int step, out string? error)
        {
            error = null;

            byte[] rows = new byte[stride * height];

            for (int y = 0; y < height; y++)
            {
                int filter = raw[y * (stride + 1)];
                int readAt = (y * (stride + 1)) + 1;
                int writeAt = y * stride;
                int up = writeAt - stride;

                for (int x = 0; x < stride; x++)
                {
                    int left = x >= step ? rows[writeAt + x - step] : 0;
                    int above = y > 0 ? rows[up + x] : 0;
                    int corner = y > 0 && x >= step ? rows[up + x - step] : 0;
                    int value = raw[readAt + x];

                    switch (filter)
                    {
                    case 0: break;
                    case 1: value += left; break;
                    case 2: value += above; break;
                    case 3: value += (left + above) >> 1; break;
                    case 4: value += Paeth(left, above, corner); break;
                    default:
                        error = "damaged (row filter " + filter + ")";

                        return null;
                    }

                    rows[writeAt + x] = (byte)value;
                }
            }

            return rows;
        }

        /// <summary>The PNG standard's Paeth predictor (also for the checks' writer).</summary>
        public static int Paeth(int a, int b, int c)
        {
            int p = a + b - c;
            int pa = Math.Abs(p - a);
            int pb = Math.Abs(p - b);
            int pc = Math.Abs(p - c);

            if (pa <= pb && pa <= pc)
                return a;

            return pb <= pc ? b : c;
        }

        private static int Int(byte[] data, int at)
        {
            return (data[at] << 24) | (data[at + 1] << 16) | (data[at + 2] << 8) | data[at + 3];
        }
    }
}
