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
    public sealed partial class SelfChecks
    {
        private static UWObject Stack(int id, int count)
        {
            return new UWObject((ushort)id) { HasQuantity = true, Quantity = (ushort)count };
        }

        /// <summary>UWInventoryModel: carrying with a count, splitting a stack to the pointer,
        /// consuming one piece, removing, and the modern put-away.</summary>
        private void CheckInventoryModel(DataImport data)
        {
            Check.Group("Inventory model (CanCarry, TakeFromStack, TryConsumeOne, RemoveItem, DropCursorItemAnywhere)");

            UWCommonObjectProperties properties = data.GameData.CommonObjectProperties;

            if (properties == null || data.Session.PlayerState.Record.FileUw1 == null)
            {
                Check.Fail("inventory model", "no COMOBJ.DAT or no player");

                return;
            }

            // The template PLAYER.DAT carries no capacity (0x4C is 0 there); a character with 400
            // tenth-stones stands in for the check. The runner reloads the game state afterwards.
            UWPlayerRecordUw1 strong = UWPlayerRecordUw1.FromPlain(data.Session.PlayerState.Record.FileUw1.ToPlain());

            UWBinary.Write16(strong.Record, UWPlayerRecordLayout.MaxWeight, 400);
            data.Session.PlayerState.Record.Replace(strong);

            UWInventoryModel model = new UWInventoryModel(() => data, () => null, Session);
            int stone = UWObjectMechanics.SlingStoneObjectId;
            int capacity = data.Session.PlayerState.Record.FileUw1.MaxWeight - model.GetCarriedTenthStones();
            UWCommonObjectProperties.Entry entry;

            Check.Bool("carry: the template player can carry something", capacity > 0, true);
            Check.Bool("carry: the sling stone has a mass", properties.TryGet(stone, out entry) && entry.MassTenthStones > 0, true);

            int mass = entry.MassTenthStones;
            int tooMany = (capacity / mass) + 2;
            UWObject heap = Stack(stone, tooMany);

            Check.Bool("carry: a heap heavier than the capacity is refused", model.CanCarry(heap), false);
            Check.Bool("carry: one stone of it is not", model.CanCarry(heap, 1), true);
            Check.Bool("carry: a count above the stack weighs the whole stack",
                model.CanCarry(heap, tooMany + 5), false);
            Check.Bool("carry: exactly the capacity fits", model.CanCarry(Stack(stone, capacity / mass)), true);
            Check.Bool("carry: nothing is refused without an item", model.CanCarry(null), true);

            // ItemWeight (INVDATA.C): mass times the raw count, so a count of 0 weighs nothing;
            // a special link weighs one piece.
            Check.Int("weight: a stack of three stones weighs three", properties.WeighTenthStones(Stack(stone, 3)), 3 * mass);
            Check.Int("weight: a stack with a count of 0 weighs nothing", properties.WeighTenthStones(Stack(stone, 0)), 0);
            Check.Int("weight: a special link weighs one piece", properties.WeighTenthStones(Stack(stone, UWObject.SpecialPropertyThreshold + 5)), mass);

            // Splitting: part of the stack goes to the pointer, the stack keeps the rest.
            UWObject five = Stack(stone, 5);
            model.Backpack[0] = five;

            Check.Bool("split: two of five go to the pointer", model.TakeFromStack(five, 2), true);
            Check.Int("split: ... the pointer holds two", model.CursorItem != null ? model.CursorItem.StackCount : -1, 2);
            Check.Int("split: ... three stay", five.StackCount, 3);
            Check.Bool("split: ... the stack stays in its place", model.Backpack[0] == five, true);
            model.TakeCursorItem();
            Check.Bool("split: the whole stack does not split", model.TakeFromStack(five, 3), false);
            Check.Bool("split: nor more than it has", model.TakeFromStack(five, 4), false);
            Check.Bool("split: nor a count of zero", model.TakeFromStack(five, 0), false);

            UWObject enchanted = new UWObject(0x20) { Quantity = 719 };
            Check.Bool("split: a special property is one piece and never splits", model.TakeFromStack(enchanted, 1), false);

            // Consuming: a stack loses one, a single piece leaves its place, a special property goes whole.
            Check.Bool("consume: one of three", model.TryConsumeOne(five), true);
            Check.Int("consume: ... two stay", five.StackCount, 2);
            five.Quantity = 1;
            Check.Bool("consume: the last piece leaves the backpack", model.TryConsumeOne(five), true);
            Check.Bool("consume: ... slot empty", model.Backpack[0] == null, true);
            model.Backpack[1] = enchanted;
            Check.Bool("consume: enchanted armour goes whole", model.TryConsumeOne(enchanted), true);
            Check.Bool("consume: ... slot empty, the link field untouched", model.Backpack[1] == null && enchanted.Quantity == 719, true);
            Check.Bool("consume: nothing happens to a thing that is not carried", model.TryConsumeOne(new UWObject(1)), false);

            UWObject dagger = new UWObject(1);
            model.Backpack[2] = dagger;
            Check.Bool("remove: a backpack item", model.RemoveItem(dagger), true);
            Check.Bool("remove: ... gone", model.Backpack[2] == null, true);
            Check.Bool("remove: not twice", model.RemoveItem(dagger), false);

            // The modern put-away: onto a matching stack, else a free place.
            UWModelReset(model);
            model.Backpack[3] = Stack(stone, 3);
            model.BeginDragFromExternal(Stack(stone, 2));
            Check.Bool("put away: two stones join the three", model.DropCursorItemAnywhere(), true);
            Check.Int("put away: ... five", model.Backpack[3].StackCount, 5);
            Check.Bool("put away: ... the pointer is empty", model.CursorItem == null, true);

            model.Backpack[3].Quantity = (ushort)UWObject.MaxStackCount;
            model.BeginDragFromExternal(Stack(stone, 2));
            Check.Bool("put away: a full stack of 511 does not take two more", model.DropCursorItemAnywhere(), true);
            Check.Int("put away: ... the stack stays at 511", model.Backpack[3].StackCount, UWObject.MaxStackCount);
            Check.Bool("put away: ... the two lie in the first free place", model.Backpack[0] != null && model.Backpack[0].StackCount == 2, true);

            UWModelReset(model);

            for (int slot = 0; slot < model.Backpack.Length; slot++)
                model.Backpack[slot] = new UWObject(1);

            Check.Bool("put away: a full backpack without bags takes nothing", model.TryStoreAnywhere(new UWObject(2)), false);
            Check.Bool("put away: ... and the pointer is empty again", model.CursorItem == null, true);
            Check.Bool("put away: a free place takes the thing", FreeSlot(model, 4) && model.TryStoreAnywhere(dagger), true);
            Check.Bool("put away: ... in that place", model.Backpack[4] == dagger, true);

            CheckCombining(data, model);
            CheckDropOnEquippedBag(model);
            CheckNestedBags(data, model);
            CheckCarriedLightPlace(data, model);
        }

        /// <summary>
        /// WHERE THE CARRIED LIGHT BURNS (the Remastered light shines from that side): the carried
        /// light's announcement names the hand place of the light the search picks - the brightest, of equally bright
        /// ones the first in the original's order (right shoulder, left shoulder, right hand, left hand) -, none for a
        /// light on the pointer, which counts first, and the character's handedness.
        /// </summary>
        private static void CheckCarriedLightPlace(DataImport data, UWInventoryModel model)
        {
            UWInventoryModel.CarriedLight seen = default;
            Action<UWInventoryModel.CarriedLight> recordSeen = light => seen = light;
            int torch = UWObjectIds.Torch + UWObjectIds.LitLightOffset;
            int lantern = UWObjectIds.Lantern + UWObjectIds.LitLightOffset;
            int leftHand = (int)UWArmorItemMap.BodySlot.LeftHandSlot;
            int rightShoulder = (int)UWArmorItemMap.BodySlot.RightOffHandSlot;
            int rightHand = (int)UWArmorItemMap.BodySlot.RightHandSlot;

            UWModelReset(model);
            model.CarriedLightChanged += recordSeen;

            model.EquipSlots[leftHand] = new UWObject((ushort)torch);
            model.ApplyCarriedLight();
            Check.Str("light place: a torch in the left hand", seen.ObjectId + " " + seen.Slot + " left " + seen.IsInLeftPlace,
                torch + " LeftHandSlot left True");

            model.EquipSlots[rightShoulder] = new UWObject((ushort)torch);
            model.ApplyCarriedLight();
            Check.Str("light place: two torches, the right shoulder first in the original's order", seen.Slot + " left " + seen.IsInLeftPlace,
                "RightOffHandSlot left False");

            UWObjectProperties properties = data.GameData.ObjectProperties;
            int torchLight = properties != null ? properties.GetLightBrightness(torch) : 0;
            int lanternLight = properties != null ? properties.GetLightBrightness(lantern) : 0;

            if (lanternLight != torchLight)
            {
                model.EquipSlots[rightShoulder] = null;
                model.EquipSlots[rightHand] = new UWObject((ushort)lantern);
                model.ApplyCarriedLight();
                Check.Str("light place: the brighter of a lantern and a torch, wherever it lies",
                    seen.Slot.ToString(), lanternLight > torchLight ? "RightHandSlot" : "LeftHandSlot");
            }

            // The brighter of the two on the pointer: as bright as the brightest in a hand, it counts first.
            int brighter = lanternLight > torchLight ? lantern : torch;

            model.IsLeftHanded = true;
            model.BeginDragFromExternal(new UWObject((ushort)brighter));
            model.ApplyCarriedLight();
            Check.Str("light place: a burning light on the pointer counts first, no hand place, the handedness told",
                seen.ObjectId + " " + (seen.Slot.HasValue ? seen.Slot.ToString() : "none") + " pointer " + seen.IsOnPointer + " left-handed " + seen.IsLeftHanded,
                brighter + " none pointer True left-handed True");

            model.CarriedLightChanged -= recordSeen;
            model.IsLeftHanded = false;

            for (int slot = 0; slot < model.EquipSlots.Length; slot++)
                model.EquipSlots[slot] = null;

            UWModelReset(model);
            model.ApplyCarriedLight();
        }

        /// <summary>ItemFitsSlot's loop over the open bags: a box inside a full
        /// sack takes nothing more, though the box itself has room - "The box is too full.".</summary>
        private static void CheckNestedBags(DataImport data, UWInventoryModel model)
        {
            int outer = -1;
            int inner = -1;
            int outerCapacity = 0;

            for (int id = 0x80; id <= 0x8F; id++)
            {
                if (id == UWObjectMechanics.RuneBagId || data.GameData.ObjectClassProperties == null
                    || !data.GameData.ObjectClassProperties.TryGetContainer(id, out UWObjectClassProperties.Container entry))
                    continue;

                if (outer < 0 && entry.CapacityTenthStones > 0 && entry.ObjectMask == UWObjectClassProperties.ContainerMaskAll)
                {
                    outer = id;
                    outerCapacity = entry.CapacityTenthStones;
                }
                else if (inner < 0 && outer >= 0 && entry.ObjectMask == UWObjectClassProperties.ContainerMaskAll)
                {
                    inner = id;
                }
            }

            UWCommonObjectProperties properties = data.GameData.CommonObjectProperties;
            int stoneId = UWObjectMechanics.SlingStoneObjectId;
            int stoneMass = properties != null && properties.TryGet(stoneId, out UWCommonObjectProperties.Entry stone)
                ? stone.MassTenthStones : 0;

            ExpectBool("nested bags: two plain containers and a stone with a mass", outer >= 0 && inner >= 0 && stoneMass > 0, true);

            if (outer < 0 || inner < 0 || stoneMass <= 0)
                return;

            UWModelReset(model);

            UWObject innerBag = Bag(inner);
            int innerWeight = properties.WeighTenthStones(innerBag);
            int fill = (outerCapacity - innerWeight) / stoneMass;
            UWObject outerBag = Bag(outer);

            outerBag.Contents.Add(innerBag);
            outerBag.Contents.Add(Stack(stoneId, fill));

            model.Backpack[0] = outerBag;
            model.BeginDragFromExternal(Stack(stoneId, 1));

            Check.Bool("nested bags: the full sack refuses a stone dropped into the box inside it",
                model.DropCursorItemInContainerAt(innerBag, 0), false);
            Check.Bool("nested bags: ... naming the box", model.LastContainerRejection == UWContainerCapacity.ResultEnum.TooHeavy
                && model.LastContainerRejectionContainer == innerBag, true);
            Check.Bool("nested bags: ... dropped onto the box in the sack's slot too",
                model.DropCursorItemInContainerAt(outerBag, 0), false);

            outerBag.Contents.RemoveAt(1);

            Check.Bool("nested bags: with the sack emptied the box takes it", model.DropCursorItemInContainerAt(innerBag, 0), true);

            CheckNestedPutAway(model, properties, inner, outer, outerCapacity, stoneId, stoneMass);
            UWModelReset(model);
        }

        /// <summary>Issue 13: the modern put-away (the E key) asks the bags around a bag too. A full sack in the
        /// first place of a full backpack, a box inside it with room of its own.</summary>
        private static void CheckNestedPutAway(UWInventoryModel model, UWCommonObjectProperties properties, int inner, int outer,
            int outerCapacity, int stone, int stoneMass)
        {
            UWModelReset(model);

            UWObject innerBag = Bag(inner);
            UWObject outerBag = Bag(outer);
            int fill = (outerCapacity - properties.WeighTenthStones(innerBag)) / stoneMass;

            outerBag.Contents.Add(innerBag);
            outerBag.Contents.Add(Stack(stone, fill));
            model.Backpack[0] = outerBag;

            for (int slot = 1; slot < model.Backpack.Length; slot++)
                model.Backpack[slot] = new UWObject(1);

            Check.Bool("nested put-away: the box in the full sack takes no stone", model.TryStoreAnywhere(Stack(stone, 1)), false);
            Check.Int("nested put-away: ... the box stays empty", innerBag.Contents.Count, 0);
            Check.Bool("nested put-away: ... the pointer is empty again", model.CursorItem == null, true);

            // A stack waiting in the box takes the other road, the matching stacks first.
            outerBag.Contents.RemoveAt(1);
            innerBag.Contents.Add(Stack(stone, fill));

            Check.Bool("nested put-away: a stack in the box of a full sack takes no stone either", model.TryStoreAnywhere(Stack(stone, 1)), false);
            Check.Int("nested put-away: ... the stack stays as it was", innerBag.Contents[0].StackCount, fill);

            // With room in both the box takes it: the check must not close the bags.
            innerBag.Contents.Clear();

            Check.Bool("nested put-away: with room in both the box or the sack takes it", model.TryStoreAnywhere(Stack(stone, 1)), true);
        }

        /// <summary>AddToOccupiedSlot: a bag on a shoulder or in a hand takes
        /// what is dropped onto it; putting a piece ON (the modern equip) swaps instead.</summary>
        private static void CheckDropOnEquippedBag(UWInventoryModel model)
        {
            UWModelReset(model);

            UWObject sack = Bag(0x80);
            UWObject apple = new UWObject(0xB4);

            model.EquipSlots[(int)UWArmorItemMap.BodySlot.RightOffHandSlot] = sack;
            model.BeginDragFromExternal(apple);

            Check.Bool("bag on a shoulder: the apple goes in",
                model.DropCursorItemInEquip(UWArmorItemMap.BodySlot.RightOffHandSlot), true);
            Check.Bool("bag on a shoulder: ... the sack stays, the pointer is empty, the apple inside",
                model.EquipSlots[(int)UWArmorItemMap.BodySlot.RightOffHandSlot] == sack && model.CursorItem == null
                && sack.Contents.Contains(apple), true);

            UWObject torch = new UWObject((ushort)UWObjectMechanics.TorchObjectId);

            model.BeginDragFromExternal(torch);
            model.DropCursorItemInEquip(UWArmorItemMap.BodySlot.RightOffHandSlot, false);

            Check.Bool("bag on a shoulder: putting a piece on swaps it", model.EquipSlots[(int)UWArmorItemMap.BodySlot.RightOffHandSlot]
                == torch && model.CursorItem == sack, true);

            model.EquipSlots[(int)UWArmorItemMap.BodySlot.RightOffHandSlot] = null;
            UWModelReset(model);

            // The open bag's icon when it is the outermost: a full pack refuses at once, even
            // with a matching stack in it; with a place free a stack in a hand takes it too.
            int stone = UWObjectMechanics.SlingStoneObjectId;
            UWObject packStones = Stack(stone, 3);

            for (int slot = 0; slot < model.Backpack.Length; slot++)
                model.Backpack[slot] = new UWObject(1);

            model.Backpack[0] = packStones;
            model.BeginDragFromExternal(Stack(stone, 2));

            Check.Bool("bag icon: a full pack refuses, matching stack or not", model.DropCursorItemInFirstFreeBackpackSlot(), false);
            Check.Int("bag icon: ... the stack keeps its three", packStones.StackCount, 3);

            model.Backpack[5] = null;
            model.Backpack[0] = null;

            UWObject handStones = Stack(stone, 4);

            model.EquipSlots[(int)UWArmorItemMap.BodySlot.LeftOffHandSlot] = handStones;

            Check.Bool("bag icon: with a place free the stack in a hand takes them", model.DropCursorItemInFirstFreeBackpackSlot(), true);
            Check.Int("bag icon: ... six in the hand", handStones.StackCount, 6);

            model.EquipSlots[(int)UWArmorItemMap.BodySlot.LeftOffHandSlot] = null;
            UWModelReset(model);
        }

        /// <summary>AddToOccupiedSlot's combining: a NEW object of quality 40, the
        /// pointer item's place taken by it when that is used up, a stack or a thing holding
        /// something refused.</summary>
        private static void CheckCombining(DataImport data, UWInventoryModel model)
        {
            UWObjectCombining.Rule bothRule = default;
            UWObjectCombining.Rule keepsRule = default;
            bool both = false;
            bool keeps = false;

            foreach (UWObjectCombining.Rule rule in data.GameData.ObjectCombining.Rules)
            {
                if (!both && rule.FirstIsConsumed && rule.SecondIsConsumed)
                {
                    bothRule = rule;
                    both = true;
                }

                if (!keeps && rule.FirstIsConsumed != rule.SecondIsConsumed)
                {
                    keepsRule = rule;
                    keeps = true;
                }
            }

            Check.Bool("combine: CMB.DAT has a rule using up both and one keeping one", both && keeps, true);

            if (!both || !keeps)
                return;

            UWModelReset(model);

            UWObject first = new UWObject((ushort)bothRule.FirstObjectId) { Quality = 9 };
            model.Backpack[1] = new UWObject((ushort)bothRule.SecondObjectId) { Quality = 9 };
            model.BeginDragFromExternal(first);

            Check.Bool("combine: both used up", model.DropCursorItemInBackpack(1), true);
            Check.Bool("combine: ... the result is a new object on the pointer", model.CursorItem != null
                && model.CursorItem != first && model.CursorItem.ID == bothRule.ResultObjectId, true);
            Check.Int("combine: ... of CreateObj's quality 40", model.CursorItem != null ? model.CursorItem.Quality : -1, 40);
            Check.Bool("combine: ... and the place is empty", model.Backpack[1] == null, true);

            // The rule keeping one side: the kept one at the pointer, the used-up one in the place,
            // so the result takes that place.
            UWModelReset(model);

            int keptId = keepsRule.FirstIsConsumed ? keepsRule.SecondObjectId : keepsRule.FirstObjectId;
            int used = keepsRule.FirstIsConsumed ? keepsRule.FirstObjectId : keepsRule.SecondObjectId;
            UWObject keptItem = new UWObject((ushort)keptId);

            model.Backpack[2] = new UWObject((ushort)used);
            model.BeginDragFromExternal(keptItem);

            Check.Bool("combine: one kept", model.DropCursorItemInBackpack(2), true);
            Check.Bool("combine: ... the kept one stays at the pointer", model.CursorItem == keptItem, true);
            Check.Bool("combine: ... the result takes the used-up one's place", model.Backpack[2] != null
                && model.Backpack[2].ID == keepsRule.ResultObjectId, true);

            // A stack of two is refused (ObjsBeCombinable) - the drop swaps instead.
            UWModelReset(model);

            UWObject stack = new UWObject((ushort)used) { HasQuantity = true, Quantity = 2 };
            UWObject kept = new UWObject((ushort)keptId);

            model.Backpack[2] = stack;
            model.BeginDragFromExternal(kept);
            model.DropCursorItemInBackpack(2);

            Check.Bool("combine: a stack of two is refused, the two swap", model.Backpack[2] == kept
                && model.CursorItem == stack && stack.StackCount == 2, true);

            UWModelReset(model);
        }

        private static void UWModelReset(UWInventoryModel model)
        {
            for (int slot = 0; slot < model.Backpack.Length; slot++)
                model.Backpack[slot] = null;

            model.TakeCursorItem();
        }

        private static bool FreeSlot(UWInventoryModel model, int slot)
        {
            model.Backpack[slot] = null;

            return true;
        }

        /// <summary>
        /// A BAG IN A BAG TAKEN FROM THE WORLD (the stew's ingredients in a bowl in a sack became a
        /// mist cloud of level 2). The sack is picked up on one level with the bowl inside unopened;
        /// on another level the bowl is opened. Its things must be its own, not what lies at the
        /// same place of the other level's list.
        /// </summary>
        private void CheckNestedPickUp(DataImport data)
        {
            Check.Group("Nested pick-up (a container in a picked-up container keeps its things across a level change)");

            if (data.Session.World.Levels == null || data.Session.World.Levels.Count < 2 || data.Session.World.Levels[0].Masterlist == null || data.Session.World.Levels[1].Masterlist == null)
            {
                Check.Fail("nested pick-up", "two levels are needed");

                return;
            }

            List<UWObject> first = data.Session.World.Levels[0].Masterlist;
            List<UWObject> second = data.Session.World.Levels[1].Masterlist;

            // Three new places at the end of both lists: sack, bowl and a dead rotworm on the first
            // level, a lever where the rotworm lies on the second.
            int at = System.Math.Max(first.Count, second.Count);

            while (first.Count < at + 3)
                first.Add(null);

            while (second.Count < at + 3)
                second.Add(null);

            UWObject sack = new UWObject(0x80) { Quantity = (ushort)(at + 1) };
            UWObject bowl = new UWObject(UWStewRules.BowlObjectId) { Quantity = (ushort)(at + 2) };
            UWObject worm = new UWObject(0xD9);

            first[at] = sack;
            first[at + 1] = bowl;
            first[at + 2] = worm;
            second[at + 2] = new UWObject(0x175);

            UWLevel current = data.Session.World.Levels[0];
            UWInventoryModel model = new UWInventoryModel(() => data, () => current, Session);

            model.PickUpToCursor(sack);

            Check.Bool("the sack's things came along", sack.Contents.Count == 1 && sack.Contents[0] == bowl, true);
            Check.Int("the bowl's things came along at once, not on opening", bowl.Contents.Count, 1);

            // The level changes; the bowl is adopted again there (as a bag laid down and taken up unopened).
            current = data.Session.World.Levels[1];
            bowl.ResolveContentsDeep(current.Masterlist);

            Check.Bool("on the other level the bowl still holds the rotworm, not that level's lever",
                bowl.Contents.Count == 1 && bowl.Contents[0] == worm, true);

            // A link left behind in a thing that holds something (a conversation's x_obj_stuff writes the field) names nothing.
            bowl.Quantity = (ushort)(at + 2);
            bowl.ResolveContents(second);
            Check.Int("a leftover link adds nothing to what the bowl holds", bowl.Contents.Count, 1);
            bowl.Quantity = 0;

            // The same through a gift (GiveToPlayer: a partner's trade, a conversation's gift).
            UWObject giftSack = new UWObject(0x80) { Quantity = (ushort)(at + 1) };
            UWObject giftBowl = new UWObject(UWStewRules.BowlObjectId) { Quantity = (ushort)(at + 2) };

            first[at] = giftSack;
            first[at + 1] = giftBowl;
            current = data.Session.World.Levels[0];

            UWInventoryModel gifted = new UWInventoryModel(() => data, () => current, Session);

            gifted.GiveToPlayer(giftSack, false);

            Check.Bool("a gift's bag in the bag is resolved at once", giftBowl.Contents.Count == 1
                && giftBowl.Contents[0] == worm, true);
        }
    }
}
