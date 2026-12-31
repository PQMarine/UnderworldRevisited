#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A LONG TEXT PAGE BY PAGE (scroll_more, scroll_print3; uw1 ui/SCROLLIO.C, uw2 ui/SCROLL.C): the lines that still wait
    /// for their page, which frame may bring the next one, and the button that brought the last one, which must come up
    /// before the game hears it again. One each for the message scroll (UWMessageLog) and for a look's text in the
    /// conversation's answer scroll (UWConversationScroll). The frame's number, the button and the size of a page are handed
    /// in.
    /// </summary>
    public sealed class UWTextPager
    {
        private readonly List<string> _pending = new List<string>();

        /// <summary>The text being paged: its last piece decides whether the last line joins a page
        /// (UWMessageLogModel.TakePage).</summary>
        private string? _text;

        /// <summary>The frame the text came in.</summary>
        private int _startFrame = -1;

        /// <summary>The frame the last page came in.</summary>
        private int _pageFrame = -1;

        /// <summary>[MORE] stands: lines wait for their page.</summary>
        public bool IsWaiting => _pending.Count > 0;

        /// <summary>The last page came with a press: scroll_wait's mouse_release waits for the buttons to come up.</summary>
        public bool AwaitsRelease { get; private set; }

        /// <summary>The paging has the input: a press now is no walk, no strike, no answer.</summary>
        public bool HoldsInput => IsWaiting || AwaitsRelease;

        /// <summary>Nothing waits any more.</summary>
        public void Clear()
        {
            _pending.Clear();
            _text = null;
            AwaitsRelease = false;
        }

        /// <summary>The wrapped lines of a text that came in this frame, behind those that wait already.</summary>
        public void Add(IEnumerable<string> lines, string text, int frame)
        {
            _pending.AddRange(lines);
            _text = text;
            _startFrame = frame;
        }

        /// <summary>Whether a press in this frame brings the next page: not the press that brought the text or its last
        /// page.</summary>
        public bool TakesPress(int frame)
        {
            return IsWaiting && frame != _pageFrame;
        }

        /// <summary>The next page for a scroll of so many lines, added to page.</summary>
        public void TakePage(int capacity, int frame, List<string> page)
        {
            UWMessageLogModel.TakePage(_pending, capacity, _text, page);
            _pageFrame = frame;

            if (!IsWaiting && frame != _startFrame)
                AwaitsRelease = true;
        }

        /// <summary>A frame after the last page: true while its button is held and in the frame it comes up.</summary>
        public bool StepRelease(bool buttonHeld)
        {
            if (!AwaitsRelease)
                return false;

            AwaitsRelease = buttonHeld;

            return true;
        }
    }
}
