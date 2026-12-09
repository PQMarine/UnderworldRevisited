namespace UWDataImport.UWData
{
	public static partial class UWTextEnglish
	{
		/// <summary>The modern game menu (UWModernGameMenu, cleanup step 8.5, 2026-10-24): the main
		/// page top down, the save and restore pages, the save name, the detail page.</summary>
		private static void fMenu()
		{
			fAdd("menu.title", "Game menu");
			fAdd("menu.work_in_progress", "Beta");
			fAdd("menu.uw2_alpha_info", "Beta\n- Classic interface: checked\n- Rules compared with the original\n- Played through to the end\n- Modern interface: as in the first game\n\nBug reports are welcome.");
			// GitHub issue 36: above the version in the main menu's corner; {0} the release's title or tag. A click on it
			// opens the release page (per user, 2026-11-11: "New: 0.20.0 - Theme", no "click to open" in the line).
			fAdd("menu.update_available", "New: {0}");
			fAdd("menu.resume", "Resume");
			fAdd("menu.save_game", "Save game");
			fAdd("menu.combat_log", "Combat log");
			fAdd("menu.restore_game", "Restore game");
			fAdd("menu.edit_layout", "Edit layout");
			fAdd("menu.preset.classic", "Classic");
			fAdd("menu.preset.wide", "Wide");
			fAdd("menu.preset.4by3", "4:3");
			fAdd("menu.preset.classic_modular", "Classic Modular");
			fAdd("menu.preset.modern", "Modern");
			fAdd("menu.preset.customize", "Customize");
			fAdd("menu.quit", "Quit to the main menu");
			fAdd("menu.back", "Back");

			fAdd("menu.save_slot_title", "Save game {0}");
			fAdd("menu.save_name", "Name of the save game:");
			fAdd("menu.save", "Save");
			fAdd("menu.cancel", "Cancel");

			fAdd("menu.detail.title", "Detail");
			fAdd("menu.detail.low", "Low");
			fAdd("menu.detail.medium", "Medium");
			fAdd("menu.detail.high", "High");
			// VeryHigh, the viewer's own values: a line, no button (cleanup 8d.3).
			fAdd("menu.detail.custom", "Custom");
		}
	}
}
