#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S SCHEDULES IN PLAY: the sixteen blocks of SCD.ARK held by the
    /// session (UWSessionWorld.Schedules) while the session runs, where the original loads and saves one block at a time
    /// (uw2 event/SCHEDULE.C Sched_Load, Sched_Save), and the queue of rows a teleport could not do, which do_migrations
    /// adds to block 0 (up to 16). Written back whole with a save (UWSaveCodecUw2). The rules are
    /// UWScheduleRulesUw2's.
    /// </summary>
    public sealed class UWScheduleBookUw2
    {
        /// <summary>SCDWork's migration queue (Sched_Migrate): sixteen rows.</summary>
        public const int MigrationLimit = 16;

        public readonly UWScheduleUw2?[] Blocks = new UWScheduleUw2?[UWScheduleUw2.ScheduleCount];

        /// <summary>Rows waiting for block 0 (do_migrations).</summary>
        public readonly List<UWScheduleUw2.Row> Migrations = new List<UWScheduleUw2.Row>();

        /// <summary>The workspace taken: a pass is running (Sched_SetAllClocks' get_workspace).</summary>
        public bool IsRunning { get; set; }

        /// <summary>The block's schedule, for a caller that knows the file has it.</summary>
        internal UWScheduleUw2 ScheduleOf(int block) =>
            Blocks[block] ?? throw new InvalidOperationException("The file has no schedule in block " + block + ".");

        /// <summary>The archive the blocks came from; a save writes them back into it.</summary>
        public UWArk? Ark { get; private set; }

        /// <summary>The blocks of an SCD.ARK.</summary>
        public static UWScheduleBookUw2 Read(UWArk ark)
        {
            UWScheduleBookUw2 book = new UWScheduleBookUw2 { Ark = ark };

            for (int block = 0; block < UWScheduleUw2.ScheduleCount && block < ark.BlockCount; block++)
            {
                // The header's block byte stays as the file has it: the original writes it (Sched_Load) only into a
                // block it saves, and saves only a changed one (ToBytes).
                book.Blocks[block] = UWScheduleUw2.Read(ark.ReadBlock(block));
            }

            return book;
        }

        /// <summary>The archive with every CHANGED block written back (Sched_Save's 16 bytes a row plus the 0x144 header,
        /// only with scdBlockHasBeenModified set), carrying its number in the header as Sched_Load put it there; an
        /// unchanged block keeps the file's bytes.</summary>
        public byte[] ToBytes()
        {
            UWArk ark = Ark ?? throw new InvalidOperationException("Only a book read from a file can be written.");

            for (int blockIndex = 0; blockIndex < Blocks.Length; blockIndex++)
            {
                UWScheduleUw2? block = Blocks[blockIndex];

                if (block == null || Same(block.ToBytes(), ark.ReadBlock(blockIndex)))
                    continue;

                block.BlockNumber = blockIndex;
                ark.WriteBlock(blockIndex, block.ToBytes());
            }

            return ark.ToBytes();
        }

        private static bool Same(byte[] a, byte[] b)
        {
            if (a.Length != b.Length)
                return false;

            for (int at = 0; at < a.Length; at++)
            {
                if (a[at] != b[at])
                    return false;
            }

            return true;
        }

        /// <summary>A row's copy (the migration queue's rows are copies, struct assignment in the original).</summary>
        public static UWScheduleUw2.Row Copy(UWScheduleUw2.Row row)
        {
            UWScheduleUw2.Row copy = new UWScheduleUw2.Row { Time = row.Time, Level = row.Level, Once = row.Once, Event = row.Event };

            System.Array.Copy(row.Parameters, copy.Parameters, UWScheduleUw2.ParameterSize);

            return copy;
        }
    }
}
