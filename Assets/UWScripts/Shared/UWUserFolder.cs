using System;
using System.IO;
using UnityEngine;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// WHERE THE PORT KEEPS ITS OWN FILES: settings.json, graphics.json, the extracted game data (GameData), the
    /// game's folders (UW1, UW2: rules.json, Music), the MT-32 ROMs and the mods.
    ///
    ///   - NORMALLY Unity's persistentDataPath (Windows: AppData\LocalLow\Underworld Revisited\...).
    ///   - PORTABLE: the folder UserData beside the program, when a file portable.txt or a folder UserData lies
    ///     beside it, or the game was started with -portable (a marker file, as Dolphin's portable.txt and
    ///     PCSX2's portable.ini, so a double click keeps it). Where that folder cannot be written (a copy under
    ///     Program Files) the normal folder is used, with a warning in the log. The first start that makes
    ///     UserData copies the normal folder's files into it (issue 32); an empty UserData made by hand starts fresh.
    ///   - Never in the editor: the project is no program folder.
    ///
    /// What stays outside either way: the saves, in the game's installation (UNDEROM1, UNDEROM2), so they stay
    /// those of the DOS game - only a game with no installation of its own anywhere keeps them here, in UNDEROM1 or
    /// UNDEROM2 beside settings.json (UWInstallation.OwnSaveFolder); and Unity's Player.log, which Unity opens
    /// before any of our code runs.
    /// Paths the player chose (the installations, the MT-32 ROMs) are kept relative to the program while
    /// portable and on the same drive, so a stick with the game on it can change its letter (StorePath,
    /// ResolvePath).
    ///
    /// ONE FOR THE PROGRAM (UWSceneObjects.UserFolder), found once.
    /// </summary>
    public sealed class UWUserFolder
    {
        public const string MarkerName = "portable.txt";

        public const string PortableFolderName = "UserData";

        public const string PortableArgument = "-portable";

        private string _path;

        /// <summary>The folder the port's own files go to.</summary>
        public string Path
        {
            get
            {
                if (_path == null)
                    Resolve();

                return _path;
            }
        }

        /// <summary>The files lie beside the program (UserData).</summary>
        public bool IsPortable { get; private set; }

        /// <summary>Why the portable folder could not be used, null where it could or was not asked for.</summary>
        public string Problem { get; private set; }

        private string _programFolder;

        private bool _programFolderKnown;

        /// <summary>The folder the program lies in; null in the editor. Asked of Unity once: Application.dataPath
        /// is the main thread's, and the start's search reads the settings' paths on a worker (UWBusy).</summary>
        public string ProgramFolder
        {
            get
            {
                if (!_programFolderKnown)
                {
                    _programFolder = Application.isEditor ? null : System.IO.Path.GetDirectoryName(Application.dataPath);
                    _programFolderKnown = true;
                }

                return _programFolder;
            }
        }

        /// <summary>The portable folder beside the program; null in the editor.</summary>
        public string PortableFolder => ProgramFolder != null ? System.IO.Path.Combine(ProgramFolder, PortableFolderName) : null;

        /// <summary>Asked for: the marker file, the folder, or the start argument.</summary>
        public bool WantsPortable
        {
            get
            {
                string program = ProgramFolder;

                if (program == null)
                    return false;

                if (File.Exists(System.IO.Path.Combine(program, MarkerName)) || Directory.Exists(PortableFolder))
                    return true;

                foreach (string argument in Environment.GetCommandLineArgs())
                {
                    if (string.Equals(argument, PortableArgument, StringComparison.OrdinalIgnoreCase))
                        return true;
                }

                return false;
            }
        }

        private void Resolve()
        {
            _path = Application.persistentDataPath;
            IsPortable = false;
            Problem = null;

            if (!WantsPortable)
                return;

            string folder = PortableFolder;
            bool isNew = !Directory.Exists(folder);

            try
            {
                Directory.CreateDirectory(folder);

                // Writable: a probe written and taken away again.
                string probe = System.IO.Path.Combine(folder, ".write-probe");

                File.WriteAllText(probe, "ok");
                File.Delete(probe);

                _path = folder;
                IsPortable = true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Problem = error.Message;
                Debug.LogWarning("[Portable] " + folder + " cannot be written (" + error.Message + ") - using " + _path);
                return;
            }

            // THE FIRST PORTABLE START TAKES THE NORMAL FOLDER'S FILES ALONG (GitHub issue 32):
            // portable.txt or -portable with no UserData yet copies what Make portable copies, so the copy
            // starts with the player's settings. AN EMPTY UserData MADE BY HAND STARTS FRESH:
            // the folder alone keeps a copy portable, and as it is there, nothing is copied.
            if (isNew)
            {
                try
                {
                    CopyUserFiles(Application.persistentDataPath, folder);
                    Debug.Log("[Portable] first start in " + folder + ": the files of " + Application.persistentDataPath + " copied over");
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                {
                    Debug.LogWarning("[Portable] copying the files of " + Application.persistentDataPath + " failed (" + error.Message + ")");
                }
            }
        }

        /// <summary>The port's own files from one folder into another, nothing already there overwritten: the
        /// settings, the game folders, the saves of a game without an installation of its own (UNDEROM1, UNDEROM2), the
        /// ROMs and the mods - not the extracted game data, which is made again.</summary>
        private static void CopyUserFiles(string source, string target)
        {
            if (string.IsNullOrEmpty(source) || !Directory.Exists(source)
                || string.Equals(System.IO.Path.GetFullPath(source), System.IO.Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
                return;

            foreach (string file in new[] { "settings.json", "graphics.json" })
            {
                string from = System.IO.Path.Combine(source, file);
                string to = System.IO.Path.Combine(target, file);

                if (File.Exists(from) && !File.Exists(to))
                    File.Copy(from, to);
            }

            // The games' folders by their profiles (UWGameFolder), then the ROMs and the mods.
            foreach (UWDataImport.UWData.IUWGameProfile game in UWDataImport.UWData.UWGameProfiles.All)
            {
                CopyFolder(System.IO.Path.Combine(source, game.GameFolder), System.IO.Path.Combine(target, game.GameFolder));
                CopyFolder(System.IO.Path.Combine(source, game.SaveFolder), System.IO.Path.Combine(target, game.SaveFolder));
            }

            foreach (string folder in new[] { "MT32", UWMods.FolderName })
                CopyFolder(System.IO.Path.Combine(source, folder), System.IO.Path.Combine(target, folder));
        }

        /// <summary>A file or folder in the port's folder.</summary>
        public string Combine(string name)
        {
            return System.IO.Path.Combine(Path, name);
        }

        // ------------------------------------------------- Paths the player chose

        /// <summary>A path as it is kept in settings.json: relative to the program while portable and on the
        /// program's drive, else as it is.</summary>
        public string StorePath(string path)
        {
            string program = ProgramFolder;

            if (!IsPortable || string.IsNullOrEmpty(path) || program == null || !System.IO.Path.IsPathRooted(path))
                return path;

            try
            {
                string full = System.IO.Path.GetFullPath(path);

                if (!string.Equals(System.IO.Path.GetPathRoot(full), System.IO.Path.GetPathRoot(program), StringComparison.OrdinalIgnoreCase))
                    return path;

                return System.IO.Path.GetRelativePath(program, full);
            }
            catch (Exception error) when (error is ArgumentException || error is NotSupportedException || error is PathTooLongException)
            {
                return path;
            }
        }

        /// <summary>A path read from settings.json: a relative one is the program's (StorePath).</summary>
        public string ResolvePath(string path)
        {
            string program = ProgramFolder;

            // The program's folder first: in the editor there is none, and a path with characters no path
            // may hold (a settings fixture's) throws in IsPathRooted on Unity's Mono.
            if (program == null || string.IsNullOrEmpty(path))
                return path;

            try
            {
                if (System.IO.Path.IsPathRooted(path))
                    return path;

                return System.IO.Path.GetFullPath(System.IO.Path.Combine(program, path));
            }
            catch (Exception error) when (error is ArgumentException || error is NotSupportedException || error is PathTooLongException)
            {
                return path;
            }
        }

        // ------------------------------------------------- Making a copy portable

        /// <summary>What the Game window tells about the last MakePortable, null before one.</summary>
        public string PortableAnswer { get; set; }

        /// <summary>
        /// THIS COPY PORTABLE (the Game window's button): writes portable.txt beside the program and copies the
        /// port's files there - the settings, the game folders, the ROMs and the mods; not the extracted game
        /// data, which is made again. Nothing that is already there is overwritten. In force at the next start.
        /// Null where it worked, else why not.
        /// </summary>
        public string MakePortable()
        {
            string program = ProgramFolder;

            if (program == null)
                return "not in the editor";

            string target = PortableFolder;
            string source = Path;

            try
            {
                Directory.CreateDirectory(target);
                // What the file means and how to go back (the folder alone keeps it
                // portable, so deleting this file is not enough).
                File.WriteAllText(System.IO.Path.Combine(program, MarkerName),
                    "Underworld Revisited keeps its settings, its extracted game data and the mods in the folder\n"
                    + "UserData beside the program while this file OR that folder is here.\n"
                    + "\n"
                    + "To go back to the normal user folder, delete this file and the folder UserData - or, to keep\n"
                    + "your settings, first copy what is in UserData to the normal folder:\n"
                    + "\n"
                    + "    " + Application.persistentDataPath + "\n"
                    + "\n"
                    + "The save games are not in UserData: they stay in the game's installation (UNDEROM1, UNDEROM2).\n"
                    + "Only a game with no installation of its own keeps them in UNDEROM1 or UNDEROM2 beside the settings.\n");

                CopyUserFiles(source, target);

                // THE REST OF THIS SESSION WRITES THERE TOO: a scheme chosen after
                // Make portable would otherwise go into the old folder, and the next start would read the copy made before the choice -
                // every setting changed after the button would be lost. The files read at the start stay as they were.
                _path = target;
                IsPortable = true;
                Problem = null;

                return null;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                return error.Message;
            }
        }

        private static void CopyFolder(string from, string to)
        {
            if (!Directory.Exists(from))
                return;

            Directory.CreateDirectory(to);

            foreach (string file in Directory.GetFiles(from))
            {
                string targetFile = System.IO.Path.Combine(to, System.IO.Path.GetFileName(file));

                if (!File.Exists(targetFile))
                    File.Copy(file, targetFile);
            }

            foreach (string folder in Directory.GetDirectories(from))
                CopyFolder(folder, System.IO.Path.Combine(to, System.IO.Path.GetFileName(folder)));
        }
    }
}
