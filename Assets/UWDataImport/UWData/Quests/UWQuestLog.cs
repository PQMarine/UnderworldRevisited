#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE QUEST LOG (GitHub issue 35): the entries of the game's table (UWQuestTable) the player has been told of, each with
    /// the lines seen in the order they were seen. The words are read from the player's own game data when they are shown, so a
    /// translation of the game's texts is quoted too. One per session (UWGameSession.QuestLog).
    ///
    /// Everything the log keeps is here: the lines shown, the notes of what the game does not keep, the player's ticks and
    /// notes. The rules report to it (UWGameSession.SawLine, Notes), a save takes and gives all of it at once (Export,
    /// Import). What belongs to one game stands in that game's table.
    /// </summary>
    public sealed class UWQuestLog
    {
        /// <summary>Where a quote comes from.</summary>
        public enum SourceEnum
        {
            Talk,
            Book,
            Writing,

            /// <summary>A text trap's message: what the crystal ball shows.</summary>
            Vision,
            Opening,
            Dream,
            Scene
        }

        /// <summary>A line of an entry: the game's words, who said them and on which level (0 for none).</summary>
        public readonly struct Quote
        {
            public Quote(string text, SourceEnum source, string? who, int level)
            {
                Text = text;
                Source = source;
                Who = who;
                Level = level;
            }

            public string Text { get; }

            public SourceEnum Source { get; }

            public string? Who { get; }

            public int Level { get; }

            /// <summary>Where the words come from, as the line below them says it.</summary>
            public string SourceText()
            {
                switch (Source)
                {
                    case SourceEnum.Talk: return Level > 0 ? UWText.F("help.quests.talk", Who ?? string.Empty, Level) : Who ?? string.Empty;
                    case SourceEnum.Book: return UWText.F("help.quests.book", Level);
                    case SourceEnum.Writing: return UWText.F("help.quests.writing", Level);
                    case SourceEnum.Vision: return UWText.F("help.quests.vision", Level);
                    case SourceEnum.Scene: return UWText.F("help.quests.scene", Level);
                    case SourceEnum.Opening: return UWText.T("help.quests.opening");
                    default: return UWText.T("help.quests.dream");
                }
            }
        }

        public enum ThingStateEnum
        {
            Named,

            /// <summary>Carried once.</summary>
            Found,

            /// <summary>It has served its end and is no more.</summary>
            Destroyed
        }

        /// <summary>One of an entry's things, by its name in the game.</summary>
        public readonly struct NamedThing
        {
            public NamedThing(string name, ThingStateEnum state, string goneTextId)
            {
                Name = name;
                State = state;
                GoneTextId = goneTextId;
            }

            public string Name { get; }

            public ThingStateEnum State { get; }

            private string GoneTextId { get; }

            /// <summary>The thing and its state in one line.</summary>
            public string Label()
            {
                switch (State)
                {
                    case ThingStateEnum.Found: return UWText.F("help.quests.found", Name);
                    case ThingStateEnum.Destroyed: return UWText.F(GoneTextId, Name);
                    default: return Name;
                }
            }
        }

        /// <summary>An entry as the log shows it.</summary>
        public sealed class Entry
        {
            internal Entry(UWQuest quest, UWQuestStateEnum found, bool isTicked)
            {
                Quest = quest;
                CanTick = quest.MayTick && found != UWQuestStateEnum.Done;
                IsTicked = CanTick && isTicked;
                State = IsTicked ? UWQuestStateEnum.Done : found;
            }

            public UWQuest Quest { get; }

            /// <summary>How the task stands by the game, or done because the player has ticked it off.</summary>
            public UWQuestStateEnum State { get; }

            /// <summary>The save does not tell the end of such a task (UWQuest.MayTick) and its closing line was not seen: the
            /// player may say it is done, also of one that is no longer possible.</summary>
            public bool CanTick { get; }

            public bool IsTicked { get; }

            /// <summary>What was told of it; none for a task done in a save made before the lines were kept.</summary>
            public List<Quote> Quotes { get; } = new List<Quote>();

            /// <summary>The names of the entry's things the player knows of (UWQuest.Part), in the table's order.</summary>
            public List<NamedThing> Parts { get; } = new List<NamedThing>();
        }

        /// <summary>The first string block of the cutscenes' speech, which is the opening's.</summary>
        internal const int FirstCutsceneBlock = 0xC00;

        /// <summary>The first string block of the conversations; a partner's whoami is his block less this.</summary>
        internal const int FirstTalkBlock = 0xE00;

        private readonly UWGameSession _session;

        public UWQuestLog(UWGameSession session)
        {
            _session = session;
        }

        private UWQuestTable Table => _session.Game.QuestTable;

        /// <summary>The game has a table with entries; without one there is nothing to show.</summary>
        public bool HasTable => Table.Quests.Count > 0;

        /// <summary>The lines the game has shown.</summary>
        public UWSeenLines SeenLines { get; private set; } = new UWSeenLines();

        /// <summary>What the log must know and the game does not keep.</summary>
        public UWQuestNotes Notes { get; private set; } = new UWQuestNotes();

        /// <summary>What the player has marked: ticks and notes of their own.</summary>
        public UWQuestMarks Marks { get; private set; } = new UWQuestMarks();

        private bool _wasKeptFromStart;

        /// <summary>The lines were kept from the character's first step on. In a game begun before, or by the original, a task
        /// the game knows is done stands in the log without a line of it: what was told is not known, and it is no longer a
        /// hint.</summary>
        public bool IsFromStart => _wasKeptFromStart || _session.PlayerState.Record.IsNewCharacter;

        // ------------------------------------------------- Kept with the save

        /// <summary>Everything the log keeps, for the save's UWR.json.</summary>
        public UWQuestLogRecord Export()
        {
            return new UWQuestLogRecord(SeenLines.Export(), Notes.Export(), Marks.ExportTicks(), Marks.ExportNotes(), IsFromStart);
        }

        /// <summary>Takes over what a save has kept; what cannot be read is left out.</summary>
        public void Import(UWQuestLogRecord record)
        {
            SeenLines = UWSeenLines.Import(record.SeenLines);
            Notes = UWQuestNotes.Import(record.Notes);
            Marks = UWQuestMarks.Import(record.Ticks, record.Texts);
            _wasKeptFromStart = record.IsFromStart;
        }

        /// <summary>Nothing seen, noted or marked: a new character, or a save without our file.</summary>
        public void Clear()
        {
            SeenLines = new UWSeenLines();
            Notes = new UWQuestNotes();
            Marks = new UWQuestMarks();
            _wasKeptFromStart = false;
        }

        // ------------------------------------------------- What it shows

        /// <summary>The entries that have appeared, in the story's order.</summary>
        public List<Entry> Entries(UWGameTexts texts)
        {
            List<Entry> entries = new List<Entry>();
            UWQuestFacts facts = Facts();

            foreach (UWQuest quest in Table.Quests)
            {
                UWQuestStateEnum state = quest.StateOf(facts);

                if (!HasAppeared(quest, facts) && (IsFromStart || state != UWQuestStateEnum.Done))
                    continue;

                Entry entry = new Entry(quest, state, Marks.IsTicked(quest.Id));

                foreach (UWQuest.Line line in quest.Start)
                    Add(entry, texts, new UWSeenLines.Line(line.Block, line.Index, 0, null));

                foreach (UWSeenLines.Line seen in SeenLines.Lines)
                    if (Holds(quest.Lines, seen) || Holds(quest.Additions, seen))
                        Add(entry, texts, seen);

                if (quest.Late != null && quest.Late.IsTime(facts))
                    foreach (UWSeenLines.Line seen in SeenLines.Lines)
                        if (Holds(quest.Late.Lines, seen))
                            Add(entry, texts, seen);

                foreach (UWQuest.Part part in quest.Parts)
                    if (facts.SeenAny(part.Lines) || facts.IsNoted(UWQuestNotes.KindEnum.Recognised, part.ObjectIds) || part.IsPlainlyFound(facts)
                        || part.IsGone(facts))
                        entry.Parts.Add(new NamedThing(NameOf(part, texts), StateOf(part, facts), part.GoneTextId));

                entries.Add(entry);
            }

            return entries;
        }

        /// <summary>A thing by its object's name, or its own name as the language's grammar puts it on a label (IUWGrammar.LiteralLabel): a game-text pack
        /// writes it in its name format, the article is the grammar's.</summary>
        private static string NameOf(UWQuest.Part part, UWGameTexts texts)
        {
            if (!(part.Name is UWQuest.Line own))
                return UWText.Capitalised(texts.ObjectName(part.ObjectIds[0], article: true));

            string name = (texts.Block(own.Block, own.Index) ?? string.Empty).Trim().TrimEnd('.');

            return texts.Grammar.LiteralLabel(name);
        }

        /// <summary>The text ids of the deaths after which the game cannot be won, none while it can. Asked of the game, not of
        /// the entries: the player need not have heard what the dead was needed for.</summary>
        public List<string> DeadEnds()
        {
            List<string> reached = new List<string>();
            UWQuestFacts facts = Facts();

            foreach (UWQuestTable.DeadEnd end in Table.DeadEnds)
                if (end.IsReached(facts))
                    reached.Add(end.TextId);

            return reached;
        }

        /// <summary>The game as it stands now, what is carried and what the save tells noted before.</summary>
        private UWQuestFacts Facts()
        {
            NoteCarried();
            NoteSaved();

            return new UWQuestFacts(_session);
        }

        // ------------------------------------------------- What it notes by itself

        /// <summary>Takes the lines the save itself tells of as seen (UWQuestTable.IsToldBySave). Asked when a save is read too,
        /// so that they stand before what is heard later.</summary>
        public void NoteSaved()
        {
            UWQuestFacts facts = new UWQuestFacts(_session);

            foreach (UWQuest quest in Table.Quests)
            {
                NoteSaved(quest.Lines, facts);
                NoteSaved(quest.Additions, facts);
            }
        }

        private void NoteSaved(IReadOnlyList<UWQuest.Line> lines, UWQuestFacts facts)
        {
            foreach (UWQuest.Line line in lines)
                if (Table.IsToldBySave(facts, line))
                    SeenLines.Saw(line.Block, line.Index, 0, null);
        }

        /// <summary>Notes the story's things among the carried ones, and which of them with a name of their own are recognised (by
        /// the Name Enchantment spell too, and in a save made before the notes); after every change of the inventory, whether the
        /// log is switched on or not.</summary>
        public void NoteCarried()
        {
            if (Table.NotedThings.Count == 0 || _session.PlayerState.Inventory == null)
                return;

            foreach (UWObject item in _session.PlayerState.Inventory.EnumerateAll())
                foreach (int thing in Table.NotedThings)
                    if (item.ID == thing)
                    {
                        Notes.Note(UWQuestNotes.KindEnum.Held, thing);

                        if (Table.NeedsLore(thing) && UWLoreCheck.IsNamed(item, _session.Data?.CommonObjectProperties))
                            Notes.Note(UWQuestNotes.KindEnum.Recognised, thing);
                    }
        }

        // ------------------------------------------------- The entries' parts

        private static ThingStateEnum StateOf(UWQuest.Part part, UWQuestFacts facts)
        {
            return part.IsGone(facts) ? ThingStateEnum.Destroyed
                : facts.Had(part.ObjectIds) || part.IsPlainlyFound(facts) ? ThingStateEnum.Found : ThingStateEnum.Named;
        }

        private static bool HasAppeared(UWQuest quest, UWQuestFacts facts)
        {
            if (quest.Start.Count > 0 || facts.SeenAny(quest.Lines))
                return true;

            foreach (UWQuest.Part part in quest.Parts)
                if (part.OpensEntry && facts.SeenAny(part.Lines))
                    return true;

            return false;
        }

        private static bool Holds(IReadOnlyList<UWQuest.Line> lines, in UWSeenLines.Line seen)
        {
            foreach (UWQuest.Line line in lines)
                if (line.Block == seen.Block && line.Index == seen.Index)
                    return true;

            return false;
        }

        private void Add(Entry entry, UWGameTexts texts, in UWSeenLines.Line line)
        {
            string text = Tidy(texts.Block(line.Block, line.Index));

            if (text.Length > 0)
                entry.Quotes.Add(new Quote(text, SourceOf(line.Block), line.Who ?? PartnerOf(line.Block, texts), line.Level));
        }

        /// <summary>Who speaks a conversation's lines, for one the save tells of without the speaker; null for other blocks.</summary>
        private static string? PartnerOf(int block, UWGameTexts texts)
        {
            return block >= FirstTalkBlock ? texts.PartnerName(UWConversations.GetPartnerNameIndex(block - FirstTalkBlock)) : null;
        }

        /// <summary>A game string as running text: its page marks and line breaks gone.</summary>
        public static string Tidy(string? raw)
        {
            string text = UWTextLayout.CleanText((raw ?? string.Empty).Replace("\\m", " ").Replace("\\p", " ").Replace("\\n", " ").Replace('\r', ' ').Replace('\n', ' '));

            while (text.Contains("  "))
                text = text.Replace("  ", " ");

            return text.Trim();
        }

        private SourceEnum SourceOf(int block)
        {
            if (block >= FirstTalkBlock)
                return SourceEnum.Talk;

            if (block >= FirstCutsceneBlock)
                return block == FirstCutsceneBlock ? SourceEnum.Opening : Table.IsDream(block) ? SourceEnum.Dream : SourceEnum.Scene;

            return block == UWKnowledgeSources.BookBlock ? SourceEnum.Book
                : block == UWGameData.LevelMessageBlock ? SourceEnum.Vision : SourceEnum.Writing;
        }
    }
}
