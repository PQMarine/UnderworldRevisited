#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SCREEN SHAKE'S ROUNDS as the original runs them (UnderworldExhumed motion/PLAYMOVE.C,
    /// set_effect and the effects round of the player): set_effect puts a channel's amount into
    /// its BYTE counter (combEfflen for the combat shake 0x20, tremEfflen for the tremor 0x40)
    /// and sets the channel's bit. Every round then, per running channel, tests the counter for 0
    /// BEFORE it decrements it (`if (len-- == 0)` clears the bit) and takes the strength from the
    /// counter AFTER the decrement: the tremor len / 10, at most 8, the combat shake len / 8, at
    /// most 3; a channel that is not running stands at 1, and the round's strength is the sum.
    ///
    /// So the round in which a counter runs out sees it wrapped to 255 and shakes at full
    /// strength: EVERY SHAKE ENDS WITH A STRONG JOLT, and a combat shake of level 0
    /// (set_effect(0x20, 0) after a hit of less than 4 past the armour, COMBAT.C do_damage) is that
    /// jolt alone. A trap's arrow doing 3 shakes the view, and one of level 1 visibly.
    ///
    /// The rounds run on our fixed tick, not once per frame as in the original (Docs/DEVIATIONS.md,
    /// Rules): RoundsPerSecond on the session clock's game time (Advance, from UWGameSession.BeginFrame).
    ///
    /// One instance is the session player's
    /// (UWSessionPlayer.Shake); the noise rule (UWPlayerHost.IsInMotionState) reads it there and the
    /// camera's UWScreenShake only draws Strength.
    /// </summary>
    public sealed class UWShakeRounds
    {
        /// <summary>The combat shake, the original's bit 0x20.</summary>
        public const int CombatChannel = 0;

        /// <summary>The tremor (drink, Tremor, the quake), the original's bit 0x40.</summary>
        public const int TremorChannel = 1;

        /// <summary>Rounds a second of game time: 20 gives a quarter second for a light hit - measured against the
        /// original.</summary>
        public const int RoundsPerSecond = 20;

        public const int CombatDivisor = 8;

        public const int CombatMaximum = 3;

        public const int TremorDivisor = 10;

        public const int TremorMaximum = 8;

        /// <summary>What a channel that is not running adds to the round (amp and phase start at 1).</summary>
        public const int IdleStrength = 1;

        private readonly int[] _counter = new int[2];

        private readonly bool[] _running = new bool[2];

        public bool IsRunning(int channel)
        {
            return channel >= 0 && channel < _running.Length && _running[channel];
        }

        public bool AnyRunning
        {
            get { return _running[CombatChannel] || _running[TremorChannel]; }
        }

        /// <summary>set_effect: the amount into the channel's byte counter, the channel running. A
        /// running channel is overwritten, a shorter hit shortens it.</summary>
        public void Start(int channel, int amount)
        {
            if (channel < 0 || channel >= _running.Length)
                return;

            _counter[channel] = amount & 0xFF;
            _running[channel] = true;
        }

        /// <summary>The PIT ticks times RoundsPerSecond collected toward the next round.</summary>
        private int _roundTime;

        /// <summary>The strength of the round now shown, 0 for none; held until the next round.</summary>
        public int Strength { get; private set; }

        /// <summary>A shake runs or its last round is still shown: the view shakes (the motion state's last part, the
        /// noise rule).</summary>
        public bool IsShaking => AnyRunning || Strength > 0;

        /// <summary>The frame's game time (UWSessionClock.FrameTicks, none while the world is held): the rounds due run,
        /// the last one's strength is shown.</summary>
        public void Advance(int frameTicks)
        {
            if (frameTicks <= 0)
                return;

            _roundTime += frameTicks * RoundsPerSecond;

            while (_roundTime >= UWPlayerTick.PitTicksPerSecond)
            {
                _roundTime -= UWPlayerTick.PitTicksPerSecond;
                Strength = Round();
            }
        }

        /// <summary>One round: the strength of the shake in it, 0 when no channel ran.</summary>
        public int Round()
        {
            if (!AnyRunning)
                return 0;

            int tremor = IdleStrength;
            int combat = IdleStrength;

            if (_running[TremorChannel])
                tremor = Math.Min(Step(TremorChannel) / TremorDivisor, TremorMaximum);

            if (_running[CombatChannel])
                combat = Math.Min(Step(CombatChannel) / CombatDivisor, CombatMaximum);

            return tremor + combat;
        }

        /// <summary>`if (len-- == 0)`: the test on the old value ends the channel, the decrement
        /// wraps the byte, and the round reads the new value.</summary>
        private int Step(int channel)
        {
            if (_counter[channel] == 0)
                _running[channel] = false;

            _counter[channel] = (_counter[channel] - 1) & 0xFF;

            return _counter[channel];
        }
    }
}
