using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The player's settings as an object (UWUserSettings) over a port that keeps the file in memory: read once and only when
    /// asked for, written by Save and by the paths at once, not written while suspended and once after a drag; a changed
    /// setting reported to the port; the layout's snapshot; the layout of each game (UseLayoutOf); the settings of a test run
    /// (UseDefaultsKeepingPlaces). Data-free.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private sealed class MemorySettingsPort : IUWUserSettingsPort
        {
            public string File;

            public int Loads;

            public int Saves;

            public int Replacements;

            public readonly List<UWSettingDef> Changes = new List<UWSettingDef>();

            public UWUserData Load()
            {
                Loads++;

                return File == null ? null : UWSettingsJson.Read(File);
            }

            public void Save(UWUserData data)
            {
                Saves++;
                File = UWSettingsJson.Write(data);
            }

            public string ToText(UWUserData data) => UWSettingsJson.Write(data);

            public UWUserData FromText(string text) => UWSettingsJson.Read(text);

            public string StorePath(string path) => path?.Replace(@"X:\", "~");

            public string ResolvePath(string path) => path?.Replace("~", @"X:\");

            public void Changed(UWUserSettings settings, UWSettingDef setting) => Changes.Add(setting);

            public void Replaced(UWUserSettings settings) => Replacements++;
        }

        private static void CheckSettingsObject()
        {
            Check.Group("The player's settings as an object (UWUserSettings)");

            CheckSettingsKept();
            CheckSettingsSaving();
            CheckSettingsLayouts();
            CheckSettingsOfATestRun();
        }

        private static void CheckSettingsKept()
        {
            MemorySettingsPort port = new MemorySettingsPort();
            UWUserSettings settings = new UWUserSettings(port);

            Check.Int("made: the file is not read yet", port.Loads, 0);
            Check.Int("no file: the defaults", settings.HelpTab, new UWUserSettings().HelpTab);
            Check.Bool("asked twice: read once", settings.Data == settings.Data && port.Loads == 1, true);

            settings.HelpTab = 3;
            Check.Int("a value changed: not written before Save", port.Saves, 0);
            settings.Save();

            UWUserSettings again = new UWUserSettings(port);

            Check.Int("the next start reads what was saved", again.HelpTab, 3);

            again.GogInstallPath = @"X:\Games\UW1";
            Check.Int("a path is written at once", port.Saves, 2);
            Check.Str("in the file as the port stores it", again.Data.GogInstallPath, @"~Games\UW1");
            Check.Str("read as the disk knows it", new UWUserSettings(port).GogInstallPath, @"X:\Games\UW1");

            again.PassPeacefulUw1 = true;
            Check.Bool("peaceful people: a switch for each game", again.PassesPeaceful(UWGame.Uw1) && !again.PassesPeaceful(UWGame.Uw2), true);

            again.Changed(UWUserSettingsTable.DebugKeys);
            Check.Bool("a row's change is reported to the port", port.Changes.Count == 1 && port.Changes[0] == UWUserSettingsTable.DebugKeys, true);

            UWUserSettings bare = new UWUserSettings();

            bare.HelpTab = 2;
            bare.Changed(UWUserSettingsTable.DebugKeys);
            bare.Save();
            Check.Int("without a port: values, nothing kept", bare.HelpTab, 2);
        }

        private static void CheckSettingsSaving()
        {
            MemorySettingsPort port = new MemorySettingsPort();
            UWUserSettings settings = new UWUserSettings(port);

            settings.SaveWhenSettled(() =>
            {
                settings.Save();
                settings.Save();
            });

            Check.Bool("a drag: pending, not written", port.Saves == 0 && settings.HasPendingSave, true);
            settings.FlushPending();
            settings.FlushPending();
            Check.Bool("the button up: written once", port.Saves == 1 && !settings.HasPendingSave, true);

            settings.SaveSuspended = true;
            settings.Save();
            Check.Int("suspended: not written", port.Saves, 1);
            settings.SaveSuspended = false;
            settings.Save();
            Check.Int("no longer suspended: written", port.Saves, 2);
        }

        private static void CheckSettingsLayouts()
        {
            MemorySettingsPort port = new MemorySettingsPort();
            UWUserSettings settings = new UWUserSettings(port);
            int percent = settings.ModernUiPercent;
            UWUserSettings.LayoutSnapshot snapshot = settings.TakeLayoutSnapshot();

            settings.ModernUiPercent = percent + 10;
            Check.Bool("the layout differs from its snapshot", !settings.LayoutEquals(snapshot), true);
            settings.RestoreLayout(snapshot);
            Check.Bool("put back from the snapshot", settings.LayoutEquals(snapshot) && settings.ModernUiPercent == percent, true);

            settings.ModernUiPercent = percent + 10;
            settings.HelpTab = 4;

            int stamp = settings.LayoutStamp;

            settings.UseLayoutOf(UWGame.Uw1);
            Check.Bool("the first game's layout is in force: nothing swapped", settings.LayoutStamp == stamp && port.Saves == 0, true);

            settings.UseLayoutOf(UWGame.Uw2);
            Check.Bool("the second game begins with the default layout", settings.ModernUiPercent == percent && settings.LayoutStamp == stamp + 1, true);
            Check.Int("what is no layout stays", settings.HelpTab, 4);
            settings.ModernUiPercent = percent + 20;
            settings.Save();

            UWUserSettings again = new UWUserSettings(port);

            again.UseLayoutOf(UWGame.Uw1);
            Check.Int("after a restart the first game has its own again", again.ModernUiPercent, percent + 10);
            again.UseLayoutOf(UWGame.Uw2);
            Check.Int("and the second game its own", again.ModernUiPercent, percent + 20);
        }

        private static void CheckSettingsOfATestRun()
        {
            MemorySettingsPort port = new MemorySettingsPort();
            UWUserSettings settings = new UWUserSettings(port);

            settings.GogInstallPath = @"X:\UW1";
            settings.HelpTab = 5;

            int saves = port.Saves;

            settings.UseDefaultsKeepingPlaces();
            Check.Bool("a test run: the places stay, the rest is the defaults",
                settings.GogInstallPath == @"X:\UW1" && settings.HelpTab == new UWUserSettings().HelpTab, true);
            Check.Bool("the pictures of the settings follow, the file is not written", port.Replacements == 1 && port.Saves == saves, true);
        }
    }
}
