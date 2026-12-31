using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The night once (UWSleepRules.Night) with each game's rows - what it
    /// asks of the scene in order (a seat that writes into the fake world's log), the second game's Void wake, the dream
    /// plant's night into the Void, Killorn's crash in the night, passing out's black in both games, and duration_check's
    /// two steps on the session (Killorn's countdown, the sleepbits).
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>A night's seat that writes each call into a log (the fake world's, to see the order across both).</summary>
        private sealed class RecordingSleepSeat : IUWSleepSeat
        {
            private readonly List<string> _log;

            public RecordingSleepSeat(List<string> log)
            {
                _log = log;
            }

            public void WakeFromVoid() => _log.Add("seat: wake from the Void");

            public void Log(string line) => _log.Add("seat: log " + (line.StartsWith("The night's ambush") ? "ambush" : line));

            public void RunSchedules() => _log.Add("seat: schedules");

            public void WakingMusic() => _log.Add("seat: music");

            public bool CanShowDreams => true;

            public void ShowDream(int cutscene) => _log.Add("seat: dream " + cutscene);
        }

        private void CheckNightFlow()
        {
            Check.Group("The night once (UWSleepRules.Night, IUWSleepSeat, the rows - cleanup plan 2 E10d)");

            bool buried = Session.Story.GaramonBuried;
            UWGameSession before = Session;

            Session.Story.GaramonBuried = true;

            try
            {
                CheckNightFlowUw1();
                CheckNightFlowUw2();
            }
            finally
            {
                Session.Story.GaramonBuried = buried;
                Session = before;
            }
        }

        /// <summary>The seat's calls and the lines the night showed (general strings, blacks, cutscenes, moves).</summary>
        private static string NightSteps(FakeWorld world)
        {
            List<string> steps = world.Log.FindAll(line => line.StartsWith("seat:") || line.StartsWith("request"));

            return string.Join(", ", steps);
        }

        private void CheckNightFlowUw1()
        {
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw1, 1);

            Session = session;

            FakeWorld world = NightWorld();

            world.SessionOf = session;
            Check.Str("night, UW1: a night in the bedroll asks the scene only for the ambush's line",
                Session.SleepRules.Night(NewSleeper(), 1, world, new RecordingSleepSeat(world.Log), false, true, false) + ": " + NightSteps(world),
                "True: seat: log ambush");

            world = NightWorld();
            world.SessionOf = session;
            Session.SleepRules.Night(NewSleeper(), 1, world, new RecordingSleepSeat(world.Log), true, false, false);
            Check.Str("night, UW1: passing out's black is a hard black two fades long",
                world.Shown.LastBlackSeconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), "0.60");
        }

        /// <summary>A plain thing for the pointer in the Void's exploit case.</summary>
        private const ushort HeldIntoVoidId = 0x10;

        private void CheckNightFlowUw2()
        {
            UWPlayerRecordUw2 NewFile() => UWPlayerRecordUw2.NewCharacter(new UWNewCharacter(Session.Rules)
            {
                Name = "Tester", CharacterClass = 5, Body = 3, Difficulty = 1, Strength = 25, Dexterity = 15, Intelligence = 14,
                Attack = 9, Defense = 7, Skills = new int[UWPlayerFile.SkillCount], MaxVitality = 35, MaxMana = 3
            });

            FakeWorld Night(UWPlayerRecordUw2 file, out UWGameSession session)
            {
                session = new UWGameSession(UWGameProfiles.Uw2, 1);
                session.PlayerState.Record.Replace(file);
                Session = session;

                FakeWorld world = NightWorld();

                world.SessionOf = session;

                return world;
            }

            // An ordinary night: the music, the record, the schedules; the rested line.
            FakeWorld world = Night(NewFile(), out UWGameSession nightSession);

            Session.SleepRules.Night(NewSleeper(), 2, world, new RecordingSleepSeat(world.Log), false, true, false);
            Check.Str("night, UW2: after the night the walking themes, the record, the day clock's schedules",
                NightSteps(world), "seat: log ambush, seat: music, seat: schedules");
            Check.Bool("night, UW2: the night's last line is there",
                world.Shown.Log.Exists(line => line == "general 19" || line == "general 20"), true);

            // The Void: a chosen sleep there wakes, no night.
            UWPlayerRecordUw2 inVoid = NewFile();

            inVoid.Record[UWPlayerRecordUw2.PitsByteOffset] |= UWPlayerRecordUw2.VoidBit;
            world = Night(inVoid, out nightSession);
            Check.Str("night, UW2: sleeping in the Void wakes the player instead (punt_void), no night",
                Session.SleepRules.Night(NewSleeper(), UWVoidRulesUw2.VoidLevel, world, new RecordingSleepSeat(world.Log), false, true, false)
                + ": " + NightSteps(world) + (world.Shown.Log.Contains("general " + 0x11) ? " (slept)" : ""),
                "False: seat: wake from the Void");

            // The dream plant's night: no rested line, "Your dreams are vivid...", the faded move to level 69.
            UWPlayerRecordUw2 plant = NewFile();

            plant.Void.SetSleepBits(2);
            world = Night(plant, out nightSession);
            Session.SleepRules.Night(NewSleeper(), 2, world, new RecordingSleepSeat(world.Log), false, true, false);
            Check.Str("night, UW2: the dream plant's night ends in the Void - the move asked for level 69",
                System.Text.RegularExpressions.Regex.Replace(NightSteps(world), @"(request 69|into the Ethereal Void at) \d+/\d+", "$1 x/y"),
                "seat: log ambush, seat: music, seat: schedules, seat: log [Session] The dream plant's night: into the Ethereal Void "
                + "at x/y., request 69 x/y");
            Check.Str("night, UW2: ... the sleeper's feet kept for waking (the bridge's fix)",
                world.Session.SleeperFeetZPos.ToString(), world.Player.FeetSpot.ZPos.ToString());
            world.Session.SleeperFeetZPos = -1;
            Check.Str("night, UW2: ... with \"Your dreams are vivid...\" and no rested line",
                world.Shown.Log.Contains("general " + (UWVoidRulesUw2.VividDreamString + 1)) + " "
                + world.Shown.Log.Exists(line => line == "general 19" || line == "general 20"), "True False");

            // THE THING HELD INTO THE VOID (UWVoidRulesUw2.DreamStowsCursorThingApplied): as the original
            // the pointer's thing comes along; with the exploit removed it goes into the pack, or with the pack full down at the
            // sleeper's feet, before the move.
            foreach (int full in new[] { -1, 0, 1 })
            {
                UWPlayerRecordUw2 held = NewFile();

                held.Void.SetSleepBits(2);
                world = Night(held, out nightSession);

                // The session's own rule set: the option sets the switch on it.
                Session.Rules.Deviations.DreamStowsCursorThing = full >= 0;

                UWInventoryModel inventory = new UWInventoryModel(() => null, () => null, Session);
                UWObject obj = new UWObject(HeldIntoVoidId);

                if (full == 1)
                    for (int slot = 0; slot < inventory.Backpack.Length; slot++)
                        inventory.Backpack[slot] = new UWObject(HeldIntoVoidId);

                inventory.PickUpToCursor(obj);
                nightSession.PlayerState.TakeInventory(inventory);
                Session.SleepRules.Night(NewSleeper(), 2, world, new RecordingSleepSeat(world.Log), false, true, false);

                string where = inventory.CursorItem == obj ? "on the pointer"
                    : System.Array.IndexOf(inventory.Backpack, obj) >= 0 ? "in the pack"
                    : world.Log.Contains("drop " + HeldIntoVoidId + " at the player's feet") ? "at the feet" : "lost";
                int stay = world.Log.FindIndex(line => line.Contains("stays behind with the sleeper"));
                int move = world.Log.FindIndex(line => line.StartsWith("request 69"));
                string caseLabel = full < 0 ? "as the original" : full == 0 ? "exploit removed" : "exploit removed, the pack full";
                string expected = full < 0 ? "on the pointer" : full == 0 ? "in the pack" : "at the feet";

                Check.Str("night, UW2: the dream plant's night with a thing held, " + caseLabel, where
                    + (full >= 0 ? (stay >= 0 && stay < move ? ", before the move" : ", not before the move") : ""),
                    expected + (full >= 0 ? ", before the move" : ""));
            }

            // Killorn Keep falling: the night crashes it right after the first hours, 0xFF to the player.
            UWPlayerRecordUw2 keep = NewFile();

            keep.SetQuest(UWLevelHacksUw2.KeepFallsQuest, 1);
            world = Night(keep, out nightSession);
            Session.SleepRules.Night(NewSleeper(), 2, world, new RecordingSleepSeat(world.Log), false, true, false);
            Check.Str("night, UW2: a night while Killorn Keep falls crashes it - quest 54, the schedules, 0xFF to the player",
                keep.GetQuest(UWLevelHacksUw2.KeepCrashedQuest) + " | "
                + System.Text.RegularExpressions.Regex.Replace(NightSteps(world), "seat: log ambush, ", "") + " | " + CountBlows(world, "player takes 255"),
                "1 | seat: schedules, seat: log [Session] Asleep while Killorn Keep falls: it crashes., seat: music, seat: schedules | 1");
            int crash = world.Log.IndexOf("seat: log [Session] Asleep while Killorn Keep falls: it crashes.");
            Check.Bool("night, UW2: ... right after the first hours: before the creatures' time passes and the night's rest",
                crash >= 0 && crash < world.Log.IndexOf("time passes"), true);

            // Passing out: only the fades.
            world = Night(NewFile(), out nightSession);
            Session.SleepRules.Night(NewSleeper(), 2, world, new RecordingSleepSeat(world.Log), true, false, false);
            Check.Str("night, UW2: passing out's black is the fades alone",
                world.Shown.LastBlackSeconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), "0.00");

            // duration_check's two steps on the session.
            UWPlayerRecordUw2 bits = NewFile();

            bits.Void.SetSleepBits(2);
            bits.Record[UWPlayerRecordUw2.PitsByteOffset] |= UWPlayerRecordUw2.VoidBit;
            nightSession = new UWGameSession(UWGameProfiles.Uw2, 1);
            nightSession.PlayerState.Record.Replace(bits);
            Check.Str("duration check, UW2: the sleepbits count down on the session's record, punt_void due at 0 in the Void",
                nightSession.StepSleepBits() + " " + nightSession.StepSleepBits() + " " + nightSession.StepSleepBits(), "False True False");
            Check.Str("duration check, UW2: Killorn's countdown on the session's record - none while the keep stands",
                nightSession.StepKillornCountdown(false).ToString(), "None");
        }
    }
}
