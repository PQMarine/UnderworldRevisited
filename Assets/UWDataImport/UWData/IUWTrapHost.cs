namespace UWDataImport.UWData
{
	/// <summary>
	/// What the trap rules (UWTrapRules) need from ONE FIRING: the world as the firing sees it
	/// (its message channel, which may be silent), who set it off, and the engine work that
	/// belongs to a firing - the switch that was used, the terrain change, the triggering creature
	/// or thing, the traps that are nothing but engine work (the arrow's flight, a spell, the
	/// remote camera, the trespass search over the creature bodies) and the conversation it may
	/// start. The Unity side is UWTrapHost inside UWTriggerSystem, built per firing.
	///
	/// THE WORLD (cleanup step 3.6, 2026-10-17): the level and its data, the player (his tile,
	/// inventory, numbers, the damage, curse and poison that reach him), the messages, the
	/// cutscenes, the quake's shake and bounce, the objects a trap makes or removes, the creation
	/// trap's crowding check, the teleport and the door of a door trap are IUWWorld's. World is the
	/// world with this firing's presentation - the silent scope for a firing without a message
	/// channel (the respawn). Until then this interface had 37 members, most of them the world's.
	/// </summary>
	public interface IUWTrapHost
	{
		/// <summary>The world with this firing's presentation; never null while a level is loaded.</summary>
		IUWWorld World { get; }

		/// <summary>Who set the firing off.</summary>
		UWTrapFiring Firing { get; }

		/// <summary>Test switch: a create-object trap always fires, whatever its chance.</summary>
		bool AlwaysFireCreateObjectTraps { get; }

		// ------------------------------------------------- Switches and levers

		/// <summary>A lever stepped or a button flipped in its record (UWObjectMechanics.StepLever / FlipButton, G-c1): the
		/// host draws what the record says now. Nothing of the state is the host's.</summary>
		void WallControlMoved(UWObject pOControl);

		// ------------------------------------------------- The terrain change

		void RebuildGeometry();

		/// <summary>A tile's height change moved this object's z (UWTrapRules.SetTileHeight): its
		/// picture follows, by the difference to piOldZPos.</summary>
		void OnObjectHeightChanged(UWObject pOObject, int piOldZPos);

		/// <summary>Objects inside a tile that was solid until now are drawn late.</summary>
		void SpawnPendingObjectsInTile(int piTileX, int piTileY);

		// ------------------------------------------------- The one who set it off

		/// <summary>A damage trap's value on the triggering thing: destroyed when the hit wears it
		/// out, else untouched (the original's motion step writes its hp back).</summary>
		void StrikeTriggeringThing(int piDamage);

		// ------------------------------------------------- Traps that are engine work

		/// <summary>A missile a trap launches from a spot (UWTrapEffects: the arrow trap, the spell trap's missile), and its
		/// sound when there is one, at the spot; false when it could not be made. The values are the core's (E9b).</summary>
		bool LaunchMissile(UWObject pOFrom, UWTrapLaunch pOLaunch);

		/// <summary>A spell trap's class that acts on the player whoever casts (UWTrapEffects.RouteOf): the player's own spell
		/// by class, the spell icons after it.</summary>
		bool CastOnPlayer(int piMajorClass, int piMinorClass);

		/// <summary>crystal_ball's view (UWTrapEffects.CrystalBall): the view at the trap's spot on that square, facing its
		/// heading, lit at 6, until a key; pOEnded when it ends.</summary>
		bool ShowVision(UWObject pOTrap, int piTileX, int piTileY, System.Action pOEnded);

		/// <summary>player_sleep set off by a trap (the second game's hack 44), its how mapped by UWSleepRules.TrapSleep:
		/// in a bedroll, in a bed, or camping on the ground; refused as a chosen sleep is (moving, hostile creatures near).
		/// The night's own gate (a night already black) stays the host's until phase G-d.</summary>
		void SleepByTrap(bool pbBedroll, bool pbBed);

		/// <summary>The second game's schedules as the castle hacks reach them (hack 36 move_folks_around, hack 37
		/// Sched_SetAllClocks; G6 part 1); null where there are none.</summary>
		IUWScheduleHost Schedules { get; }

		// ------------------------------------------------- Through this firing's channel

		bool BeginConversation(int piSlot);

		bool TalkTo(UWObject pONpcData);

		/// <summary>The end trap (TRIGGER.C, trap 0x3F): EndGameMode set and the victory check flagged, which plays the end at
		/// the next frame's start (UWGameSession.FlagEndGame, phase E step E4b-8; the trap played it itself until then).</summary>
		void FlagEndGame(int piMode);
	}

	/// <summary>
	/// WHO SET A FIRING OFF (cleanup step 3.6, 2026-10-17): the player, a creature (the rune of
	/// warding, and since 2026-10-06 every move trigger a creature sets off) or a thing - thrown,
	/// shot, knocked loose. A value the firing carries; until then two members of the trap host
	/// (HasTriggeringCreature, HasTriggeringThing) and the door trap's own derivation of the opener.
	/// </summary>
	public readonly struct UWTrapFiring
	{
		/// <summary>A creature stepped on the trigger.</summary>
		public readonly bool ByCreature;

		/// <summary>A thing in flight set the trigger off.</summary>
		public readonly bool ByThing;

		/// <summary>Where the creature or thing that set it off stands (its record's tile, fine spot and height) - the
		/// second game's proximity trap asks; Nowhere when the host does not know, and for the player, whose spot is the
		/// world's (IUWPlayerAvatar.FeetSpot).</summary>
		public readonly UWSpot SetterSpot;

		/// <summary>The setting-off creature's mobile index (its UWCreatureRef.Index), 0 when not known.</summary>
		public readonly int SetterIndex;

		public UWTrapFiring(bool pbByCreature, bool pbByThing)
			: this(pbByCreature, pbByThing, UWSpot.Nowhere)
		{
		}

		public UWTrapFiring(bool pbByCreature, bool pbByThing, UWSpot pOSetterSpot, int piSetterIndex = 0)
		{
			ByCreature = pbByCreature;
			ByThing = pbByThing;
			SetterSpot = pOSetterSpot;
			SetterIndex = piSetterIndex;
		}

		/// <summary>The player set it off.</summary>
		public static UWTrapFiring ByPlayer => new UWTrapFiring(false, false);

		/// <summary>OpenDoor(CharacterThatTriggeredTrap, door): whoever set the chain off opens a door
		/// it moves - the creature, else the thing, else the player.</summary>
		public UWTrapRules.Setter Opener => ByCreature ? UWTrapRules.Setter.Creature
			: ByThing ? UWTrapRules.Setter.Thing
			: UWTrapRules.Setter.Player;
	}
}
