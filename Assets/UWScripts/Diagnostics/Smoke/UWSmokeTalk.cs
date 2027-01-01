using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw2;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// CONVERSATIONS of both games in both schemes: opened, answered, bartered in, a container opened meanwhile, closed; a long
    /// speech waits with [MORE].
    /// </summary>
    internal sealed class UWSmokeTalk : UWSmokeStep
    {
        public UWSmokeTalk(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>The conversation in the classic scheme (the classic answer scroll pages a long text with [MORE], the
        /// modern answers show it whole), then the scheme as it was.</summary>
        internal IEnumerator Talk()
        {
            UWControlScheme scheme = Scene.Scheme;
            UWControlScheme.SchemeEnum before = scheme != null ? scheme.Current : UWControlScheme.SchemeEnum.Original;

            if (scheme != null && before != UWControlScheme.SchemeEnum.Original)
            {
                scheme.Choose(UWControlScheme.SchemeEnum.Original);
                yield return Frames();
            }

            yield return TalkInClassic();

            if (scheme != null && scheme.Current != before)
            {
                scheme.Choose(before);
                yield return Frames();
            }
        }

        private IEnumerator TalkInClassic()
        {
            if (IsUw2)
            {
                yield return TalkUw2();
                yield break;
            }

            UWCritter partner = NearestCreature(c => !c.IsDead && c.Npc != null
                && c.Npc.WhoAmI > 0 && c.Npc.WhoAmI < 255);

            if (partner == null)
            {
                Skip("talk", "nobody with a conversation on this level");
                yield break;
            }

            int whoami = partner.Npc.WhoAmI;

            if (!Scene.Session.Talk.TryTalkTo(partner.Npc) || !Scene.Screens.IsConversationOpen)
            {
                Skip("talk", "whoami " + whoami + " did not answer (hostile or busy)");
                yield break;
            }

            yield return Frames();
            yield return Shot("talk");
            yield return ConversationPaging(() => Scene.Conversation.IsLookPaging);
            yield return TalkInModern();
            yield return ContainerInTalk();

            UWConversationScreen conversation = Scene.Conversation;
            UWConversationSession session = conversation.Session;
            string answer = "no answers";

            if (session != null && session.Choices.Count > 0 && !session.IsAskingText)
            {
                CheckAnswerRows(conversation, session.Choices.Count);
                yield return CountInClassicTalk(conversation);
                session.Choose(1);
                answer = "answer 1 chosen";

                yield return Frames();
            }

            string error = session != null ? session.Error : null;

            conversation.Close();

            yield return Until("the conversation closed", () => !Scene.Screens.IsConversationOpen && !Scene.Holds.IsHeldBy(UWClockHolds.ConversationHold), 3f);

            if (!string.IsNullOrEmpty(error))
                Fail("talk", "whoami " + whoami + ": " + error);
            else if (Scene.Screens.IsConversationOpen)
                Fail("talk", "whoami " + whoami + ": the conversation did not close");
            else
                Ok("talk", "whoami " + whoami + ", " + answer + ", closed");
        }

        /// <summary>The classic scroll's answers lie where their click finds them: one area each, the first two found at their top
        /// and at their last line.</summary>
        private void CheckAnswerRows(UWConversationScreen conversation, int answers)
        {
            IUWConversationChoiceRows rows = conversation.ClassicChoiceRows;
            List<Rect> areas = new List<Rect>();

            rows.GetChoiceRects(areas);

            string wrong = areas.Count != answers ? areas.Count + " areas for " + answers + " answers" : null;

            for (int at = 0; wrong == null && at < Math.Min(2, answers); at++)
            {
                Rect area = areas[at];
                int top = rows.ChoiceAt(new Vector2(area.xMin + 1f, area.yMax - 1f));
                int bottom = rows.ChoiceAt(new Vector2(area.xMax - 1f, area.yMin + 1f));

                if (top != at + 1 || bottom != at + 1)
                    wrong = "answer " + (at + 1) + " is found as " + top + " and " + bottom;
            }

            if (wrong != null)
                Fail("answer rows", wrong);
            else
                Ok("answer rows", answers + " answers under their areas");
        }

        /// <summary>"Move how many?" in a classic conversation has the answers' scroll for itself, nothing of it goes into the
        /// message scroll; answered, its line stands for a moment (converse_event_loop), then the answers come back.</summary>
        private IEnumerator CountInClassicTalk(UWConversationScreen conversation)
        {
            UWObject coins = new UWObject(SmokeCoinId) { HasQuantity = true, Quantity = 5 };
            UWConversationScroll scroll = conversation.View.Scroll;
            string answers = string.Join("|", scroll.Lines);
            long said = Scene.Scroll.SaidCount;
            bool asked = IsUw2 ? Uw2.Screen.CountAsk.Ask(coins, count => { }) : Scene.ItemDrag.AskTradeCount(coins, count => { });

            for (int frame = 0; frame < 3; frame++)
                yield return null;

            string during = string.Join("|", scroll.Lines);

            yield return Shot("talk count");

            Scene.Input.Script.CountAnswer = -1;

            for (int frame = 0; frame < 4; frame++)
                yield return null;

            string answered = string.Join("|", scroll.Lines);
            bool stands = scroll.IsLookShown;

            yield return Until("the answered count gone", () => !scroll.IsLookShown, 4f);
            yield return null;

            string after = string.Join("|", scroll.Lines);

            if (!asked || during != UWCountPrompt.Question.TrimEnd() + " 1")
                Fail("talk count", !asked ? "the stack did not ask how many" : "the scroll shows " + during);
            else if (!stands || !answered.StartsWith(UWCountPrompt.Question.TrimEnd(), StringComparison.Ordinal))
                Fail("talk count", "the answered line does not stand, the scroll shows " + answered);
            else if (after != answers || Scene.Scroll.SaidCount != said)
                Fail("talk count", after != answers ? "after it stands " + after : "the message scroll got a line");
            else
                Ok("talk count", "alone in the answers' scroll, answered it stands for a moment, then the answers again");
        }

        /// <summary>The coin, a thing that comes in stacks, in both games.</summary>
        private const ushort SmokeCoinId = 0xA0;

        /// <summary>
        /// THE OPEN CONVERSATION IN THE MODERN SCHEME: the partner's text pressed on to its end, the window shows the session's
        /// answers, and a stack on the player's trade slot asks "Move how many?" in their place; two of its five come onto the
        /// pointer, three stay. The coins go with the step, the scheme goes back to the classic one.
        /// </summary>
        private IEnumerator TalkInModern()
        {
            UWConversationScreen conversation = Scene.Conversation;
            UWConversationTrade trade = conversation.Session.Trade;
            UWInventoryModel model = Scene.Session.PlayerState.Inventory;

            Scene.Scheme.Choose(UWControlScheme.SchemeEnum.Modern);

            yield return Frames(5);

            // The waits of the text, each ended by a press; a look's text runs out by itself.
            int presses = 0;
            float until = Time.realtimeSinceStartup + 8f;

            while ((conversation.IsTextWaiting || conversation.View.Scroll.IsLookShown) && Time.realtimeSinceStartup < until)
            {
                if (conversation.View.MorePending || conversation.View.HoldPending)
                {
                    Scene.Input.Script.PagePress = true;
                    presses++;
                }

                yield return null;
            }

            Scene.Input.Script.PagePress = false;

            for (int frame = 0; frame < 3; frame++)
                yield return null;

            yield return Shot("talk modern");

            List<Rect> rows = new List<Rect>();

            if (Modern.Conversation != null)
                Modern.Conversation.GetChoiceRects(rows);

            int answers = conversation.Session.IsAskingText ? 0 : conversation.View.Choices.Count;
            string wrong = conversation.IsTextWaiting ? "the text still waits after " + presses + " presses"
                : rows.Count != answers ? rows.Count + " answers stand, not " + answers : null;
            string text = rows.Count + " answers after " + presses + " presses";
            int slot = trade != null ? Array.FindIndex(trade.PlayerItems, item => item == null) : -1;

            if (wrong == null && slot >= 0 && model != null && model.CursorItem == null)
            {
                UWDragSource source = UWDragSource.PlayerTrade(slot);
                UWObject coins = new UWObject(SmokeCoinId) { HasQuantity = true, Quantity = 5 };

                trade.DropOnPlayerSlot(slot, coins);

                bool asked = Modern.Session.Inventory.AskTradeCount(coins, count => conversation.TakeFromTrade(source, count, model));

                for (int frame = 0; frame < 3; frame++)
                    yield return null;

                bool inPlace = conversation.View.Scroll.IsInputShown;

                Scene.Input.Script.CountAnswer = 2;

                for (int frame = 0; frame < 4; frame++)
                    yield return null;

                UWObject taken = model.TakeCursorItem();
                UWObject left = trade.TakeFromPlayerSlot(slot);

                if (!asked || !inPlace)
                    wrong = !asked ? "the stack did not ask how many" : "the count did not stand in the answers' place";
                else if (taken == null || taken.PieceCount != 2 || left == null || left.PieceCount != 3)
                    wrong = "two of five coins taken: " + (taken != null ? taken.PieceCount : 0) + " on the pointer, "
                        + (left != null ? left.PieceCount : 0) + " left";
                else if (conversation.View.Scroll.StandingText != null)
                    wrong = "the count still stands after its answer";

                text += ", two of five coins taken from the trade slot";

                // THE CLICK THAT ENDS A LOOK MARKS NOTHING, the next one does.
                trade.DropOnPlayerSlot(slot, new UWObject(SmokeCoinId));

                bool marked = trade.PlayerSelected[slot];
                Vector2? at = FindPoint(point => Modern.Conversation.TryGetTradeSlotAt(point, out bool npc, out int found) && !npc && found == slot);

                if (wrong == null && at.HasValue)
                {
                    conversation.ShowLookText("You see a coin.");
                    yield return Frames(3);

                    bool shown = conversation.View.Scroll.IsLookShown;

                    yield return Click(false, at.Value, at.Value);

                    bool ended = shown && !conversation.View.Scroll.IsLookShown;
                    bool kept = trade.PlayerSelected[slot] == marked;

                    yield return Click(false, at.Value, at.Value);

                    if (!ended || !kept)
                        wrong = !ended ? "a click on the trade slot did not end the look" : "the click that ended the look marked the trade slot too";
                    else if (trade.PlayerSelected[slot] == marked)
                        wrong = "a click on the trade slot marked nothing";

                    text += ", the click that ends a look marks nothing";
                }

                trade.TakeFromPlayerSlot(slot);
            }

            Scene.Scheme.Choose(UWControlScheme.SchemeEnum.Original);

            yield return Frames(5);

            if (wrong != null)
                Fail("talk modern", wrong);
            else
                Ok("talk modern", text);
        }

        /// <summary>A sack dragged in the pack while the classic conversation is open stays in its place, and the partner's words
        /// give way to the refusal (UWConversationScreen.RefusesContainer).</summary>
        private IEnumerator ContainerInTalk()
        {
            UWInventoryModel inventory = Scene.Session.PlayerState.Inventory;
            UWConversationScreen conversation = Scene.Conversation;

            if (inventory == null || inventory.OpenContainer != null || inventory.CursorItem != null)
            {
                Skip("container in talk", "a bag open or a thing on the pointer");
                yield break;
            }

            // A full pack lends a place.
            int from = Math.Max(0, Array.IndexOf(inventory.Backpack, null));
            int to = from == 0 ? 1 : 0;
            UWObject lent = inventory.Backpack[from];
            UWObject sack = new UWObject(0x80);

            inventory.Backpack[from] = sack;
            yield return null;
            yield return Click(false, PackPoint(from), PackPoint(to));

            bool said = conversation.View.Scroll.IsLookShown;
            string wrong = inventory.CursorItem != null || inventory.Backpack[from] != sack ? "the sack left its place, the pointer has " + CursorText()
                : !said ? "the sack stayed, but nothing was said"
                : null;

            if (inventory.CursorItem == sack)
                inventory.ReleaseCursorItem();
            else if (inventory.CursorItem != null)
                wrong += ", and it is not the sack";

            if (inventory.Backpack[from] == sack)
                inventory.Backpack[from] = lent;
            else if (inventory.RemoveItem(sack) && lent != null)
                inventory.TryAddToBackpack(lent);

            // The refusal's moment ends before the steps after it.
            yield return Until("the refusal gone", () => !conversation.View.Scroll.IsLookShown);

            if (wrong != null)
                Fail("container in talk", wrong);
            else
                Ok("container in talk", "a sack dragged from place " + from + " stayed there, the refusal said");
        }

        /// <summary>
        /// A BARTER IN THE SECOND GAME: in the open conversation the partner lays out his goods (setup_to_barter, as his
        /// conversation calls it), a good from the backpack is dropped on the player's first slot as the screen's drag does
        /// (DropOnPlayerSlot), the partner's first good marked, and the offer made (do_offer, its lines the conversation's
        /// string 0). Whatever the partner decides it must hold together: taken - the deal is carried out at once and the good
        /// leaves the slot for his chain (or stays marked when he refuses it); refused - the good is still in the slot. A good
        /// still in the slot goes back to the backpack, so nothing drops when the conversation closes. The partner's own goods
        /// go back to him on the close, as in play.
        /// </summary>
        private IEnumerator BarterUw2(UWConversationSession session)
        {
            UWConversationTrade trade = session != null ? session.Trade : null;
            UWInventoryModel model = Scene.Session.PlayerState.Inventory;

            if (trade == null || model == null || session.Npc == null)
            {
                Skip("barter", "no trade or no inventory");
                yield break;
            }

            session.CallUnknown("setup_to_barter", 0, Array.Empty<int>(), Array.Empty<int>(), null);

            yield return Frames();

            int hisIndex = Array.FindIndex(trade.NpcItems, item => item != null);
            UWObject good = null;

            for (int slot = 0; slot < model.Backpack.Length && good == null; slot++)
            {
                UWObject candidate = model.Backpack[slot];

                // Not a bag with something in it: taken, it would carry off the map the steps after this one open.
                if (candidate == null || candidate.Contents.Count > 0 || !model.RemoveItem(candidate))
                    continue;

                if (trade.DropOnPlayerSlot(0, candidate) == null)
                    good = candidate;
                else
                    model.TryAddToBackpack(candidate);
            }

            if (good == null)
            {
                session.CallUnknown("do_decline", 0, Array.Empty<int>(), Array.Empty<int>(), null);
                Skip("barter", "no good in the backpack a trade slot takes");
                yield break;
            }

            if (hisIndex >= 0 && !trade.NpcSelected[hisIndex])
                trade.ToggleNpcSelected(hisIndex);

            yield return Shot("barter");

            // An accepted deal is carried out at once (CallUnknown swaps right after a trade function, as the original does).
            int taken = session.CallUnknown("do_offer", 0, new[] { 0, 0, 0, 0, 0 }, Array.Empty<int>(), null);

            yield return Frames();

            string text = "his goods " + trade.NpcItems.Count(item => item != null) + ", offered id 0x" + good.ID.ToString("X")
                + (hisIndex >= 0 ? " for his id 0x" + trade.NpcItems[hisIndex].ID.ToString("X") : " for nothing");
            string wrong = null;

            if (taken == 1)
            {
                text += ", taken";

                bool his = session.Npc.Contents.Contains(good);
                bool kept = trade.PlayerItems[0] == good && trade.PlayerSelected[0];

                if (trade.PendingSwap)
                    wrong = "taken, but the swap still waits";
                else if (!his && !kept)
                    wrong = "taken, but the good is neither his nor left marked in the slot";
                else
                    text += his ? ", the good is his" : ", the good stayed (he does not take it)";
            }
            else
            {
                text += ", refused (" + taken + ")";

                if (trade.PlayerItems[0] != good)
                    wrong = "refused, but the good left the slot";
            }

            if (trade.PlayerItems[0] == good)
            {
                trade.TakeFromPlayerSlot(0);
                model.TryAddToBackpack(good);
            }

            if (!string.IsNullOrEmpty(session.Error))
                wrong = (wrong != null ? wrong + "; " : "") + session.Error;

            if (wrong != null)
                Fail("barter", text + "; " + wrong);
            else
                Ok("barter", text);
        }

        /// <summary>The second game's conversation: opened with the nearest partner who talks, the first answer chosen,
        /// closed at once (UWConversationScreen.Close), its hold gone a moment later.</summary>
        private IEnumerator TalkUw2()
        {
            UWGameScreenUw2 screen = Uw2.Screen;
            UWCritter partner = NearestCreature(c => !c.IsDead && c.Npc != null
                && c.Npc.WhoAmI > 0 && c.Npc.WhoAmI < 255);

            if (screen == null || partner == null)
            {
                Skip("talk", "nobody with a conversation on this level");
                yield break;
            }

            int whoami = partner.Npc.WhoAmI;
            UWEntityInfo entity = null;

            foreach (UWEntityInfo candidate in Scene.LevelPicture.GetWorldEntities())
            {
                if (candidate != null && candidate.ObjectData == partner.Npc)
                {
                    entity = candidate;
                    break;
                }
            }

            if (entity == null)
            {
                Skip("talk", "whoami " + whoami + " has no world thing");
                yield break;
            }

            Scene.Session.Talk.TalkTo(entity.ObjectData);

            yield return UpTo(2f, () => Scene.Screens.IsConversationOpen);

            UWConversationScreen conversation = Scene.Conversation;

            if (!Scene.Screens.IsConversationOpen)
            {
                Skip("talk", "whoami " + whoami + " did not answer (hostile or busy)");
                yield break;
            }

            yield return Shot("talk");
            yield return ConversationPaging(() => conversation.IsLookPaging);

            UWConversationSession session = conversation.Session;
            string answer = "no answers";

            yield return TalkInModern();
            yield return ContainerInTalk();
            yield return BarterUw2(session);

            if (session != null && session.Choices.Count > 0 && !session.IsAskingText)
            {
                CheckAnswerRows(conversation, session.Choices.Count);
                yield return CountInClassicTalk(conversation);
                session.Choose(1);
                answer = "answer 1 chosen";

                yield return Frames();
            }

            string error = session != null ? session.Error : null;

            conversation.Close();

            yield return Until("the conversation closed", () => !Scene.Screens.IsConversationOpen && !Scene.Holds.IsHeldBy(UWClockHolds.ConversationHold), 3f);

            if (!string.IsNullOrEmpty(error))
                Fail("talk", "whoami " + whoami + ": " + error);
            else if (Scene.Screens.IsConversationOpen)
                Fail("talk", "whoami " + whoami + ": the conversation did not close");
            else if (Scene.Holds.IsHeldBy(UWClockHolds.ConversationHold))
                Fail("talk", "whoami " + whoami + ": closed, but its hold on the clock stands");
            else
                Ok("talk", "whoami " + whoami + ", " + answer + ", closed");
        }

        /// <summary>[MORE] in a conversation's answer scroll (F-0): the long text joins the answer scroll there and pages with
        /// scripted presses until paging says the look's paging is over.</summary>
        private IEnumerator ConversationPaging(Func<bool> paging)
        {
            Plan.Paging.ShowPaged(UWSmokePaging.PagedText);
            yield return null;

            if (!paging())
            {
                Fail("paging talk", "the long text did not wait with [MORE] in the conversation");
                yield break;
            }

            int[] pages = { 1 };
            bool[] untaken = { false };

            yield return Plan.Paging.PressPages(paging, pages, untaken);

            if (paging())
                Fail("paging talk", "still paging after " + pages[0] + " pages" + (untaken[0] ? ", the last press not taken" + Plan.Paging.WhatHolds() : string.Empty));
            else if (pages[0] < 2)
                Fail("paging talk", "the text came in one page");
            else
                Ok("paging talk", pages[0] + " pages in the answer scroll");
        }
    }
}
