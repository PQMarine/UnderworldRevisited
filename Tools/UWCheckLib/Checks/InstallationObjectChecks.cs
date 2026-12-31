using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport.Install;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The game and its folders as an object (UWInstallation) over a made-up folder and a port that notes what is asked:
    /// a developer's folders before the player's, the first game's only; an image that cannot be used gives its reason and is
    /// tried once per choice of folders; the installation found last before a search; saves left in the cache moved out; the
    /// chosen game replaced where the installation lacks it; the scripted save folder. The common folders of this machine
    /// are never searched here. Data-free.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private sealed class MadeUpInstallationPort : IUWInstallationPort
        {
            public readonly List<UWInstallationWorkEnum> Work = new List<UWInstallationWorkEnum>();

            public string Mods = string.Empty;

            public int WarmUps;

            public void WarmUp() => WarmUps++;

            public bool IsMainThread => true;

            public string UserFolder { get; set; }

            public bool IsLinux => false;

            public string DeveloperInstallFolder { get; set; }

            public string DeveloperDataFolder { get; set; }

            public string DeveloperSaveFolder { get; set; }

            public bool ForcesSetup { get; set; }

            public string ModsKey(IUWGameProfile game) => Mods;

            public string ApplyMods(string extraction, IUWGameProfile game) => extraction;

            public void Working(UWInstallationWorkEnum work) => Work.Add(work);

            public void Extracted(long done, long total)
            {
            }
        }

        private static void CheckInstallationObject()
        {
            Check.Group("The game and its folders as an object (UWInstallation)");

            string root = Path.Combine(Path.GetTempPath(), "UWCheckInstallation_" + Guid.NewGuid().ToString("N"));
            Action<string> errors = UWLog.ErrorSink;
            Action<string> warnings = UWLog.WarningSink;

            try
            {
                CheckInstallationOfADeveloper(Path.Combine(root, "Developer"));
                CheckInstallationImage(Path.Combine(root, "Player"));
            }
            finally
            {
                UWLog.ErrorSink = errors;
                UWLog.WarningSink = warnings;

                if (Directory.Exists(root))
                    Directory.Delete(root, true);
            }
        }

        private static void CheckInstallationOfADeveloper(string root)
        {
            string data = Path.Combine(root, "UNDEROM1", "DATA");
            string program = Path.Combine(root, "UNDEROM1", UWGameProfiles.Uw1.Executable);

            Directory.CreateDirectory(data);
            File.WriteAllBytes(Path.Combine(data, "LEV.ARK"), new byte[0]);

            // The setup forced: the second game then finds nothing without a search of this machine.
            MadeUpInstallationPort port = new MadeUpInstallationPort { UserFolder = root, DeveloperDataFolder = data, ForcesSetup = true };
            UWRunScript script = new UWRunScript();
            UWInstallation installation = new UWInstallation(port, new UWUserSettings(), script);

            Check.Bool("before the start sets it: the first game", installation.Game == UWGameProfiles.Uw1, true);
            Check.Str("a developer's DATA folder is used as it is", installation.DataPath, data);
            Check.Str("the saves above it", installation.SavegameRoot, Path.Combine(root, "UNDEROM1"));
            Check.Str("no program there: none", installation.ExePath ?? "none", "none");

            File.WriteAllBytes(program, new byte[0]);
            Check.Str("the program above the DATA folder", installation.ExePath, program);
            Check.Str("unchanged by mods: the original is the same", installation.OriginalExePath, program);

            port.DeveloperSaveFolder = Path.Combine(root, "Saves") + "\\";
            Check.Str("a developer's save folder wins", installation.SavegameRoot, Path.Combine(root, "Saves"));

            int asks = installation.SavegameRootAsks;

            script.SavegameRoot = "Scratch";
            Check.Str("the scripted save folder before all", installation.SavegameRoot, "Scratch");
            Check.Int("which counts no ask", installation.SavegameRootAsks, asks);
            script.SavegameRoot = null;

            installation.Game = UWGameProfiles.Uw2;
            Check.Str("the second game takes none of the three", (installation.DataPath ?? "none") + " " + (installation.SavegameRoot ?? "none") + " "
                + (installation.ExePath ?? "none"), "none none none");
            Check.Int("and nothing was searched", installation.CandidateSearches + installation.OtherSaveSearches, 0);

            installation.WarmUp();
            Check.Int("the port is warmed up for the worker", port.WarmUps, 1);
        }

        private static void CheckInstallationImage(string root)
        {
            string first = Path.Combine(root, "First");
            string second = Path.Combine(root, "Second");
            string user = Path.Combine(root, "User");
            string left = Path.Combine(user, "GameData", UWGameProfiles.Uw1.CacheFolder, "SAVE1");
            List<string> errors = new List<string>();
            List<string> warnings = new List<string>();

            UWLog.ErrorSink = errors.Add;
            UWLog.WarningSink = warnings.Add;

            foreach (string folder in new[] { first, second })
            {
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, UWGogInstall.ImageFileName), new byte[0]);
            }

            Directory.CreateDirectory(left);
            File.WriteAllBytes(Path.Combine(left, "LEV.ARK"), new byte[1]);
            File.WriteAllBytes(Path.Combine(left, "PLAYER.DAT"), new byte[1]);

            MadeUpInstallationPort port = new MadeUpInstallationPort { UserFolder = user };
            UWUserSettings settings = new UWUserSettings { FoundInstallPath = first };
            UWInstallation installation = new UWInstallation(port, settings);

            Check.Str("the installation found last, without a search", installation.FindImage(UWGameProfiles.Uw1) + " " + installation.CandidateSearches,
                Path.Combine(first, UWGogInstall.ImageFileName) + " 0");
            Check.Str("an image that is none: no data", installation.DataPath ?? "none", "none");
            Check.Bool("with the reason", !string.IsNullOrEmpty(installation.LastError), true);
            Check.Str("and no image in use", installation.ImagePath ?? "none", "none");
            Check.Bool("a save left in the cache is moved out", File.Exists(Path.Combine(installation.OwnSaveFolder(UWGameProfiles.Uw1), "SAVE1", "LEV.ARK"))
                && !Directory.Exists(left), true);

            _ = installation.DataPath;
            Check.Int("asked again: not tried again", errors.Count, 1);
            settings.GogInstallPath = second;
            _ = installation.DataPath;
            Check.Int("another folder chosen: tried again", errors.Count, 2);
            port.Mods = "a mod";
            _ = installation.DataPath;
            Check.Int("other mods: tried again", errors.Count, 3);

            Check.Str("a developer's folder before the player's", InstallFolderWith(installation, port, first) + " " + installation.InstallFolder,
                first + " " + second);

            settings.GogInstallPathUw2 = first;
            Check.Str("the second game's own folder for it alone", Relative(root, installation.FindImage(UWGameProfiles.Uw2)) + " "
                + Relative(root, installation.FindImage(UWGameProfiles.Uw1)), "First/" + UWGogInstall.ImageFileName + " Second/" + UWGogInstall.ImageFileName);

            Check.Int("an image without the second game: the first only", installation.Offered().Count, 1);
            _ = installation.Offered();
            Check.Int("looked at once", installation.Lookups, 1);
            settings.Game = "Uw2";
            Check.Bool("the second game chosen but not there: the first, with a warning", installation.ChosenGame() == UWGameProfiles.Uw1 && warnings.Count == 1, true);
            settings.GogInstallPathUw2 = second;
            _ = installation.Offered();
            Check.Int("another folder: looked at again", installation.Lookups, 2);

            port.ForcesSetup = true;
            settings.GogInstallPath = string.Empty;
            settings.GogInstallPathUw2 = string.Empty;
            Check.Str("the setup forced: nothing found until a folder is chosen", installation.FindImage(UWGameProfiles.Uw1) ?? "none", "none");
            Check.Bool("the line goes back to loading", port.Work[port.Work.Count - 1] == UWInstallationWorkEnum.Loading, true);
        }

        private static string InstallFolderWith(UWInstallation installation, MadeUpInstallationPort port, string developer)
        {
            port.DeveloperInstallFolder = developer;

            string folder = installation.InstallFolder;

            port.DeveloperInstallFolder = null;

            return folder;
        }
    }
}
