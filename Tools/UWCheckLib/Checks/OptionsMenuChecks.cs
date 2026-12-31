using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The classic options menu's state machine (UWOptionsMenuModel). Pinned: the
    /// pictures of every screen, the highlight each starts with, the key stepping that stops at
    /// the ends and skips the headings, which slots can be chosen, what each choice does, and the
    /// Ctrl shortcut's flag that closes the panel after a music or sound choice.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static string OptionsEntries(UWOptionsMenuModel model)
        {
            string entries = string.Empty;

            for (int at = 0; at < UWOptionsMenuModel.EntryCount; at++)
                entries += (at > 0 ? " " : string.Empty) + model.EntryAt(at);

            return entries;
        }

        private static void CheckOptionsMenu()
        {
            Check.Group("Options menu (UWOptionsMenuModel - cleanup step 5.18)");

            UWOptionsMenuModel.Settings on = new UWOptionsMenuModel.Settings(true, true, 2);
            UWOptionsMenuModel.Settings off = new UWOptionsMenuModel.Settings(false, false, 0);
            UWOptionsMenuModel menu = new UWOptionsMenuModel();

            ExpectBool("closed: not open", menu.IsOpen, false);
            ExpectInt("closed: no background", menu.Background, UWOptionsMenuModel.NoPicture);
            Check.Str("closed: no pictures", OptionsEntries(menu), "-1 -1 -1 -1 -1 -1 -1");

            // THE TOP MENU: seven buttons, SAVE lit at once.
            menu.Open();
            ExpectBool("top: open", menu.IsOpen && menu.Page == UWOptionsMenuModel.PageEnum.Top, true);
            ExpectInt("top: the background of all option buttons", menu.Background, 1);
            Check.Str("top: save, restore, music, sound, detail, return, quit", OptionsEntries(menu), "6 8 10 12 14 16 18");
            ExpectInt("top: SAVE is lit at once (per user, 2026-09-26)", menu.KeyEntry, 0);
            ExpectBool("top: every entry can be chosen", menu.IsEntryClickable(0) && menu.IsEntryClickable(6), true);
            ExpectInt("top: the lit entry shows its second picture", menu.PictureOf(0), 7);
            ExpectInt("top: the others their first", menu.PictureOf(1), 8);

            // THE KEYS: one step at a time, stopping at the ends.
            menu.StepKey(-1);
            ExpectInt("keys: Up at the top stays", menu.KeyEntry, 0);
            menu.StepKey(1);
            ExpectInt("keys: Down moves one", menu.KeyEntry, 1);

            for (int at = 0; at < 10; at++)
                menu.StepKey(1);

            ExpectInt("keys: Down stops at QUIT", menu.KeyEntry, 6);
            ExpectInt("keys: without a highlight Down starts on the first usable entry", menu.StepKeyEntry(-1, 1), 0);
            ExpectInt("keys: without a highlight Up starts on the last", menu.StepKeyEntry(-1, -1), 6);
            menu.HighlightByClick(2);
            ExpectBool("keys: a click moves the highlight (per user, 2026-09-27)", menu.IsLit(2) && !menu.IsLit(6), true);
            menu.ResetKeyEntryIfPageChanged();
            ExpectInt("keys: the same page keeps its highlight", menu.KeyEntry, 2);

            // SAVE: the view asks whether saving refuses, then shows the screen.
            UWOptionsMenuModel.Outcome outcome = menu.Choose(UWOptionsMenuModel.TopSave, on);
            ExpectBool("save: SAVE asks the view first, the page stays", outcome.Action == UWOptionsMenuModel.ActionEnum.AskSave
                && menu.Page == UWOptionsMenuModel.PageEnum.Top, true);
            menu.ShowSave();
            Check.Str("save: the heading, four slots and cancel", OptionsEntries(menu), "6 30 32 34 36 24 -1");
            ExpectInt("save: the background of the save buttons", menu.Background, 2);
            ExpectInt("save: the first slot is lit", menu.KeyEntry, 1);
            ExpectBool("save: the heading cannot be chosen", menu.IsEntryClickable(0), false);
            menu.StepKey(-1);
            ExpectInt("save: Up does not step onto the heading", menu.KeyEntry, 1);
            ExpectInt("save: without a highlight Down starts on the first slot", menu.StepKeyEntry(-1, 1), 1);
            ExpectInt("save: without a highlight Up starts on cancel", menu.StepKeyEntry(-1, -1), 5);
            outcome = menu.Choose(3, on);
            ExpectBool("save: slot III starts the name", outcome.Action == UWOptionsMenuModel.ActionEnum.BeginSaveName && outcome.Value == 3, true);
            outcome = menu.Choose(UWOptionsMenuModel.SlotCancel, on);
            ExpectBool("save: cancel goes back to the top menu", outcome.Action == UWOptionsMenuModel.ActionEnum.None
                && menu.Page == UWOptionsMenuModel.PageEnum.Top && menu.KeyEntry == 0, true);

            // RESTORE: the list goes into the scroll, a slot restores or says nothing is there.
            outcome = menu.Choose(UWOptionsMenuModel.TopRestore, on);
            ExpectBool("restore: the view lists the games", outcome.Action == UWOptionsMenuModel.ActionEnum.ListSaves, true);
            Check.Str("restore: the heading, four slots and cancel", OptionsEntries(menu), "46 30 32 34 36 24 -1");
            ExpectInt("restore: the first slot is lit", menu.KeyEntry, 1);
            outcome = menu.Choose(4, on);
            ExpectBool("restore: slot IV restores, the screen stays", outcome.Action == UWOptionsMenuModel.ActionEnum.Restore && outcome.Value == 4
                && menu.Page == UWOptionsMenuModel.PageEnum.Restore, true);
            menu.Choose(UWOptionsMenuModel.SlotCancel, on);
            ExpectBool("restore: cancel goes back to the top menu", menu.Page == UWOptionsMenuModel.PageEnum.Top, true);

            // DETAIL: the label of the current level one pixel up and left, the level lit.
            menu.Choose(UWOptionsMenuModel.TopDetail, on);
            Check.Str("detail: the label of HIGH, the four levels, DONE", OptionsEntries(menu), "55 -1 38 40 42 44 28");
            ExpectInt("detail: the detail background", menu.Background, 5);
            ExpectInt("detail: the current level is lit", menu.KeyEntry, 4);
            ExpectBool("detail: the label lies one pixel up and left", menu.EntryOffset(0) == (-1, -1) && menu.EntryOffset(2) == (0, 0), true);
            ExpectBool("detail: the label and the gap cannot be chosen, the levels can",
                !menu.IsEntryClickable(0) && !menu.IsEntryClickable(1) && menu.IsEntryClickable(2) && menu.IsEntryClickable(6), true);
            outcome = menu.Choose(3, on);
            ExpectBool("detail: MEDIUM sets level 1", outcome.Action == UWOptionsMenuModel.ActionEnum.SetDetail && outcome.Value == 1, true);
            menu.ShowDetail(1);
            ExpectBool("detail: shown anew with the new level", menu.EntryAt(0) == 54 && menu.KeyEntry == 3, true);
            outcome = menu.Choose(5, on);
            ExpectBool("detail: VERY HIGH sets level 3 and opens the effects screen",
                outcome.Action == UWOptionsMenuModel.ActionEnum.SetDetailAndOpenEffects && outcome.Value == 3, true);
            menu.Choose(6, on);
            ExpectBool("detail: DONE goes back to the top menu", menu.Page == UWOptionsMenuModel.PageEnum.Top, true);

            // MUSIC AND SOUND: the state at the top, the button of the current state lit.
            menu.Choose(UWOptionsMenuModel.TopMusic, on);
            Check.Str("music: MUSIC IS ON, TURN MUSIC, ON, OFF, DONE", OptionsEntries(menu), "47 51 20 22 26 -1 -1");
            ExpectInt("music: the on-off background", menu.Background, 4);
            ExpectInt("music: ON is lit while music is on", menu.KeyEntry, 2);
            ExpectBool("music: only ON, OFF and DONE can be chosen",
                !menu.IsEntryClickable(1) && menu.IsEntryClickable(2) && menu.IsEntryClickable(4) && !menu.IsEntryClickable(5), true);
            outcome = menu.Choose(3, on);
            ExpectBool("music: OFF switches it off and stays on the screen",
                outcome.Action == UWOptionsMenuModel.ActionEnum.SetMusic && outcome.Value == 0 && !outcome.ClosesPanel
                && menu.Page == UWOptionsMenuModel.PageEnum.Music, true);
            ExpectBool("music: the screen shows MUSIC IS OFF with OFF lit", menu.EntryAt(0) == 48 && menu.KeyEntry == 3, true);
            outcome = menu.Choose(4, off);
            ExpectBool("music: DONE switches nothing and goes back to the top menu",
                outcome.Action == UWOptionsMenuModel.ActionEnum.None && menu.Page == UWOptionsMenuModel.PageEnum.Top, true);
            menu.Choose(UWOptionsMenuModel.TopSound, off);
            Check.Str("sound: SOUND IS OFF, TURN SOUND, ON, OFF, DONE", OptionsEntries(menu), "50 52 20 22 26 -1 -1");
            ExpectInt("sound: OFF is lit while sound is off", menu.KeyEntry, 3);
            outcome = menu.Choose(2, off);
            ExpectBool("sound: ON switches it on", outcome.Action == UWOptionsMenuModel.ActionEnum.SetSound && outcome.Value == 1
                && menu.EntryAt(0) == 49, true);
            menu.Choose(4, on);

            // QUIT: NO lit, YES back to the main menu with the panel closed.
            menu.Choose(UWOptionsMenuModel.TopQuit, on);
            Check.Str("quit: the question's two buttons", OptionsEntries(menu), "-1 -1 57 59 -1 -1 -1");
            ExpectInt("quit: NO is lit", menu.KeyEntry, 3);
            ExpectBool("quit: only YES and NO can be chosen", menu.IsEntryClickable(2) && menu.IsEntryClickable(3) && !menu.IsEntryClickable(4), true);
            menu.Choose(3, on);
            ExpectBool("quit: NO goes back to the top menu", menu.Page == UWOptionsMenuModel.PageEnum.Top, true);
            menu.Choose(UWOptionsMenuModel.TopQuit, on);
            outcome = menu.Choose(2, on);
            ExpectBool("quit: YES closes the panel and goes to the main menu",
                outcome.Action == UWOptionsMenuModel.ActionEnum.QuitToMainMenu && outcome.ClosesPanel, true);

            // RETURN TO GAME closes; closed, nothing is shown.
            menu.ShowTop();
            outcome = menu.Choose(UWOptionsMenuModel.TopReturn, on);
            ExpectBool("return: closes the panel without another action", outcome.Action == UWOptionsMenuModel.ActionEnum.None && outcome.ClosesPanel, true);
            menu.Close();
            ExpectBool("closed: no page, no pictures, no background", !menu.IsOpen && menu.Background == UWOptionsMenuModel.NoPicture
                && OptionsEntries(menu) == "-1 -1 -1 -1 -1 -1 -1", true);

            // THE CTRL SHORTCUT (ovr130_7E8): opened by it, the music and sound screens close the
            // whole panel after their choice; opened by the button, the flag is clear.
            menu.Open();
            menu.MarkOpenedByShortcut();
            ExpectBool("shortcut: the flag is set", menu.OpenedByShortcut, true);
            menu.Choose(UWOptionsMenuModel.TopMusic, on);
            outcome = menu.Choose(2, on);
            ExpectBool("shortcut: ON on the music screen switches and closes the panel",
                outcome.Action == UWOptionsMenuModel.ActionEnum.SetMusic && outcome.Value == 1 && outcome.ClosesPanel, true);
            menu.Close();
            ExpectBool("shortcut: closing clears the flag", menu.OpenedByShortcut, false);
            menu.Open();
            menu.MarkOpenedByShortcut();
            menu.Choose(UWOptionsMenuModel.TopSound, on);
            outcome = menu.Choose(4, on);
            ExpectBool("shortcut: DONE on the sound screen switches nothing and closes the panel",
                outcome.Action == UWOptionsMenuModel.ActionEnum.None && outcome.ClosesPanel, true);
            menu.Close();
            menu.Open();
            ExpectBool("button: opened by the button the flag is clear", menu.OpenedByShortcut, false);
            menu.Choose(UWOptionsMenuModel.TopSave, on);
            menu.ShowSave();
            menu.ShowTop();
            ExpectBool("shortcut: the flag survives the screens until the panel closes", menu.OpenedByShortcut, false);
        }
    }
}
