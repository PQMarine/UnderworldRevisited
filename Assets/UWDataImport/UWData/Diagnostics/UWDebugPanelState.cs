#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FOLDED SECTIONS OF THE DEBUG PANEL as the settings keep them (UWUserData.DebugFolded): the folded sections'
    /// ids, comma-separated, sorted. An id the report does not know (a section of another game, UW2) is kept, so the
    /// two never undo each other's folds; an empty text folds nothing.
    /// </summary>
    public static class UWDebugFolds
    {
        public const char Separator = ',';

        /// <summary>The folded ids of a stored text (blanks around an id ignored, empty ids dropped).</summary>
        public static HashSet<string> Parse(string stored)
        {
            HashSet<string> folded = new HashSet<string>(StringComparer.Ordinal);

            if (string.IsNullOrEmpty(stored))
                return folded;

            foreach (string part in stored.Split(Separator))
            {
                string id = part.Trim();

                if (id.Length > 0)
                    folded.Add(id);
            }

            return folded;
        }

        /// <summary>The text to store: the ids sorted, so the same folds always write the same text.</summary>
        public static string Format(IEnumerable<string> folded)
        {
            List<string> ids = new List<string>();

            foreach (string id in folded)
            {
                if (!string.IsNullOrEmpty(id) && id.IndexOf(Separator) < 0 && !ids.Contains(id))
                    ids.Add(id);
            }

            ids.Sort(StringComparer.Ordinal);

            return string.Join(Separator.ToString(), ids);
        }

        /// <summary>The stored text with one section folded or unfolded.</summary>
        public static string Toggle(string stored, string id)
        {
            HashSet<string> folded = Parse(stored);

            if (!folded.Remove(id))
                folded.Add(id);

            return Format(folded);
        }
    }

    /// <summary>
    /// A VALUE THAT CHANGED LIGHTS UP BRIEFLY: for the traps and the creature's behaviour, which change between two
    /// looks. Each report is noted with the game's clock; a row whose value differs from what the same row (section and
    /// key) showed in the report before, or a row that is new in a section that was there before, starts its light,
    /// which fades over FadeSeconds by the clock - never by counting frames, so it lasts as long at any frame rate. Live
    /// rows (a position, an age) never light; a log line (UWDebugRowFlags.Log) lights only when it is new. The first
    /// report after Reset lights nothing, so opening the panel does not flash it whole.
    /// </summary>
    public sealed class UWDebugFlash
    {
        /// <summary>How long a light takes to fade, in seconds.</summary>
        public const float FadeSeconds = 1f;

        private struct Seen
        {
            public string Value;

            public float ChangedAt;
        }

        private Dictionary<string, Seen> _seen = new Dictionary<string, Seen>(StringComparer.Ordinal);

        private Dictionary<string, Seen> _next = new Dictionary<string, Seen>(StringComparer.Ordinal);

        private readonly HashSet<string> _sections = new HashSet<string>(StringComparer.Ordinal);

        private readonly HashSet<string> _nextSections = new HashSet<string>(StringComparer.Ordinal);

        private bool _primed;

        /// <summary>Forgets every value: the next report lights nothing (the panel opened again, the
        /// CritterTrace mode switched).</summary>
        public void Reset()
        {
            _seen.Clear();
            _sections.Clear();
            _primed = false;
        }

        private static string Key(UWDebugSection section, UWDebugRow row)
        {
            return section.Id + "/" + row.Key;
        }

        /// <summary>Notes this frame's report at the clock's now; rows no longer in it are forgotten.</summary>
        public void Note(UWDebugReport report, float now)
        {
            _next.Clear();
            _nextSections.Clear();

            foreach (UWDebugSection section in report.Sections)
            {
                bool sectionKnown = _sections.Contains(section.Id);

                _nextSections.Add(section.Id);

                foreach (UWDebugRow row in section.Rows)
                {
                    string key = Key(section, row);
                    Seen seen;
                    bool known = _seen.TryGetValue(key, out seen);
                    float changedAt = known ? seen.ChangedAt : float.NegativeInfinity;

                    if (_primed && !row.Is(UWDebugRowFlags.Live) && !row.Is(UWDebugRowFlags.Sub))
                    {
                        bool isNew = !known && sectionKnown;
                        bool changed = known && !row.Is(UWDebugRowFlags.Log) && seen.Value != row.Value;

                        if (isNew || changed)
                            changedAt = now;
                    }

                    _next[key] = new Seen { Value = row.Value, ChangedAt = changedAt };
                }
            }

            Dictionary<string, Seen> swap = _seen;

            _seen = _next;
            _next = swap;
            _sections.Clear();
            _sections.UnionWith(_nextSections);
            _primed = true;
        }

        /// <summary>How strongly the row lights at the clock's now: 1 when it just changed, fading
        /// linearly to 0 over FadeSeconds.</summary>
        public float Strength(UWDebugSection section, UWDebugRow row, float now)
        {
            Seen seen;

            if (!_seen.TryGetValue(Key(section, row), out seen) || float.IsNegativeInfinity(seen.ChangedAt))
                return 0f;

            float age = now - seen.ChangedAt;

            if (age < 0f || age >= FadeSeconds)
                return age < 0f ? 1f : 0f;

            return 1f - (age / FadeSeconds);
        }
    }

    /// <summary>
    /// THE PANEL'S COLUMNS: two columns of sections side by side when the window is wide enough for both within the
    /// share of it the panel may take, one when narrow; the sections keep their order, the first column taking them
    /// until the split that leaves the taller column lowest.
    /// </summary>
    public static class UWDebugColumns
    {
        /// <summary>How many columns fit: two when both and the gap fit in available, else one.</summary>
        public static int Count(float available, float columnWidth, float gap)
        {
            return available >= (2f * columnWidth) + gap ? 2 : 1;
        }

        /// <summary>
        /// Which column each section goes to (columnOf, 0 or 1), in order: with one column all in the
        /// first; with two the first k sections in the first column, k chosen so the taller column is
        /// as low as it can be (the earlier split on a tie). Returns the taller column's height.
        /// </summary>
        public static float Split(float[] heights, int columns, int[] columnOf)
        {
            int count = heights.Length;
            float total = 0f;

            for (int at = 0; at < count; at++)
                total += heights[at];

            if (columns < 2 || count < 2)
            {
                for (int at = 0; at < count; at++)
                    columnOf[at] = 0;

                return total;
            }

            int bestSplit = count;
            float best = total;
            float first = 0f;

            for (int split = 1; split < count; split++)
            {
                first += heights[split - 1];

                float taller = Math.Max(first, total - first);

                if (taller < best)
                {
                    best = taller;
                    bestSplit = split;
                }
            }

            for (int at = 0; at < count; at++)
                columnOf[at] = at < bestSplit ? 0 : 1;

            return best;
        }
    }
}
