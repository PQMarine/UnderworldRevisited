using System.Collections.Generic;
using System.IO;
using System.Linq;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S SCHEDULER: UWScheduleRulesUw2 against uw2 event/SCHEDULE.C and SCDEVENT.C - the clocks and the rows
    /// due, once rows, the level byte, event 10's conditional rows, the day's wrap, the migration queue, deltatotheta and
    /// player_looking; with the second game's data, block 15's goblin rule (quest 60 and XC_CHANGED turn race 6 on level 10
    /// hostile, goal 5 on the player).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private sealed class FakeScheduleHost : IUWScheduleHost
        {
            public UWPlayerRecordUw2 Record { get; set; } = UWPlayerRecordUw2.NewWithoutSave();

            public int LevelNumber { get; set; } = 10;

            public IUWWorld World { get; set; }

            public IUWTrapHost Traps { get; set; }

            public UWObjectClassProperties Properties { get; set; }

            public UWObject TalkingTo { get; set; }

            public int PlayerX8 { get; set; }

            public int PlayerY8 { get; set; }

            public int PlayerFacingEighth { get; set; }
        }

        private static UWScheduleUw2.Row ScheduleRow(int time, int level, int eventId, int once, params int[] parameters)
        {
            UWScheduleUw2.Row row = new UWScheduleUw2.Row { Time = time, Level = level, Event = eventId, Once = once };

            for (int at = 0; at < parameters.Length; at++)
                row.Parameters[at] = (byte)parameters[at];

            return row;
        }

        private static UWScheduleBookUw2 Book(int block, params UWScheduleUw2.Row[] rows)
        {
            UWScheduleBookUw2 book = new UWScheduleBookUw2();
            UWScheduleUw2 schedule = new UWScheduleUw2 { BlockNumber = block };

            schedule.Rows.AddRange(rows);
            book.Blocks[block] = schedule;

            if (block != 0)
                book.Blocks[0] = new UWScheduleUw2();

            return book;
        }

        private static string Quests(UWPlayerRecordUw2 file, params int[] quests)
        {
            return string.Join("", quests.Select(q => file.GetQuest(q)));
        }

        private void CheckUw2Schedules(CheckContext context)
        {
            Check.Group("UW2 schedules: the clocks, the rows due, once rows, the level byte, event 10, the wrap, migrations");

            // Block 1 (the castle plot): quest bits 1..4 at times 1, 3, 5, 9; the second a once row; a row for level 3 only,
            // one for any level, one for world 1 (0xF7, levels 9-16).
            FakeScheduleHost host = new FakeScheduleHost { World = new FakeWorld(_context) };
            UWScheduleBookUw2 book = Book(1,
                ScheduleRow(1, 10, UWScheduleRulesUw2.EventQuestBit, 0, 1, 1),
                ScheduleRow(3, 10, UWScheduleRulesUw2.EventQuestBit, 1, 2, 1),
                ScheduleRow(3, 3, UWScheduleRulesUw2.EventQuestBit, 0, 5, 1),
                ScheduleRow(5, 0xFF, UWScheduleRulesUw2.EventQuestBit, 0, 3, 1),
                ScheduleRow(9, 0xF7, UWScheduleRulesUw2.EventQuestBit, 0, 4, 1));

            host.Record.SetXClock(1, 4);
            Session.ScheduleRulesUw2.SetAllClocks(book, host);
            string at4 = Quests(host.Record, 1, 2, 3, 4, 5) + " rows " + book.Blocks[1].Rows.Count + " next " + book.Blocks[1].ClockNextRow[10];

            host.Record.SetXClock(1, 9);
            Session.ScheduleRulesUw2.SetAllClocks(book, host);
            string at9 = Quests(host.Record, 1, 2, 3, 4, 5) + " next " + book.Blocks[1].ClockNextRow[10] + " time " + book.Blocks[1].ClockTime[10];

            Check.Str("clock 4 runs times 1 and 3 for level 10 (the once row deleted, level 3's not), clock 9 the rest; the clock and next row per level",
                at4 + " | " + at9, "11000 rows 4 next 2 | 11110 next 4 time 9");

            // The same clock again runs nothing; another level's clock is its own (level 11 catches up on any-level and world rows).
            host.Record.SetQuest(3, 0);
            Session.ScheduleRulesUw2.SetAllClocks(book, host);
            string again = Quests(host.Record, 3);
            host.LevelNumber = 11;
            host.Record.SetQuest(1, 0);
            Session.ScheduleRulesUw2.SetAllClocks(book, host);
            Check.Str("the same clock runs nothing again; level 11 catches up on the any-level and world rows only",
                again + " " + Quests(host.Record, 1, 3), "0 01");

            // Event 10: variable 5 == 2 runs the disabled rows after it up to the next test; a repeating row is disabled
            // again, a once row deleted; block 15 rescans from row 0 every time.
            FakeScheduleHost testHost = new FakeScheduleHost { World = new FakeWorld(_context) };
            UWScheduleBookUw2 tests = Book(15,
                ScheduleRow(0, 0xFF, UWScheduleRulesUw2.EventTest, 0, 5, 0, 1, 0, 0, 2, 0),
                ScheduleRow(0, 0xFF, -UWScheduleRulesUw2.EventQuestBit, 0, 10, 1),
                ScheduleRow(0, 0xFF, -UWScheduleRulesUw2.EventQuestBit, 1, 11, 1),
                ScheduleRow(0, 0xFF, -UWScheduleRulesUw2.EventTest, 0, 6, 0, 1, 0, 0, 1, 0),
                ScheduleRow(0, 0xFF, -UWScheduleRulesUw2.EventQuestBit, 0, 12, 1));

            testHost.Record.SetXClock(15, 1);
            Session.ScheduleRulesUw2.SetAllClocks(tests, testHost);
            string failed = Quests(testHost.Record, 10, 11, 12);
            testHost.Record.SetNumbered(5, 2);
            testHost.Record.SetXClock(15, 2);
            Session.ScheduleRulesUw2.SetAllClocks(tests, testHost);
            Check.Str("event 10: nothing while variable 5 is not 2; then the rows after it to the next test, the repeating one disabled again, the once one gone",
                failed + " " + Quests(testHost.Record, 10, 11, 12) + " " + string.Join(",", tests.Blocks[15].Rows.Select(r => r.Event)),
                "000 110 10,-4,-10,-4");

            // Block 0 wraps at 72: from 70 to 2 it runs to 71 first, then from 0.
            FakeScheduleHost dayHost = new FakeScheduleHost { World = new FakeWorld(_context) };
            UWScheduleBookUw2 day = Book(0,
                ScheduleRow(1, 0xFF, UWScheduleRulesUw2.EventQuestBit, 0, 20, 1),
                ScheduleRow(71, 0xFF, UWScheduleRulesUw2.EventQuestBit, 0, 21, 1));

            day.Blocks[0].ClockTime[10] = 70;
            day.Blocks[0].ClockNextRow[10] = 1;
            dayHost.Record.Record[UWPlayerRecordUw2.XClocksOffset] = 2;
            Session.ScheduleRulesUw2.StepDay(day, dayHost);
            Check.Str("the day wraps: 70 -> 2 runs 71's row, then 1's", Quests(dayHost.Record, 20, 21) + " time " + day.Blocks[0].ClockTime[10], "11 time 2");

            // A teleport that cannot happen with a retry queues a once copy for the day clock plus the delay, put into block 0.
            UWScheduleBookUw2 move = Book(1);
            UWScheduleUw2.Row teleport = ScheduleRow(0, 0xFF, UWScheduleRulesUw2.EventTeleport, 0, 5, 5, 0, 0x99, 0, 0, 0, 4);
            UWScheduleRulesUw2.Migrate(move, teleport);
            move.Migrations[0].Time = 7;
            Session.ScheduleRulesUw2.DoMigrations(move);
            Check.Str("migration: the queued row into block 0 at its time, the queue empty", move.Blocks[0].Rows.Count + " " + move.Blocks[0].Rows[0].Time
                + " " + move.Migrations.Count, "1 7 0");

            // deltatotheta: 0 along +y, clockwise towards +x; player_looking within eight squares and one eighth.
            string theta = string.Join(" ", new[] { (0, 8), (8, 8), (8, 0), (8, -8), (0, -8), (-8, -8), (-8, 0), (-8, 8) }
                .Select(d => UWScheduleRulesUw2.DeltaToTheta((sbyte)d.Item1, (sbyte)d.Item2)));
            FakeScheduleHost eye = new FakeScheduleHost { PlayerX8 = (20 << 3) + 3, PlayerY8 = (20 << 3) + 3, PlayerFacingEighth = 0 };
            string looking = Session.ScheduleRulesUw2.PlayerLooking((20 << 3) + 3, (24 << 3) + 3, eye) + " " + Session.ScheduleRulesUw2.PlayerLooking((20 << 3) + 3, (16 << 3) + 3, eye)
                + " " + Session.ScheduleRulesUw2.PlayerLooking((20 << 3) + 3, (29 << 3) + 3, eye);
            Check.Str("deltatotheta's eight headings; player_looking ahead, behind, nine squares ahead", theta + " | " + looking,
                "0 1 2 3 4 5 6 7 | True False False");

            CheckUw2GoblinRule(context);
        }

        /// <summary>The shipped SCD.ARK: block 15 rows 0-2 for world 1 (quest 60 = variable 0x13C) turn every goblin (race 6,
        /// no loner) of level 10 hostile with goal 5 on the player once XC_CHANGED moves.</summary>
        private void CheckUw2GoblinRule(CheckContext context)
        {
            string dataPath = context.Uw2DataPath;

            if (dataPath == null)
            {
                Check.Pass("uw2 goblin rule", "no second game here: skipped");

                return;
            }

            UWGameData data = new UWGameData(dataPath, null, UWGameProfiles.Uw2);
            UWSessionWorld world = UWSaveCodec.Load(data, null).World;
            UWLevel level = world.Levels[9];
            string scd = Path.Combine(data.DataPath, UWSaveCodec.ScheduleFileName);

            if (level == null || !File.Exists(scd))
            {
                Check.Fail("uw2 goblin rule", "no level 10 or no SCD.ARK");

                return;
            }

            UWScheduleBookUw2 book = UWScheduleBookUw2.Read(UWArk.Read(scd, UWArk.LayoutEnum.Uw2));

            Check.Bool("SCD.ARK unchanged comes back byte for byte", book.ToBytes().SequenceEqual(File.ReadAllBytes(scd)), true);

            FakeScheduleHost host = new FakeScheduleHost { World = new FakeWorld(_context) { Level = level }, Properties = data.ObjectClassProperties };
            List<UWNpc> goblins = Session.ScheduleRulesUw2.Select(level, UWScheduleRulesUw2.ByRace | (6 << 8), data.ObjectClassProperties);

            Session.ScheduleRulesUw2.SetAllClocks(book, host);
            string before = string.Join(",", goblins.Select(g => g.Attitude).Distinct());

            host.Record.SetQuest(60, 1);
            host.Record.SetXClock(UWScheduleRulesUw2.ChangedClock, 1);
            Session.ScheduleRulesUw2.SetAllClocks(book, host);
            string after = string.Join(",", goblins.Select(g => g.Attitude + "/" + g.Goal + "/" + g.GTarg).Distinct());

            Check.Str("block 15: the six goblins of level 10 friendly or wary before; quest 60 and XC_CHANGED: all hostile, goal 5 on the player",
                goblins.Count + " " + before + " -> " + after, "6 1,2 -> 0/5/1");

            // Sched_Save writes only a changed block, and Sched_Load put its number into the header: the empty block 2
            // keeps the file's 0, block 15 now says 15.
            UWScheduleBookUw2 saved = UWScheduleBookUw2.Read(UWArk.Read(book.ToBytes(), UWArk.LayoutEnum.Uw2));

            Check.Str("a save numbers only the changed blocks (block 2, block 15)",
                saved.Blocks[2].BlockNumber + " " + saved.Blocks[15].BlockNumber, "0 15");
        }
    }
}
