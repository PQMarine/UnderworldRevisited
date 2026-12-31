using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The yes/no question of the message scroll (the anvil's repair,
    /// the trap found on a look) as UWYesNoQuestion - "Yes" preset, Y/J and N only switch the shown
    /// answer, the inputs of a frame end it (both in one frame: no), the asker gets the answer once
    /// the question is closed. Data-free.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckYesNoQuestion()
        {
            Check.Group("Yes/no question (UWYesNoQuestion - cleanup step 5.13)");

            UWYesNoQuestion question = new UWYesNoQuestion();
            List<bool> answers = new List<bool>();

            Check.Bool("yes/no: closed before a question", question.IsOpen, false);

            question.Ask("Attempt repair? ", answers.Add);
            Check.Bool("yes/no: open once asked", question.IsOpen, true);
            Check.Str("yes/no: the question", question.Question, "Attempt repair? ");
            Check.Bool("yes/no: Yes is preset", question.ShownAnswer, true);
            Check.Str("yes/no: the line shows the question and Yes", question.PromptText, "Attempt repair? Yes");

            question.ShowAnswer(false);
            Check.Str("yes/no: N switches the line to No", question.PromptText, "Attempt repair? No");
            Check.Bool("yes/no: and the question still stands", question.IsOpen, true);
            question.ShowAnswer(true);
            Check.Str("yes/no: Y switches it back", question.PromptText, "Attempt repair? Yes");
            Check.Str("yes/no: the line for No", question.PromptTextFor(false), "Attempt repair? No");

            Check.Bool("yes/no: the rule: nothing in, no answer", UWYesNoQuestion.DecideAnswer(false, false, out bool decided), false);
            Check.Bool("yes/no: the rule: yes in is yes", UWYesNoQuestion.DecideAnswer(true, false, out decided) && decided, true);
            Check.Bool("yes/no: the rule: no in is no", UWYesNoQuestion.DecideAnswer(false, true, out decided) && !decided, true);
            Check.Bool("yes/no: the rule: both in is no", UWYesNoQuestion.DecideAnswer(true, true, out decided) && !decided, true);

            Check.Bool("yes/no: no input, no answer", question.TryAnswer(false, false), false);
            Check.Bool("yes/no: still open", question.IsOpen, true);
            Check.Int("yes/no: the asker heard nothing", answers.Count, 0);

            Check.Bool("yes/no: yes ends it", question.TryAnswer(true, false), true);
            Check.Bool("yes/no: closed", question.IsOpen, false);
            Check.Int("yes/no: the asker heard once", answers.Count, 1);
            Check.Bool("yes/no: and heard yes", answers[0], true);
            Check.Bool("yes/no: the last answer", question.LastAnswer, true);

            question.Ask("Attempt repair? ", answers.Add);
            Check.Bool("yes/no: no ends it", question.TryAnswer(false, true), true);
            Check.Bool("yes/no: heard no", answers[1], false);

            question.Ask("Attempt repair? ", answers.Add);
            Check.Bool("yes/no: yes and no in one frame end it", question.TryAnswer(true, true), true);
            Check.Bool("yes/no: as no", answers[2], false);

            // Enter confirms the shown answer - the controller passes it as the inputs.
            question.Ask("Attempt repair? ", answers.Add);
            question.ShowAnswer(false);
            question.TryAnswer(question.ShownAnswer, !question.ShownAnswer);
            Check.Bool("yes/no: Enter on a shown No answers no", answers[3], false);

            // The modern box answers straight.
            question.Ask("Attempt repair? ", answers.Add);
            question.Answer(true);
            Check.Bool("yes/no: the box's OK answers yes", answers[4], true);
            Check.Bool("yes/no: closed by the box", question.IsOpen, false);

            // The asker is forgotten with the answer: an answer without a question reaches nobody.
            question.Answer(false);
            Check.Int("yes/no: an answer without a question reaches nobody", answers.Count, 5);

            // A new question goes to its own asker, and the question is closed before he runs.
            bool wasOpenInAsker = true;
            UWYesNoQuestion next = new UWYesNoQuestion();

            next.Ask("Trap. Disarm? ", yes => wasOpenInAsker = next.IsOpen);
            next.TryAnswer(true, false);
            Check.Bool("yes/no: closed before the asker runs", wasOpenInAsker, false);

            // Asking again from the asker works - the new question stands afterwards.
            next.Ask("First? ", yes => next.Ask("Second? ", null));
            next.TryAnswer(false, true);
            Check.Bool("yes/no: the asker may ask again at once", next.IsOpen, true);
            Check.Str("yes/no: and the new question stands", next.Question, "Second? ");
            Check.Bool("yes/no: with Yes preset again", next.ShownAnswer, true);
            Check.Bool("yes/no: an asker of nothing is fine", next.TryAnswer(true, false), true);
        }
    }
}
