#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT THE CHARACTER HAS LEARNED (GitHub issue 19): the mantras and the spells the manual does not name,
    /// learned in the game instead of looked up, for the help's Mantras and Spells tabs. The first game only.
    ///
    /// LEARNED when the game shows a string that names one (a book or scroll read, a writing looked at, a
    /// line said in a conversation - UWKnowledgeSources, keyed by the string's NUMBER, never by the word:
    /// RA, UN and NO stand in hundreds of strings), or when a mantra is chanted at a shrine or a spell cast.
    /// Some are only HALF known from their text: a riddle (Summon Monster, "Kal ...?"), a spell named
    /// without its runes (Sheet Lightning), Curse read without An and Sanct in the bag. INSAHN comes in
    /// PIECES from the three incense visions, kept in the order seen; the order to chant them in is the
    /// player's puzzle (the visions' times of day), the help never says it. FANLO's book teaches
    /// it only after Gurstang gave the word.
    ///
    /// Kept with each save in our UWR.json (UWHelpNotes) as plain lines - the original's save untouched.
    /// The game in play's is its session's (UWGameSession.Knowledge); a load or a new character brings a new one.
    /// </summary>
    public sealed class UWKnowledge
    {
        public enum SourceEnum
        {
            None,
            Book,
            Writing,
            Talk,
            Chant,
            Cast,
            Vision
        }

        /// <summary>One thing learned: how, and from whom for a conversation.</summary>
        public struct Entry
        {
            public SourceEnum Source;

            public string? Who;
        }

        private readonly Dictionary<int, Entry> _mantras = new Dictionary<int, Entry>();

        private readonly Dictionary<int, Entry> _spells = new Dictionary<int, Entry>();

        private readonly HashSet<int> _halfSpells = new HashSet<int>();

        private readonly List<int> _pieces = new List<int>();

        private readonly HashSet<string> _flags = new HashSet<string>();

        /// <summary>The second game's teachers met: conversation slot, the dungeon level and the name it was held on.</summary>
        private readonly Dictionary<int, Met> _met = new Dictionary<int, Met>();

        /// <summary>Where a teacher was met (the second game's help, UWTrainersUw2).</summary>
        public struct Met
        {
            public int Level;

            public string? Who;
        }

        /// <summary>A conversation with a teacher was held (the second game): the first meeting is kept.</summary>
        public void MetTeacher(int slot, int level, string who)
        {
            if (slot < 0 || _met.ContainsKey(slot))
                return;

            _met[slot] = new Met { Level = level, Who = who };
            Version++;
        }

        /// <summary>Whether the teacher of conversation slot was met, and where.</summary>
        public bool HasMetTeacher(int slot, out Met met) => _met.TryGetValue(slot, out met);

        /// <summary>Counts every change, for whoever caches a view of it.</summary>
        public int Version { get; private set; }

        // ------------------------------------------------- What the game shows

        /// <summary>A string of block block, number index (our numbering, as `uwdump strings` prints it)
        /// was shown; who names the conversation partner, null elsewhere.</summary>
        public void SawString(int block, int index, string? who)
        {
            SourceEnum sourceType = block == UWKnowledgeSources.BookBlock ? SourceEnum.Book
                : block == UWKnowledgeSources.WritingBlock ? SourceEnum.Writing : SourceEnum.Talk;

            foreach (UWKnowledgeSources.Source source in UWKnowledgeSources.Of(block, index))
            {
                switch (source.Kind)
                {
                    case UWKnowledgeSources.KindEnum.Mantra:
                        // FANLO's book means something only once Gurstang has given the word.
                        if (source.Id == UWShrineRules.KeyOfTruthMantra && !_flags.Contains(UWKnowledgeSources.FolanaeFlag))
                            break;

                        LearnMantra(source.Id, sourceType, who);
                        break;

                    case UWKnowledgeSources.KindEnum.Spell:
                        LearnSpell(source.Id, sourceType, who);
                        break;

                    case UWKnowledgeSources.KindEnum.HalfSpell:
                        if (!_spells.ContainsKey(source.Id) && _halfSpells.Add(source.Id))
                            Version++;
                        break;

                    case UWKnowledgeSources.KindEnum.Flag:
                        if (_flags.Add(source.Flag))
                            Version++;
                        break;
                }
            }
        }

        /// <summary>A cutscene was played: an incense vision shows a piece of INSAHN.</summary>
        public void SawCutscene(int cutscene)
        {
            if (UWKnowledgeSources.PieceOf(cutscene) == null || _pieces.Contains(cutscene))
                return;

            _pieces.Add(cutscene);
            Version++;
        }

        /// <summary>A mantra (UWShrineRules' number) was chanted and recognised at a shrine.</summary>
        public void Chanted(int mantra)
        {
            if (mantra < 0 || mantra == UWShrineRules.EmptyMantra)
                return;

            LearnMantra(mantra, SourceEnum.Chant, null);

            // FANLO's plain meaning shows only once it was chanted.
            if (mantra == UWShrineRules.KeyOfTruthMantra && _flags.Add(FanloChantedFlag))
                Version++;
        }

        /// <summary>FANLO was chanted at a shrine (a flag, kept as "f fanlo-chanted").</summary>
        public const string FanloChantedFlag = "fanlo-chanted";

        /// <summary>Whether FANLO was chanted at a shrine - the help then says what it does.</summary>
        public bool ChantedFanlo => _flags.Contains(FanloChantedFlag);

        /// <summary>Whether a flag is set (a lizard word learned from Murgo, UWLizardWords).</summary>
        public bool HasFlag(string flag) => _flags.Contains(flag);

        /// <summary>A rune spell (UWRunicMagic's index) was cast and took effect.</summary>
        public void Cast(int spell)
        {
            LearnSpell(spell, SourceEnum.Cast, null);
        }

        private void LearnMantra(int mantra, SourceEnum source, string? who)
        {
            if (_mantras.ContainsKey(mantra))
                return;

            _mantras[mantra] = new Entry { Source = source, Who = who };
            Version++;
        }

        private void LearnSpell(int spell, SourceEnum source, string? who)
        {
            if (_spells.ContainsKey(spell))
                return;

            _spells[spell] = new Entry { Source = source, Who = who };
            _halfSpells.Remove(spell);
            Version++;
        }

        // ------------------------------------------------- What the help asks

        public bool KnowsMantra(int mantra, out Entry entry)
        {
            return _mantras.TryGetValue(mantra, out entry);
        }

        public enum SpellStateEnum
        {
            Unknown,
            Half,
            Known
        }

        /// <summary>
        /// How well a spell is known. CURSE: its scroll 3:112 says only the name; the pouch beside
        /// it holds An and Sanct - known once the scroll is read AND both runes are in the bag (bag), half
        /// known when read without them. The bag is asked live, not tracked: it says the spell can be cast.
        /// </summary>
        public SpellStateEnum SpellState(int spell, UWPlayerFile bag, out Entry entry)
        {
            if (_spells.TryGetValue(spell, out entry))
                return SpellStateEnum.Known;

            if (spell == UWKnowledgeSources.CurseSpell && _flags.Contains(UWKnowledgeSources.CurseReadFlag))
            {
                entry = new Entry { Source = SourceEnum.Book };

                return bag != null && bag.HasRune(UWRune.An) && bag.HasRune(UWRune.Sanct)
                    ? SpellStateEnum.Known : SpellStateEnum.Half;
            }

            entry = default;

            return _halfSpells.Contains(spell) ? SpellStateEnum.Half : SpellStateEnum.Unknown;
        }

        /// <summary>INSAHN's pieces in the order seen ("IN", "SA", "HN").</summary>
        public List<string> Pieces()
        {
            List<string> pieces = new List<string>();

            foreach (int cutscene in _pieces)
                if (UWKnowledgeSources.PieceOf(cutscene) is string piece)
                    pieces.Add(piece);

            return pieces;
        }

        // ------------------------------------------------- Kept with the save

        /// <summary>The knowledge as lines for UWR.json: "m 7 Book", "m 3 Talk Sir Owen", "s 5 Cast",
        /// "h 38", "p 13", "f folanae", "t 133 1 Geoffrey" (a teacher met: slot, level, name).</summary>
        public string[] Export()
        {
            List<string> lines = new List<string>();

            // SORTED: a dictionary's or a set's order is the runtime's, so the lines come
            // by their number (the flags by their text, ordinal); the pieces keep the order they were seen in.
            foreach (int mantra in Sorted(_mantras.Keys))
                lines.Add(Line("m", mantra, _mantras[mantra]));

            foreach (int spell in Sorted(_spells.Keys))
                lines.Add(Line("s", spell, _spells[spell]));

            foreach (int spell in Sorted(_halfSpells))
                lines.Add("h " + spell);

            foreach (int cutscene in _pieces)
                lines.Add("p " + cutscene);

            foreach (string flag in new SortedSet<string>(_flags, System.StringComparer.Ordinal))
                lines.Add("f " + flag);

            foreach (int slot in Sorted(_met.Keys))
            {
                Met met = _met[slot];

                lines.Add("t " + slot + " " + met.Level + (string.IsNullOrEmpty(met.Who) ? string.Empty : " " + met.Who));
            }

            return lines.ToArray();
        }

        /// <summary>The numbers in ascending order.</summary>
        private static List<int> Sorted(IEnumerable<int> values)
        {
            List<int> sorted = new List<int>(values);

            sorted.Sort();

            return sorted;
        }

        private static string Line(string kind, int id, Entry entry)
        {
            return kind + " " + id + " " + entry.Source + (string.IsNullOrEmpty(entry.Who) ? string.Empty : " " + entry.Who);
        }

        /// <summary>The knowledge of UWR.json's lines; a line it cannot read is left out.</summary>
        public static UWKnowledge Import(string[] lines)
        {
            UWKnowledge knowledge = new UWKnowledge();

            foreach (string line in lines)
            {
                if (string.IsNullOrEmpty(line))
                    continue;

                string[] parts = line.Split(new[] { ' ' }, 4);

                if (parts.Length < 2)
                    continue;

                if (parts[0] == "f")
                {
                    knowledge._flags.Add(parts[1]);
                    continue;
                }

                if (!int.TryParse(parts[1], out int id))
                    continue;

                switch (parts[0])
                {
                    case "h":
                        knowledge._halfSpells.Add(id);
                        break;

                    case "t":
                        int level = 0;

                        if (parts.Length > 2)
                            int.TryParse(parts[2], out level);

                        knowledge._met[id] = new Met { Level = level, Who = parts.Length > 3 ? parts[3] : null };
                        break;

                    case "p":
                        if (UWKnowledgeSources.PieceOf(id) != null && !knowledge._pieces.Contains(id))
                            knowledge._pieces.Add(id);
                        break;

                    case "m":
                    case "s":
                        SourceEnum source = SourceEnum.None;

                        if (parts.Length > 2)
                            System.Enum.TryParse(parts[2], out source);

                        Entry entry = new Entry { Source = source, Who = parts.Length > 3 ? parts[3] : null };

                        if (parts[0] == "m")
                            knowledge._mantras[id] = entry;
                        else
                            knowledge._spells[id] = entry;
                        break;
                }
            }

            return knowledge;
        }
    }
}
