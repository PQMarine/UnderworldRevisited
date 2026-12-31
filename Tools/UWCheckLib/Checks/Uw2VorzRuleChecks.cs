using System.Collections.Generic;
using System.IO;
using System.Linq;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE VORZ OF TALORUS TURN HOSTILE. The shipped SCD.ARK, block 0 (the time of day, 72 steps) rows 14-17, 26-29 and
        /// 38-41 for world 4 (0xFA) at times 0, 24 and 48: a test of quest 35 (the Futurian's warning, conversation 157) passing
        /// when it is set, inside it a test of quest 59 (the pick-up trigger in the Delgnigzator, level 34 31/20) passing while
        /// it is clear, and behind it the scheduled triggers of 5/25 (the Vorz made) and every Vorz (race 0x1A) to attitude 0.
        /// </summary>
        private void CheckUw2VorzRule(CheckContext context)
        {
            Check.Group("The Vorz of Talorus turn hostile (UW2)");

            string data = context.Uw2DataPath;

            if (data == null)
            {
                Check.Pass("vorz rule", "no second game here: skipped");

                return;
            }

            UWGameSession before = Session;

            try
            {
                foreach (int caseNumber in new[] { 0, 1, 2 })
                {
                    DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);

                    Session = import.Session;

                    string scd = Path.Combine(data, UWSaveCodec.ScheduleFileName);
                    UWScheduleBookUw2 book = UWScheduleBookUw2.Read(UWArk.Read(scd, UWArk.LayoutEnum.Uw2));
                    FakeTrapHost traps = new FakeTrapHost(_context, import, 32);
                    FakeScheduleHost host = new FakeScheduleHost
                    {
                        LevelNumber = 33, World = traps.Fake, Traps = traps, Properties = import.GameData.ObjectClassProperties
                    };
                    UWLevel level = import.Session.World.Levels[32];
                    List<UWNpc> vorz = Session.ScheduleRulesUw2.Select(level, UWScheduleRulesUw2.ByRace | (0x1A << 8), import.GameData.ObjectClassProperties);

                    // The day at step 10: past the rows of time 0 without the warning.
                    host.Record.SetXClock(UWScheduleRulesUw2.DayBlock, 10);
                    Session.ScheduleRulesUw2.SetAllClocks(book, host);

                    string start = string.Join(",", vorz.Select(v => v.Attitude).Distinct().OrderBy(a => a));
                    int logStart = traps.Fake.Log.Count;

                    // Case 0: the warning heard, the Delgnigzator not taken. Case 1: both. Case 2: neither.
                    if (caseNumber != 2)
                        host.Record.SetQuest(35, 1);

                    if (caseNumber == 1)
                        host.Record.SetQuest(59, 1);

                    // The day on to step 30, past the row of time 24.
                    host.Record.SetXClock(UWScheduleRulesUw2.DayBlock, 30);
                    Session.ScheduleRulesUw2.SetAllClocks(book, host);

                    string after = string.Join(",", vorz.Select(v => v.Attitude).Distinct().OrderBy(a => a));
                    int logged = traps.Fake.Log.Count - logStart;
                    string what = vorz.Count + " vorz, attitudes " + start + " -> " + after + ", " + logged + " world events";

                    if (caseNumber == 0)
                        Check.Bool("vorz rule: the warning heard, the Delgnigzator not taken: at the next third of the day every Vorz hostile ("
                            + what + ")", vorz.Count > 0 && start != "0" && after == "0" && logged > 0, true);
                    else
                        Check.Bool("vorz rule: " + (caseNumber == 1 ? "the Delgnigzator taken as well" : "no warning") + ": the Vorz stay as they were ("
                            + what + ")", vorz.Count > 0 && after == start && logged == 0, true);
                }
            }
            finally
            {
                Session = before;
            }
        }
    }
}
