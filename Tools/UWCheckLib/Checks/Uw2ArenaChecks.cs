using System.Collections.Generic;
using System.Linq;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PITS OF CARNAGE (UWArenaRulesUw2, UW2 plan G6 part 4): in_arena and mpos, do_teleport's running test, babl_hack
    /// 2's layout of the fighters and Jospur's debt, place_pitfighter's rolls and record, arena_player_runs,
    /// arena_opponent_runs and death_check's pit part, on the castle level's creatures as stand-ins.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckUw2Arena(CheckContext context)
        {
            Check.Group("UW2 arena: in_arena, running away, the fight's set-up, the fighters, the pit record");

            // in_arena: the centre, a near corner, an axis, the far corners of quarters 0 and 2, quarter 1's edge.
            string inArena = string.Join(" ", new[] { (31, 31), (34, 34), (34, 31), (46, 46), (47, 47), (15, 15), (17, 17), (47, 27) }
                .Select(p => UWArenaRulesUw2.InArena(p.Item1, p.Item2)));

            Check.Str("in_arena: centre, 3/3 off, on an axis, 15/15 and 16/16 off (quarter 0), -16 and -14 (quarter 2), +16/-4 (quarter 1)",
                inArena, "False True False True False False True True");

            // do_teleport's test: the same quarter, another quarter, another level, out of the arena, not in the pits.
            UWPlayerRecordUw2 file = UWPlayerRecordUw2.NewWithoutSave();
            string notInPits = Session.ArenaRulesUw2.TeleportRuns(file, 2, 1, 31, 31, 34, 34).ToString();
            file.Record[UWPlayerRecordUw2.PitsByteOffset] |= UWPlayerRecordUw2.PitsBit;
            string runs = Session.ArenaRulesUw2.TeleportRuns(file, 1, 1, 36, 36, 34, 34) + " " + Session.ArenaRulesUw2.TeleportRuns(file, 1, 1, 24, 36, 34, 34) + " "
                + Session.ArenaRulesUw2.TeleportRuns(file, 2, 1, 36, 36, 34, 34) + " " + Session.ArenaRulesUw2.TeleportRuns(file, 1, 1, 31, 31, 34, 34);

            Check.Str("teleport in the pits: same quarter, another quarter, another level, out of the arena; not in the pits", runs + " | " + notInPits,
                "False True True True | False");

            // babl_hack 2: three towards corner 0; five towards corner 2 with the second place failing.
            UWPlayerRecordUw2 fight = UWPlayerRecordUw2.NewWithoutSave();
            List<string> placed = new List<string>();
            int next = 10;
            Session.ArenaRulesUw2.InArenaOnArrival = false;
            int threePlaced = Session.ArenaRulesUw2.SetUpFight(fight, 1, 0, 3, (p, x, y) => { placed.Add(x + "/" + y); return next++; });
            string three = threePlaced + " " + string.Join(",", placed) + " | " + string.Join(",", Enumerable.Range(0, 6).Select(i => fight.PitFighter(i)))
                + " debt " + fight.GetQuest(UWArenaRulesUw2.JospurDebtQuest) + " " + Session.ArenaRulesUw2.InArenaOnArrival;

            Check.Str("babl_hack 2 (power 1, corner 0, three): placed, the spots, pit_fighters 0-4, the debt, in the arena on arrival",
                three, "3 35/35,35/36,36/35 | 12,11,10,0,0,0 debt 12 True");

            UWPlayerRecordUw2 fiveFile = UWPlayerRecordUw2.NewWithoutSave();
            List<string> fiveSpots = new List<string>();
            int call = 0;
            int fivePlaced = Session.ArenaRulesUw2.SetUpFight(fiveFile, 2, 2, 5, (p, x, y) => { fiveSpots.Add(p + "@" + x + "/" + y); call++; return call == 2 ? 0 : 20 + call; });
            string five = fivePlaced + " " + string.Join(",", fiveSpots) + " | " + string.Join(",", Enumerable.Range(0, 6).Select(i => fiveFile.Record[UWPlayerRecordUw2.PitFightersOffset + i]))
                + " debt " + fiveFile.GetQuest(UWArenaRulesUw2.JospurDebtQuest);

            Check.Str("babl_hack 2 (power 2, corner 2, five, the second place failing): the strong one first, the triangle, the sixth byte, debt for four",
                five, "4 99@25/27,2@27/27,2@27/26,2@26/27,2@27/25 | 25,24,23,0,0,21 debt 20");

            Session.ArenaRulesUw2.InArenaOnArrival = false;

            // place_pitfighter's rolls from scripted rand()s.
            string Roll(int power, params int[] rolls)
            {
                int at = 0;
                int item = UWArenaRulesUw2.RollFighter(power, () => rolls[at++], out bool strong);

                return "0x" + item.ToString("X") + " " + strong;
            }

            Check.Str("place_pitfighter's kind: 0x79 strong turned 0x7B, a 0x77 not strong, 0x78 strong, a great troll",
                Roll(1, 1, 1, 0, 1) + " | " + Roll(1, 0, 2, 2) + " | " + Roll(0x63, 1, 0, 0, 4) + " | " + Roll(0x63, 1, 1, 0, 0),
                "0x7B False | 0x77 False | 0x78 True | 0x5C False");

            string data = context.Uw2DataPath;

            if (data == null)
            {
                Check.Pass("uw2 arena on data", "no second game here: skipped");

                return;
            }

            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);
            UWLevel level = import.Session.World.Levels[0];
            List<UWNpc> active = level.ActiveMobiles.Select(i => level.Masterlist[i] as UWNpc).Where(n => n != null && UWObjectIds.IsCreature(n.ID)).Take(3).ToList();
            int[] indexes = active.Select(n => level.Masterlist.IndexOf(n)).ToArray();

            // The pit fighter's record.
            UWNpc fighter = active[2];
            Session.ArenaRulesUw2.MakePitFighter(fighter, 40, 41, true);

            Check.Str("place_pitfighter's record: whoami, home, strong, temporary, attitude, goal/target, loner",
                fighter.WhoAmI + " " + fighter.HomeX + "/" + fighter.HomeY + " " + fighter.IsStrong + " " + fighter.IsTemporary + " "
                + fighter.Attitude + " " + fighter.Goal + "/" + fighter.GTarg + " " + fighter.AttitudeLocked,
                "102 40/41 True True 0 5/1 True");

            // arena_player_runs: places 1 and 2 listed; the first stands down and talks, the other leaves the list.
            UWPlayerRecordUw2 runFile = UWPlayerRecordUw2.NewWithoutSave();
            runFile.Record[UWPlayerRecordUw2.PitsByteOffset] |= UWPlayerRecordUw2.PitsBit;
            runFile.Record[UWPlayerRecordUw2.PitFightersOffset + 1] = (byte)indexes[0];
            runFile.Record[UWPlayerRecordUw2.PitFightersOffset + 2] = (byte)indexes[1];
            runFile.SetQuest(UWArenaRulesUw2.PitRecordQuest, 3);
            runFile.SetQuest(UWArenaRulesUw2.JospurDebtQuest, 12);
            List<UWNpc> talked = new List<UWNpc>();
            Session.ArenaRulesUw2.RunningAway = false;
            Session.ArenaRulesUw2.PlayerRuns(runFile, level, n => talked.Add(n));
            string run = (talked.Count == 1 && talked[0] == active[0]) + " " + string.Join(",", active.Take(2).Select(n => n.Attitude + "/" + n.Goal))
                + " | " + string.Join(",", Enumerable.Range(0, 5).Select(i => runFile.PitFighter(i))) + " " + runFile.IsInPits + " "
                + runFile.GetQuest(UWArenaRulesUw2.PitRecordQuest) + " " + runFile.GetQuest(UWArenaRulesUw2.JospurDebtQuest)
                + " | " + Session.ArenaRulesUw2.TakeRunningAway() + Session.ArenaRulesUw2.TakeRunningAway();

            Check.Str("the player runs: the first fighter talks, both stand down (1/1) | the list, in the pits, record, debt | babl_hack 1 twice",
                run, "True 1/1,1/1 | 0,0,0,0,0 False 0 0 | 10");

            // arena_opponent_runs and death_check's pit part.
            UWPlayerRecordUw2 win = UWPlayerRecordUw2.NewWithoutSave();
            win.Record[UWPlayerRecordUw2.PitsByteOffset] |= UWPlayerRecordUw2.PitsBit;
            win.Record[UWPlayerRecordUw2.PitFightersOffset + 0] = (byte)indexes[0];
            win.Record[UWPlayerRecordUw2.PitFightersOffset + 1] = (byte)indexes[1];
            win.Record[UWPlayerRecordUw2.PitFightersOffset + 2] = (byte)indexes[2];
            win.SetQuest(UWArenaRulesUw2.PitRecordQuest, 2);
            Session.ArenaRulesUw2.OpponentRuns(win, active[0], indexes[0]);
            string opponent = win.GetQuest(UWArenaRulesUw2.PitRecordQuest) + " " + win.XClock(UWArenaRulesUw2.PitKillsClock) + " "
                + active[0].Goal + " " + win.PitFighter(0);

            FakeTrapHost traps = new FakeTrapHost(_context, import, 0);
            FakeScheduleHost host = new FakeScheduleHost { World = traps.Fake, Traps = traps, Properties = import.GameData.ObjectClassProperties, LevelNumber = 1, Record = win };
            UWNpc dying = active[1];
            int whoAmI = dying.WhoAmI;
            dying.WhoAmI = 0;
            Session.SpecialDeathsUw2.Check(new UWCreatureRef(dying, dying, new UWTilePos(0, 0), false, indexes[1]), 1, host, out System.Action none);
            dying.WhoAmI = (byte)whoAmI;
            string death = win.GetQuest(UWArenaRulesUw2.PitRecordQuest) + " " + win.GetQuest(24) + " "
                + win.PitFighter(1) + " " + win.IsInPits + " " + win.XClock(UWArenaRulesUw2.PitKillsClock);

            Check.Str("an opponent runs (record 2 -> 3, best 3, goal 6, off the list) | one dies in the fight (record 4, quest 24, off the list, one still listed: in the pits, best 4)",
                opponent + " | " + death, "3 3 6 0 | 4 1 0 True 4");
        }
    }
}
