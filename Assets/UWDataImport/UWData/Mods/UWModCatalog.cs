#nullable enable

using System;
using System.Collections.Generic;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE MOD FOLDER'S CATALOG (Docs/WIDESCREEN-WEAPONS-PLAN.md 3 and 4.1, Docs/MOD-SUPPORT-PLAN.md). Scans the folder and
    /// one level below it (Mods/Graphics/&lt;mod&gt;/):
    ///
    ///   - a FOLDER with a mod.json, a ZIP with one at its root or in its one top folder, an editor
    ///     PACKAGE (.uwmod, a zip with its mod.json at the root);
    ///   - THE ID is the mod's identity; a mod without a valid one is refused. Two with one id: the
    ///     folder wins over the zip (the artist works in a folder while players have the zip), otherwise
    ///     the later found is refused - each with a line;
    ///   - REQUIRES (after OpenXcom's master): a mod whose requirement is missing, too old or refused is
    ///     not loaded, nor one in a ring; a loaded mod comes after what it requires;
    ///   - THE ORDER as the folder's order.json gives it (UWModOrder, the Mods window writes it), the
    ///     mods it does not name after them alphabetically; a mod switched off there is not loaded and counts as
    ///     missing for what requires it.
    ///
    /// Folder and zip names are free; files of different mods never clash, each is read in its own
    /// container (UWModSource). Nothing is applied here: UWModSet hands the mods to what reads them.
    /// </summary>
    public sealed class UWModCatalog
    {
        /// <summary>One mod found: where it lies and what its mod.json says.</summary>
        public sealed class Entry
        {
            public readonly UWModSource Source;

            public readonly UWModManifest Manifest;

            public string Id => Manifest.Id ?? string.Empty;

            public Entry(UWModSource source, UWModManifest manifest)
            {
                Source = source;
                Manifest = manifest;
            }

            public override string ToString()
            {
                return Manifest.Id + " " + (Manifest.Version ?? "?") + " (" + Path.GetFileName(Source.Location.TrimEnd('/', '\\')) + ")";
            }

            /// <summary>The readme the Mods window shows: a README.md or README.txt at the mod's top (any case),
            /// else mod.json's description, else null. Either cut to ReadmeLimit characters.</summary>
            public string? Readme()
            {
                return Readme(out _);
            }

            /// <summary>The readme, and whether it is Markdown (a README.md - UWMarkdownLite draws it).</summary>
            public string? Readme(out bool markdown)
            {
                markdown = false;

                foreach (string path in Source.ListFiles())
                {
                    if (path.Contains("/"))
                        continue;

                    string name = path.ToLowerInvariant();

                    if (name != "readme.md" && name != "readme.txt" && name != "readme")
                        continue;

                    string? text = Source.ReadAllText(path);

                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        markdown = name == "readme.md";

                        return Cut(text);
                    }
                }

                return string.IsNullOrWhiteSpace(Manifest.Description) ? null : Cut(Manifest.Description);
            }

            private static string Cut(string text)
            {
                text = text.Replace("\r\n", "\n");

                return text.Length > ReadmeLimit ? text.Substring(0, ReadmeLimit) + "\n..." : text;
            }
        }

        /// <summary>
        /// How much of a readme or a description the Mods window shows: the editor's description has no limit, and one text of
        /// Unity's interface holds four corners a letter in 65535 - about 16000 letters.
        /// </summary>
        public const int ReadmeLimit = 10000;

        /// <summary>The mods loaded, in their order.</summary>
        public List<Entry> Loaded { get; } = new List<Entry>();

        /// <summary>What was found but not loaded, each with why ("Name: reason").</summary>
        public List<string> Refused { get; } = new List<string>();

        /// <summary>Things worth a line in the log that refuse nothing.</summary>
        public List<string> Warnings { get; } = new List<string>();

        public string? Folder { get; private set; }

        /// <summary>The folder's order.json (UWModOrder): the load order and the mods switched off.</summary>
        public UWModOrder Order { get; private set; } = new UWModOrder();

        /// <summary>Every mod with a valid mod.json, one per id, in the order the Mods window lists them: as
        /// order.json orders them, the ones it does not name after them alphabetically.</summary>
        public List<Entry> All { get; } = new List<Entry>();

        /// <summary>The mods switched off in order.json.</summary>
        public List<Entry> Disabled { get; } = new List<Entry>();

        /// <summary>What is wrong with something in the folder that is no mod (Broken).</summary>
        public enum BrokenKind
        {
            /// <summary>A zip without a mod.json at its top or in its one top folder.</summary>
            NoManifest,

            /// <summary>A mod.json that is no JSON object.</summary>
            BadManifest,

            /// <summary>A mod.json without a valid id.</summary>
            NoId,

            /// <summary>A zip that cannot be opened.</summary>
            BadZip
        }

        /// <summary>Something in the folder that is no mod, for the Mods window: its name, where it lies, what is wrong.</summary>
        public sealed class Broken
        {
            public string Name = string.Empty;

            public string Location = string.Empty;

            public BrokenKind Kind;

            public string Why = string.Empty;
        }

        /// <summary>Everything in the folder that is no mod, in the order found (the window lists them in red, each
        /// with a hint how to mend it).</summary>
        public List<Broken> BrokenMods { get; } = new List<Broken>();

        private void AddBroken(string name, string location, BrokenKind kind, string why)
        {
            Refused.Add(name + ": " + why);
            BrokenMods.Add(new Broken { Name = name, Location = location, Kind = kind, Why = why });
        }

        /// <summary>The lines of Refused for mods with a valid mod.json (Refuse); the others are Unreadable.</summary>
        private readonly HashSet<string> _modLines = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>What the folder holds that is no mod: no mod.json, a broken one, no valid id, a zip that cannot
        /// be read - by its file or folder name, with why. The Mods window lists them in red.</summary>
        public List<string> Unreadable => Refused.FindAll(line => !_modLines.Contains(line));

        /// <summary>Why a mod of All is not loaded, by id.</summary>
        private readonly Dictionary<string, string> _reasons = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Why a mod is not loaded: switched off, or the reason it was refused; null for a loaded one.</summary>
        public string? ReasonOf(string id)
        {
            return _reasons.TryGetValue(id, out string why) ? why : null;
        }

        /// <summary>Where a mod or a broken one lies, from the mod folder on ("Graphics/wide.zip").</summary>
        public string WhereInFolder(string location)
        {
            if (string.IsNullOrEmpty(location) || string.IsNullOrEmpty(Folder))
                return location;

            string folder = Folder.TrimEnd('/', '\\');

            return location.StartsWith(folder, StringComparison.OrdinalIgnoreCase)
                ? location.Substring(folder.Length).TrimStart('/', '\\').Replace('\\', '/')
                : location;
        }

        /// <summary>Whether a mod is switched off in order.json.</summary>
        public bool IsDisabled(string id)
        {
            return Order.Disabled.Contains(id);
        }

        /// <summary>The catalog of a mod folder (none for a folder that does not exist).</summary>
        public static UWModCatalog Scan(string folder)
        {
            UWModCatalog catalog = new UWModCatalog { Folder = folder };

            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                return catalog;

            List<Entry> found = new List<Entry>();

            catalog.Order = UWModOrder.Read(folder, out string? orderWarning);

            if (orderWarning != null)
                catalog.Warnings.Add(orderWarning);

            catalog.ScanLevel(folder, found, true);
            catalog.Resolve(found);

            return catalog;
        }

        private void ScanLevel(string folder, List<Entry> found, bool descend)
        {
            string[] folders;
            string[] files;

            try
            {
                folders = Directory.GetDirectories(folder);
                files = Directory.GetFiles(folder);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Warnings.Add(folder + ": " + error.Message);
                return;
            }

            Array.Sort(folders, StringComparer.OrdinalIgnoreCase);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            foreach (string subfolder in folders)
            {
                if (File.Exists(Path.Combine(subfolder, UWModManifest.FileName)))
                    Add(UWModSource.Folder(subfolder), found);
                else if (descend)
                    ScanLevel(subfolder, found, false);
            }

            foreach (string file in files)
            {
                string extension = Path.GetExtension(file);

                if (!string.Equals(extension, ".zip", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(extension, UWModManifest.PackageExtension, StringComparison.OrdinalIgnoreCase))
                    continue;

                UWModSource? zip = UWModSource.Zip(file);

                if (zip == null)
                {
                    AddBroken(Path.GetFileName(file), file, BrokenKind.BadZip, "the zip cannot be read");
                    continue;
                }

                Add(zip, found);
            }
        }

        private void Add(UWModSource source, List<Entry> found)
        {
            string name = Path.GetFileName(source.Location.TrimEnd('/', '\\'));
            string? json = source.ReadAllText(UWModManifest.FileName);

            if (json == null)
            {
                AddBroken(name, source.Location, BrokenKind.NoManifest, "no " + UWModManifest.FileName);
                return;
            }

            UWModManifest? manifest = UWModManifest.Parse(json, out string? error);

            if (manifest == null)
            {
                AddBroken(name, source.Location, BrokenKind.BadManifest, UWModManifest.FileName + " " + error);
                return;
            }

            // An editor package's id as its own format takes it (UWModManifest.IsValidEditorId), ours by our rule.
            if (manifest.IsEditorPackage ? !UWModManifest.IsValidEditorId(manifest.Id) : !UWModManifest.IsValidId(manifest.Id))
            {
                AddBroken(name, source.Location, BrokenKind.NoId, manifest.IsEditorPackage
                    ? "no id (any text, no control characters, at most " + UWModManifest.MaxEditorIdLength + " characters)"
                    : "no valid id (lower case letters, digits, '-' and '.')");
                return;
            }

            found.Add(new Entry(source, manifest));
        }

        /// <summary>Duplicates, then the requirements and the order.</summary>
        private void Resolve(List<Entry> found)
        {
            // One per id: a folder before a zip, else the first found.
            Dictionary<string, Entry> byId = new Dictionary<string, Entry>(StringComparer.Ordinal);

            foreach (Entry foundEntry in found)
            {
                if (!byId.TryGetValue(foundEntry.Id, out Entry kept))
                {
                    byId[foundEntry.Id] = foundEntry;
                    continue;
                }

                Entry winner = kept.Source.IsZip && !foundEntry.Source.IsZip ? foundEntry : kept;
                Entry loser = winner == kept ? foundEntry : kept;

                byId[foundEntry.Id] = winner;
                Warnings.Add(foundEntry.Id + ": found twice - " + winner + " used, " + loser + " left out");
            }

            // Every mod in the window's order; the ones switched off out before the requirements.
            All.AddRange(byId.Values);
            All.Sort((a, b) => Order.Compare(a.Id, b.Id));

            Dictionary<string, Entry> alive = new Dictionary<string, Entry>(byId, StringComparer.Ordinal);

            foreach (Entry listedEntry in All)
            {
                if (!Order.Disabled.Contains(listedEntry.Id))
                    continue;

                alive.Remove(listedEntry.Id);
                Disabled.Add(listedEntry);
                _reasons[listedEntry.Id] = "switched off";
            }

            // Requirements: drop what cannot load until nothing changes.
            bool changed = true;

            while (changed)
            {
                changed = false;

                foreach (Entry entry in new List<Entry>(alive.Values))
                {
                    string? why = Missing(entry, alive);

                    if (why == null)
                        continue;

                    alive.Remove(entry.Id);
                    Refuse(entry, why);
                    changed = true;
                }
            }

            // The order: order.json's, the rest alphabetically, each after what it requires; a ring cannot be ordered.
            List<string> ids = new List<string>(alive.Keys);

            ids.Sort(Order.Compare);

            HashSet<string> done = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> visiting = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> inRing = new HashSet<string>(StringComparer.Ordinal);

            foreach (string id in ids)
                Visit(id, alive, done, visiting, inRing);

            foreach (string id in ids)
            {
                if (inRing.Contains(id))
                    Refuse(alive[id], "its requirements form a ring");
            }

            // Loaded may hold a ring's members already (visited before the ring showed): take them out,
            // and then whatever needs a mod that is not loaded.
            Loaded.RemoveAll(entry => inRing.Contains(entry.Id));

            bool dropped = true;

            while (dropped)
            {
                dropped = false;

                HashSet<string> loadedIds = new HashSet<string>(StringComparer.Ordinal);

                foreach (Entry entry in Loaded)
                    loadedIds.Add(entry.Id);

                for (int i = Loaded.Count - 1; i >= 0; i--)
                {
                    foreach (UWModManifest.Requirement requirement in Loaded[i].Manifest.Requires)
                    {
                        if (loadedIds.Contains(requirement.Id))
                            continue;

                        Refuse(Loaded[i], "needs " + requirement + ", which is not loaded");
                        Loaded.RemoveAt(i);
                        dropped = true;
                        break;
                    }
                }
            }
        }

        /// <summary>A mod with a valid mod.json not loaded: its line in Refused and its reason for the window.</summary>
        private void Refuse(Entry entry, string why)
        {
            Refused.Add(entry + ": " + why);
            _modLines.Add(entry + ": " + why);
            _reasons[entry.Id] = why;
        }

        private string? Missing(Entry entry, Dictionary<string, Entry> alive)
        {
            foreach (UWModManifest.Requirement requirement in entry.Manifest.Requires)
            {
                if (requirement.Id == entry.Id)
                    return "it requires itself";

                if (!alive.TryGetValue(requirement.Id, out Entry needed))
                    return "needs " + requirement + (Order.Disabled.Contains(requirement.Id) ? ", which is switched off" : ", which is not loaded");

                if (requirement.LowestVersion != null
                    && UWModManifest.CompareVersions(needed.Manifest.Version, requirement.LowestVersion) < 0)
                    return "needs " + requirement + ", found " + (needed.Manifest.Version ?? "no version");
            }

            return null;
        }

        private void Visit(string id, Dictionary<string, Entry> alive, HashSet<string> done, HashSet<string> visiting,
            HashSet<string> inRing)
        {
            if (done.Contains(id))
                return;

            if (visiting.Contains(id))
            {
                // A ring: every mod still being visited is in it.
                foreach (string member in visiting)
                    inRing.Add(member);

                return;
            }

            visiting.Add(id);

            List<string> needed = new List<string>();

            foreach (UWModManifest.Requirement requirement in alive[id].Manifest.Requires)
                needed.Add(requirement.Id);

            needed.Sort(Order.Compare);

            foreach (string required in needed)
                Visit(required, alive, done, visiting, inRing);

            visiting.Remove(id);
            done.Add(id);

            if (!inRing.Contains(id))
                Loaded.Add(alive[id]);
        }

        /// <summary>Two editor's packages changing the same files: the later one's, the earlier one it gives way to and
        /// the files they share.</summary>
        public sealed class Conflict
        {
            public readonly Entry With;

            public readonly List<string> Files = new List<string>();

            public Conflict(Entry with)
            {
                With = with;
            }
        }

        /// <summary>The conflicts per game, worked out once per scan (the Mods window asks every frame).</summary>
        private readonly Dictionary<string, Dictionary<string, Conflict>> _conflicts = new Dictionary<string, Dictionary<string, Conflict>>(StringComparer.Ordinal);

        /// <summary>
        /// THE CONFLICT OF AN EDITOR'S PACKAGE IN THE CURRENT ORDER (the Mods window shows it after a reorder): the loaded
        /// packages of the game in their order, each with the files its mod.json names; a package naming a file an earlier one
        /// names gives way, as UWModGameFiles refuses it when applying - here at once, from the file lists alone. Null for none.
        /// What only applying shows (another release, a damaged delta) stays the last start's.
        /// </summary>
        public Conflict? ConflictOf(string game, string id)
        {
            if (!_conflicts.TryGetValue(game, out Dictionary<string, Conflict> conflicts))
            {
                conflicts = new Dictionary<string, Conflict>(StringComparer.Ordinal);

                Dictionary<string, Entry> owner = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

                foreach (Entry entry in Loaded)
                {
                    if (!entry.Manifest.IsEditorPackage || !entry.Manifest.IsFor(game))
                        continue;

                    string? json = entry.Source.ReadAllText(UWModManifest.FileName);
                    List<UWModFileChange>? files = json != null ? UWModFileChange.ParseAll(json, game, out _) : null;

                    // A package whose list cannot be read is refused when applied, with its reason.
                    if (files == null)
                        continue;

                    Conflict? conflict = null;

                    foreach (UWModFileChange file in files)
                    {
                        if (!owner.TryGetValue(file.Path, out Entry earlier))
                            continue;

                        if (conflict == null)
                            conflict = new Conflict(earlier);

                        if (earlier == conflict.With)
                            conflict.Files.Add(file.Path);
                    }

                    if (conflict != null)
                    {
                        conflict.Files.Sort(StringComparer.OrdinalIgnoreCase);
                        conflicts[entry.Id] = conflict;
                        continue;
                    }

                    foreach (UWModFileChange file in files)
                        owner[file.Path] = entry;
                }

                _conflicts[game] = conflicts;
            }

            return conflicts.TryGetValue(id, out Conflict found) ? found : null;
        }

        /// <summary>The loaded mods for one game ("uw1", "uw2"), in order.</summary>
        public UWModSet SetFor(string game)
        {
            List<Entry> mods = new List<Entry>();

            foreach (Entry entry in Loaded)
            {
                if (entry.Manifest.IsFor(game))
                    mods.Add(entry);
            }

            return new UWModSet(mods);
        }

        /// <summary>The catalog in a few lines for the log and the debug display.</summary>
        public List<string> Describe()
        {
            List<string> lines = new List<string>();

            lines.Add(Loaded.Count == 0 ? "Mods: none" : "Mods: " + Loaded.Count + " loaded");

            foreach (Entry entry in Loaded)
                lines.Add("  " + entry);

            foreach (string refused in Refused)
                lines.Add("  not loaded: " + refused);

            foreach (string warning in Warnings)
                lines.Add("  " + warning);

            return lines;
        }
    }

    /// <summary>
    /// THE MODS IN FORCE for one game, in their order (Docs/WIDESCREEN-WEAPONS-PLAN.md 4.1): handed to what
    /// reads them (the pictures, later the tables and the editor's packages) and part of the data's identity
    /// - the data is rebuilt when the set changes. Its key names every mod with its version.
    /// </summary>
    public sealed class UWModSet
    {
        public static readonly UWModSet Empty = new UWModSet(new List<UWModCatalog.Entry>());

        public IReadOnlyList<UWModCatalog.Entry> Mods { get; }

        public UWModSet(List<UWModCatalog.Entry> mods)
        {
            Mods = mods;
        }

        /// <summary>"id@version;..." in order - equal for the same mods in the same order.</summary>
        public string Key
        {
            get
            {
                System.Text.StringBuilder key = new System.Text.StringBuilder();

                foreach (UWModCatalog.Entry entry in Mods)
                    key.Append(entry.Id).Append('@').Append(entry.Manifest.Version ?? string.Empty).Append(';');

                return key.ToString();
            }
        }
    }
}
