using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The count typed for "Move how many?" and the modern split box
    /// read one UWCountInput - the typing, Backspace, the maximum, the d-pad's repeat (0.35 s, then
    /// every 0.07 s, by ten after 2 s), the commit's clamp and the cancel; and what the two prompts
    /// do differently (wrap or clamp at the ends, clamp while typing, a digit after a step, Enter on
    /// 0). Data-free.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckCountInput()
        {
            Check.Group("Count input (UWCountInput - cleanup step 5.13)");

            CheckCountTyping();
            CheckCountStepping();
            CheckCountRepeat();
            CheckCountCommit();
        }

        private static void CheckCountTyping()
        {
            UWCountInput classic = new UWCountInput(UWCountInput.ClassicPrompt);

            classic.Begin(13);
            Check.Bool("typing: open after Begin", classic.IsOpen, true);
            Check.Str("typing: the preset 1", classic.Text, "1");
            Check.Int("typing: the preset as a number", classic.Value, 1);
            Check.Bool("typing: the first key is pending", classic.IsFirstKey, true);
            Check.Int("typing: the maximum", classic.Maximum, 13);

            classic.TypeDigit(7);
            Check.Str("typing: the first digit replaces the 1", classic.Text, "7");
            classic.TypeDigit(5);
            Check.Str("typing: the next digit appends", classic.Text, "75");
            Check.Int("typing: 75 is read", classic.Value, 75);
            Check.Bool("typing: the classic prompt shows more than the stack", classic.Value > classic.Maximum, true);

            classic.Backspace();
            Check.Str("backspace: the last digit goes", classic.Text, "7");
            classic.Backspace();
            Check.Str("backspace: down to nothing", classic.Text, string.Empty);
            classic.Backspace();
            Check.Str("backspace: nothing stays nothing", classic.Text, string.Empty);
            Check.Int("backspace: nothing reads as 0", classic.Value, 0);
            Check.Bool("backspace: nothing is no number", classic.HasTypedNumber, false);

            // The classic rule: the preset goes on the first key press, whichever key.
            classic.Begin(13);
            classic.FirstKeyPressed();
            Check.Str("first key: a key that is no digit empties the field", classic.Text, string.Empty);
            Check.Bool("first key: and the preset is gone", classic.IsFirstKey, false);
            classic.TypeDigit(4);
            Check.Str("first key: the digit after it appends to nothing", classic.Text, "4");
            classic.FirstKeyPressed();
            Check.Str("first key: a later key changes nothing", classic.Text, "4");

            classic.Begin(13);
            classic.Backspace();
            Check.Str("first key: backspace on the preset takes the 1", classic.Text, string.Empty);

            // The modern box clamps while typing and never clears on a key that is no digit.
            UWCountInput modern = new UWCountInput(UWCountInput.ModernSplitBox);

            modern.Begin(13);
            modern.TypeDigit(9);
            Check.Str("modern typing: 9 of 13", modern.Text, "9");
            modern.TypeDigit(9);
            Check.Str("modern typing: 99 becomes the stack at once", modern.Text, "13");
            modern.TypeDigit(0);
            Check.Str("modern typing: 130 becomes the stack again", modern.Text, "13");
            modern.Backspace();
            Check.Str("modern backspace: 1", modern.Text, "1");
            Check.Bool("modern backspace: the next digit appends", modern.IsFirstKey, false);
            modern.TypeDigit(2);
            Check.Str("modern typing: 12", modern.Text, "12");
        }

        private static void CheckCountStepping()
        {
            UWCountInput classic = new UWCountInput(UWCountInput.ClassicPrompt);

            classic.Begin(5);
            classic.Step(1);
            Check.Str("wrap: 1 up is 2", classic.Text, "2");
            Check.Bool("wrap: a digit after a step appends (classic)", classic.IsFirstKey, false);
            classic.Step(1);
            classic.Step(1);
            classic.Step(1);
            Check.Str("wrap: up to the maximum", classic.Text, "5");
            classic.Step(1);
            Check.Str("wrap: past the maximum round to 1", classic.Text, "1");
            classic.Step(-1);
            Check.Str("wrap: below 1 round to the maximum", classic.Text, "5");

            classic.Begin(13);
            classic.Step(UWCountInput.FastStep);
            Check.Str("wrap: by ten from 1 is 11", classic.Text, "11");
            classic.Step(UWCountInput.FastStep);
            Check.Str("wrap: by ten past the end stops at the end first", classic.Text, "13");
            classic.Step(UWCountInput.FastStep);
            Check.Str("wrap: by ten from the end rounds to 1", classic.Text, "1");
            classic.Step(-UWCountInput.FastStep);
            Check.Str("wrap: by ten down from 1 rounds to the maximum", classic.Text, "13");
            classic.Step(-UWCountInput.FastStep);
            Check.Str("wrap: by ten down from 13 is 3", classic.Text, "3");
            classic.Step(-UWCountInput.FastStep);
            Check.Str("wrap: by ten down past 1 stops at 1 first", classic.Text, "1");

            classic.Begin(13);
            classic.FirstKeyPressed();
            classic.Step(1);
            Check.Str("wrap: an empty field counts as 1, so up is 2", classic.Text, "2");

            UWCountInput modern = new UWCountInput(UWCountInput.ModernSplitBox);

            modern.Begin(5);
            modern.Step(-1);
            Check.Str("clamp: 1 down stays 1", modern.Text, "1");
            modern.Step(1);
            Check.Str("clamp: 1 up is 2", modern.Text, "2");
            Check.Bool("clamp: a digit after a step replaces (modern)", modern.IsFirstKey, true);
            modern.TypeDigit(4);
            Check.Str("clamp: and does replace", modern.Text, "4");
            modern.Step(UWCountInput.FastStep);
            Check.Str("clamp: by ten past the end stops at the end", modern.Text, "5");
            modern.Step(1);
            Check.Str("clamp: and stays there", modern.Text, "5");
            modern.Step(-UWCountInput.FastStep);
            Check.Str("clamp: by ten below 1 stops at 1", modern.Text, "1");

            modern.Begin(5);
            modern.TypeDigit(3);
            modern.Backspace();
            modern.Step(1);
            Check.Str("clamp: an empty field counts as 0, so up is 1", modern.Text, "1");
        }

        private static void CheckCountRepeat()
        {
            Check.Bool("repeat: the first repeat after 0.35 s", UWCountInput.FirstRepeatSeconds == 0.35f, true);
            Check.Bool("repeat: then every 0.07 s", UWCountInput.RepeatSeconds == 0.07f, true);
            Check.Bool("repeat: by ten after 2 s", UWCountInput.FastAfterSeconds == 2f, true);
            Check.Int("repeat: the fast step is ten", UWCountInput.FastStep, 10);

            UWCountInput input = new UWCountInput(UWCountInput.ClassicPrompt);

            input.Begin(100);
            Check.Bool("repeat: nothing held, nothing steps", input.HoldDirection(0, 10f), false);
            Check.Bool("repeat: the press steps at once", input.HoldDirection(1, 10f), true);
            Check.Str("repeat: to 2", input.Text, "2");
            Check.Bool("repeat: not again at 0.1 s", input.HoldDirection(1, 10.1f), false);
            Check.Bool("repeat: not yet at 0.34 s", input.HoldDirection(1, 10.34f), false);
            Check.Bool("repeat: again at 0.36 s", input.HoldDirection(1, 10.36f), true);
            Check.Str("repeat: to 3", input.Text, "3");
            Check.Bool("repeat: not at 0.42 s", input.HoldDirection(1, 10.42f), false);
            Check.Bool("repeat: again at 0.44 s", input.HoldDirection(1, 10.44f), true);
            Check.Str("repeat: to 4", input.Text, "4");
            Check.Bool("repeat: and at 0.52 s", input.HoldDirection(1, 10.52f), true);
            Check.Str("repeat: to 5, still by one", input.Text, "5");
            Check.Bool("repeat: at 2.01 s held", input.HoldDirection(1, 12.01f), true);
            Check.Str("repeat: by ten once held two seconds", input.Text, "15");

            // Letting go and pressing again starts over: at once, then the long wait.
            Check.Bool("repeat: released", input.HoldDirection(0, 12.1f), false);
            Check.Bool("repeat: pressed again steps at once", input.HoldDirection(1, 12.2f), true);
            Check.Str("repeat: by one again after a release", input.Text, "16");
            Check.Bool("repeat: and waits 0.35 s again", input.HoldDirection(1, 12.5f), false);

            // The other direction is a new press as well.
            Check.Bool("repeat: the other direction steps at once", input.HoldDirection(-1, 12.51f), true);
            Check.Str("repeat: down to 15", input.Text, "15");
            Check.Bool("repeat: and waits", input.HoldDirection(-1, 12.6f), false);
        }

        private static void CheckCountCommit()
        {
            UWCountInput classic = new UWCountInput(UWCountInput.ClassicPrompt);

            classic.Begin(13);
            Check.Int("commit: 1 is 1", classic.Commit(1), 1);
            Check.Bool("commit: closes the prompt", classic.IsOpen, false);
            Check.Int("commit: the count taken is kept", classic.TakenCount, 1);

            classic.Begin(13);
            Check.Int("commit: 999 is clamped to the stack", classic.Commit(999), 13);
            classic.Begin(13);
            Check.Int("commit: 0 is clamped to 1", classic.Commit(0), 1);
            classic.Begin(13);
            Check.Int("commit: the maximum is the maximum", classic.Commit(13), 13);

            classic.Begin(13);
            classic.TypeDigit(5);
            classic.Cancel();
            Check.Bool("cancel: closes the prompt", classic.IsOpen, false);
            Check.Int("cancel: takes nothing", classic.TakenCount, 0);
            Check.Str("cancel: the typed text stays readable", classic.Text, "5");

            // Enter in the classic prompt: the typed number, a 0 as 1, nothing cancels.
            classic.Begin(13);
            classic.TypeDigit(4);
            Check.Bool("enter: takes the typed number", classic.Enter(), true);
            Check.Int("enter: 4", classic.TakenCount, 4);
            classic.Begin(13);
            classic.TypeDigit(0);
            Check.Bool("enter: a typed 0 moves nothing (both originals' AskHowMany, 2026-11-25)", classic.Enter(), false);
            Check.Int("enter: taken none", classic.TakenCount, 0);
            classic.Begin(13);
            classic.FirstKeyPressed();
            Check.Bool("enter: nothing typed cancels", classic.Enter(), false);
            Check.Bool("enter: and the prompt is closed", classic.IsOpen, false);
            classic.Begin(13);
            classic.TypeDigit(9);
            classic.TypeDigit(9);
            Check.Bool("enter: 99 takes", classic.Enter(), true);
            Check.Int("enter: 99 clamped to the stack", classic.TakenCount, 13);
            Check.Int("enter: the typed number stays readable for the prompt line", classic.Value, 99);

            // Enter in the modern box: a 0 lets the box go.
            UWCountInput modern = new UWCountInput(UWCountInput.ModernSplitBox);

            modern.Begin(13);
            modern.TypeDigit(0);
            Check.Bool("enter: a typed 0 cancels (modern)", modern.Enter(), false);
            modern.Begin(13);
            modern.TypeDigit(3);
            modern.Backspace();
            Check.Bool("enter: nothing typed cancels (modern)", modern.Enter(), false);
            modern.Begin(13);
            modern.TypeDigit(6);
            Check.Bool("enter: 6 takes (modern)", modern.Enter(), true);
            Check.Int("enter: 6", modern.TakenCount, 6);
        }
    }
}
