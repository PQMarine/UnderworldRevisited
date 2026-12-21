using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// What the mobile world asks of the engine that runs it (UWMobileWorld, cleanup plan 2 phase D step W6): the level in
	/// play, the running session, the object tables, and where the player stands - the only body the core does not own yet.
	/// UWMotionHost in Unity; the self-check builds its own.
	/// </summary>
	public interface IUWMobileWorldHost
	{
		/// <summary>The level in play, null before one is built.</summary>
		UWLevel Level { get; }

		/// <summary>The running game: its actors (World.Actors), its traps (Game.Traps), its clock (Schedule).</summary>
		UWGameSession Session { get; }

		/// <summary>COMOBJ, null before the data is there.</summary>
		UWCommonObjectProperties Properties { get; }

		/// <summary>TERRAIN.DAT, null before the data is there.</summary>
		UWTerrain Terrain { get; }

		/// <summary>The player's body for the collision scans and the tile it stands in: on the motion core his params block,
		/// before it the engine's own estimate of his feet. False when there is none.</summary>
		bool TryGetPlayerBody(out int piTileX, out int piTileY, out UWMotionBody pOBody);

		/// <summary>The player's spot from his params block on the motion core - eighths (X &gt;&gt; 5) and his feet's zpos;
		/// false while he does not move on the motion core.</summary>
		bool TryGetPlayerEighths(out int piX8, out int piY8, out int piFeetZ);
	}

	/// <summary>
	/// THE MOBILE WORLD, THE CORE'S (cleanup plan 2, phase D step W6, 2026-12-02): what UWMotionHost owned beside the
	/// missiles' game - the bodies of a tile as the collision scans see them (the lying things, the creatures' records from
	/// the core's actor list, the player, the flights), the transient indices those scans know the flights and the lying
	/// things by, the flights' list with their mobile slots, the probes over the same bodies (the closing door, the player's
	/// blow), the pass test for peaceful people, the player's touch of a missile at its launch, and the queues of what the
	/// motion met (move triggers, the second game's runes) with the second game's plates and timers. The engine keeps the
	/// firing (the trap and spell hosts are its) and the pictures, and calls in at the same points of the frame as before.
	///
	/// THE CREATURE OF A CREATION TRAP: its actor is in the core's list as soon as it is put into its tile (the view attaches
	/// and joins at once, ObjectPlaced, since W4), so the bridge for a body not yet alive (UWMotionHost.mOJustPlaced,
	/// 2026-11-05) went; the smoke run checks the joining at once.
	/// </summary>
	public sealed class UWMobileWorld
	{
		/// <summary>The player's index as a mover and a body.</summary>
		public const int PlayerIndex = 1;

		/// <summary>The indices the flights and the lying objects are known by in the collision scans - transient, the level's
		/// slots are not taken (a deviation noted in Todo.md 11.6): the flights from 1024, the lying things from 4096; below
		/// are the level's own indices of the creatures and the player.</summary>
		public const int FirstFlightIndex = 1024;

		public const int FirstStaticIndex = 4096;

		private readonly IUWMobileWorldHost mIHost;

		private readonly IUWMotionWorld mIMotionWorld;

		public UWMobileWorld(IUWMobileWorldHost pIHost, IUWMotionWorld pIMotionWorld)
		{
			mIHost = pIHost;
			mIMotionWorld = pIMotionWorld;
		}

		/// <summary>The COMOBJ entry of an object id, or the empty entry before the data is there.</summary>
		public UWCommonObjectProperties.Entry Entry(int piItemId)
		{
			UWCommonObjectProperties lOProperties = mIHost.Properties;

			return lOProperties != null && lOProperties.TryGet(piItemId, out UWCommonObjectProperties.Entry lOEntry) ? lOEntry : default;
		}

		private UWLevelActors fActors => mIHost.Session != null ? mIHost.Session.World.Actors : null;

		// ------------------------------------------------- The tiles

		/// <summary>IUWMotionWorld.TryGetTile on the level in play.</summary>
		public bool TryGetTile(int piTileX, int piTileY, out int piType, out int piFloorNibble, out int piTerrain)
		{
			return ReadTile(mIHost.Level, mIHost.Terrain, piTileX, piTileY, out piType, out piFloorNibble, out piTerrain);
		}

		/// <summary>
		/// A tile as the motion core reads it: the type, the floor height nibble and the floor's terrain class - the second
		/// game's class itself, ice as 3 (UW2 plan phase 2 step 4 part C; the core makes it the contact 1 &lt;&lt; class as
		/// set_resterr does), the first game's 1 water, 2 lava. False off the map.
		/// </summary>
		public static bool ReadTile(UWLevel pOLevel, UWTerrain pOTerrain, int piTileX, int piTileY, out int piType, out int piFloorNibble,
			out int piTerrain)
		{
			piType = 0;
			piFloorNibble = 0;
			piTerrain = 0;

			UWTile lOTile = pOLevel != null ? pOLevel.GetTile(piTileX, piTileY) : null;

			if (lOTile == null)
				return false;

			piType = (int)lOTile.TileType & 0xF;
			piFloorNibble = (lOTile.FloorHeight >> 4) & 0xF;

			if (pOTerrain != null && pOTerrain.Uw2 != null)
				piTerrain = pOTerrain.Uw2.Class(lOTile.TextureFloor);
			else if (pOTerrain != null)
				piTerrain = ((int)pOTerrain.GetFloorTerrain(lOTile.TextureFloor) & 0xFF) >> 4;

			return true;
		}

		// ------------------------------------------------- The transient indices

		private readonly Dictionary<UWObject, int> mOStaticIndex = new Dictionary<UWObject, int>();

		private readonly Dictionary<int, UWObject> mOStaticByIndex = new Dictionary<int, UWObject>();

		private int miNextFlightIndex = FirstFlightIndex;

		private int miNextStaticIndex = FirstStaticIndex;

		/// <summary>The level the transient static indices belong to; another level starts them afresh (the objects of the old
		/// one are gone, and the maps grew without bound until 2026-10-11).</summary>
		private UWLevel mOIndexedLevel;

		/// <summary>The next transient index of a flight (from FirstFlightIndex up).</summary>
		public int NewFlightIndex()
		{
			return miNextFlightIndex++;
		}

		/// <summary>A collision index of a lying object.</summary>
		public static bool IsStaticIndex(int piIndex)
		{
			return piIndex >= FirstStaticIndex;
		}

		/// <summary>An index a creature of the level can have: above the player's, below the flights'.</summary>
		public static bool IsCreatureIndex(int piIndex)
		{
			return piIndex > PlayerIndex && piIndex < FirstFlightIndex;
		}

		/// <summary>The lying object's transient index, given on first asking.</summary>
		public int StaticIndexOf(UWObject pOObject)
		{
			UWLevel lOLevel = mIHost.Level;

			if (lOLevel != mOIndexedLevel)
			{
				mOStaticIndex.Clear();
				mOStaticByIndex.Clear();
				miNextStaticIndex = FirstStaticIndex;
				mOIndexedLevel = lOLevel;
			}

			if (!mOStaticIndex.TryGetValue(pOObject, out int liIndex))
			{
				liIndex = miNextStaticIndex++;
				mOStaticIndex[pOObject] = liIndex;
				mOStaticByIndex[liIndex] = pOObject;
			}

			return liIndex;
		}

		/// <summary>The lying object behind a transient static index, or null.</summary>
		public UWObject StaticObjectAt(int piIndex)
		{
			return mOStaticByIndex.TryGetValue(piIndex, out UWObject lOObject) ? lOObject : null;
		}

		/// <summary>A lying thing left its tile (knocked loose): both maps forget it, so it comes back to rest as the same object
		/// with a fresh index (until 2026-10-11 only the reverse map forgot it, so its old index answered nothing).</summary>
		public void ForgetStatic(int piIndex)
		{
			if (mOStaticByIndex.TryGetValue(piIndex, out UWObject lOObject))
			{
				mOStaticByIndex.Remove(piIndex);

				if (lOObject != null)
					mOStaticIndex.Remove(lOObject);
			}
		}

		/// <summary>The creature actor in the world with this index, or null (the player, a flight, a lying thing).</summary>
		public UWCreatureActor ActorAt(int piIndex)
		{
			UWLevelActors lOActors = fActors;

			return IsCreatureIndex(piIndex) && lOActors != null ? lOActors.AtIndex(piIndex) : null;
		}

		// ------------------------------------------------- The flights

		/// <summary>The flights the clock steps, in the order they joined.</summary>
		private readonly List<UWFlight> mOFlights = new List<UWFlight>();

		private readonly List<UWFlight> mOWalk = new List<UWFlight>();

		/// <summary>How many flights are on the list (gone ones until the next walk included).</summary>
		public int FlightCount => mOFlights.Count;

		/// <summary>
		/// THE DUE STEPS of every flight at this clock not in pOWalked (ProcessMobileObjects; since phase E step E4b-2 the
		/// creatures' walk steps the flights that hold a slot on the active list in that list's order, mixed with the
		/// creatures, and this the rest); pfStepped for each whose phase moved. A flight that ends in its step has already
		/// been taken out.
		/// </summary>
		public void RunDue(UWMobileObjectMotion pOMotion, UWCritterClock pOClock, Action<UWFlight> pfStepped,
			ICollection<UWFlight> pOWalked = null)
		{
			if (pOMotion == null)
				return;

			mOWalk.Clear();
			mOWalk.AddRange(mOFlights);

			foreach (UWFlight lOFlight in mOWalk)
			{
				if (pOWalked == null || !pOWalked.Contains(lOFlight))
					RunDueOne(lOFlight, pOMotion, pOClock, pfStepped);
			}
		}

		/// <summary>One flight's due steps at this clock (the mobiles' walk, phase E step E4b-2), pfStepped when its phase
		/// moved.</summary>
		public void RunDueOne(UWFlight pOFlight, UWMobileObjectMotion pOMotion, UWCritterClock pOClock, Action<UWFlight> pfStepped)
		{
			if (pOMotion == null || pOFlight == null)
				return;

			int liPhase = pOFlight.Record.Phase;

			if (pOMotion.RunDueSteps(pOFlight.Record, pOClock) && pOFlight.Record.Phase != liPhase && pfStepped != null)
				pfStepped(pOFlight);
		}

		/// <summary>The flight on the list that holds this mobile slot, or null (a flight without a slot holds 0).</summary>
		public UWFlight FlightInSlot(int piSlot)
		{
			if (piSlot <= PlayerIndex)
				return null;

			foreach (UWFlight lOFlight in mOFlights)
			{
				if (lOFlight != null && lOFlight.Record != null && lOFlight.Record.Slot == piSlot)
					return lOFlight;
			}

			return null;
		}

		/// <summary>
		/// THE ROOM FOR A NEW FLIGHT (cleanup plan 2, phase G step G-a2, 2026-12-17; the picture decided it until then). A
		/// flight starts only in a tile of the level that is not solid (the test the picture's spawn made), and with a
		/// mobile slot for its object, as missile_fire takes one with Obj_Alloc(1) and makes no missile without it: when the
		/// free list is empty, far things are tidied away once (Obj_GarbageCollect(3, 5), pfCollectGarbage with range and
		/// limit) and the flight is refused if that freed none (UnderworldExhumed obj/OBJECTS.C Obj_Alloc,
		/// combat/MISSILE.C missile_fire). A record that holds its slot already (the debris of a thing destroyed in flight)
		/// needs none; a level without a free list (one made without a file) refuses none. Until G-a2 the picture's spawn
		/// asked a STATIC slot for every flight but an arrow's or a bolt's and culled lying things for it. False without
		/// a level.
		/// </summary>
		public bool HasRoomForFlight(UWMobileRecord pORecord, Func<int, int, int> pfCollectGarbage)
		{
			UWLevel lOLevel = mIHost.Level;
			UWTile lOTile = lOLevel != null && pORecord != null ? lOLevel.GetTile(pORecord.TileX, pORecord.TileY) : null;

			if (lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid)
				return false;

			if (lOLevel.FreeMobileSlots == null || lOLevel.FreeMobileSlots.Count > 0 || HoldsSlot(lOLevel, pORecord))
				return true;

			if (pfCollectGarbage != null)
				pfCollectGarbage(UWObjectLimitRules.CullRange, UWObjectLimitRules.MobileCullLimit);

			return lOLevel.FreeMobileSlots.Count > 0;
		}

		/// <summary>
		/// A flight joins the list the clock steps and the collision scans ask - and the level's things in flight
		/// (UWLevel.InFlight, 2026-10-19), which go into a save and stay with the level while the player is elsewhere. Its
		/// object holds a mobile slot on the active list while it flies, as Obj_Alloc(1) gives every missile and static_to_mob
		/// every thing set moving (UnderworldExhumed obj/OBJECTS.C:225-245, combat/MISSILE.C:258-310, motion/OBJPHYS.C:362-385);
		/// a flight read from the level data has its slot already. A new flight is made only with room for it
		/// (HasRoomForFlight); one read from the level data without a free slot flies on, and the writer finds it one on
		/// saving.
		/// </summary>
		public void AddFlight(UWFlight pOFlight)
		{
			mOFlights.Add(pOFlight);

			UWLevel lOLevel = mIHost.Level;
			UWMobileRecord lORecord = pOFlight != null ? pOFlight.Record : null;

			if (lOLevel == null || lORecord == null || lORecord.Object == null)
				return;

			if (!lOLevel.InFlight.Contains(lORecord))
				lOLevel.InFlight.Add(lORecord);

			// A carried thing thrown gives its static slot back, as static_to_mob and missile_fire free the record the
			// flight was made from (motion/OBJPHYS.C:382, combat/MISSILE.C:115); where it comes to rest it takes the top
			// of the list (UWWorldEdit, slots at creation, 2026-12-03). Until then the number stayed on the object.
			if (UWLevArkLayout.IsStaticSlot(lORecord.Object.SlotIndex))
			{
				lOLevel.ReturnStaticSlot(lORecord.Object.SlotIndex);
				lORecord.Object.SlotIndex = 0;
			}

			if (!HoldsSlot(lOLevel, lORecord))
				lORecord.Slot = lOLevel.TryPlaceInFreeMobileSlot(lORecord.Object, out int liSlot) ? liSlot : 0;
		}

		/// <summary>Whether the record's object holds its mobile slot on the active list.</summary>
		public static bool HoldsSlot(UWLevel pOLevel, UWMobileRecord pORecord)
		{
			int liSlot = pORecord.Slot;

			return liSlot > 0 && UWLevArkLayout.IsMobileSlot(liSlot) && pOLevel.Masterlist != null
				&& liSlot < pOLevel.Masterlist.Count && pOLevel.Masterlist[liSlot] == pORecord.Object
				&& pOLevel.GetActiveMobileOrder(liSlot) != int.MaxValue;
		}

		/// <summary>
		/// The flight is over: out of the list and of the level's things in flight, pfEndView for its picture, its mobile slot back on the free list (Obj_Free, OBJECTS.C:250-262). A thing that comes to rest
		/// (pbRests) is a lying object from now on, in a static slot of its own as mob_to_static gives it (OBJPHYS.C:455-467):
		/// its old mobile number is forgotten, and it takes its static one where it is placed (UWWorldEdit.Place, slots at
		/// creation, 2026-12-03; until then the writer numbered it on saving).
		/// </summary>
		public void EndFlight(UWMobileRecord pORecord, bool pbRests, Action<UWFlight> pfEndView)
		{
			for (int liAt = mOFlights.Count - 1; liAt >= 0; liAt--)
			{
				UWFlight lOFlight = mOFlights[liAt];

				if (lOFlight != null && lOFlight.Record == pORecord)
				{
					mOFlights.RemoveAt(liAt);

					if (pfEndView != null)
						pfEndView(lOFlight);
				}
			}

			UWLevel lOLevel = mIHost.Level;

			if (lOLevel == null || pORecord == null || !lOLevel.InFlight.Remove(pORecord) || pORecord.Object == null)
				return;

			if (!HoldsSlot(lOLevel, pORecord))
				return;

			lOLevel.ReleaseMobileSlotAt(pORecord.Slot);

			if (pbRests)
				lOLevel.Masterlist[pORecord.Slot] = null;

			pORecord.Slot = 0;
		}

		/// <summary>The level is left or built anew: the flights' records stay in that level's InFlight and fly on when the
		/// player comes back; not stepped any more from here, so none of them lands in the new level.</summary>
		public void ForgetFlights()
		{
			mOFlights.Clear();
		}

		/// <summary>The level's things in flight wiped with every object (Armageddon): pfEndView for each, the list
		/// emptied.</summary>
		public void EndAllFlights(Action<UWFlight> pfEndView)
		{
			foreach (UWFlight lOFlight in mOFlights)
			{
				if (lOFlight != null && pfEndView != null)
					pfEndView(lOFlight);
			}

			mOFlights.Clear();
		}

		/// <summary>The flight with this transient index, or null.</summary>
		public UWFlight FlightAt(int piIndex)
		{
			foreach (UWFlight lOFlight in mOFlights)
			{
				if (lOFlight != null && lOFlight.Record.Index == piIndex)
					return lOFlight;
			}

			return null;
		}

		// ------------------------------------------------- The bodies of a tile

		/// <summary>
		/// IUWMotionWorld.GetBodiesInTile: the lying things of the tile's list in its order (creatures left out), the creatures
		/// standing in the tile by their live records in the actors' order (UWLevelActors, the core's list since W2), the
		/// player, and the flights in the tile.
		/// </summary>
		public void GetBodiesInTile(int piTileX, int piTileY, List<UWMotionBody> pOInto)
		{
			UWLevel lOLevel = mIHost.Level;
			UWTile lOTile = lOLevel != null ? lOLevel.GetTile(piTileX, piTileY) : null;

			if (lOTile == null)
				return;

			if (lOTile.ObjectsInTile != null)
			{
				foreach (UWObject lOObject in lOTile.ObjectsInTile)
				{
					if (lOObject == null || lOObject is UWNpc)
						continue;

					pOInto.Add(new UWMotionBody
					{
						Index = StaticIndexOf(lOObject),
						ItemId = lOObject.ID,
						XPos = lOObject.XPos,
						YPos = lOObject.YPos,
						ZPos = lOObject.ZPos,
						Direction = lOObject.Heading & 7
					});
				}
			}

			UWLevelActors lOActors = fActors;

			if (lOActors != null)
			{
				for (int liAt = 0; liAt < lOActors.Count; liAt++)
				{
					UWCreatureActor lOActor = lOActors.Active[liAt];
					UWCritterRecord lORecord = lOActor.Record;

					if (lORecord == null || lORecord.TileX != piTileX || lORecord.TileY != piTileY)
						continue;

					pOInto.Add(new UWMotionBody
					{
						Index = lOActor.Index,
						ItemId = lORecord.ItemId,
						XPos = lORecord.FineX,
						YPos = lORecord.FineY,
						ZPos = lORecord.ZPos,
						IsMobile = true,
						IsCreature = true,
						Direction = lORecord.FacingEighth
					});
				}
			}

			if (mIHost.TryGetPlayerBody(out int liPlayerX, out int liPlayerY, out UWMotionBody lOPlayer) && liPlayerX == piTileX
				&& liPlayerY == piTileY)
				pOInto.Add(lOPlayer);

			foreach (UWFlight lOFlight in mOFlights)
			{
				if (lOFlight != null && lOFlight.Record.TileX == piTileX && lOFlight.Record.TileY == piTileY)
					pOInto.Add(lOFlight.Record.ToBody());
			}
		}

		// ------------------------------------------------- Walking through peaceful people (UWCreaturePass)

		private Func<int, UWMotionBody, bool> mfPassesThrough;

		/// <summary>The pass test for the cores that move the player and the creatures; never on the blow's, the doors' or the
		/// arrival's core.</summary>
		public Func<int, UWMotionBody, bool> PassesThrough => mfPassesThrough ?? (mfPassesThrough = fPassesThrough);

		/// <summary>The creatures the aid has let pass on this level (by mobile index): such a one keeps passing while it
		/// overlaps the player, so nobody sticks when it turns hostile or the aid is switched off in the middle.</summary>
		private readonly HashSet<int> mOPassing = new HashSet<int>();

		private UWLevel mOPassingLevel;

		/// <summary>
		/// UWCreaturePass for a mover and a body: the player and a creature, either way round. True when the aid works here
		/// and the creature is peaceful - or it was let pass before and still overlaps the player. Every other pair is the
		/// original's.
		/// </summary>
		private bool fPassesThrough(int piMover, UWMotionBody pOBody)
		{
			int liCreature;

			if (piMover == PlayerIndex && pOBody.IsCreature)
				liCreature = pOBody.Index;
			else if (pOBody.Index == PlayerIndex && piMover != PlayerIndex)
				liCreature = piMover;
			else
				return false;

			UWLevel lOLevel = mIHost.Level;

			if (lOLevel != mOPassingLevel)
			{
				mOPassingLevel = lOLevel;
				mOPassing.Clear();
			}

			UWCreatureActor lOActor = ActorAt(liCreature);
			UWCritterRecord lORecord = lOActor != null ? lOActor.Record : null;

			if (lORecord == null || lOLevel == null)
				return false;

			if (UWCreaturePass.Enabled && UWCreaturePass.IsPeaceful(lORecord.Goal, lORecord.GTarg, lORecord.Attitude, lORecord.IsAlly))
			{
				mOPassing.Add(liCreature);

				return true;
			}

			if (!mOPassing.Contains(liCreature))
				return false;

			if (fOverlapsPlayer(lORecord))
				return true;

			mOPassing.Remove(liCreature);

			return false;
		}

		/// <summary>Whether the player's box and a creature's overlap (UWCreaturePass.Overlap); false while he does not move
		/// on the motion core.</summary>
		private bool fOverlapsPlayer(UWCritterRecord pORecord)
		{
			if (!mIHost.TryGetPlayerEighths(out int liX8, out int liY8, out int _))
				return false;

			return UWCreaturePass.Overlap(liX8, liY8, Entry(UWObjectMechanics.AdventurerObjectId).Radius,
				(pORecord.TileX << 3) + pORecord.FineX, (pORecord.TileY << 3) + pORecord.FineY, Entry(pORecord.ItemId).Radius);
		}

		// ------------------------------------------------- The player's touch at the launch

		/// <summary>
		/// The contact at the launch ends when the player is out of the missile's reach (UWMissileHitRules.InTouchReach) - from
		/// then on every meeting strikes (UWMissiles.HitPlayerWalkingIn). Asked every frame by the flight's picture, as before:
		/// in the flight's step a missile held by Freeze Time would keep the contact while the player walks away and back.
		/// </summary>
		public void UpdatePlayerTouch(UWFlight pOFlight)
		{
			if (pOFlight != null && pOFlight.TouchingPlayer && !InPlayerReach(pOFlight.Record))
				pOFlight.TouchingPlayer = false;
		}

		/// <summary>The touch at the launch of every flight, in the list's order (the session's touch step, E4-7a).</summary>
		public void UpdatePlayerTouches()
		{
			foreach (UWFlight lOFlight in mOFlights)
			{
				if (lOFlight != null)
					UpdatePlayerTouch(lOFlight);
			}
		}

		/// <summary>The player's motion - his eighth, his feet, his COMOBJ box - within the touch reach of the record.</summary>
		public bool InPlayerReach(UWMobileRecord pORecord)
		{
			if (pORecord == null || !mIHost.TryGetPlayerEighths(out int liX8, out int liY8, out int liFeetZ))
				return false;

			UWCommonObjectProperties.Entry lOPlayer = Entry(UWObjectMechanics.AdventurerObjectId);
			UWCommonObjectProperties.Entry lOMissile = Entry(pORecord.ItemId);

			return UWMissileHitRules.InTouchReach(liX8, liY8, liFeetZ, lOPlayer.Radius & 7, lOPlayer.Height,
				(pORecord.TileX << 3) + (pORecord.XPos & 7), (pORecord.TileY << 3) + (pORecord.YPos & 7), pORecord.ZPos,
				lOMissile.Radius & 7, lOMissile.Height);
		}

		// ------------------------------------------------- The probes

		/// <summary>A core of its own for the doorway test, so no running step's records are touched.</summary>
		private UWMotionCore mODoorCore;

		private const int DoorFirstId = 0x140;

		private const int DoorLastId = 0x14F;

		/// <summary>Ids 0x148-0x14F are the open doors of 0x140-0x147.</summary>
		private const int DoorOpenBit = 8;

		/// <summary>Kind 6 is the portcullis, which rises without its z changing.</summary>
		private const int PortcullisKind = 6;

		/// <summary>OpenDoor raises a door's z by this; closing takes it off again.</summary>
		private const int DoorOpenRise = 0x18;

		/// <summary>can_place's range in check_door.</summary>
		private const int DoorwayRange = 8;

		/// <summary>
		/// check_door and toast_animobj (EFFECT.C): a closing door tests every frame, and once more when it would shut, whether
		/// the CLOSED door fits where it stands - can_place with the closed id (0x140 + the door's kind and state), its own
		/// object number skipped, at its fine spot, its z less the 0x18 that opening raised it (not a portcullis), as a flier,
		/// range 8. Anything solid in the box - a creature, the player, a barrel - turns it round (per user, 2026-10-13: ours
		/// shut on a goblin standing in the doorway). The test is the motion core's CheckIfItemFitsInTile over this world's
		/// bodies.
		///
		/// THE PLAYER IS ONE OF THOSE BODIES, and this is the whole test since phase D2 W11a (2026-12-02; self-check group
		/// Doorway): the door is blocked with the player up to five eighths before or behind its own eighth, free from six.
		/// WATCHED IN THE ORIGINAL (per user): 2026-09-19 anyone in the doorway turns a closing door round, and it blocks
		/// again only when wholly shut; 2026-12-02 (level 1, the door on 21/15 at fine 0 of its tile) it shuts with the
		/// player at fine 192 of the same tile, six eighths away, and the player walks out afterwards - so it is the door's
		/// own circle at the door's own spot, not its tile. Walking at a CLOSED door the player stops five eighths past the
		/// door's eighth (fine 0 of the next tile for a door at sub-tile 3, fine 160 of the door's tile for one at 0); that
		/// stop is the motion core's collision with the door object, and the pole puzzle on level 1 rests on it (from there
		/// the button behind the portcullis on 56/49 is beyond the hand).
		/// </summary>
		public bool ClosedDoorBlocked(UWObject pODoor)
		{
			UWCommonObjectProperties lOProperties = mIHost.Properties;

			if (pODoor == null || lOProperties == null)
				return false;

			int liId = pODoor.ID;

			if (liId < DoorFirstId || liId > DoorLastId)
				return false;

			int liClosedId = liId & ~DoorOpenBit;
			int liZ = pODoor.ZPos;

			if ((liId & DoorOpenBit) != 0 && (liId & 7) != PortcullisKind)
				liZ -= DoorOpenRise;

			if (mODoorCore == null)
				mODoorCore = new UWMotionCore(mIMotionWorld, lOProperties);

			int liIndex = StaticIndexOf(pODoor);

			mODoorCore.Mover = new UWMotionBody
			{
				Index = liIndex,
				ItemId = liClosedId,
				XPos = pODoor.XPos,
				YPos = pODoor.YPos,
				ZPos = liZ,
				Direction = pODoor.Heading & 7
			};

			return !mODoorCore.CheckIfItemFitsInTile(liClosedId, liIndex, (pODoor.TileX << 3) + pODoor.XPos,
				(pODoor.TileY << 3) + pODoor.YPos, liZ, true, DoorwayRange, out int _, out int _);
		}

		/// <summary>A core of its own for the blow's probe, so no running step's records are touched.</summary>
		private UWMotionCore mOBlowCore;

		/// <summary>
		/// WHAT THE PLAYER'S BLOW STRIKES (resolve_attack, UWPlayerAttack.PickBlowTarget) over this world's bodies: the lying
		/// objects of the level data, the creatures' live records. The probe in the original's units: centre in eighths, z,
		/// radius and height. Returns PickBlowTarget's answer; on a hit pOObject is the lying object or pOActor the creature.
		/// </summary>
		public int FindBlowTarget(int piX8, int piY8, int piZ, int piRadius, int piHeight, int piAttackerX8, int piAttackerY8,
			out UWObject pOObject, out UWCreatureActor pOActor)
		{
			pOObject = null;
			pOActor = null;

			UWCommonObjectProperties lOProperties = mIHost.Properties;

			if (lOProperties == null)
				return UWPlayerAttack.BlowFoundNothing;

			if (mOBlowCore == null)
				mOBlowCore = new UWMotionCore(mIMotionWorld, lOProperties);

			// The player is the mover: object 127, a creature (ObjectCheck's isnpc).
			mOBlowCore.Mover = new UWMotionBody
			{
				Index = PlayerIndex,
				ItemId = UWObjectMechanics.AdventurerObjectId,
				IsMobile = true,
				IsCreature = true
			};
			mOBlowCore.SetCalc(piX8, piY8, piZ, piRadius, piHeight, 1);

			int liFound = UWPlayerAttack.PickBlowTarget(mOBlowCore, piAttackerX8, piAttackerY8, pOBody =>
			{
				UWCreatureActor lOActor = ActorAt(pOBody.Index);

				return lOActor != null && lOActor.IsAlly;
			});

			if (liFound < 0)
				return liFound;

			int liIndex = mOBlowCore.Records[liFound].Body.Index;

			if (IsStaticIndex(liIndex))
				pOObject = StaticObjectAt(liIndex);
			else
				pOActor = ActorAt(liIndex);

			return liFound;
		}

		/// <summary>
		/// WHAT A CREATURE'S BLOW STRIKES - resolve_attack for critter_attack (UnderworldExhumed uw1 combat/COMBAT.C:232-272,
		/// 787-810, read 2026-12-02): weapon size 2, so a probe of radius 3 and height (2 * 2 + 1) * 4, its bottom the
		/// creature's z plus height * (ninth / 3) / 3 (the ninth is AI.C's rand() % 9, the brain's swing), moved 5 eighths
		/// along the full facing (move_along). ObjectCheck, process_objlist and set_hitobj as for the player's blow
		/// (UWPlayerAttack.PickBlowTarget; no ally rule - that is the player's alone). With no object in the probe the
		/// terrain test and the wall walk from the creature's eighth (UWPlayerAttack.FindWallCollision; the spark, no sound -
		/// the miss is the attacker's). Returns PickBlowTarget's answer; on a hit pbPlayer, pOActor or pOObject says what.
		/// Phase D2 W10c, a fix on main 2026-12-02 per user (D1, the original's rule): until then PhysX capsules over the
		/// whole body found the defender, a door test in the plane beside them.
		/// </summary>
		public int FindCreatureBlowTarget(UWCreatureActor pOAttacker, int piNinth, out UWObject pOObject, out UWCreatureActor pOActor,
			out bool pbPlayer, out bool pbWall, out int piSparkX8, out int piSparkY8, out int piSparkZ)
		{
			pOObject = null;
			pOActor = null;
			pbPlayer = false;
			pbWall = false;
			piSparkX8 = 0;
			piSparkY8 = 0;
			piSparkZ = 0;

			UWCommonObjectProperties lOProperties = mIHost.Properties;
			UWCritterRecord lORecord = pOAttacker != null ? pOAttacker.Record : null;

			if (lOProperties == null || lORecord == null)
				return UWPlayerAttack.BlowFoundNothing;

			if (mOBlowCore == null)
				mOBlowCore = new UWMotionCore(mIMotionWorld, lOProperties);

			int liX8 = (lORecord.TileX << 3) + lORecord.FineX;
			int liY8 = (lORecord.TileY << 3) + lORecord.FineY;
			int liHeading = lORecord.FullFacing;
			int liSize = UWCritterCombat.CritterBlowReach;

			UWCritterCombat.GetBlowProbe(lORecord.ZPos, Entry(lORecord.ItemId).Height, piNinth, liSize, out int liBottom, out int liTop);

			int liProbeX8 = liX8;
			int liProbeY8 = liY8;

			UWAreaSpellRules.MoveAlong(ref liProbeX8, ref liProbeY8, liHeading, liSize + 3);

			// The creature is the mover (ObjectCheck's isnpc), and its own record is skipped by its index.
			mOBlowCore.Mover = new UWMotionBody
			{
				Index = pOAttacker.Index,
				ItemId = lORecord.ItemId,
				XPos = lORecord.FineX,
				YPos = lORecord.FineY,
				ZPos = lORecord.ZPos,
				IsMobile = true,
				IsCreature = true,
				Direction = lORecord.FacingEighth
			};
			mOBlowCore.SetCalc(liProbeX8, liProbeY8, liBottom, liSize + 1, liTop - liBottom, pOAttacker.Index);

			int liFound = UWPlayerAttack.PickBlowTarget(mOBlowCore, liX8, liY8, null);

			if (liFound == UWPlayerAttack.BlowFoundNothing)
			{
				pbWall = UWPlayerAttack.FindWallCollision(mOBlowCore, liProbeX8, liProbeY8, liBottom, liSize, liTop - liBottom,
					liX8, liY8, liHeading, out piSparkX8, out piSparkY8, out piSparkZ);

				return liFound;
			}

			if (liFound < 0)
				return liFound;

			int liIndex = mOBlowCore.Records[liFound].Body.Index;

			if (liIndex == PlayerIndex)
				pbPlayer = true;
			else if (IsStaticIndex(liIndex))
				pOObject = StaticObjectAt(liIndex);
			else
				pOActor = ActorAt(liIndex);

			return liFound;
		}

		/// <summary>The player's drop from the pointer (UWPlacement.FindDropSpot on a core of its own).</summary>
		public bool FindDropSpot(int piItemId, int piPlayerRadius, int piItemRadius, int piX8, int piY8, int piZ, int piHeading,
			out int piSpotX8, out int piSpotY8, out int piRestZ)
		{
			piSpotX8 = piX8;
			piSpotY8 = piY8;
			piRestZ = -1;

			UWCommonObjectProperties lOProperties = mIHost.Properties;

			if (lOProperties == null)
				return false;

			if (mODropCore == null)
				mODropCore = new UWMotionCore(mIMotionWorld, lOProperties);

			return UWPlacement.FindDropSpot(mODropCore, piItemId, piPlayerRadius, piItemRadius, piX8, piY8, piZ, piHeading,
				out piSpotX8, out piSpotY8, out piRestZ);
		}

		private UWMotionCore mODropCore;

		/// <summary>The player's blow that met no object: where it meets the wall, the spark's eighths and z
		/// (UWPlayerAttack.FindWallCollision on the blow's core), or false.</summary>
		public bool FindWallImpact(int piProbeX8, int piProbeY8, int piZ, int piWeaponSize, int piHeight, int piAttackerX8,
			int piAttackerY8, int piHeading, out int piSparkX8, out int piSparkY8, out int piSparkZ)
		{
			piSparkX8 = 0;
			piSparkY8 = 0;
			piSparkZ = 0;

			UWCommonObjectProperties lOProperties = mIHost.Properties;

			if (lOProperties == null)
				return false;

			if (mOBlowCore == null)
				mOBlowCore = new UWMotionCore(mIMotionWorld, lOProperties);

			return UWPlayerAttack.FindWallCollision(mOBlowCore, piProbeX8, piProbeY8, piZ, piWeaponSize, piHeight,
				piAttackerX8, piAttackerY8, piHeading, out piSparkX8, out piSparkY8, out piSparkZ);
		}

		// ------------------------------------------------- What the motion met: move triggers and runes

		private struct Pending
		{
			public int Mover;

			public UWObject Trigger;

			public bool IsCreature;
		}

		private readonly List<UWObject> mOPendingPlayerTriggers = new List<UWObject>();

		private readonly List<Pending> mOPendingOtherTriggers = new List<Pending>();

		private readonly List<Pending> mOPendingRunes = new List<Pending>();

		/// <summary>How often one trigger fires at most while the player moves in its reach: once per clock unit
		/// (UWTriggerPacer, which carries the reasoning).</summary>
		private readonly UWTriggerPacer mOPlayerTriggerPacer = new UWTriggerPacer(64);

		/// <summary>When each other mover's trigger last fired, on the game's clock.</summary>
		private readonly UWTriggerPacer mOOtherTriggerPacer = new UWTriggerPacer(256);

		/// <summary>Whether the player's steps queued a move trigger that FirePlayerTriggers has not fired yet.</summary>
		public bool HasPendingPlayerTriggers => mOPendingPlayerTriggers.Count > 0;

		/// <summary>How many triggers of creatures and things and how many runes wait.</summary>
		public int PendingOtherTriggers => mOPendingOtherTriggers.Count;

		public int PendingRunes => mOPendingRunes.Count;

		/// <summary>
		/// A mover's box met a record of class 6 (CollideObjects_seg029_29EE_173 -> Trigger_ovr153_3B). The a_move trigger has
		/// COMOBJ height 32 and radius 2 and is not solid, so it enters every scan; the original fires it on EVERY scan in which
		/// the boxes overlap, so on every motion frame while the mover moves in its reach, not on entering (per user on the
		/// original 2026-10-06: the text of the poison needles on level 3 "comes very often" on entering).
		///
		/// WHO SETS IT OFF is the game's (IUWTrapVariant.IsMoveTrigger and MaySetOff: the player by flags bit 2, a creature by
		/// bit 3, a thing unless bit 3 is set without bit 2). Queued here and fired after the motion: inside the step a
		/// teleport would be overwritten by the step's own write-back - the player's by FirePlayerTriggers after his frame, the
		/// others by FireOtherTriggers at the frame's end. Returns the CollideObjects result: 2, nothing.
		/// </summary>
		public int TriggerMove(int piMoverIndex, int piOtherIndex)
		{
			if (!IsStaticIndex(piOtherIndex) || mIHost.Session == null)
				return 2;

			UWObject lOTrigger = StaticObjectAt(piOtherIndex);
			IUWTrapVariant lITraps = mIHost.Session.Game.Traps;

			if (lOTrigger == null || !lITraps.IsMoveTrigger(lOTrigger.ID))
				return 2;

			if (piMoverIndex == PlayerIndex)
			{
				if (lITraps.MaySetOff(lOTrigger, UWTrapRules.Setter.Player) && !mOPendingPlayerTriggers.Contains(lOTrigger))
					mOPendingPlayerTriggers.Add(lOTrigger);

				return 2;
			}

			bool lbCreature = ActorAt(piMoverIndex) != null;

			if (!lITraps.MaySetOff(lOTrigger, lbCreature ? UWTrapRules.Setter.Creature : UWTrapRules.Setter.Thing))
				return 2;

			foreach (Pending lOPending in mOPendingOtherTriggers)
			{
				if (lOPending.Mover == piMoverIndex && lOPending.Trigger == lOTrigger)
					return 2;
			}

			mOPendingOtherTriggers.Add(new Pending { Mover = piMoverIndex, Trigger = lOTrigger, IsCreature = lbCreature });

			return 2;
		}

		/// <summary>
		/// A BODY RAN INTO A RUNE (part E2): the second game's flam and tym runes are usable and not solid, so the core hands
		/// them over as the struck object that uses itself (OBJPHYS.C's UseObj -> UseRune). Queued for after the motion, as the
		/// triggers: the rune leaves the world, and the flam rune's explosion is shown. Once per rune; the player or a creature.
		/// </summary>
		public void QueueRune(int piOtherIndex, int piMoverIndex)
		{
			if (mIHost.Session == null || !mIHost.Session.Game.Traps.RunesOnContact || !IsStaticIndex(piOtherIndex))
				return;

			UWObject lORune = StaticObjectAt(piOtherIndex);

			if (lORune == null || !UWRuneRulesUw2.IsRune(lORune.ID))
				return;

			foreach (Pending lOPending in mOPendingRunes)
			{
				if (lOPending.Trigger == lORune)
					return;
			}

			mOPendingRunes.Add(new Pending { Mover = piMoverIndex, Trigger = lORune, IsCreature = piMoverIndex != PlayerIndex });
		}

		/// <summary>
		/// The move triggers the player's motion met since the last call, each fired once by pfFire - unless it fired in the
		/// same clock unit (UWTriggerPacer) or an earlier firing took it out of its tile. A level change by one of them drops the
		/// rest. One batch for both games; only the firing is each game's.
		/// </summary>
		public void FirePlayerTriggers(Action<UWObject> pfFire)
		{
			if (mOPendingPlayerTriggers.Count == 0 || mIHost.Session == null)
				return;

			UWObject[] lOTriggers = mOPendingPlayerTriggers.ToArray();
			UWLevel lOLevel = mIHost.Level;
			long llNow = mIHost.Session.Schedule.Now;

			mOPendingPlayerTriggers.Clear();
			mOPlayerTriggerPacer.BeginBatch();

			foreach (UWObject lOTrigger in lOTriggers)
			{
				if (mIHost.Level != lOLevel)
					break;

				if (!mOPlayerTriggerPacer.IsReady(lOTrigger, PlayerIndex, llNow) || !StillListed(lOTrigger))
					continue;

				mOPlayerTriggerPacer.MarkFired(lOTrigger, PlayerIndex, llNow);
				pfFire(lOTrigger);
			}
		}

		/// <summary>
		/// The triggers creatures and things met this frame, fired after all their steps with the same spacing as the player's,
		/// with the mover as the one struck: pfFire(trigger, the creature's actor or null, the thing's index or 0). A creature
		/// gone from the world meanwhile and a trigger taken out of its tile are skipped; a level change drops the rest.
		/// </summary>
		public void FireOtherTriggers(Action<UWObject, UWCreatureActor, int> pfFire)
		{
			if (mOPendingOtherTriggers.Count == 0 || mIHost.Session == null)
				return;

			Pending[] lOPending = mOPendingOtherTriggers.ToArray();
			UWLevel lOLevel = mIHost.Level;
			long llNow = mIHost.Session.Schedule.Now;

			mOPendingOtherTriggers.Clear();
			mOOtherTriggerPacer.BeginBatch();

			foreach (Pending lOAt in lOPending)
			{
				if (mIHost.Level != lOLevel)
					break;

				if (!mOOtherTriggerPacer.IsReady(lOAt.Trigger, lOAt.Mover, llNow))
					continue;

				UWCreatureActor lOActor = lOAt.IsCreature ? ActorAt(lOAt.Mover) : null;

				if ((lOAt.IsCreature && lOActor == null) || !StillListed(lOAt.Trigger))
					continue;

				mOOtherTriggerPacer.MarkFired(lOAt.Trigger, lOAt.Mover, llNow);
				pfFire(lOAt.Trigger, lOActor, lOAt.IsCreature ? 0 : lOAt.Mover);
			}
		}

		/// <summary>The queued runes, each still in its tile, used by pfFire(rune, the creature's actor or null for the player,
		/// whether a creature ran into it); a creature gone meanwhile is skipped, a level change drops the rest. With pfFire
		/// null the queue is only emptied (no host to fire them).</summary>
		public void FireRunes(Action<UWObject, UWCreatureActor, bool> pfFire)
		{
			if (mOPendingRunes.Count == 0)
				return;

			Pending[] lOPending = mOPendingRunes.ToArray();
			UWLevel lOLevel = mIHost.Level;

			mOPendingRunes.Clear();

			if (pfFire == null)
				return;

			foreach (Pending lOAt in lOPending)
			{
				if (mIHost.Level != lOLevel)
					break;

				if (!StillListed(lOAt.Trigger))
					continue;

				UWCreatureActor lOActor = lOAt.IsCreature ? ActorAt(lOAt.Mover) : null;

				if (lOAt.IsCreature && lOActor == null)
					continue;

				pfFire(lOAt.Trigger, lOActor, lOAt.IsCreature);
			}
		}

		/// <summary>
		/// Whether a queued trigger still lies in its tile's list. A one-shot trigger that an earlier firing of the same batch
		/// took out (its own, or another mover's) is not met any more - the original fires each inside its mover's own step,
		/// after the cleanup of the one before. Since 2026-10-12, for the rune of warding: two creatures over it in one frame
		/// were both hit.
		/// </summary>
		public bool StillListed(UWObject pOTrigger)
		{
			UWTile lOTile = mIHost.Level != null ? mIHost.Level.GetTile(pOTrigger.TileX, pOTrigger.TileY) : null;

			return lOTile != null && lOTile.ObjectsInTile != null && lOTile.ObjectsInTile.Contains(pOTrigger);
		}

		// ------------------------------------------------- The second game's plates and timers (G3 part H4)

		/// <summary>Where each mover stood when last looked at: the player under PlayerIndex, a creature by its record.</summary>
		private readonly Dictionary<object, UWSpot> mOLastSpots = new Dictionary<object, UWSpot>();

		private UWLevel mOPlatesLevel;

		/// <summary>The player was put onto a square since the last frame (PlayerSetUp).</summary>
		private bool mbPlayerSetUp;

		/// <summary>
		/// player_setup (uw2 PHYSICS.C:497, after every teleport): the player is put onto his square, not moved there - the next
		/// frame's comparison runs only the exit plates of the square he left (UWTrapRulesUw2.PlayerSetUp), not the enter plates
		/// of the one he arrives on (per user 2026-11-22: a drain's teleport onto a square whose enter trigger sends back
		/// bounced the player back at once).
		/// </summary>
		public void PlayerSetUp()
		{
			mbPlayerSetUp = true;
		}

		/// <summary>
		/// change_GrSq, set_phys_data and hgt_change for the second game: the player's feet and every creature's record are
		/// compared with where they stood the frame before; a change of square or of height on it is pfMoved(was, now, the
		/// creature's actor or null for the player), the player's square after a set-up pfSetUpFrom(was). The original asks at
		/// every step of its physics; ours once a frame, after the motion. A new level starts the record afresh; a level change
		/// by a plate ends the walk.
		/// </summary>
		public void FollowPlates(UWSpot pOPlayerFeet, Action<UWSpot, UWSpot, UWCreatureActor> pfMoved, Action<UWSpot> pfSetUpFrom)
		{
			UWLevel lOLevel = mIHost.Level;

			if (lOLevel == null)
				return;

			if (lOLevel != mOPlatesLevel)
			{
				mOLastSpots.Clear();
				mOPlatesLevel = lOLevel;
			}

			fFollowMover(PlayerIndex, pOPlayerFeet, null, pfMoved, pfSetUpFrom);

			UWLevelActors lOActors = fActors;

			if (lOActors == null)
				return;

			foreach (UWCreatureActor lOActor in new List<UWCreatureActor>(lOActors.Active))
			{
				UWCritterRecord lORecord = lOActor.Record;

				if (lORecord != null)
					fFollowMover(lORecord, new UWSpot(new UWTilePos(lORecord.TileX, lORecord.TileY), lORecord.FineX, lORecord.FineY,
						lORecord.ZPos), lOActor, pfMoved, pfSetUpFrom);

				if (mIHost.Level != lOLevel)
					return;
			}
		}

		private void fFollowMover(object pOKey, UWSpot pONow, UWCreatureActor pOActor, Action<UWSpot, UWSpot, UWCreatureActor> pfMoved,
			Action<UWSpot> pfSetUpFrom)
		{
			if (!pONow.IsOnMap)
				return;

			bool lbKnown = mOLastSpots.TryGetValue(pOKey, out UWSpot lOWas);

			mOLastSpots[pOKey] = pONow;

			if (pOActor == null && mbPlayerSetUp)
			{
				mbPlayerSetUp = false;

				if (lbKnown && (lOWas.Tile.X != pONow.Tile.X || lOWas.Tile.Y != pONow.Tile.Y))
					pfSetUpFrom(lOWas);

				return;
			}

			if (!lbKnown || (lOWas.Tile.X == pONow.Tile.X && lOWas.Tile.Y == pONow.Tile.Y && lOWas.ZPos == pONow.ZPos))
				return;

			pfMoved(lOWas, pONow, pOActor);
		}

		/// <summary>The animation steps' clock: one step per 0x40 PIT ticks of game time (4 a second, update_animobj).</summary>
		public const long TimerStepTicks = 0x40;

		private long mlTimerTicks = -1;

		/// <summary>update_animobj's running step number, carried from one call to the next.</summary>
		public int TimerTick { get; set; }

		/// <summary>How many animation steps of the timers are due at this game clock, the clock moved on by them; 0 for none.
		/// A clock set back starts afresh.</summary>
		public int TimerStepsDue(long plNow)
		{
			if (mlTimerTicks < 0 || plNow < mlTimerTicks)
				mlTimerTicks = plNow;

			int liSteps = (int)((plNow - mlTimerTicks) / TimerStepTicks);

			if (liSteps <= 0)
				return 0;

			mlTimerTicks += liSteps * TimerStepTicks;

			return liSteps;
		}
	}
}
