#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// What leaves a container when it is emptied onto the floor - the one partition behind using
    /// a barrel, chest, urn or bag in the world, smashing one, destroying a bag by fire and the pack
    /// a dead creature drops.
    ///
    /// THE ORIGINAL (combat/DAMAGE.C, obj/USEITEMS.C, obj/TREASURE.C): UseObj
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
    /// THE POUCH OF LEVEL 3 at 49/52 holds a pick-up trigger that sends a headless; used in the
    /// world without picking it up, the pouch spills, and picking up the empty pouch afterwards
    /// sends nothing in the original - the trigger lies on the floor. We do the same: the lock and
    /// the triggers go down with the rest.
    /// </summary>
    public sealed class UWSpillRules
    {
        private readonly UWObjectFacts _objects;

        /// <summary>The spill of one game (UWGameSession.SpillRules).</summary>
        public UWSpillRules(UWObjectFacts objects)
        {
            _objects = objects;
        }

        /// <summary>
        /// The chain in its order; a null link is skipped. Everything goes down - see the class comment.
        ///
        /// THE SECOND GAME FREES THE LOCKS FIRST (level 14 near 36/34: a chest emptied onto the floor
        /// leaves no lock lying beside the things): uw2 obj/TREASURE.C drop_link_chain begins with remove_lock(cont, 1)
        /// (combat/DAMAGE.C), which takes EVERY lock object (0x10F) out of the chain and frees it, before the rest goes
        /// down - for a container used in the world (DumpTheBag), a smashed one and a dead creature's pack alike. The first
        /// game's drop_link_chain has no such call: there the lock goes down with the rest.
        /// </summary>
        public List<UWObject> Partition(IEnumerable<UWObject> contents)
        {
            List<UWObject> spilled = new List<UWObject>();

            if (contents == null)
                return spilled;

            foreach (UWObject item in contents)
            {
                if (item != null && !(_objects.LocksFreedOnSpill && item.ID == UWObjectMechanics.LockObjectId))
                    spilled.Add(item);
            }

            return spilled;
        }

        /// <summary>The use triggers of a container's chain, in order - what damage_object sets
        /// off (checkTrap kind 4) before a smashed or burnt container spills.</summary>
        public List<UWObject> UseTriggers(IEnumerable<UWObject> contents)
        {
            List<UWObject> triggers = new List<UWObject>();

            foreach (UWObject item in contents)
            {
                if (item != null && item.ID == UWObjectMechanics.UseTriggerId)
                    triggers.Add(item);
            }

            return triggers;
        }

        /// <summary>
        /// The lock that refuses the use (checkLock without a key): THE FIRST lock object of the
        /// chain when its locked bit is set, else null - the container opens. checkLock
        /// (UnderworldExhumed USEITEMS.C) asks Obj_InList for the first lock and answers "not
        /// locked" when that one is open, whatever lies behind it. A smashed
        /// chest's second lock is that first lock then (TakeFirstLock).
        /// </summary>
        public UWObject? FindLockedLock(IEnumerable<UWObject> contents)
        {
            foreach (UWObject item in contents)
            {
                if (item != null && item.ID == UWObjectMechanics.LockObjectId)
                    return UWObjectMechanics.IsLockLocked(item) ? item : null;
            }

            return null;
        }

        /// <summary>
        /// remove_lock(obj, 0) (UnderworldExhumed combat/DAMAGE.C) for a smashed chest or barrel:
        /// the FIRST lock object of the chain is taken out and freed, whether locked or not; a
        /// second one stays. Returns it, or null without a lock.
        /// </summary>
        public UWObject? TakeFirstLock(List<UWObject> contents)
        {
            for (int at = 0; at < contents.Count; at++)
            {
                UWObject item = contents[at];

                if (item != null && item.ID == UWObjectMechanics.LockObjectId)
                {
                    contents.RemoveAt(at);

                    return item;
                }
            }

            return null;
        }

        /// <summary>Whether "The ... is empty." is due: the chain was empty (drop_link_chain counts
        /// a lock or trigger too), and the use was the player's own (DumpTheBag's to_player;
        /// smashing stays silent).</summary>
        public bool AnnouncesEmpty(int spilled, bool playerUsed)
        {
            return spilled == 0 && playerUsed;
        }

        /// <summary>Whether "You empty the ..." is due: the second game's DumpTheBag says it when
        /// something came out and the player did the using (uw2 obj/USEITEMS.C:816); the first
        /// game's says nothing then (uw1 obj/USEITEMS.C:1198).</summary>
        public bool AnnouncesEmptied(int spilled, bool playerUsed)
        {
            return _objects.SaysEmptied && spilled > 0 && playerUsed;
        }

        /// <summary>remove_object's chest or barrel with word 0 bit 13 set: the second game's only
        /// breaks, its contents gone with it (uw2 combat/DAMAGE.C:104); the first game's
        /// remove_object has no such test (uw1 combat/DAMAGE.C).</summary>
        public bool DestroyedChestOnlyBreaks(bool doorDirection)
        {
            return _objects.MarkedChestOnlyBreaks && doorDirection;
        }

        /// <summary>
        /// THE ONE SCATTER OF A CHAIN (drop_link_chain), a container's contents and a dead creature's pack alike: every
        /// object Partition leaves loses its link and goes down within 6 eighths around the point (put_at,
        /// UWWorldPlacement.ScatterAround with UWScatterRules.LootRadius; pointHeight in world units, fallbackTile when
        /// even the point is refused); the chain is cut. Returns how many went down.
        ///
        /// THE OWNER STAYS: the reference clears it, but in the original the spilled contents still read "belonging to a
        /// green goblin" - taking them is still a theft.
        /// AN INVISIBLE THING FALLS OUT UNSEEN (do_obj, 3d/DRAWOBJ.C of both games, skips ID_INVIS; the
        /// first game's emptied goblin chest on level 1, 3/50, shows no lock): unseen hears of each (not a creature), the
        /// pictures' side hides it.
        /// avoidWorldContainers: a spot keeps clear of the barrels and chests of its tile; a
        /// creature's pack is not held to that.
        /// </summary>
        public int Spill(UWWorldPlacement placement, UWObject container, int centreX8, int centreY8,
            float pointHeight, UWTilePos fallbackTile, bool avoidWorldContainers, System.Action<UWObject>? unseen)
        {
            List<UWObject> spilled = Partition(container.Contents);

            foreach (UWObject item in spilled)
            {
                item.Link = 0;
                placement.ScatterAround(item, centreX8, centreY8, pointHeight, UWScatterRules.LootRadius, fallbackTile,
                    avoidWorldContainers);

                if (item.IsHidden && !(item is UWNpc) && unseen != null)
                    unseen(item);
            }

            container.Contents.Clear();

            return spilled.Count;
        }
    }
}
