using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// What the conversation shows is in the engine-free UWConversationView and UWConversationLayout, and
    /// the modern conversation escapes rich text (UWRichText). Pinned with the real font where
    /// the data has it: the
    /// parchment's capacity, Ketchaval's wrap and indent, [MORE] after twelve lines of one text, the pause at every "\m" and "\p", the Count
    /// starting over per text, the modern policy that never pauses, the vine edges' step on a clear
    /// and on a scroll, the trade slots' hit test and the portraits' choice. The answers' scroll has its own group
    /// (ConversationScroll).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckConversationView(DataImport data)
        {
            Check.Group("Conversation view (UWConversationView, UWConversationLayout, UWRichText - cleanup step 5.12)");

            UWFont font = ConversationFont(data, out bool realFont);

            if (font == null)
            {
                Check.Fail("view: a font", "neither FONT5X6P.SYS nor the stand-in");
                return;
            }

            CheckKetchavalWrap(data, font, realFont);

            ExpectInt("layout: the parchment holds thirteen six-pixel lines", UWConversationMeasures.Uw1.HistoryCapacity(font), 13);

            // A newline at the end or two in a row is an empty line, as the original's scroll moves on (Miranda's
            // "@SS1SI10" ends in one, an empty line after each cut line of power); nothing gives none.
            Check.Str("layout: a newline at the end and two in a row give empty lines",
                string.Join("|", UWConversationLayout.WrapWithBreaks(font, "Talorus.\n", UWConversationMeasures.Uw1.HistoryWidth)) + " / "
                + string.Join("|", UWConversationLayout.WrapWithBreaks(font, "A\n\nB", UWConversationMeasures.Uw1.HistoryWidth)) + " / "
                + UWConversationLayout.WrapWithBreaks(font, string.Empty, UWConversationMeasures.Uw1.HistoryWidth).Count,
                "Talorus.| / A||B / 0");

            CheckConversationMore(font);
            CheckVernixArrivesWhole(data, font);
            CheckConversationTrade();
        }

        /// <summary>The conversation's font. The GOG archive the check unpacks carries no FONT*.SYS: then the checks run on a
        /// stand-in of font5x6p's Height, every character 4 pixels wide, and the pixel measures of Ketchaval's lines are left
        /// out (real false).</summary>
        private static UWFont ConversationFont(DataImport data, out bool real)
        {
            UWFont font = data.GameData.Fonts != null ? data.GameData.Fonts.Get(UWFonts.FontType.Normal) : null;

            real = font != null && font.IsLoaded;

            return real ? font : StandInFont();
        }

        /// <summary>A font file of font5x6p's Height (6 rows, one byte each), 128 characters 4 pixels
        /// wide and a 2-pixel space, written to a temporary file and read back.</summary>
        private static UWFont StandInFont()
        {
            const int Height = 6;
            const int Count = 128;
            byte[] data = new byte[12 + (Count * (Height + 1))];

            data[0] = 1;
            data[2] = Height;
            data[4] = 2;
            data[6] = Height;
            data[8] = 1;
            data[10] = 4;

            for (int at = 0; at < Count; at++)
                data[12 + (at * (Height + 1)) + Height] = 4;

            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "uwselfcheck-standin-" + System.Guid.NewGuid().ToString("N") + ".sys");

            try
            {
                System.IO.File.WriteAllBytes(path, data);

                UWFont font = new UWFont(path);

                return font.IsLoaded ? font : null;
            }
            finally
            {
                try
                {
                    System.IO.File.Delete(path);
                }
                catch (System.IO.IOException)
                {
                    // A temporary file left behind is harmless.
                }
            }
        }

        /// <summary>Ketchaval's speech (level 2): the line break after "the Gray tribe." ends the line
        /// and indents " Years ago," by its space; in font5x6p "the last holding of the noble
        /// Goblins," stays on one 159-pixel line.</summary>
        private static void CheckKetchavalWrap(DataImport data, UWFont font, bool realFont)
        {
            string text = null;

            if (data.GameData.Strings != null && data.GameData.Strings.Blocks != null)
            {
                foreach (KeyValuePair<int, UWStringBlock> pair in data.GameData.Strings.Blocks)
                {
                    if (pair.Value == null || pair.Value.Strings == null)
                        continue;

                    foreach (string entry in pair.Value.Strings)
                    {
                        if (entry != null && entry.Contains("Gray tribe.") && entry.Contains("Years ago"))
                        {
                            text = entry;
                            break;
                        }
                    }

                    if (text != null)
                        break;
                }
            }

            if (text == null)
            {
                Check.Fail("Ketchaval: the speech", "not found in the strings");
                return;
            }

            List<string> lines = UWConversationLayout.WrapWithBreaks(font, text.Trim(), UWConversationMeasures.Uw1.HistoryWidth);
            int tribe = lines.FindIndex(line => line.EndsWith("tribe."));

            Check.Bool("Ketchaval: the speech breaks its line after \"tribe.\"", text.Contains("tribe.\n Years ago,"), true);
            Check.Bool("Ketchaval: a line ends at \"tribe.\"", tribe >= 0, true);
            Check.Bool("Ketchaval: the next starts \" Years ago,\" with its space",
                tribe >= 0 && tribe + 1 < lines.Count && lines[tribe + 1].StartsWith(" Years ago,"), true);

            if (!realFont)
            {
                Check.Pass("Ketchaval: the 159-pixel line", "FONT5X6P.SYS not in this data folder, not measured");
                return;
            }

            int goblins = lines.FindIndex(line => line.EndsWith("the last holding of the noble Goblins,"));

            Check.Bool("Ketchaval: \"the last holding of the noble Goblins,\" ends a line", goblins >= 0, true);
            ExpectInt("Ketchaval: ... which is 159 pixels wide",
                goblins >= 0 ? font.MeasureText(lines[goblins], 0, UWTextLayout.CharacterSpacing) : -1, 159);

            int widest = 0;

            foreach (string line in lines)
                widest = System.Math.Max(widest, font.MeasureText(line, 0, UWTextLayout.CharacterSpacing));

            Check.Bool("Ketchaval: no line wider than the parchment's 159", widest <= UWConversationMeasures.Uw1.HistoryWidth, true);
        }

        /// <summary>A report from a player: Vernix's speeches stop after about six sentences. Every string of his
        /// block, through every [MORE] of the classic parchment and in the modern view: no word may go missing.</summary>
        private static void CheckVernixArrivesWhole(DataImport data, UWFont font)
        {
            UWStringBlock block = null;

            if (data.GameData.Strings == null || data.GameData.Strings.Blocks == null || !data.GameData.Strings.Blocks.TryGetValue(VernixStringBlock, out block) || block == null)
            {
                Check.Fail("Vernix: his string block", "not found");

                return;
            }

            int lost = 0;
            string firstLost = string.Empty;

            foreach (string entry in block.Strings)
            {
                if (string.IsNullOrEmpty(entry))
                    continue;

                foreach (bool modern in new[] { false, true })
                {
                    string missing = FirstLostWord(font, entry, modern);

                    if (missing == null)
                        continue;

                    lost++;

                    if (firstLost.Length == 0)
                        firstLost = (modern ? "modern: " : "classic: ") + missing + " in " + entry;
                }
            }

            ExpectInt("Vernix: no word of his speeches is lost " + firstLost, lost, 0);
        }

        private const int VernixStringBlock = 0x0E09;

        /// <summary>Pages through a text as the player's clicks do; the first word that never came, or null.</summary>
        private static string FirstLostWord(UWFont font, string text, bool modern)
        {
            UWConversationView.Policy policy = UWConversationView.Policy.For(UWConversationMeasures.Uw1, font, modern);
            UWConversationView view = ViewOf(new UWConversationSession.Line { IsNpc = true, Text = text });
            List<string> visible = new List<string>();
            List<UWConversationLayout.RoleEnum> roles = new List<UWConversationLayout.RoleEnum>();

            view.Refresh(font, policy);

            // A click pages [MORE] and ends a hold (\P before the partner, a timed \p).
            for (int click = 0; click < 100 && (view.MorePending || view.HoldPending); click++)
            {
                if (view.HoldPending)
                    view.HoldOver();
                else
                    view.ContinueAfterMore();

                view.Refresh(font, policy);
            }

            policy.LinesCapacity = 100000;
            view.VisibleHistory(policy, visible, roles);

            string shown = " " + string.Join(" ", visible) + " ";
            int at = 0;

            foreach (string word in text.Replace("\\m", " ").Replace("\\p", " ").Replace("\n", " ").Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                int found = shown.IndexOf(word, at, System.StringComparison.Ordinal);

                if (found < 0)
                    return word;

                at = found + word.Length;
            }

            return null;
        }

        /// <summary>A text of so many words that it wraps to many lines.</summary>
        private static string LongText(int words)
        {
            List<string> wordList = new List<string>();

            for (int at = 0; at < words; at++)
                wordList.Add("word" + at);

            return string.Join(" ", wordList);
        }

        private static UWConversationView ViewOf(params UWConversationSession.Line[] lines)
        {
            return UWConversationView.Preview(UWConversationMeasures.Uw1, lines, null, "Partner", "Player", UWTexture.TextureTypes.GENHEAD, 0, 0);
        }

        private static void CheckConversationMore(UWFont font)
        {
            UWConversationView.Policy classic = UWConversationView.Policy.For(UWConversationMeasures.Uw1, font, false);
            UWConversationView.Policy modernPolicy = UWConversationView.Policy.For(UWConversationMeasures.Uw1, font, true);
            List<string> visible = new List<string>();
            List<UWConversationLayout.RoleEnum> roles = new List<UWConversationLayout.RoleEnum>();

            // THE HOLDS: npc_say's \P before a partner's line, 0xC8 ticks,
            // and a \p in the text, 0x190 + 0xC8 - both games' scroll_wait, which a key or a click cuts short.
            Check.Bool("hold: both schemes hold before the partner", classic.HoldBeforePartner && modernPolicy.HoldBeforePartner, true);
            UWConversationView held = ViewOf(new UWConversationSession.Line { IsNpc = true, Text = "first\\psecond" });
            held.Refresh(font, classic);
            Check.Str("hold: \\P first, 0xC8 ticks", held.HoldPending + " " + held.HoldSeconds.ToString("F4"),
                "True " + (0xC8 / 256f).ToString("F4"));
            held.HoldOver();
            held.Refresh(font, classic);
            Check.Str("hold: \\p waits 0x258 ticks, no [MORE]", held.HoldPending + " " + held.HoldSeconds.ToString("F4") + " " + held.MorePending,
                "True " + (0x258 / 256f).ToString("F4") + " False");

            // The paging below without the partner's hold: its own checks are above.
            classic.HoldBeforePartner = false;
            modernPolicy.HoldBeforePartner = false;

            Check.Bool("policy: classic pauses for [MORE]", classic.PauseForMore, true);
            Check.Bool("policy: modern does not after a full parchment", modernPolicy.PauseForMore, false);
            Check.Bool("policy: both do at a page mark", classic.PauseAtPageMarks && modernPolicy.PauseAtPageMarks, true);
            ExpectInt("policy: both wrap to the parchment", modernPolicy.WrapWidth, UWConversationMeasures.Uw1.HistoryWidth);

            // One text of twenty lines.
            string longText = LongTextOfLines(font, 20);
            List<string> wrapped = UWConversationLayout.WrapWithBreaks(font, longText, UWConversationMeasures.Uw1.HistoryWidth);

            ExpectInt("[MORE]: the test text wraps to twenty lines", wrapped.Count, 20);

            UWConversationView view = ViewOf(new UWConversationSession.Line { IsNpc = true, Text = longText });

            view.Refresh(font, classic);
            view.VisibleHistory(classic, visible, roles);
            Check.Bool("[MORE]: pending after twelve lines of one text", view.MorePending, true);
            ExpectInt("[MORE]: twelve lines and [MORE] under them", visible.Count, 13);
            Check.Str("[MORE]: the twelfth line above it", visible[11], wrapped[11]);
            Check.Str("[MORE]: the last row is the marker", visible[12], UWMessageLogModel.MoreMarkerText);
            Check.Bool("[MORE]: in the interface's colour role", roles[12] == UWConversationLayout.RoleEnum.Ui, true);
            Check.Bool("[MORE]: the lines in the partner's", roles[0] == UWConversationLayout.RoleEnum.Npc, true);

            view.ContinueAfterMore();
            view.Refresh(font, classic);
            view.VisibleHistory(classic, visible, roles);
            Check.Bool("[MORE]: the click brings the rest", view.MorePending, false);
            ExpectInt("[MORE]: ... the parchment full", visible.Count, 13);
            Check.Str("[MORE]: ... the oldest pushed out at the top", visible[0], wrapped[7]);
            Check.Str("[MORE]: ... the newest at the bottom", visible[12], wrapped[19]);

            // The modern history scrolls: the same text arrives whole.
            UWConversationView modern = ViewOf(new UWConversationSession.Line { IsNpc = true, Text = longText });

            modern.Refresh(font, modernPolicy);
            Check.Bool("modern: no [MORE]", modern.MorePending, false);
            modern.VisibleHistory(modernPolicy, visible, roles);
            Check.Str("modern: everything at once (the modern history wraps the entries itself)", visible[12], wrapped[19]);

            // "\m" and "\p" pause.
            UWConversationView paged = ViewOf(new UWConversationSession.Line { IsNpc = true, Text = "First part.\\m Second part.\\p Third." });

            paged.Refresh(font, classic);
            paged.VisibleHistory(classic, visible, roles);
            Check.Str("\\m: the text pauses after its first part", string.Join("|", visible), "First part.|" + UWMessageLogModel.MoreMarkerText);
            paged.ContinueAfterMore();
            paged.Refresh(font, classic);
            paged.VisibleHistory(classic, visible, roles);
            Check.Str("\\p: ... after its second a hold, no [MORE] (its time, 2026-11-27)", string.Join("|", visible) + "/" + paged.HoldPending,
                "First part.|Second part./True");
            paged.HoldOver();
            paged.Refresh(font, classic);
            paged.VisibleHistory(classic, visible, roles);
            Check.Str("\\m: the last part without a pause", string.Join("|", visible), "First part.|Second part.|Third.");
            Check.Bool("\\m: nothing pending at the end", paged.MorePending, false);

            // The limit counts per text: two texts of eight lines each never pause.
            string eight = LongTextOfLines(font, 8);
            UWConversationView two = ViewOf(
                new UWConversationSession.Line { IsNpc = true, Text = eight },
                new UWConversationSession.Line { IsPlayer = true, Text = eight });

            two.Refresh(font, classic);
            Check.Bool("[MORE]: counted per text - two of eight lines do not pause", two.MorePending, false);
            two.VisibleHistory(classic, visible, roles);
            ExpectInt("[MORE]: ... the parchment shows the last thirteen", visible.Count, 13);
            Check.Bool("[MORE]: ... the player's lines in the player's role", roles[12] == UWConversationLayout.RoleEnum.Player, true);

            // Roles.
            Check.Bool("roles: narrator", UWConversationLayout.RoleOf(new UWConversationSession.Line { Text = "x" })
                == UWConversationLayout.RoleEnum.Narrator, true);
            // The vine edges: one step on a clear, one per line scrolled.
            UWConversationView edges = new UWConversationView(UWConversationMeasures.Uw1);
            int start = edges.EdgeFrame;

            edges.ResetHistory();
            ExpectInt("edges: a cleared parchment is one step", edges.EdgeFrame,
                UWScrollEdgeRules.Advance(start, UWScrollEdgeRules.ConversationFrames));

            int afterClear = edges.EdgeFrame;

            Check.Bool("edges: the first lines are no scroll", edges.RollEdges(new[] { "a", "b" }), false);
            Check.Bool("edges: a line added below is no scroll", edges.RollEdges(new[] { "a", "b", "c" }), false);
            Check.Bool("edges: the top line pushed out is a scroll", edges.RollEdges(new[] { "b", "c", "d" }), true);
            ExpectInt("edges: ... by one step", edges.EdgeFrame,
                UWScrollEdgeRules.Advance(afterClear, UWScrollEdgeRules.ConversationFrames, 1));

            // The modern history's text: page marks gone, rich text escaped.
            Check.Str("modern: page marks dropped", UWConversationLayout.WithoutPageBreaks("Hello\\m world\\p\r\n"), "Hello world");
            Check.Str("B31: angle brackets escaped", UWRichText.Escape("a<b>c</color>"), "a\u2039b\u203Ac\u2039/color\u203A");
            Check.Str("B31: plain text unchanged", UWRichText.Escape("Hello"), "Hello");
            Check.Str("B31: null is empty", UWRichText.Escape(null), string.Empty);
        }

        /// <summary>A text that wraps to exactly lines lines on the parchment.</summary>
        private static string LongTextOfLines(UWFont font, int lines)
        {
            for (int words = 1; words < 400; words++)
            {
                string text = LongText(words);

                if (UWConversationLayout.WrapWithBreaks(font, text, UWConversationMeasures.Uw1.HistoryWidth).Count == lines
                    && UWConversationLayout.WrapWithBreaks(font, LongText(words + 1), UWConversationMeasures.Uw1.HistoryWidth).Count > lines)
                    return text;
            }

            return string.Empty;
        }

        private static void CheckConversationTrade()
        {
            UWConversationView view = new UWConversationView(UWConversationMeasures.Uw1);

            // The trade slots: 17 by 17 from the original's tables, the crosses no button.
            ExpectInt("trade: the partner's first slot", UWConversationLayout.TradeSlotAt(true, 91f, 11f), 0);
            ExpectInt("trade: ... its far corner", UWConversationLayout.TradeSlotAt(true, 107.9f, 27.9f), 0);
            ExpectInt("trade: ... and no further", UWConversationLayout.TradeSlotAt(true, 108f, 11f), -1);
            ExpectInt("trade: the partner's lower right slot on row 29", UWConversationLayout.TradeSlotAt(true, 112f, 29f), 3);
            ExpectInt("trade: the player's first slot", UWConversationLayout.TradeSlotAt(false, 148f, 11f), 0);
            ExpectInt("trade: a cross is no button", UWConversationLayout.TradeSlotAt(true, 88f, 18f), -1);
            Check.Str("trade: a 16 x 16 picture fills the circle", UWConversationLayout.TradeItemPlace((91, 11), 16, 16).ToString(), "(91, 11)");
            Check.Str("trade: a smaller one is centred", UWConversationLayout.TradeItemPlace((91, 11), 8, 10).ToString(), "(95, 14)");
            ExpectInt("trade: no trade, no version", view.TradeVersion, -1);
            Check.Bool("trade: no trade, an empty slot", view.TradeSlotOf(true, 0).Item == null && !view.TradeSlotOf(true, 0).Marked, true);

            // The portraits.
            UWConversationLayout.PartnerPortrait(5, null, out UWTexture.TextureTypes type, out int index);
            Check.Bool("portrait: a named character from CHARHEAD", type == UWTexture.TextureTypes.CHARHEAD && index == 4, true);
            UWConversationLayout.PartnerPortrait(29, null, out type, out index);
            Check.Bool("portrait: the others from GENHEAD", type == UWTexture.TextureTypes.GENHEAD && index == 0, true);
            ExpectInt("portrait: the first body, a man, the first head", UWConversationLayout.PlayerPortrait(0, false), 0);

            // The names run to the screen's edge.
            ExpectInt("names: the partner's room", UWConversationLayout.NameRoom(UWClassicLayout.Conversation.NpcNameLeft), 272);
        }
    }
}
