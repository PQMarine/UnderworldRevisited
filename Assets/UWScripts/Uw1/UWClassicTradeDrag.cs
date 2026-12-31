using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// THE CLASSIC DRAG ON A CONVERSATION'S TRADE:
    /// the trade areas as sources of a press (TryPress), the player's own area as a place to put
    /// things (TryPlace), and what the parchment shows instead of the message box behind it - the
    /// barter refusals and the look. The trade itself is UWConversationTrade; UWDragSource takes from
    /// and returns to its slots.
    /// </summary>
    public sealed class UWClassicTradeDrag
    {
        /// <summary>What a drop on the trade areas did (TryPlace).</summary>
        public enum PlaceEnum
        {
            /// <summary>Not on a trade area, or no trade running - the other places decide.</summary>
            NotHere,

            /// <summary>The slot took it (maybe swapping another thing onto the pointer).</summary>
            Placed,

            /// <summary>On a trade area, but it found no place there - the thing stays on the pointer.</summary>
            Refused
        }

        private readonly UWSceneBehaviour _owner;

        public UWClassicTradeDrag(UWSceneBehaviour owner)
        {
            _owner = owner;
        }

        private UWConversationScreen Conversation => _owner.Scene.Conversation;

        public bool IsConversationOpen => _owner.Scene.Screens.IsConversationOpen;

        /// <summary>The left click that cuts a look text short in a conversation is used up - no
        /// answer, no cross, no slot (as in the original).</summary>
        public bool ConsumesLeftClick => IsConversationOpen && Conversation != null && Conversation.ConsumesLeftClick;

        /// <summary>The trade of the running conversation, otherwise null.</summary>
        public UWConversationTrade Trade
        {
            get
            {
                UWConversationScreen conversation = Conversation;

                return conversation != null && conversation.Session != null ? conversation.Session.Trade : null;
            }
        }

        /// <summary>
        /// A press on the trade areas of the conversation. Returns true if the press is handled
        /// there - the action itself waits in source (UWDragSource.TradeClick) for the release, as
        /// everything does during a conversation; a press on an empty slot of the player's own area
        /// is handled with nothing (UWDragSource.None). Instead returns the trade slot as source if
        /// a drag from the player's own area or of a bought good begins (then it continues like any
        /// other source).
        ///
        /// UseTradeSlot_ovr097_6E8 (BARTER.C): the slot picks up the item (a left drag), marks it (a
        /// left click) or describes it (right); the partner's items can only be marked and looked at
        /// until they are bought. The crosses beside the slots are only marks.
        /// </summary>
        public bool TryPress(bool rightButton, Vector2 mousePos, out UWDragSource source)
        {
            source = UWDragSource.None;

            UWConversationTrade trade = Trade;

            if (trade == null || !Conversation.TryGetTradeSlotAt(mousePos, out bool npc, out int slot))
                return false;

            int chosen = slot;

            if (!npc)
            {
                if (trade.PlayerItems[slot] == null)
                    return true;

                if (rightButton)
                {
                    source = UWDragSource.TradeClick(() => Conversation.Session.LookAtOwnTradeItem(trade.PlayerItems[chosen]));
                    return true;
                }

                source = UWDragSource.PlayerTrade(slot);
                return false;
            }

            if (rightButton && trade.NpcItems[slot] != null)
                source = UWDragSource.TradeClick(() => Conversation.Session.LookAtPartnerTradeItem(trade.NpcItems[chosen]));
            else if (trade.NpcGoodsBought && trade.NpcBought[slot] && trade.NpcItems[slot] != null)
            {
                // A bought good: a source like any other - dragged off, or marked by a click (UWItemDrag.ReleasePending).
                source = UWDragSource.NpcTrade(slot);
                return false;
            }
            else
                source = UWDragSource.TradeClick(() => trade.ToggleNpcSelected(chosen));

            return true;
        }

        /// <summary>
        /// The player's own trade area in a conversation takes the item from the pointer; if one is
        /// already there, that one goes to the pointer (swap, as with the backpack). The partner's
        /// area accepts nothing.
        /// </summary>
        public PlaceEnum TryPlace(UWInventory inventory, Vector2 mousePos)
        {
            UWConversationTrade trade = Trade;

            if (trade == null || !Conversation.TryGetTradeSlotAt(mousePos, out bool npc, out int slot))
                return PlaceEnum.NotHere;

            if (npc)
                return PlaceEnum.Refused;

            // The slot's own rule (UWConversationTrade.DropOnPlayerSlot, CombineToSlot_ovr097_D30):
            // a like pile takes the count (the original stacks there),
            // anything else swaps, a container there refuses - then the thing stays on the
            // pointer, as a drop that found no place.
            UWObject held = inventory.Model.TakeCursorItem();
            UWObject back = trade.DropOnPlayerSlot(slot, held);

            if (back != null)
                inventory.Model.BeginDragFromExternal(back);

            return back != held ? PlaceEnum.Placed : PlaceEnum.Refused;
        }

        /// <summary>IN A CONVERSATION A CONTAINER STAYS WHERE IT IS (UWConversationScreen.RefusesContainer): the drag never
        /// starts. Only from the inventory - a container that already lies in the trade area can be taken back. True when it
        /// refused.</summary>
        public bool RefusesContainer(UWObject pending, UWDragSource source)
        {
            return !source.IsTrade && IsConversationOpen && Conversation != null && Conversation.RefusesContainer(pending);
        }
    }
}
