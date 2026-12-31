#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Trading in conversation: the two barter areas between the portraits and the
    /// conversation functions that work on them.
    ///
    /// HOW IT WORKS IN THE ORIGINAL: the player puts goods from his inventory into his four slots
    /// and marks what he offers; the conversation partner puts his goods into his four
    /// slots (setup_to_barter), the player marks what he wants of them. The conversation file
    /// then calls do_offer (the partner evaluates the offer), do_demand (the player demands
    /// the goods) or do_judgement (the player appraises the deal). If the partner accepts,
    /// the marked goods change sides.
    ///
    /// THE NUMBERS come from the reference (conversationtrade.cs and the functions next to it),
    /// which has them from the disassembly: per creature type three nibbles of the creature table -
    /// threshold, patience, appraisal skill -, each shifted by a random share.
    ///
    /// THIS CLASS holds the slots, the partner's rolls and the deal. Its parts: UWConversationHandles (the numbers a
    /// conversation knows things by), UWConversationAppraisal (what a thing is worth, what the partner likes),
    /// UWConversationPartnerGoods (his possessions outside the slots), UWConversationInventoryFunctions (the conversation
    /// functions on what the two carry) and UWConversationObjectFunctions (those on things and creatures of the level).
    ///
    /// ENGINE-FREE: the world, the player's numbers (UWConversationPlayer) and the inventory are the conversation's. UWItemDrag and
    /// UWConversationView work on the slot arrays.
    /// </summary>
    public sealed class UWConversationTrade
    {
        public const int SlotCount = 4;

        /// <summary>The second game's slots a side (uw2 conv/BARTER.C).</summary>
        public const int SlotCountUw2 = 6;

        /// <summary>This trade's slots a side.</summary>
        public int Slots { get; }

        /// <summary>The game's barter, where the two part (IUWConversationVariant).</summary>
        private readonly IUWConversationVariant _barter;

        /// <summary>How the game's conversations differ (UWConversationFacts).</summary>
        internal UWConversationFacts Facts { get; }

        /// <summary>babl_hack 9: added to the partner's side in do_judgement.</summary>
        private int _fudge;

        /// <summary>setup_to_barter's roll once the slots are full: rand() &amp; 7, one of eight.</summary>
        public const int BarterOverflowRoll = 8;

        /// <summary>... and an item is passed over below five - five in eight.</summary>
        public const int BarterOverflowSkipBelow = 5;

        /// <summary>Trade lines in string block 7: " that I am getting ", then the five
        /// degrees of certainty and the nine verdicts.</summary>
        private const int JudgementBlock = 7;

        private const int JudgementJoinString = 3;

        private const int JudgementCertaintyFirst = 4;

        private const int JudgementVerdictFirst = 9;

        public readonly UWObject?[] PlayerItems;

        public readonly bool[] PlayerSelected;

        public readonly UWObject?[] NpcItems;

        public readonly bool[] NpcSelected;

        /// <summary>
        /// BOUGHT GOODS STAY ON THE PARTNER'S SIDE: in the original the goods
        /// of an accepted deal remain in the trade area, and the player drags them away. An
        /// accepted offer or demand calls do_decline(1): only the unmarked goods go back, the marked
        /// ones stay in their slots, out of the partner's possession, and flag_4872 lets the player
        /// take them (ovr095_683).
        /// </summary>
        public readonly bool[] NpcBought;

        /// <summary>flag_4872: the goods on the partner's side may be taken. Every do_offer clears
        /// it first; an accepted offer or demand sets it.</summary>
        public bool NpcGoodsBought { get; private set; }

        /// <summary>Counts up on every change - the display then redraws.</summary>
        public int Version { get; private set; }

        /// <summary>An accepted offer, not yet carried out (see Swap).</summary>
        public bool PendingSwap { get; private set; }

        /// <summary>The pending swap comes from a demand: only the partner's goods move (see
        /// DoDemand).</summary>
        private bool _playerKeepsHisGoods;

        // ------------------------------------------------- The parts

        /// <summary>The numbers the conversation knows things by.</summary>
        public UWConversationHandles Handles { get; }

        /// <summary>What a thing is worth, and what the partner likes.</summary>
        public UWConversationAppraisal Appraisal { get; }

        /// <summary>The partner's possessions outside the slots.</summary>
        public UWConversationPartnerGoods PartnerGoods { get; }

        /// <summary>The conversation functions on what the two carry.</summary>
        public UWConversationInventoryFunctions InventoryFunctions { get; }

        /// <summary>The conversation functions on things and creatures of the level.</summary>
        public UWConversationObjectFunctions ObjectFunctions { get; }

        // ------------------------------------------------- What the trade and its parts work on

        internal DataImport? Data { get; }

        /// <summary>The partner, or null without a creature.</summary>
        internal UWNpc? Npc { get; }

        /// <summary>The player's numbers.</summary>
        internal UWConversationPlayer Player { get; }

        /// <summary>The game the barter runs in: its rule set (trade.*) and random source.</summary>
        internal UWGameSession Game { get; }

        /// <summary>Gives a text of its own a string number the conversation can say.</summary>
        internal Func<string, int> RegisterString { get; }

        /// <summary>The machine of the call being carried out (UWConversationFunctionTable.RegisterTrade).</summary>
        internal UWConversationVM? Vm { get; set; }

        /// <summary>The world the conversation takes place in, or null without one.</summary>
        internal IUWWorld? World { get; }

        /// <summary>The player's inventory, or null without one.</summary>
        internal UWInventoryModel? Inventory => World != null ? World.Player.Inventory : null;

        /// <summary>The level the conversation takes place on, or null without a world.</summary>
        internal UWLevel? Level => World != null ? World.Level : null;

        private readonly UWObjectClassProperties.Critter _stats;

        /// <summary>The partner's creature row, valid with HasStats.</summary>
        internal UWObjectClassProperties.Critter Stats => _stats;

        internal bool HasStats { get; }

        private readonly Action<int> _say;

        private readonly Action<string> _playerSay;

        private readonly UWOriginalRandom _random;

        private int _threshold;

        private int _patience;

        /// <summary>The partner's appraisal error in percent.</summary>
        private readonly int _accuracy;

        internal int Accuracy => _accuracy;

        private int _previousEvaluation;

        public UWConversationTrade(DataImport? data, UWNpc? npc, UWConversationPlayer player, IUWWorld? world,
            Action<int> say, Action<string> playerSay, Func<string, int> registerString, UWGameSession game)
        {
            Data = data;
            Npc = npc;
            Player = player;
            World = world;
            Game = game;
            _barter = game.Game.Conversation;
            Facts = game.Game.Facts.Conversation;
            Slots = Facts.BarterSlots;
            PlayerItems = new UWObject[Slots];
            PlayerSelected = new bool[Slots];
            NpcItems = new UWObject[Slots];
            NpcSelected = new bool[Slots];
            NpcBought = new bool[Slots];
            _say = say;
            _playerSay = playerSay;
            RegisterString = registerString;
            Handles = new UWConversationHandles(this);
            Appraisal = new UWConversationAppraisal(this);
            PartnerGoods = new UWConversationPartnerGoods(this);
            InventoryFunctions = new UWConversationInventoryFunctions(this);
            ObjectFunctions = new UWConversationObjectFunctions(this);

            // The barter setup (SetupToBarter_ovr095_0): the generator is seeded
            // with the partner's OBJECT NUMBER, so each creature - not each kind - always trades
            // the same way; then threshold, patience and appraisal are rolled from its row and the
            // player's Charm moves the first two. The original's generator is used (UWOriginalRandom):
            // System.Random gives other numbers from the same seed, so the partner's threshold would
            // differ from the original's (the Gray Goblin takes 8 coins at Charm 0 in ours and not
            // below 9 in the original with the wrong generator).
            _random = new UWOriginalRandom(npc != null ? game.CarriedSlots.NumberOf(npc) : 0);

            if (npc != null && data != null
                && data.GameData.ObjectClassProperties.TryGetCritter(npc.ID, out _stats))
                HasStats = true;

            int charm = Player.GetSkill(UWSkill.Charm);

            // The barter's numbers are the rule set's (trade.*); the consts below are their defaults.
            UWRulesTrade rules = Game.Rules.Trade;

            _threshold = RandomOffset((HasStats ? _stats.TradeThreshold : 0) * rules.Threshold.PerPoint,
                rules.Threshold.NoiseLow, rules.Threshold.NoiseHigh) - rules.Threshold.CharmFactor * charm;
            _patience = RandomOffset(HasStats ? _stats.TradePatience : 0, rules.Patience.NoiseLow, rules.Patience.NoiseHigh)
                + charm / rules.Patience.CharmDivisor;
            _accuracy = RandomOffset((rules.Appraisal.Base - (HasStats ? _stats.TradeAppraisal : 0)) * rules.Appraisal.PerPoint,
                rules.Appraisal.NoiseLow, rules.Appraisal.NoiseHigh);
        }

        /// <summary>A part moved a good of the slots: the display redraws.</summary>
        internal void NotifyChanged()
        {
            Version++;
        }

        /// <summary>The partner's rolls at the barter's start (SetupToBarter_ovr095_0): the
        /// threshold is his row's value times six, moved by -25 to +25 percent, less twice the
        /// player's Charm.</summary>
        internal const int ThresholdPerPoint = 6;

        internal const int ThresholdNoiseLow = -25;

        internal const int ThresholdNoiseHigh = 25;

        internal const int ThresholdCharmFactor = 2;

        /// <summary>... the patience his row's value moved by -20 to +100 percent, plus Charm / 2 ...</summary>
        internal const int PatienceNoiseLow = -20;

        internal const int PatienceNoiseHigh = 100;

        internal const int PatienceCharmDivisor = 2;

        /// <summary>... and the appraisal's error (15 - his row's value) times six percent, moved by
        /// -25 to +50 percent.</summary>
        internal const int AppraisalBase = 15;

        internal const int AppraisalPerPoint = 6;

        internal const int AppraisalNoiseLow = -25;

        internal const int AppraisalNoiseHigh = 50;

        /// <summary>Reference Rng.RandomOffset: the base value shifted by a percentage from the
        /// range.</summary>
        private int RandomOffset(int baseValue, int lower, int upper)
        {
            return _random.Noise(baseValue, lower, upper);
        }

        // ------------------------------------------------- Conversation functions

        /// <summary>
        /// The trade's conversation functions (UWConversationFunctionTable), its parts' among them.
        /// </summary>
        internal static void RegisterFunctions(UWConversationFunctionTable table)
        {
            table.RegisterTrade("setup_to_barter", (trade, call) =>
            {
                trade.SetupToBarter();
                return 0;
            });

            table.RegisterTrade("find_barter", (trade, call) => trade.FindBarter(call.Argument(0)));

            table.RegisterTrade("find_barter_total", (trade, call) => trade.FindBarterTotal(call.Arguments, call.Addresses));

            table.RegisterTrade("do_offer", (trade, call) => trade.DoOffer(LastArguments(call.Arguments, OfferArgumentCount)));

            table.RegisterTrade("do_demand", (trade, call) => trade.Facts.DemandsNothingRefused && !AnySelected(trade.NpcItems, trade.NpcSelected)
                ? trade.DemandNothing(call.Argument(0))
                : trade.DoDemand(LastArguments(call.Arguments, DemandArgumentCount)));

            table.RegisterTrade("do_judgement", (trade, call) =>
            {
                trade.DoJudgement();
                return 0;
            });

            table.RegisterTrade("do_decline", (trade, call) =>
            {
                trade.ReturnNpcGoods(false);
                return 0;
            });

            UWConversationAppraisal.RegisterFunctions(table);
            UWConversationPartnerGoods.RegisterFunctions(table);
            UWConversationInventoryFunctions.RegisterFunctions(table);
            UWConversationObjectFunctions.RegisterFunctions(table);
        }

        /// <summary>What the second game binds on top (conv/BABLHACK.C).</summary>
        internal static void RegisterFunctionsUw2(UWConversationFunctionTable table)
        {
            table.RegisterTrade("give_all_stuff", (trade, call) => trade.GiveAllStuff());

            UWConversationObjectFunctions.RegisterFunctionsUw2(table);
        }

        /// <summary>The strings do_offer reads, and do_demand.</summary>
        private const int OfferArgumentCount = 5;

        private const int DemandArgumentCount = 2;

        /// <summary>
        /// THE LAST count ARGUMENTS: do_offer_ovr095_110F reads its five strings at bx-0Ah to
        /// bx-2, do_demand_ovr095_12BA its two at bx-4 and bx-2 - counted down from the argument
        /// count, so the words pushed last (the imported call hands over the stack at the count,
        /// see UWConversationVM.SetCallResult). Most conversations push exactly that many; the
        /// generic Gray Goblin's pushes two arrays before the five strings, so counting from the
        /// first argument would read the arrays as the first strings and an accepted offer would
        /// say a stale word instead of "Yeah, we trade this."
        /// </summary>
        private static IReadOnlyList<int>? LastArguments(IReadOnlyList<int>? arguments, int count)
        {
            if (arguments == null || arguments.Count <= count)
                return arguments;

            List<int> last = new List<int>(count);

            for (int at = arguments.Count - count; at < arguments.Count; at++)
                last.Add(arguments[at]);

            return last;
        }

        /// <summary>babl_hack 8: greed scaled; its value.</summary>
        public int ScaleGreed(int factor)
        {
            _threshold *= factor;

            return _threshold;
        }

        /// <summary>babl_hack 9.</summary>
        public int SetFudge(int fudge)
        {
            _fudge = (sbyte)fudge;

            return _fudge;
        }

        // ------------------------------------------------- Laying out and finding

        /// <summary>setup_to_barter looks at this many items of the partner's chain at most (BARTER.C,
        /// count++ &lt; 0x28).</summary>
        internal const int BarterLookLimit = 0x28;

        /// <summary>
        /// setup_to_barter (UnderworldExhumed BARTER.C): the partner lays out
        /// his goods, and what lies in his slots LEAVES HIS POSSESSIONS (Obj_Rem) - ReturnNpcGoods is
        /// the way back, end_barter drops what is left at his feet (EndConversation).
        ///
        /// THE WALK follows his chain from its head and looks at 0x28 items at most. Passed over are:
        /// the first item of minor class 0 (bits 4-5 of the id clear - the weapons 0x00-0x0F, but also
        /// the bags 0x80-0x8F and the 0xC0 group); anything COMOBJ.DAT values at 0; and, once all four
        /// slots have been filled, five in eight of the rest - rand() &amp; 7 below 5, rolled only for
        /// an item the first two tests would lay out (the || stops before the roll). An item of minor
        /// class 0 that is passed over for any of the three reasons counts as the held-back one. A
        /// slot filled again gives its old item back to the head of the chain (Obj_Add); the walk
        /// stops when it meets the first item it gave back - which it cannot, since the head lies
        /// behind it, so in effect it ends at the chain's end or after 0x28 items.
        ///
        /// The slots are not emptied first and a slot's mark is not cleared: a second call finds
        /// them as the last one left them (only reachable in a second trade round, which no shipped
        /// conversation has - after a trade the conversation ends).
        /// </summary>
        private void SetupToBarter()
        {
            List<UWObject>? inventory = PartnerGoods.GetChain();

            if (inventory == null)
                return;

            UWRulesTrade.LayoutRules rules = Game.Rules.Trade.Layout;
            bool skippedMinorZero = false;
            bool allFilled = false;
            int slot = 0;
            int count = 0;
            UWObject? firstGivenBack = null;
            UWObject? item = inventory.Count > 0 ? inventory[0] : null;

            while (item != null && item != firstGivenBack && count++ < rules.LookLimit)
            {
                int at = inventory.IndexOf(item);
                UWObject? next = at >= 0 && at + 1 < inventory.Count ? inventory[at + 1] : null;
                bool minorZero = UWObjectIds.Minor(item.ID) == 0;

                // The session's generator: barter_init has reseeded the original's rand from the
                // clock before this.
                if ((minorZero && !skippedMinorZero) || Appraisal.GetBaseValue(item.ID) == 0
                    || (allFilled && Game.Random.Next(rules.OverflowRoll) < rules.OverflowSkipBelow))
                {
                    if (minorZero)
                        skippedMinorZero = true;

                    item = next;
                    continue;
                }

                inventory.Remove(item);
                item.Link = 0;

                UWObject? there = NpcItems[slot];

                if (there != null)
                {
                    if (firstGivenBack == null)
                        firstGivenBack = there;

                    inventory.Insert(0, there);
                }

                NpcItems[slot] = item;
                NpcBought[slot] = false;
                slot++;

                if (slot >= Slots)
                {
                    slot = 0;
                    allFilled = true;
                }

                item = next;
            }

            Version++;
        }

        /// <summary>find_barter: the player's first marked slot with this item (or
        /// this class from 1000). Returns the slot's handle, otherwise 0.</summary>
        private int FindBarter(int wanted)
        {
            for (int slot = 0; slot < Slots; slot++)
            {
                UWObject? item = PlayerItems[slot];

                if (item == null || !PlayerSelected[slot])
                    continue;

                if (UWConversationHandles.Matches(item, wanted))
                    return Handles.HandleOf(PlayerItems[slot]);
            }

            return 0;
        }

        /// <summary>
        /// find_barter_total(item, &amp;count, array, &amp;quantity): all of the player's marked slots
        /// with this item, their handles into the array, the quantity summed up. Returns 1
        /// if there is anything at all.
        /// </summary>
        private int FindBarterTotal(IReadOnlyList<int> arguments, IReadOnlyList<int> addresses)
        {
            if (Vm == null || addresses == null || addresses.Count < 4)
                return 0;

            int wanted = UWConversationVM.Argument(arguments, 0);
            int countAddress = addresses[1];
            int arrayAddress = addresses[2];
            int quantityAddress = addresses[3];

            int matches = 0;
            int quantity = 0;

            for (int slot = 0; slot < Slots; slot++)
            {
                UWObject? item = PlayerItems[slot];

                if (item == null || !PlayerSelected[slot] || wanted >= UWConversationHandles.ClassBase || item.ID != wanted)
                    continue;

                Vm.WriteMemory(arrayAddress + matches, Handles.HandleOf(item));
                quantity += item.PieceCount;
                matches++;
            }

            Vm.WriteMemory(countAddress, matches);
            Vm.WriteMemory(quantityAddress, quantity);

            return quantity == 0 ? 0 : 1;
        }

        private static bool AnySelected(UWObject?[] items, bool[] selected)
        {
            for (int slot = 0; slot < items.Length; slot++)
            {
                if (items[slot] != null && selected[slot])
                    return true;
            }

            return false;
        }

        // ------------------------------------------------- The offer

        /// <summary>
        /// do_offer(gladly, tooLittle, takenForAFool, outOfPatience, noSense): the partner
        /// weighs what the player has marked against what he has marked himself.
        /// If the evaluation is above his threshold, he accepts. Otherwise a bad
        /// offer costs patience, an insulting one twice as much; once it is used up, he stops talking.
        /// </summary>
        private int DoOffer(IReadOnlyList<int>? arguments)
        {
            NpcGoodsBought = false;

            int yes = UWConversationVM.Argument(arguments, 0);
            int tooLittle = UWConversationVM.Argument(arguments, 1);
            int insulting = UWConversationVM.Argument(arguments, 2);
            int tired = UWConversationVM.Argument(arguments, 3);
            int noSense = UWConversationVM.Argument(arguments, 4);

            if (_patience < 0)
            {
                _say(tired);
                return 0;
            }

            if (!AnySelected(PlayerItems, PlayerSelected) || !AnySelected(NpcItems, NpcSelected))
            {
                _say(noSense);
                return 0;
            }

            // The likes count only for what the partner receives (do_offer_ovr095_110F).
            int playerValue = Appraisal.GetSideValue(PlayerItems, PlayerSelected, true, _accuracy);
            int npcValue = Appraisal.GetSideValue(NpcItems, NpcSelected, false, _accuracy);

            int evaluation = npcValue <= 0 ? 100 : ((playerValue - npcValue) * 100) / npcValue;

            if (evaluation >= _threshold)
            {
                _say(yes);
                PendingSwap = true;
                return 1;
            }

            // 0 nothing said, 1 too little, 2 insulting - as do_offer_ovr095_110F decides: the FIRST
            // offer at half the threshold or more gets no answer and costs no patience; a worse offer
            // than the last insults; a better one is too little while it closes less than two thirds of
            // the remaining gap.
            int verdict;

            if (_previousEvaluation == 0 && evaluation * 2 < _threshold)
                verdict = 1;
            else if (_previousEvaluation == 0 && !Facts.FirstOfferAnswered)
                verdict = 0;
            else if (evaluation < _previousEvaluation)
                verdict = 2;
            else
                verdict = ((_threshold - _previousEvaluation) * 3) / 2 > _threshold - evaluation ? 1 : 0;

            switch (verdict)
            {
                case 2:
                    _say(insulting);
                    _patience -= Game.Rules.Trade.Patience.InsultCost;
                    break;

                case 1:
                    _say(tooLittle);
                    _patience -= Game.Rules.Trade.Patience.TooLittleCost;
                    break;
            }

            _previousEvaluation = evaluation;

            return 0;
        }

        /// <summary>What a bad offer costs of the partner's patience (do_offer_ovr095_110F): two
        /// for an insulting one, one for a better one that is still too little.</summary>
        internal const int InsultPatienceCost = 2;

        internal const int TooLittlePatienceCost = 1;

        // ------------------------------------------------- The demand

        /// <summary>The scores of a demand (do_demand_ovr095_12BA): the player's Charm / 6 and one
        /// with the weapon drawn, the partner's goods' value / 10.</summary>
        internal const int DemandCharmDivisor = 6;

        internal const int DemandWeaponBonus = 1;

        internal const int DemandGoodsDivisor = 10;

        /// <summary>change_critter_goal(talking_to, GOAL_ATTACK, 1) of a refused demand: attack the
        /// player.</summary>
        private const int DemandRefusedGoal = UWNpc.GoalAttack;

        private const int DemandRefusedTarget = 1;

        /// <summary>
        /// do_demand(ifYouInsist, no): the player demands the marked goods.
        ///
        /// From do_demand_ovr095_12BA. The player's score is his health
        /// (2 at full, 0 near death: 2 - (max - current) * 2 / max), his level, Charm / 6 and one
        /// more with the weapon drawn (PLAYER.DAT 0x5F bit 1, which DrawWeapon sets and
        /// PutAwayWeapon clears). The partner's is its health the same way, the value of the
        /// marked goods / 10, the conversation level of its creature row (row byte 0x0D, low
        /// nibble - the same value a conversation reads as npc_level) and a mood: -1 for an ally,
        /// otherwise +1 below attitude 2. The player wins when his score is HIGHER - and an ally
        /// gives in whatever the scores say.
        ///
        /// GIVING IN: the line, the partner one step less friendly in npc_attitude (down to 0),
        /// and only the partner's marked goods change sides - the player's own marked goods stay
        /// his, since the original moves them only in do_offer (ovr095_F07). REFUSING: the line,
        /// all his goods back to him, and his object's goal set to attack the player (see the
        /// refusal below).
        /// </summary>
        private int DoDemand(IReadOnlyList<int>? arguments)
        {
            int giveIn = UWConversationVM.Argument(arguments, 0);
            int refuse = UWConversationVM.Argument(arguments, 1);

            int attitude = Vm != null ? Vm.GetImportedGlobal("npc_attitude") : (Npc != null ? Npc.Attitude : 0);

            UWRulesTrade.DemandRules rules = Game.Rules.Trade.Demand;
            int playerScore = 1;

            if (Player.IsThere)
            {
                int max = Player.MaxHitPoints;

                if (max > 0)
                    playerScore = 2 - (((max - Player.HitPoints) << 1) / max);

                playerScore += Player.Level + (Player.GetSkill(UWSkill.Charm) / rules.CharmDivisor)
                    + (Game.PlayerState.IsWeaponDrawn ? rules.WeaponBonus : 0);
            }

            int npcScore = 1;

            if (HasStats && _stats.Vitality > 0 && Npc != null)
                npcScore = 2 - (((_stats.Vitality - Npc.HitPoints) << 1) / _stats.Vitality);

            bool ally = Npc != null && Npc.IsAlly;
            int mood = ally ? -1 : (attitude < 2 ? 1 : 0);

            npcScore += (Appraisal.GetSideValue(NpcItems, NpcSelected, false, _accuracy) / rules.GoodsDivisor)
                + (HasStats ? _stats.ConversationLevel : 0) + mood;

            if (Level != null && _barter.DemandHardOn(Level.LevelNumber))
                npcScore = npcScore * 3 / 2;

            // Who gives in, and how far the attitude falls, is the game's (IUWConversationVariant).
            IUWConversationVariant conversation = Game.Game.Conversation;

            if (conversation.DemandGivesIn(playerScore, npcScore, ally))
            {
                _say(giveIn);

                if (conversation.GivingInLowersAttitude(attitude))
                    SetAttitude(attitude - 1);

                PendingSwap = true;
                _playerKeepsHisGoods = true;
                return 1;
            }

            _say(refuse);

            // Refused, every good on his side goes back to him (ReturnTradeObjectsToNPC(0)), and the
            // OBJECT is set to attack the player (change_critter_goal(talking_to, 5, 1), the guard
            // goal saved as critter_set_goal does) - neither npc_attitude nor npc_goal changes, so
            // at the end the write-back puts the script's values over it. The shipped refusals
            // call a helper that sets npc_goal 5, npc_gtarg 1, npc_attitude 1 themselves; Zak's
            // (conversation 28) goes into a dialogue instead.
            ReturnNpcGoods(false);

            if (Npc != null)
                Npc.SetNewGoal(DemandRefusedGoal, DemandRefusedTarget);

            return 0;
        }

        /// <summary>do_demand with nothing selected (the second game): the partner a step less friendly, what_str
        /// said, his goods back.</summary>
        private int DemandNothing(int what)
        {
            int attitude = Vm != null ? Vm.GetImportedGlobal("npc_attitude") : (Npc != null ? Npc.Attitude : 0);

            if (Game.Game.Conversation.GivingInLowersAttitude(attitude))
                SetAttitude(attitude - 1);

            _say(what);
            ReturnNpcGoods(false);

            return 0;
        }

        /// <summary>A demand given in lowers the partner's attitude in the script's variable alone
        /// (bab_var("npc_attitude"), do_demand); the write-back carries it onto the object at the
        /// end.</summary>
        private void SetAttitude(int attitude)
        {
            if (Vm != null)
                Vm.SetImportedGlobal("npc_attitude", attitude);
        }

        // ------------------------------------------------- The judgement

        /// <summary>The verdict thresholds of do_judgement, best first: verdict n when the evaluation
        /// lies above entry n, the ninth below them all.</summary>
        internal static readonly int[] s_judgementVerdictAbove = { 50, 35, 25, 10, -10, -25, -35, -50 };

        /// <summary>The player's appraisal's error (do_judgement): 50 - Appraise * 45 / 30 percent.</summary>
        internal const int JudgementAccuracyBase = 50;

        internal const int JudgementAppraiseNumerator = 45;

        internal const int JudgementAppraiseDenominator = 30;

        /// <summary>
        /// do_judgement: the player appraises the deal according to his appraisal skill - "...I
        /// think that I am getting a good deal..." from string block 7.
        /// </summary>
        private void DoJudgement()
        {
            int appraise = Player.GetSkill(UWSkill.Appraise);
            UWRulesTrade.JudgementRules rules = Game.Rules.Trade.Judgement;
            int[] verdictAbove = rules.VerdictAbove;
            int accuracy = rules.AccuracyBase - ((appraise * rules.AppraiseNumerator) / rules.AppraiseDenominator);

            int playerValue = Appraisal.GetSideValue(PlayerItems, PlayerSelected, false, accuracy);
            int npcValue = Appraisal.GetSideValue(NpcItems, NpcSelected, false, accuracy) + _fudge;

            int evaluation = npcValue <= 0 ? 100 : ((playerValue - npcValue) * 100) / npcValue;

            int certainty = appraise < 6 ? 0 : appraise < 12 ? 1 : appraise < 18 ? 2 : appraise < 24 ? 3 : 4;

            // The first threshold the evaluation lies above names the verdict; below them all it is
            // the last one.
            int verdict = verdictAbove.Length;

            for (int at = 0; at < verdictAbove.Length; at++)
            {
                if (evaluation > verdictAbove[at])
                {
                    verdict = at;
                    break;
                }
            }

            // The player's own words (play_say, BARTER.C do_judgement), in the player's colour - and
            // they count as his last line for the closing pause.
            _playerSay(GetString(JudgementBlock, JudgementCertaintyFirst + certainty)
                + GetString(JudgementBlock, JudgementJoinString)
                + GetString(JudgementBlock, JudgementVerdictFirst + verdict));
        }

        private string GetString(int block, int index)
        {
            return UWTextLayout.CleanText(Game.Texts.Block(block, index));
        }

        // ------------------------------------------------- The goods change sides

        /// <summary>give_all_stuff: everything in the partner's slots is selected and given, as after an accepted
        /// offer; 0 when there is nothing.</summary>
        private int GiveAllStuff()
        {
            for (int slot = 0; slot < Slots; slot++)
                NpcSelected[slot] = NpcItems[slot] != null;

            if (!AnySelected(NpcItems, NpcSelected))
                return 0;

            PendingSwap = true;
            _playerKeepsHisGoods = true;
            Version++;

            return 1;
        }

        /// <summary>
        /// ReturnTradeObjectsToNPC (BARTER.C): the goods on the partner's side go back to the head of
        /// his chain, slot by slot - all of them (do_decline, a refused demand), or with
        /// onlyUnmarked those he did not sell (an accepted offer or demand). A bought good the
        /// player left there goes back too. The goods really leave his possessions
        /// while they lie in the slots (setup_to_barter).
        /// </summary>
        private void ReturnNpcGoods(bool onlyUnmarked)
        {
            List<UWObject>? inventory = PartnerGoods.GetChain();

            for (int slot = 0; slot < Slots; slot++)
            {
                UWObject? item = NpcItems[slot];

                if (item == null || (onlyUnmarked && NpcSelected[slot]))
                    continue;

                if (inventory != null && !inventory.Contains(item))
                    inventory.Insert(0, item);

                NpcItems[slot] = null;
                NpcSelected[slot] = false;
                NpcBought[slot] = false;
            }

            Version++;
        }

        /// <summary>Carries out an accepted deal (do_offer: ReturnTradeObjectsToNPC(1), then
        /// probablyTradeObjects): the partner's unmarked goods go back to him first, his marked ones
        /// stay on his side as the player's (NpcBought); then the player's marked goods go to him.
        /// After a demand the player's own marked goods stay on his side.</summary>
        public void Swap()
        {
            bool playerKeeps = _playerKeepsHisGoods;

            PendingSwap = false;
            _playerKeepsHisGoods = false;

            ReturnNpcGoods(true);

            for (int slot = 0; slot < Slots; slot++)
            {
                if (NpcItems[slot] != null)
                    NpcBought[slot] = true;
            }

            // probablyTradeObjects (BARTER.C) hands over only what he does not refuse: a good he
            // dislikes or COMOBJ.DAT values at 0 stays marked in the player's slot - and drops at the
            // player's feet when the conversation ends.
            for (int slot = 0; slot < Slots && !playerKeeps; slot++)
            {
                UWObject? item = PlayerItems[slot];

                if (item == null || !PlayerSelected[slot] || Appraisal.DoesNpcLike(item) < 0)
                    continue;

                PartnerGoods.Take(item);
                PlayerItems[slot] = null;
                PlayerSelected[slot] = false;
            }

            NpcGoodsBought = true;
            Version++;
        }

        /// <summary>
        /// end_barter (BARTER.C), when the conversation ends: slot by slot, what the player still has
        /// laid out goes down around him and what lies on the partner's side around the partner,
        /// both radius 5 - NOT back into the backpack (the item lies on the floor). The partner's
        /// side is everything still there, bought or not: those goods are out of his possessions
        /// (setup_to_barter), and the shipped conversations decline before they end, so only a good
        /// he sold and the player left behind is usually left.
        /// </summary>
        public void EndConversation()
        {
            if (PendingSwap)
                Swap();

            for (int slot = 0; slot < Slots; slot++)
            {
                UWObject? item = PlayerItems[slot];

                PlayerItems[slot] = null;
                PlayerSelected[slot] = false;

                if (item != null && World != null)
                    World.Objects.DropAroundPlayer(item);

                item = NpcItems[slot];

                NpcItems[slot] = null;
                NpcSelected[slot] = false;
                NpcBought[slot] = false;

                if (item != null && World != null)
                    World.Objects.DropAtCreature(item, Npc);
            }

            Version++;
        }

        // ------------------------------------------------- The slots, for the pointer

        /// <summary>Takes the item out of one of the player's slots (onto the cursor).</summary>
        public UWObject? TakeFromPlayerSlot(int slot)
        {
            if (slot < 0 || slot >= Slots)
                return null;

            UWObject? item = PlayerItems[slot];

            PlayerItems[slot] = null;
            PlayerSelected[slot] = false;
            Version++;

            return item;
        }

        /// <summary>Puts an item into one of the player's slots, marked. If one is already
        /// there, that one is returned - for swapping on the cursor.</summary>
        public UWObject? PutInPlayerSlot(int slot, UWObject? item)
        {
            if (slot < 0 || slot >= Slots || item == null)
                return item;

            UWObject? previous = PlayerItems[slot];

            PlayerItems[slot] = item;
            PlayerSelected[slot] = true;
            Version++;

            return previous;
        }

        /// <summary>Major class 2 minor 0 - the containers, which a trade slot neither fills nor swaps
        /// (CombineToSlot_ovr097_D30: MAJOR_MISC, MINOR_CONTAINER).</summary>
        private const int ContainerMajorClass = 2;

        private const int ContainerMinorClass = 0;

        /// <summary>A container, which a conversation does not let onto the pointer (DoInventoryMouse, inv/INVPANEL.C of both
        /// games, ovr121_241 at ovr121_3A5: MAJOR_MISC, MINOR_CONTAINER in the conversation's mode 4) - but for the rune bag, which Dr. Owl wants to see
        /// (conversation 14 of the first game, show_inv for 143).</summary>
        public static bool RefusesContainer(UWObject item)
        {
            return UWObjectIds.Major(item.ID) == ContainerMajorClass && UWObjectIds.Minor(item.ID) == ContainerMinorClass
                && item.ID != UWObjectMechanics.RuneBagId;
        }

        /// <summary>
        /// A DROP ON ONE OF THE PLAYER'S SLOTS (UseTradeSlot_ovr097_6E8 with ovr097_CDB and
        /// CombineToSlot_ovr097_D30, BARTER.C): an empty slot takes the held thing;
        /// a slot holding a container takes nothing and gives nothing back; a pile of the same item
        /// takes the held pile's count and keeps its own quality (UWObject.CanJoinBarterStack),
        /// the held pile freed; anything else is swapped. The slot is marked afterwards in every
        /// case, the refused one too. Returns what is on the pointer afterwards: the held thing
        /// itself when a container refused it, the slot's old thing after a swap, else null.
        /// </summary>
        public UWObject? DropOnPlayerSlot(int slot, UWObject held)
        {
            if (slot < 0 || slot >= Slots || held == null)
                return held;

            UWObject? there = PlayerItems[slot];
            UWObject? back = null;

            if (there == null)
                PlayerItems[slot] = held;
            else if (UWObjectIds.Major(there.ID) == ContainerMajorClass && UWObjectIds.Minor(there.ID) == ContainerMinorClass)
                back = held;
            else if (there.CanJoinBarterStack(held))
            {
                there.Quantity = (ushort)(there.Quantity + held.Quantity);
                Game.CarriedSlots.OnMerged(held);
            }
            else
            {
                PlayerItems[slot] = held;
                back = there;
            }

            PlayerSelected[slot] = true;
            Version++;

            return back;
        }

        /// <summary>Part of the pile in one of the player's slots was taken: the rest stays there,
        /// unmarked, as UseTradeSlot_ovr097_6E8 clears the mark after any pick-up.</summary>
        public void PlayerSlotPartTaken(int slot)
        {
            if (slot < 0 || slot >= Slots)
                return;

            PlayerSelected[slot] = false;
            Version++;
        }

        /// <summary>A good on the partner's side changed in place - part of a bought stack was
        /// taken; redraws the area.</summary>
        public void NpcSlotChanged(int slot)
        {
            if (slot >= 0 && slot < Slots)
                Version++;
        }

        public void TogglePlayerSelected(int slot)
        {
            if (slot < 0 || slot >= Slots)
                return;

            PlayerSelected[slot] = PlayerItems[slot] != null && !PlayerSelected[slot];
            Version++;
        }

        /// <summary>Takes a bought good off the partner's side (onto the cursor), when flag_4872
        /// allows it - see NpcBought.</summary>
        public UWObject? TakeFromNpcSlot(int slot)
        {
            if (!NpcGoodsBought || slot < 0 || slot >= Slots || !NpcBought[slot])
                return null;

            UWObject? item = NpcItems[slot];

            NpcItems[slot] = null;
            NpcSelected[slot] = false;
            NpcBought[slot] = false;
            Version++;

            return item;
        }

        /// <summary>Puts a bought good back onto its place on the partner's side - a take the
        /// weight did not allow.</summary>
        public void ReturnToNpcSlot(int slot, UWObject? item)
        {
            if (slot < 0 || slot >= Slots || item == null || NpcItems[slot] != null)
                return;

            NpcItems[slot] = item;
            NpcSelected[slot] = true;
            NpcBought[slot] = true;
            Version++;
        }

        public void ToggleNpcSelected(int slot)
        {
            if (slot < 0 || slot >= Slots)
                return;

            NpcSelected[slot] = NpcItems[slot] != null && !NpcSelected[slot];
            Version++;
        }
    }
}
