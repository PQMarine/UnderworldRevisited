namespace UWDataImport.UWData
{
	public static partial class UWTextEnglish
	{
		/// <summary>The changeable keys' names (UWKeyBindings.Entries, cleanup step 8.5, 2026-10-24),
		/// in the Controls dialog's order. A key of one scheme has it said after its name (the two
		/// keys.scheme texts); the help's classic key list shows the name alone.</summary>
		private static void fKeys()
		{
			fAdd("keys.scheme.classic", "{0} (classic)");
			fAdd("keys.scheme.modern", "{0} (modern)");

			fAdd("keys.walk_forward", "Walk forward");
			fAdd("keys.walk_backward", "Walk backward");
			fAdd("keys.left", "Left (modern: strafe)");
			fAdd("keys.right", "Right (modern: strafe)");
			fAdd("keys.turn_left", "Turn left");
			fAdd("keys.turn_right", "Turn right");
			fAdd("keys.strafe_left", "Strafe left");
			fAdd("keys.strafe_right", "Strafe right");
			fAdd("keys.jump", "Jump");
			fAdd("keys.jump_second", "Jump (second key)");
			fAdd("keys.walk_slowly", "Walk slowly");
			fAdd("keys.easy_movement", "Easy movement with {0} X");
			fAdd("keys.sink", "Sink while flying");
			fAdd("keys.rise", "Rise while flying");
			fAdd("keys.look_down", "Look down");
			fAdd("keys.look_straight", "Look straight");
			fAdd("keys.look_up", "Look up");
			fAdd("keys.character_panel", "Character panel");
			fAdd("keys.bags", "Bags");
			fAdd("keys.look", "Look");
			fAdd("keys.runes", "Runes and spells");
			fAdd("keys.hide_ui", "Hide the interface");
			fAdd("keys.use", "Use, talk, pick up");
			fAdd("keys.ready", "Draw or put away the weapon");
			fAdd("keys.slot", "Action bar slot {0}");
			fAdd("keys.switch_scheme", "Switch control scheme (with Shift)");
			fAdd("keys.cursor_drag", "Walk, drag, attack");
			fAdd("keys.interact", "Look and use");
			fAdd("keys.map", "Open the map");
			fAdd("keys.font", "Switch the font");
			fAdd("keys.help", "Open the help (not with Alt)");
			fAdd("keys.options", "Options");
			fAdd("keys.talk", "Talk mode");
			fAdd("keys.get", "Get mode");
			fAdd("keys.look_mode", "Look mode");
			fAdd("keys.fight", "Fight (draw the weapon)");
			fAdd("keys.use_mode", "Use mode");
			fAdd("keys.panel", "Turn the panel");
			fAdd("keys.cast", "Cast the runes on the shelf");
			fAdd("keys.track", "Track (look for creatures nearby)");
			fAdd("keys.camp", "Make camp");
			fAdd("keys.quick_save", "Quick save");
			fAdd("keys.quick_load", "Quick load");

			// The debug keys (the Controls window's last section, 2026-11-05).
			fAdd("keys.debug.display", "Debug display (with Shift)");
			fAdd("keys.debug.jump", "Jump to a level and tile (with Shift)");
			fAdd("keys.debug.spells", "Spell list (with Shift)");
			fAdd("keys.debug.noclip", "Noclip");
			fAdd("keys.debug.deeper", "A level deeper (in noclip)");
			fAdd("keys.debug.up", "A level back up (in noclip)");
			fAdd("keys.debug.bright", "Full bright");
			fAdd("keys.debug.cast", "Nearest creature casts (with Shift)");
			fAdd("keys.debug.renderer", "Renderer values to a file (with Shift)");
		}
	}
}
