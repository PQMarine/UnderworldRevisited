#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE MODS A SAVE GAME WAS MADE WITH: the editor's packages applied to the game's files when
    /// it was saved, kept in the save's UWR.json (UWHelpNotes) - the original's files untouched, so the save stays the
    /// DOS game's. A save holds its levels but not the tables, texts and program the packages changed; loaded with other
    /// packages, things in it may not fit (an item whose values a mod raised, a conversation that moved). Loading
    /// compares, and the game says what differs. Only the packages that change the game's files count: a picture pack
    /// changes nothing a save holds.
    ///
    /// A line per package: its id, a TAB, its version, a TAB, its name. A package counts as the same where id and
    /// version are; another version is missing in the one and new in the other.
    /// </summary>
    public static class UWModSaveRecord
    {
        /// <summary>One package as the record holds it.</summary>
        public sealed class Package
        {
            public string Id = string.Empty;

            public string? Version;

            public string? Name;

            public string Key => Id + "\t" + Version;

            /// <summary>As the game names it to the player: the name and the version.</summary>
            public string Shown => (string.IsNullOrEmpty(Name) ? Id : Name) + (string.IsNullOrEmpty(Version) ? string.Empty : " " + Version);
        }

        /// <summary>The record's line of a package.</summary>
        public static string Line(string id, string version, string name)
        {
            return Clean(id) + "\t" + Clean(version) + "\t" + Clean(name);
        }

        private static string Clean(string text)
        {
            return (text ?? string.Empty).Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
        }

        /// <summary>The packages of a record's lines; a line that is none is left out.</summary>
        public static List<Package> Parse(IEnumerable<string> lines)
        {
            List<Package> packages = new List<Package>();

            foreach (string line in lines)
            {
                string[] fields = (line ?? string.Empty).Split('\t');

                if (fields.Length < 2 || fields[0].Length == 0)
                    continue;

                packages.Add(new Package { Id = fields[0], Version = fields[1], Name = fields.Length > 2 ? fields[2] : null });
            }

            return packages;
        }

        /// <summary>What differs between the record of a save and the packages in force now: the saved ones not in force
        /// (missing) and the ones in force not saved with (added), each in its list's order. False where nothing differs.</summary>
        public static bool Compare(List<Package> saved, List<Package> now, out List<Package> missing, out List<Package> added)
        {
            HashSet<string> nowKeys = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> savedKeys = new HashSet<string>(StringComparer.Ordinal);

            foreach (Package entry in now)
                nowKeys.Add(entry.Key);

            foreach (Package entry in saved)
                savedKeys.Add(entry.Key);

            missing = saved.FindAll(package => !nowKeys.Contains(package.Key));
            added = now.FindAll(package => !savedKeys.Contains(package.Key));

            return missing.Count > 0 || added.Count > 0;
        }
    }
}
