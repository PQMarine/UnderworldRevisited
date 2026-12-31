#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// ONE FILE A .uwmod CHANGES (the Underworld Editor's mod format 2, docs/mod-format.md "The package"): its path in
    /// the game folder, the original it was made from (null for a file the mod adds), the result, and the delta
    /// in the package that turns one into the other.
    /// </summary>
    public sealed class UWModFileChange
    {
        public string Path = string.Empty;

        public string? BaseSha256;

        public long BaseSize;

        public bool Adds;

        public string? TargetSha256;

        public long TargetSize;

        public string? DeltaPath;

        public string? DeltaSha256;

        /// <summary>The files a .uwmod's mod.json lists, checked against the format's rules, or null with the reason.</summary>
        public static List<UWModFileChange>? ParseAll(string json, string game, out string? error)
        {
            Dictionary<string, object?>? root = UWJsonReader.TryParseObject(json, out error);

            if (root == null)
                return null;

            List<UWModFileChange> files = new List<UWModFileChange>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (object? item in UWJsonReader.GetList(root, "files") ?? new List<object?>())
            {
                if (!(item is Dictionary<string, object?> file))
                {
                    error = "a file entry is no object";

                    return null;
                }

                Dictionary<string, object?>? original = UWJsonReader.GetObject(file, "base");
                Dictionary<string, object?>? target = UWJsonReader.GetObject(file, "target");
                Dictionary<string, object?>? delta = UWJsonReader.GetObject(file, "delta");
                UWModFileChange change = new UWModFileChange
                {
                    Path = UWJsonReader.GetString(file, "path") ?? string.Empty,
                    Adds = original == null,
                    BaseSha256 = original != null ? UWJsonReader.GetString(original, "sha256") : null,
                    BaseSize = original != null ? (long)UWJsonReader.GetNumber(original, "size", -1) : 0,
                    TargetSha256 = target != null ? UWJsonReader.GetString(target, "sha256") : null,
                    TargetSize = target != null ? (long)UWJsonReader.GetNumber(target, "size", -1) : -1,
                    DeltaPath = delta != null ? UWJsonReader.GetString(delta, "path") : null,
                    DeltaSha256 = delta != null ? UWJsonReader.GetString(delta, "sha256") : null
                };

                string? why = Check(change, game);

                if (why != null)
                {
                    error = (change.Path.Length > 0 ? change.Path : "a file") + ": " + why;

                    return null;
                }

                if (!seen.Add(change.Path))
                {
                    error = change.Path + ": listed twice";

                    return null;
                }

                files.Add(change);
            }

            return files;
        }

        /// <summary>
        /// The format's rules for one file (docs/mod-format.md, "Rules"): the game's program or a file under DATA,
        /// CRIT, CUTS or SOUND, '/'-separated, no "..", never UW.CFG; a file the mod adds only under SOUND (the
        /// speech and effects the game opens by number); hashes and sizes given.
        /// </summary>
        private static string? Check(UWModFileChange change, string game)
        {
            string path = change.Path;

            if (string.IsNullOrEmpty(path) || path.Contains("\\") || path.StartsWith("/", StringComparison.Ordinal) || path.Contains(":"))
                return "no path in the game folder";

            foreach (string part in path.Split('/'))
            {
                if (part.Length == 0 || part == "." || part == "..")
                    return "no path in the game folder";
            }

            // The game's program is its profile's (UW2.EXE for the second game, UW.EXE for the first). Every caller passes a
            // profile's ModId.
            IUWGameProfile? profile = UWGameProfiles.ByModId(game);

            if (profile == null)
                return "not for a game of this port";

            string program = profile.Executable;
            bool isProgram = string.Equals(path, program, StringComparison.OrdinalIgnoreCase);
            string? folder = path.Contains("/") ? path.Substring(0, path.IndexOf('/')).ToUpperInvariant() : null;

            if (!isProgram && folder != "DATA" && folder != "CRIT" && folder != "CUTS" && folder != "SOUND")
                return "not a file a mod may change (the program or DATA, CRIT, CUTS, SOUND)";

            if (change.Adds && folder != "SOUND")
                return "a mod adds files only under SOUND";

            if (!change.Adds && (change.BaseSha256 == null || change.BaseSize < 0))
                return "no original named";

            if (change.TargetSha256 == null || change.TargetSize < 0 || change.DeltaPath == null || change.DeltaSha256 == null)
                return "no result or no delta named";

            return null;
        }
    }

    /// <summary>
    /// THE GAME'S FILES WITH THE EDITOR'S PACKAGES APPLIED (Docs/MOD-SUPPORT-PLAN.md): the .uwmod
    /// mods in force for one game, applied to the files extracted from the player's own GOG or Steam image. The
    /// result is a copy beside the extraction (GameData/UW1-mods), which the game then reads as its data - every
    /// reader of the game's files takes it as it is, and the player's installation is never written.
    ///
    ///   - A package is applied whole or not at all: every file's original must match its SHA-256 and size,
    ///     every delta its SHA-256, every result its SHA-256 and size - else the package is refused with the
    ///     reason, as format 2 itself refuses a mod made for another release.
    ///   - Packages apply in the catalog's order. A later one changing a file an earlier one changed finds no
    ///     original of its own and is refused as conflicting with it.
    ///   - The copy is kept while the same packages apply to the same extraction (a marker with the key) and
    ///     made anew when they change; with none applied the extraction itself is the game's data.
    /// </summary>
    public sealed class UWModGameFiles
    {
        /// <summary>The end of a refusal for a file an earlier package changed or added: the Mods window shows those from
        /// the current order itself (UWModCatalog.ConflictOf) and leaves the last start's out.</summary>
        public const string ConflictMark = "the two mods conflict";

        /// <summary>The marker in the copy: the key it was made for.</summary>
        public const string MarkerName = "mods.txt";

        /// <summary>The extraction's own marker (UWGogInstall).</summary>
        public const string ExtractionMarker = "extracted.txt";

        /// <summary>The game folder the game reads: the copy, or the extraction where nothing applied.</summary>
        public string Root { get; private set; } = string.Empty;

        /// <summary>The packages applied, as "id version".</summary>
        public List<string> Applied { get; } = new List<string>();

        /// <summary>The packages not applied, each with why.</summary>
        public List<string> Refused { get; } = new List<string>();

        /// <summary>The files changed or added, '/'-separated.</summary>
        public List<string> Changed { get; } = new List<string>();

        /// <summary>Why the copy could not be made (the extraction is used then), null where it could.</summary>
        public string? Problem { get; private set; }

        /// <summary>
        /// The key of a set of packages over an extraction: the extraction's marker and, per package, its id,
        /// version and the SHA-256 of its mod.json (which names every delta's hash). Equal keys give equal copies.
        /// </summary>
        public static string KeyOf(string extraction, IEnumerable<UWModCatalog.Entry> packages)
        {
            StringBuilder key = new StringBuilder();
            string marker = Path.Combine(extraction, ExtractionMarker);

            key.Append(File.Exists(marker) ? File.ReadAllText(marker).Trim() : "?");

            foreach (UWModCatalog.Entry entry in packages)
            {
                byte[]? manifest = entry.Source.ReadAllBytes(UWModManifest.FileName);

                key.Append('\n').Append(entry.Id).Append(' ').Append(entry.Manifest.Version ?? "?").Append(' ')
                    .Append(manifest != null ? Sha256(manifest) : "?");
            }

            return key.ToString();
        }

        /// <summary>
        /// The game folder with the packages applied: extraction the extracted original (GameData/UW1), copy the
        /// copy's folder (GameData/UW1-mods), game "uw1" or "uw2". Never throws; Problem says what went wrong.
        /// </summary>
        public static UWModGameFiles Build(string extraction, string copy, IList<UWModCatalog.Entry> packages, string game)
        {
            UWModGameFiles result = new UWModGameFiles { Root = extraction };

            if (packages.Count == 0)
                return result;

            try
            {
                result.BuildCore(extraction, copy, packages, game);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                result.Problem = "the game's files with the mods could not be written: " + error.Message;
                result.Root = extraction;
            }

            return result;
        }

        private void BuildCore(string extraction, string copy, IList<UWModCatalog.Entry> packages, string game)
        {
            // The files as the packages have made them so far, by path; the originals are read on demand.
            Dictionary<string, byte[]> changed = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> changedBy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (UWModCatalog.Entry entry in packages)
            {
                string name = entry.Id + " " + (entry.Manifest.Version ?? "?");
                string? why = ApplyPackage(entry, extraction, game, changed, changedBy, out Dictionary<string, byte[]> mine);

                if (why != null)
                {
                    Refused.Add(entry.Id + ": " + why);
                    continue;
                }

                foreach (KeyValuePair<string, byte[]> pair in mine)
                {
                    changed[pair.Key] = pair.Value;
                    changedBy[pair.Key] = entry.Id;
                }

                Applied.Add(name);
            }

            if (Applied.Count == 0)
                return;

            Changed.AddRange(changed.Keys);
            Changed.Sort(StringComparer.OrdinalIgnoreCase);

            // The copy: kept where it was made for the same key, else the extraction copied and the changes written.
            string key = KeyOf(extraction, AppliedEntries(packages));
            string marker = Path.Combine(copy, MarkerName);

            if (File.Exists(marker) && File.ReadAllText(marker) == key)
            {
                Root = copy;

                return;
            }

            string partial = copy + ".partial";

            if (Directory.Exists(partial))
                Directory.Delete(partial, true);

            CopyFolder(extraction, partial);

            string oldMarker = Path.Combine(partial, ExtractionMarker);

            if (File.Exists(oldMarker))
                File.Delete(oldMarker);

            foreach (KeyValuePair<string, byte[]> pair in changed)
            {
                string file = Find(partial, pair.Key) ?? Path.Combine(partial, pair.Key.Replace('/', Path.DirectorySeparatorChar));

                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllBytes(file, pair.Value);
            }

            File.WriteAllText(Path.Combine(partial, MarkerName), key);

            // A save in the old copy survives it (UWSavegameStore.MoveSaveFolders).
            if (Directory.Exists(copy))
            {
                UWSavegameStore.MoveSaveFolders(copy, partial);
                Directory.Delete(copy, true);
            }

            Directory.Move(partial, copy);
            Root = copy;
        }

        private List<UWModCatalog.Entry> AppliedEntries(IList<UWModCatalog.Entry> packages)
        {
            List<UWModCatalog.Entry> applied = new List<UWModCatalog.Entry>();

            foreach (UWModCatalog.Entry entry in packages)
            {
                if (Applied.Contains(entry.Id + " " + (entry.Manifest.Version ?? "?")))
                    applied.Add(entry);
            }

            return applied;
        }

        /// <summary>One package against the files as earlier packages left them: its changes, or why not.</summary>
        private static string? ApplyPackage(UWModCatalog.Entry entry, string extraction, string game, Dictionary<string, byte[]> changed,
            Dictionary<string, string> changedBy, out Dictionary<string, byte[]> mine)
        {
            mine = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

            string? json = entry.Source.ReadAllText(UWModManifest.FileName);

            if (json == null)
                return "its mod.json cannot be read";

            List<UWModFileChange>? files = UWModFileChange.ParseAll(json, game, out string? error);

            if (files == null)
                return error;

            if (files.Count == 0)
                return "it changes no file";

            foreach (UWModFileChange file in files)
            {
                byte[]? current = null;
                bool changedBefore = changed.TryGetValue(file.Path, out current);

                if (!changedBefore)
                {
                    string? original = Find(extraction, file.Path);

                    current = original != null ? File.ReadAllBytes(original) : null;
                }

                if (file.Adds)
                {
                    if (current != null)
                        return changedBefore
                            ? file.Path + " was added by " + changedBy[file.Path] + " before - " + ConflictMark
                            : file.Path + " is already there - a mod may only add a file the game lacks";

                    current = new byte[0];
                }
                else if (current == null)
                    return file.Path + " is not in the game";
                else if (current.LongLength != file.BaseSize || !string.Equals(Sha256(current), file.BaseSha256, StringComparison.OrdinalIgnoreCase))
                    return changedBefore
                        ? file.Path + " was changed by " + changedBy[file.Path] + " before - " + ConflictMark
                        : file.Path + " is not the file the mod was made for (another release of the game?)";

                byte[]? delta = file.DeltaPath != null ? entry.Source.ReadAllBytes(file.DeltaPath) : null;

                if (delta == null)
                    return file.DeltaPath + " is missing in the package";

                if (!string.Equals(Sha256(delta), file.DeltaSha256, StringComparison.OrdinalIgnoreCase))
                    return file.DeltaPath + " is damaged (its SHA-256 differs)";

                byte[] result;

                try
                {
                    result = UWModDelta.Apply(current, delta);
                }
                catch (InvalidDataException exception)
                {
                    return file.DeltaPath + ": " + exception.Message;
                }

                if (result.LongLength != file.TargetSize || !string.Equals(Sha256(result), file.TargetSha256, StringComparison.OrdinalIgnoreCase))
                    return file.Path + ": the result is not the one the mod promises";

                mine[file.Path] = result;
            }

            return null;
        }

        /// <summary>A '/'-separated path's file in a folder, each part matched without regard to case (the extraction
        /// keeps the image's names); null where it is not there.</summary>
        public static string? FindFile(string root, string path)
        {
            return Find(root, path);
        }

        private static string? Find(string root, string path)
        {
            string at = root;
            string[] parts = path.Split('/');

            for (int part = 0; part < parts.Length; part++)
            {
                bool last = part == parts.Length - 1;
                string? found = null;

                if (!Directory.Exists(at))
                    return null;

                foreach (string entry in last ? Directory.GetFiles(at) : Directory.GetDirectories(at))
                {
                    if (string.Equals(Path.GetFileName(entry), parts[part], StringComparison.OrdinalIgnoreCase))
                    {
                        found = entry;
                        break;
                    }
                }

                if (found == null)
                    return null;

                at = found;
            }

            return at;
        }

        private static void CopyFolder(string from, string to)
        {
            Directory.CreateDirectory(to);

            foreach (string file in Directory.GetFiles(from))
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)));

            // Saves are no game files: one left in the extraction stays there, not copied.
            foreach (string folder in Directory.GetDirectories(from))
            {
                if (!UWSavegameStore.IsSaveFolderName(Path.GetFileName(folder)))
                    CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
            }
        }

        /// <summary>Lower-case hex of the bytes' SHA-256.</summary>
        public static string Sha256(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(data);
                StringBuilder hex = new StringBuilder(hash.Length * 2);

                foreach (byte hashByte in hash)
                    hex.Append(hashByte.ToString("x2"));

                return hex.ToString();
            }
        }
    }
}
