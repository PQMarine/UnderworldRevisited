#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// What the original removes after a ONE-SHOT trigger has run its trap (flags bit 1 clear).
    /// The original takes the WHOLE chain behind the trap out of the
    /// level (example: the lever on level 3, 52/13) - the use trigger on the lever, the three change terrain traps, the text
    /// trap and the two move triggers in between all on the static free list, every special link 0, the traps out
    /// of their tiles.
    ///
    /// Trigger_ovr153_3B, after RunTrap_ovr153_24A, whatever the trap did: trigger flags bit 1
    /// (w0 0x400) clear and its special link set -> ovr153_E83(target tile's object list, trap).
    ///
    ///   ovr153_E83 (list, trap)  count = trap flags (w0 bits 9-12). While it is above zero, every
    ///       tile of the level in turn is scanned by ovr153_DC2. Then the trap is looked up in
    ///       the list; found, RemoveFromObjectChain_seg027_2861_831 clears its own special chain
    ///       (ClearObjectChain, unless it carries the quantity bit), unlinks it and frees it.
    ///   ovr153_DC2 (list)  every trigger (0x1A0-0x1AF) in the list whose special link is the
    ///       trap is unlinked, freed, its special link cleared, and the count goes down; every
    ///       object without the quantity bit is searched down its special chain the same way -
    ///       so a trigger hanging on a lever, a door or a trap is found too.
    ///   ClearObjectChain_seg027_772 (chain)  its first object: a trap goes through ovr153_E83 with
    ///       the chain as the list, a trigger through ovr153_135C, and that is all for this chain;
    ///       anything else clears the rest of the chain behind it, then its own special chain,
    ///       and is unlinked and freed.
    ///   ovr153_135C (list, trigger)  the trigger's trap carries flags 1: ovr153_E83 on the
    ///       trigger's target tile and that trap. Otherwise the trap's flags count down by one
    ///       and the trigger alone is unlinked and freed.
    ///
    /// The flags of a trap are thus a count of the triggers still pointing at it.
    /// </summary>
    public sealed class UWTrapChainRemoval
    {
        // Which ids count as triggers of a chain is the game's (UWTrapFacts.ChainTriggerIdMask).

        private const int TriggerIdBase = UWObjectIds.FirstTrigger;

        /// <summary>Minor class 0 and 1 of major class 6 are traps (0x180-0x19F), 2 and 3 triggers.</summary>
        private const int FirstTriggerMinorClass = 2;

        private const int FlagsMask = 0xF;

        /// <summary>Against a chain that runs in a circle.</summary>
        private const int MaxDepth = 64;

        private readonly UWLevel _level;

        private readonly IUWGameProfile _game;

        /// <summary>The chains of one level, its triggers by its game (UWTrapFacts.ChainTriggerIdMask).</summary>
        public UWTrapChainRemoval(UWLevel level, IUWGameProfile game)
        {
            _level = level;
            _game = game;
        }

        /// <summary>The cleanup of Trigger_ovr153_3B for a one-shot trigger that has run, by traps' triggers: the second
        /// game's delete_trap is the same walk with both trigger classes (UWTrapRulesUw2; its timer triggers leave the timer
        /// list there too).</summary>
        public void AfterOneShotTrigger(UWObject trigger, UWObject trap)
        {
            if (trap == null
                || !UWObjectMechanics.HasTarget(trigger))
                return;

            (int tileX, int tileY) = UWObjectMechanics.GetTriggerTargetTile(trigger);
            UWTile? tile = _level.GetTile(tileX, tileY);

            RemoveTrap(new ObjectList(tile), trap, 0);
        }

        /// <summary>
        /// The second game's trap_obj_del (uw2 TRIGGER.C:989), for its delete-object trap: a trigger goes as
        /// trigger_obj_del has it - the last one aiming at its trap takes the trap and its chain with it, any other
        /// counts the trap's triggers down and goes alone; a trap goes with its chain and every trigger aiming at it
        /// (delete_trap). tile is the delete trap's square; traps the game's triggers.
        /// </summary>
        public void DeleteTrapObject(UWObject trap, UWTile? tile)
        {
            if (tile == null)
                return;

            if (UWObjectIds.Minor(trap.ID) >= FirstTriggerMinorClass)
                RemoveChainTrigger(new ObjectList(tile), trap, 0);
            else
                RemoveTrap(new ObjectList(tile), trap, 0);
        }

        /// <summary>ClearObjectChain_seg027_772 on an object's special link - what a successful
        /// disarm does to the item (DefuseTrap_sub_8E27D).</summary>
        public void ClearSpecialChain(UWObject owner)
        {
            // UW.EXE's ClearObjectChain walks the first trigger class in both games (as it did).
            ClearChain(new ObjectList(owner), 0);
        }

        /// <summary>ovr153_E83 with an object's special chain as the list (stub153_66) - what the
        /// original does to a trap a bumbled disarm has set off.</summary>
        public void RemoveTrapFromChain(UWObject owner, UWObject trap)
        {
            if (owner == null)
                return;

            // The disarm's removal walks the first trigger class in both games (as it did).
            RemoveTrap(new ObjectList(owner), trap, 0);
        }

        /// <summary>An object list of the original: a tile's, or an object's special chain.</summary>
        private sealed class ObjectList
        {
            private readonly UWTile? _tile;

            private readonly UWObject? _owner;

            public ObjectList(UWTile? tile)
            {
                _tile = tile;
            }

            public ObjectList(UWObject owner)
            {
                _owner = owner;
            }

            public List<UWObject> Members(List<UWObject?> masterlist)
            {
                if (_tile != null)
                    return new List<UWObject>(_tile.ObjectsInTile);

                return ChainMembers(_owner, masterlist);
            }

            public bool Contains(UWObject member, List<UWObject?> masterlist)
            {
                return Members(masterlist).Contains(member);
            }

            public void Remove(UWObject member, List<UWObject?> masterlist)
            {
                if (_tile != null)
                {
                    _tile.ObjectsInTile.Remove(member);
                    return;
                }

                UnlinkFromChain(_owner, member, masterlist);
            }
        }

        /// <summary>ovr153_E83.</summary>
        private void RemoveTrap(ObjectList list, UWObject trap, int depth)
        {
            if (depth > MaxDepth)
                return;

            List<UWObject?> masterlist = _level.Masterlist;
            int count = trap.Flags & FlagsMask;

            if (count > 0)
            {
                foreach (UWTile tile in _level.TileData)
                {
                    if (count <= 0)
                        break;

                    if (tile != null && tile.ObjectsInTile != null && tile.ObjectsInTile.Count > 0)
                        RemoveTriggersIn(new ObjectList(tile), trap, ref count, 0);
                }
            }

            // OBJ_FIND SEARCHES DEEP: delete_trap (UnderworldExhumed TRIGGER.C) looks the trap up
            // with Obj_Find(head, 1, trap), which walks every member's special chain too (the
            // members without the quantity bit, depth first), and frees it from the list it lies
            // in. A door trap lives in its door's chain: the one-shot triggers of level 7 at 4/38,
            // 27/55 and 23/56 aim at the traps inside the doors at 7/35, 27/54 and 24/56. So the
            // search covers the special chains, not the tile list alone.
            ObjectList? holder = FindListHolding(list, trap, masterlist, 0);

            if (holder == null)
                return;

            if (!trap.HasQuantity)
                ClearChain(new ObjectList(trap), depth + 1);

            holder.Remove(trap, masterlist);
            Free(trap);
        }

        /// <summary>Obj_Find with recurse: the list that holds target - list itself, or the
        /// special chain of one of its members (without the quantity bit), depth first. Null when
        /// it is nowhere below list.</summary>
        private ObjectList? FindListHolding(ObjectList list, UWObject target, List<UWObject?> masterlist, int depth)
        {
            if (depth > MaxDepth)
                return null;

            foreach (UWObject at in list.Members(masterlist))
            {
                if (at == null)
                    continue;

                if (at == target)
                    return list;

                if (at.HasQuantity)
                    continue;

                ObjectList? found = FindListHolding(new ObjectList(at), target, masterlist, depth + 1);

                if (found != null)
                    return found;
            }

            return null;
        }

        /// <summary>ovr153_DC2.</summary>
        private void RemoveTriggersIn(ObjectList list, UWObject trap, ref int count, int depth)
        {
            if (depth > MaxDepth)
                return;

            List<UWObject?> masterlist = _level.Masterlist;

            foreach (UWObject at in list.Members(masterlist))
            {
                if (at == null)
                    continue;

                if ((at.ID & _game.Facts.Traps.ChainTriggerIdMask) == TriggerIdBase
                    && UWObjectMechanics.GetLinkedObject(at, masterlist) == trap)
                {
                    ForgetTimer(at);
                    list.Remove(at, masterlist);
                    Free(at);
                    at.Quantity = 0;
                    at.Contents.Clear();
                    count--;
                }

                if (!at.HasQuantity)
                    RemoveTriggersIn(new ObjectList(at), trap, ref count, depth + 1);
            }
        }

        /// <summary>ClearObjectChain_seg027_772 on the whole chain: its members from the first on.</summary>
        private void ClearChain(ObjectList list, int depth)
        {
            ClearFrom(list, list.Members(_level.Masterlist), 0, depth);
        }

        /// <summary>ClearObjectChain_seg027_772 on the part of a chain from member at on: the
        /// original's recursion on the next link of a member is the rest of the same list.</summary>
        private void ClearFrom(ObjectList list, List<UWObject> members, int at, int depth)
        {
            if (at >= members.Count || depth > MaxDepth)
                return;

            UWObject member = members[at];

            if (member == null)
                return;

            if (UWObjectIds.Major(member.ID) == UWObjectMechanics.TrapMajorClass)
            {
                if (UWObjectIds.Minor(member.ID) < FirstTriggerMinorClass)
                    RemoveTrap(list, member, depth + 1);
                else
                    RemoveChainTrigger(list, member, depth + 1);

                return;
            }

            ClearFrom(list, members, at + 1, depth + 1);

            if (!member.HasQuantity)
                ClearChain(new ObjectList(member), depth + 1);

            list.Remove(member, _level.Masterlist);
            Free(member);
        }

        /// <summary>ovr153_135C.</summary>
        private void RemoveChainTrigger(ObjectList list, UWObject trigger, int depth)
        {
            UWObject? trap = UWObjectMechanics.GetLinkedObject(trigger, _level.Masterlist);

            if (trap != null && (trap.Flags & FlagsMask) == 1)
            {
                (int tileX, int tileY) = UWObjectMechanics.GetTriggerTargetTile(trigger);

                RemoveTrap(new ObjectList(_level.GetTile(tileX, tileY)), trap, depth + 1);

                return;
            }

            if (trap != null)
                trap.Flags = (ushort)(((trap.Flags & FlagsMask) - 1) & FlagsMask);

            ForgetTimer(trigger);
            list.Remove(trigger, _level.Masterlist);
            Free(trigger);
        }

        /// <summary>rem_timer_obj (uw2 obj/EFFECT.C): a deleted timer trigger of the second game leaves the level's timer list,
        /// the last entry taking its place.</summary>
        private void ForgetTimer(UWObject trigger)
        {
            if (_level.Timers == null || !_game.Traps.IsTimerTrigger(trigger.ID))
                return;

            int index = _level.Masterlist.IndexOf(trigger);
            int at = _level.Timers.IndexOf(index);

            if (at < 0)
                return;

            _level.Timers[at] = _level.Timers[_level.Timers.Count - 1];
            _level.Timers.RemoveAt(_level.Timers.Count - 1);
        }

        /// <summary>AddToFreeObjectsList_seg027_4DD: the static slot back onto the free list.</summary>
        private void Free(UWObject obj)
        {
            int index = _level.Masterlist.IndexOf(obj);

            if (index > 0)
                _level.ReturnStaticSlot(index);
        }

        /// <summary>The members of an object's special chain (UWObjectChain.Held), over a copy.</summary>
        private static List<UWObject> ChainMembers(UWObject? owner, List<UWObject?> masterlist)
        {
            return new List<UWObject>(UWObjectChain.Held(owner, masterlist, masterlist.Count));
        }

        /// <summary>RemoveObjectFromLinkedList_seg027_659 on an object's special chain: out of what it holds, the link
        /// fields mended around it as well, because a trigger's chain is walked by them (UWObjectChain.Held).</summary>
        private static void UnlinkFromChain(UWObject? owner, UWObject obj, List<UWObject?> masterlist)
        {
            if (owner == null)
                return;

            int index = masterlist.IndexOf(obj);
            int held = owner.Contents.IndexOf(obj);

            if (held >= 0)
            {
                owner.Contents.RemoveAt(held);

                if (held > 0 && index > 0 && owner.Contents[held - 1].Link == index)
                    owner.Contents[held - 1].Link = obj.Link;

                obj.Link = 0;

                return;
            }

            if (index <= 0 || !owner.LinksToTarget)
                return;

            if (owner.Quantity == index)
            {
                owner.Quantity = obj.Link;
                obj.Link = 0;
                return;
            }

            int at = owner.Quantity;

            for (int step = 0; step < masterlist.Count && at > 0 && at < masterlist.Count; step++)
            {
                UWObject? member = masterlist[at];

                if (member == null)
                    return;

                if (member.Link == index)
                {
                    member.Link = obj.Link;
                    obj.Link = 0;
                    return;
                }

                at = member.Link;
            }
        }
    }
}
