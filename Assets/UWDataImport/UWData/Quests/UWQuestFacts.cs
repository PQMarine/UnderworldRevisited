#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE GAME AS IT STANDS, for the quest log's questions (UWQuest.StateOf, UWQuestTable.DeadEnds): what was said, who is
    /// still alive in any level, what lies or is carried anywhere, what the notes and the quest flags keep. A look at one
    /// moment: the levels are walked once, at the first question that needs them. What only one game asks stands beside it
    /// under that game's name (UWQuestFactsUw1).
    /// </summary>
    public sealed class UWQuestFacts
    {
        /// <summary>The whoami numbers of the creatures in the levels; null before the walk.</summary>
        private HashSet<int>? _people;

        private readonly HashSet<int> _things = new HashSet<int>();

        private static readonly List<UWMobileRecord> s_noFlights = new List<UWMobileRecord>();

        public UWQuestFacts(UWGameSession session)
        {
            Session = session;
        }

        /// <summary>The game in play, for the questions of one game.</summary>
        internal UWGameSession Session { get; }

        private UWSeenLines SeenLines => Session.QuestLog.SeenLines;

        private UWQuestNotes Notes => Session.QuestLog.Notes;

        /// <summary>One of these lines of the block was shown.</summary>
        public bool Seen(int block, params int[] indices)
        {
            foreach (int index in indices)
                if (SeenLines.Contains(block, index))
                    return true;

            return false;
        }

        internal bool SeenAny(IReadOnlyList<UWQuest.Line> lines)
        {
            foreach (UWQuest.Line line in lines)
                if (SeenLines.Contains(line.Block, line.Index))
                    return true;

            return false;
        }

        /// <summary>Any line of the block was shown: this partner was talked to, this cutscene has run.</summary>
        public bool HasSpoken(int block)
        {
            foreach (UWSeenLines.Line line in SeenLines.Lines)
                if (line.Block == block)
                    return true;

            return false;
        }

        /// <summary>The conversation of this string block has left something in its memory, which every save keeps: the
        /// player has spoken to this partner. That it left nothing proves nothing.</summary>
        internal bool IsRemembered(int block)
        {
            foreach (int word in Session.ConversationMemory?.GetWords(block - UWQuestLog.FirstTalkBlock) ?? Array.Empty<int>())
                if (word != 0)
                    return true;

            return false;
        }

        /// <summary>No level holds the partner of this conversation (by its string block) any more. False while no levels are
        /// read.</summary>
        public bool IsDead(int block)
        {
            HashSet<int> people = _people ?? WalkLevels();

            return Session.World.Levels != null && !people.Contains(block - UWQuestLog.FirstTalkBlock);
        }

        /// <summary>The partner of this conversation (by its string block) stands in a level. False while no levels are
        /// read.</summary>
        public bool IsAlive(int block) => (_people ?? WalkLevels()).Contains(block - UWQuestLog.FirstTalkBlock);

        /// <summary>One of these numbers is noted under the kind (UWQuestNotes).</summary>
        public bool IsNoted(UWQuestNotes.KindEnum kind, IReadOnlyList<int> numbers)
        {
            foreach (int number in numbers)
                if (Notes.Has(kind, number))
                    return true;

            return false;
        }

        /// <summary>One of these things was carried once, or is known to have been destroyed.</summary>
        public bool Had(params int[] objectIds) => Had((IReadOnlyList<int>)objectIds);

        internal bool Had(IReadOnlyList<int> objectIds)
        {
            return IsNoted(UWQuestNotes.KindEnum.Held, objectIds) || IsNoted(UWQuestNotes.KindEnum.Destroyed, objectIds);
        }

        /// <summary>One of these things was had, or is carried or lies in a level, contents included.</summary>
        public bool Exists(params int[] objectIds)
        {
            if (Had(objectIds))
                return true;

            if (_people == null)
                WalkLevels();

            foreach (int id in objectIds)
                if (_things.Contains(id))
                    return true;

            return false;
        }

        /// <summary>No level holds such a thing any more. False while no levels are read.</summary>
        internal bool IsNowhere(Func<UWObject, bool> isWanted)
        {
            if (Session.World.Levels == null)
                return false;

            foreach (UWLevel? level in Session.World.Levels)
                foreach (UWObject item in UWObjectLimitRules.LyingObjects(level))
                    if (isWanted(item))
                        return false;

            return true;
        }

        /// <summary>An event without a trace in the game was noted, by its number in the game's list.</summary>
        public bool Happened(int what) => Notes.Has(UWQuestNotes.KindEnum.Event, what);

        /// <summary>Gathers the creatures and the things; returns the creatures.</summary>
        private HashSet<int> WalkLevels()
        {
            HashSet<int> people = new HashSet<int>();

            _people = people;

            if (Session.PlayerState.Inventory != null)
                foreach (UWObject item in Session.PlayerState.Inventory.EnumerateAll())
                    _things.Add(item.ID);

            if (Session.World.Levels == null)
                return people;

            foreach (UWLevel? level in Session.World.Levels)
            {
                foreach (UWObject item in UWObjectLimitRules.LyingObjects(level))
                {
                    _things.Add(item.ID);

                    if (item is UWNpc creature)
                        people.Add(creature.WhoAmI);
                }

                // A thing that moves stands in no tile: the second game's data has the bottle in the Void among them.
                foreach (UWMobileRecord flight in level?.InFlight ?? s_noFlights)
                    if (flight.Object != null)
                        _things.Add(flight.Object.ID);
            }

            return people;
        }
    }
}
