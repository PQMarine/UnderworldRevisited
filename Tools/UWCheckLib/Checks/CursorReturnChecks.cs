using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The classic press's source is one UWDragSource (peek, take,
    /// return, consume - the trade's slots too); the thing on the pointer goes back by one UWCursorOrigin and
    /// one rule, UWInventoryModel.ReturnCursorItem - the classic drag's cancel as it was taken
    /// (AsTaken: the backpack place or the paperdoll slot unchecked, else the first free backpack
    /// place, never a container) and the modern bags' way (OrAnywhere: the split stack, the slot or
    /// place while free, the container's place while it is carried, else wherever there is room).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckCursorReturn(DataImport data)
        {
            Check.Group("Cursor return (UWInventoryModel.ReturnCursorItem - cleanup step 5.15)");

            UWInventoryModel model = new UWInventoryModel(() => data, () => null, Session);
            int stone = UWObjectMechanics.SlingStoneObjectId;
            UWObject dagger = new UWObject(1);
            UWObject helmet = new UWObject(44);

            Check.Bool("nothing on the pointer: empty either way",
                model.ReturnCursorItem(UWCursorOrigin.Backpack(0), UWInventoryModel.ReturnEnum.AsTaken)
                && model.ReturnCursorItem(UWCursorOrigin.None, UWInventoryModel.ReturnEnum.OrAnywhere), true);

            // AsTaken - the classic cancel.
            model.Backpack[5] = dagger;
            model.BeginDragFromBackpack(5);
            Check.Bool("as taken: from a backpack place", model.ReturnCursorItem(UWCursorOrigin.Backpack(5),
                UWInventoryModel.ReturnEnum.AsTaken), true);
            Check.Bool("as taken: ... back in that place", model.Backpack[5] == dagger && model.CursorItem == null, true);

            model.EquipSlots[(int)UWArmorItemMap.BodySlot.Helmet] = helmet;
            model.BeginDragFromEquip(UWArmorItemMap.BodySlot.Helmet);
            model.ReturnCursorItem(UWCursorOrigin.Equip(UWArmorItemMap.BodySlot.Helmet), UWInventoryModel.ReturnEnum.AsTaken);
            Check.Bool("as taken: from the paperdoll, back onto the head",
                model.EquipSlots[(int)UWArmorItemMap.BodySlot.Helmet] == helmet && model.CursorItem == null, true);
            model.EquipSlots[(int)UWArmorItemMap.BodySlot.Helmet] = null;

            UWObject sack = CursorBag(0x80, new UWObject(0xB4), new UWObject(0xB5));
            UWObject apple = sack.Contents[0];

            model.Backpack[0] = sack;
            model.BeginDragFromContainerItem(sack, 0);
            model.ReturnCursorItem(UWCursorOrigin.Container(sack, 0), UWInventoryModel.ReturnEnum.AsTaken);
            Check.Bool("as taken: from a container, into the first free backpack place, not the container",
                model.Backpack[1] == apple && !sack.Contents.Contains(apple), true);
            model.Backpack[1] = null;

            model.BeginDragFromExternal(CursorStack(stone, 2));
            model.ReturnCursorItem(UWCursorOrigin.None, UWInventoryModel.ReturnEnum.AsTaken);
            Check.Bool("as taken: no origin, the first free backpack place",
                model.Backpack[1] != null && model.Backpack[1].StackCount == 2, true);

            for (int slot = 0; slot < model.Backpack.Length; slot++)
                model.Backpack[slot] = new UWObject(1);

            model.BeginDragFromExternal(dagger);
            Check.Bool("as taken: a full backpack keeps it on the pointer",
                model.ReturnCursorItem(UWCursorOrigin.None, UWInventoryModel.ReturnEnum.AsTaken), false);
            Check.Bool("as taken: ... still there", model.CursorItem == dagger, true);
            model.TakeCursorItem();

            for (int slot = 0; slot < model.Backpack.Length; slot++)
                model.Backpack[slot] = null;

            // OrAnywhere - the modern bags.
            UWObject five = CursorStack(stone, 5);

            model.Backpack[2] = five;
            model.TakeFromStack(five, 2);
            Check.Bool("anywhere: a split part", model.ReturnCursorItem(UWCursorOrigin.Stack(five),
                UWInventoryModel.ReturnEnum.OrAnywhere), true);
            Check.Int("anywhere: ... back onto its stack", five.StackCount, 5);

            model.BeginDragFromBackpack(2);
            model.Backpack[2] = dagger;
            model.ReturnCursorItem(UWCursorOrigin.Backpack(2), UWInventoryModel.ReturnEnum.OrAnywhere);
            Check.Bool("anywhere: its place taken meanwhile, the first free place",
                model.Backpack[0] == five && model.Backpack[2] == dagger, true);
            model.Backpack[0] = null;
            model.Backpack[2] = null;

            UWObject bag = CursorBag(0x80, new UWObject(0xB4), new UWObject(0xB5), new UWObject(0xB6));
            UWObject middle = bag.Contents[1];

            model.Backpack[4] = bag;
            model.BeginDragFromContainerItem(bag, 1);
            model.ReturnCursorItem(UWCursorOrigin.Container(bag, 1), UWInventoryModel.ReturnEnum.OrAnywhere);
            Check.Bool("anywhere: into its container at its place, the neighbours where they were",
                bag.Contents.Count == 3 && bag.Contents[1] == middle && model.CursorItem == null, true);

            model.BeginDragFromContainerItem(bag, 1);
            model.Backpack[4] = null;
            model.ReturnCursorItem(UWCursorOrigin.Container(bag, 1), UWInventoryModel.ReturnEnum.OrAnywhere);
            Check.Bool("anywhere: its container no longer carried, a free backpack place",
                !bag.Contents.Contains(middle) && model.Backpack[0] == middle, true);
            model.Backpack[0] = null;

            model.EquipSlots[(int)UWArmorItemMap.BodySlot.Helmet] = helmet;
            model.BeginDragFromEquip(UWArmorItemMap.BodySlot.Helmet);
            model.ReturnCursorItem(UWCursorOrigin.Equip(UWArmorItemMap.BodySlot.Helmet), UWInventoryModel.ReturnEnum.OrAnywhere);
            Check.Bool("anywhere: a piece back onto its free slot",
                model.EquipSlots[(int)UWArmorItemMap.BodySlot.Helmet] == helmet && model.CursorItem == null, true);
            model.EquipSlots[(int)UWArmorItemMap.BodySlot.Helmet] = null;

            Check.Bool("carried: a thing in a carried bag", CarriedIn(model, bag), true);
            Check.Bool("carried: a thing that is not", model.IsCarried(new UWObject(1)), false);
        }

        /// <summary>UWDragSource: what the classic press hit - peeked, taken
        /// whole or in part, put back and used up by one value, the trade slots too.</summary>
        private void CheckDragSource(CheckContext context)
        {
            Check.Group("Drag source (UWDragSource - cleanup step 5.15)");

            UWInventoryModel model = new UWInventoryModel(() => context.Data, () => null, Session);
            int stone = UWObjectMechanics.SlingStoneObjectId;
            UWObject five = CursorStack(stone, 5);
            UWObject helmet = new UWObject(44);
            UWDragSource pack = UWDragSource.Backpack(3);
            UWDragSource head = UWDragSource.Equip(UWArmorItemMap.BodySlot.Helmet);

            model.Backpack[3] = five;
            model.EquipSlots[(int)UWArmorItemMap.BodySlot.Helmet] = helmet;

            Check.Bool("kinds: a backpack place holds a thing, the icon, an arrow and a trade click do not",
                pack.HoldsThing && UWDragSource.World(new object()).HoldsThing && !UWDragSource.ContainerIcon.HoldsThing
                && !UWDragSource.ScrollArrow(1).HoldsThing && !UWDragSource.TradeClick(() => { }).HoldsThing
                && !UWDragSource.None.HoldsThing, true);
            Check.Bool("kinds: the trade slots are the trade", UWDragSource.PlayerTrade(0).IsTrade && UWDragSource.NpcTrade(0).IsTrade
                && !pack.IsTrade, true);
            Check.Bool("kinds: the paperdoll slot", head.IsEquip(UWArmorItemMap.BodySlot.Helmet)
                && !head.IsEquip(UWArmorItemMap.BodySlot.Chest) && !pack.IsEquip(UWArmorItemMap.BodySlot.Helmet), true);

            Check.Bool("peek: the backpack place", pack.Peek(model, null) == five, true);
            Check.Bool("peek: the paperdoll slot", head.Peek(model, null) == helmet, true);
            Check.Bool("peek: the world's thing is the host's, the icon holds none",
                UWDragSource.World(new object()).Peek(model, null) == null && UWDragSource.ContainerIcon.Peek(model, null) == null, true);
            Check.Bool("peek: a trade slot without a trade is nothing", UWDragSource.PlayerTrade(0).Peek(model, null) == null, true);

            Check.Bool("origin: the backpack place and the paperdoll slot go back as taken",
                pack.Origin.Kind == UWCursorOrigin.KindEnum.Backpack && pack.Origin.Index == 3
                && head.Origin.Kind == UWCursorOrigin.KindEnum.Equip && head.Origin.Slot == UWArmorItemMap.BodySlot.Helmet, true);
            Check.Bool("origin: a container place, the world and the trade go to the backpack",
                UWDragSource.Container(0).Origin.Kind == UWCursorOrigin.KindEnum.None
                && UWDragSource.World(new object()).Origin.Kind == UWCursorOrigin.KindEnum.None
                && UWDragSource.PlayerTrade(0).Origin.Kind == UWCursorOrigin.KindEnum.None, true);

            Check.Bool("take: two of five", pack.TakePart(model, null, 2), true);
            Check.Bool("take: ... two on the pointer, three stay in the place", model.CursorItem != null
                && model.CursorItem.StackCount == 2 && model.Backpack[3] == five && five.StackCount == 3, true);
            model.TakeCursorItem();
            Check.Bool("take: not all of them in part", pack.TakePart(model, null, 3), false);

            pack.TakeWhole(model, null);
            Check.Bool("take: the whole stack leaves its place", model.CursorItem == five && model.Backpack[3] == null, true);
            pack.Return(model, null);
            Check.Bool("return: back in its place", model.CursorItem == null && model.Backpack[3] == five, true);

            head.TakeWhole(model, null);
            head.Return(model, null);
            Check.Bool("return: the helmet back on the head",
                model.EquipSlots[(int)UWArmorItemMap.BodySlot.Helmet] == helmet && model.CursorItem == null, true);

            // The trade's slots (a partner on level 1, as the trade checks make him).
            UWConversationTrade trade = MakeTrade(context, new[] { 0x80 }, out UWNpc npc, out UWConversationSession session);
            UWObject dagger = new UWObject(1);
            UWDragSource own = UWDragSource.PlayerTrade(1);

            trade.PlayerItems[1] = dagger;
            Check.Bool("trade: peek at the player's slot", own.Peek(model, trade) == dagger, true);
            own.TakeWhole(model, trade);
            Check.Bool("trade: taken onto the pointer", model.CursorItem == dagger && trade.PlayerItems[1] == null, true);
            own.Return(model, trade);
            Check.Bool("trade: back into its slot while it is free", trade.PlayerItems[1] == dagger && model.CursorItem == null, true);

            own.TakeWhole(model, trade);
            trade.PlayerItems[1] = new UWObject(2);
            own.Return(model, trade);
            Check.Bool("trade: its slot taken meanwhile, the backpack", model.CursorItem == null
                && System.Array.IndexOf(model.Backpack, dagger) >= 0, true);
            model.RemoveItem(dagger);

            model.BeginDragFromExternal(dagger);
            UWDragSource.NpcTrade(2).Return(model, trade);
            Check.Bool("trade: a bought good back onto the partner's side, bought",
                trade.NpcItems[2] == dagger && trade.NpcBought[2] && model.CursorItem == null, true);

            // Used up from the source.
            pack.Consume(model, five);
            Check.Int("consume: a stack gives one", five.StackCount, 2);
            head.Consume(model, helmet);
            Check.Bool("consume: a single piece leaves its slot", model.EquipSlots[(int)UWArmorItemMap.BodySlot.Helmet] == null, true);
        }

        private static bool CarriedIn(UWInventoryModel model, UWObject bag)
        {
            model.Backpack[7] = bag;

            bool carried = model.IsCarried(bag.Contents[0]);

            model.Backpack[7] = null;

            return carried;
        }

        private static UWObject CursorStack(int id, int count)
        {
            return new UWObject((ushort)id) { HasQuantity = true, Quantity = (ushort)count };
        }

        private static UWObject CursorBag(int id, params UWObject[] contents)
        {
            UWObject bag = Bag(id);

            bag.Contents.AddRange(contents);

            return bag;
        }
    }
}
