#nullable enable

namespace UWDataImport.UWData
{
    public static partial class UWTextEnglish
    {
        /// <summary>The modern interface's own words: the bags' menu,
        /// the rune panel, the character panel, the trade areas, the minimap, the crosshair's pad
        /// hint, the heading strip, the question and split buttons, the bags' weights and tooltips;
        /// then the few messages the port adds to the message scroll itself (prompt.*).</summary>
        private static void Hud()
        {
            // The menu on a thing (UWModernBagMenu), one text per entry.
            Add("hud.menu.use", "Use");
            Add("hud.menu.open", "Open");
            Add("hud.menu.close", "Close");
            Add("hud.menu.open_runes", "Open");
            Add("hud.menu.equip", "Equip");
            Add("hud.menu.take_off", "Take off");
            Add("hud.menu.look", "Look");
            Add("hud.menu.pick_up", "Pick up");
            Add("hud.menu.split", "Split");
            Add("hud.menu.cancel", "Cancel");
            Add("hud.menu.talk", "Talk");
            Add("hud.menu.world_use", "Use");
            Add("hud.menu.world_look", "Look");
            Add("hud.menu.world_pick_up", "Pick up");

            // The rune panel (UWModernRunePanel).
            Add("hud.runes.tab.runes", "Runes");
            Add("hud.runes.tab.spells", "Spells");
            Add("hud.runes.handle", "Runes");
            Add("hud.runes.title", "Rune bag");
            Add("hud.runes.owned", "{0} of {1}");
            Add("hud.runes.circle", "Circle {0}  -  {1} mana");
            Add("hud.runes.above_circle", "above your circle");
            Add("hud.runes.drag_or_cast", "drag onto the bar, click to cast");
            Add("hud.runes.not_a_spell", "Not a spell");
            Add("hud.runes.try_cast", "click to try casting");
            Add("hud.runes.none_chosen", "No runes chosen");
            Add("hud.runes.click_runes", "click runes on the shelf");
            Add("hud.spells.title", "Spells");
            Add("hud.spells.up_to_circle", "up to circle {0}");

            // The character panel (UWModernPanel).
            Add("hud.panel.tab.character", "Character");
            Add("hud.panel.tab.help", "Help");
            Add("hud.panel.handle", "Character");
            Add("hud.panel.skills", "Skills");
            Add("hud.panel.sleep", "Sleep");
            Add("hud.panel.track", "Track");

            // The trade areas of the conversation (UWModernConversation).
            Add("hud.trade.partner_goods", "{0}'s goods");
            Add("hud.trade.goods", "Goods");
            Add("hud.trade.your_offer", "Your offer");

            // The minimap (UWModernMinimap).
            Add("hud.minimap.level", "Level {0}");
            Add("hud.minimap.no_map", "No map");

            // The pad's hint under the crosshair (UWModernWorldInput, UWModernCrosshair).
            Add("hud.crosshair.pick_up", "Pick up");
            Add("hud.crosshair.talk", "Talk");
            Add("hud.crosshair.use", "Use");
            Add("hud.crosshair.look", "Look");

            // The heading strip (UWModernHeadingStrip): the foe's state and the sixteen headings.
            Add("hud.foe.healthy", "Healthy");
            Add("hud.foe.wounded", "Wounded");
            Add("hud.foe.critical", "Critical");
            Add("hud.heading.n", "N");
            Add("hud.heading.nne", "NNE");
            Add("hud.heading.ne", "NE");
            Add("hud.heading.ene", "ENE");
            Add("hud.heading.e", "E");
            Add("hud.heading.ese", "ESE");
            Add("hud.heading.se", "SE");
            Add("hud.heading.sse", "SSE");
            Add("hud.heading.s", "S");
            Add("hud.heading.ssw", "SSW");
            Add("hud.heading.sw", "SW");
            Add("hud.heading.wsw", "WSW");
            Add("hud.heading.w", "W");
            Add("hud.heading.wnw", "WNW");
            Add("hud.heading.nw", "NW");
            Add("hud.heading.nnw", "NNW");

            // The question's and the split's buttons (UWModernQuestion, UWModernBagSplit).
            Add("hud.question.ok", "OK");
            Add("hud.question.cancel", "Cancel");
            Add("hud.split.ok", "OK");

            // The bags (UWModernBagView, UWModernBagPages): weights in stones, the tooltip's known magic.
            Add("hud.bag.backpack", "Backpack");
            Add("hud.bag.weight", "{0} st");
            Add("hud.bag.weight_of", "{0} / {1} st");
            Add("hud.item.cursed", "Cursed {0}");
            Add("hud.item.of", "of {0}");
            Add("hud.item.no_charges", "with no full charges");
            Add("hud.item.one_charge", "with 1 full charge");
            Add("hud.item.charges", "with {0} full charges");

            // Messages the port adds to the scroll. "Use ... on what?" is the original's sentence,
            // assembled by UW.EXE from pieces, not a line of STRINGS.PAK (UWClassicUseMode).
            Add("prompt.use_on_what", "Use {0} on what?");
            Add("prompt.not_on_action_bar", "That does not go on the action bar.");
            Add("prompt.choose_target", "Choose the target with the left button.");

            // The character sheet's own words (UWCharacterSheet, readable spelling): the modern
            // panel and the help window's Stats tab.
            Add("hud.sheet.strength", "Strength");
            Add("hud.sheet.dexterity", "Dexterity");
            Add("hud.sheet.intelligence", "Intelligence");
            Add("hud.sheet.vitality", "Vitality");
            Add("hud.sheet.mana", "Mana");
            Add("hud.sheet.experience", "Experience");
            Add("hud.sheet.class_level", "{0}, level {1}");
            Add("hud.sheet.level_class", "Level {0} {1}");
            Add("hud.sheet.point_to_spend", "1 point to spend");
            Add("hud.sheet.points_to_spend", "{0} points to spend");

            // The session of the second game (UW2 plan phase 3 step 1): its message scroll's own lines
            // until the game's rules say them.
            Add("hud.uw2.door_locked", "The door is locked.");

            // The second game's statistics page: the level with its ordinal (STATS.C sp_hdr: ST, ND, RD,
            // TH), and a flask's value after the game's "Your current vitality is" (flask_info).
            Add("hud.uw2.level_1", "{0}ST");
            Add("hud.uw2.level_2", "{0}ND");
            Add("hud.uw2.level_3", "{0}RD");
            Add("hud.uw2.level_n", "{0}TH");
            Add("hud.uw2.flask_value", "{0} {1} out of {2}");

            // The second game's save slots in the scroll (GAMEWRAP.C ShowSaveRest's labels "I- " to "IV- ").
            Add("hud.uw2.save_slot_1", "I- {0}");
            Add("hud.uw2.save_slot_2", "II- {0}");
            Add("hud.uw2.save_slot_3", "III- {0}");
            Add("hud.uw2.save_slot_4", "IV- {0}");
        }

    }
}
