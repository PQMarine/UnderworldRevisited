#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PARTNER'S POSSESSIONS (UWConversationTrade.PartnerGoods) are his object chain (Special Link). What he does not
    /// already carry, UWCritterLoot rolls when the conversation starts (GenerateInventory) - just like on death -,
    /// and the creature remembers that (LootSpawned) so it does not happen twice. What lies in his slots of the barter is
    /// out of the chain (setup_to_barter).
    /// </summary>
    public sealed class UWConversationPartnerGoods
    {
        private readonly UWConversationTrade _trade;

        internal UWConversationPartnerGoods(UWConversationTrade trade)
        {
            _trade = trade;
        }

        private const int FullQuality = UWObjectMechanics.MaxQuality;

        /// <summary>The conversation functions on his possessions alone (UWConversationFunctionTable).</summary>
        internal static void RegisterFunctions(UWConversationFunctionTable table)
        {
            table.RegisterTrade("do_inv_create", (trade, call) => trade.PartnerGoods.DoInvCreate(call.Argument(0)));

            table.RegisterTrade("do_inv_delete", (trade, call) => trade.PartnerGoods.DoInvDelete(call.Argument(0)));

            table.RegisterTrade("take_from_npc_inv", (trade, call) => trade.PartnerGoods.TakeFromNpcInv(call.Argument(0)));
        }

        // ------------------------------------------------- The chain

        /// <summary>The creature's object chain, extended by the rolled loot the first time
        /// (GenerateInventory - the conversation's start rolls it; this stays the guard the
        /// original's barter routines keep too, BARTER.C:127-128, 920-921, 948-949).</summary>
        internal List<UWObject>? GetChain()
        {
            UWLevel? level = _trade.Level;

            if (_trade.Npc == null || level == null)
                return null;

            GenerateInventory();

            return _trade.Npc.Contents;
        }

        /// <summary>
        /// generate_inventory (UnderworldExhumed obj/TREASURE.C:202-216): the partner's loot, rolled
        /// once - LootSpawned is the original's OBJ_HAS_INV bit - and laid at the head of his chain.
        /// THE CONVERSATION'S START ROLLS IT, as the original: Converse calls it before the script
        /// runs, for a partner not rolled yet (conv/CONVERSE.C:329-330), so UWConversationSession
        /// calls this right after the trade is set up.
        /// </summary>
        public void GenerateInventory()
        {
            UWLevel? level = _trade.Level;

            if (_trade.Npc == null || level == null)
                return;

            if (!_trade.Npc.LootSpawned)
            {
                _trade.Npc.LootSpawned = true;

                if (_trade.HasStats && _trade.Data != null)
                {
                    List<UWCritterLoot.Drop> drops = _trade.Game.CritterLoot.Generate(_trade.Stats,
                        _trade.Data.GameData.CommonObjectProperties, level.LevelNumber, _trade.Data.GameData.ObjectProperties);
                    List<UWObject> loot = new List<UWObject>();

                    foreach (UWCritterLoot.Drop drop in drops)
                    {
                        UWObject? item = CreateItem(drop.ObjectId, drop.Quantity, drop.Quality);

                        if (item == null)
                            continue;

                        // Each piece takes a static slot (DropNPCLoot_ovr150_516 through
                        // GetFreeObject), so what the player splits off afterwards gets the
                        // next one - see UWCarriedSlots (the level is the game's, World.CurrentLevel).
                        UWLevel? carriedLevel = _trade.Game.World.CurrentLevel;

                        if (carriedLevel != null)
                            item.SlotIndex = carriedLevel.TakeStaticSlot();

                        loot.Add(item);
                    }

                    // AT THE HEAD OF THE CHAIN, piece by piece: generate_inventory Obj_Adds each rolled piece
                    // (UnderworldExhumed obj/TREASURE.C:202-216, OBJECTS.C:267), so the last piece
                    // rolled leads and what the partner carried follows - in the trade window
                    // (setup_to_barter walks the chain from its head) and in a later death's spill. The
                    // same insertion as the death's roll (UWCritterLoot.AddToChain).
                    UWCritterLoot.AddToChain(_trade.Npc.Contents, loot);
                }
            }
        }

        /// <summary>A new item for the NPC's inventory, without a place in the world: CreateObj
        /// (UWObjectFactory) with the caller's count and quality - npc_inv_create gives 0x3F
        /// (BARTER.C), the loot its own roll.</summary>
        private UWObject? CreateItem(int id, int quantity, int quality)
        {
            UWObject? item = _trade.Data?.GameData.ObjectFactory.CreatePictured(id, quantity, quality);

            if (item == null)
                return null;

            item.WasSpawned = true;

            return item;
        }

        /// <summary>
        /// npc_inv_add (BARTER.C): an item goes to the partner, at the head of his chain - gold coins
        /// onto the first coin pile of his chain they join (UWObject.CanJoinBarterStack), the
        /// paid stack freed. The same for the goods of an accepted offer (probablyTradeObjects),
        /// give_to_npc and give_ptr_npc.
        /// </summary>
        internal void Take(UWObject? item)
        {
            List<UWObject>? inventory = GetChain();

            if (inventory == null || item == null)
            {
                DropAtPlayer(item);
                return;
            }

            if (item.ID == _trade.Facts.PiledCoinId && TryJoinStack(inventory, item))
                return;

            item.Link = 0;
            inventory.Insert(0, item);
        }

        /// <summary>The first pile of the partner's chain (its top level) that item may join: its
        /// count goes there and it is freed. False when there is none.</summary>
        private bool TryJoinStack(List<UWObject> inventory, UWObject item)
        {
            foreach (UWObject other in inventory)
            {
                if (other == null || !other.CanJoinBarterStack(item))
                    continue;

                other.Quantity = (ushort)(other.Quantity + item.Quantity);
                _trade.Game.CarriedSlots.OnMerged(item);

                return true;
            }

            return false;
        }

        private void DropAtPlayer(UWObject? item)
        {
            if (_trade.World == null || item == null)
                return;

            _trade.World.Objects.DropAtPlayer(item);
        }

        /// <summary>near_mob_put_at(talking_to, item, 5, cull); false when the culling test took it.</summary>
        internal bool DropAtFeet(UWObject item)
        {
            return _trade.World != null && _trade.World.Objects.DropAtCreature(item, _trade.Npc);
        }

        // ------------------------------------------------- Functions

        /// <summary>
        /// do_inv_create(item): a new item in best condition in the partner's possessions. Returns
        /// its handle - or 0 when it joined a pile of the same item he already has: npc_inv_create
        /// (BARTER.C) adds a counted item to the first like pile of his chain
        /// (UWObject.CanJoinBarterStack), frees it and hands back its index, which is 0 by then.
        /// The count is CreateObj's own (its second argument there is the mobile flag, not a count):
        /// a kind of stack class 0 or 2 starts as a pile of one.
        /// </summary>
        private int DoInvCreate(int id)
        {
            List<UWObject>? inventory = GetChain();
            UWObject? item = CreateItem(id, UWObjectFactory.Unset, FullQuality);

            if (inventory == null || item == null)
                return 0;

            // The first game joins a like pile; the second makes a new object always (IUWConversationVariant).
            if (_trade.Facts.InvCreateJoinsStack && TryJoinStack(inventory, item))
                return 0;

            item.Link = 0;
            _trade.Game.QuestThingGuard.Protect(item);
            inventory.Insert(0, item);

            return _trade.Handles.HandleOf(item);
        }

        /// <summary>do_inv_delete(item): the first item with this number disappears from
        /// the partner's possessions.</summary>
        private int DoInvDelete(int id)
        {
            List<UWObject>? inventory = GetChain();

            if (inventory == null)
                return 0;

            foreach (UWObject item in inventory)
            {
                if (item == null || item.ID != id)
                    continue;

                inventory.Remove(item);
                _trade.NotifyChanged();

                return 1;
            }

            return 0;
        }

        /// <summary>take_from_npc_inv(n): the handle of the n-th item in the partner's
        /// possessions, counted from zero.</summary>
        private int TakeFromNpcInv(int index)
        {
            List<UWObject>? inventory = GetChain();

            if (inventory == null || index < 0 || index >= inventory.Count)
                return 0;

            return _trade.Handles.HandleOf(inventory[index]);
        }
    }
}
