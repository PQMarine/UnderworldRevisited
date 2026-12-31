#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Little-endian words over a byte array, explicit about the byte order. It does not go through
    /// BitConverter, which takes the HOST'S byte order, so a C++ port on a big-endian target reads the
    /// files right too. Every original file (LEV.ARK, PLAYER.DAT, BGLOBALS.DAT, UW.AD, the fonts) is
    /// little-endian.
    ///
    /// The plain readers index the array without a check. The
    /// OrZero readers answer 0 for an offset past the end, so that PLAYER.DAT and CNV.ARK parsing
    /// keeps its behaviour on a truncated file.
    /// </summary>
    public static class UWBinary
    {
        /// <summary>The unsigned 16-bit word at at as an int, 0 to 0xFFFF.</summary>
        public static int Read16(byte[] data, int at)
        {
            return data[at] | (data[at + 1] << 8);
        }

        /// <summary>The 16-bit word at at as a ushort.</summary>
        public static ushort ReadU16(byte[] data, int at)
        {
            return (ushort)(data[at] | (data[at + 1] << 8));
        }

        /// <summary>The unsigned 32-bit word at at.</summary>
        public static uint Read32(byte[] data, int at)
        {
            return (uint)(data[at] | (data[at + 1] << 8)
                | (data[at + 2] << 16) | (data[at + 3] << 24));
        }

        /// <summary>Read16 that answers 0 when the word does not fit into the array.</summary>
        public static int Read16OrZero(byte[] data, int at)
        {
            return at + 1 < data.Length ? Read16(data, at) : 0;
        }

        /// <summary>Read32 that answers 0 when the word does not fit into the array.</summary>
        public static uint Read32OrZero(byte[] data, int at)
        {
            return at + 3 < data.Length ? Read32(data, at) : 0;
        }

        /// <summary>Writes the low 16 bits of value at at.</summary>
        public static void Write16(byte[] data, int at, int value)
        {
            data[at] = (byte)(value & 0xFF);
            data[at + 1] = (byte)((value >> 8) & 0xFF);
        }

        /// <summary>Writes all 32 bits of value at at.</summary>
        public static void Write32(byte[] data, int at, int value)
        {
            Write16(data, at, value & 0xFFFF);
            Write16(data, at + 2, (value >> 16) & 0xFFFF);
        }

        /// <summary>Appends the low 16 bits of value - for a serializer that grows a list
        /// (BGLOBALS.DAT).</summary>
        public static void Write16(List<byte> output, int value)
        {
            output.Add((byte)(value & 0xFF));
            output.Add((byte)((value >> 8) & 0xFF));
        }
    }
}
