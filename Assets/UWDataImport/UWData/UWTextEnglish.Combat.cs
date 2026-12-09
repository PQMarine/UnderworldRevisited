namespace UWDataImport.UWData
{
	public static partial class UWTextEnglish
	{
		/// <summary>
		/// THE COMBAT LOG (Todo 11.11, step L2): the lines' templates (UWCombatLogText - each {n} a piece with a role of its
		/// own, the words between them the template's, no markup), the body parts, the sources of damage, the markers, the
		/// detail numbers, and the window's and the help tab's words. The names of creatures and things are the game's.
		/// </summary>
		private static void fCombat()
		{
			// A kind of creature or a thing as the templates take it: English the bare name after "the" (UWText.TheObjectName);
			// a language whose grammar gives the article writes only "{0}".
			fAdd("combat.kind", "the {0}");

			// The player's blows.
			fAdd("combat.you.hit", "You hit {0}");
			fAdd("combat.you.hit_part", "You hit {0} {1}");
			fAdd("combat.you.miss", "You miss {0}");

			// A creature's blows on the player, and anything with an attacker on anyone else.
			fAdd("combat.it.hits_you", "{0} hits you");
			fAdd("combat.it.hits_you_part", "{0} hits you {1}");
			fAdd("combat.it.misses_you", "{0} misses you");
			fAdd("combat.it.hits", "{0} hits {1}");
			fAdd("combat.it.hits_part", "{0} hits {1} {2}");
			fAdd("combat.it.misses", "{0} misses {1}");

			// Damage with nobody behind it: its source does it.
			fAdd("combat.source.hurts_you", "{0} hurts you");
			fAdd("combat.source.hurts", "{0} hurts {1}");

			// The body parts, as the templates' last piece.
			fAdd("combat.part.body", "on the body");
			fAdd("combat.part.hands", "on the hands");
			fAdd("combat.part.legs", "on the legs");
			fAdd("combat.part.head", "on the head");

			// What follows the action.
			fAdd("combat.critical", ", critical");
			fAdd("combat.fumble", ", a fumble");
			fAdd("combat.damage", ": {0} damage");
			fAdd("combat.times", " ({0} times)");

			// The time before a line from a day on: the days, then hours:minutes:seconds.
			fAdd("combat.time.days", "{0}d {1}");
			fAdd("combat.end", ".");
			fAdd("combat.dies", " It dies.");
			fAdd("combat.you_die", " You die.");
			fAdd("combat.experience", " +{0} experience.");

			// The second game's special weapons' powers after a hit.
			fAdd("combat.power.heal", "Your weapon heals you by {0}");
			fAdd("combat.power.ward_undead", "Your weapon casts Smite Undead on {0}");
			fAdd("combat.power.fireball", "Your weapon casts a fireball at {0}");
			fAdd("combat.power.hold", "Your weapon casts Paralyze on {0}");
			fAdd("combat.power.open", "Your weapon opens {0}");

			// The sources of damage.
			fAdd("combat.source.unknown", "Something");
			fAdd("combat.source.player_blow", "Your blow");
			fAdd("combat.source.creature_blow", "A blow");
			fAdd("combat.source.missile", "A missile");
			fAdd("combat.source.blast", "A blast");
			fAdd("combat.source.target_spell", "A spell");
			fAdd("combat.source.trap", "A trap");
			fAdd("combat.source.ward", "A rune of warding");
			fAdd("combat.source.lava", "Lava");
			fAdd("combat.source.drowning", "Drowning");
			fAdd("combat.source.fall", "The fall");
			fAdd("combat.source.sleep_surface", "Sleeping in water or lava");
			fAdd("combat.source.potion_trap", "A poisoned potion");
			fAdd("combat.source.leeches", "The leeches");
			fAdd("combat.source.sleep_poison", "Poison in your sleep");
			fAdd("combat.source.starvation", "Hunger");
			fAdd("combat.source.poison_tick", "Poison");
			fAdd("combat.source.curse", "A curse");
			fAdd("combat.source.backfire", "A backfired spell");
			fAdd("combat.source.void_drain", "The Void");
			fAdd("combat.source.arrival_nowhere", "Arriving nowhere");

			// The markers.
			fAdd("combat.marker.new_game", "A new game begins.");
			fAdd("combat.marker.loaded", "Game loaded: {0}");
			fAdd("combat.marker.switched", "Switched to {0}");
			fAdd("combat.marker.left_out", "The earlier log of this save was left out: {0}");
			fAdd("combat.left_out.unreadable", "its file could not be read");
			fAdd("combat.left_out.saved_over", "the save was written without it");

			// The detail numbers.
			fAdd("combat.detail.roll", "roll {0}");
			fAdd("combat.detail.attack", "attack {0}");
			fAdd("combat.detail.defence", "defence {0}");
			fAdd("combat.detail.protection", "protection {0}");
			fAdd("combat.detail.rolled", "rolled {0}");
			fAdd("combat.detail.armour", "armour {0}");
			fAdd("combat.detail.halving", "before halving or resistance {0}");
			fAdd("combat.detail.hp", "{0} hit points left");

			// The window and the help's tab.
			fAdd("combat.window.title", "Combat log");
			fAdd("combat.filter.player", "Your attacks");
			fAdd("combat.filter.creatures", "Attacks on you");
			fAdd("combat.filter.other", "Other damage");
			fAdd("combat.filter.details", "Details");
			fAdd("combat.window.empty", "No fights yet.");
			fAdd("combat.window.background", "Background");
		}
	}
}
