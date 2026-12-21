using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE ONE PLACE WHERE THE OBJECT LISTS OF A LEVEL CHANGE DURING PLAY (cleanup step 2.12,
	/// 2026-10-12): an object put into a tile (Place), taken out (Remove), dropped from the data
	/// while its picture lives on (Forget), moved into another tile's list (Move), the whole
	/// level emptied (WipeAll). Until then the tile lists were changed in ten places - six in
	/// UWLevelLoader, three in UWTileQueries, one in UWInventory, whose pickup left the entity
	/// registry stale (cleanup plan section 4.4).
	///
	/// Each change raises an event, and the Unity side (UWWorldView) builds or destroys the
	/// picture: ObjectPlaced after an object joined a tile list, ObjectRemoved after it left
	/// the world, ObjectMoved after it changed tiles, LevelCleared after WipeAll. Forget raises
	/// nothing - a dying creature keeps its picture for the death animation.
	///
	/// THE SLOTS: the original's Obj_Alloc (OBJECTS.C) pops a record from the level's free list
	/// and garbage collects first when the list is empty (Obj_GarbageCollect, range 3, five
	/// mobile or ten static objects); Obj_Free pushes it back. Ours does not hand out static
	/// numbers while playing - the slots are counted (UWObjectLimitRules), and UWLevelWriter
	/// numbers new objects on saving. A creature takes its mobile slot at once
	/// (UWLevel.TryPlaceInFreeMobileSlot) and gives it back when it leaves the world for good
	/// (UWLevel.ReleaseMobileSlot), as the whoami lists need its number. An effect holds a
	/// static slot while it lives and never culls (TryTakeEffectSlot, decision 8); WipeAll
	/// empties the whole store as Map_ObjFix does.
	///
	/// THE ORDER WITHIN A SQUARE (cleanup 4.0 follow-up, 2026-10-18, decided by the user: as the
	/// original): where an object joins a tile's list is decided in one place, by how it arrives
	/// (Arrival, JoinsAtHead, fLink) - the original's Obj_Add puts it at the head, Obj_AddEnd at the
	/// tail. The order is data: LEV.ARK keeps it in the chains, the area spells walk it
	/// (UWAreaWalk), the class 7 spells take the first creature of it. Until then every arrival
	/// was appended, a creature walking into a square too.
	///
	/// One instance per level; UWLevelLoader builds it with the level and hands in the two
	/// things the rules cannot know: how many objects the player carries (they hold static
	/// slots of this level, see UWObjectLimitRules.MakeRoomForInventory) and the player's tile
	/// (the culling's centre).
	/// </summary>
	public sealed class UWWorldEdit
	{
		/// <summary>What Place did with an object.</summary>
		public enum PlaceResult
		{
			/// <summary>Not placed: no tile, a solid tile, or no slot even after culling.</summary>
			Refused,

			/// <summary>In the tile's list.</summary>
			Placed,

			/// <summary>Placed and at once taken by water or lava (UWTileQueries.TileSwallows).</summary>
			Swallowed
		}

		/// <summary>
		/// HOW AN OBJECT COMES INTO A TILE'S LIST, which decides where in it (JoinsAtHead). Read in
		/// UnderworldExhumed on 2026-10-18: every insertion into a square's list there is Obj_Add
		/// (the head) or Obj_AddEnd (the tail), OBJECTS.C; the level loader keeps the chains of
		/// LEV.ARK as they are, in both.
		/// </summary>
		public enum Arrival
		{
			/// <summary>A creature or a moving thing changes squares: set_phys_data (motion/OBJPHYS.C)
			/// takes it out of the old list and Obj_Adds it to the new one - and so do the far
			/// follower's jump to its target (goal 3, AI.C), up_crit's way home and
			/// wander_that_monster's step (CRITTIME.C). The head.</summary>
			Moved,

			/// <summary>A thrown or knocked-loose thing, or one that fell from where it was put
			/// (obj_deal's static_to_mob), comes to rest: mob_to_static
			/// (OBJPHYS.C) Obj_Adds the static record that replaces the mobile one - static_to_mob,
			/// up_mob's fallback and the flight itself had put it at the head before. The
			/// head.</summary>
			Landed,

			/// <summary>A new object made on the spot and Obj_Added there: creat_spell's food and
			/// monster (SPELLS.C), build_corpse's blood (PATHFIND.C), the silver tree (SKILLS.C), the
			/// emerald trap's Vas stone (WORLDEV.C), cast_trap_spell's trigger and trap (TRIGGER.C).
			/// The head.</summary>
			Created,

			/// <summary>put_at (motion/COLLIDE.C) when drop_around_place found no spot: the object
			/// is Obj_Added at the point itself. The head.</summary>
			PutAtPoint,

			/// <summary>drop_around_place's spot (COLLIDE.C, Obj_AddEnd) - put_at and near_mob_put_at
			/// for loot, corpses, spilled contents, barter, the create trap's copy, bones, rock
			/// pieces and worn-out junk - and the other Obj_AddEnds: ReturnObject (the player puts
			/// something down, MISSILE.C), place_object at a square (BABLHACK.C), the moongate
			/// (SKILLS.C). The tail.</summary>
			PutDown,

			/// <summary>An object becomes another where it lies: remove_object's debris (DAMAGE.C)
			/// and the burnt incense (UseUnique, USEITEMS.C) change only the id (SET_ITEM), so the
			/// record keeps its place in the chain. Ours takes the old one out and puts the new one
			/// at the index the old one held (Place's piInPlaceAt, from ListIndexOf).</summary>
			InPlace
		}

		/// <summary>Whether an arrival joins at the head of the list (Obj_Add); PutDown joins at
		/// the tail (Obj_AddEnd), InPlace where the replaced object lay.</summary>
		public static bool JoinsAtHead(Arrival peArrival)
		{
			return peArrival != Arrival.PutDown && peArrival != Arrival.InPlace;
		}

		/// <summary>THE ONE PLACE A TILE'S LIST GAINS AN OBJECT, where JoinsAtHead puts it.
		/// piInPlaceAt: InPlace's index, clamped to the list (none: the tail); any other arrival
		/// ignores it.</summary>
		private static void fLink(UWTile pOTile, UWObject pOObject, Arrival peArrival, int piInPlaceAt)
		{
			List<UWObject> lOList = pOTile.ObjectsInTile;

			if (peArrival == Arrival.InPlace)
				lOList.Insert(piInPlaceAt < 0 || piInPlaceAt > lOList.Count ? lOList.Count : piInPlaceAt, pOObject);
			else if (JoinsAtHead(peArrival))
				lOList.Insert(0, pOObject);
			else
				lOList.Add(pOObject);
		}

		/// <summary>Where in its tile's list an object lies now, -1 when in none - for an InPlace
		/// arrival, taken before the old object goes.</summary>
		public int ListIndexOf(UWObject pOObject)
		{
			UWTile lOTile = Queries != null ? Queries.FindTileHolding(pOObject) : null;

			return lOTile != null ? lOTile.ObjectsInTile.IndexOf(pOObject) : -1;
		}

		public UWWorldEdit(UWTileQueries pOQueries)
		{
			Queries = pOQueries;
		}

		public UWTileQueries Queries { get; }

		public UWLevel Level => Queries != null ? Queries.Level : null;

		/// <summary>How many objects the player carries, with the contents of containers - they
		/// count against the level's static slots. Null counts none.</summary>
		public Func<int> CarriedObjectCount { get; set; }

		/// <summary>What the player carries, the roots only (equipment, backpack, the thing at the pointer) - for the
		/// question which static slots are held (slots at creation). Null: nothing is carried.</summary>
		public Func<IEnumerable<UWObject>> CarriedRoots { get; set; }

		/// <summary>The player's tile, the centre the culling keeps its distance from. Null
		/// stands far off the map, so every tile qualifies.</summary>
		public Func<UWTilePos> PlayerTile { get; set; }

		/// <summary>Where the notes on a full level go (the loader's log); null drops them.</summary>
		public Action<string> Log { get; set; }

		/// <summary>An object put down on a water tile that can take it (obj_deal's water, before the water decides):
		/// the second game's splash and do_filanium hang here (UWLevelLoader.fPutInWater). Null does nothing.</summary>
		public Action<UWObject, int, int> PutInWater { get; set; }

		/// <summary>An object joined the list of tile (x, y) - in the list already, its record
		/// placed.</summary>
		public event Action<UWObject, int, int> ObjectPlaced;

		/// <summary>The session world's bodies (phase G step G-a1, 2026-12-17): a thing placed gets its body by the data
		/// here (UWBodies.Renew), before the views hear of it (ObjectPlaced) - the spawner made it with the picture until
		/// then. Null: no bodies kept (a tool, a check without a session).</summary>
		public UWBodies Bodies { get; set; }

		/// <summary>The session world's creatures (phase G step G-f1a, 2026-12-18): a creature placed joins the world by the
		/// data here (UWLevelActors.Arrive), and leaves when it is removed or everything is wiped - its picture made and joined
		/// it until then. Null: no creatures kept (a tool, a check without a session).</summary>
		public UWLevelActors Actors { get; set; }

		/// <summary>The session world's doors (phase G step G-f1c): a door placed gets its actor by the data here
		/// (UWDoorActors.Arrive) - its picture made it until then. Null: no doors kept.</summary>
		public UWDoorActors Doors { get; set; }

		/// <summary>A thing just placed, before ObjectPlaced: its body, a creature's actor, a door's actor - by the data.</summary>
		private void fArrive(UWObject pOObject)
		{
			fGiveBody(pOObject);

			if (Actors != null)
				Actors.Arrive(pOObject);

			if (Doors != null)
				Doors.Arrive(pOObject, Level);
		}

		/// <summary>The body of a thing just placed, before ObjectPlaced.</summary>
		private void fGiveBody(UWObject pOObject)
		{
			if (Bodies != null)
				Bodies.Renew(pOObject, Queries != null && Queries.Data != null ? Queries.Data.CommonObjectProperties : null, Level);
		}

		/// <summary>An object left the world for good (or was asked to - the view may hold a
		/// picture of something the lists no longer had).</summary>
		public event Action<UWObject> ObjectRemoved;

		/// <summary>An object moved from the list of tile (x, y) to that of tile (x, y).</summary>
		public event Action<UWObject, int, int, int, int> ObjectMoved;

		/// <summary>WipeAll emptied every tile list.</summary>
		public event Action LevelCleared;

		/// <summary>Where the culling centres when nobody tells (UWLevelLoader's fallback before
		/// 2026-10-12): far off the map.</summary>
		private static readonly UWTilePos NoPlayerTile = new UWTilePos(-100, -100);

		// ------------------------------------------------- Slots

		/// <summary>
		/// GetFreeObject for an object about to join the level (UWObjectLimitRules): an object
		/// already in a tile list keeps its slot; otherwise, if its kind has no free slot, far
		/// objects are culled - range 3, five at most for a creature, ten for anything else - and
		/// the object is refused when that freed nothing. Culling frees the slots of whatever it
		/// takes, so three creatures culled for a static slot leave the static list empty and the
		/// object is refused all the same - as in the original (Obj_Alloc, OBJECTS.C).
		/// </summary>
		public bool ReserveSlot(UWObject pOObject)
		{
			if (pOObject == null || Level == null || Queries.FindTileHolding(pOObject) != null)
				return true;

			bool lbMobile = UWObjectLimitRules.NeedsMobileSlot(pOObject);

			if (UWObjectLimitRules.HasFreeSlot(Level, lbMobile, fHeldStaticSlots()))
				return true;

			UWTilePos lOPlayer = fPlayerTile();

			int liCulled = UWObjectLimitRules.Cull(Level, lOPlayer.X, lOPlayer.Y, UWObjectLimitRules.CullRange,
				lbMobile ? UWObjectLimitRules.MobileCullLimit : UWObjectLimitRules.StaticCullLimit,
				fCullsForSpace, fRemoveCulled);

			bool lbFree = UWObjectLimitRules.HasFreeSlot(Level, lbMobile, fHeldStaticSlots());

			Log?.Invoke(string.Format("Level {0} full ({1} slots): culled {2}, {3}", Level.LevelNumber,
				lbMobile ? "mobile" : "static", liCulled, lbFree ? "slot free" : "object " + pOObject.ID + " refused"));

			return lbFree;
		}

		/// <summary>
		/// The inventory arrives in the level (UWObjectLimitRules.MakeRoomForInventory): if level
		/// and inventory together exceed the static slots, far objects are culled in steps of ten
		/// until they fit. Returns how many objects went.
		/// </summary>
		public int MakeRoomForInventory(int piCarriedObjects, int piPlayerTileX, int piPlayerTileY)
		{
			if (Level == null || piCarriedObjects <= 0)
				return 0;

			return UWObjectLimitRules.MakeRoomForInventory(Level, piPlayerTileX, piPlayerTileY, piCarriedObjects,
				fCullsForSpace, fRemoveCulled);
		}

		/// <summary>The static slots held outside the tile lists: the carried objects and the
		/// effects running.</summary>
		private int fHeldStaticSlots()
		{
			return (CarriedObjectCount != null ? CarriedObjectCount() : 0) + mOEffectSlots.Count;
		}

		// ------------------------------------------------- Numbers

		/// <summary>Who holds what, taken once for a placement: the things lying in the level, the things carried, and
		/// the carried things by the numbers they hold.</summary>
		private sealed class Census
		{
			public HashSet<UWObject> Lying;
			public HashSet<UWObject> Carried;

			/// <summary>Who holds a slot as its carried number (UWObject.SlotIndex).</summary>
			public Dictionary<int, UWObject> CarriedNumbers;
		}

		private Census fCensus()
		{
			Census lOCensus = new Census
			{
				Lying = UWObjectLimitRules.LyingObjects(Level),
				Carried = UWObjectLimitRules.WithContents(CarriedRoots != null ? CarriedRoots() : null),
				CarriedNumbers = new Dictionary<int, UWObject>()
			};

			foreach (UWObject lOCarried in lOCensus.Carried)
			{
				if (lOCarried.SlotIndex > 0 && !lOCensus.CarriedNumbers.ContainsKey(lOCarried.SlotIndex))
					lOCensus.CarriedNumbers[lOCarried.SlotIndex] = lOCarried;
			}

			// A thing handed over without a placement - to a creature, in a conversation - still has its carried number,
			// and the writer keeps it (UWLevelWriter: Shak's repair).
			foreach (UWObject lOLying in lOCensus.Lying)
			{
				if (lOLying.SlotIndex > 0 && !lOCensus.CarriedNumbers.ContainsKey(lOLying.SlotIndex))
					lOCensus.CarriedNumbers[lOLying.SlotIndex] = lOLying;
			}

			return lOCensus;
		}

		/// <summary>
		/// Whether something alive holds a static slot: a running effect, a carried thing by its carried number, or the
		/// object the level's list names there - if that lies in the level or is carried without a number of its own,
		/// and this is its place in the list (its first; a later one is an old record). pOExcept: the object asking,
		/// which does not stand in its own way.
		/// </summary>
		private bool fHolds(Census pOCensus, int piIndex, UWObject pOExcept)
		{
			foreach (KeyValuePair<int, int> lOEffect in mOEffectSlots)
			{
				if (lOEffect.Value == piIndex)
					return true;
			}

			UWObject lOCarried;

			if (pOCensus.CarriedNumbers.TryGetValue(piIndex, out lOCarried) && lOCarried != pOExcept)
				return true;

			List<UWObject> lOMaster = Level.Masterlist;
			UWObject lOThere = piIndex < lOMaster.Count ? lOMaster[piIndex] : null;

			if (lOThere == null || lOThere == pOExcept)
				return false;

			if (!pOCensus.Lying.Contains(lOThere) && !(pOCensus.Carried.Contains(lOThere) && lOThere.SlotIndex == 0))
				return false;

			return lOMaster.IndexOf(lOThere) == piIndex;
		}

		/// <summary>
		/// THE SLOTS OF WHAT LEFT THE TILES' LISTS (UWLevel.LeftStaticSlots), settled in the order the things left: a
		/// thing the player carries now KEEPS its number, as the original's does, whose inventory lies in the level's
		/// own slots - it becomes its carried number (UWObject.SlotIndex); a number nothing holds goes back onto the
		/// top of the free list, as Obj_Free puts it there the moment the object is destroyed (UnderworldExhumed
		/// obj/OBJECTS.C). Run before a number is taken and before the level is left; UWLevelWriter settles the file's
		/// list by itself.
		/// </summary>
		public void SettleLeftSlots()
		{
			if (Level != null && Level.Masterlist != null && Level.LeftStaticSlots.Count > 0)
				fSettle(fCensus());
		}

		private void fSettle(Census pOCensus)
		{
			List<UWObject> lOMaster = Level.Masterlist;

			foreach (int liIndex in new List<int>(Level.LeftStaticSlots))
			{
				UWObject lOThere = liIndex < lOMaster.Count ? lOMaster[liIndex] : null;

				if (lOThere != null && lOThere.SlotIndex == 0 && pOCensus.Carried.Contains(lOThere)
					&& lOMaster.IndexOf(lOThere) == liIndex && !pOCensus.CarriedNumbers.ContainsKey(liIndex))
				{
					lOThere.SlotIndex = liIndex;
					pOCensus.CarriedNumbers[liIndex] = lOThere;

					continue;
				}

				if (!fHolds(pOCensus, liIndex, null))
					Level.ReturnStaticSlot(liIndex);
			}

			Level.ClearLeftStaticSlots();
		}

		/// <summary>
		/// OBJ_ALLOC(0): the top of the level's static free list, after what left was settled. A number something
		/// still holds was stale on the list and is passed over. A list run empty although the count found room
		/// (ReserveSlot) lost slots to things used up where nobody told the level - in the inventory, in a creature's
		/// belongings: every static slot nothing holds goes back then, the lowest first, and the top is taken. 0 when
		/// even that gave none (the writer finds the thing a number on saving).
		/// </summary>
		private int fTakeStaticSlot(ref Census pOCensus)
		{
			if (pOCensus == null)
				pOCensus = fCensus();

			if (Level.LeftStaticSlots.Count > 0)
				fSettle(pOCensus);

			for (int liPass = 0; liPass < 2; liPass++)
			{
				for (int liIndex = Level.TakeStaticSlot(); liIndex > 0; liIndex = Level.TakeStaticSlot())
				{
					if (!fHolds(pOCensus, liIndex, null))
						return liIndex;
				}

				if (liPass > 0)
					break;

				for (int liIndex = UWLevArkLayout.MobileCount; liIndex < UWLevArkLayout.ObjectCount; liIndex++)
				{
					if (!fHolds(pOCensus, liIndex, null))
						Level.ReturnStaticSlot(liIndex);
				}
			}

			return 0;
		}

		/// <summary>
		/// A THING HAS ITS NUMBER FROM THE MOMENT IT JOINS THE LEVEL (2026-12-03, cleanup plan 2 phase D2 step W13c,
		/// decision D15), as the original's has, where every object is a record of the level's list from Obj_Alloc on
		/// (UnderworldExhumed obj/OBJECTS.C, CreateObj in map/MAPADDR.C). Until then only a creature and a spell-laid
		/// trap took theirs at once; every other new thing was counted while playing and numbered by UWLevelWriter on
		/// saving, in the order of the tiles. The object, then what is in it:
		///   - a thing the player carried brings its carried number along (UWCarriedSlots: the inventory lies in the
		///     level's static slots), and an old place of its own in the list is given up;
		///   - a thing that has a place in the list keeps it - one picked up here and put down again;
		///   - a new thing takes the top of the static free list (fTakeStaticSlot).
		/// The level's list names it there from now on, and the writer keeps the number.
		/// </summary>
		private void fGiveNumbers(UWObject pOObject, ref Census pOCensus, int piDepth)
		{
			if (pOObject == null || piDepth > UWObjectLimitRules.MaxDepth)
				return;

			if (!(pOObject is UWNpc))
				fGiveNumber(pOObject, ref pOCensus);

			if (pOObject.Contents == null)
				return;

			foreach (UWObject lOInside in pOObject.Contents)
				fGiveNumbers(lOInside, ref pOCensus, piDepth + 1);
		}

		private void fGiveNumber(UWObject pOObject, ref Census pOCensus)
		{
			List<UWObject> lOMaster = Level.Masterlist;
			int liHas = lOMaster.IndexOf(pOObject);
			int liCarried = pOObject.SlotIndex;

			pOObject.SlotIndex = 0;

			if (UWLevArkLayout.IsStaticSlot(liCarried) && liCarried != liHas)
			{
				if (pOCensus == null)
					pOCensus = fCensus();

				if (!fHolds(pOCensus, liCarried, pOObject))
				{
					// The place it had before it was carried to another level and back is given up (a mobile one is
					// its flight's to end, UWMobileWorld.EndFlight).
					if (UWLevArkLayout.IsStaticSlot(liHas))
					{
						lOMaster[liHas] = null;
						Level.NoteStaticSlotLeft(liHas);
					}

					while (lOMaster.Count <= liCarried)
						lOMaster.Add(null);

					lOMaster[liCarried] = pOObject;
					Level.ClaimStaticSlot(liCarried);
					pOCensus.CarriedNumbers.Remove(liCarried);

					return;
				}
			}

			// A place among the mobile slots is the writer's business, as it was.
			if (liHas >= 0 && !UWLevArkLayout.IsStaticSlot(liHas))
				return;

			if (pOCensus == null)
				pOCensus = fCensus();

			if (liHas >= 0)
			{
				if (!fHolds(pOCensus, liHas, pOObject))
				{
					Level.ClaimStaticSlot(liHas);

					return;
				}

				// Its old place went to something else meanwhile: a new one.
				lOMaster[liHas] = null;
			}

			int liIndex = fTakeStaticSlot(ref pOCensus);

			if (liIndex <= 0)
				return;

			while (lOMaster.Count <= liIndex)
				lOMaster.Add(null);

			lOMaster[liIndex] = pOObject;
		}

		/// <summary>A thing leaves the tiles' lists: its static slot, and those of what is in it, are noted in the
		/// order they leave (UWLevel.LeftStaticSlots) - whether it was destroyed or picked up shows when they are
		/// settled.</summary>
		private static void fNoteLeft(UWLevel pOLevel, UWObject pOObject, bool pbWithContents, int piDepth)
		{
			if (pOLevel == null || pOLevel.Masterlist == null || pOObject == null || piDepth > UWObjectLimitRules.MaxDepth)
				return;

			if (!(pOObject is UWNpc))
				pOLevel.NoteStaticSlotLeft(pOLevel.Masterlist.IndexOf(pOObject));

			if (!pbWithContents || pOObject.Contents == null)
				return;

			foreach (UWObject lOInside in pOObject.Contents)
				fNoteLeft(pOLevel, lOInside, true, piDepth + 1);
		}

		// ------------------------------------------------- Effects

		/// <summary>The slots the running effects hold, in the order they were taken: the token the
		/// picture keeps, and the static slot popped for it (0 when the in-memory free list had
		/// none to give - the count above is what decides).</summary>
		private readonly List<KeyValuePair<int, int>> mOEffectSlots = new List<KeyValuePair<int, int>>();

		private int miLastEffectToken;

		/// <summary>How many effects hold a slot now.</summary>
		public int EffectSlotsHeld => mOEffectSlots.Count;

		/// <summary>
		/// AN EFFECT TAKES A STATIC SLOT WHILE IT LIVES - decision 8 of the cleanup plan
		/// (2026-10-12): the original's put_effect (EFFECT.C) makes the blood, dust, sparks and
		/// spell pictures with CreateObj(cls + FIRST_ANIMOBJ, 0), a static record from the free
		/// list (MAPADDR.C), and makes no effect when it gets none; toast_animobj frees it when
		/// its frames run out. Ours takes the top of the level's static free list for it and
		/// counts it against the static slots (fHeldStaticSlots), and gives both back in
		/// ReleaseEffectSlot. Per the decision an effect never culls (Obj_Alloc would garbage
		/// collect first; ours shows nothing instead) and is never a candidate for the culling:
		/// it lies in no tile list, the animation list does not hold it, and so no save ever
		/// reaches it. False, and no token, when the level has no static slot free.
		///
		/// Until 2026-10-12 an effect went the way of a dropped item: the slot reservation with
		/// its culling (a blood splat in a full level could cull far objects), the tile list for
		/// the spawn, and the liquid's roll - over water or lava the splat was swallowed at once.
		/// put_effect has no such test; it appends the effect to the tile at the given height.
		/// </summary>
		public bool TryTakeEffectSlot(out int piToken)
		{
			piToken = 0;

			if (Level == null || !UWObjectLimitRules.HasFreeSlot(Level, false, fHeldStaticSlots()))
				return false;

			piToken = ++miLastEffectToken;
			mOEffectSlots.Add(new KeyValuePair<int, int>(piToken, Level.TakeStaticSlot()));

			return true;
		}

		/// <summary>Whether this effect's slot is still held (not given back, not wiped with the level): a slot taken at the
		/// blow for a picture that comes later (G-d3).</summary>
		public bool HoldsEffectSlot(int piToken)
		{
			return mOEffectSlots.FindIndex(pOEntry => pOEntry.Key == piToken) >= 0;
		}

		/// <summary>The effect ended (its picture is gone): its slot goes back onto the top of the
		/// static free list, as Obj_Free does. A token given back already is ignored.</summary>
		public void ReleaseEffectSlot(int piToken)
		{
			int liAt = mOEffectSlots.FindIndex(pOEntry => pOEntry.Key == piToken);

			if (liAt < 0)
				return;

			int liSlot = mOEffectSlots[liAt].Value;

			mOEffectSlots.RemoveAt(liAt);

			if (liSlot > 0 && Level != null)
				Level.ReturnStaticSlot(liSlot);
		}

		/// <summary>Every running effect's slot back, the last taken first, so the free list is
		/// what it was before them - when the level is left (UWLevelChangeRules) or torn down.</summary>
		public void ReleaseAllEffectSlots()
		{
			for (int liAt = mOEffectSlots.Count - 1; liAt >= 0; liAt--)
				ReleaseEffectSlot(mOEffectSlots[liAt].Key);
		}

		private UWTilePos fPlayerTile()
		{
			return PlayerTile != null ? PlayerTile() : NoPlayerTile;
		}

		/// <summary>
		/// Obj_GarbageCollect (UnderworldExhumed OBJECTS.C) with its own range and count: tiles
		/// more than 10 - range from the player (taxicab), row by row, each object through the
		/// culling test with that range, until piLimit went. The night calls it with range 1 and
		/// 20 (player_sleep, SKILLS.C; UWSleepRules), the slot reservation above with range 3.
		/// Returns how many objects went; their pictures go with them (ObjectRemoved).
		/// </summary>
		public int CollectGarbage(int piRange, int piLimit)
		{
			if (Level == null)
				return 0;

			UWTilePos lOPlayer = fPlayerTile();

			return UWObjectLimitRules.Cull(Level, lOPlayer.X, lOPlayer.Y, piRange, piLimit,
				pOCandidate => UWObjectLimitRules.Culls(pOCandidate, piRange,
					Queries.Data != null ? Queries.Data.CommonObjectProperties : null, Level.Masterlist),
				fRemoveCulled);
		}

		/// <summary>The culling test with the range GetFreeObject uses.</summary>
		private bool fCullsForSpace(UWObject pOCandidate)
		{
			return UWObjectLimitRules.Culls(pOCandidate, UWObjectLimitRules.CullRange,
				Queries.Data != null ? Queries.Data.CommonObjectProperties : null, Level.Masterlist);
		}

		private void fRemoveCulled(UWObject pOCulled, int piTileX, int piTileY)
		{
			pOCulled.TileX = piTileX;
			pOCulled.TileY = piTileY;
			Remove(pOCulled);
		}

		// ------------------------------------------------- Place, Remove, Forget, Move

		/// <summary>
		/// Puts an object into the list of tile (x, y) at the given fine position and height: a
		/// slot first (ReserveSlot, culling if the level is full), a creature's mobile slot, the
		/// record's place, the tile list (where peArrival puts it, fLink; every placement was
		/// appended until 2026-10-18), the animation list for an animated object, then
		/// ObjectPlaced. The record is left untouched when the object is refused.
		///
		/// In water and lava only what actually sinks is lost - see
		/// UWCommonObjectProperties.Entry.SinksInLiquid. The roll comes before the object joins
		/// the list, the entry is still added first and removed afterwards, so the picture is
		/// built against the same tile list as usual. pbCanSink false: a flying projectile does
		/// not sink, even if it starts above lava - it does not lie there, it only flies over it
		/// (without the exception the tile swallowed the fire elemental's fireball the moment it
		/// was thrown, per user, 2026-09-10); nothing sinks that lies above the floor - on a
		/// bridge over the water it stays dry. LAVA SPARES quality class 3 and fire-resistant
		/// objects before it culls (keys, incense, strong thread - Tybal died on lava in his lair
		/// and took them with him, per user 2026-09-24); see UWLiquidCulling.SparedByLava. A
		/// THROWN object lands on the motion core instead (UWMotionHost, UWLiquidCulling) -
		/// the talisman in the volcano's lava and the splash of a landing are decided there.
		///
		/// NO SPLASH HERE: the splash belongs to what FALLS into the water, not to what is put
		/// down there (user's measurement of 2026-09-20: a drowning gave exactly ONE splash, the
		/// creature's own, although what it left behind went into the water as well) - that is the first
		/// game; the second one's obj_deal splashes, which PutInWater's handler shows (UWLevelLoader.fPutInWater).
		/// </summary>
		/// <summary>A creature's current tile into its record (word 0x16, UWCritterRecord.TileX and TileY); one without its
		/// bytes yet keeps it in NPCXHome and NPCYHome, which the record seeds them from.</summary>
		public static void SetCreatureTile(UWNpc pONpc, int piTileX, int piTileY)
		{
			if (pONpc == null)
				return;

			if (pONpc.RawNpcBytes == null)
			{
				pONpc.NPCXHome = (byte)(piTileX & UWNpcRecordCodec.HomeMask);
				pONpc.NPCYHome = (byte)(piTileY & UWNpcRecordCodec.HomeMask);

				return;
			}

			UWCritterRecord lORecord = new UWCritterRecord(pONpc);

			lORecord.TileX = piTileX;
			lORecord.TileY = piTileY;
		}

		public PlaceResult Place(UWObject pOObject, int piTileX, int piTileY, int piXPos, int piYPos, int piZPos,
			bool pbCanSink, Arrival peArrival, int piInPlaceAt = -1)
		{
			UWTile lOTile = Level != null ? Level.GetTile(piTileX, piTileY) : null;

			if (pOObject == null || lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid)
				return PlaceResult.Refused;

			// A SLOT FOR IT, as GetFreeObject hands one out - culling far objects when the level is
			// full, and refusing the object when even that frees nothing (UWObjectLimitRules).
			if (!ReserveSlot(pOObject))
				return PlaceResult.Refused;

			// A creature made at runtime (a trap's copy, a summoning) takes its index now, as the
			// original's GetFreeObject hands it out - see UWLevel.TryPlaceInFreeMobileSlot.
			if (pOObject is UWNpc && Level.Masterlist != null && Level.Masterlist.IndexOf(pOObject) < 0)
				Level.TryPlaceInFreeMobileSlot(pOObject, out int _);

			// Every other thing takes its number now too, and what is in it (fGiveNumbers).
			if (Level.Masterlist != null)
			{
				Census lOCensus = null;

				fGiveNumbers(pOObject, ref lOCensus, 0);
			}

			pOObject.TileX = piTileX;
			pOObject.TileY = piTileY;
			pOObject.XPos = (ushort)piXPos;
			pOObject.YPos = (ushort)piYPos;
			pOObject.ZPos = piZPos;

			// drop_around_place GIVES A MOBILE OBJECT ITS TILE (SET_HOMEX, SET_HOMEY: UnderworldExhumed motion/COLLIDE.C), word
			// 0x16 of the record, which the motion and our body take as where it stands. Until 2026-12-02 ours kept the copied
			// word: a creation trap's copy stood and counted on its template's tile, not where put_at put it (found by the smoke
			// run's step 'create', cleanup plan 2 phase D step W6). put_at's point itself (PutAtPoint, no spot fitted) leaves
			// the word as it was, as the original does.
			if (peArrival == Arrival.PutDown && pOObject is UWNpc lOCreature)
				SetCreatureTile(lOCreature, piTileX, piTileY);

			// A CREATURE NEVER SINKS ON PLACEMENT: drop_around_place (COLLIDE.C) settles only a static
			// object through obj_deal, where water and lava take it; a mobile one just gets its home
			// tile, and creat_spell adds a summoned one directly. A land creature in the water is the
			// motion's business (drowning). Until 2026-10-12 ours rolled the liquid culling for a
			// creature too - a trap's copy over water could vanish and kept its mobile slot.
			// obj_deal's water: do_filanium before the water decides (the second game's djinn quest, UWDjinnUw2).
			if (pbCanSink && !(pOObject is UWNpc) && PutInWater != null && Queries.IsWaterTile(lOTile))
				PutInWater(pOObject, piTileX, piTileY);

			bool lbSinks = pbCanSink && !(pOObject is UWNpc) && Queries.TileSwallows(lOTile, pOObject);

			fLink(lOTile, pOObject, peArrival, piInPlaceAt);

			// An animated object placed in a tile goes onto the level's animation list, as
			// add_animobj does in the original (UWAnimationOverlay).
			if (UWObjectIds.IsAnimated(pOObject.ID))
				Level.Animations.Add(pOObject, UWAnimationOverlay.Forever, piTileX, piTileY);

			fArrive(pOObject);
			ObjectPlaced?.Invoke(pOObject, piTileX, piTileY);

			if (!lbSinks)
				return PlaceResult.Placed;

			// Out of the lists again; its picture goes with ObjectRemoved (never a creature, see
			// above).
			lOTile.ObjectsInTile.Remove(pOObject);
			Level.Animations.Remove(pOObject);
			ObjectRemoved?.Invoke(pOObject);
			fNoteLeft(Level, pOObject, true, 0);

			return PlaceResult.Swallowed;
		}

		/// <summary>
		/// OBJ_ALLOC(0) WITH ITS NUMBER, for a static record another record must name at once: the
		/// trap a spell-laid trigger links to (cast_trap_spell, TRIGGER.C, 2026-10-12). The slot is
		/// reserved as for any placed object (ReserveSlot, culling a full level); the number is the
		/// top of the level's static free list, and the object takes that place in the Masterlist,
		/// where UWLevelWriter keeps it and the trap chain finds it (UWObjectMechanics.
		/// GetLinkedObject). The number comes as every placed thing's does (fTakeStaticSlot, since
		/// 2026-12-03). 0 when no number was free.
		/// </summary>
		public int TakeStaticNumber(UWObject pOObject)
		{
			if (pOObject == null || Level == null || Level.Masterlist == null || !ReserveSlot(pOObject))
				return 0;

			List<UWObject> lOMaster = Level.Masterlist;
			Census lOCensus = null;
			int liTaken = fTakeStaticSlot(ref lOCensus);

			if (liTaken <= 0)
				return 0;

			while (lOMaster.Count <= liTaken)
				lOMaster.Add(null);

			lOMaster[liTaken] = pOObject;

			return liTaken;
		}

		/// <summary>Obj_Free for a number from TakeStaticNumber whose object never joined a list.</summary>
		public void ReturnStaticNumber(int piIndex)
		{
			if (Level != null && piIndex > 0)
				Level.ReturnStaticSlot(piIndex);
		}

		/// <summary>
		/// OBJ_ADD: the object at the HEAD of the tile's list (Arrival.Created), its record's place
		/// left as it is - for a trap or a trigger a spell lays (cast_trap_spell). Any tile, a solid one too: the original makes no tile test there. No
		/// slot test (TakeStaticNumber did it), no sinking, no animation list. Raises ObjectPlaced.
		/// </summary>
		public bool AddAtHead(UWObject pOObject, int piTileX, int piTileY)
		{
			UWTile lOTile = Level != null ? Level.GetTile(piTileX, piTileY) : null;

			if (pOObject == null || lOTile == null || lOTile.ObjectsInTile == null)
				return false;

			pOObject.TileX = piTileX;
			pOObject.TileY = piTileY;

			// One that TakeStaticNumber did not number (the trigger above the trap) takes its number here.
			if (Level.Masterlist != null)
			{
				Census lOCensus = null;

				fGiveNumbers(pOObject, ref lOCensus, 0);
			}

			fLink(lOTile, pOObject, Arrival.Created, -1);

			fArrive(pOObject);
			ObjectPlaced?.Invoke(pOObject, piTileX, piTileY);

			return true;
		}

		/// <summary>
		/// Removes an object from the world for good - from the list of the tile its record
		/// names, from the animation list, and (ObjectRemoved) its picture: a pickup, the
		/// a_delete object trap, the culling. A creature gone for good gives its slot back
		/// (UWLevel.ReleaseMobileSlot). An item that leaves the world here may live on elsewhere -
		/// in the inventory, in an NPC's after a conversation - so its static slot is only noted
		/// (fNoteLeft) and goes back once nothing holds it (SettleLeftSlots, since 2026-12-03).
		///
		/// WHAT THE TILE LIST HELD DECIDES (cleanup plan 2, phase G step G-f3c-1, decision D150 (a)): until then the caller
		/// could add that the picture still held the object although its tile list did not, and it counted as removed.
		/// False for an object off the map.
		/// </summary>
		public bool Remove(UWObject pOObject)
		{
			if (pOObject == null || Level == null || Level.TileData == null
				|| !new UWTilePos(pOObject.TileX, pOObject.TileY).IsOnMap)
				return false;

			UWTile lOTile = Level.GetTile(pOObject.TileX, pOObject.TileY);

			bool lbRemoved = lOTile != null && lOTile.ObjectsInTile.Remove(pOObject);

			fNoteWanderer(pOObject, "removed");

			Level.Animations.Remove(pOObject);

			// A creature removed leaves the world with its object (phase G step G-f1a; with its picture until then).
			if (Actors != null)
				Actors.LeaveObject(pOObject);

			ObjectRemoved?.Invoke(pOObject);

			if (lbRemoved && pOObject is UWNpc)
				Level.ReleaseMobileSlot(pOObject);

			// A thing's static slot waits until it shows whether the thing lives on (UWLevel.LeftStaticSlots).
			if (lbRemoved)
				fNoteLeft(Level, pOObject, true, 0);

			return lbRemoved;
		}

		/// <summary>
		/// DIAGNOSIS (per user 2026-11-28: the giant rat of level 1 made at night at 3/17 was gone from the data within
		/// seconds, while the bat made the same night stayed): a wandering creature leaving the level writes a trap log line
		/// with the methods that took it away.
		/// </summary>
		private void fNoteWanderer(UWObject pOObject, string psHow)
		{
			if (!(pOObject is UWNpc lONpc) || !lONpc.NPCSpawned)
				return;

			// The callers from the stack trace's text, not its frames' methods (phase H, 2026-12-21: StackFrame.GetMethod is
			// reflection, the one trim warning of the core under NativeAOT); "   at Ns.Type.Method(...)" gives "Type.Method".
			System.Text.StringBuilder lOCallers = new System.Text.StringBuilder();
			string[] lsFrames = new System.Diagnostics.StackTrace(2, false).ToString().Split('\n');
			int liNamed = 0;

			for (int liAt = 0; liAt < lsFrames.Length && liNamed < 5; liAt++)
			{
				string lsFrame = lsFrames[liAt].Trim();

				if (lsFrame.StartsWith("at ", StringComparison.Ordinal))
					lsFrame = lsFrame.Substring(3);

				int liParen = lsFrame.IndexOf('(');

				if (liParen > 0)
					lsFrame = lsFrame.Substring(0, liParen);

				int liLastDot = lsFrame.LastIndexOf('.');
				int liTypeDot = liLastDot > 0 ? lsFrame.LastIndexOf('.', liLastDot - 1) : -1;

				if (liTypeDot >= 0)
					lsFrame = lsFrame.Substring(liTypeDot + 1);

				if (lsFrame.Length == 0)
					continue;

				if (lOCallers.Length > 0)
					lOCallers.Append(" < ");

				lOCallers.Append(lsFrame);
				liNamed++;
			}

			UWTrapLog.Note(string.Format("{0}: wanderer id 0x{1:X}, object {2}, hp {3}, on {4}/{5}, by {6}", psHow, lONpc.ID,
				Level != null && Level.Masterlist != null ? Level.Masterlist.IndexOf(lONpc) : -1, lONpc.HitPoints, lONpc.TileX, lONpc.TileY,
				lOCallers));
		}

		/// <summary>
		/// Removes an object from its tile's list WITHOUT touching the picture - for a creature
		/// that dies: its death animation is still running, but in the data it is already gone.
		/// Otherwise it would be back on re-entering the level and in the save game. A dead
		/// creature gives its slot back (UWLevel.ReleaseMobileSlot, AddToFreeObjectsList).
		/// </summary>
		public bool Forget(UWObject pOObject)
		{
			bool lbForgotten = Unlink(Queries, pOObject);

			if (lbForgotten)
				fNoteWanderer(pOObject, "died");

			if (lbForgotten && pOObject is UWNpc && Level != null)
				Level.ReleaseMobileSlot(pOObject);

			return lbForgotten;
		}

		/// <summary>
		/// Moves an object into the list of another tile - a creature that walked on, at the HEAD
		/// of the new list (Arrival.Moved: set_phys_data's Obj_Add; appended until 2026-10-18).
		/// If it stays on its tile, the order stays as well. Whatever is in no list is not
		/// re-inserted. The picture moves by itself (the creature's own motion); ObjectMoved
		/// tells who wants to know.
		/// </summary>
		public void Move(UWObject pOObject, int piTileX, int piTileY)
		{
			UWTile lOFrom;

			if (fRelink(Queries, pOObject, piTileX, piTileY, out lOFrom) && (lOFrom.X != piTileX || lOFrom.Z != piTileY))
				ObjectMoved?.Invoke(pOObject, lOFrom.X, lOFrom.Z, piTileX, piTileY);
		}

		/// <summary>The data half of Forget, for the callers that work on UWTileQueries alone
		/// (UWLevelExit, UWWorldCapture): out of the list of whichever tile holds it.</summary>
		public static bool Unlink(UWTileQueries pOQueries, UWObject pOObject)
		{
			UWTile lOTile = pOQueries != null ? pOQueries.FindTileHolding(pOObject) : null;

			if (lOTile == null || !lOTile.ObjectsInTile.Remove(pOObject))
				return false;

			// A thing set flying or taken out of its list otherwise: its static slot is noted (fNoteLeft); what is in it
			// stays with it.
			fNoteLeft(pOQueries.Level, pOObject, false, 0);

			return true;
		}

		/// <summary>The data half of Move, for the callers that work on UWTileQueries alone: false
		/// when the object is in no list or the target is no tile.</summary>
		public static bool Relink(UWTileQueries pOQueries, UWObject pOObject, int piTileX, int piTileY)
		{
			return fRelink(pOQueries, pOObject, piTileX, piTileY, out UWTile _);
		}

		private static bool fRelink(UWTileQueries pOQueries, UWObject pOObject, int piTileX, int piTileY, out UWTile pOFrom)
		{
			pOFrom = null;

			if (pOQueries == null || pOObject == null || pOQueries.GetTile(piTileX, piTileY) == null)
				return false;

			UWTile lOCurrent = pOQueries.FindTileHolding(pOObject);
			UWTile lOTarget = pOQueries.GetTile(piTileX, piTileY);

			if (lOCurrent == null)
				return false;

			if (lOCurrent != lOTarget)
			{
				lOCurrent.ObjectsInTile.Remove(pOObject);
				fLink(lOTarget, pOObject, Arrival.Moved, -1);
			}

			pOObject.TileX = piTileX;
			pOObject.TileY = piTileY;
			pOFrom = lOCurrent;

			return true;
		}

		// ------------------------------------------------- The whole level

		/// <summary>
		/// Armageddon: every tile list emptied - items, creatures, doors, triggers, everything -
		/// then LevelCleared for the pictures. The original's clearobj (UWEDIT.C) runs
		/// Map_ObjFix (OBJECTS.C), which empties every tile and refills the free lists with every
		/// slot (UWLevel.ResetObjectStore). Until 2026-10-12 ours emptied the tile lists only, so
		/// the slots of the wiped creatures stayed taken and in the active list (cleanup plan
		/// section 4.4: "Armageddon skips ReleaseMobileSlot").
		/// </summary>
		public void WipeAll()
		{
			for (int liAt = 0; Level != null && Level.TileData != null && liAt < Level.TileData.Length; liAt++)
			{
				UWTile lOTile = Level.TileData[liAt];

				if (lOTile != null && lOTile.ObjectsInTile != null)
					lOTile.ObjectsInTile.Clear();
			}

			if (Level != null)
				Level.ResetObjectStore();

			// Every creature leaves with its object (phase G step G-f1a; with its picture until then).
			if (Actors != null)
				Actors.Clear();

			LevelCleared?.Invoke();
		}
	}
}
