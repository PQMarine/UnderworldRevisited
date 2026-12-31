#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>The setting SkillRaises: how a skill raise's chance point falls.</summary>
    public enum UWSkillRaiseEnum
    {
        /// <summary>As the original: the chance point is rolled anew at every raise.</summary>
        Off = 0,

        /// <summary>The chance point always comes where it can.</summary>
        Highest = 1,

        /// <summary>The chance point is rolled once for each raise: loading again gives the same result.</summary>
        Fixed = 2
    }

    /// <summary>
    /// A SKILL RAISE'S CHANCE POINT AT ITS HIGHEST OR FIXED: in the original a raise at
    /// a shrine or by a trainer gives one point, one more while the governing attribute's half lies above
    /// the skill, and a third by chance (UWPlayerSkills.TryIncreaseSkill) - players can save before chanting and
    /// load again when the chance point does not come.
    ///   - HIGHEST gives it wherever it can come: like "Choose attributes at creation" it saves the reloading.
    ///   - FIXED is the opposite, against that save-scumming: the roll comes from what loading cannot change -
    ///     the character's name and attributes, the skill and its value before the raise (the first game's
    ///     attributes never change) - so the same raise always ends the same way. The odds stay the
    ///     original's: a number spread evenly over the roll's range, compared as the roll is. A GROUP
    ///     MANTRA'S PICK of skills is fixed the same way: keyed on the mantra, the
    ///     attempt and the group's skill values at that moment (UWShrineRules.AdvanceGroup) - the same
    ///     chant picks the same skills after loading, a chant that raised something picks anew next time.
    /// Every limit stays (30, twice the attribute). Off and Highest roll a group mantra's pick as the original. Both games.
    /// </summary>
    public static class UWSkillRaise
    {
        /// <summary>The roll's number in 0 .. range - 1 under the setting (UWProgramRun.SkillRaises): the original's random for Off, the fixed one for Fixed,
        /// 0 (the best) for Highest.</summary>
        public static int Roll(UWSkillRaiseEnum mode, int range, Func<int, int> random, string name, int strength, int dexterity,
            int intelligence, int skill, int value)
        {
            if (range <= 1)
                return 0;

            switch (mode)
            {
                case UWSkillRaiseEnum.Highest:
                    return 0;

                case UWSkillRaiseEnum.Fixed:
                    return FixedRoll(range, name, strength, dexterity, intelligence, skill, value);

                default:
                    return random(range);
            }
        }

        /// <summary>The fixed roll: FNV-1a over the name and the numbers, the same on every machine and run
        /// (string.GetHashCode is not), spread over the range.</summary>
        public static int FixedRoll(int range, string name, int strength, int dexterity, int intelligence,
            params int[] numbers)
        {
            uint hash = 2166136261;

            void Mix(int value)
            {
                hash ^= (uint)(value & 0xFF);
                hash *= 16777619;
            }

            foreach (char letter in name ?? string.Empty)
            {
                Mix(letter);
                Mix(letter >> 8);
            }

            Mix(0);
            Mix(strength);
            Mix(dexterity);
            Mix(intelligence);

            foreach (int number in numbers)
            {
                Mix(number);
                Mix(number >> 8);
            }

            // The last mixing spreads the low bits before the modulo.
            hash ^= hash >> 15;
            hash *= 0x2C1B3C6D;
            hash ^= hash >> 12;

            return (int)(hash % (uint)range);
        }
    }
}
