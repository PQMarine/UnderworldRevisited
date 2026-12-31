using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// THE CLASSIC PANEL'S CLICKS THAT DO NOT BECOME A DRAG (UWItemDrag decides on the release which click it was - see
    /// UWItemDrag.ReleasePending): what a press hit on the panel (SourceAt), the look (Look), the use
    /// (Use: the trade's mark, the rune bag's shelf, opening a container, the combat toggle in a
    /// conversation, else the use every scheme shares, UWPlayerUseOn.UseCarried), the combat toggle on the
    /// weapon hand, and the click a target spell or a thing in use waits for (TryReadWaitingClick, TryResolveTargetSpell).
    /// </summary>
    public sealed class UWClassicPanelClick
    {
        private UWInput Input => _drag.Scene.Input;

        /// <summary>The drag - the owner of the classic panel's click.</summary>
        private readonly UWItemDrag _drag;

        private readonly UWInventory _inventory;

        private readonly UWGameUI _gameUi;

        private readonly UWClassicTradeDrag _trade;

        public UWClassicPanelClick(UWItemDrag drag, UWInventory inventory, UWGameUI gameUi,
            UWClassicTradeDrag trade)
        {
            _drag = drag;
            _inventory = inventory;
            _gameUi = gameUi;
            _trade = trade;
        }

        /// <summary>
        /// What a press at mousePos hit on the classic panel - the container icon, a scroll arrow
        /// (both only for a use click, useClick), a place of the open container, of the backpack or
        /// the paperdoll; None for nothing, an empty place, or the 3D view (UWItemDrag.TryStartPending
        /// asks it after the trade areas).
        /// </summary>
        public UWDragSource SourceAt(Vector2 mousePos, bool useClick)
        {
            // Original: the container icon (above left of the container panel, only visible with
            // an open container) closes on left click - no dragging possible, so
            // only checked for the left button at all.
            if (useClick && _gameUi.Inventory.IsContainerOpenIconUnderMouse(mousePos))
                return UWDragSource.ContainerIcon;

            // Original: the scroll arrows scroll the container window by a whole row on left click
            // - no dragging possible either, left
            // button only. The UpArrow moves the entire content UP -
            // the current second row moves up to the first, the ones behind it (further back in the
            // container) become visible; so it increases the scroll offset rather than decreasing
            // it (the reverse for the DownArrow). The step is UWInventoryView's, shared with the
            // modern original page.
            if (useClick && _gameUi.Inventory.IsContainerScrollUpUnderMouse(mousePos))
                return UWDragSource.ScrollArrow(UWInventoryView.ScrollDeltaOf(UWInventoryView.ControlEnum.ScrollUp));

            if (useClick && _gameUi.Inventory.IsContainerScrollDownUnderMouse(mousePos))
                return UWDragSource.ScrollArrow(UWInventoryView.ScrollDeltaOf(UWInventoryView.ControlEnum.ScrollDown));

            // If a container is open, its panel lies exactly on top of the backpack (see
            // UWGameUI.GetBackpackSlotUnderMouse, which then returns -1 itself) - so check this
            // first.
            int containerSlot = _gameUi.Inventory.GetContainerSlotUnderMouse(mousePos);

            if (containerSlot >= 0)
                return _gameUi.Inventory.GetContainerItem(containerSlot) == null
                    ? UWDragSource.None
                    : UWDragSource.Container(containerSlot);

            int slot = _gameUi.Inventory.GetBackpackSlotUnderMouse(mousePos);

            if (slot >= 0)
                return _gameUi.Inventory.GetBackpackItem(slot) == null ? UWDragSource.None : UWDragSource.Backpack(slot);

            // Nothing hit in the backpack - instead check whether an equipped
            // piece is being dragged off the body (unequipping). Fixed hit zones (see
            // UWHudInventory.s_armorHitZoneSlots), not the texture-dependent armour images.
            UWArmorItemMap.BodySlot? zone = _gameUi.Inventory.GetArmorHitZoneUnderMouse(mousePos);

            // The EMPTY weapon hand also counts as a click target - unarmed combat
            // starts there. Without this exception an
            // empty body slot would not be registered, and the click would go nowhere.
            bool emptyWeaponHand = zone.HasValue && zone.Value == _inventory.Model.MainHandSlot;

            // Neither backpack nor paper doll hit. The 3D view is UWWorldInputLoop's: it reads the
            // right button once (UWWorldPointer) and calls TryBeginWorldDrag when a pickable
            // thing is dragged.
            if (!zone.HasValue || (!emptyWeaponHand && _inventory.Model.GetEquipped(zone.Value) == null))
                return UWDragSource.None;

            return UWDragSource.Equip(zone.Value);
        }

        /// <summary>
        /// THE CLICK A TARGET SPELL OR A THING IN USE WAITS FOR, on the inventory page with either button (mous_in_inv's
        /// case 2, one input mode for both): true with the thing under the pointer, null for an empty place or the open
        /// container's icon. THE SCROLL ARROWS page on with either button and the wait goes on, and so it does through a
        /// click anywhere else on the frame: the compass, the flasks, the chain, the runes and the skill list are other
        /// handlers. In the view window the wait reads the click itself - there the right button counts, and the left one
        /// walks.
        /// </summary>
        public bool TryReadWaitingClick(UWControls controls, out UWObject item)
        {
            item = null;

            if (!Input.Mouse.LeftPressed
                && !Input.Mouse.PressedFree(controls.Player.Interact))
                return false;

            Vector2 mousePos = Input.Pointer.Position;

            if (!_gameUi.Panel.IsInventoryClickable() || !_gameUi.ClassicScreen.IsPointerInOriginalArea(mousePos, UWClickRules.InventoryPage, out int _, out int _))
                return false;

            UWClickRules.InventorySpot spot = _gameUi.Inventory.SpotAt(mousePos);

            if (spot == UWClickRules.InventorySpot.ScrollLeft || spot == UWClickRules.InventorySpot.ScrollRight)
            {
                if (_gameUi.Inventory.IsContainerScrollUpUnderMouse(mousePos))
                    _inventory.Model.ScrollContainer(UWInventoryView.ScrollDeltaOf(UWInventoryView.ControlEnum.ScrollUp));
                else if (_gameUi.Inventory.IsContainerScrollDownUnderMouse(mousePos))
                    _inventory.Model.ScrollContainer(UWInventoryView.ScrollDeltaOf(UWInventoryView.ControlEnum.ScrollDown));

                return false;
            }

            item = CarriedItemAt(mousePos);

            return true;
        }

        /// <summary>Which thing lies under the pointer - container window, backpack or paperdoll, in the order of SourceAt and
        /// for the same reason: an open container lies exactly on top of the backpack.</summary>
        private UWObject CarriedItemAt(Vector2 screenPosition)
        {
            int containerSlot = _gameUi.Inventory.GetContainerSlotUnderMouse(screenPosition);

            if (containerSlot >= 0)
                return _gameUi.Inventory.GetContainerItem(containerSlot);

            int backpackSlot = _gameUi.Inventory.GetBackpackSlotUnderMouse(screenPosition);

            if (backpackSlot >= 0)
                return _gameUi.Inventory.GetBackpackItem(backpackSlot);

            UWArmorItemMap.BodySlot? zone = _gameUi.Inventory.GetArmorHitZoneUnderMouse(screenPosition);

            return zone.HasValue ? _inventory.Model.GetEquipped(zone.Value) : null;
        }

        /// <summary>
        /// A pending target spell, discharged onto the inventory (TryReadWaitingClick): the click consumes the spell, even if
        /// it hits nothing valid. And the click still does what it otherwise does: whoever has the wand in a container and
        /// hits its close button with the left button loses the spell AND closes the container.
        ///
        /// That is exactly the return value: true means "the click may continue".
        ///
        /// A projectile spell does not get through here (IsItemTargetSpellPending) - for it
        /// the inventory stays silent.
        /// </summary>
        public bool TryResolveTargetSpell(UWControls controls)
        {
            if (!UWPendingSpell.Of(_drag.Scene.Session).IsTargetSpellPending || !TryReadWaitingClick(controls, out UWObject item))
                return false;

            // One rule with the classic policy (UWPendingSpellState.InventoryPolicy.Classic):
            // on no item the spell is lost.
            UWPendingSpellState.InventoryClickOutcome outcome = UWPendingSpell.Of(_drag.Scene.Session).ResolveInInventory(item,
                UWPendingSpellState.InventoryPolicy.Classic);

            // If the spell found a target, the click is consumed by it - otherwise it would
            // also look at or pick up the item right away.
            return outcome == UWPendingSpellState.InventoryClickOutcome.Lost;
        }

        /// <summary>The use click on the pending source (UWItemDrag.ReleasePending): source is the
        /// press's source, pendingItem the thing still in it.</summary>
        public void Use(UWDragSource source, UWObject pendingItem)
        {
            UWObject item = pendingItem;
            UWConversationTrade pendingTrade = source.Kind == UWDragSource.KindEnum.PlayerTrade ? _trade.Trade : null;

            // A plain left click on an item in the player's trade area marks it for the
            // deal, exactly like its cross (as in the original).
            if (pendingTrade != null)
                pendingTrade.TogglePlayerSelected(source.Index);
            // THE WEAPON HAND (DoInventoryMouse's case 8 and 9): a weapon, a launcher or the empty hand draws or sheathes
            // before any use - also in a conversation, where the original flips the mode at once and the weapon is drawn
            // only once the conversation has returned to the game loop (UWCharacter
            // holds the weapon state machine while a conversation is open). An empty hand starts unarmed combat.
            else if (TogglesFight(source, item))
                _drag.Scene.Controller.ToggleFight();
            // The rest is the session's use (UWSessionUse.UseCarried): in a conversation only a container
            // opens (UseObj's mode 4; the left click uses nothing else, the rune bag's shelf neither),
            // the rune bag flips the panel to its shelf, a container opens, the map opens on
            // the LEFT click (the right click still shows its text), a book is read, what works at once is used, a key or tool
            // starts the use mode.
            else if (item != null)
                UWPlayerUseOn.Of(_drag.Scene.Session).UseCarried(item, UWPlayerUseOn.FromEnum.Carried, false);
        }

        /// <summary>The click on the weapon hand toggles the fight mode instead of a use: the hand empty, or a weapon or a
        /// launcher in it (UWClickRules.WeaponHandTogglesFight).</summary>
        private bool TogglesFight(UWDragSource source, UWObject item)
        {
            return source.IsEquip(_inventory.Model.MainHandSlot)
                && (item == null || UWClickRules.WeaponHandTogglesFight(item.ID));
        }

        /// <summary>Opens the overview map of the current level.</summary>
        public void OpenMap()
        {
            if (_gameUi == null)
                return;

            // The level the character is currently standing on.
            _gameUi.Map.ShowMap(_gameUi.Map.CurrentMapLevelIndex);
        }

        /// <summary>Like a world look target, but for a backpack/equipment/container/
        /// world item that is still in its source slot (a simple click never
        /// removed it). The message comes from UWLookService.DescribeInventoryItem, which reads
        /// the name with +1 on the object ID, since Strings.Blocks[4] is indexed shifted by
        /// one relative to the object ID (see UWArmorItemMap - verified at tile (24,10) on level 1).
        /// For a world object whose object data yields no description, the finished one is taken from
        /// UWEntityInfo.Description instead (the same one UWLookService uses for normal
        /// world look targets) - the raw original string,
        /// UWObjectDescriptionFormatter builds the "You see ..." message from it (see there for
        /// the "_"/"&amp;" structure).</summary>
        public void Look(UWObject item)
        {
            UWObject lookedAt = item;

            if (_drag.Scene.Session.World.Data == null || lookedAt == null)
                return;

            // IN A CONVERSATION the look goes onto the parchment: what the look says - "You see ...", a book's text with its
            // [MORE] - is written into the answer scroll by the message box (UWMessageLog.ToConversation).
            // A text scroll is also read on right click: the look message is the first line of what is
            // read; scrolls without text (picture parchment, map) are only described (UWUsePortUw1.SayCarriedLook).
            // inv_look is the session's (UWSessionLook.LookAtCarried): the thing's look triggers first.
            _drag.Scene.Session.Look.LookAtCarried(lookedAt);
        }

        /// <summary>Right click on the empty weapon hand: unarmed combat mode. Returns false
        /// if something is there or another slot was meant - then it is looked at.</summary>
        public bool TryToggleCombatFromEmptyHand(UWDragSource source)
        {
            if (!source.IsEquip(_inventory.Model.MainHandSlot))
                return false;

            if (_inventory.Model.GetEquipped(source.Slot) != null)
                return false;

            _drag.Scene.Controller.ToggleFight();

            return true;
        }
    }
}
