using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE MOD FOLDER ON THE UNITY SIDE (Docs/WIDESCREEN-WEAPONS-PLAN.md): the folder
    /// "Mods" beside settings.json (UWUserFolder: beside the program when portable) - one for both games, for the Steam and the GOG game alike, untouched by
    /// unpacking a new release - and its catalog (UWModCatalog), scanned
    /// anew at each game start (UWSceneStart) and when the Game window shows its line. Active when
    /// installed: there is no switch; to compare with the original, take a mod out of
    /// the folder. Read: the pictures (ApplyPictures) and the editor's .uwmod packages (PinGameFiles,
    /// BuildGameFiles - their deltas applied to a copy of the game's files, which the game then reads).
    ///
    /// ONE FOR THE PROGRAM (UWSceneObjects.Mods): the catalog and the pinned packages outlive a scene.
    /// </summary>
    public sealed class UWMods
    {
        /// <summary>The folder's name beside settings.json.</summary>
        public const string FolderName = "Mods";

        private readonly UWUserFolder _userFolder;

        public UWMods(UWUserFolder userFolder)
        {
            _userFolder = userFolder;
        }

        /// <summary>The Mods folder: the one -mods names for this start (UWModFolderArgument), else the user folder's.</summary>
        public string Folder
        {
            get
            {
                if (!_argumentRead)
                {
                    _argumentRead = true;
                    _argumentFolder = UWModFolderArgument.Find(System.Environment.GetCommandLineArgs(), System.Environment.CurrentDirectory);

                    if (_argumentFolder != null)
                        Debug.Log("[Mods] this start reads the mods of " + _argumentFolder + " (" + UWModFolderArgument.Argument + ")");
                }

                return _argumentFolder ?? _userFolder.Combine(FolderName);
            }
        }

        /// <summary>Whether this start reads the mods of a folder -mods named (the Mods window says so in its title).</summary>
        public bool FolderFromArgument => Folder != null && _argumentFolder != null;

        private bool _argumentRead;

        private string _argumentFolder;

        private UWModCatalog _catalog;

        /// <summary>The catalog as last scanned (scanned now if never).</summary>
        public UWModCatalog Catalog => _catalog ?? Rescan();

        /// <summary>Scans the folder anew.</summary>
        public UWModCatalog Rescan()
        {
            _catalog = UWModCatalog.Scan(Folder);

            return _catalog;
        }

        /// <summary>Scans and writes the catalog to the log: a line per mod, a warning per mod left out.</summary>
        public UWModCatalog ScanAndLog()
        {
            UWModCatalog catalog = Rescan();

            Debug.Log("[Mods] " + (catalog.Loaded.Count == 0 ? "none" : catalog.Loaded.Count + " loaded") + " in " + Folder);

            foreach (UWModCatalog.Entry entry in catalog.Loaded)
                Debug.Log("[Mods] " + entry);

            foreach (string refused in catalog.Refused)
                Debug.LogWarning("[Mods] not loaded: " + refused);

            foreach (string warning in catalog.Warnings)
                Debug.LogWarning("[Mods] " + warning);

            return catalog;
        }

        /// <summary>
        /// THE MODS' PICTURES (Docs/WIDESCREEN-WEAPONS-PLAN.md): the catalog's mods for this game
        /// handed to the textures as their extended pictures (UWPictureExtensions), composed at once, with a log line
        /// of how many and by whom and a warning for each picture that cannot be used. Kept while the same mods are
        /// in force; made anew at every load where a mod lies in a folder (an artist sees a saved picture at the
        /// next load) or the set changed. After ScanAndLog, at each game start.
        /// </summary>
        public void ApplyPictures(UWTextures textures)
        {
            if (textures == null)
                return;

            Pictures = textures.Extensions;

            UWModSet set = Catalog.SetFor(UWGameProfiles.Of(textures.Game).ModId);
            UWPictureExtensions old = textures.Extensions;

            if (old != null && old.Key == set.Key && !old.FromFolder)
                return;

            UWPictureExtensions extensions = set.Mods.Count > 0 ? textures.MakeExtensions(set) : null;

            if (extensions != null && extensions.Count == 0)
                extensions = null;

            textures.Extensions = extensions;
            Pictures = extensions;

            if (extensions == null)
                return;

            int made = extensions.ComposeAll();

            Debug.Log("[Mods] pictures: " + made + " made from " + extensions.Count + " (" + string.Join(", ", extensions.Credits) + ")");

            foreach (string problem in extensions.Problems)
                Debug.LogWarning("[Mods] picture not used: " + problem);
        }

        // ------------------------------------------------- The editor's packages (.uwmod)

        /// <summary>The .uwmod packages in force per game ("uw1", "uw2"), fixed at the game's start (PinGameFiles), so a
        /// mod dropped into the folder during play does not change the files under the running game.</summary>
        private readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<UWModCatalog.Entry>> _pinned =
            new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<UWModCatalog.Entry>>();

        private readonly System.Collections.Generic.Dictionary<string, string> _pinnedKey = new System.Collections.Generic.Dictionary<string, string>();

        /// <summary>The last result of applying them per game, for the log line, the Game window and the debug display.</summary>
        private readonly System.Collections.Generic.Dictionary<string, UWModGameFiles> _gameFiles = new System.Collections.Generic.Dictionary<string, UWModGameFiles>();

        /// <summary>"uw1" or "uw2" - the catalog's and format 2's name of a game, its profile's ModId.</summary>
        public static string GameId(IUWGameProfile game)
        {
            return (game ?? throw new System.ArgumentNullException(nameof(game), "name the game")).ModId;
        }

        /// <summary>
        /// Fixes the .uwmod packages of the catalog (as last scanned) for a game: at each game start, before the data
        /// is loaded (UWSceneStart). UWInstallation.DataPath asks for them by PinnedKey and applies them (BuildGameFiles).
        /// </summary>
        public void PinGameFiles(IUWGameProfile game)
        {
            string gameId = GameId(game);
            System.Collections.Generic.List<UWModCatalog.Entry> packages = new System.Collections.Generic.List<UWModCatalog.Entry>();
            System.Text.StringBuilder key = new System.Text.StringBuilder();

            foreach (UWModCatalog.Entry entry in Catalog.SetFor(gameId).Mods)
            {
                if (!entry.Manifest.IsEditorPackage)
                    continue;

                packages.Add(entry);

                byte[] manifest = entry.Source.ReadAllBytes(UWModManifest.FileName);

                key.Append(entry.Id).Append('@').Append(entry.Manifest.Version ?? "?").Append(':')
                    .Append(manifest != null ? UWModGameFiles.Sha256(manifest) : "?").Append(';');
            }

            _pinned[gameId] = packages;
            _pinnedKey[gameId] = key.ToString();
        }

        /// <summary>The key of the pinned packages of a game (empty for none) - part of the data folder's key (UWInstallation).</summary>
        public string PinnedKey(IUWGameProfile game)
        {
            return _pinnedKey.TryGetValue(GameId(game), out string key) ? key : string.Empty;
        }

        /// <summary>
        /// The game folder to read: extraction (GameData/UW1) where no package is pinned or none applies, else the
        /// copy with them applied (GameData/UW1-mods). Logs what was applied and what not, and why.
        /// </summary>
        public string BuildGameFiles(string extraction, IUWGameProfile game)
        {
            string gameId = GameId(game);

            if (!_pinned.TryGetValue(gameId, out System.Collections.Generic.List<UWModCatalog.Entry> packages) || packages.Count == 0)
            {
                _gameFiles.Remove(gameId);

                return extraction;
            }

            UWModGameFiles result = UWModGameFiles.Build(extraction, extraction.TrimEnd('/', '\\') + "-mods", packages, gameId);

            _gameFiles[gameId] = result;

            if (result.Applied.Count > 0)
                Debug.Log("[Mods] game files: " + string.Join(", ", result.Applied) + " applied - " + string.Join(", ", result.Changed) + " in " + result.Root);

            foreach (string refused in result.Refused)
                Debug.LogWarning("[Mods] not applied: " + refused);

            if (result.Problem != null)
                Debug.LogWarning("[Mods] " + result.Problem);

            return result.Root;
        }

        /// <summary>The record of the packages applied to a game's files now (UWModSaveRecord), for a save's UWR.json.</summary>
        public string[] SaveRecord(IUWGameProfile game)
        {
            System.Collections.Generic.List<string> lines = new System.Collections.Generic.List<string>();
            UWModGameFiles files = GameFiles(game);

            if (files == null || !_pinned.TryGetValue(GameId(game), out System.Collections.Generic.List<UWModCatalog.Entry> packages))
                return lines.ToArray();

            foreach (UWModCatalog.Entry entry in packages)
            {
                if (files.Applied.Contains(entry.Id + " " + (entry.Manifest.Version ?? "?")))
                    lines.Add(UWModSaveRecord.Line(entry.Id, entry.Manifest.Version ?? "?", entry.Manifest.Name));
            }

            return lines.ToArray();
        }

        /// <summary>
        /// What to tell the player about a loaded save's mods (UWModSaveRecord.Compare): null where the save keeps no record
        /// (made before 0.19.0, or saved by the DOS game) or nothing differs, else the lines for the message window.
        /// </summary>
        public System.Collections.Generic.List<string> SaveDifference(string[] saved, IUWGameProfile game)
        {
            if (saved == null)
                return null;

            System.Collections.Generic.List<UWModSaveRecord.Package> savedPackages = UWModSaveRecord.Parse(saved);
            System.Collections.Generic.List<UWModSaveRecord.Package> now = UWModSaveRecord.Parse(SaveRecord(game));

            if (!UWModSaveRecord.Compare(savedPackages, now, out System.Collections.Generic.List<UWModSaveRecord.Package> missing,
                    out System.Collections.Generic.List<UWModSaveRecord.Package> added))
                return null;

            System.Collections.Generic.List<string> lines = new System.Collections.Generic.List<string> { UWText.T("msg.mods.save_differs") };

            if (missing.Count > 0)
                lines.Add(UWText.F("msg.mods.save_missing", string.Join(", ", missing.ConvertAll(package => package.Shown))));

            if (added.Count > 0)
                lines.Add(UWText.F("msg.mods.save_new", string.Join(", ", added.ConvertAll(package => package.Shown))));

            foreach (string line in lines)
                Debug.Log("[Mods] " + line);

            return lines;
        }

        /// <summary>The last result of applying a game's packages, null where none were pinned.</summary>
        public UWModGameFiles GameFiles(IUWGameProfile game)
        {
            return _gameFiles.TryGetValue(GameId(game), out UWModGameFiles result) ? result : null;
        }

        /// <summary>The pictures in force (ApplyPictures), null for none - for their credit in the debug display.</summary>
        public UWPictureExtensions Pictures { get; private set; }
    }
}
