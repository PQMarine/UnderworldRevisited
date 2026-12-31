#nullable enable

namespace UWDataImport.UWData
{
    public static partial class UWTextEnglish
    {
        /// <summary>The layout editor (UWModernLayoutEditor and its inspector): the window top down, the save question, the inspector's own rows, and the
        /// interface's parts by name (UWModernLayout.NameIds, in ElementEnum's order).</summary>
        private static void Editor()
        {
            Add("editor.title", "Edit layout");
            Add("editor.hint", "Click a part for its settings. Drag it to move, wheel to size, right click to reset. Drag this title to move the window.");
            Add("editor.preset", "Preset");
            Add("editor.panels_out", "Panels out");
            Add("editor.dialog", "Dialog");
            Add("editor.snap", "Snap");
            Add("editor.reset_all", "Reset all");
            Add("editor.done", "Done");
            Add("editor.no_selection", "No part selected");

            Add("editor.ask.title", "Save the layout?");
            Add("editor.ask.text", "The layout was changed. Save it as your own layout, or discard the changes?");
            Add("editor.ask.save", "Save");
            Add("editor.ask.discard", "Discard");
            Add("editor.ask.back", "Back");

            // The inspector's own rows (the settings' rows read setting.*).
            Add("editor.overview_hint", "Click a part to see its settings.");
            Add("editor.show", "Show");
            Add("editor.size", "Size");
            Add("editor.stands", "Stands");
            Add("editor.stands.apart", "Apart");
            Add("editor.stands.on_shelf", "On shelf");
            Add("editor.stands.in_compass", "In compass");
            Add("editor.direction", "Direction");
            Add("editor.direction.text", "Text");
            Add("editor.direction.compass", "Compass");
            // The second game's compass lies in a hollow of its frame, not on a disc ("Hollow" as the help calls it).
            Add("editor.compass.hollow", "Hollow");
            Add("editor.window", "Window");
            Add("editor.window.dock", "Dock");
            Add("editor.window.docked", "Docked");
            Add("editor.fade.never", "Never");
            Add("editor.fade.seconds", "{0} s");
            Add("editor.back", "Background");
            Add("editor.back.default", "Default");
            Add("editor.back.custom", "Custom");
            Add("editor.back.none", "None");
            Add("editor.back.oval", "Oval");
            Add("editor.back.rect", "Rect");
            Add("editor.back.colour", "Colour");
            Add("editor.back.pattern", "Pattern");
            Add("editor.back.border", "Border");
            Add("editor.back.border.on", "On");
            Add("editor.back.border.off", "Off");
            Add("editor.reset_part", "Reset part");

            // The parts, on their tags and as the inspector's heading.
            Add("editor.part.docked", "{0} (docked)");
            Add("editor.part.action_bar", "Action bar");
            Add("editor.part.minimap", "Minimap");
            Add("editor.part.heading", "Heading");
            Add("editor.part.active_spells", "Active spells");
            Add("editor.part.messages", "Messages");
            Add("editor.part.vitals", "Vitality and mana");
            Add("editor.part.bags", "Bags");
            Add("editor.part.character_panel", "Character panel");
            Add("editor.part.rune_panel", "Rune panel");
            Add("editor.part.conversation", "Conversation");
            Add("editor.part.compass", "Compass");
            Add("editor.part.power_gem", "Power gem");
            Add("editor.part.stone_shelf", "Stone shelf");
            Add("editor.part.movement_arrows", "Movement arrows");
            Add("editor.part.vitality_flask", "Vitality flask");
            Add("editor.part.mana_flask", "Mana flask");
            Add("editor.part.rune_hollow", "Rune hollow");
            Add("editor.part.rune_tablet", "Rune tablet");
            Add("editor.part.stats_panel", "Stats panel");
            Add("editor.part.character_page", "Character page");
        }
    }
}
