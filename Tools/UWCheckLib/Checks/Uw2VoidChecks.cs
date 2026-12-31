using System.Linq;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE ETHEREAL VOID AND KILLORN'S COUNTDOWN (UWVoidRulesUw2): the dream plant, the Void's
    /// dream and go_void's squares, the countdown of sleepbits, waking, the locks while asleep, the teleport out refused,
    /// and duration_check's countdown to the keep's crash.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckUw2Void(CheckContext context)
        {
            Check.Group("UW2 the Void: the dream plant, go_void, punt_void, the locks; Killorn's countdown");

            // The dream plant: sleepbits 2 to 5 by the roll; not in the Void.
            UWPlayerRecordUw2 file = UWPlayerRecordUw2.NewWithoutSave();
            file.Void.EatDreamPlant(7);
            string plant = file.Void.SleepBits + " " + file.Void.DreamIsVoid;
            UWPlayerRecordUw2 inVoid = UWPlayerRecordUw2.NewWithoutSave();
            inVoid.Void.SetInVoid(true);
            plant += " " + inVoid.Void.EatDreamPlant(7) + " " + inVoid.Void.SleepBits;

            Check.Str("the dream plant: sleepbits by roll 7, the dream is the Void | eaten in the Void: nothing", plant, "5 True False 0");

            // go_void: quest 48, sleepbits anew, in the Void, the place stored; squares by the rolls.
            file.Void.GoVoid(17, 40, 41, 0x80, 1, 5, 1, 1, out int x, out int y);
            string go = file.GetQuest(48) + " " + file.Void.SleepBits + " " + file.IsInVoid + " "
                + file.Void.DreamLevel + " " + file.Void.DreamX + "/" + file.Void.DreamY + " " + file.Void.DreamHeadingByte
                + " -> " + x + "/" + y;
            UWPlayerRecordUw2 other = UWPlayerRecordUw2.NewWithoutSave();
            other.Void.GoVoid(1, 0, 0, 0, 0, 2, 1, 0, out int x2, out int y2);
            other.Void.GoVoid(1, 0, 0, 0, 0, 3, 0, 1, out int x3, out int y3);

            Check.Str("go_void: quest 48, sleepbits, in the Void, the stored level, square and heading -> the square (roll 5: 32/28) | rolls 2 and 3 moved by one",
                go + " | " + x2 + "/" + y2 + " " + x3 + "/" + y3, "1 3 True 17 40/41 128 -> 32/28 | 39/32 14/41");

            // The locks while asleep in the Void, the teleport out refused (in the Void's world, to this level: not).
            string locks = file.Void.IsAsleepInVoid + " " + file.Void.TeleportRefused(17) + " "
                + file.Void.TeleportRefused(70) + " " + file.Void.TeleportRefused(0) + " " + file.Void.SleepWakes(69)
                + " " + file.Void.SleepWakes(17);

            Check.Str("asleep in the Void: the locks, a teleport to 17 refused, to 70 and to this level not; sleeping on 69 wakes, on 17 not",
                locks, "True True False False True False");

            // The countdown of sleepbits: 3 -> 2 -> 1 -> 0, waking at 0 in the Void; then out of it.
            string ticks = file.Void.TickSleep() + " " + file.Void.TickSleep() + " " + file.Void.TickSleep() + " "
                + file.Void.TickSleep();
            file.Void.Wake();

            Check.Str("duration_check: sleepbits 3 down, waking at 0 | punt_void: out of the Void, sleepbits 0, no lock",
                ticks + " | " + file.IsInVoid + " " + file.Void.SleepBits + " " + file.Void.IsAsleepInVoid,
                "False False True False | False 0 False");

            // Killorn's countdown: nothing without quest 50; with it a shake while the byte counts down (time frozen: shake
            // only); past 0 the crash - quest 54, XC_CHANGED, the byte 0xFF; then nothing.
            UWPlayerRecordUw2 keepFile = UWPlayerRecordUw2.NewWithoutSave();
            string keep = keepFile.Void.KillornCountdown(false).ToString();
            keepFile.SetQuest(UWLevelHacksUw2.KeepFallsQuest, 1);
            keepFile.SetQuest(UWVoidRulesUw2.CountdownQuest, 1);
            keep += " " + keepFile.Void.KillornCountdown(true) + " " + keepFile.GetQuest(UWVoidRulesUw2.CountdownQuest)
                + " " + keepFile.Void.KillornCountdown(false) + " " + keepFile.Void.KillornCountdown(false) + " "
                + keepFile.GetQuest(54) + " " + keepFile.XClock(UWScheduleRulesUw2.ChangedClock) + " "
                + keepFile.GetQuest(UWVoidRulesUw2.CountdownQuest) + " " + keepFile.Void.KillornCountdown(false);

            Check.Str("Killorn's countdown: without quest 50 | frozen (the byte stays 1), 1 -> 0, 0 -> crash; quest 54, XC_CHANGED, the byte; afterwards",
                keep, "None Shake 1 Shake Crash 1 1 255 None");

            CheckUw2KeepCrash(context);
            CheckUw2TravelRequest(context);
        }

        /// <summary>do_teleport's rows of the second game in the one request (UWTravelVariantUw2): asleep in the Void no
        /// teleport leads out of its world, and nothing is recorded; out of the jail's cell a teleport is an escape, also when
        /// the level then has no room.</summary>
        private void CheckUw2TravelRequest(CheckContext context)
        {
            string data = context.Uw2DataPath;

            if (data == null)
                return;

            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);

            import.Session.Start.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });

            UWGameSession session = import.Session;
            UWPlayerRecordUw2 file = session.PlayerState.Record.FileUw2;
            FakeTravelSeat seat = new FakeTravelSeat();

            session.World.CurrentLevel = import.Session.World.Levels[UWVoidRulesUw2.VoidLevel - 1];
            file.Void.GoVoid(17, 40, 41, 0x80, 1, 5, 1, 1, out int _, out int _);

            string voidResult = session.Travel.Request(UWTravelTarget.Faded(17, 40, 41), seat) + " " + session.Travel.HasPending + " "
                + session.Travel.Count + " | " + session.Travel.Request(UWTravelTarget.Faded(0, 30, 30), seat) + " "
                + session.Travel.Pending.Level + " " + session.Travel.Count;

            Check.Str("the request asleep in the Void: to level 17 refused, nothing waits, not counted | on this level taken",
                voidResult, "False False 0 | True " + UWVoidRulesUw2.VoidLevel + " 1");

            file.Void.Wake();
            session.Travel.DropPending();
            session.World.CurrentLevel = import.Session.World.Levels[UWDeathRulesUw2.JailLevel - 1];
            file.SetQuest(UWDeathRulesUw2.JailedQuest, 1);
            seat.HasRoom = false;

            string jail = session.Travel.Request(UWTravelTarget.Faded(0, UWDeathRulesUw2.JailTileX, UWDeathRulesUw2.JailTileY), seat) + " "
                + file.GetQuest(UWDeathRulesUw2.JailedQuest) + file.GetQuest(UWDeathRulesUw2.EscapedQuest) + " | "
                + session.Travel.Request(UWTravelTarget.Faded(0, 10, 10), seat) + " "
                + file.GetQuest(UWDeathRulesUw2.JailedQuest) + file.GetQuest(UWDeathRulesUw2.EscapedQuest);

            Check.Str("the request in jail: into the cell no escape (jailed 1, escaped 0) | elsewhere an escape, though the level has no room",
                jail, "False 10 | False 01");
        }

        /// <summary>The keep's crash on its level 1 (17) with the shipped SCD.ARK: quest 54 and XC_CHANGED make block 15's
        /// rows for level 17 kill its creatures (in the original level 17 stands empty afterwards).</summary>
        private void CheckUw2KeepCrash(CheckContext context)
        {
            string data = context.Uw2DataPath;

            if (data == null)
                return;

            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);
            string scd = System.IO.Path.Combine(import.GameData.DataPath, UWSaveCodec.ScheduleFileName);
            UWScheduleBookUw2 book = UWScheduleBookUw2.Read(UWArk.Read(scd, UWArk.LayoutEnum.Uw2));
            FakeTrapHost traps = new FakeTrapHost(_context, import, 16);
            FakeScheduleHost host = new FakeScheduleHost { World = traps.Fake, Traps = traps, Properties = import.GameData.ObjectClassProperties, LevelNumber = 17 };

            Session.ScheduleRulesUw2.SetAllClocks(book, host);
            int before = traps.Fake.Log.Count(l => l.StartsWith("kill"));
            host.Record.MarkKeepCrashed();
            int error = Session.ScheduleRulesUw2.SetAllClocks(book, host);
            int kills = traps.Fake.Log.Count(l => l.StartsWith("kill"));

            Check.Str("the keep's crash on level 17: kills before | the pass's answer, kills after (block 15's rows on quest 54)",
                before + " | " + error + " " + (kills > 0), "0 | 0 True");
        }
    }
}
