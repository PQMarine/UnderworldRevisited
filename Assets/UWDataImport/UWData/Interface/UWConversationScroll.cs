#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE ANSWERS' SCROLL OF A CONVERSATION, what stands in it and which answer lies on which line, for both games and both
    /// schemes: the original's conversation has one scroll at the bottom, and everything that is not the partner's speech
    /// goes into it. The first of these stands:
    ///
    ///   - the running line of an input, "Move how many?" or a yes/no question;
    ///   - a look's text for its moment, a long one page by page with [MORE];
    ///   - the answer being typed (babl_ask), under those typed since the last menu;
    ///   - the answers typed, while the partner speaks or until the next menu;
    ///   - the answers, once everything has been said.
    ///
    /// Compose sets the lines anew; the classic pictures draw them (UWClassicConversationText), the modern window
    /// (UWModernConversation) reads StandingText, the typed answer and the answers and lays them out itself. The frame's
    /// number, the time and the input are handed in by UWConversationScreen.
    /// </summary>
    public sealed class UWConversationScroll
    {
        private readonly UWConversationMeasures _measures;

        public UWConversationScroll(UWConversationMeasures measures)
        {
            _measures = measures;
        }

        /// <summary>What the last conversation left is gone.</summary>
        public void Clear()
        {
            _inputLine = null;
            _typedLines.Clear();
            IsTyping = false;
            EndLook();
            ClearLines();
        }

        // ------------------------------------------------- What stands

        private readonly List<string> _lines = new List<string>();

        private readonly List<UWConversationLayout.RoleEnum> _roles = new List<UWConversationLayout.RoleEnum>();

        /// <summary>The answer on each line, 0 for none (convo_line_option).</summary>
        private readonly List<int> _answerOfLine = new List<int>();

        private int _lineHeight = 1;

        /// <summary>The scroll's lines from its top, and whose words each is.</summary>
        public IReadOnlyList<string> Lines => _lines;

        public IReadOnlyList<UWConversationLayout.RoleEnum> Roles => _roles;

        /// <summary>The lines for what stands now. textWaits: the partner's words are not all said, so the answers do not stand
        /// yet (conv_choice prints them when the script reaches them, after every say).</summary>
        public void Compose(UWFont font, IReadOnlyList<string> choices, bool textWaits)
        {
            ClearLines();
            _lineHeight = UWConversationMeasures.LineHeight(font);

            if (_inputLine != null)
                ComposeInput(font, _inputLine);
            else if (IsLookShown)
                ComposeLook(font);
            else if (IsTyping)
            {
                SayTypedLines();
                Say(TypedAnswerLine);
            }
            else if (textWaits || choices.Count == 0)
                SayTypedLines();
            else
                ComposeAnswers(font, choices);
        }

        private void ClearLines()
        {
            _lines.Clear();
            _roles.Clear();
            _answerOfLine.Clear();
        }

        private void Say(string line, UWConversationLayout.RoleEnum role = UWConversationLayout.RoleEnum.Npc, int answer = 0)
        {
            _lines.Add(line);
            _roles.Add(role);
            _answerOfLine.Add(answer);
        }

        private void SayTypedLines()
        {
            foreach (string line in _typedLines)
                Say(line);
        }

        // ------------------------------------------------- The answers

        /// <summary>The number keys that choose in the modern scheme, 1 to 9 (the classic one's are the game's,
        /// UWConversationMeasures.ChoiceKeys).</summary>
        public const int ModernChoiceKeys = 9;

        /// <summary>The original numbers with a period: "1. Don't mention it." (that is how it appears in the
        /// sample in CONV.BYT).</summary>
        public static string FormatChoice(int index, string choice)
        {
            return (index + 1) + ". " + choice;
        }

        /// <summary>The answers, numbered and wrapped. What was typed before them goes. EVERY LINE OF AN ANSWER BELONGS TO IT,
        /// the last one's too (conv_play_menu's convo_line_option).</summary>
        private void ComposeAnswers(UWFont font, IReadOnlyList<string> choices)
        {
            _typedLines.Clear();

            for (int index = 0; index < choices.Count; index++)
            {
                foreach (string line in UWTextLayout.WrapText(font, FormatChoice(index, choices[index]), _measures.AnswersWidth))
                    Say(line, answer: index + 1);
            }
        }

        /// <summary>conv_play_menu's click: the answer under a point of the 320 x 200 screen, its row from the top; 1 for the
        /// first, 0 for none.</summary>
        public int AnswerAt(int column, int row)
        {
            int down = row - _measures.AnswersTop;

            if (column < _measures.AnswerClickLeft || column > _measures.AnswerClickRight || down < 0 || down >= _measures.AnswersHeight)
                return 0;

            int line = down / _lineHeight;

            return line < _answerOfLine.Count ? _answerOfLine[line] : 0;
        }

        /// <summary>The answers' areas on the 320 x 200 screen in their order, each over all its lines - for the gamepad's
        /// stepping.</summary>
        public void AnswerAreas(List<UWRectInt> areas)
        {
            areas.Clear();

            int first = 0;

            for (int line = 1; line <= _answerOfLine.Count; line++)
            {
                if (line < _answerOfLine.Count && _answerOfLine[line] == _answerOfLine[first])
                    continue;

                if (_answerOfLine[first] > 0)
                    areas.Add(new UWRectInt(_measures.AnswerClickLeft, _measures.AnswersTop + (first * _lineHeight),
                        _measures.AnswerClickRight - _measures.AnswerClickLeft + 1, (line - first) * _lineHeight));

                first = line;
            }
        }

        // ------------------------------------------------- The typed answer (babl_ask)

        /// <summary>
        /// babl_ask's input (wdialog, uw1 and uw2 ui/SCROLLIO.C): at
        /// most 0x32 = 50 characters, 0x20 to 0x7E, and a character is taken only while the text so
        /// far stays narrower than the scroll less the prompt and 20 pixels.
        /// </summary>
        public const int TypedAnswerMaxLength = 50;

        /// <summary>wdialog's margin: the text must stay this much narrower than the scroll.</summary>
        public const int TypedAnswerMargin = 20;

        public const string TypedAnswerPrompt = ">";

        /// <summary>The answers typed since the last menu, ">answer" or ">-" for Escape: they stay in the scroll until the next
        /// answers.</summary>
        private readonly List<string> _typedLines = new List<string>();

        /// <summary>The answer is being typed.</summary>
        public bool IsTyping { get; private set; }

        /// <summary>The typed text, while the question is open.</summary>
        public string TypedAnswer { get; private set; } = string.Empty;

        /// <summary>The scroll's line while the answer is typed: the prompt, the text and an underscore as cursor, as with the
        /// name entry when saving.</summary>
        public string TypedAnswerLine => TypedAnswerPrompt + TypedAnswer + "_";

        /// <summary>The question opens: an empty answer.</summary>
        public void BeginTyping()
        {
            IsTyping = true;
            TypedAnswer = string.Empty;
        }

        /// <summary>The question closes; the text stays readable until the next one.</summary>
        public void EndTyping()
        {
            IsTyping = false;
        }

        /// <summary>The question was answered with these words, which stay behind the prompt.</summary>
        public void KeepTyped(string words)
        {
            _typedLines.Add(TypedAnswerPrompt + words);
        }

        /// <summary>One more character, if wdialog's limits take it: without a font only the length counts. True when it was
        /// taken.</summary>
        public bool TryType(char letter, UWFont? font)
        {
            if (TypedAnswer.Length >= TypedAnswerMaxLength || (font != null && Measure(font, TypedAnswer)
                >= _measures.TypedAnswerWidth - Measure(font, TypedAnswerPrompt) - TypedAnswerMargin))
                return false;

            TypedAnswer += letter;

            return true;
        }

        private static int Measure(UWFont font, string text)
        {
            return font.MeasureText(text, 0, UWTextLayout.CharacterSpacing);
        }

        /// <summary>The last character goes; true when there was one.</summary>
        public bool Backspace()
        {
            if (TypedAnswer.Length == 0)
                return false;

            TypedAnswer = TypedAnswer.Substring(0, TypedAnswer.Length - 1);

            return true;
        }

        // ------------------------------------------------- An input's running line

        private string? _inputLine;

        /// <summary>"Move how many?" or a yes/no question stands in the scroll and has the input.</summary>
        public bool IsInputShown => _inputLine != null;

        /// <summary>THE LINE HAS THE SCROLL FOR ITSELF, also anew with every digit: scroll_print empties the scroll before it
        /// prints over the answers (menus_active, uw1 ui/SCROLLIO.C, uw2 ui/SCROLL.C). A look gives way to it.</summary>
        public void ShowInput(string line)
        {
            EndLook();
            _inputLine = line;
        }

        public void EndInput()
        {
            _inputLine = null;
        }

        /// <summary>THE ANSWERED LINE STANDS for a look's moment before the answers come back: converse_event_loop
        /// (conv/CONVERSE.C of both games) waits scroll_wait(0x1f4) after whatever was printed over the menu, the count
        /// prompt's line too. What the answer says joins it, as the next line printed.</summary>
        public void EndInputAsLook(UWFont font, int frame, float now, bool buttonHeld)
        {
            string? line = _inputLine;

            _inputLine = null;

            if (!string.IsNullOrEmpty(line))
                Look(font, line, frame, now, buttonHeld);
        }

        private void ComposeInput(UWFont font, string text)
        {
            foreach (string line in UWTextLayout.WrapText(font, text, _measures.AnswersWidth))
                Say(line);
        }

        // ------------------------------------------------- A look's text

        /// <summary>
        /// LOOKING AT A TRADE ITEM shows its description in the answer scroll for about two seconds,
        /// then the answers come back, as in the original. The text does not go into the
        /// conversation history. The wait is converse_event_loop's scroll_wait(0x1F4) before the answers come back
        /// after a line printed over them (uw1 and uw2 conv/CONVERSE.C).
        /// </summary>
        public const float LookSeconds = 0x1F4 / 256f;

        /// <summary>The look's whole text; null while none stands.</summary>
        private string? _look;

        /// <summary>The frame the look came in: what is said in the same frame joins it.</summary>
        private int _lookFrame = -1;

        private float _lookUntil;

        /// <summary>The look's lines printed so far, the newest last; the pager keeps those waiting for [MORE].</summary>
        private readonly List<string> _lookLines = new List<string>();

        private readonly UWTextPager _pager = new UWTextPager();

        /// <summary>The look came from a left press still held (the modern menu's Look acts on the press): its release is not the
        /// click that cuts the text short.</summary>
        private bool _lookIgnoresRelease;

        /// <summary>The frame in which a left click cut the look short.</summary>
        private int _lookCutFrame = -1;

        /// <summary>A look's text stands in the scroll.</summary>
        public bool IsLookShown => _look != null;

        /// <summary>A look's [MORE] waits, or the button of its last page is still held.</summary>
        public bool IsLookPaging => IsLookShown && _pager.HoldsInput;

        /// <summary>The left click that cuts the look short is used up, it chooses nothing and marks nothing: true while the text
        /// stands and in the frame it was cut.</summary>
        public bool TakesClick(int frame) => IsLookShown || _lookCutFrame == frame;

        /// <summary>The text in the answers' place that the modern window shows whole: the input's line or the look's; null for
        /// neither.</summary>
        public string? StandingText => _inputLine ?? _look;

        /// <summary>
        /// A LINE SAID IN A CONVERSATION stands in the scroll for its moment. THE LINES OF ONE LOOK STAND TOGETHER (LookAt and
        /// BookLook print one after another into the scroll of the moment): what is said in the same frame joins the look.
        /// buttonHeld: the left button is down.
        /// </summary>
        public void Look(UWFont font, string text, int frame, float now, bool buttonHeld)
        {
            text = StartOrJoinLook(text, frame, buttonHeld);
            _lookLines.AddRange(WrapLook(font, text));
            _lookUntil = now + LookSeconds;
        }

        /// <summary>
        /// THE SAME PAGED, a book or a scroll read in a conversation: a text longer than the scroll waits with [MORE] there -
        /// four lines a page, the scroll's five less the [MORE] row, the last line joining a page as in the message scroll
        /// (scroll_print3) - and the look's moment starts with the last page.
        /// </summary>
        public void LookPaged(UWFont font, string text, int frame, float now, bool buttonHeld)
        {
            text = StartOrJoinLook(text, frame, buttonHeld);
            _pager.Add(WrapLook(font, text), text, frame);
            TakeLookPage(font, frame, now);
        }

        /// <summary>A newline at the text's end only comes with the next text printed (scroll_print3's more_pending): it makes no
        /// line. The others start one, as scroll_print2 cuts there.</summary>
        private string StartOrJoinLook(string text, int frame, bool buttonHeld)
        {
            string said = text.EndsWith("\n", StringComparison.Ordinal) ? text.Substring(0, text.Length - 1) : text;

            if (_look != null && _lookFrame == frame)
                _look = _look + "\n" + said;
            else
            {
                EndLook();
                _look = said;
                _lookIgnoresRelease = buttonHeld;
            }

            _lookFrame = frame;

            return said;
        }

        private List<string> WrapLook(UWFont font, string text)
        {
            return UWMessageLogModel.WrapForPaging(font, text, _measures.AnswersWidth);
        }

        private void TakeLookPage(UWFont font, int frame, float now)
        {
            _pager.TakePage(_measures.AnswersCapacity(font), frame, _lookLines);
            _lookUntil = now + LookSeconds;
        }

        /// <summary>The look's last lines as the scroll holds them, [MORE] in its last row while more wait.</summary>
        private void ComposeLook(UWFont font)
        {
            int capacity = _measures.AnswersCapacity(font);
            int shown = _pager.IsWaiting ? UWMessageLogModel.LinesAboveMore(capacity) : capacity;

            for (int at = Math.Max(0, _lookLines.Count - shown); at < _lookLines.Count; at++)
                Say(_lookLines[at]);

            if (_pager.IsWaiting)
                Say(UWMessageLogModel.MoreMarkerText, UWConversationLayout.RoleEnum.Ui);
        }

        /// <summary>
        /// A frame of the look's text: a press (pageOn, asked only while [MORE] waits) brings the next page, then the buttons
        /// must come up (scroll_wait's mouse_release). THE TEXT GIVES WAY after its moment, or at once on a left click or a key
        /// (keyPressed), which only brings the answers back, as in the original - not on those of the frame it was said in,
        /// which brought it. True when the scroll changed.
        /// </summary>
        public bool StepLook(UWFont font, int frame, float now, bool leftReleased, bool buttonHeld, bool keyPressed, Func<bool> pageOn)
        {
            if (_pager.IsWaiting)
            {
                if (!_pager.TakesPress(frame) || !pageOn())
                    return false;

                TakeLookPage(font, frame, now);

                return true;
            }

            if (_pager.StepRelease(buttonHeld))
                return false;

            bool isNew = frame == _lookFrame;
            bool cutShort = leftReleased && !_lookIgnoresRelease && !isNew;

            if (leftReleased)
                _lookIgnoresRelease = false;

            if (cutShort)
                _lookCutFrame = frame;
            else if (now < _lookUntil && (!keyPressed || isNew))
                return false;

            EndLook();

            return true;
        }

        /// <summary>The answers come back.</summary>
        public void EndLook()
        {
            _look = null;
            _lookLines.Clear();
            _pager.Clear();
        }
    }
}
