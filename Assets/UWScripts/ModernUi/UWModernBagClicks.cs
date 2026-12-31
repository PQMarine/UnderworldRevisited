using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw2;
using UnityEngine;
using UWDataImport.UWData;
using Window = UnderworldRevisited.ModernUi.UWModernBagPages.Window;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE BAGS' CLICKS:
    ///
    ///   - the LEFT button takes a thing and puts it down - held and dragged, or click and click
    ///     (the press on a slot takes it; let go on the same slot without moving it stays on the
    ///     pointer, anywhere else it is put down there; the next click puts it down);
    ///   - the RIGHT button opens a thing's CONTEXT MENU (UWModernBagMenu); a container opens or closes at
    ///     once instead (the rune bag: the rune panel), Shift with it gives its menu; the right button
    ///     closes what it opened (a window's badge, the original page's container icon);
    ///   - a click on the backpack while the bags are shut opens them, as B does - on a container its
    ///     window as well;
    ///   - Q and E over the interface look at and use the thing in the slot under the pointer
    ///     (TryLookAt, TryUseAt).
    ///
    /// Shift and the left button on a stack split it (UWModernBagSplit); in a conversation a trade
    /// slot is the trade's (UWModernBagTrade). What a take and a drop do is UWModernBagDrag's.
    /// </summary>
    internal sealed class UWModernBagClicks
    {
        private UWSceneUw2 Uw2 => _bags.Scene.Uw2;

        public UWModernBagClicks(UWModernBags bags)
        {
            _bags = bags;
        }

        private readonly UWModernBags _bags;

        private UWModernUi Modern => _bags.Scene.Modern;

        private UWInput Input => _bags.Scene.Input;

        /// <summary>Screen pixels the pointer may move before a press counts as a drag.</summary>
        internal const float ClickMoveThreshold = 6f;

        /// <summary>A press that took a thing and may still turn into a drag.</summary>
        private bool _pressDrag;

        private Vector2 _pressStart;

        private Window _pressWindow;

        private int _pressSlot = -1;

        /// <summary>The press took its thing from a paperdoll slot (_pressEquipSlot), not a window.</summary>
        private bool _pressEquip;

        private UWArmorItemMap.BodySlot _pressEquipSlot;

        /// <summary>No press goes on into a drag (the bags close, the pointer locks, a menu or the
        /// split box opens, the thing stays on the pointer until the next click).</summary>
        internal void EndPress()
        {
            _pressDrag = false;
        }

        /// <summary>A press that took a thing (drag: and may become a drag) from a window's slot, or
        /// from no slot at all (the world, a trade slot: window null, slot -1).</summary>
        internal void BeginPress(bool drag, Vector2 start, Window window, int slot)
        {
            _pressDrag = drag;
            _pressStart = start;
            _pressWindow = window;
            _pressSlot = slot;
            _pressEquip = false;
        }

        /// <summary>A thing taken from the world by the free pointer's drag (UWModernWorldInput): the bags
        /// open, and it is put down where the button is let go (LeftReleased), as a drag in them.</summary>
        internal void BeginWorldDrag(Vector2 start)
        {
            if (!_bags.IsOpen)
                _bags.Open();

            _bags.Drag.ForgetOrigin();
            BeginPress(true, start, null, -1);
        }

        internal void LeftPressed(Vector2 pointer, UWInventoryModel inventory)
        {
            UWModernBagPages pages = _bags.Pages;

            if (pages.PageControls(pointer, inventory))
                return;

            if (inventory.CursorItem != null)
            {
                _bags.Drag.Place(pointer, inventory);
                return;
            }

            if (_bags.Drag.IsUsing)
            {
                _bags.Drag.ApplyUse(pointer, inventory);
                return;
            }

            if (pages.FindCloseBadge(pointer, out Window closing))
            {
                _bags.OpenBags.Close(closing.Container);
                return;
            }

            // A conversation's trade slot (UWModernBagTrade).
            if (_bags.Trade.Pressed(pointer))
                return;

            // A spell waiting for an item (Name Enchantment, UWPendingSpell.AfterModernCast) takes the
            // thing clicked - the one rule with the modern policy (UWPendingSpellState.
            // InventoryPolicy.Modern): on no item it keeps waiting.
            IUWModernInventory game = Modern.Session != null ? Modern.Session.Inventory : null;

            if (game != null && game.IsItemSpellPending)
            {
                UWObject target = null;

                if (_bags.Pages.PanelSlotAt(pointer, out UWArmorItemMap.BodySlot targetBodySlot))
                    target = inventory.GetEquipped(targetBodySlot);
                else if (pages.FindSlot(pointer, out Window targetWindow, out int targetSlot))
                    target = pages.GetItem(targetWindow, targetSlot);

                if (game.CastPendingSpellOn(target) == UWPendingSpellState.InventoryClickOutcome.CastOnItem)
                    return;
            }

            // Any other click waits while a spell waits (UWModernPointer.PanelsHeld): the bags and the paperdoll pick nothing up.
            if (Modern.Pointer.PanelsHeld)
                return;

            if (_bags.Pages.PanelSlotAt(pointer, out UWArmorItemMap.BodySlot equip))
            {
                UWObject equipped = inventory.GetEquipped(equip);

                if (equipped == null)
                    return;

                if (_bags.Split.TryBegin(equipped, null, -1, equip, new Rect(pointer, Vector2.zero)))
                    return;

                _bags.Drag.TakeEquipped(equip, inventory);

                _pressDrag = inventory.CursorItem != null;
                _pressStart = pointer;
                _pressWindow = null;
                _pressSlot = -1;
                _pressEquip = true;
                _pressEquipSlot = equip;
                return;
            }

            if (!pages.FindSlot(pointer, out Window window, out int slot))
                return;

            UWObject item = pages.GetItem(window, slot);

            if (item == null)
                return;

            if (_bags.Split.TryBegin(item, window, slot, UWArmorItemMap.BodySlot.Helmet, pages.SlotRect(window, slot)))
                return;

            _bags.Drag.Take(window, slot, inventory);

            BeginPress(inventory.CursorItem != null, pointer, window, slot);
        }

        /// <summary>A press that took a thing ends: on the same slot without moving it stays on
        /// the pointer (click and click), anywhere else it is put down there.</summary>
        internal void LeftReleased(Vector2 pointer, UWInventoryModel inventory)
        {
            if (!_pressDrag)
                return;

            _pressDrag = false;

            if (inventory.CursorItem == null)
                return;

            bool sameSlot = _pressEquip
                ? _bags.Pages.PanelSlotAt(pointer, out UWArmorItemMap.BodySlot equip) && equip == _pressEquipSlot
                : _bags.Pages.FindSlot(pointer, out Window window, out int slot) && window == _pressWindow && slot == _pressSlot;

            if (sameSlot || Vector2.Distance(pointer, _pressStart) < ClickMoveThreshold)
                return;

            _bags.Drag.Place(pointer, inventory);
        }

        /// <summary>The right button on a thing in a bag window or on the paperdoll: its context menu
        /// (UWModernBagMenu) - a CONTAINER opens or closes at once instead, the rune bag opens the rune
        /// panel (the most frequent use by far); Shift with it gives the menu.</summary>
        internal void RightPressed(Vector2 pointer, UWInventoryModel inventory)
        {
            if (Modern.Session == null || Modern.Pointer.PanelsHeld)
                return;

            // In a conversation a trade slot looks (UWModernBagTrade); one's own things keep their menu,
            // without the uses (UWModernBagMenu).
            if (_bags.Trade.Look(pointer))
                return;

            if (RightCloses(pointer, inventory))
                return;

            if (_bags.Pages.PanelSlotAt(pointer, out UWArmorItemMap.BodySlot equip))
            {
                UWObject worn = inventory.GetEquipped(equip);

                if (worn != null && !OpenContainerAtOnce(worn))
                    _bags.Menu.Open(worn, null, -1, equip, pointer);

                return;
            }

            if (!_bags.Pages.FindSlot(pointer, out Window window, out int slot))
                return;

            UWObject item = _bags.Pages.GetItem(window, slot);

            if (item != null && !OpenContainerAtOnce(item))
                _bags.Menu.Open(item, window, slot, UWArmorItemMap.BodySlot.Helmet, pointer);
        }

        /// <summary>
        /// THE RIGHT BUTTON CLOSES WHAT IT OPENED: a container opens on the
        /// right button, so the bag window's badge and the original page's open container icon
        /// (Classic Wide, Classic Modular) close it on the right button too. The badge closes its window, the icon closes
        /// the open container one level up - the left button does both as well. The pointer is empty here (RightPressed's
        /// caller), so the icon's "put the thing one level up" does not arise. True when the press was this.
        /// </summary>
        private bool RightCloses(Vector2 pointer, UWInventoryModel inventory)
        {
            if (_bags.Pages.FindCloseBadge(pointer, out Window closing))
            {
                _bags.OpenBags.Close(closing.Container);
                return true;
            }

            UWModernInventoryPage page = Modern.InventoryPage;
            UWInventoryModel model = inventory;

            if (!_bags.Pages.IsPageShown || page == null || model == null || model.OpenContainer == null || !page.IsContainerIconShown
                || UWInventoryView.ControlOf(page.SpotAt(pointer)) != UWInventoryView.ControlEnum.ContainerIcon)
                return false;

            model.CloseContainer();
            return true;
        }

        /// <summary>A container without Shift: open or close it (the rune bag: the rune panel); true if
        /// that was it.</summary>
        private bool OpenContainerAtOnce(UWObject item)
        {
            if (Input.IsShiftHeld || item.GetCategory() != UWObject.ObjectCategoryEnum.Containers)
                return false;

            if (item.ID == UWObjectMechanics.RuneBagId)
                Modern.OpenRunes();
            else
                _bags.OpenBags.Toggle(item);

            return true;
        }

        /// <summary>The pointer lies on the backpack's own window, not a bag's (ClickShutBackpack's place).</summary>
        internal bool IsOverBackpack(Vector2 pointer)
        {
            return _bags.Pages.FindWindow(pointer, out Window window) && window.Container == null;
        }

        /// <summary>A click on the backpack while the bags are shut: they open as with B, and a
        /// container clicked opens its window (not the rune bag, whose shelf comes with the spells).
        /// ON A CONTAINER THE CLICK DOES NOTHING ELSE (true): handled on, it would take the container. ANY OTHER
        /// CLICK ON THE BACKPACK GOES ON (false): on an empty slot or another thing it is handled as with
        /// the bags open - a thing is taken, one on the pointer put down - instead of being spent on opening them. Beside the
        /// backpack nothing happens (true).</summary>
        internal bool ClickShutBackpack(Vector2 pointer)
        {
            UWModernBagPages pages = _bags.Pages;

            if (!pages.FindWindow(pointer, out Window window) || window.Container != null)
                return true;

            _bags.Open();

            if (!pages.FindSlot(pointer, out Window slotWindow, out int slot) || slotWindow != window)
                return false;

            UWObject item = pages.GetItem(window, slot);

            if (item == null || item.GetCategory() != UWObject.ObjectCategoryEnum.Containers)
                return false;

            if (item.ID != UWObjectMechanics.RuneBagId && !_bags.OpenBags.Bags.Contains(item))
                _bags.OpenBags.Toggle(item);

            return true;
        }

        // ------------------------------------------------- Look and use over the interface

        /// <summary>Q over the interface (UWModernWorldInput.UpdateActions): looks at the thing in
        /// the character panel's slot or the bag slot under the pointer, as the menu's Look does.
        /// False when there is none.</summary>
        internal bool TryLookAt(Vector2 pointer)
        {
            UWInventoryModel inventory = _bags.Inventory;
            UWObject item = null;

            if (inventory != null && _bags.Pages.PanelSlotAt(pointer, out UWArmorItemMap.BodySlot bodySlot))
                item = inventory.GetEquipped(bodySlot);
            else if (_bags.Pages.FindSlot(pointer, out Window window, out int slot))
                item = _bags.Pages.GetItem(window, slot);

            if (item == null)
                return false;

            Look(item);
            return true;
        }

        /// <summary>
        /// E tapped over the interface (UWModernWorldInput.UpdateModernUseKey): the
        /// thing in the slot under the pointer does what makes sense for it, the menu's first entry -
        /// a container opens or closes (the rune bag: the rune panel), a thing to wear in a bag is put
        /// on, anything else is used as the menu's Use uses it (with a target: the use mode). Worn
        /// armour and a thing without a use stay as they are, silently. In a conversation nothing is
        /// used, as in the menu. False when no slot of the bags or the panel is under the pointer.
        /// </summary>
        internal bool TryUseAt(Vector2 pointer)
        {
            UWInventoryModel inventory = _bags.Inventory;

            if (inventory == null || inventory.CursorItem != null || _bags.Drag.IsUsing)
                return false;

            UWObject item;
            Window window = null;
            int slot = -1;
            bool equipped = false;

            if (_bags.Pages.PanelSlotAt(pointer, out UWArmorItemMap.BodySlot equip))
            {
                item = inventory.GetEquipped(equip);
                equipped = true;
            }
            else if (_bags.Pages.FindSlot(pointer, out window, out slot))
                item = _bags.Pages.GetItem(window, slot);
            else
                return false;

            if (item == null)
                return true;

            if (item.GetCategory() == UWObject.ObjectCategoryEnum.Containers)
            {
                if (item.ID != UWObjectMechanics.RuneBagId)
                    _bags.OpenBags.Toggle(item);
                else if (!_bags.Trade.IsConversing)
                    Modern.OpenRunes();

                return true;
            }

            if (_bags.Trade.IsConversing)
                return true;

            bool wearable = UWModernBagDrag.TryGetEquipSlot(item, inventory, out UWArmorItemMap.BodySlot target);

            if (wearable)
            {
                if (!equipped)
                    _bags.Drag.Equip(window, slot, target, inventory);

                return true;
            }

            if (Modern.Session != null)
                Modern.Session.Inventory.Use(item, UWModernUseFrom.Bags);

            return true;
        }

        internal void Look(UWObject item)
        {
            IUWModernInventory game = Modern.Session != null ? Modern.Session.Inventory : null;

            if (game == null)
                return;

            // Not while a conversation's text waits ([MORE], a hold): the original reads no click then.
            if (_bags.Scene.Conversation != null && _bags.Scene.Conversation.IsTextWaiting)
                return;

            // IN A CONVERSATION the look goes to the answer scroll as everything said there (UWMessageLog.AddMessage). The look
            // is the session's (inv_look): the look triggers, then the description or a book's text.
            game.SayLook(item);
        }
    }
}
