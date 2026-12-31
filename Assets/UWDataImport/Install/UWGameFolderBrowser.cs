#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport.UWData;

namespace UWDataImport.Install
{
    /// <summary>
    /// The logic of the game folder dialog, engine-free: the installations found in
    /// the usual folders, the current folder with its subfolders (or the drives), and whether
    /// the current folder can be used. The host only draws it (Unity: UWSetupMenu).
    /// </summary>
    public class UWGameFolderBrowser
    {
        public const string ImageFileName = UWGogInstall.ImageFileName;

        /// <summary>The image's names as the texts show them: "game.gog or game.bin" (GOG, Steam).</summary>
        public static string ImageNames => UWGogInstall.ImageFileName + " / " + UWGogInstall.SteamImageFileName;

        /// <summary>Installations with an image (GOG's game.gog, Steam's game.bin) among the candidates, in their order.</summary>
        public List<string> Found { get; } = new List<string>();

        /// <summary>The folder being looked at; empty means the list of drives.</summary>
        public string CurrentPath { get; private set; } = string.Empty;

        /// <summary>Subfolders of CurrentPath, or the drive roots.</summary>
        public List<string> Entries { get; } = new List<string>();

        public string Status { get; private set; } = string.Empty;

        public bool StatusIsError { get; private set; }

        public bool IsDriveList => string.IsNullOrEmpty(CurrentPath);

        public bool CanUseCurrent => HasImage(CurrentPath);

        /// <summary>Looks through the candidates and starts at the remembered folder, the first
        /// installation found, or the drives.</summary>
        public void Open(IEnumerable<string> candidates, string remembered)
        {
            Found.Clear();

            foreach (string candidate in candidates)
            {
                if (HasImage(candidate))
                    Found.Add(candidate);
            }

            if (!string.IsNullOrEmpty(remembered) && Directory.Exists(remembered))
                Browse(remembered);
            else
                Browse(Found.Count > 0 ? Found[0] : string.Empty);

            if (Found.Count == 0 && string.IsNullOrEmpty(remembered))
                SetStatus(UWText.T("setup.folder.none_found"), false);
        }

        /// <summary>Goes to a folder; an empty or missing path shows the drives.</summary>
        public void Browse(string path)
        {
            Entries.Clear();

            if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
            {
                CurrentPath = string.Empty;

                Entries.AddRange(GetDrives());

                UpdateStatus();

                return;
            }

            CurrentPath = Path.GetFullPath(path);

            try
            {
                string[] folders = Directory.GetDirectories(CurrentPath);

                Array.Sort(folders, StringComparer.OrdinalIgnoreCase);

                foreach (string folder in folders)
                {
                    if (IsVisible(folder))
                        Entries.Add(folder);
                }
            }
            catch (Exception error)
            {
                SetStatus(UWText.F("setup.folder.unreadable", error.Message), true);

                return;
            }

            UpdateStatus();
        }

        /// <summary>One folder up; from a drive root to the list of drives. Trimming the backslash
        /// off "C:\" leaves "C:", which Windows reads as the current folder of that drive - so Up
        /// would never reach the drives.</summary>
        public void Up()
        {
            if (IsDriveList)
                return;

            DirectoryInfo parent = new DirectoryInfo(CurrentPath).Parent;

            Browse(parent == null ? string.Empty : parent.FullName);
        }

        /// <summary>The ready drives, for the drive list and a row of drive buttons.</summary>
        public List<string> GetDrives()
        {
            List<string> drives = new List<string>();

            // ON LINUX every mount point is a
            // "drive" to .NET - dozens of snap loops and the system's own file systems, which
            // overlap as buttons. What a player wants there: the root, the home folder, and
            // the disks and sticks mounted under /media, /run/media or /mnt.
            if (Path.DirectorySeparatorChar == '/')
            {
                drives.Add("/");

                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

                if (!string.IsNullOrEmpty(home) && Directory.Exists(home))
                    drives.Add(home);

                try
                {
                    foreach (DriveInfo drive in DriveInfo.GetDrives())
                    {
                        string root = drive.RootDirectory.FullName;

                        if (drive.IsReady && (root.StartsWith("/media/") || root.StartsWith("/run/media/") || root.StartsWith("/mnt/"))
                            && !drives.Contains(root))
                            drives.Add(root);
                    }
                }
                catch (Exception)
                {
                    // The root and the home folder suffice.
                }

                return drives;
            }

            try
            {
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    if (drive.IsReady)
                        drives.Add(drive.RootDirectory.FullName);
                }
            }
            catch (Exception)
            {
                // None to show.
            }

            return drives;
        }

        /// <summary>The short name of a drive button: the Windows letter with its colon, "/" for
        /// the Unix root, "Home" for the home folder, else the mount's own name.</summary>
        public static string GetDriveLabel(string drive)
        {
            if (drive == "/")
                return "/";

            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            if (!string.IsNullOrEmpty(home) && drive.TrimEnd('/') == home.TrimEnd('/'))
                return UWText.T("setup.folder.home");

            string trimmed = drive.TrimEnd('\\', '/');

            if (trimmed.Length <= 2)
                return trimmed;

            string name = Path.GetFileName(trimmed);

            return string.IsNullOrEmpty(name) ? trimmed : name;
        }

        /// <summary>The name to show for an entry: the whole root for a drive, else the folder
        /// name, marked when it holds the image.</summary>
        public string GetDisplayName(string entry)
        {
            string name = IsDriveList ? entry : Path.GetFileName(entry);

            string? image = UWGogInstall.ImageIn(entry);

            return image != null ? name + "    (" + Path.GetFileName(image) + ")" : name;
        }

        public void SetStatus(string text, bool error)
        {
            Status = text;
            StatusIsError = error;
        }

        public static bool HasImage(string folder)
        {
            try
            {
                return UWGogInstall.ImageIn(folder) != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void UpdateStatus()
        {
            if (CanUseCurrent)
                SetStatus(UWText.F("setup.folder.usable", Path.GetFileName(UWGogInstall.ImageIn(CurrentPath))), false);
            else if (!IsDriveList)
                SetStatus(UWText.F("setup.folder.no_image", ImageNames), false);
            else
                SetStatus(UWText.T("setup.folder.choose"), false);
        }

        /// <summary>No hidden or system folders, and none starting with $ or a dot.</summary>
        private static bool IsVisible(string folder)
        {
            string name = Path.GetFileName(folder);

            if (name.StartsWith("$") || name.StartsWith("."))
                return false;

            try
            {
                return (File.GetAttributes(folder) & (FileAttributes.Hidden | FileAttributes.System)) == 0;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
