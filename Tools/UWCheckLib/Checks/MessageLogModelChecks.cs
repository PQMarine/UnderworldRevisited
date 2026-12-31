using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The message log of both schemes reads UWMessageLogModel - the
    /// paging of long texts by the shown scroll's lines (the classic box's four new
    /// lines and [MORE], the modern scroll's two to eight), the [MORE] row kept free, the one
    /// blink rate of 0.4 s, the LineWidth the lines are wrapped and drawn at, the colour codes and
    /// the rolling edges. Data-free: font5x6p's stand-in (six rows, characters 4 pixels Wide).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckMessageLogModel()
        {
            Check.Group("Message log model (UWMessageLogModel - cleanup step 5.7)");

            UWFont font = StandInFont();

            if (font == null)
            {
                Check.Fail("log: a font", "the stand-in could not be read");
                return;
            }

            CheckLogBlink();
            CheckLogFinalPiece();
            CheckLogCapacity(font);
            CheckLogPaging();
            CheckLogShown(font);
            CheckLogWrapWidth(font);
            CheckLogColours(font);
            CheckLogFade();
        }

        /// <summary>The modern box's fade (GitHub issue 18): never at 0, whole until the time is up,
        /// gone a second later; the stepper walks the choices and puts a value off the list on its nearest.</summary>
        private static void CheckLogFade()
        {
            string A(float age, int after) => UWMessageLogModel.LineAlpha(age, after).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

            Check.Str("fade: never, before, at, half way, after (10 s)",
                A(100f, 0) + " " + A(9f, 10) + " " + A(10f, 10) + " " + A(10.5f, 10) + " " + A(11.5f, 10), "1 1 1 0.5 0");
            Check.Str("fade: the stepper from never up, from 60 up, from 10 down, 7 to its nearest, 0 down",
                UWMessageLogModel.StepFade(0, 1) + " " + UWMessageLogModel.StepFade(60, 1) + " " + UWMessageLogModel.StepFade(10, -1) + " "
                + UWMessageLogModel.StepFade(7, 0) + " " + UWMessageLogModel.StepFade(0, -1), "5 60 5 5 0");
        }

        private static void CheckLogBlink()
        {
            Check.Bool("blink: 0.4 s on, 0.4 s off", UWMessageLogModel.CursorBlinkSeconds == 0.4f, true);
            Check.Bool("blink: on at the start", UWMessageLogModel.IsCursorOn(0f), true);
            Check.Bool("blink: still on at 0.39 s", UWMessageLogModel.IsCursorOn(0.39f), true);
            Check.Bool("blink: off at 0.4 s", UWMessageLogModel.IsCursorOn(0.4f), false);
            Check.Bool("blink: still off at 0.79 s", UWMessageLogModel.IsCursorOn(0.79f), false);
            Check.Bool("blink: on again at 0.8 s", UWMessageLogModel.IsCursorOn(0.8f), true);

            bool alternates = true;

            for (int phase = 0; phase < 40; phase++)
            {
                if (UWMessageLogModel.IsCursorOn(0.2f + (phase * 0.4f)) != (phase % 2 == 0))
                    alternates = false;
            }

            Check.Bool("blink: every 0.4 s the other state, for 16 s", alternates, true);
        }

        private static void CheckLogCapacity(UWFont font)
        {
            ExpectInt("capacity: the classic box's 30 rows hold five six-pixel lines",
                UWMessageLogModel.CapacityOf(font, UWClassicLayout.MessageLog.Height), 5);
            ExpectInt("capacity: five without a font", UWMessageLogModel.CapacityOf(null, UWClassicLayout.MessageLog.Height), 5);
            ExpectInt("[MORE]: the classic box keeps four lines above it", UWMessageLogModel.LinesAboveMore(5), 4);
            ExpectInt("[MORE]: ... in its fifth row", UWMessageLogModel.MoreRow(5), 4);
            ExpectInt("[MORE]: the smallest modern scroll keeps one", UWMessageLogModel.LinesAboveMore(2), 1);
            ExpectInt("[MORE]: ... in its second row", UWMessageLogModel.MoreRow(2), 1);
            ExpectInt("[MORE]: the largest modern scroll keeps seven", UWMessageLogModel.LinesAboveMore(8), 7);
            ExpectInt("[MORE]: ... in its eighth row", UWMessageLogModel.MoreRow(8), 7);
            Check.Str("[MORE]: the marker", UWMessageLogModel.MoreMarkerText, "[MORE]");
        }

        private static List<string> LogLines(string prefix, int count)
        {
            List<string> lines = new List<string>();

            for (int at = 1; at <= count; at++)
                lines.Add(prefix + at);

            return lines;
        }

        private static string JoinLog(List<string> lines)
        {
            return string.Join("|", lines);
        }

        /// <summary>Two old lines in the box and a text of eleven lines, paged at one capacity; returns
        /// what the box held after each page.</summary>
        private static List<string> PageThrough(int[] capacities, List<string> printed, out List<bool> scrolled)
        {
            List<string> pending = LogLines("L", 11);
            List<string> shown = new List<string>();
            List<string> pages = new List<string>();
            int page = 0;

            scrolled = new List<bool>();

            do
            {
                int capacity = capacities[System.Math.Min(page, capacities.Length - 1)];

                scrolled.Add(ShowPage(printed, pending, capacity, shown));
                pages.Add(JoinLog(shown) + (pending.Count > 0 ? " [MORE]" : string.Empty));
                page++;
            }
            while (pending.Count > 0 && page < 20);

            return pages;
        }

        /// <summary>A page taken into the printed lines, and what the box shows of them then: its last lines, one less while
        /// [MORE] stands. True when more was printed than the box holds.</summary>
        private static bool ShowPage(List<string> printed, List<string> pending, int capacity, List<string> shown, string text = null)
        {
            UWMessageLogModel.TakePage(pending, capacity, text, printed);

            int show = pending.Count > 0 ? UWMessageLogModel.LinesAboveMore(capacity) : capacity;

            shown.Clear();
            shown.AddRange(printed.GetRange(System.Math.Max(0, printed.Count - show), System.Math.Min(show, printed.Count)));

            return printed.Count > capacity;
        }

        /// <summary>scroll_print's last piece and the last line it lets pass without [MORE].</summary>
        private static void CheckLogFinalPiece()
        {
            string shortText = "Short text.";
            string longText = new string('a', 30) + " " + new string('b', 30) + " " + new string('c', 30) + " -End";

            ExpectInt("last piece: a short text is all one piece", UWMessageLogModel.FinalPieceStart(shortText), 0);
            // 49 characters cut at their last space (30), then 49 more from there cut at 61 (the space goes on): the rest from 61.
            ExpectInt("last piece: a long text's last piece begins after the 49-character cuts", UWMessageLogModel.FinalPieceStart(longText), 61);
            ExpectInt("last piece: a newline inside the last piece starts it anew",
                UWMessageLogModel.FinalPieceStart("one\ntwo\n"), 4);
            Check.Bool("last piece: the last line joins the page when it starts in the last piece",
                UWMessageLogModel.LastLineJoinsPage(longText, "-End"), true);
            Check.Bool("last piece: ... not when the last piece began before the line",
                UWMessageLogModel.LastLineJoinsPage(longText, new string('b', 30) + " " + new string('c', 30) + " -End"), false);
        }

        private static void CheckLogPaging()
        {
            // The classic box: four new lines and [MORE] per page, the old lines scrolling up.
            List<string> pages = PageThrough(new[] { 5 }, new List<string> { "o1", "o2" }, out List<bool> scrolledPerPage);

            ExpectInt("paging, classic 5: three pages for eleven lines", pages.Count, 3);
            Check.Str("paging, classic 5: page 1, four new lines and [MORE]", pages[0], "L1|L2|L3|L4 [MORE]");
            Check.Bool("paging, classic 5: page 1 pushed the old lines out (the scroll moved)", scrolledPerPage[0], true);
            Check.Str("paging, classic 5: page 2", pages[1], "L5|L6|L7|L8 [MORE]");
            Check.Str("paging, classic 5: the last page fills all five lines", pages[2], "L7|L8|L9|L10|L11");

            // The modern scroll at its smallest and largest size.
            pages = PageThrough(new[] { 2 }, new List<string> { "o1", "o2" }, out scrolledPerPage);
            ExpectInt("paging, modern 2: one new line per page", pages.Count, 11);
            Check.Str("paging, modern 2: page 1", pages[0], "L1 [MORE]");
            Check.Str("paging, modern 2: page 2", pages[1], "L2 [MORE]");
            Check.Str("paging, modern 2: the last page", pages[10], "L10|L11");

            pages = PageThrough(new[] { 8 }, new List<string> { "o1", "o2" }, out scrolledPerPage);
            ExpectInt("paging, modern 8: two pages", pages.Count, 2);
            Check.Str("paging, modern 8: page 1, seven new lines and [MORE]", pages[0], "L1|L2|L3|L4|L5|L6|L7 [MORE]");
            Check.Str("paging, modern 8: the last page fills all eight lines", pages[1], "L4|L5|L6|L7|L8|L9|L10|L11");

            // A short text stays below the old lines without a page and without a scroll.
            List<string> printed = new List<string> { "o1", "o2" };
            List<string> pending = new List<string> { "L1", "L2" };
            List<string> shown = new List<string>();
            bool scrolled = ShowPage(printed, pending, 5, shown);

            Check.Str("paging: a short text below the old lines", JoinLog(shown), "o1|o2|L1|L2");
            Check.Bool("paging: ... nothing pending", pending.Count == 0, true);
            Check.Bool("paging: ... the scroll did not move", scrolled, false);

            // THE LAST LINE JOINS THE PAGE: a short text, one piece, wrapped to five lines -
            // its fifth starts in the last piece and passes with the first page; without the text it waits for [MORE].
            List<string> joinShown = new List<string>();
            List<string> joinPending = new List<string> { "aa", "bb", "cc", "dd", "ee" };
            ShowPage(new List<string>(), joinPending, 5, joinShown, "aa bb cc dd ee");
            Check.Str("paging: the last line in the last piece joins the page", JoinLog(joinShown) + "/" + joinPending.Count, "aa|bb|cc|dd|ee/0");
            joinPending = new List<string> { "aa", "bb", "cc", "dd", "ee" };
            ShowPage(new List<string>(), joinPending, 5, joinShown);
            Check.Int("paging: ... without the text it waits", joinPending.Count, 1);

            // Leading lines count as printed: a long text pushes them out without a confirmation.
            pages = PageThrough(new[] { 5 }, new List<string> { "look", "You read the scroll..." }, out scrolledPerPage);
            Check.Str("paging: the leading lines pushed out by the first page", pages[0], "L1|L2|L3|L4 [MORE]");

            // Shift+F2 between pages: each page follows the scroll shown at that moment.
            pages = PageThrough(new[] { 5, 2, 8 }, new List<string>(), out scrolledPerPage);
            ExpectInt("paging, scheme switch: three pages", pages.Count, 3);
            Check.Str("paging, scheme switch: classic page", pages[0], "L1|L2|L3|L4 [MORE]");
            Check.Str("paging, scheme switch: then the 2-line scroll, one line", pages[1], "L5 [MORE]");
            Check.Str("paging, scheme switch: then the 8-line scroll, the rest", pages[2], "L4|L5|L6|L7|L8|L9|L10|L11");
        }

        private static void CheckLogShown(UWFont font)
        {
            const int LineWidth = UWClassicLayout.MessageLog.Width;
            UWMessageLogModel model = new UWMessageLogModel();

            // The classic box while [MORE] waits: the four lines the page left, [MORE] in the fifth row.
            Check.Bool("shown: the first update draws", model.Update(font, LogLines("L", 4), LineWidth, 5, true, false), true);
            Check.Str("shown, classic waiting: the four lines", JoinLog(new List<string>(model.ShownLines)), "L1|L2|L3|L4");
            Check.Bool("shown, classic waiting: [MORE]", model.MoreShown, true);
            ExpectInt("shown, classic waiting: [MORE] in row 4", model.MoreRowShown, 4);

            // More lines than room while waiting: the newest kept, [MORE]'s row stays free.
            model.Update(font, LogLines("L", 6), LineWidth, 5, true, false);
            Check.Str("shown, waiting: the newest above [MORE]", JoinLog(new List<string>(model.ShownLines)), "L3|L4|L5|L6");

            // Not waiting: as many as fit, the newest.
            model.Update(font, LogLines("L", 7), LineWidth, 5, false, false);
            Check.Str("shown: the newest five", JoinLog(new List<string>(model.ShownLines)), "L3|L4|L5|L6|L7");
            Check.Bool("shown: no [MORE]", model.MoreShown, false);

            // The modern scroll at four lines while waiting: three lines and [MORE] in the fourth row.
            UWMessageLogModel modern = new UWMessageLogModel();

            modern.Update(font, LogLines("L", 3), LineWidth, 4, true, false);
            Check.Str("shown, modern 4 waiting: three lines", JoinLog(new List<string>(modern.ShownLines)), "L1|L2|L3");
            ExpectInt("shown, modern 4 waiting: [MORE] in row 3", modern.MoreRowShown, 3);

            // Empty messages stay empty lines, a line break inside a message splits it.
            modern.Update(font, new List<string> { "a", string.Empty, "b\nc" }, LineWidth, 8, false, false);
            Check.Str("shown: an empty message is an empty line, a break splits", JoinLog(new List<string>(modern.ShownLines)), "a||b|c");

            // Same input, nothing to draw; the input box alone redraws without turning the edges.
            UWMessageLogModel edges = new UWMessageLogModel();
            List<string> messages = LogLines("m", 5);

            edges.Update(font, messages, LineWidth, 5, false, false);
            Check.Bool("key: the same messages change nothing", edges.Update(font, messages, LineWidth, 5, false, false), false);
            Check.Bool("key: the input box blinking on redraws", edges.Update(font, messages, LineWidth, 5, false, true), true);
            Check.Bool("key: ... with the box", edges.CursorOn, true);
            ExpectInt("edges: the blink does not turn them", edges.EdgeFrame, 0);

            messages.Add("m6");
            edges.Update(font, messages, LineWidth, 5, false, false);
            ExpectInt("edges: one line out at the top, one frame", edges.EdgeFrame, 1);

            messages.Add("m7");
            messages.Add("m8");
            edges.Update(font, messages, LineWidth, 5, false, false);
            ExpectInt("edges: two lines, two frames", edges.EdgeFrame, 3);
            ExpectInt("edges: ... the scroll counted", edges.Scrolled, 2);

            messages.Add("m9");
            messages.Add("m10");
            edges.Update(font, messages, LineWidth, 5, false, false);
            ExpectInt("edges: the loop of five wraps", edges.EdgeFrame, 0);

            // COUNTED BY THE LINES SAID (scroll_up per new line in a full box): the same line again turns them,
            // a box filling up does not, a wiped box starts empty.
            UWMessageLogModel saidLog = new UWMessageLogModel();
            List<string> same = new List<string>();
            long said = 0;

            for (int at = 0; at < 5; at++)
            {
                same.Add("same");
                said++;
            }

            saidLog.Update(font, same, LineWidth, 5, false, false, said, 0);
            ExpectInt("edges by count: filling the box turns nothing", saidLog.EdgeFrame, 0);
            same.RemoveAt(0);
            same.Add("same");
            said++;
            saidLog.Update(font, same, LineWidth, 5, false, false, said, 0);
            ExpectInt("edges by count: the same line again turns them once", saidLog.EdgeFrame, 1);
            same.Clear();
            same.Add("new");
            said++;
            saidLog.Update(font, same, LineWidth, 5, false, false, said, 1);
            ExpectInt("edges by count: a line into a wiped box turns nothing", saidLog.EdgeFrame, 1);

            edges.Invalidate();
            Check.Bool("edges: hidden and shown again redraws", edges.Update(font, messages, LineWidth, 5, false, false), true);
            ExpectInt("edges: ... without turning", edges.EdgeFrame, 0);
        }

        private static void CheckLogWrapWidth(UWFont font)
        {
            const int Paper = UWClassicLayout.MessageLog.Width;
            const int Wide = 40;

            // A line wider than the original's Paper but not than Classic Wide's.
            string line = "word";

            while (font.MeasureText(line, 0, UWTextLayout.CharacterSpacing) <= Paper + 10)
                line += " word";

            UWMessageLogModel model = new UWMessageLogModel();

            model.Update(font, new List<string> { line }, Paper + Wide, 5, false, false);
            ExpectInt("B27: the wide paper keeps the line whole", model.ShownLines.Count, 1);
            ExpectInt("B27: drawn as wide as it was wrapped", model.Width, Paper + Wide);

            int widest = 0;

            foreach (string shown in model.ShownLines)
                widest = System.Math.Max(widest, font.MeasureText(shown, 0, UWTextLayout.CharacterSpacing));

            Check.Bool("B27: the line is wider than the original's paper", widest > Paper, true);
            Check.Bool("B27: ... and fits the width it is drawn at", widest <= model.Width, true);

            model.Update(font, new List<string> { line }, Paper, 5, false, false);
            ExpectInt("wrap: the original's paper wraps it to two lines", model.ShownLines.Count, 2);
            Check.Bool("wrap: ... each fitting", font.MeasureText(model.ShownLines[0], 0, UWTextLayout.CharacterSpacing) <= Paper
                && font.MeasureText(model.ShownLines[1], 0, UWTextLayout.CharacterSpacing) <= Paper, true);

            // The paging wrap counts a line of spaces as empty, as the box's paging always did.
            List<string> paged = UWMessageLogModel.WrapForPaging(font, "a\n   \nb", Paper);

            ExpectInt("wrap for paging: three lines", paged.Count, 3);
            Check.Str("wrap for paging: the line of spaces empty", paged[1], string.Empty);
        }

        private static void CheckLogColours(UWFont font)
        {
            ExpectInt("colours: seven codes", UWMessageLogModel.ColourCodeCount, 7);
            ExpectInt("colours: 0 the usual brown (46)", UWMessageLogModel.ColourIndices[0], 46);
            ExpectInt("colours: 4 the red of \"Save Game Failed.\" (180)", UWMessageLogModel.ColourIndices[4], 180);
            ExpectInt("colours: 6 the green of \"Save Game Succeeded.\" (212)", UWMessageLogModel.ColourIndices[6], 212);
            ExpectInt("colours: \\6 switches to green", UWMessageLogModel.ColourCodeAfter("\\6Save Game Succeeded.", 0), 6);
            ExpectInt("colours: \\4 to red", UWMessageLogModel.ColourCodeAfter("\\4Save Game Failed.", 0), 4);
            ExpectInt("colours: \\0 back to brown", UWMessageLogModel.ColourCodeAfter("\\6Save Game Succeeded.\\0", 0), 0);
            ExpectInt("colours: \\9 changes nothing", UWMessageLogModel.ColourCodeAfter("\\9text", 4), 4);

            List<string> prompt = new List<string> { "Saving.", "\\6     Please enter a save file description:", "my save" };

            Check.Seq("colours: the name prompt's green holds into the typed line",
                UWMessageLogModel.LineColourCodesOf(prompt), new[] { 0, 0, 6 });

            UWMessageLogModel model = new UWMessageLogModel();

            model.Update(font, prompt, UWClassicLayout.MessageLog.Width, 5, false, true);
            Check.Seq("colours: the model's line codes", new List<int>(model.LineColourCodes).ToArray(), new[] { 0, 0, 6 });

            // The rule is the raster's: each line's starting colour as UWTextRaster reports it.
            UWColor32[] table = new UWColor32[UWMessageLogModel.ColourCodeCount];

            for (int at = 0; at < table.Length; at++)
                table[at] = new UWColor32((byte)(10 + at), 0, 0, 255);

            List<string> lines = new List<string> { "\\4red", "still red\\9", "\\6green", "\\0brown", "brown" };
            List<UWColor32> raster = new List<UWColor32>();

            UWTextRaster.Render(font, lines, 200, table, UWTextRaster.ColoursEnum.Codes, false, false, raster);

            int[] codes = UWMessageLogModel.LineColourCodesOf(lines);
            int[] rasterCodes = new int[raster.Count];

            for (int at = 0; at < rasterCodes.Length; at++)
                rasterCodes[at] = raster[at].R - 10;

            Check.Seq("colours: the line codes are the raster's", codes, rasterCodes);
            Check.Seq("colours: ... across lines", codes, new[] { 0, 4, 4, 6, 0 });

            UWColor32[] fallback = UWMessageLogModel.ColourTable(null, UWGame.Uw1, out bool fromPalette);

            Check.Bool("colours: no palette, the fallback table", fromPalette, false);
            Check.Bool("colours: ... #3D1C08 for every code", fallback.Length == 7 && fallback[0].R == 61 && fallback[0].G == 28
                && fallback[0].B == 8 && fallback[6].R == 61, true);
        }
    }
}
