#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// ONE BUTTON, TWO MEANINGS: tapped it does one thing, held for
    /// HoldSeconds another. Three places use it: the modern scheme's E (UWModernWorldInput: tapped the default use,
    /// held the direct use, 0.4 s), the pad's panel button (UWModernBags: tapped the character panel,
    /// held every bag, 0.5 s) and the pad's cast trigger (UWModernRunePanel: tapped the cast, held the
    /// rune panel, 0.35 s). The numbers stay each place's; what differs in the way they end is the
    /// Policy, named by what each place does:
    ///
    ///   - EndsOnHold: the hold ends the press - the release afterwards does nothing more (the pad's
    ///     panel and cast); otherwise the press goes on until the release, which then does nothing
    ///     either (E: its hold ring is gone once the hold acted).
    ///   - TapNeedsRelease: only a release in this frame taps (E: a press lost while a panel held the
    ///     world taps nothing); otherwise the button no longer down taps, released or not (the pad's
    ///     panel and cast).
    ///
    /// Time comes in as a parameter (seconds of the caller's clock): the hold is due HoldSeconds after
    /// the press by that clock - nothing here reads the engine or counts frames.
    /// </summary>
    public sealed class UWHoldTap
    {
        /// <summary>What one of the places does differently (see the class comment).</summary>
        public sealed class Policy
        {
            public bool EndsOnHold;

            public bool TapNeedsRelease;
        }

        /// <summary>The modern scheme's E.</summary>
        public static readonly Policy UseKey = new Policy { EndsOnHold = false, TapNeedsRelease = true };

        /// <summary>The pad's panel button and cast trigger.</summary>
        public static readonly Policy PadButton = new Policy { EndsOnHold = true, TapNeedsRelease = false };

        /// <summary>What an Update found: nothing yet, the hold is due, or a tap.</summary>
        public enum ResultEnum
        {
            None,
            Hold,
            Tap
        }

        /// <summary>The button has to be held this long for the hold (seconds).</summary>
        public readonly float HoldSeconds;

        private readonly Policy _policy;

        private float _pressedAt;

        private float _lastNow;

        public UWHoldTap(float holdSeconds, Policy policy)
        {
            HoldSeconds = holdSeconds;
            _policy = policy;
        }

        /// <summary>A press is being followed (between Press and its end).</summary>
        public bool IsPressed { get; private set; }

        /// <summary>The hold of this press has acted (EndsOnHold ends the press with it instead).</summary>
        public bool HoldDone { get; private set; }

        /// <summary>How long the button has been held by the last Update's clock, -1 without a press.</summary>
        public float HeldSeconds => IsPressed ? _lastNow - _pressedAt : -1f;

        /// <summary>The button went down now: a new press.</summary>
        public void Press(float now)
        {
            IsPressed = true;
            HoldDone = false;
            _pressedAt = now;
            _lastNow = now;
        }

        /// <summary>The press is gone without a tap or a hold (taken elsewhere, the pointer left).</summary>
        public void Cancel()
        {
            IsPressed = false;
        }

        /// <summary>
        /// Once a frame after the press frame: down - the button is still down; released - it went up
        /// now. Hold once HoldSeconds have passed (once per press); Tap when the button is up before
        /// that, as the Policy says; the press ends with the tap or without one when the button is up.
        /// </summary>
        public ResultEnum Update(bool down, bool released, float now)
        {
            if (!IsPressed)
                return ResultEnum.None;

            _lastNow = now;

            if (down)
            {
                if (HoldDone || now - _pressedAt < HoldSeconds)
                    return ResultEnum.None;

                HoldDone = true;

                if (_policy.EndsOnHold)
                    IsPressed = false;

                return ResultEnum.Hold;
            }

            IsPressed = false;

            if (HoldDone || (_policy.TapNeedsRelease && !released))
                return ResultEnum.None;

            return ResultEnum.Tap;
        }
    }
}
