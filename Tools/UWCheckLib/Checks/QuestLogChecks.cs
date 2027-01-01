using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE QUEST LOG (UWSeenLines, UWQuestTable, UWQuestLog; GitHub issue 35): every line of the first game's table is there,
    /// is said by its conversation's script and needs no placeholder filled, the entries appear with the first line seen, and
    /// the lines and notes for UWR.json read back as they were written. The dreams a save tells of are in the log without a line
    /// kept, one begun before the log lists what it knows is done, an open entry lists the Talismans recognised, and the player ticks off what the save does not tell. On the game's own levels: at the start every task is open
    /// and the game can be won; whom a task needs dies and it is lost, its closing line or state makes it done; the three deaths
    /// that end the game are told, and only while what the dead would have made is nowhere.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckQuestLog(DataImport data)
        {
            Check.Group("Quest log (UWQuestLog - GitHub issue 35)");

            CheckSeenLines();
            CheckQuestTable(data.GameData, 34);
            CheckQuestEntries(data);
            CheckQuestNotes(data);
            CheckQuestReading(data);
            CheckQuestRecord(data);
            CheckQuestDreams(data);
            CheckQuestOlderSave(data);
            CheckQuestThings(data);
            CheckQuestMarks(data);
            CheckQuestStates(data);
            CheckQuestKeys(data);
            CheckQuestDeadEnds(data);
        }

        private static void CheckSeenLines()
        {
            UWSeenLines seen = new UWSeenLines();

            seen.Saw(3586, 57, 2, "Shak");
            seen.Saw(3586, 59, 2, "Shak");
            seen.Saw(3586, 57, 5, "Shak");
            seen.Saw(3, 12, 1, null);
            seen.Saw(3697, 45, 3, "head bandit");
            seen.Saw(3586, 25, 2, "Shak");

            string[] lines = seen.Export();

            Check.Str("seen lines: each once, in the order seen, together where they follow each other", string.Join("|", lines),
                "3586 2 57,59 Shak|3 1 12|3697 3 45 head bandit|3586 2 25 Shak");
            Check.Str("seen lines: read back as written", string.Join("|", UWSeenLines.Import(lines).Export()), string.Join("|", lines));
            Check.Int("seen lines: what cannot be read is left out",
                UWSeenLines.Import(new[] { "", null, "3586", "x 2 57", "3586 2 57,y,59 Shak", "3586 2" }).Lines.Count, 2);
            Check.Int("seen lines: a file without them", UWSeenLines.Import(null).Lines.Count, 0);
        }

        /// <summary>The string numbers (our numbering) a conversation's script says: PUSHI number, SAY_OP.</summary>
        private static HashSet<int> SaidLines(UWConversations.Conversation conversation)
        {
            HashSet<int> said = new HashSet<int>();
            ushort[] code = conversation.Code;

            for (int at = 0; at + 2 < code.Length;)
            {
                UWConversationDisassembler.Opcode opcode = (UWConversationDisassembler.Opcode)code[at];
                bool operand = UWConversationDisassembler.HasImmediateOperand(opcode);

                if (opcode == UWConversationDisassembler.Opcode.PUSHI && (UWConversationDisassembler.Opcode)code[at + 2] == UWConversationDisassembler.Opcode.SAY_OP)
                    said.Add(code[at + 1] + 1);

                at += operand ? 2 : 1;
            }

            return said;
        }

        /// <summary>The game's table: its lines are there, said by a partner and free of placeholders, its titles and parts
        /// have their names.</summary>
        private static void CheckQuestTable(UWGameData data, int count)
        {
            List<string> wrong = new List<string>();
            HashSet<string> ids = new HashSet<string>();
            Dictionary<int, HashSet<int>> said = new Dictionary<int, HashSet<int>>();
            int lineCount = 0;

            void Line(string id, UWQuest.Line line)
            {
                string text = data.Texts.Block(line.Block, line.Index) ?? string.Empty;

                lineCount++;

                if (UWQuestLog.Tidy(text).Length < 10 || text.Contains("@") || UWQuestLog.Tidy(text).Contains("\\"))
                    wrong.Add(id + " " + line.Block + ":" + line.Index + " is no line to quote");

                if (line.Block < 0xE00)
                    return;

                if (!said.TryGetValue(line.Block, out HashSet<int> lines))
                    said[line.Block] = lines = SaidLines(data.Conversations.GetConversation(line.Block - 0xE00));

                if (!lines.Contains(line.Index))
                    wrong.Add(id + " " + line.Block + ":" + line.Index + " is not said");
            }

            foreach (UWQuest quest in data.Profile.QuestTable.Quests)
            {
                if (!ids.Add(quest.Id) || !UWTextEnglish.Table.ContainsKey(quest.Id))
                    wrong.Add(quest.Id + " has no title of its own");

                foreach (UWQuest.Line line in quest.Start)
                    Line(quest.Id, line);

                foreach (UWQuest.Line line in quest.Lines)
                    Line(quest.Id, line);

                foreach (UWQuest.Line line in quest.Additions)
                {
                    Line(quest.Id, line);

                    if (quest.Lines.Contains(line))
                        wrong.Add(quest.Id + " has " + line.Block + ":" + line.Index + " twice");
                }

                foreach (UWQuest.Line line in quest.Late?.Lines ?? Array.Empty<UWQuest.Line>())
                    Line(quest.Id, line);

                foreach (UWQuest.Part part in quest.Parts)
                {
                    if (string.IsNullOrWhiteSpace(part.Name is UWQuest.Line own ? data.Texts.Block(own.Block, own.Index)
                        : data.Texts.ObjectName(part.ObjectIds[0])))
                        wrong.Add(quest.Id + " names nothing with its part " + string.Join("/", part.ObjectIds));

                    if (!UWTextEnglish.Table.ContainsKey(part.GoneTextId))
                        wrong.Add(quest.Id + " has no text " + part.GoneTextId);

                    foreach (UWQuest.Line line in part.Lines)
                        Line(quest.Id + " " + string.Join("/", part.ObjectIds), line);
                }
            }

            foreach (UWQuestTable.DeadEnd end in data.Profile.QuestTable.DeadEnds)
                if (!UWTextEnglish.Table.ContainsKey(end.TextId))
                    wrong.Add("no text " + end.TextId);

            Check.Str("table: every line is there, said by a partner and without a placeholder", string.Join(", ", wrong), string.Empty);
            Check.Bool("table: its lines were looked at", lineCount > 0, true);
            Check.Int("table: its entries", data.Profile.QuestTable.Quests.Count, count);
        }

        /// <summary>The entries that show, each with its quotes and named things counted.</summary>
        private static string QuestEntries(UWGameSession session, DataImport data)
        {
            List<string> shown = new List<string>();

            foreach (UWQuestLog.Entry entry in session.QuestLog.Entries(data.GameData.Texts))
                shown.Add(entry.Quest.Id.Substring("quest.".Length) + " " + entry.Quotes.Count + "+" + entry.Parts.Count);

            return string.Join(", ", shown);
        }

        private static void CheckQuestEntries(DataImport data)
        {
            UWGameSession session = new UWGameSession(data.GameData, 1);

            session.QuestLog.Import(new UWQuestLogRecord(null, null, null, null, true));
            session.Quests.Set(UWEndgameRules.TalismanQuestFlag, 8);
            Check.Str("log: at the beginning the Baron's charge alone", QuestEntries(session, data), "arial 2+0");
            session.SawLine(3586, 2, "Shak");
            Check.Str("log: a greeting opens nothing", QuestEntries(session, data), "arial 2+0");
            session.SawLine(3586, 25, "Shak");
            Check.Str("log: half of the sword Caliburn", QuestEntries(session, data), "arial 2+0, caliburn 1+0");
            session.SawLine(3697, 45, "head bandit");
            Check.Str("log: the eight Talismans and the first by name", QuestEntries(session, data), "arial 2+0, talismans 1+1, caliburn 2+0");
            session.SawLine(3596, 58, "Dorna Ironfist");
            Check.Str("log: Dorna names all eight", QuestEntries(session, data), "arial 2+0, talismans 2+8, caliburn 2+0");

            session.SawLine(3697, 40, "head bandit");
            Check.Str("log: stolen candles do not name the Taper", QuestEntries(session, data), "arial 2+0, talismans 2+8, caliburn 2+0");
            session.SawLine(3723, 60, "Trisch");
            Check.Str("log: Trisch names it, and the candles heard of before stand with it", QuestEntries(session, data),
                "arial 2+0, talismans 2+8, caliburn 2+0, taper 2+0");

            UWQuestLog.Quote quote = session.QuestLog.Entries(data.GameData.Texts)[2].Quotes[0];

            Check.Str("log: a quote's source", quote.Source + " " + quote.Who + " " + quote.Level, "Talk Shak " + (session.World.LevelIndex + 1));
            // The crystal ball of level 1, seen before its entry stands.
            UWGameSession gazer = new UWGameSession(data.GameData, 1);

            gazer.QuestLog.Import(new UWQuestLogRecord(null, null, null, null, true));
            gazer.Quests.Set(UWEndgameRules.TalismanQuestFlag, 8);
            gazer.World.LevelIndex = 0;
            gazer.SawLine(UWGameData.LevelMessageBlock, 2, null);
            gazer.World.LevelIndex = 6;
            Check.Str("log: the crystal ball opens nothing", QuestEntries(gazer, data), "arial 2+0");
            gazer.SawLine(3815, 8, "Tyball");
            Check.Str("log: nor is it quoted before the Void", QuestEntries(gazer, data), "arial 3+0, demon 1+0");
            gazer.World.LevelIndex = gazer.Rules.Levels.Void;
            Check.Str("log: in the Void it is", QuestEntries(gazer, data), "arial 3+0, demon 2+0");

            UWQuestLog.Quote vision = gazer.QuestLog.Entries(data.GameData.Texts)[1].Quotes[1];

            Check.Str("log: as a vision, by the level of the crystal ball", vision.Source + " " + vision.Level, "Vision 1");
            Check.Str("log: a line's page marks and breaks are gone", UWQuestLog.Tidy("One.\\m\n Two__three.\n"), "One. Two three.");
        }

        private const int QuestSwordId = 10;
        private const int QuestRingId = 54;
        private const int QuestTaperId = 147;
        private const int QuestKeyOfLoveId = 226;
        private const int QuestTwoPartKeyId = 230;
        private const int QuestBookId = 310;

        /// <summary>A new game's levels with the Talismans still to burn, its lines kept from the start.</summary>
        private static UWGameSession QuestSession(DataImport data)
        {
            UWGameSession session = UWSaveCodec.Load(data.GameData, null);

            session.Quests.Set(UWEndgameRules.TalismanQuestFlag, 8);

            // The data folder's character has runes, a new one none.
            session.PlayerState.Record.FileUw1.ClearRuneBag();
            session.QuestLog.Import(new UWQuestLogRecord(null, null, null, null, true));

            return session;
        }

        /// <summary>Takes every creature of this whoami out of the levels, as its death does.</summary>
        private static void Kill(UWGameSession session, int whoami)
        {
            foreach (UWLevel level in session.World.Levels.Where(one => one != null))
                foreach (UWTile tile in level.TileData)
                    tile.ObjectsInTile.RemoveAll(item => item is UWNpc creature && creature.WhoAmI == whoami);
        }

        /// <summary>Takes Arial's picture out of her cell, as the traps behind its door do; there is one.</summary>
        private static void FreeArial(UWGameSession session)
        {
            int taken = 0;

            foreach (UWLevel level in session.World.Levels)
                foreach (UWTile tile in level.TileData)
                    taken += tile.ObjectsInTile.RemoveAll(session.Data.Terrain.IsChainedPrincess);

            Check.Int("states: Arial's pictures in the levels", taken, 1);
        }

        private static string QuestStates(UWGameSession session)
        {
            UWQuestFacts facts = new UWQuestFacts(session);

            return string.Join(" ", session.Game.QuestTable.Quests.Select(quest => new { quest.Id, State = quest.StateOf(facts) })
                .Where(quest => quest.State != UWQuestStateEnum.Open).Select(quest => quest.Id.Substring("quest.".Length) + ":" + quest.State));
        }

        private static void LayDown(UWGameSession session, int levelIndex, UWObject item)
        {
            session.World.Levels[levelIndex].GetTile(32, 2).ObjectsInTile.Add(item);
        }

        /// <summary>The three parts of the Key of Infinity stand with their task, which only Smonden's or Garamon's line opens.</summary>
        private static void CheckQuestKeys(DataImport data)
        {
            UWGameSession session = QuestSession(data);

            string Keys()
            {
                UWQuestLog.Entry entry = session.QuestLog.Entries(data.GameData.Texts).FirstOrDefault(one => one.Quest.Id == "quest.infinity");

                return entry == null ? "closed" : string.Join(", ", entry.Parts.Select(part => part.Name + " " + part.State));
            }

            session.SawLine(3801, 5, "Gurstang");
            session.QuestLog.Notes.Note(UWQuestNotes.KindEnum.Held, QuestKeyOfLoveId);
            Check.Str("keys: a key named and one had do not open their task", Keys(), "closed");
            session.SawLine(3611, 47, "Garamon");
            Check.Str("keys: both stand in it, the third is not known", Keys(), "The Key of Truth Named, The Key of Love Found");
            session.SawLine(3799, 30, "Smonden");
            session.Story.KeyOfTruthGiven = true;
            session.Quests.Set(UWEndgameRules.TalismanQuestFlag, 0);
            Check.Str("keys: no key burns with the Talismans", Keys(), "The Key of Truth Found, The Key of Love Found, The Key of Courage Named");
        }

        private static string DeadEnds(UWGameSession session)
        {
            return string.Join(" ", session.QuestLog.DeadEnds().Select(id => id.Substring("help.quests.dead.".Length)));
        }

        private static void CheckQuestNotes(DataImport data)
        {
            UWGameSession session = QuestSession(data);
            UWInventoryModel inventory = session.PlayerState.MakeInventory(() => data, () => session.World.Levels[0]);
            UWObject bag = new UWObject(128);

            bag.Contents.Add(new UWObject(QuestTaperId));
            inventory.Backpack[0] = bag;
            inventory.Backpack[1] = new UWObject(QuestSwordId);
            inventory.Backpack[2] = new UWObject(129);
            inventory.NotifyChanged();
            inventory.RemoveFromBackpack(1);
            session.QuestLog.Notes.Note(UWQuestNotes.KindEnum.Destroyed, QuestBookId);
            session.QuestLog.Notes.Note(UWQuestNotes.KindEnum.Event, UWShrineRules.CupMantraEvent);
            session.QuestLog.Notes.Note(UWQuestNotes.KindEnum.Recognised, QuestTaperId);

            string[] notes = session.QuestLog.Notes.Export();

            Check.Str("notes: the story's things carried, one in a bag and one given away, a burned Talisman and an event",
                string.Join("|", notes), "Held 10|Held 147|Destroyed 310|Event 2|Recognised 147");
            Check.Str("notes: read back as written", string.Join("|", UWQuestNotes.Import(notes).Export()), string.Join("|", notes));
            Check.Int("notes: what cannot be read is left out",
                UWQuestNotes.Import(new[] { "", null, "Held", "Held x", "Lost 10", "7 10", "Held 10 11", "Held 54" }).Export().Length, 1);
            Check.Int("notes: a file without them", UWQuestNotes.Import(null).Export().Length, 0);

            session.SawLine(3596, 58, "Dorna Ironfist");

            Check.Str("log: the things by name, found and burned", string.Join(" ", session.QuestLog.Entries(data.GameData.Texts)
                .Single(entry => entry.Quest.Id == "quest.talismans").Parts.Select(part => part.State)),
                "Destroyed Found Named Named Named Named Found Named");
        }

        /// <summary>A text taken to be shown counts as seen, whoever shows it.</summary>
        private static void CheckQuestReading(DataImport data)
        {
            UWGameSession session = QuestSession(data);
            string book = session.Look.ReadBook(113);
            string writing = session.Look.ReadWriting(370, 142);
            string none = session.Look.ReadWriting(370, 100000) + session.Look.ReadWriting(-1, 142);

            Check.Bool("reading: a book's text and a writing with its lead-in", book.Length > 10 && writing.Length > 10, true);
            Check.Str("reading: a number without a text is none", none, string.Empty);
            Check.Str("reading: both are seen, nothing else", string.Join("|", session.QuestLog.SeenLines.Lines.Select(line => line.Block + ":" + line.Index)),
                "3:113|8:142");
        }

        /// <summary>All the log keeps goes into a save and comes back at once; a cleared one knows nothing.</summary>
        private static void CheckQuestRecord(DataImport data)
        {
            string Kept(UWQuestLogRecord record) => string.Join("|", record.SeenLines) + "/" + string.Join("|", record.Notes) + "/"
                + string.Join("|", record.Ticks) + "/" + string.Join("|", record.Texts) + "/" + (record.IsFromStart ? "start" : string.Empty);

            UWGameSession session = QuestSession(data);

            session.SawLine(3674, 2, "Ironwit");
            session.QuestLog.Notes.Note(UWQuestNotes.KindEnum.Held, QuestSwordId);
            session.QuestLog.Marks.SetTicked("quest.ironwit", true);
            session.QuestLog.Marks.SetNote("quest.ironwit", "flies");

            UWQuestLogRecord record = session.QuestLog.Export();
            string before = Kept(record);

            session.QuestLog.Clear();

            string cleared = Kept(session.QuestLog.Export());

            session.QuestLog.Import(record);
            Check.Str("record: kept, cleared and read back", before + " " + cleared + " " + (Kept(session.QuestLog.Export()) == before),
                "3674 " + (session.World.LevelIndex + 1) + " 2 Ironwit/Held 10/quest.ironwit/quest.ironwit flies/start //// True");
            session.QuestLog.Import(new UWQuestLogRecord(null, null, null, null));
            Check.Str("record: a file without them", Kept(session.QuestLog.Export()), "////");
        }

        /// <summary>A save without lines kept, as one made before the log or by the original: its dreams by quest flag 37.</summary>
        private static void CheckQuestDreams(DataImport data)
        {
            string Dreamt(int flags, bool isTyballDead)
            {
                UWGameSession session = QuestSession(data);

                session.Quests.Set(UWPlayerRecordUw1.DreamQuestFlag, flags);

                if (isTyballDead)
                    Kill(session, 231);

                session.QuestLog.NoteSaved();

                return QuestEntries(session, data);
            }

            Check.Str("dreams: none dreamt, nor by the first alone", Dreamt(0, false) + " | " + Dreamt(1, false), "arial 2+0 | arial 2+0");
            Check.Str("dreams: the second tells of the Talismans", Dreamt(3, false), "arial 2+0, talismans 2+0");
            Check.Str("dreams: Tyball's brother's, dreamt once its bit is gone", Dreamt(4, true) + " | " + Dreamt(0, true),
                "arial 2+0 | arial 2+0, bones 3+0, demon 2+0");
            Check.Str("dreams: the volcano's bit means it waits", Dreamt(8, false), "arial 2+0");

            UWGameSession twice = QuestSession(data);

            twice.SawLine(TalismanDreamBlock, 2, null);
            twice.Quests.Set(UWPlayerRecordUw1.DreamQuestFlag, 3);
            twice.QuestLog.NoteSaved();
            twice.QuestLog.NoteSaved();
            Check.Int("dreams: a line seen before stands once", twice.QuestLog.SeenLines.Lines.Count, 2);
        }

        /// <summary>A game begun before the lines were kept: what it knows is done stands in the log without a line, the rest
        /// appears as ever; a game whose lines are kept from the start shows nothing untold.</summary>
        private static void CheckQuestOlderSave(DataImport data)
        {
            string Shown(bool isFromStart)
            {
                UWGameSession session = QuestSession(data);

                session.QuestLog.Import(new UWQuestLogRecord(null, null, null, null, isFromStart));
                session.Quests.Set(UWSpecialDeaths.RodricQuestFlag, 1);

                return QuestEntries(session, data);
            }

            Check.Str("older save: a task done is listed, without a line", Shown(true) + " | " + Shown(false), "arial 2+0 | arial 2+0, rodrick 0+0");

            UWGameSession fresh = UWSaveCodec.Load(data.GameData, null);
            UWPlayerRecordUw1 made = fresh.PlayerState.Record.FileUw1;
            bool before = fresh.QuestLog.IsFromStart;

            fresh.PlayerState.Record.Replace(null);
            fresh.PlayerState.Record.Replace(made, true);
            Check.Str("older save: a character just made is none, and what is kept of him says so", before + " " + fresh.QuestLog.IsFromStart + " "
                + fresh.QuestLog.Export().IsFromStart, "False True True");
        }

        /// <summary>The second dream's speech, string block 0xC19.</summary>
        private const int TalismanDreamBlock = 0xC19;

        /// <summary>Talismans carried that no line has named: in the open entry once the game calls them by their name.</summary>
        private static void CheckQuestThings(DataImport data)
        {
            UWGameSession session = QuestSession(data);
            UWInventoryModel inventory = session.PlayerState.MakeInventory(() => data, () => session.World.Levels[0]);

            string Things(UWGameTexts texts = null)
            {
                UWQuestLog.Entry entry = session.QuestLog.Entries(texts ?? data.GameData.Texts).SingleOrDefault(one => one.Quest.Id == "quest.talismans");

                return entry == null ? "closed" : string.Join(" ", entry.Parts.Select(part => part.Name + ":" + part.State));
            }

            inventory.Backpack[0] = new UWObject(QuestRingId);
            inventory.Backpack[1] = new UWObject(QuestTaperId);
            UWLoreCheck.Identify(inventory.Backpack[1], data.GameData.CommonObjectProperties);
            inventory.NotifyChanged();

            string before = Things();

            session.SawLine(TalismanDreamBlock, 3, null);

            string open = Things();

            session.ItemDescriptions.DescribeItem(inventory.Backpack[0], 0, UWLoreCheck.ResultUnknown);

            string plain = Things();

            session.ItemDescriptions.DescribeItem(inventory.Backpack[0], 0, UWLoreCheck.ResultNamed);
            Check.Str("things: a found one opens nothing; the recognised one is listed, an iron ring only once it is the Ring of Humility",
                before + " | " + open + " | " + (plain == open) + " | " + Things(),
                "closed | The Taper of Sacrifice:Found | True | The Taper of Sacrifice:Found The Ring of Humility:Found");

            session.Story.CupOfWonderFound = true;
            Check.Str("things: the Cup of Wonder without the Lore check, only its song brings it", Things(),
                "The Taper of Sacrifice:Found The Cup of Wonder:Found The Ring of Humility:Found");
            session.Story.CupOfWonderFound = false;

            session.QuestLog.Notes.Note(UWQuestNotes.KindEnum.Destroyed, QuestBookId);
            Check.Str("things: one burned unnamed is listed too", Things().Split(' ')[3], "Honesty:Destroyed");
            CheckQuestThingNames(data, Things);
        }

        /// <summary>A game-text pack's names stand in its name format: the log shows them with the grammar's article, one without
        /// the format as it stands. Made-up names.</summary>
        private static void CheckQuestThingNames(DataImport data, Func<UWGameTexts, string> things)
        {
            string folder = Path.Combine(Path.GetTempPath(), "UWSelfCheck-quests-" + Environment.ProcessId);

            try
            {
                Directory.CreateDirectory(folder);

                string german = Path.Combine(folder, "de.strings.tsv");

                File.WriteAllText(german, "1\t262\tnd:Wumpel der Probe.\\n\n1\t263\tfd:Zirbe der Probe.\\n\n1\t270\tdas Murkel.\\n\n");

                UWGameData laid = new UWGameData(data.GameData.DataPath, german, UWGameProfiles.Uw1);

                Check.Str("things: a pack's names with their article, not their format", things(laid.Texts),
                    "Das Wumpel der Probe:Destroyed Die Zirbe der Probe:Found Das Murkel:Found");
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
        }

        private static void CheckQuestMarks(DataImport data)
        {
            UWGameSession session = QuestSession(data);

            string Dwarf()
            {
                UWQuestLog.Entry entry = session.QuestLog.Entries(data.GameData.Texts).Single(one => one.Quest.Id == "quest.ironwit");

                return entry.State + (entry.CanTick ? entry.IsTicked ? " ticked" : " to tick" : " by the game");
            }

            session.SawLine(3674, 2, "Ironwit");

            string states = Dwarf();

            session.QuestLog.Marks.SetTicked("quest.ironwit", true);
            states += ", " + Dwarf();
            session.QuestLog.Marks.SetTicked("quest.ironwit", false);
            states += ", " + Dwarf();
            Kill(session, 90);
            states += ", " + Dwarf();
            session.QuestLog.Marks.SetTicked("quest.ironwit", true);
            states += ", " + Dwarf();
            Check.Str("marks: a task ticked off and given back, one no longer possible too", states,
                "Open to tick, Done ticked, Open to tick, Lost to tick, Done ticked");
            Kill(session, 23);
            session.QuestLog.Marks.SetTicked("quest.judy", true);
            Check.Str("marks: a tick does not make the game winnable", DeadEnds(session), "judy");
            session.SawLine(3674, 33, "Ironwit");
            Check.Str("marks: what the game knows as done is not the player's to give back", Dwarf(), "Done by the game");

            // Every task open and ticked: only those without a trace in the save take it.
            UWGameSession every = QuestSession(data);

            foreach (UWQuest quest in UWGameProfiles.Uw1.QuestTable.Quests)
            {
                every.QuestLog.Marks.SetTicked(quest.Id, true);

                if (quest.Lines.Count > 0)
                    every.SawLine(quest.Lines[0].Block, quest.Lines[0].Index, null);
            }

            Check.Str("marks: the tasks the player may tick off", string.Join(" ", every.QuestLog.Entries(data.GameData.Texts)
                .Where(entry => entry.IsTicked && entry.State == UWQuestStateEnum.Done).Select(entry => entry.Quest.Id.Substring("quest.".Length))),
                "murgo morlock derek ironwit ossikka rawstag stew boots zanium vilus candelabra tombs");

            UWQuestMarks marks = new UWQuestMarks();

            marks.SetTicked("quest.tombs", true);
            marks.SetTicked("quest.arial", true);
            marks.SetNote("quest.tombs", "North done,\n s\u00fcd  open ");
            marks.SetNote("quest.judy", " ");
            marks.SetNote("quest.arial", "gone");
            marks.SetNote("quest.arial", "");

            string written = string.Join("|", marks.ExportTicks()) + "/" + string.Join("|", marks.ExportNotes());
            UWQuestMarks read = UWQuestMarks.Import(marks.ExportTicks(), marks.ExportNotes());

            Check.Str("marks: for UWR.json, a blank note left out", written, "quest.arial|quest.tombs/quest.tombs North done,\n s\u00fcd  open ");
            Check.Str("marks: read back as written", string.Join("|", read.ExportTicks()) + "/" + string.Join("|", read.ExportNotes()), written);
            Check.Bool("marks: a blank note is none", marks.HasNote("quest.judy"), false);
            Check.Int("marks: what cannot be read is left out", UWQuestMarks.Import(new[] { "", null }, new[] { null, "", "quest.judy", " x" }).ExportNotes().Length
                + UWQuestMarks.Import(null, null).ExportTicks().Length, 0);
        }

        private static void CheckQuestStates(DataImport data)
        {
            Check.Str("states: a new game has all tasks open", QuestStates(QuestSession(data)), string.Empty);

            // Whom the task needs, and the line that closes it.
            (string Id, int Whoami, int Line)[] people =
            {
                ("caliburn", 2, 124), ("murgo", 14, 58), ("morlock", 13, 16), ("derek", 138, 22), ("ironwit", 90, 33),
                ("ossikka", 16, 59), ("stew", 17, 33), ("boots", 6, 53), ("zanium", 161, 78), ("vilus", 191, 38), ("candelabra", 184, 7)
            };
            List<string> wrong = new List<string>();

            foreach ((string id, int whoami, int line) in people)
            {
                UWGameSession session = QuestSession(data);
                bool endsGame = id == "caliburn";

                Kill(session, whoami);

                string dead = QuestStates(session);

                session.SawLine(0xE00 + whoami, line, id);

                string closed = QuestStates(session);

                if (dead != (endsGame ? "demon:Lost talismans:Lost caliburn:Lost" : id + ":Lost") || closed != id + ":Done")
                    wrong.Add(id + " dead [" + dead + "] closed [" + closed + "]");
            }

            Check.Str("states: lost with its person's death, done with the closing line, whoever is dead", string.Join(", ", wrong), string.Empty);

            // Judy's key appears in the lava: her task ends when it is taken out.
            UWGameSession judy = QuestSession(data);

            Kill(judy, 23);

            string judyDead = QuestStates(judy);

            LayDown(judy, 4, new UWObject(QuestKeyOfLoveId));

            string keyLies = QuestStates(judy);

            judy.QuestLog.Notes.Note(UWQuestNotes.KindEnum.Held, QuestKeyOfLoveId);
            Check.Str("states: Judy's task is lost with her, open again while her key lies there, done once it was had",
                judyDead + " [" + keyLies + "] " + QuestStates(judy), "demon:Lost judy:Lost talismans:Lost [] judy:Done");

            (string Expected, Action<UWGameSession> Do)[] steps =
            {
                ("arial:Done", FreeArial),
                ("wizard:Done medallion:Done maze:Done", session => Kill(session, 231)),
                ("medallion:Done", session => session.SawLine(3804, 10, "guard")),
                ("maze:Done", session => session.SawLine(3815, 1, "Tyball")),
                ("orb:Done", session => session.Story.OrbDestroyed = true),
                ("bones:Done", session => { session.Story.GaramonBuried = true; session.Story.TalismansDestroyable = true; }),
                ("talismans:Done", session => session.Quests.Set(UWEndgameRules.TalismanQuestFlag, 0)),
                ("talismans:Done", session => session.Quests.Set(UWEndgameRules.TalismanQuestFlag, UWEndgameRules.TalismansAfterVictory)),
                ("infinity:Done courage:Done judy:Done", session => session.QuestLog.Notes.Note(UWQuestNotes.KindEnum.Held, 231)),
                ("truth:Done", session => session.Story.KeyOfTruthGiven = true),
                ("courage:Done", session => session.QuestLog.Notes.Note(UWQuestNotes.KindEnum.Held, 227)),
                ("golem:Done", session => session.QuestLog.Notes.Note(UWQuestNotes.KindEnum.Held, 55)),
                ("taper:Done", session => session.QuestLog.Notes.Note(UWQuestNotes.KindEnum.Held, 151)),
                ("morlock:Lost", session => session.SawLine(3774, 26, "Bronus")),
                ("song:Done mantra:Done", session => session.Story.CupOfWonderFound = true),
                ("mantra:Done", session => session.QuestLog.Notes.Note(UWQuestNotes.KindEnum.Event, UWShrineRules.CupMantraEvent)),
                ("vas:Done", session => session.PlayerState.Record.FileUw1.SetRune((int)UWRune.Vas)),
                ("rodrick:Done", session => session.Quests.Set(11, 1)),
                ("mines:Done", session => session.Quests.Set(4, 1)),
                (string.Empty, session => session.Quests.Set(32, 2)),
                ("knights:Done", session => session.Quests.Set(32, 3)),
                ("knights:Done plate:Done", session => session.Quests.Set(32, 4)),
                ("knights:Lost plate:Lost", session => Kill(session, 12)),
                ("rawstag:Done", session => session.SawLine(3728, 52, "Rawstag"))
            };

            wrong.Clear();

            foreach ((string expected, Action<UWGameSession> make) in steps)
            {
                UWGameSession session = QuestSession(data);

                make(session);

                if (QuestStates(session) != expected)
                    wrong.Add("[" + QuestStates(session) + "] for [" + expected + "]");
            }

            Check.Str("states: each by the game's own state", string.Join(", ", wrong), string.Empty);
        }

        private static void CheckQuestDeadEnds(DataImport data)
        {
            UWGameSession Dead(int whoami)
            {
                UWGameSession session = QuestSession(data);

                Kill(session, whoami);

                return session;
            }

            Check.Str("dead ends: none in a new game", DeadEnds(QuestSession(data)), string.Empty);
            Check.Str("dead ends: other deaths end nothing", DeadEnds(Dead(231)) + DeadEnds(Dead(12)) + DeadEnds(Dead(27)), string.Empty);

            UWGameSession judy = Dead(23);
            string before = DeadEnds(judy);
            UWObject bag = new UWObject(128);

            bag.Contents.Add(new UWObject(QuestKeyOfLoveId));
            LayDown(judy, 4, bag);
            Check.Str("dead ends: Judy, not with her key in a bag on another level", before + " [" + DeadEnds(judy) + "]", "judy []");

            judy = Dead(23);
            LayDown(judy, 6, new UWObject(QuestTwoPartKeyId));
            before = DeadEnds(judy);
            judy = Dead(23);
            judy.World.Levels[UWEndgameRules.VolcanoLevelIndex].GetTile(UWQuestPlaces.VolcanoWallX, UWQuestPlaces.VolcanoWallY).TileType = UWTile.TileTypeEnum.open;
            Check.Str("dead ends: Judy, not with her key joined to another nor with the volcano open", before + "[" + DeadEnds(judy) + "]", "[]");

            UWGameSession shak = Dead(2);
            before = DeadEnds(shak);
            shak.Quests.Set(UWEndgameRules.TalismanQuestFlag, 7);

            string unknown = DeadEnds(shak);

            shak.QuestLog.Notes.Note(UWQuestNotes.KindEnum.Destroyed, QuestBookId);

            string book = DeadEnds(shak);

            LayDown(shak, 1, new UWObject(QuestSwordId));
            Check.Str("dead ends: Shak, not while an unknown Talisman burned, again when it was the book, not with the sword whole",
                before + " [" + unknown + "] " + book + " [" + DeadEnds(shak) + "]", "shak [] shak []");

            UWGameSession garamon = QuestSession(data);

            garamon.Story.GaramonBuried = true;
            garamon.Story.TalismansDestroyable = true;
            before = DeadEnds(garamon);
            garamon.Story.TalismansDestroyable = false;

            string gone = DeadEnds(garamon);

            garamon.Quests.Set(UWEndgameRules.TalismanQuestFlag, 0);
            Check.Str("dead ends: Garamon's ghost, not once every Talisman has burned", "[" + before + "] " + gone + " [" + DeadEnds(garamon) + "]",
                "[] garamon []");
        }
    }
}
