#nullable enable

namespace UWDataImport.UWData
{
    public static partial class UWTextEnglish
    {
        /// <summary>
        /// THE COMBAT LOG: the lines' templates (UWCombatLogText - each {n} a piece with a role of its
        /// own, the words between them the template's, no markup), the body parts, the sources of damage, the markers, the
        /// detail numbers, and the window's and the help tab's words. The names of creatures and things are the game's.
        /// </summary>
        private static void Combat()
        {
            // A kind of creature or a thing as the templates take it: English the bare name after "the" (UWGameTexts.TheObjectName);
            // a language whose grammar gives the article writes only "{0}".
            Add("combat.kind", "the {0}");

            // The player's blows.
            Add("combat.you.hit", "You hit {0}");
            Add("combat.you.hit_part", "You hit {0} {1}");
            Add("combat.you.miss", "You miss {0}");

            // A creature's blows on the player, and anything with an attacker on anyone else.
            Add("combat.it.hits_you", "{0} hits you");
            Add("combat.it.hits_you_part", "{0} hits you {1}");
            Add("combat.it.misses_you", "{0} misses you");
            Add("combat.it.hits", "{0} hits {1}");
            Add("combat.it.hits_part", "{0} hits {1} {2}");
            Add("combat.it.misses", "{0} misses {1}");

            // Damage with nobody behind it: its source does it.
            Add("combat.source.hurts_you", "{0} hurts you");
            Add("combat.source.hurts", "{0} hurts {1}");

            // The body parts, as the templates' last piece.
            Add("combat.part.body", "on the body");
            Add("combat.part.hands", "on the hands");
            Add("combat.part.legs", "on the legs");
            Add("combat.part.head", "on the head");

            // What follows the action.
            Add("combat.critical", ", critical");
            Add("combat.fumble", ", a fumble");
            Add("combat.damage", ": {0} damage");
            Add("combat.times", " ({0} times)");

            // The time before a line from a day on: the days, then hours:minutes:seconds.
            Add("combat.time.days", "{0}d {1}");
            Add("combat.end", ".");
            Add("combat.dies", " It dies.");
            Add("combat.you_die", " You die.");
            Add("combat.experience", " +{0} experience.");

            // The second game's special weapons' powers after a hit.
            Add("combat.power.heal", "Your weapon heals you by {0}");
            Add("combat.power.ward_undead", "Your weapon casts Smite Undead on {0}");
            Add("combat.power.fireball", "Your weapon casts a fireball at {0}");
            Add("combat.power.hold", "Your weapon casts Paralyze on {0}");
            Add("combat.power.open", "Your weapon opens {0}");

            // The sources of damage.
            Add("combat.source.unknown", "Something");
            Add("combat.source.player_blow", "Your blow");
            Add("combat.source.creature_blow", "A blow");
            Add("combat.source.missile", "A missile");
            Add("combat.source.blast", "A blast");
            Add("combat.source.target_spell", "A spell");
            Add("combat.source.trap", "A trap");
            Add("combat.source.ward", "A rune of warding");
            Add("combat.source.lava", "Lava");
            Add("combat.source.drowning", "Drowning");
            Add("combat.source.fall", "The fall");
            Add("combat.source.sleep_surface", "Sleeping in water or lava");
            Add("combat.source.potion_trap", "A poisoned potion");
            Add("combat.source.leeches", "The leeches");
            Add("combat.source.sleep_poison", "Poison in your sleep");
            Add("combat.source.starvation", "Hunger");
            Add("combat.source.poison_tick", "Poison");
            Add("combat.source.curse", "A curse");
            Add("combat.source.backfire", "A backfired spell");
            Add("combat.source.void_drain", "The Void");
            Add("combat.source.arrival_nowhere", "Arriving nowhere");

            // The markers.
            Add("combat.marker.new_game", "A new game begins.");
            Add("combat.marker.loaded", "Game loaded: {0}");
            Add("combat.marker.switched", "Switched to {0}");
            Add("combat.marker.left_out", "The earlier log of this save was left out: {0}");
            Add("combat.left_out.unreadable", "its file could not be read");
            Add("combat.left_out.saved_over", "the save was written without it");

            // The detail numbers.
            Add("combat.detail.roll", "roll {0}");
            Add("combat.detail.attack", "attack {0}");
            Add("combat.detail.defence", "defence {0}");
            Add("combat.detail.protection", "protection {0}");
            Add("combat.detail.rolled", "rolled {0}");
            Add("combat.detail.armour", "armour {0}");
            Add("combat.detail.halving", "before halving or resistance {0}");
            Add("combat.detail.hp", "{0} hit points left");

            // The window and the help's tab.
            Add("combat.window.title", "Combat log");
            Add("combat.filter.player", "Your attacks");
            Add("combat.filter.creatures", "Attacks on you");
            Add("combat.filter.other", "Other damage");
            Add("combat.filter.details", "Details");
            Add("combat.window.empty", "No fights yet.");
            Add("combat.window.background", "Background");
        }
    }
}
