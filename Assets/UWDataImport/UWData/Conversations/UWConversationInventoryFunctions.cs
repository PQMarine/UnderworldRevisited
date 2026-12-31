#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE CONVERSATION FUNCTIONS ON WHAT THE TWO CARRY (UWConversationTrade.InventoryFunctions), apart from the barter:
    /// show_inv, find_inv, count_inv, identify_inv, check_inv_quality and set_inv_quality look at a thing or change it;
    /// give_to_npc, give_ptr_npc, take_from_npc and take_id_from_npc hand one over (BARTER.C, CONVERSE.C). Things come and
    /// go as numbers (UWConversationHandles).
    /// </summary>
    public sealed class UWConversationInventoryFunctions
    {
        private readonly UWConversationTrade _trade;

        internal UWConversationInventoryFunctions(UWConversationTrade trade)
        {
            _trade = trade;
        }

        /// <summary>Writes what the trade functions hand to a conversation into the log - for
        /// tracking down why a partner does not take what he asked for. Left in, switched off.</summary>
        private static readonly bool s_logTrade = false;

        /// <summary>The functions of this class (UWConversationFunctionTable).</summary>
        internal static void RegisterFunctions(UWConversationFunctionTable table)
        {
            // The array comes as an ADDRESS, not as a value - taking the value would hand over the
            // contents of the local instead of the list.
            table.RegisterTrade("give_to_npc", (trade, call) => trade.InventoryFunctions.GiveToNpc(call.Argument(0), call.Address(1)));

            table.RegisterTrade("take_from_npc", (trade, call) => trade.InventoryFunctions.TakeFromNpc(call.Argument(0)));

            table.RegisterTrade("show_inv", (trade, call) => trade.InventoryFunctions.ShowInv(call.Addresses));

            // find_inv(item, where): FIRST the item is pushed, THEN the search location (0 partner,
            // otherwise player) - like that in all conversations, and the reference reads the search
            // location from the top of the stack. Judy (level 4) finds the picture of Tom (272) that way.
            // The other functions have the first argument at the bottom.
            table.RegisterTrade("find_inv", (trade, call) => trade.InventoryFunctions.FindInv(call.Argument(1), call.Argument(0)));

            table.RegisterTrade("count_inv", (trade, call) => trade.InventoryFunctions.CountInv(call.Argument(0)));

            table.RegisterTrade("give_ptr_npc", (trade, call) => trade.InventoryFunctions.GivePtrNpc(call.Argument(0), call.Argument(1)));

            table.RegisterTrade("take_id_from_npc", (trade, call) => trade.InventoryFunctions.TakeIdFromNpc(call.Argument(0)));

            table.RegisterTrade("identify_inv", (trade, call) => trade.InventoryFunctions.IdentifyInv(call.Arguments, call.Addresses));

            table.RegisterTrade("check_inv_quality", (trade, call) =>
            {
                UWObject? item = trade.Handles.Resolve(call.Argument(0));

                return item != null ? item.Quality : 0;
            });

            table.RegisterTrade("set_inv_quality", (trade, call) =>
            {
                UWObject? item = trade.Handles.Resolve(call.Argument(0));

                if (item != null)
                    item.Quality = (ushort)(call.Argument(1) & 0x3F);

                return 0;
            });
        }

        // ------------------------------------------------- Looking

        /// <summary>
        /// show_inv(arrayIds, arrayHandles): the player's marked goods - four
        /// entries per array, object number and handle, rest zero. Returns the count.
        ///
        /// The conversations compare the first array almost everywhere with object numbers (coins
        /// 160, bread 176 and so on). Carasso on level 8 compares with 1011, a class -
        /// that is how it is in the data, and that is why his food question fails in the reference too.
        /// What the original does there is unresolved.
        /// </summary>
        private int ShowInv(IReadOnlyList<int> addresses)
        {
            if (_trade.Vm == null || addresses == null || addresses.Count < 2)
                return 0;

            int ids = addresses[0];
            int handles = addresses[1];
            int count = 0;

            for (int slot = 0; slot < _trade.Slots; slot++)
            {
                UWObject? item = _trade.PlayerItems[slot];

                if (item == null || !_trade.PlayerSelected[slot])
                    continue;

                _trade.Vm.WriteMemory(ids + count, item.ID);
                _trade.Vm.WriteMemory(handles + count, _trade.Handles.HandleOf(_trade.PlayerItems[slot]));
                count++;

                if (s_logTrade)
                    UWLog.Info(string.Format("[Trade] show_inv {0}: id {1}, handle {2}, count {3}, quantity bit {4}, quantity {5}",
                        count, item.ID, _trade.Handles.HandleOf(_trade.PlayerItems[slot]), item.PieceCount, item.HasQuantity, item.Quantity));
            }

            for (int at = count; at < _trade.Slots; at++)
            {
                _trade.Vm.WriteMemory(ids + at, 0);
                _trade.Vm.WriteMemory(handles + at, 0);
            }

            if (s_logTrade)
            {
                System.Text.StringBuilder text = new System.Text.StringBuilder();

                text.AppendFormat("[Trade] show_inv returns {0}, ids at {1}, handles at {2}:", count, ids, handles);

                for (int at = 0; at <= _trade.Slots + 1; at++)
                    text.AppendFormat(" [{0}] {1}/{2}", at, _trade.Vm.ReadMemory(ids + at), _trade.Vm.ReadMemory(handles + at));

                UWLog.Info(text.ToString());
            }

            return count;
        }

        /// <summary>find_inv(item, who): 0 searches the partner's possessions, otherwise the
        /// player's inventory (argument order see RegisterFunctions). Below 1000 the object number, above it the
        /// class. Returns the handle. Both sides look into containers (npc_barter_find, BARTER.C:
        /// Obj_InList with recurse - each item, then what it holds, then the next).
        /// </summary>
        private int FindInv(int who, int wanted)
        {
            IEnumerable<UWObject>? items = who == 0
                ? EnumerateWithContents(_trade.PartnerGoods.GetChain())
                : (_trade.Inventory != null ? _trade.Inventory.EnumerateAll() : null);

            if (items == null)
                return 0;

            foreach (UWObject item in items)
            {
                if (item != null && UWConversationHandles.Matches(item, wanted))
                    return _trade.Handles.HandleOf(item);
            }

            return 0;
        }

        /// <summary>A chain depth-first, each item before what it holds (Obj_InList's recursion: an
        /// object without the quantity bit that links to others).</summary>
        private static IEnumerable<UWObject> EnumerateWithContents(List<UWObject>? chain, int depth = 0)
        {
            if (chain == null || depth > 8)
                yield break;

            foreach (UWObject item in chain)
            {
                if (item == null)
                    continue;

                yield return item;

                if (!item.HasQuantity)
                {
                    foreach (UWObject inner in EnumerateWithContents(item.Contents, depth + 1))
                        yield return inner;
                }
            }
        }

        /// <summary>count_inv(handle): the pieces of a pile, one for a single thing.</summary>
        private int CountInv(int handle)
        {
            UWObject? item = _trade.Handles.Resolve(handle);

            if (s_logTrade)
                UWLog.Info(string.Format("[Trade] count_inv handle {0} -> {1}",
                    handle, item != null ? item.PieceCount : 0));

            return item != null ? item.PieceCount : 0;
        }

        /// <summary>
        /// identify_inv(handle, article, &amp;text, knowledge): describes an item - the text goes as a
        /// new string number into the third argument - and returns its value in the eyes of the
        /// partner.
        ///
        /// identify_inv_ovr100_16B6: "magical" at knowledge 2 and the enchantment's name at
        /// 3 - with the KNOWLEDGE THE CONVERSATION PASSES, no Lore roll, and nothing is written into
        /// the item, so it is not identified afterwards (Shak "identifying" a ring for a gold piece
        /// leaves it unidentified). Shak passes 0.
        ///
        /// conv_inv_name (CONVERSE.C): the text is UWItemDescriptions.IdentifyName - the article only
        /// when the second argument asks for it, no condition word; and the value is the partner's
        /// appraisal, his likes and his blur included (assess_value with npc_assess), so Shak's repair
        /// price and the identifier's quotes differ by up to his blur.
        /// </summary>
        private int IdentifyInv(IReadOnlyList<int> arguments, IReadOnlyList<int> addresses)
        {
            UWObject? item = _trade.Handles.Resolve(UWConversationVM.Argument(arguments, 0));

            if (item == null || _trade.Vm == null)
                return 0;

            int value = _trade.Appraisal.GetItemValue(item, true, _trade.Accuracy);

            if (addresses != null && addresses.Count >= 3)
            {
                string text = _trade.Game.ItemDescriptions.IdentifyName(item,
                    UWConversationVM.Argument(arguments, 1) != 0, UWConversationVM.Argument(arguments, 3));

                _trade.Vm.WriteMemory(addresses[2], _trade.RegisterString(text));
            }

            return value;
        }

        // ------------------------------------------------- From the player to the partner

        /// <summary>
        /// give_to_npc(count, array): the goods with the handles in the array go to the partner -
        /// with nothing in return, this is how you give something away.
        ///
        /// conv_give_inv (CONVERSE.C): EXACTLY the first count entries of the array,
        /// from its first word (a script's array counts from 1 through OFFSET, base + index - 1, so
        /// its first element lies on that word - the guard of conversation 15 writes its food
        /// handles there), each one a different marked good, or nothing is handed over.
        /// </summary>
        private int GiveToNpc(int count, int arrayAddress)
        {
            if (_trade.Vm == null)
                return 0;

            int selected = 0;

            for (int slot = 0; slot < _trade.Slots; slot++)
            {
                if (_trade.PlayerItems[slot] != null && _trade.PlayerSelected[slot])
                    selected++;
            }

            if (selected < count)
                return 0;

            List<int> slots = new List<int>();

            for (int at = 0; at < count; at++)
            {
                int wanted = _trade.Vm.ReadMemory(arrayAddress + at);
                int found = -1;

                for (int slot = 0; slot < _trade.Slots && found < 0; slot++)
                {
                    if (_trade.PlayerItems[slot] != null && _trade.PlayerSelected[slot]
                        && _trade.Handles.HandleOf(_trade.PlayerItems[slot]) == wanted && !slots.Contains(slot))
                        found = slot;
                }

                if (s_logTrade)
                    UWLog.Info(string.Format("[Trade] give_to_npc entry {0}: handle {1} -> slot {2}", at, wanted, found));

                // All or nothing: one entry that names no marked good stops the whole gift.
                if (found < 0)
                    return 0;

                slots.Add(found);
            }

            foreach (int slot in slots)
            {
                _trade.PartnerGoods.Take(_trade.PlayerItems[slot]);
                _trade.PlayerItems[slot] = null;
                _trade.PlayerSelected[slot] = false;
            }

            _trade.NotifyChanged();

            return 1;
        }

        /// <summary>
        /// give_ptr_npc(handle, quantity): an item of the player goes to the partner - from the
        /// barter area or directly from the inventory. A partial quantity is split off if one
        /// is requested and the stack is larger.
        ///
        /// give_ptr_npc (CONVERSE.C): from the barter area only out of a MARKED slot
        /// (player_barter_items lists the marked ones); anything else goes the inventory's way
        /// (invRemoveObject), which answers 0 for a thing the player does not carry - an unmarked
        /// slot's thing among them - before any pile is split.
        /// </summary>
        private int GivePtrNpc(int handle, int quantity)
        {
            UWObject? item = _trade.Handles.Resolve(handle);

            if (item == null)
                return 0;

            for (int slot = 0; slot < _trade.Slots; slot++)
            {
                if (_trade.PlayerItems[slot] != item || !_trade.PlayerSelected[slot])
                    continue;

                _trade.PlayerItems[slot] = null;
                _trade.PlayerSelected[slot] = false;
                _trade.PartnerGoods.Take(item);
                _trade.NotifyChanged();

                return 1;
            }

            UWInventoryModel? inventory = _trade.Inventory;

            if (inventory == null || inventory.FindCarried(carried => carried == item) == null)
                return 0;

            if (quantity > 0 && item.HasQuantity && item.Quantity > quantity)
            {
                UWObject part = item.CloneWithQuantity(quantity);

                item.Quantity = (ushort)(item.Quantity - quantity);
                inventory.NotifyChanged();
                _trade.PartnerGoods.Take(part);

                return 1;
            }

            if (!inventory.RemoveItem(item))
                return 0;

            _trade.PartnerGoods.Take(item);

            return 1;
        }

        // ------------------------------------------------- From the partner to the player

        /// <summary>The switch of deviations.giftsNeedNoFreeHand: on by default (our fix).</summary>
        public const bool GiftsNeedNoFreeHandApplied = true;

        /// <summary>
        /// THE ORIGINAL HANDS NOTHING OVER WHILE THE HAND IS FULL: npc_barter_give and npc_barter_give_id answer 0 at once when
        /// something is on the pointer, and the thing stays with the partner. No script of either game asks for that answer; they
        /// tell only the hand or a slot (1) and the floor (2, 3) apart, or do not look, and note the gift as given. The Shield of
        /// Valor, the Standard of Honor and Dupre's key to the sewers are lost that way, and a first gift still on the pointer
        /// refuses a second. OUR FIX (a deliberate deviation) lets it go the way of a thing too heavy to carry: a free slot, else
        /// the floor (HandOver).
        /// </summary>
        private bool IsRefusedForFullHand =>
            !_trade.Game.Rules.Deviations.GiftsNeedNoFreeHand && _trade.Inventory != null && _trade.Inventory.CursorItem != null;

        /// <summary>take_from_npc(item): the partner hands over an item from his possessions (object
        /// number, or class from 1000) - npc_barter_give (BARTER.C): into the hand if it is free and he can carry it, else a
        /// free slot of the barter area (1); else down at the partner's feet, radius 5 (2); 3 when
        /// the culling test takes it there. The original gives nothing while the player holds something on the pointer (0,
        /// IsRefusedForFullHand).</summary>
        private int TakeFromNpc(int wanted)
        {
            if (IsRefusedForFullHand)
                return 0;

            List<UWObject>? inventory = _trade.PartnerGoods.GetChain();

            if (inventory == null)
                return 0;

            foreach (UWObject item in inventory)
            {
                if (item == null)
                    continue;

                bool match = wanted >= UWConversationHandles.ClassBase
                    ? (item.ID >> 4) == wanted - UWConversationHandles.ClassBase
                    : item.ID == wanted;

                if (!match)
                    continue;

                inventory.Remove(item);

                return HandOver(item);
            }

            return 0;
        }

        /// <summary>take_id_from_npc(handle): the partner hands over this item -
        /// npc_barter_give_id, the same answers as take_from_npc (TakeFromNpc).</summary>
        private int TakeIdFromNpc(int handle)
        {
            if (IsRefusedForFullHand)
                return 0;

            UWObject? item = _trade.Handles.Resolve(handle);
            List<UWObject>? inventory = _trade.PartnerGoods.GetChain();

            // Only an item of his chain (npc_barter_give_id walks it): a good laid out in his slots is
            // out of it and answers 0, as in the original.
            if (item == null || inventory == null || !inventory.Remove(item))
                return 0;

            return HandOver(item);
        }

        /// <summary>
        /// The partner hands over an item just taken out of his chain: into the hand, as in the original
        /// (take_from_npc_ovr095_1AB1, take_id_from_npc_ovr095_1C42: ObjectInHand) - the player then puts it down where he
        /// wants - otherwise into a free slot of the barter area (1), otherwise onto the floor (2, or 3 when the culling test
        /// takes it there).
        /// </summary>
        private int HandOver(UWObject item)
        {
            item.Link = 0;

            if (GiveToHand(item))
                return 1;

            for (int slot = 0; slot < _trade.Slots; slot++)
            {
                if (_trade.PlayerItems[slot] != null)
                    continue;

                _trade.PlayerItems[slot] = item;
                _trade.PlayerSelected[slot] = false;
                _trade.NotifyChanged();
                return 1;
            }

            _trade.NotifyChanged();

            return _trade.PartnerGoods.DropAtFeet(item) ? 2 : 3;
        }

        /// <summary>Attaches an item to the cursor if nothing is attached there. UWItemDrag turns
        /// it into a sticky drag.</summary>
        private bool GiveToHand(UWObject item)
        {
            UWInventoryModel? inventory = _trade.Inventory;

            if (inventory == null || inventory.CursorItem != null)
                return false;

            // Only if the player can carry it - otherwise the barter area. Thus UW.EXE
            // take_id_from_npc_ovr095_1C42 (check before putting it in the hand): with 0 carrying
            // capacity the picture of Tom lands in the barter area, not in the hand.
            if (!CanCarry(item))
                return false;

            inventory.BeginDragFromExternal(item);
            _trade.NotifyChanged();

            return true;
        }

        /// <summary>Does the item still fit within the carrying capacity? Maximum load from the player
        /// data against what backpack and equipment already weigh, via UWInventoryModel.CanCarry (the
        /// same calculation as the weight display).</summary>
        private bool CanCarry(UWObject item)
        {
            UWInventoryModel? inventory = _trade.Inventory;

            return inventory == null || inventory.CanCarry(item);
        }
    }
}
