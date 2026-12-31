using System.Collections.Generic;
using System.Linq;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S LEVEL HACKS (UWLevelHacksUw2, UW2 plan G6 part 5): which levels do what on leaving and arriving,
    /// the Prison Tower's alarm on its goblins, Killorn's crash, the telekinesis wand found where the data has it, and the
    /// Tombs' genocide of the undead.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckUw2LevelHacks(CheckContext context)
        {
            Check.Group("UW2 level hacks: do_level_hacks, prison_alarm_check, Killorn's crash, remove_TK_wand, genocide(0xFF)");

            UWPlayerRecordUw2 file = UWPlayerRecordUw2.NewWithoutSave();
            string levels = string.Join(" ", new[] { 9, 10, 17, 1 }.Select(UWLevelHacksUw2.ChecksPrisonAlarm)) + " | "
                + string.Join(" ", new[] { 9, 10, 18 }.Select(UWLevelHacksUw2.FiresPrisonTriggers)) + " | "
                + string.Join(" ", new[] { 19, 43, 20, 35 }.Select(UWLevelHacksUw2.TakesTelekinesisWand)) + " | "
                + Session.LevelHacksUw2.KeepCrashes(17, file) + " " + Session.LevelHacksUw2.TombsCleansed(49, file);
            file.SetQuest(UWLevelHacksUw2.KeepFallsQuest, 1);
            file.SetQuest(UWLevelHacksUw2.LothDeadQuest, 1);
            levels += " " + Session.LevelHacksUw2.KeepCrashes(17, file) + " " + Session.LevelHacksUw2.KeepCrashes(18, file) + " "
                + Session.LevelHacksUw2.TombsCleansed(49, file) + " " + Session.LevelHacksUw2.TombsCleansed(56, file) + " " + Session.LevelHacksUw2.TombsCleansed(57, file);
            file.MarkKeepCrashed();

            Check.Str("which levels: the prison alarm (9, 10, 17, 1) | its level 2's triggers (9, 10, 18) | the wand (19, 43, 20, 35) | "
                + "the crash and the Tombs without, then with quests 50 and 7 (17, 18; 49, 56, 57); quest 54 and XC_CHANGED after the crash",
                levels + " | " + file.GetQuest(54) + " " + file.XClock(UWScheduleRulesUw2.ChangedClock),
                "True True False False | False True False | True True False False | False False True False True True False | 1 1");

            string data = context.Uw2DataPath;

            if (data == null)
            {
                Check.Pass("uw2 level hacks on data", "no second game here: skipped");

                return;
            }

            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);
            UWObjectClassProperties props = import.GameData.ObjectClassProperties;

            // The Prison Tower's level 2: no alarm while its goblins are not hostile; two hostile ones set quest 60 and move
            // XC_CHANGED twice; with quest 60 set nothing more.
            UWLevel prison = import.Session.World.Levels[9];
            List<UWNpc> goblins = Session.ScheduleRulesUw2.Select(prison, UWScheduleRulesUw2.ByRace | (UWLevelHacksUw2.GoblinRace << 8), props);
            UWPlayerRecordUw2 alarm = UWPlayerRecordUw2.NewWithoutSave();
            int calm = Session.LevelHacksUw2.PrisonAlarmCheck(prison, props, alarm);
            goblins.Take(2).ToList().ForEach(g => g.Attitude = 0);
            int hostile = Session.LevelHacksUw2.PrisonAlarmCheck(prison, props, alarm);
            string after = alarm.GetQuest(60) + " " + alarm.XClock(UWScheduleRulesUw2.ChangedClock);
            int again = Session.LevelHacksUw2.PrisonAlarmCheck(prison, props, alarm);

            Check.Str("prison_alarm_check on level 10: calm goblins | two hostile (quest 60, XC_CHANGED) | again with quest 60",
                calm + " | " + hostile + " " + after + " | " + again, "0 | 2 1 2 | 0");

            // The telekinesis wand where the data keeps it: a wand 0x9B with the door bit and spell 0x27.
            string wands = string.Join(",", Enumerable.Range(0, import.Session.World.Levels.Count)
                .Where(i => import.Session.World.Levels[i] != null)
                .SelectMany(i => import.Session.World.Levels[i].Masterlist.Where(o => Session.LevelHacksUw2.IsTelekinesisWand(o))
                    .Select(o => (i + 1) + "@" + o.TileX + "/" + o.TileY)));

            Check.Str("find_TK_wand_check over every level's data: the telekinesis wand and where it lies", wands, "43@31/29");

            // genocide(0xFF) in the Tombs: every active undead killed, none of the others.
            UWLevel tombs = import.Session.World.Levels[48];
            FakeWorld world = new FakeWorld(_context) { Level = tombs, Data = import };
            int killed = Session.LevelHacksUw2.Genocide(world, props, import.GameData.CommonObjectProperties, out int skulls);
            int undead = tombs.ActiveMobiles.Select(i => tombs.Masterlist[i]).Count(o => o != null && UWObjectIds.IsCreature(o.ID)
                && import.GameData.CommonObjectProperties.TryGet(o.ID, out UWCommonObjectProperties.Entry e) && UWDamageTypes.IsUndead(e.Resistances));
            int active = tombs.ActiveMobiles.Count(i => tombs.Masterlist[i] != null && UWObjectIds.IsCreature(tombs.Masterlist[i].ID));

            Check.Str("genocide(0xFF) on level 49: the kills are the undead among the active creatures, some live on",
                (killed == undead && killed > 0) + " " + (active > killed) + " skulls " + skulls, "True True skulls 0");
        }
    }
}
