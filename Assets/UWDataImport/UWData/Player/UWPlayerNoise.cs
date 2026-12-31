#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// How loud and how visible the player is - what the creatures hear and see (the original's set_sound and make_noise,
    /// PLAYMOVE.C). No save holds it. A part of UWPlayerVitals (Noise).
    /// </summary>
    public sealed class UWPlayerNoise
    {
        private readonly UWPlayerVitals _vitals;

        private readonly UWGameSession _session;

        internal UWPlayerNoise(UWPlayerVitals vitals, UWGameSession session)
        {
            _vitals = vitals;
            _session = session;
        }

        /// <summary>
        /// How loud the player currently is, 0 to 15 - this is what critters hear (UWCritter).
        ///
        /// FOLLOWING ApplyPlayerSneakScore_seg034_2F89_898 (115605-115709): standing is 0 whatever
        /// the base is, walking is the base plus momentum times ten divided by the forward speed
        /// minus five, and the motion state adds four on top of either (swimming, lava, floating
        /// with Levitate or Fly, a shaking view - IUWVitalsHost.IsInMotionState). The base is NoiseBase, 13 minus Sneak / 3 and what the Stealth spell takes
        /// off it. If the value is above the stored one, it applies immediately; below it the stored one only drops by one every eight ticks.
        /// Winding up sets 10, the blow and repairing 15.
        ///
        /// THE SPEED TERM matters for the stealth check: a flat base minus five would let Stealth
        /// silence even a running player - in the
        /// original he is still heard at five, because the base it removes is only one of the
        /// two summands.
        ///
        /// A standing player is not silent immediately - and whoever fights stands. The wolf spiders
        /// on level 4 at 2-5/44-46 therefore join the fight with the reaper, as in the original.
        /// </summary>
        public int Quietness { get; private set; }

        /// <summary>Noise from outside: winding up, blow, repair. Sets the value as the
        /// reference does.</summary>
        public void MakeNoise(int level)
        {
            Quietness = Math.Clamp(level, 0, MaxQuietness);
        }

        private const int MaxQuietness = 0xF;

        /// <summary>
        /// The stealth bit field of the active spells and worn enchantments, written by the
        /// status pass (UWCharacter.RefreshStatus from UWArmourProtection.Status.StealthBonus).
        /// The original keeps the two bases in dseg_5c99_1AFE and 1AFF and lets the status pass
        /// lower them there; we keep the bit field and lower the base when it is read, which
        /// comes to the same because nothing else writes those two bytes.
        /// </summary>
        public int StealthBonus { get; set; }

        /// <summary>How loud the player is without moving: 13 minus Sneak / 3, minus what the
        /// Stealth spell takes off.</summary>
        public int NoiseBase
        {
            get
            {
                UWRulesCritter.NoiseRules rules = _session.Rules.Critter.Noise;

                return UWArmourProtection.ApplyToNoise(
                    rules.Base - (_vitals.Skills.GetSkill(UWSkill.Sneak) / rules.SneakDivisor),
                    StealthBonus);
            }
        }

        /// <summary>How visible the player is, 0 to 15: 15 minus Sneak / 5, minus what Conceal
        /// and Invisibility take off. This is what a creature's sight check reads.</summary>
        public int Visibility
        {
            get
            {
                UWRulesCritter.NoiseRules rules = _session.Rules.Critter.Noise;
                int baseVisibility = UWArmourProtection.ApplyToVisibility(
                    rules.VisibilityBase - (_vitals.Skills.GetSkill(UWSkill.Sneak) / rules.VisibilitySneakDivisor),
                    StealthBonus);

                return Math.Clamp(baseVisibility, 0, MaxQuietness);
            }
        }

        /// <summary>
        /// PIT ticks of game time per call of the noise rule. THE ORIGINAL CALLS IT ONCE PER FRAME:
        /// ApplyPlayerSneakScore_seg034_2F89_898 sits in GameObjectLoop_seg034_2F89_518, the loop
        /// that also moves the creatures' slot clock. Up at once to the target,
        /// down by one only when the counter dseg_5c99_783 is zero, the counter counting every call
        /// mod 8 - which is exactly TickQuietness. So the decay is one step per eight FRAMES, and
        /// the frame rate of the original depends on the machine (the loop waits at least four PIT
        /// ticks and a retrace, up to 64 frames a second, fewer when the drawing takes longer; in
        /// DOSBox the cycles decide).
        ///
        /// ON THE GAME'S CLOCK AT THE ORIGINAL'S NOMINAL FRAME RATE: 32 calls a second, one per 8 PIT ticks of running game time - the rate
        /// every per-frame rule of the original runs at here (the lava's roll,
        /// UWPlayerTerrainRules.LavaRollTicks; the Void, UWVoidRules.TicksPerSecond), about what
        /// the original reaches in DOSBox (Docs/DEVIATIONS.md). The decay stands still through a conversation or a menu.
        /// </summary>
        internal const int QuietnessCallTicks = UWPlayerTick.PitTicksPerSecond / 32;

        /// <summary>PIT ticks handed in and not yet used for a call.</summary>
        private int _quietnessTicks;

        private int _quietnessCooldown;

        /// <summary>Winding up is loud (reference: CombatStages.Charging).</summary>
        public const int ChargingNoise = 0xA;

        public const int StrikeNoise = 0xF;

        /// <summary>
        /// What the movement adds: momentum times ten divided by the forward speed, an integer
        /// division, so 0 to 10 (ApplyPlayerSneakScore_seg034_2F89_898, label 8B5). Together
        /// with the five it subtracts afterwards this is why a creeping player is quieter than
        /// his own base and a running one louder.
        /// </summary>
        public static int GetMovingNoise(UWRules rules, float movementFraction)
        {
            if (movementFraction <= 0f)
                return 0;

            if (movementFraction > 1f)
                movementFraction = 1f;

            // The original divides (an integer division, towards zero); ours has the quotient as a
            // float and truncates it the same way.
            return UWRounding.Truncate(rules.Critter.Noise.SpeedFactor * movementFraction);
        }

        /// <summary>One step of the easy movement (UWPlayerVitals.ReportEasyMovementStep) at its flat four.</summary>
        internal void HearEasyStep()
        {
            UWRulesCritter.NoiseRules rules = _session.Rules.Critter.Noise;
            IUWVitalsHost host = _vitals.Host;

            int now = NoiseBase + rules.EasyMove;

            if (host != null && host.IsInMotionState)
                now += rules.MotionState;

            now = Math.Clamp(now, 0, MaxQuietness);

            if (now >= Quietness)
                Quietness = now;
        }

        /// <summary>The noise rule, driven with the PIT ticks of game time since the last call (the
        /// host's share of UWWorldScheduler.RunTicks): one call per QuietnessCallTicks.</summary>
        public void TickQuietness(int pitTicks)
        {
            UWRulesCritter rules = _session.Rules.Critter;

            if (pitTicks > 0)
                _quietnessTicks += pitTicks;

            IUWVitalsHost host = _vitals.Host;
            bool moving = host != null && host.IsMoving;
            bool inMotionState = host != null && host.IsInMotionState;
            float fraction = host != null ? host.MovementFraction : 0f;

            while (_quietnessTicks >= QuietnessCallTicks)
            {
                _quietnessTicks -= QuietnessCallTicks;

                int now = 0;

                if (moving)
                    now = NoiseBase + GetMovingNoise(_session.Rules, fraction) - rules.Noise.MovingOffset;

                if (inMotionState)
                    now += rules.Noise.MotionState;

                now = Math.Clamp(now, 0, MaxQuietness);

                if (now >= Quietness)
                    Quietness = now;
                else if (_quietnessCooldown == 0)
                    Quietness--;

                _quietnessCooldown = (_quietnessCooldown + 1) % 8;
            }
        }
    }
}
