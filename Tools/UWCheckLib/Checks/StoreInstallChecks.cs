using System.IO;
using UWDataImport;
using UWDataImport.Install;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>The folders, counting each one handed out.</summary>
        private static System.Collections.Generic.IEnumerable<string> CountWalked(string[] folders, System.Action counted)
        {
            foreach (string folder in folders)
            {
                counted();

                yield return folder;
            }
        }

        /// <summary>
        /// THE EA APP AND THE STORES' REGISTRY: the EA release in D:\EA Games and GOG Galaxy in a library of its own. The EA
        /// layout on a made-up folder: the image as DATA\game.bin with the saves in DATA\UNDEROM1, found from the installation
        /// folder and from DATA; and the folders the registry names come first in the search.
        /// </summary>
        private static void CheckStoreInstalls()
        {
            Check.Group("Store installations (EA app, registry)");

            string root = Path.Combine(Path.GetTempPath(), "UWCheckEa_" + System.Guid.NewGuid().ToString("N"));
            string install = Path.Combine(root, "Ultima Underworld 1");
            string data = Path.Combine(install, UWInstallRegistry.EaDataFolder);
            IUWGameProfile uw1 = UWGameProfiles.Uw1;

            try
            {
                Directory.CreateDirectory(Path.Combine(data, uw1.SaveFolder, "SAVE1"));
                File.WriteAllBytes(Path.Combine(data, UWGogInstall.SteamImageFileName), new byte[0]);

                string fromInstall = UWGogInstall.FindImage(install);
                string fromData = UWGogInstall.FindImage(data);

                Check.Str("ea: DATA\\game.bin found from the installation folder and from DATA",
                    Relative(root, fromInstall) + " " + Relative(root, fromData),
                    "Ultima Underworld 1/DATA/game.bin Ultima Underworld 1/DATA/game.bin");
                Check.Str("ea: the saves in DATA\\UNDEROM1, where its DOSBox mounts DATA as C:",
                    Relative(root, UWGogInstall.GetSavegameFolder(fromInstall, uw1)), "Ultima Underworld 1/DATA/UNDEROM1");

                // THE GAME WINDOW'S LIST: a GOG, a Steam and the EA installation beside each other, found once each from any folder
                // that leads to them, by store; a folder without the game's UNDEROMn is none of the game's; the installation a save
                // folder belongs to, cloud_saves stepped over.
                string gog = Path.Combine(root, "Ultima Underworld");
                string steam = Path.Combine(root, "steamapps", "common", "Ultima Underworld I");
                string bare = Path.Combine(root, "Bare");

                Directory.CreateDirectory(Path.Combine(gog, uw1.SaveFolder));
                File.WriteAllBytes(Path.Combine(gog, UWGogInstall.ImageFileName), new byte[0]);
                Directory.CreateDirectory(Path.Combine(steam, uw1.SaveFolder));
                File.WriteAllBytes(Path.Combine(steam, UWGogInstall.SteamImageFileName), new byte[0]);
                Directory.CreateDirectory(bare);
                File.WriteAllBytes(Path.Combine(bare, UWGogInstall.ImageFileName), new byte[0]);

                System.Collections.Generic.List<UWInstallations.Installation> found = UWInstallations.Find(uw1, new[]
                {
                    gog, Path.Combine(gog, uw1.SaveFolder), install, data, steam + "\\", bare, Path.Combine(root, "Nowhere"), null
                });
                string list = string.Join(" ", found.ConvertAll(at => at.Store + ":" + Relative(root, at.Folder)));

                Check.Str("installations: GOG, the EA app, Steam once each by store, a bare image and a missing folder none",
                    list, "Gog:Ultima Underworld EaApp:Ultima Underworld 1/DATA Steam:steamapps/common/Ultima Underworld I");
                Check.Str("installations: none of the second game's (no UNDEROM2); the installation of a save folder, cloud_saves stepped over",
                    UWInstallations.Find(UWGameProfiles.Uw2, new[] { gog, install, steam }).Count + " "
                    + Relative(root, UWInstallations.InstallationOfSaves(Path.Combine(gog, UWGogInstall.CloudSavesFolderName, uw1.SaveFolder))) + " "
                    + Relative(root, UWInstallations.InstallationOfSaves(Path.Combine(data, uw1.SaveFolder))) + " "
                    + Relative(root, UWInstallations.InstallationOfSaves(null)),
                    "0 Ultima Underworld Ultima Underworld 1/DATA none");

                // GitHub issue 49: the other installations are walked only when the image's own has no save folder.
                int walked = 0;
                string ownSaves = UWGogInstall.GetSavegameFolder(Path.Combine(gog, UWGogInstall.ImageFileName), uw1,
                    UWGogInstall.SaveFolderModeEnum.Automatic, string.Empty, CountWalked(new[] { steam }, () => walked++));
                int walkedOwn = walked;
                // An image with no game folder beside it either (the search's last resort).
                string lonely = Path.Combine(root, "Deep", "Lonely");

                Directory.CreateDirectory(lonely);
                File.WriteAllBytes(Path.Combine(lonely, UWGogInstall.ImageFileName), new byte[0]);

                string elsewhere = UWGogInstall.GetSavegameFolder(Path.Combine(lonely, UWGogInstall.ImageFileName), uw1,
                    UWGogInstall.SaveFolderModeEnum.Automatic, string.Empty, CountWalked(new[] { steam }, () => walked++));

                Check.Str("save folder: the other installations not walked when the image's own has the saves, walked when not",
                    Relative(root, ownSaves) + " " + walkedOwn + " " + Relative(root, elsewhere) + " " + walked,
                    "Ultima Underworld/UNDEROM1 0 steamapps/common/Ultima Underworld I/UNDEROM1 1");
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (IOException)
                {
                }
            }

            // Whatever this machine's registry holds: its folders stand before the usual ones of each game.
            string[] candidates = UWGogInstall.GetCandidateFolders(false);
            int usualFirst = System.Array.IndexOf(candidates, @"C:\GOG Games\Ultima Underworld");
            int usualSecond = System.Array.IndexOf(candidates, @"C:\GOG Games\Ultima Underworld 2");
            bool order = usualFirst >= 0 && usualSecond > usualFirst;

            foreach (string folder in UWInstallRegistry.FoldersOf(UWGameProfiles.Uw1))
                order &= System.Array.IndexOf(candidates, folder) >= 0 && System.Array.IndexOf(candidates, folder) < usualFirst;

            foreach (string folder in UWInstallRegistry.FoldersOf(UWGameProfiles.Uw2))
            {
                int at = System.Array.IndexOf(candidates, folder);

                order &= at > usualFirst && at < usualSecond;
            }

            Check.Bool("registry: GOG's and the EA app's folders before the usual ones, each game's in its group", order, true);

            // ISSUE 49: the drives are searched for Steam's libraries once in a run, however often the list is asked for.
            UWGogInstall.GetSteamLibraries(false);

            int searches = UWGogInstall.SteamLibrarySearches;
            System.Collections.Generic.List<string> again = UWGogInstall.GetSteamLibraries(false);

            UWGogInstall.GetCandidateFolders(false);
            again.Add("changed by the caller");
            Check.Str("steam: the libraries searched once in a run, a caller's change not kept",
                (UWGogInstall.SteamLibrarySearches - searches) + " " + UWGogInstall.GetSteamLibraries(false).Contains("changed by the caller"), "0 False");

            // What the Game window would list on this machine, with no folder chosen (the search's folders alone).
            foreach (IUWGameProfile game in new[] { uw1, UWGameProfiles.Uw2 })
            {
                System.Collections.Generic.List<UWInstallations.Installation> here = UWInstallations.Find(game, candidates);

                Check.Pass("installations here of " + game.Game, here.Count == 0 ? "none"
                    : string.Join(" | ", here.ConvertAll(at => at.Store + " " + at.Folder)));
            }
            System.Console.WriteLine("         (this machine's registry: " + string.Join(", ", UWInstallRegistry.FoldersOf(UWGameProfiles.Uw1)) + " | "
                + string.Join(", ", UWInstallRegistry.FoldersOf(UWGameProfiles.Uw2)) + ")");
        }
    }
}
