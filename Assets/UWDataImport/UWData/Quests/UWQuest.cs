#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    public enum UWQuestStateEnum
    {
        Open,
        Done,

        /// <summary>It can no longer be done: whom it needs is dead.</summary>
        Lost
    }

    /// <summary>
    /// ONE ENTRY OF THE QUEST LOG (UWQuestTable): a task and the game's own lines that tell of it, by block and number. It
    /// appears with the first of its Lines the player has seen (UWSeenLines). Its title is ours.
    /// </summary>
    public sealed class UWQuest
    {
        /// <summary>A line of the game's strings: block and number, our numbering.</summary>
        public readonly struct Line
        {
            public Line(int block, int index)
            {
                Block = block;
                Index = index;
            }

            public int Block { get; }

            public int Index { get; }
        }

        /// <summary>Lines of a task that mean something only later: quoted from the moment IsTime tells on, after all
        /// others. The player may have seen them long before, when nothing told what they are about.</summary>
        public sealed class LateLines
        {
            private readonly Func<UWQuestFacts, bool> _isTime;

            internal LateLines(Func<UWQuestFacts, bool> isTime, params Line[] lines)
            {
                _isTime = isTime;
                Lines = lines;
            }

            public IReadOnlyList<Line> Lines { get; }

            internal bool IsTime(UWQuestFacts facts) => _isTime(facts);
        }

        /// <summary>One of several things an entry is about, listed once a line has named it, the player has recognised it, it
        /// was got in a way that leaves no doubt what it is, or it has gone its way.</summary>
        public sealed class Part
        {
            private readonly Func<UWQuestFacts, bool>? _isPlainlyFound;

            private readonly Func<UWQuestFacts, bool>? _isGone;

            internal Part(int[] objectIds, Line[] lines, Func<UWQuestFacts, bool>? isPlainlyFound = null,
                Func<UWQuestFacts, bool>? isGone = null, Line? name = null, bool needsLore = false, bool opensEntry = false,
                string goneTextId = "help.quests.destroyed")
            {
                ObjectIds = objectIds;
                Lines = lines;
                Name = name;
                NeedsLore = needsLore;
                OpensEntry = opensEntry;
                GoneTextId = goneTextId;
                _isPlainlyFound = isPlainlyFound;
                _isGone = isGone;
            }

            /// <summary>The thing by its object ids (one that can be lit has two); none for what is no object.</summary>
            public IReadOnlyList<int> ObjectIds { get; }

            /// <summary>The lines that name it.</summary>
            public IReadOnlyList<Line> Lines { get; }

            /// <summary>A name of its own among the game's strings. Null: it goes by its object's name, which the first look
            /// shows.</summary>
            public Line? Name { get; }

            /// <summary>The game shows that name only to one who recognises the thing.</summary>
            public bool NeedsLore { get; }

            /// <summary>The text that names it once it has served its end (IsGone).</summary>
            public string GoneTextId { get; }

            /// <summary>The lines that name it make the entry appear.</summary>
            public bool OpensEntry { get; }

            /// <summary>The player got it in a way that tells what it is, recognised or not.</summary>
            internal bool IsPlainlyFound(UWQuestFacts facts) => _isPlainlyFound != null && _isPlainlyFound(facts);

            /// <summary>It has served its end and is no more.</summary>
            internal bool IsGone(UWQuestFacts facts) => _isGone != null && _isGone(facts);
        }

        private readonly Func<UWQuestFacts, bool>? _isDone;

        private readonly Func<UWQuestFacts, bool>? _isLost;

        internal UWQuest(string id, Line[] start, Line[] lines, Line[] additions, Func<UWQuestFacts, bool>? isDone, Func<UWQuestFacts, bool>? isLost,
            params Part[] parts)
        {
            Id = id;
            Start = start;
            Lines = lines;
            Additions = additions;
            Parts = parts;
            _isDone = isDone;
            _isLost = isLost;
        }

        /// <summary>A task with lines that mean something only later.</summary>
        internal UWQuest(string id, Line[] start, Line[] lines, Line[] additions, LateLines late, Func<UWQuestFacts, bool>? isDone,
            Func<UWQuestFacts, bool>? isLost)
            : this(id, start, lines, additions, isDone, isLost)
        {
            Late = late;
        }

        /// <summary>A task whose end the save does not tell, only the line its partner closes it with, or nothing at all (no
        /// closing line): the player may tick it off.</summary>
        internal UWQuest(string id, Line[] lines, Line[] additions, Line[] closing, Func<UWQuestFacts, bool>? isLost)
            : this(id, Array.Empty<Line>(), lines, additions, facts => facts.SeenAny(closing), isLost)
        {
            MayTick = true;
        }

        /// <summary>The player may say that the task is done: its end cannot be read from the save, and an older save kept no
        /// lines.</summary>
        public bool MayTick { get; }

        /// <summary>The entry's id, which is its title's text id (UWText).</summary>
        public string Id { get; }

        /// <summary>The lines the entry stands with from the game's first moment, seen or not: the opening may be
        /// skipped.</summary>
        public IReadOnlyList<Line> Start { get; }

        /// <summary>The lines that tell of the task: the first one seen makes the entry appear.</summary>
        public IReadOnlyList<Line> Lines { get; }

        /// <summary>The lines that help with the task but do not name it: quoted once the entry stands, those seen before
        /// it too.</summary>
        public IReadOnlyList<Line> Additions { get; }

        /// <summary>Additions that wait for their time, null for none.</summary>
        public LateLines? Late { get; }

        public IReadOnlyList<Part> Parts { get; }

        /// <summary>How the task stands. A done one stays done, whoever dies afterwards.</summary>
        public UWQuestStateEnum StateOf(UWQuestFacts facts)
        {
            if (_isDone != null && _isDone(facts))
                return UWQuestStateEnum.Done;

            return _isLost != null && _isLost(facts) ? UWQuestStateEnum.Lost : UWQuestStateEnum.Open;
        }

        /// <summary>Some lines of one block.</summary>
        internal static Line[] Of(int block, params int[] indices)
        {
            Line[] lines = new Line[indices.Length];

            for (int at = 0; at < indices.Length; at++)
                lines[at] = new Line(block, indices[at]);

            return lines;
        }

        /// <summary>Lines of several blocks together.</summary>
        internal static Line[] Join(params Line[][] groups)
        {
            List<Line> lines = new List<Line>();

            foreach (Line[] group in groups)
                lines.AddRange(group);

            return lines.ToArray();
        }
    }
}
