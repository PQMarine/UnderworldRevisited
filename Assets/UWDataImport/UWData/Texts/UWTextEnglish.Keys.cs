#nullable enable

namespace UWDataImport.UWData
{
    public static partial class UWTextEnglish
    {
        /// <summary>The changeable keys' names (UWKeyBindings.Entries),
        /// in the Controls dialog's order. A key of one scheme has it said after its name (the two
        /// keys.scheme texts); the help's classic key list shows the name alone.</summary>
        private static void Keys()
        {
            Add("keys.scheme.classic", "{0} (classic)");
            Add("keys.scheme.modern", "{0} (modern)");

            Add("keys.walk_forward", "Walk forward");
            Add("keys.walk_backward", "Walk backward");
            Add("keys.left", "Left (modern: strafe)");
            Add("keys.right", "Right (modern: strafe)");
            Add("keys.turn_left", "Turn left");
            Add("keys.turn_right", "Turn right");
            Add("keys.strafe_left", "Strafe left");
            Add("keys.strafe_right", "Strafe right");
            Add("keys.jump", "Jump");
            Add("keys.jump_second", "Jump (second key)");
            Add("keys.walk_slowly", "Walk slowly");
            Add("keys.easy_movement", "Easy movement with {0} X");
            Add("keys.sink", "Sink while flying");
            Add("keys.rise", "Rise while flying");
            Add("keys.look_down", "Look down");
            Add("keys.look_straight", "Look straight");
            Add("keys.look_up", "Look up");
            Add("keys.character_panel", "Character panel");
            Add("keys.bags", "Bags");
            Add("keys.look", "Look");
            Add("keys.runes", "Runes and spells");
            Add("keys.hide_ui", "Hide the interface");
            Add("keys.use", "Use, talk, pick up");
            Add("keys.ready", "Draw or put away the weapon");
            Add("keys.slot", "Action bar slot {0}");
            Add("keys.switch_scheme", "Switch control scheme (with Shift)");
            Add("keys.cursor_drag", "Walk, drag, attack");
            Add("keys.interact", "Look and use");
            Add("keys.map", "Open the map");
            Add("keys.font", "Switch the font");
            Add("keys.help", "Open the help (not with Alt)");
            Add("keys.options", "Options");
            Add("keys.talk", "Talk mode");
            Add("keys.get", "Get mode");
            Add("keys.look_mode", "Look mode");
            Add("keys.fight", "Fight (draw the weapon)");
            Add("keys.use_mode", "Use mode");
            Add("keys.panel", "Turn the panel");
            Add("keys.cast", "Cast the runes on the shelf");
            Add("keys.track", "Track (look for creatures nearby)");
            Add("keys.camp", "Make camp");
            Add("keys.quick_save", "Quick save");
            Add("keys.quick_load", "Quick load");

            // The debug keys (the Controls window's last section).
            Add("keys.debug.display", "Debug display (with Shift)");
            Add("keys.debug.jump", "Jump to a level and tile (with Shift)");
            Add("keys.debug.spells", "Spell list (with Shift)");
            Add("keys.debug.noclip", "Noclip");
            Add("keys.debug.deeper", "A level deeper (in noclip)");
            Add("keys.debug.up", "A level back up (in noclip)");
            Add("keys.debug.bright", "Full bright");
            Add("keys.debug.cast", "Nearest creature casts (with Shift)");
            Add("keys.debug.renderer", "Renderer values to a file (with Shift)");
        }
    }
}
