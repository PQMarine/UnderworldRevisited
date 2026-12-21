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

		/// <summary>The arrow trap's launch sound (UWTrapEffects.FireArrow): UW2 trap_fire's effect 0xA (uw2 MISSILE.C:262), UW1
		/// none (-1).</summary>
		int ArrowSound { get; }

		/// <summary>The Search at which crystal_ball shows nothing (UWTrapEffects.CrystalBall): UW2 45 (uw2 game/PLAYER.C:470,
		/// Reveal's look trigger), UW1 none (-1).</summary>
		int CrystalBallBlindSearch { get; }

		/// <summary>Whether a spell trap's class acts on the player whoever casts it (UWTrapEffects.RouteOf): UW1 the heal (4,
		/// to the one who set it off) and the special class (13); UW2 the special class (13, special_spells).</summary>
		bool SpellTrapCastsOnPlayer(int piMajorClass);

		/// <summary>
		/// THE ONE ENTRY OF A TRIGGER SET OFF (D50, phase E2 step E9b): a thing used, looked at, taken up, opened, closed or
		/// unlocked, a move trigger touched, Reveal's look - by the game's rules into the game's channel (pIHosts: UW1 through
		/// the interaction, its own trigger walks UWTrapRules.TryFire*; UW2 into its scroll as by peSetter, checkTrap or
		/// UseTrigger with the kind's mode). The square is the thing's unless the caller gives one (piTileX below 0: the
		/// thing's). False when the game has no such trigger or none went off (UW2's checkTrap tells nothing: true).
		/// </summary>
		bool SetOff(UWTriggerKind peKind, UWObject pOThing, int piTileX, int piTileY, UWTrapRules.Setter peSetter,
			int piSearchSkill, IUWTrapHosts pIHosts);

		/// <summary>
		/// A MOVE TRIGGER A MOVER TOUCHED, into the host the caller made for it (twins Z1, 2026-12-16; until then the same
		/// game test in UWGameTick.StepLateTriggers and UWSessionMovement.StepTriggers): UW1 UWTrapRules.TryFireMoveTrigger,
		/// UW2 UseTrigger with the move mode. SetOff's Move kind comes here too.
		/// </summary>
		bool FireMoveTrigger(UWObject pOTrigger, IUWTrapHost pIHost);

		/// <summary>The look's trap search (player_3dlook's DetectedTrap with the Search skill, cleanup plan 2 G-f3e-4a): a
		/// trap in the thing's chain that the roll finds (UW1 UWTrapDisarming.Detect, UW2 UWTrapRulesUw2.DetectTrap).</summary>
		bool DetectsTrap(UWGameSession pOSession, UWObject pOThing, int piSearchSkill);

		/// <summary>wyorn's question for a trap found (UW1 string 99 with its space, UW2 0x103).</summary>
		string TrapFoundQuestion(DataImport pOData);

		/// <summary>
		/// THE PLATES AND TIMERS AFTER THE FRAME (twins Z1, 2026-12-16; the game test in UWGameTick.StepLateTriggers until
		/// then): UW2 the plates of the movers' changes of square (UWTrapRulesUw2.MoverMoved, PlayerSetUp) and the timers on
		/// the game clock (TickTimers, none while time is frozen), into the frame's report; UW1 has neither.
		/// </summary>
		void StepPlatesAndTimers(UWMobileWorld pOMobile, IUWWorld pIWorld, UWLevel pOLevel, IUWLateTriggerHost pITriggers,
			long plNow, bool pbTimeFrozen, ref UWLateTriggerReport pOReport);

		/// <summary>Whether a door opened from rest offers its own chain the open event (the first game's OpenDoor: an
		/// an_open trigger in the door's chain); the second game's doors set their chain off by DoorTriggerMode instead
		/// (UWDoorActor.Toggle; per-game ifs I1, 2026-12-16, a host's IsSecondGame until then).</summary>
		bool OpenTriggerOnDoorOpen { get; }

		/// <summary>Whether the night's closing doors make no sound (the second game's quick_time, uw2 event/TRIGGER.C:1054-1077;
		/// UWSleepRules.CloseDoorsAtNight; per-game ifs I1, 2026-12-16).</summary>
		bool NightDoorsQuiet { get; }

		/// <summary>Whether a body running into a flam or tym rune uses it (the second game's OBJPHYS.C UseObj -> UseRune;
		/// UWMobileWorld.QueueRune; per-game ifs I1, 2026-12-16, a host's IsSecondGame until then).</summary>
		bool RunesOnContact { get; }
	}

	/// <summary>What set a trigger off (IUWTrapVariant.SetOff, D50).</summary>
	public enum UWTriggerKind
	{
		/// <summary>A thing in the world used (UW1 TryFireSwitch, UW2 checkTrap mode 4).</summary>
		Use,

		/// <summary>A carried thing used (UW1 TryFireCarriedUseTrigger, UW2 checkTrap mode 4).</summary>
		CarriedUse,

		/// <summary>A thing looked at, with the Search (UW1 TryFireLookTrigger, UW2 checkTrap mode 5).</summary>
		Look,

		/// <summary>Reveal's look: the first look trigger in the thing's chain (UW1 TryFireLookTriggerInChain, UW2
		/// sp_true_sight's UseTrigger with mode 5).</summary>
		RevealLook,

		/// <summary>A thing taken up (UW1 TryFirePickUpTrigger, UW2 checkTrap mode 2).</summary>
		PickUp,

		/// <summary>A door opened (UW1 TryFireOpenTrigger by the opener, UW2 checkTrap mode 8).</summary>
		Open,

		/// <summary>A door closed (UW2 checkTrap mode 9; UW1 none).</summary>
		Close,

		/// <summary>A lock opened (UW2 checkTrap mode 0xB; UW1 none).</summary>
		Unlock,

		/// <summary>The player's move trigger touched, the thing being the trigger (UW1 TryFireMoveTrigger, UW2 UseTrigger
		/// with mode 0).</summary>
		Move
	}

	/// <summary>The engine side's hosts of a firing, as each game's entries report it: through the interaction's
	/// presentation (the first game's) or into the second game's scroll as by a setter. Null without a world.</summary>
	public interface IUWTrapHosts
	{
		IUWTrapHost ThroughInteraction();

		IUWTrapHost IntoScroll(UWTrapRules.Setter peSetter);
	}
}
