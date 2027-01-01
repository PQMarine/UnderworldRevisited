#nullable enable

using System.Collections.Generic;
using System.Globalization;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE LINES THE GAME HAS SHOWN THE PLAYER, by the string's block and number (our numbering, as `uwdump strings` prints
    /// it): what was said in a conversation, a book or scroll read, a writing looked at, a cutscene's line - each the first
    /// time, with the dungeon level and the speaker. The quest log (UWQuestLog, GitHub issue 35) quotes them. Kept in both
    /// games and whether the log is switched on or not, so a log switched on later knows what came before.
    ///
    /// Only numbers are kept, never the game's words. With each save in our UWR.json (UWQuestLog.Export); a new
    /// character or an older save begins with none.
    /// </summary>
    public sealed class UWSeenLines
    {
        /// <summary>One line shown: where, and by whom for a conversation.</summary>
        public readonly struct Line
        {
            public Line(int block, int index, int level, string? who)
            {
                Block = block;
                Index = index;
                Level = level;
                Who = who;
            }

            public int Block { get; }

            public int Index { get; }

            /// <summary>The dungeon level from 1, 0 before the first.</summary>
            public int Level { get; }

            public string? Who { get; }
        }

        private readonly List<Line> _lines = new List<Line>();

        private readonly HashSet<long> _known = new HashSet<long>();

        /// <summary>The lines in the order they were first shown.</summary>
        public IReadOnlyList<Line> Lines => _lines;

        public bool Contains(int block, int index) => _known.Contains(Key(block, index));

        /// <summary>A line was shown; only the first time counts.</summary>
        public void Saw(int block, int index, int level, string? who)
        {
            if (_known.Add(Key(block, index)))
                _lines.Add(new Line(block, index, level, who));
        }

        private static long Key(int block, int index) => ((long)block << 32) | (uint)index;

        // ------------------------------------------------- Kept with the save

        /// <summary>The lines for UWR.json, those of one block, level and speaker that follow each other in one:
        /// "3586 2 57,59 Shak".</summary>
        public string[] Export()
        {
            List<string> texts = new List<string>();

            for (int at = 0; at < _lines.Count; at++)
            {
                Line line = _lines[at];
                string text = Number(line.Block) + " " + Number(line.Level) + " " + Number(line.Index);

                while (at + 1 < _lines.Count && _lines[at + 1].Block == line.Block && _lines[at + 1].Level == line.Level
                    && _lines[at + 1].Who == line.Who)
                    text += "," + Number(_lines[++at].Index);

                texts.Add(string.IsNullOrEmpty(line.Who) ? text : text + " " + line.Who);
            }

            return texts.ToArray();
        }

        /// <summary>The lines of UWR.json; what cannot be read is left out.</summary>
        public static UWSeenLines Import(string[]? texts)
        {
            UWSeenLines seen = new UWSeenLines();

            foreach (string text in texts ?? new string[0])
            {
                string[] parts = (text ?? string.Empty).Split(new[] { ' ' }, 4);

                if (parts.Length < 3 || !TryNumber(parts[0], out int block) || !TryNumber(parts[1], out int level))
                    continue;

                foreach (string number in parts[2].Split(','))
                    if (TryNumber(number, out int index))
                        seen.Saw(block, index, level, parts.Length > 3 ? parts[3] : null);
            }

            return seen;
        }

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

        private static bool TryNumber(string text, out int value)
        {
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }
    }
}
