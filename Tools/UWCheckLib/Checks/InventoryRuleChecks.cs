using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The inventory-side rules: the hand's reach, the items applied to things, the locks, the
    /// inventory model's carrying, splitting, consuming and putting away, and eating. Pinned
    /// here so a change in UWPickupRules, UWItemTargetRules or UWLevelDoor cannot move a number.
    /// The inventory model (InventoryModelChecks) and the doors (DoorRuleChecks) have files of
    /// their own.
    /// </summary>
    public sealed partial class SelfChecks
    {
        // ------------------------------------------------- reach

        /// <summary>UWReachRules against a measurement in the original (save 4, level
        /// 2): eleven eighths reach the sign, twelve do not.</summary>
        private void CheckReach()
        {
            Check.Group("Reach (UWReachRules, the hand on the tile grid)");

            int playerX = UWReachRules.ToEighths(36, 4);
            int playerY = UWReachRules.ToEighths(16, 4);
            int signX = UWReachRules.ToEighths(37, 7);
            int signY = playerY + 1;
            int hand = UWReachRules.UseDistanceSquared;

            Check.Int("reach: eighths of a tile", UWReachRules.ToEighths(36, 4), 292);
            Check.Bool("reach: the sign eleven eighths away is used (122 <= 144)",
                Session.ReachRules.CanReach(playerX, playerY, 40, signX, signY, 40, hand, false), true);
            Check.Bool("reach: one step back, twelve eighths, is refused (145 > 144)",
                Session.ReachRules.CanReach(playerX - 1, playerY, 40, signX, signY, 40, hand, false), false);
            Check.Bool("reach: 24 zpos steps above the feet still count",
                Session.ReachRules.CanReach(0, 0, 40, 0, 0, 64, hand, false), true);
            Check.Bool("reach: 25 above do not",
                Session.ReachRules.CanReach(0, 0, 40, 0, 0, 65, hand, false), false);
            Check.Bool("reach: 12 below still count",
                Session.ReachRules.CanReach(0, 0, 40, 0, 0, 28, hand, false), true);
            Check.Bool("reach: 13 below do not",
                Session.ReachRules.CanReach(0, 0, 40, 0, 0, 27, hand, false), false);
            Check.Bool("reach: the pole reaches twenty eighths",
                Session.ReachRules.CanReach(0, 0, 40, 20, 0, 40, UWReachRules.PoleDistanceSquared, true), true);
            Check.Bool("reach: ... and twice the height window",
                Session.ReachRules.CanReach(0, 0, 40, 0, 0, 88, UWReachRules.PoleDistanceSquared, true), true);
            Check.Bool("reach: twenty-one eighths are beyond the pole",
                Session.ReachRules.CanReach(0, 0, 40, 21, 0, 40, UWReachRules.PoleDistanceSquared, true), false);
            Check.Bool("reach: Telekinesis reaches anything",
                Session.ReachRules.CanReach(0, 0, 0, 500, 500, 127, UWReachRules.UnlimitedDistance, false), true);
            Check.Int("reach: the pole beats Telekinesis",
                Session.ReachRules.GetDistanceSquared(true, true), UWReachRules.PoleDistanceSquared);
            Check.Int("reach: Telekinesis alone is unlimited",
                Session.ReachRules.GetDistanceSquared(false, true), UWReachRules.UnlimitedDistance);
            Check.Int("reach: taking reaches as far as the bare hand",
                Session.ReachRules.GetPickupDistanceSquared(false), UWReachRules.UseDistanceSquared);
            Check.Int("reach: ... unless Telekinesis",
                Session.ReachRules.GetPickupDistanceSquared(true), UWReachRules.UnlimitedDistance);

            // A swimmer reaches as anyone (InPickRange has no swimming term in UW1): the call takes
            // no swim counter, and 23 below stays out of the window of 12.
            Check.Bool("reach: 23 below the feet are out of reach, swimming or not",
                Session.ReachRules.CanReach(0, 0, 40, 0, 0, 17, hand, false), false);

            // A close look (player_3dlook's 0x48): a window's picture from eight eighths,
            // not from nine.
            Check.Bool("look: a window eight eighths away shows its picture",
                Session.ReachRules.CanReach(0, 0, 40, 8, 0, 40, UWReachRules.LookDetailDistanceSquared, false), true);
            Check.Bool("look: ... nine eighths away does not",
                Session.ReachRules.CanReach(0, 0, 40, 9, 0, 40, UWReachRules.LookDetailDistanceSquared, false), false);
        }

        // ------------------------------------------------- items applied to things

        /// <summary>The items applied to a thing: the spike and the orb rock, with the message numbers of string
        /// block 1 (our numbering). The oil flask and the rock hammer are the group Tools since twins Z4.</summary>
        private void CheckItemApplications(DataImport data)
        {
            Check.Group("Item applications (spike, orb rock)");

            // The seed from the tree carries word 0 bit 13 (UseObj), and no liquid takes such
            // a thing, nor a bag holding it (chkTenacious).
            UWTileQueries liquid = new UWTileQueries(null, data, Session);
            UWObject seed = new UWObject((ushort)UWSilverTreeRules.SeedObjectId) { DoorDirection = true };
            UWObject seedBag = Bag(0x80, seed);
            bool seedSank = false;

            for (int at = 0; at < 200; at++)
                seedSank |= liquid.SinksInLiquid(seed) || liquid.SinksInLiquid(seedBag);

            Check.Bool("liquid: a thing with word 0 bit 13 never sinks, nor a bag holding it", seedSank, false);

            // go_fish: the water may not lie above the player.
            Check.Bool("fishing: water a step below the player", UWFishingRules.WaterLowEnough(3, 2), true);
            Check.Bool("fishing: water level with the player", UWFishingRules.WaterLowEnough(3, 3), true);
            Check.Bool("fishing: water a step above the player is refused", UWFishingRules.WaterLowEnough(3, 4), false);
            Check.Bool("fishing: water of height 0 is refused from above (unsigned 0 - 1)", UWFishingRules.WaterLowEnough(1, 0), false);
            Check.Bool("fishing: ... and swimming in it", UWFishingRules.WaterLowEnough(0, 0), false);
            Check.Bool("fishing: swimming in water of height 1 works", UWFishingRules.WaterLowEnough(1, 1), true);
            UWObject door = new UWObject((ushort)UWObjectIds.FirstClosedDoor);
            List<string> said = new List<string>();

            new RecordingUsePort(said).Register(Session);

            UWInventoryModel pack = new UWInventoryModel(() => null, () => null, Session);
            UWObject carriedSpike = new UWObject((ushort)UWObjectMechanics.SpikeObjectId);

            pack.Backpack[0] = carriedSpike;
            Session.UseOn.ApplySpike(door, true, new FakeDoor(new List<string>(), door, false), carriedSpike, pack);

            Check.Str("spike: an open door only takes a closed one, message 129", string.Join("; ", said), "say 129");
            Check.Bool("spike: ... and keeps the spike", pack.Backpack[0] == carriedSpike, true);

            said.Clear();
            Session.UseOn.ApplySpike(door, true, new FakeDoor(new List<string>(), door, true), carriedSpike, pack);

            Check.Str("spike: a closed door is wedged, message 130", string.Join("; ", said), "say 130");
            Check.Bool("spike: ... the spike used up", pack.Backpack[0] == null, true);
            RecordingUsePort.Remove(Session);

            UWDoorRecord record = new UWDoorRecord(door);

            Check.Bool("spike: ... and the door spiked", UWObjectMechanics.IsDoorSpiked(door), true);
            Check.Int("spike: a fresh spike takes 31", UWObjectMechanics.GetDoorSpikeStrength(door), 31);
            Check.Bool("spike: a blow of 10 goes to the spike", record.TryDamageSpike(true, 10), true);
            Check.Int("spike: ... which keeps 21", UWObjectMechanics.GetDoorSpikeStrength(door), 21);
            Check.Bool("spike: an open door's spike takes nothing", record.TryDamageSpike(false, 10), false);
            Check.Bool("spike: a blow of 21 breaks it", record.TryDamageSpike(true, 21), true);
            // damage_object keeps owner bit 0 when the strength reaches 0 (owner 1): still
            // spiked to look at and to creatures, but the blows go to the door again.
            Check.Bool("spike: ... and the door still reads spiked", UWObjectMechanics.IsDoorSpiked(door), true);
            Check.Int("spike: ... owner 1, strength 0", door.Owner, 1);
            Check.Bool("spike: the next blow hits the door", record.TryDamageSpike(true, 5), false);
            Check.Int("spike: ... and leaves the owner at 1", door.Owner, 1);

            // The spike takes the blow after the quality class shift (damage_object): a class 2
            // door turns a blow of 12 into 3; class 3 takes nothing at all.
            UWHealth doorHealth = new UWHealth(Session);
            doorHealth.Initialise(40, 0, 0, 0, 0, -1, 2);
            Check.Int("spike: a class 2 door passes a quarter of the blow on", doorHealth.ScaleDamage(12, UWDamageTypes.Physical), 3);
            doorHealth.Initialise(40, 0, 0, 0, 0, -1, 3);
            Check.Bool("spike: a class 3 door takes no blow at all", doorHealth.CanTakeDamage, false);

            said.Clear();
            pack.Backpack[0] = carriedSpike;
            new RecordingUsePort(said).Register(Session);
            Session.TybalOrbRules.UseOrbRock(null, new UWObject(1), carriedSpike, pack);
            RecordingUsePort.Remove(Session);

            Check.Str("orb rock: on anything but the orb no effect", string.Join("; ", said), "say " + UWStringIds.NoEffectMessage);
            Check.Bool("orb rock: ... and the rock survives", pack.Backpack[0] == carriedSpike, true);
        }

        // ------------------------------------------------- locks

        /// <summary>A door with a lock in its chain, resolved into a lock state.</summary>
        private static UWLockState MakeDoorLock(int lockId, int difficulty, bool locked, bool keep, out UWObject door)
        {
            door = new UWObject((ushort)UWObjectIds.FirstClosedDoor);

            UWObject lockObject = new UWObject((ushort)UWObjectMechanics.LockObjectId)
            {
                Quantity = (ushort)lockId,
                ZPos = difficulty,
                Flags = (ushort)((locked ? 1 : 0) | (keep ? 2 : 0))
            };

            door.Contents.Add(lockObject);

            UWLockState state = new UWLockState();

            state.EnsureResolved(door);

            return state;
        }

        private static UWObject MakeKey(int keyId)
        {
            return new UWObject(0x100) { Owner = (ushort)keyId };
        }

        /// <summary>UWLockRules: the key, the pick and the Unlock spell on a door's lock and on a
        /// chest's, with the keep bit deciding whether the lock stays.</summary>
        private void CheckLockRules()
        {
            Check.Group("Locks (UWLockRules: key, lockpick, Unlock spell, the keep bit)");

            UWLockState state = MakeDoorLock(5, 2, true, false, out UWObject door);

            Check.Bool("locks: a locked lock reads locked", state.HasLock && state.IsLocked, true);
            Check.Int("locks: the fitting key unlocks it",
                (int)Session.LockRules.Unlock(state, null, null, false, 5), (int)UWLockRules.Outcome.Unlocked);
            Check.Bool("locks: ... without the keep bit the lock is gone", state.HasLock, false);
            Check.Int("locks: a door without a lock answers NoLock",
                (int)Session.LockRules.Unlock(state, null, null, false, 5), (int)UWLockRules.Outcome.NoLock);

            state = MakeDoorLock(5, 2, true, true, out door);

            Check.Int("locks: the wrong key fails",
                (int)Session.LockRules.Unlock(state, null, null, false, 6), (int)UWLockRules.Outcome.Failed);
            Check.Bool("locks: ... and the lock stays locked", state.IsLocked, true);
            Check.Int("locks: the fitting key unlocks a kept lock",
                (int)Session.LockRules.Unlock(state, null, null, false, 5), (int)UWLockRules.Outcome.Unlocked);
            Check.Bool("locks: ... which stays on the door, unlocked", state.HasLock && !state.IsLocked, true);
            Check.Int("locks: the key on an open door does nothing",
                (int)Session.LockRules.Unlock(state, null, null, true, 5), (int)UWLockRules.Outcome.NotLocked);
            Check.Int("locks: the key on a closed unlocked door locks it again",
                (int)Session.LockRules.Unlock(state, null, null, false, 5), (int)UWLockRules.Outcome.Locked);
            Check.Bool("locks: ... locked", state.IsLocked, true);
            Check.Int("locks: a wrong key cannot lock",
                (int)Session.LockRules.Unlock(MakeDoorLock(5, 2, false, true, out door), null, null, false, 6), (int)UWLockRules.Outcome.Failed);
            Check.Int("locks: a lock of id 0 takes no key",
                (int)Session.LockRules.Unlock(MakeDoorLock(0, 2, true, true, out door), null, null, false, 0), (int)UWLockRules.Outcome.Failed);

            Check.Int("locks: a non-key is no key for ToggleWithKey",
                Session.LockRules.ToggleWithKey(MakeDoorLock(5, 2, true, true, out door), null, null, false, new UWObject(1)), -1);
            Check.Bool("locks: ToggleWithKey with a key gives a message line",
                Session.LockRules.ToggleWithKey(MakeDoorLock(5, 2, true, true, out door), null, null, false, MakeKey(5)) >= 0, true);

            // Picking: difficulty 15 never, 14 only from skill 31, else a skill check against three
            // times the difficulty.
            UWLockRules.PickResult pick = Session.LockRules.PickLock(MakeDoorLock(5, 15, true, true, out door), null, null, 200);

            Check.Bool("pick: difficulty 15 cannot be picked", pick.Unlocked, false);
            Check.Int("pick: ... message 121", pick.MessageIndex, 121);
            Check.Bool("pick: difficulty 14 needs skill 31",
                Session.LockRules.PickLock(MakeDoorLock(5, 14, true, true, out door), null, null, 30).Unlocked, false);

            Session.Random.Use(new FixedRandomSource(false));
            pick = Session.LockRules.PickLock(MakeDoorLock(5, 2, true, true, out door), null, null, 50);
            Check.Bool("pick: skill 50 against difficulty 2 (score 44 on the lowest roll) opens it", pick.Unlocked, true);
            Check.Int("pick: ... message 122", pick.MessageIndex, 122);
            Check.Bool("pick: skill 6 against difficulty 2 (score 0 on the lowest roll) fails",
                Session.LockRules.PickLock(MakeDoorLock(5, 2, true, true, out door), null, null, 6).Unlocked, false);
            Session.Random.Use(new FixedRandomSource(true));
            Check.Bool("pick: ... but on the highest roll (score 30) it opens",
                Session.LockRules.PickLock(MakeDoorLock(5, 2, true, true, out door), null, null, 6).Unlocked, true);
            Session.Random.Use(null);

            pick = Session.LockRules.PickLock(MakeDoorLock(5, 2, false, true, out door), null, null, 50);
            Check.Int("pick: an unlocked lock answers 123", pick.MessageIndex, UWLockRules.NotLockedMessage);
            Check.Int("pick: no lock answers 4", Session.LockRules.PickLock(new UWLockState(), null, null, 50).MessageIndex, 4);

            Session.Random.Use(new FixedRandomSource(false));
            Check.Int("spell: Unlock picks with skill 45, message 271",
                Session.LockRules.CastUnlock(MakeDoorLock(5, 2, true, true, out door), null, null), 271);
            Check.Int("spell: ... and has no effect on difficulty 15",
                Session.LockRules.CastUnlock(MakeDoorLock(5, 15, true, true, out door), null, null), UWStringIds.SpellNoEffectMessage);
            Session.Random.Use(null);

            // A chest: the lock lies in its contents and goes with the keep bit cleared.
            UWObject chest = new UWObject((ushort)UWObjectMechanics.ChestObjectId);

            UWObject chestLock = new UWObject((ushort)UWObjectMechanics.LockObjectId) { Quantity = 7, Flags = 1 };
            chest.Contents.Add(chestLock);

            Check.Bool("chest: the lock is found in the chain",
                UWLockRules.FindLock(chest) == chestLock, true);
            Check.Int("chest: the fitting key unlocks",
                (int)Session.LockRules.Unlock(null, chest, chestLock, false, 7), (int)UWLockRules.Outcome.Unlocked);
            Check.Bool("chest: ... and the lock without its keep bit is gone from the chest", chest.Contents.Contains(chestLock), false);

            chestLock = new UWObject((ushort)UWObjectMechanics.LockObjectId) { Quantity = 7, Flags = 3 };
            chest.Contents.Add(chestLock);
            Session.LockRules.Unlock(null, chest, chestLock, false, 7);
            Check.Bool("chest: a kept lock stays, unlocked",
                chest.Contents.Contains(chestLock) && !UWObjectMechanics.IsLockLocked(chestLock), true);
        }

        // ------------------------------------------------- eating

        /// <summary>UWItemUse.TryEat: a stack is not eaten (message 120), a single piece is.</summary>
        private void CheckEating(DataImport data)
        {
            Check.Group("Eating (UWItemUse.TryEat: a stack is refused, a piece is eaten)");

            FakeVitalsHost vitalsHost = new FakeVitalsHost();
            UWPlayerVitals vitals = WoundedVitals(vitalsHost);
            RecordingUsePort port = new RecordingUsePort();
            UWInventoryModel inventory = new UWInventoryModel(() => data, () => null, Session);
            UWObject fish = Stack(MeatObjectId, 5);

            port.Register(Session);
            inventory.PickUpToCursor(fish);

            Check.Bool("eat: a stack of five is handled", Session.ItemUse.TryEat(fish, data, vitals, inventory, UWUsedFrom.Pointer), true);
            Check.Str("eat: ... with 'You can only use those individually' (120)", LogOf(port), "[say 120]");
            Check.Int("eat: ... the stack untouched", inventory.CursorItem == fish ? fish.StackCount : -1, 5);

            UWObject piece = Stack(MeatObjectId, 1);
            int hungerBefore = vitals.Needs.Hunger;

            port.Log.Clear();
            inventory.TakeCursorItem();
            inventory.PickUpToCursor(piece);

            Check.Bool("eat: a single piece of meat is eaten", Session.ItemUse.TryEat(piece, data, vitals, inventory, UWUsedFrom.Pointer), true);
            Check.Bool("eat: ... and gone from the pointer or refused as too full, never silent",
                inventory.CursorItem == null || port.Log.Count > 0, true);
            Check.Bool("eat: ... the hunger did not drop", vitals.Needs.Hunger >= hungerBefore, true);
            Check.Bool("eat: a helmet is not eaten", Session.ItemUse.TryEat(new UWObject(0x21), data, vitals, inventory, UWUsedFrom.Pointer), false);
            RecordingUsePort.Remove(Session);
        }
    }
}
