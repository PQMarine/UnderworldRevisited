using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// The running world as the rules and their hosts see it, engine-free. PHASE A (cleanup step
	/// 3.1, 2026-10-17): the data, the level and its tiles, the travel between levels, and the way
	/// to the presentation and to the player's body. The creature search (FindCreatures) came with
	/// step 3.2, the blows (Damage) with step 3.3; the doors, the objects, a found creature's acts
	/// and the level's own time with step 3.6 (section 7.2 of the cleanup plan).
	///
	/// WHY: nine host interfaces repeated these members with their own bodies (section 4.5) - the
	/// level alone in four index conventions. Since step 3.6 (2026-10-17) the rules take the world
	/// themselves where a host only forwarded to it (the sleep, the shrine, the special deaths), and
	/// the hosts that remain keep only what belongs to one firing, one cast or one conversation.
	/// The one implementation is UWWorld on the level object; the self-check has FakeWorld.
	/// </summary>
	public interface IUWWorld
	{
		/// <summary>The loaded installation; null before it is loaded.</summary>
		DataImport Data { get; }

		/// <summary>The running game: its rule set, random source, flags and clocks (cleanup phase 10
		/// wave 4, 2026-10-26) - the rules that hold a world read it here instead of
		/// UWGameSession.Current.</summary>
		UWGameSession Session { get; }

		/// <summary>The level the player is on; null without data.</summary>
		UWLevel Level { get; }

		/// <summary>The dungeon level, 0-based. For the other conventions the hosts use, see
		/// UWWorldLevels.</summary>
		int LevelIndex { get; }

		int LevelCount { get; }

		/// <summary>The tile questions of the current level (UWTileQueries, rebuilt with the
		/// level).</summary>
		UWTileQueries Tiles { get; }

		/// <summary>Messages, sounds, effects, shake, flash, cutscenes.</summary>
		IUWPresentation Presentation { get; }

		/// <summary>The player's body: where it stands and looks.</summary>
		IUWPlayerAvatar Player { get; }

		/// <summary>The plain move to a level and tile - stairs, a moongate, a spell: the arrival
		/// search (new_player_pos) decides where the player lands, and a move right after another is
		/// refused for a moment.</summary>
		void TravelTo(int piLevelIndex, int piTileX, int piTileY);

		/// <summary>A teleport trap's move (do_teleport): on the same level the target must have room
		/// by the first search before anyone moves, else nothing happens; then TravelTo, recorded and
		/// made at the next frame's start (new_player_pos, phase E step E4b-7). The trap host has always
		/// used this one, the spell host TravelTo - kept apart on purpose.</summary>
		void TeleportTo(int piLevelIndex, int piTileX, int piTileY);

		/// <summary>The first game's Gate Travel (SPELLS.C: do_teleport with the coordinates 0x3F, which skip the room test,
		/// and the full refresh): the move recorded and made at the next frame's start, by the same arrival search as
		/// TravelTo (new_player_pos; cleanup plan 2, after phase E step E4b-7).</summary>
		void TravelAtNextFrame(int piLevelIndex, int piTileX, int piTileY);

		/// <summary>The second game's teleport trap for the player (do_teleport and new_player_pos, UWTeleportUw2): the
		/// walk carries the move out, with its fall, heading and map scrap (G3 part H1, 2026-11-13).</summary>
		void TeleportSecondGame(UWTeleportUw2.Target pOTarget);

		/// <summary>SET_INVIS (G3 part H6, the hack trap 39): the picture of the object with this index in the level's
		/// list shown or hidden. The invisible bit itself is the data's and the rule's (UWWorldObjects.SetHidden writes
		/// it and calls this). By the index since cleanup plan 2 phase D2 step W13e (2026-12-03).</summary>
		void SetObjectHidden(int piObject, bool pbHidden);

		/// <summary>The picture of the object with this index in the level's list built anew after its kind or a field
		/// that shows changed (G3 part H6c: a wall picture's owner, a bottle turned coin). False without a picture.
		/// By the index since W13e; the rules call UWWorldObjects.Redraw.</summary>
		bool RedrawObject(int piObject);

		/// <summary>The same for a thing that has NO place in the level's list - one the player carries that never lay
		/// in this level (the second game's hack traps turn potions in the pack, take coins from it): its look follows
		/// its new kind and the pack is drawn again. By reference on purpose (D17: where a number is missing).</summary>
		bool RedrawCarriedObject(UWObject pOObject);

		/// <summary>
		/// THE CREATURE SEARCH (cleanup step 3.2, 2026-10-17): clears pOInto, adds every creature of
		/// the level that passes the filter and stands in the area by the area's tile measure
		/// (UWCreatureSearch.Matches), and returns how many. The order is the level's list of active
		/// creatures, the one the creature driver walks (UWSessionWorld.Actors: the order they came into
		/// the scene); a caller that needs the original's order sorts, as the sleep does.
		///
		/// WHY: the hosts that needed creatures around a tile each searched the whole scene
		/// (FindObjectsByType) with tests of their own; the scene search promised no order and walked
		/// every object of the scene per call.
		/// </summary>
		int FindCreatures(UWTileArea pOArea, UWCreatureFilter peFilter, List<UWCreatureRef> pOInto);

		/// <summary>
		/// A blow lands on the player, a creature, an object or a thing in flight (cleanup step 3.3,
		/// 2026-10-17): every damage site of the objects and creatures, and the hosts' damage and
		/// curse on the player, end here (UWBlowRouting). The site keeps its own amount, sounds,
		/// pictures and messages around the call; the blow names the attacker a struck creature
		/// records (UWBlow.Attacker; how it learned it was UWBlowAttribution until cleanup step 4.8).
		/// </summary>
		void Damage(UWDamageTarget pOTarget, UWBlow pOBlow);

		// ------------------------------------------------- Doors (cleanup step 3.6)

		/// <summary>The doors of the level: the night closes them, the door trap and gronk_door move
		/// them.</summary>
		IUWDoors Doors { get; }

		// ------------------------------------------------- Objects (cleanup step 3.6)

		/// <summary>An object leaves the world, display included (UWWorldEdit.Remove: out of its
		/// tile list, its slot back). False when it was not in the world or there is no level.</summary>
		bool Remove(UWObject pOObject);

		/// <summary>
		/// A thing the game hands the player (UWInventoryModel.GiveToPlayer): the pointer when it is
		/// free, else the backpack, else the floor at his feet; pbPreferBags puts it away first, as
		/// the modern scheme does. False only when nothing could be given at all - no item, no
		/// inventory, or no level to lay it in.
		/// </summary>
		bool GiveToHand(UWObject pOItem, bool pbPreferBags);

		/// <summary>Puts an object into a tile of the level, display included, at the fine
		/// position and height it carries - a creation trap's copy of its template, the
		/// conversation's place_object (UWLevelLoader.SpawnObjectInTileAtTemplatePosition). False
		/// when it could not be placed.</summary>
		bool Spawn(UWObject pOObject, UWTilePos pOTile);

		/// <summary>put_at with stay_centered (motion/COLLIDE.C, drop_around_place): the object at its own fine
		/// position and height in the tile if it fits there (can_place against the terrain and every solid object,
		/// creatures included), else at the first of up to 23 random spots within piRange eighths that fits, else
		/// at the point itself unless the culling test takes it. A creation trap's copy (TRIGGER.C,
		/// TRAP_CREATE_OBJECT, range 4). False when it is gone.</summary>
		bool PutAt(UWObject pOObject, UWTilePos pOTile, int piRange);

		/// <summary>A new object of this kind (CreateObj: quality 40) in the centre of a tile - the
		/// Vas rune of the emerald puzzle, the moongate in the volcano. piQuantity 0 gives the stack
		/// rule of its class; above 0 it is the count, or for the moongate its link field (0x2C0,
		/// its colour), with the quantity bit set. peArrival: where in the tile's list (the stone
		/// at the head, the moongate at the tail - UWWorldEdit.Arrival). False without data.</summary>
		bool SpawnNewObject(int piObjectId, UWTilePos pOTile, int piQuantity, UWWorldEdit.Arrival peArrival);

		/// <summary>place_object with a negative x: the item goes down at the player's feet
		/// (put_at at his tile, stay_centered, range 6, never culled). Nothing without a view to find
		/// the feet by.</summary>
		void DropAtPlayer(UWObject pOItem);

		/// <summary>Puts an item down around the player (PlaceObjectAtNPC_seg026_12E5 with the
		/// player object and radius 5) - what the player still has laid out when a conversation
		/// ends (end_barter_ovr095_3C2).</summary>
		void DropAroundPlayer(UWObject pOItem);

		/// <summary>Puts an item down around a creature (PlaceObjectAtNPC_seg026_12E5 with radius
		/// 5) - bought goods the player left on the partner's side when a conversation ends
		/// (end_barter_ovr095_3C2). False when the culling test took it (near_mob_put_at's
		/// failure).</summary>
		bool DropAtCreature(UWObject pOItem, UWNpc pONpc);

		/// <summary>Puts an object down at a world point (east and north in world units), on the
		/// floor of its tile, as a dropped object - the summoned food and creature.</summary>
		bool DropObjectAt(UWObject pOObject, float pfWorldX, float pfWorldZ);

		/// <summary>The Rune of Warding's objects on a tile (its trigger and trap); false when there
		/// is no room.</summary>
		bool SpawnWardRune(int piTileX, int piTileY);

		/// <summary>A boulder appears below the ceiling of the tile and falls on the motion core -
		/// a piece of Tremor's debris. False when it could not be made.</summary>
		bool DropBoulder(int piObjectId, int piTileX, int piTileY);

		/// <summary>obj_deal with a thing put high in a square (the vending machine's sale at zpos 0x76): it falls on the
		/// motion core from its own fine position and height to what lies below. False when it could not be made.</summary>
		bool DropThing(UWObject pOObject, int piTileX, int piTileY);

		/// <summary>can_place (motion/COLLIDE.C) on the motion core: whether an object of this kind fits at the point
		/// (eighths of a tile) and height (zpos) - walls and ceiling, every solid object in the tile lists a door
		/// included, and unless pbFlier not hanging more than piRange above what it would rest on.</summary>
		bool CanPlace(int piItemId, int piX8, int piY8, int piZ, bool pbFlier, int piRange);

		/// <summary>can_place for an object that IS in the level: piIndex is its index in the level's list (can_place's
		/// index argument, curP->index) - the scan passes over it, so it is not in its own way, and takes the mover's
		/// kind from it (a creature's box is one narrower and passes switches, ObjectCheck's isnpc). The sleep ambush
		/// asks it for the creature it moves (wander_that_monster, CRITTIME.C:349).</summary>
		bool CanPlace(int piItemId, int piIndex, int piX8, int piY8, int piZ, bool pbFlier, int piRange);

		/// <summary>The magic satellite in flight at the spot (eighths, zpos) with its heading byte and speed, its source
		/// the mobile index piOwner (1 the player). False when it could not be made.</summary>
		bool LaunchSatellite(int piX8, int piY8, int piZ, int piHeading, int piSpeedByte, int piOwner);

		// ------------------------------------------------- Area spells (cleanup step 3.6)

		// Which creatures an area spell reaches is the rules' walk over the squares' lists
		// (UWAreaWalk, cleanup step 4.0, 2026-10-18); the world only acts on the creature it is
		// handed. The physics collection (CollectAreaTargets) is gone.
		//
		// A CREATURE IS HANDED OVER BY ITS INDEX (cleanup plan 2, phase D2 step W13d, 2026-12-03, decision D17): its
		// place in the level's mobile list, as the original names a creature everywhere (UWWorldCreatures.IndexOf
		// for a level object from a tile list, UWCreatureRef.Index for a found one); 0 is no creature. Until then the
		// world took the level object and found the creature through the object's picture.

		/// <summary>Confusion on the creature with this index: Missed when it has no body to
		/// take it, Spent when resisted, Shown when it took.</summary>
		UWTargetSpellRules.Result ConfuseCreature(int piCreature);

		/// <summary>A class 7 spell on the creature with this index (UWTargetSpell).</summary>
		UWTargetSpellRules.Result CastTargetSpellOnCreature(int piCreature, int piMinorClass);

		/// <summary>change_critter_goal and SET_ATTITUDE by a spell (the second game's target spells): the goal and its
		/// target, -1 keeps them; the attitude, -1 keeps it. False when there is no living creature.</summary>
		bool SetCreatureGoal(int piCreature, int piGoal, int piGTarg, int piAttitude);

		/// <summary>hit_critter_goal on the creature with this index (UWCreatureActor.HitCritterGoal, both games' one
		/// routine): Missed without a body, Spent when resisted, Shown when the goal took - the caller puts the picture.</summary>
		UWTargetSpellRules.Result HitCreatureGoal(int piCreature, int piGoal, int piGTarg, int piAttitude);

		/// <summary>The hit points now of the creature with this index (Smite Undead's liche).</summary>
		int CreatureHitPoints(int piCreature);

		/// <summary>An effect picture on the object with this index in the level's list - a creature, or a thing a
		/// trap marks - for pfSeconds, as put_effect places it: at its spot, its feet plus piEighths eighths of its
		/// COMOBJ height (UWAreaSpellRules.CreatureEffectZPos) - 7 for a spell's sparkle, 2 for a wound's splash.
		/// By the index since W13e (ShowEffectAtCreature with the level object until then); the rules call
		/// UWWorldObjects.ShowEffectAt.</summary>
		void ShowEffectAtObject(int piObject, int piEffectObjectId, float pfSeconds, int piEighths = UWAreaSpellRules.SpellEffectEighths);

		/// <summary>Every thing on the tile takes a roll of its own - the player when he stands there,
		/// then the tile's list in its order: creatures, doors and chests, the loose objects
		/// (UWTileBlast over UWAreaWalk.DamageSquare, see UWObjectDamageRules) - charged to
		/// piAttacker (a creature's index or the player's).</summary>
		void StrikeTile(UWTilePos pOTile, int piDiceCount, int piDiceRange, int piDamageType, int piAttacker);

		// ------------------------------------------------- A found creature (cleanup step 3.6)

		/// <summary>The creature starts its conversation with the player (its own talk: nothing while
		/// a conversation is open). The golem and the nameless one talk instead of dying.</summary>
		void TalkTo(UWCreatureRef pOCreature);

		/// <summary>Critter table byte 0x1C, upper nibble (UWObjectClassProperties.Critter.TravelRange);
		/// 0 without a table row or a creature behind the reference.</summary>
		int CreatureTravelRange(UWCreatureRef pOCreature);

		/// <summary>The creature's flood_path with range 0 from its tile and height to pOTo at
		/// piToHeight (floor levels), both ends included - the sleep ambush's path. pOPath gets the
		/// tiles and pOHeights, in step with them, the floor level the search left for each (the creature's
		/// height there, a bridge's where it crosses one); false without a way.</summary>
		bool TryGetCreaturePath(UWCreatureRef pOCreature, UWTilePos pOTo, int piToHeight, List<UWTilePos> pOPath, List<int> pOHeights);

		/// <summary>Sets the creature down on this sub-tile spot (0..7 each) of the tile at the height piZPos, if it
		/// fits there: can_place with its own index, its kind's flier bit and piRange (how far it may hang above what
		/// it would rest on). False when it does not fit; nothing is moved then.</summary>
		bool PlaceCreature(UWCreatureRef pOCreature, UWTilePos pOTile, int piSubX, int piSubY, int piZPos, int piRange);

		/// <summary>teleport_critter's move (uw2 critter/CRITTIME.C:374, G5 part 2): the creature with this index
		/// to the sub-tile spot and zpos the caller worked out (UWConversationRulesUw2.TeleportCritter), its transient
		/// bits of byte 0x19 cleared. False without a living creature behind the index.</summary>
		bool TeleportCreature(int piCreature, UWTilePos pOTile, int piSubX, int piSubY, int piZPos);

		/// <summary>instant_kill (uw2 WORLDEV.C:1703, G6 part 1: a schedule's event 3): the creature gone at once with its
		/// corpse and what it carries, no death picture drawn. False without a living creature behind the index.</summary>
		bool KillCreature(int piCreature);

		/// <summary>The second game's schedule host on this level (UWScheduleRulesUw2, G6): the plot's deaths ask it for
		/// the record, the triggers and the creature table (UWSpecialDeathsUw2). Null in the first game and without a
		/// level.</summary>
		IUWScheduleHost Schedules { get; }

		// ------------------------------------------------- The level's own time (cleanup step 3.6)

		/// <summary>One respawn pass over the level's creation traps (UWRespawnRules.Run); with
		/// pbAnyDistance the distance test is off, as the night has it. Returns how many fired.</summary>
		int RunRespawn(bool pbAnyDistance);

		/// <summary>Time passes for the level's creatures (UWLevelExit.PassTime): healing, home
		/// posts, the race moods, temporary creatures gone - the scene follows at once.</summary>
		void LetTimePassForCreatures();

		/// <summary>The tidying of far objects (Obj_GarbageCollect, UWWorldEdit.CollectGarbage): up
		/// to piLimit objects on tiles more than 10 - piRange from the player. Returns how many
		/// went; 0 without a level.</summary>
		int CollectGarbage(int piRange, int piLimit);
	}


	/// <summary>
	/// A WORLD WITH A PRESENTATION OF ITS OWN (cleanup step 3.6, 2026-10-17): everything goes to the
	/// world inside, only the presentation is the one handed in - the night's lines to the
	/// Interaction the sleep was given, a trap firing's or a cast's lines to its own channel or the
	/// silent scope. This is how the call state of one firing, one cast or one night travels with
	/// the world without the long-lived world keeping it (section 7.2 of the cleanup plan).
	/// </summary>
	public sealed class UWScopedWorld : IUWWorld
	{
		private readonly IUWWorld mOInner;

		private readonly IUWPresentation mOPresentation;

		/// <summary>pOInner with pOPresentation; pOInner itself when the presentation is its
		/// own.</summary>
		public static IUWWorld With(IUWWorld pOInner, IUWPresentation pOPresentation)
		{
			if (pOInner == null || ReferenceEquals(pOInner.Presentation, pOPresentation))
				return pOInner;

			return new UWScopedWorld(pOInner, pOPresentation);
		}

		private UWScopedWorld(IUWWorld pOInner, IUWPresentation pOPresentation)
		{
			mOInner = pOInner is UWScopedWorld lOScoped ? lOScoped.mOInner : pOInner;
			mOPresentation = pOPresentation;
		}

		public DataImport Data => mOInner.Data;

		public UWGameSession Session => mOInner.Session;

		public UWLevel Level => mOInner.Level;

		public int LevelIndex => mOInner.LevelIndex;

		public int LevelCount => mOInner.LevelCount;

		public UWTileQueries Tiles => mOInner.Tiles;

		public IUWPresentation Presentation => mOPresentation;

		public IUWPlayerAvatar Player => mOInner.Player;

		public IUWDoors Doors => mOInner.Doors;

		public void TravelTo(int piLevelIndex, int piTileX, int piTileY)
		{
			mOInner.TravelTo(piLevelIndex, piTileX, piTileY);
		}

		public void TeleportTo(int piLevelIndex, int piTileX, int piTileY)
		{
			mOInner.TeleportTo(piLevelIndex, piTileX, piTileY);
		}

		public void TravelAtNextFrame(int piLevelIndex, int piTileX, int piTileY)
		{
			mOInner.TravelAtNextFrame(piLevelIndex, piTileX, piTileY);
		}

		public void TeleportSecondGame(UWTeleportUw2.Target pOTarget)
		{
			mOInner.TeleportSecondGame(pOTarget);
		}

		public void SetObjectHidden(int piObject, bool pbHidden)
		{
			mOInner.SetObjectHidden(piObject, pbHidden);
		}

		public bool RedrawObject(int piObject)
		{
			return mOInner.RedrawObject(piObject);
		}

		public bool RedrawCarriedObject(UWObject pOObject)
		{
			return mOInner.RedrawCarriedObject(pOObject);
		}

		public int FindCreatures(UWTileArea pOArea, UWCreatureFilter peFilter, List<UWCreatureRef> pOInto)
		{
			return mOInner.FindCreatures(pOArea, peFilter, pOInto);
		}

		public void Damage(UWDamageTarget pOTarget, UWBlow pOBlow)
		{
			mOInner.Damage(pOTarget, pOBlow);
		}

		public bool Remove(UWObject pOObject)
		{
			return mOInner.Remove(pOObject);
		}

		public bool GiveToHand(UWObject pOItem, bool pbPreferBags)
		{
			return mOInner.GiveToHand(pOItem, pbPreferBags);
		}

		public void TalkTo(UWCreatureRef pOCreature)
		{
			mOInner.TalkTo(pOCreature);
		}

		public bool Spawn(UWObject pOObject, UWTilePos pOTile)
		{
			return mOInner.Spawn(pOObject, pOTile);
		}

		public bool PutAt(UWObject pOObject, UWTilePos pOTile, int piRange)
		{
			return mOInner.PutAt(pOObject, pOTile, piRange);
		}

		public bool SpawnNewObject(int piObjectId, UWTilePos pOTile, int piQuantity, UWWorldEdit.Arrival peArrival)
		{
			return mOInner.SpawnNewObject(piObjectId, pOTile, piQuantity, peArrival);
		}

		public void DropAtPlayer(UWObject pOItem)
		{
			mOInner.DropAtPlayer(pOItem);
		}

		public void DropAroundPlayer(UWObject pOItem)
		{
			mOInner.DropAroundPlayer(pOItem);
		}

		public bool DropAtCreature(UWObject pOItem, UWNpc pONpc)
		{
			return mOInner.DropAtCreature(pOItem, pONpc);
		}

		public bool DropObjectAt(UWObject pOObject, float pfWorldX, float pfWorldZ)
		{
			return mOInner.DropObjectAt(pOObject, pfWorldX, pfWorldZ);
		}

		public bool SpawnWardRune(int piTileX, int piTileY)
		{
			return mOInner.SpawnWardRune(piTileX, piTileY);
		}

		public bool DropBoulder(int piObjectId, int piTileX, int piTileY)
		{
			return mOInner.DropBoulder(piObjectId, piTileX, piTileY);
		}

		public bool DropThing(UWObject pOObject, int piTileX, int piTileY)
		{
			return mOInner.DropThing(pOObject, piTileX, piTileY);
		}

		public bool CanPlace(int piItemId, int piX8, int piY8, int piZ, bool pbFlier, int piRange)
		{
			return mOInner.CanPlace(piItemId, piX8, piY8, piZ, pbFlier, piRange);
		}

		public bool CanPlace(int piItemId, int piIndex, int piX8, int piY8, int piZ, bool pbFlier, int piRange)
		{
			return mOInner.CanPlace(piItemId, piIndex, piX8, piY8, piZ, pbFlier, piRange);
		}

		public bool LaunchSatellite(int piX8, int piY8, int piZ, int piHeading, int piSpeedByte, int piOwner)
		{
			return mOInner.LaunchSatellite(piX8, piY8, piZ, piHeading, piSpeedByte, piOwner);
		}

		public UWTargetSpellRules.Result ConfuseCreature(int piCreature)
		{
			return mOInner.ConfuseCreature(piCreature);
		}

		public UWTargetSpellRules.Result CastTargetSpellOnCreature(int piCreature, int piMinorClass)
		{
			return mOInner.CastTargetSpellOnCreature(piCreature, piMinorClass);
		}

		public bool SetCreatureGoal(int piCreature, int piGoal, int piGTarg, int piAttitude)
		{
			return mOInner.SetCreatureGoal(piCreature, piGoal, piGTarg, piAttitude);
		}

		public UWTargetSpellRules.Result HitCreatureGoal(int piCreature, int piGoal, int piGTarg, int piAttitude)
		{
			return mOInner.HitCreatureGoal(piCreature, piGoal, piGTarg, piAttitude);
		}

		public int CreatureHitPoints(int piCreature)
		{
			return mOInner.CreatureHitPoints(piCreature);
		}

		public void ShowEffectAtObject(int piObject, int piEffectObjectId, float pfSeconds, int piEighths = UWAreaSpellRules.SpellEffectEighths)
		{
			mOInner.ShowEffectAtObject(piObject, piEffectObjectId, pfSeconds, piEighths);
		}

		public void StrikeTile(UWTilePos pOTile, int piDiceCount, int piDiceRange, int piDamageType, int piAttacker)
		{
			mOInner.StrikeTile(pOTile, piDiceCount, piDiceRange, piDamageType, piAttacker);
		}

		public int CreatureTravelRange(UWCreatureRef pOCreature)
		{
			return mOInner.CreatureTravelRange(pOCreature);
		}

		public bool TryGetCreaturePath(UWCreatureRef pOCreature, UWTilePos pOTo, int piToHeight, List<UWTilePos> pOPath, List<int> pOHeights)
		{
			return mOInner.TryGetCreaturePath(pOCreature, pOTo, piToHeight, pOPath, pOHeights);
		}

		public bool PlaceCreature(UWCreatureRef pOCreature, UWTilePos pOTile, int piSubX, int piSubY, int piZPos, int piRange)
		{
			return mOInner.PlaceCreature(pOCreature, pOTile, piSubX, piSubY, piZPos, piRange);
		}

		public bool TeleportCreature(int piCreature, UWTilePos pOTile, int piSubX, int piSubY, int piZPos)
		{
			return mOInner.TeleportCreature(piCreature, pOTile, piSubX, piSubY, piZPos);
		}

		public bool KillCreature(int piCreature)
		{
			return mOInner.KillCreature(piCreature);
		}

		public IUWScheduleHost Schedules => mOInner.Schedules;

		public int RunRespawn(bool pbAnyDistance)
		{
			return mOInner.RunRespawn(pbAnyDistance);
		}

		public void LetTimePassForCreatures()
		{
			mOInner.LetTimePassForCreatures();
		}

		public int CollectGarbage(int piRange, int piLimit)
		{
			return mOInner.CollectGarbage(piRange, piLimit);
		}
	}

	/// <summary>
	/// WHO A CREATURE IS TO THE WORLD (cleanup plan 2, phase D2 step W13d, 2026-12-03, decision D17): its index in the
	/// level's mobile list. The rules that walk the squares' lists hold the creature's level object; this is the number
	/// they hand to IUWWorld's creature members for it.
	/// </summary>
	public static class UWWorldCreatures
	{
		/// <summary>The creature's index in the world's level (UWLevel.CreatureIndexOf); 0 without a world, a level or a
		/// place of the object in the mobile list - no creature to any member.</summary>
		public static int IndexOf(IUWWorld pOWorld, UWObject pOCreature)
		{
			UWLevel lOLevel = pOWorld != null ? pOWorld.Level : null;

			return lOLevel != null ? lOLevel.CreatureIndexOf(pOCreature) : 0;
		}
	}

	/// <summary>
	/// WHO AN OBJECT IS TO THE WORLD'S PRESENTATION (cleanup plan 2, phase D2 step W13e, 2026-12-03, decision D17): its
	/// index in the level's list. The rules hold the level object their walk found; these hand IUWWorld's three
	/// presentation members the number for it, and do the part that is the data's themselves.
	/// </summary>
	public static class UWWorldObjects
	{
		/// <summary>The object's index in the world's level (UWLevel.ObjectIndexOf); 0 without a world, a level or a
		/// place of the object in the list.</summary>
		public static int IndexOf(IUWWorld pOWorld, UWObject pOObject)
		{
			UWLevel lOLevel = pOWorld != null ? pOWorld.Level : null;

			return lOLevel != null ? lOLevel.ObjectIndexOf(pOObject) : 0;
		}

		/// <summary>The object's look built anew after its kind or a field that shows changed: its picture in the world
		/// by its index (IUWWorld.RedrawObject); a thing without a place in the list - carried, never of this level -
		/// by itself (RedrawCarriedObject).</summary>
		public static bool Redraw(IUWWorld pOWorld, UWObject pOObject)
		{
			if (pOWorld == null)
				return false;

			int liIndex = IndexOf(pOWorld, pOObject);

			return liIndex > 0 ? pOWorld.RedrawObject(liIndex) : pOWorld.RedrawCarriedObject(pOObject);
		}

		/// <summary>SET_INVIS: the object's invisible bit written, then its picture shown or hidden by its index.</summary>
		public static void SetHidden(IUWWorld pOWorld, UWObject pOObject, bool pbHidden)
		{
			if (pOObject == null)
				return;

			pOObject.IsHidden = pbHidden;

			if (pOWorld != null)
				pOWorld.SetObjectHidden(IndexOf(pOWorld, pOObject), pbHidden);
		}

		/// <summary>An effect picture on the object, by its index (IUWWorld.ShowEffectAtObject).</summary>
		public static void ShowEffectAt(IUWWorld pOWorld, UWObject pOObject, int piEffectObjectId, float pfSeconds,
			int piEighths = UWAreaSpellRules.SpellEffectEighths)
		{
			if (pOWorld != null && pOObject != null)
				pOWorld.ShowEffectAtObject(IndexOf(pOWorld, pOObject), piEffectObjectId, pfSeconds, piEighths);
		}
	}

	/// <summary>
	/// THE FOUR LEVEL CONVENTIONS of the hosts in one place (cleanup step 3.1, 2026-10-17). Each host
	/// answered the dungeon level its own way, and the rules behind it rely on that answer, so they
	/// stay as they were - only their arithmetic lives here now:
	///
	///   - the trap rules (UWTrapRules.LevelIndexOf; IUWTrapHost.CurrentLevelIndex until cleanup
	///     step 3.6): 0-based, 0 without a world (IndexOr 0);
	///   - IUWVitalsHost.DungeonLevelIndex: 0-based, -1 without a world (IndexOr -1);
	///   - IUWConversationHost.CurrentLevelNumber: 1-based, 1 without a world (NumberOr 1) - the
	///     conversations' dungeon_level;
	///   - the shrine's quest mantras (UWShrineRules; UWShrineRules.IHost.DungeonLevel until cleanup
	///     step 3.6): 1-based, 0 without a world (NumberOr 0) - as PLAYER.DAT 0x5C keeps it.
	///
	/// "Without a world" means no level object in the scene (a test, the main menu before a game).
	/// </summary>
	public static class UWWorldLevels
	{
		/// <summary>The 0-based level index, or piWithoutWorld.</summary>
		public static int IndexOr(IUWWorld pOWorld, int piWithoutWorld)
		{
			return pOWorld != null ? pOWorld.LevelIndex : piWithoutWorld;
		}

		/// <summary>The 1-based level number, or piWithoutWorld.</summary>
		public static int NumberOr(IUWWorld pOWorld, int piWithoutWorld)
		{
			return pOWorld != null ? pOWorld.LevelIndex + 1 : piWithoutWorld;
		}
	}
}
