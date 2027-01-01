using System.Collections;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// A CONVERSATION OF EITHER GAME, FROM THE OPENING TO THE END, in both schemes: it starts and ends the session
    /// (UWConversationSession), takes the keys, the clicks and the gamepad, the typed answer (babl_ask), [MORE], the holds
    /// before the partner's lines, a look's text in place of the answers, and the fade at the end. What is shown is the
    /// view's (UWConversationView, with the answers' scroll, UWConversationScroll): the game's classic picture draws it
    /// (IUWConversationPicture), the modern window (UWModernConversation) reads the same view. What only one game does stands
    /// behind IUWConversationGame.
    ///
    /// WHETHER A CONVERSATION IS OPEN stands in one place, UWOpenScreens.IsConversationOpen (IsTypingAnswer for the typed
    /// answer), written here.
    ///
    /// ITS FRAME IS THE GAME'S SCREEN'S (Tick): UWGameUI calls it in the first game, UWGameScreenUw2 in the second, each at its
    /// place in the order of the input.
    ///
    /// THE TRADE is the classic drag's of each game (UWClassicTradeDrag, UWClassicTradeDragUw2) and the modern bags'
    /// (UWModernBagTrade); the slot under a point and the taking with its weight are here.
    /// </summary>
    public sealed class UWConversationScreen : UWSceneBehaviour
    {
        private IUWConversationGame _gameField;

        /// <summary>The running game's part, made when first asked: the layout editor's preview asks before the first
        /// conversation.</summary>
        internal IUWConversationGame Game => _gameField ?? (_gameField = UWFrontEnd.OfSession(Scene.Session).CreateConversation(Scene));

        private IUWConversationPicture Picture => Game.Picture;

        private UWConversationView _viewField;

        /// <summary>What the conversation shows - one for the screen's life, so the vine edges'
        /// frame carries from one conversation into the next; made with the running game's measures when first asked.</summary>
        public UWConversationView View => _viewField
            ?? (_viewField = new UWConversationView(UWClassicLayouts.Of(Scene.Session.Game.Game).ConversationMeasures));

        /// <summary>The running conversation, null without one.</summary>
        public UWConversationSession Session => _viewField?.Session;

        private DataImport _data;

        /// <summary>talking_to: the creature of the conversation open.</summary>
        private UWNpc _partner;

        private bool IsModern => !Scene.UiScheme.Policy.ConversationOnFrame;

        /// <summary>The classic scroll's answer lines, for UWClassicUiScheme; null while no conversation shows them.</summary>
        internal IUWConversationChoiceRows ClassicChoiceRows => Session != null ? Picture.Text : null;

        private UWConversationInput _inputField;

        /// <summary>The keys, the clicks, the pad and the typed answer.</summary>
        private UWConversationInput Typing => _inputField ?? (_inputField = new UWConversationInput(Scene, View.Scroll, Font, DrawScroll));

        private UWFont Font()
        {
            return _data != null && _data.GameData.Fonts != null ? _data.GameData.Fonts.Get(UWFonts.FontType.Normal) : null;
        }

        // ------------------------------------------------- Opening

        /// <summary>The conversation with this creature in its slot begins; false when there is none to run.</summary>
        public bool Begin(UWNpc npc, int slot)
        {
            DataImport data = Scene.Session.World.Data;

            if (data == null || data.GameData.Conversations == null || !data.GameData.Conversations.IsLoaded)
                return false;

            UWConversationSession session = new UWConversationSession(data, npc, slot, Scene.Session);

            if (session.IsFinished && session.Lines.Count == 0)
                return false;

            _data = data;
            _partner = npc;
            View.Begin(session, npc, slot, Game.Player);
            Forget();

            Scene.Screens.IsConversationOpen = true;
            Scene.Holds.SetTalking(true);
            Game.Opened();
            Picture.Open(data, View, npc, slot);

            session.Advance();
            Redraw();

            return true;
        }

        /// <summary>What the last conversation left of its waits.</summary>
        private void Forget()
        {
            _closing = false;
            _endHoldWaits = false;
            _openedFrame = Time.frameCount;
            _buttonsUpFrame = -1;
            _holdTimed = false;
        }

        // ------------------------------------------------- The frame

        /// <summary>A frame of the conversation; nothing without one.</summary>
        internal void Tick()
        {
            UWConversationSession session = Session;

            if (session == null || _closing)
                return;

            // Before the waits, so the slots stand at once when the first line waits.
            if (session.Trade != null && session.Trade.Version != Picture.TradeVersionShown)
                Picture.DrawTrade(View);

            // "Move how many?" or a question stands in the answers' place and has the input.
            if (View.Scroll.IsInputShown || UpdateText())
                return;

            // THE LOOK'S TEXT gives way after its two seconds, or at once on a left click or (classic) a key, which only brings
            // the answers back and chooses nothing, as in the original. Nothing else runs while it stands: no answer is chosen under it.
            if (View.Scroll.IsLookShown)
            {
                // [MORE] AND THE BUTTONS' RELEASE after the last page are the scroll's (UWConversationScroll.StepLook).
                if (View.Scroll.StepLook(Font(), Time.frameCount, Time.unscaledTime, Input.Mouse.LeftReleased,
                    Input.Mouse.LeftHeld || Input.Mouse.RightHeld, !IsModern && Typing.AnyKeyPressed, _pageOn ?? (_pageOn = PageOn)))
                    DrawScroll();

                return;
            }

            if (session.IsAskingText)
            {
                UpdateTypedAnswer(session);

                return;
            }

            if (Typing.IsTyping)
                Typing.EndTyping();

            // "[MORE]": any key or button fetches the rest of the text.
            if (View.MorePending)
            {
                if (AnyInput())
                    ContinueAfterMore();

                return;
            }

            if (session.IsFinished && session.Choices.Count == 0)
            {
                _closing = true;

                if (!string.IsNullOrEmpty(session.Error))
                    Debug.LogWarning("Conversation ended by an error: " + session.Error);

                StartCoroutine(CloseWithFade());

                return;
            }

            // The answers on the pad, then a digit or a release on a row: the scheme's rows (IUWUiScheme).
            IUWConversationChoiceRows rows = Scene.UiScheme.ConversationChoiceRows;

            Typing.StepChoicesByPad(session, rows, Scene.UiScheme.ConversationHistoryRect, Modern);

            int choice = Typing.ReadChoice(session, IsModern ? Scene.UiScheme.Policy.ConversationChoiceKeys : View.Measures.ChoiceKeys, Released, rows);

            if (choice <= 0)
                return;

            session.Choose(choice);
            Redraw();
        }

        /// <summary>What of the partner's text waits before anything else runs: true while it does.</summary>
        private bool UpdateText()
        {
            // THE MODERN [MORE] AT A PAGE MARK (Policy.PauseAtPageMarks, GitHub issue 39) stands in the answers' place
            // (UWModernConversation) until a key, a click or a pad button. Before the look text's own handling, which would take
            // the click and end the look, not the wait.
            if (IsModern && View.MorePending)
            {
                if (AnyInput())
                {
                    View.Scroll.EndLook();
                    ContinueAfterMore();
                }

                return true;
            }

            // switch_pic acts at once; the wait comes with the partner's next line.
            while (View.PendingPicture != 0)
            {
                Picture.SwitchPartner(View.PendingPicture);
                View.PictureShown();
                Redraw();
            }

            // npc_say's \\P (conv/CONVERSE.C of both games): scroll_wait(0xC8) before each line of the partner, which a key or a
            // click cuts short.
            if (!View.HoldPending)
                return false;

            if (Time.unscaledTime >= _holdUntil || AnyInput())
            {
                _textWaitEndedFrame = Time.frameCount;
                _holdTimed = false;
                View.HoldOver();
                Redraw();
            }

            return true;
        }

        private void ContinueAfterMore()
        {
            _textWaitEndedFrame = Time.frameCount;
            View.ContinueAfterMore();
            Redraw();
        }

        // ------------------------------------------------- The input that ends a wait

        /// <summary>The frame the conversation opened in: the release of the drag that started it
        /// must not count as input here.</summary>
        private int _openedFrame = -1;

        /// <summary>The conversation opened in this frame: its press is the talk's.</summary>
        internal bool OpenedThisFrame => _openedFrame == Time.frameCount;

        /// <summary>The frame both buttons were up for the first time since the opening (or the typing's begin), -1 before that.
        /// </summary>
        private int _buttonsUpFrame = -1;

        /// <summary>A button came up, not the one still held from the Talk that opened the conversation: that
        /// release would end a conversation that only says something, at once. Either button, like everything during a
        /// conversation (scroll_wait: mouse_release first, then the wait for new input).</summary>
        private bool Released()
        {
            if (_buttonsUpFrame < 0 && (!Input.Pointer.HasMouse || (!Input.Mouse.LeftHeld && !Input.Mouse.RightHeld)))
                _buttonsUpFrame = Time.frameCount;

            return _buttonsUpFrame >= 0 && Time.frameCount > _buttonsUpFrame && Input.Pointer.HasMouse
                && (Input.Mouse.LeftReleased || Input.Mouse.RightReleased);
        }

        /// <summary>Released as the input takes it, made once.</summary>
        private System.Func<bool> _released;

        /// <summary>A pad button counts as "any input" now: the keyboard is not taken, the letter grid is not up (the press
        /// types), the conversation did not open in this frame.</summary>
        private bool PadAnyInputOpen => !Typing.IsKeyboardTaken && !Input.Letters.IsShown && !OpenedThisFrame;

        /// <summary>Any input (UWConversationInput.AnyInput): a key but F and Tab, a mouse button on its release, a pad button -
        /// that press is ours, the pad's pointer does not click with it (the input layers ConversationMore and ConversationEnd).</summary>
        private bool AnyInput()
        {
            return Typing.AnyInput(_released ?? (_released = Released), PadAnyInputOpen);
        }

        /// <summary>
        /// "[MORE]" OR A HOLD WAITS FOR ANY PRESS and Tick gets to it: a pad button ends it. Asked when the frame
        /// begins, so that the pad's pointer does not click with that press - its release would fetch the next page as well.
        /// </summary>
        internal bool MoreTakesPad => Session != null
            && (View.HoldPending || (View.MorePending && (IsModern || !Session.IsAskingText)))
            && !Scene.Scroll.IsPromptActive && PadAnyInputOpen;

        /// <summary>THE END'S HOLD WAITS FOR ANY PRESS: the last line before the fade - a pad button ends the wait,
        /// and the pad's pointer does not click with it.</summary>
        internal bool EndTakesPad => _endHoldWaits && PadAnyInputOpen;

        /// <summary>
        /// THE TEXT WAITS - the partner's [MORE], a hold before a line or a \\p, a look's [MORE] - or its wait ended in this
        /// frame: the panels take no click (while the partner's long text waits, a right click looks at nothing; only when the
        /// answers stand). The original's scroll_wait and scroll_more are loops of their own that read nothing else (uw1
        /// ui/SCROLLIO.C:102-120).
        /// </summary>
        public bool IsTextWaiting => Session != null && !_closing
            && (View.MorePending || View.HoldPending || IsLookPaging || _textWaitEndedFrame == Time.frameCount);

        /// <summary>The frame a key or a click ended a wait of the text.</summary>
        private int _textWaitEndedFrame = -1;

        // ------------------------------------------------- The typed answer (babl_ask)

        /// <summary>
        /// The conversation asks for a text - a password, a name. The scroll shows ">" followed by the typed text with an
        /// underscore as cursor. WDIALOG ENDS ON ENTER, ESCAPE OR A CLICK (uw1 conv/CONVERSE.C:580, SCROLLIO.C:505-631): the
        /// ">answer" line stays in the scroll until the next answers come, Escape answers nothing and leaves ">-".
        /// </summary>
        private void UpdateTypedAnswer(UWConversationSession session)
        {
            // wdialog begins with mouse_release: a button still held from before does not end the answer when it comes up.
            if (Typing.BeginTyping())
                _buttonsUpFrame = -1;

            string answer = Typing.UpdateTyping(_released ?? (_released = Released));

            if (answer == null)
                return;

            session.SupplyText(answer);
            Redraw();
        }

        // ------------------------------------------------- Drawing

        /// <summary>When the running hold before a partner's line is over, and whether it has been timed.</summary>
        private float _holdUntil;

        private bool _holdTimed;

        /// <summary>The history brought up to the session and drawn, then the answers' scroll.</summary>
        private void Redraw()
        {
            UWFont font = Font();

            if (font == null)
                return;

            UWConversationView.Policy policy = UWConversationView.Policy.For(View.Measures, font, Scene.UiScheme.Policy);

            View.Refresh(font, policy);

            if (Picture.Text.DrawHistory(font, policy))
                Picture.ApplyEdges(View);

            // A hold that begins now runs its 0xC8 ticks from here, each of the partner's lines its own.
            if (View.HoldPending && !_holdTimed)
                _holdUntil = Time.unscaledTime + View.HoldSeconds;

            _holdTimed = View.HoldPending;

            DrawScroll();
        }

        /// <summary>The answers' scroll as it stands now: while the text waits there is nothing to choose, the answers only come
        /// once everything has been said.</summary>
        private void DrawScroll()
        {
            UWFont font = Font();

            if (font == null || Session == null)
                return;

            View.Scroll.Compose(font, View.Choices, View.MorePending || View.HoldPending || View.PendingPicture != 0);
            Picture.Text.DrawScroll(font, View.Scroll.IsInputShown && Scene.Prompts.ShowsTextCursor
                && UWMessageLogModel.IsCursorOn(Time.unscaledTime));
        }

        // ------------------------------------------------- A look's text in place of the answers

        /// <summary>PageOn as the scroll takes it, made once.</summary>
        private System.Func<bool> _pageOn;

        /// <summary>scroll_wait for the look's [MORE]: a key, a mouse button or a pad button; one page a frame, a click's release no
        /// second one (UWPageInput).</summary>
        private bool PageOn() => Input.Pages.TryConfirm(!Typing.IsKeyboardTaken);

        /// <summary>A look's [MORE] waits, or its last page's click is still held: the session's panels take no click.</summary>
        public bool IsLookPaging => Session != null && View.Scroll.IsLookPaging;

        /// <summary>The left click that cuts the look text short is used up: it chooses no answer
        /// and marks nothing on the classic trade slots either, nor does one while the modern [MORE] waits. True while the text
        /// shows and in the frame it was cut - the trade drags (UWItemDrag, UWClassicTradeDragUw2) ask before they act on a
        /// release, whichever Update runs first.</summary>
        public bool ConsumesLeftClick => View.Scroll.TakesClick(Time.frameCount) || (IsModern && View.MorePending);

        /// <summary>
        /// A LINE SAID IN A CONVERSATION shows in the answer scroll for about two seconds (UWConversationScroll.Look), then
        /// the answers come back. Nothing once the conversation closes: the click was the end's.
        /// </summary>
        public void ShowLookText(string text)
        {
            if (!TakesLook(text))
                return;

            View.Scroll.Look(Font(), text, Time.frameCount, Time.unscaledTime, Input.Mouse.LeftHeld);
            DrawScroll();
        }

        private bool TakesLook(string text) => Session != null && !_closing && Font() != null && !string.IsNullOrEmpty(text);

        /// <summary>A container is not bartered (UWConversationTrade.RefusesContainer): "You cannot barter a container. Instead,
        /// remove the contents you want to trade." in place of the answers. True when it refused.</summary>
        public bool RefusesContainer(UWObject item)
        {
            if (item == null || !UWConversationTrade.RefusesContainer(item))
                return false;

            ShowLookText(Scene.Session.Texts.General(Scene.Session.Game.Texts.GeneralMessage(UWStringIds.CannotBarterContainerMessage)));

            return true;
        }

        /// <summary>
        /// A TEXT IN PLACE OF THE ANSWERS, PAGED: a book or a scroll read in a conversation
        /// (UWMessageLog.ShowPagedText while a conversation is open). leading come before it as printed lines; a text
        /// longer than the answer scroll waits with [MORE] there (UWConversationScroll.LookPaged). The modern answers show it
        /// whole.
        /// </summary>
        public void ShowLookPaged(string text, params string[] leading)
        {
            if (!TakesLook(text))
                return;

            foreach (string line in leading)
                ShowLookText(line);

            if (IsModern)
            {
                ShowLookText(text);

                return;
            }

            View.Scroll.LookPaged(Font(), text, Time.frameCount, Time.unscaledTime, Input.Mouse.LeftHeld);
            DrawScroll();
        }

        // ------------------------------------------------- The trade

        /// <summary>An input's running line in the answers' place, which gives way to it (UWMessageLog.SetPromptMessage). Tick
        /// reads nothing meanwhile.</summary>
        internal void ShowInputLine(string line)
        {
            View.Scroll.ShowInput(line);
            DrawScroll();
        }

        /// <summary>The input was answered: in the classic conversation its line stands for a moment as in the original, in the
        /// modern one the answers come back at once.</summary>
        internal void EndInputLine()
        {
            if (!IsModern && Session != null && !_closing && Font() != null)
                View.Scroll.EndInputAsLook(Font(), Time.frameCount, Time.unscaledTime, Input.Mouse.LeftHeld);
            else
                View.Scroll.EndInput();

            DrawScroll();
        }

        /// <summary>An input's running line stands in the answers' place.</summary>
        internal bool IsInputShown => Session != null && View.Scroll.IsInputShown;

        /// <summary>The classic picture's trade slot under a screen point, the partner's (npc) or the player's.</summary>
        internal bool TryGetTradeSlotAt(Vector2 pointer, out bool npc, out int slot)
        {
            npc = false;
            slot = -1;

            return Session != null && Picture.TryGetTradeSlotAt(pointer, out npc, out slot);
        }

        /// <summary>
        /// UseTradeSlot's taking: count pieces of a trade slot's thing onto the pointer, part of a stack counted off while the
        /// stack stays, the whole leaving its slot. False when it is too heavy (EncumCheck, on both sides and after the count):
        /// the sentence is said and the thing stays where it is.
        /// </summary>
        internal bool TakeFromTrade(UWDragSource source, int count, UWInventoryModel inventory)
        {
            UWConversationTrade trade = Session?.Trade;
            UWObject item = trade != null ? source.Peek(inventory, trade) : null;

            if (item == null)
                return false;

            UWPickupRules.Result check = Scene.Session.PickupRules.CheckFromTrade(item, count, inventory);

            if (!check.CanTake)
            {
                ShowLookText(Scene.Session.Texts.General(check.MessageIndex));

                return false;
            }

            if (count >= item.PieceCount || !source.TakePart(inventory, trade, count))
                source.TakeWhole(inventory, trade);

            return true;
        }

        // ------------------------------------------------- The end

        private bool _closing;

        /// <summary>The conversation has ended and closes (the hold before the fade, the fade): a click is taken by the end.</summary>
        public bool IsClosing => Session != null && _closing;

        /// <summary>The last line's hold before the fade waits for a key or a click (CloseWithFade).</summary>
        private bool _endHoldWaits;

        /// <summary>The black of the end is up.</summary>
        private bool _fading;

        /// <summary>Converse's scroll_wait(0x1F4) when the player spoke last (CONVERSE.C): ticks of the
        /// game clock TICKS.ASM keeps at 256 a second (SCROLLIO.C scroll_wait, GAME_TIME), so 500 / 256,
        /// just under two seconds.</summary>
        private const float EndHoldSeconds = 0x1F4 / 256f;

        private const float FadeSeconds = 1f;

        /// <summary>
        /// A finished conversation stays up for about two seconds or until a key or a click, then the picture fades to black in
        /// one second, the conversation goes, and in another second the game comes back out of the black.
        ///
        /// THE TIMED PAUSE ONLY WHEN THE PLAYER SPOKE LAST and the partner was not left hostile
        /// (UWConversationSession.EndsWithTimedPause, Converse in CONVERSE.C); otherwise the last
        /// line stays until a key or click - the partner's farewell, Biden handing over the scroll
        /// without any answer.
        /// </summary>
        private IEnumerator CloseWithFade()
        {
            bool timed = Session.EndsWithTimedPause;

            _endHoldWaits = true;

            for (float at = 0f; !timed || at < EndHoldSeconds; at += Time.unscaledDeltaTime)
            {
                yield return null;

                if (AnyInput())
                    break;
            }

            _endHoldWaits = false;
            _fading = true;
            Scene.Cover.Show();

            for (float at = 0f; at < FadeSeconds; at += Time.unscaledDeltaTime)
            {
                Scene.Cover.SetAlpha(at / FadeSeconds);
                yield return null;
            }

            Scene.Cover.SetAlpha(1f);
            End();

            if (Game.ReturnsWithEmptyScroll)
            {
                Scene.Scroll.ResetMessages();
                LockControls(true);
            }

            for (float at = 0f; at < FadeSeconds; at += Time.unscaledDeltaTime)
            {
                Scene.Cover.SetAlpha(1f - (at / FadeSeconds));
                yield return null;
            }

            EndFade();
        }

        private void EndFade()
        {
            _fading = false;
            Scene.Cover.Hide();

            if (Game.ReturnsWithEmptyScroll)
                LockControls(false);
        }

        /// <summary>The controls as during the conversation, while the game's picture comes back.</summary>
        private void LockControls(bool locked)
        {
            if (Scene.Scheme != null)
                Scene.Scheme.IsConversationOpen = locked;
        }

        /// <summary>The session ends, its picture goes, and the game does what follows (IUWConversationGame.Ended).</summary>
        private void End()
        {
            UWConversationSession session = Session;
            UWNpc partner = _partner;

            if (Typing.IsTyping)
                Typing.EndTyping();

            session.Abort();
            View.End();
            _closing = false;
            _partner = null;
            Scene.Screens.ConversationGone();
            Scene.Holds.SetTalking(false);
            Picture.Close();
            Game.Ended(session, partner);
        }

        /// <summary>The conversation ended at once, for the smoke run: no last line's hold and no fade, then what follows as after
        /// the script's end.</summary>
        internal void Close()
        {
            StopAllCoroutines();
            _endHoldWaits = false;

            if (_fading)
                EndFade();

            if (Session != null)
                End();
        }

        protected override void Entered()
        {
            JoinInput(UWInputLayer.ConversationAnswer, () => Scene.Screens.IsTypingAnswer);
            JoinInput(UWInputLayer.Paging, () => IsLookPaging);
            JoinInput(UWInputLayer.ConversationMore, () => MoreTakesPad);
            JoinInput(UWInputLayer.ConversationEnd, () => EndTakesPad);
            JoinInput(UWInputLayer.Conversation, () => Scene.Screens.IsConversationOpen);
        }

        /// <summary>The scene goes with the conversation still open: it counts no more.</summary>
        private void OnDestroy()
        {
            if (Session == null)
                return;

            if (Typing.IsTyping)
                Typing.EndTyping();

            Scene.Screens.ConversationGone();
            Scene.Holds.SetTalking(false);
        }
    }
}
