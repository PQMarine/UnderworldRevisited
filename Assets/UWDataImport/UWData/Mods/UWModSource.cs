#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace UWDataImport.UWData
{
    /// <summary>
    /// ONE MOD'S CONTAINER (Docs/WIDESCREEN-WEAPONS-PLAN.md 4.1): a folder or a zip -
    /// ours, or the editor's .uwmod - READ IN PLACE, never unpacked. Its files by their path inside the mod,
    /// '/'-separated, as mod.json and the code name them; a zip whose files all lie in one top folder is
    /// read from inside that folder (players zip a mod's folder). A zip is opened for each read, so no file
    /// stays locked while the game runs and a mod can be swapped between two loads.
    /// </summary>
    public sealed class UWModSource
    {
        /// <summary>Where the mod lies: its folder or its zip.</summary>
        public string Location { get; }

        public bool IsZip { get; }

        /// <summary>A zip's top folder its files lie in ("" for none), with its '/'.</summary>
        private readonly string _zipRoot = string.Empty;

        private UWModSource(string location, bool zip, string? zipRoot)
        {
            Location = location;
            IsZip = zip;
            _zipRoot = zipRoot ?? string.Empty;
        }

        public static UWModSource Folder(string folder)
        {
            return new UWModSource(folder, false, null);
        }

        /// <summary>A zip, read from its one top folder where every file lies in it; null where it cannot be read.</summary>
        public static UWModSource? Zip(string zip)
        {
            try
            {
                using (ZipArchive archive = ZipFile.OpenRead(zip))
                {
                    string? top = null;
                    bool oneTop = true;

                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string name = Clean(entry.FullName);
                        int slash = name.IndexOf('/');

                        if (slash < 0)
                        {
                            if (name.Length > 0)
                                oneTop = false;

                            continue;
                        }

                        string first = name.Substring(0, slash + 1);

                        if (top == null)
                            top = first;
                        else if (!string.Equals(top, first, StringComparison.OrdinalIgnoreCase))
                            oneTop = false;
                    }

                    // A zip that holds mod.json at its root is read from its root.
                    bool rootManifest = archive.GetEntry(UWModManifest.FileName) != null;

                    return new UWModSource(zip, true, oneTop && top != null && !rootManifest ? top : null);
                }
            }
            catch (Exception error) when (error is IOException || error is InvalidDataException || error is UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>Whether the mod has the file.</summary>
        public bool Has(string path)
        {
            return ReadAllBytes(path) != null;
        }

        /// <summary>The file's bytes, null where the mod has none.</summary>
        public byte[]? ReadAllBytes(string path)
        {
            string cleanPath = Clean(path);

            try
            {
                if (!IsZip)
                {
                    string file = Path.Combine(Location, cleanPath.Replace('/', Path.DirectorySeparatorChar));

                    return File.Exists(file) ? File.ReadAllBytes(file) : null;
                }

                using (ZipArchive zip = ZipFile.OpenRead(Location))
                {
                    ZipArchiveEntry? entry = Find(zip, _zipRoot + cleanPath);

                    if (entry == null)
                        return null;

                    using (Stream stream = entry.Open())
                    using (MemoryStream copy = new MemoryStream())
                    {
                        stream.CopyTo(copy);

                        return copy.ToArray();
                    }
                }
            }
            catch (Exception error) when (error is IOException || error is InvalidDataException || error is UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>The file as UTF-8 text, null where the mod has none.</summary>
        public string? ReadAllText(string path)
        {
            byte[]? bytes = ReadAllBytes(path);

            return bytes != null ? System.Text.Encoding.UTF8.GetString(bytes) : null;
        }

        /// <summary>Every file's path in the mod, '/'-separated.</summary>
        public List<string> ListFiles()
        {
            List<string> files = new List<string>();

            try
            {
                if (!IsZip)
                {
                    if (!Directory.Exists(Location))
                        return files;

                    foreach (string file in Directory.GetFiles(Location, "*", SearchOption.AllDirectories))
                        files.Add(Clean(file.Substring(Location.Length)));

                    return files;
                }

                using (ZipArchive zip = ZipFile.OpenRead(Location))
                {
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        string name = Clean(entry.FullName);

                        if (name.Length == 0 || name.EndsWith("/", StringComparison.Ordinal))
                            continue;

                        if (_zipRoot.Length > 0)
                        {
                            if (!name.StartsWith(_zipRoot, StringComparison.OrdinalIgnoreCase))
                                continue;

                            name = name.Substring(_zipRoot.Length);
                        }

                        files.Add(name);
                    }
                }
            }
            catch (Exception error) when (error is IOException || error is InvalidDataException || error is UnauthorizedAccessException)
            {
            }

            return files;
        }

        /// <summary>An entry by its path, the case ignored (a zip made on Windows or Linux).</summary>
        private static ZipArchiveEntry? Find(ZipArchive zip, string path)
        {
            ZipArchiveEntry entry = zip.GetEntry(path);

            if (entry != null)
                return entry;

            foreach (ZipArchiveEntry candidate in zip.Entries)
            {
                if (string.Equals(Clean(candidate.FullName), path, StringComparison.OrdinalIgnoreCase))
                    return candidate;
            }

            return null;
        }

        private static string Clean(string path)
        {
            return path.Replace('\\', '/').TrimStart('/');
        }

        public override string ToString()
        {
            return Location;
        }
    }
}
