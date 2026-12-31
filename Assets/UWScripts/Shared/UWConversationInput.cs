using System;
using System.Collections.Generic;
using UnderworldRevisited.ModernUi;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE CONVERSATION'S INPUT, for UWConversationScreen:
    ///
    ///   - whether another window has the keys (IsKeyboardTaken: the help's notes, the split box, a count prompt - not the
    ///     conversation's own typed answer);
    ///   - a key that counts as "any input" for [MORE] and the holds (not F, the font toggle, nor Tab, the help);
    ///   - the answers on the d-pad and the stick (UWPadEntryStepper over the rows' rectangles, the modern history scrolled);
    ///   - an answer chosen by its digit or by a release on its row (IUWConversationChoiceRows; the modern rows take the left
    ///     button only, UWUiSchemePolicy.ConversationRightClickChooses);
    ///   - the typed answer (babl_ask, wdialog): the line begun, Enter, Escape (">-") or a release ends it, Backspace edits it,
    ///     the words kept for the scroll (UWConversationScroll.KeepTyped).
    ///
    /// The screen says when a mouse release counts, when a pad button does, how many digit keys choose and which rows stand
    /// there, and it draws.
    /// </summary>
    public sealed class UWConversationInput
    {
        private UWInput Input => _scene.Input;

        private readonly UWConversationScroll _scroll;

        private readonly Func<UWFont> _font;

        private readonly Action _drawTyped;

        private UWTextEntry _entry;

        private readonly UWSceneObjects _scene;

        private readonly UWPadEntryStepper _choiceStepper = new UWPadEntryStepper();

        private readonly List<Rect> _choiceRects = new List<Rect>();

        /// <summary>The answers the stepper last saw - new ones snap the pointer onto the first.</summary>
        private string _steppedChoices;

        /// <summary>wdialog's Escape answer as the scroll shows it.</summary>
        public const string EscapedAnswer = "-";

        /// <param name="drawTyped">Draws the typed line (and the typed lines before it).</param>
        public UWConversationInput(UWSceneObjects scene, UWConversationScroll scroll, Func<UWFont> font, Action drawTyped)
        {
            _scene = scene;
            _scroll = scroll;
            _font = font;
            _drawTyped = drawTyped;
        }

        /// <summary>The answer is being typed (babl_ask); the others ask UWOpenScreens.IsTypingAnswer.</summary>
        public bool IsTyping => _scroll.IsTyping;

        /// <summary>While the help has the keyboard (typing in its notes, reading the manual), or anything else takes typed
        /// keys - the modern split box, the bags' menu, a count prompt (UWInput.IsTextEntryActive) - the conversation hears
        /// no key: a digit typed there must not choose an answer. Its own typed answer is the one entry it keeps.</summary>
        public bool IsKeyboardTaken => _scene.HelpBlocksGameKeys || (Input.IsTextEntryActive && !IsTyping);

        /// <summary>A key for "any input" ([MORE], the holds, the end): not while the keys are taken, and not F (the font
        /// toggle) or Tab (the help), which would page [MORE] or end the hold along with what they do.</summary>
        public bool AnyKeyPressed
        {
            get
            {
                Keyboard keyboard = Input.Keyboard;

                return keyboard != null && !IsKeyboardTaken && UWTextEntry.AnyKeyPressed
                    && !keyboard.fKey.wasPressedThisFrame && !keyboard.tabKey.wasPressedThisFrame;
            }
        }

        /// <summary>
        /// "ANY INPUT" ([MORE], the holds, the end): a key (AnyKeyPressed), else a mouse release that counts (released), else a
        /// pad button while padOpen. The mouse release and the pad button only read this frame's presses, so
        /// their order does not change the answer.
        /// </summary>
        public bool AnyInput(Func<bool> released, bool padOpen)
        {
            if (AnyKeyPressed || Input.Script.TakePagePress())
                return true;

            if (released != null && released())
                return true;

            return padOpen && Input.Pad.AnyPressed(false);
        }

        // ------------------------------------------------- The answers

        /// <summary>
        /// THE ANSWERS ON THE D-PAD AND THE LEFT STICK: they put the pointer onto the next answer, A (the pad's click)
        /// chooses it; a new set of answers snaps it onto the first while the pad is in use. rows null: nothing (the modern
        /// rows not up); history the modern history the stick scrolls, else empty.
        /// </summary>
        public void StepChoicesByPad(UWConversationSession session, IUWConversationChoiceRows rows, Rect history,
            UWModernUi modern)
        {
            // A thing's menu in the bags beside the conversation has the d-pad for its entries.
            if (modern.IsBagMenuOpen || modern.IsBagSplitOpen)
                return;

            if (session == null || session.Choices.Count == 0)
            {
                _steppedChoices = null;
                return;
            }

            if (rows == null)
                return;

            rows.GetChoiceRects(_choiceRects);

            if (_choiceRects.Count == 0)
                return;

            string choices = session.Choices.Count + "|" + session.Choices[0];

            if (choices != _steppedChoices)
            {
                _steppedChoices = choices;
                _choiceStepper.Opened(Input);
            }

            _choiceStepper.Update(Input, _choiceRects, history);
        }

        /// <summary>The answer chosen this frame, 1 for the first, 0 for none: its digit key (the first keys answers), or a
        /// release (released, asked only when no digit chose) on its row - the modern rows take the left
        /// button only.</summary>
        public int ReadChoice(UWConversationSession session, int keys, Func<bool> released, IUWConversationChoiceRows rows)
        {
            Keyboard keyboard = Input.Keyboard;

            if (keyboard != null && !IsKeyboardTaken)
            {
                for (int at = 0; at < session.Choices.Count && at < keys; at++)
                {
                    if (keyboard[Key.Digit1 + at].wasPressedThisFrame)
                        return at + 1;
                }
            }

            if (!released())
                return 0;

            if (!_scene.UiScheme.Policy.ConversationRightClickChooses && !Input.Mouse.LeftReleased)
                return 0;

            return rows != null ? rows.ChoiceAt(Input.Pointer.Position) : 0;
        }

        // ------------------------------------------------- The typed answer (babl_ask)

        /// <summary>The typed line begins when it has not: true in the frame it began.</summary>
        public bool BeginTyping()
        {
            if (IsTyping)
                return false;

            _scroll.BeginTyping();
            _scene.Screens.IsTypingAnswer = true;
            Entry().Begin();
            _drawTyped();

            return true;
        }

        /// <summary>
        /// The typed line's frame (after BeginTyping): Enter, Escape (the input layers') or a
        /// release (released) ends it - its words stay in the scroll, Escape's as ">-" - and the answer comes
        /// back (empty on Escape); null while it goes on. Backspace edits it; where no text events arrive (Linux), the keys
        /// themselves are read (UWTypedKeys). Nothing while another window has the keys.
        /// </summary>
        public string UpdateTyping(Func<bool> released)
        {
            if (IsKeyboardTaken)
                return null;

            bool escape = _scene.InputLayers.Takes(UWInputLayer.ConversationAnswer);

            if (UWTextEntry.EnterPressed || escape || released())
            {
                string answer = escape ? string.Empty : _scroll.TypedAnswer;

                _scroll.KeepTyped(escape ? EscapedAnswer : answer);
                EndTyping();

                return answer;
            }

            if (UWTextEntry.BackspacePressed && _scroll.Backspace())
                _drawTyped();

            Entry().ReadKeys();

            return null;
        }

        /// <summary>The typed line ends without an answer (the conversation closes, the answers came back).</summary>
        public void EndTyping()
        {
            _scroll.EndTyping();
            _scene.Screens.IsTypingAnswer = false;
            Entry().End();
        }

        private UWTextEntry Entry()
        {
            if (_entry == null)
                _entry = new UWTextEntry(_scene.Input, OnTyped);

            return _entry;
        }

        private void OnTyped(char letter)
        {
            if (IsTyping && !IsKeyboardTaken && _scroll.TryType(letter, _font()))
                _drawTyped();
        }
    }
}
