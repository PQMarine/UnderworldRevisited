#nullable enable

namespace UWDataImport.UWData
{
    public static partial class UWTextEnglish
    {
        /// <summary>The help window: the tab buttons, each tab's own
        /// words, our notes on the spells and mantras (UWHelpContent) and the controls guide
        /// (UWHelpControls), in the order they appear. Spell, rune, skill and mantra names come from
        /// the game's data and are not here.</summary>
        private static void Help()
        {
            // The tab buttons.
            Add("help.tab.stats", "Stats");
            Add("help.tab.map", "Map");
            Add("help.tab.notes", "Notes");
            Add("help.tab.spells", "Spells");
            Add("help.tab.mantras", "Mantras");
            Add("help.tab.manual", "Manual");
            Add("help.tab.controls", "Controls");
            Add("help.tab.combat", "Combat");
            Add("help.tab.quests", "Quests");

            // The Stats tab.
            Add("help.stats.title", "Stats");
            Add("help.stats.no_character", "No character is loaded.");
            Add("help.stats.attributes", "Attributes");
            Add("help.stats.can_carry", "Can still carry");
            Add("help.stats.stones", "{0} stones");
            Add("help.stats.skills", "Skills");
            Add("help.stats.hide_hidden", "Hide the hidden values");
            Add("help.stats.show_hidden", "Show the hidden values");
            Add("help.stats.hidden_intro", "The game keeps these, but shows them only as words or not at all.");
            Add("help.stats.food", "Food");
            Add("help.stats.food_note", "255 is full; the status line changes every 30.");
            Add("help.stats.fatigue", "Fatigue");
            Add("help.stats.fatigue_note", "0 is rested; the status line changes every 23.");
            Add("help.stats.poison", "Poison");
            Add("help.stats.hallucination", "Hallucination");
            Add("help.stats.hallucination.scrambled", "scrambled textures");
            Add("help.stats.hallucination.palette", "palette {0}");
            Add("help.stats.hallucination.light_table", "dark light table");
            Add("help.stats.hallucination_note", "A mushroom adds one, the potion sets three; one wears off every 21 seconds.");
            Add("help.stats.skill_points", "Unspent skill points");
            Add("help.stats.skill_points_note", "A mantra at a shrine spends them. One more every {0} experience and every level.");
            Add("help.stats.skill_points_note_uw2", "A trainer spends them in conversation. One more every {0} experience and every level.");
            Add("help.stats.experience", "Exact experience");
            Add("help.stats.next_level", "Next level");
            Add("help.stats.next_level_none", "none, this is the highest");
            Add("help.stats.next_level_capped", "none, no levels past {0} experience");
            Add("help.stats.next_level_at", "Next level at");
            Add("help.stats.next_level_value", "{0} ({1} to go)");
            Add("help.stats.load", "Load");
            Add("help.stats.load_value", "{0} of {1} stones");
            Add("help.stats.worn_magic", "Worn magic");
            Add("help.stats.no_inventory", "No inventory.");
            Add("help.stats.curse", "Curse");
            Add("help.stats.when_striking", "{0} (when striking)");
            Add("help.stats.not_in_effect", "{0} (not in effect here)");
            Add("help.stats.nothing_enchanted", "Nothing worn is enchanted.");
            Add("help.stats.together", "Together, without cast spells:");
            Add("help.stats.protection", "Protection");
            Add("help.stats.protection_value", "head {0}, body {1}, hands {2}, legs {3}");
            Add("help.stats.resistance", "Resistance");
            Add("help.stats.light", "Light");
            Add("help.stats.movement", "Movement");
            Add("help.stats.stealth", "Stealth");
            Add("help.stats.immunity", "Immunity");
            Add("help.stats.regeneration", "Regeneration");
            Add("help.stats.curse_value", "{0} dice of eight, now and then");
            Add("help.stats.maze", "Maze navigation");
            Add("help.stats.maze_value", "shows the way in Tybal's maze");
            Add("help.stats.dragon_boots", "Dragon skin boots");
            Add("help.stats.dragon_boots_value", "no harm from lava");
            Add("help.stats.slot.weapon_hand", "Weapon hand");
            Add("help.stats.slot.shield_hand", "Shield hand");
            Add("help.stats.slot.left_ring", "Left ring");
            Add("help.stats.slot.right_ring", "Right ring");
            Add("help.stats.slot.helmet", "Helmet");
            Add("help.stats.slot.chest", "Chest");
            Add("help.stats.slot.gloves", "Gloves");
            Add("help.stats.slot.legs", "Legs");
            Add("help.stats.slot.boots", "Boots");

            // The Map tab.
            Add("help.map.title", "Map");
            Add("help.map.no_level", "No level is loaded.");
            Add("help.map.no_map", "You carry no map. Pick it up again to see it here.");
            Add("help.map.no_map_uw2", "This level has no map.");
            Add("help.map.level", "Level {0}. The wheel zooms; notes are written on the map itself.");

            // The Notes tab.
            Add("help.notes.intro", "Your own notes, kept with the save game.");

            // The Spells tab; the notes are our own words (UWHelpContent), not the manual's.
            Add("help.spells.title", "Spells");
            Add("help.spells.intro", "Put the runes on the shelf from the rune bag, then click the shelf to cast. "
                + "A spell costs three mana per circle, and your level halved (rounded up) must reach its circle. "
                + "Click a spell here to lay its runes into the hollow; grey runes are not in your bag yet.");
            Add("help.spells.hide_more", "Hide the spells the manual does not name");
            Add("help.spells.show_more", "Show the spells the manual does not name");
            Add("help.spells.circle", "Circle {0}  -  {1} mana");
            Add("help.spells.in_hollow", "(in the hollow)");
            Add("help.spells.note.0", "Lights up the surroundings for a while.");
            Add("help.spells.note.1", "Protects against blows like a full suit of armour, for a while.");
            Add("help.spells.note.2", "Shoots a magic missile at a target.");
            Add("help.spells.note.3", "Conjures a meal.");
            Add("help.spells.note.4", "Muffles your steps for a short time, so creatures notice you less.");
            Add("help.spells.note.7", "Lets you drift down gently for a short time.");
            Add("help.spells.note.8", "Heals light wounds.");
            Add("help.spells.note.9", "Tells you of creatures nearby that you cannot see.");
            Add("help.spells.note.10", "May make a foe lose heart and run.");
            Add("help.spells.note.11", "Lays a ward that tells you when something disturbs it.");
            Add("help.spells.note.12", "You move faster than your foes, for a while.");
            Add("help.spells.note.13", "Makes you harder to see for a short time.");
            Add("help.spells.note.14", "Lets you see in the dark, for a while.");
            Add("help.spells.note.15", "Hurls a lightning bolt at a target.");
            Add("help.spells.note.16", "Spikes a door shut.");
            Add("help.spells.note.19", "Heals serious wounds.");
            Add("help.spells.note.20", "Lifts you straight up into the air for a short time.");
            Add("help.spells.note.21", "Poisons a foe.");
            Add("help.spells.note.22", "Gives some protection from fire for a short time.");
            Add("help.spells.note.23", "Disarms a trap you aim at.");
            Add("help.spells.note.24", "Hurls a fireball at a target.");
            Add("help.spells.note.26", "Tells you what magic an object holds.");
            Add("help.spells.note.27", "Makes you proof against missiles, for a while.");
            Add("help.spells.note.28", "Unlocks a locked door or chest.");
            Add("help.spells.note.29", "Cures poison.");
            Add("help.spells.note.30", "Heals you completely.");
            Add("help.spells.note.32", "Takes you to your moonstone at once.");
            Add("help.spells.note.33", "Holds a foe in place.");
            Add("help.spells.note.34", "Bright light for a long time.");
            Add("help.spells.note.35", "Lets you take and use a single object from afar, for a while.");
            Add("help.spells.note.36", "Lets you fly for a while, then glide to the ground.");
            Add("help.spells.note.37", "Turns a creature to fight on your side.");
            Add("help.spells.note.39", "Makes you nearly invisible, for a while.");
            Add("help.spells.note.40", "Makes the foes around you stagger as if drunk.");
            Add("help.spells.note.41", "Reveals hidden objects and secret ways around you.");
            Add("help.spells.note.42", "Greatly hardens you against damage, for a while.");
            Add("help.spells.note.43", "Makes the ground quake and the rocks burst.");
            Add("help.spells.note.44", "Lets you see the world from above, for a while.");
            Add("help.spells.note.45", "Rains flaming missiles on the area.");
            Add("help.spells.note.46", "Stops time for everyone but you, for a while.");

            // The Mantras tab.
            Add("help.mantras.title", "Mantras");
            Add("help.mantras.intro", "Talk to an ankh shrine and type a mantra. It raises your skills only when you "
                + "have earned a skill point.");
            Add("help.mantras.group", "{0} ({1})");
            Add("help.mantras.note.combat", "Improves some of your combat skills.");
            Add("help.mantras.note.magic", "Improves some of your magic skills.");
            Add("help.mantras.note.other", "Improves some of your other skills.");
            Add("help.mantras.note.cup_of_wonder", "Tells you where the Cup of Wonder lies.");
            Add("help.mantras.note.key_of_truth", "Gives you the Key of Truth.");
            Add("help.knowledge.insahn", "A word pieced together from dreams.");
            Add("help.knowledge.fanlo", "Gurstang was searching for something.");
            Add("help.mantras.hide_more", "Hide the mantras the manual does not name");
            Add("help.mantras.show_more", "Show the mantras the manual does not name");
            Add("help.mantras.single", "One skill each, raised greatly");
            Add("help.mantras.quests", "Quests");
            // What the character has learned (GitHub issue 19, UWKnowledge).
            Add("help.knowledge.learned", "Learned in the game");
            Add("help.knowledge.none_yet", "Nothing yet.");
            // The second game's teachers in the Mantras tab's place (UWTrainersUw2).
            Add("help.tab.teachers", "Teachers");
            Add("help.teachers.title", "Teachers");
            Add("help.teachers.intro", "Teachers train your skills. A lesson costs a skill point, and some teachers want something from you first.");
            Add("help.teachers.points", "Skill points to spend: {0}");
            Add("help.teachers.met", "Met in {0}.");
            Add("help.teachers.place", "{0}, level {1}");
            Add("help.teachers.level", "level {0}");
            Add("help.teachers.unknown_place", "an unknown place");
            Add("help.teachers.not_met", "Not met yet.");
            Add("help.teachers.unknown", "Someone");
            Add("help.teachers.to_find", "Teachers still to meet: {0}");
            Add("help.world.0", "Britannia");
            Add("help.world.1", "the Prison Tower");
            Add("help.world.2", "Killorn Keep");
            Add("help.world.3", "the Ice Caverns");
            Add("help.world.4", "Talorus");
            Add("help.world.5", "the Scintillus Academy");
            Add("help.world.6", "the Tomb of Praecor Loth");
            Add("help.world.7", "the Pits of Carnage");
            Add("help.world.8", "the Ethereal Void");
            Add("help.knowledge.to_find", "Still to find: {0}");
            Add("help.knowledge.from_book", "From a book or scroll.");
            Add("help.knowledge.from_writing", "From a writing.");
            Add("help.knowledge.from_talk", "From a conversation.");
            Add("help.knowledge.from_named", "Told by {0}.");
            Add("help.knowledge.from_door", "Told by a brilliant mage who happens to be a door.");
            Add("help.knowledge.from_chant", "Chanted at a shrine.");
            Add("help.knowledge.from_cast", "Found by casting it.");
            Add("help.quests.title", "Quests");
            Add("help.quests.intro", "What you have been told so far, in the words you heard or read. Click a quest to read them.");
            Add("help.quests.untold", "This older save does not tell what you heard of it.");
            Add("help.quests.named", "Known so far:");
            Add("help.quests.talk", "{0}, level {1}");
            Add("help.quests.book", "A book or scroll, level {0}");
            Add("help.quests.writing", "A writing, level {0}");
            Add("help.quests.vision", "A vision, level {0}");
            Add("help.quests.opening", "The Baron's charge");
            Add("help.quests.dream", "A dream");
            Add("help.quests.scene", "Witnessed on level {0}");
            Add("help.quests.done", "Done");
            Add("help.quests.lost", "No longer possible");
            Add("help.quests.found", "{0} (found)");
            Add("help.quests.destroyed", "{0} (destroyed)");
            Add("help.quests.joined", "{0} (joined with the great gem)");
            Add("help.quests.severed", "{0} (severed)");
            Add("help.quests.tick", "Done");
            Add("help.quests.note", "Your note:");
            Add("help.quests.note.mark", "Note");
            Add("help.quests.dead", "This game can no longer be won.");
            Add("help.quests.dead.judy", "Judy is dead, and only she could have given you something you need for the end.");
            Add("help.quests.dead.shak", "Shak is dead, and only he could have made something for you that you need for the end.");
            Add("help.quests.dead.garamon", "Garamon's ghost is gone, and without him the Talismans cannot be destroyed.");
            Add("help.quests.dead.altara", "Altara is no longer there, and only she could have made something for you that you need for the end.");
            Add("help.quests.dead.zoranthus", "Zoranthus is dead, and without his help the end cannot be reached.");
            Add("help.quests.dead.load", "Load an earlier save.");
            Add("quest.arial", "Rescue Arial, the Baron's daughter");
            Add("quest.talismans", "The eight Talismans of Sir Cabirus");
            Add("quest.caliburn", "The Sword of Justice");
            Add("quest.wizard", "The Wizard in the Depths");
            Add("quest.medallion", "The Guards and the Medallion");
            Add("quest.maze", "The Way through the Maze");
            Add("quest.orb", "What Drains the Magic");
            Add("quest.bones", "Garamon's Bones");
            Add("quest.demon", "The Demon that Threatens the World");
            Add("quest.infinity", "The Key in Three Parts");
            Add("quest.truth", "Gurstang and the Key of Truth");
            Add("quest.courage", "The Key of Courage");
            Add("quest.judy", "Judy and her Tom");
            Add("quest.golem", "The Golem, a Test of Valor");
            Add("quest.taper", "The Stolen Taper of Sacrifice");
            Add("quest.murgo", "Dr. Owl's Missing Servant");
            Add("quest.morlock", "Bronus's Book for Morlock");
            Add("quest.song", "Mardin's Song of Wonder");
            Add("quest.mantra", "The Mantra in Three Parts");
            Add("quest.derek", "Better Tools for Derek");
            Add("quest.rodrick", "Rodrick, the Chaos Knight");
            Add("quest.mines", "The Beast in the Mines");
            Add("quest.ironwit", "Ironwit's Blueprints");
            Add("quest.ossikka", "What Became of Ossikka");
            Add("quest.knights", "Joining the Knights of the Crux Ansata");
            Add("quest.plate", "The Knights' Golden Plate");
            Add("quest.rawstag", "Rawstag's Door");
            Add("quest.stew", "Worm Stew for Sethar");
            Add("quest.boots", "Boots of Dragon Skin");
            Add("quest.zanium", "Zanium for Anjor");
            Add("quest.vilus", "The Book Vilus Never Returned");
            Add("quest.vas", "The Vas Runestone");
            Add("quest.candelabra", "Delanrey's Candelabra");
            Add("quest.tombs", "The Tombs of the Crystal");
            Add("quest.council", "The Council in the Throne Room");
            Add("quest.gem", "Trapped in the Blackrock Gem");
            Add("quest.sewers", "The Monsters in the Sewers");
            Add("quest.gems", "The Small Black Gems");
            Add("quest.lady", "A Sorcerous Lady above a Desert");
            Add("quest.listener", "The Spy beneath the Castle");
            Add("quest.pearl", "Two Parts for Altara's Weapon");
            Add("quest.lines", "The Guardian's Lines of Power");
            Add("quest.tory", "Who Killed Lady Tory?");
            Add("quest.spell", "The Spell behind the Gem");
            Add("quest.horn", "The Horn of Praecor Loth");
            Add("quest.breath", "The Strength to Blow the Horn");
            Add("quest.zoranthus", "A Mage Named Zoranthus");
            Add("quest.seeker", "A Sceptre for Zoranthus");
            Add("quest.hour", "The Place and the Hour of the Spell");
            Add("quest.mors", "Mors Gotha in the Castle");
            Add("quest.bishop", "Gauntlets for the Prisoner");
            Add("quest.dorstag", "The Gem Dorstag Took");
            Add("quest.talorus", "The Guardian's Hold on Talorus");
            Add("quest.exam", "The Academy's Final Exam");
            Add("quest.shrine", "The Shrine of Spirituality");
            Add("quest.servants", "The Servants' Demands");
            Add("quest.water", "Water for the Castle");
            Add("quest.freemis", "Vengeance on Freemis");
            Add("quest.garg", "The Troll behind the Door");
            Add("quest.mystell", "Proof for Mystell");
            Add("quest.relk", "Relk's Head for Altara");
            Add("quest.banner", "The Lost Banner of Killorn");
            Add("quest.trilkhai", "The Trilkhai's Past");
            Add("quest.josie", "Water for Josie");
            Add("quest.helena", "Helena's Husband");
            Add("quest.trystero", "Trystero's Bones");
            Add("quest.beatrice", "What Keeps Beatrice in Anodunos");
            Add("quest.flam", "A Flam Rune for Zogith");
            Add("quest.mokpo", "Mokpo and His Drug");
            Add("help.mantras.pieces", "Seen in the incense visions.");
            Add("help.lizard.title", "Lizard words");
            Add("help.lizard.learned_from", "Mimed by Murgo.");
            Add("help.lizard.none_yet", "None yet.");
            Add("help.spells.half", "You know of this spell, but not yet all of its runes.");

            // The Manual tab and its reading mode (UWManual's problems too).
            Add("help.manual.title", "Manual");
            Add("help.manual.cannot_show", "The manual cannot be shown.");
            Add("help.manual.not_found", "The manual was not found. The GOG version brings it as {0} in the folder of game.gog, the Steam version in its Extras folder.");
            Add("help.manual.not_opened", "The manual could not be opened: {0}");
            Add("help.manual.unavailable", "Showing the manual is not available on this system yet.");
            Add("help.manual.page", "Page {0} of {1}");
            Add("help.manual.pages", "Pages {0} and {1} of {2}");
            Add("help.manual.click_to_read", "Click the page to read it large.");
            Add("help.manual.reading_keys", "Arrow keys or the wheel turn the pages, Esc or a click on the page closes");
            Add("help.manual.doc.manual", "Manual");
            Add("help.manual.doc.reference", "Reference card");
            Add("help.manual.doc.map", "Map");
            Add("help.manual.doc.memoirs", "Memoirs of Cabirus");
            Add("help.manual.doc.passage", "Safe Passage");
            Add("help.manual.doc.cluebook", "Cluebook");
            Add("help.manual.spoiler", "The cluebook holds the solutions of the game's puzzles and quests. Open it?");
            Add("help.manual.spoiler_open", "Open the cluebook");
            Add("help.manual.spoiler_cancel", "Not now");

            // The Controls tab (UWHelpControls): key names written out.
            Add("help.controls.key.left_stick", "Left stick");
            Add("help.controls.key.right_stick", "Right stick");
            Add("help.controls.key.dpad", "D-pad");
            Add("help.controls.key.left_button", "Left button");
            Add("help.controls.key.right_button", "Right button");
            Add("help.controls.key.left_shift", "Left Shift");
            Add("help.controls.key.left_alt", "Left Alt");
            Add("help.controls.key.left_ctrl", "Left Ctrl");
            Add("help.controls.key.space", "Space");
            Add("help.controls.key.mouse", "Mouse");
            Add("help.controls.key.escape", "Escape");
            Add("help.controls.key.shift_plus", "Shift + {0}");

            // The gamepad's sections.
            Add("help.controls.pad.title", "Gamepad");
            Add("help.controls.pad.intro", "Changeable in the Controls dialog of the menu bar, its Gamepad tab - the button names too.");
            Add("help.controls.pad.walk", "Walk and step sideways.");
            Add("help.controls.pad.look_around", "Look around.");
            Add("help.controls.pad.use", "Use what you aim at; held: use it directly.");
            Add("help.controls.pad.look", "Look at it.");
            Add("help.controls.pad.jump", "Jump.");
            Add("help.controls.pad.back", "Close what is open.");
            Add("help.controls.pad.attack", "Draw the weapon; held: charge, let go to strike.");
            Add("help.controls.pad.ready", "Put the weapon away.");
            Add("help.controls.pad.cast", "Cast the runes in the hollow; held: the rune panel.");
            Add("help.controls.pad.slot_pick", "Pick a slot of the action bar.");
            Add("help.controls.pad.slot_use", "Use the slot.");
            Add("help.controls.pad.character_panel", "The character panel; held: every bag.");
            Add("help.controls.pad.sink_rise", "Sink and rise while flying.");
            Add("help.controls.pad.map", "The map; held: this help.");
            Add("help.controls.pad.menu", "The game menu; held: hide the interface, again to show it.");
            Add("help.controls.pad.pointer", "Free the pointer (onto the backpack) or lock it again.");
            Add("help.controls.pad.right_button", "The right mouse button.");
            Add("help.controls.pad_pointer.title", "Gamepad: the free pointer");
            Add("help.controls.pad_pointer.intro", "With the pointer free the pad is the mouse. Under a window that holds the game - the menu, a "
                + "conversation, the map - the pointer is free by itself.");
            Add("help.controls.pad_pointer.move", "Move the pointer.");
            Add("help.controls.pad_pointer.click", "The left mouse button; held: drag.");
            Add("help.controls.pad_pointer.scroll", "Over a window: scroll. In a menu: the next entry.");
            Add("help.controls.pad_pointer.dpad", "In a menu: the next entry.");
            Add("help.controls.classic_pad.intro", "The pad's buttons are the mouse's buttons, where the pointer is. Changeable in the Controls "
                + "dialog of the menu bar, its Gamepad tab.");
            Add("help.controls.classic_pad.walk", "Walk; pushed well sideways: step sideways.");
            Add("help.controls.classic_pad.turn", "Turn; up and down tilt the view a step.");
            Add("help.controls.classic_pad.left_button", "The left mouse button.");
            Add("help.controls.classic_pad.pointer", "The stick moves the pointer instead, or turns again.");
            Add("help.controls.classic_pad.scroll", "With the pointer on the stick, over the frame: scroll.");

            // The modern scheme.
            Add("help.controls.modern.title", "Modern controls");
            Add("help.controls.modern.pointer.title", "The pointer");
            Add("help.controls.modern.pointer.intro", "The mouse either turns the view (pointer locked, a crosshair in the middle) or moves a free "
                + "pointer over the windows and the world. Only the right button switches between the two.");
            Add("help.controls.modern.pointer.right", "Free the pointer, or lock it again to look around. The game menu has the other way "
                + "round as an option: the pointer stays free and the view turns while the button is held.");
            Add("help.controls.modern.pointer.locked", "Locked");
            Add("help.controls.modern.pointer.locked_text", "The crosshair aims: {0}, {1} and the left button act on what it is on.");
            Add("help.controls.modern.pointer.free", "Free");
            Add("help.controls.modern.pointer.free_text", "The windows take the clicks; {0} and {1} act on what is under the pointer, in the "
                + "world as in the bags, the character panel and the action bar (holding {0} does nothing over a window).");
            Add("help.controls.modern.moving.title", "Moving");
            Add("help.controls.modern.moving.walk", "Walk forward and back, step sideways.");
            Add("help.controls.modern.moving.walk_slow", "Held: walk slowly instead of running. The Controls dialog can make it switch on and off.");
            Add("help.controls.modern.moving.easy", "Easy movement: one step forward or back, or a turn "
                + "of 45 degrees; held, it repeats. X steps forward without stepping off a ledge.");
            Add("help.controls.modern.moving.mouse", "Turn and look up and down (pointer locked).");
            Add("help.controls.modern.moving.turn_keys", "Turn left and right at a steady pace, the pointer locked or free. "
                + "They have no keys at first: give them keys in the Controls dialog.");
            Add("help.controls.modern.moving.jump", "Jump.");
            Add("help.controls.modern.moving.hover", "While flying or levitating: rise and sink.");
            Add("help.controls.modern.acting.title", "Acting");
            Add("help.controls.modern.acting.tap", "{0} (tap)");
            Add("help.controls.modern.acting.tap_text", "The usual thing for what you aim at: pick it up, talk, open a door, pull a lever, use it.");
            Add("help.controls.modern.acting.hold", "{0} (hold)");
            Add("help.controls.modern.acting.hold_text", "Use it directly, even what could be picked up - a sack is emptied instead of taken.");
            Add("help.controls.modern.acting.look", "Look at it.");
            Add("help.controls.modern.acting.free_pointer", "{0} (free pointer)");
            Add("help.controls.modern.acting.free_pointer_text", "On a thing in the world: its menu - Talk, Use, Look, Pick up. Held and "
                + "dragged: take it onto the pointer.");
            Add("help.controls.modern.combat.title", "Combat");
            Add("help.controls.modern.combat.ready", "Draw or put away the weapon in your hand.");
            Add("help.controls.modern.combat.held", "{0} (held)");
            Add("help.controls.modern.combat.held_text", "Charge the weapon; let go to strike. The power gem shows the charge.");
            Add("help.controls.modern.combat.strike", "The strike");
            Add("help.controls.modern.combat.strike_text", "Pointer locked: look up for an overhead bash, down for a thrust, straight ahead for "
                + "a slash. Pointer free: the upper third of the screen bashes, the lower third thrusts, the middle slashes.");
            Add("help.controls.modern.combat.bow", "Bow, sling");
            Add("help.controls.modern.combat.bow_text", "Charge as above; the red target circle shows when the charge is enough. The shot "
                + "flies to the free pointer, else to the crosshair.");
            Add("help.controls.modern.combat.log", "The game menu's Combat log opens the combat log, when it is switched on in the "
                + "Interface settings. Its X closes it.");
            Add("help.controls.modern.magic.title", "Magic");
            Add("help.controls.modern.magic.runes", "The rune panel. Its handle at the left edge "
                + "opens it as well, and its pin keeps it out.");
            Add("help.controls.modern.magic.cast", "Cast the runes in the hollow, with the rune panel open or closed - as a click on "
                + "the hollow. Each press casts once.");
            Add("help.controls.modern.magic.runes_tab", "Runes tab");
            Add("help.controls.modern.magic.runes_tab_text", "Click a rune to lay it in the hollow (the fourth pushes out the first), right click "
                + "to look at it, the strip below the hollow clears it. Click the hollow to cast, or drag it onto "
                + "the action bar.");
            Add("help.controls.modern.magic.spells_tab", "Spells tab");
            Add("help.controls.modern.magic.spells_tab_text", "Every spell by circle, grey what you cannot cast now. Click one to lay its runes, "
                + "drag it onto the action bar.");
            Add("help.controls.modern.magic.targets", "Targets");
            Add("help.controls.modern.magic.targets_text", "A spell that needs a target flies at once at the crosshair with the pointer locked. "
                + "With the pointer free the target cursor waits for a left click; Escape lets the spell go.");
            Add("help.controls.modern.magic.active", "Active spells");
            Add("help.controls.modern.magic.active_text", "Top right. Left click: what it does; right click: end it.");
            Add("help.controls.modern.bags.title", "The bags and the character");
            Add("help.controls.modern.bags.bags", "Open or close the bags. The backpack always shows at the bottom right.");
            Add("help.controls.modern.bags.panel", "The character panel: the paperdoll, your attributes and skills. Its pin keeps it out.");
            Add("help.controls.modern.bags.left", "Take a thing and put it down - drag it, or click and click. On a container it goes "
                + "inside; outside the windows it is dropped (low on the screen) or thrown (higher).");
            Add("help.controls.modern.bags.split", "Split a stack.");
            Add("help.controls.modern.bags.right", "A thing's menu: Use, Equip, Look, Pick up, Split. A container opens or closes at once "
                + "(Shift for its menu). What is used on something else - a key, the oil flask - then waits for "
                + "a left click on its target.");
            Add("help.controls.modern.bags.head", "The head");
            Add("help.controls.modern.bags.head_text", "Food and drink put down on the paperdoll's head are eaten.");
            Add("help.controls.modern.bags.action_bar", "The action bar. Drop a thing or drag a spell onto a slot; the key or a click uses "
                + "it, a weapon goes into your hand. Drag a slot off the bar to empty it.");
            Add("help.controls.modern.bags.sleep_track", "Sleep, Track");
            Add("help.controls.modern.bags.sleep_track_text", "The bedroll and the boots beside the paperdoll's feet - or {0} and "
                + "{1}.");
            Add("help.controls.modern.conversation.title", "Conversation");
            Add("help.controls.modern.conversation.answer", "Choose an answer - or click it. The mouse wheel scrolls the conversation.");
            Add("help.controls.modern.conversation.trading", "Trading");
            Add("help.controls.modern.conversation.trading_text", "Drag your things from the bags onto \"Your offer\". A left click on a trade slot marks "
                + "it for the deal (a gold ring), a right click looks at it; drag your offer back out when you "
                + "change your mind.");
            Add("help.controls.modern.rest.title", "Map, menu and the rest");
            Add("help.controls.modern.rest.map", "The big map, with the map in your pack. The minimap top right: + and - or the mouse "
                + "wheel zoom it, a click opens the big map.");
            Add("help.controls.modern.rest.help", "This help, in the character panel.");
            Add("help.controls.modern.rest.escape", "Closes what is open - a waiting spell, the bags, the panels - then the game menu ("
                + "{0} as well).");
            Add("help.controls.modern.rest.save_keys", "Right Ctrl + S / R");
            Add("help.controls.modern.rest.save", "Save, restore.");
            Add("help.controls.modern.rest.scheme", "Switch to the classic controls.");
            Add("help.controls.modern.rest.hide_ui", "Hide the interface and the weapon for a clear view, and show them again. "
                + "A window, the menu or a conversation brings them back. Not in Classic Wide.");

            // The classic scheme.
            Add("help.controls.classic.title", "Classic controls");
            Add("help.controls.classic.mouse.title", "The mouse");
            Add("help.controls.classic.mouse.intro", "The controls of the original: the pointer stays free, the view lies in the frame.");
            Add("help.controls.classic.mouse.left", "In the view: walk towards the pointer, held. On the frame: "
                + "the icons, the runes, the compass, and taking and putting down things.");
            Add("help.controls.classic.mouse.right", "Do what the lit icon says - look by default; talk, get, use "
                + "after its icon. With the weapon drawn: held to charge, let go to strike; the third of the view "
                + "the pointer is in chooses the strike.");
            Add("help.controls.classic.mouse.scheme", "Switch to the modern controls.");
            Add("help.controls.classic.keys.title", "Keys");
            Add("help.controls.classic.keys.intro", "Changeable under Controls in the menu bar at the top edge.");
        }
    }
}
