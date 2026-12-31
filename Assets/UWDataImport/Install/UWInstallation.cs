#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport.UWData;

namespace UWDataImport.Install
{
    /// <summary>What the start's slow part does now (UWInstallation): the line on the loading cover says it.</summary>
    public enum UWInstallationWorkEnum
    {
        Loading,
        SearchingGame,
        Extracting,
        BuildingMods,
        SearchingSaves
    }

    /// <summary>
    /// THE ENGINE'S SIDE OF THE INSTALLATION: the port's own folder, the platform, a developer's folders, the mods' packages, and who
    /// hears what is being done. Asked from a worker thread too, except for WarmUp.
    /// </summary>
    public interface IUWInstallationPort
    {
        /// <summary>On the main thread, before a worker asks the rest: what only the main thread may ask the engine for.</summary>
        void WarmUp();

        /// <summary>Whether the caller is on the main thread: settings.json is written there only.</summary>
        bool IsMainThread { get; }

        /// <summary>The port's own folder, beside settings.json.</summary>
        string UserFolder { get; }

        bool IsLinux { get; }

        /// <summary>A developer's installation folder, before the player's; empty for none.</summary>
        string? DeveloperInstallFolder { get; }

        /// <summary>A developer's DATA folder of the first game; empty for none.</summary>
        string? DeveloperDataFolder { get; }

        /// <summary>A developer's folder with the first game's SAVE1 to SAVE4; empty for none.</summary>
        string? DeveloperSaveFolder { get; }

        /// <summary>The setup screen is wanted even where the game would be found, until a folder is chosen there.</summary>
        bool ForcesSetup { get; }

        /// <summary>The editor's packages fixed for the game's start, as text; empty for none.</summary>
        string ModsKey(IUWGameProfile game);

        /// <summary>The folder with the packages applied to a copy of the extracted game, or the extraction itself.</summary>
        string? ApplyMods(string extraction, IUWGameProfile game);

        void Working(UWInstallationWorkEnum work);

        void Extracted(long done, long total);
    }

    /// <summary>
    /// THE GAME AND ITS FOLDERS: which game this start builds, which game.gog it comes from, the extracted DATA folder with the mods
    /// applied, the folder of the saves. One for the program, handed on with the scene's objects.
    ///
    /// THE ORDER OF THE FOLDERS: a developer's, the player's from the setup screen, the one found last, the common folders. Each
    /// game's paths are kept apart, and worked out once for the folders chosen.
    ///
    /// ASKED FROM A WORKER TOO: the start looks for the game, extracts it, applies its mods and looks for its saves in the background;
    /// the main thread asking for the same meanwhile waits for that answer (_lock).
    /// </summary>
    public sealed class UWInstallation
    {
        /// <summary>The file by which a DATA folder is recognised.</summary>
        private const string MarkerFile = "LEV.ARK";

        private readonly IUWInstallationPort _port;

        private readonly UWUserSettings _settings;

        private readonly object _lock = new object();

        private readonly UWRunScript _script;

        /// <summary>script: what a test run sets (UWRunScript.SavegameRoot), the program's; null for none.</summary>
        public UWInstallation(IUWInstallationPort port, UWUserSettings settings, UWRunScript? script = null)
        {
            _port = port;
            _settings = settings;
            _script = script ?? new UWRunScript();
        }

        public static bool IsDataFolder(string? path)
        {
            return !string.IsNullOrEmpty(path) && File.Exists(Path.Combine(path, MarkerFile));
        }

        // ------------------------------------------------- The game

        /// <summary>
        /// THE GAME THE PLAYER RUNS: the profile the paths below are worked out for, and the one the scene's start builds its data
        /// for. The first game's until the start sets it (ChosenGame, at every scene start before any data is read): the choice is
        /// read in one place, where a game the installation lacks is logged and replaced.
        /// </summary>
        public IUWGameProfile Game { get; set; } = UWGameProfiles.Uw1;

        /// <summary>A developer's folders and UW_DATA name the first game's.</summary>
        private bool IsFirstGame => Game == UWGameProfiles.Uw1;

        private string? _offeredFor;

        private List<IUWGameProfile>? _offered;

        /// <summary>How often Offered looked at the installation for the games it holds.</summary>
        public int Lookups { get; private set; }

        /// <summary>
        /// The games the installation holds, the first first: those of its game.gog whose folder and program are there, each
        /// asked of its own image (the second game may have a folder of its own).
        /// Without an image (a developer's DATA folder, UW_DATA naming one) the first only. Asked once per choice of folders:
        /// KEYED ON THE SETTINGS, not on the images found, so a menu shown or a scene started again does not look at the
        /// installation folders and their game.gog; a folder chosen in the Game window or the setup changes the key and asks
        /// again (GitHub issue 49).
        /// </summary>
        public IReadOnlyList<IUWGameProfile> Offered()
        {
            lock (_lock)
            {
                string key = ChoiceKey();

                if (_offered != null && _offeredFor == key)
                    return _offered;

                List<IUWGameProfile> offered = new List<IUWGameProfile>();

                Lookups++;

                foreach (IUWGameProfile game in UWGameProfiles.All)
                {
                    string? image = FindImage(game);

                    if (game == UWGameProfiles.Uw1 || (image != null && UWGogInstall.HasGame(image, game)))
                        offered.Add(game);
                }

                _offered = offered;
                _offeredFor = key;

                return _offered;
            }
        }

        /// <summary>What Offered is worked out from, as text. The common folders' find is once per run (FindImageInCandidates), so
        /// it needs no part here.</summary>
        private string ChoiceKey()
        {
            return _port.DeveloperInstallFolder + "|" + _settings.GogInstallPath + "|" + _settings.GogInstallPathUw2 + (WantsSetup ? "|setup" : string.Empty);
        }

        /// <summary>The game this start builds: the one chosen last (settings.json's Game) when the
        /// installation holds it, else the first.</summary>
        public IUWGameProfile ChosenGame()
        {
            IUWGameProfile? stored = Enum.TryParse(_settings.Game, true, out UWGame id) ? UWGameProfiles.Of(id) : null;

            if (stored == null || stored == UWGameProfiles.Uw1)
                return UWGameProfiles.Uw1;

            foreach (IUWGameProfile game in Offered())
            {
                if (game == stored)
                    return game;
            }

            UWLog.Warning("[Game] " + stored.Title + " was chosen last, but the installation does not hold it - starting "
                + UWGameProfiles.Uw1.Title + ".");

            return UWGameProfiles.Uw1;
        }

        // ------------------------------------------------- The background

        /// <summary>On the main thread, before a worker asks: what the worker may not ask for itself.</summary>
        public void WarmUp()
        {
            _port.WarmUp();
            _ = _settings.Data;
        }

        /// <summary>The start's slow part, for the worker: the game's data folder (the search, the extraction, the mods)
        /// and its save folder (the search for another installation's saves). Both are kept, so the start asks again in
        /// no time.</summary>
        public void Prepare()
        {
            if (DataPath != null)
                _ = SavegameRoot;
        }

        /// <summary>The installation folder the worker's search found, not yet in settings.json.</summary>
        private string? _foundPending;

        /// <summary>After the worker, on the main thread: what it could not do there.</summary>
        public void ApplyFromBackground()
        {
            string? found;

            lock (_lock)
            {
                found = _foundPending;
                _foundPending = null;
            }

            if (found != null && _settings.FoundInstallPath != found)
                _settings.FoundInstallPath = found;
        }

        // ------------------------------------------------- The data

        /// <summary>
        /// The DATA folder the game loads from: a developer's where it is one, otherwise the folder extracted from the GOG image
        /// (UWGogInstall), or the one the environment variable UW_DATA names when nothing is configured; null for none.
        /// </summary>
        public string? DataPath => IsDeveloperData ? _port.DeveloperDataFolder : ResolveData();

        private bool IsDeveloperData => IsFirstGame && IsDataFolder(_port.DeveloperDataFolder);

        /// <summary>
        /// The game's program: the original uw.exe contains a few real 3D models (shrine/ankh, door frame, bridge, ...) that exist
        /// nowhere else in the game - see UW3DModelImport. Optional: without it the affected objects fall back to their 2D sprite.
        ///
        /// Looked up in the data folder first and then in the folder above it - in a normal installation (e.g. GOG: UNDEROM1\UW.EXE
        /// next to UNDEROM1\DATA) it lies above. Null where neither holds it.
        /// </summary>
        public string? ExePath
        {
            get
            {
                string? data = DataPath;

                if (data == null)
                    return null;

                string inData = Path.Combine(data, Game.Executable);

                return File.Exists(inData) ? inData : ExeAbove(data);
            }
        }

        /// <summary>The program as extracted, before any editor's package changed it (ApplyMods) - for
        /// the 3D models, which read it at the offsets of the GOG build; ExePath where no package applied.</summary>
        public string? OriginalExePath
        {
            get
            {
                string? original = DataPath == null ? null : CurrentResolved().OriginalDataPath;

                return (original == null ? null : ExeAbove(original)) ?? ExePath;
            }
        }

        private string? ExeAbove(string data)
        {
            string? parent = Above(data);
            string? exe = parent == null ? null : Path.Combine(parent, Game.Executable);

            return exe != null && File.Exists(exe) ? exe : null;
        }

        private static string? Above(string folder)
        {
            try
            {
                return Directory.GetParent(folder.TrimEnd('\\', '/'))?.FullName;
            }
            catch (Exception error) when (error is IOException || error is ArgumentException || error is UnauthorizedAccessException)
            {
                return null;
            }
        }

        // ------------------------------------------------- The saves

        /// <summary>How often SavegameRoot was worked out in this run - the smoke run counts it on the save page (issue 49).</summary>
        public int SavegameRootAsks { get; private set; }

        /// <summary>
        /// The folder that holds the four save game folders SAVE1 to SAVE4 (UWSavegameSlots); null without data.
        ///
        /// In the original they sit NEXT TO the data folder: under UNDEROM1 are DATA, SAVE1 to SAVE4 and a few more. The data may
        /// lie somewhere other than the saves (extracted here, the saves in the installation), so a developer's folder wins, and
        /// data from the GOG image has its saves where the original (DOSBox) writes them.
        /// </summary>
        public string? SavegameRoot
        {
            get
            {
                if (_script.SavegameRoot != null)
                    return _script.SavegameRoot;

                SavegameRootAsks++;

                string? developer = _port.DeveloperSaveFolder;

                if (IsFirstGame && developer != null && developer.Length > 0)
                    return developer.TrimEnd('\\', '/');

                // Data from the GOG image: the installation's UNDEROM1 folder, or cloud_saves/UNDEROM1 in GOG's current
                // installers (UWGogInstall.GetSavegameFolder).
                // Worked out at every ask: the Game window's save folder switch, and
                // in automatic the folder of the newest save, which a save of either side can change.
                if (!IsDeveloperData && ResolveData() != null && CurrentResolved().ImagePath is string image)
                {
                    // The other installations only when the image's own and the game's folder have no save folder
                    // (issue 49: the list was made at every ask, Steam's libraries on every drive with it), and the walk
                    // over them once per run (OtherSaveInstallation).
                    // NO INSTALLATION OF THE GAME'S OWN ANYWHERE: the user folder's UNDEROM1 or UNDEROM2, beside settings.json.
                    // The folder above the data would here be the extraction cache, which a new extraction deletes.
                    return UWGogInstall.GetSavegameFolder(image, Game, UWGogInstall.ParseSaveFolderMode(_settings.SaveFolder ?? string.Empty),
                        OwnFolder(Game), OtherSaveInstallation()) ?? OwnSaveFolder(Game);
                }

                string? data = DataPath;

                return data == null ? null : Above(data);
            }
        }

        /// <summary>How often the common folders were walked for a save folder in this run (once per game and folders
        /// chosen at most) - the smoke run checks the Game window does not walk them again (issue 49).</summary>
        public int OtherSaveSearches { get; private set; }

        private readonly Dictionary<string, string?> _otherSaveInstallations = new Dictionary<string, string?>();

        /// <summary>
        /// SavegameRoot's last resort: the installation among the common folders that holds the running game's save folder,
        /// LOOKED FOR ONCE PER RUN, game and folders chosen (GitHub issue 49). The second game started
        /// from the first game's installation has no UNDEROM2 there, and walking every common folder on every drive at
        /// every ask of the save folder (the Game window's once a second, the save and load pages') would be slow. The find,
        /// or that there is none, is kept; the save folder inside it is still worked out at every ask (the mode, the newest
        /// save). Made only when the first of it is asked for.
        /// </summary>
        private IEnumerable<string> OtherSaveInstallation()
        {
            string? found = FindOtherSaveInstallation();

            if (found != null)
                yield return found;
        }

        private string? FindOtherSaveInstallation()
        {
            lock (_lock)
            {
                string key = Game.Game + "|" + _settings.GogInstallPath + "|" + _settings.GogInstallPathUw2;

                if (_otherSaveInstallations.TryGetValue(key, out string? found))
                    return found;

                OtherSaveSearches++;
                _port.Working(UWInstallationWorkEnum.SearchingSaves);

                foreach (string folder in CommonFolders(Game))
                {
                    if (UWGogInstall.HoldsSaveFolder(folder, Game))
                    {
                        found = folder;
                        break;
                    }
                }

                _otherSaveInstallations[key] = found;
                _port.Working(UWInstallationWorkEnum.Loading);
                UWLog.Info("[Settings] Searched the common folders for the saves of " + Game.Game + ": " + (found ?? "none"));

                return found;
            }
        }

        /// <summary>The save folder of a game that has no installation of its own: UNDEROM1 or UNDEROM2 in the user
        /// folder, beside settings.json. Made by the first save.</summary>
        public string OwnSaveFolder(IUWGameProfile game)
        {
            return Path.Combine(_port.UserFolder, game.SaveFolder);
        }

        private readonly HashSet<UWGame> _savesMoved = new HashSet<UWGame>();

        /// <summary>
        /// THE SAVES LEFT IN THE EXTRACTION CACHE: up to 0.31.1 a game without an installation of its
        /// own saved into GameData/UW2 (GameData/UW2-mods with packages), which the next extraction deletes. Moved
        /// into OwnSaveFolder before the cache is looked at, once per game and run (UWSavegameStore.MoveSaveFolders:
        /// nothing overwritten, a slot already there gets the moved one beside it as SAVEn-moved).
        /// </summary>
        private void MoveSavesOutOfCache(string cache, IUWGameProfile game)
        {
            if (!_savesMoved.Add(game.Game))
                return;

            foreach (string folder in new[] { game.CacheFolder, game.CacheFolder + "-mods" })
            {
                string from = Path.Combine(cache, folder);

                try
                {
                    List<string> moved = UWSavegameStore.MoveSaveFolders(from, OwnSaveFolder(game));

                    if (moved.Count > 0)
                        UWLog.Info("[Settings] Saves moved out of the data cache " + from + " into " + OwnSaveFolder(game) + ": "
                            + string.Join(", ", moved));
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                {
                    UWLog.Warning("[Settings] Moving the saves out of " + from + " failed (" + error.Message + ")");
                }
            }
        }

        // ------------------------------------------------- The image

        /// <summary>The game.gog the data was extracted from this session, or null - the manual
        /// lies next to it (UWManual). The installation's, one image for both games.</summary>
        public string? ImagePath { get; private set; }

        /// <summary>Why the running game's GOG image could not be used, or null - for the setup screen.</summary>
        public string? LastError => CurrentResolved().Error;

        /// <summary>The setup screen is forced and no folder chosen there yet.</summary>
        private bool WantsSetup => _port.ForcesSetup && string.IsNullOrEmpty(_settings.GogInstallPath);

        /// <summary>The installation folder set: a developer's first, then the player's choice from the setup screen; empty for
        /// neither.</summary>
        public string InstallFolder
        {
            get
            {
                string? developer = _port.DeveloperInstallFolder;

                return (string.IsNullOrEmpty(developer) ? _settings.GogInstallPath : developer) ?? string.Empty;
            }
        }

        /// <summary>The folder chosen for a game alone (the Game window), empty when there is none; the first game has the
        /// installation folder itself.</summary>
        public string OwnFolder(IUWGameProfile game)
        {
            return _settings.OwnInstallPath(game.Game) ?? string.Empty;
        }

        /// <summary>
        /// The game.gog a game comes from: the folder chosen for it, else the installation folder's, else the common folders' -
        /// without extracting anything; null when there is none. Every image holds both games, the folder matters for the saves.
        /// </summary>
        public string? FindImage(IUWGameProfile game)
        {
            string? own = UWGogInstall.FindImage(OwnFolder(game));

            if (own != null)
                return own;

            if (WantsSetup)
                return null;

            string install = InstallFolder;

            return UWGogInstall.FindImage(install) ?? (install.Length > 0 ? null : FindImageInCandidates());
        }

        /// <summary>
        /// Where a game is looked for when no folder is chosen: the optional UW_DATA environment variable, then the common
        /// installation folders (the folder holding game.gog), the Linux homes of a GOG game on Linux. One list for the game and
        /// the command line tools, see UWGogInstall.GetCandidateFolders.
        /// </summary>
        public string[] CommonFolders(IUWGameProfile game)
        {
            return UWGogInstall.GetCandidateFolders(_port.IsLinux, game);
        }

        /// <summary>How often the common folders were searched for the game in this run (0 or 1): none when the
        /// folder chosen or found before still holds it - the smoke run checks it at the start (issue 49).</summary>
        public int CandidateSearches { get; private set; }

        private bool _candidatesSearched;

        private string? _candidateImage;

        /// <summary>The first game.gog of the common folders of both games, or null. ONCE PER RUN (issue 49): the
        /// Game window asked at every build, and every ask looked in every folder of the list, on every drive; the image
        /// an installation holds does not move while the program runs. A folder chosen in the Game window is looked at
        /// before this (FindImage).</summary>
        private string? FindImageInCandidates()
        {
            lock (_lock)
            {
                if (_candidatesSearched)
                    return _candidateImage;

                _candidatesSearched = true;

                // THE LAST FIND FIRST (GitHub issue 49): an installation found here is kept in the
                // settings, so a later start looks in that one folder and searches the drives only when it is gone.
                _candidateImage = UWGogInstall.FindImage(_settings.FoundInstallPath ?? string.Empty);

                if (_candidateImage != null)
                    return _candidateImage;

                CandidateSearches++;
                _port.Working(UWInstallationWorkEnum.SearchingGame);

                foreach (string candidate in UWGogInstall.GetCandidateFolders(_port.IsLinux))
                {
                    _candidateImage = UWGogInstall.FindImage(candidate);

                    if (_candidateImage == null)
                        continue;

                    // settings.json is written on the main thread: from the worker the find waits for ApplyFromBackground.
                    if (_settings.FoundInstallPath != candidate)
                    {
                        if (_port.IsMainThread)
                            _settings.FoundInstallPath = candidate;
                        else
                            _foundPending = candidate;
                    }

                    break;
                }

                _port.Working(UWInstallationWorkEnum.Loading);

                UWLog.Info("[Settings] Searched the common folders for the game: " + (_candidateImage ?? "none"));

                return _candidateImage;
            }
        }

        // ------------------------------------------------- Worked out per game

        /// <summary>
        /// WHAT WAS WORKED OUT FOR ONE GAME, once per session and installation folder: the extracted DATA
        /// folder, the image it came from, why the image could not be used. One record per
        /// game, so one game's paths never serve the other.
        /// </summary>
        private sealed class Resolved
        {
            /// <summary>The installation folder (and the setup flag) these were worked out for.</summary>
            public string? For;

            public string? DataPath;

            /// <summary>The extraction's DATA folder where DataPath is the copy with the editor's packages applied
            /// (ApplyMods), else null.</summary>
            public string? OriginalDataPath;

            /// <summary>The GOG image the data came from; the save folder is worked out from it at every ask.</summary>
            public string? ImagePath;

            public string? Error;
        }

        private readonly Dictionary<UWGame, Resolved> _resolved = new Dictionary<UWGame, Resolved>();

        /// <summary>The running game's record.</summary>
        private Resolved CurrentResolved()
        {
            if (!_resolved.TryGetValue(Game.Game, out Resolved? resolved))
            {
                resolved = new Resolved();
                _resolved[Game.Game] = resolved;
            }

            return resolved;
        }

        /// <summary>Finds game.gog, extracts the running game's data into its own cache (GameData/UW1, GameData/UW2) on first use
        /// and returns its DATA folder, or null.</summary>
        private string? ResolveData()
        {
            lock (_lock)
            {
                string install = InstallFolder;
                string own = OwnFolder(Game);
                // The editor's packages fixed at this game's start are part of the key: other packages, other files.
                string key = install + "|" + own + (_port.ForcesSetup ? "|setup" : string.Empty) + "|" + _port.ModsKey(Game);
                Resolved resolved = CurrentResolved();

                if (resolved.For == key)
                    return resolved.DataPath;

                resolved.For = key;
                resolved.DataPath = null;
                resolved.OriginalDataPath = null;
                resolved.ImagePath = null;
                resolved.Error = null;

                // For testing the setup screen on a machine where the game would be found anyway.
                if (WantsSetup)
                    return null;

                string? image = UWGogInstall.FindImage(own) ?? UWGogInstall.FindImage(install);

                if (image == null && install.Length == 0)
                {
                    // UW_DATA naming an extracted DATA folder: used as it is, with the save games
                    // above it as in an installed game. The first game's: a
                    // DATA folder is one game's, and the variable names the first game's.
                    string? environment = UWGogInstall.GetEnvironmentPath();

                    if (IsFirstGame && IsDataFolder(environment))
                    {
                        resolved.DataPath = environment;

                        return resolved.DataPath;
                    }

                    image = FindImageInCandidates();
                }

                if (image != null)
                    Extract(image, resolved);

                return resolved.DataPath;
            }
        }

        private void Extract(string image, Resolved resolved)
        {
            string cache = Path.Combine(_port.UserFolder, "GameData");

            MoveSavesOutOfCache(cache, Game);

            // A cache already in place reports nothing.
            string? data = UWGogInstall.EnsureExtracted(image, cache, Game, out string? error, (done, total) => _port.Extracted(done, total));

            _port.Working(UWInstallationWorkEnum.Loading);

            if (data == null)
            {
                UWLog.Error("[Settings] " + error);
                resolved.Error = error;

                return;
            }

            // THE EDITOR'S PACKAGES (.uwmod, Docs/MOD-SUPPORT-PLAN.md): applied to a copy of the
            // extraction (GameData/UW1-mods), which the game then reads as its data; the extraction itself where none
            // is pinned or none applies. The supported-program check above is the original's.
            string trimmed = data.TrimEnd('\\', '/');
            string? extraction = Path.GetDirectoryName(trimmed);

            _port.Working(UWInstallationWorkEnum.BuildingMods);

            string? root = extraction != null ? _port.ApplyMods(extraction, Game) : null;

            _port.Working(UWInstallationWorkEnum.Loading);

            if (root != null && root != extraction)
            {
                resolved.OriginalDataPath = data;
                data = Path.Combine(root, Path.GetFileName(trimmed));
            }

            resolved.DataPath = data;
            resolved.ImagePath = image;
            ImagePath = image;
        }
    }
}
