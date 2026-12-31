using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// WHERE THE THING ON THE CLASSIC POINTER LANDS:
    /// when the held button is let go or a sticky click comes, TryPlaceAt tries the trade areas
    /// (UWClassicTradeDrag), the open container's icon (one level up), the scroll arrows (they only
    /// scroll), the paperdoll (the head eats first), the open container, the backpack (a container
    /// there takes it inside) and the view window (drop or throw); what it refuses stays on the
    /// pointer and UWItemDrag lets it stick.
    /// </summary>
    public sealed class UWClassicDrop
    {
        private readonly UWInventory _inventory;

        private readonly UWGameUI _gameUi;

        private readonly UWControlScheme _controlScheme;

        private readonly UWClassicTradeDrag _trade;

        public UWClassicDrop(UWInventory inventory, UWGameUI gameUi,
            UWControlScheme controlScheme, UWClassicTradeDrag trade)
        {
            _inventory = inventory;
            _gameUi = gameUi;
            _controlScheme = controlScheme;
            _trade = trade;
        }

        /// <summary>
        /// Places the item from the pointer and extinguishes a burning light source in the process
        /// if it does not end up in a hand slot.
        ///
        /// Only there may one burn (as in the original) - putting it into the
        /// backpack or a container puts it out.
        ///
        /// Returns false if TryPlaceAtCore found no valid action; the item then stays stuck to
        /// the pointer (see UWItemDrag.EndHeldDrag).
        /// </summary>
        public bool TryPlaceAt(Vector2 mousePos)
        {
            if (!TryPlaceAtCore(mousePos))
                return false;

            // PUTTING IT OUT IS THE MODEL'S JOB (UWInventoryModel.ExtinguishOutsideHand), which does it
            // in every place that takes an item. Doing it here for EVERY successful
            // placement would also catch the trade area of a conversation - where the original
            // lets a light keep burning, even so far that it lands burning on the floor when the
            // conversation ends with it in a slot.
            _inventory.Model.ApplyCarriedLight();

            return true;
        }

        /// <summary>Tries to place CursorItem at the given screen position (also
        /// as a swap if the target is occupied). Returns true only for an actually
        /// valid action - a recognised target that does not fit the item (e.g.
        /// non-armour on an armour zone) counts as invalid and returns false, the
        /// item then stays stuck to the pointer (see UWItemDrag.EndHeldDrag).</summary>
        private bool TryPlaceAtCore(Vector2 mousePos)
        {
            // The trade areas of a conversation first (UWClassicTradeDrag.TryPlace).
            UWClassicTradeDrag.PlaceEnum trade = _trade.TryPlace(_inventory, mousePos);

            if (trade != UWClassicTradeDrag.PlaceEnum.NotHere)
                return trade == UWClassicTradeDrag.PlaceEnum.Placed;

            // During a held/sticky drag the container icon is a drop target like
            // any other - puts the item into the first free backpack slot. Without an item on the pointer a simple click on it closes the
            // container instead (see UWItemDrag.ReleasePending) - the two cases are mutually
            // exclusive, since TryPlaceAt is only ever called with a set CursorItem.
            if (_gameUi.Inventory.IsContainerOpenIconUnderMouse(mousePos))
            {
                // ONE LEVEL UP, as closing goes: from a container opened inside another the item goes
                // into that one, not into the pack. It then takes it like a
                // drop onto the closed container, with the same refusals. The rule is
                // UWInventoryModel.PutOneLevelUp, shared with the modern original page.
                UWInventoryModel.PutOutcomeEnum up = _inventory.Model.PutOneLevelUp();

                if (up == UWInventoryModel.PutOutcomeEnum.Placed)
                    return true;

                if (up == UWInventoryModel.PutOutcomeEnum.Refused)
                {
                    ReportContainerRejection();
                    return false;
                }

                // Original wording (confirmed by user): general message 259, ItemFitsSlot's 0x102.
                _controlScheme.Scene.Scroll.AddGeneralMessage(UWInventoryView.NoPlaceMessage);
                return false;
            }

            // The scroll arrows also work during a held/sticky drag -
            // they only scroll the view and are not a drop target themselves (the item stays stuck
            // to the pointer).
            if (_gameUi.Inventory.IsContainerScrollUpUnderMouse(mousePos))
            {
                _inventory.Model.ScrollContainer(UWInventoryView.ScrollDeltaOf(UWInventoryView.ControlEnum.ScrollUp));
                return false;
            }

            if (_gameUi.Inventory.IsContainerScrollDownUnderMouse(mousePos))
            {
                _inventory.Model.ScrollContainer(UWInventoryView.ScrollDeltaOf(UWInventoryView.ControlEnum.ScrollDown));
                return false;
            }

            UWArmorItemMap.BodySlot? hitZone = _gameUi.Inventory.GetArmorHitZoneUnderMouse(mousePos);

            if (hitZone.HasValue)
            {
                if (hitZone.Value == UWArmorItemMap.BodySlot.Helmet && TryEatOnHead())
                    return true;

                if (_inventory.Model.DropCursorItemInEquip(hitZone.Value))
                    return true;

                // The rune bag held there refuses anything but a rune stone with its message.
                ReportContainerRejection();
                return false;
            }

            // Exactly on top of the backpack (see UWItemDrag.TryStartPending) - only one of the two
            // returns a hit at all, depending on GetBackpackSlotUnderMouse/OpenContainer.
            int containerSlot = _gameUi.Inventory.GetContainerSlotUnderMouse(mousePos);

            if (containerSlot >= 0)
            {
                if (_inventory.Model.DropCursorItemInContainer(containerSlot))
                    return true;

                ReportContainerRejection();
                return false;
            }

            int backpackSlot = _gameUi.Inventory.GetBackpackSlotUnderMouse(mousePos);

            if (backpackSlot >= 0)
            {
                // If the drop attempt hits a backpack slot that itself contains a container,
                // the item goes into its contents instead of displacing the container
                // (confirmed by user) - the container does not have to be opened for this.
                // UWInventoryModel.DropOnBackpackSlot, the rule the modern bags take too.
                UWInventoryModel.PutOutcomeEnum drop = _inventory.Model.DropOnBackpackSlot(backpackSlot);

                if (drop == UWInventoryModel.PutOutcomeEnum.Refused)
                    ReportContainerRejection();

                return drop == UWInventoryModel.PutOutcomeEnum.Placed;
            }

            // In a conversation the parchment is there, not the world - nothing falls behind it.
            if (_controlScheme.IsConversationOpen)
                return false;

            if (_gameUi.ClassicScreen.IsScreenPositionInGameArea(mousePos))
                return TryDropOrThrowInWorld(mousePos);

            return false;
        }

        /// <summary>Original: release/sticky right click in the 3D view window drops or throws the
        /// item - the session's hand (UWSessionHand.DropOrThrow) from the
        /// pointer's place in the view window (UWPlayerThrow.GetPointerInView). A failed drop does NOT
        /// cancel the drag (see TryPlaceAt), the item stays at the pointer.</summary>
        private bool TryDropOrThrowInWorld(Vector2 mousePos)
        {
            if (_gameUi == null)
                return false;

            UWPlayerThrow.GetPointerInView(_gameUi, mousePos, out int x, out int y);

            UWDropOutcome outcome = _controlScheme.Scene.Session.Hand.DropOrThrow(x, y);

            return outcome == UWDropOutcome.Dropped || outcome == UWDropOutcome.Thrown;
        }

        /// <summary>
        /// WHAT LANDS ON THE HEAD IS EATEN. In the original the routine that decides about a drop
        /// on a paperdoll slot calls Eat for slot 0 (MaybeContainerLogic_ovr121_B4B): leeches give "You manage to finish
        /// eating the leeches. Barely.", a potion "You quaff the potion in one gulp.", a wine bottle "You are unable to
        /// open the wine bottle."
        ///
        /// IT IS NOT THE ORDINARY USE PATH: USED, the leeches bite and suck the poison out, but this effect stays away
        /// when they go on the head - they are simply eaten. So the drop takes UWItemUse.TryEat.
        ///
        /// A HELMET still goes onto the head: TryEat says no to it, and then the drop continues into the slot.
        /// </summary>
        public bool TryEatOnHead()
        {
            UWObject item = _inventory != null ? _inventory.Model.CursorItem : null;

            if (item == null)
                return false;

            UWCharacter character = _controlScheme.Scene.Character;

            // Eaten off the CURSOR (UWUsedFrom.Pointer).
            if (!_controlScheme.Scene.Session.ItemUse.TryEat(item, _controlScheme.Scene.Session.World.Data,
                character != null ? _controlScheme.Scene.Session.PlayerState.Vitals : null, _inventory.Model, UWUsedFrom.Pointer))
                return false;

            // Whatever is left of it stays on the cursor - a stack that gave up one piece, a
            // bottle that is now empty. Only what the rules consumed is gone already.
            return true;
        }

        /// <summary>Says why a container refused the item - the sentences are
        /// UWItemMessages.ContainerRejection, shared with the modern bags.</summary>
        public void ReportContainerRejection()
        {
            if (_inventory == null)
                return;

            string message = _controlScheme.Scene.Session.Texts.Items.ContainerRejection(_inventory.Model.LastContainerRejection,
                _inventory.Model.LastContainerRejectionContainer);

            if (message != null)
                _controlScheme.Scene.Scroll.AddMessage(message);
        }
    }
}
