#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The level the two flasks SHOW and their bubbling.
    ///
    /// ONE SLOW UPDATE FOR BOTH, AS THE ORIGINAL IN BOTH GAMES (uw1 and uw2 ui/PANELS.C
    /// update_screen and adjust_flasks): every 64 ticks of the 1/256 s clock (UWFlaskAnimation.StepSeconds) one draw of
    /// rand() may start a flask bubbling (UWFlaskAnimation.StartChance, the low bit the flask), then each flask moves its
    /// level one step towards the real one (set_screen_frame puts the flasks on the slow update) and steps its bubbles at
    /// the new level. Whoever drinks a potion sees the flask run up, not jump. Minus one until the first pass, so that a
    /// loaded character starts at their real level instead of filling up from empty.
    /// </summary>
    public sealed class UWFlaskGauge
    {
        private int _shownHealthLevel = -1;

        private int _shownManaLevel = -1;

        private readonly UWTickClock _clock = new UWTickClock(UWFlaskAnimation.StepSeconds);

        private readonly UWFlaskAnimation _healthBubbles = new UWFlaskAnimation();

        private readonly UWFlaskAnimation _manaBubbles = new UWFlaskAnimation();

        /// <summary>The health flask's shown level, 0 to UWFlasks.FillLevels; -1 before the first
        /// Advance.</summary>
        public int ShownHealthLevel => _shownHealthLevel;

        public int ShownManaLevel => _shownManaLevel;

        /// <summary>The bubbling picture over the liquid (1 to UWFlaskAnimation.FrameCount - 1), or -1.</summary>
        public int HealthBubbleFrame => _healthBubbles.FrameAt(_shownHealthLevel);

        public int ManaBubbleFrame => _manaBubbles.FrameAt(_shownManaLevel);

        /// <summary>
        /// Advances by the elapsed time towards the real values; filling says the first game's resurrection fill runs
        /// (then nothing bubbles). Returns whether a level or a bubble changed.
        /// </summary>
        public bool Advance(IUWRandom random, float elapsedSeconds, int health, int maxHealth, int mana, int maxMana,
            bool filling)
        {
            // In whole numbers as the original (UWFlasks.GetLevel): the float quotient times the steps
            // could land a hair below a step (10 of 30 gave 3.9999 and showed three).
            int healthLevel = UWFlasks.GetLevel(health, maxHealth);
            int manaLevel = UWFlasks.GetLevel(mana, maxMana);

            bool changed = false;

            if (_shownHealthLevel < 0 || _shownManaLevel < 0)
            {
                _shownHealthLevel = healthLevel;
                _shownManaLevel = manaLevel;
                changed = true;
            }

            // The resurrection's fill (UWFlaskView.StartFlaskFill) shows no bubbles.
            if (filling && (_healthBubbles.IsBubbling || _manaBubbles.IsBubbling))
            {
                _healthBubbles.Stop();
                _manaBubbles.Stop();
                changed = true;
            }

            int steps = _clock.Advance(elapsedSeconds);

            for (int step = 0; step < steps; step++)
            {
                if (!filling)
                {
                    int roll = random.Next(UWOriginalRandom.Range);

                    if (roll < UWFlaskAnimation.StartChance)
                        ((roll & 1) == 0 ? _healthBubbles : _manaBubbles).Start();
                }

                if (_shownHealthLevel != healthLevel)
                {
                    _shownHealthLevel += _shownHealthLevel < healthLevel ? 1 : -1;
                    changed = true;
                }

                if (_shownManaLevel != manaLevel)
                {
                    _shownManaLevel += _shownManaLevel < manaLevel ? 1 : -1;
                    changed = true;
                }

                changed |= _healthBubbles.Step(_shownHealthLevel);
                changed |= _manaBubbles.Step(_shownManaLevel);
            }

            return changed;
        }

        /// <summary>The resurrection's fill: seconds per level, 0.25 s as in the
        /// original.</summary>
        public const float FillStepSeconds = 0.25f;

        /// <summary>The fill's game seconds since it began; -1 while none runs.</summary>
        private float _fillSeconds = -1f;

        /// <summary>The fill began in this frame's tick: its first step counts no time (Time.time minus the start, 0 there).</summary>
        private bool _fillJustBegun;

        /// <summary>The first game's resurrection fill runs (StartFill): the flasks rise from empty, nothing bubbles.</summary>
        public bool IsFilling => _fillSeconds >= 0f;

        /// <summary>
        /// THE RESURRECTION'S FILL: both
        /// flasks fill from empty, a level per FillStepSeconds of game time, while vitality and mana are already set - the
        /// pictures show FillShown at most until it reaches what they show.
        /// </summary>
        public void StartFill()
        {
            _fillSeconds = 0f;
            _fillJustBegun = true;
        }

        /// <summary>The fill's level as a fraction, 0 to 1 (1 without a fill).</summary>
        public float FillShown => !IsFilling ? 1f : (float)Math.Floor(_fillSeconds / FillStepSeconds) / UWFlasks.FillLevels;

        /// <summary>
        /// THE FLASKS' FRAME (the session's, UWGameSession.StepFlasks): the fill's time counted and the fill ended once its
        /// level reached both flasks' (shown, or the
        /// real fraction before the first pass), then the slow update (Advance) with the fill's flag. Returns whether a level
        /// or a bubble changed.
        /// </summary>
        public bool Step(IUWRandom random, float elapsedSeconds, int health, int maxHealth, int mana, int maxMana)
        {
            bool changed = false;

            if (IsFilling)
            {
                if (_fillJustBegun)
                    _fillJustBegun = false;
                else
                    _fillSeconds += elapsedSeconds;

                float healthFill = _shownHealthLevel >= 0 ? GetShownFill(_shownHealthLevel) : (maxHealth <= 0 ? 0f : (float)health / maxHealth);
                float manaFill = _shownManaLevel >= 0 ? GetShownFill(_shownManaLevel) : (maxMana <= 0 ? 0f : (float)mana / maxMana);
                float shown = FillShown;

                if (shown >= healthFill && shown >= manaFill)
                    _fillSeconds = -1f;

                changed = true;
            }

            return Advance(random, elapsedSeconds, health, maxHealth, mana, maxMana, IsFilling) || changed;
        }

        /// <summary>The level shown as a fill fraction - half a step into its band, so the rounding
        /// in UWFlasks lands on exactly this level.</summary>
        public static float GetShownFill(int level)
        {
            return (level + 0.5f) / UWFlasks.FillLevels;
        }
    }
}
