#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE NUMBERS A CONVERSATION KNOWS THINGS BY (UWConversationTrade.Handles).
    ///
    /// HANDLES: the conversation functions pass items around as numbers - find_inv returns
    /// one, count_inv or give_to_npc get it back. They are the OBJECT NUMBERS of the level, as
    /// in UW.EXE (take_id_from_npc_ovr095_1C42 walks the partner's chain comparing
    /// ReverseObjectLookup with it): UWCarriedSlots.NumberOf, which carried objects have. A
    /// conversation may KEEP one - Shak stores the item he repairs in his global 2
    /// and hands it back by it in a later conversation, so the number must stay the same
    /// object's. Only an item without a number (one created here) gets one from the
    /// directory, from DirectoryHandleBase on.
    ///
    /// KINDS: what a conversation asks for is an object number, or from ClassBase on a whole class (Matches).
    /// </summary>
    public sealed class UWConversationHandles
    {
        private readonly UWConversationTrade _trade;

        internal UWConversationHandles(UWConversationTrade trade)
        {
            _trade = trade;
        }

        /// <summary>Handles of items without an object number start here - above the level's
        /// 1024 objects, so they never meet a real number.</summary>
        private const int DirectoryHandleBase = 1024;

        /// <summary>Goods with number 1000 and above mean a whole class: (number - 1000)
        /// is the object number divided by sixteen.</summary>
        internal const int ClassBase = 1000;

        /// <summary>The directory of handles. Handle = index in this list + 1.</summary>
        private readonly List<UWObject> _handles = new List<UWObject>();

        /// <summary>The handle of an item: its object number, else a directory entry assigned the
        /// first time it is named.</summary>
        public int HandleOf(UWObject? item)
        {
            if (item == null)
                return 0;

            int number = _trade.Game.CarriedSlots.NumberOf(item);

            if (number > 0 && number < DirectoryHandleBase)
                return number;

            int index = _handles.IndexOf(item);

            if (index < 0)
            {
                _handles.Add(item);
                index = _handles.Count - 1;
            }

            return DirectoryHandleBase + index + 1;
        }

        /// <summary>The item behind a handle: in the slots of both sides, the partner's possessions, on the pointer or on the
        /// player; null when it is in none of them.</summary>
        public UWObject? Resolve(int handle)
        {
            if (handle > DirectoryHandleBase)
                return handle - DirectoryHandleBase <= _handles.Count ? _handles[handle - DirectoryHandleBase - 1] : null;

            if (handle <= 0)
                return null;

            foreach (UWObject? npcItem in _trade.NpcItems)
                if (npcItem != null && _trade.Game.CarriedSlots.NumberOf(npcItem) == handle)
                    return npcItem;

            foreach (UWObject? playerItem in _trade.PlayerItems)
                if (playerItem != null && _trade.Game.CarriedSlots.NumberOf(playerItem) == handle)
                    return playerItem;

            UWObject? found = FindNumbered(_trade.PartnerGoods.GetChain(), handle, 0);

            if (found != null)
                return found;

            UWInventoryModel? inventory = _trade.Inventory;

            if (inventory != null)
            {
                if (inventory.CursorItem != null && _trade.Game.CarriedSlots.NumberOf(inventory.CursorItem) == handle)
                    return inventory.CursorItem;

                return inventory.FindCarried(item => _trade.Game.CarriedSlots.NumberOf(item) == handle);
            }

            return null;
        }

        /// <summary>The item with this object number in a chain, its contents included.</summary>
        private UWObject? FindNumbered(List<UWObject>? chain, int number, int depth)
        {
            if (chain == null || depth > 8)
                return null;

            foreach (UWObject item in chain)
            {
                if (item == null)
                    continue;

                if (_trade.Game.CarriedSlots.NumberOf(item) == number)
                    return item;

                if (!item.HasQuantity)
                {
                    UWObject? inner = FindNumbered(item.Contents, number, depth + 1);

                    if (inner != null)
                        return inner;
                }
            }

            return null;
        }

        /// <summary>Whether an item matches a search: below 1000 the object number itself,
        /// above it the class from major and minor class (reference find_barter).</summary>
        internal static bool Matches(UWObject item, int wanted)
        {
            if (wanted < ClassBase)
                return item.ID == wanted;

            int major = (wanted - ClassBase) >> 2;
            int minor = (wanted - ClassBase) & 0x3;

            return UWObjectIds.Major(item.ID) == major && UWObjectIds.Minor(item.ID) == minor;
        }
    }
}
