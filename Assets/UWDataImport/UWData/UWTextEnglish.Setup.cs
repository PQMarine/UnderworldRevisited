namespace UWDataImport.UWData
{
	public static partial class UWTextEnglish
	{
		/// <summary>The setup bar and its dialogs (cleanup step 8.5, 2026-10-24): the bar's items, each
		/// dialog's own texts in the order of its rows (the page rows' text ids are "setup." and the
		/// row's id), the key and button notices, the folder dialog and the status lines of
		/// UWGameFolderBrowser. The setting rows' own texts are setting.* (UWTextEnglish.Settings.cs).</summary>
		private static void fSetup()
		{
			// The bar.
			fAdd("setup.bar.game", "Game");
			fAdd("setup.bar.motion", "Motion");
			fAdd("setup.bar.graphics", "Graphics");
			fAdd("setup.bar.display", "Display");
			fAdd("setup.bar.controls", "Controls");
			fAdd("setup.bar.sound", "Sound");
			fAdd("setup.bar.colours", "Colours");
			fAdd("setup.done", "Done");

			// The values of the slider rows that are words.
			fAdd("setup.format.steps_off", "Off");
			fAdd("setup.format.steps", "{0} steps");

			// Game.
			fAdd("setup.game.title", "Game");
			fAdd("setup.bar.gameplay", "Gameplay");
			fAdd("setup.bar.interface", "Interface");
			fAdd("setup.interface.title", "Interface");
			fAdd("setup.interface.intro", "How the interface looks and behaves, in both schemes. Where things stand on the screen is set in the layout editor (modern scheme, game menu).");
			fAdd("setup.interface.texts", "Texts");
			fAdd("setup.interface.modern", "Modern scheme");
			fAdd("setup.interface.freeopens", "Freeing the pointer opens:");
			fAdd("setup.interface.windows", "Windows");
			fAdd("setup.bar.mods", "Mods");
			fAdd("setup.gameplay.title", "Gameplay");
			fAdd("setup.gameplay.intro", "These options change how the game plays. Off is always as in the original.");
			fAdd("setup.gameplay.original", "As the original");
			fAdd("setup.gameplay.next_load", "Both switches take effect only at the next start or load.");
			fAdd("setup.gameplay.aids", "Aids");
			fAdd("setup.game.installation", "Installation");
			fAdd("setup.game.other_folder", "Other folder...");
			fAdd("setup.game.search_installations", "Search for other installations");
			fAdd("setup.game.searching", "Searching...");
			fAdd("menu.busy.loading", "Loading");
			fAdd("menu.busy.searching_game", "Looking for the game in the usual folders");
			fAdd("menu.busy.extracting", "Unpacking the game files from game.gog (only after an installation or an update)");
			fAdd("menu.busy.mods", "Applying the mods to the game files");
			fAdd("menu.busy.searching_saves", "Looking for save games in the usual folders");
			fAdd("setup.game.store.gog", "GOG");
			fAdd("setup.game.store.steam", "Steam");
			fAdd("setup.game.store.ea", "EA app");
			fAdd("setup.game.store.other", "Own folder");
			fAdd("setup.game.saves", "Saves: {0}");
			fAdd("setup.game.saves_overlay", "Saves: {0}, a slot empty there from {1} beneath, as in DOSBox");
			fAdd("setup.game.saves_none", "Saves: no save folder found");
			fAdd("setup.game.quit", "Quit");

			// Motion.
			fAdd("setup.motion.title", "Motion");
			fAdd("setup.motion.hint",
				"How you move. The game uses the movement code of the original. Here you choose how often it calculates and how the picture follows.");
			fAdd("setup.motion.bob.hint",
				"The bobbing of the view and the weapon while walking, and the rocking of the view while swimming: like the original, smoothed with your own strength, or off if it makes you uneasy.");

			// Graphics.
			fAdd("setup.graphics.title", "Graphics");
			fAdd("setup.graphics.mode", "Mode");
			fAdd("setup.graphics.mode.palette", "Palette");
			fAdd("setup.graphics.mode.colours", "Palette colours");
			fAdd("setup.graphics.mode.remastered", "Remastered");
			fAdd("setup.graphics.mode.hint",
				"Palette: the original's picture. Palette colours: real light and shadows, drawn in the original's colours. Remastered: the modern look.");
			fAdd("setup.graphics.effects", "Effects");
			fAdd("setup.graphics.effects.open", "Effects...");
			fAdd("setup.graphics.view_original", "Original");
			fAdd("setup.graphics.view_orig", "Orig.");
			fAdd("setup.graphics.factor_locked", "4x needs a window 1600 pixels tall");

			// Display.
			fAdd("setup.display.title", "Display");
			fAdd("setup.display.hint.editor",
				"In the editor the Game view decides the size - the choice is kept and takes effect in the built game.");
			fAdd("setup.display.hint", "Takes effect at once and is kept for the next start.");
			fAdd("setup.display.resolution", "Resolution");
			fAdd("setup.display.desktop", "(desktop)");

			// Controls, both tabs.
			fAdd("setup.controls.tab.keyboard", "Keyboard and mouse");
			fAdd("setup.controls.tab.gamepad", "Gamepad");
			fAdd("setup.controls.keyboard.hint",
				"Click an entry to change it, then press the new key or mouse button. Escape keeps the old one. The pointer movement itself is fixed, and the interface panels always use the physical mouse buttons. The gamepad has its own tab.");
			fAdd("setup.controls.clear.hint", "Right-click an entry to leave it empty.");
			fAdd("setup.controls.press_key", "Press a key or button...");
			fAdd("setup.controls.conflict_key", "This key is also used for \"{0}\".");
			fAdd("setup.controls.back_to_default", "Back to default");
			fAdd("setup.controls.debug_cleared", "Left empty, their keys are used above: {0}");
			fAdd("setup.controls.gamepad.hint",
				"Click an entry to change it, then press the new button on the gamepad. Escape on the keyboard keeps the old one. One stick walks, the other looks (in the classic scheme it turns and tilts) - swap them below.");
			fAdd("setup.gamepad.press_button", "Press a button...");
			fAdd("setup.gamepad.conflict_button", "This button is also used for \"{0}\".");
			fAdd("setup.gamepad.no_pad", "no pad");
			fAdd("setup.gamepad.stick_now", "now {0} %");

			// Sound.
			fAdd("setup.sound.title", "Sound");
			fAdd("setup.sound.hint",
				"Sound comes from the emulated AdLib card, as in 1992; the music can also play its MT-32 version on General MIDI. The original only knew on and off, and the same two switches sit in the options panel in the game; the volumes are ours. The two switches belong to the save game, as in the original - a save loaded here brings the state it was saved with, the volumes stay.");
			fAdd("setup.sound.mt32_roms", "MT-32 ROMs: {0}");
			fAdd("setup.sound.mt32_problem", "MT-32: {0}");
			fAdd("setup.sound.mt32_no_roms", "no MT-32 or CM-32L ROMs in that folder");
			fAdd("setup.sound.mt32_missing", "the MT-32 emulation is missing on this system ({0})");
			fAdd("setup.sound.open_folder", "Open folder");
			fAdd("setup.mods.title", "Mods");
			fAdd("setup.mods.title_overridden", "Mods (-mods)");
			fAdd("setup.mods.folder", "Folder: {0}");
			fAdd("setup.mods.none", "No mods yet. A mod is a folder, a zip or an editor's .uwmod in the folder Mods - the button below opens it.");
			fAdd("setup.mods.up", "Up");
			fAdd("setup.mods.down", "Down");
			fAdd("setup.mods.next_start", "Changes take effect at the next start or load. The order and the switches are kept in Mods/order.json.");
			fAdd("setup.mods.version", "version {0}");
			fAdd("setup.mods.kind_uwmod", "editor mod (.uwmod)");
			fAdd("setup.mods.by", "By {0}");
			fAdd("setup.mods.licence", "Licence: {0}");
			fAdd("setup.mods.state_loaded", "Loaded");
			fAdd("setup.mods.state_off", "Not loaded: switched off");
			fAdd("setup.mods.state_refused", "Not loaded: {0}");
			fAdd("msg.mods.save_differs", "This save game was made with other mods.");
			fAdd("msg.mods.save_missing", "Not in force now: {0}");
			fAdd("msg.mods.save_new", "New since: {0}");
			fAdd("setup.mods.conflict", "Not loaded: changes the same files as {0} ({1}), which comes first. Switch one of them off, or move this one above it to load it instead.");
			fAdd("setup.mods.no_readme", "This mod has no description.");
			fAdd("setup.mods.write_failed", "order.json could not be written: {0}");
			fAdd("setup.mods.other_game", "Not loaded: for {0} only");
			fAdd("setup.mods.where", "In Mods: {0}");
			fAdd("setup.mods.fix_no_manifest", "A zip needs its mod.json at the top or in its one top folder. A plain folder without a mod.json is taken as a folder of mods and searched one level deeper.");
			fAdd("setup.mods.fix_bad_manifest", "The mod.json cannot be read - the line above says where. Check the commas, the quotation marks and the brackets.");
			fAdd("setup.mods.fix_no_id", "The mod.json needs an id of lower case letters, digits, - and ., the same in every version - by custom yourname.mod-name.");
			fAdd("setup.mods.fix_bad_zip", "The zip cannot be opened: it may be damaged or no zip at all. Download or pack it again, or put in the unpacked folder instead.");
			fAdd("setup.game.open_log", "Log");
			fAdd("setup.game.open_mods", "Mods");
			fAdd("setup.game.open_userdata", "UserData");
			fAdd("setup.game.portable", "Portable: data in UserData beside the game");
			fAdd("setup.game.portable_problem", "Portable: UserData beside the game cannot be written ({0})");
			fAdd("setup.game.user_folder", "Settings in the user folder");
			fAdd("setup.game.make_portable", "Make portable");
			fAdd("setup.game.portable_restart", "Made portable - restart the game to use it");
			fAdd("setup.game.portable_failed", "Not made portable: {0}");
			fAdd("setup.sound.recordings", "Recordings: {0} pieces");
			fAdd("setup.sound.recordings_none", "Recordings: none in this folder");

			// Colours.
			fAdd("setup.colours.title", "Colours");
			fAdd("setup.colours.hint",
				"Pulls apart the colours that are hard to tell apart, for the whole game. It is the usual daltonisation: what the eye loses is put back into the channels it can see.");
			fAdd("setup.colours.flask.health", "Health");
			fAdd("setup.colours.flask.poisoned", "Poisoned");
			fAdd("setup.colours.flask.mana", "Mana");

			// Palette effects.
			fAdd("setup.palette.title", "Palette effects");
			fAdd("setup.palette.drag", "drag here to move");
			fAdd("setup.palette.hint",
				"Our own effects for the original's palette (mode Palette). They only make a surface lighter or darker by the original's shade steps, so every pixel keeps a palette colour - but turned up they quickly take away the look of the original. 0 is off.");
			fAdd("setup.palette.hint.not_low",
				"Our own effects for the original's palette - they show in the mode Palette only, which is not chosen at the moment. 0 is off.");
			fAdd("setup.palette.preset", "Preset");
			fAdd("setup.palette.preset.off", "Off");
			fAdd("setup.palette.preset.subtle", "Subtle");
			fAdd("setup.palette.preset.full", "Full");
			fAdd("setup.palette.preset.own", "Own");

			// The game folder.
			fAdd("setup.folder.title", "Game folder");
			fAdd("setup.folder.hint", "Choose the folder of your GOG, Steam or EA app installation of Ultima Underworld - the one that contains game.gog (GOG) or game.bin (Steam, in the EA app's DATA folder).");
			fAdd("setup.folder.hint2", "Choose the folder of your GOG, Steam or EA app installation of Ultima Underworld II if it lies apart from the first game's - the one that contains game.gog or game.bin. The save games of that installation are used.");
			fAdd("setup.folder.found", "Found:  {0}");
			fAdd("setup.folder.drives", "Drives:");
			fAdd("setup.folder.home", "Home");
			fAdd("setup.folder.up", "Up");
			fAdd("setup.folder.none_found", "No GOG, Steam or EA app installation was found in the usual folders. Please choose it.");
			fAdd("setup.folder.unreadable", "This folder cannot be read: {0}");
			fAdd("setup.folder.usable", "{0} found - this folder can be used.");
			fAdd("setup.folder.no_image", "No {0} in this folder.");
			fAdd("setup.folder.choose", "Choose the drive and folder of your GOG, Steam or EA app installation.");
			fAdd("setup.folder.preparing", "Preparing the game data...");
			fAdd("setup.folder.no_data", "The game data could not be read from this folder.");
			fAdd("setup.folder.use", "Use this folder");
			fAdd("setup.folder.cancel", "Cancel");
		}
	}
}
