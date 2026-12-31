using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S CLASSIC PRESSES ON A CONVERSATION'S TRADE (UseTradeSlot, uw2 conv/BARTER.C:302): the pointer's thing
    /// goes into the player's slot, the right button looks, a left press marks on its release or takes when the pointer is
    /// dragged off - the player's own at any time, the partner's once a deal has left them to take; a stack asks how many.
    /// The first game's are UWClassicTradeDrag's, the modern bags' UWModernBagTrade's.
    /// </summary>
    public sealed class UWClassicTradeDragUw2
    {
        private UWInput Input => _screen.Scene.Input;

        private readonly UWGameScreenUw2 _screen;

        /// <summary>The slot a left press went to and waits on, None without one.</summary>
        private UWDragSource _pressed = UWDragSource.None;

        private Vector2 _pressedAt;

        /// <summary>The trade the press began in: with the next conversation it is forgotten.</summary>
        private UWConversationTrade _pressedTrade;

        public UWClassicTradeDragUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
        }

        private UWConversationScreen Conversation => _screen.Scene.Conversation;

        private UWConversationTrade Trade
        {
            get
            {
                UWConversationScreen conversation = Conversation;

                return conversation != null && conversation.Session != null ? conversation.Session.Trade : null;
            }
        }

        /// <summary>A frame of a conversation on the classic screen (UWGameScreenUw2), while no text waits.</summary>
        internal void Update()
        {
            UWConversationTrade trade = Trade;
            UWInventoryModel inventory = _screen.Inventory;

            if (trade != _pressedTrade)
                _pressed = UWDragSource.None;

            if (trade == null || inventory == null)
                return;

            if (_pressed.IsTrade)
            {
                FollowPress(trade, inventory);

                return;
            }

            if (!Input.Pointer.HasMouse || Conversation.OpenedThisFrame || !(Input.Mouse.LeftPressed || Input.Mouse.RightPressed)
                || !Conversation.TryGetTradeSlotAt(Input.Pointer.Position, out bool npc, out int slot))
                return;

            if (inventory.CursorItem != null)
            {
                if (!npc)
                    PutIntoPlayerSlot(trade, inventory, slot);

                return;
            }

            UWDragSource source = npc ? UWDragSource.NpcTrade(slot) : UWDragSource.PlayerTrade(slot);
            UWObject item = source.Peek(inventory, trade);

            if (item == null)
                return;

            if (Input.Mouse.RightPressed)
            {
                if (npc)
                    Conversation.Session.LookAtPartnerTradeItem(item);
                else
                    Conversation.Session.LookAtOwnTradeItem(item);

                return;
            }

            _pressed = source;
            _pressedAt = Input.Pointer.Position;
            _pressedTrade = trade;
        }

        /// <summary>The pressed slot: let go in place it is marked, dragged off its thing comes onto the pointer.</summary>
        private void FollowPress(UWConversationTrade trade, UWInventoryModel inventory)
        {
            UWDragSource source = _pressed;
            bool npc = source.Kind == UWDragSource.KindEnum.NpcTrade;

            if (!Input.Pointer.HasMouse || !Input.Mouse.IsDown(false))
            {
                _pressed = UWDragSource.None;

                // The click that ends a look's text marks nothing.
                if (Conversation.ConsumesLeftClick)
                    return;

                if (npc)
                    trade.ToggleNpcSelected(source.Index);
                else
                    trade.TogglePlayerSelected(source.Index);

                return;
            }

            if (!UWDragDistance.Crossed(_pressedAt, Input.Pointer.Position, _screen.Scene.IsModernScheme))
                return;

            _pressed = UWDragSource.None;

            // The partner's goods only once a deal has left them to take; a stack asks how many (UseTradeSlot).
            if (npc && !(trade.NpcGoodsBought && trade.NpcBought[source.Index]))
                return;

            UWObject item = source.Peek(inventory, trade);

            if (item == null || _screen.CountAsk.Ask(item, count => Conversation.TakeFromTrade(source, count, inventory)))
                return;

            // Let go it goes where the pointer is (UseTradeSlot's mouse_release, then the place under it).
            if (Conversation.TakeFromTrade(source, item.PieceCount, inventory))
                _screen.InventoryClicks.BeginDrag(false);
        }

        /// <summary>The pointer's thing into the player's slot, marked; what lay there comes onto the pointer.</summary>
        private static void PutIntoPlayerSlot(UWConversationTrade trade, UWInventoryModel inventory, int slot)
        {
            UWObject back = trade.DropOnPlayerSlot(slot, inventory.TakeCursorItem());

            if (back != null)
                inventory.PickUpToCursor(back);
        }

        /// <summary>A dragged thing let go over the player's slots goes there (conv_inv_special). False elsewhere.</summary>
        internal bool TryPutFromPointer(Vector2 at)
        {
            UWConversationTrade trade = Trade;
            UWInventoryModel inventory = _screen.Inventory;

            if (trade == null || inventory?.CursorItem == null || !Conversation.TryGetTradeSlotAt(at, out bool npc, out int slot) || npc)
                return false;

            PutIntoPlayerSlot(trade, inventory, slot);

            return true;
        }
    }
}
