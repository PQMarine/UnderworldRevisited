using System;
using System.Collections.Generic;
using System.Linq;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Conversations and barter: the trade's rules against
    /// UnderworldExhumed BARTER.C, CONVERSE.C and BABLHACK.C, run on a hand-made partner through
    /// the conversation function table, the way the machine calls them.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>A trade with a partner whose chain holds the given ids (in that order), on
        /// level 1, without a player.</summary>
        private UWConversationTrade MakeTrade(CheckContext context, IEnumerable<int> ids,
            out UWNpc npc, out UWConversationSession session)
        {
            npc = new UWNpc((ushort)UWObjectIds.FirstCreature) { LootSpawned = true, Attitude = UWNpc.AttitudeFriendly };

            foreach (int id in ids)
                npc.Contents.Add(new UWObject((ushort)id) { Quality = 40 });

            session = TalkOn(context.Level(0), context.Data, npc, 1);

            return session.Trade;
        }

        /// <summary>Calls a function of the table by name, as the machine does.</summary>
        private static int CallTrade(UWConversationSession session, string name, int[] arguments = null,
            int[] addresses = null, UWConversationVM vm = null)
        {
            return session.CallUnknown(name, 0, arguments ?? Array.Empty<int>(),
                addresses ?? Array.Empty<int>(), vm);
        }

        /// <summary>Ids COMOBJ.DAT values above 0, of a minor class other than 0, from 0x80 on.</summary>
        private static List<int> ValuableIds(DataImport data, int count)
        {
            List<int> ids = new List<int>();
            UWCommonObjectProperties.Entry entry;

            for (int id = 0x80; id < 0x140 && ids.Count < count; id++)
                if (UWObjectIds.Minor(id) != 0 && data.GameData.CommonObjectProperties.TryGet(id, out entry) && entry.Value > 0)
                    ids.Add(id);

            return ids;
        }

        /// <summary>The first id from from on that COMOBJ.DAT values at 0, of a minor class other than 0.</summary>
        private static int WorthlessId(DataImport data, int from = 0x80)
        {
            UWCommonObjectProperties.Entry entry;

            for (int id = from; id < 0x180; id++)
                if (UWObjectIds.Minor(id) != 0 && data.GameData.CommonObjectProperties.TryGet(id, out entry) && entry.Value == 0)
                    return id;

            return -1;
        }

        /// <summary>The first id of minor class 0 with a value, from from on.</summary>
        private static int ValuableMinorZeroId(DataImport data, int from)
        {
            UWCommonObjectProperties.Entry entry;

            for (int id = from; id < 0x180; id++)
                if (UWObjectIds.Minor(id) == 0 && data.GameData.CommonObjectProperties.TryGet(id, out entry) && entry.Value > 0)
                    return id;

            return -1;
        }

        private static int[] SlotIds(UWObject[] slots)
        {
            return slots.Select(item => item == null ? -1 : (int)item.ID).ToArray();
        }

        /// <summary>A63 and A70: setup_to_barter's walk and the goods leaving the partner's chain.</summary>
        private void CheckBarterSetup(CheckContext context)
        {
            Check.Group("Barter setup (setup_to_barter: minor class 0, 0x28 items, the roll, goods out of the chain)");

            DataImport data = context.Data;
            List<int> valuable = ValuableIds(data, 6);
            int worthless = WorthlessId(data);
            int bag = ValuableMinorZeroId(data, 0x80);
            int otherMinorZero = ValuableMinorZeroId(data, 0x00);

            if (context.Level(0) == null || valuable.Count < 6 || worthless < 0 || bag < 0 || otherMinorZero < 0)
            {
                Check.Fail("barter setup", "no level or not enough kinds of objects");
                return;
            }

            // The first item of minor class 0 is held back, whatever its major class - a bag too.
            UWConversationTrade trade = MakeTrade(context, new[] { bag, otherMinorZero, valuable[0] },
                out UWNpc npc, out UWConversationSession session);

            CallTrade(session, "setup_to_barter");
            Check.Seq("setup: the bag (minor class 0) held back, the next minor-0 item laid out",
                SlotIds(trade.NpcItems), new[] { otherMinorZero, valuable[0], -1, -1 });
            Check.Seq("setup: the laid-out goods leave the chain", npc.Contents.Select(item => (int)item.ID).ToArray(),
                new[] { bag });

            CallTrade(session, "do_decline");
            Check.Seq("do_decline: the goods go back to the head of the chain, slot by slot",
                npc.Contents.Select(item => (int)item.ID).ToArray(), new[] { valuable[0], otherMinorZero, bag });

            // The roll only for an item the first two tests would lay out: the worthless one costs no
            // roll; the fifth valuable rolls 7 (taken) and gives the first back to the chain's head.
            trade = MakeTrade(context, new[] { valuable[0], valuable[1], valuable[2], valuable[3], worthless, valuable[4] },
                out npc, out session);

            RecordingRandom script = new RecordingRandom(7);

            Session.Random.Use(script);

            try
            {
                CallTrade(session, "setup_to_barter");
            }
            finally
            {
                Session.Random.Use(null);
            }

            Check.Str("setup: one roll - none for the worthless item", string.Join(" ", script.Ranges), "8");
            Check.Seq("setup: the fifth good replaced slot 0",
                SlotIds(trade.NpcItems), new[] { valuable[4], valuable[1], valuable[2], valuable[3] });
            Check.Seq("setup: the replaced good is back at the head of the chain",
                npc.Contents.Select(item => (int)item.ID).ToArray(), new[] { valuable[0], worthless });

            // 0x28 items looked at: a good in place 40 is laid out, one in place 41 is not.
            List<int> chain = Enumerable.Repeat(worthless, 39).ToList();

            chain.Add(valuable[5]);
            chain.Add(valuable[4]);

            trade = MakeTrade(context, chain, out npc, out session);
            CallTrade(session, "setup_to_barter");
            Check.Seq("setup: the fortieth item is looked at, the forty-first is not",
                SlotIds(trade.NpcItems), new[] { valuable[5], -1, -1, -1 });

            // An accepted demand: the unmarked goods go back, the marked one stays out of the chain.
            trade = MakeTrade(context, new[] { valuable[0], valuable[1] }, out npc, out session);
            CallTrade(session, "setup_to_barter");
            trade.ToggleNpcSelected(1);
            trade.Swap();
            Check.Seq("accepted deal: the unmarked good is back in the chain, the marked one is not",
                npc.Contents.Select(item => (int)item.ID).ToArray(), new[] { valuable[0] });
            Check.Bool("accepted deal: the marked good lies on his side, bought", trade.NpcBought[1] && trade.NpcItems[1] != null, true);
        }

        /// <summary>
        /// As the original, the conversation's START rolls the partner's loot INTO his chain as generate_inventory does
        /// (Converse, conv/CONVERSE.C:329-330), before the script runs: each piece
        /// at the head (Obj_Add, UnderworldExhumed obj/TREASURE.C:202-216, OBJECTS.C:267), the last
        /// rolled first, then what he carried; once. A lookup afterwards rolls nothing.
        /// </summary>
        private void CheckTradeLootRoll(CheckContext context)
        {
            Check.Group("Trade loot roll (generate_inventory: at the head of the chain, once)");

            DataImport data = context.Data;
            UWLevel level = context.Level(0);
            const int Seed = 4121;

            if (level == null || data.GameData.ObjectClassProperties == null || data.GameData.CommonObjectProperties == null)
            {
                Check.Fail("trade loot roll", "no level or no tables");
                return;
            }

            // The first creature kind whose roll from the seed gives at least two pieces.
            int kind = -1;
            List<int> rolled = null;

            for (int id = UWObjectIds.FirstCreature; id < UWObjectIds.FirstCreature + 0x40 && kind < 0; id++)
            {
                if (!data.GameData.ObjectClassProperties.TryGetCritter(id, out UWObjectClassProperties.Critter row))
                    continue;

                Session.Random.Use(new UWSessionRandom(Seed));

                List<UWCritterLoot.Drop> drops = Session.CritterLoot.Generate(row, data.GameData.CommonObjectProperties,
                    level.LevelNumber, data.GameData.ObjectProperties);

                Session.Random.Use(null);

                if (drops.Count >= 2)
                {
                    kind = id;
                    rolled = drops.Select(drop => drop.ObjectId).ToList();
                }
            }

            if (kind < 0)
            {
                Check.Fail("trade loot roll", "no creature kind rolls two pieces");
                return;
            }

            int carriedA = WorthlessId(data);
            int carriedB = ValuableIds(data, 1)[0];
            UWNpc npc = new UWNpc((ushort)kind) { LootSpawned = false, Attitude = UWNpc.AttitudeFriendly };

            npc.Contents.Add(new UWObject((ushort)carriedA) { Quality = 40 });
            npc.Contents.Add(new UWObject((ushort)carriedB) { Quality = 40 });

            // The conversation's start rolls the loot (CONVERSE.C:329-330), before any trade function.
            Session.Random.Use(new UWSessionRandom(Seed));
            UWConversationSession session = TalkOn(level, data, npc, 1);
            Session.Random.Use(null);

            List<int> expected = Enumerable.Reverse(rolled).ToList();

            expected.Add(carriedA);
            expected.Add(carriedB);
            Check.Seq("trade roll: at the conversation's start, the loot at the head of the chain, the last rolled first, then what he carried",
                npc.Contents.Select(item => (int)item.ID).ToArray(), expected.ToArray());
            Check.Bool("trade roll: remembered", npc.LootSpawned, true);

            // The first look into his chain (Resolve walks it) rolls nothing more.
            session.Trade.Handles.Resolve(1);
            Check.Int("trade roll: once - the first trade lookup rolls nothing", npc.Contents.Count, expected.Count);

            UWConversationSession again = TalkOn(level, data, npc, 1);

            Check.Int("trade roll: once - the next conversation rolls nothing", npc.Contents.Count, expected.Count);
        }

        /// <summary>The original's gold coin (ITEM_GOLD_COIN).</summary>
        private const int CheckGoldCoin = 0xA1;

        private static UWObject Coins(int count, int quality = 40)
        {
            return new UWObject((ushort)CheckGoldCoin) { HasQuantity = true, Quantity = (ushort)count, Quality = (ushort)quality };
        }

        /// <summary>A53 and A57: what an accepted offer hands the partner (probablyTradeObjects,
        /// npc_inv_add).</summary>
        private void CheckBarterHandover(CheckContext context)
        {
            Check.Group("Barter handover (probablyTradeObjects: refused goods stay, coins join his pile)");

            DataImport data = context.Data;
            int worthless = WorthlessId(data);
            List<int> valuable = ValuableIds(data, 1);

            if (context.Level(0) == null || worthless < 0 || valuable.Count < 1)
            {
                Check.Fail("barter handover", "no level or not enough kinds of objects");
                return;
            }

            UWConversationTrade trade = MakeTrade(context, new[] { valuable[0] }, out UWNpc npc, out UWConversationSession session);
            UWObject hisCoins = Coins(5, 30);

            npc.Contents.Add(hisCoins);
            trade.PutInPlayerSlot(0, Coins(3, 50));
            trade.PutInPlayerSlot(1, new UWObject((ushort)worthless) { Quality = 40 });
            trade.Swap();

            Check.Int("handover: the paid coins join his pile", hisCoins.Quantity, 8);
            Check.Int("handover: his pile keeps its quality", hisCoins.Quality, 30);
            Check.Int("handover: no new pile in his chain", npc.Contents.Count, 2);
            Check.Bool("handover: the worthless good stays in the player's slot, marked",
                trade.PlayerItems[1] != null && trade.PlayerSelected[1], true);
            Check.Bool("handover: the coins' slot is empty", trade.PlayerItems[0] == null, true);

            // A pile that would pass the stack limit stays a pile of its own, at the chain's head.
            trade = MakeTrade(context, Array.Empty<int>(), out npc, out session);
            hisCoins = Coins(UWObject.MaxStackCount - 2);
            npc.Contents.Add(hisCoins);
            trade.PutInPlayerSlot(0, Coins(3));
            trade.Swap();

            Check.Int("handover: over the limit the coins stay apart", npc.Contents.Count, 2);
            Check.Int("handover: ... at the head of his chain", npc.Contents[0].Quantity, 3);
        }

        /// <summary>A64: the inventory functions (conv_give_inv, give_ptr_npc, npc_inv_create,
        /// npc_barter_find).</summary>
        private void CheckTradeInventoryFunctions(CheckContext context)
        {
            Check.Group("Trade inventory functions (give_to_npc, give_ptr_npc, do_inv_create, find_inv, take_from_npc, take_id_from_npc)");

            DataImport data = context.Data;
            List<int> valuable = ValuableIds(data, 3);
            UWConversations.Conversation conversation = data.GameData.Conversations != null ? data.GameData.Conversations.GetConversation(1) : null;

            if (context.Level(0) == null || valuable.Count < 3 || conversation == null)
            {
                Check.Fail("trade inventory functions", "no level, conversation or objects");
                return;
            }

            UWConversationVM vm = new UWConversationVM(conversation, new FakeScriptHost(_context), null, Session.Rules.Deviations.ConversationPatches);
            const int ArraySize = 300;

            // give_to_npc reads exactly count entries from the ArraySize's first word.
            UWConversationTrade trade = MakeTrade(context, Array.Empty<int>(), out UWNpc npc, out UWConversationSession session);
            UWObject first = new UWObject((ushort)valuable[0]) { Quality = 40 };
            UWObject second = new UWObject((ushort)valuable[1]) { Quality = 40 };

            trade.PutInPlayerSlot(0, first);
            trade.PutInPlayerSlot(1, second);

            vm.WriteMemory(ArraySize, 0);
            vm.WriteMemory(ArraySize + 1, trade.Handles.HandleOf(first));
            Check.Int("give_to_npc: an entry naming nothing stops the gift",
                CallTrade(session, "give_to_npc", new[] { 1, 0 }, new[] { 0, ArraySize }, vm), 0);

            vm.WriteMemory(ArraySize, trade.Handles.HandleOf(second));
            vm.WriteMemory(ArraySize + 1, trade.Handles.HandleOf(second));
            Check.Int("give_to_npc: the same good twice is not two goods",
                CallTrade(session, "give_to_npc", new[] { 2, 0 }, new[] { 0, ArraySize }, vm), 0);

            vm.WriteMemory(ArraySize, trade.Handles.HandleOf(first));
            Check.Int("give_to_npc: the first word names the good - given",
                CallTrade(session, "give_to_npc", new[] { 1, 0 }, new[] { 0, ArraySize }, vm), 1);
            Check.Bool("give_to_npc: ... it is in his chain, the other still in the slot",
                npc.Contents.Contains(first) && trade.PlayerItems[1] == second, true);

            // give_ptr_npc takes from a marked slot only.
            trade.TogglePlayerSelected(1);
            Check.Int("give_ptr_npc: an unmarked slot's good is not given",
                CallTrade(session, "give_ptr_npc", new[] { trade.Handles.HandleOf(second), -1 }, null, vm), 0);
            trade.TogglePlayerSelected(1);
            Check.Int("give_ptr_npc: a marked slot's good is given",
                CallTrade(session, "give_ptr_npc", new[] { trade.Handles.HandleOf(second), -1 }, null, vm), 1);

            // do_inv_create joins a like pile and answers 0; a new pile of CreateObj's one.
            trade = MakeTrade(context, Array.Empty<int>(), out npc, out session);
            UWObject pile = Coins(2);

            npc.Contents.Add(pile);
            Check.Int("do_inv_create: onto his coin pile - answers 0", CallTrade(session, "do_inv_create", new[] { CheckGoldCoin }, null, vm), 0);
            Check.Int("do_inv_create: ... the pile grew by one", pile.Quantity, 3);

            npc.Contents.Clear();
            Check.Bool("do_inv_create: without a pile it answers a handle",
                CallTrade(session, "do_inv_create", new[] { CheckGoldCoin }, null, vm) > 0, true);
            Check.Bool("do_inv_create: ... a pile of one, quality 63",
                npc.Contents.Count == 1 && npc.Contents[0].HasQuantity && npc.Contents[0].Quantity == 1
                && npc.Contents[0].Quality == 63, true);

            // find_inv on the partner looks into a bag.
            trade = MakeTrade(context, Array.Empty<int>(), out npc, out session);
            UWObject bag = new UWObject(0x80) { Quality = 40 };
            UWObject inside = new UWObject((ushort)valuable[2]) { Quality = 40 };

            bag.Contents.Add(inside);
            npc.Contents.Add(bag);
            Check.Int("find_inv: the partner's good inside a bag is found",
                CallTrade(session, "find_inv", new[] { valuable[2], 0 }, null, vm), trade.Handles.HandleOf(inside));

            // take_from_npc and take_id_from_npc: into the hand, else a free slot (1), else down at his feet (2).
            npc = new UWNpc((ushort)UWObjectIds.FirstCreature) { LootSpawned = true };

            for (int at = 0; at < 6; at++)
                npc.Contents.Add(new UWObject((ushort)valuable[0]) { Quality = 40 });

            UWObject[] handed = npc.Contents.ToArray();
            FakeWorld world = new FakeWorld(_context) { Level = context.Level(0) };

            session = TalkIn(world, data, npc, 1);
            trade = session.Trade;

            world.Body.Carried = new UWInventoryModel(() => null, () => null, Session);
            Check.Int("take_from_npc: into the empty hand", CallTrade(session, "take_from_npc", new[] { valuable[0] }, null, vm), 1);
            Check.Bool("take_from_npc: ... it is on the pointer, in no slot",
                world.Body.Carried.CursorItem == handed[0] && trade.PlayerItems[0] == null, true);

            // The hand is full: the original refuses, ours goes on to the slots (deviations.giftsNeedNoFreeHand).
            UWRulesDeviations deviations = Session.Rules.Deviations;
            bool fixBefore = deviations.GiftsNeedNoFreeHand;

            deviations.GiftsNeedNoFreeHand = false;
            Check.Int("take_from_npc: the original gives nothing while the hand is full", CallTrade(session, "take_from_npc", new[] { valuable[0] }, null, vm), 0);
            Check.Int("take_id_from_npc: the same", CallTrade(session, "take_id_from_npc", new[] { trade.Handles.HandleOf(handed[1]) }, null, vm), 0);
            Check.Int("take: ... all five stay with him", npc.Contents.Count, 5);
            deviations.GiftsNeedNoFreeHand = true;
            Check.Int("take_from_npc: ours gives it with a full hand", CallTrade(session, "take_from_npc", new[] { valuable[0] }, null, vm), 1);
            Check.Bool("take_from_npc: ... into a slot, unmarked, the hand keeps what it holds",
                trade.PlayerItems[0] == handed[1] && !trade.PlayerSelected[0] && world.Body.Carried.CursorItem == handed[0], true);
            Check.Int("take_id_from_npc: the same, into the next slot",
                CallTrade(session, "take_id_from_npc", new[] { trade.Handles.HandleOf(handed[2]) }, null, vm), 1);
            Check.Bool("take_id_from_npc: ... it lies there", trade.PlayerItems[1] == handed[2] && npc.Contents.Count == 3, true);

            // Both back to him for the ways without a hand.
            trade.TakeFromPlayerSlot(0);
            trade.TakeFromPlayerSlot(1);
            npc.Contents.Insert(0, handed[2]);
            npc.Contents.Insert(0, handed[1]);
            deviations.GiftsNeedNoFreeHand = fixBefore;

            world.Body.Carried = null;
            Check.Int("take_from_npc: without a hand into a slot", CallTrade(session, "take_from_npc", new[] { valuable[0] }, null, vm), 1);
            Check.Int("take_id_from_npc: into the next slot",
                CallTrade(session, "take_id_from_npc", new[] { trade.Handles.HandleOf(handed[2]) }, null, vm), 1);
            Check.Bool("take: ... in the slots, unmarked", trade.PlayerItems[0] == handed[1] && trade.PlayerItems[1] == handed[2]
                && !trade.PlayerSelected[0] && !trade.PlayerSelected[1], true);

            trade.PutInPlayerSlot(2, first);
            trade.PutInPlayerSlot(3, second);
            world.Log.Clear();
            Check.Int("take_from_npc: with every slot full it goes down", CallTrade(session, "take_from_npc", new[] { valuable[0] }, null, vm), 2);
            Check.Int("take_id_from_npc: with every slot full it goes down",
                CallTrade(session, "take_id_from_npc", new[] { trade.Handles.HandleOf(handed[4]) }, null, vm), 2);
            Check.Str("take: ... both at the partner's feet", string.Join(", ", world.Log),
                string.Format("drop {0} at {1}, drop {0} at {1}", valuable[0], npc.ID));
            Check.Bool("take: only what was not taken is left in his chain", npc.Contents.Count == 1 && npc.Contents[0] == handed[5], true);
        }

        /// <summary>The level's critters in the active mobile list, in its order.</summary>
        private static List<UWNpc> ActiveCritters(UWLevel level)
        {
            List<UWNpc> critters = new List<UWNpc>();

            foreach (int index in level.ActiveMobiles)
                if (index > 0 && index < level.Masterlist.Count && level.Masterlist[index] is UWNpc npc
                    && UWObjectIds.IsCreature(npc.ID))
                    critters.Add(npc);

            return critters;
        }

        /// <summary>A58 and A59: set_attitude and set_race_attitude (BABLHACK.C, gronk_whoami).</summary>
        private void CheckConversationAttitudes(CheckContext context)
        {
            Check.Group("Conversation attitudes (set_attitude: the first active match; set_race_attitude: race, loner, box)");

            DataImport data = context.Data;
            UWLevel level = context.Level(0);

            if (level == null || level.ActiveMobiles == null)
            {
                Check.Fail("conversation attitudes", "no level");
                return;
            }

            List<UWNpc> critters = ActiveCritters(level);
            Dictionary<UWNpc, int> saved = critters.ToDictionary(npc => npc, npc => npc.Attitude);

            try
            {
                // set_attitude reaches the first critter of the list with the whoami, no other.
                List<UWNpc> nobodies = critters.Where(npc => npc.WhoAmI == 0).ToList();

                foreach (UWNpc nobody in nobodies)
                    nobody.Attitude = 2;

                MakeTrade(context, Array.Empty<int>(), out UWNpc talker, out UWConversationSession session);
                CallTrade(session, "set_attitude", new[] { 0, 1 });

                Check.Int("set_attitude: one critter of whoami 0 changed",
                    nobodies.Count(npc => npc.Attitude == 1), nobodies.Count > 0 ? 1 : 0);
                Check.Bool("set_attitude: ... the first in the active list",
                    nobodies.Count == 0 || nobodies[0].Attitude == 1, true);

                // set_race_attitude: a talker with kin of its own kind on the level.
                UWNpc kinTalker = critters.FirstOrDefault(npc => critters.Count(other => other.ID == npc.ID) >= 3);

                if (kinTalker == null)
                {
                    Check.Fail("set_race_attitude", "no kind with three critters on level 1");
                    return;
                }

                List<UWNpc> kin = critters.Where(npc => npc.ID == kinTalker.ID).ToList();
                data.GameData.ObjectClassProperties.TryGetCritter(kinTalker.ID, out UWObjectClassProperties.Critter stats);
                UWConversationSession kinSession = TalkOn(level, data, kinTalker, 1);

                foreach (UWNpc relative in kin)
                    relative.Attitude = 2;

                CallTrade(kinSession, "set_race_attitude", new[] { stats.GeneralType + 1, 0, 64 });
                Check.Bool("set_race_attitude: another race - nobody changes",
                    kin.All(npc => npc.Attitude == 2), true);

                CallTrade(kinSession, "set_race_attitude", new[] { (int)stats.GeneralType, 0, 0 });
                Check.Bool("set_race_attitude: range 0 - the talker's tile alone",
                    kin.All(npc =>
                    {
                        bool onTile = npc.RecordTileX == kinTalker.RecordTileX && npc.RecordTileY == kinTalker.RecordTileY
                            && !npc.AttitudeLocked;

                        return npc.Attitude == (onTile ? 0 : 2);
                    }), true);

                foreach (UWNpc relative in kin)
                    relative.Attitude = 2;

                CallTrade(kinSession, "set_race_attitude", new[] { (int)stats.GeneralType, 1, 64 });
                Check.Bool("set_race_attitude: range 64 - all of the kind but the loners",
                    kin.All(npc => npc.Attitude == (npc.AttitudeLocked ? 2 : 1)), true);
            }
            finally
            {
                foreach (KeyValuePair<UWNpc, int> entry in saved)
                    entry.Key.Attitude = entry.Value;
            }
        }

        /// <summary>A66: a refused demand sets the object's goal and leaves the script's
        /// npc_attitude alone (do_demand, change_critter_goal).</summary>
        private void CheckRefusedDemand(CheckContext context)
        {
            Check.Group("Refused demand (do_demand: goods back, the object attacks, npc_attitude untouched)");

            List<int> valuable = ValuableIds(context.Data, 2);
            UWConversationTrade trade = MakeTrade(context, valuable, out UWNpc npc, out UWConversationSession session);

            if (trade == null || valuable.Count < 2)
            {
                Check.Fail("refused demand", "no trade or objects");
                return;
            }

            // In full health and more, so his score beats the absent player's.
            npc.HitPoints = 200;
            npc.Goal = 4;
            npc.BackupGoal = 0;
            CallTrade(session, "setup_to_barter");
            trade.ToggleNpcSelected(0);
            trade.ToggleNpcSelected(1);

            // No player here: his score of 1 never beats the partner's.
            Check.Int("demand: refused", CallTrade(session, "do_demand", new[] { 0, 0 }), 0);
            Check.Bool("demand: his goods are back in his chain", npc.Contents.Count == 2 && trade.NpcItems.All(item => item == null), true);
            Check.Str("demand: the object attacks the player, the guard goal saved",
                npc.Goal + "/" + npc.GTarg + "/" + npc.BackupGoal, "5/1/4");

            session.Abort();
            Check.Int("demand: npc_attitude untouched - the write-back keeps him friendly", npc.Attitude, UWNpc.AttitudeFriendly);
        }

        /// <summary>A69: UW1 binds neither give_all_stuff nor do_input_wait (Converse's bab_fun list).</summary>
        private static void CheckUw1Builtins()
        {
            Check.Group("UW1 built-ins (Converse binds no give_all_stuff, no do_input_wait)");

            UWConversationFunctionTable.Entry entry;

            Check.Bool("built-ins: no give_all_stuff", UWGameProfiles.Uw1.ConversationFunctions.TryGet("give_all_stuff", out entry), false);
            Check.Bool("built-ins: no do_input_wait", UWGameProfiles.Uw1.ConversationFunctions.TryGet("do_input_wait", out entry), false);
            Check.Bool("built-ins: setup_to_barter is bound", UWGameProfiles.Uw1.ConversationFunctions.TryGet("setup_to_barter", out entry), true);
        }

        /// <summary>A67: the partner's name under the portrait (get_name).</summary>
        private void CheckPartnerName(CheckContext context)
        {
            Check.Group("Partner name (get_name: an empty personal name shows nothing)");

            UWNpc nameless = new UWNpc((ushort)UWObjectIds.FirstCreature) { WhoAmI = 115, Attitude = UWNpc.AttitudeFriendly };
            UWNpc generic = new UWNpc((ushort)UWObjectIds.FirstCreature) { WhoAmI = 0, Attitude = UWNpc.AttitudeFriendly };

            Check.Str("name: whoami 115, empty in block 7 - no name",
                new UWConversationSession(context.Data, nameless, 115, Session).PartnerName, string.Empty);
            Check.Bool("name: whoami 0 - the object's name",
                !string.IsNullOrEmpty(new UWConversationSession(context.Data, generic,
                    256 + (UWObjectIds.FirstCreature - UWObjectClassProperties.CritterFirstId), Session).PartnerName),
                true);
        }

        /// <summary>A60: the write-back's goal goes through critter_set_goal (update_converse_data).</summary>
        private void CheckGoalWriteBack(CheckContext context)
        {
            Check.Group("Goal write-back (change_critter_goal: a guard's goal saved)");

            UWNpc npc = new UWNpc((ushort)UWObjectIds.FirstCreature) { Attitude = UWNpc.AttitudeFriendly, Goal = 4, GTarg = 1 };
            UWConversationSession session = TalkOn(context.Level(0), context.Data, npc, 1);

            session.Abort();

            Check.Str("write-back: a guard keeps goal 4 and saves it as its backup",
                npc.Goal + "/" + npc.GTarg + "/" + npc.BackupGoal, "4/1/4");
        }

        /// <summary>A55 and A65: who spoke last decides the closing pause; do_judgement is the
        /// player's line (Converse, play_say, npc_say).</summary>
        private void CheckClosingPause(CheckContext context)
        {
            Check.Group("Closing pause (convo_say_flag: the player's line last, the partner not hostile)");

            UWConversationTrade trade = MakeTrade(context, Array.Empty<int>(), out UWNpc npc, out UWConversationSession session);

            if (trade == null)
            {
                Check.Fail("closing pause", "no trade");
                return;
            }

            CallTrade(session, "do_judgement");
            Check.Bool("do_judgement: the appraisal is the player's line",
                session.Lines.Count > 0 && session.Lines[session.Lines.Count - 1].IsPlayer, true);
            session.Abort();
            Check.Bool("closing: the player spoke last - the timed pause", session.EndsWithTimedPause, true);

            MakeTrade(context, Array.Empty<int>(), out npc, out session);
            CallTrade(session, "do_judgement");
            session.Say("Farewell.");
            session.Abort();
            Check.Bool("closing: the partner spoke last - wait for a key", session.EndsWithTimedPause, false);

            MakeTrade(context, Array.Empty<int>(), out npc, out session);
            CallTrade(session, "do_judgement");
            session.Print("He turns away.");
            session.Abort();
            Check.Bool("closing: narration leaves the player's line the last one", session.EndsWithTimedPause, true);
        }

        /// <summary>A54: the name identify_inv hands a conversation (conv_inv_name).</summary>
        private static void CheckIdentifyName(CheckContext context)
        {
            Check.Group("identify_inv name (conv_inv_name: no condition word, the article on request)");

            DataImport data = context.Data;
            UWObject sword = new UWObject(0x05) { Quality = 10 };

            Check.Str("identify: Shak's 'this @SS5' - no article, no condition word",
                data.Session.ItemDescriptions.IdentifyName(sword, false, 0), "longsword");
            Check.Str("identify: with the article asked for",
                data.Session.ItemDescriptions.IdentifyName(sword, true, 0), "a longsword");
            Check.Str("identify: a pile - its count and the plural (an 's' where the name has none)",
                data.Session.ItemDescriptions.IdentifyName(Coins(3), true, 0), "3 gold coins");
        }

        /// <summary>A62: a drop on one of the player's trade slots (ovr097_CDB, CombineToSlot_ovr097_D30).</summary>
        private void CheckTradeSlotDrop(CheckContext context)
        {
            Check.Group("Trade slot drop (CombineToSlot: piles keep their quality, a bag takes nothing)");

            UWConversationTrade trade = MakeTrade(context, Array.Empty<int>(), out UWNpc npc, out UWConversationSession session);

            if (trade == null)
            {
                Check.Fail("trade slot drop", "no trade");
                return;
            }

            UWObject pile = Coins(4, 20);

            Check.Bool("drop: an empty slot takes it", trade.DropOnPlayerSlot(0, pile) == null && trade.PlayerItems[0] == pile, true);
            Check.Bool("drop: ... and marks it", trade.PlayerSelected[0], true);

            trade.TogglePlayerSelected(0);
            Check.Bool("drop: a like pile joins", trade.DropOnPlayerSlot(0, Coins(6, 60)) == null, true);
            Check.Int("drop: ... the counts add up", pile.Quantity, 10);
            Check.Int("drop: ... the slot's pile keeps its quality", pile.Quality, 20);
            Check.Bool("drop: ... and the slot is marked again", trade.PlayerSelected[0], true);

            UWObject other = new UWObject((ushort)(CheckGoldCoin - 1)) { HasQuantity = true, Quantity = 2, Quality = 40 };

            Check.Bool("drop: another item swaps", trade.DropOnPlayerSlot(0, other) == pile && trade.PlayerItems[0] == other, true);

            UWObject bag = new UWObject(0x80) { Quality = 40 };
            UWObject held = Coins(1);

            trade.DropOnPlayerSlot(1, bag);
            trade.TogglePlayerSelected(1);
            Check.Bool("drop: a bag in the slot refuses - the held thing comes back", trade.DropOnPlayerSlot(1, held) == held, true);
            Check.Bool("drop: ... the bag stays, marked", trade.PlayerItems[1] == bag && trade.PlayerSelected[1], true);
        }
    }
}
