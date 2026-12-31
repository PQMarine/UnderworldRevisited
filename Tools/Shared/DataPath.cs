using System.IO;
using UWDataImport;
using UWDataImport.Install;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Finds the game data for the command line tools, exactly as the game does it
    /// (see UWInstallation.DataPath): a DATA folder as it is, a GOG installation folder or
    /// game.gog itself is extracted into a cache once and reused afterwards. Without a path
    /// the tools search the same list as the game (UWGogInstall.GetCandidateFolders: the
    /// environment variable UW_DATA, then the common installation folders).
    ///
    /// The cache is the tools' own (the temp folder), not the game's (persistentDataPath): the
    /// tools do not know the player's company and product names, and a tool run never touches
    /// the game's folders. UWGogInstall locks each cache while it is being filled.
    ///
    /// PER GAME: the image holds both games, each extracted
    /// into a cache folder of its own (UW1, UW2). Without a game the first; a DATA folder given
    /// directly is taken as it is, for whichever game it is.
    /// </summary>
    public static class DataPath
    {
        /// <summary>The file by which a data folder is recognised.</summary>
        public const string MarkerFile = "LEV.ARK";

        /// <summary>Returns the first game's DATA folder, or null with error set.</summary>
        public static string Resolve(string path, out string error)
        {
            return Resolve(path, UWGameProfiles.Uw1, out error);
        }

        /// <summary>Returns the game's DATA folder, or null with error set.</summary>
        public static string Resolve(string path, IUWGameProfile game, out string error)
        {
            error = null;

            if (!string.IsNullOrEmpty(path) && File.Exists(Path.Combine(path, MarkerFile)))
                return path;

            string image = UWGogInstall.FindImage(path);

            if (image == null)
            {
                error = "Neither a DATA folder with " + MarkerFile + " nor a game.gog or game.bin in: " + path;

                return null;
            }

            string cacheRoot = Path.Combine(Path.GetTempPath(), "UnderworldRevisited");
            string data = UWGogInstall.EnsureExtracted(image, cacheRoot, game, out string extractError);

            if (data == null)
                error = extractError ?? "Could not extract the image.";

            return data;
        }

        /// <summary>The data of the first candidate that holds the first game (UW_DATA, then the
        /// common installation folders), or null with error set.</summary>
        public static string Find(out string error)
        {
            return Find(UWGameProfiles.Uw1, out error);
        }

        /// <summary>The data of the first candidate that holds the game: a DATA folder (the first
        /// game's only, as UW_DATA named it before there was a second) or an image holding it.</summary>
        public static string Find(IUWGameProfile game, out string error)
        {
            string[] candidates = UWGogInstall.GetCandidateFolders(System.OperatingSystem.IsLinux());

            foreach (string candidate in candidates)
            {
                bool dataFolder = game == UWGameProfiles.Uw1 && File.Exists(Path.Combine(candidate, MarkerFile));
                string image = dataFolder ? null : UWGogInstall.FindImage(candidate);

                // The first game's image is taken as before, an unsupported build then failing in Resolve
                // with its reason; another game's must hold it, or the next candidate is tried.
                if (!dataFolder && (image == null || (game != UWGameProfiles.Uw1 && !UWGogInstall.HasGame(image, game))))
                    continue;

                return Resolve(candidate, game, out error);
            }

            error = "No game data found. Pass the path, or set UW_DATA to the DATA folder, the GOG or Steam"
                + " installation folder or the image (game.gog, game.bin). Searched: " + string.Join("; ", candidates);

            return null;
        }

        /// <summary>
        /// UW.EXE belongs to the installation, not to DATA. The game looks in the data folder
        /// first and then one level up (UWSettings.ExePath); the extracted GOG cache has it
        /// above DATA. Null if there is none. The first game's program unless game names another.
        /// </summary>
        public static string FindExe(string dataPath, IUWGameProfile game = null)
        {
            if (string.IsNullOrEmpty(dataPath))
                return null;

            string executable = (game ?? UWGameProfiles.Uw1).Executable;
            string inData = Path.Combine(dataPath, executable);

            if (File.Exists(inData))
                return inData;

            DirectoryInfo parent = Directory.GetParent(dataPath);
            string above = parent == null ? null : Path.Combine(parent.FullName, executable);

            return above != null && File.Exists(above) ? above : null;
        }

        /// <summary>The folder next to DATA that holds the cutscenes or the sound files.
        /// Null if it does not exist.</summary>
        public static string FindSiblingFolder(string dataPath, string name)
        {
            DirectoryInfo parent = string.IsNullOrEmpty(dataPath) ? null : Directory.GetParent(dataPath);
            string folder = parent == null ? null : Path.Combine(parent.FullName, name);

            return folder != null && Directory.Exists(folder) ? folder : null;
        }
    }
}
