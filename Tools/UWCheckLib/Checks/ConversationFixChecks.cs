using System;
using System.Collections.Generic;
using System.Linq;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SCRIPT FIXES TALKED THROUGH (UWConversationPatches), each with the fixes and without them, on the partner the level
    /// data holds: Ranthru takes his book and not what is laid out before it, Felix's answer to "'twas merely my duty" leads on,
    /// and he gives the cornucopia, once, when Freemis was dead before he asked for it.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const int RanthruSlot = 191;

        private const int FelixSlot = 8;

        private const int FelixsGift = 132;

        private const int FreemisDeadQuest = 10;

        private void CheckConversationFixes(CheckContext context)
        {
            Check.Group("Conversation fixes talked through (Ranthru's book, Felix's loop and reward)");

            UWGameSession before = Session;

            try
            {
                Check.Str("Ranthru, a scroll laid out before the book: with the fix, without it", RanthruTakes(context, true) + " | "
                    + RanthruTakes(context, false), "the book | the scroll");

                if (context.Uw2DataPath == null)
                {
                    Check.Pass("Felix", "no second game here: skipped");

                    return;
                }

                Check.Str("Felix, Freemis dead before the order: with the fix, a second talk, without the fix",
                    FelixRewards(context, true) + " | " + FelixRewards(context, false), "gift, then no offer | no offer");
                Check.Str("Felix, Freemis alive: the order as before, nothing given yet", FelixOrder(context), "order, kept");
                Check.Str("Felix, \"merely my duty\": with the fix, without it", FelixsDuty(context, true) + " | " + FelixsDuty(context, false),
                    "1 line, goes on | no end");
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>Answers with the first of the words an open answer holds, else with the first answer, until the talk is over
        /// or the last of the words was said.</summary>
        private static bool TalkTo(UWConversationSession talk, params string[] words)
        {
            for (int answer = 0; answer < 40 && !talk.IsFinished; answer++)
            {
                int chosen = -1;
                int word = -1;

                for (int at = 0; at < words.Length && chosen < 0; at++)
                {
                    chosen = talk.Choices.ToList().FindIndex(c => c.IndexOf(words[at], StringComparison.OrdinalIgnoreCase) >= 0);
                    word = at;
                }

                talk.Choose(chosen < 0 ? 1 : chosen + 1);

                if (chosen >= 0 && word == words.Length - 1)
                    return true;
            }

            return false;
        }

        private static UWNpc PartnerOn(UWLevel level, int whoAmI)
        {
            return level.Masterlist.OfType<UWNpc>().First(npc => UWObjectIds.IsCreature(npc.ID) && npc.WhoAmI == whoAmI);
        }

        private string RanthruTakes(CheckContext context, bool fixes)
        {
            DataImport data = new DataImport(context.DataPath, null, null, UWGameProfiles.Uw1);

            Session = data.Session;
            Session.Rules.Deviations.ConversationPatches = fixes;

            UWLevel level = Session.World.Levels[5];
            UWNpc ranthru = PartnerOn(level, RanthruSlot);
            UWObject book = Session.World.Levels.SelectMany(UWObjectLimitRules.LyingObjects)
                .First(item => item.ID >= 304 && item.ID <= 311 && item.Quantity == 512 + 160);
            UWObject scroll = new UWObject(book.ID) { Quantity = 512 + 1, Quality = 40 };
            UWConversationSession talk = TalkOn(level, data, ranthru, RanthruSlot);

            talk.Advance();
            talk.Trade.DropOnPlayerSlot(0, scroll);
            talk.Trade.DropOnPlayerSlot(1, book);

            if (!TalkTo(talk, "I have it right here"))
                return "no such answer";

            bool hasBook = ranthru.Contents.Contains(book);
            bool hasScroll = ranthru.Contents.Contains(scroll);

            return hasBook && hasScroll ? "both" : hasBook ? "the book" : hasScroll ? "the scroll" : "nothing";
        }

        /// <summary>A talk with Felix on his level, a new one over the same game each time it is called.</summary>
        private UWConversationSession FelixTalk(CheckContext context, bool fixes, bool isFreemisDead, out Func<UWConversationSession> again,
            out UWNpc felix)
        {
            DataImport data = new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2);
            UWPlayerRecordUw2 file = UWPlayerRecordUw2.NewWithoutSave();

            Session = data.Session;
            Session.Rules.Deviations.ConversationPatches = fixes;
            Session.PlayerState.Record.Replace(file);
            file.SetQuest(FreemisDeadQuest, isFreemisDead ? 1 : 0);

            UWLevel level = Session.World.Levels[11];
            UWNpc partner = PartnerOn(level, FelixSlot);

            felix = partner;
            again = () =>
            {
                UWConversationSession talk = TalkOn(level, data, partner, FelixSlot);

                talk.Advance();

                return talk;
            };

            return again();
        }

        private static bool Holds(UWNpc npc, int id) => npc.Contents.Any(item => item.ID == id);

        private string FelixRewards(CheckContext context, bool fixes)
        {
            UWConversationSession talk = FelixTalk(context, fixes, true, out Func<UWConversationSession> again, out UWNpc felix);

            if (!TalkTo(talk, "How may I help thee", "already HAVE killed"))
                return "no offer";

            if (Holds(felix, FelixsGift))
                return "no gift";

            return "gift, then " + (TalkTo(again(), "How may I help thee", "already HAVE killed") ? "offered again" : "no offer");
        }

        private string FelixOrder(CheckContext context)
        {
            UWConversationSession talk = FelixTalk(context, true, false, out _, out UWNpc felix);

            return (TalkTo(talk, "How may I help thee", "Aye, I shall") ? "order" : "no order") + (Holds(felix, FelixsGift) ? ", kept" : ", given");
        }

        private string FelixsDuty(CheckContext context, bool fixes)
        {
            UWConversationSession talk = FelixTalk(context, fixes, false, out _, out _);

            if (!TalkTo(talk, "slay all the goblins", "merely my duty"))
                return "no such answer";

            return talk.Error != null ? "no end" : talk.Lines.Count(line => line.Text.Contains("Thy duty?")) + " line, "
                + (talk.Choices.Count > 0 && !talk.IsFinished ? "goes on" : "over");
        }
    }
}
