#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A YES/NO QUESTION IN THE MESSAGE SCROLL - repairing on the
    /// anvil and the trap found on a look ask the same way, as the original does: "Yes" is preset
    /// and shown behind the question; Y (and J) and N only switch the shown answer; Enter confirms
    /// the shown one; Escape answers no; in the classic scheme a RIGHT click confirms "Yes" and a
    /// LEFT click answers "No", the pad's A yes and B no; the modern scheme answers in its own box
    /// with OK and Cancel. The question and its answer stay in the log.
    ///
    /// This is the state and the rule: what is shown, which inputs end it and what the answer is
    /// when both came in one frame (no). Which key, button or pad press means yes or no, the frame
    /// the question was asked in (whose click chose the item) and the hidden pointer are the
    /// controller's (UWPromptController).
    /// </summary>
    public sealed class UWYesNoQuestion
    {
        /// <summary>The words behind the question - the original's (msg.question.yes, .no).</summary>
        public static string YesWord => UWText.T("msg.question.yes");

        public static string NoWord => UWText.T("msg.question.no");

        private Action<bool>? _answered;

        /// <summary>A question is standing.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>The question without its answer, so the line can be rewritten with "No".
        /// Null while none has been asked.</summary>
        public string Question { get; private set; } = string.Empty;

        /// <summary>The answer shown behind the question - Yes until N switches it; Enter confirms
        /// it.</summary>
        public bool ShownAnswer { get; private set; } = true;

        /// <summary>The answer the last question ended with.</summary>
        public bool LastAnswer { get; private set; }

        /// <summary>The line in the scroll: the question and the shown answer.</summary>
        public string PromptText => PromptTextFor(ShownAnswer);

        /// <summary>The line with this answer - "Yes" while the question stands, the answer given
        /// once it ended.</summary>
        public string PromptTextFor(bool yes)
        {
            return Question + (yes ? YesWord : NoWord);
        }

        /// <summary>Asks: "Yes" preset; answered gets the answer when the question ends.</summary>
        public void Ask(string question, Action<bool> answered)
        {
            IsOpen = true;
            Question = question;
            ShownAnswer = true;
            _answered = answered;
        }

        /// <summary>Y, J or N: only the shown answer changes.</summary>
        public void ShowAnswer(bool yes)
        {
            ShownAnswer = yes;
        }

        /// <summary>
        /// The inputs of one frame that mean yes and no (whichever keys, buttons or pad presses the
        /// controller read as such): nothing ends the question (false); both in one frame answer
        /// no; else the one that came in. True when the question ended.
        /// </summary>
        public bool TryAnswer(bool yes, bool no)
        {
            if (!DecideAnswer(yes, no, out bool answer))
                return false;

            Answer(answer);

            return true;
        }

        /// <summary>The rule alone, for a controller that writes the line before it answers: nothing
        /// in (false, no answer); both in one frame: no; else the one that came in.</summary>
        public static bool DecideAnswer(bool yes, bool no, out bool answer)
        {
            answer = yes && !no;

            return yes || no;
        }

        /// <summary>Ends the question with this answer and hands it to the asker. The question is
        /// closed before the asker runs, so it may ask again at once.</summary>
        public void Answer(bool yes)
        {
            IsOpen = false;
            LastAnswer = yes;

            Action<bool>? answered = _answered;

            _answered = null;

            if (answered != null)
                answered(yes);
        }
    }
}
