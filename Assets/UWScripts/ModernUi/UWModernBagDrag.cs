using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport.UWData;
using Window = UnderworldRevisited.ModernUi.UWModernBagPages.Window;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// WHAT HANGS ON THE MODERN POINTER:
    ///
    ///   - THE THING TAKEN: from a slot of a bag window, the backpack or the paperdoll onto the
    ///     pointer, remembering where from (UWCursorOrigin), and put down where the pointer is - a
    ///     backpack slot (a container there takes it inside, as in the original), a bag slot (the
    ///     model stacks, combines, swaps or appends), a window's free space, the action bar, or -
    ///     outside the windows - the world (low on the screen dropped in front, higher thrown - the
    ///     original's rule, UWPlayerThrow); food and drink put down on the paperdoll's head are
    ///     eaten, as on the classic page. What hangs on the pointer goes back where it came from
    ///     when the bags close (UWInventoryModel.ReturnCursorItem). Putting a piece on through the
    ///     pointer (Equip, EquipCarried) is the same take and drop.
    ///   - THE USE MODE: the right button on
    ///     a thing that is applied to something else (oil flask, key, lockpick, pole ... -
    ///     UWItemTargetRules.Classify) asks "Use ... on what?" and hangs its picture on the pointer;
    ///     the next left click applies it - onto a carried thing in a slot, or onto the world under
    ///     the pointer. The right button, Escape, locking the pointer or
    ///     closing the bags let it go. The anvil in the world comes the same way. THE WAITING THING AND THE CLICK'S
    ///     SEQUENCE ARE UWPlayerUseOn's, for both games; here its picture, what a thing from
    ///     the world opens and frees (PresentUse, EndUsePresentation) and where the left click lands (ApplyUse).
    ///   - THE PICTURE on the free pointer: the thing's icon and its count. The system pointer is
    ///     hidden behind it by UWPointerCursor (ShowPointerForBags), the one owner of that
    ///     hiding.
    ///
    /// The work is the inventory model's (UWInventoryModel: the pointer item, stacking, combining,
    /// capacity); this class only maps the take and the drop.
    /// </summary>
    internal sealed class UWModernBagDrag
    {
        public UWModernBagDrag(UWModernBags bags)
        {
            _bags = bags;
        }

        private readonly UWModernBags _bags;

        private UWModernUi Modern => _bags.Scene.Modern;

        private UWInput Input => _bags.Scene.Input;

        /// <summary>Where the thing on the pointer came from, to put it back when the bags close - a
        /// backpack place, a container's place, a paperdoll slot or the stack a part was split from
        /// (UWCursorOrigin, read by UWInventoryModel.ReturnCursorItem).</summary>
        private UWCursorOrigin _origin;

        /// <summary>A thing waits in these windows for what it is used on (UWPlayerUseOn.IsInBags).</summary>
        internal bool IsUsing => UWPlayerUseOn.Of(_bags.Scene.Session).IsInBags;

        /// <summary>The anvil's use mode freed the pointer and opened the bags itself: both go back
        /// when it ends.</summary>
        private bool _useFreedPointer;

        private bool _useOpenedBags;

        private RawImage _cursorIcon;

        private Text _cursorCount;

        // ------------------------------------------------- Where it came from

        internal bool ReturnCursorItem()
        {
            UWInventoryModel inventory = _bags.Inventory;

            if (inventory == null || inventory.CursorItem == null)
                return true;

            // The model's one way back (UWInventoryModel.ReturnCursorItem, OrAnywhere): the origin
            // while its place is free or its container or stack still carried, else wherever there is
            // room, then the carried light.
            bool empty = inventory.ReturnCursorItem(_origin, UWInventoryModel.ReturnEnum.OrAnywhere);

            ForgetOrigin();

            return empty;
        }

        internal void ForgetOrigin()
        {
            _origin = UWCursorOrigin.None;
        }

        /// <summary>The stack a part was taken from (the split box), for putting it back.</summary>
        internal void TookFromStack(UWObject stack)
        {
            _origin = UWCursorOrigin.Stack(stack);
        }

        // ------------------------------------------------- Taking and putting down

        /// <summary>Takes the thing in a slot onto the pointer and remembers where from.</summary>
        internal void Take(Window window, int slot, UWInventoryModel inventory)
        {
            ForgetOrigin();

            if (window.Container == null)
            {
                inventory.BeginDragFromBackpack(slot);
                _origin = UWCursorOrigin.Backpack(slot);
            }
            else
            {
                int index = UWInventoryModel.ContentIndexOfShown(window.Container.Contents, window.FirstIndex + slot);

                inventory.BeginDragFromContainerItem(window.Container, index);
                _origin = UWCursorOrigin.Container(window.Container, index);
            }

            _bags.OpenBags.Prune();
        }

        /// <summary>Takes the thing in a paperdoll slot onto the pointer and remembers where from.</summary>
        internal void TakeEquipped(UWArmorItemMap.BodySlot slot, UWInventoryModel inventory)
        {
            ForgetOrigin();
            inventory.BeginDragFromEquip(slot);
            _origin = UWCursorOrigin.Equip(slot);
            _bags.OpenBags.Prune();
        }

        /// <summary>
        /// Puts the thing on the pointer down where the pointer is: a backpack slot (a container
        /// there takes it inside, as in the original), a bag slot (the model stacks, combines,
        /// swaps or appends), a window's free space, or - outside the windows - the world.
        /// </summary>
        internal void Place(Vector2 pointer, UWInventoryModel inventory)
        {
            // Let go on a window over the bags (the help, the combat log): it stays on the pointer, nothing lands under it.
            if (!_bags.Scene.PointerLayers.Reaches(UWPointerLayer.ModernBags, pointer.x, pointer.y))
                return;

            bool placed;
            UWModernBagPages pages = _bags.Pages;

            // A conversation's trade slot (UWModernBagTrade).
            if (_bags.Trade.TryPlace(pointer, inventory, out bool traded))
            {
                if (traded)
                {
                    ForgetOrigin();
                    inventory.ApplyCarriedLight();
                    _bags.OpenBags.Prune();
                }

                return;
            }

            if (_bags.Pages.PanelSlotAt(pointer, out UWArmorItemMap.BodySlot equip))
            {
                // What lands on the head is eaten, as on the classic page (UWItemDrag); a stack is refused
                // (one at a time) and stays on the pointer, its origin with it.
                IUWModernInventory game = Modern.Session != null ? Modern.Session.Inventory : null;

                if (equip == UWArmorItemMap.BodySlot.Helmet && game != null && game.TryConsumePointerItem())
                {
                    if (inventory.CursorItem == null)
                        ForgetOrigin();

                    return;
                }

                placed = inventory.DropCursorItemInEquip(equip);

                if (!placed)
                    ReportRejection(inventory);
            }
            else if (pages.FindSlot(pointer, out Window window, out int slot))
            {
                if (window.Container == null)
                {
                    // A container lying there takes it - the classic frame's rule.
                    placed = inventory.DropOnBackpackSlot(slot) == UWInventoryModel.PutOutcomeEnum.Placed;
                }
                else
                {
                    placed = inventory.DropCursorItemInContainerAt(window.Container,
                        UWInventoryModel.ContentIndexOfShown(window.Container.Contents, window.FirstIndex + slot));
                }

                if (!placed)
                    ReportRejection(inventory);
            }
            else if (pages.FindWindow(pointer, out Window onWindow))
            {
                window = onWindow;

                placed = window.Container == null
                    ? inventory.DropCursorItemInFirstFreeBackpackSlot()
                    : inventory.DropCursorItemInContainerAt(window.Container,
                        window.Container.Contents.Count);

                if (!placed)
                    ReportRejection(inventory);
            }
            else if (Modern.ActionBar != null && Modern.ActionBar.TryGetSlotAt(pointer, out int barSlot))
            {
                // Onto the action bar: the slot is bound to the piece, which goes back to its place
                // (a slot holds the single piece, not a copy).
                Modern.ActionBar.TryBind(barSlot, inventory.CursorItem);
                ReturnCursorItem();
                return;
            }
            else if ((Modern.Panel != null && Modern.Panel.Contains(pointer)) || _bags.Trade.IsConversing
                || (_bags.Pages.IsPageShown && Modern.InventoryPage != null && Modern.InventoryPage.Contains(pointer))
                || (Modern.Runes != null && Modern.Runes.Contains(pointer))
                || (Modern.Minimap != null && Modern.Minimap.Contains(pointer)))
            {
                // Nothing goes into the world through the panels or the minimap, nor in a conversation.
                placed = false;
            }
            else
            {
                // Into the world: laid down or thrown as the game does it (IUWModernInventory).
                placed = Modern.Session != null && Modern.Session.Inventory.DropOrThrowPointerItem(pointer);
            }

            if (!placed)
                return;

            // A swap leaves the displaced thing on the pointer; its origin is unknown then.
            ForgetOrigin();
            inventory.ApplyCarriedLight();
            _bags.OpenBags.Prune();
        }

        /// <summary>Says why a container refused the item - the sentences are
        /// UWItemMessages.ContainerRejection, shared with UWItemDrag.</summary>
        internal void ReportRejection(UWInventoryModel inventory)
        {
            if (Modern.Session == null)
                return;

            string message = _bags.Scene.Session.Texts.Items.ContainerRejection(inventory.LastContainerRejection,
                inventory.LastContainerRejectionContainer);

            if (message != null)
                Modern.Session.Messages.Say(message);
        }

        // ------------------------------------------------- Putting a piece on

        /// <summary>Where the right button puts a piece on: armour on its place, a ring on a free
        /// finger, a weapon into the weapon hand. Nothing else.</summary>
        internal static bool TryGetEquipSlot(UWObject item, UWInventoryModel inventory, out UWArmorItemMap.BodySlot slot)
        {
            slot = UWArmorItemMap.BodySlot.RightHandSlot;

            if (UWArmorItemMap.TryGet(item.ID, out UWArmorItemMap.Entry entry))
            {
                slot = entry.Slot;
                return true;
            }

            if (UWArmorItemMap.Fits(item, UWArmorItemMap.BodySlot.LeftRing))
            {
                slot = inventory.GetEquipped(UWArmorItemMap.BodySlot.LeftRing) == null
                    || inventory.GetEquipped(UWArmorItemMap.BodySlot.RightRing) != null
                    ? UWArmorItemMap.BodySlot.LeftRing
                    : UWArmorItemMap.BodySlot.RightRing;
                return true;
            }

            // Weapons the right button puts into the hand: the melee ones and the bows, crossbows
            // and slings - not the ammunition and spell missiles between (UWObjectIds.IsHandWeapon).
            if (UWObjectIds.IsHandWeapon(item.ID))
            {
                slot = inventory.MainHandSlot;
                return true;
            }

            return false;
        }

        /// <summary>Puts a piece on through the pointer, as a drag onto the paperdoll would: what
        /// was worn there goes back to the piece's place; if that refuses it, it stays on the
        /// pointer.</summary>
        internal void Equip(Window window, int slot, UWArmorItemMap.BodySlot bodySlot, UWInventoryModel inventory)
        {
            Take(window, slot, inventory);

            if (inventory.CursorItem == null)
                return;

            // Putting the piece ON: a bag in the slot is swapped, not filled (the drop fills it).
            if (!inventory.DropCursorItemInEquip(bodySlot, false))
            {
                ReturnCursorItem();
                return;
            }

            if (inventory.CursorItem != null)
                ReturnCursorItem();
            else
                ForgetOrigin();

            inventory.ApplyCarriedLight();
        }

        /// <summary>
        /// Puts a carried piece on wherever it lies - the backpack, a bag or another slot - as the
        /// right button does from a window: through the pointer, what was worn there goes back to
        /// the piece's place (for the action bar's weapons, UWModernActionBar). False with a thing
        /// already on the pointer or a piece not carried.
        /// </summary>
        internal bool EquipCarried(UWObject item, UWArmorItemMap.BodySlot slot)
        {
            UWInventoryModel inventory = _bags.Inventory;

            if (inventory == null || item == null || inventory.CursorItem != null)
                return false;

            ForgetOrigin();

            int backpack = System.Array.IndexOf(inventory.Backpack, item);

            if (backpack >= 0)
            {
                inventory.BeginDragFromBackpack(backpack);
                _origin = UWCursorOrigin.Backpack(backpack);
            }
            else if (FindEquipped(inventory, item, out UWArmorItemMap.BodySlot from))
            {
                if (from == slot)
                    return true;

                inventory.BeginDragFromEquip(from);
                _origin = UWCursorOrigin.Equip(from);
            }
            else if (FindHolder(inventory, item, out UWObject holder))
            {
                int index = holder.Contents.IndexOf(item);

                inventory.BeginDragFromContainerItem(holder, index);
                _origin = UWCursorOrigin.Container(holder, index);
            }
            else
            {
                return false;
            }

            _bags.OpenBags.Prune();

            if (inventory.CursorItem == null)
                return false;

            if (!inventory.DropCursorItemInEquip(slot, false) || inventory.CursorItem != null)
                ReturnCursorItem();
            else
                ForgetOrigin();

            inventory.ApplyCarriedLight();

            return true;
        }

        private static bool FindEquipped(UWInventoryModel inventory, UWObject item, out UWArmorItemMap.BodySlot slot)
        {
            UWObject[] slots = inventory.EquipSlots;

            for (int slotIndex = 0; slotIndex < slots.Length; slotIndex++)
            {
                if (slots[slotIndex] == item)
                {
                    slot = (UWArmorItemMap.BodySlot)slotIndex;
                    return true;
                }
            }

            slot = UWArmorItemMap.BodySlot.Helmet;
            return false;
        }

        /// <summary>The carried container a piece lies in directly.</summary>
        private static bool FindHolder(UWInventoryModel inventory, UWObject item, out UWObject holder)
        {
            foreach (UWObject candidate in inventory.EnumerateAll())
            {
                if (candidate.Contents.Contains(item))
                {
                    holder = candidate;
                    return true;
                }
            }

            holder = null;
            return false;
        }

        // ------------------------------------------------- The use mode

        /// <summary>The use mode in these windows (UWPlayerUseOn.Begin holds the thing): it waits for the left click that
        /// says what it goes onto.
        /// From the world (the anvil) the bags open and the pointer frees, as its target is a carried
        /// thing - the one exception to the pointer being the right button's (with the pointer locked the anvil
        /// would do nothing, and the right button to free it would cancel);
        /// both go back when the mode ends.
        /// E ON A THING IN THE SHUT BACKPACK: the mode needs the bags active - shut, their Update would end it the same
        /// moment and the pointer would show no thing. So they open for the mode as for the anvil and shut
        /// again when it ends (a click works as well, as it opens them first, ClickShutBackpack).</summary>
        internal void PresentUse(bool fromWorld)
        {
            _useOpenedBags = false;
            _useFreedPointer = false;

            if ((fromWorld && !_bags.IsOpen) || (!fromWorld && !_bags.IsActive))
            {
                _bags.Open();
                _useOpenedBags = true;
            }

            if (fromWorld && !Modern.Pointer.IsFree)
            {
                Modern.Pointer.Free();
                _useFreedPointer = true;
            }
        }

        /// <summary>The right button, Escape, the locked pointer or the shut bags let the waiting thing go.</summary>
        internal void CancelUse()
        {
            if (IsUsing)
                UWPlayerUseOn.Of(_bags.Scene.Session).Cancel();
        }

        /// <summary>The mode ended (UWPlayerUseOn, after the thing acted): what PresentUse opened and freed goes back.</summary>
        internal void EndUsePresentation()
        {
            // The flags first: locking cancels again.
            bool lockPointer = _useFreedPointer && !Modern.Pointer.HoldToLook;
            bool close = _useOpenedBags && _bags.IsOpen;

            _useFreedPointer = false;
            _useOpenedBags = false;

            if (close)
                _bags.Close();

            // A question follows (the anvil's repair): the pointer locks only after its answer. Locked
            // now and freed by the question box the next moment, Windows kept the pointer invisible.
            if (lockPointer && Modern.Session != null && Modern.Session.Messages.IsAskingYesNo)
            {
                UWModernQuestion question = Modern.Question;

                if (question != null)
                    question.LockWhenAnswered();
            }
            else if (lockPointer)
                Modern.Pointer.Lock();
        }

        /// <summary>The click of the use mode: onto the thing in a slot, onto nothing on another window
        /// of the modern UI, else onto the world under the pointer (UWPlayerUseOn's sequence; the mode ends either way but
        /// for the first game's pole on a carried thing).</summary>
        internal void ApplyUse(Vector2 pointer, UWInventoryModel inventory)
        {
            UWPlayerUseOn use = UWPlayerUseOn.Of(_bags.Scene.Session);
            IUWModernInventory game = Modern.Session != null ? Modern.Session.Inventory : null;
            bool canUse = game != null && game.CanUse;
            UWObject target = null;

            if (_bags.Pages.PanelSlotAt(pointer, out UWArmorItemMap.BodySlot bodySlot))
                target = inventory.GetEquipped(bodySlot);
            else if (_bags.Pages.FindSlot(pointer, out Window window, out int slot))
                target = _bags.Pages.GetItem(window, slot);

            if (canUse && target != null)
                use.ApplyOnCarried(target);
            else if (canUse && !Modern.IsOverUi(pointer))
            {
                use.ApplyAt(pointer);
                inventory.ApplyCarriedLight();
            }
            else
                use.EndByClick();
        }

        // ------------------------------------------------- The picture on the pointer

        /// <summary>The thing's icon and count, made on the bags' canvas between the hover line and
        /// the tooltip (UWModernBagView).</summary>
        internal void BuildPointerItem(RectTransform root)
        {
            _cursorIcon = UWUiKit.CreateRawImage(root, "Pointer item");
            UWIconPalette.ApplySmooth(_cursorIcon);
            _cursorCount = UWUiKit.CreateText(root, "Pointer count", TextAnchor.LowerRight, UWModernPalette.HudText);
        }

        internal void KeepPointerItemOnTop()
        {
            _cursorIcon.transform.SetAsLastSibling();
            _cursorCount.transform.SetAsLastSibling();
        }

        internal void LayoutPointerItem(UWInventoryModel inventory)
        {
            UWObject item = _bags.IsActive ? inventory.CursorItem ?? (IsUsing ? UWPlayerUseOn.Of(_bags.Scene.Session).Item : null) : null;
            UWTexture source = item != null ? item.Icon ?? item.Texture : null;

            if (source == null || !Input.Pointer.HasMouse)
            {
                _cursorIcon.enabled = false;
                _cursorCount.enabled = false;
                Modern.Session.World.ShowPointerForBags(true);
                return;
            }

            Texture2D icon = UWIconCache.Texture(source, Modern.Filter);
            Vector2 pointer = Input.Pointer.Position;
            float scale = _bags.View.Scale;

            _cursorIcon.texture = icon;
            _cursorIcon.enabled = true;

            // THE THING IS THE POINTER: with a fast mouse the thing would trail the
            // free pointer. The system pointer is drawn by the OS at scan-out with the newest
            // position, our icon a frame later from the position the frame sampled - two pointers
            // can never agree under a fast hand. So while something hangs on the free pointer the
            // system pointer is hidden and the thing alone shows where one points, as in the
            // original, where the picked-up thing replaces the cursor. Restored once the hand is empty.
            Modern.Session.World.ShowPointerForBags(false);
            UWUiKit.SetRect(_cursorIcon.rectTransform, pointer.x - (icon.width * UWModernHudArt.PixelAspectX * scale * 0.5f),
                pointer.y - (icon.height * scale * 0.5f), icon.width * UWModernHudArt.PixelAspectX * scale, icon.height * scale);

            int count = item.PieceCount;

            _cursorCount.enabled = count > 1;

            if (count > 1)
            {
                _cursorCount.text = count.ToString();
                _cursorCount.fontSize = Mathf.Max(9, Mathf.RoundToInt(4f * scale));
                UWUiKit.SetRect(_cursorCount.rectTransform, pointer.x - (icon.width * UWModernHudArt.PixelAspectX * scale * 0.5f),
                    pointer.y - (icon.height * scale * 0.5f) - (2 * scale), ((icon.width * UWModernHudArt.PixelAspectX) + 2) * scale, 6 * scale);
            }
        }
    }
}
