using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE PROMPTS OF THE MESSAGE SCROLL, one for both games (UWSceneObjects.Prompts, made anew with every scene): the yes/no question on the
    /// engine-free UWYesNoQuestion - the anvil's repair, the trap found on a look - and the shrine's mantra on UWTextEntry,
    /// with the modal hold of a typed input. Both read their
    /// keys, mouse and pad here; the world's input loop ticks them in its order (UWWorldInputLoop: both before every modal
    /// gate, the session's question holds the input). The modern scheme's box (UWModernQuestion) answers both. Both questions are the session's (UWSessionPrompt): this shows them.
    /// </summary>
    public sealed class UWPromptController
    {
        private UWInput Input => _scene.Input;

        private readonly UWSceneObjects _scene;

        public UWPromptController(UWSceneObjects scene)
        {
            _scene = scene;
            _yesNo = new UWYesNoPrompt(scene);
        }

        // ------------------------------------------------- Shrine

        /// <summary>The session's question, null without a session.</summary>
        private UWSessionPrompt Prompt => _scene.Session.Prompt;

        /// <summary>Whether a mantra is currently being typed - then the letters belong to the
        /// shrine, not to the key commands (see UWGameUI, key F). The session's text question
        /// (UWSessionPrompt.AskText, asked by UWSessionUse.AskMantra).</summary>
        public bool IsChanting => Prompt != null && Prompt.IsTyping;

        /// <summary>The session's text is on this line (its typing begun, its hold set).</summary>
        private bool _showing;

        /// <summary>
        /// THE SHRINE ASKS FOR THE MANTRA (the session's text question: its text, the
        /// ten letters, the chant after the answer and the game's stand). Typing works as for a map
        /// note - the characters come via onTextInput, backspace and enter are handled here.
        ///
        /// AS THE ORIGINAL'S INPUT LINE (ProcessTypedInput_seg043_37F0_A5E): the pointer is gone and a mouse button ends it.
        /// The input holds everything - the pointer is hidden, the world stands still and no
        /// click reaches the game - and it ends on Enter, Escape or any mouse button. A mouse
        /// button takes the typed text as Enter does (the shrine does not look at how it ended);
        /// Escape puts "-" behind the prompt and chants the empty text, which is "That is not a
        /// mantra.". The session keeps the input until a button that ended it is up.
        /// </summary>
        private void Show()
        {
            _showing = true;

            MantraEntry().Begin();

            HoldForTypedInput(true);
            SetMantraLine(Prompt.TextPrompt);
        }

        /// <summary>
        /// The running line "Chant the mantra: ..." in the message scroll - the CLASSIC scheme's only:
        /// the modern scheme shows the prompt and the typed text in its box (UWModernQuestion), and
        /// its message log never holds the line.
        /// With no line written, nothing is left to drop or end there.
        /// </summary>
        private void SetMantraLine(string line)
        {
            if (_scene.UiScheme.Policy.MantraLineInScroll)
                _scene.Scroll.SetPromptMessage(line);
        }

        /// <summary>The modal hold of a typed input (UWControlScheme.HoldUiModal): the scheme's
        /// pointer and the world while the text is typed.</summary>
        private const string TypedInputHold = "typed input";

        private void HoldForTypedInput(bool hold)
        {
            UWControlScheme scheme = _scene.ControlScheme;

            if (scheme != null)
                scheme.SetUiModal(TypedInputHold, hold);

            // The modern scheme's box shows the pointer (UWModernQuestion) - hidden here it stayed
            // invisible under it (as with the yes/no questions).
            if (_scene.UiScheme.Policy.PromptHidesPointer)
                Input.Pointer.IsShown = !hold;
        }

        /// <summary>For the modern scheme's mantra box (UWModernQuestion): the typed text so far.</summary>
        public string MantraText => Prompt != null ? Prompt.Text : string.Empty;

        /// <summary>The mantra box's OK (as Enter) or Cancel (as Escape), clicked with a mouse button.</summary>
        public void FinishMantra(bool cancel)
        {
            if (IsChanting)
                EndMantra(cancel, true);
        }

        /// <summary>The mantra's typing (UWTextEntry: the text events, the keys
        /// where none arrive, one filter).</summary>
        private UWTextEntry _mantraEntry;

        private UWTextEntry MantraEntry()
        {
            if (_mantraEntry == null)
                _mantraEntry = new UWTextEntry(_scene.Input, OnMantraInput);

            return _mantraEntry;
        }

        private void OnMantraInput(char character)
        {
            if (!IsChanting)
                return;

            Prompt.Type(character);
            SetMantraLine(Prompt.TextPrompt + Prompt.Text);
        }

        /// <summary>The mantra's keys and mouse, once a frame: true while the mantra is typed - then
        /// nothing else of the world's input runs (UWWorldInputLoop).</summary>
        public bool UpdateMantra()
        {
            if (!IsChanting)
            {
                // Answered elsewhere, or the session went: the line's typing ends here.
                if (_showing)
                    EndShowing();

                return false;
            }

            // The shrine asked (UWSessionUse.AskMantra): the question comes onto the line now.
            if (!_showing)
                Show();

            Keyboard keyboard = Input.Keyboard;

            if (keyboard == null)
                return true;

            if (UWTextEntry.BackspacePressed && Prompt.Text.Length > 0)
            {
                Prompt.Backspace();

                SetMantraLine(Prompt.TextPrompt + Prompt.Text);
            }

            // Where no text events arrive (Linux), the keys themselves (UWTypedKeys).
            MantraEntry().ReadKeys();

            // Read straight from the mouse: UWMouseButtons is blocked for the game meanwhile.
            // The modern scheme's box takes the mouse: OK and Cancel (UWModernQuestion).
            bool byMouse = _scene.UiScheme.Policy.MouseButtonEndsMantra && Input.Pointer.HasMouse && (Input.Pointer.LeftPressed
                || Input.Pointer.RightPressed || Input.Pointer.MiddlePressed);

            bool done = UWTextEntry.EnterPressed || byMouse;

            bool cancel = !done && _scene.InputLayers.Takes(UWInputLayer.Mantra);

            if (!done && !cancel)
                return true;

            EndMantra(cancel, byMouse);

            return true;
        }

        private void EndShowing()
        {
            _showing = false;
            MantraEntry().End();
            HoldForTypedInput(false);
        }

        private void EndMantra(bool cancel, bool byMouse)
        {
            UWSessionPrompt prompt = Prompt;

            // THE MODERN SCHEME: cancelling (Cancel, the right button, Escape) leaves no trace -
            // nothing is chanted, and its messages never hold the line (SetMantraLine); the classic scheme keeps the original's dash and "That is
            // not a mantra."
            if (cancel && !_scene.UiScheme.Policy.CancelledMantraChantsDash)
            {
                EndShowing();
                prompt.DropText(byMouse);

                return;
            }

            // Escape: the original writes a dash for the answer and chants the empty text.
            if (cancel)
                SetMantraLine(prompt.TextPrompt + "-");

            _scene.Scroll.EndPromptMessage();
            EndShowing();

            // The chant follows the answer (the session hands the text to the shrine's port, UWUsePortUw1.Chant).
            prompt.AnswerText(cancel, byMouse);
        }

        // ------------------------------------------------- Yes/no questions

        /// <summary>
        /// A YES/NO QUESTION IN THE MESSAGE SCROLL - repairing and the trap found on a look ask the
        /// same way, as in the original: the pointer disappears while the question stands;
        /// "Yes" is preset; Y (and J) and N only switch the shown answer, Enter confirms it, Escape
        /// answers no; a RIGHT click confirms "Yes", a LEFT click turns it into "No" and cancels -
        /// in the modern scheme a box with OK and Cancel takes the mouse (UWModernQuestion).
        /// Not in the frame the question was asked, whose click chose the item.
        ///
        /// The question, the shown answer, the both-in-one-frame rule, the asker's callback and the
        /// game's stand are the session's (UWSessionPrompt); the keys, buttons and pad
        /// presses that mean yes or no, the asked frame and the hidden pointer are read and kept here.
        /// </summary>
        private readonly UWYesNoPrompt _yesNo;

        /// <summary>Returns true while the question is running; the rest of the flow is paused
        /// then.</summary>
        public bool UpdateYesNo()
        {
            return _yesNo.Update();
        }

        /// <summary>A yes/no question is up, or was answered in this frame: nothing else has the input.</summary>
        public bool IsAskingYesNo => _yesNo.IsOpen || _yesNo.EndedFrame == Time.frameCount;

        /// <summary>For the modern scheme's question box (UWModernQuestion): the open question's text, else null.</summary>
        public string YesNoQuestion => _yesNo.IsOpen ? _yesNo.Question : null;

        /// <summary>The modern question box's OK (true) or Cancel (false).</summary>
        public void AnswerYesNo(bool yes, bool byMouse = true)
        {
            _yesNo.AnswerNow(yes, byMouse);
        }

        /// <summary>Whether the scroll's running line shows a blinking text cursor. A yes/no question
        /// does not, as in the original: its answer is chosen with Y and N, not typed.</summary>
        public bool ShowsTextCursor => _scene.Scroll.IsPromptActive && !IsAskingYesNo;
    }
}
