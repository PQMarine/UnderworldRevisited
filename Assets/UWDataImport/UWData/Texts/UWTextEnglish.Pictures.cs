#nullable enable

namespace UWDataImport.UWData
{
    public static partial class UWTextEnglish
    {
        /// <summary>
        /// THE WORDS PAINTED INTO THE ORIGINAL'S PICTURES (UWPictureWords): the options panel's buttons and headings, as the
        /// pictures spell them. A language whose
        /// text differs gets the picture's lettering painted over and its text written in FONT4X5P's capitals,
        /// broken at blanks to fit the button (a "\n" breaks where the translator wants). English keeps the
        /// pictures as they are. Upper case is made by the game.
        /// </summary>
        private static void Pictures()
        {
            Add("picture.options.save_game", "SAVE GAME");
            Add("picture.options.restore_game", "RESTORE GAME");
            Add("picture.options.music", "MUSIC");
            Add("picture.options.sound", "SOUND");
            Add("picture.options.detail", "DETAIL");
            Add("picture.options.return_to_game", "RETURN TO GAME");
            Add("picture.options.quit_game", "QUIT GAME");
            Add("picture.options.on", "ON");
            Add("picture.options.off", "OFF");
            Add("picture.options.cancel", "CANCEL");
            Add("picture.options.done", "DONE");
            Add("picture.options.low", "LOW");
            Add("picture.options.medium", "MEDIUM");
            Add("picture.options.high", "HIGH");
            Add("picture.options.very_high", "VERY HIGH");
            Add("picture.options.yes", "YES");
            Add("picture.options.no", "NO");
            Add("picture.options.save_title", "SAVE GAME:");
            Add("picture.options.restore_title", "RESTORE GAME:");
            Add("picture.options.quit_title", "QUIT GAME:");
            Add("picture.options.are_you_sure", "ARE YOU SURE?");
            Add("picture.options.music_is_on", "MUSIC IS ON.");
            Add("picture.options.music_is_off", "MUSIC IS OFF.");
            Add("picture.options.sound_is_on", "SOUND IS ON.");
            // The original's picture has no full stop here.
            Add("picture.options.sound_is_off", "SOUND IS OFF");
            Add("picture.options.turn_music", "TURN MUSIC:");
            Add("picture.options.turn_sound", "TURN SOUND:");
            Add("picture.options.detail_is_low", "DETAIL LEVEL IS: LOW");
            Add("picture.options.detail_is_medium", "DETAIL LEVEL IS: MEDIUM");
            Add("picture.options.detail_is_high", "DETAIL LEVEL IS: HIGH");
            Add("picture.options.detail_is_very_high", "DETAIL LEVEL IS: VERY HIGH");
            Add("picture.options.set_new_level", "SET NEW LEVEL TO:");

            // The stats page's labels (PANELS.GR 2) and the map's words (BLNKMAP.BYT). "Level" keeps its case;
            // the level's number stands beside it.
            Add("picture.stats.str", "STR");
            Add("picture.stats.dex", "DEX");
            Add("picture.stats.int", "INT");
            Add("picture.stats.vit", "VIT");
            Add("picture.stats.mana", "MANA");
            Add("picture.stats.exp", "EXP");
            Add("picture.map.level", "Level");
            Add("picture.map.erase", "ERASE");
            Add("picture.map.close", "CLOSE");

            // The main menu's captions (OPBTN.GR, a decorative script): a language without pictures of its own
            // gets them written in the save list's style (UWMainMenu.SetButton). Not upper case.
            Add("picture.menu.introduction", "Introduction");
            Add("picture.menu.create_character", "Create Character");
            Add("picture.menu.acknowledgements", "Acknowledgements");
            Add("picture.menu.journey_onward", "Journey Onward");
        }
    }
}
