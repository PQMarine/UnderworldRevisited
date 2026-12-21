using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// What leaves a container when it is emptied onto the floor - the one partition behind using
	/// a barrel, chest, urn or bag in the world, smashing one, destroying a bag by fire and the pack
	/// a dead creature drops (cleanup step 2.6, 2026-10-12; until then Interaction.
	/// SpillWorldContainer and UWCritterRemains each kept the loop).
	///
	/// THE ORIGINAL (combat/DAMAGE.C, obj/USEITEMS.C, obj/TREASURE.C, read 2026-10-12): UseObj
	/// hands a container of major class 0x0A minor 0 to UseCont, which first asks checkLock with
	/// no key - a lock object whose locked bit is set refuses with "The ... is locked." - and then
	/// DumpTheBag (EmptyContainer_seg040_352B_23EC), which is drop_link_chain: EVERY object of the
	/// chain - things, the lock, the triggers - goes down with put_at, 6 eighths around the
	/// container's spot, and the chain is cut. "The ... is empty." is printed only when the chain
	/// was empty and the player did the using. UseObj sets off the use trigger of what was used
	/// (checkTrap, kind 4) AFTER the class handler, when the chain is already empty, so a used
	/// container fires nothing. A smashed or burnt container is different: damage_object calls
	/// checkTrap kind 4 BEFORE remove_object empties it, so there the use trigger fires first.
	/// A dead creature spills the same way (drop_some_objects after build_corpse).
	///
	/// DECISION 25 (per user, 2026-10-12, tested on the original): the pouch on level 3 at 49/52
	/// holds a pick-up trigger that sends a headless; used in the world without picking it up,
	/// the pouch spills, and picking up the empty pouch afterwards sends nothing in the original -
	/// the trigger lies on the floor. Ours kept the lock and the triggers with the container
	/// (the reference's reading) and the headless came. Now everything goes down, as there.
	/// </summary>
	public static class UWSpillRules
	{
		/// <summary>The chain in its order; a null link is skipped. Everything goes down - see the
		/// class comment.</summary>
		public static List<UWObject> Partition(IEnumerable<UWObject> pOContents)
		{
			return Partition(pOContents, false);
		}

		/// <summary>
		/// THE SECOND GAME FREES THE LOCKS FIRST (per user 2026-11-20, level 14 near 36/34: a chest emptied onto the floor
		/// left its lock lying beside the things): uw2 obj/TREASURE.C drop_link_chain begins with remove_lock(cont, 1)
		/// (combat/DAMAGE.C), which takes EVERY lock object (0x10F) out of the chain and frees it, before the rest goes
		/// down - for a container used in the world (DumpTheBag), a smashed one and a dead creature's pack alike. The first
		/// game's drop_link_chain has no such call: there the lock goes down with the rest (decision 25).
		/// </summary>
		/// <param name="pbFreeLocks">The locks stay out of what goes down (IUWObjectVariant.LocksFreedOnSpill).</param>
		public static List<UWObject> Partition(IEnumerable<UWObject> pOContents, bool pbFreeLocks)
		{
			List<UWObject> lOSpilled = new List<UWObject>();

			if (pOContents == null)
				return lOSpilled;

			foreach (UWObject lOItem in pOContents)
			{
				if (lOItem != null && !(pbFreeLocks && lOItem.ID == UWObjectMechanics.LockObjectId))
					lOSpilled.Add(lOItem);
			}

			return lOSpilled;
		}


		/// <summary>The use triggers of a container's chain, in order - what damage_object sets
		/// off (checkTrap kind 4) before a smashed or burnt container spills.</summary>
		public static List<UWObject> UseTriggers(IEnumerable<UWObject> pOContents)
		{
			List<UWObject> lOTriggers = new List<UWObject>();

			if (pOContents == null)
				return lOTriggers;

			foreach (UWObject lOItem in pOContents)
			{
				if (lOItem != null && lOItem.ID == UWObjectMechanics.UseTriggerId)
					lOTriggers.Add(lOItem);
			}

			return lOTriggers;
		}

		/// <summary>
		/// The lock that refuses the use (checkLock without a key): THE FIRST lock object of the
		/// chain when its locked bit is set, else null - the container opens. checkLock
		/// (UnderworldExhumed USEITEMS.C) asks Obj_InList for the first lock and answers "not
		/// locked" when that one is open, whatever lies behind it; until 2026-10-14 ours refused
		/// on any locked lock of the chain (reference audit, finding of the fix agents). A smashed
		/// chest's second lock is that first lock then (TakeFirstLock).
		/// </summary>
		public static UWObject FindLockedLock(IEnumerable<UWObject> pOContents)
		{
			if (pOContents == null)
				return null;

			foreach (UWObject lOItem in pOContents)
			{
				if (lOItem != null && lOItem.ID == UWObjectMechanics.LockObjectId)
					return UWObjectMechanics.IsLockLocked(lOItem) ? lOItem : null;
			}

			return null;
		}

		/// <summary>
		/// remove_lock(obj, 0) (UnderworldExhumed combat/DAMAGE.C) for a smashed chest or barrel:
		/// the FIRST lock object of the chain is taken out and freed, whether locked or not; a
		/// second one stays. Returns it, or null without a lock.
		/// </summary>
		public static UWObject TakeFirstLock(List<UWObject> pOContents)
		{
			if (pOContents == null)
				return null;

			for (int liAt = 0; liAt < pOContents.Count; liAt++)
			{
				UWObject lOItem = pOContents[liAt];

				if (lOItem != null && lOItem.ID == UWObjectMechanics.LockObjectId)
				{
					pOContents.RemoveAt(liAt);

					return lOItem;
				}
			}

			return null;
		}

		/// <summary>Whether "The ... is empty." is due: the chain was empty (drop_link_chain counts
		/// a lock or trigger too), and the use was the player's own (DumpTheBag's to_player;
		/// smashing stays silent).</summary>
		public static bool AnnouncesEmpty(int piSpilled, bool pbPlayerUsed)
		{
			return piSpilled == 0 && pbPlayerUsed;
		}

		/// <summary>Whether "You empty the ..." is due: the second game's DumpTheBag says it when
		/// something came out and the player did the using (uw2 obj/USEITEMS.C:816); the first
		/// game's says nothing then (uw1 obj/USEITEMS.C:1198).</summary>
		public static bool AnnouncesEmptied(IUWObjectVariant pIObjects, int piSpilled, bool pbPlayerUsed)
		{
			return pIObjects.SaysEmptied && piSpilled > 0 && pbPlayerUsed;
		}

		/// <summary>remove_object's chest or barrel with word 0 bit 13 set: the second game's only
		/// breaks, its contents gone with it (uw2 combat/DAMAGE.C:104); the first game's
		/// remove_object has no such test (uw1 combat/DAMAGE.C).</summary>
		public static bool DestroyedChestOnlyBreaks(IUWObjectVariant pIObjects, bool pbDoorDirection)
		{
			return pIObjects.MarkedChestOnlyBreaks && pbDoorDirection;
		}

		/// <summary>
		/// THE ONE SCATTER OF A CHAIN (drop_link_chain), a container's contents and a dead creature's pack alike (the core's
		/// since cleanup plan 2 phase G step G-b3, 2026-12-17; the Unity UWSpill.Apply since cleanup step 2.6 until then): every
		/// object of pOSpilled loses its link and goes down within 6 eighths around the point (put_at,
		/// UWWorldPlacement.ScatterAround with UWScatterRules.LootRadius; pfPointHeight in world units, pOFallbackTile when
		/// even the point is refused); the chain is cut. Returns how many went down.
		///
		/// THE OWNER STAYS: the reference clears it, but in the original the spilled contents still read "belonging to a
		/// green goblin" (per user with a screenshot, 2026-09-16) - taking them is still a theft.
		/// AN INVISIBLE THING FALLS OUT UNSEEN (do_obj, 3d/DRAWOBJ.C of both games, skips ID_INVIS; per user 2026-11-20: the
		/// first game's emptied goblin chest on level 1, 3/50, shows no lock): pOUnseen hears of each (not a creature), the
		/// pictures' side hides it.
		/// THE CHAIN IS CUT (cont->ol.f.link = 0) - the head in the container's own link field too: the pick-up trigger is
		/// found through it, and leaving it made the emptied pouch of level 3 still send its headless (per user, 2026-10-12).
		/// pbAvoidWorldContainers: a spot keeps clear of the barrels and chests of its tile (per user, 2026-09-16); a
		/// creature's pack is not held to that.
		/// </summary>
		public static int Spill(UWWorldPlacement pOPlacement, UWObject pOContainer, List<UWObject> pOSpilled, int piCentreX8,
			int piCentreY8, float pfPointHeight, UWTilePos pOFallbackTile, bool pbAvoidWorldContainers, System.Action<UWObject> pOUnseen)
		{
			if (pOPlacement == null || pOContainer == null || pOContainer.Contents == null || pOSpilled == null)
				return 0;

			foreach (UWObject lOItem in pOSpilled)
			{
				lOItem.Link = 0;
				pOPlacement.ScatterAround(lOItem, piCentreX8, piCentreY8, pfPointHeight, UWScatterRules.LootRadius, pOFallbackTile,
					pbAvoidWorldContainers);

				if (lOItem.IsHidden && !(lOItem is UWNpc) && pOUnseen != null)
					pOUnseen(lOItem);
			}

			pOContainer.Contents.Clear();

			if (!pOContainer.HasQuantity)
				pOContainer.Quantity = 0;

			return pOSpilled.Count;
		}
	}
}
