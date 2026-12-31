#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// PUTTING THE THING ON THE POINTER BACK: one rule for both
    /// schemes, read from one UWCursorOrigin. The classic drag and the modern bags go back
    /// differently, and each difference is behaviour the player knows, so both ways stay, named by ReturnEnum.
    /// </summary>
    public sealed partial class UWInventoryModel
    {
        /// <summary>How a thing goes back (see ReturnCursorItem).</summary>
        public enum ReturnEnum
        {
            /// <summary>
            /// The classic drag's cancel (a scheme change during dragging, or similar): the place it
            /// was taken from - a backpack place or a paperdoll slot - is guaranteed to still be
            /// empty (see BeginDragFrom*), and it goes back there as it was; without a known origin
            /// (after a swap, see DropCursorItemIn*; dragged from the world or from a container - all
            /// of them deliberately fall back only into the backpack instead of their old place) the
            /// first free backpack place is the safety net; with the backpack full it stays on the
            /// pointer.
            /// </summary>
            AsTaken,

            /// <summary>
            /// The modern bags (closing them, the character panel closing, the pointer locking, a
            /// piece that would not go on): back where it came from while that place is still free
            /// or the container or stack still carried, else wherever there is room
            /// (DropCursorItemAnywhere); the carried light is applied afterwards.
            /// </summary>
            OrAnywhere
        }

        /// <summary>
        /// Puts CursorItem back by origin, the way way says. True when the pointer is empty
        /// afterwards (also when nothing hung there); false when the thing found no place and stays.
        /// </summary>
        public bool ReturnCursorItem(UWCursorOrigin origin, ReturnEnum way)
        {
            if (CursorItem == null)
                return true;

            if (way == ReturnEnum.AsTaken)
                ReturnAsTaken(origin);
            else
                ReturnOrAnywhere(origin);

            return CursorItem == null;
        }

        /// <summary>Whether item lies anywhere in the inventory - backpack, equipment or a
        /// container's resolved contents.</summary>
        public bool IsCarried(UWObject item)
        {
            foreach (UWObject carried in EnumerateAll())
            {
                if (carried == item)
                    return true;
            }

            return false;
        }

        private void ReturnAsTaken(UWCursorOrigin origin)
        {
            UWObject? item = CursorItem;
            CursorItem = null;

            if (origin.Kind == UWCursorOrigin.KindEnum.Backpack)
            {
                Backpack[origin.Index] = item;
            }
            else if (origin.Kind == UWCursorOrigin.KindEnum.Equip)
            {
                EquipSlots[(int)origin.Slot] = item;
            }
            else
            {
                int freeSlot = Array.IndexOf(Backpack, null);

                if (freeSlot >= 0)
                    Backpack[freeSlot] = item;
                else
                    CursorItem = item; // Backpack full - better kept at the pointer than lost.
            }

            InventoryChanged?.Invoke();
        }

        private void ReturnOrAnywhere(UWCursorOrigin origin)
        {
            bool back = false;

            // The bags put the pointer's thing back: a part goes onto the stack it came from while
            // that is still carried.
            if (origin.Kind == UWCursorOrigin.KindEnum.Stack && origin.Holder != null && IsCarried(origin.Holder)
                && TryStackInto(origin.Holder))
                back = true;
            else if (origin.Kind == UWCursorOrigin.KindEnum.Equip && GetEquipped(origin.Slot) == null)
                back = DropCursorItemInEquip(origin.Slot, false);
            else if (origin.Kind == UWCursorOrigin.KindEnum.Backpack && origin.Index >= 0
                && Backpack[origin.Index] == null)
                back = DropCursorItemInBackpack(origin.Index);
            else if (origin.Kind == UWCursorOrigin.KindEnum.Container && origin.Holder != null
                && IsCarried(origin.Holder))
                back = InsertCursorItemInContainer(origin.Holder, origin.Index);

            if (!back && CursorItem != null)
                DropCursorItemAnywhere();

            ApplyCarriedLight();
        }
    }
}
