using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Cleanup plan 2 phase E2 step E10d (2026-12-12): the night once (UWSleepRules.Night) with each game's rows - what it
    /// asks of the scene in order (a seat that writes into the fake world's log), the second game's Void wake, the dream
    /// plant's night into the Void, Killorn's crash in the night, passing out's black in both games, and duration_check's
    /// two steps on the session (Killorn's countdown, the sleepbits).
    /// </summary>
    public static partial class SelfChecks
    {
        /// <summary>A night's seat that writes each call into a log (the fake world's, to see the order across both).</summary>
        private sealed class RecordingSleepSeat : IUWSleepSeat
        {
            private readonly List<string> mOLog;

            public RecordingSleepSeat(List<string> pOLog)
            {
                mOLog = pOLog;
            }

            public void WakeFromVoid() => mOLog.Add("seat: wake from the Void");

            public void Log(string psLine) => mOLog.Add("seat: log " + (psLine.StartsWith("The night's ambush") ? "ambush" : psLine));

            public void RunSchedules() => mOLog.Add("seat: schedules");

            public void WakingMusic() => mOLog.Add("seat: music");

            public void WriteRecord() => mOLog.Add("seat: record");

            public bool CanShowDreams => true;

            public void ShowDream(int piCutscene) => mOLog.Add("seat: dream " + piCutscene);
        }

        private static void fCheckNightFlow()
        {
            Check.Group("The night once (UWSleepRules.Night, IUWSleepSeat, the rows - cleanup plan 2 E10d)");

            bool lbBuried = UWGameFlags.GaramonBuried;
            UWGameSession lOBefore = UWGameSession.Current;

            UWGameFlags.GaramonBuried = true;

            try
            {
                fCheckNightFlowUw1();
                fCheckNightFlowUw2();
            }
            finally
            {
                UWGameFlags.GaramonBuried = lbBuried;
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>The seat's calls and the lines the night showed (general strings, blacks, cutscenes, moves).</summary>
        private static string fNightSteps(FakeWorld pOWorld)
        {
            List<string> lOSteps = pOWorld.Log.FindAll(psLine => psLine.StartsWith("seat:") || psLine.StartsWith("request"));

            return string.Join(", ", lOSteps);
        }

        private static void fCheckNightFlowUw1()
        {
            UWGameSession lOSession = new UWGameSession(UWGameProfiles.Uw1, 1);

            UWGameSession.MakeCurrent(lOSession);

            FakeWorld lOWorld = fNightWorld();

            lOWorld.SessionOf = lOSession;
            Check.Str("night, UW1: a night in the bedroll asks the scene only for the ambush's line",
                UWSleepRules.Night(fNewSleeper(), 1, lOWorld, new RecordingSleepSeat(lOWorld.Log), false, true, false) + ": " + fNightSteps(lOWorld),
                "True: seat: log ambush");

            lOWorld = fNightWorld();
            lOWorld.SessionOf = lOSession;
            UWSleepRules.Night(fNewSleeper(), 1, lOWorld, new RecordingSleepSeat(lOWorld.Log), true, false, false);
            Check.Str("night, UW1: passing out's black is a hard black two fades long",
                lOWorld.Shown.LastBlackSeconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), "0.60");
        }

        /// <summary>A plain thing for the pointer in the Void's exploit case.</summary>
        private const ushort HeldIntoVoidId = 0x10;

        private static void fCheckNightFlowUw2()
        {
            UWPlayerFile NewFile() => UWPlayerRecordUw2.NewCharacter(new UWPlayerData.NewCharacter
            {
                Name = "Tester", CharacterClass = 5, Body = 3, Difficulty = 1, Strength = 25, Dexterity = 15, Intelligence = 14,
                Attack = 9, Defense = 7, Skills = new int[UWPlayerData.SkillCount], MaxVitality = 35, MaxMana = 3
            });

            FakeWorld Night(UWPlayerFile pOFile, out UWGameSession pOSession)
            {
                pOSession = new UWGameSession(UWGameProfiles.Uw2, 1);
                pOSession.PlayerState.Record.Replace(pOFile);
                UWGameSession.MakeCurrent(pOSession);

                FakeWorld lOWorld = fNightWorld();

                lOWorld.SessionOf = pOSession;

                return lOWorld;
            }

            // An ordinary night: the music, the record, the schedules; the rested line.
            FakeWorld lOWorld = Night(NewFile(), out UWGameSession lOSession);

            UWSleepRules.Night(fNewSleeper(), 2, lOWorld, new RecordingSleepSeat(lOWorld.Log), false, true, false);
            Check.Str("night, UW2: after the night the walking themes, the record, the day clock's schedules",
                fNightSteps(lOWorld), "seat: log ambush, seat: music, seat: record, seat: schedules");
            Check.Bool("night, UW2: the night's last line is there",
                lOWorld.Shown.Log.Exists(psLine => psLine == "general 19" || psLine == "general 20"), true);

            // The Void: a chosen sleep there wakes, no night.
            UWPlayerFile lOInVoid = NewFile();

            lOInVoid.Record[UWPlayerRecordUw2.PitsByteOffset] |= UWPlayerRecordUw2.VoidBit;
            lOWorld = Night(lOInVoid, out lOSession);
            Check.Str("night, UW2: sleeping in the Void wakes the player instead (punt_void), no night",
                UWSleepRules.Night(fNewSleeper(), UWVoidRulesUw2.VoidLevel, lOWorld, new RecordingSleepSeat(lOWorld.Log), false, true, false)
                + ": " + fNightSteps(lOWorld) + (lOWorld.Shown.Log.Contains("general " + 0x11) ? " (slept)" : ""),
                "False: seat: wake from the Void");

            // The dream plant's night: no rested line, "Your dreams are vivid...", the faded move to level 69.
            UWPlayerFile lOPlant = NewFile();

            UWVoidRulesUw2.SetSleepBits(lOPlant, 2);
            lOWorld = Night(lOPlant, out lOSession);
            UWSleepRules.Night(fNewSleeper(), 2, lOWorld, new RecordingSleepSeat(lOWorld.Log), false, true, false);
            Check.Str("night, UW2: the dream plant's night ends in the Void - the move asked for level 69",
                System.Text.RegularExpressions.Regex.Replace(fNightSteps(lOWorld), @"(request 69|into the Ethereal Void at) \d+/\d+", "$1 x/y"),
                "seat: log ambush, seat: music, seat: record, seat: schedules, seat: log [Session] The dream plant's night: into the Ethereal Void "
                + "at x/y., request 69 x/y");
            Check.Str("night, UW2: ... the sleeper's feet kept for waking (the bridge's fix)",
                lOWorld.Session.SleeperFeetZPos.ToString(), lOWorld.Player.FeetSpot.ZPos.ToString());
            lOWorld.Session.SleeperFeetZPos = -1;
            Check.Str("night, UW2: ... with \"Your dreams are vivid...\" and no rested line",
                lOWorld.Shown.Log.Contains("general " + (UWVoidRulesUw2.VividDreamString + 1)) + " "
                + lOWorld.Shown.Log.Exists(psLine => psLine == "general 19" || psLine == "general 20"), "True False");

            // THE THING HELD INTO THE VOID (UWVoidRulesUw2.DreamStowsCursorThingApplied, per user 2026-12-18): as the original
            // the pointer's thing comes along; with the exploit removed it goes into the pack, or with the pack full down at the
            // sleeper's feet, before the move.
            foreach (int liFull in new[] { -1, 0, 1 })
            {
                UWPlayerFile lOHeld = NewFile();

                UWVoidRulesUw2.SetSleepBits(lOHeld, 2);
                lOWorld = Night(lOHeld, out lOSession);

                // The session's own rule set: the option sets the switch on it.
                UWRules.Current.Deviations.DreamStowsCursorThing = liFull >= 0;

                UWInventoryModel lOInventory = new UWInventoryModel(() => null, () => null);
                UWObject lOThing = new UWObject(HeldIntoVoidId);

                if (liFull == 1)
                    for (int liSlot = 0; liSlot < lOInventory.Backpack.Length; liSlot++)
                        lOInventory.Backpack[liSlot] = new UWObject(HeldIntoVoidId);

                lOInventory.PickUpToCursor(lOThing);
                lOSession.PlayerState.TakeInventory(lOInventory);
                UWSleepRules.Night(fNewSleeper(), 2, lOWorld, new RecordingSleepSeat(lOWorld.Log), false, true, false);

                string lsWhere = lOInventory.CursorItem == lOThing ? "on the pointer"
                    : System.Array.IndexOf(lOInventory.Backpack, lOThing) >= 0 ? "in the pack"
                    : lOWorld.Log.Contains("drop " + HeldIntoVoidId + " at the player's feet") ? "at the feet" : "lost";
                int liStay = lOWorld.Log.FindIndex(psLine => psLine.Contains("stays behind with the sleeper"));
                int liMove = lOWorld.Log.FindIndex(psLine => psLine.StartsWith("request 69"));
                string lsCase = liFull < 0 ? "as the original" : liFull == 0 ? "exploit removed" : "exploit removed, the pack full";
                string lsExpected = liFull < 0 ? "on the pointer" : liFull == 0 ? "in the pack" : "at the feet";

                Check.Str("night, UW2: the dream plant's night with a thing held, " + lsCase, lsWhere
                    + (liFull >= 0 ? (liStay >= 0 && liStay < liMove ? ", before the move" : ", not before the move") : ""),
                    lsExpected + (liFull >= 0 ? ", before the move" : ""));
            }

            // Killorn Keep falling: the night crashes it right after the first hours (E10f D54), 0xFF to the player.
            UWPlayerFile lOKeep = NewFile();

            UWPlayerRecordUw2.SetQuest(lOKeep, UWLevelHacksUw2.KeepFallsQuest, 1);
            lOWorld = Night(lOKeep, out lOSession);
            UWSleepRules.Night(fNewSleeper(), 2, lOWorld, new RecordingSleepSeat(lOWorld.Log), false, true, false);
            Check.Str("night, UW2: a night while Killorn Keep falls crashes it - quest 54, the schedules, 0xFF to the player",
                UWPlayerRecordUw2.GetQuest(lOKeep, UWLevelHacksUw2.KeepCrashedQuest) + " | "
                + System.Text.RegularExpressions.Regex.Replace(fNightSteps(lOWorld), "seat: log ambush, ", "") + " | " + fCountBlows(lOWorld, "player takes 255"),
                "1 | seat: schedules, seat: log [Session] Asleep while Killorn Keep falls: it crashes., seat: music, seat: record, seat: schedules | 1");
            int liCrash = lOWorld.Log.IndexOf("seat: log [Session] Asleep while Killorn Keep falls: it crashes.");
            Check.Bool("night, UW2: ... right after the first hours: before the creatures' time passes and the night's rest",
                liCrash >= 0 && liCrash < lOWorld.Log.IndexOf("time passes"), true);

            // Passing out: only the fades.
            lOWorld = Night(NewFile(), out lOSession);
            UWSleepRules.Night(fNewSleeper(), 2, lOWorld, new RecordingSleepSeat(lOWorld.Log), true, false, false);
            Check.Str("night, UW2: passing out's black is the fades alone",
                lOWorld.Shown.LastBlackSeconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), "0.00");

            // duration_check's two steps on the session.
            UWPlayerFile lOBits = NewFile();

            UWVoidRulesUw2.SetSleepBits(lOBits, 2);
            lOBits.Record[UWPlayerRecordUw2.PitsByteOffset] |= UWPlayerRecordUw2.VoidBit;
            lOSession = new UWGameSession(UWGameProfiles.Uw2, 1);
            lOSession.PlayerState.Record.Replace(lOBits);
            Check.Str("duration check, UW2: the sleepbits count down on the session's record, punt_void due at 0 in the Void",
                lOSession.StepSleepBits() + " " + lOSession.StepSleepBits() + " " + lOSession.StepSleepBits(), "False True False");
            Check.Str("duration check, UW2: Killorn's countdown on the session's record - none while the keep stands",
                lOSession.StepKillornCountdown(false).ToString(), "None");
        }
    }
}
