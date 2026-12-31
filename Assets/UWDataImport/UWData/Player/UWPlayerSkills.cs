#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The player's attributes, skills, experience and level (the original's SKILLS.C: get_skill, advance, EXPChange): read
    /// from the record and written to it. A part of UWPlayerVitals (Skills), which holds the health and mana they give.
    /// </summary>
    public sealed class UWPlayerSkills
    {
        private readonly UWPlayerVitals _vitals;

        private readonly UWGameSession _session;

        internal UWPlayerSkills(UWPlayerVitals vitals, UWGameSession session)
        {
            _vitals = vitals;
            _session = session;
        }

        private UWPlayerFile Record => _vitals.Record;

        // ------------------------------------------------- What they tell

        /// <summary>A line for the message scroll - the level-up.</summary>
        public event Action<string>? MessageDue;

        /// <summary>A creature was slain: the dragon nods, and if a reward is due (true) the fanfare
        /// plays. Raised before the experience changes.</summary>
        public event Action<bool>? KillRewarded;

        /// <summary>Lore rose (or was tried): every item in the world may be identified anew.</summary>
        public event Action? IdentificationReset;

        // ------------------------------------------------- Attributes

        public int Strength
        {
            get => Record.Strength;
            private set => Record.Strength = value;
        }

        public int Dexterity
        {
            get => Record.Dexterity;
            private set => Record.Dexterity = value;
        }

        public int Intelligence
        {
            get => Record.Intelligence;
            private set => Record.Intelligence = value;
        }

        /// <summary>The setting SkillRaises' fixed roll (UWSkillRaise.FixedRoll) for this character: its name and
        /// attributes with the numbers given, 0 .. range - 1.</summary>
        public int FixedRoll(int range, params int[] numbers)
        {
            return range <= 1 ? 0 : UWSkillRaise.FixedRoll(range, Record.Name, Strength, Dexterity, Intelligence, numbers);
        }

        // ------------------------------------------------- Experience

        public int Experience => (int)Record.Experience;

        public int Level => Record.CharacterLevel;

        public int SkillPoints => Record.SkillPoints;

        /// <summary>All skill points ever earned.</summary>
        public int SkillPointsTotal => Record.SkillPointsEarned;

        /// <summary>Whether kill rewards are written to the log (UWSettings.LogExperience).</summary>
        public bool LogExperience { get; set; }

        /// <summary>
        /// Records the experience for a slain creature.
        ///
        /// The level is factored in: whoever is deep down gets less for weak opponents.
        /// If the level rises, the original reports "You have attained experience level N" and
        /// recomputes the maximum health.
        /// </summary>
        /// <returns>The experience the kill gave (for the combat log), 0 for none.</returns>
        public int AwardKillExperience(UWObjectClassProperties.Critter critter, bool strong, int dungeonLevel)
        {
            // A dragon nods (UW.EXE AwardKillEXP_seg022_1725, before the fanfare). The reward
            // is 4 * base + 2d(base), a strong individual's times (24..47) / 16, and goes to
            // EXPChange unhalved (deviation 50).
            int reward = _session.Experience.GetKillReward(critter, strong);

            KillRewarded?.Invoke(reward > 0);

            if (reward <= 0)
                return 0;

            int before = Experience;
            int levels = CountExperience(reward, dungeonLevel);

            if (LogExperience)
                UWLog.Info(string.Format("[Experience] +{0} (now {1}), level {2}, skill points {3}.",
                    Experience - before, Experience, Level, SkillPoints));

            ApplyExperienceChange(levels);

            return Experience - before;
        }

        /// <summary>Experience from a conversation (new_player_exp) - without the halving of
        /// kill experience, as in UW.EXE EXPChange_seg037_48. Negative subtracts.</summary>
        public void ChangeExperience(int amount, int dungeonLevel)
        {
            if (amount == 0)
                return;

            ApplyExperienceChange(CountExperience(amount, dungeonLevel));
        }

        /// <summary>The change (UWExperience.Change) counted on the record; how many levels came with it.</summary>
        private int CountExperience(int amount, int dungeonLevel)
        {
            UWExperience.State state = new UWExperience.State
            {
                Experience = Experience, Level = Level, SkillPoints = SkillPoints, SkillPointsTotal = SkillPointsTotal
            };
            int levels = _session.Experience.Change(ref state, amount, dungeonLevel);

            Record.Experience = state.Experience;
            Record.CharacterLevel = state.Level;
            Record.SkillPoints = state.SkillPoints;
            Record.SkillPointsEarned = state.SkillPointsTotal;

            return levels;
        }

        private void ApplyExperienceChange(int levels)
        {
            if (levels <= 0)
                return;

            _vitals.RecomputeMaxima();
            MessageDue?.Invoke(_session.Texts.LevelUp(Level));
        }

        // ------------------------------------------------- Reading and raising skills

        /// <summary>The character's attack value, a separate field next to the skills in
        /// PLAYER.DAT.</summary>
        public int Attack => GetSkillByNumber(AttackSkillNumber);

        /// <summary>
        /// The defence value - the target value against which an attacking critter rolls its
        /// hit check.
        ///
        /// In the reference it sits in a hidden place: its critter table supplies an
        /// opponent's defence value, and for object number 127 - the adventurer, i.e. the
        /// player character itself - it returns exactly this field instead of a table value
        /// (critterobjectdat.defence).
        /// </summary>
        public int Defence => GetSkillByNumber(DefenceSkillNumber);

        public int GetSkill(UWSkill skill)
        {
            return GetSkillByNumber(FirstNamedSkillNumber + (int)skill);
        }

        /// <summary>
        /// THE NUMBERING OF SKILLS IN THE SAVE GAME starts two places before ours:
        /// zero is Attack, one Defence, and only from two on come the eighteen that
        /// our enum lists. The shrine counts the same way (see UWShrineRules), which is why
        /// the methods here use this numbering.
        /// </summary>
        public const int AttackSkillNumber = 0;

        public const int DefenceSkillNumber = 1;

        public const int FirstNamedSkillNumber = 2;

        public const int SkillNumberCount = FirstNamedSkillNumber + UWPlayerFile.SkillCount;

        /// <summary>Highest skill value - it does not go beyond this.</summary>
        public const int MaxSkillValue = UWPlayerFile.MaxSkillValue;

        public int GetSkillByNumber(int skillNumber)
        {
            return skillNumber >= 0 && skillNumber < SkillNumberCount ? Record.Skill(skillNumber) : 0;
        }

        /// <summary>Sets a skill to a value - for x_skills in conversations (see
        /// UWConversationSession). Between zero and the maximum.</summary>
        public void SetSkillByNumber(int skillNumber, int value)
        {
            if (skillNumber < 0 || skillNumber >= SkillNumberCount)
                return;

            Record.WriteSkill(skillNumber, Math.Clamp(value, 0, MaxSkillValue));
        }

        /// <summary>
        /// Which attribute governs a skill: Strength the combat skills, Intelligence
        /// the three magical ones, Dexterity the rest (reference:
        /// playerdatskills.GetGoverningAttribute).
        /// </summary>
        private static int GetGoverningAttribute(int skillNumber)
        {
            if (skillNumber < 7)
                return 0;

            return skillNumber < 10 ? 2 : 1;
        }

        private int GetAttributeValue(int attribute)
        {
            switch (attribute)
            {
                case 1: return Dexterity;
                case 2: return Intelligence;
                default: return Strength;
            }
        }

        /// <summary>Range of the bonus roll, per attribute - taken from the reference.
        /// </summary>
        internal static readonly int[] s_skillRollRange = { 0x19, 0x28, 0x0A };

        /// <summary>
        /// Raises a skill by one point, often by more (reference:
        /// playerdatskills.IncreaseSkill). Returns false if nothing more is possible.
        ///
        /// TWO CAPS: twice the governing attribute, and thirty as a hard limit.
        ///
        /// TWO BONUSES on top when the skill lags far behind its attribute:
        /// below half of its VALUE there is one free point, and below the value another one with
        /// a probability that grows with the gap. UW.EXE SkillGain_ovr143_271 compares against
        /// the attribute score (di = PlayerCritterData[5 + attribute]) in both checks. The
        /// reference compares against the attribute NUMBER (1 or 2) instead, so its free point
        /// never applied; ours follows UW.EXE. After the bonuses UW.EXE clamps the
        /// skill to 30 again (ovr143_384).
        ///
        /// THE FREE POINT NOT FOR STRENGTH: UW.EXE checks "attribute number not zero" for it, and
        /// zero is Strength's, so the combat skills never get it. The CHANCE POINT stands outside
        /// that check and comes for every skill, Strength's with the range 25 (UnderworldExhumed
        /// SKILLS.C get_skill). The reference has both inside the check.
        /// </summary>
        public bool TryIncreaseSkill(int skillNumber)
        {
            if (skillNumber < 0 || skillNumber >= SkillNumberCount)
                return false;

            int attribute = GetGoverningAttribute(skillNumber);
            int attributeValue = GetAttributeValue(attribute);
            int value = GetSkillByNumber(skillNumber);

            if ((attributeValue << 1) < value || value >= MaxSkillValue)
            {
                AfterLoreAttempt(skillNumber);

                return false;
            }

            value++;

            if (attribute != 0 && attributeValue / 2 > value)
                value++;

            // The roll's range is the rule set's (experience.skillRaise.chanceRange). The
            // setting SkillRaises gives the point always or rolls it fixed per raise (UWSkillRaise; Off rolls as
            // the original). Fixed keys on the skill's value BEFORE this raise.
            if (value < attributeValue
                && UWSkillRaise.Roll(_session.Program.SkillRaises, _session.Rules.Experience.SkillRaise.ChanceRange[attribute], _session.Random.Next,
                    Record.Name, Strength, Dexterity, Intelligence, skillNumber, GetSkillByNumber(skillNumber))
                    < attributeValue - value)
                value++;

            if (value > MaxSkillValue)
                value = MaxSkillValue;

            Record.WriteSkill(skillNumber, value);

            // NO MAXIMUM IS RECOMPUTED HERE (get_skill does not call player_compute): a trainer's
            // raise leaves the mana flask's maximum until the next level-up or shrine mantra
            // (UWPlayerVitals.RecomputeMaxima).
            _vitals.RaiseVitalsChanged();

            AfterLoreAttempt(skillNumber);

            return true;
        }

        /// <summary>
        /// BETTER LORE MAKES THE WORLD UNIDENTIFIED AGAIN. Without this it achieved nothing at all:
        /// the check is rolled only once per item (see UWLoreCheck).
        ///
        /// ON EVERY ATTEMPT AT LORE, raised or not: get_skill clears the lore tries for SKILL_LORE
        /// whatever its result (UnderworldExhumed SKILLS.C).
        /// </summary>
        private void AfterLoreAttempt(int skillNumber)
        {
            if (skillNumber != LoreSkillNumber || _vitals.Host == null)
                return;

            IdentificationReset?.Invoke();

            // And the Lore skill is noted for this level (UWPlayerRecordUw1.LoreAt): get_skill
            // writes player->lore[PlayerLevel] up to level 8.
            Record.NoteLoreAt(_vitals.Host.DungeonLevelIndex + 1, GetSkill(UWSkill.Lore));
        }

        /// <summary>Lore in the save game numbering - see AttackSkillNumber.
        /// </summary>
        private const int LoreSkillNumber = FirstNamedSkillNumber + (int)UWSkill.Lore;

        /// <summary>Mana in the save game numbering - see AttackSkillNumber.
        /// </summary>
        public const int ManaSkillNumber = FirstNamedSkillNumber + (int)UWSkill.Mana;

        /// <summary>grant_skill_advance's groups (uw2 game/SKILLS.C:188): the seven combat skills, mana, lore and casting,
        /// the ten others.</summary>
        public const int CombatSkillGroup = -1;

        public const int MagicSkillGroup = -2;

        public const int OtherSkillGroup = -3;

        /// <summary>The first skill of the ten others (traps), in the save game numbering.</summary>
        private const int TrapsSkillNumber = FirstNamedSkillNumber + (int)UWSkill.Traps;

        /// <summary>Mana is favoured in the magic group while below this.</summary>
        private const int FavouredManaBelow = 8;

        /// <summary>
        /// THE SECOND GAME'S ADVANCE BY A SKILL POINT (grant_skill_advance, uw2 game/SKILLS.C:192; x_skills above
        /// 10000 in a conversation, the trainers): a skill number raises that skill through get_skill (TryIncreaseSkill);
        /// a group (CombatSkillGroup 3 tries over its seven, MagicSkillGroup 2 tries over its three with mana while below
        /// 8 on every other roll, OtherSkillGroup 4 tries over its ten) raises a random one of it each try. Then
        /// player_compute(0): the maxima anew (UWPlayerVitals.RecomputeMaxima). True when anything rose. The caller spends the point.
        /// </summary>
        public bool GrantSkillAdvance(int which)
        {
            int start;
            int count;
            int tries;

            switch (which)
            {
                case CombatSkillGroup: start = AttackSkillNumber; count = 7; tries = 3; break;
                case MagicSkillGroup: start = ManaSkillNumber; count = 3; tries = 2; break;
                case OtherSkillGroup: start = TrapsSkillNumber; count = 10; tries = 4; break;
                default: start = which; count = 1; tries = 1; break;
            }

            bool rose = false;

            for (int left = count; tries > 0 && left > 0; tries--, left--)
            {
                int skill;

                // rand() & 2: every other roll keeps a weak mana skill; else start + rand() * count / 0x8000.
                if (start == ManaSkillNumber && GetSkillByNumber(ManaSkillNumber) < FavouredManaBelow && (_session.Random.Next(0x8000) & 2) != 0)
                    skill = ManaSkillNumber;
                else
                    skill = start + (count == 1 ? 0 : _session.Random.Next(count));

                if (TryIncreaseSkill(skill))
                    rose = true;
            }

            _vitals.RecomputeMaxima();

            return rose;
        }

        /// <summary>Spends one skill point.</summary>
        public void SpendSkillPoint()
        {
            if (SkillPoints > 0)
                Record.SkillPoints--;
        }

        // ------------------------------------------------- The start

        private const int AttributeWithoutCharacter = 10;

        /// <summary>The start's presets written into the record; without a character the attributes and the attack at ten.</summary>
        internal void Begin(in UWPlayerVitals.StartValues start, bool hasCharacter)
        {
            if (!hasCharacter)
            {
                Strength = Dexterity = Intelligence = AttributeWithoutCharacter;
                Record.WriteSkill(AttackSkillNumber, AttributeWithoutCharacter);
            }

            if (start.Strength >= 0)
                Strength = start.Strength;

            if (start.Dexterity >= 0)
                Dexterity = start.Dexterity;

            if (start.Intelligence >= 0)
                Intelligence = start.Intelligence;

            if (start.Attack >= 0)
                Record.WriteSkill(AttackSkillNumber, start.Attack);

            if (start.ManaSkill >= 0)
                Record.WriteSkill(ManaSkillNumber, start.ManaSkill);

            if (start.CastingSkill >= 0)
                Record.WriteSkill(FirstNamedSkillNumber + (int)UWSkill.Casting, start.CastingSkill);

            if (start.Level > 0)
                Record.CharacterLevel = start.Level;
            else if (Level < 1)
                Record.CharacterLevel = 1;
        }
    }
}
