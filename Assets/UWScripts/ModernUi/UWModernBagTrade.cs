using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN BAGS IN A CONVERSATION: the trade areas
    /// of UWModernConversation are slots of the bags' dragging, as the classic ones are of UWItemDrag:
    ///
    ///   - a thing dropped on "Your offer" goes there (a matching stack takes it, a thing already
    ///     there comes onto the pointer); a container is refused as in the original, the rune bag
    ///     excepted (UWItemDrag: "You cannot barter a container.");
    ///   - a LEFT CLICK on a trade slot marks or unmarks the thing for the deal (the original's click
    ///     on the item or its cross), a LEFT DRAG takes one's own offer back out - and the partner's
    ///     goods once bought (UWConversationTrade.NpcBought) -, a stack asking "Move how many?", with the weight checked;
    ///   - the RIGHT BUTTON on a trade slot looks; one's own things keep their context menu
    ///     without Use (in a conversation the original uses nothing), its Look answering in the
    ///     conversation; a container still opens or closes;
    ///   - nothing goes into the world: outside a slot or a window the thing stays on the pointer.
    /// </summary>
    internal sealed class UWModernBagTrade
    {
        public UWModernBagTrade(UWModernBags bags)
        {
            _bags = bags;
        }

        private readonly UWModernBags _bags;

        private UWModernUi Modern => _bags.Scene.Modern;

        private bool _tradePress;

        private bool _tradePressNpc;

        private int _tradePressSlot;

        private Vector2 _tradePressStart;

        /// <summary>A left press on a trade slot is under way: its release is the trade's, not the
        /// bags' (UWModernBags.Update).</summary>
        internal bool IsPressing => _tradePress;

        private UWConversationScreen Conversation => _bags.Scene.Conversation;

        /// <summary>The trade of the running conversation; null without one and while it closes.</summary>
        private UWConversationTrade Trade()
        {
            UWConversationScreen screen = Conversation;

            return screen != null && screen.Session != null && !screen.IsClosing ? screen.Session.Trade : null;
        }

        /// <summary>A conversation runs: nothing is used, nothing goes into the world.</summary>
        internal bool IsConversing => Modern.IsConversationOpen;

        /// <summary>The trade slot under the pointer, if a modern conversation shows one there.</summary>
        private bool TradeSlotAt(Vector2 pointer, out bool npc, out int slot)
        {
            npc = false;
            slot = -1;

            return Trade() != null && Modern.Conversation != null
                && Modern.Conversation.TryGetTradeSlotAt(pointer, out npc, out slot);
        }

        /// <summary>A left press on a trade slot: remembered - its release marks, a drag takes. While the conversation's text
        /// waits the press does nothing (UWConversationScreen.IsTextWaiting).</summary>
        internal bool Pressed(Vector2 pointer)
        {
            if (!TradeSlotAt(pointer, out bool npc, out int slot))
                return false;

            if (Conversation.IsTextWaiting)
                return true;

            _tradePress = true;
            _tradePressNpc = npc;
            _tradePressSlot = slot;
            _tradePressStart = pointer;

            return true;
        }

        /// <summary>The pressed trade slot, every frame: released in place it marks - a bought good too, as in both originals
        /// (UseTradeSlot) -, moved away it takes the thing onto the pointer (the release then puts it down, as any drag).</summary>
        internal void UpdatePress(UWControls controls, Vector2 pointer, UWInventoryModel inventory)
        {
            if (!_tradePress)
                return;

            UWConversationTrade trade = Trade();

            if (trade == null)
            {
                _tradePress = false;
                return;
            }

            if (controls.Player.CursorDrag.WasReleasedThisFrame() || !controls.Player.CursorDrag.IsPressed())
            {
                _tradePress = false;

                // The click that ends a look's text marks nothing.
                if (Conversation.ConsumesLeftClick)
                    return;

                if (_tradePressNpc)
                    trade.ToggleNpcSelected(_tradePressSlot);
                else if (trade.PlayerItems[_tradePressSlot] != null)
                    trade.TogglePlayerSelected(_tradePressSlot);

                return;
            }

            if (Vector2.Distance(pointer, _tradePressStart) < UWModernBagClicks.ClickMoveThreshold)
                return;

            _tradePress = false;
            TakeFromTrade(trade, inventory);
        }

        /// <summary>Takes the pressed slot's thing onto the pointer: one's own offer, or a bought good. A stack asks how many
        /// first (UseTradeSlot's AskHowMany); the count then sticks to the pointer.</summary>
        private void TakeFromTrade(UWConversationTrade trade, UWInventoryModel inventory)
        {
            UWDragSource source = _tradePressNpc ? UWDragSource.NpcTrade(_tradePressSlot) : UWDragSource.PlayerTrade(_tradePressSlot);
            UWObject item = source.Peek(inventory, trade);

            if (item == null || (_tradePressNpc && (!trade.NpcGoodsBought || !trade.NpcBought[_tradePressSlot])))
                return;

            if (Modern.Session != null && Modern.Session.Inventory.AskTradeCount(item, count => Take(source, count, inventory, false)))
                return;

            Take(source, item.PieceCount, inventory, true);
        }

        private void Take(UWDragSource source, int count, UWInventoryModel inventory, bool dragged)
        {
            if (Conversation == null || !Conversation.TakeFromTrade(source, count, inventory))
                return;

            // Its way back, should it find no place, is the pack (UWModernBagDrag.ReturnCursorItem).
            _bags.Drag.ForgetOrigin();

            _bags.Clicks.BeginPress(dragged && inventory.CursorItem != null, _tradePressStart, null, -1);
        }

        /// <summary>The thing on the pointer put down on a trade slot - true if the pointer was on
        /// one (placed: whether it went there).</summary>
        internal bool TryPlace(Vector2 pointer, UWInventoryModel inventory, out bool placed)
        {
            placed = false;

            if (!TradeSlotAt(pointer, out bool npc, out int slot))
                return false;

            // The partner's side takes nothing.
            if (npc)
                return true;

            UWConversationTrade trade = Trade();
            UWObject item = inventory.CursorItem;

            if (Conversation.RefusesContainer(item))
                return true;

            // The slot's own rule (UWConversationTrade.DropOnPlayerSlot): a like pile takes the count,
            // anything else swaps, a container there refuses and the thing stays on the pointer.
            UWObject held = inventory.TakeCursorItem();
            UWObject back = trade.DropOnPlayerSlot(slot, held);

            if (back != null)
                inventory.BeginDragFromExternal(back);

            placed = back != held;
            return true;
        }

        /// <summary>The right button on a trade slot looks at its thing, as in the original - not while the conversation's text
        /// waits.</summary>
        internal bool Look(Vector2 pointer)
        {
            if (!TradeSlotAt(pointer, out bool npc, out int slot))
                return false;

            UWConversationTrade trade = Trade();
            UWObject item = npc ? trade.NpcItems[slot] : trade.PlayerItems[slot];

            if (item == null || Conversation.IsTextWaiting)
                return true;

            if (npc)
                Conversation.Session.LookAtPartnerTradeItem(item);
            else
                Conversation.Session.LookAtOwnTradeItem(item);

            return true;
        }
    }
}
