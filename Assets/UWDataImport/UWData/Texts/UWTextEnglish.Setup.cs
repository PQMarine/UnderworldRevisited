#nullable enable

namespace UWDataImport.UWData
{
    public static partial class UWTextEnglish
    {
        /// <summary>The setup bar and its dialogs: the bar's items, each
        /// dialog's own texts in the order of its rows (the page rows' text ids are "setup." and the
        /// row's id), the key and button notices, the folder dialog and the status lines of
        /// UWGameFolderBrowser. The setting rows' own texts are setting.* (UWTextEnglish.Settings.cs).</summary>
        private static void Setup()
        {
            // The bar.
            Add("setup.bar.game", "Game");
            Add("setup.bar.motion", "Motion");
            Add("setup.bar.graphics", "Graphics");
            Add("setup.bar.display", "Display");
            Add("setup.bar.controls", "Controls");
            Add("setup.bar.sound", "Sound");
            Add("setup.bar.colours", "Colours");
            Add("setup.done", "Done");

            // The values of the slider rows that are words.
            Add("setup.format.steps_off", "Off");
            Add("setup.format.steps", "{0} steps");

            // Game.
            Add("setup.game.title", "Game");
            Add("setup.bar.gameplay", "Gameplay");
            Add("setup.bar.interface", "Interface");
            Add("setup.interface.title", "Interface");
            Add("setup.interface.intro", "How the interface looks and behaves, in both schemes. Where things stand on the screen is set in the layout editor (modern scheme, game menu).");
            Add("setup.interface.texts", "Texts");
            Add("setup.interface.modern", "Modern scheme");
            Add("setup.interface.freeopens", "Freeing the pointer opens:");
            Add("setup.interface.windows", "Windows");
            Add("setup.bar.mods", "Mods");
            Add("setup.gameplay.title", "Gameplay");
            Add("setup.gameplay.intro", "These options change how the game plays. Off is always as in the original.");
            Add("setup.gameplay.original", "As the original");
            Add("setup.gameplay.next_load", "Both switches take effect only at the next start or load.");
            Add("setup.gameplay.aids", "Aids");
            Add("setup.game.installation", "Installation");
            Add("setup.game.other_folder", "Other folder...");
            Add("setup.game.search_installations", "Search for other installations");
            Add("setup.game.searching", "Searching...");
            Add("menu.busy.loading", "Loading");
            Add("menu.busy.searching_game", "Looking for the game in the usual folders");
            Add("menu.busy.extracting", "Unpacking the game files from game.gog (only after an installation or an update)");
            Add("menu.busy.mods", "Applying the mods to the game files");
            Add("menu.busy.searching_saves", "Looking for save games in the usual folders");
            Add("setup.game.store.gog", "GOG");
            Add("setup.game.store.steam", "Steam");
            Add("setup.game.store.ea", "EA app");
            Add("setup.game.store.other", "Own folder");
            Add("setup.game.saves", "Saves: {0}");
            Add("setup.game.saves_overlay", "Saves: {0}, a slot empty there from {1} beneath, as in DOSBox");
            Add("setup.game.saves_none", "Saves: no save folder found");
            Add("setup.game.quit", "Quit");

            // Motion.
            Add("setup.motion.title", "Motion");
            Add("setup.motion.hint",
                "How you move. The game uses the movement code of the original. Here you choose how often it calculates and how the picture follows.");
            Add("setup.motion.bob.hint",
                "The bobbing of the view and the weapon while walking, and the rocking of the view while swimming: like the original, smoothed with your own strength, or off if it makes you uneasy.");

            // Graphics.
            Add("setup.graphics.title", "Graphics");
            Add("setup.graphics.mode", "Mode");
            Add("setup.graphics.mode.palette", "Palette");
            Add("setup.graphics.mode.colours", "Palette colours");
            Add("setup.graphics.mode.remastered", "Remastered");
            Add("setup.graphics.mode.hint",
                "Palette: the original's picture. Palette colours: real light and shadows, drawn in the original's colours. Remastered: the modern look.");
            Add("setup.graphics.effects", "Effects");
            Add("setup.graphics.effects.open", "Effects...");
            Add("setup.graphics.view_original", "Original");
            Add("setup.graphics.view_orig", "Orig.");
            Add("setup.graphics.factor_locked", "4x needs a window 1600 pixels tall");

            // Display.
            Add("setup.display.title", "Display");
            Add("setup.display.hint.editor",
                "In the editor the Game view decides the size - the choice is kept and takes effect in the built game.");
            Add("setup.display.hint", "Takes effect at once and is kept for the next start.");
            Add("setup.display.resolution", "Resolution");
            Add("setup.display.desktop", "(desktop)");

            // Controls, both tabs.
            Add("setup.controls.tab.keyboard", "Keyboard and mouse");
            Add("setup.controls.tab.gamepad", "Gamepad");
            Add("setup.controls.keyboard.hint",
                "Click an entry to change it, then press the new key or mouse button. Escape keeps the old one. The pointer movement itself is fixed, and the interface panels always use the physical mouse buttons. The gamepad has its own tab.");
            Add("setup.controls.clear.hint", "Right-click an entry to leave it empty.");
            Add("setup.controls.press_key", "Press a key or button...");
            Add("setup.controls.conflict_key", "This key is also used for \"{0}\".");
            Add("setup.controls.back_to_default", "Back to default");
            Add("setup.controls.debug_cleared", "Left empty, their keys are used above: {0}");
            Add("setup.controls.gamepad.hint",
                "Click an entry to change it, then press the new button on the gamepad. Escape on the keyboard keeps the old one. One stick walks, the other looks (in the classic scheme it turns and tilts) - swap them below.");
            Add("setup.gamepad.press_button", "Press a button...");
            Add("setup.gamepad.conflict_button", "This button is also used for \"{0}\".");
            Add("setup.gamepad.no_pad", "no pad");
            Add("setup.gamepad.stick_now", "now {0} %");

            // Sound.
            Add("setup.sound.title", "Sound");
            Add("setup.sound.hint",
                "Sound comes from the emulated AdLib card, as in 1992; the music can also play its MT-32 version on General MIDI. The original only knew on and off, and the same two switches sit in the options panel in the game; the volumes are ours. The two switches belong to the save game, as in the original - a save loaded here brings the state it was saved with, the volumes stay.");
            Add("setup.sound.mt32_roms", "MT-32 ROMs: {0}");
            Add("setup.sound.mt32_problem", "MT-32: {0}");
            Add("setup.sound.mt32_no_roms", "no MT-32 or CM-32L ROMs in that folder");
            Add("setup.sound.mt32_missing", "the MT-32 emulation is missing on this system ({0})");
            Add("setup.sound.open_folder", "Open folder");
            Add("setup.mods.title", "Mods");
            Add("setup.mods.title_overridden", "Mods (-mods)");
            Add("setup.mods.folder", "Folder: {0}");
            Add("setup.mods.none", "No mods yet. A mod is a folder, a zip or an editor's .uwmod in the folder Mods - the button below opens it.");
            Add("setup.mods.up", "Up");
            Add("setup.mods.down", "Down");
            Add("setup.mods.next_start", "Changes take effect at the next start or load. The order and the switches are kept in Mods/order.json.");
            Add("setup.mods.version", "version {0}");
            Add("setup.mods.kind_uwmod", "editor mod (.uwmod)");
            Add("setup.mods.by", "By {0}");
            Add("setup.mods.licence", "Licence: {0}");
            Add("setup.mods.state_loaded", "Loaded");
            Add("setup.mods.state_off", "Not loaded: switched off");
            Add("setup.mods.state_refused", "Not loaded: {0}");
            Add("msg.mods.save_differs", "This save game was made with other mods.");
            Add("msg.mods.save_missing", "Not in force now: {0}");
            Add("msg.mods.save_new", "New since: {0}");
            Add("setup.mods.conflict", "Not loaded: changes the same files as {0} ({1}), which comes first. Switch one of them off, or move this one above it to load it instead.");
            Add("setup.mods.no_readme", "This mod has no description.");
            Add("setup.mods.write_failed", "order.json could not be written: {0}");
            Add("setup.mods.other_game", "Not loaded: for {0} only");
            Add("setup.mods.where", "In Mods: {0}");
            Add("setup.mods.fix_no_manifest", "A zip needs its mod.json at the top or in its one top folder. A plain folder without a mod.json is taken as a folder of mods and searched one level deeper.");
            Add("setup.mods.fix_bad_manifest", "The mod.json cannot be read - the line above says where. Check the commas, the quotation marks and the brackets.");
            Add("setup.mods.fix_no_id", "The mod.json needs an id of lower case letters, digits, - and ., the same in every version - by custom yourname.mod-name.");
            Add("setup.mods.fix_bad_zip", "The zip cannot be opened: it may be damaged or no zip at all. Download or pack it again, or put in the unpacked folder instead.");
            Add("setup.game.open_log", "Log");
            Add("setup.game.open_mods", "Mods");
            Add("setup.game.open_userdata", "UserData");
            Add("setup.game.portable", "Portable: data in UserData beside the game");
            Add("setup.game.portable_problem", "Portable: UserData beside the game cannot be written ({0})");
            Add("setup.game.user_folder", "Settings in the user folder");
            Add("setup.game.make_portable", "Make portable");
            Add("setup.game.portable_restart", "Made portable - restart the game to use it");
            Add("setup.game.portable_failed", "Not made portable: {0}");
            Add("setup.sound.recordings", "Recordings: {0} pieces");
            Add("setup.sound.recordings_none", "Recordings: none in this folder");

            // Colours.
            Add("setup.colours.title", "Colours");
            Add("setup.colours.hint",
                "Pulls apart the colours that are hard to tell apart, for the whole game. It is the usual daltonisation: what the eye loses is put back into the channels it can see.");
            Add("setup.colours.flask.health", "Health");
            Add("setup.colours.flask.poisoned", "Poisoned");
            Add("setup.colours.flask.mana", "Mana");

            // Palette effects.
            Add("setup.palette.title", "Palette effects");
            Add("setup.palette.drag", "drag here to move");
            Add("setup.palette.hint",
                "Our own effects for the original's palette (mode Palette). They only make a surface lighter or darker by the original's shade steps, so every pixel keeps a palette colour - but turned up they quickly take away the look of the original. 0 is off.");
            Add("setup.palette.hint.not_low",
                "Our own effects for the original's palette - they show in the mode Palette only, which is not chosen at the moment. 0 is off.");
            Add("setup.palette.preset", "Preset");
            Add("setup.palette.preset.off", "Off");
            Add("setup.palette.preset.subtle", "Subtle");
            Add("setup.palette.preset.full", "Full");
            Add("setup.palette.preset.own", "Own");

            // The game folder.
            Add("setup.folder.title", "Game folder");
            Add("setup.folder.hint", "Choose the folder of your GOG, Steam or EA app installation of Ultima Underworld - the one that contains game.gog (GOG) or game.bin (Steam, in the EA app's DATA folder).");
            Add("setup.folder.hint2", "Choose the folder of your GOG, Steam or EA app installation of Ultima Underworld II if it lies apart from the first game's - the one that contains game.gog or game.bin. The save games of that installation are used.");
            Add("setup.folder.found", "Found:  {0}");
            Add("setup.folder.drives", "Drives:");
            Add("setup.folder.home", "Home");
            Add("setup.folder.up", "Up");
            Add("setup.folder.none_found", "No GOG, Steam or EA app installation was found in the usual folders. Please choose it.");
            Add("setup.folder.unreadable", "This folder cannot be read: {0}");
            Add("setup.folder.usable", "{0} found - this folder can be used.");
            Add("setup.folder.no_image", "No {0} in this folder.");
            Add("setup.folder.choose", "Choose the drive and folder of your GOG, Steam or EA app installation.");
            Add("setup.folder.preparing", "Preparing the game data...");
            Add("setup.folder.no_data", "The game data could not be read from this folder.");
            Add("setup.folder.use", "Use this folder");
            Add("setup.folder.cancel", "Cancel");
        }
    }
}
