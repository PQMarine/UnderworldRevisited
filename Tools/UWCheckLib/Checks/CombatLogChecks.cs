using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE COMBAT LOG (Todo 11.11, step L1, 2026-12-08): a scripted fight in the core on level 1's first walking creature
    /// - the player's blows through UWAttackResolution and UWBlowRouting into the creature's intake until it dies, the
    /// creature's blows on the player through the damage pipeline, a missile, lava - with a fixed seed, its lines pinned
    /// (Pins/combat-log.txt). Then: off records nothing and draws the same numbers; one blow is one line; the files
    /// (a save's COMBAT.GZ with its header, the working file in gzip members) read back to the same lines; the English
    /// names survive a translation pack. Needs the installation (the creature table, level 1, the strings).
    /// </summary>
    public static partial class SelfChecks
    {
        /// <summary>The bodies of the scripted fight: the creature's UWBody and the player's vitals, nothing else.</summary>
        private sealed class CombatLogBodies : IUWBlowBodies
        {
            public UWCreatureActor Actor;

            public UWPlayerVitals Vitals;

            public bool CreatureTakesBlows(UWDamageTarget pOTarget) => Actor != null && Actor.Body != null && Actor.Body.TakesBlows;

            public void DamageBody(UWDamageTarget pOTarget, int piDamage, int piDamageType, int piAttacker)
            {
                if (Actor != null && Actor.Body != null)
                    Actor.Body.ApplyDamage(piDamage, piDamageType, piAttacker);
            }

            public void DamagePlayer(UWDamageRequest pORequest) => UWDamagePipeline.Apply(Vitals, pORequest);

            public void PlayerStruckBy(int piAttacker)
            {
            }

            public void StrikeThingInFlight(int piFlightIndex, int piDamage, int piDamageType)
            {
            }
        }

        private static void fCheckCombatLog(CheckContext pOContext)
        {
            Check.Group("Combat log (Todo 11.11, steps L1 and L2)");

            DataImport lOData = pOContext.Data;

            if (lOData == null || lOData.Levels == null || lOData.Levels.Count == 0 || lOData.ObjectClassProperties == null)
            {
                fFail("combat log", "no data");

                return;
            }

            UWLevel lOLevel = lOData.Levels[0];
            UWNpc lOFoe = null;
            UWObjectClassProperties.Critter lORow = default;

            for (int liIndex = 2; liIndex < lOLevel.Masterlist.Count && lOFoe == null; liIndex++)
                if (lOLevel.Masterlist[liIndex] is UWNpc lONpc && UWObjectIds.IsCreature(lONpc.ID) && lONpc.HitPoints > 0
                    && lONpc.NPCwhoami == 0 && lOData.ObjectClassProperties.TryGetCritter(lONpc.ID, out lORow) && lORow.Attacks != null)
                    lOFoe = lONpc;

            if (lOFoe == null)
            {
                fFail("combat log", "level 1 has no nameless creature");

                return;
            }

            UWGameSession lOOldSession = UWGameSession.Current;
            UWProgramRun lOOldRun = UWProgramRun.Current;

            try
            {
                UWProgramRun.Current = new UWProgramRun();
                UWGameSession.MakeCurrent(new UWGameSession(lOData.GameData, 1102));
                fCheckCombatLogFight(pOContext, lOData, lOLevel, lOFoe, lORow);
                fCheckCombatLogFiles(pOContext);
                fCheckCombatLogSessions(lOData);
                fCheckCombatLogNames(lOData, lOFoe);
                fCheckCombatLogText(pOContext, lOData, lOFoe);
            }
            finally
            {
                UWRandom.Use(null);
                UWProgramRun.Current = lOOldRun;
                UWGameSession.MakeCurrent(lOOldSession);
            }
        }

        /// <summary>The scripted fight, off and on; its lines pinned.</summary>
        private static void fCheckCombatLogFight(CheckContext pOContext, DataImport pOData, UWLevel pOLevel, UWNpc pOFoe, UWObjectClassProperties.Critter pORow)
        {
            UWCombatLog lOLog = UWGameSession.Current.CombatLog;
            long llClock = 0;

            lOLog.Clock = () => llClock;

            // ------------------------------------------------- Off: nothing, and the same draws

            List<string> lONumbersOff = fCombatLogFight(pOData, pOLevel, pOFoe, pORow, () => llClock += UWCombatLog.ClockPerSecond);

            fExpectInt("off: the fight records no line", lOLog.Count, 0);

            // ------------------------------------------------- On: the same fight, its lines

            UWProgramRun.Current.CombatLogOn = true;
            llClock = 0;

            List<string> lONumbersOn = fCombatLogFight(pOData, pOLevel, pOFoe, pORow, () => llClock += UWCombatLog.ClockPerSecond);

            fExpectBool("on: the fight comes out the same as off (the log feeds nothing back)",
                string.Join(";", lONumbersOn) == string.Join(";", lONumbersOff), true);
            fExpectBool("on: the fight is recorded", lOLog.Count > 3, true);

            UWCombatEntry lOKill = null;
            int liPlayerBlows = 0;
            int liCreatureBlows = 0;
            int liOther = 0;

            foreach (UWCombatEntry lOEntry in lOLog.Entries)
            {
                if (lOEntry.Kind == UWCombatKind.PlayerBlow)
                    liPlayerBlows++;
                else if (lOEntry.Kind == UWCombatKind.CreatureBlow)
                    liCreatureBlows++;
                else if (lOEntry.Kind == UWCombatKind.Other)
                    liOther++;

                if (lOEntry.Death && lOEntry.Target.Id == pOFoe.ID)
                    lOKill = lOEntry;
            }

            fExpectBool("one blow, one line: the player's blows, the creature's two and its missile, a trap's arrow, the lava",
                liPlayerBlows > 0 && liCreatureBlows == 3 && liOther == 2, true);
            fExpectBool("the killing blow's line holds the death, the damage and the hit points left (0)",
                lOKill != null && lOKill.Kind == UWCombatKind.PlayerBlow && lOKill.Damage > 0 && lOKill.HitPointsLeft == 0, true);
            fExpectBool("every line has landed: the target's hit points after it, a miss too",
                lOLog.Entries.Count == fLanded(lOLog), true);

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(System.StringComparer.Ordinal);

            for (int liIndex = 0; liIndex < lOLog.Count; liIndex++)
                lONow[string.Format("{0:00}", liIndex)] = UWCombatLog.ToLine(lOLog.Entries[liIndex]);

            fComparePins(pOContext, "combat-log.txt", "combat log", lONow, lsKey => "lines");
        }

        private static int fLanded(UWCombatLog pOLog)
        {
            int liCount = 0;

            foreach (UWCombatEntry lOEntry in pOLog.Entries)
                if (lOEntry.Kind != UWCombatKind.Marker && lOEntry.HitPointsLeft >= 0)
                    liCount++;

            return liCount;
        }

        /// <summary>
        /// One scripted fight with seed 1102: a fresh actor over a copy of the creature, the player's blows (score 20, base
        /// 6) on its body until it dies or twenty blows were struck, then two blows of a creature row on the player (a hit
        /// and a miss by score), a creature's missile on the player and a second of lava. Returns the numbers the rules gave
        /// (results and damage), for the off/on comparison.
        /// </summary>
        private static List<string> fCombatLogFight(DataImport pOData, UWLevel pOLevel, UWNpc pOFoe, UWObjectClassProperties.Critter pORow,
            System.Action pFTick)
        {
            List<string> lONumbers = new List<string>();
            FakeCreatureWorld lOWorld = fActorWorld(pOData, pOLevel);
            UWCritterRecord lOLiving = new UWCritterRecord(pOFoe);

            // Living again for each fight (the data is reloaded after the group: MutatesData).
            lOLiving.HitPoints = 12;
            lOLiving.Animation = 0;

            ActorUnderTest lOFoe = fMakeActor(lOWorld, pOFoe, pORow);
            UWPlayerVitals lOVitals = new UWPlayerVitals(null);

            lOVitals.Initialise(pOData, UWPlayerVitals.StartValues.Default);

            CombatLogBodies lOBodies = new CombatLogBodies { Actor = lOFoe.Actor, Vitals = lOVitals };
            UWCombatLog lOLog = UWGameSession.Current.CombatLog;

            lOLog.ActorAt = piIndex => piIndex == lOFoe.Actor.Index ? lOFoe.Actor : null;
            UWRandom.UseSeed(1102);

            UWAttackerStats lOPlayer = new UWAttackerStats(UWCritterBrain.PlayerIndex, 20, 6, 128, 0, 0, false);

            for (int liBlow = 0; liBlow < 20 && !lOFoe.Actor.IsDead; liBlow++)
            {
                pFTick();

                UWAttackOutcome lOOutcome = UWAttackResolution.Resolve(lOPlayer, lOFoe.Actor, liBlow % UWArmourProtection.PartCount);

                lONumbers.Add(lOOutcome.Result + "/" + lOOutcome.Damage);
                UWBlowRouting.Land(lOBodies, UWDamageTarget.Creature(lOFoe.Actor.Index, lOFoe.Actor.Body), lOOutcome.Blow);
                lONumbers.Add("hp " + lOFoe.Actor.Record.HitPoints);
            }

            // The creature's blows on the player: a sure hit and a sure miss by score (index 5, a made-up one: no actor).
            UWFixedDefender lOPlayerBody = new UWFixedDefender(UWDefenderKind.Player, 5, 0, 1);

            foreach (int liScore in new[] { 60, -60 })
            {
                pFTick();

                UWAttackOutcome lOOutcome = UWAttackResolution.Resolve(new UWAttackerStats(5, liScore, 5, 128, 0, 0, false),
                    lOPlayerBody, UWArmourProtection.PartHead);

                lONumbers.Add(lOOutcome.Result + "/" + lOOutcome.Rolled);
                UWBlowRouting.Land(lOBodies, UWDamageTarget.ThePlayer, lOOutcome.Blow);
                lONumbers.Add("player " + lOVitals.CurrentHP);
            }

            pFTick();

            UWAttackOutcome lOMissile = UWAttackResolution.Missile(4, UWDamageTypes.Physical, 5, lOPlayerBody, UWArmourProtection.PartBody, 5);

            UWBlowRouting.Land(lOBodies, UWDamageTarget.ThePlayer, lOMissile.Blow);
            lONumbers.Add("missile " + lOVitals.CurrentHP);

            // A trap's arrow: nobody's missile, one line of its own kind (Other).
            pFTick();

            UWAttackOutcome lOArrow = UWAttackResolution.Missile(3, UWDamageTypes.Physical, 0, lOPlayerBody, UWArmourProtection.PartLegs, 0);

            UWBlowRouting.Land(lOBodies, UWDamageTarget.ThePlayer, lOArrow.Blow);
            lONumbers.Add("arrow " + lOVitals.CurrentHP);

            pFTick();
            UWDamagePipeline.Apply(lOVitals, UWDamageRequest.Lava(2));
            lONumbers.Add("lava " + lOVitals.CurrentHP);

            return lONumbers;
        }

        /// <summary>The files: a save's COMBAT.GZ and the working file read back to the same lines; a log of other text is no log.</summary>
        private static void fCheckCombatLogFiles(CheckContext pOContext)
        {
            UWCombatLog lOLog = UWGameSession.Current.CombatLog;
            string lsFolder = Path.Combine(Path.GetTempPath(), "UWCombatLogCheck");

            Directory.CreateDirectory(lsFolder);

            try
            {
                string lsSave = Path.Combine(lsFolder, UWCombatLog.SaveFileName);
                bool lbWritten = lOLog.WriteSaveFile(lsSave, 4711, "abc123");

                fExpectBool("save file: written and read back with its header",
                    lbWritten && UWCombatLog.TryRead(lsSave, out Dictionary<string, string> lOHeader, out List<UWCombatEntry> lORead)
                    && lOHeader.TryGetValue("version", out string lsVersion) && lsVersion == "1"
                    && lOHeader.TryGetValue("clock", out string lsClock) && lsClock == "4711"
                    && lOHeader.TryGetValue("player-dat", out string lsHash) && lsHash == "abc123"
                    && fSameLines(lORead, lOLog.Entries), true);

                // The working file: two members, the second with the lines after the first write; one standard gzip.
                string lsWorking = Path.Combine(lsFolder, "current-uw1.gz");

                if (File.Exists(lsWorking))
                    File.Delete(lsWorking);

                UWCombatLog lOPart = new UWCombatLog();
                List<UWCombatEntry> lOFirst = new List<UWCombatEntry>();

                for (int liIndex = 0; liIndex < lOLog.Count / 2; liIndex++)
                    lOFirst.Add(lOLog.Entries[liIndex]);

                lOPart.ReplaceWith(lOFirst);

                bool lbFirst = lOPart.AppendTo(lsWorking, "game=uw1");

                lOPart.ReplaceWith(lOLog.Entries);

                // ReplaceWith starts the file anew; the check continues it from where the first write ended.
                fSetWrittenUpTo(lOPart, lOFirst.Count);

                bool lbSecond = lOPart.AppendTo(lsWorking);
                bool lbNothing = lOPart.AppendTo(lsWorking);

                fExpectBool("working file: two gzip members, read in one piece to the same lines",
                    lbFirst && lbSecond && lbNothing && fGzipMembers(lsWorking) == 2
                    && UWCombatLog.TryRead(lsWorking, out Dictionary<string, string> lOWorkHeader, out List<UWCombatEntry> lOWorkRead)
                    && lOWorkHeader.TryGetValue("game", out string lsGame) && lsGame == "uw1"
                    && fSameLines(lOWorkRead, lOLog.Entries), true);

                string lsOther = Path.Combine(lsFolder, "other.gz");

                using (FileStream lOFile = new FileStream(lsOther, FileMode.Create))
                using (GZipStream lOZip = new GZipStream(lOFile, CompressionMode.Compress))
                {
                    byte[] labText = Encoding.UTF8.GetBytes("clock\tkind\n1\tother\n");

                    lOZip.Write(labText, 0, labText.Length);
                }

                fExpectBool("a file without the magic is no combat log", UWCombatLog.TryRead(lsOther, out _, out _), false);
                fExpectBool("a missing file is no combat log", UWCombatLog.TryRead(Path.Combine(lsFolder, "none.gz"), out _, out _), false);
            }
            finally
            {
                try
                {
                    Directory.Delete(lsFolder, true);
                }
                catch (IOException)
                {
                }
            }
        }

        /// <summary>
        /// The sessions: a save writes COMBAT.GZ beside PLAYER.DAT; a load takes it back as the history with a marker; a
        /// PLAYER.DAT saved over since leaves it out with a marker; a new game starts empty; a switch of game says so; the
        /// session replaced writes its last lines into its working file. Off, none of it happens.
        /// </summary>
        private static void fCheckCombatLogSessions(DataImport pOData)
        {
            string lsFolder = Path.Combine(Path.GetTempPath(), "UWCombatLogSessions");
            string lsSlot = Path.Combine(lsFolder, "SAVE3");
            string lsPlayer = Path.Combine(lsSlot, UWCombatLog.PlayerDatName);

            Directory.CreateDirectory(lsSlot);
            UWProgramRun.Current.CombatLogFolder = Path.Combine(lsFolder, "CombatLogs");

            try
            {
                UWGameSession lOPlaying = UWGameSession.Current;
                UWCombatLog lOPlayed = lOPlaying.CombatLog;
                int liPlayed = lOPlayed.Count;

                File.WriteAllBytes(lsPlayer, new byte[] { 1, 2, 3, 4 });
                UWProgramRun.Current.CombatLogOn = false;
                fExpectBool("off: a save writes no log", UWCombatLog.WriteForSave(lOPlaying, lsSlot, 77)
                    || File.Exists(Path.Combine(lsSlot, UWCombatLog.SaveFileName)), false);

                UWProgramRun.Current.CombatLogOn = true;
                fExpectBool("a save writes COMBAT.GZ beside PLAYER.DAT", UWCombatLog.WriteForSave(lOPlaying, lsSlot, 77), true);

                // A load of that slot: the history, then the marker of the load.
                UWGameSession lOLoaded = new UWGameSession(pOData.GameData, 7);

                UWProgramRun.Current.CombatLogGame = lOPlaying.Game;
                UWCombatLog.StartSession(lOPlaying, lOLoaded, lsSlot, 77);

                UWCombatLog lOLog = lOLoaded.CombatLog;
                UWCombatEntry lOMarker = lOLog.Count > 0 ? lOLog.Entries[lOLog.Count - 1] : null;

                fExpectBool("a load takes the save's history back and marks the load with the slot",
                    lOLog.Count == liPlayed + 1 && lOMarker.Marker == UWCombatMarker.Loaded && lOMarker.Note == "SAVE3"
                    && lOMarker.Clock == 77, true);
                fExpectBool("the session replaced wrote its lines into its working file",
                    UWCombatLog.TryRead(UWCombatLog.WorkingFileOf(lOPlaying.Game), out _, out List<UWCombatEntry> lOWorking)
                    && lOWorking.Count == liPlayed, true);

                // Saved over by another program: left out, with a marker.
                File.WriteAllBytes(lsPlayer, new byte[] { 9, 9, 9 });

                UWGameSession lOOther = new UWGameSession(pOData.GameData, 8);

                UWCombatLog.StartSession(lOLoaded, lOOther, lsSlot, 90);
                fExpectBool("a PLAYER.DAT saved over since leaves the log out, with a marker",
                    lOOther.CombatLog.Count == 2 && lOOther.CombatLog.Entries[0].Marker == UWCombatMarker.Loaded
                    && lOOther.CombatLog.Entries[1].Marker == UWCombatMarker.LeftOut && lOOther.CombatLog.Entries[1].Note == "saved-over", true);

                // A new game: empty but for its marker; a switch of game says so first.
                UWGameSession lONew = new UWGameSession(pOData.GameData, 9);

                UWCombatLog.StartSession(lOOther, lONew, null, 0);
                fExpectBool("a new game starts empty with its marker",
                    lONew.CombatLog.Count == 1 && lONew.CombatLog.Entries[0].Marker == UWCombatMarker.NewGame, true);

                UWGameSession lOSwitched = new UWGameSession(UWGameProfiles.Uw2, 10);

                UWCombatLog.StartSession(lONew, lOSwitched, null, 0);
                fExpectBool("a switch of game marks the switch, then the new game",
                    lOSwitched.CombatLog.Count == 2 && lOSwitched.CombatLog.Entries[0].Marker == UWCombatMarker.Switched
                    && lOSwitched.CombatLog.Entries[0].Note == UWGameProfiles.Uw2.Title
                    && lOSwitched.CombatLog.Entries[1].Marker == UWCombatMarker.NewGame, true);

                // Markers alone write no working file: the last play's lines stay.
                string lsWorkingUw1 = UWCombatLog.WorkingFileOf(lOPlaying.Game);
                byte[] labBefore = File.ReadAllBytes(lsWorkingUw1);

                UWCombatLog.FlushWorkingFile(lONew);
                fExpectBool("a session with markers only leaves the working file as it is",
                    System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(lsWorkingUw1), labBefore), true);

                UWProgramRun.Current.CombatLogOn = false;

                UWGameSession lOQuiet = new UWGameSession(pOData.GameData, 11);

                UWCombatLog.StartSession(lOSwitched, lOQuiet, lsSlot, 0);
                fExpectInt("off: a session starts without markers", lOQuiet.CombatLog.Count, 0);
            }
            finally
            {
                UWProgramRun.Current.CombatLogFolder = null;
                UWProgramRun.Current.CombatLogOn = true;

                try
                {
                    Directory.Delete(lsFolder, true);
                }
                catch (IOException)
                {
                }
            }
        }

        /// <summary>WrittenUpTo as AppendTo leaves it after writing piCount lines (the setter is the log's own).</summary>
        private static void fSetWrittenUpTo(UWCombatLog pOLog, int piCount)
        {
            typeof(UWCombatLog).GetProperty("WrittenUpTo").SetValue(pOLog, piCount);
        }

        private static bool fSameLines(List<UWCombatEntry> pORead, IReadOnlyList<UWCombatEntry> pOEntries)
        {
            if (pORead.Count != pOEntries.Count)
                return false;

            for (int liIndex = 0; liIndex < pORead.Count; liIndex++)
                if (UWCombatLog.ToLine(pORead[liIndex]) != UWCombatLog.ToLine(pOEntries[liIndex]))
                    return false;

            return true;
        }

        /// <summary>How many gzip members a file holds: the members' magic (1F 8B 08) at a member's start, counted by
        /// decompressing member after member.</summary>
        private static int fGzipMembers(string psPath)
        {
            byte[] labBytes = File.ReadAllBytes(psPath);
            int liCount = 0;

            for (int liAt = 0; liAt + 2 < labBytes.Length; liAt++)
                if (labBytes[liAt] == 0x1F && labBytes[liAt + 1] == 0x8B && labBytes[liAt + 2] == 0x08)
                    liCount++;

            return liCount;
        }

        /// <summary>The English names survive a translation pack: the kept original, not the pack's text.</summary>
        private static void fCheckCombatLogNames(DataImport pOData, UWNpc pOFoe)
        {
            UWStrings lOStrings = pOData.Strings;
            string lsEnglish = UWCombatNames.GameName(lOStrings, pOFoe);
            int liIndex = pOFoe.ID + 1;

            if (!lOStrings.TryGetString(UWText.ObjectNameBlock, liIndex, out string lsBefore))
            {
                fFail("names", "no object name");

                return;
            }

            try
            {
                lOStrings.KeepOriginal(UWText.ObjectNameBlock, liIndex);
                lOStrings.Blocks[UWText.ObjectNameBlock].Strings[liIndex] = "ein_Testname";
                fExpectBool("names: the English name of a creature kind after a pack replaced it",
                    UWCombatNames.GameName(lOStrings, pOFoe) == lsEnglish, true);
                fExpectBool("names: in English and bare", lsEnglish.Length > 0 && !lsEnglish.StartsWith("a ") && !lsEnglish.Contains("_"), true);

                UWProgramRun.Current.CombatShownName = (piId, piIndex) => piIndex == 42 ? "chatname" : null;
                fExpectBool("names: a shown name put over the game's", UWCombatNames.Shown(pOFoe.ID, 42, lsEnglish) == "chatname", true);
                fExpectBool("names: none put over keeps the game's", UWCombatNames.Shown(pOFoe.ID, 43, lsEnglish) == lsEnglish, true);
            }
            finally
            {
                lOStrings.Blocks[UWText.ObjectNameBlock].Strings[liIndex] = lsBefore;
                UWProgramRun.Current.CombatShownName = null;
            }
        }
    }
}
