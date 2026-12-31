#nullable enable

namespace UWDataImport.UWData
{
    public static partial class UWTextEnglish
    {
        /// <summary>The modern game menu (UWModernGameMenu): the main
        /// page top down, the save and restore pages, the save name, the detail page.</summary>
        private static void Menu()
        {
            Add("menu.title", "Game menu");
            Add("menu.work_in_progress", "Beta");
            Add("menu.uw2_alpha_info", "Beta\n- Classic interface: checked\n- Rules compared with the original\n- Played through to the end\n- Modern interface: as in the first game\n\nBug reports are welcome.");
            // GitHub issue 36: above the version in the main menu's corner; {0} the release's title or tag. A click on it
            // opens the release page (the line reads "New: 0.20.0 - Theme", with no "click to open").
            Add("menu.update_available", "New: {0}");
            Add("menu.resume", "Resume");
            Add("menu.save_game", "Save game");
            Add("menu.combat_log", "Combat log");
            Add("menu.restore_game", "Restore game");
            Add("menu.edit_layout", "Edit layout");
            Add("menu.preset.classic", "Classic");
            Add("menu.preset.wide", "Wide");
            Add("menu.preset.4by3", "4:3");
            Add("menu.preset.classic_modular", "Classic Modular");
            Add("menu.preset.modern", "Modern");
            Add("menu.preset.customize", "Customize");
            Add("menu.quit", "Quit to the main menu");
            Add("menu.back", "Back");

            Add("menu.save_slot_title", "Save game {0}");
            Add("menu.save_name", "Name of the save game:");
            Add("menu.save", "Save");
            Add("menu.cancel", "Cancel");

            Add("menu.detail.title", "Detail");
            Add("menu.detail.low", "Low");
            Add("menu.detail.medium", "Medium");
            Add("menu.detail.high", "High");
            // VeryHigh, the viewer's own values: a line, no button.
            Add("menu.detail.custom", "Custom");
        }
    }
}
