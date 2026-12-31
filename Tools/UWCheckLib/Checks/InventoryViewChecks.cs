using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// What the inventory page shows and what a click on its controls and slots does, in
    /// UWInventoryView, the engine-free home for the classic frame (UWHudInventory, UWItemDrag)
    /// and the modern original page and bags (UWModernInventoryPage, UWModernBags). Pinned:
    /// the backpack and the container window from the scroll offset on, counts only for more than
    /// one piece (in the hands and on the rings too), the arrows' condition with the empty row
    /// after an exact fit, the open picture, the remaining weight, the spots' meaning and the row
    /// step, the container icon's "one level up" and the drop onto a backpack slot holding a
    /// container.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckInventoryView(DataImport data)
        {
            Check.Group("Inventory view (UWInventoryView - cleanup step 5.8)");

            UWInventoryView view = new UWInventoryView();

            view.Refresh(null, data);
            ExpectBool("nothing: no model shows an empty page, no container, no arrows",
                view.Backpack[0].Item == null && !view.ShowsContainer && view.ContainerPicture == null
                && !view.ShowsScrollUp && !view.ShowsScrollDown, true);
            ExpectInt("nothing: ... and no weight", view.RemainingStones, 0);

            UWLevel level = new UWLevel(0);
            UWInventoryModel model = new UWInventoryModel(() => data, () => level, Session);
            int stone = UWObjectMechanics.SlingStoneObjectId;
            UWObject dagger = new UWObject(1);

            // The backpack and its counts: single things get no number.
            model.Backpack[0] = dagger;
            model.Backpack[2] = Stack(stone, 3);
            model.Backpack[3] = Stack(stone, 0);
            view.Refresh(model, data);
            ExpectBool("backpack: slot 0 shows the dagger", view.Backpack[0].Item == dagger && view.PageSlot(0).Item == dagger, true);
            ExpectBool("backpack: its picture is its icon, else its world picture",
                view.Backpack[0].Picture == (dagger.Icon ?? dagger.Texture), true);
            ExpectBool("backpack: a single thing shows no count", view.Backpack[0].ShowsCount, false);
            ExpectInt("backpack: three stones count 3", view.Backpack[2].Count, 3);
            ExpectBool("backpack: ... and show it", view.Backpack[2].ShowsCount, true);
            ExpectInt("backpack: a stack placed with 0 is one piece", view.Backpack[3].Count, 1);
            ExpectInt("backpack: an empty slot counts 0", view.Backpack[1].Count, 0);

            // The hands and rings, in UWPaperdollLayout.IconSlots' order: torches in the hand show
            // their count.
            model.EquipSlots[(int)UWArmorItemMap.BodySlot.RightHandSlot] = Stack(UWObjectMechanics.TorchObjectId, 2);
            model.EquipSlots[(int)UWArmorItemMap.BodySlot.LeftRing] = new UWObject(1);
            view.Refresh(model, data);
            ExpectInt("hands: the right hand is the third icon slot", IconSlotOf(UWArmorItemMap.BodySlot.RightHandSlot), 2);
            ExpectBool("hands: two torches in the right hand show 2",
                view.Hands[2].Count == 2 && view.Hands[2].ShowsCount, true);
            ExpectBool("hands: the left ring is the first, a single thing without a number",
                view.Hands[0].Item != null && !view.Hands[0].ShowsCount, true);
            ExpectBool("hands: the empty left hand shows nothing",
                view.Hands[IconSlotOf(UWArmorItemMap.BodySlot.LeftHandSlot)].Item == null, true);

            // The weight circle: capacity left in whole stones, as UWInventoryWeight computes it.
            ExpectInt("weight: the circle shows UWInventoryWeight.RemainingStones", view.RemainingStones,
                UWInventoryWeight.RemainingStones(data.Session.PlayerState.Record.FileUw1.MaxWeight, model.GetCarriedTenthStones()));

            CheckInventoryViewPaging(data, model, view);
            CheckInventoryViewClicks(data, model);
        }

        /// <summary>A container with more than eight things (from the original's level state): the
        /// window from the offset on, the arrows, the row step, and the open picture.</summary>
        private static void CheckInventoryViewPaging(DataImport data, UWInventoryModel model, UWInventoryView view)
        {
            UWObject sack = Bag(0x80);
            UWObject[] things = new UWObject[9];

            for (int at = 0; at < things.Length; at++)
            {
                things[at] = new UWObject(1);
                sack.Contents.Add(things[at]);
            }

            sack.Contents[8] = Stack(UWObjectMechanics.SlingStoneObjectId, 4);
            things[8] = sack.Contents[8];

            ExpectBool("paging: the sack opens", model.TryOpenContainer(sack), true);
            view.Refresh(model, data);
            ExpectBool("paging: the page shows the container", view.ShowsContainer && view.OpenContainer == sack, true);
            ExpectBool("paging: ... its first eight things", view.PageSlot(0).Item == things[0] && view.PageSlot(7).Item == things[7], true);
            ExpectBool("paging: ... the backpack stays readable underneath", view.Backpack[2].Count == 3, true);
            ExpectBool("paging: nine things show the up arrow, not the down one",
                view.ShowsScrollUp && !view.ShowsScrollDown, true);
            ExpectBool("paging: the open picture is the open sack (OBJECTS.GR 129)",
                view.ContainerPicture == UWObjectAppearance.OpenContainerPicture(data.GameData.Textures, sack)
                && view.ContainerPicture == UWObjectAppearance.Picture(data.GameData.Textures, 129), true);

            model.ScrollContainer(UWInventoryView.ScrollDeltaOf(UWInventoryView.ControlEnum.ScrollUp));
            view.Refresh(model, data);
            ExpectInt("paging: the up arrow raises the offset by a row", model.ContainerScrollOffset, 4);
            ExpectBool("paging: ... the second row moves to the first", view.PageSlot(0).Item == things[4], true);
            ExpectBool("paging: ... the ninth thing shows in slot 4 with its count",
                view.PageSlot(4).Item == things[8] && view.PageSlot(4).Count == 4, true);
            ExpectBool("paging: ... the slots behind the end are empty", view.PageSlot(5).Item == null, true);
            ExpectBool("paging: ... now only the down arrow shows", !view.ShowsScrollUp && view.ShowsScrollDown, true);

            model.ScrollContainer(UWInventoryView.ScrollDeltaOf(UWInventoryView.ControlEnum.ScrollDown));
            model.CloseContainer();

            // Exactly eight: the up arrow shows once more, for a step to an empty row.
            sack.Contents.RemoveAt(8);
            model.TryOpenContainer(sack);
            view.Refresh(model, data);
            ExpectBool("paging: exactly eight things still show the up arrow", view.ShowsScrollUp, true);
            model.ScrollContainer(UWInventoryView.ScrollStep);
            view.Refresh(model, data);
            ExpectBool("paging: ... one step later only the down arrow", !view.ShowsScrollUp && view.ShowsScrollDown, true);

            model.CloseContainer();
            view.Refresh(model, data);
            ExpectBool("paging: closed, the page shows the backpack again",
                !view.ShowsContainer && view.PageSlot(2).Count == 3 && view.ContainerPicture == null
                && !view.ShowsScrollUp && !view.ShowsScrollDown, true);
            ExpectBool("paging: ... and the container window is empty", view.Container[0].Item == null, true);
        }

        /// <summary>What a click on the page's controls and slots does.</summary>
        private static void CheckInventoryViewClicks(DataImport data, UWInventoryModel model)
        {
            // The spots: the left arrow is the up one (it raises the offset), a row per click.
            ExpectBool("controls: the left arrow scrolls up, the right one down, the icon is the icon",
                UWInventoryView.ControlOf(UWClickRules.InventorySpot.ScrollLeft) == UWInventoryView.ControlEnum.ScrollUp
                && UWInventoryView.ControlOf(UWClickRules.InventorySpot.ScrollRight) == UWInventoryView.ControlEnum.ScrollDown
                && UWInventoryView.ControlOf(UWClickRules.InventorySpot.ContainerIcon) == UWInventoryView.ControlEnum.ContainerIcon, true);
            ExpectBool("controls: slots and the body are no control",
                UWInventoryView.ControlOf(UWClickRules.InventorySpot.Backpack0) == UWInventoryView.ControlEnum.None
                && UWInventoryView.ControlOf(UWClickRules.InventorySpot.Helmet) == UWInventoryView.ControlEnum.None
                && UWInventoryView.ControlOf(UWClickRules.InventorySpot.None) == UWInventoryView.ControlEnum.None, true);
            ExpectInt("controls: up pages a row of four", UWInventoryView.ScrollDeltaOf(UWInventoryView.ControlEnum.ScrollUp), 4);
            ExpectInt("controls: down pages back", UWInventoryView.ScrollDeltaOf(UWInventoryView.ControlEnum.ScrollDown), -4);
            ExpectInt("controls: the icon does not scroll", UWInventoryView.ScrollDeltaOf(UWInventoryView.ControlEnum.ContainerIcon), 0);
            ExpectInt("controls: a full pack's icon says message 259", UWInventoryView.NoPlaceMessage, 259);

            // The backpack slots' areas from the original's table, as the modern page rebuilt them.
            bool areas = true;

            for (int slot = 0; slot < UWInventoryView.SlotCount; slot++)
            {
                UWClickRules.Area area = UWClickRules.BackpackArea(slot);
                int x0 = 240 + ((slot % 4) * 19);
                int y0 = slot < 4 ? 101 : 83;

                areas &= area.X0 == x0 && area.Y0 == y0 && area.X1 == x0 + 17 && area.Y1 == y0 + 17
                    && UWClickRules.InventorySpotAt(x0 + 1, y0 + 1) == UWClickRules.InventorySpot.Backpack0 + slot;
            }

            ExpectBool("areas: the eight backpack areas are the table's, 18 wide in steps of 19", areas, true);
            ExpectBool("areas: no area past the eighth slot", UWClickRules.BackpackArea(8).X1 == 0 && UWClickRules.BackpackArea(-1).X1 == 0, true);

            int bag = -1;

            for (int id = 0x80; id <= 0x8F && bag < 0; id++)
            {
                if (id != UWObjectMechanics.RuneBagId && data.GameData.ObjectClassProperties != null
                    && data.GameData.ObjectClassProperties.TryGetContainer(id, out UWObjectClassProperties.Container entry)
                    && entry.CapacityTenthStones > 0 && entry.ObjectMask == UWObjectClassProperties.ContainerMaskAll)
                    bag = id;
            }

            ExpectBool("one level up: a plain container with a capacity", bag >= 0, true);

            if (bag < 0)
                return;

            // From a container opened in the pack: the first free backpack place, else no place.
            UWObject stone = Stack(UWObjectMechanics.SlingStoneObjectId, 1);

            for (int slot = 0; slot < model.Backpack.Length; slot++)
                model.Backpack[slot] = new UWObject(1);

            UWObject outer = Bag(bag);

            model.TryOpenContainer(outer);
            model.BeginDragFromExternal(stone);
            ExpectBool("one level up: a full pack has no place", model.PutOneLevelUp() == UWInventoryModel.PutOutcomeEnum.NoPlace, true);
            ExpectBool("one level up: ... the stone stays on the pointer", model.CursorItem == stone, true);

            model.Backpack[5] = null;
            ExpectBool("one level up: a free place takes it", model.PutOneLevelUp() == UWInventoryModel.PutOutcomeEnum.Placed, true);
            ExpectBool("one level up: ... there, the container still open",
                model.Backpack[5] == stone && model.CursorItem == null && model.OpenContainer == outer, true);

            // From a container opened inside another: into that one.
            UWObject inner = Bag(bag);

            outer.Contents.Add(inner);
            model.TryOpenContainer(inner);
            ExpectBool("one level up: the inner container's parent is the outer one", model.ParentContainer == outer, true);

            UWObject second = Stack(UWObjectMechanics.SlingStoneObjectId, 1);

            model.BeginDragFromExternal(second);
            ExpectBool("one level up: from the inner container into the outer one",
                model.PutOneLevelUp() == UWInventoryModel.PutOutcomeEnum.Placed
                && outer.Contents.Contains(second) && !inner.Contents.Contains(second), true);

            model.CloseAllContainers();

            // A drop onto a backpack slot: a container there takes it, anything else swaps.
            UWObject third = Stack(UWObjectMechanics.SlingStoneObjectId, 1);
            UWObject slotBag = Bag(bag);
            UWObject dagger = model.Backpack[0];

            model.Backpack[1] = slotBag;
            model.BeginDragFromExternal(third);
            ExpectBool("drop on a slot: a container there takes the thing",
                model.DropOnBackpackSlot(1) == UWInventoryModel.PutOutcomeEnum.Placed
                && slotBag.Contents.Contains(third) && model.Backpack[1] == slotBag && model.CursorItem == null, true);

            UWObject fourth = Stack(UWObjectMechanics.SlingStoneObjectId, 1);

            model.BeginDragFromExternal(fourth);
            ExpectBool("drop on a slot: a dagger there is swapped",
                model.DropOnBackpackSlot(0) == UWInventoryModel.PutOutcomeEnum.Placed
                && model.Backpack[0] == fourth && model.CursorItem == dagger, true);

            model.Backpack[2] = new UWObject((ushort)UWObjectMechanics.RuneBagId);
            ExpectBool("drop on a slot: the rune bag refuses a dagger",
                model.DropOnBackpackSlot(2) == UWInventoryModel.PutOutcomeEnum.Refused
                && model.LastContainerRejection == UWContainerCapacity.ResultEnum.RunesOnly && model.CursorItem == dagger, true);

            UWModelReset(model);
        }

        /// <summary>The index of a body slot among UWPaperdollLayout.IconSlots, -1 for none.</summary>
        private static int IconSlotOf(UWArmorItemMap.BodySlot slot)
        {
            for (int at = 0; at < UWPaperdollLayout.IconSlots.Length; at++)
            {
                if (UWPaperdollLayout.IconSlots[at].Slot == slot)
                    return at;
            }

            return -1;
        }
    }
}
