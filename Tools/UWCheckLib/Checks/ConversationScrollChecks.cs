using System.Collections.Generic;
using System.Linq;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The conversation's answers' scroll (UWConversationScroll) with both games' measures and inks (UWConversationMeasures):
    /// what stands in it and what gives way to what, the answer on each line and its click area, the typed answer's limits per
    /// game, a look's joining, newlines, moment, paging with [MORE] and the buttons' release - and the paging on its own
    /// (UWTextPager), which the message scroll shares.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static readonly string[] s_scrollNoAnswers = new string[0];

        private static void CheckConversationScroll(DataImport data)
        {
            Check.Group("Conversation scroll (UWConversationScroll, UWConversationMeasures, UWTextPager)");

            UWFont font = ConversationFont(data, out bool realFont);

            if (font == null)
            {
                Check.Fail("scroll: a font", "neither FONT5X6P.SYS nor the stand-in");

                return;
            }

            CheckTextPager();
            CheckScrollInks(data);

            foreach (UWConversationMeasures measures in new[] { UWConversationMeasures.Uw1, UWConversationMeasures.Uw2 })
            {
                string game = measures == UWConversationMeasures.Uw1 ? "UW1 " : "UW2 ";

                CheckScrollAnswers(game, measures, font);
                CheckScrollTyping(game, measures, font);
                CheckScrollLook(game, measures, font);
                CheckScrollPaging(game, measures, font);
                CheckScrollOrder(game, measures, font);
            }

            CheckScrollPlaces(font);

            if (realFont)
                ExpectInt("typing: the prompt is 4 pixels wide, so UW1 types below 266 and UW2 below 279",
                    font.MeasureText(UWConversationScroll.TypedAnswerPrompt, 0, UWTextLayout.CharacterSpacing), 4);
        }

        private static string Shown(UWConversationScroll scroll)
        {
            return string.Join("|", scroll.Lines);
        }

        private static void CheckTextPager()
        {
            UWTextPager pager = new UWTextPager();
            List<string> page = new List<string>();

            Check.Bool("pager: nothing at first", pager.HoldsInput || pager.TakesPress(1), false);
            pager.Add(LogLines("L", 6), "L1 L2 L3 L4 L5 L6", 1);
            pager.TakePage(5, 1, page);
            Check.Str("pager: the first page, four of a scroll of five", JoinLog(page), "L1|L2|L3|L4");
            Check.Str("pager: the press that brought the text pages no further, the next frame's does",
                pager.IsWaiting + " " + pager.TakesPress(1) + " " + pager.TakesPress(2), "True False True");
            page.Clear();
            pager.TakePage(5, 2, page);
            Check.Str("pager: the second page is the last", JoinLog(page) + " " + pager.IsWaiting, "L5|L6 False");
            Check.Bool("pager: the button that brought it must come up", pager.AwaitsRelease && pager.HoldsInput, true);
            Check.Bool("pager: ... while it is held", pager.StepRelease(true) && pager.AwaitsRelease, true);
            Check.Str("pager: ... and the frame it comes up in is still the paging's", pager.StepRelease(false) + " " + pager.AwaitsRelease, "True False");
            Check.Bool("pager: ... then the input is free", pager.StepRelease(false) || pager.HoldsInput, false);

            pager.Add(LogLines("S", 2), "S1 S2", 5);
            pager.TakePage(5, 5, page);
            Check.Bool("pager: a text of one page waits for no release", pager.HoldsInput, false);
        }

        /// <summary>The inks of scroll_print3's codes 0 to 2 and scroll_more's, and the first game's colours from its
        /// palette.</summary>
        private static void CheckScrollInks(DataImport data)
        {
            UWConversationLayout.RoleEnum[] roles = { UWConversationLayout.RoleEnum.Npc, UWConversationLayout.RoleEnum.Player,
                UWConversationLayout.RoleEnum.Narrator, UWConversationLayout.RoleEnum.Ui };

            Check.Str("inks: UW1's partner, player, narrator and [MORE]", string.Join(" ", roles.Select(role => UWConversationMeasures.Uw1.Ink(role).ToString("X2"))),
                "2E 26 F1 60");
            Check.Str("inks: ... the message scroll's codes 0 to 3", string.Join(" ", roles.Select(role => UWConversationMeasures.Uw1.Ink(role))),
                string.Join(" ", UWClassicLayout.MessageLog.ColourIndices.Take(4)));
            Check.Str("inks: UW2's (spec_col)", string.Join(" ", roles.Select(role => UWConversationMeasures.Uw2.Ink(role).ToString("X2"))), "75 68 01 12");
            Check.Str("inks: UW1's colours from its palette", string.Join(" ", roles.Select(role =>
            {
                UWColor32 colour = UWConversationMeasures.Uw1.Colour(data.GameData.Palettes, role);

                return colour.R + "," + colour.G + "," + colour.B;
            })), "60,40,32 132,68,32 0,0,0 252,252,252");
        }

        private static void CheckScrollAnswers(string game, UWConversationMeasures measures, UWFont font)
        {
            UWConversationScroll scroll = new UWConversationScroll(measures);
            string[] answers = { "Don't mention it.", LongText(20), "Farewell.", LongText(20) };
            int height = font.Height + UWTextLayout.LineSpacing;
            List<UWRectInt> areas = new List<UWRectInt>();

            scroll.Compose(font, new[] { answers[0], answers[1] }, false);
            Check.Str(game + "answers: numbered with a period", scroll.Lines[0], "1. Don't mention it.");

            int lines = scroll.Lines.Count;
            int column = measures.AnswerClickLeft;

            Check.Bool(game + "answers: the long one wraps", lines >= 3, true);
            ExpectInt(game + "answers: the first row is the first answer's", scroll.AnswerAt(column, measures.AnswersTop), 1);
            ExpectInt(game + "answers: the wrapped answer's first row is its own", scroll.AnswerAt(column, measures.AnswersTop + height), 2);
            ExpectInt(game + "answers: ... and so is the last answer's last row", scroll.AnswerAt(column, measures.AnswersTop + (lines * height) - 1), 2);
            ExpectInt(game + "answers: under them there is none", scroll.AnswerAt(column, measures.AnswersTop + (lines * height)), 0);
            ExpectInt(game + "answers: none above the scroll", scroll.AnswerAt(column, measures.AnswersTop - 1), 0);
            ExpectInt(game + "answers: none beside it", scroll.AnswerAt(column - 1, measures.AnswersTop)
                + scroll.AnswerAt(measures.AnswerClickRight + 1, measures.AnswersTop), 0);

            scroll.AnswerAreas(areas);
            Check.Str(game + "answers: two areas, each over all its lines",
                string.Join(" ", areas.Select(area => (area.Y - measures.AnswersTop) + "+" + area.Height)),
                "0+" + height + " " + height + "+" + ((lines - 1) * height));

            scroll.Compose(font, answers, false);
            scroll.AnswerAreas(areas);
            ExpectInt(game + "answers: an area for each of four", areas.Count, 4);
            ExpectInt(game + "answers: the digit keys", measures.ChoiceKeys, measures == UWConversationMeasures.Uw1 ? 4 : 5);

            scroll.Compose(font, answers, true);
            scroll.AnswerAreas(areas);
            Check.Bool(game + "answers: none while the text waits", scroll.Lines.Count == 0 && areas.Count == 0
                && scroll.AnswerAt(column, measures.AnswersTop) == 0, true);
        }

        private static void CheckScrollTyping(string game, UWConversationMeasures measures, UWFont font)
        {
            UWConversationScroll scroll = new UWConversationScroll(measures);

            scroll.BeginTyping();
            Check.Bool(game + "typing: open", scroll.IsTyping, true);
            Check.Str(game + "typing: the prompt and the cursor", scroll.TypedAnswerLine, ">_");

            scroll.TryType('a', font);
            scroll.TryType('<', font);
            scroll.Compose(font, s_scrollNoAnswers, false);
            Check.Str(game + "typing: what is typed", Shown(scroll), ">a<_");
            Check.Bool(game + "typing: Backspace takes one", scroll.Backspace(), true);
            Check.Str(game + "typing: ... the last", scroll.TypedAnswer, "a");

            // Two characters wide enough that the width ends the line, not the fifty characters.
            string wide = font.MeasureText("W", 0, UWTextLayout.CharacterSpacing) >= font.MeasureText("M", 0, UWTextLayout.CharacterSpacing) ? "W" : "M";
            int taken = 0;

            while (taken < 200 && scroll.TryType(wide[0], font))
                taken++;

            int limit = (measures == UWConversationMeasures.Uw1 ? 0x131 - 0x0F : 0x137 - 8)
                - font.MeasureText(UWConversationScroll.TypedAnswerPrompt, 0, UWTextLayout.CharacterSpacing) - 20;

            Check.Bool(game + "typing: wdialog stops at the scroll less the prompt and 20 pixels (or at 50)",
                font.MeasureText(scroll.TypedAnswer, 0, UWTextLayout.CharacterSpacing) >= limit
                || scroll.TypedAnswer.Length == UWConversationScroll.TypedAnswerMaxLength, true);
            Check.Bool(game + "typing: ... and not a character earlier",
                font.MeasureText(scroll.TypedAnswer.Substring(0, scroll.TypedAnswer.Length - 1), 0, UWTextLayout.CharacterSpacing) < limit, true);

            UWConversationScroll noFont = new UWConversationScroll(measures);

            noFont.BeginTyping();

            for (int at = 0; at < 80; at++)
                noFont.TryType('i', null);

            ExpectInt(game + "typing: at most 50 characters (babl_ask)", noFont.TypedAnswer.Length, 50);

            scroll.KeepTyped("shak");
            scroll.EndTyping();
            scroll.Compose(font, s_scrollNoAnswers, true);
            Check.Str(game + "typing: closed, the words stay behind the prompt while the partner speaks", scroll.IsTyping + " " + Shown(scroll), "False >shak");
            scroll.BeginTyping();
            scroll.Compose(font, s_scrollNoAnswers, false);
            Check.Str(game + "typing: a new question starts empty under them", Shown(scroll), ">shak|>_");
            scroll.EndTyping();
            scroll.Compose(font, new[] { "Yes." }, false);
            Check.Str(game + "typing: the next answers push them out", Shown(scroll), "1. Yes.");
            scroll.Compose(font, s_scrollNoAnswers, true);
            Check.Str(game + "typing: ... for good", Shown(scroll), string.Empty);
        }

        private static void CheckScrollLook(string game, UWConversationMeasures measures, UWFont font)
        {
            UWConversationScroll scroll = new UWConversationScroll(measures);
            string[] answers = { "Yes." };

            bool Step(int frame, float now, bool released = false, bool held = false, bool key = false)
            {
                bool changed = scroll.StepLook(font, frame, now, released, held, key, () => false);

                scroll.Compose(font, answers, false);

                return changed;
            }

            Check.Bool(game + "look: none at first", scroll.IsLookShown || scroll.StandingText != null, false);
            scroll.Look(font, "You see a sword.", 1, 10f, false);
            scroll.Compose(font, answers, false);
            Check.Str(game + "look: in place of the answers", Shown(scroll) + " " + scroll.StandingText, "You see a sword. You see a sword.");
            Check.Bool(game + "look: still after 1.9 s", !Step(2, 11.9f) && scroll.IsLookShown, true);
            Check.Str(game + "look: over after 2 s, the answers are back", Step(3, 12f) + " " + Shown(scroll), "True 1. Yes.");

            // What is said in one frame stands together, a newline starts a line, the one at the end makes none.
            scroll.Look(font, "You see a book.\n", 4, 20f, false);
            scroll.Look(font, "One\nTwo", 4, 20f, false);
            scroll.Compose(font, answers, false);
            Check.Str(game + "look: said in one frame, with their newlines", Shown(scroll), "You see a book.|One|Two");
            scroll.Look(font, "Another.", 5, 20f, false);
            scroll.Compose(font, answers, false);
            Check.Str(game + "look: a later one takes its place", Shown(scroll), "Another.");

            // A left click cuts it short and is used up; the release of the press that brought it does not.
            Check.Bool(game + "look: a click cuts it short", Step(6, 20.1f, true) && !scroll.IsLookShown, true);
            Check.Bool(game + "look: ... and is used up in that frame alone", scroll.TakesClick(6) && !scroll.TakesClick(7), true);
            scroll.Look(font, "From the menu.", 8, 30f, true);
            Check.Bool(game + "look: the release of the press that brought it does nothing", !Step(9, 30.1f, true) && scroll.IsLookShown, true);
            Check.Bool(game + "look: ... the next one does", Step(10, 30.2f, true) && !scroll.IsLookShown, true);

            // A key as well, but not the one of its own frame (Enter after the count).
            scroll.ShowInput("Move how many? 3");
            scroll.EndInputAsLook(font, 11, 40f, false);
            Check.Bool(game + "look: the answered count stands, its own key and release do not end it",
                !Step(11, 40f, true, false, true) && scroll.IsLookShown && !scroll.IsInputShown, true);
            Check.Str(game + "look: ... alone in the scroll", Shown(scroll), "Move how many? 3");
            Check.Bool(game + "look: ... for its moment", !Step(12, 41.9f) && Step(13, 42f), true);
            scroll.ShowInput("Move how many? 3");
            scroll.EndInputAsLook(font, 14, 50f, false);
            scroll.Look(font, "Too heavy.", 14, 50f, false);
            scroll.Compose(font, answers, false);
            Check.Str(game + "look: what the count brings joins its line", Shown(scroll), "Move how many? 3|Too heavy.");
            Check.Bool(game + "look: a later key ends it, no click is used up", Step(15, 50.1f, false, false, true) && !scroll.IsLookShown
                && !scroll.TakesClick(15), true);
        }

        /// <summary>A text of ten lines, paged as a book read in a conversation.</summary>
        private static void CheckScrollPaging(string game, UWConversationMeasures measures, UWFont font)
        {
            UWConversationScroll scroll = new UWConversationScroll(measures);
            string text = string.Join("\n", LogLines("L", 10));
            int asked = 0;

            bool Step(int frame, bool press, bool released = false, bool held = false)
            {
                bool changed = scroll.StepLook(font, frame, 100f + frame, released, held, false, () =>
                {
                    asked++;

                    return press;
                });

                scroll.Compose(font, s_scrollNoAnswers, false);

                return changed;
            }

            ExpectInt(game + "paging: the scroll holds five lines", measures.AnswersCapacity(font), 5);
            scroll.LookPaged(font, text, 1, 1f, false);
            scroll.Compose(font, s_scrollNoAnswers, false);
            Check.Str(game + "paging: four lines and [MORE]", Shown(scroll), "L1|L2|L3|L4|[MORE]");
            Check.Bool(game + "paging: ... in the ink of [MORE]", scroll.Roles[4] == UWConversationLayout.RoleEnum.Ui
                && scroll.Roles[3] == UWConversationLayout.RoleEnum.Npc, true);
            Check.Bool(game + "paging: the press of its own frame does not page", !Step(1, true) && asked == 0 && scroll.IsLookPaging, true);
            Check.Bool(game + "paging: it waits, however long", !Step(50, false) && scroll.IsLookPaging, true);
            Check.Str(game + "paging: a press brings four more", Step(51, true) + " " + Shown(scroll), "True L5|L6|L7|L8|[MORE]");
            Check.Str(game + "paging: ... then the rest, the scroll full", Step(52, true) + " " + Shown(scroll), "True L6|L7|L8|L9|L10");
            Check.Bool(game + "paging: the button of the last page is still held", !Step(53, true, false, true) && scroll.IsLookPaging, true);
            Check.Bool(game + "paging: ... and its release does not end the text", !Step(54, true, true) && scroll.IsLookShown && !scroll.IsLookPaging, true);
            Check.Bool(game + "paging: the next click does", Step(55, true, true) && !scroll.IsLookShown, true);
            Check.Str(game + "paging: the modern window has the text whole", LookedWhole(measures, font, text), text);
        }

        private static string LookedWhole(UWConversationMeasures measures, UWFont font, string text)
        {
            UWConversationScroll scroll = new UWConversationScroll(measures);

            scroll.LookPaged(font, text, 1, 1f, false);

            return scroll.StandingText;
        }

        /// <summary>What gives way to what.</summary>
        private static void CheckScrollOrder(string game, UWConversationMeasures measures, UWFont font)
        {
            UWConversationScroll scroll = new UWConversationScroll(measures);
            string[] answers = { "Yes." };

            string Now()
            {
                scroll.Compose(font, answers, false);

                return Shown(scroll);
            }

            scroll.Look(font, "A look.", 1, 1f, false);
            scroll.ShowInput("Move how many? 1");
            Check.Str(game + "order: the count takes the look's place", Now() + " " + scroll.IsLookShown + " " + scroll.StandingText, "Move how many? 1 False Move how many? 1");
            scroll.EndInput();
            Check.Str(game + "order: ... and the answers come back", Now(), "1. Yes.");
            scroll.ShowInput(LongText(20));
            Now();
            Check.Bool(game + "order: a long question wraps", scroll.Lines.Count > 1, true);
            scroll.EndInput();
            scroll.Look(font, "Too heavy.", 2, 2f, false);
            Check.Str(game + "order: what its answer says stands for its moment", Now(), "Too heavy.");
            scroll.EndLook();
            scroll.BeginTyping();
            scroll.Look(font, "A look.", 3, 3f, false);
            Now();
            scroll.EndLook();
            Check.Str(game + "order: after a look the answer being typed stands again", Now(), ">_");
            scroll.Clear();
            Check.Str(game + "order: a new conversation finds nothing", Now() + " " + scroll.IsTyping, "1. Yes. False");
        }

        /// <summary>The two scrolls on the 320 x 200 screen, conv_play_menu's regions (0x0F, 1, 0x131, 0x1E) and (0x10, 1, 0xDF,
        /// 0x1E), their rows counted up from the bottom.</summary>
        private static void CheckScrollPlaces(UWFont font)
        {
            foreach (UWConversationMeasures measures in new[] { UWConversationMeasures.Uw1, UWConversationMeasures.Uw2 })
            {
                string game = measures == UWConversationMeasures.Uw1 ? "UW1 " : "UW2 ";

                Check.Str(game + "scroll: its rows from the top, its columns", measures.AnswersTop + "-" + (measures.AnswersTop + measures.AnswersHeight - 1) + " "
                    + measures.AnswerClickLeft + "-" + measures.AnswerClickRight, (199 - 0x1E) + "-" + (199 - 1) + (measures == UWConversationMeasures.Uw1 ? " 15-305" : " 16-223"));
                ExpectInt(game + "parchment: thirteen lines", measures.HistoryCapacity(font), 13);
            }
        }
    }
}
