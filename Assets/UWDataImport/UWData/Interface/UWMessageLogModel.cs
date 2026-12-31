#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE MESSAGE LOG AS BOTH SCHEMES SHOW IT: which lines the scroll
    /// shows (wrapped, the newest kept), the colour code in effect at each line's start, the [MORE]
    /// row, the rolling edges' frame, the input box's blink and the paging of a long text. The classic
    /// box (UWHudMessageLog) and the modern scroll (UWModernScroll) share it.
    /// Engine-free: the renderers hand in the
    /// messages (UWMessageLog.Lines), the width and lines of the scroll they draw and the time,
    /// and draw what comes back.
    ///
    /// ONE [MORE] POLICY: a long text pages by what the
    /// SHOWN scroll holds, its lines less one for the [MORE] row - the classic box its five (four new
    /// lines and [MORE]), the modern scroll its configured size (two to eight lines, four
    /// in the Classic Wide preset). While [MORE] waits, its row (the scroll's last) stays free of text.
    /// The capacity is asked again for every page, so a scheme switch (Shift+F2) in the middle of a
    /// text pages the rest by the scroll now shown.
    ///
    /// ONE BLINK RULE: the input box is on for 0.4 s and off for 0.4 s in both schemes.
    /// The original counts passes of its input loop instead of time: the box is drawn while the counter
    /// stands at 2000 to 3999, cleared at 4000 and the counter starts over (the scroll's answer input,
    /// uw1/src/ui/SCROLLIO.C:538-557 of UnderworldExhumed), so its speed hangs on the CPU; recorded in
    /// Docs/DEVIATIONS.md, Rules.
    ///
    /// ONE INSTANCE PER SCROLL: the edges' frame is counted per scroll as dseg_5c99_A94 counts it in
    /// the original (UWScrollEdgeRules) - one step per line that left the top, never reset.
    /// </summary>
    public sealed class UWMessageLogModel
    {
        /// <summary>The hint that more of a text is pending. Not in the game data - in the original it
        /// comes from the program: white, in square brackets.
        /// It is a text id (msg.scroll.more).
        /// </summary>
        public static string MoreMarkerText => UWText.T("msg.scroll.more");

        /// <summary>How long the input box is on, and then off (decision 17, see the class comment).
        /// </summary>
        public const float CursorBlinkSeconds = 0.4f;

        /// <summary>The choices of the modern message box's fade (UWUserData.ModernMessageFade, GitHub issue 18):
        /// never, then seconds after a line was written.</summary>
        public static readonly int[] FadeChoices = { 0, 5, 10, 20, 30, 60 };

        /// <summary>How long a line takes to fade out once its time is up.</summary>
        public const float FadeOutSeconds = 1f;

        /// <summary>How visible a line of the modern box is, fadeAfter seconds (0 = never) after which it fades
        /// and age seconds after it was written: whole until then, nothing FadeOutSeconds later.</summary>
        public static float LineAlpha(float age, int fadeAfter)
        {
            if (fadeAfter <= 0 || age <= fadeAfter)
                return 1f;

            float left = 1f - ((age - fadeAfter) / FadeOutSeconds);

            return left <= 0f ? 0f : left;
        }

        /// <summary>The fade choice one step from current (a value off the list goes to its nearest).</summary>
        public static int StepFade(int current, int step)
        {
            int at = 0;

            for (int index = 0; index < FadeChoices.Length; index++)
            {
                if (Math.Abs(FadeChoices[index] - current) < Math.Abs(FadeChoices[at] - current))
                    at = index;
            }

            at = Math.Max(0, Math.Min(FadeChoices.Length - 1, at + step));

            return FadeChoices[at];
        }

        /// <summary>The classic box's lines while no font is loaded: its 30 rows over font5x6p's six
        /// (UWTextLayout.LineSpacing).</summary>
        public const int FallbackCapacity = 5;

        /// <summary>
        /// The text colours of the message box by colour code 0 to 6, as palette indices.
        /// UW.EXE has no table for them: the message scroll print routine (seg043_37F0_4BF, called
        /// from WriteMultipleStringsToMessageScroll_seg043_37F0_2EA) compares the character after a
        /// backslash and writes a fixed byte into the font colour for each code (GOG build: the
        /// immediate values at file 0x3976D-0x397AF). Codes 7 to 9 do not exist
        /// in uw1 and leave the colour unchanged (UWTextRaster ignores codes beyond the table).
        /// 0 is the usual brown (index 46 = 3C 28 20, also the default at DS:0A73; the fallback colour,
        /// 3D 1C 08, is only used while no palette is loaded), 4 the red of
        /// "Save Game Failed.", 6 the green of "Save Game Succeeded." and of the name prompt, as in
        /// the original. Code 3 (96) is also the colour of
        /// [MORE].
        /// </summary>
        public static readonly int[] ColourIndices = UWClassicLayout.MessageLog.ColourIndices;

        /// <summary>The number of colour codes the log knows (0 to 6).</summary>
        public static int ColourCodeCount => ColourIndices.Length;

        // ------------------------------------------------- the rules

        /// <summary>Whether the input box is drawn at this time (seconds of the unscaled clock): on
        /// for CursorBlinkSeconds, off for as long, starting on.</summary>
        public static bool IsCursorOn(float seconds)
        {
            return ((int)(seconds / CursorBlinkSeconds) & 1) == 0;
        }

        /// <summary>How many lines fit into a box height rows tall: computed from the font, not
        /// hard-coded (the classic box: 30 rows, five lines).</summary>
        public static int CapacityOf(UWFont font, int height)
        {
            if (font == null || font.Height <= 0)
                return FallbackCapacity;

            return Math.Max(1, (height + UWTextLayout.LineSpacing) / (font.Height + UWTextLayout.LineSpacing));
        }

        /// <summary>The lines above [MORE] while it waits - also the new lines a page brings.</summary>
        public static int LinesAboveMore(int capacity)
        {
            return Math.Max(1, capacity - 1);
        }

        /// <summary>scroll_print's pieces: at most this many characters, cut at the last space in them.</summary>
        public const int PrintPieceLength = 0x31;

        /// <summary>
        /// Where the text's last piece begins, the one scroll_print3 prints with flag 0 (uw2 ui/SCROLL.C): scroll_print cuts
        /// the text into pieces of at most 49 characters at their last space and passes 1 for all but the last; scroll_print1
        /// passes 1 for a piece followed by more text at a backslash escape, scroll_print2 for every piece ended by a newline
        /// that is not the text's last character.
        /// </summary>
        public static int FinalPieceStart(string text)
        {
            if (string.IsNullOrEmpty(text))
                return 0;

            int at = 0;
            int remaining = text.Length;

            while (remaining > PrintPieceLength)
            {
                int space = text.LastIndexOf(' ', at + PrintPieceLength - 1, PrintPieceLength);
                int length = space < 0 ? PrintPieceLength : System.Math.Max(1, space - at);

                at += length;
                remaining -= length;
            }

            int newline = text.Length >= 2 ? text.LastIndexOf('\n', text.Length - 2) : -1;

            if (newline + 1 > at)
                at = newline + 1;

            int escape = text.LastIndexOf('\\');

            if (escape > at)
                at = escape;

            return at;
        }

        /// <summary>
        /// WHETHER A PAGE TAKES THE TEXT'S LAST LINE AS A FIFTH (in the original, Devrow's letter in a
        /// conversation pages once, four lines and [MORE], then five). scroll_print3 scrolls while
        /// start_line - flag is not negative: after [MORE] the budget lets four lines pass, and a line begun in the last piece
        /// (flag 0) one more - so the last line joins the page when it is the only one left and starts in that piece.
        /// </summary>
        public static bool LastLineJoinsPage(string? text, string lastLine)
        {
            if (string.IsNullOrEmpty(text) || lastLine == null)
                return false;

            string line = lastLine.Trim();
            int start = line.Length == 0 ? text.Length : text.TrimEnd().LastIndexOf(line, System.StringComparison.Ordinal);

            return start >= 0 && start >= FinalPieceStart(text);
        }

        /// <summary>The row [MORE] is drawn in, counted from the top: the scroll's last.</summary>
        public static int MoreRow(int capacity)
        {
            return Math.Max(0, capacity - 1);
        }

        /// <summary>
        /// Wraps text the way the scroll would show it, for everything that needs to know how many
        /// lines a text occupies - the paging of long texts (TakePage). A line of nothing but
        /// spaces counts as an empty line here; the scroll's own wrap (Update) keeps such a line as it
        /// is - both draw nothing, the strings differ.
        /// </summary>
        public static List<string> WrapForPaging(UWFont font, string text, int width)
        {
            List<string> lines = new List<string>();

            if (font == null || string.IsNullOrEmpty(text))
                return lines;

            foreach (string line in text.Split('\n'))
            {
                if (string.IsNullOrEmpty(line.Trim()))
                {
                    lines.Add(string.Empty);
                    continue;
                }

                lines.AddRange(UWTextLayout.WrapText(font, line, width));
            }

            return lines;
        }

        /// <summary>
        /// The next page of a long text: its lines move from pending to page - LinesAboveMore of them (four in the classic
        /// box), and the older lines scroll away above. In the original, after confirming, the
        /// third line is at the very top again (the Lakshi letter).
        ///
        /// THE LAST LINE JOINS THE PAGE (LastLineJoinsPage, scroll_print3's flag 0; uw1 SCROLLIO.C:325 is the same): with
        /// text, the one line left that starts in the text's last piece passes without another [MORE].
        ///
        /// capacity is the lines of the scroll shown now: asked per page, so the page follows a scheme switch.
        /// </summary>
        public static void TakePage(List<string> pending, int capacity, string? text, List<string> page)
        {
            int take = Math.Min(LinesAboveMore(capacity), pending.Count);

            if (pending.Count == take + 1 && LastLineJoinsPage(text, pending[take]))
                take++;

            page.AddRange(pending.GetRange(0, take));
            pending.RemoveRange(0, take);
        }

        /// <summary>The colour code in effect after a line, starting from code: a backslash and a
        /// digit switch to that code, a digit beyond the table leaves it (UWTextRaster draws the same).
        /// </summary>
        public static int ColourCodeAfter(string line, int code)
        {
            for (int at = 0; line != null && at < line.Length; at++)
            {
                if (!UWFont.IsColourCode(line, at))
                    continue;

                int digit = line[at + 1] - '0';

                if (digit < ColourCodeCount)
                    code = digit;

                at++;
            }

            return code;
        }

        /// <summary>The colour code at each line's start, the first line starting at 0 and a code
        /// holding across lines ("\6     Please enter a save file description:" also colours the
        /// typed line below it).</summary>
        public static int[] LineColourCodesOf(IReadOnlyList<string>? lines)
        {
            if (lines == null)
                return new int[0];

            int[] codes = new int[lines.Count];
            int code = 0;

            for (int at = 0; at < codes.Length; at++)
            {
                codes[at] = code;
                code = ColourCodeAfter(lines[at], code);
            }

            return codes;
        }

        /// <summary>The palette indices of the colour codes for a game: the second game's log has its own (font_color and
        /// spec_col, UWClassicLayoutUw2.MessageLog.ColourIndices).</summary>
        public static int[] ColourIndicesOf(UWGame game)
        {
            return game == UWGame.Uw2 ? UWClassicLayoutUw2.MessageLog.ColourIndices : ColourIndices;
        }

        /// <summary>The log's colours by code from palette 0, or - while no palette is loaded - the
        /// fallback colour for every code (fromPalette false: such a table is not to be kept).
        /// </summary>
        public static UWColor32[] ColourTable(UWPalettes palettes, UWGame game, out bool fromPalette)
        {
            int[] indices = ColourIndicesOf(game);
            UWColor32[] table = new UWColor32[indices.Length];
            UWPalette? palette = palettes != null ? palettes.GetPalette(0) : null;

            fromPalette = palettes != null;

            for (int at = 0; at < table.Length; at++)
            {
                if (!fromPalette)
                {
                    table[at] = UWClassicLayout.MessageLog.FallbackColour;
                    continue;
                }

                if (palette == null)
                {
                    table[at] = new UWColor32(255, 255, 255, 255);
                    continue;
                }

                UWColor32 colour = palette.GetUWColor(indices[at]);

                table[at] = new UWColor32(colour.R, colour.G, colour.B, 255);
            }

            return table;
        }

        // ------------------------------------------------- one scroll

        private string? _key;

        private List<string> _shown = new List<string>();

        private int[] _lineColourCodes = new int[0];

        /// <summary>The lines the scroll shows, oldest first; empty lines stay empty.</summary>
        public IReadOnlyList<string> ShownLines => _shown;

        /// <summary>The colour code at the start of each shown line (LineColourCodesOf).</summary>
        public IReadOnlyList<int> LineColourCodes => _lineColourCodes;

        /// <summary>The width the lines were wrapped to - the width to draw them at (B27: the modern
        /// scroll wrapped wider than it drew in Classic Wide).</summary>
        public int Width { get; private set; }

        /// <summary>The lines the scroll holds.</summary>
        public int Capacity { get; private set; }

        /// <summary>[MORE] is shown, in MoreRowShown.</summary>
        public bool MoreShown { get; private set; }

        public int MoreRowShown => MoreRow(Capacity);

        /// <summary>The input box behind the last line is drawn.</summary>
        public bool CursorOn { get; private set; }

        /// <summary>The rolling edges' frame (UWScrollEdgeRules.GetMainLeftImage/GetMainRightImage).
        /// </summary>
        public int EdgeFrame { get; private set; }

        /// <summary>How many lines the last change scrolled the text up (the edges turned as many
        /// frames).</summary>
        public int Scrolled { get; private set; }

        /// <summary>
        /// The scroll's state for these messages. Returns false - and changes nothing - while the
        /// messages, the width, the lines, the waiting [MORE] and the input box are as last time;
        /// otherwise wraps anew: each message split at its line breaks, an empty one kept empty,
        /// the others wrapped to width; the newest that fit kept (as many as capacity, the lines
        /// above [MORE] while it waits); the edges turned one frame per line that left the top.
        /// cursorOn is the input box's state (a running input that shows one, and IsCursorOn).
        /// </summary>
        public bool Update(UWFont font, IReadOnlyList<string> messages, int width, int capacity, bool waitingForPage,
            bool cursorOn, long said = -1, long cleared = -1)
        {
            string text = string.Join("\n", messages);

            // The input box is not in the text but only in the key - the finished lines would keep it.
            string key = text + (cursorOn ? "\u0001" : string.Empty) + (waitingForPage ? "\u0002" : string.Empty)
                + "\u0003" + width + "\u0004" + capacity + "\u0005" + said + "\u0006" + cleared;

            if (key == _key)
                return false;

            _key = key;

            List<string> lines = new List<string>();

            foreach (string line in text.Split('\n'))
            {
                if (string.IsNullOrEmpty(line))
                {
                    lines.Add(string.Empty);
                    continue;
                }

                lines.AddRange(UWTextLayout.WrapText(font, line, width));
            }

            int room = waitingForPage ? LinesAboveMore(capacity) : Math.Max(1, capacity);

            if (lines.Count > room)
                lines.RemoveRange(0, lines.Count - room);

            // ONE STEP PER SCROLL, as in the original (UWScrollEdgeRules): the frame only moves when
            // lines have left the box at the top. While the box is still filling up, nothing scrolls
            // and nothing turns; a blinking cursor redraws the same lines and leaves the strip alone.
            // BY THE LINES SAID when the caller counts them (said, cleared): scroll_up turns the edges once
            // per new line that comes into a full box, whatever it says, also when the same line comes again.
            // Without the counts by how far the old lines slid up.
            Scrolled = said >= 0 ? ScrolledBySaid(font, messages, width, room, said, cleared)
                : Math.Max(0, UWScrollEdgeRules.GetScrollAmount(_shown, lines));

            if (Scrolled > 0)
                EdgeFrame = UWScrollEdgeRules.Advance(EdgeFrame, UWScrollEdgeRules.MainFrames, Scrolled);

            _shown = lines;
            _lineColourCodes = LineColourCodesOf(lines);
            Width = width;
            Capacity = capacity;
            MoreShown = waitingForPage;
            CursorOn = cursorOn;

            return true;
        }

        private long _said = -1;

        private long _cleared = -1;

        /// <summary>scroll_up's count: each line of the messages said since the last Update that comes into a box already
        /// full turns the edges once (a wiped box starts empty); the first Update turns nothing. said counts the messages
        /// the list ever took, cleared the times it was wiped.</summary>
        private int ScrolledBySaid(UWFont font, IReadOnlyList<string>? messages, int width, int room, long said, long cleared)
        {
            long added = _said < 0 ? 0 : said - _said;
            bool wiped = _cleared >= 0 && cleared != _cleared;
            int before = wiped ? 0 : _shown.Count;

            _said = said;
            _cleared = cleared;

            if (added <= 0 || messages == null || messages.Count == 0)
                return 0;

            int newMessages = (int)Math.Min(added, messages.Count);
            int lines = 0;

            for (int at = messages.Count - newMessages; at < messages.Count; at++)
            {
                foreach (string line in (messages[at] ?? string.Empty).Split('\n'))
                    lines += string.IsNullOrEmpty(line) ? 1 : Math.Max(1, UWTextLayout.WrapText(font, line, width).Count);
            }

            return Math.Max(0, Math.Min(lines, before + lines - room));
        }

        /// <summary>The scroll was hidden (a conversation, the big map): the next Update draws anew.
        /// The shown lines and the edges' frame stay, so the strip does not turn for lines it showed.
        /// </summary>
        public void Invalidate()
        {
            _key = null;
        }
    }
}
