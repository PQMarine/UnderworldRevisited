#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT THE CONVERSATION SHOWS, in one place for both schemes:
    /// the history as the parchment shows it - the lines wrapped, each with its speaker's colour role,
    /// [MORE] after twelve lines of one text and at every "\m" -, the answers' scroll (Scroll), the
    /// trade slots with their marks and counts, the names, the portraits and the vine edges' frame.
    /// Engine-free: UWConversationScreen feeds it (input, time and the
    /// session's progress), the classic pictures (IUWConversationPicture) and UWModernConversation draw it.
    ///
    /// ONE VIEW LIVES AS LONG AS ITS CONTROLLER: the vine edges' frame carries from one conversation
    /// into the next, as dseg_5c99_A96 does in the original. Begin resets the rest.
    ///
    /// THE SCHEMES DIFFER in their Policy only: the classic parchment pauses for [MORE], the modern
    /// history scrolls and never waits (the modern renderer reads the whole entries, Lines, and wraps
    /// them itself).
    /// </summary>
    public sealed class UWConversationView
    {
        /// <summary>How a scheme shows the history.</summary>
        public struct Policy
        {
            /// <summary>[MORE] after a full parchment and at every "\m"; the modern history scrolls and
            /// waits at the page marks alone (PauseAtPageMarks).</summary>
            public bool PauseForMore;

            /// <summary>[MORE] at every "\m" alone, not after a full parchment: the modern history, which
            /// scrolls, stops where the original's text asks for a page (GitHub issue 39 - a group
            /// conversation's speakers end their text with \m, so the classic scroll waits there before the next
            /// portrait, and the modern one must as well).</summary>
            public bool PauseAtPageMarks;

            /// <summary>The width the lines wrap to (the parchment's).</summary>
            public int WrapWidth;

            /// <summary>How many lines the parchment holds.</summary>
            public int LinesCapacity;

            /// <summary>The text stops before each line of the partner (npc_say's \\P), HoldPending, until the screen lets it
            /// go on - both games (uw1 and uw2 conv/CONVERSE.C npc_say): the typed answer stands, then after a wait the
            /// partner's answer comes.</summary>
            public bool HoldBeforePartner;

            /// <summary>The policy of a game's parchment in this font; the modern scheme's is the same without
            /// the pause after a full parchment.</summary>
            public static Policy For(UWConversationMeasures measures, UWFont font, bool modern)
            {
                return new Policy
                {
                    PauseForMore = !modern,
                    PauseAtPageMarks = true,
                    WrapWidth = measures.HistoryWidth,
                    LinesCapacity = measures.HistoryCapacity(font),
                    HoldBeforePartner = true
                };
            }

            /// <summary>The same for the scheme in force
            /// (UWUiSchemePolicy.ConversationPausesForMore).</summary>
            public static Policy For(UWConversationMeasures measures, UWFont font, UWUiSchemePolicy scheme)
            {
                return For(measures, font, !scheme.ConversationPausesForMore);
            }
        }

        /// <summary>A line that is not yet in the parchment.</summary>
        private struct PendingLine
        {
            public string? Text;
            public UWConversationLayout.RoleEnum Role;

            /// <summary>After this line the text pauses - a "\m" in the original.</summary>
            public bool BreakAfter;

            /// <summary>No line: the portrait changes here (UWConversationSession.Line.Picture).</summary>
            public int Picture;

            /// <summary>No line: the text waits here (Policy.HoldBeforePartner, or a \\p in the text).</summary>
            public bool Hold;

            /// <summary>The hold's ticks at 256 a second: \\P's 0xC8 before a partner's line, \\p's 0x190 + 0xC8.</summary>
            public int HoldTicks;

            /// <summary>How many of the session's lines stand once this is out (LinesRevealed).</summary>
            public int LinesUpTo;
        }

        /// <summary>One slot of a trade area as it is shown.</summary>
        public struct TradeSlot
        {
            public UWObject? Item;

            /// <summary>The pieces of a stack (UWObject.StackCount); shown only above one.</summary>
            public int Count;

            /// <summary>Marked for the deal (the original's cross, the modern ring).</summary>
            public bool Marked;
        }

        /// <summary>The game's measures and inks of the text.</summary>
        public UWConversationMeasures Measures { get; }

        /// <summary>The answers' scroll: the answers, the typed answer, a look's text, a count.</summary>
        public UWConversationScroll Scroll { get; }

        public UWConversationView(UWConversationMeasures measures)
        {
            Measures = measures;
            Scroll = new UWConversationScroll(measures);
        }

        private UWConversationSession? _session;

        private IReadOnlyList<UWConversationSession.Line> _lines = new UWConversationSession.Line[0];

        private IReadOnlyList<string> _choices = new string[0];

        /// <summary>The running conversation; null in the layout editor's preview.</summary>
        public UWConversationSession? Session => _session;

        /// <summary>Every entry said so far, oldest first - the modern history wraps them itself.</summary>
        public IReadOnlyList<UWConversationSession.Line> Lines => _session != null ? _session.Lines : _lines;

        /// <summary>The answers open now, unnumbered.</summary>
        public IReadOnlyList<string> Choices => _session != null ? _session.Choices : _choices;

        /// <summary>The trade; null without a partner and in the preview.</summary>
        public UWConversationTrade? Trade => _session != null ? _session.Trade : null;

        /// <summary>The partner's name as the session has it (null where it has none), the preview's otherwise.</summary>
        public string PartnerName => _session != null ? _session.PartnerName : _previewPartnerName;

        private string _previewPartnerName = string.Empty;

        /// <summary>The player character's name, empty without one.</summary>
        public string PlayerName { get; private set; } = string.Empty;

        public UWTexture.TextureTypes PartnerPortraitType { get; private set; } = UWTexture.TextureTypes.GENHEAD;

        public int PartnerPortraitIndex { get; private set; }

        public int PlayerPortraitIndex { get; private set; }

        /// <summary>A running conversation begins: the names, the portraits, an empty parchment.</summary>
        public void Begin(UWConversationSession session, UWNpc npc, int slot, UWPlayerFile player)
        {
            _session = session;
            PlayerName = player != null && !string.IsNullOrEmpty(player.Name) ? player.Name : string.Empty;

            UWConversationLayout.PartnerPortrait(slot, npc, out UWTexture.TextureTypes type, out int index);

            PartnerPortraitType = type;
            PartnerPortraitIndex = index;
            PlayerPortraitIndex = player != null ? UWConversationLayout.PlayerPortrait(player.Body, player.IsFemale) : 0;

            ResetHistory();
            Scroll.Clear();
        }

        /// <summary>The conversation is over: the view lets go of the session.</summary>
        public void End()
        {
            _session = null;
        }

        /// <summary>The layout editor's preview: fixed lines and answers, no session, no trade - every line out at once
        /// (the second game's history shows LinesRevealed, so the preview sets it to the line count).</summary>
        public static UWConversationView Preview(UWConversationMeasures measures, IReadOnlyList<UWConversationSession.Line> lines,
            IReadOnlyList<string> choices, string partnerName, string playerName, UWTexture.TextureTypes partnerType, int partnerIndex, int playerIndex)
        {
            return new UWConversationView(measures)
            {
                _lines = lines ?? new UWConversationSession.Line[0],
                LinesRevealed = lines != null ? lines.Count : 0,
                _choices = choices ?? new string[0],
                _previewPartnerName = partnerName ?? string.Empty,
                PlayerName = playerName ?? string.Empty,
                PartnerPortraitType = partnerType,
                PartnerPortraitIndex = partnerIndex,
                PlayerPortraitIndex = playerIndex
            };
        }

        /// <summary>The partner's portrait (CHARHEAD or GENHEAD) or the player's (HEADS); null where
        /// the picture is missing.</summary>
        public UWTexture? PortraitTexture(UWTextures textures, bool player)
        {
            try
            {
                return player
                    ? textures.GetTextureByType(UWTexture.TextureTypes.HEADS, PlayerPortraitIndex)
                    : textures.GetTextureByType(PartnerPortraitType, PartnerPortraitIndex);
            }
            catch
            {
                return null;
            }
        }

        // ------------------------------------------------- History with [MORE]

        /// <summary>What is in the parchment, line by line, oldest first.</summary>
        private readonly List<string> _shownLines = new List<string>();

        private readonly List<UWConversationLayout.RoleEnum> _shownRoles = new List<UWConversationLayout.RoleEnum>();

        private readonly Queue<PendingLine> _pendingLines = new Queue<PendingLine>();

        /// <summary>How many history lines have already been processed.</summary>
        private int _linesConsumed;

        /// <summary>Lines since the last pause within ONE text.</summary>
        private int _linesSincePause;

        /// <summary>"[MORE]" is shown at the bottom, the text is waiting for a click.</summary>
        public bool MorePending { get; private set; }

        /// <summary>The portrait to change to before the text goes on, 0 for none.</summary>
        public int PendingPicture { get; private set; }

        /// <summary>The text waits before a line of the partner.</summary>
        public bool HoldPending { get; private set; }

        /// <summary>How long the running hold lasts, in seconds (its ticks at 256 a second), unless a key or a click ends it.</summary>
        public float HoldSeconds { get; private set; } = UWConversationLayout.PartnerHoldTicks / 256f;

        /// <summary>How many of the session's Lines have come out of the waits: what a history that shows whole
        /// lines may show (the modern one of the second game).</summary>
        public int LinesRevealed { get; private set; }

        /// <summary>Text still waits behind a pause: the answers do not stand yet.</summary>
        public bool IsTextWaiting => MorePending || HoldPending || PendingPicture != 0 || _pendingLines.Count > 0;

        /// <summary>The wait is over: the text goes on at the next Refresh.</summary>
        public void HoldOver()
        {
            HoldPending = false;
        }

        /// <summary>The portrait has changed: the text goes on at the next Refresh.</summary>
        public void PictureShown()
        {
            PendingPicture = 0;
        }

        /// <summary>
        /// Brings the history up to the session, like the original: the parchment holds thirteen
        /// lines and pushes older ones out at the top. If ONE text needs more than twelve lines,
        /// "[MORE]" appears after twelve and the rest waits for a click - the same at every "\m" in the
        /// text (reference: MessageDisplay.AddText, Rows 13). For long speeches the beginning stays
        /// reachable that way.
        /// </summary>
        public void Refresh(UWFont font, Policy policy)
        {
            QueueNewLines(font, policy.WrapWidth, policy.HoldBeforePartner);
            RevealLines(policy);
        }

        private void QueueNewLines(UWFont font, int width, bool hold)
        {
            for (; _linesConsumed < Lines.Count; _linesConsumed++)
            {
                UWConversationSession.Line line = Lines[_linesConsumed];

                int upTo = _linesConsumed + 1;

                if (line.Picture != 0)
                {
                    _pendingLines.Enqueue(new PendingLine { Picture = line.Picture, LinesUpTo = upTo });

                    continue;
                }

                UWConversationLayout.RoleEnum role = UWConversationLayout.RoleOf(line);

                if (hold && (role == UWConversationLayout.RoleEnum.Npc || line.IsReprint))
                    _pendingLines.Enqueue(new PendingLine { Hold = true, HoldTicks = UWConversationLayout.PartnerHoldTicks });

                // THE TEXT'S CODES (uw1 ui/SCROLLIO.C, uw2 ui/SCROLL.C scroll_print2): \\m pages with [MORE]; \\p waits
                // 0x190 + 0xC8 ticks, which a key or a click cuts short.
                string[] segments = (line.Text ?? string.Empty).Split(UWConversationLayout.PageBreaks, System.StringSplitOptions.None);
                List<bool> timedAfter = UWConversationLayout.TimedBreaks(line.Text ?? string.Empty);

                for (int segment = 0; segment < segments.Length; segment++)
                {
                    // Spaces off, a newline kept: its empty line is the original's (WrapWithBreaks).
                    List<string> wrapped = UWConversationLayout.WrapWithBreaks(font, segments[segment].Trim(' ', '\t', '\r'), width);
                    bool hasBreak = segment < segments.Length - 1;
                    bool timed = hasBreak && segment < timedAfter.Count && timedAfter[segment];

                    for (int at = 0; at < wrapped.Count; at++)
                    {
                        _pendingLines.Enqueue(new PendingLine
                        {
                            Text = wrapped[at],
                            Role = role,
                            BreakAfter = at == wrapped.Count - 1 && hasBreak && !timed,
                            LinesUpTo = upTo
                        });
                    }

                    if (timed)
                        _pendingLines.Enqueue(new PendingLine { Hold = true, HoldTicks = UWConversationLayout.TimedPauseTicks, LinesUpTo = upTo });
                }

                // ESCAPE AT A TYPED ANSWER: wdialog copies the string at DS:0,
                // the tail of an overlay stub, which the original then prints - "^?" on one screen, other bytes
                // with the overlay elsewhere (Exhumed FINDINGS). Ours answers with nothing and keeps the line.
                if (line.IsReprint && string.IsNullOrEmpty(line.Text))
                    _pendingLines.Enqueue(new PendingLine { Text = string.Empty, Role = role });

                // A TEXT ENDING IN \m LEAVES THE LINE OF [MORE] EMPTY: npc_say
                // adds a newline behind it, so after the wait scroll_print3 writes that newline where [MORE] stood. The
                // two games' scroll_more are the same.
                if ((line.Text ?? string.Empty).TrimEnd().EndsWith(UWConversationLayout.PageBreaks[0]))
                    _pendingLines.Enqueue(new PendingLine { Text = string.Empty, Role = role });

                // A new text counts its lines from the start; the limit applies per text.
                _pendingLines.Enqueue(new PendingLine { Text = null, LinesUpTo = upTo });
            }
        }

        /// <summary>Brings lines into the parchment until a pause is due.</summary>
        private void RevealLines(Policy policy)
        {
            while (!MorePending && PendingPicture == 0 && !HoldPending && _pendingLines.Count > 0)
            {
                PendingLine line = _pendingLines.Dequeue();

                LinesRevealed = System.Math.Max(LinesRevealed, line.LinesUpTo);

                if (line.Hold)
                {
                    HoldPending = true;
                    HoldSeconds = (line.HoldTicks > 0 ? line.HoldTicks : UWConversationLayout.PartnerHoldTicks) / 256f;

                    break;
                }

                // The text stops here until the screen has changed the portrait.
                if (line.Picture != 0)
                {
                    PendingPicture = line.Picture;

                    break;
                }

                // End of text: the counter starts over.
                if (line.Text == null)
                {
                    _linesSincePause = 0;
                    continue;
                }

                // The modern history scrolls: nothing waits for a click there.
                if (_linesSincePause >= policy.LinesCapacity - 1 && policy.PauseForMore)
                {
                    // Back to the front of the queue - only the click fetches it.
                    RequeueFront(line);
                    MorePending = true;
                    break;
                }

                _shownLines.Add(line.Text);
                _shownRoles.Add(line.Role);
                _linesSincePause++;

                if (line.BreakAfter && (policy.PauseForMore || policy.PauseAtPageMarks))
                    MorePending = true;
            }

            if (MorePending && _pendingLines.Count == 0)
                MorePending = false;
        }

        private void RequeueFront(PendingLine line)
        {
            List<PendingLine> rest = new List<PendingLine>(_pendingLines);

            _pendingLines.Clear();
            _pendingLines.Enqueue(line);

            foreach (PendingLine other in rest)
                _pendingLines.Enqueue(other);
        }

        /// <summary>The parchment's lines as they stand: the shown ones, [MORE] under them while the
        /// text waits, the oldest pushed out above the capacity.</summary>
        public void VisibleHistory(Policy policy, List<string> lines, List<UWConversationLayout.RoleEnum> roles)
        {
            lines.Clear();
            roles.Clear();
            lines.AddRange(_shownLines);
            roles.AddRange(_shownRoles);

            if (MorePending)
            {
                lines.Add(UWMessageLogModel.MoreMarkerText);
                roles.Add(UWConversationLayout.RoleEnum.Ui);
            }

            int excess = lines.Count - policy.LinesCapacity;

            if (excess > 0)
            {
                lines.RemoveRange(0, excess);
                roles.RemoveRange(0, excess);
            }
        }

        /// <summary>The click on "[MORE]": continue with the text.</summary>
        public void ContinueAfterMore()
        {
            MorePending = false;
            _linesSincePause = 0;
        }

        /// <summary>An empty parchment - and one step of the vine edges.</summary>
        public void ResetHistory()
        {
            _shownLines.Clear();
            _shownRoles.Clear();
            _pendingLines.Clear();
            _linesConsumed = 0;
            LinesRevealed = 0;
            _linesSincePause = 0;
            MorePending = false;
            PendingPicture = 0;
            HoldPending = false;

            // Clearing the parchment is worth ONE step in the original as well: a conversation
            // starts through seg043_37F0_8EB, and that ends in the same fork as a scroll.
            _lastShownLines.Clear();
            EdgeFrame = UWScrollEdgeRules.Advance(EdgeFrame, UWScrollEdgeRules.ConversationFrames);
        }

        // ------------------------------------------------- Vine edges

        /// <summary>The frame of the vine edges, as dseg_5c99_A96 counts it in the original: one
        /// step per scroll of the parchment, never reset, so the phase carries from one
        /// conversation into the next. UWScrollEdgeRules holds the strips and the count.</summary>
        public int EdgeFrame { get; private set; }

        /// <summary>The lines the parchment showed last time - see
        /// UWScrollEdgeRules.GetScrollAmount.</summary>
        private List<string> _lastShownLines = new List<string>();

        /// <summary>
        /// THE VINE EDGES ROLL WITH THE PARCHMENT, one frame per scroll (UWScrollEdgeRules). The
        /// original (seg043_37F0_163) draws all three heights with the SAME frame and steps
        /// only when the text area has scrolled. True when the frame moved.
        /// </summary>
        public bool RollEdges(IList<string> shownLines)
        {
            int scrolled = UWScrollEdgeRules.GetScrollAmount(_lastShownLines, shownLines);

            _lastShownLines = new List<string>(shownLines);

            if (scrolled <= 0)
                return false;

            EdgeFrame = UWScrollEdgeRules.Advance(EdgeFrame, UWScrollEdgeRules.ConversationFrames, scrolled);

            return true;
        }

        // ------------------------------------------------- The trade areas

        /// <summary>The trade's version as it changes with every move (UWConversationTrade.Version),
        /// -1 without a trade.</summary>
        public int TradeVersion => Trade != null ? Trade.Version : -1;

        /// <summary>One slot of the partner's area (npc) or the player's.</summary>
        public TradeSlot TradeSlotOf(bool npc, int slot)
        {
            UWConversationTrade? trade = Trade;

            if (trade == null)
                return new TradeSlot();

            UWObject? item = npc ? trade.NpcItems[slot] : trade.PlayerItems[slot];

            return new TradeSlot
            {
                Item = item,
                Count = item != null ? item.StackCount : 0,
                Marked = npc ? trade.NpcSelected[slot] : trade.PlayerSelected[slot]
            };
        }
    }
}
