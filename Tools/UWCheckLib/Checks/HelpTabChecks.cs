using System;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The help window's tabs are classes, each carrying its
    /// saved number (UWHelpTabId). settings.json keeps the open tab as that number (HelpTab), so
    /// the numbers are pinned here: Stats 0 to Controls 6, Combat 7 (the combat log) and Quests 8 (the quest log), a fresh file on Spells, a number out of
    /// range back on Spells as the window's Awake does. Data-free.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckHelpTabIds()
        {
            Check.Group("Help tab ids (UWHelpTabId - cleanup step 8.6)");

            string[] names = { "Stats", "Map", "Notes", "Spells", "Mantras", "Manual", "Controls", "Combat", "Quests" };

            Check.Int("ids: nine tabs", Enum.GetValues(typeof(UWHelpTabId)).Length, names.Length);
            Check.Int("ids: the count", UWHelpTabIds.Count, names.Length);

            for (int at = 0; at < names.Length; at++)
                Check.Str("ids: saved number " + at, ((UWHelpTabId)at).ToString(), names[at]);

            Check.Int("default: a fresh settings file opens the Spells tab", new UWUserData().HelpTab, (int)UWHelpTabId.Spells);
            Check.Int("default: the window's default is the file's", (int)UWHelpTabIds.Default, new UWUserData().HelpTab);

            for (int saved = 0; saved < UWHelpTabIds.Count; saved++)
                Check.Int("saved: " + saved + " read back", (int)UWHelpTabIds.FromSaved(saved), saved);

            Check.Int("saved: -1 keeps Spells", (int)UWHelpTabIds.FromSaved(-1), (int)UWHelpTabId.Spells);
            Check.Int("saved: 9 keeps Spells", (int)UWHelpTabIds.FromSaved(9), (int)UWHelpTabId.Spells);
            Check.Int("saved: 99 keeps Spells", (int)UWHelpTabIds.FromSaved(99), (int)UWHelpTabId.Spells);
        }
    }
}
