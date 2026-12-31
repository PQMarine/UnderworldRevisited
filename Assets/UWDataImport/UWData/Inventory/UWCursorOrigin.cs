#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHERE THE THING ON THE POINTER CAME FROM, so that a drag which finds no place can put it back: one value read
    /// by one rule, UWInventoryModel.ReturnCursorItem, for both schemes.
    ///
    /// One origin at a time: whoever takes a thing onto the pointer says where from; after a swap
    /// the thing now on the pointer has no known origin (None).
    /// </summary>
    public readonly struct UWCursorOrigin
    {
        public enum KindEnum
        {
            /// <summary>Unknown - after a swap, from the world, from a trade slot.</summary>
            None,

            /// <summary>A backpack place (Index).</summary>
            Backpack,

            /// <summary>A paperdoll slot (Slot).</summary>
            Equip,

            /// <summary>A place in a carried container's contents (Holder, Index).</summary>
            Container,

            /// <summary>A part split off a carried stack (Holder is the stack).</summary>
            Stack
        }

        public readonly KindEnum Kind;

        /// <summary>The backpack place, or the place in the container's contents.</summary>
        public readonly int Index;

        public readonly UWArmorItemMap.BodySlot Slot;

        /// <summary>The container, or the stack the part came from.</summary>
        public readonly UWObject? Holder;

        private UWCursorOrigin(KindEnum kind, int index, UWArmorItemMap.BodySlot slot, UWObject? holder)
        {
            Kind = kind;
            Index = index;
            Slot = slot;
            Holder = holder;
        }

        public static UWCursorOrigin None => new UWCursorOrigin(KindEnum.None, -1, default, null);

        public static UWCursorOrigin Backpack(int slot)
        {
            return new UWCursorOrigin(KindEnum.Backpack, slot, default, null);
        }

        public static UWCursorOrigin Equip(UWArmorItemMap.BodySlot slot)
        {
            return new UWCursorOrigin(KindEnum.Equip, -1, slot, null);
        }

        public static UWCursorOrigin Container(UWObject container, int index)
        {
            return new UWCursorOrigin(KindEnum.Container, index, default, container);
        }

        public static UWCursorOrigin Stack(UWObject stack)
        {
            return new UWCursorOrigin(KindEnum.Stack, -1, default, stack);
        }
    }
}
