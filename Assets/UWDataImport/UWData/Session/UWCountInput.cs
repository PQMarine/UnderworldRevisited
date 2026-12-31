#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE COUNT TYPED FOR "Move how many?": the digit buffer, its
    /// maximum, the d-pad's stepping with the one repeat rule, the commit that clamps and the cancel.
    /// The classic count prompt (UWItemDrag) and the modern split box (UWModernBagSplit)
    /// share it; their small differences are deliberate, hence the Policy, which names them.
    ///
    /// WHAT IS THE SAME: the number starts at 1; the first digit typed replaces it, the next ones
    /// append; Backspace takes one away; the d-pad's held direction steps the number once at once,
    /// again after FirstRepeatSeconds and then every RepeatSeconds, and by FastStep once the direction
    /// has been held FastAfterSeconds; the commit takes at least 1 and at most the maximum.
    ///
    /// WHAT DIFFERS (the policy):
    ///   - WrapsAtEnds: the classic prompt goes round from the maximum to 1 and back, a step by ten
    ///     stopping at the end first; the modern box stops at the ends.
    ///   - ClampsWhileTyping: the modern box turns a typed number above the stack into the stack at
    ///     once; the classic prompt shows what was typed and clamps on the commit.
    ///   - StepStartsNewNumber: in the modern box a digit typed after a step replaces the stepped
    ///     number; in the classic prompt it appends to it.
    ///   - ZeroCancels: Enter with 0 or nothing typed lets the prompt go and moves nothing, in both:
    ///     both originals' AskHowMany take atoi of the answer, and 0 moves nothing (uw1 and uw2
    ///     inv/INVPANEL.C).
    ///   - The classic prompt's preset 1 disappears on the FIRST key press, whichever key
    ///     - that is FirstKeyPressed, which the prompt calls on any key; the box clears
    ///     it with the first digit only, so it never calls it.
    ///
    /// Time comes in as a parameter (seconds of an unscaled clock); nothing here reads the engine.
    /// </summary>
    public sealed class UWCountInput
    {
        /// <summary>The held direction steps again after this (seconds).</summary>
        public const float FirstRepeatSeconds = 0.35f;

        /// <summary>And then every this (seconds).</summary>
        public const float RepeatSeconds = 0.07f;

        /// <summary>Held this long, the direction steps by FastStep.</summary>
        public const float FastAfterSeconds = 2f;

        public const int FastStep = 10;

        /// <summary>The number every prompt starts with.</summary>
        public const string Preset = "1";

        /// <summary>What one of the two prompts does differently (see the class comment).</summary>
        public sealed class Policy
        {
            public bool WrapsAtEnds;

            public bool ClampsWhileTyping;

            public bool StepStartsNewNumber;

            public bool ZeroCancels;
        }

        /// <summary>The classic "Move how many?" in the message scroll.</summary>
        public static readonly Policy ClassicPrompt = new Policy
        {
            WrapsAtEnds = true,
            ClampsWhileTyping = false,
            StepStartsNewNumber = false,
            ZeroCancels = true,
        };

        /// <summary>The modern bags' split box.</summary>
        public static readonly Policy ModernSplitBox = new Policy
        {
            WrapsAtEnds = false,
            ClampsWhileTyping = true,
            StepStartsNewNumber = true,
            ZeroCancels = true,
        };

        private readonly Policy _policy;

        /// <summary>The d-pad's held direction and its repeat (UWRepeat): a step on the push, again after
        /// FirstRepeatSeconds, then RepeatSeconds after each step.</summary>
        private readonly UWRepeat _padRepeat = new UWRepeat(FirstRepeatSeconds, RepeatSeconds, UWRepeat.RuleEnum.FromNow);

        public UWCountInput(Policy policy)
        {
            _policy = policy;
        }

        /// <summary>A prompt is running (between Begin and Commit or Cancel).</summary>
        public bool IsOpen { get; private set; }

        /// <summary>The most that can be taken - the stack's count.</summary>
        public int Maximum { get; set; }

        /// <summary>The digits as typed, possibly none at all.</summary>
        public string Text { get; private set; } = string.Empty;

        /// <summary>Whether the next digit replaces the number instead of appending to it: true
        /// after Begin (the preset 1) and, in the modern box, after a step.</summary>
        public bool IsFirstKey { get; private set; }

        /// <summary>The number typed; 0 when nothing is typed or the digits make no number.</summary>
        public int Value => int.TryParse(Text, out int value) ? value : 0;

        /// <summary>Whether the digits make a number at all (a typed 0 does, nothing does not).</summary>
        public bool HasTypedNumber => int.TryParse(Text, out _);

        /// <summary>The count the last Commit took, clamped; 0 after a Cancel.</summary>
        public int TakenCount { get; private set; }

        /// <summary>Opens the prompt on a stack of maximum with the preset 1.</summary>
        public void Begin(int maximum)
        {
            IsOpen = true;
            Maximum = maximum;
            Text = Preset;
            IsFirstKey = true;
            TakenCount = 0;
            _padRepeat.Reset();
        }

        /// <summary>The classic prompt's rule: on the first key press, whichever key, the preset goes
        /// - if it was not a digit, the field stays empty.</summary>
        public void FirstKeyPressed()
        {
            if (!IsFirstKey)
                return;

            Text = string.Empty;
            IsFirstKey = false;
        }

        /// <summary>A digit typed: the first replaces the number, the next append; the modern box
        /// clamps to the maximum at once.</summary>
        public void TypeDigit(int digit)
        {
            if (IsFirstKey)
                Text = string.Empty;

            IsFirstKey = false;
            Text += digit;

            if (_policy.ClampsWhileTyping && Value > Maximum)
                Text = Maximum.ToString();
        }

        /// <summary>Backspace: the last digit goes; nothing happens on an empty field.</summary>
        public void Backspace()
        {
            if (Text.Length == 0)
                return;

            Text = Text.Substring(0, Text.Length - 1);
            IsFirstKey = false;
        }

        /// <summary>
        /// The number stepped by step (the d-pad, the box's buttons and wheel, the arrow keys):
        /// round from the end to the start where the policy wraps, else held at the ends.
        ///
        /// THE CLASSIC ROUND: past the maximum the number goes to 1, below 1
        /// to the maximum - but a step by ten stops at the end first, so that a fast run does not
        /// skip it. A field without a number counts as 1 for the step.
        ///
        /// THE MODERN CLAMP: the number stays between 1 and the maximum; a field without a number
        /// counts as 0, so one step up from nothing is 1.
        /// </summary>
        public void Step(int step)
        {
            if (_policy.WrapsAtEnds)
            {
                int now = Value;
                int value = HasTypedNumber ? now : 1;

                value += step;

                // Round from the end to the start - a step by ten stops at the end first.
                if (value > Maximum)
                    value = Math.Abs(step) > 1 && now < Maximum ? Maximum : 1;
                else if (value < 1)
                    value = Math.Abs(step) > 1 && now > 1 ? 1 : Maximum;

                Text = value.ToString();
            }
            else
            {
                Text = Math.Max(1, Math.Min(Maximum, Value + step)).ToString();
            }

            IsFirstKey = _policy.StepStartsNewNumber;
        }

        /// <summary>
        /// THE HELD DIRECTION of the d-pad (or the stick), once a frame with the direction pressed now
        /// (-1, 0, 1) and the time: steps at once when the direction changes, again after
        /// FirstRepeatSeconds, then every RepeatSeconds; by FastStep once the direction has been held
        /// FastAfterSeconds. Returns true when the number stepped this call.
        /// </summary>
        public bool HoldDirection(int direction, float now)
        {
            if (!_padRepeat.Hold(direction, now))
                return false;

            Step(direction * (now - _padRepeat.PressedAt > FastAfterSeconds ? FastStep : 1));

            return true;
        }

        /// <summary>Takes count, held between 1 and the maximum, and closes the prompt. Returns the
        /// count taken.</summary>
        public int Commit(int count)
        {
            TakenCount = Math.Max(1, Math.Min(Maximum, count));
            IsOpen = false;
            _padRepeat.Reset();

            return TakenCount;
        }

        /// <summary>Closes the prompt without taking anything.</summary>
        public void Cancel()
        {
            TakenCount = 0;
            IsOpen = false;
            _padRepeat.Reset();
        }

        /// <summary>Enter: the typed number is taken (true), or the prompt is cancelled (false) - for
        /// nothing typed, and for a typed 0 where the policy says so (ZeroCancels: both prompts).</summary>
        public bool Enter()
        {
            if (!HasTypedNumber || (_policy.ZeroCancels && Value <= 0))
            {
                Cancel();
                return false;
            }

            Commit(Value);

            return true;
        }
    }
}
