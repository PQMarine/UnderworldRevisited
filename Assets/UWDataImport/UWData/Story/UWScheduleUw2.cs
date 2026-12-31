#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// ONE SCHEDULE OF THE SECOND GAME'S SCD.ARK: the
    /// game's 16 schedules, one per X clock, each read and written whole (Underworld Exhumed,
    /// docs/FORMATS.md "SCD.ARK"; event/SCHEDULE.C:126 and :144, struct SCDWork in event.h:191).
    ///
    /// A BLOCK: a word, the number of rows; a byte, the block number (set when loaded, 0 in the shipped
    /// file); an unused byte; 80 clocks of two words (the time reached, the next row to run), one per
    /// level by its 1-based number; then the rows, 16 bytes each, sorted by time. Its length is rows x
    /// 16 + 0x144.
    ///
    /// A ROW (struct SCDRow, event.h:61): a word, the time; a byte, the level (0xFF any level, 0xF6 + n
    /// world n); a byte, once (deleted after it ran); a signed byte, the event (negative: disabled; 0
    /// nothing, 1 change goal, 2 teleport, 3 kill, 4 set a quest bit, 5 fire triggers on a square, 6
    /// nothing, 7 a special case by its hack byte, 8 attitude, 9 set a variable, 10 test variables, 11
    /// remove - SCDEVENT.C:515); 11 bytes of parameters by event. What the events do is UWScheduleRulesUw2's.
    /// </summary>
    public sealed class UWScheduleUw2
    {
        public const int HeaderSize = 0x144;

        public const int RowSize = 16;

        public const int ClockCount = 80;

        public const int ParameterSize = 11;

        /// <summary>The schedules of SCD.ARK, one per X clock.</summary>
        public const int ScheduleCount = 16;

        public const int AnyLevel = 0xFF;

        /// <summary>0xF6 + n: every level of world n.</summary>
        public const int FirstWorld = 0xF6;

        public sealed class Row
        {
            public int Time;

            public int Level;

            public int Once;

            /// <summary>Negative: disabled.</summary>
            public int Event;

            public byte[] Parameters = new byte[ParameterSize];
        }

        public int BlockNumber;

        public int Unused;

        /// <summary>Each level's clock: the time reached and the next row to run.</summary>
        public readonly int[] ClockTime = new int[ClockCount];

        public readonly int[] ClockNextRow = new int[ClockCount];

        public readonly List<Row> Rows = new List<Row>();

        /// <summary>A schedule block; null when it is shorter than its header and rows.</summary>
        public static UWScheduleUw2? Read(byte[] block)
        {
            if (block.Length < HeaderSize)
                return null;

            int rows = UWBinary.ReadU16(block, 0);

            if (block.Length < HeaderSize + (rows * RowSize))
                return null;

            UWScheduleUw2 schedule = new UWScheduleUw2 { BlockNumber = block[2], Unused = block[3] };

            for (int clock = 0; clock < ClockCount; clock++)
            {
                schedule.ClockTime[clock] = UWBinary.ReadU16(block, 4 + (4 * clock));
                schedule.ClockNextRow[clock] = UWBinary.ReadU16(block, 6 + (4 * clock));
            }

            for (int rowIndex = 0; rowIndex < rows; rowIndex++)
            {
                int at = HeaderSize + (rowIndex * RowSize);
                Row row = new Row
                {
                    Time = UWBinary.ReadU16(block, at),
                    Level = block[at + 2],
                    Once = block[at + 3],
                    Event = (sbyte)block[at + 4]
                };

                Array.Copy(block, at + 5, row.Parameters, 0, ParameterSize);
                schedule.Rows.Add(row);
            }

            return schedule;
        }

        /// <summary>The block as the game writes it: rows x 16 + 0x144 bytes.</summary>
        public byte[] ToBytes()
        {
            byte[] block = new byte[HeaderSize + (Rows.Count * RowSize)];

            Put16(block, 0, Rows.Count);
            block[2] = (byte)BlockNumber;
            block[3] = (byte)Unused;

            for (int clock = 0; clock < ClockCount; clock++)
            {
                Put16(block, 4 + (4 * clock), ClockTime[clock]);
                Put16(block, 6 + (4 * clock), ClockNextRow[clock]);
            }

            for (int rowIndex = 0; rowIndex < Rows.Count; rowIndex++)
            {
                int at = HeaderSize + (rowIndex * RowSize);
                Row row = Rows[rowIndex];

                Put16(block, at, row.Time);
                block[at + 2] = (byte)row.Level;
                block[at + 3] = (byte)row.Once;
                block[at + 4] = (byte)(sbyte)row.Event;
                Array.Copy(row.Parameters, 0, block, at + 5, ParameterSize);
            }

            return block;
        }

        private static void Put16(byte[] data, int at, int value)
        {
            data[at] = (byte)value;
            data[at + 1] = (byte)(value >> 8);
        }
    }
}
