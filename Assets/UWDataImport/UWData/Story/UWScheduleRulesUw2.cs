#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S SCHEDULER, from Underworld Exhumed's uw2 event/SCHEDULE.C and
    /// event/SCDEVENT.C. SCD.ARK holds a schedule per X clock (block 0 the time of day in 72 steps, block 1 the castle
    /// plot, ... block 15 the world's rules); each keeps, per level, the time reached and the next row not run. Bringing
    /// a block up to date runs every row whose time is passed, for the current level only (a row names one level, any
    /// level 0xFF, or a world 0xF6 + n), so a level the player was away from catches up when he comes back.
    ///
    /// WHEN: SetAllClocks after a conversation (free_converse), a level change (ChangeLevel), passing time (pass_time)
    /// and the clock hack 37; StepDay on duration_check's hour (PLAYTIME.C:155). Block 15 is rescanned from row 0 every
    /// time, its rows being tests (event 10) with disabled rows after them.
    ///
    /// THE EVENTS (Sched_DoEvent): 0 and 6 nothing, 1 goal, 2 teleport, 3 kill, 4 a quest bit, 5 the scheduled triggers
    /// on a square, 7 a hack by its byte (1 garg, 2 soldier, 3 freeze, 4 closing doors, 6 nystul, 7 gotha), 8 attitude,
    /// 9 a numbered variable, 10 a test that runs the disabled rows after it, 11 remove. Most act on critters chosen by
    /// gronk_critid: by whoami, by race (loners skipped), one object, or all.
    /// </summary>
    public sealed class UWScheduleRulesUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.ScheduleRulesUw2).</summary>
        public UWScheduleRulesUw2(UWGameSession session)
        {
            _session = session;
        }

        public const int DayBlock = 0;

        /// <summary>The world rules' block, rescanned from row 0 each time.</summary>
        public const int WorldRulesBlock = 15;

        public const int DaySteps = UWPlayerRecordUw2.DaySteps;

        /// <summary>Eight levels to a world (PlayerLevel - 1) / 8.</summary>
        public const int LevelsPerWorld = 8;

        /// <summary>Sched_DoEvent's results.</summary>
        public const int Ran = 0;

        public const int Deleted = 4;

        public const int NotHere = 5;

        public const int UnknownEvent = 6;

        public const int EventCount = 12;

        public const int EventGoal = 1;

        public const int EventTeleport = 2;

        public const int EventKill = 3;

        public const int EventQuestBit = 4;

        public const int EventTrigger = 5;

        public const int EventHack = 7;

        public const int EventAttitude = 8;

        public const int EventVariable = 9;

        public const int EventTest = 10;

        public const int EventRemove = 11;

        public const int HackGarg = 1;

        public const int HackSoldier = 2;

        public const int HackFreeze = 3;

        public const int HackDoors = 4;

        public const int HackNystul = 6;

        public const int HackGotha = 7;

        /// <summary>gronk_critid's selections.</summary>
        public const int ByWhoAmI = 0;

        public const int ByRace = 1;

        public const int ByObject = 2;

        public const int AllCritters = 3;

        /// <summary>The scheduled triggers: class 0xA, in-class 0xC (ev_trigger).</summary>
        public const int ScheduledTriggerInClass = 0xC;

        /// <summary>XC_CHANGED, counted up by ev_kill's odd case.</summary>
        public const int ChangedClock = 15;

        /// <summary>check_alert: within this many squares the player could see it.</summary>
        public const int AlertRange = 8;

        /// <summary>DoClosingDoors' chance in ten.</summary>
        public const int DoorChanceInTen = 3;

        /// <summary>freeze's change_terrain: the wall kept (0x3F) and the type 0x10.</summary>
        private const int KeepWall = 0x3F;

        private const int FreezeType = 0x10;

        // ------------------------------------------------- The clocks (SCHEDULE.C)

        /// <summary>Sched_SetAllClocks: every block's clock for the current level from its X clock (block 0 wrapping at
        /// 72), the rows due run; then the migration queue into block 0. Returns the first error, else 0.</summary>
        public int SetAllClocks(UWScheduleBookUw2 book, IUWScheduleHost host, bool run = true)
        {
            if (host == null || host.Record == null)
                return 0;

            // get_workspace: the schedules running (a scheduled trigger's hack 37) refuse a second pass with 3.
            if (book.IsRunning)
                return WorkspaceBusy;

            book.IsRunning = true;

            try
            {
                return SetAllClocksCore(book, host, run);
            }
            finally
            {
                book.IsRunning = false;
            }
        }

        /// <summary>Sched_SetAllClocks' refusal while the workspace is taken.</summary>
        public const int WorkspaceBusy = 3;

        private int SetAllClocksCore(UWScheduleBookUw2 book, IUWScheduleHost host, bool run)
        {
            int error = 0;

            for (int block = 0; block < UWScheduleUw2.ScheduleCount && error == 0; block++)
            {
                if (book.Blocks[block] == null)
                    continue;

                int clock = RecordOf(host).XClock(block);

                error = block == DayBlock
                    ? WrapTime(book, block, clock, DaySteps, run, host)
                    : SetTime(book, block, clock, run, host);

                DoMigrations(book);
            }

            return error;
        }

        /// <summary>duration_check's hour, after X clock 0 stepped on: block 0 alone (Sched_WrapTime with mode 1).</summary>
        public int StepDay(UWScheduleBookUw2 book, IUWScheduleHost host)
        {
            if (host.Record == null || book.Blocks[DayBlock] == null)
                return 0;

            if (book.IsRunning)
                return WorkspaceBusy;

            book.IsRunning = true;

            try
            {
                int error = WrapTime(book, DayBlock, RecordOf(host).XClock(DayBlock), DaySteps, true, host);

                DoMigrations(book);

                return error;
            }
            finally
            {
                book.IsRunning = false;
            }
        }

        /// <summary>Sched_SetTime: the level's clock on this block to time; with run the rows due run. A clock going
        /// back restarts from row 0 when running, else only moves the next row back.</summary>
        public int SetTime(UWScheduleBookUw2 book, int block, int time, bool run, IUWScheduleHost host)
        {
            UWScheduleUw2? schedule = book.Blocks[block];
            int level = host.LevelNumber;

            if (schedule == null || level < 0 || level >= UWScheduleUw2.ClockCount)
                return 0;

            int old = schedule.ClockTime[level];

            schedule.ClockTime[level] = time;

            if (old == time)
                return 0;

            if (old > time)
            {
                if (!run)
                {
                    MoveNextBack(schedule, level);

                    return 0;
                }

                schedule.ClockNextRow[level] = 0;
            }

            return RunDueRows(book, block, run, host);
        }

        /// <summary>Sched_WrapTime: a cyclic clock; one that has to wrap runs to the end of the cycle first.</summary>
        public int WrapTime(UWScheduleBookUw2 book, int block, int time, int span, bool run, IUWScheduleHost host)
        {
            UWScheduleUw2? schedule = book.Blocks[block];
            int level = host.LevelNumber;

            if (schedule == null || level < 0 || level >= UWScheduleUw2.ClockCount)
                return 0;

            time %= span;

            if (schedule.ClockTime[level] > time)
            {
                int result = SetTime(book, block, span - 1, run, host);

                if (result != 0)
                    return result;

                schedule.ClockTime[level] = 0;
                schedule.ClockNextRow[level] = 0;
            }

            return SetTime(book, block, time, run, host);
        }

        /// <summary>FindSCDRowsToExecute: from the level's next row (block 15 from row 0) every row up to the clock's time;
        /// a row that deleted itself is looked at again; any other result than ran, deleted or not here stops.</summary>
        private int RunDueRows(UWScheduleBookUw2 book, int block, bool run, IUWScheduleHost host)
        {
            UWScheduleUw2 schedule = book.ScheduleOf(block);
            int level = host.LevelNumber;
            int row = block == WorldRulesBlock ? 0 : schedule.ClockNextRow[level];

            while (row < schedule.Rows.Count)
            {
                if (schedule.Rows[row].Time > schedule.ClockTime[level])
                    break;

                if (run)
                {
                    int result = DoEvent(book, block, row, host);

                    if (result == Deleted)
                        row--;
                    else if (result != Ran && result != NotHere)
                    {
                        schedule.ClockNextRow[level] = row;

                        return result;
                    }
                }

                row++;
            }

            schedule.ClockNextRow[level] = row;

            return 0;
        }

        /// <summary>The clock went back without running: the next row back to the first after the clock's time.</summary>
        private static void MoveNextBack(UWScheduleUw2 block, int level)
        {
            int row = block.ClockNextRow[level];

            while (row > 0)
            {
                if (row < block.Rows.Count && block.Rows[row].Time <= block.ClockTime[level])
                {
                    row++;

                    break;
                }

                row--;
            }

            block.ClockNextRow[level] = row;
        }

        /// <summary>Sched_InsertLong for one row: after the rows of the same time; every clock past its time bumps the
        /// CURRENT level's next row (the original's slip, kept); with run a row already due runs at once.</summary>
        public int Insert(UWScheduleBookUw2 book, int block, UWScheduleUw2.Row row, bool run, IUWScheduleHost? host)
        {
            UWScheduleUw2? schedule = book.Blocks[block];
            int level = host != null ? host.LevelNumber : 0;

            if (schedule == null)
                return 0;

            int at = schedule.Rows.Count;

            while (at > 0 && row.Time < schedule.Rows[at - 1].Time)
                at--;

            schedule.Rows.Insert(at, row);

            if (level >= 0 && level < UWScheduleUw2.ClockCount)
            {
                for (int clock = 0; clock < UWScheduleUw2.ClockCount; clock++)
                {
                    if (schedule.ClockTime[clock] > row.Time)
                        schedule.ClockNextRow[level]++;
                }

                if (run && host != null && schedule.ClockTime[level] > row.Time)
                {
                    int result = DoEvent(book, block, at, host);

                    if (result != Ran && result != Deleted)
                        return result;
                }
            }

            return 0;
        }

        /// <summary>Sched_Delete: the row out, every clock's next row past it one back.</summary>
        public static void Delete(UWScheduleUw2 block, int row)
        {
            block.Rows.RemoveAt(row);

            for (int clock = 0; clock < UWScheduleUw2.ClockCount; clock++)
            {
                if (block.ClockNextRow[clock] > row)
                    block.ClockNextRow[clock]--;
            }
        }

        /// <summary>Sched_Migrate: a row queued for block 0; false when the sixteen are taken.</summary>
        public static bool Migrate(UWScheduleBookUw2 book, UWScheduleUw2.Row row)
        {
            if (book.Migrations.Count >= UWScheduleBookUw2.MigrationLimit)
                return false;

            book.Migrations.Add(UWScheduleBookUw2.Copy(row));

            return true;
        }

        /// <summary>do_migrations: the queue into block 0 without running (Sched_Insert(row, 0)).</summary>
        public void DoMigrations(UWScheduleBookUw2 book)
        {
            if (book.Migrations.Count == 0 || book.Blocks[DayBlock] == null)
                return;

            foreach (UWScheduleUw2.Row row in book.Migrations)
                Insert(book, DayBlock, row, false, null);

            book.Migrations.Clear();
        }

        // ------------------------------------------------- One row (SCDEVENT.C)

        /// <summary>Whether a row's level byte takes this level: itself, 0xFF any, 0xF6 + its world.</summary>
        public static bool RowTakesLevel(int rowLevel, int levelNumber)
        {
            return rowLevel == levelNumber || rowLevel == UWScheduleUw2.AnyLevel
                || (levelNumber - 1) / LevelsPerWorld == rowLevel - UWScheduleUw2.FirstWorld;
        }

        /// <summary>Sched_DoEvent: NotHere for another level or a disabled row, UnknownEvent above 11; a once row is
        /// deleted after it ran (Deleted).</summary>
        public int DoEvent(UWScheduleBookUw2 book, int block, int row, IUWScheduleHost host)
        {
            UWScheduleUw2 schedule = book.ScheduleOf(block);
            UWScheduleUw2.Row entry = schedule.Rows[row];

            if (!RowTakesLevel(entry.Level, host.LevelNumber) || entry.Event < 0)
                return NotHere;

            if (entry.Event >= EventCount)
                return UnknownEvent;

            int result = Run(book, block, row, entry, host);

            if (entry.Once != 0)
            {
                int now = schedule.Rows.IndexOf(entry);

                if (now >= 0)
                    Delete(schedule, now);

                return Deleted;
            }

            return result;
        }

        private int Run(UWScheduleBookUw2 book, int block, int row, UWScheduleUw2.Row entry, IUWScheduleHost host)
        {
            byte[] p = entry.Parameters;

            switch (entry.Event)
            {
                case EventGoal:
                    Gronk(Word(p, 0), host, npc => GronkChangeGoal(npc, p[2], p[3]));
                    break;

                case EventTeleport:
                    Gronk(Word(p, 2), host, npc => Teleport(book, entry, npc, host));
                    break;

                case EventKill:
                    Gronk(Word(p, 0), host, npc => Kill(book, entry, npc, host));
                    break;

                case EventQuestBit:
                    host.Record?.SetQuest(p[0], p[1]);
                    break;

                case EventTrigger:
                    FireScheduledTriggers((sbyte)p[0], (sbyte)p[1], host);
                    break;

                case EventHack:
                    Hack(entry, host);
                    break;

                case EventAttitude:
                    Gronk(Word(p, 0), host, npc => GronkAttitude(npc, p[2]));
                    break;

                case EventVariable:
                    host.Record?.SetNumbered(Word(p, 0), p[2], Word(p, 3));
                    break;

                case EventTest:
                    Test(book, block, row, host);
                    break;

                case EventRemove:
                    Gronk(Word(p, 0), host, npc => host.World != null && host.World.Objects.Remove(npc));
                    break;
            }

            return Ran;
        }

        private static int Word(byte[] data, int at)
        {
            return data[at] | (data[at + 1] << 8);
        }

        /// <summary>ev_checkvar: count numbered variables from var combined by op, against value (inverted by invert); when
        /// it passes, the disabled rows after it run in turn, each enabled for the call and disabled again unless it is a
        /// once row, up to the next test.</summary>
        private void Test(UWScheduleBookUw2 book, int block, int row, IUWScheduleHost host)
        {
            UWScheduleUw2 schedule = book.ScheduleOf(block);
            byte[] p = schedule.Rows[row].Parameters;
            int index = Word(p, 0);
            int upper = index + p[2] - 1;
            int op = p[3];
            bool invert = p[4] != 0;
            int wanted = (short)Word(p, 5);
            int value = host.Record?.GetNumbered(index) ?? 0;

            while (++index <= upper)
                value = UWTrapRulesUw2.DoMathOp(value, op, host.Record?.GetNumbered(index) ?? 0);

            if ((value != wanted) == !invert)
                return;

            for (int at = row + 1; at < schedule.Rows.Count && schedule.Rows[at].Event < 0; at++)
            {
                UWScheduleUw2.Row entry = schedule.Rows[at];
                bool disableAgain = entry.Once == 0;

                entry.Event = -entry.Event;

                if (DoEvent(book, block, at, host) == Deleted)
                    at--;

                if (disableAgain)
                    entry.Event = -entry.Event;

                if (at < 0 || -schedule.Rows[at].Event == EventTest)
                    break;
            }
        }

        // ------------------------------------------------- The critters (gronk_critid)

        /// <summary>gronk_critid with every match (loop set): mode in the low byte (0 whoami, 1 race with loners skipped,
        /// 2 the object of that index, 3 all), the matched value in the high byte. Over a snapshot of the active list, as
        /// a callback may take a critter out of it.</summary>
        private void Gronk(int critters, IUWScheduleHost host, Func<UWNpc, bool> action)
        {
            UWLevel? level = host.World != null ? host.World.Level : null;

            foreach (UWNpc npc in Select(level, critters, host.Properties))
                action(npc);
        }

        /// <summary>The second game's player file, which every host of the schedules has.</summary>
        private UWPlayerRecordUw2 RecordOf(IUWScheduleHost host) =>
            host.Record ?? throw new InvalidOperationException("The schedules need the second game's player file.");

        /// <summary>The critters gronk_critid chooses, in the active list's order.</summary>
        public List<UWNpc> Select(UWLevel? level, int critters, UWObjectClassProperties? properties)
        {
            List<UWNpc> chosen = new List<UWNpc>();

            if (level == null)
                return chosen;

            int mode = critters & 0xFF;
            int filter = (critters >> 8) & 0xFF;

            if (mode == ByObject)
            {
                if (filter < level.Masterlist.Count && level.Masterlist[filter] is UWNpc one)
                    chosen.Add(one);

                return chosen;
            }

            if (level.ActiveMobiles == null)
                return chosen;

            foreach (int index in level.ActiveMobiles)
            {
                UWNpc? npc = index > 0 && index < level.Masterlist.Count ? level.Masterlist[index] as UWNpc : null;

                if (npc == null)
                    continue;

                switch (mode)
                {
                    case ByWhoAmI:
                        if (npc.WhoAmI == filter)
                            chosen.Add(npc);
                        break;

                    case ByRace:
                        if (UWObjectIds.IsCreature(npc.ID) && RaceOf(npc, properties) == filter && !npc.AttitudeLocked)
                            chosen.Add(npc);
                        break;

                    case AllCritters:
                        if (UWObjectIds.IsCreature(npc.ID))
                            chosen.Add(npc);
                        break;
                }
            }

            return chosen;
        }

        /// <summary>Creature[].race: CRIT.DAT byte 9 (GeneralType); -1 without a row.</summary>
        public static int RaceOf(UWNpc npc, UWObjectClassProperties? properties)
        {
            return properties != null && properties.TryGetCritter(npc.ID, out UWObjectClassProperties.Critter critter) ? critter.GeneralType : -1;
        }

        private static bool IsFlier(UWNpc npc, UWObjectClassProperties? properties)
        {
            return properties != null && properties.TryGetCritter(npc.ID, out UWObjectClassProperties.Critter critter) && critter.IsFlier;
        }

        /// <summary>critter_set_goal: a guarding critter (goal 4) remembers it as its old goal.</summary>
        public bool GronkChangeGoal(UWNpc npc, int goal, int target)
        {
            if (npc.Goal == 4)
                npc.BackupGoal = npc.Goal;

            npc.Goal = goal & UWNpcRecordCodec.GoalMask;
            npc.GTarg = target;

            return false;
        }

        /// <summary>gronkify_attitude: the attitude; any but hostile forgets who last hit it.</summary>
        public bool GronkAttitude(UWNpc npc, int attitude)
        {
            npc.Attitude = attitude & UWNpcRecordCodec.AttitudeMask;

            if (attitude != 0)
                npc.Attacker = 0;

            return false;
        }

        /// <summary>
        /// gronkify_teleport: only where the player sees neither the critter nor the destination unless the row's unseen
        /// byte says so; teleport_critter (UWConversationRulesUw2.TeleportCritter) and with sethome the destination its
        /// home. A move that did not happen with a retry delay queues a once copy for the day clock's time plus the delay.
        /// Row bytes from 5: x, y, critters (word), level, unseen, sethome, retry.
        /// </summary>
        private bool Teleport(UWScheduleBookUw2 book, UWScheduleUw2.Row row, UWNpc npc, IUWScheduleHost host)
        {
            byte[] p = row.Parameters;
            int x = p[0];
            int y = p[1];

            if (p[5] != 0 || (!PlayerLooking(x << 3, y << 3, host)
                && !PlayerLooking((npc.RecordTileX << 3) + npc.FineX, (npc.RecordTileY << 3) + npc.FineY, host)))
            {
                if (_session.ConversationRulesUw2.TeleportCritter(host.World, npc, x, y, IsFlier(npc, host.Properties)))
                {
                    if (p[6] != 0)
                        SetHome(npc, x, y);

                    return false;
                }
            }

            if ((sbyte)p[7] > 0)
            {
                UWScheduleUw2.Row copy = UWScheduleBookUw2.Copy(row);

                copy.Time = (RecordOf(host).XClock(DayBlock) + p[7]) % DaySteps;
                copy.Once = 1;
                Migrate(book, copy);
            }

            return false;
        }

        /// <summary>gronkify_slay: the conversation's partner is spared unless the row's byte 7 says otherwise (and then a
        /// repeating row with byte 8 set counts XC_CHANGED up when the first queued migration's event is 15 - the
        /// original's odd test, kept); anyone else dies at once (instant_kill).</summary>
        private bool Kill(UWScheduleBookUw2 book, UWScheduleUw2.Row row, UWNpc npc, IUWScheduleHost host)
        {
            byte[] p = row.Parameters;

            if (p[2] == 0 && npc == host.TalkingTo)
            {
                if (p[3] > 0 && book.Migrations.Count > 0 && book.Migrations[0].Event == 15 && row.Once == 0)
                    RecordOf(host).SetXClock(ChangedClock, RecordOf(host).XClock(ChangedClock) + 1);

                return false;
            }

            return host.World != null && host.World.Creatures.Kill(host.World.Creatures.IndexOf(npc));
        }

        private static void SetHome(UWNpc npc, int x, int y)
        {
            npc.Quality = (ushort)((npc.Quality & ~0x3F) | (x & 0x3F));
            npc.Owner = (ushort)((npc.Owner & ~0x3F) | (y & 0x3F));
        }

        /// <summary>player_looking (SCDEVENT.C:120): within check_alert's eight squares and roughly in front of the player
        /// (deltatotheta's eighth within one of his facing).</summary>
        public bool PlayerLooking(int x8, int y8, IUWScheduleHost host)
        {
            int px = host.PlayerX8;
            int py = host.PlayerY8;

            if (Math.Abs((px >> 3) - (x8 >> 3)) >= AlertRange || Math.Abs((py >> 3) - (y8 >> 3)) >= AlertRange)
                return false;

            int heading = DeltaToTheta((sbyte)((sbyte)x8 - (sbyte)px), (sbyte)((sbyte)y8 - (sbyte)py));
            int diff = Math.Abs(heading - host.PlayerFacingEighth);

            return diff < 2 || diff > 6;
        }

        /// <summary>deltatotheta (uw2 critter/PATHFIND.C:1204): the nearest of the eight headings, 0 along +y, clockwise
        /// towards +x; the doubling in a char as the original has it.</summary>
        public static int DeltaToTheta(sbyte x, sbyte y)
        {
            int dx = (sbyte)(x << 1);
            int dy = (sbyte)(y << 1);

            if (y > dx)
            {
                if (x > -dy)
                    return y > -dx ? 0 : 7;

                return x > dy ? 5 : 6;
            }

            if (x > -dy)
                return x > dy ? 2 : 1;

            return y > -dx ? 3 : 4;
        }

        // ------------------------------------------------- Event 5: the scheduled triggers

        /// <summary>ev_trigger: every trigger of in-class 0xC on the square goes off with UseTrigger's scheduled mode, as
        /// by nobody. Returns how many.</summary>
        public int FireScheduledTriggers(int x, int y, IUWScheduleHost host)
        {
            UWLevel? level = host.World != null ? host.World.Level : null;
            UWTile? tile = level != null && x >= 0 && y >= 0 ? level.GetTile(x, y) : null;

            if (tile == null || host.Traps == null)
                return 0;

            int fired = 0;

            foreach (UWObject trigger in new List<UWObject>(tile.ObjectsInTile))
            {
                if (trigger == null || !UWTrapRulesUw2.IsTrigger(trigger.ID) || (trigger.ID & 0xF) != ScheduledTriggerInClass)
                    continue;

                _session.TrapRulesUw2.UseTrigger(null, trigger, UWTrapRulesUw2.ScheduledMode, host.Traps);
                fired++;
            }

            return fired;
        }

        // ------------------------------------------------- Event 7: the hacks

        /// <summary>ev_hack by the row's first parameter byte. The row's bytes from 6 are p[0..]; Parameters[1 + i].</summary>
        private void Hack(UWScheduleUw2.Row row, IUWScheduleHost host)
        {
            byte[] p = row.Parameters;

            switch (p[0])
            {
                case HackGarg:
                    Gronk(Word(p, 1), host, npc =>
                    {
                        if (npc.RecordTileX == p[3] && npc.RecordTileY == p[4])
                            host.Record?.SetNumbered(Word(p, 5), p[7], Word(p, 8));

                        return false;
                    });
                    break;

                case HackSoldier:
                    Gronk(Word(p, 3), host, npc => Soldier(npc, p, host));
                    break;

                case HackFreeze:
                    Freeze(p[1], p[2], Word(p, 3), host);
                    break;

                case HackDoors:
                    // DoClosingDoors(arg): the shipped rows pass 0, the night's form (every door, wherever the player is).
                    // Counted for the smoke's 'door arrival' (UWSessionDiagnostics.ClosingDoorsRuns).
                    _session.Diagnostics.ClosingDoorsRuns++;

                    if (host.World != null)
                        _session.SleepRules.CloseDoorsAtNight(host.World, DoorChanceInTen);
                    break;

                case HackNystul:
                    Gronk(Word(p, 1), host, npc =>
                    {
                        int heading = p[3] & 7;

                        npc.FineHeading = heading << 5;
                        npc.SetFacing(heading);

                        return false;
                    });
                    break;

                case HackGotha:
                    Gronk(Word(p, 1), host, npc => Gotha(npc, p[3], p[4], p[5], p[6], host));
                    break;
            }
        }

        /// <summary>gronkify_soldier: at the square p[0], p[1] (or that square 0, 0) the critter goes to a random free square
        /// of the rectangle p[4..7], tried as many times as it has squares, and makes it its home.</summary>
        private bool Soldier(UWNpc npc, byte[] p, IUWScheduleHost host)
        {
            int sqX = p[1];
            int sqY = p[2];

            if ((sqX != 0 || sqY != 0) && (npc.RecordTileX != sqX || npc.RecordTileY != sqY))
                return false;

            int x1 = p[5];
            int y1 = p[6];
            int x2 = p[7];
            int y2 = p[8];
            int max = (x2 - x1 + 1) * (y2 - y1 + 1);
            bool flier = IsFlier(npc, host.Properties);

            for (int attempt = 0; attempt < max; attempt++)
            {
                int x = x1 + ((_session.Random.Next(0x8000) * (x2 - x1 + 1)) / 0x8000);
                int y = y1 + ((_session.Random.Next(0x8000) * (y2 - y1 + 1)) / 0x8000);

                if (_session.ConversationRulesUw2.TeleportCritter(host.World, npc, x, y, flier))
                {
                    SetHome(npc, x, y);

                    break;
                }
            }

            return false;
        }

        /// <summary>gronkify_gotha: the rectangle scanned row by row, teleport_critter tried on each square; a fit only ends
        /// that row (the inner loop's break), so the next rows try again; the home becomes the loops' last x and y, as the
        /// original leaves them.</summary>
        private bool Gotha(UWNpc npc, int x1, int y1, int x2, int y2, IUWScheduleHost host)
        {
            bool flier = IsFlier(npc, host.Properties);
            int x = x1;
            int y;

            for (y = y1; y <= y2; y++)
            {
                for (x = x1; x <= x2; x++)
                {
                    if (_session.ConversationRulesUw2.TeleportCritter(host.World, npc, x, y, flier))
                        break;
                }
            }

            SetHome(npc, x, y);

            return false;
        }

        /// <summary>ev_freeze_hack: across the map about half the squares whose floor slot is from get to and their height
        /// plus raise (change_terrain with the wall kept and type 0x10).</summary>
        private void Freeze(int from, int to, int raise, IUWScheduleHost host)
        {
            UWLevel? level = host.World != null ? host.World.Level : null;

            if (level == null || host.Traps == null)
                return;

            for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
            {
                for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
                {
                    UWTile? tile = level.GetTile(x, y);

                    if (tile == null || ((tile.RawTileData >> 10) & 0xF) != from || _session.Random.Next(0x8000) % 2 != 1)
                        continue;

                    _session.TrapRulesUw2.ChangeTerrain(x, y, KeepWall, to, (tile.FloorHeight >> 4) + (short)raise, FreezeType, 0, 0, host.Traps);
                }
            }
        }

        // ------------------------------------------------- Hack 36: the castle's day (WORLDEV.C, CRITTIME.C)

        public const int CastleQuest = 109;

        public const int BritishJailedQuest = 112;

        public const int CastleClock = 1;

        public const int CastleClockEnd = 16;

        public const int FirstCastleWhoAmI = 0x81;

        public const int LastCastleWhoAmI = 0x8F;

        public const int SyriaWhoAmI = 0xA8;

        public const int BritishWhoAmI = 0x8E;

        public const int ToryWhoAmI = 0x8D;

        public const int NelsonWhoAmI = 0x8B;

        public const int PattersonWhoAmI = 0x8C;

        public const int MirandaWhoAmI = 0x88;

        public const int NystulWhoAmI = 0x82;

        /// <summary>game_clock / 0xE1000: the hour.</summary>
        public const int ClockPerHour = 0xE1000;

        private static readonly int[] s_ownX = { 0x2A, 0x24, 0x15, 0x25, 0x16, 0x19, 0x1B, 0x2C, 0x2B, 0x16, 0x15, 0x18, 0x1A, 0x19 };

        private static readonly int[] s_ownY = { 0x2B, 0x33, 0x2A, 0x23, 0x33, 0x2B, 0x24, 0x30, 0x31, 0x25, 0x22, 0x27, 0x30, 0x22 };

        /// <summary>The rectangles of places 1 to 4 (x1, y1, x2, y2).</summary>
        private static readonly int[,] s_places =
        {
            { 0, 0, 0, 0 },
            { 0x1B, 0x22, 0x23, 0x25 },
            { 0x1E, 0x27, 0x20, 0x2B },
            { 0x1D, 0x2D, 0x21, 0x33 },
            { 0x23, 0x2F, 0x2F, 0x34 }
        };

        /// <summary>move_folks_around (hack 36): while quest 109 is set and the castle plot below 16, the first castle person
        /// of each whoami 0x81-0x8F and Syria may go to their next place - but Lord British once jailed (quest 112), Lady
        /// Tory from plot 8, Nelson and Patterson from 11. Returns how many were sent.</summary>
        public int MoveFolksAround(IUWScheduleHost host)
        {
            UWPlayerRecordUw2 file = RecordOf(host);
            int plot = file.XClock(CastleClock);
            UWLevel? level = host.World != null ? host.World.Level : null;

            if (file.GetQuest(CastleQuest) == 0 || plot >= CastleClockEnd || level == null)
                return 0;

            int sent = 0;

            for (int who = FirstCastleWhoAmI; who <= LastCastleWhoAmI; who++)
            {
                if (who == BritishWhoAmI && file.GetQuest(BritishJailedQuest) != 0)
                    continue;

                if (who == ToryWhoAmI && plot >= 8)
                    continue;

                if ((who == NelsonWhoAmI || who == PattersonWhoAmI) && plot >= 11)
                    continue;

                UWNpc? npc = UWTrapRules.FindActiveByWhoAmI(level, who);

                if (npc != null && GoHangOut(npc, host))
                    sent++;
            }

            UWNpc? syria = UWTrapRules.FindActiveByWhoAmI(level, SyriaWhoAmI);

            if (syria != null && GoHangOut(syria, host))
                sent++;

            return sent;
        }

        /// <summary>maybe_go_hang_out: the place where_shall_we_hang_out picks becomes the home, goal 1; unseen at both ends
        /// the critter is there at once.</summary>
        private bool GoHangOut(UWNpc npc, IUWScheduleHost host)
        {
            WhereToHangOut(npc, RecordOf(host), out int x, out int y);

            SetHome(npc, x, y);
            npc.Goal = 1;

            if (!PlayerLooking((npc.RecordTileX << 3) + npc.FineX, (npc.RecordTileY << 3) + npc.FineY, host)
                && !PlayerLooking((x << 3) + 3, (y << 3) + 3, host))
                _session.ConversationRulesUw2.TeleportCritter(host.World, npc, x, y, IsFlier(npc, host.Properties));

            return true;
        }

        /// <summary>where_shall_we_hang_out (CRITTIME.C:646): the day in twelve two-hour stages; a random place of six, but at
        /// night and else one time in three the stage's own; Miranda, everyone before the castle plot starts, Lord British
        /// after quests[28] bit 3 and Nystul from plot 12 keep their own spot. Places: 0 the own spot by tables (whoami
        /// 0x81 reads 0x22 and 0 past the tables' start, Syria 0x2A, 0x24), 1-3 a random square of a rectangle (2 avoids
        /// 0x1F, 0x29), 4 and others stay where they are, 5 home.</summary>
        public void WhereToHangOut(UWNpc npc, UWPlayerRecordUw2 file, out int x, out int y)
        {
            int hour = (int)((uint)file.GameClock / ClockPerHour % 24);
            int stage = (((hour + 1) >> 1) + 11) % 12;
            int loc = _session.Random.Next(0x8000) % 6;

            if (_session.Random.Next(0x8000) % 3 == 0 || stage <= 2)
            {
                switch (stage)
                {
                    case 3: case 5: case 9: loc = 4; break;
                    case 0: case 1: case 2: case 11: loc = 0; break;
                    case 6: case 7: case 8: loc = 1; break;
                }
            }

            int plot = file.XClock(CastleClock);

            if (npc.WhoAmI == MirandaWhoAmI || plot == 0)
                loc = 0;
            else if (npc.WhoAmI == BritishWhoAmI && file.GetQuest(28 * 4 + 3) != 0)
                loc = 0;
            else if (npc.WhoAmI == NystulWhoAmI && plot >= 0xC)
                loc = 0;

            if (loc == 5)
            {
                x = npc.Quality & 0x3F;
                y = npc.Owner & 0x3F;

                return;
            }

            if (loc == 0)
            {
                if (npc.WhoAmI == SyriaWhoAmI)
                {
                    x = 0x2A;
                    y = 0x24;
                }
                else
                {
                    int at = npc.WhoAmI - NystulWhoAmI;

                    x = at >= 0 && at < s_ownX.Length ? s_ownX[at] : s_ownY[s_ownY.Length - 1];
                    y = at >= 0 && at < s_ownY.Length ? s_ownY[at] : 0;
                }

                return;
            }

            if (loc < 1 || loc > 3)
            {
                x = npc.RecordTileX;
                y = npc.RecordTileY;

                return;
            }

            int x1 = s_places[loc, 0];
            int y1 = s_places[loc, 1];
            int x2 = s_places[loc, 2];
            int y2 = s_places[loc, 3];

            x = x1 + (_session.Random.Next(0x8000) % (x2 - x1 + 1));
            y = y1 + (_session.Random.Next(0x8000) % (y2 - y1 + 1));

            if (loc == 2 && x == 0x1F && y == 0x29)
                x++;
        }
    }
}
