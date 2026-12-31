#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Reads and writes the parts of a LEV.ARK level block that are not records: the file
    /// header, the two free lists and the list of the active mobile objects - the layout of
    /// UWLevArkLayout over the little-endian words of UWBinary. UWLevel and UWLevelWriter
    /// share these helpers, the swap-remove of the active list included.
    ///
    /// Every helper takes the array and the block's start in it, so the same code serves the
    /// whole file in memory (UWLevel, start = the block's offset) and a copied block
    /// (UWLevelWriter, start = 0).
    /// </summary>
    public static class UWLevArkCodec
    {
        // ------------------------------------------------- The header

        /// <summary>The block starts the header lists: a 16-bit count, then 32 bits each. A
        /// start of 0 marks a block the file does not have.</summary>
        public static List<uint> ReadBlockOffsets(byte[] ark)
        {
            List<uint> offsets = new List<uint>();
            int count = (short)UWBinary.ReadU16(ark, 0);

            for (int block = 0; block < count; block++)
                offsets.Add(UWBinary.Read32(ark, 2 + (block * 4)));

            return offsets;
        }

        // ------------------------------------------------- The free lists

        /// <summary>
        /// Entries 0 up to the top pointer, in storage order - the topmost last, which is the
        /// one Obj_Alloc hands out next. The pointer is a signed 16-bit index, -1 for an empty
        /// list. Empty when the pointer does not fit into the array (a truncated file).
        /// </summary>
        public static List<int> ReadFreeList(byte[] data, int blockStart, int listOffset, int topOffset, int capacity)
        {
            List<int> list = new List<int>();
            int topAt = blockStart + topOffset;

            if (topAt + 2 > data.Length)
                return list;

            int top = (short)UWBinary.Read16(data, topAt);

            for (int at = 0; at <= top && at < capacity; at++)
                list.Add(UWBinary.Read16(data, blockStart + listOffset + (at * 2)));

            return list;
        }

        public static List<int> ReadMobileFreeList(byte[] data, int blockStart)
        {
            return ReadFreeList(data, blockStart, UWLevArkLayout.MobileFreeListOffset,
                UWLevArkLayout.MobileFreeTopOffset, UWLevArkLayout.MobileFreeListCapacity);
        }

        public static List<int> ReadStaticFreeList(byte[] data, int blockStart)
        {
            return ReadFreeList(data, blockStart, UWLevArkLayout.StaticFreeListOffset,
                UWLevArkLayout.StaticFreeTopOffset, UWLevArkLayout.StaticFreeListCapacity);
        }

        /// <summary>
        /// Writes a free list back. Entries above the pointer stay as they were - the original
        /// also leaves old values lying there. Only when the list gets LONGER are they
        /// overwritten. A list longer than the capacity is cut.
        /// </summary>
        public static void WriteFreeList(byte[] data, int blockStart, int listOffset, int topOffset, List<int> list, int capacity)
        {
            int count = list.Count < capacity ? list.Count : capacity;

            for (int at = 0; at < count; at++)
                UWBinary.Write16(data, blockStart + listOffset + (at * 2), list[at]);

            UWBinary.Write16(data, blockStart + topOffset, (count - 1) & 0xFFFF);
        }

        public static void WriteMobileFreeList(byte[] data, int blockStart, List<int> list)
        {
            WriteFreeList(data, blockStart, UWLevArkLayout.MobileFreeListOffset,
                UWLevArkLayout.MobileFreeTopOffset, list, UWLevArkLayout.MobileFreeListCapacity);
        }

        public static void WriteStaticFreeList(byte[] data, int blockStart, List<int> list)
        {
            WriteFreeList(data, blockStart, UWLevArkLayout.StaticFreeListOffset,
                UWLevArkLayout.StaticFreeTopOffset, list, UWLevArkLayout.StaticFreeListCapacity);
        }

        // ------------------------------------------------- The active mobile list

        /// <summary>The allocated mobile slots in the original's order, one byte each; empty
        /// when the count word does not fit into the array.</summary>
        public static List<int> ReadActiveMobiles(byte[] data, int blockStart)
        {
            List<int> list = new List<int>();
            int countAt = blockStart + UWLevArkLayout.ActiveMobileCountOffset;

            if (countAt + 2 > data.Length)
                return list;

            int count = UWBinary.Read16(data, countAt);

            for (int at = 0; at < count && at < UWLevArkLayout.ActiveMobileListCapacity; at++)
                list.Add(data[blockStart + UWLevArkLayout.ActiveMobileListOffset + at]);

            return list;
        }

        /// <summary>The list and its count; a list longer than the capacity is cut.</summary>
        public static void WriteActiveMobiles(byte[] data, int blockStart, List<int> list)
        {
            int count = list.Count < UWLevArkLayout.ActiveMobileListCapacity
                ? list.Count : UWLevArkLayout.ActiveMobileListCapacity;

            for (int at = 0; at < count; at++)
                data[blockStart + UWLevArkLayout.ActiveMobileListOffset + at] = (byte)list[at];

            UWBinary.Write16(data, blockStart + UWLevArkLayout.ActiveMobileCountOffset, count);
        }

        /// <summary>active_critter (OBJECTS.C): a newly allocated mobile is appended at the end.
        /// The port adds the guard against a second entry for the same slot.</summary>
        public static void AddActiveMobile(List<int> list, int index)
        {
            if (!list.Contains(index))
                list.Add(index);
        }

        /// <summary>free_critter (OBJECTS.C): the freed slot leaves the list and the LAST entry
        /// moves into its place - the order of the rest is kept, which is what the whoami
        /// searches walk. False when the slot was not in the list.</summary>
        public static bool RemoveActiveMobile(List<int> list, int index)
        {
            int at = list.IndexOf(index);

            if (at < 0)
                return false;

            list[at] = list[list.Count - 1];
            list.RemoveAt(list.Count - 1);

            return true;
        }
    }
}
