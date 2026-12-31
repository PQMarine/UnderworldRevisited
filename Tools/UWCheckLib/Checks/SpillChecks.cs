using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The spill partition (UWSpillRules), the debris roll
    /// (UWObjectDamageRules) and the bag a fire blast leaves as it is when the culling test
    /// spares it (UWObjectLimitRules.CullingTest, shared with the motion core). Pinned over
    /// the rule itself and over real containers of the fresh levels - a chest with a lock and
    /// contents, a Sack, a creature with a pack.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckSpill(DataImport data)
        {
            Check.Group("Spill (UWSpillRules, the debris roll, the bag the culling test spares)");

            CheckSpillPartitionRule();
            CheckSpillOnRealContainers(data);
            CheckDebrisRoll();
            CheckBagSpared(data.GameData.CommonObjectProperties);
        }

        // ------------------------------------------------- the rule itself

        private static void CheckSpillPartitionRule()
        {
            UWSpillRules uw1 = new UWSpillRules(UWGameProfiles.Uw1.Facts.Objects);
            UWSpillRules uw2 = new UWSpillRules(UWGameProfiles.Uw2.Facts.Objects);

            const int Sword = 0x02;

            UWObject locked = new UWObject((ushort)UWObjectMechanics.LockObjectId) { Flags = 1 };
            UWObject open = new UWObject((ushort)UWObjectMechanics.LockObjectId) { Flags = 0 };
            UWObject trigger = new UWObject((ushort)UWObjectMechanics.UseTriggerId);
            UWObject pickupTrigger = new UWObject((ushort)(UWObjectIds.FirstTrigger + 1));
            UWObject obj = new UWObject(Sword);
            List<UWObject> chain = new List<UWObject> { obj, null, trigger, open, pickupTrigger };

            ExpectBool("spill: a locked lock refuses the use",
                uw1.FindLockedLock(new List<UWObject> { obj, locked }) == locked, true);
            ExpectBool("spill: an unlocked lock does not (checkLock's 'not locked')",
                uw1.FindLockedLock(chain) == null, true);
            ExpectBool("spill: no lock, no refusal", uw1.FindLockedLock(new List<UWObject> { obj }) == null, true);
            ExpectBool("spill: only the first lock counts - open first, locked second opens (checkLock's Obj_InList)",
                uw1.FindLockedLock(new List<UWObject> { obj, open, locked }) == null, true);
            ExpectBool("spill: ... locked first refuses",
                uw1.FindLockedLock(new List<UWObject> { locked, open }) == locked, true);

            // As in the original, drop_link_chain puts the whole
            // chain down - lock and triggers too.
            List<UWObject> spilled = uw1.Partition(chain);

            ExpectInt("spill: the whole chain goes down, a null link skipped", spilled.Count, 4);
            ExpectBool("spill: ... in chain order: thing, use trigger, lock, pick-up trigger",
                spilled[0] == obj && spilled[1] == trigger && spilled[2] == open
                && spilled[3] == pickupTrigger, true);
            ExpectInt("spill: an empty chain partitions to nothing", uw1.Partition(null).Count, 0);

            // The second game frees every lock first (uw2 drop_link_chain's remove_lock(cont, 1)).
            List<UWObject> uw2Spilled = uw2.Partition(new List<UWObject> { obj, open, trigger, locked });

            ExpectBool("spill: the second game leaves every lock out, the rest in order (thing, use trigger)",
                uw2Spilled.Count == 2 && uw2Spilled[0] == obj && uw2Spilled[1] == trigger, true);
            ExpectBool("spill: ... the first game does not (locks go down)", UWGameProfiles.Uw1.Facts.Objects.LocksFreedOnSpill, false);

            // An open container shows no invisible thing (FixOpenBag; Felix's enchanted box).
            UWObject spell = new UWObject(0x120) { IsHidden = true };
            List<UWObject> box = new List<UWObject> { spell, obj, trigger };

            ExpectInt("bag: the shown count leaves the invisible spell out", UWInventoryModel.ShownCount(box), 2);
            ExpectInt("bag: the first shown place is the second thing of the contents", UWInventoryModel.ContentIndexOfShown(box, 0), 1);
            ExpectInt("bag: ... a place past the shown ones is the contents' end (a drop appends)", UWInventoryModel.ContentIndexOfShown(box, 5), 3);

            List<UWObject> useTriggers = uw1.UseTriggers(chain);

            ExpectBool("spill: a smashed container's use trigger is found (damage_object fires it first)",
                useTriggers.Count == 1 && useTriggers[0] == trigger, true);

            ExpectBool("spill: 'is empty' when the chain was empty and the player used it",
                uw1.AnnouncesEmpty(0, true), true);
            ExpectBool("spill: ... silent when smashed", uw1.AnnouncesEmpty(0, false), false);
            ExpectBool("spill: ... silent when something came out", uw1.AnnouncesEmpty(1, true), false);

            // DumpTheBag's other line and remove_object's bit 13 test are the second game's.
            ExpectBool("spill: 'You empty the' in the second game when something came out and the player used it",
                uw2.AnnouncesEmptied(1, true), true);
            ExpectBool("spill: ... not in the first game", uw1.AnnouncesEmptied(1, true), false);
            ExpectBool("spill: ... not when nothing came out", uw2.AnnouncesEmptied(0, true), false);
            ExpectBool("spill: ... not when smashed", uw2.AnnouncesEmptied(3, false), false);
            ExpectBool("smash: the second game's chest with bit 13 only breaks",
                uw2.DestroyedChestOnlyBreaks(true), true);
            ExpectBool("smash: ... without the bit it is used", uw2.DestroyedChestOnlyBreaks(false), false);
            ExpectBool("smash: ... the first game has no such test", uw1.DestroyedChestOnlyBreaks(true), false);

            // remove_object (DAMAGE.C): a smashed chest or barrel loses ONE lock and is used; the
            // nightstand is not used, its chain is freed.
            UWObject second = new UWObject((ushort)UWObjectMechanics.LockObjectId) { Flags = 1 };
            List<UWObject> twoLocks = new List<UWObject> { obj, open, second };

            ExpectBool("smash: the first lock is taken out", uw1.TakeFirstLock(twoLocks) == open, true);
            ExpectBool("smash: ... a second, locked one still refuses",
                uw1.FindLockedLock(twoLocks) == second && twoLocks.Count == 2, true);
            ExpectBool("smash: no lock, nothing taken", uw1.TakeFirstLock(new List<UWObject> { obj }) == null, true);
            ExpectBool("smash: a chest is used", UWObjectDamageRules.IsUsedWhenDestroyed(UWObjectMechanics.ChestObjectId), true);
            ExpectBool("smash: a barrel is used", UWObjectDamageRules.IsUsedWhenDestroyed(UWObjectMechanics.BarrelObjectId), true);
            ExpectBool("smash: a nightstand is not", UWObjectDamageRules.IsUsedWhenDestroyed(UWObjectMechanics.NightstandObjectId), false);
        }

        // ------------------------------------------------- real containers

        /// <summary>The first chest with a lock and something else in it, the first bag with
        /// contents and the first creature with a pack, over the nine fresh levels; and a count
        /// of the containers that hold a trigger or a lock at all - the cases where ours
        /// (lock and triggers stay) and the original's drop_link_chain (the whole chain goes
        /// down) would differ.</summary>
        private static void CheckSpillOnRealContainers(DataImport data)
        {
            UWSpillRules uw1 = new UWSpillRules(UWGameProfiles.Uw1.Facts.Objects);

            UWObject chest = null;
            UWObject bag = null;
            UWNpc creature = null;
            string chestAt = "";
            string bagAt = "";
            string creatureAt = "";
            int withTrigger = 0;
            int withLock = 0;
            int withUseTrigger = 0;
            string where = "";

            for (int levelIndex = 0; data.Session.World.Levels != null && levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null || level.TileData == null)
                    continue;

                foreach (UWTile tile in level.TileData)
                {
                    if (tile == null || tile.ObjectsInTile == null)
                        continue;

                    foreach (UWObject obj in tile.ObjectsInTile)
                    {
                        if (obj == null)
                            continue;

                        bool worldContainer = UWObjectMechanics.IsWorldContainer(obj.ID);
                        bool isBag = UWObjectDamageRules.SpillsWhenDestroyed(obj.ID);
                        UWNpc npc = obj as UWNpc;

                        if (!worldContainer && !isBag && npc == null)
                            continue;

                        bool hasLock = false;
                        bool hasTrigger = false;
                        bool hasUseTrigger = false;
                        int others = 0;

                        foreach (UWObject item in obj.Contents)
                        {
                            if (item == null)
                                continue;

                            if (item.ID == UWObjectMechanics.LockObjectId)
                                hasLock = true;
                            else if (UWObjectIds.IsTrigger(item.ID))
                            {
                                hasTrigger = true;
                                hasUseTrigger |= item.ID == UWObjectMechanics.UseTriggerId;
                            }
                            else
                                others++;
                        }

                        string at = string.Format("level {0} at {1}/{2}", levelIndex + 1, obj.TileX, obj.TileY);

                        if (npc == null)
                        {
                            if (hasTrigger)
                            {
                                withTrigger++;
                                where += " trigger in 0x" + obj.ID.ToString("X") + " " + at + ";";
                            }
                            if (hasUseTrigger)
                                withUseTrigger++;
                            if (hasLock)
                            {
                                withLock++;
                                where += " lock in 0x" + obj.ID.ToString("X") + " " + at + ";";
                            }
                        }

                        if (npc != null && creature == null && others > 0)
                        {
                            creature = npc;
                            creatureAt = at;
                        }
                        else if (obj.ID == UWObjectMechanics.ChestObjectId && chest == null && hasLock && others > 0)
                        {
                            chest = obj;
                            chestAt = at;
                        }
                        else if (isBag && bag == null && others > 0 && !hasTrigger && !hasLock)
                        {
                            bag = obj;
                            bagAt = at;
                        }
                    }
                }
            }

            ExpectBool("spill: a chest with a lock and contents exists in the fresh levels", chest != null, true);

            if (chest != null)
            {
                List<UWObject> spilled = uw1.Partition(chest.Contents);
                int locks = 0;

                foreach (UWObject item in spilled)
                    if (item.ID == UWObjectMechanics.LockObjectId)
                        locks++;

                ExpectInt("spill: the chest (" + chestAt + ") puts its lock down with the rest", locks, 1);
                ExpectBool("spill: ... everything of its chain goes down (" + spilled.Count + " objects)",
                    spilled.Count == chest.Contents.Count, true);
                ExpectBool("spill: ... a locked one refuses, an unlocked one spills",
                    (uw1.FindLockedLock(chest.Contents) != null) == ChestIsLocked(chest), true);
            }

            ExpectBool("spill: a bag with contents exists in the fresh levels", bag != null, true);

            if (bag != null)
            {
                List<UWObject> spilled = uw1.Partition(bag.Contents);

                ExpectInt("spill: the bag (" + bagAt + ", id 0x" + bag.ID.ToString("X") + ") spills everything",
                    spilled.Count, bag.Contents.Count);
            }

            ExpectBool("spill: a creature with a pack exists in the fresh levels", creature != null, true);

            if (creature != null)
            {
                List<UWObject> spilled = uw1.Partition(creature.Contents);

                ExpectInt("spill: the creature (" + creatureAt + ") drops its whole pack",
                    spilled.Count, creature.Contents.Count);
                ExpectBool("spill: ... which is not empty", spilled.Count > 0, true);
            }

            Pass("spill: world containers and bags holding a lock / a trigger / a use trigger",
                withLock + " / " + withTrigger + " / " + withUseTrigger + " over the nine levels:" + where);
        }

        private static bool ChestIsLocked(UWObject chest)
        {
            foreach (UWObject item in chest.Contents)
                if (item != null && item.ID == UWObjectMechanics.LockObjectId && UWObjectMechanics.IsLockLocked(item))
                    return true;

            return false;
        }

        // ------------------------------------------------- debris

        private void CheckDebrisRoll()
        {
            bool first = false;
            bool second = false;
            bool other = false;

            for (int run = 0; run < 2000; run++)
            {
                int id = Session.ObjectDamageRules.RollDebrisObjectId();

                if (id == UWObjectDamageRules.FirstDebrisObjectId)
                    first = true;
                else if (id == UWObjectDamageRules.FirstDebrisObjectId + 1)
                    second = true;
                else
                    other = true;
            }

            ExpectBool("debris: the roll gives 0xD5", first, true);
            ExpectBool("debris: ... and 0xD6", second, true);
            ExpectBool("debris: ... and nothing else", other, false);
            ExpectBool("debris: both piles count as debris",
                UWObjectDamageRules.IsDebris(0xD5) && UWObjectDamageRules.IsDebris(0xD6) && !UWObjectDamageRules.IsDebris(0xD7), true);
            ExpectInt("debris: the pile keeps the worn quality 0", UWObjectDamageRules.DebrisQuality, 0);
            ExpectInt("debris: a destroyed bag is tested with the liquids' ten",
                UWObjectDamageRules.BagCullingRangeArgument, UWLiquidCulling.RangeBase);
        }

        // ------------------------------------------------- the bag under fire

        /// <summary>remove_object's Obj_Elem_Fate(10): a bag with word 0 bit 13, a bag that is
        /// valuable enough itself and a bag holding something that is are left as they are; a
        /// bag of low priority with nothing valuable in it spills. The test is the motion core's
        /// (CullingTest) - its draws are counted, so the motion's sequence is pinned as well.</summary>
        private void CheckBagSpared(UWCommonObjectProperties properties)
        {
            const int Sack = 0x80;
            const int Runs = 300;

            if (properties == null)
            {
                Fail("bag: COMOBJ.DAT loaded", "no common object properties");

                return;
            }

            UWCommonObjectProperties.Entry sackEntry;
            properties.TryGet(Sack, out sackEntry);

            int cheapId = FindIdWithPriority(properties, 0, UWLiquidCulling.RangeBase);
            int highId = FindIdWithPriority(properties, UWLiquidCulling.RangeBase + UWLiquidCulling.RangeDice, 15);
            int middleId = FindIdWithPriority(properties, UWLiquidCulling.RangeBase + 1, UWLiquidCulling.RangeBase + 1);

            ExpectBool("bag: a cheap thing (priority up to 10) exists in COMOBJ", cheapId >= 0, true);
            ExpectBool("bag: a thing of priority 11 exists in COMOBJ (the emeralds' class)", middleId >= 0, true);
            ExpectBool("bag: a thing above every range (priority 13 or more) exists in COMOBJ", highId >= 0, true);

            if (cheapId < 0 || middleId < 0 || highId < 0)
                return;

            // The Sack itself: always culled when its priority is ten or below, never when it
            // tops every range - the expectation follows the table, the roll decides nothing.
            bool sackAlwaysGoes = UWLiquidCulling.AlwaysSwallows(sackEntry.CullingPriority);
            bool sackNeverGoes = UWLiquidCulling.NeverSwallows(sackEntry.CullingPriority);

            ExpectBool("bag: the sack's own priority (" + sackEntry.CullingPriority + ") decides outright",
                sackAlwaysGoes || sackNeverGoes, true);

            UWObject empty = Bag(Sack);
            ExpectInt("bag: an empty sack is spared " + (sackNeverGoes ? Runs : 0) + " times of " + Runs,
                CountSpared(empty, properties, Runs), sackNeverGoes ? Runs : 0);

            UWObject protectedSack = Bag(Sack);
            protectedSack.DoorDirection = true;
            ExpectInt("bag: word 0 bit 13 on the sack spares it every time", CountSpared(protectedSack, properties, Runs), Runs);

            UWObject withProtected = Bag(Sack, new UWObject((ushort)cheapId) { DoorDirection = true });
            ExpectInt("bag: ... and bit 13 on something inside", CountSpared(withProtected, properties, Runs), Runs);

            UWObject withValuable = Bag(Sack, new UWObject((ushort)highId));
            ExpectInt("bag: a valuable thing inside (0x" + highId.ToString("X") + ") spares it every time",
                CountSpared(withValuable, properties, Runs), Runs);

            UWObject withStack = Bag(Sack, new UWObject((ushort)middleId) { HasQuantity = true, Quantity = 5 });
            ExpectInt("bag: five of priority 11 inside (11 + 2 beats 12) spare it every time",
                CountSpared(withStack, properties, Runs), Runs);

            UWObject withCheap = Bag(Sack, new UWObject((ushort)cheapId));
            ExpectInt("bag: a cheap thing inside (0x" + cheapId.ToString("X") + ") spares nothing",
                CountSpared(withCheap, properties, Runs), sackNeverGoes ? Runs : 0);

            // One of priority 11 alone is spared at the ranges 10 only - about a third.
            if (!sackNeverGoes)
            {
                UWObject withOne = Bag(Sack, new UWObject((ushort)middleId));
                int spared = CountSpared(withOne, properties, 3000);

                ExpectBool("bag: one of priority 11 inside is spared about a third of the time (" + spared + " of 3000)",
                    spared > 700 && spared < 1300, true);
            }

            // THE DRAWS, as the motion core makes them: one for the range; a condemned object
            // draws the second roll as well, a spared one does not.
            int draws = 0;
            System.Func<int> counting = () => { draws++; return 0; };

            UWObjectLimitRules.CullingTest(protectedSack, UWLiquidCulling.RangeBase, properties, null, counting);
            ExpectInt("bag: a spared object draws once (the range)", draws, 1);
            draws = 0;
            UWObjectLimitRules.CullingTest(withCheap, UWLiquidCulling.RangeBase, properties, null, counting);
            ExpectInt("bag: a condemned object draws twice (range, then the second roll)", draws, sackNeverGoes ? 1 : 2);
            draws = 0;
            ExpectBool("bag: a draw of 0 gives the range 10, which the second roll of 0 is below (culled)",
                UWObjectLimitRules.CullingTest(new UWObject((ushort)cheapId), UWLiquidCulling.RangeBase, properties, null, counting), true);
            ExpectBool("bag: at the range 12 (a draw of 0x7FFF) a priority of 13 still stays",
                UWObjectLimitRules.IsTenacious(new UWObject((ushort)highId), UWLiquidCulling.RangeBase + 2, properties), true);
            ExpectBool("bag: ... and 11 does not",
                UWObjectLimitRules.IsTenacious(new UWObject((ushort)middleId), UWLiquidCulling.RangeBase + 2, properties), false);
            ExpectBool("bag: ... but 11 does at the range 10",
                UWObjectLimitRules.IsTenacious(new UWObject((ushort)middleId), UWLiquidCulling.RangeBase, properties), true);

            // Obj_Check is recursive (Exhumed audit row 16): a valuable two bags deep saves the
            // outer bag as well.
            UWObject deep = Bag(Sack, Bag(Sack, new UWObject((ushort)highId)));

            ExpectInt("bag: a valuable inside an inner bag spares the outer bag too",
                CountSpared(deep, properties, Runs), Runs);

            // Obj_Elem_Fate rolls the range only when the argument is above 0: 0 draws nothing for
            // the range, and never culls (any priority above 0 is tenacious against it).
            draws = 0;
            ExpectBool("bag: the range argument 0 never culls",
                UWObjectLimitRules.CullingTest(new UWObject((ushort)cheapId), 0, properties, null, counting), false);
            ExpectInt("bag: ... and draws nothing", draws, 0);
        }

        private static UWObject Bag(int id, params UWObject[] contents)
        {
            UWObject bag = new UWObject((ushort)id) { Quantity = 1 };
            List<UWObject> master = new List<UWObject> { new UWObject(0) };

            master.AddRange(contents);
            bag.ResolveContents(master);

            return bag;
        }

        private int CountSpared(UWObject bag, UWCommonObjectProperties properties, int runs)
        {
            int spared = 0;

            for (int run = 0; run < runs; run++)
                if (Session.ObjectDamageRules.DestroyedBagIsSpared(bag, properties, null))
                    spared++;

            return spared;
        }

        /// <summary>The first object id whose culling priority lies in the range, or -1.</summary>
        private static int FindIdWithPriority(UWCommonObjectProperties properties, int low, int high)
        {
            for (int id = 0; id < 0x200; id++)
            {
                UWCommonObjectProperties.Entry entry;

                if (properties.TryGet(id, out entry) && entry.CullingPriority >= low && entry.CullingPriority <= high)
                    return id;
            }

            return -1;
        }
    }
}
