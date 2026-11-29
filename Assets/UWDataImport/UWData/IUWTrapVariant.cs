namespace UWDataImport.UWData
{
	/// <summary>
	/// THE STEPS OF THE TRAPS' RULES WHERE THE GAMES PART (Docs/UW2-PLAN.md section 4.3, phase 0
	/// step 2, 2026-10-28), from Underworld Exhumed's list of differences (docs/UW1-UW2-DIFFERENCES.md,
	/// "Traps and triggers"). The bounds of change terrain (height 13 or 14, floors below 11 or 15,
	/// walls below 48 or 63) are numbers for the game's rule set; the trigger classes, the set- and
	/// check-variable traps and the traps only the second game has (special effect, jump, skill
	/// check, proximity, change-from, oscillator, pit, bridge, experience) come with its variant
	/// in phase 4, as do the hack traps and the plot deaths, which share nothing between the games.
	/// </summary>
	public interface IUWTrapVariant
	{
		/// <summary>Whether a cast of the fishing pole gets a bite (UW1: one time in five,
		/// WORLDEV.C:331; UW2: when a roll of 0 to 4 is at most (Track + 7) / 8, WORLDEV.C:538).</summary>
		bool Bites(int piTrackSkill);

		/// <summary>Whether the door trap puts its template's lock on (UW1: always, when the door is
		/// at rest; UW2: only when the trap's owner field is not zero, TRIGGER.C:633).</summary>
		bool SwapsLock(int piTrapOwner);

		// THE ENTRY POINTS THE WORLD'S SHARED CODE ASKS (cleanup plan 2 phase B step 7, 2026-11-28): until then a game test
		// at each of them and the second game's rules called by name (UWMotionHost, UWDoor, UWTriggerSystem). The second
		// game's own screens keep their entries in UWTriggerSystem (UseTriggerUw2, CheckTrapUw2, ...), which build its
		// engine-side host, until the trap host comes into the core.

		/// <summary>Whether a thing a mover hit is a move trigger to set off (UW1: the move trigger 0x1A0; UW2: every trigger
		/// class handed mode 0, do_objhit OBJPHYS.C:179, the hidden move trigger 0x1B0 among them).</summary>
		bool IsMoveTrigger(int piObjectId);

		/// <summary>Whether this setter may set the trigger off (UWTrapRules.MaySetOff, UWTrapRulesUw2.MaySetOff).</summary>
		bool MaySetOff(UWObject pOTrigger, UWTrapRules.Setter peSetter);

		/// <summary>The trigger mode a door's chain is checked with when it opens or closes, -1 when the game's doors set
		/// off nothing (UW1; UW2: 8 opening, 9 closing, OpenDoor and CloseDoor in obj/USEITEMS.C).</summary>
		int DoorTriggerMode(bool pbOpening);

		/// <summary>The plate mode a thing coming to rest on a square checks it with, -1 when none (UW1; UW2: enter,
		/// set_phys_data).</summary>
		int RestingThingPlateMode { get; }

		/// <summary>The use triggers of a thing destroyed in the world (damage_object): UW1 fires the trigger's traps
		/// (UWTrapRules.FireTraps) through the interaction; UW2 UseTrigger with the use mode as by the player, its lines
		/// into its scroll (checkTrap kind 4, G3 part H4).</summary>
		bool FireTriggersOfDestroyed(UWObject pOSwitch, UWObject pOTrigger, IUWTrapHosts pIHosts);

		/// <summary>A trap fired on a square without a trigger (the wandering monsters): UW1 UWTrapRules.FireTrapInTile;
		/// UW2 DoWanderingMonsters, a mobile template with its own create rules, silent (G3 part H5).</summary>
		bool FireTrapInTile(UWObject pOTrap, int piTileX, int piTileY, IUWTrapHost pIHost);

		/// <summary>The mask that tells a chain's triggers (id &amp; mask is 0x1A0) when a trap chain is taken apart
		/// (UWTrapChainRemoval; phase B step 8): UW1 0x1F0, the triggers 0x1A0-0x1AF as ovr153_DC2 tests it; UW2 0x1E0, its
		/// kill_triggers takes minor classes 2 and 3, 0x1A0-0x1BF (TRIGGER.C:717).</summary>
		int ChainTriggerIdMask { get; }

		/// <summary>Whether a removed trigger leaves the level's timer list (rem_timer_obj, uw2 obj/EFFECT.C): UW2's timer
		/// triggers; the first game has none.</summary>
		bool IsTimerTrigger(int piObjectId);
	}

	/// <summary>The engine side's hosts of a firing, as each game's entries report it: through the interaction's
	/// presentation (the first game's) or into the second game's scroll as by a setter. Null without a world.</summary>
	public interface IUWTrapHosts
	{
		IUWTrapHost ThroughInteraction();

		IUWTrapHost IntoScroll(UWTrapRules.Setter peSetter);
	}
}
