#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UWDataImport.UWData;

namespace UWDataImport.Install
{
    /// <summary>
    /// THE INSTALLATIONS FOUND, BY STORE: the Game window lists what was found - GOG, Steam, the EA
    /// app, a folder of one's own - with the save folder the port takes. Engine-free, from the folders the search walks
    /// (UWGogInstall.GetCandidateFolders) and any the player chose.
    ///
    /// The store is read from the files: game.gog is GOG's image, game.bin Steam's, game.bin in a folder DATA the EA
    /// app's (it keeps the image, DOSBox and UNDEROMn there). GOG Galaxy and GOG's offline installer cannot be told apart:
    /// their files are the same (goggame-galaxyFileList.ini in both) and the registry names only the last one installed;
    /// both are GOG.
    /// </summary>
    public static class UWInstallations
    {
        public enum StoreEnum
        {
            Gog,
            Steam,
            EaApp,
            Other
        }

        /// <summary>One installation of a game: the folder holding the image and the game's UNDEROMn.</summary>
        public sealed class Installation
        {
            public StoreEnum Store;

            public string Folder = string.Empty;

            public string? Image;
        }

        /// <summary>The store an image comes from by its name and folder; Other for none.</summary>
        public static StoreEnum StoreOf(string? image)
        {
            if (string.IsNullOrEmpty(image))
                return StoreEnum.Other;

            string name = Path.GetFileName(image);

            if (string.Equals(name, UWGogInstall.ImageFileName, StringComparison.OrdinalIgnoreCase))
                return StoreEnum.Gog;

            if (!string.Equals(name, UWGogInstall.SteamImageFileName, StringComparison.OrdinalIgnoreCase))
                return StoreEnum.Other;

            string folder = Path.GetFileName(Path.GetDirectoryName(image) ?? string.Empty);

            return string.Equals(folder, UWInstallRegistry.EaDataFolder, StringComparison.OrdinalIgnoreCase) ? StoreEnum.EaApp : StoreEnum.Steam;
        }

        /// <summary>
        /// The installations of game among the folders, in their order, each once: a folder counts when it leads to an
        /// image (UWGogInstall.FindImage) whose folder holds the game's own save folder (UNDEROM1, UNDEROM2) - the
        /// installation of that game's product, where its saves are.
        /// </summary>
        public static List<Installation> Find(IUWGameProfile game, IEnumerable<string> folders)
        {
            List<Installation> found = new List<Installation>();

            if (game == null)
                return found;

            foreach (string candidate in folders)
            {
                string? image = UWGogInstall.FindImage(candidate);
                string? folder = image == null ? null : Path.GetDirectoryName(image);

                if (folder == null || !HasSaveFolder(folder, game) || IndexOf(found, folder) >= 0)
                    continue;

                found.Add(new Installation { Store = StoreOf(image), Folder = folder, Image = image });
            }

            return found;
        }

        /// <summary>Where in the list an installation folder is, -1 when it is not there.</summary>
        public static int IndexOf(List<Installation> list, string folder)
        {
            if (string.IsNullOrEmpty(folder))
                return -1;

            for (int at = 0; at < list.Count; at++)
            {
                if (SameFolder(list[at].Folder, folder))
                    return at;
            }

            return -1;
        }

        /// <summary>Two paths name one folder: compared whole, without a trailing separator, ignoring case off Linux.</summary>
        public static bool SameFolder(string one, string other)
        {
            if (string.IsNullOrEmpty(one) || string.IsNullOrEmpty(other))
                return false;

            try
            {
                string fullOne = Path.GetFullPath(one).TrimEnd('\\', '/');
                string fullOther = Path.GetFullPath(other).TrimEnd('\\', '/');

                return string.Equals(fullOne, fullOther, IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>The installation a save folder belongs to: UNDEROMn's parent, cloud_saves/UNDEROMn's parent's parent.
        /// Null for none.</summary>
        public static string? InstallationOfSaves(string saveFolder)
        {
            if (string.IsNullOrEmpty(saveFolder))
                return null;

            try
            {
                DirectoryInfo parent = Directory.GetParent(saveFolder.TrimEnd('\\', '/'));

                if (parent != null && parent.Parent != null
                    && string.Equals(parent.Name, UWGogInstall.CloudSavesFolderName, StringComparison.OrdinalIgnoreCase))
                    parent = parent.Parent;

                return parent == null ? null : parent.FullName;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static bool HasSaveFolder(string folder, IUWGameProfile game)
        {
            try
            {
                return Directory.Exists(Path.Combine(folder, game.SaveFolder));
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool IsLinux()
        {
            try
            {
                return RuntimeInformation.IsOSPlatform(OSPlatform.Linux);
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
