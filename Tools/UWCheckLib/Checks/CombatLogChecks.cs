using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE COMBAT LOG: a scripted fight in the core on level 1's first walking creature
    /// - the player's blows through UWAttackResolution and UWBlowRouting into the creature's intake until it dies, the
    /// creature's blows on the player through the damage pipeline, a missile, lava - with a fixed seed, its lines pinned
    /// (Pins/combat-log.txt). Then: off records nothing and draws the same numbers; one blow is one line; the files
    /// (a save's COMBAT.GZ with its header, the working file in gzip members) read back to the same lines; the English
    /// names survive a translation pack. Needs the installation (the creature table, level 1, the strings).
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The bodies of the scripted fight: the creature's UWBody and the player's vitals, nothing else.</summary>
        private sealed class CombatLogBodies : IUWBlowBodies
        {
            private readonly CheckContext _context;

            public CombatLogBodies(CheckContext context)
            {
                _context = context;
            }

            public UWCreatureActor Actor;

            public UWPlayerVitals Vitals;

            public bool CreatureTakesBlows(UWDamageTarget target) => Actor != null && Actor.Body != null && Actor.Body.TakesBlows;

            public void DamageBody(UWDamageTarget target, int damage, int damageType, int attacker)
            {
                if (Actor != null && Actor.Body != null)
                    Actor.Body.ApplyDamage(damage, damageType, attacker);
            }

            public void DamagePlayer(UWDamageRequest request) => _context.Session.DamagePipeline.Apply(Vitals, request);

            public void PlayerStruckBy(int attacker)
            {
            }

            public void StrikeThingInFlight(int flightIndex, int damage, int damageType)
            {
            }
        }

        private void CheckCombatLog(CheckContext context)
        {
            Check.Group("Combat log (Todo 11.11, steps L1 and L2)");

            DataImport data = context.Data;

            if (data == null || data.Session.World.Levels == null || data.Session.World.Levels.Count == 0 || data.GameData.ObjectClassProperties == null)
            {
                Fail("combat log", "no data");

                return;
            }

            UWLevel level = data.Session.World.Levels[0];
            UWNpc foe = null;
            UWObjectClassProperties.Critter row = default;

            for (int index = 2; index < level.Masterlist.Count && foe == null; index++)
                if (level.Masterlist[index] is UWNpc npc && UWObjectIds.IsCreature(npc.ID) && npc.HitPoints > 0
                    && npc.WhoAmI == 0 && data.GameData.ObjectClassProperties.TryGetCritter(npc.ID, out row) && row.Attacks != null)
                    foe = npc;

            if (foe == null)
            {
                Fail("combat log", "level 1 has no nameless creature");

                return;
            }

            UWGameSession oldSession = Session;

            try
            {
                Session = new UWGameSession(data.GameData, 1102);
                CheckCombatLogFight(context, data, level, foe, row);
                CheckCombatLogFiles(context);
                CheckCombatLogSessions(data);
                CheckCombatLogNames(data, foe);
                CheckCombatLogText(context, data, foe);
            }
            finally
            {
                Session.Random.Use(null);
                Session = oldSession;
            }
        }

        /// <summary>The scripted fight, off and on; its lines pinned.</summary>
        private void CheckCombatLogFight(CheckContext context, DataImport data, UWLevel level, UWNpc foe, UWObjectClassProperties.Critter row)
        {
            UWCombatLog log = Session.CombatLog;
            long clock = 0;

            log.Clock = () => clock;

            // ------------------------------------------------- Off: nothing, and the same draws

            List<string> numbersOff = CombatLogFight(data, level, foe, row, () => clock += UWCombatLog.ClockPerSecond);

            ExpectInt("off: the fight records no line", log.Count, 0);

            // ------------------------------------------------- On: the same fight, its lines

            Session.Program.CombatLogOn = true;
            clock = 0;

            List<string> numbersOn = CombatLogFight(data, level, foe, row, () => clock += UWCombatLog.ClockPerSecond);

            ExpectBool("on: the fight comes out the same as off (the log feeds nothing back)",
                string.Join(";", numbersOn) == string.Join(";", numbersOff), true);
            ExpectBool("on: the fight is recorded", log.Count > 3, true);

            UWCombatEntry kill = null;
            int playerBlows = 0;
            int creatureBlows = 0;
            int other = 0;

            foreach (UWCombatEntry entry in log.Entries)
            {
                if (entry.Kind == UWCombatKind.PlayerBlow)
                    playerBlows++;
                else if (entry.Kind == UWCombatKind.CreatureBlow)
                    creatureBlows++;
                else if (entry.Kind == UWCombatKind.Other)
                    other++;

                if (entry.Death && entry.Target.Id == foe.ID)
                    kill = entry;
            }

            ExpectBool("one blow, one line: the player's blows, the creature's two and its missile, a trap's arrow, the lava",
                playerBlows > 0 && creatureBlows == 3 && other == 2, true);
            ExpectBool("the killing blow's line holds the death, the damage and the hit points left (0)",
                kill != null && kill.Kind == UWCombatKind.PlayerBlow && kill.Damage > 0 && kill.HitPointsLeft == 0, true);
            ExpectBool("every line has landed: the target's hit points after it, a miss too",
                log.Entries.Count == Landed(log), true);

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(System.StringComparer.Ordinal);

            for (int index = 0; index < log.Count; index++)
                now[string.Format("{0:00}", index)] = UWCombatLog.ToLine(log.Entries[index]);

            ComparePins(context, "combat-log.txt", "combat log", now, key => "lines");
        }

        private static int Landed(UWCombatLog log)
        {
            int count = 0;

            foreach (UWCombatEntry entry in log.Entries)
                if (entry.Kind != UWCombatKind.Marker && entry.HitPointsLeft >= 0)
                    count++;

            return count;
        }

        /// <summary>
        /// One scripted fight with seed 1102: a fresh actor over a copy of the creature, the player's blows (score 20, base
        /// 6) on its body until it dies or twenty blows were struck, then two blows of a creature row on the player (a hit
        /// and a miss by score), a creature's missile on the player and a second of lava. Returns the numbers the rules gave
        /// (results and damage), for the off/on comparison.
        /// </summary>
        private List<string> CombatLogFight(DataImport data, UWLevel level, UWNpc foe, UWObjectClassProperties.Critter row,
            System.Action tick)
        {
            List<string> numbers = new List<string>();
            FakeCreatureWorld world = ActorWorld(data, level);

            // Living again for each fight (the data is reloaded after the group: MutatesData).
            foe.HitPoints = 12;
            foe.SetAnimation(Session.Game.Critter, 0);

            ActorUnderTest foeActor = MakeActor(world, foe, row);
            UWPlayerVitals vitals = new UWPlayerVitals(null, Session);

            // Each fight on a copy of the record: the blows of one would wound the next one's player.
            UWPlayerRecordUw1 record = data.Session.PlayerState.Record.FileUw1;

            vitals.Initialise(UWPlayerVitals.StartValues.Default, record != null ? UWPlayerRecordUw1.Read(record.ToBytes()) : null);

            CombatLogBodies bodies = new CombatLogBodies(_context) { Actor = foeActor.Actor, Vitals = vitals };
            UWCombatLog log = Session.CombatLog;

            log.ActorAt = index => index == foeActor.Actor.Index ? foeActor.Actor : null;
            Session.Random.Reseed(1102);

            UWAttackerStats player = new UWAttackerStats(UWCritterBrain.PlayerIndex, 20, 6, 128, 0, 0, false);

            for (int blow = 0; blow < 20 && !foeActor.Actor.IsDead; blow++)
            {
                tick();

                UWAttackOutcome outcome = Session.AttackResolution.Resolve(player, foeActor.Actor, blow % UWArmourProtection.PartCount);

                numbers.Add(outcome.Result + "/" + outcome.Damage);
                Session.BlowRouting.Land(bodies, UWDamageTarget.Creature(foeActor.Actor.Index, foeActor.Actor.Body), outcome.Blow);
                numbers.Add("hp " + foeActor.Actor.Npc.HitPoints);
            }

            // The creature's blows on the player: a sure hit and a sure miss by score (index 5, a made-up one: no actor).
            UWFixedDefender playerBody = new UWFixedDefender(UWDefenderKind.Player, 5, 0, 1);

            foreach (int score in new[] { 60, -60 })
            {
                tick();

                UWAttackOutcome outcome = Session.AttackResolution.Resolve(new UWAttackerStats(5, score, 5, 128, 0, 0, false),
                    playerBody, UWArmourProtection.PartHead);

                numbers.Add(outcome.Result + "/" + outcome.Rolled);
                Session.BlowRouting.Land(bodies, UWDamageTarget.ThePlayer, outcome.Blow);
                numbers.Add("player " + vitals.CurrentHP);
            }

            tick();

            UWAttackOutcome missile = Session.AttackResolution.Missile(4, UWDamageTypes.Physical, 5, playerBody, UWArmourProtection.PartBody, 5);

            Session.BlowRouting.Land(bodies, UWDamageTarget.ThePlayer, missile.Blow);
            numbers.Add("missile " + vitals.CurrentHP);

            // A trap's arrow: nobody's missile, one line of its own kind (Other).
            tick();

            UWAttackOutcome arrow = Session.AttackResolution.Missile(3, UWDamageTypes.Physical, 0, playerBody, UWArmourProtection.PartLegs, 0);

            Session.BlowRouting.Land(bodies, UWDamageTarget.ThePlayer, arrow.Blow);
            numbers.Add("arrow " + vitals.CurrentHP);

            tick();
            Session.DamagePipeline.Apply(vitals, UWDamageRequest.Lava(2));
            numbers.Add("lava " + vitals.CurrentHP);

            return numbers;
        }

        /// <summary>The files: a save's COMBAT.GZ and the working file read back to the same lines; a log of other text is no log.</summary>
        private void CheckCombatLogFiles(CheckContext context)
        {
            UWCombatLog log = Session.CombatLog;
            string folder = Path.Combine(Path.GetTempPath(), "UWCombatLogCheck");

            Directory.CreateDirectory(folder);

            try
            {
                string save = Path.Combine(folder, UWCombatLog.SaveFileName);
                bool written = log.WriteSaveFile(save, 4711, "abc123");

                ExpectBool("save file: written and read back with its header",
                    written && UWCombatLog.TryRead(save, out Dictionary<string, string> header, out List<UWCombatEntry> read)
                    && header.TryGetValue("version", out string version) && version == "1"
                    && header.TryGetValue("clock", out string clock) && clock == "4711"
                    && header.TryGetValue("player-dat", out string hash) && hash == "abc123"
                    && SameLines(read, log.Entries), true);

                // The working file: two members, the second with the lines after the first write; one standard gzip.
                string working = Path.Combine(folder, "current-uw1.gz");

                if (File.Exists(working))
                    File.Delete(working);

                UWCombatLog part = new UWCombatLog(Session);
                List<UWCombatEntry> firstEntries = new List<UWCombatEntry>();

                for (int index = 0; index < log.Count / 2; index++)
                    firstEntries.Add(log.Entries[index]);

                part.ReplaceWith(firstEntries);

                bool first = part.AppendTo(working, "game=uw1");

                part.ReplaceWith(log.Entries);

                // ReplaceWith starts the file anew; the check continues it from where the first write ended.
                SetWrittenUpTo(part, firstEntries.Count);

                bool second = part.AppendTo(working);
                bool nothing = part.AppendTo(working);

                ExpectBool("working file: two gzip members, read in one piece to the same lines",
                    first && second && nothing && GzipMembers(working) == 2
                    && UWCombatLog.TryRead(working, out Dictionary<string, string> workHeader, out List<UWCombatEntry> workRead)
                    && workHeader.TryGetValue("game", out string game) && game == "uw1"
                    && SameLines(workRead, log.Entries), true);

                string other = Path.Combine(folder, "other.gz");

                using (FileStream file = new FileStream(other, FileMode.Create))
                using (GZipStream zip = new GZipStream(file, CompressionMode.Compress))
                {
                    byte[] text = Encoding.UTF8.GetBytes("clock\tkind\n1\tother\n");

                    zip.Write(text, 0, text.Length);
                }

                ExpectBool("a file without the magic is no combat log", UWCombatLog.TryRead(other, out _, out _), false);
                ExpectBool("a missing file is no combat log", UWCombatLog.TryRead(Path.Combine(folder, "none.gz"), out _, out _), false);
            }
            finally
            {
                try
                {
                    Directory.Delete(folder, true);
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
        private void CheckCombatLogSessions(DataImport data)
        {
            string folder = Path.Combine(Path.GetTempPath(), "UWCombatLogSessions");
            string slot = Path.Combine(folder, "SAVE3");
            string player = Path.Combine(slot, UWCombatLog.PlayerDatName);

            Directory.CreateDirectory(slot);
            Session.Program.CombatLogFolder = Path.Combine(folder, "CombatLogs");

            try
            {
                UWGameSession playing = Session;
                UWCombatLog playedLog = playing.CombatLog;
                int played = playedLog.Count;

                File.WriteAllBytes(player, new byte[] { 1, 2, 3, 4 });
                Session.Program.CombatLogOn = false;
                ExpectBool("off: a save writes no log", playing.CombatLog.WriteForSave(slot, 77)
                    || File.Exists(Path.Combine(slot, UWCombatLog.SaveFileName)), false);

                Session.Program.CombatLogOn = true;
                ExpectBool("a save writes COMBAT.GZ beside PLAYER.DAT", playing.CombatLog.WriteForSave(slot, 77), true);

                // A load of that slot: the history, then the marker of the load.
                UWGameSession loaded = new UWGameSession(data.GameData, 7, playing.Program);

                Session.Program.CombatLogGame = playing.Game;
                loaded.CombatLog.StartSession(playing, slot, 77);

                UWCombatLog log = loaded.CombatLog;
                UWCombatEntry marker = log.Count > 0 ? log.Entries[log.Count - 1] : null;

                ExpectBool("a load takes the save's history back and marks the load with the slot",
                    log.Count == played + 1 && marker.Marker == UWCombatMarker.Loaded && marker.Note == "SAVE3"
                    && marker.Clock == 77, true);
                ExpectBool("the session replaced wrote its lines into its working file",
                    UWCombatLog.TryRead(UWCombatLog.WorkingFileOf(playing.Program, playing.Game), out _, out List<UWCombatEntry> working)
                    && working.Count == played, true);

                // Saved over by another program: left out, with a marker.
                File.WriteAllBytes(player, new byte[] { 9, 9, 9 });

                UWGameSession other = new UWGameSession(data.GameData, 8, playing.Program);

                other.CombatLog.StartSession(loaded, slot, 90);
                ExpectBool("a PLAYER.DAT saved over since leaves the log out, with a marker",
                    other.CombatLog.Count == 2 && other.CombatLog.Entries[0].Marker == UWCombatMarker.Loaded
                    && other.CombatLog.Entries[1].Marker == UWCombatMarker.LeftOut && other.CombatLog.Entries[1].Note == "saved-over", true);

                // A new game: empty but for its marker; a switch of game says so first.
                UWGameSession newSession = new UWGameSession(data.GameData, 9, playing.Program);

                newSession.CombatLog.StartSession(other, null, 0);
                ExpectBool("a new game starts empty with its marker",
                    newSession.CombatLog.Count == 1 && newSession.CombatLog.Entries[0].Marker == UWCombatMarker.NewGame, true);

                UWGameSession switched = new UWGameSession(UWGameProfiles.Uw2, 10, playing.Program);

                switched.CombatLog.StartSession(newSession, null, 0);
                ExpectBool("a switch of game marks the switch, then the new game",
                    switched.CombatLog.Count == 2 && switched.CombatLog.Entries[0].Marker == UWCombatMarker.Switched
                    && switched.CombatLog.Entries[0].Note == UWGameProfiles.Uw2.Title
                    && switched.CombatLog.Entries[1].Marker == UWCombatMarker.NewGame, true);

                // Markers alone write no working file: the last play's lines stay.
                string workingUw1 = UWCombatLog.WorkingFileOf(playing.Program, playing.Game);
                byte[] before = File.ReadAllBytes(workingUw1);

                newSession.CombatLog.FlushWorkingFile();
                ExpectBool("a session with markers only leaves the working file as it is",
                    System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(workingUw1), before), true);

                Session.Program.CombatLogOn = false;

                UWGameSession quiet = new UWGameSession(data.GameData, 11, playing.Program);

                quiet.CombatLog.StartSession(switched, slot, 0);
                ExpectInt("off: a session starts without markers", quiet.CombatLog.Count, 0);
            }
            finally
            {
                Session.Program.CombatLogFolder = null;
                Session.Program.CombatLogOn = true;

                try
                {
                    Directory.Delete(folder, true);
                }
                catch (IOException)
                {
                }
            }
        }

        /// <summary>WrittenUpTo as AppendTo leaves it after writing count lines (the setter is the log's own).</summary>
        private static void SetWrittenUpTo(UWCombatLog log, int count)
        {
            typeof(UWCombatLog).GetProperty("WrittenUpTo").SetValue(log, count);
        }

        private static bool SameLines(List<UWCombatEntry> read, IReadOnlyList<UWCombatEntry> entries)
        {
            if (read.Count != entries.Count)
                return false;

            for (int index = 0; index < read.Count; index++)
                if (UWCombatLog.ToLine(read[index]) != UWCombatLog.ToLine(entries[index]))
                    return false;

            return true;
        }

        /// <summary>How many gzip members a file holds: the members' magic (1F 8B 08) at a member's start, counted by
        /// decompressing member after member.</summary>
        private static int GzipMembers(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            int count = 0;

            for (int at = 0; at + 2 < bytes.Length; at++)
                if (bytes[at] == 0x1F && bytes[at + 1] == 0x8B && bytes[at + 2] == 0x08)
                    count++;

            return count;
        }

        /// <summary>The English names survive a translation pack: the kept original, not the pack's text.</summary>
        private void CheckCombatLogNames(DataImport data, UWNpc foe)
        {
            UWStrings strings = data.GameData.Strings;
            string english = UWCombatNames.GameName(Session.Game, strings, foe);
            int nameIndex = foe.ID + 1;

            if (!strings.TryGetString(UWGameTexts.ObjectNameBlock, nameIndex, out string before))
            {
                Fail("names", "no object name");

                return;
            }

            try
            {
                strings.KeepOriginal(UWGameTexts.ObjectNameBlock, nameIndex);
                strings.Blocks[UWGameTexts.ObjectNameBlock].Strings[nameIndex] = "ein_Testname";
                ExpectBool("names: the English name of a creature kind after a pack replaced it",
                    UWCombatNames.GameName(Session.Game, strings, foe) == english, true);
                ExpectBool("names: in English and bare", english.Length > 0 && !english.StartsWith("a ") && !english.Contains("_"), true);

                Session.Program.CombatShownName = (id, index) => index == 42 ? "chatname" : null;
                ExpectBool("names: a shown name put over the game's", UWCombatNames.Shown(Session.Program, foe.ID, 42, english) == "chatname", true);
                ExpectBool("names: none put over keeps the game's", UWCombatNames.Shown(Session.Program, foe.ID, 43, english) == english, true);
            }
            finally
            {
                strings.Blocks[UWGameTexts.ObjectNameBlock].Strings[nameIndex] = before;
                Session.Program.CombatShownName = null;
            }
        }
    }
}
