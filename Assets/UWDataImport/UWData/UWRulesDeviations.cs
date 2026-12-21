namespace UWDataImport.UWData
{
	/// <summary>
	/// THE DEVIATION SWITCHES of the rule set (deviations.*; cleanup phase 10, wave 2, 2026-10-26):
	/// where the port deliberately differs from the original (Docs/DEVIATIONS.md, Rules). Each is on
	/// by default - our deviation; switched off, the code takes the original's branch the class
	/// comment of the anchor describes. A switch only chooses, it does not change either path.
	///
	/// Only the deviations whose original branch is still in the code are switches. The others
	/// replaced the original's path (the stack limit 511, Gate Travel's search, the last map note,
	/// the gifts, the burial's bones, a full level's pickup, a night's flying objects, the arrival
	/// that fits nowhere, the typed spaces) and would need it written back first; the frame-rate
	/// rule and the manual attributes are no switches of the rule set (fixed rates; a Game menu
	/// option).
	/// </summary>
	public sealed class UWRulesDeviations
	{
		[UWRule(typeof(UWConversationPatches), nameof(UWConversationPatches.PatchesApplied),
			"Conversations run with Underworld Revisited's fixes of the original's script bugs (false: the scripts as shipped).")]
		public bool ConversationPatches = UWConversationPatches.PatchesApplied;

		[UWRule(typeof(UWTybalOrbRules), nameof(UWTybalOrbRules.ManaAsideOnlyWhileOrbStands),
			"A new maximum of mana on level 7 is held back only while Tybal's orb stands (false: on level 7 always).")]
		public bool OrbManaAsideOnlyWhileOrbStands = UWTybalOrbRules.ManaAsideOnlyWhileOrbStands;

		[UWRule(typeof(UWCreatureActor), nameof(UWCreatureActor.FollowerLandsWhereItCanStand),
			"A follower that jumps to the player refuses a solid tile and the wrong medium (false: any tile of the map).")]
		public bool FollowerLandsWhereItCanStand = UWCreatureActor.FollowerLandsWhereItCanStand;

		[UWRule(typeof(UWCreatureActor), nameof(UWCreatureActor.UnpushableNpcsApplied),
			"The creatures of story.unpushableNpcs (Judy) cannot be pushed over the edge of their ledge (false: as the original).")]
		public bool UnpushableNpcs = UWCreatureActor.UnpushableNpcsApplied;

		[UWRule(typeof(UWLevelWriter), nameof(UWLevelWriter.TidyLeakedObjectsApplied),
			"Saving frees the leaked copy of a stack split on a too heavy pickup in the original (false: the slot stays taken).")]
		public bool TidyLeakedObjects = UWLevelWriter.TidyLeakedObjectsApplied;

		[UWRule(typeof(UWObjectDamageRules), nameof(UWObjectDamageRules.DebrisLosesSpellApplied),
			"The debris of a destroyed potion or scroll drops the spell it carried (false: as the original, the pile casts it for ever). Set by the Game option Remove exploits of the original.")]
		public bool DebrisLosesSpell = UWObjectDamageRules.DebrisLosesSpellApplied;

		[UWRule(typeof(UWVoidRulesUw2), nameof(UWVoidRulesUw2.DreamStowsCursorThingApplied),
			"A thing held on the pointer when the dream takes the sleeper to the second game's Ethereal Void goes into the pack or down at his feet first (false: as the original, it comes along and can be put down in the Void). Set by the Game option Remove exploits of the original.")]
		public bool DreamStowsCursorThing = UWVoidRulesUw2.DreamStowsCursorThingApplied;

		[UWRule(typeof(UWPlayerMotion), nameof(UWPlayerMotion.GroundedFlightBouncesOnIceApplied),
			"Standing on the second game's ice under Levitate or Fly the player bounces off walls as without the spell (false: as the original, he slides along them and sticks head-on). Set by the Game option Fix bugs of the original.")]
		public bool GroundedFlightBouncesOnIce = UWPlayerMotion.GroundedFlightBouncesOnIceApplied;

		[UWRule(typeof(UWTrapRulesUw2), nameof(UWTrapRulesUw2.EveryEnterExitTriggerApplied),
			"Every enter or exit trigger of a square goes off in the second game, not only the first of its list (false: as the original, the Guardian's speech in Killorn Keep and a meeting place of Miranda's never come). Set by the Game option Fix bugs of the original.")]
		public bool EveryEnterExitTrigger = UWTrapRulesUw2.EveryEnterExitTriggerApplied;

		[UWRule(typeof(UWVoidRulesUw2), nameof(UWVoidRulesUw2.WakesAtSleepHeightApplied),
			"Waking from the second game's Ethereal Void the player stands at the height he fell asleep at, on the bridge he slept on (false: as the original, on the square's floor, under the bridge). Set by the Game option Fix bugs of the original.")]
		public bool VoidWakesAtSleepHeight = UWVoidRulesUw2.WakesAtSleepHeightApplied;

		[UWRule(typeof(UWPlacementFixes), nameof(UWPlacementFixes.MisplacedObjectsMovedApplied),
			"Things the level data puts in the wrong place are drawn where they were meant to be, the second game's writing over the door on level 12 (false: as the original). Set by the Game option Fix bugs of the original.")]
		public bool MisplacedObjectsMoved = UWPlacementFixes.MisplacedObjectsMovedApplied;

		/// <summary>
		/// THE GAME WINDOW'S "FIX BUGS OF THE ORIGINAL" (bug plan, per user 2026-11-03: one option for all of them, on by
		/// default): the switches of the original's bugs that can cost the game, set together before a rules.json is
		/// read, so the file's key still decides a single switch.
		/// </summary>
		public void SetOriginalBugFixes(bool pbOn)
		{
			ConversationPatches = pbOn;
			UnpushableNpcs = pbOn;
			TidyLeakedObjects = pbOn;
			GroundedFlightBouncesOnIce = pbOn;
			EveryEnterExitTrigger = pbOn;
			MisplacedObjectsMoved = pbOn;
			VoidWakesAtSleepHeight = pbOn;
		}

		/// <summary>
		/// THE GAME WINDOW'S "REMOVE EXPLOITS OF THE ORIGINAL" (per user 2026-11-07: a harmless exploit is no bug that
		/// costs the game, so an option of its own, OFF by default - the game plays as the original): the switches of the
		/// original's exploits, set before a rules.json is read like SetOriginalBugFixes: the debris that keeps a potion's
		/// spell, the thing held into the second game's Void (per user 2026-12-18).
		/// </summary>
		public void SetExploitFixes(bool pbOn)
		{
			DebrisLosesSpell = pbOn;
			DreamStowsCursorThing = pbOn;
		}
	}
}
