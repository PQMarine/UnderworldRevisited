#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PLAYER AS A CONVERSATION SEES HIM, once for both games: his numbers as whole numbers for the conversation's
    /// globals, rounded as the display rounds, the skills x_skills reads and writes, and what the conversation hands back at
    /// its end (update_converse_data). Read at the call from the session's player (UWSessionPlayer.Vitals); without one
    /// (a check without a game) every number is 0 and nothing is written.
    /// </summary>
    public sealed class UWConversationPlayer
    {
        private readonly UWGameSession _session;

        public UWConversationPlayer(UWGameSession session)
        {
            _session = session;
        }

        private UWPlayerVitals? Vitals => _session.PlayerState.Vitals;

        /// <summary>False when no player is around.</summary>
        public bool IsThere => Vitals != null;

        public int Hunger => Vitals != null ? Vitals.Needs.Hunger : 0;

        public int HitPoints => Vitals != null ? Vitals.CurrentHP : 0;

        public int MaxHitPoints => Vitals != null ? Vitals.MaxHP : 0;

        public int Mana => Vitals != null ? Vitals.CurrentMana : 0;

        public int Attack => Vitals != null ? Vitals.Skills.Attack : 0;

        public int Strength => Vitals != null ? Vitals.Skills.Strength : 0;

        public int Dexterity => Vitals != null ? Vitals.Skills.Dexterity : 0;

        public int Level => Vitals != null ? Vitals.Skills.Level : 0;

        /// <summary>The game clock in the original's units (PLAYER.DAT 0xCE).</summary>
        public int Clock => Vitals != null ? Vitals.ClockValue : 0;

        public int Poison => Vitals != null ? Vitals.Poison : 0;

        public int GetSkill(UWSkill skill)
        {
            return Vitals != null ? Vitals.Skills.GetSkill(skill) : 0;
        }

        /// <summary>Skills by the save game number (0 attack, 1 defence, then the eighteen named ones), as x_skills addresses
        /// them.</summary>
        public int GetSkillByNumber(int skillNumber)
        {
            return Vitals != null ? Vitals.Skills.GetSkillByNumber(skillNumber) : 0;
        }

        public void SetSkillByNumber(int skillNumber, int value)
        {
            Vitals?.Skills.SetSkillByNumber(skillNumber, value);
        }

        /// <summary>x_skills at 10000: get_skill without a point.</summary>
        public bool TryIncreaseSkill(int skillNumber)
        {
            return Vitals != null && Vitals.Skills.TryIncreaseSkill(skillNumber);
        }

        /// <summary>The second game's x_skills above 10000, the trainers: with a skill point left, grant_skill_advance on the
        /// skill (or a group, UWPlayerSkills.GrantSkillAdvance) and the point spent when anything rose (uw2
        /// conv/BABLHACK.C:414). The first game never asks (its 10001 only reads).</summary>
        public bool AdvanceSkillByPoint(int which)
        {
            UWPlayerVitals? vitals = Vitals;

            if (vitals == null || vitals.Skills.SkillPoints <= 0)
                return false;

            bool rose = vitals.Skills.GrantSkillAdvance(which);

            if (rose)
                vitals.Skills.SpendSkillPoint();

            if (vitals.Skills.LogExperience)
                UWLog.Info("[Experience] Skill point on " + which + (rose ? ": raised to " + GetSkillByNumber(which) : ": nothing rose")
                    + ", " + vitals.Skills.SkillPoints + " points left.");

            return rose;
        }

        /// <summary>Hunger, hit points, mana and poison as the conversation returns them at its end.</summary>
        public void ApplyConversationValues(int hunger, int hitPoints, int mana, int poison)
        {
            Vitals?.ApplyConversationValues(hunger, hitPoints, mana, poison);
        }

        public void ChangeExperience(int amount, int dungeonLevel)
        {
            Vitals?.Skills.ChangeExperience(amount, dungeonLevel);
        }
    }
}
