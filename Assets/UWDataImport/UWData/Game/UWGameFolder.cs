#nullable enable

using System;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE GAME'S FOLDER beside settings.json: what belongs to one game lies in a folder of its own - UW1/rules.json,
    /// UW1/Music -, what belongs to the player stays beside settings.json for both games (settings.json,
    /// graphics.json, the MT-32 ROMs). The extracted game data has its own cache per game
    /// (GameData/UW1), the saves lie in the game's own folder (UNDEROM1).
    ///
    /// The folder is the game's profile's (IUWGameProfile.GameFolder): the caller names the game.
    ///
    /// A file that an earlier version kept beside settings.json moves into the game's folder on
    /// the first start (AdoptLegacyFile): rules.json. Those versions knew the
    /// first game only, so only its folder adopts them.
    /// </summary>
    public static class UWGameFolder
    {
        /// <summary>The folder of Ultima Underworld 1 (its profile's).</summary>
        public const string Uw1 = UWGameProfileUw1.GameFolderName;

        /// <summary>The game's folder under root (the folder of settings.json).</summary>
        public static string Under(string root, IUWGameProfile game)
        {
            return Path.Combine(root ?? string.Empty, game.GameFolder);
        }

        /// <summary>
        /// The path of fileName in the game's folder under root. When an earlier version left the
        /// file beside settings.json and the first game's folder has none yet, it is moved there first
        /// (log says so); when both exist, nothing is overwritten - the game's file counts and
        /// warn names the old one. A move that fails leaves the old file where it is, used from
        /// there, and warns. Another game's folder never takes the old file: it was the first game's.
        /// </summary>
        public static string AdoptLegacyFile(string root, IUWGameProfile game, string fileName, Action<string> log, Action<string> warn)
        {
            string folder = Under(root, game);
            string target = Path.Combine(folder, fileName);
            string legacy = Path.Combine(root, fileName);

            if (!game.AdoptsLegacyFiles || !File.Exists(legacy))
                return target;

            if (File.Exists(target))
            {
                warn.Invoke(fileName + " exists twice: " + target + " is used, " + legacy
                    + " (from an earlier version) is not - merge or remove it.");

                return target;
            }

            try
            {
                Directory.CreateDirectory(folder);
                File.Move(legacy, target);
                log.Invoke(fileName + " moved into the game's folder: " + target);
            }
            catch (Exception error)
            {
                warn.Invoke(fileName + " not moved into " + folder + " (" + error.Message + "): used from its old place, " + legacy + ".");

                return legacy;
            }

            return target;
        }
    }
}
