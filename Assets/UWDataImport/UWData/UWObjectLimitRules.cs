using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// The object limit of a level, as the original keeps it while playing. READ 2026-09-25
	/// (GetFreeObject_seg027_446 and CullObjects_seg027_2861_329, whole):
	///
	/// a level holds 256 mobile slots (creatures; 0 and 1 are never handed out) and 768 static
	/// ones, the same tables in memory as in LEV.ARK. Every new object takes a slot from the free
	/// list of its kind. When that list is EMPTY, the original first culls: row by row from
	/// tile 0/0, on tiles whose distance from the player's tile (|dx| + |dy|) is above 10 minus
	/// the range, it runs the culling test with that range over every object of the tile chain
	/// and removes what fails - with RANGE 3 for both lists (tiles more than 7 away), up to FIVE
	/// objects for a mobile slot and TEN for a static one. If the list is still empty then, the
	/// new object is not made.
	///
	/// CORRECTED BY THE ORIGINAL 2026-09-25 (per user, SAVE4 level 7 filled to 768 static slots,
	/// one sack thrown, saved to SAVE3): the first reading had the two arguments of CullObjects
	/// the wrong way round (range 5 or 10, three at most). What the original did: it emptied the
	/// apple tile 50/2 (distance 8) and left 51/2 (distance 7) alone, took 63 objects of
	/// priority 4 and 5 all over the map, and none of priority 6 or more - of the 70 candidates
	/// of priority up to 5, 7 stayed, as the second roll lets some through. So the range is 3
	/// plus the roll of 0 to 2 and NOT shifted by one as the water's base of 11 is (see
	/// UWLiquidCulling - that shift must come from something else). NOT UNDERSTOOD: 63 objects
	/// means seven or more calls for a throw that put only two objects into the level (the sack
	/// and the wand in it).
	///
	/// OURS keeps no free lists while playing, so the slots are counted: every object reachable
	/// from the tile lists (with the contents of containers and creatures) holds one - a loaded
	/// object the slot its place in the object list gives it, a new one a mobile slot if it is a
	/// creature and a static one otherwise, as UWLevelWriter hands them out. One difference is
	/// known: what flies (a missile, a throw in the air) is not in our tile lists and so holds no
	/// slot, while the original's holds a mobile one.
	///
	/// Until 2026-09-25 ours had no limit while playing, and the writer silently dropped whatever
	/// found no slot when saving - the newest objects, not the far ones.
	/// </summary>
	public static class UWObjectLimitRules
	{
		/// <summary>Slots 2 to 255.</summary>
		public const int MobileSlots = 254;

		/// <summary>Slots 256 to 1023.</summary>
		public const int StaticSlots = 768;

		public const int FirstMobileSlot = 2;

		public const int FirstStaticSlot = 256;

		public const int SlotCount = 1024;

		/// <summary>The range both lists cull with (GetFreeObject pushes 3 as the first
		/// argument).</summary>
		public const int CullRange = 3;

		/// <summary>How many objects one call culls at most, for a mobile and a static slot.</summary>
		public const int MobileCullLimit = 5;

		public const int StaticCullLimit = 10;

		/// <summary>A tile qualifies when its distance is above this minus the range.</summary>
		private const int CullDistanceBase = 10;

		internal const int MaxDepth = 16;

		/// <summary>Whether a NEW object of this kind needs a mobile slot.</summary>
		public static bool NeedsMobileSlot(UWObject pOObject)
		{
			return pOObject != null && UWObjectIds.IsCreature(pOObject.ID);
		}

		/// <summary>Counts the slots in use - see the class comment.</summary>
		public static void CountUsage(UWLevel pOLevel, out int piMobile, out int piStatic)
		{
			piMobile = 0;
			piStatic = 0;

			if (pOLevel == null || pOLevel.TileData == null)
				return;

			Dictionary<UWObject, int> lOSlots = new Dictionary<UWObject, int>();
			List<UWObject> lOMaster = pOLevel.Masterlist;

			for (int liAt = 0; lOMaster != null && liAt < SlotCount && liAt < lOMaster.Count; liAt++)
			{
				if (lOMaster[liAt] != null && !lOSlots.ContainsKey(lOMaster[liAt]))
					lOSlots[lOMaster[liAt]] = liAt;
			}

			HashSet<UWObject> lOSeen = new HashSet<UWObject>();

			foreach (UWTile lOTile in pOLevel.TileData)
			{
				if (lOTile == null || lOTile.ObjectsInTile == null)
					continue;

				foreach (UWObject lOObject in lOTile.ObjectsInTile)
					fCount(lOObject, lOMaster, lOSlots, lOSeen, 0, ref piMobile, ref piStatic);
			}
		}

		/// <summary>
		/// EVERYTHING THAT LIES IN THE LEVEL: the tiles' lists with what hangs below each object (a container's
		/// contents, a creature's belongings, a trap's chain), and what hangs below the things in flight - not the
		/// flights themselves, which hold mobile slots (UWMobileWorld.AddFlight). For the question which static slots
		/// are held (UWWorldEdit, slots at creation).
		/// </summary>
		public static HashSet<UWObject> LyingObjects(UWLevel pOLevel)
		{
			HashSet<UWObject> lOSeen = new HashSet<UWObject>();

			if (pOLevel == null || pOLevel.TileData == null)
				return lOSeen;

			foreach (UWTile lOTile in pOLevel.TileData)
			{
				if (lOTile == null || lOTile.ObjectsInTile == null)
					continue;

				foreach (UWObject lOObject in lOTile.ObjectsInTile)
					fGather(lOObject, pOLevel.Masterlist, lOSeen, 0);
			}

			foreach (UWMobileRecord lOFlight in pOLevel.InFlight)
			{
				if (lOFlight == null || lOFlight.Object == null || lOSeen.Contains(lOFlight.Object))
					continue;

				foreach (UWObject lOChild in fChildren(lOFlight.Object, pOLevel.Masterlist))
					fGather(lOChild, pOLevel.Masterlist, lOSeen, 1);
			}

			return lOSeen;
		}

		/// <summary>The given objects with everything in them (resolved contents only): what the player carries.</summary>
		public static HashSet<UWObject> WithContents(IEnumerable<UWObject> pORoots)
		{
			HashSet<UWObject> lOSeen = new HashSet<UWObject>();

			if (pORoots == null)
				return lOSeen;

			foreach (UWObject lORoot in pORoots)
				fGather(lORoot, null, lOSeen, 0);

			return lOSeen;
		}

		private static void fGather(UWObject pOObject, List<UWObject> pOMaster, HashSet<UWObject> pOSeen, int piDepth)
		{
			if (pOObject == null || piDepth > MaxDepth || !pOSeen.Add(pOObject))
				return;

			foreach (UWObject lOChild in fChildren(pOObject, pOMaster))
				fGather(lOChild, pOMaster, pOSeen, piDepth + 1);
		}

		private static void fCount(UWObject pOObject, List<UWObject> pOMaster, Dictionary<UWObject, int> pOSlots,
			HashSet<UWObject> pOSeen, int piDepth, ref int piMobile, ref int piStatic)
		{
			if (pOObject == null || piDepth > MaxDepth || !pOSeen.Add(pOObject))
				return;

			int liSlot;
			bool lbMobile = pOSlots.TryGetValue(pOObject, out liSlot) && liSlot >= FirstMobileSlot
				? liSlot < FirstStaticSlot
				: NeedsMobileSlot(pOObject);

			if (lbMobile)
				piMobile++;
			else
				piStatic++;

			foreach (UWObject lOChild in fChildren(pOObject, pOMaster))
				fCount(lOChild, pOMaster, pOSlots, pOSeen, piDepth + 1, ref piMobile, ref piStatic);
		}

		/// <summary>What hangs below an object: its resolved contents, or else the chain its
		/// link starts in the level's object list.</summary>
		private static IEnumerable<UWObject> fChildren(UWObject pOObject, List<UWObject> pOMaster)
		{
			if (pOObject.Contents != null)
			{
				foreach (UWObject lOChild in pOObject.Contents)
					yield return lOChild;

				yield break;
			}

			if (pOObject.HasQuantity || pOObject.Quantity == 0 || pOMaster == null)
				yield break;

			int liAt = pOObject.Quantity;

			for (int liStep = 0; liStep < SlotCount && liAt > 0 && liAt < pOMaster.Count; liStep++)
			{
				UWObject lOChild = pOMaster[liAt];

				if (lOChild == null)
					yield break;

				yield return lOChild;

				liAt = lOChild.Link;
			}
		}

		/// <summary>Whether a slot of this kind is free. piInventoryObjects: the player's
		/// inventory, which the original keeps in the current level's static slots (see
		/// MakeRoomForInventory).</summary>
		public static bool HasFreeSlot(UWLevel pOLevel, bool pbMobile, int piInventoryObjects = 0)
		{
			int liMobile;
			int liStatic;

			CountUsage(pOLevel, out liMobile, out liStatic);

			return pbMobile ? liMobile < MobileSlots : liStatic + piInventoryObjects < StaticSlots;
		}

		/// <summary>How many objects the inventory holds: everything given, with the contents of
		/// containers.</summary>
		public static int CountObjects(IEnumerable<UWObject> pORoots)
		{
			HashSet<UWObject> lOSeen = new HashSet<UWObject>();
			int liCount = 0;

			if (pORoots != null)
				foreach (UWObject lORoot in pORoots)
					liCount += fCountTree(lORoot, lOSeen, 0);

			return liCount;
		}

		private static int fCountTree(UWObject pOObject, HashSet<UWObject> pOSeen, int piDepth)
		{
			if (pOObject == null || piDepth > MaxDepth || !pOSeen.Add(pOObject))
				return 0;

			int liCount = 1;

			if (pOObject.Contents != null)
				foreach (UWObject lOChild in pOObject.Contents)
					liCount += fCountTree(lOChild, pOSeen, piDepth + 1);

			return liCount;
		}

		/// <summary>
		/// THE INVENTORY ARRIVES IN THE LEVEL. Found by the user's control test on 2026-09-25
		/// (SAVE4 loaded and saved at once, nothing thrown): 64 objects went - as many as the
		/// inventory the original wrote back holds. The original keeps the player's inventory in
		/// the object lists of the level he is on, so loading a game or entering a level asks
		/// GetFreeObject for a static slot per carried object, and with the list empty every
		/// such request culls (range 3, up to ten). Saving writes the inventory back to
		/// PLAYER.DAT and frees those slots again, which is why the saved level showed 64 free.
		///
		/// Ours keeps the inventory apart, so it counts it against the static slots (HasFreeSlot)
		/// and, on arrival, culls in the same steps of ten until level and inventory fit or
		/// nothing more goes. Returns how many objects went.
		/// </summary>
		public static int MakeRoomForInventory(UWLevel pOLevel, int piPlayerX, int piPlayerY, int piInventoryObjects,
			Func<UWObject, bool> pbCulls, Action<UWObject, int, int> poRemove)
		{
			int liMobile;
			int liStatic;

			CountUsage(pOLevel, out liMobile, out liStatic);

			int liMissing = liStatic + piInventoryObjects - StaticSlots;
			int liCulled = 0;

			while (liMissing > 0)
			{
				int liNow = Cull(pOLevel, piPlayerX, piPlayerY, CullRange, StaticCullLimit, pbCulls, poRemove);

				if (liNow == 0)
					break;

				liCulled += liNow;
				liMissing -= liNow;
			}

			return liCulled;
		}

		/// <summary>Whether CullObjects looks at this tile at all.</summary>
		public static bool TileQualifies(int piTileX, int piTileY, int piPlayerX, int piPlayerY, int piRange)
		{
			return Math.Abs(piPlayerY - piTileY) + Math.Abs(piPlayerX - piTileX) > CullDistanceBase - piRange;
		}

		/// <summary>
		/// CullObjects: row by row, the tiles that qualify, each object of the tile list that
		/// pbCulls condemns goes through poRemove (object, tile x, tile y), until piLimit went.
		/// Returns how many went.
		/// </summary>
		public static int Cull(UWLevel pOLevel, int piPlayerX, int piPlayerY, int piRange, int piLimit,
			Func<UWObject, bool> pbCulls, Action<UWObject, int, int> poRemove)
		{
			int liRemoved = 0;

			if (pOLevel == null || pOLevel.TileData == null || pbCulls == null || poRemove == null)
				return 0;

			for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
			{
				for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
				{
					if (!TileQualifies(liX, liY, piPlayerX, piPlayerY, piRange))
						continue;

					UWTile lOTile = pOLevel.GetTile(liX, liY);

					if (lOTile == null || lOTile.ObjectsInTile == null || lOTile.ObjectsInTile.Count == 0)
						continue;

					foreach (UWObject lOObject in lOTile.ObjectsInTile.ToArray())
					{
						if (lOObject == null || !pbCulls(lOObject))
							continue;

						poRemove(lOObject, liX, liY);

						if (++liRemoved >= piLimit)
							return liRemoved;
					}
				}
			}

			return liRemoved;
		}

		/// <summary>
		/// The culling test of ObjectCulling with a given range argument, over the object and
		/// what hangs below it (a container or creature with something valuable stays): the
		/// range is rolled once - the argument plus 0 to 2, as read and as the original's culling
		/// of 2026-09-25 bears out (see the class comment); an object with word 0 bit 13 set is
		/// never culled; and if the value test condemns it, the routine's second roll (0 to 9)
		/// still saves it when it reaches the range.
		/// </summary>
		public static bool Culls(UWObject pOObject, int piRangeArgument, UWCommonObjectProperties pOProperties,
			List<UWObject> pOMaster)
		{
			if (pOObject == null || pOProperties == null)
				return false;

			return CullingTest(pOObject, piRangeArgument, pOProperties, pOMaster, fRandomDraw);
		}

		/// <summary>One draw of the rules' random source as the original's RNG gives it, 0 to
		/// 0x7FFF - the test forms its rolls from it the way UW.EXE does.</summary>
		private static int fRandomDraw()
		{
			return UWRandom.Next(UWOriginalRandom.Range);
		}

		/// <summary>
		/// THE ONE CULLING TEST (ObjectCulling_seg027_2861_226, Obj_Elem_Fate of OBJECTS.C): true
		/// when the object is to be removed. A range argument above 0 gains a roll of 0 to 2
		/// (RNG * 3 / 0x8000); an argument of 0 draws nothing and never culls. The object stays
		/// when it is tenacious against that range (IsTenacious) or holds something that is, at
		/// any depth: Obj_Check walks the object's chain and, depth first, the contents of every
		/// object in it (Exhumed audit row 16, 2026-10-27; until then one level down, read from
		/// RunCodeOnObjectChain_seg027_117 on 2026-09-25 without its recursion). Otherwise it goes
		/// when the second roll, 0 to 9 (RNG * 10 / 0x8000), is below the range, which at the
		/// liquids' ten is always.
		///
		/// Shared since 2026-10-12 (cleanup 2.6) by GetFreeObject's culling (Culls), the motion
		/// core's landing in water and lava (UWMobileObjectMotion, which hands in its own world's
		/// draws, so its sequence is unchanged) and a bag destroyed by fire
		/// (UWObjectDamageRules.DestroyedBagIsSpared). pfRandom gives one draw of 0 to 0x7FFF.
		/// Contents are taken from Contents when resolved, else from the chain the link starts in
		/// pOMaster (nothing when that is null). An object the table does not know counts as
		/// priority 0, as ComObjData is indexed by the item alone.
		/// </summary>
		public static bool CullingTest(UWObject pOObject, int piRangeArgument, UWCommonObjectProperties pOProperties,
			List<UWObject> pOMaster, Func<int> pfRandom)
		{
			if (pOObject == null || pfRandom == null)
				return false;

			int liRange = piRangeArgument;

			if (liRange != 0)
				liRange += (int)(((long)pfRandom() * UWLiquidCulling.RangeDice) / UWOriginalRandom.Range);

			if (IsTenacious(pOObject, liRange, pOProperties))
				return false;

			if (fHoldsTenacious(pOObject, liRange, pOProperties, pOMaster, 0))
				return false;

			return ((long)pfRandom() * UWLiquidCulling.SecondChanceDice) / UWOriginalRandom.Range < liRange;
		}

		/// <summary>Obj_Check with chkTenacious over what hangs below the object: each child, then
		/// depth first its own contents, before the next child.</summary>
		private static bool fHoldsTenacious(UWObject pOObject, int piRange, UWCommonObjectProperties pOProperties,
			List<UWObject> pOMaster, int piDepth)
		{
			if (piDepth > MaxDepth)
				return false;

			foreach (UWObject lOChild in fChildren(pOObject, pOMaster))
			{
				if (lOChild == null)
					continue;

				if (IsTenacious(lOChild, piRange, pOProperties)
					|| fHoldsTenacious(lOChild, piRange, pOProperties, pOMaster, piDepth + 1))
					return true;
			}

			return false;
		}

		/// <summary>chkTenacious: word 0 bit 13 protects outright; otherwise the culling priority
		/// (COMOBJ byte 9 bits 2-5) plus half the extra count of a stack must be GREATER than the
		/// range (UWLiquidCulling.Swallows, the value rule of the liquids). The stack count is
		/// the is_quant word below 0x200 (UWStackRules.Count).</summary>
		public static bool IsTenacious(UWObject pOObject, int piRange, UWCommonObjectProperties pOProperties)
		{
			if (pOObject.DoorDirection)
				return true;

			UWCommonObjectProperties.Entry lOEntry;

			if (pOProperties == null || !pOProperties.TryGet(pOObject.ID, out lOEntry))
				lOEntry = default;

			return !UWLiquidCulling.Swallows(lOEntry.CullingPriority, UWStackRules.Count(pOObject), piRange);
		}
	}
}
