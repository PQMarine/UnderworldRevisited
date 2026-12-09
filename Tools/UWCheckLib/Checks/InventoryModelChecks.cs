using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The inventory model (UWInventoryModel): carrying, splitting, consuming, putting away, the
    /// nested bags and combining - moved out of InventoryRuleChecks unchanged.
    /// </summary>
    public static partial class SelfChecks
    {
        private static UWObject fStack(int piId, int piCount)
        {
            return new UWObject((ushort)piId) { HasQuantity = true, Quantity = (ushort)piCount };
        }

        /// <summary>UWInventoryModel: carrying with a count, splitting a stack to the pointer,
        /// consuming one piece, removing, and the modern put-away.</summary>
        private static void fCheckInventoryModel(DataImport pOData)
        {
            Check.Group("Inventory model (CanCarry, TakeFromStack, TryConsumeOne, RemoveItem, DropCursorItemAnywhere)");

            UWCommonObjectProperties lOProperties = pOData.CommonObjectProperties;

            if (lOProperties == null || pOData.Session.PlayerState.Record.CharacterUw1 == null)
            {
                Check.Fail("inventory model", "no COMOBJ.DAT or no player");

                return;
            }

            // The template PLAYER.DAT carries no capacity (0x4C is 0 there); a character with 400
            // tenth-stones stands in for the check. The runner reloads the game state afterwards.
            byte[] lyPlain = (byte[])pOData.Session.PlayerState.Record.CharacterUw1.PlainBytes.Clone();

            UWBinary.Write16(lyPlain, 0x4C, 400);
            pOData.ReplaceInitialPlayer(UWPlayerData.FromPlain(lyPlain));

            UWInventoryModel lOModel = new UWInventoryModel(() => pOData, () => null);
            int liStone = UWObjectMechanics.SlingStoneObjectId;
            int liCapacity = pOData.Session.PlayerState.Record.CharacterUw1.MaxWeight - lOModel.GetCarriedTenthStones(lOProperties);
            UWCommonObjectProperties.Entry lOEntry;

            Check.Bool("carry: the template player can carry something", liCapacity > 0, true);
            Check.Bool("carry: the sling stone has a mass", lOProperties.TryGet(liStone, out lOEntry) && lOEntry.MassTenthStones > 0, true);

            int liMass = lOEntry.MassTenthStones;
            int liTooMany = (liCapacity / liMass) + 2;
            UWObject lOHeap = fStack(liStone, liTooMany);

            Check.Bool("carry: a heap heavier than the capacity is refused", lOModel.CanCarry(lOHeap), false);
            Check.Bool("carry: one stone of it is not", lOModel.CanCarry(lOHeap, 1), true);
            Check.Bool("carry: a count above the stack weighs the whole stack",
                lOModel.CanCarry(lOHeap, liTooMany + 5), false);
            Check.Bool("carry: exactly the capacity fits", lOModel.CanCarry(fStack(liStone, liCapacity / liMass)), true);
            Check.Bool("carry: nothing is refused without an item", lOModel.CanCarry(null), true);

            // ItemWeight (INVDATA.C): mass times the raw count, so a count of 0 weighs nothing
            // (C10, decided 2026-10-15); a special link weighs one piece.
            Check.Int("weight: a stack of three stones weighs three", UWInventoryWeight.GetItemTenthStones(fStack(liStone, 3),
                lOProperties), 3 * liMass);
            Check.Int("weight: a stack with a count of 0 weighs nothing", UWInventoryWeight.GetItemTenthStones(fStack(liStone, 0),
                lOProperties), 0);
            Check.Int("weight: a special link weighs one piece", UWInventoryWeight.GetItemTenthStones(
                fStack(liStone, UWStackRules.SpecialPropertyThreshold + 5), lOProperties), liMass);

            // Splitting: part of the stack goes to the pointer, the stack keeps the rest.
            UWObject lOFive = fStack(liStone, 5);
            lOModel.Backpack[0] = lOFive;

            Check.Bool("split: two of five go to the pointer", lOModel.TakeFromStack(lOFive, 2), true);
            Check.Int("split: ... the pointer holds two", lOModel.CursorItem != null ? UWStackRules.Count(lOModel.CursorItem) : -1, 2);
            Check.Int("split: ... three stay", UWStackRules.Count(lOFive), 3);
            Check.Bool("split: ... the stack stays in its place", lOModel.Backpack[0] == lOFive, true);
            lOModel.TakeCursorItem();
            Check.Bool("split: the whole stack does not split", lOModel.TakeFromStack(lOFive, 3), false);
            Check.Bool("split: nor more than it has", lOModel.TakeFromStack(lOFive, 4), false);
            Check.Bool("split: nor a count of zero", lOModel.TakeFromStack(lOFive, 0), false);

            UWObject lOEnchanted = new UWObject(0x20) { Quantity = 719 };
            Check.Bool("split: a special property is one piece and never splits", lOModel.TakeFromStack(lOEnchanted, 1), false);

            // Consuming: a stack loses one, a single piece leaves its place, a special property goes whole.
            Check.Bool("consume: one of three", lOModel.TryConsumeOne(lOFive), true);
            Check.Int("consume: ... two stay", UWStackRules.Count(lOFive), 2);
            lOFive.Quantity = 1;
            Check.Bool("consume: the last piece leaves the backpack", lOModel.TryConsumeOne(lOFive), true);
            Check.Bool("consume: ... slot empty", lOModel.Backpack[0] == null, true);
            lOModel.Backpack[1] = lOEnchanted;
            Check.Bool("consume: enchanted armour goes whole", lOModel.TryConsumeOne(lOEnchanted), true);
            Check.Bool("consume: ... slot empty, the link field untouched", lOModel.Backpack[1] == null && lOEnchanted.Quantity == 719, true);
            Check.Bool("consume: nothing happens to a thing that is not carried", lOModel.TryConsumeOne(new UWObject(1)), false);

            UWObject lODagger = new UWObject(1);
            lOModel.Backpack[2] = lODagger;
            Check.Bool("remove: a backpack item", lOModel.RemoveItem(lODagger), true);
            Check.Bool("remove: ... gone", lOModel.Backpack[2] == null, true);
            Check.Bool("remove: not twice", lOModel.RemoveItem(lODagger), false);

            // The modern put-away: onto a matching stack, else a free place.
            UWModelReset(lOModel);
            lOModel.Backpack[3] = fStack(liStone, 3);
            lOModel.BeginDragFromExternal(fStack(liStone, 2));
            Check.Bool("put away: two stones join the three", lOModel.DropCursorItemAnywhere(), true);
            Check.Int("put away: ... five", UWStackRules.Count(lOModel.Backpack[3]), 5);
            Check.Bool("put away: ... the pointer is empty", lOModel.CursorItem == null, true);

            lOModel.Backpack[3].Quantity = (ushort)UWStackRules.MaxStackCount;
            lOModel.BeginDragFromExternal(fStack(liStone, 2));
            Check.Bool("put away: a full stack of 511 does not take two more", lOModel.DropCursorItemAnywhere(), true);
            Check.Int("put away: ... the stack stays at 511", UWStackRules.Count(lOModel.Backpack[3]), UWStackRules.MaxStackCount);
            Check.Bool("put away: ... the two lie in the first free place", lOModel.Backpack[0] != null && UWStackRules.Count(lOModel.Backpack[0]) == 2, true);

            UWModelReset(lOModel);

            for (int liSlot = 0; liSlot < lOModel.Backpack.Length; liSlot++)
                lOModel.Backpack[liSlot] = new UWObject(1);

            Check.Bool("put away: a full backpack without bags takes nothing", lOModel.TryStoreAnywhere(new UWObject(2)), false);
            Check.Bool("put away: ... and the pointer is empty again", lOModel.CursorItem == null, true);
            Check.Bool("put away: a free place takes the thing", fFreeSlot(lOModel, 4) && lOModel.TryStoreAnywhere(lODagger), true);
            Check.Bool("put away: ... in that place", lOModel.Backpack[4] == lODagger, true);

            fCheckCombining(pOData, lOModel);
            fCheckDropOnEquippedBag(lOModel);
            fCheckNestedBags(pOData, lOModel);
            fCheckCarriedLightPlace(pOData, lOModel);
        }

        /// <summary>
        /// WHERE THE CARRIED LIGHT BURNS (per user 2026-12-05, the Remastered light shines from that side): the carried
        /// light's announcement names the hand place of the light the search picks - the brightest, of equally bright
        /// ones the first in the original's order (right shoulder, left shoulder, right hand, left hand) -, none for a
        /// light on the pointer, which counts first, and the character's handedness.
        /// </summary>
        private static void fCheckCarriedLightPlace(DataImport pOData, UWInventoryModel pOModel)
        {
            UWInventoryModel.CarriedLight lOSeen = default;
            Action<UWInventoryModel.CarriedLight> lFSeen = pOLight => lOSeen = pOLight;
            int liTorch = UWObjectIds.Torch + UWObjectIds.LitLightOffset;
            int liLantern = UWObjectIds.Lantern + UWObjectIds.LitLightOffset;
            int liLeftHand = (int)UWArmorItemMap.BodySlot.LeftHandSlot;
            int liRightShoulder = (int)UWArmorItemMap.BodySlot.RightOffHandSlot;
            int liRightHand = (int)UWArmorItemMap.BodySlot.RightHandSlot;

            UWModelReset(pOModel);
            pOModel.CarriedLightChanged += lFSeen;

            pOModel.EquipSlots[liLeftHand] = new UWObject((ushort)liTorch);
            pOModel.ApplyCarriedLight();
            Check.Str("light place: a torch in the left hand", lOSeen.ObjectId + " " + lOSeen.Slot + " left " + lOSeen.IsInLeftPlace,
                liTorch + " LeftHandSlot left True");

            pOModel.EquipSlots[liRightShoulder] = new UWObject((ushort)liTorch);
            pOModel.ApplyCarriedLight();
            Check.Str("light place: two torches, the right shoulder first in the original's order", lOSeen.Slot + " left " + lOSeen.IsInLeftPlace,
                "RightOffHandSlot left False");

            UWObjectProperties lOProperties = pOData.ObjectProperties;
            int liTorchLight = lOProperties != null ? lOProperties.GetLightBrightness(liTorch) : 0;
            int liLanternLight = lOProperties != null ? lOProperties.GetLightBrightness(liLantern) : 0;

            if (liLanternLight != liTorchLight)
            {
                pOModel.EquipSlots[liRightShoulder] = null;
                pOModel.EquipSlots[liRightHand] = new UWObject((ushort)liLantern);
                pOModel.ApplyCarriedLight();
                Check.Str("light place: the brighter of a lantern and a torch, wherever it lies",
                    lOSeen.Slot.ToString(), liLanternLight > liTorchLight ? "RightHandSlot" : "LeftHandSlot");
            }

            // The brighter of the two on the pointer: as bright as the brightest in a hand, it counts first.
            int liBrighter = liLanternLight > liTorchLight ? liLantern : liTorch;

            pOModel.IsLeftHanded = true;
            pOModel.BeginDragFromExternal(new UWObject((ushort)liBrighter));
            pOModel.ApplyCarriedLight();
            Check.Str("light place: a burning light on the pointer counts first, no hand place, the handedness told",
                lOSeen.ObjectId + " " + (lOSeen.Slot.HasValue ? lOSeen.Slot.ToString() : "none") + " pointer " + lOSeen.IsOnPointer + " left-handed " + lOSeen.IsLeftHanded,
                liBrighter + " none pointer True left-handed True");

            pOModel.CarriedLightChanged -= lFSeen;
            pOModel.IsLeftHanded = false;

            for (int liSlot = 0; liSlot < pOModel.EquipSlots.Length; liSlot++)
                pOModel.EquipSlots[liSlot] = null;

            UWModelReset(pOModel);
            pOModel.ApplyCarriedLight();
        }

        /// <summary>ItemFitsSlot's loop over the open bags (A43, 2026-10-15): a box inside a full
        /// sack takes nothing more, though the box itself has room - "The box is too full.".</summary>
        private static void fCheckNestedBags(DataImport pOData, UWInventoryModel pOModel)
        {
            int liOuter = -1;
            int liInner = -1;
            int liOuterCapacity = 0;

            for (int liId = 0x80; liId <= 0x8F; liId++)
            {
                if (liId == UWObjectMechanics.RuneBagId || pOData.ObjectClassProperties == null
                    || !pOData.ObjectClassProperties.TryGetContainer(liId, out UWObjectClassProperties.Container lOEntry))
                    continue;

                if (liOuter < 0 && lOEntry.CapacityTenthStones > 0 && lOEntry.ObjectMask == UWObjectClassProperties.ContainerMaskAll)
                {
                    liOuter = liId;
                    liOuterCapacity = lOEntry.CapacityTenthStones;
                }
                else if (liInner < 0 && liOuter >= 0 && lOEntry.ObjectMask == UWObjectClassProperties.ContainerMaskAll)
                {
                    liInner = liId;
                }
            }

            UWCommonObjectProperties lOProperties = pOData.CommonObjectProperties;
            int liStone = UWObjectMechanics.SlingStoneObjectId;
            int liStoneMass = lOProperties != null && lOProperties.TryGet(liStone, out UWCommonObjectProperties.Entry lOStone)
                ? lOStone.MassTenthStones : 0;

            fExpectBool("nested bags: two plain containers and a stone with a mass", liOuter >= 0 && liInner >= 0 && liStoneMass > 0, true);

            if (liOuter < 0 || liInner < 0 || liStoneMass <= 0)
                return;

            UWModelReset(pOModel);

            UWObject lOInner = fBag(liInner);
            int liInnerWeight = UWInventoryWeight.GetItemTenthStones(lOInner, lOProperties);
            int liFill = (liOuterCapacity - liInnerWeight) / liStoneMass;
            UWObject lOOuter = fBag(liOuter);

            lOOuter.Contents.Add(lOInner);
            lOOuter.Contents.Add(fStack(liStone, liFill));

            pOModel.Backpack[0] = lOOuter;
            pOModel.BeginDragFromExternal(fStack(liStone, 1));

            Check.Bool("nested bags: the full sack refuses a stone dropped into the box inside it",
                pOModel.DropCursorItemInContainerAt(lOInner, 0), false);
            Check.Bool("nested bags: ... naming the box", pOModel.LastContainerRejection == UWContainerCapacity.ResultEnum.TooHeavy
                && pOModel.LastContainerRejectionContainer == lOInner, true);
            Check.Bool("nested bags: ... dropped onto the box in the sack's slot too",
                pOModel.DropCursorItemInContainerAt(lOOuter, 0), false);

            lOOuter.Contents.RemoveAt(1);

            Check.Bool("nested bags: with the sack emptied the box takes it", pOModel.DropCursorItemInContainerAt(lOInner, 0), true);

            fCheckNestedPutAway(pOModel, lOProperties, liInner, liOuter, liOuterCapacity, liStone, liStoneMass);
            UWModelReset(pOModel);
        }

        /// <summary>Issue 13: the modern put-away (the E key) asks the bags around a bag too. A full sack in the
        /// first place of a full backpack, a box inside it with room of its own.</summary>
        private static void fCheckNestedPutAway(UWInventoryModel pOModel, UWCommonObjectProperties pOProperties, int piInner, int piOuter,
            int piOuterCapacity, int piStone, int piStoneMass)
        {
            UWModelReset(pOModel);

            UWObject lOInner = fBag(piInner);
            UWObject lOOuter = fBag(piOuter);
            int liFill = (piOuterCapacity - UWInventoryWeight.GetItemTenthStones(lOInner, pOProperties)) / piStoneMass;

            lOOuter.Contents.Add(lOInner);
            lOOuter.Contents.Add(fStack(piStone, liFill));
            pOModel.Backpack[0] = lOOuter;

            for (int liSlot = 1; liSlot < pOModel.Backpack.Length; liSlot++)
                pOModel.Backpack[liSlot] = new UWObject(1);

            Check.Bool("nested put-away: the box in the full sack takes no stone", pOModel.TryStoreAnywhere(fStack(piStone, 1)), false);
            Check.Int("nested put-away: ... the box stays empty", lOInner.Contents.Count, 0);
            Check.Bool("nested put-away: ... the pointer is empty again", pOModel.CursorItem == null, true);

            // A stack waiting in the box takes the other road, the matching stacks first.
            lOOuter.Contents.RemoveAt(1);
            lOInner.Contents.Add(fStack(piStone, liFill));

            Check.Bool("nested put-away: a stack in the box of a full sack takes no stone either", pOModel.TryStoreAnywhere(fStack(piStone, 1)), false);
            Check.Int("nested put-away: ... the stack stays as it was", UWStackRules.Count(lOInner.Contents[0]), liFill);

            // With room in both the box takes it: the check must not close the bags.
            lOInner.Contents.Clear();

            Check.Bool("nested put-away: with room in both the box or the sack takes it", pOModel.TryStoreAnywhere(fStack(piStone, 1)), true);
        }

        /// <summary>AddToOccupiedSlot (A36, 2026-10-15): a bag on a shoulder or in a hand takes
        /// what is dropped onto it; putting a piece ON (the modern equip) swaps instead.</summary>
        private static void fCheckDropOnEquippedBag(UWInventoryModel pOModel)
        {
            UWModelReset(pOModel);

            UWObject lOSack = fBag(0x80);
            UWObject lOApple = new UWObject(0xB4);

            pOModel.EquipSlots[(int)UWArmorItemMap.BodySlot.RightOffHandSlot] = lOSack;
            pOModel.BeginDragFromExternal(lOApple);

            Check.Bool("bag on a shoulder: the apple goes in",
                pOModel.DropCursorItemInEquip(UWArmorItemMap.BodySlot.RightOffHandSlot), true);
            Check.Bool("bag on a shoulder: ... the sack stays, the pointer is empty, the apple inside",
                pOModel.EquipSlots[(int)UWArmorItemMap.BodySlot.RightOffHandSlot] == lOSack && pOModel.CursorItem == null
                && lOSack.Contents.Contains(lOApple), true);

            UWObject lOTorch = new UWObject((ushort)UWObjectMechanics.TorchObjectId);

            pOModel.BeginDragFromExternal(lOTorch);
            pOModel.DropCursorItemInEquip(UWArmorItemMap.BodySlot.RightOffHandSlot, false);

            Check.Bool("bag on a shoulder: putting a piece on swaps it", pOModel.EquipSlots[(int)UWArmorItemMap.BodySlot.RightOffHandSlot]
                == lOTorch && pOModel.CursorItem == lOSack, true);

            pOModel.EquipSlots[(int)UWArmorItemMap.BodySlot.RightOffHandSlot] = null;
            UWModelReset(pOModel);

            // The open bag's icon when it is the outermost (A44): a full pack refuses at once, even
            // with a matching stack in it; with a place free a stack in a hand takes it too.
            int liStone = UWObjectMechanics.SlingStoneObjectId;
            UWObject lOPackStones = fStack(liStone, 3);

            for (int liSlot = 0; liSlot < pOModel.Backpack.Length; liSlot++)
                pOModel.Backpack[liSlot] = new UWObject(1);

            pOModel.Backpack[0] = lOPackStones;
            pOModel.BeginDragFromExternal(fStack(liStone, 2));

            Check.Bool("bag icon: a full pack refuses, matching stack or not", pOModel.DropCursorItemInFirstFreeBackpackSlot(), false);
            Check.Int("bag icon: ... the stack keeps its three", UWStackRules.Count(lOPackStones), 3);

            pOModel.Backpack[5] = null;
            pOModel.Backpack[0] = null;

            UWObject lOHandStones = fStack(liStone, 4);

            pOModel.EquipSlots[(int)UWArmorItemMap.BodySlot.LeftOffHandSlot] = lOHandStones;

            Check.Bool("bag icon: with a place free the stack in a hand takes them", pOModel.DropCursorItemInFirstFreeBackpackSlot(), true);
            Check.Int("bag icon: ... six in the hand", UWStackRules.Count(lOHandStones), 6);

            pOModel.EquipSlots[(int)UWArmorItemMap.BodySlot.LeftOffHandSlot] = null;
            UWModelReset(pOModel);
        }

        /// <summary>AddToOccupiedSlot's combining (A37, 2026-10-15): a NEW object of quality 40, the
        /// pointer item's place taken by it when that is used up, a stack or a thing holding
        /// something refused.</summary>
        private static void fCheckCombining(DataImport pOData, UWInventoryModel pOModel)
        {
            UWObjectCombining.Rule lOBoth = default;
            UWObjectCombining.Rule lOKeeps = default;
            bool lbBoth = false;
            bool lbKeeps = false;

            foreach (UWObjectCombining.Rule lORule in pOData.ObjectCombining.Rules)
            {
                if (!lbBoth && lORule.FirstIsConsumed && lORule.SecondIsConsumed)
                {
                    lOBoth = lORule;
                    lbBoth = true;
                }

                if (!lbKeeps && lORule.FirstIsConsumed != lORule.SecondIsConsumed)
                {
                    lOKeeps = lORule;
                    lbKeeps = true;
                }
            }

            Check.Bool("combine: CMB.DAT has a rule using up both and one keeping one", lbBoth && lbKeeps, true);

            if (!lbBoth || !lbKeeps)
                return;

            UWModelReset(pOModel);

            UWObject lOFirst = new UWObject((ushort)lOBoth.FirstObjectId) { Quality = 9 };
            pOModel.Backpack[1] = new UWObject((ushort)lOBoth.SecondObjectId) { Quality = 9 };
            pOModel.BeginDragFromExternal(lOFirst);

            Check.Bool("combine: both used up", pOModel.DropCursorItemInBackpack(1), true);
            Check.Bool("combine: ... the result is a new object on the pointer", pOModel.CursorItem != null
                && pOModel.CursorItem != lOFirst && pOModel.CursorItem.ID == lOBoth.ResultObjectId, true);
            Check.Int("combine: ... of CreateObj's quality 40", pOModel.CursorItem != null ? pOModel.CursorItem.Quality : -1, 40);
            Check.Bool("combine: ... and the place is empty", pOModel.Backpack[1] == null, true);

            // The rule keeping one side: the kept one at the pointer, the used-up one in the place,
            // so the result takes that place.
            UWModelReset(pOModel);

            int liKept = lOKeeps.FirstIsConsumed ? lOKeeps.SecondObjectId : lOKeeps.FirstObjectId;
            int liUsed = lOKeeps.FirstIsConsumed ? lOKeeps.FirstObjectId : lOKeeps.SecondObjectId;
            UWObject lOKeptItem = new UWObject((ushort)liKept);

            pOModel.Backpack[2] = new UWObject((ushort)liUsed);
            pOModel.BeginDragFromExternal(lOKeptItem);

            Check.Bool("combine: one kept", pOModel.DropCursorItemInBackpack(2), true);
            Check.Bool("combine: ... the kept one stays at the pointer", pOModel.CursorItem == lOKeptItem, true);
            Check.Bool("combine: ... the result takes the used-up one's place", pOModel.Backpack[2] != null
                && pOModel.Backpack[2].ID == lOKeeps.ResultObjectId, true);

            // A stack of two is refused (ObjsBeCombinable) - the drop swaps instead.
            UWModelReset(pOModel);

            UWObject lOStack = new UWObject((ushort)liUsed) { HasQuantity = true, Quantity = 2 };
            UWObject lOKept = new UWObject((ushort)liKept);

            pOModel.Backpack[2] = lOStack;
            pOModel.BeginDragFromExternal(lOKept);
            pOModel.DropCursorItemInBackpack(2);

            Check.Bool("combine: a stack of two is refused, the two swap", pOModel.Backpack[2] == lOKept
                && pOModel.CursorItem == lOStack && UWStackRules.Count(lOStack) == 2, true);

            UWModelReset(pOModel);
        }

        private static void UWModelReset(UWInventoryModel pOModel)
        {
            for (int liSlot = 0; liSlot < pOModel.Backpack.Length; liSlot++)
                pOModel.Backpack[liSlot] = null;

            pOModel.TakeCursorItem();
        }

        private static bool fFreeSlot(UWInventoryModel pOModel, int piSlot)
        {
            pOModel.Backpack[piSlot] = null;

            return true;
        }

        /// <summary>
        /// A BAG IN A BAG TAKEN FROM THE WORLD (2026-11-05, a forum report reproduced by the user:
        /// the stew's ingredients in a bowl in a sack became a mist cloud of level 2). The sack is
        /// picked up on one level with the bowl inside unopened; on another level the bowl is
        /// opened. Its things must be its own, not what lies at the same place of the other
        /// level's list.
        /// </summary>
        private static void fCheckNestedPickUp(DataImport pOData)
        {
            Check.Group("Nested pick-up (a container in a picked-up container keeps its things across a level change)");

            if (pOData.Levels == null || pOData.Levels.Count < 2 || pOData.Levels[0].Masterlist == null || pOData.Levels[1].Masterlist == null)
            {
                Check.Fail("nested pick-up", "two levels are needed");

                return;
            }

            List<UWObject> lOFirst = pOData.Levels[0].Masterlist;
            List<UWObject> lOSecond = pOData.Levels[1].Masterlist;

            // Three new places at the end of both lists: sack, bowl and a dead rotworm on the first
            // level, a lever where the rotworm lies on the second.
            int liAt = System.Math.Max(lOFirst.Count, lOSecond.Count);

            while (lOFirst.Count < liAt + 3)
                lOFirst.Add(null);

            while (lOSecond.Count < liAt + 3)
                lOSecond.Add(null);

            UWObject lOSack = new UWObject(0x80) { Quantity = (ushort)(liAt + 1) };
            UWObject lOBowl = new UWObject(UWStewRules.BowlObjectId) { Quantity = (ushort)(liAt + 2) };
            UWObject lOWorm = new UWObject(0xD9);

            lOFirst[liAt] = lOSack;
            lOFirst[liAt + 1] = lOBowl;
            lOFirst[liAt + 2] = lOWorm;
            lOSecond[liAt + 2] = new UWObject(0x175);

            UWLevel lOCurrent = pOData.Levels[0];
            UWInventoryModel lOModel = new UWInventoryModel(() => pOData, () => lOCurrent);

            lOModel.PickUpToCursor(lOSack);

            Check.Bool("the sack's things came along", lOSack.Contents != null && lOSack.Contents.Count == 1 && lOSack.Contents[0] == lOBowl, true);
            Check.Bool("the bowl's things came along at once, not on opening", lOBowl.Contents != null, true);

            // The level changes; the bowl is opened there (as UWInventoryModel resolves a container
            // it opens, against the level of the moment).
            lOCurrent = pOData.Levels[1];
            lOBowl.EnsureContentsLoaded(lOCurrent.Masterlist);

            Check.Bool("on the other level the bowl still holds the rotworm, not that level's lever",
                lOBowl.Contents != null && lOBowl.Contents.Count == 1 && lOBowl.Contents[0] == lOWorm, true);

            // The same through a gift (GiveToPlayer: a partner's trade, a conversation's gift).
            UWObject lOGiftSack = new UWObject(0x80) { Quantity = (ushort)(liAt + 1) };
            UWObject lOGiftBowl = new UWObject(UWStewRules.BowlObjectId) { Quantity = (ushort)(liAt + 2) };

            lOFirst[liAt] = lOGiftSack;
            lOFirst[liAt + 1] = lOGiftBowl;
            lOCurrent = pOData.Levels[0];

            UWInventoryModel lOGifted = new UWInventoryModel(() => pOData, () => lOCurrent);

            lOGifted.GiveToPlayer(lOGiftSack, false);

            Check.Bool("a gift's bag in the bag is resolved at once", lOGiftBowl.Contents != null && lOGiftBowl.Contents.Count == 1
                && lOGiftBowl.Contents[0] == lOWorm, true);
        }
    }
}
