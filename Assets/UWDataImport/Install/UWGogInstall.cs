#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UWDataImport.UWData;

namespace UWDataImport.Install
{
    /// <summary>
    /// The game data of the supported version: Ultima Underworld 1 and 2 from GOG.com, or the same
    /// from Steam.
    ///
    /// STEAM: each game in its own
    /// folder under steamapps/common, "Ultima Underworld I" and "Ultima Underworld II", each with the
    /// same CD image as GOG's under the name game.bin (byte for byte GOG's game.gog of the first game,
    /// MD5 1be5d90a96c4b9d495152ee38ca572ff), the old DOSBox 0.74-2 and its own UNDEROM1 or UNDEROM2
    /// for the saves, without cloud_saves (its configuration comments the overlay out). The libraries
    /// are found by Steam's libraryfolders.vdf (GetSteamLibraries).
    ///
    /// In the GOG installation the data is not on disk: `UNDEROM1\DATA` holds only UW.CFG.
    /// Everything lives in `game.gog`, an ISO 9660 CD image (2048-byte sectors) that the
    /// bundled DOSBox mounts as drive D:. UW1 is in its folder `UW` (CRIT, CUTS, DATA, SOUND,
    /// UW.EXE), UW2 in `UW2` (the same folders and UW2.EXE). The save games are on disk in
    /// `UNDEROM1\SAVE1` to `SAVE4`, UW2's in `UNDEROM2` (the image's UW2.BAT looks for it).
    ///
    /// This class finds the image, extracts one game's folders once into a cache folder of its
    /// own with the same layout as an installed game (CRIT, CUTS, DATA, SOUND and the program
    /// side by side), and checks that the program is the supported build - the model import reads
    /// it at fixed offsets. WHICH GAME is the profile's (IUWGameProfile: the image folder, the
    /// program with its size and hash, the cache and save folders). No Unity references, see UWDataImport.asmdef.
    /// </summary>
    public static class UWGogInstall
    {
        /// <summary>File name of the CD image in a GOG installation.</summary>
        public const string ImageFileName = "game.gog";

        /// <summary>The same image's name in a Steam installation.</summary>
        public const string SteamImageFileName = "game.bin";

        /// <summary>The image's names, GOG's first.</summary>
        public static readonly string[] ImageFileNames = { ImageFileName, SteamImageFileName };

        /// <summary>The image in a folder by either name, GOG's first; null when there is none.</summary>
        public static string? ImageIn(string folder)
        {
            if (string.IsNullOrEmpty(folder))
                return null;

            try
            {
                foreach (string name in ImageFileNames)
                {
                    string path = Path.Combine(folder, name);

                    if (File.Exists(path))
                        return path;
                }
            }
            catch (Exception)
            {
                // A folder that cannot be read holds no image.
            }

            return null;
        }

        /// <summary>The file in a cache folder that names the image it was extracted from (MarkerText).</summary>
        public const string MarkerFileName = "extracted.txt";
        private const int MarkerVersion = 1;

        private static readonly string[] s_foldersToExtract = { "CRIT", "CUTS", "DATA", "SOUND" };

        /// <summary>
        /// Finds the image for a path that is either the image itself or the GOG or Steam installation
        /// folder (or its UNDEROM1 subfolder), or the EA app's installation, which keeps it in DATA
        /// (UWInstallRegistry). Null if there is none.
        /// </summary>
        public static string? FindImage(string path)
        {
            if (string.IsNullOrEmpty(path))
                return null;

            try
            {
                string trimmed = path.Trim().TrimEnd('\\', '/');

                if (File.Exists(trimmed))
                    return trimmed;

                if (!Directory.Exists(trimmed))
                    return null;

                string? inFolder = ImageIn(trimmed) ?? ImageIn(Path.Combine(trimmed, UWInstallRegistry.EaDataFolder));

                if (inFolder != null)
                    return inFolder;

                DirectoryInfo parent = Directory.GetParent(trimmed);

                return parent == null ? null : ImageIn(parent.FullName);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// The optional environment variable UW_DATA: a DATA folder, a
        /// GOG installation folder or game.gog itself, for machines where the game is somewhere
        /// else than the common folders. Null when it is not set.
        /// </summary>
        public static string? GetEnvironmentPath()
        {
            string value;

            try
            {
                value = Environment.GetEnvironmentVariable("UW_DATA");
            }
            catch (Exception)
            {
                return null;
            }

            return string.IsNullOrWhiteSpace(value) ? null : value.Trim().Trim('"');
        }

        /// <summary>
        /// Where the game is looked for when no path is given - the ONE list of the game and the
        /// tools: UW_DATA first when it is
        /// set, then the common GOG installation folders (the folder holding game.gog).
        ///
        /// ON LINUX the usual homes of a GOG game: the GOG
        /// installer's and Heroic's "GOG Games" folders, Lutris' "Games", and the Wine, Steam
        /// Proton and Lutris prefixes that hold the Windows installer's folder - game.gog is the
        /// CD image every GOG release of the game carries, however it was installed (innoextract
        /// included).
        ///
        /// STEAM: after GOG's folders of the first game the Steam libraries' "Ultima Underworld
        /// I", at the end their "Ultima Underworld II" - GOG's first.
        /// </summary>
        public static string[] GetCandidateFolders(bool linux)
        {
            string[] gog = GogCandidateFolders(linux, out int firstGame);
            List<string> all = new List<string>();
            List<string> libraries = GetSteamLibraries(linux);

            for (int at = 0; at < firstGame; at++)
                all.Add(gog[at]);

            foreach (string library in libraries)
                all.Add(SteamGameFolder(library, UWGameProfiles.Uw1));

            for (int at = firstGame; at < gog.Length; at++)
                all.Add(gog[at]);

            foreach (string library in libraries)
                all.Add(SteamGameFolder(library, UWGameProfiles.Uw2));

            return all.ToArray();
        }

        /// <summary>
        /// THE RUNNING GAME'S FOLDERS ONLY (GitHub issue 49): the Game window of the first game
        /// must not look in the second game's folders, which can never hold the first game's saves. GetCandidateFolders
        /// without the folders named for the other game alone: its GOG and Steam folder names, and what the registry
        /// names for it and not for game. Folders of both (UW_DATA, "Ultima Underworld 1+2" on Linux) stay.
        /// </summary>
        public static string[] GetCandidateFolders(bool linux, IUWGameProfile game)
        {
            if (game == null)
                throw new ArgumentNullException(nameof(game), "name the game");

            List<string> otherNames = new List<string>();
            List<string> otherRegistry = new List<string>();
            List<string> ownRegistry = linux ? new List<string>() : UWInstallRegistry.FoldersOf(game);

            foreach (IUWGameProfile profile in UWGameProfiles.All)
            {
                if (profile.Game == game.Game)
                    continue;

                foreach (string name in profile.GogFolderNames)
                {
                    if (!IsFolderNameOf(game, name))
                        otherNames.Add(name);
                }

                if (!IsFolderNameOf(game, profile.SteamFolderName))
                    otherNames.Add(profile.SteamFolderName);

                if (!linux)
                    otherRegistry.AddRange(UWInstallRegistry.FoldersOf(profile));
            }

            List<string> all = new List<string>();

            foreach (string folder in GetCandidateFolders(linux))
            {
                string name = Path.GetFileName(folder.TrimEnd('\\', '/'));

                // Where the registry names the folder for this game, it is this game's, whatever its name.
                if (!ContainsIgnoringCase(ownRegistry, folder)
                    && (ContainsIgnoringCase(otherNames, name) || ContainsIgnoringCase(otherRegistry, folder)))
                    continue;

                all.Add(folder);
            }

            return all.ToArray();
        }

        private static bool IsFolderNameOf(IUWGameProfile game, string name)
        {
            if (string.Equals(game.SteamFolderName, name, StringComparison.OrdinalIgnoreCase))
                return true;

            foreach (string gogName in game.GogFolderNames)
            {
                if (string.Equals(gogName, name, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static bool ContainsIgnoringCase(List<string> list, string value)
        {
            foreach (string at in list)
            {
                if (string.Equals(at.TrimEnd('\\', '/'), value.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        /// <summary>A game's folder in a Steam library, steamapps/common/&lt;the profile's SteamFolderName&gt;.</summary>
        public static string SteamGameFolder(string library, IUWGameProfile game)
        {
            return Path.Combine(library, "steamapps", "common", game.SteamFolderName);
        }

        /// <summary>
        /// The Steam libraries to look in: each Steam folder itself and every library its
        /// steamapps/libraryfolders.vdf lists ("path" entries), without repeats. Steam's folder by its usual
        /// places - on Windows Program Files (x86) and Program Files and, as Steam may live on any drive, a
        /// Steam and a SteamLibrary folder at each fixed drive's root; on Linux ~/.steam/steam,
        /// ~/.local/share/Steam and the Flatpak's.
        ///
        /// ONCE PER RUN (GitHub issue 49): the search touches a path on every fixed drive, and a sleeping hard disk wakes for it
        /// - so it runs the first time it is asked and the list is kept for the program's run. A library added while the program
        /// runs shows after a restart; a folder of one's own is always taken from the Game window.
        /// </summary>
        public static List<string> GetSteamLibraries(bool linux)
        {
            lock (s_steamLock)
            {
                List<string>? kept = linux ? s_steamLinux : s_steamWindows;

                if (kept == null)
                {
                    kept = SearchSteamLibraries(linux);
                    SteamLibrarySearches++;

                    if (linux)
                        s_steamLinux = kept;
                    else
                        s_steamWindows = kept;
                }

                return new List<string>(kept);
            }
        }

        private static readonly object s_steamLock = new object();

        private static List<string>? s_steamWindows;

        private static List<string>? s_steamLinux;

        /// <summary>How often the drives were searched for Steam libraries in this run - once at most (the smoke run and
        /// the self-check count it).</summary>
        public static int SteamLibrarySearches { get; private set; }

        private static List<string> SearchSteamLibraries(bool linux)
        {
            List<string> roots = new List<string>();

            try
            {
                if (linux)
                {
                    string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

                    if (string.IsNullOrEmpty(home))
                        home = "/root";

                    roots.Add(Path.Combine(home, ".steam/steam"));
                    roots.Add(Path.Combine(home, ".local/share/Steam"));
                    roots.Add(Path.Combine(home, ".var/app/com.valvesoftware.Steam/.local/share/Steam"));
                }
                else
                {
                    string x86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
                    string plain = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

                    roots.Add(Path.Combine(string.IsNullOrEmpty(x86) ? @"C:\Program Files (x86)" : x86, "Steam"));

                    if (!string.IsNullOrEmpty(plain))
                        roots.Add(Path.Combine(plain, "Steam"));

                    foreach (DriveInfo drive in DriveInfo.GetDrives())
                    {
                        if (drive.DriveType != DriveType.Fixed)
                            continue;

                        roots.Add(Path.Combine(drive.RootDirectory.FullName, "Steam"));
                        roots.Add(Path.Combine(drive.RootDirectory.FullName, "SteamLibrary"));
                    }
                }
            }
            catch (Exception)
            {
                // Whatever could be listed is looked in.
            }

            List<string> libraries = new List<string>();

            foreach (string root in roots)
            {
                AddLibrary(libraries, root, linux);

                try
                {
                    string vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");

                    if (!File.Exists(vdf))
                        continue;

                    foreach (string library in ParseLibraryFolders(File.ReadAllText(vdf)))
                        AddLibrary(libraries, library, linux);
                }
                catch (Exception)
                {
                    // An unreadable list adds nothing.
                }
            }

            return libraries;
        }

        private static void AddLibrary(List<string> libraries, string library, bool linux)
        {
            if (string.IsNullOrEmpty(library))
                return;

            string trimmed = library.TrimEnd('\\', '/');
            StringComparison compare = linux ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

            foreach (string known in libraries)
            {
                if (string.Equals(known, trimmed, compare))
                    return;
            }

            libraries.Add(trimmed);
        }

        /// <summary>
        /// The libraries a libraryfolders.vdf names: every "path" key's value, its escaped backslashes
        /// made single (Steam writes "D:\\SteamLibrary"). Older files listed them under number keys
        /// ("1" "D:\\SteamLibrary"); those values are taken as well when they look like a folder.
        /// </summary>
        public static List<string> ParseLibraryFolders(string vdf)
        {
            List<string> paths = new List<string>();

            if (string.IsNullOrEmpty(vdf))
                return paths;

            foreach (string raw in vdf.Split('\n'))
            {
                List<string> tokens = QuotedTokens(raw);

                if (tokens.Count != 2)
                    continue;

                string key = tokens[0];
                string value = tokens[1].Replace("\\\\", "\\");
                bool numbered = key.Length > 0 && char.IsDigit(key[0]) && (value.Contains("\\") || value.StartsWith("/", StringComparison.Ordinal));

                if (string.Equals(key, "path", StringComparison.OrdinalIgnoreCase) || numbered)
                    paths.Add(value);
            }

            return paths;
        }

        /// <summary>The quoted strings of a line, an escaped quote kept inside.</summary>
        private static List<string> QuotedTokens(string line)
        {
            List<string> tokens = new List<string>();
            StringBuilder? token = null;

            for (int at = 0; at < line.Length; at++)
            {
                char ch = line[at];

                if (token == null)
                {
                    if (ch == '"')
                        token = new StringBuilder();

                    continue;
                }

                if (ch == '\\' && at + 1 < line.Length)
                {
                    token.Append(ch).Append(line[++at]);

                    continue;
                }

                if (ch == '"')
                {
                    tokens.Add(token.ToString());
                    token = null;

                    continue;
                }

                token.Append(ch);
            }

            return tokens;
        }

        /// <summary>GOG's folders; firstGame says how many of them are the first game's (the rest
        /// are WithSecondGame's). The first game's folder name is its profile's (GogFolderNames[0]);
        /// the 1+2 bundle's folders keep their names.</summary>
        private static string[] GogCandidateFolders(bool linux, out int firstGame)
        {
            List<string> folders = new List<string>();
            string first = UWGameProfiles.Uw1.GogFolderNames[0];
            string? environment = GetEnvironmentPath();

            if (environment != null)
                folders.Add(environment);

            if (linux)
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

                if (string.IsNullOrEmpty(home))
                    home = "/root";

                folders.Add(Path.Combine(home, "GOG Games/" + first));
                folders.Add(Path.Combine(home, "GOG Games/Ultima Underworld 1+2"));
                folders.Add(Path.Combine(home, "Games/" + first));
                folders.Add(Path.Combine(home, "Games/Heroic/Ultima Underworld 1+2"));
                folders.Add(Path.Combine(home, "Games/gog/ultima-underworld-1-2"));
                folders.Add(Path.Combine(home, ".wine/drive_c/GOG Games/" + first));
                folders.Add(Path.Combine(home, ".wine/drive_c/Program Files (x86)/GOG Galaxy/Games/" + first));
                folders.Add(Path.Combine(home, ".steam/steam/steamapps/compatdata/pfx/drive_c/GOG Games/" + first));
                folders.Add(Path.Combine(home, ".local/share/Steam/steamapps/compatdata/pfx/drive_c/GOG Games/" + first));
                folders.Add("/opt/GOG Games/" + first);
                folders.Add("/usr/local/games/" + first);
                firstGame = folders.Count;

                return WithSecondGame(folders);
            }

            // WHERE THE STORES SAY: GOG's and the EA app's registry entries of the first game come before the
            // usual folders, those of the second before the second's (UWInstallRegistry).
            folders.AddRange(UWInstallRegistry.FoldersOf(UWGameProfiles.Uw1));
            folders.Add(@"C:\GOG Games\" + first);
            folders.Add(@"D:\GOG Games\" + first);
            folders.Add(@"C:\Program Files (x86)\GOG Galaxy\Games\" + first);
            folders.Add(@"C:\Program Files (x86)\GOG.com\" + first);
            folders.Add(@"C:\" + first);
            folders.Add(@"D:\" + first);
            firstGame = folders.Count;

            List<string> all = new List<string>(WithSecondGame(folders));

            all.InsertRange(firstGame, UWInstallRegistry.FoldersOf(UWGameProfiles.Uw2));

            return all.ToArray();
        }

        /// <summary>The list, then the same folders for the second game's own GOG product: every image
        /// holds both games, so one who owns only the second is found too, and the first game's folders
        /// still come first.</summary>
        private static string[] WithSecondGame(List<string> folders)
        {
            List<string> all = new List<string>(folders);

            foreach (string folder in folders)
            {
                if (!folder.EndsWith(s_gameFolders[0], StringComparison.OrdinalIgnoreCase))
                    continue;

                string above = folder.Substring(0, folder.Length - s_gameFolders[0].Length);

                for (int at = 1; at < s_gameFolders.Length; at++)
                    all.Add(above + s_gameFolders[at]);
            }

            return all.ToArray();
        }

        /// <summary>The folder GOG's current installers lay over drive C: in DOSBox:
        /// dosboxULTIMAn_single.conf mounts the installation as C: and then this folder over it
        /// (`mount C "..\cloud_saves" -t overlay`), so the DOS game writes its saves to
        /// cloud_saves/UNDEROMn and reads them there first.</summary>
        public const string CloudSavesFolderName = "cloud_saves";

        /// <summary>The installation folders of the two games' own GOG products, the first's first, and
        /// Steam's first game ("Ultima Underworld I"; its second is "Ultima Underworld II" as
        /// GOG's): the saves of one game are looked for beside the other's installation. Built from the
        /// profiles' GogFolderNames and SteamFolderName, in the order "Ultima Underworld", "Ultima Underworld 2",
        /// "Ultima Underworld II", "Ultima Underworld I". The first is the first game's GOG folder, which
        /// WithSecondGame replaces.</summary>
        private static readonly string[] s_gameFolders = GameFolders();

        private static string[] GameFolders()
        {
            List<string> all = new List<string>();

            foreach (IUWGameProfile game in UWGameProfiles.All)
            {
                foreach (string name in game.GogFolderNames)
                {
                    if (!all.Contains(name))
                        all.Add(name);
                }
            }

            foreach (IUWGameProfile game in UWGameProfiles.All)
            {
                if (!all.Contains(game.SteamFolderName))
                    all.Add(game.SteamFolderName);
            }

            return all.ToArray();
        }

        /// <summary>
        /// The folder holding the game's SAVE1 to SAVE4: in the image's installation when it is the
        /// game's (it has the game's UNDEROM1 or UNDEROM2), else in the game's own GOG product's
        /// installation beside it ("Ultima Underworld 2"; GOG sells one product per game, each with the
        /// whole 1+2 CD as game.gog, but each starts only its own game). Null when there is none.
        ///
        /// WHERE IN AN INSTALLATION: cloud_saves/UNDEROMn when the installation has a cloud_saves folder - that is where DOSBox
        /// writes and reads first, the installer's UNDEROMn holds no saves then; UNDEROMn itself in an
        /// older installation without it.
        /// </summary>
        public static string? GetSavegameFolder(string imagePath, IUWGameProfile game)
        {
            return GetSavegameFolder(imagePath, game, SaveFolderModeEnum.Automatic);
        }

        /// <summary>
        /// WHERE THE SAVES GO. A DOSBox Staging of the player's own may start the game with a configuration that comments the
        /// overlay out, so DOS writes to UNDEROM2 although cloud_saves exists - and GOG's own configuration of the same
        /// install mounts it. Which DOSBox starts the game cannot be read from the files, so AUTOMATIC
        /// follows where the original last ran: SAVE0, its working copy, which it writes on every start and
        /// this port never does - the folder with the newer SAVE0 wins. Without a SAVE0, cloud_saves when the
        /// installation has it and GOG's configuration (dosbox*_single.conf) mounts it as an overlay, else
        /// the folder holding the newest SAVE1 to SAVE4. INSTALLATION takes UNDEROMn whatever is there.
        ///
        /// CLOUD_SAVES IS READ AS DOSBOX'S OVERLAY (GOG Galaxy syncs each local slot and the whole cloud_saves folder, so both
        /// folders can hold slots): a slot is read from cloud_saves when it is
        /// there, else from the installation's UNDEROMn below, as DOSBox shows the original the two folders
        /// laid over each other; every save is written to cloud_saves (SlotFolderToRead, OverlayBaseOf). The
        /// automatic choice of cloud_saves therefore does not hide the older slots of UNDEROMn.
        /// </summary>
        public enum SaveFolderModeEnum
        {
            Automatic,
            CloudSaves,
            Installation
        }

        /// <summary>The stored mode (settings.json's SaveFolder: empty, "CloudSaves", "Installation").</summary>
        public static SaveFolderModeEnum ParseSaveFolderMode(string value)
        {
            return !string.IsNullOrEmpty(value) && Enum.TryParse(value, true, out SaveFolderModeEnum mode) ? mode : SaveFolderModeEnum.Automatic;
        }

        /// <summary>The save games' folder by the mode (see SaveFolderModeEnum); the rest as above.</summary>
        public static string? GetSavegameFolder(string imagePath, IUWGameProfile game, SaveFolderModeEnum mode)
        {
            try
            {
                string install = Path.GetDirectoryName(imagePath);
                string? found = SavegameFolderIn(install, game, mode);

                if (found != null)
                    return found;

                DirectoryInfo? parent = install == null ? null : Directory.GetParent(install);

                foreach (string name in s_gameFolders)
                {
                    found = parent == null ? null : SavegameFolderIn(Path.Combine(parent.FullName, name), game, mode);

                    if (found != null)
                        return found;
                }

                return null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// THE GAMES IN TWO FOLDERS: whoever changes between the original and this
        /// port starts each game from its own installation, wherever that lies, though either image holds
        /// both. So the saves are looked for in the folder chosen for the game first (ownFolder, may be
        /// empty), then as above, then in the other folders given.
        /// </summary>
        public static string? GetSavegameFolder(string imagePath, IUWGameProfile game, SaveFolderModeEnum mode, string ownFolder, IEnumerable<string> otherFolders)
        {
            string? ownImage = FindImage(ownFolder);
            string? found = ownImage == null ? null : SavegameFolderIn(Path.GetDirectoryName(ownImage), game, mode);

            if (found == null)
                found = GetSavegameFolder(imagePath, game, mode);

            if (found != null || otherFolders == null)
                return found;

            foreach (string folder in otherFolders)
            {
                found = SavegameFolderIn(folder, game, mode);

                if (found != null)
                    return found;
            }

            return null;
        }

        /// <summary>Whether a folder is an installation of the game's: it holds the game's save folder (UNDEROM1,
        /// UNDEROM2), as SavegameFolderIn asks before anything else.</summary>
        public static bool HoldsSaveFolder(string install, IUWGameProfile game)
        {
            try
            {
                return !string.IsNullOrEmpty(install) && Directory.Exists(Path.Combine(install, game.SaveFolder));
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>The game's save folder in one installation, or null when the installation is not
        /// the game's (no UNDEROM1 or UNDEROM2 of its own).</summary>
        private static string? SavegameFolderIn(string install, IUWGameProfile game, SaveFolderModeEnum mode)
        {
            if (string.IsNullOrEmpty(install) || !Directory.Exists(Path.Combine(install, game.SaveFolder)))
                return null;

            string own = Path.Combine(install, game.SaveFolder);
            string cloud = Path.Combine(install, CloudSavesFolderName, game.SaveFolder);

            if (mode == SaveFolderModeEnum.Installation)
                return own;

            if (mode == SaveFolderModeEnum.CloudSaves)
                return cloud;

            DateTime ownCopy = WorkingCopy(own);
            DateTime cloudCopy = WorkingCopy(cloud);

            if (ownCopy != DateTime.MinValue || cloudCopy != DateTime.MinValue)
                return cloudCopy > ownCopy ? cloud : own;

            if (Directory.Exists(Path.Combine(install, CloudSavesFolderName)) && MountsCloudSaves(install))
                return cloud;

            DateTime ownNewest = NewestSave(own);
            DateTime cloudNewest = NewestSave(cloud);

            return cloudNewest > ownNewest ? cloud : own;
        }

        /// <summary>The PLAYER.DAT of SAVE0, the original's working copy, written on every start of a game and
        /// never by this port; MinValue for none.</summary>
        private static DateTime WorkingCopy(string folder)
        {
            string file = Path.Combine(folder, "SAVE0", "PLAYER.DAT");

            return File.Exists(file) ? File.GetLastWriteTimeUtc(file) : DateTime.MinValue;
        }

        /// <summary>The file that marks a used slot (UWSavegameSlots).</summary>
        public const string SlotMarkerFile = "LEV.ARK";

        /// <summary>The installation's own UNDEROMn below a save folder cloud_saves/UNDEROMn - what DOSBox's
        /// overlay lays cloud_saves over -, or null when the folder is no cloud_saves one or the installation
        /// has no such folder.</summary>
        public static string? OverlayBaseOf(string saveFolder)
        {
            try
            {
                if (string.IsNullOrEmpty(saveFolder))
                    return null;

                string folder = saveFolder.TrimEnd('\\', '/');
                DirectoryInfo cloud = Directory.GetParent(folder);

                if (cloud == null || cloud.Parent == null
                    || !string.Equals(cloud.Name, CloudSavesFolderName, StringComparison.OrdinalIgnoreCase))
                    return null;

                string baseFolder = Path.Combine(cloud.Parent.FullName, Path.GetFileName(folder));

                return Directory.Exists(baseFolder) ? baseFolder : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>The folder slot slot is read from: SAVEn of the save folder, or, when that is cloud_saves
        /// and holds no save there, the installation's SAVEn below it if that holds one (OverlayBaseOf). Saves
        /// are always written to the save folder's own SAVEn.</summary>
        public static string? SlotFolderToRead(string saveFolder, int slot)
        {
            if (string.IsNullOrEmpty(saveFolder))
                return null;

            string own = Path.Combine(saveFolder, "SAVE" + slot);

            if (File.Exists(Path.Combine(own, SlotMarkerFile)))
                return own;

            string? baseFolder = OverlayBaseOf(saveFolder);

            if (baseFolder == null)
                return own;

            string below = Path.Combine(baseFolder, "SAVE" + slot);

            return File.Exists(Path.Combine(below, SlotMarkerFile)) ? below : own;
        }

        /// <summary>The newest PLAYER.DAT of SAVE1 to SAVE4 in a save folder (SAVE0 is the running game's
        /// working copy); MinValue for none.</summary>
        private static DateTime NewestSave(string folder)
        {
            DateTime newest = DateTime.MinValue;

            for (int slot = 1; slot <= 4; slot++)
            {
                string file = Path.Combine(folder, "SAVE" + slot, "PLAYER.DAT");

                if (File.Exists(file) && File.GetLastWriteTimeUtc(file) > newest)
                    newest = File.GetLastWriteTimeUtc(file);
            }

            return newest;
        }

        /// <summary>Whether GOG's configuration in the installation (dosbox*_single.conf) mounts the
        /// cloud_saves overlay: a line, not a comment, that mounts cloud_saves with -t overlay.</summary>
        public static bool MountsCloudSaves(string install)
        {
            try
            {
                foreach (string conf in Directory.GetFiles(install, "dosbox*_single.conf"))
                {
                    foreach (string line in File.ReadAllLines(conf))
                    {
                        string trim = line.Trim();

                        if (trim.StartsWith("#", StringComparison.Ordinal))
                            continue;

                        string lower = trim.ToLowerInvariant();

                        if (lower.StartsWith("mount ", StringComparison.Ordinal) && lower.Contains(CloudSavesFolderName) && lower.Contains("-t overlay"))
                            return true;
                    }
                }
            }
            catch (Exception)
            {
                return false;
            }

            return false;
        }

        /// <summary>
        /// One file of the game's DATA folder in the image (UW\DATA, UW2\DATA) read straight from
        /// the image, or null when there is no such file or the image cannot be read. For the
        /// self-check, whose extracted cache may lack a file the image has (the FONT*.SYS).
        /// </summary>
        public static byte[]? ReadDataFile(string imagePath, IUWGameProfile game, string fileName)
        {
            return ReadGameFile(imagePath, game, "DATA", fileName);
        }

        /// <summary>One file of one of the game's folders in the image (DATA, CUTS, ...), as ReadDataFile - the main menu
        /// reads the other game's title (CUTS) by it, whose own extraction may not exist yet.</summary>
        public static byte[]? ReadGameFile(string imagePath, IUWGameProfile game, string folder, string fileName)
        {
            try
            {
                using (FileStream stream = new FileStream(imagePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    IsoReader reader = new IsoReader(stream);
                    IsoEntry? uw = reader.Find(reader.Root, game.ImageFolder);
                    IsoEntry? data = uw != null && uw.IsDirectory ? reader.Find(uw, folder) : null;
                    IsoEntry? file = data != null && data.IsDirectory ? reader.Find(data, fileName) : null;

                    return file != null && !file.IsDirectory ? reader.Read(file) : null;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Whether the image holds the game: its folder with the supported build of its program. A
        /// game the image does not hold is not offered. False when the image
        /// cannot be read.
        /// </summary>
        public static bool HasGame(string imagePath, IUWGameProfile game)
        {
            try
            {
                using (FileStream stream = new FileStream(imagePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    IsoReader reader = new IsoReader(stream);
                    IsoEntry? folder = reader.Find(reader.Root, game.ImageFolder);
                    IsoEntry? exe = folder != null && folder.IsDirectory ? reader.Find(folder, game.Executable) : null;

                    return exe != null && !exe.IsDirectory && exe.Size == game.ExecutableSize
                        && IsSupportedExeData(reader.Read(exe), game);
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Makes sure the game's data of the image is extracted below cacheRoot, into the game's
        /// own cache folder (UW1, UW2), and returns the path of its DATA folder, or null with
        /// error set. An existing extraction of the same image (size and time stamp) is reused.
        /// </summary>
        public static string? EnsureExtracted(string imagePath, string cacheRoot, IUWGameProfile game, out string? error,
            Action<long, long>? progress = null)
        {
            error = null;

            FileStream? lockFile = null;

            try
            {
                FileInfo image = new FileInfo(imagePath);

                if (!image.Exists)
                {
                    error = "Image not found: " + imagePath;
                    return null;
                }

                string target = Path.Combine(cacheRoot, game.CacheFolder);
                string marker = Path.Combine(target, MarkerFileName);
                string expected = MarkerText(image);

                if (IsExtracted(target, marker, expected))
                    return Path.Combine(target, "DATA");

                // Two cold starts at once (two tools, or a tool run twice in parallel) would both
                // delete and refill the same .partial folder. The lock file beside it makes the
                // second one wait for the first and then take its result.
                Directory.CreateDirectory(cacheRoot);
                lockFile = TakeLock(target + ".lock", out error);

                if (lockFile == null)
                    return null;

                // The one we waited for has finished it.
                if (IsExtracted(target, marker, expected))
                    return Path.Combine(target, "DATA");

                string temporary = target + ".partial";

                if (Directory.Exists(temporary))
                    Directory.Delete(temporary, true);

                Directory.CreateDirectory(temporary);

                using (FileStream stream = new FileStream(imagePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    IsoReader reader = new IsoReader(stream);
                    IsoEntry? uw = reader.Find(reader.Root, game.ImageFolder);

                    if (uw == null || !uw.IsDirectory)
                    {
                        error = "The image has no " + game.ImageFolder + " folder - is this the GOG version of " + game.Title + "?";
                        return null;
                    }

                    IsoEntry? exeEntry = reader.Find(uw, game.Executable);

                    if (exeEntry == null || exeEntry.IsDirectory)
                    {
                        error = game.Executable + " is missing in the image.";
                        return null;
                    }

                    byte[] exe = reader.Read(exeEntry);

                    if (!IsSupportedExeData(exe, game))
                    {
                        error = "Unsupported " + game.Executable + " (" + exe.Length + " bytes). Only the GOG version of " + game.Title + " is supported.";
                        return null;
                    }

                    File.WriteAllBytes(Path.Combine(temporary, game.Executable), exe);

                    List<IsoEntry> directories = new List<IsoEntry>();

                    foreach (string folder in s_foldersToExtract)
                    {
                        IsoEntry? directory = reader.Find(uw, folder);

                        if (directory == null || !directory.IsDirectory)
                        {
                            error = "Folder " + game.ImageFolder + "\\" + folder + " is missing in the image.";
                            return null;
                        }

                        directories.Add(directory);
                    }

                    // THE SHARE DONE (the port's busy line, UWBusy): the bytes of the folders' files, counted
                    // from their directories first, then reported after every file written.
                    long[] progressBytes = { 0L, 0L };

                    if (progress != null)
                    {
                        foreach (IsoEntry directory in directories)
                            progressBytes[1] += SizeOf(reader, directory);

                        progress(0L, progressBytes[1]);
                    }

                    for (int at = 0; at < directories.Count; at++)
                        ExtractDirectory(reader, directories[at], Path.Combine(temporary, s_foldersToExtract[at]), progress, progressBytes);
                }

                // A save in the old extraction survives it (MoveSaveFolders; the game moves them to the user folder
                // before it extracts, this keeps those of a tool or an older build).
                if (Directory.Exists(target))
                {
                    UWSavegameStore.MoveSaveFolders(target, temporary);
                    Directory.Delete(target, true);
                }

                Directory.Move(temporary, target);
                File.WriteAllText(marker, expected);

                return Path.Combine(target, "DATA");
            }
            catch (Exception exception)
            {
                error = "Extracting " + imagePath + " failed: " + exception.Message;
                return null;
            }
            finally
            {
                if (lockFile != null)
                    lockFile.Dispose();
            }
        }

        private static bool IsExtracted(string target, string marker, string expected)
        {
            return File.Exists(marker) && File.ReadAllText(marker) == expected
                && File.Exists(Path.Combine(Path.Combine(target, "DATA"), "LEV.ARK"));
        }

        /// <summary>
        /// Creates the lock file, waiting while another process holds it. The file is created
        /// new (it fails while it exists) and deleted when it is closed; a lock left behind by a
        /// process that died is taken over once it is older than an extraction ever takes.
        /// Null with error set when the other process does not finish in time.
        /// </summary>
        private static FileStream? TakeLock(string lockPath, out string? error)
        {
            const int WaitMilliseconds = 120000;
            const int PollMilliseconds = 250;
            const int StaleMinutes = 10;

            error = null;

            DateTime deadline = DateTime.UtcNow.AddMilliseconds(WaitMilliseconds);

            while (true)
            {
                try
                {
                    return new FileStream(lockPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                        1, FileOptions.DeleteOnClose);
                }
                catch (IOException)
                {
                    // Held by another process - or left behind by one that died.
                }
                catch (UnauthorizedAccessException)
                {
                    // Windows: the holder's file is being deleted right now.
                }

                try
                {
                    if (File.Exists(lockPath)
                        && DateTime.UtcNow - File.GetLastWriteTimeUtc(lockPath) > TimeSpan.FromMinutes(StaleMinutes))
                    {
                        File.Delete(lockPath);

                        continue;
                    }
                }
                catch (Exception)
                {
                    // Still held after all; wait as for any other holder.
                }

                if (DateTime.UtcNow > deadline)
                {
                    error = "Another program is extracting the game data right now (" + lockPath
                        + "). Try again when it has finished.";

                    return null;
                }

                System.Threading.Thread.Sleep(PollMilliseconds);
            }
        }

        /// <summary>Is this the supported build of the game's program (size and SHA-1)?</summary>
        public static bool IsSupportedExe(string exePath, IUWGameProfile game)
        {
            try
            {
                return File.Exists(exePath) && IsSupportedExeData(File.ReadAllBytes(exePath), game);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool IsSupportedExeData(byte[] exe, IUWGameProfile game)
        {
            if (exe.Length != game.ExecutableSize)
                return false;

            using (SHA1 sha = SHA1.Create())
            {
                byte[] hash = sha.ComputeHash(exe);
                StringBuilder hex = new StringBuilder(hash.Length * 2);

                foreach (byte hashByte in hash)
                    hex.Append(hashByte.ToString("x2"));

                return hex.ToString() == game.ExecutableSha1;
            }
        }

        private static string MarkerText(FileInfo image)
        {
            return "version " + MarkerVersion + "\nsize " + image.Length + "\ntime " + image.LastWriteTimeUtc.Ticks + "\n";
        }

        private static void ExtractDirectory(IsoReader reader, IsoEntry directory, string target, Action<long, long>? progress,
            long[] progressBytes)
        {
            Directory.CreateDirectory(target);

            foreach (IsoEntry entry in reader.List(directory))
            {
                // Upper case as DOS wrote them, whatever the image's directory says: the readers
                // name the files in upper case, and Linux compares the case.
                string path = Path.Combine(target, entry.Name.ToUpperInvariant());

                if (entry.IsDirectory)
                {
                    ExtractDirectory(reader, entry, path, progress, progressBytes);
                }
                else
                {
                    File.WriteAllBytes(path, reader.Read(entry));

                    if (progress != null)
                    {
                        progressBytes[0] += entry.Size;
                        progress(progressBytes[0], progressBytes[1]);
                    }
                }
            }
        }

        /// <summary>The bytes of a directory's files, its subdirectories' with them.</summary>
        private static long SizeOf(IsoReader reader, IsoEntry directory)
        {
            long size = 0L;

            foreach (IsoEntry entry in reader.List(directory))
                size += entry.IsDirectory ? SizeOf(reader, entry) : entry.Size;

            return size;
        }

        /// <summary>A file or directory of an ISO 9660 image.</summary>
        private sealed class IsoEntry
        {
            public string Name = string.Empty;
            public long Extent;
            public long Size;
            public bool IsDirectory;
        }

        /// <summary>
        /// A minimal ISO 9660 reader: primary volume descriptor at sector 16, directory records
        /// with the extent (sector) at +2, the data length at +10, the flags at +25 (bit 1 =
        /// directory) and the name at +33 (length at +32, file names end in ";1"). Plain
        /// 2048-byte sectors, as in game.gog.
        /// </summary>
        private sealed class IsoReader
        {
            private const int SectorSize = 2048;

            private readonly Stream _stream;

            public readonly IsoEntry Root;

            public IsoReader(Stream stream)
            {
                _stream = stream;

                byte[] descriptor = ReadBytes(16L * SectorSize, SectorSize);

                if (descriptor[0] != 1 || Encoding.ASCII.GetString(descriptor, 1, 5) != "CD001")
                    throw new InvalidDataException("Not an ISO 9660 image.");

                Root = ParseRecord(descriptor, 156) ?? throw new InvalidDataException("ISO 9660 root directory missing.");
            }

            public List<IsoEntry> List(IsoEntry directory)
            {
                List<IsoEntry> entries = new List<IsoEntry>();
                byte[] data = Read(directory);
                int pos = 0;

                while (pos < data.Length)
                {
                    int length = data[pos];

                    if (length == 0)
                    {
                        // the rest of this sector is padding
                        pos = ((pos / SectorSize) + 1) * SectorSize;
                        continue;
                    }

                    IsoEntry? entry = ParseRecord(data, pos);

                    if (entry != null && entry.Name != "." && entry.Name != "..")
                        entries.Add(entry);

                    pos += length;
                }

                return entries;
            }

            public IsoEntry? Find(IsoEntry directory, string name)
            {
                foreach (IsoEntry entry in List(directory))
                    if (string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase))
                        return entry;

                return null;
            }

            public byte[] Read(IsoEntry entry)
            {
                return ReadBytes(entry.Extent * SectorSize, (int)entry.Size);
            }

            private static IsoEntry? ParseRecord(byte[] data, int pos)
            {
                if (pos + 34 > data.Length)
                    return null;

                int nameLength = data[pos + 32];

                if (pos + 33 + nameLength > data.Length)
                    return null;

                string name;

                if (nameLength == 1 && data[pos + 33] == 0)
                    name = ".";
                else if (nameLength == 1 && data[pos + 33] == 1)
                    name = "..";
                else
                {
                    name = Encoding.ASCII.GetString(data, pos + 33, nameLength);
                    int version = name.IndexOf(';');

                    if (version >= 0)
                        name = name.Substring(0, version);

                    // files without an extension end in a dot
                    name = name.TrimEnd('.');
                }

                return new IsoEntry
                {
                    Name = name,
                    Extent = BitConverter.ToUInt32(data, pos + 2),
                    Size = BitConverter.ToUInt32(data, pos + 10),
                    IsDirectory = (data[pos + 25] & 2) != 0
                };
            }

            private byte[] ReadBytes(long offset, int count)
            {
                byte[] buffer = new byte[count];
                _stream.Seek(offset, SeekOrigin.Begin);
                int read = 0;

                while (read < count)
                {
                    int chunk = _stream.Read(buffer, read, count - read);

                    if (chunk <= 0)
                        throw new EndOfStreamException("Unexpected end of the image.");

                    read += chunk;
                }

                return buffer;
            }
        }
    }
}
