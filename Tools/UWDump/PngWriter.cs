using System;
using System.IO;
using System.IO.Compression;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The smallest PNG writer that serves the map pictures: 8-bit RGBA, no filter, one IDAT
    /// chunk compressed with ZLibStream. No engine and no imaging package - the tools stay on
    /// the plain .NET SDK.
    /// </summary>
    internal static class PngWriter
    {
        private static readonly uint[] s_crcTable = BuildCrcTable();

        /// <summary>Writes width x height pixels, four bytes (R, G, B, A) each. bottomUp:
        /// the first row of rgba is the picture's BOTTOM row, as in a Unity texture.</summary>
        public static void Write(string path, int width, int height, byte[] rgba, bool bottomUp)
        {
            if (rgba == null || rgba.Length != width * height * 4)
                throw new ArgumentException("Expected " + (width * height * 4) + " bytes of RGBA.");

            int stride = width * 4;
            byte[] compressed;

            using (MemoryStream buffer = new MemoryStream())
            {
                using (ZLibStream zlib = new ZLibStream(buffer, CompressionLevel.Optimal, true))
                {
                    for (int row = 0; row < height; row++)
                    {
                        int source = bottomUp ? height - 1 - row : row;

                        // Filter type 0 (none) before every row.
                        zlib.WriteByte(0);
                        zlib.Write(rgba, source * stride, stride);
                    }
                }

                compressed = buffer.ToArray();
            }

            byte[] header = new byte[13];

            PutBigEndian(header, 0, (uint)width);
            PutBigEndian(header, 4, (uint)height);
            header[8] = 8;   // bits per channel
            header[9] = 6;   // colour type: RGBA
            header[10] = 0;  // deflate
            header[11] = 0;  // adaptive filtering (every row uses type 0)
            header[12] = 0;  // not interlaced

            using (FileStream file = new FileStream(path, FileMode.Create, FileAccess.Write))
            {
                file.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, 0, 8);
                WriteChunk(file, "IHDR", header);
                WriteChunk(file, "IDAT", compressed);
                WriteChunk(file, "IEND", new byte[0]);
            }
        }

        private static void WriteChunk(Stream stream, string type, byte[] data)
        {
            byte[] length = new byte[4];
            byte[] typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
            byte[] crcBytes = new byte[4];

            PutBigEndian(length, 0, (uint)data.Length);

            uint crc = 0xFFFFFFFFu;

            crc = UpdateCrc(crc, typeBytes);
            crc = UpdateCrc(crc, data);

            PutBigEndian(crcBytes, 0, crc ^ 0xFFFFFFFFu);

            stream.Write(length, 0, 4);
            stream.Write(typeBytes, 0, 4);
            stream.Write(data, 0, data.Length);
            stream.Write(crcBytes, 0, 4);
        }

        private static void PutBigEndian(byte[] target, int at, uint value)
        {
            target[at] = (byte)(value >> 24);
            target[at + 1] = (byte)(value >> 16);
            target[at + 2] = (byte)(value >> 8);
            target[at + 3] = (byte)value;
        }

        private static uint UpdateCrc(uint crc, byte[] data)
        {
            foreach (byte dataByte in data)
                crc = s_crcTable[(crc ^ dataByte) & 0xFF] ^ (crc >> 8);

            return crc;
        }

        /// <summary>The CRC-32 of the PNG specification (polynomial 0xEDB88320).</summary>
        private static uint[] BuildCrcTable()
        {
            uint[] table = new uint[256];

            for (uint at = 0; at < 256; at++)
            {
                uint value = at;

                for (int bit = 0; bit < 8; bit++)
                    value = (value & 1) != 0 ? 0xEDB88320u ^ (value >> 1) : value >> 1;

                table[at] = value;
            }

            return table;
        }
    }
}
