#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT A THING IS WORTH IN A TRADE (UWConversationTrade.Appraisal): the money value of COMOBJ.DAT times condition,
    /// the partner's likes and dislikes, and the error of whoever appraises. Coins are always worth full value. What the
    /// partner likes counts one and a half times, what he dislikes not at all.
    /// </summary>
    public sealed class UWConversationAppraisal
    {
        private readonly UWConversationTrade _trade;

        internal UWConversationAppraisal(UWConversationTrade trade)
        {
            _trade = trade;
        }

        /// <summary>The partner's two lists in the conversation's memory (set_likes_dislikes).</summary>
        private int _likesPointer;

        private int _dislikesPointer;

        /// <summary>set_likes_dislikes (UWConversationFunctionTable).</summary>
        internal static void RegisterFunctions(UWConversationFunctionTable table)
        {
            // The ADDRESSES of the two lists, not the words behind them: set_likes_dislikes_ovr095_1F7B
            // hands the pushed numbers to ovr093_226B, which makes them pointers into the
            // conversation's memory (Shak and Zak push 37 and 58, where their lists begin).
            table.RegisterTrade("set_likes_dislikes", (trade, call) =>
            {
                trade.Appraisal._likesPointer = call.Address(0);
                trade.Appraisal._dislikesPointer = call.Address(1);
                return 0;
            });
        }

        /// <summary>What the marked goods of a side are worth, with the partner's likes or without.</summary>
        internal int GetSideValue(UWObject?[] items, bool[] selected, bool likes, int accuracy)
        {
            int total = 0;

            for (int slot = 0; slot < _trade.Slots; slot++)
            {
                UWObject? item = items[slot];

                if (item != null && selected[slot])
                    total += GetItemValue(item, likes, accuracy);
            }

            return total;
        }

        /// <summary>
        /// The value of a traded item as its partner sees it (ovr095_16B1 with
        /// ovr095_1FAD and ovr095_17B9, called through ovr095_1647 by do_offer, do_demand and
        /// do_judgement): the money value of COMOBJ.DAT; on the side the partner RECEIVES (the
        /// player's goods in an offer) a liked item counts 3/2 and a disliked one nothing; times
        /// the count of a stack; times quality / 64, at least 1 - and quality 0 is worth nothing;
        /// then the appraisal: plus or minus up to accuracy percent, from a random generator
        /// seeded with the item's object number, so one item always comes out the same.
        /// </summary>
        internal int GetItemValue(UWObject item, bool likes, int accuracy)
        {
            int value = GetBaseValue(item.ID);

            if (likes)
            {
                int like = DoesNpcLike(item);

                if (like < 0)
                    return 0;

                if (like > 0)
                    value = (short)(value * 3) >> 1;
            }

            // The products in 16 bits, as ovr095_16B1 multiplies - with the raw count, so a field of
            // 0 makes the value 0 (UWObject.StackCount). UNSIGNED, as the original plays: Shak (who likes
            // coins: 4 each) takes 250 coins for his plate gauntlets every time; 1000 * quality 40 =
            // 40000 wraps to a negative signed word, which would value the whole pile at 1.
            // 40000 / 64 = 625.
            if (item.IsStackable)
                value = (ushort)(value * item.Quantity);

            int quality = item.Quality & UWObjectMechanics.MaxQuality;

            // The second game computes in 32 bits and takes coins at full quality (assess_value).
            bool wide = _trade.Facts.ValuesInThirtyTwoBits;

            if (wide && item.ID == _trade.Facts.PiledCoinId)
                quality = UWObjectMechanics.MaxQuality;

            if (value > 0)
                value = quality > 0 ? Math.Max(1, wide ? (value * quality) >> 6 : (ushort)(value * quality) >> 6) : 0;

            return new UWOriginalRandom(ObjectNumber(item)).Noise(value, -accuracy, accuracy);
        }

        /// <summary>does_npc_like (BARTER.C): -1 for an item COMOBJ.DAT values at 0, else the
        /// partner's opinion (Likes). The one test for what he refuses - in his valuation
        /// (GetItemValue) and in what an accepted offer hands him (UWConversationTrade.Swap).</summary>
        internal int DoesNpcLike(UWObject item)
        {
            return GetBaseValue(item.ID) == 0 ? -1 : Likes(item.ID);
        }

        /// <summary>
        /// The partner's opinion of an object (ovr095_1FAD): 1 liked, -1 disliked, 0 neither. An
        /// EXACT like decides at once; a class like (1000 + id / 16) holds unless a dislike
        /// follows - an exact dislike or a class dislike overrides it.
        /// </summary>
        private int Likes(int id)
        {
            int result = 0;

            int like = FindInList(_likesPointer, id);

            if (like == ExactMatch)
                return 1;

            if (like == ClassMatch)
                result = 1;

            int dislike = FindInList(_dislikesPointer, id);

            if (dislike == ExactMatch)
                return -1;

            if (dislike == ClassMatch)
                result = -1;

            return result;
        }

        private const int NoMatch = 0;

        private const int ExactMatch = 1;

        private const int ClassMatch = 2;

        /// <summary>A list terminated by -1 in conversation memory: object numbers or
        /// classes from 1000 (set_likes_dislikes). An exact entry ends the search; a class
        /// entry is remembered and the search goes on, as the original walks it.</summary>
        private int FindInList(int pointer, int id)
        {
            if (pointer == 0 || _trade.Vm == null)
                return NoMatch;

            int result = NoMatch;

            for (int at = 0; at < 64; at++)
            {
                int entry = _trade.Vm.ReadMemory(pointer + at);

                if (entry == -1)
                    break;

                if (entry < UWConversationHandles.ClassBase && entry == id)
                    return ExactMatch;

                if (entry >= UWConversationHandles.ClassBase && (id >> 4) == entry - UWConversationHandles.ClassBase)
                    result = ClassMatch;
            }

            return result;
        }

        /// <summary>An object's number for the appraisal seed, as the original seeds with the object's index: its
        /// number in the level's object list - for a carried item the static slot it holds there (UWCarriedSlots).</summary>
        private int ObjectNumber(UWObject item)
        {
            return _trade.Game.CarriedSlots.NumberOf(item);
        }

        /// <summary>An object's money value in COMOBJ.DAT.</summary>
        internal int GetBaseValue(int id)
        {
            UWCommonObjectProperties.Entry entry;

            return _trade.Data != null
                && _trade.Data.GameData.CommonObjectProperties.TryGet(id, out entry)
                ? entry.Value
                : 0;
        }
    }
}
