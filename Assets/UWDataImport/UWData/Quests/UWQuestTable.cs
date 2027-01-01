#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE QUEST LOG'S ENTRIES OF A GAME (IUWGameProfile.QuestTable; GitHub issue 35), in the story's order, and what else the
    /// log must know of that game. Each game has a table of its own (UWQuestTableUw1, UWQuestTableUw2); the log itself
    /// (UWQuestLog) knows none of them.
    ///
    /// A line is given by its block and number: 3584 + slot a conversation, 3072 + n a cutscene, 3 the books and scrolls, 8 the
    /// writings. Only what a partner says, never the player's own answers, and no line with a placeholder ("@..."), which only
    /// its conversation can fill (the self-check QuestLog holds the tables to both).
    /// </summary>
    public abstract class UWQuestTable
    {
        /// <summary>A death that leaves the game without its end, and the text that says so. Only what is certain: a wrong
        /// warning is worse than none.</summary>
        public sealed class DeadEnd
        {
            private readonly Func<UWQuestFacts, bool> _isReached;

            internal DeadEnd(string textId, Func<UWQuestFacts, bool> isReached)
            {
                TextId = textId;
                _isReached = isReached;
            }

            public string TextId { get; }

            public bool IsReached(UWQuestFacts facts) => _isReached(facts);
        }

        /// <summary>The things whose own name has to be recognised (UWQuest.Part.NeedsLore).</summary>
        private readonly HashSet<int> _loreThings = new HashSet<int>();

        protected UWQuestTable(IReadOnlyList<UWQuest> quests, IReadOnlyList<DeadEnd> deadEnds, IReadOnlyCollection<int> notedThings)
        {
            Quests = quests;
            DeadEnds = deadEnds;
            NotedThings = notedThings;

            foreach (UWQuest quest in quests)
                foreach (UWQuest.Part part in quest.Parts)
                    if (part.NeedsLore)
                        _loreThings.UnionWith(part.ObjectIds);
        }

        public IReadOnlyList<UWQuest> Quests { get; }

        /// <summary>The deaths after which the game cannot be won; the original says nothing of it.</summary>
        public IReadOnlyList<DeadEnd> DeadEnds { get; }

        /// <summary>The things whose carrying is noted (UWQuestNotes).</summary>
        public IReadOnlyCollection<int> NotedThings { get; }

        /// <summary>The thing has a name of its own, which the game shows only to one who recognises it.</summary>
        internal bool NeedsLore(int objectId) => _loreThings.Contains(objectId);

        /// <summary>The cutscene of this speech block is a dream.</summary>
        internal virtual bool IsDream(int block) => false;

        /// <summary>The save itself tells that this line was shown, without a line kept: for a save made before the lines were
        /// kept, or by the original.</summary>
        internal virtual bool IsToldBySave(UWQuestFacts facts, UWQuest.Line line) => false;
    }
}
