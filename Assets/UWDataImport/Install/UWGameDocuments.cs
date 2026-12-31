#nullable enable

using System;
using System.Collections.Generic;
using System.IO;

namespace UWDataImport.Install
{
    /// <summary>
    /// THE GAME'S PDFS FOR THE HELP'S MANUAL TAB (the Steam version brings its extras along, so the help shows them): the
    /// manual, the reference card, the map, the first game's Memoirs of Cabirus, the
    /// second's A Safe Passage Through Britannia and the cluebook, each of the running game. GOG lays its manual
    /// beside game.gog (Ultima_Underworld-Manual.pdf, Ultima_Underworld_II-Manual.pdf), Steam all of them in its
    /// Extras folder (Ultima_Underworld_I_Manual.pdf, Ultima_Underworld_II_Cluebook.pdf, ...); GOG's goodies
    /// downloaded into the installation are found the same way. The kind and the game are read from the file's
    /// name. Engine-free; UWManual opens what is found.
    /// </summary>
    public static class UWGameDocuments
    {
        public enum KindEnum
        {
            Manual,
            ReferenceCard,
            Map,
            Memoirs,
            SafePassage,
            Cluebook
        }

        /// <summary>The words of a file name that tell its kind, in the order the help shows the kinds.</summary>
        private static readonly (KindEnum Kind, string Word)[] s_words =
        {
            (KindEnum.Manual, "manual"),
            (KindEnum.ReferenceCard, "reference"),
            (KindEnum.Map, "map"),
            (KindEnum.Memoirs, "memoirs"),
            (KindEnum.SafePassage, "safe_passage"),
            (KindEnum.Cluebook, "cluebook"),
        };

        /// <summary>The first game's manual as GOG names it, preferred among its manuals.</summary>
        public const string GogManualName = "Ultima_Underworld-Manual.pdf";

        /// <summary>Where a Steam installation keeps the PDFs.</summary>
        public const string ExtrasFolder = "Extras";

        /// <summary>One document found: its kind and file.</summary>
        public readonly struct Document
        {
            public readonly KindEnum Kind;

            public readonly string Path;

            public Document(KindEnum kind, string path)
            {
                Kind = kind;
                Path = path;
            }

            /// <summary>The cluebook holds the solutions: the help warns before it opens it the first time.</summary>
            public bool IsSpoiler => Kind == KindEnum.Cluebook;
        }

        /// <summary>
        /// A PDF's kind and game by its name, false for none of ours. The second game's names carry "Underworld_II"
        /// or "Underworld_2" (spaces or hyphens as well); every other is the first's. A name with "map" counts only
        /// when no other kind's word is in it.
        /// </summary>
        public static bool Classify(string fileName, out KindEnum kind, out int game)
        {
            kind = KindEnum.Manual;
            game = 1;

            if (string.IsNullOrEmpty(fileName) || !fileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                return false;

            string name = fileName.ToLowerInvariant().Replace(' ', '_').Replace('-', '_');

            if (name.IndexOf("underworld", StringComparison.Ordinal) < 0)
                return false;

            game = name.Contains("underworld_ii") || name.Contains("underworld_2") ? 2 : 1;

            foreach ((KindEnum wordKind, string word) in s_words)
            {
                if (wordKind == KindEnum.Map || !name.Contains(word))
                    continue;

                kind = wordKind;

                return true;
            }

            if (name.Contains("_map"))
            {
                kind = KindEnum.Map;

                return true;
            }

            return false;
        }

        /// <summary>
        /// The game's documents in the folders given (each folder's Extras looked in right after it, then its other
        /// subfolders: GOG's goodies come as ZIPs whose PDFs lie in a folder of their own, such as
        /// Ultima_Underworld_1_2_cluebook, and are found where they were unpacked), one of each kind - the first
        /// found, the folders in their order; among the first game's manuals GOG's name first.
        /// In the help's order: manual, reference card, map, the game's own book, cluebook.
        /// </summary>
        public static List<Document> Find(IEnumerable<string> folders, UWData.IUWGameProfile game)
        {
            // The game's number in its documents' names is its profile's.
            int gameNumber = (game ?? throw new ArgumentNullException(nameof(game), "name the game")).DocumentNumber;
            Dictionary<KindEnum, string> found = new Dictionary<KindEnum, string>();
            List<string> searchFolders = new List<string>();

            foreach (string folder in folders)
            {
                if (string.IsNullOrEmpty(folder))
                    continue;

                searchFolders.Add(folder);
                searchFolders.Add(System.IO.Path.Combine(folder, ExtrasFolder));

                try
                {
                    if (Directory.Exists(folder))
                    {
                        string[] subfolders = Directory.GetDirectories(folder);

                        Array.Sort(subfolders, StringComparer.OrdinalIgnoreCase);
                        searchFolders.AddRange(subfolders);
                    }
                }
                catch (Exception)
                {
                    // Subfolders that cannot be listed are left out.
                }
            }

            foreach (string folder in searchFolders)
            {
                string[] files;

                try
                {
                    if (!Directory.Exists(folder))
                        continue;

                    files = Directory.GetFiles(folder);
                }
                catch (Exception)
                {
                    // A folder that cannot be read holds nothing.
                    continue;
                }

                Array.Sort(files, StringComparer.OrdinalIgnoreCase);

                foreach (string file in files)
                {
                    string name = System.IO.Path.GetFileName(file);

                    if (!Classify(name, out KindEnum kind, out int documentGame) || documentGame != gameNumber)
                        continue;

                    bool gogManual = kind == KindEnum.Manual && string.Equals(name, GogManualName, StringComparison.OrdinalIgnoreCase);

                    if (!found.ContainsKey(kind) || (gogManual && !string.Equals(System.IO.Path.GetFileName(found[kind]), GogManualName,
                        StringComparison.OrdinalIgnoreCase) && SameFolder(found[kind], file)))
                        found[kind] = file;
                }
            }

            List<Document> documents = new List<Document>();

            foreach ((KindEnum kind, string _) in s_words)
            {
                if (found.TryGetValue(kind, out string path))
                    documents.Add(new Document(kind, path));
            }

            return documents;
        }

        private static bool SameFolder(string a, string b)
        {
            return string.Equals(System.IO.Path.GetDirectoryName(a), System.IO.Path.GetDirectoryName(b), StringComparison.OrdinalIgnoreCase);
        }
    }
}
