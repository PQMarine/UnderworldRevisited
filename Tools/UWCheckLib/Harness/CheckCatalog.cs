using System;
using System.Collections.Generic;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// One group of expectations: a name for the command line, tags to select groups by, whether
    /// it needs the game data at all, whether it changes the loaded world (the runner reloads the
    /// game state afterwards), and the body.
    ///
    /// Tags in use: env (depends on the installation, not on a rule), meta (the source tree),
    /// original (pins a number of UW.EXE; a mod validator skips these), and one per domain.
    /// </summary>
    public sealed class CheckEntry
    {
        public string Name;
        public string[] Tags = Array.Empty<string>();
        public bool NeedsData;
        public bool MutatesData;
        public Action<CheckContext> Run;

        public bool HasTag(string tag)
        {
            foreach (string ownTag in Tags)
                if (string.Equals(ownTag, tag, StringComparison.OrdinalIgnoreCase))
                    return true;

            return false;
        }
    }

    /// <summary>An ordered list of groups; the order is the order they run in.</summary>
    public sealed class CheckCatalog
    {
        public readonly List<CheckEntry> Entries = new List<CheckEntry>();

        public CheckEntry Add(string name, Action<CheckContext> run, bool needsData = false, params string[] tags)
        {
            CheckEntry entry = new CheckEntry { Name = name, Run = run, NeedsData = needsData, Tags = tags ?? Array.Empty<string>() };

            Entries.Add(entry);

            return entry;
        }

        public CheckEntry Find(string name)
        {
            foreach (CheckEntry entry in Entries)
                if (string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase))
                    return entry;

            return null;
        }
    }
}
