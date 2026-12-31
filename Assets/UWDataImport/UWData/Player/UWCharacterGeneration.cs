#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The original's character creation - the sequence and the dice rolls, without display
    /// (that is UWCharacterCreationScreen).
    ///
    /// THE SEQUENCE is in CHRGEN.DAT, 238 bytes that uw-formats.txt considers unknown.
    /// Decoded after the reference (chargen.cs): eight records of 18 bytes,
    /// one per question - byte 0 the number of the question text in string block 2, byte 8 the
    /// number of answers. From 0x90 the answer texts follow as words, one zero-terminated
    /// list per question:
    ///
    ///   0  Sex              "Choose character sex:"   Male / Female
    ///   1  Handedness       "Select handedness:"      Left / Right
    ///   2  Class            "Pick a class:"           eight classes
    ///   3  Skill            "Pick a skill:"           comes from SKILLS.DAT, placeholder here
    ///   4  Portrait         (no text)                 five images from CHRBTNS.GR
    ///   5  Difficulty       "Choose difficulty:"      Standard / Easy
    ///   6  Name             "Name: "                  text input
    ///   7  Confirmation     "Keep this character?"    Yes / No
    ///
    /// THE VALUES come from SKILLS.DAT: per class strength, dexterity, intelligence and a sum
    /// of bonus points that is randomly distributed over the three in chunks of one to four
    /// (ovr098_582) - or, with ManualAttributes, by the player himself (Stage.Attributes, a
    /// deliberate deviation, off by default).
    /// After that, five groups per class: a group with one skill is innate and is rolled
    /// right away, a group with several is a question to the player. Every choice rolls the
    /// skill up (RollSkill): the first time three plus one ninth of the governing attribute,
    /// after that one plus one thirteenth, each plus a random amount and three (a skill held
    /// already: two) skill checks against 20. At most 30. The same skill may be chosen several times
    /// (fighter: Attack or Defense once more).
    ///
    /// Vitality and mana as on level-up (UWExperience), level 1, experience 0, one
    /// skill point, fed and rested, clock at 0x10B3000 (reference: InitEmptyPlayer).
    /// </summary>
    public class UWCharacterGeneration
    {
        public enum Stage
        {
            Sex,
            Handedness,
            Class,
            /// <summary>Only with ManualAttributes: the player deals the class's bonus points.</summary>
            Attributes,
            Skill,
            Portrait,
            Difficulty,
            Name,
            Confirm,
            Done
        }

        /// <summary>Skills in the original's numbering: 0 Attack, 1 Defense, then the
        /// eighteen named ones from UWSkill.</summary>
        public const int SkillNumberCount = 20;

        public const int PortraitCount = 5;

        public const int ClassCount = 8;

        /// <summary>Highest value of a skill at creation.</summary>
        public const int MaxSkillValue = UWPlayerFile.MaxSkillValue;

        /// <summary>Target value of the checks when rolling a skill up.</summary>
        private const int SkillRollTarget = 0x14;

        /// <summary>A bonus portion is (RNG &amp; 3) + 1 points (ovr098_582).</summary>
        private const int BonusPortionRange = 4;

        /// <summary>No attribute is dealt above this at creation (ovr098_582).</summary>
        private const int MaxAttributeValue = 30;

        /// <summary>How long a name the original can hold: 29 characters, the 30-byte field less
        /// its zero (UnderworldExhumed CHARGEN.C pickopt "len &lt; 0x1D", strncpy of 29).</summary>
        public const int MaxNameLength = UWPlayerFile.MaxNameLength;

        /// <summary>Where the typed name's pen starts, less the prompt's width, and the x it must
        /// stay left of for another character - pickopt starts at string_width(prompt) + 0xA8
        /// and takes a character only while x &lt; 0x12E, so the name also stops when it no
        /// longer fits the box, whatever its length.</summary>
        public const int NameInputLeftX = 0xA8;

        public const int NameInputRightX = 0x12E;

        /// <summary>
        /// Whether the name input takes one more character (pickopt): fewer than MaxNameLength
        /// typed, and the pen - the prompt's and the typed text's width from NameInputLeftX - still
        /// left of NameInputRightX. The widths are the caller's, in the creation font's pixels.
        /// </summary>
        public static bool AcceptsNameCharacter(int typedLength, int promptAndNameWidth)
        {
            return typedLength < MaxNameLength && NameInputLeftX + promptAndNameWidth < NameInputRightX;
        }

        // String block 2
        private const int StringBlock = 2;

        /// <summary>Male and Female (block 2), public for the fit check (UWClassicFit).</summary>
        public const int SexStringBase = 10;

        /// <summary>Str: Dex: Int: Vit: (block 2), the labels the creation screen shows.</summary>
        public const int AttributeStringBase = 18;

        public const int AttributeLabelCount = 4;

        /// <summary>The numbers in CHRGEN.DAT count like the original; our string block is
        /// one higher (see UWGameData.GetGeneralMessage). The fixed numbers above are
        /// already converted.</summary>
        private const int ChrgenStringOffset = 1;

        private const int QuestionRecordSize = 18;

        private const int QuestionCount = 8;

        private const int QuestionBodyOffset = 0x90;

        private class Question
        {
            public int StringId;

            public List<int> ChoiceStrings = new List<int>();
        }

        private readonly Question[] _questions = new Question[QuestionCount];

        private readonly UWGameTexts _texts;

        private readonly UWMiscDataFiles.CharacterSkills? _skillData;

        public bool IsLoaded { get; private set; }

        public Stage CurrentStage { get; private set; } = Stage.Done;

        /// <summary>The question text of the current stage, empty if there is none.</summary>
        public string QuestionText { get; private set; } = string.Empty;

        /// <summary>The answers of the current stage - five empty ones for portraits.</summary>
        public IReadOnlyList<string> Choices => _choices;

        private readonly List<string> _choices = new List<string>();

        /// <summary>The skill numbers behind the answers of the skill question.</summary>
        private readonly List<int> _skillChoiceNumbers = new List<int>();

        private IReadOnlyList<byte[]>? _skillGroups;

        private int _skillGroup;

        public bool IsFemale { get; private set; }

        public bool IsLeftHanded { get; private set; }

        /// <summary>0 to 7, or -1 while none is chosen.</summary>
        public int CharacterClass { get; private set; } = -1;

        public int Body { get; private set; }

        /// <summary>0 Standard, 1 Easy - the order of the answers.</summary>
        public int Difficulty { get; private set; }

        public string Name { get; private set; } = string.Empty;

        public int Strength { get; private set; }

        public int Dexterity { get; private set; }

        public int Intelligence { get; private set; }

        private readonly int[] _skills = new int[SkillNumberCount];

        /// <summary>
        /// THE PLAYER DEALS THE BONUS POINTS HIMSELF, for those who do not
        /// like their values to depend on luck; a deliberate deviation, off by default, set from
        /// UWUserSettings. After the class the stage Attributes offers plus and minus for each
        /// attribute, between the class's base value and 30, until no point is left; then the
        /// innate skills are rolled as usual - they depend on the attributes. Only the
        /// attributes: the skills keep their dice.
        /// </summary>
        public bool ManualAttributes { get; set; }

        /// <summary>The new-game square the program holds (UWGameData.TryGetStartSquare), -1 for none: the
        /// character starts there unless the rule set changed story.start.</summary>
        public int ProgramStartX { get; set; } = -1;

        /// <summary>The height a new character stands at on a square of the first level (UWGameData.TryGetStartHeight,
        /// player_setup's floor), set by the character creation screen; null keeps NewCharacter's (the original
        /// start's 0x300).</summary>
        public Func<int, int, int?>? StartHeight { get; set; }

        public int ProgramStartY { get; set; } = -1;

        /// <summary>Bonus points not dealt yet (Stage.Attributes).</summary>
        public int BonusPointsLeft { get; private set; }

        private readonly int[] _baseAttributes = new int[3];

        public int MaxVitality { get; private set; }

        public int MaxMana { get; private set; }

        /// <summary>The session that rolls the character.</summary>
        private readonly UWGameSession _session;

        public UWCharacterGeneration(UWGameTexts texts, UWMiscDataFiles? misc, UWGameSession session)
        {
            _session = session;
            _texts = texts;
            _skillData = misc != null ? misc.SkillChoices : null;

            byte[]? data = misc != null ? misc.RawCharacterGeneration : null;

            if (data == null || data.Length < QuestionBodyOffset || _skillData == null || !_skillData.IsLoaded)
                return;

            int body = QuestionBodyOffset;

            for (int at = 0; at < QuestionCount; at++)
            {
                Question question = new Question
                {
                    StringId = data[at * QuestionRecordSize]
                };

                // The answer lists follow one another, each terminated by a zero word.
                // The count in byte 8 of the record applies only to the fixed questions; for the
                // skill question the original fills it in only at runtime.
                while (body + 1 < data.Length)
                {
                    int word = data[body] | (data[body + 1] << 8);
                    body += 2;

                    if (word == 0)
                        break;

                    question.ChoiceStrings.Add(word);
                }

                _questions[at] = question;
            }

            IsLoaded = true;
        }

        public int GetSkill(int skillNumber)
        {
            return skillNumber >= 0 && skillNumber < SkillNumberCount ? _skills[skillNumber] : 0;
        }

        public string GetSkillName(int skillNumber)
        {
            return _texts.SkillName(skillNumber);
        }

        /// <summary>The block 2 index of a question's text (CHRGEN.DAT, 0 to 7, converted to our numbering);
        /// -1 before the data is loaded. For the fit check (UWClassicFit).</summary>
        public int QuestionStringIndex(int question)
        {
            return IsLoaded && question >= 0 && question < QuestionCount ? _questions[question].StringId + ChrgenStringOffset : -1;
        }

        /// <summary>The block 2 indices of a question's answers (CHRGEN.DAT; the skill question's are a placeholder).</summary>
        public List<int> ChoiceStringIndices(int question)
        {
            List<int> indices = new List<int>();

            if (IsLoaded && question >= 0 && question < QuestionCount)
            {
                foreach (int choiceString in _questions[question].ChoiceStrings)
                    indices.Add(choiceString + ChrgenStringOffset);
            }

            return indices;
        }

        public string GetAttributeLabel(int index)
        {
            return GetString(AttributeStringBase + index);
        }

        public string ClassName => _texts.ClassName(CharacterClass);

        public string SexName => GetString(SexStringBase + (IsFemale ? 1 : 0));

        /// <summary>Start over - also after a "No" at the end.</summary>
        public void Begin()
        {
            IsFemale = false;
            IsLeftHanded = false;
            CharacterClass = -1;
            Body = 0;
            Difficulty = 0;
            Name = string.Empty;
            Strength = 0;
            Dexterity = 0;
            Intelligence = 0;
            MaxVitality = 0;
            MaxMana = 0;
            BonusPointsLeft = 0;
            Array.Clear(_skills, 0, _skills.Length);
            _skillGroups = null;
            _skillGroup = 0;

            Enter(IsLoaded ? Stage.Sex : Stage.Done);
        }

        /// <summary>An answer to the current question, as an index into Choices.</summary>
        public void Choose(int choice)
        {
            if (choice < 0 || choice >= _choices.Count)
                return;

            switch (CurrentStage)
            {
                case Stage.Sex:
                    IsFemale = choice == 1;
                    Enter(Stage.Handedness);
                    break;

                case Stage.Handedness:
                    IsLeftHanded = choice == 0;
                    Enter(Stage.Class);
                    break;

                case Stage.Class:
                    InitClass(choice);
                    Enter(ManualAttributes ? Stage.Attributes : Stage.Skill);
                    break;

                case Stage.Attributes:
                    ChooseAttribute(choice);
                    break;

                case Stage.Skill:
                    if (choice < _skillChoiceNumbers.Count)
                        RollSkill(_skillChoiceNumbers[choice]);

                    _skillGroup++;
                    Enter(Stage.Skill);
                    break;

                case Stage.Portrait:
                    Body = choice;
                    Enter(Stage.Difficulty);
                    break;

                case Stage.Difficulty:
                    Difficulty = choice;
                    Enter(Stage.Name);
                    break;

                case Stage.Confirm:
                    if (choice == 0)
                        Enter(Stage.Done);
                    else
                        Begin();
                    break;
            }
        }

        /// <summary>The typed name - completes the name question.</summary>
        public void SetName(string name)
        {
            if (CurrentStage != Stage.Name)
                return;

            string trimmedName = name.Trim();

            if (trimmedName.Length == 0)
                return;

            if (trimmedName.Length > MaxNameLength)
                trimmedName = trimmedName.Substring(0, MaxNameLength);

            Name = trimmedName;
            Enter(Stage.Confirm);
        }

        private void Enter(Stage stage)
        {
            CurrentStage = stage;
            _choices.Clear();
            _skillChoiceNumbers.Clear();
            QuestionText = string.Empty;

            switch (stage)
            {
                case Stage.Sex:
                    PresentQuestion(0);
                    break;

                case Stage.Handedness:
                    PresentQuestion(1);
                    break;

                case Stage.Class:
                    PresentQuestion(2);
                    break;

                case Stage.Attributes:
                    PresentAttributeChoice();
                    break;

                case Stage.Skill:
                    if (!PresentSkillChoice())
                        Enter(Stage.Portrait);
                    break;

                case Stage.Portrait:
                    for (int at = 0; at < PortraitCount; at++)
                        _choices.Add(string.Empty);
                    break;

                case Stage.Difficulty:
                    PresentQuestion(5);
                    break;

                case Stage.Name:
                    QuestionText = GetString(_questions[6].StringId + ChrgenStringOffset);
                    break;

                case Stage.Confirm:
                    PresentQuestion(7);
                    break;
            }
        }

        private void PresentQuestion(int question)
        {
            Question questionEntry = _questions[question];

            QuestionText = GetString(questionEntry.StringId + ChrgenStringOffset);

            foreach (int choiceString in questionEntry.ChoiceStrings)
                _choices.Add(GetString(choiceString + ChrgenStringOffset));
        }

        /// <summary>The next group with a choice; false if none is left.</summary>
        private bool PresentSkillChoice()
        {
            if (_skillGroups == null)
                return false;

            while (_skillGroup < _skillGroups.Count && _skillGroups[_skillGroup].Length < 2)
                _skillGroup++;

            if (_skillGroup >= _skillGroups.Count)
                return false;

            QuestionText = GetString(_questions[3].StringId + ChrgenStringOffset);

            foreach (byte skill in _skillGroups[_skillGroup])
            {
                _skillChoiceNumbers.Add(skill);
                _choices.Add(GetSkillName(skill));
            }

            return true;
        }

        /// <summary>Base values of the class, distribute bonus points (ovr098_582), roll innate
        /// skills (reference: RollClassBaseSkills).</summary>
        private void InitClass(int characterClass)
        {
            CharacterClass = characterClass;
            Array.Clear(_skills, 0, _skills.Length);

            int strength, dexterity, intelligence, bonus;

            if (_skillData == null || !_skillData.TryGetBaseAttributes(characterClass, out strength, out dexterity, out intelligence, out bonus))
            {
                strength = 12;
                dexterity = 12;
                intelligence = 12;
                bonus = 0;
            }

            Strength = strength;
            Dexterity = dexterity;
            Intelligence = intelligence;

            _baseAttributes[0] = strength;
            _baseAttributes[1] = dexterity;
            _baseAttributes[2] = intelligence;

            _skillGroups = _skillData?.GetGroups(characterClass);
            _skillGroup = 0;

            if (ManualAttributes)
            {
                BonusPointsLeft = bonus;
                Recalculate();

                return;
            }

            // THE BONUS POINTS AS UW.EXE DEALS THEM (ovr098_582): in portions of
            // (RNG & 3) + 1, so one to FOUR points, each to an attribute RNG % 3, a portion cut to
            // what is left and to what the attribute still has up to 30. The reference deals one to three
            // and knows no cap; ours follows UW.EXE.
            int[] attributes = { Strength, Dexterity, Intelligence };

            while (bonus > 0)
            {
                int add = 1 + _session.Random.Next(BonusPortionRange);

                if (add > bonus)
                    add = bonus;

                int attribute = _session.Random.Next(3);

                if (attributes[attribute] + add > MaxAttributeValue)
                    add = MaxAttributeValue - attributes[attribute];

                attributes[attribute] += add;
                bonus -= add;
            }

            Strength = attributes[0];
            Dexterity = attributes[1];
            Intelligence = attributes[2];

            RollInnateSkills();
        }

        /// <summary>A group with one skill is innate and rolled right away (RollClassBaseSkills).
        /// </summary>
        private void RollInnateSkills()
        {
            if (_skillGroups != null)
            {
                foreach (byte[] group in _skillGroups)
                {
                    if (group.Length == 1)
                        RollSkill(group[0]);
                }
            }

            Recalculate();
        }

        /// <summary>The answers of Stage.Attributes, in this order: plus and minus for strength,
        /// dexterity and intelligence, then done.</summary>
        private const int AttributeDoneChoice = 6;

        /// <summary>The port's own words of the manual dealing (msg.creation.*).</summary>
        private static string PointsLeftText => UWText.T(PointsLeftTextId);

        private static string DoneText => UWText.T(DoneTextId);

        public const string PointsLeftTextId = "msg.creation.points_left";

        public const string DoneTextId = "msg.creation.done";

        private void PresentAttributeChoice()
        {
            QuestionText = PointsLeftText + BonusPointsLeft;

            for (int attribute = 0; attribute < 3; attribute++)
            {
                string label = GetAttributeLabel(attribute).Trim().TrimEnd(':');

                _choices.Add(label + " +");
                _choices.Add(label + " -");
            }

            _choices.Add(DoneText);
        }

        /// <summary>Plus or minus one point on an attribute - between its class base value and
        /// 30, and only while points are left to give - or done once none is left.</summary>
        private void ChooseAttribute(int choice)
        {
            if (choice == AttributeDoneChoice)
            {
                if (BonusPointsLeft > 0)
                    return;

                RollInnateSkills();
                Enter(Stage.Skill);

                return;
            }

            int attribute = choice / 2;
            bool plus = choice % 2 == 0;
            int[] values = { Strength, Dexterity, Intelligence };

            if (plus && BonusPointsLeft > 0 && values[attribute] < MaxAttributeValue)
            {
                values[attribute]++;
                BonusPointsLeft--;
            }
            else if (!plus && values[attribute] > _baseAttributes[attribute])
            {
                values[attribute]--;
                BonusPointsLeft++;
            }

            Strength = values[0];
            Dexterity = values[1];
            Intelligence = values[2];

            Recalculate();
            Enter(Stage.Attributes);
        }

        /// <summary>
        /// Rolls a skill up (UnderworldExhumed SKILLS.C add_to_skill): a new skill gets 3 plus the
        /// attribute / 9, 0 to 2 at random and THREE checks against 20; a skill already held gets
        /// 1 plus the attribute / 13, 0 or 1 at random and TWO checks. The reference's
        /// chargen.RollSkill rolls three for a skill picked again too; ours follows add_to_skill.
        /// </summary>
        private void RollSkill(int skill)
        {
            if (skill < 0 || skill >= SkillNumberCount)
                return;

            int value = _skills[skill];
            int baseValue;
            int divisor;
            int rolls;

            if (value == 0)
            {
                baseValue = 3;
                divisor = 9;
                rolls = 3;
            }
            else
            {
                baseValue = 1;
                divisor = 0xD;
                rolls = 2;
            }

            int governing = GetGoverningValue(skill);

            value += baseValue;
            value += governing / divisor;
            value += _session.Random.Next(rolls);

            for (int at = 0; at < rolls; at++)
                value += (int)_session.SkillCheck.Check(governing, SkillRollTarget);

            if (value > MaxSkillValue)
                value = MaxSkillValue;

            if (value < 0)
                value = 0;

            _skills[skill] = value;

            Recalculate();
        }

        /// <summary>The governing attribute: combat depends on strength, magic and lore on
        /// intelligence, the rest on dexterity (reference: playerdat.GetGoverningAttribute).</summary>
        private int GetGoverningValue(int skill)
        {
            if (skill < 7)
                return Strength;

            if (skill < 10)
                return Intelligence;

            return Dexterity;
        }

        private void Recalculate()
        {
            MaxVitality = _session.Experience.GetMaximumHealth(Strength, 1);
            MaxMana = UWExperience.GetMaximumMana(_skills[(int)UWSkill.Mana + 2], Intelligence);
        }

        /// <summary>Reads through UWText, so the trailing CR/LF of the parsed strings
        /// is trimmed here as everywhere else.</summary>
        private string GetString(int index)
        {
            return _texts.Block(StringBlock, index);
        }

        /// <summary>The finished character's choices and values, which the game's PLAYER.DAT is made from
        /// (IUWPlayerVariant.NewCharacter).</summary>
        public UWNewCharacter Result()
        {
            int[] named = new int[UWPlayerFile.SkillCount];

            for (int at = 0; at < named.Length; at++)
                named[at] = _skills[at + 2];

            // THE START: a rule set that changed story.start wins, else the program's square, else the rule
            // set's (its default the original's 32/2).
            UWRulesStory.StartRules start = _session.Rules.Story.Start;
            bool rulesChanged = start.TileX != UWQuestPlaces.StartTileX || start.TileY != UWQuestPlaces.StartTileY;
            bool program = !rulesChanged && ProgramStartX >= 0 && ProgramStartY >= 0;

            int startX = program ? ProgramStartX : start.TileX;
            int startY = program ? ProgramStartY : start.TileY;
            UWNewCharacter character = new UWNewCharacter(_session.Rules)
            {
                StartTileX = startX,
                StartTileY = startY,
                Name = Name,
                CharacterClass = CharacterClass < 0 ? 0 : CharacterClass,
                Body = Body,
                IsFemale = IsFemale,
                IsLeftHanded = IsLeftHanded,
                Difficulty = Difficulty,
                Strength = Strength,
                Dexterity = Dexterity,
                Intelligence = Intelligence,
                Attack = _skills[0],
                Defense = _skills[1],
                Skills = named,
                MaxVitality = MaxVitality,
                MaxMana = MaxMana
            };

            // On the start square's floor, as player_setup puts the player - not the original start's height on
            // another square (a moved start dropped the character from it).
            int? height = StartHeight?.Invoke(startX, startY);

            if (height.HasValue)
                character.StartZ = height.Value;

            return character;
        }
    }
}
