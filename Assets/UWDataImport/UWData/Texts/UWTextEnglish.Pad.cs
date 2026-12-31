#nullable enable

namespace UWDataImport.UWData
{
    public static partial class UWTextEnglish
    {
        /// <summary>The gamepad: its changeable buttons
        /// (UWKeyBindings.PadEntries) in the Controls dialog's order, the button names of the three
        /// styles, and the hints at the screen's edge.</summary>
        private static void Pad()
        {
            Add("pad.binding.use", "Use (held: use directly)");
            Add("pad.binding.look", "Look");
            Add("pad.binding.back", "Close what is open");
            Add("pad.binding.jump", "Jump");
            Add("pad.binding.character_panel", "Character panel (held: every bag)");
            Add("pad.binding.attack", "Draw the weapon and strike");
            Add("pad.binding.ready", "Draw or put away the weapon");
            Add("pad.binding.cast", "Cast the runes (held: rune panel)");
            Add("pad.binding.slot_previous", "Action bar: previous slot");
            Add("pad.binding.slot_next", "Action bar: next slot");
            Add("pad.binding.slot_use", "Action bar: use the slot");
            Add("pad.binding.map", "Open the map (tapped)");
            Add("pad.binding.sink", "Sink while flying");
            Add("pad.binding.rise", "Rise while flying");
            Add("pad.binding.menu", "Menu (tapped)");
            Add("pad.binding.hide_ui", "Hide the interface (held)");
            Add("pad.binding.help", "Help (held)");
            Add("pad.binding.pointer", "Pointer on the stick, on or off");
            Add("pad.binding.click", "Pointer: click (held: drag)");
            Add("pad.binding.click_second", "Pointer: click, second button");
            Add("pad.binding.context", "Pointer: right button");
            Add("pad.binding.context_second", "Pointer: right button, second button");
            Add("pad.binding.quick_save", "Quick save");
            Add("pad.binding.quick_load", "Quick load");

            PadMore();
        }
    }
}
