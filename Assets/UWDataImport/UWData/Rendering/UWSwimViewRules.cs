#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SWIMMER'S VIEW as parse_effect moves it (motion/PLAYMOVE.C:527-544 of UnderworldExhumed).
    /// Like the original, with a switch like the head bob, off as well.
    ///
    /// Every physics round while swimming the original dips the eye by the swim counter (ours
    /// keeps that in UWPlayerTerrain for every setting - it is how one sees oneself sinking).
    /// Once the counter is above 0x50 - always in deep water, which starts at 0x60 - it also moves
    /// the eye:
    ///
    ///   amplitude = speed * 4 / (full speed / 2) - 3, at least 1 - so 1 standing, 5 at full speed;
    ///   phase = the clock byte / 16, the same byte as the head bob's (one second a round);
    ///   bank = amplitude * RollTable[phase] * 64 while moving, a random -0x100 to 0xFF standing;
    ///   height = RollTable[phase + 2] * 2 * amplitude, in eighths of a zpos step;
    ///   heading and pitch = amplitude * a random -0x40 to 0x3F each,
    ///
    /// angles in the original's 16-bit units. The same for every swimmer - the Swimming skill
    /// plays no part (the Smooth setting scales the sway with it).
    ///
    /// OURS DOES NOT HANG ON THE FRAME RATE: the original draws new values every round, ours
    /// OriginalRollsPerSecond times a second and holds them in between - the original as at
    /// twenty frames a second, as for the weapon's jitter (UWHeadBobRules).
    ///
    /// The three settings are UWHeadBobRules.ModeEnum (UWUserSettings.SwimViewMode): Off - a calm
    /// view, Original - this, Smooth - our gentle sway with a strength slider.
    /// </summary>
    public static class UWSwimViewRules
    {
        /// <summary>rorEffect: a triangle over the sixteen phases of a second.</summary>
        private static readonly int[] s_rollTable = { -4, -3, -2, -1, 0, 1, 2, 3, 4, 3, 2, 1, 0, -1, -2, -3 };

        /// <summary>Above this swim counter the view moves (swim_count > 0x50).</summary>
        public const int SwayThreshold = UWPlayerTerrainRules.SwimCounterCheckThreshold;

        /// <summary>The amplitude never drops below this.</summary>
        public const int MinAmplitude = 1;

        /// <summary>speed * 4 / (full / 2) less this is the amplitude.</summary>
        private const int AmplitudeBias = 3;

        /// <summary>The bank while moving is the table value times the amplitude, shifted by six.</summary>
        private const int BankShift = 6;

        /// <summary>Standing, the bank is (rand and 0x1FF) - 0x100.</summary>
        private const int StandingBankRange = 0x200;

        private const int StandingBankBias = 0x100;

        /// <summary>Heading and pitch: amplitude times (rand and 0x7F) - 0x40.</summary>
        private const int JitterRange = 0x80;

        private const int JitterBias = 0x40;

        /// <summary>The table phase is two ahead for the height.</summary>
        private const int HeightPhaseLead = 2;

        /// <summary>How often the host draws new values in Original: the original at twenty frames
        /// a second, like the weapon's jitter.</summary>
        public const int OriginalRollsPerSecond = (int)UWHeadBobRules.WeaponRollsPerSecond;

        /// <summary>The four offsets of the eye: height in eighths of a zpos step, the angles in
        /// the original's 16-bit units (0x10000 a full turn).</summary>
        public struct Offsets
        {
            public int HeightEighths;

            public int Heading;

            public int Pitch;

            public int Bank;
        }

        /// <summary>The amplitude for a speed against the full forward speed in water (pFPS, which
        /// newFPS sets for swimming). The speed is capped at the full one.</summary>
        public static int GetAmplitude(float speed, float fullSpeed)
        {
            if (fullSpeed <= 0f)
                return MinAmplitude;

            if (speed > fullSpeed)
                speed = fullSpeed;

            int amplitude = (int)(speed * 4f / (fullSpeed / 2f)) - AmplitudeBias;

            return amplitude < MinAmplitude ? MinAmplitude : amplitude;
        }

        /// <summary>
        /// One round of the original's swimming view, nothing at or below SwayThreshold. phase
        /// is the clock byte (UWHeadBobRules.AdvancePhase), standing whether the speed is zero,
        /// next a random draw of 0 to one less than its argument - the bank first when standing,
        /// then heading and pitch, in the original's order.
        /// </summary>
        public static Offsets GetOriginal(int swimCounter, float phase, float speed, float fullSpeed,
            bool standing, Func<int, int> next)
        {
            Offsets offsets = default;

            if (swimCounter <= SwayThreshold)
                return offsets;

            int amplitude = standing ? MinAmplitude : GetAmplitude(speed, fullSpeed);
            int phaseIndex = ((int)phase >> 4) & 15;

            offsets.Bank = standing
                ? next(StandingBankRange) - StandingBankBias
                : (amplitude * s_rollTable[phaseIndex]) << BankShift;

            offsets.HeightEighths = s_rollTable[(phaseIndex + HeightPhaseLead) & 15] * 2 * amplitude;
            offsets.Heading = amplitude * (next(JitterRange) - JitterBias);
            offsets.Pitch = amplitude * (next(JitterRange) - JitterBias);

            return offsets;
        }

        /// <summary>A signed 16-bit angle in degrees.</summary>
        public static float AngleToDegrees(int units)
        {
            return units * 360f / UWWorldScale.FullCircleUnits;
        }
    }
}
