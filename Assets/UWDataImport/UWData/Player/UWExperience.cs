#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// Experience and levelling up.
    ///
    /// Source: the disassembly of UW.EXE - AwardKillEXP_seg022_1725 (83677) and
    /// EXPChange_seg037_48 (the levels, the skill points and the depth penalty). uw-formats.txt
    /// says nothing about the rules, only about the fields in the savegame.
    ///
    /// THE SEQUENCE ON A KILL (AwardKillEXP, 83757-83810)
    ///
    ///   exp = 4 * base + 2d(base)          base = row word 0x28, ExperienceWhenKilled
    ///   strong individual: times (24 + RNG(24)) / 16
    ///   EXPChange(exp) as it is
    ///   if one stands on a level that is too shallow for one's own level: 1 + exp / 2
    ///
    /// The kill hands 4 * base + the dice straight to EXPChange, with no halving (the UnderworldGodot
    /// reading halves it; the disassembly does not; deviation 50).
    ///
    /// LEVELS
    ///
    /// The experience is divided by 500, and the table says how many such points
    /// a level needs. It grows quickly: level 5 wants 4 points, level 10 already 24,
    /// level 15 a full 128. Level 16 is the end, and so is 96000 experience: above that
    /// nothing is awarded any more at all (see AwardCap).
    ///
    /// SKILL POINTS run separately: one per full 3000 experience, independent
    /// of the level. On levelling up, one more is added per level.
    /// </summary>
    public sealed class UWExperience
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.Experience).</summary>
        public UWExperience(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>Experience per point of the level-up table.</summary>
        public const int PointsPerLevelUnit = 500;

        /// <summary>Experience per skill point. In UW2 it is 1500.</summary>
        public const int ExperiencePerSkillPoint = 3000;

        /// <summary>
        /// THE END OF THE CAREER, and it is a GATE, not a ceiling: whoever already holds
        /// more than this gains nothing at all any more - no experience, no skill point, no
        /// level (EXPChange_seg037_48, lines 123406-123418: the 32-bit value is compared
        /// before anything is added, and the routine returns at once). 96000 tenths, so 9600
        /// points as the panel shows them. The original behaves the same: a goblin killed at 100000 tenths
        /// leaves the value unchanged.
        /// </summary>
        public const int AwardCap = 0x17700;

        public const int MaximumLevel = 16;

        /// <summary>How many 500-experience points each level requires.</summary>
        internal static readonly int[] s_levelUpAt =
            { 0, 1, 2, 3, 4, 6, 8, 0xC, 0x10, 0x18, 0x20, 0x30, 0x40, 0x60, 0x80, 0xC0 };

        /// <summary>The mutable part - everything a gain can touch.</summary>
        public struct State
        {
            public int Experience;
            public int Level;
            public int SkillPoints;
            public int SkillPointsTotal;
        }

        /// <summary>What a slain creature yields: 4 * base + 2d(base), a strong individual
        /// (word 0x0D bit 10) times (24 + RNG(24)) / 16 - the formula is UWCritterCombat's.
        /// Hand the result to Change, there is no halving in between.</summary>
        public int GetKillReward(UWObjectClassProperties.Critter critter, bool strong)
        {
            return _session.CritterCombat.GetKillExperience(critter.ExperienceWhenKilled, strong);
        }

        /// <summary>
        /// The core without halving, like UW.EXE EXPChange_seg037_48 - this is how a conversation
        /// awards its experience (new_player_exp, see UWConversationSession). A negative value
        /// subtracts, down to zero at most. Returns the number of levels gained.
        /// </summary>
        public int Change(ref State state, int amount, int dungeonLevel)
        {
            // The numbers are the rule set's (experience.*); the consts above are
            // their defaults.
            UWRulesExperience rules = _session.Rules.Experience;
            IUWPlayerVariant game = _session.Game.Player;

            if (amount < 0)
            {
                state.Experience = System.Math.Max(0, state.Experience + amount);
                return 0;
            }

            if (amount == 0)
                return 0;

            // The gain that counts and the gate are the game's (IUWPlayerVariant; the first game ignores a gain
            // above the cap and halves it on a level too shallow for one's own, the second halves every gain and
            // tests the cap on the total after it). The gain first, as player_get_exp halves before its tests
            // (UW1's halving draws nothing, so its order does not show).
            int gain = game.ExperienceGain(_session.Random, amount, dungeonLevel, state.Level);
            UWExperienceGateEnum gate = game.ExperienceGate(rules, state.Experience, gain);

            if (gate == UWExperienceGateEnum.Ignore)
                return 0;

            int newTotalSkillPoints = (state.Experience + gain) / rules.PerSkillPoint;

            if (state.SkillPointsTotal < newTotalSkillPoints)
            {
                state.SkillPoints += newTotalSkillPoints - state.SkillPointsTotal;
                state.SkillPointsTotal = newTotalSkillPoints;
            }

            // No ceiling here: the gate above is the only limit, so the last award may carry
            // the value past it (which is how a character ends up above 9600 points).
            state.Experience += gain;

            if (gate == UWExperienceGateEnum.CountWithoutLevels)
                return 0;

            int levelsGained = 0;
            int points = state.Experience / rules.PointsPerLevelUnit;
            int[] levelUpAt = rules.LevelUpAt;

            while (state.Level + levelsGained < MaximumLevel
                && state.Level + levelsGained < levelUpAt.Length
                && levelUpAt[state.Level + levelsGained] <= points)
            {
                levelsGained++;
            }

            if (levelsGained <= 0)
                return 0;

            state.Level += levelsGained;
            state.SkillPoints += levelsGained;

            return levelsGained;
        }

        /// <summary>The experience (in the file's tenths) at which the level after level is
        /// reached - the same table Change climbs -, or -1 at the top. For the help window.
        /// </summary>
        public int GetNextLevelExperience(int level)
        {
            UWRulesExperience rules = _session.Rules.Experience;

            if (level < 1 || level >= MaximumLevel || level >= rules.LevelUpAt.Length)
                return -1;

            return rules.LevelUpAt[level] * rules.PointsPerLevelUnit;
        }

        /// <summary>Maximum vitality after levelling up: thirty plus one fifth of
        /// strength times level.</summary>
        public const int MaximumHealthBase = 0x1E;

        public const int MaximumHealthDivisor = 5;

        /// <summary>See MaximumHealthBase; the two are the rule set's (experience.maxHealth.*).</summary>
        public int GetMaximumHealth(int strength, int level)
        {
            UWRulesExperience.MaxHealthRules rules = _session.Rules.Experience.MaxHealth;

            return rules.Base + ((strength * level) / rules.StrengthLevelDivisor);
        }

        /// <summary>Maximum mana from mana skill and intelligence.</summary>
        public static int GetMaximumMana(int manaSkill, int intelligence)
        {
            return ((manaSkill + 1) * intelligence) >> 3;
        }
    }
}
