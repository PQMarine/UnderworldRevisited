#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SESSION'S QUESTIONS: the original's blocking loops - wyorn, the yes or no question (the trap found on a look, the
    /// repair on the anvil), and wdialog, the typed answer ("Move how many?", AskHowMany; "Chant the mantra: ",
    /// mantra_advance). One stands at a time. The question, what follows the answer and the game's stand are the session's,
    /// in both games: an Ask opens it and holds the clock (UWClockHolds.QuestionHold), its answer closes it and hands the
    /// answer to the asker.
    ///
    /// ONE RULE FOR THE PRESS THAT ANSWERED: HoldsInput stands while a question is up, through the frame of its answer, and -
    /// when a mouse button answered - until every button is up (FrameBegins' buttonsHeld), so the press, its hold and its
    /// release do nothing more in the game, and the next press acts as any. The clock goes with it, at the first frame after.
    ///
    /// The windows only show the questions: the first game's prompt line, the second game's scroll and the modern boxes
    /// read the keys, buttons and pad presses (UWYesNoPrompt, UWCountPrompt, the mantra's UWPromptController) and answer
    /// here.
    /// </summary>
    public sealed class UWSessionPrompt
    {
        private readonly UWGameSession _session;

        /// <summary>The clock stands for a question (QuestionHold).</summary>
        private bool _held;

        /// <summary>The session's frame the last question was answered in.</summary>
        private int _answeredFrame = -1;

        /// <summary>A mouse button answered the last question: the input stays held until every button is up.</summary>
        private bool _waitsForButtons;

        private Action<int>? _counted;

        private Action<string>? _typed;

        public UWSessionPrompt(UWGameSession session)
        {
            _session = session;
        }

        // ------------------------------------------------- The yes or no question (wyorn)

        /// <summary>The question with its shown answer.</summary>
        public UWYesNoQuestion Question { get; } = new UWYesNoQuestion();

        /// <summary>A yes or no question stands.</summary>
        public bool IsAskingYesNo => Question.IsOpen;

        /// <summary>Asks: "Yes" preset, the game standing until the answer; answered gets it. False when a question is
        /// up already (the trap search and the repair ask only while none stands).</summary>
        public bool Ask(string question, Action<bool> answered)
        {
            if (IsAsking)
                return false;

            Hold();
            Question.Ask(question, answered);

            return true;
        }

        /// <summary>The answer: the question closes, then the asker runs (it may ask again at once). byButton: a mouse
        /// button gave it.</summary>
        public void Answer(bool yes, bool byButton = false)
        {
            if (!Question.IsOpen)
                return;

            Answered(byButton);
            Question.Answer(yes);
        }

        // ------------------------------------------------- The count (AskHowMany)

        /// <summary>The count typed: "Move how many?" with its number (the classic prompt's rules, UWCountInput).</summary>
        public UWCountInput Count { get; } = new UWCountInput(UWCountInput.ClassicPrompt);

        /// <summary>"Move how many?" stands.</summary>
        public bool IsCounting => Count.IsOpen;

        /// <summary>Asks how many of a stack of maximum ("1" preset); counted gets the count taken, 0 for nothing.
        /// False when a question is up already.</summary>
        public bool AskCount(int maximum, Action<int> counted)
        {
            if (IsAsking)
                return false;

            Hold();
            _counted = counted;
            Count.Begin(maximum);

            return true;
        }

        /// <summary>The count's answer: count above 0 takes that many (at most the stack), 0 or less takes nothing (the
        /// cancel, a typed 0). The count closes, then the asker gets what was taken.</summary>
        public void AnswerCount(int count, bool byButton = false)
        {
            if (!Count.IsOpen)
                return;

            Answered(byButton);

            if (count > 0)
                Count.Commit(count);
            else
                Count.Cancel();

            int taken = count > 0 ? Count.TakenCount : 0;
            Action<int>? counted = _counted;

            _counted = null;
            counted?.Invoke(taken);
        }

        // ------------------------------------------------- The typed text (wdialog: the mantra)

        /// <summary>A text is being typed.</summary>
        public bool IsTyping { get; private set; }

        /// <summary>The words before the typed text ("Chant the mantra: ").</summary>
        public string TextPrompt { get; private set; } = string.Empty;

        /// <summary>The text typed so far.</summary>
        public string Text { get; private set; } = string.Empty;

        /// <summary>The most letters the text takes.</summary>
        public int TextLimit { get; private set; }

        /// <summary>Asks for a text of at most limit letters after prompt; typed gets it. False when a question is up
        /// already.</summary>
        public bool AskText(string prompt, int limit, Action<string> typed)
        {
            if (IsAsking)
                return false;

            Hold();
            _typed = typed;
            TextPrompt = prompt;
            TextLimit = limit;
            Text = string.Empty;
            IsTyping = true;

            return true;
        }

        /// <summary>A letter typed: kept while the text has room.</summary>
        public void Type(char letter)
        {
            if (IsTyping && Text.Length < TextLimit)
                Text += letter;
        }

        /// <summary>Backspace: the last letter goes.</summary>
        public void Backspace()
        {
            if (IsTyping && Text.Length > 0)
                Text = Text.Substring(0, Text.Length - 1);
        }

        /// <summary>The text's answer: empty answers with nothing typed (the classic Escape, which the original answers
        /// with the empty text); the asker gets the text. byButton: a mouse button ended it.</summary>
        public void AnswerText(bool empty = false, bool byButton = false)
        {
            if (!IsTyping)
                return;

            if (empty)
                Text = string.Empty;

            string text = Text;
            Action<string>? typed = _typed;

            EndText(byButton);
            typed?.Invoke(text);
        }

        /// <summary>The text dropped: the asker hears nothing (the modern box's Cancel).</summary>
        public void DropText(bool byButton = false)
        {
            if (IsTyping)
                EndText(byButton);
        }

        private void EndText(bool byButton)
        {
            Answered(byButton);
            IsTyping = false;
            _typed = null;
            Text = string.Empty;
        }

        // ------------------------------------------------- One question, one hold

        /// <summary>A question stands, of whatever kind.</summary>
        public bool IsAsking => Question.IsOpen || Count.IsOpen || IsTyping;

        /// <summary>The game's input is the question's: while one stands, through the frame of its answer, and after an
        /// answer given by a mouse button until every button is up.</summary>
        public bool HoldsInput => IsAsking || _session.Frame == _answeredFrame || _waitsForButtons;

        /// <summary>The mouse buttons are still the answer's (the press that answered is held or not yet let go).</summary>
        public bool WaitsForButtons => _waitsForButtons;

        private void Hold()
        {
            if (_held)
                return;

            _held = true;
            _session.Program.ClockHolds.Hold(UWClockHolds.QuestionHold);
        }

        private void Answered(bool byButton)
        {
            _answeredFrame = _session.Frame;

            if (byButton)
                _waitsForButtons = true;
        }

        /// <summary>A frame begins (UWGameSession.BeginFrame): with every button up an answer's buttons are let go; a hold
        /// whose question was answered in an earlier frame and whose buttons are up goes.</summary>
        internal void FrameBegins(bool buttonsHeld)
        {
            if (_waitsForButtons && !buttonsHeld)
                _waitsForButtons = false;

            if (_held && !IsAsking && _session.Frame > _answeredFrame && !_waitsForButtons)
            {
                _held = false;
                _session.Program.ClockHolds.Release(UWClockHolds.QuestionHold);
            }
        }
    }
}
