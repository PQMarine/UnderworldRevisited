using System.Collections.Generic;
using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Uw1;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE MESSAGE SCROLL OF THE GAME, one for both games (UWSceneObjects.Scroll): the lines every scroll and message box draws
    /// (UWHudMessageLog, UWHudMessageLogUw2, UWModernScroll, UWModernMessageBox), the running line a prompt keeps replacing, the
    /// paging of a long text on UWMessageLogModel with the game held while it waits, and the capping of the list. Made anew with
    /// every scene. The rules write to it through the session's presentation (UWPresentationPort).
    ///
    /// What differs by game is the marks in the strings (UWTextFacts), the size of the classic box (IUWClassicLayout), the
    /// conversation that covers the scroll (IUWGameFrontEnd) and the dragons, which only the first game's frame has.
    /// </summary>
    public sealed class UWMessageLog : IUWMessageSink
    {
        private UWInput Input => _scene.Input;

        /// <summary>
        /// THE MESSAGES' CLOCK: when a line was written and how far it has faded in the
        /// modern box (UWModernMessageBox), and the input box's blink - the real time, as the lines fade during a paused
        /// sleep too, or a test run's own (UWRunScript.Seconds).
        /// </summary>
        public float Now => _scene.Program.Script.Seconds ?? Time.unscaledTime;

        /// <summary>Messages the list keeps: as many as the modern scroll's tallest setting
        /// (UWModernScroll.MaxLines). The classic box shows the newest that fit.</summary>
        public const int HistoryCount = UWModernScroll.MaxLines;

        public const int DefaultModernShownCount = 5;

        private readonly UWSceneObjects _scene;

        private readonly List<string> _lines = new List<string>();

        /// <summary>When each line of _lines was written (Now), for the modern box's fade
        /// (GitHub issue 18). Kept beside the list at every change; LineTimes mends a count that drifted.</summary>
        private readonly List<float> _times = new List<float>();

        /// <summary>The line in the list that keeps changing - the quantity question, a typed name. -1 for none.</summary>
        private int _promptLine = -1;

        public UWMessageLog(UWSceneObjects scene)
        {
            _scene = scene;
        }

        /// <summary>The lines the list ever took and the times it was wiped, only growing: the
        /// scroll's edges turn by them (UWMessageLogModel.Update's said and cleared).</summary>
        public long SaidCount { get; private set; }

        public long ClearedCount { get; private set; }

        /// <summary>The lines kept, the newest last.</summary>
        public IReadOnlyList<string> Lines => _lines;

        /// <summary>When each of Lines was written (Now), index for index.</summary>
        public IReadOnlyList<float> LineTimes
        {
            get
            {
                while (_times.Count < _lines.Count)
                    _times.Add(Now);

                if (_times.Count > _lines.Count)
                    _times.RemoveRange(0, _times.Count - _lines.Count);

                return _times;
            }
        }

        // ------------------------------------------------- the game's scroll

        private UWRectInt TextBox => UWClassicLayouts.Of(_scene.Session.Game.Game).MessageScroll;

        /// <summary>The scroll's font, null without the data's fonts.</summary>
        private UWFont Font
        {
            get
            {
                UWDataImport.DataImport data = _scene.Session.World.Data;

                return data != null && data.GameData.Fonts != null ? data.GameData.Fonts.Get(UWFonts.FontType.Normal) : null;
            }
        }

        /// <summary>The width the classic box wraps at: the original's, longer in the widened frame.</summary>
        public int ClassicWidth => TextBox.Width + UWClassicWide.Extra;

        /// <summary>The lines the classic box holds, from its height and the font's.</summary>
        public int ClassicLineCount => UWMessageLogModel.CapacityOf(Font, TextBox.Height);

        /// <summary>A long text as the scroll pages it.</summary>
        private string Clean(string text) => _scene.Session.Game.Facts.Texts.HasTypewriterMarks ? UWTextLayout.CleanText(text) : text;

        /// <summary>
        /// IN A CONVERSATION THE SCROLL IS ITS ANSWER SCROLL: the original's scroll_print writes
        /// into the scroll of the moment, the conversation's menu scroll while one runs (uw1 obj/LOOK.C:53-133 LookAt, then
        /// SpecialLook - a book's text with [MORE]). A line said then stands in place of the answers for the look's moment,
        /// joined with what else is said in that frame. Otherwise it would go into the message box behind the parchment, unseen.
        /// </summary>
        private UWConversationScreen Conversation => _scene.Screens.IsConversationOpen ? _scene.Conversation : null;

        // ------------------------------------------------- the sink

        /// <summary>A general message as text (string block 1 of the running game), without adding it to the scroll - for
        /// messages assembled from several pieces. Empty if the number does not exist.</summary>
        public string GetGeneralMessage(int index)
        {
            return _scene.Session.Texts.General(index);
        }

        /// <summary>A missing entry is not an error (UWText gives nothing for it), and nothing
        /// is added for it.</summary>
        public void AddGeneralMessage(int index)
        {
            string message = GetGeneralMessage(index);

            if (!string.IsNullOrWhiteSpace(message))
                AddMessage(message);
        }

        /// <summary>A line; an empty one prints nothing.</summary>
        public void AddMessage(string message)
        {
            if (string.IsNullOrEmpty(message))
                return;

            UWConversationScreen conversation = Conversation;

            if (conversation != null)
                conversation.ShowLookText(Clean(message));
            else
                Add(message);
        }

        /// <summary>A line at the list's end. The list keeps HistoryCount: the oldest leave as the new come, and a running line's
        /// index moves up with them (otherwise "Move how many? 1" would be written line after line into a full scroll).</summary>
        private void Add(string line)
        {
            _lines.Add(line);
            _times.Add(Now);
            SaidCount++;

            if (_lines.Count <= HistoryCount)
                return;

            while (_lines.Count > HistoryCount)
            {
                _lines.RemoveAt(0);

                if (_times.Count > 0)
                    _times.RemoveAt(0);

                if (_promptLine >= 0)
                    _promptLine--;
            }

            TurnDragon();
        }

        /// <summary>The scroll moves on: a dragon scrolls along (UW.EXE seg043_37F0_1CA, seg043_37F0_8EB). The second game's frame
        /// has none.</summary>
        private static void TurnDragon()
        {
            UWHudDragons.Request(UWHudDragons.ScrollAnimation);
        }

        /// <summary>Empties the scroll (scroll_clear), with what waits for a page.</summary>
        public void ResetMessages()
        {
            _lines.Clear();
            _times.Clear();
            ClearedCount++;
            _promptLine = -1;
            _pager.Clear();
            HoldForPaging();
        }

        // ------------------------------------------------- the running line

        /// <summary>An input's running line stands, here or in a conversation's scroll.</summary>
        public bool IsPromptActive => _promptLine >= 0 || (Conversation != null && Conversation.IsInputShown);

        /// <summary>The running line's index in Lines, -1 for none (the modern box keeps it while it runs).</summary>
        public int PromptLine => _promptLine;

        /// <summary>Sets the running line, or creates it. Unlike AddMessage this does not stack
        /// but replaces - otherwise the box would be full after typing three times. In a conversation it stands in its answer
        /// scroll, like every line said there (Conversation).</summary>
        public void SetPromptMessage(string message)
        {
            if (Conversation != null)
            {
                Conversation.ShowInputLine(message);

                return;
            }

            if (_promptLine >= 0 && _promptLine < _lines.Count)
            {
                _lines[_promptLine] = message;

                if (_promptLine < _times.Count)
                    _times[_promptLine] = Now;

                return;
            }

            Add(message);
            _promptLine = _lines.Count - 1;
        }

        /// <summary>Ends the running line. The text stays, it is just no longer
        /// replaced. In a conversation the answers come back.</summary>
        public void EndPromptMessage()
        {
            _promptLine = -1;

            if (Conversation != null)
                Conversation.EndInputLine();
        }

        /// <summary>Takes the running line out of the list.</summary>
        private void DropPromptMessage()
        {
            if (_promptLine >= 0 && _promptLine < _lines.Count)
            {
                _lines.RemoveAt(_promptLine);

                if (_promptLine < _times.Count)
                    _times.RemoveAt(_promptLine);
            }

            _promptLine = -1;
        }

        // ------------------------------------------------- [MORE] (scroll_more, scroll_print3; uw2 ui/SCROLL.C, SCROLLIO.C)

        /// <summary>The lines of a long text that still wait for their page, and the press that brings it.</summary>
        private readonly UWTextPager _pager = new UWTextPager();

        /// <summary>[MORE] stands.</summary>
        public bool IsWaitingForPage => _pager.IsWaiting;

        /// <summary>A long text has the input: [MORE] waits, or the last page's click is still held. A press now is the
        /// paging's: no walk, no strike, no look, no drag.</summary>
        public bool HoldsInput => _pager.HoldsInput;

        /// <summary>
        /// Shows a text page by page, BELOW what the scroll already holds: the older lines scroll up as the text comes in, as in
        /// the original when a scroll is read. A page is the lines of the scroll less one for [MORE], four in the classic box.
        ///
        /// leading are lines that come before the text and wait for no page: with a short text they stay, with
        /// a long one the text pushes them out right away (as in the original with throttled CPU speed).
        /// </summary>
        public void ShowPagedText(string text, params string[] leading)
        {
            if (string.IsNullOrEmpty(text))
                return;

            UWConversationScreen conversation = Conversation;

            if (conversation != null)
            {
                conversation.ShowLookPaged(Clean(text), leading);

                return;
            }

            DropPromptMessage();
            _pager.Clear();

            foreach (string line in leading)
            {
                foreach (string wrapped in Wrap(Clean(line)))
                    Add(wrapped);
            }

            text = Clean(text);
            _pager.Add(Wrap(text), text, Time.frameCount);

            ShowNextPage();
        }

        /// <summary>A text in the lines of the scroll shown now (IUWUiScheme.WrapShownLog): a narrowed modern scroll wraps more
        /// lines, which the page must count or they scroll away unread.</summary>
        private List<string> Wrap(string text)
        {
            UWFont font = Font;

            return font != null && !string.IsNullOrEmpty(text) ? _scene.UiScheme.WrapShownLog(font, text, ClassicWidth) : new List<string>();
        }

        private readonly List<string> _page = new List<string>();

        /// <summary>
        /// Prints the next page. Its size follows the scroll shown NOW (IUWUiScheme.ShownLogLines): the classic box,
        /// the modern scroll at its size or the modern message box - asked per page, so a scheme switch
        /// in the middle of a text pages the rest by the new one.
        /// </summary>
        private void ShowNextPage()
        {
            int capacity = _scene.UiScheme.ShownLogLines;

            _page.Clear();
            _pager.TakePage(capacity, Time.frameCount, _page);

            foreach (string line in _page)
                Add(line);

            if (_lines.Count > capacity)
                TurnDragon();

            HoldForPaging();
        }

        /// <summary>The paging holds the game now.</summary>
        private bool _isHolding;

        /// <summary>While [MORE] waits the game stands: in the original the water does not move and neither do the creatures. A
        /// named hold of the clock and one of the input, so another pause is not overwritten.</summary>
        private void HoldForPaging()
        {
            if (IsWaitingForPage == _isHolding)
                return;

            _isHolding = IsWaitingForPage;

            UWControlScheme scheme = _scene.Scheme;

            if (_isHolding)
            {
                _scene.Holds.Hold(UWClockHolds.PagingHold);
                scheme?.HoldInput(UWClockHolds.PagingHold);
            }
            else
            {
                _scene.Holds.Release(UWClockHolds.PagingHold);
                scheme?.ReleaseInput(UWClockHolds.PagingHold);
            }
        }

        /// <summary>Once a frame: any key, mouse or pad button pages on while [MORE] waits (UWPageInput). True while the paging
        /// has the input, nothing else happens then.</summary>
        public bool UpdatePaging()
        {
            if (!IsWaitingForPage)
            {
                _pager.StepRelease(Input.Mouse.LeftHeld || Input.Mouse.RightHeld);

                return _pager.AwaitsRelease;
            }

            if (_pager.TakesPress(Time.frameCount) && Input.Pages.TryConfirm())
                ShowNextPage();

            return true;
        }
    }
}
