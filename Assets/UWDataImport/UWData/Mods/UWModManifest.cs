#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A MOD'S mod.json (Docs/WIDESCREEN-WEAPONS-PLAN.md 4.1, Docs/MOD-SUPPORT-PLAN.md 3.1). Two kinds share the name:
    ///
    ///   - OURS: id, name, version, author, kind ("pictures", ...), games (["uw1"]), licence, credit,
    ///     requires (ids, each with an optional lowest version: "author.mod >= 1.0");
    ///   - THE EDITOR'S MOD FORMAT 2 (.uwmod, the Underworld Editor (Avalonia), its
    ///     docs/mod-format.md): "format": 2, id, name, version, authors, "game": "uw1", files (each a
    ///     delta against one exact original, applied by a later step). It names no requirements.
    ///
    /// THE ID: lower case letters, digits, '-' and '.', by convention author.mod-name, the same over
    /// versions; a mod without a valid id is not loaded.
    /// </summary>
    public sealed class UWModManifest
    {
        public const string FileName = "mod.json";

        /// <summary>The editor's packages: a zip by this extension, mod format 2.</summary>
        public const string PackageExtension = ".uwmod";

        public const int EditorFormat = 2;

        public string? Id;

        public string? Name;

        public string? Version;

        public List<string> Authors = new List<string>();

        /// <summary>What the mod holds ("pictures", ...); "uwmod" for the editor's packages.</summary>
        public string? Kind;

        /// <summary>The games it is for ("uw1", "uw2"); empty for both.</summary>
        public List<string> Games = new List<string>();

        public string? Licence;

        public string? Credit;

        /// <summary>A few lines about the mod (both formats' "description"); the Mods window shows a readme first.</summary>
        public string? Description;

        /// <summary>The editor's mod format 2.</summary>
        public bool IsEditorPackage;

        /// <summary>The mods it needs, each with its lowest version (null for any).</summary>
        public List<Requirement> Requires = new List<Requirement>();

        public sealed class Requirement
        {
            public string Id = string.Empty;

            public string? LowestVersion;

            public override string ToString()
            {
                return LowestVersion == null ? Id : Id + " >= " + LowestVersion;
            }
        }

        /// <summary>Whether the mod is for this game ("uw1", "uw2"; no games named = both).</summary>
        public bool IsFor(string game)
        {
            if (Games.Count == 0)
                return true;

            foreach (string listed in Games)
            {
                if (string.Equals(listed, game, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        /// <summary>The manifest of a mod.json, null with the reason where it is none.</summary>
        public static UWModManifest? Parse(string json, out string? error)
        {
            Dictionary<string, object?>? parsed = UWJsonReader.TryParseObject(json, out error);

            if (parsed == null)
                return null;

            UWModManifest manifest = new UWModManifest
            {
                Id = UWJsonReader.GetString(parsed, "id"),
                Name = UWJsonReader.GetString(parsed, "name"),
                Version = UWJsonReader.GetString(parsed, "version"),
                Kind = UWJsonReader.GetString(parsed, "kind"),
                Licence = UWJsonReader.GetString(parsed, "licence") ?? UWJsonReader.GetString(parsed, "license"),
                Credit = UWJsonReader.GetString(parsed, "credit"),
                Description = UWJsonReader.GetString(parsed, "description")
            };

            manifest.IsEditorPackage = (int)UWJsonReader.GetNumber(parsed, "format", 0) == EditorFormat;

            if (manifest.IsEditorPackage)
            {
                manifest.Kind = "uwmod";
                manifest.Authors = UWJsonReader.GetStrings(parsed, "authors");
                manifest.Games = UWJsonReader.GetStrings(parsed, "game");
            }
            else
            {
                manifest.Authors = UWJsonReader.GetStrings(parsed, "author");
                manifest.Authors.AddRange(UWJsonReader.GetStrings(parsed, "authors"));
                manifest.Games = UWJsonReader.GetStrings(parsed, "games");

                foreach (string requirementText in UWJsonReader.GetStrings(parsed, "requires"))
                {
                    Requirement? requirement = ParseRequirement(requirementText);

                    if (requirement != null)
                        manifest.Requires.Add(requirement);
                }
            }

            if (manifest.Name == null)
                manifest.Name = manifest.Id;

            return manifest;
        }

        /// <summary>"author.mod" or "author.mod >= 1.0"; null where the id is no id.</summary>
        public static Requirement? ParseRequirement(string text)
        {
            string id = (text ?? string.Empty).Trim();
            string? version = null;
            int at = id.IndexOf(">=", StringComparison.Ordinal);

            if (at >= 0)
            {
                version = id.Substring(at + 2).Trim();
                id = id.Substring(0, at).Trim();
            }

            return IsValidId(id) ? new Requirement { Id = id, LowestVersion = string.IsNullOrEmpty(version) ? null : version } : null;
        }

        /// <summary>
        /// AN EDITOR PACKAGE'S ID (the Underworld Editor writes ids such as "Conversation and item name test.mod", which our own
        /// rule refuses): taken as his format 2 takes it - any text but an empty one, no control character, at most
        /// MaxEditorIdLength characters. Our own format keeps IsValidId's rule.
        /// </summary>
        public static bool IsValidEditorId(string? id)
        {
            if (string.IsNullOrWhiteSpace(id) || id.Length > MaxEditorIdLength)
                return false;

            foreach (char letter in id)
            {
                if (char.IsControl(letter))
                    return false;
            }

            return true;
        }

        /// <summary>The longest id of an editor package taken.</summary>
        public const int MaxEditorIdLength = 200;

        /// <summary>Lower case letters, digits, '-' and '.'; at least one character, none other.</summary>
        public static bool IsValidId(string? id)
        {
            if (string.IsNullOrEmpty(id))
                return false;

            foreach (char letter in id)
            {
                bool ok = (letter >= 'a' && letter <= 'z') || (letter >= '0' && letter <= '9') || letter == '-' || letter == '.';

                if (!ok)
                    return false;
            }

            return true;
        }

        /// <summary>Versions compared part by part as numbers ("1.10" after "1.9"); a part that is no number
        /// counts as 0. Below 0 for the first lower.</summary>
        public static int CompareVersions(string? a, string b)
        {
            string[] partsA = (a ?? "0").Split('.');
            string[] partsB = b.Split('.');
            int parts = Math.Max(partsA.Length, partsB.Length);

            for (int i = 0; i < parts; i++)
            {
                int numberA = i < partsA.Length && int.TryParse(partsA[i].Trim(), out int valueA) ? valueA : 0;
                int numberB = i < partsB.Length && int.TryParse(partsB[i].Trim(), out int valueB) ? valueB : 0;

                if (numberA != numberB)
                    return numberA < numberB ? -1 : 1;
            }

            return 0;
        }
    }
}
