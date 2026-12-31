#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT THE CHARACTER PAGES SHOW, IN ONE PLACE: the name, the class,
    /// the level, the six values (strength, dexterity, intelligence, vitality, mana, experience),
    /// the twenty entries of the skill list (attack, defence, the eighteen skills) and the paging of
    /// the original's six-row list. It serves the classic panel's
    /// stats page (UWHudPanel), the modern scheme's original stats page (UWModernStatsPage), the
    /// modern panel's Character tab (UWModernPanel) and the help window's Stats tab (UWHelpWindow).
    /// The words come from UWCharacterText, the numbers from the live UWPlayerVitals.
    ///
    /// THE SPELLINGS DIFFER by page, as the sheet's option (SpellingEnum): the original's pages
    /// in upper case with the level as an ordinal ("1ST") and "a/b"; the modern panel and the help
    /// window readable, in title case, the level as a number and "a / b". Where and how a page
    /// lays the lines out stays with the page.
    ///
    /// One sheet per page: it keeps that page's spelling and list offset; Bind hands in the
    /// sources before reading (the values are read live, nothing is cached).
    ///
    /// THE SECOND GAME'S ORIGINAL PAGE: its list has 21
    /// entries, the skill points first (uw2 STATS.C sp_skill: row + skill_top - 1, the row at -1 the
    /// points with the word 0x1F + 100), the skill words upper-cased (seg039_3452 get_string), the
    /// offset 0 to 15 for six rows (mous_in_stat's mvcheck to 0xF). Bind's game says whose page it
    /// is; the readable spelling keeps the first game's list on both.
    /// </summary>
    public sealed class UWCharacterSheet
    {
        /// <summary>How a page spells the sheet.</summary>
        public enum SpellingEnum
        {
            /// <summary>The original's stats page (classic panel, modern original stats page): the
            /// name upper case and cut to fifteen, "AVATAR" without one; the class upper case; the
            /// level "1ST"; "a/b"; a skill without its word shows no line.</summary>
            Original,

            /// <summary>The modern panel and the help window: the whole name, "Avatar" without one;
            /// title case; the level as a number; "a / b"; a skill without its word as "?".</summary>
            Readable
        }

        /// <summary>The entries of the skill list: Attack and Defense, then the eighteen skills.</summary>
        public const int SkillEntries = UWCharacterText.SkillEntryCount;

        /// <summary>The entry of the second game's original page for the skill points (EntryAtRow's -1).</summary>
        public const int PointsEntry = -1;

        /// <summary>The skill points' word on the second game's page: the skill words' base plus 100 (uw2
        /// STATS.C:119 sk = 100, get_string((sk + 0x1F) | STR_CHARGEN)).</summary>
        public const int SecondGamePointsWord = 100;

        /// <summary>The six values, in the order of the original's page (its labels STR to EXP are
        /// in the picture).</summary>
        public const int ValueCount = 6;

        /// <summary>The values' names where a page writes them itself (the modern panel, the help
        /// window) - English; the modern panel names its pieces by them. What a page
        /// shows is ValueLabel.</summary>
        public static readonly string[] ValueLabels = { "Strength", "Dexterity", "Intelligence", "Vitality", "Mana", "Experience" };

        /// <summary>The values' names' ids in the text table, in the order of ValueLabels.</summary>
        public static readonly string[] ValueLabelIds =
        {
            "hud.sheet.strength", "hud.sheet.dexterity", "hud.sheet.intelligence", "hud.sheet.vitality", "hud.sheet.mana", "hud.sheet.experience"
        };

        /// <summary>A value's name in the language in force.</summary>
        public static string ValueLabel(int row)
        {
            return UWText.T(ValueLabelIds[row]);
        }

        /// <summary>The name in the original's stats header: at most fifteen characters,
        /// upper-cased (UnderworldExhumed STATS.C sp_hdr copies 0xF of the name). It matters because
        /// names can be up to 29 characters long.</summary>
        public const int OriginalNameLength = 0xF;

        public SpellingEnum Spelling { get; }

        /// <summary>The rows the page shows of the skill list at once; the whole list for 0.</summary>
        public int SkillRows { get; }

        /// <summary>The first entry shown (the original's list pages one entry at a time).</summary>
        public int SkillOffset { get; private set; }

        private UWGameTexts _texts = UWGameTexts.None;

        private UWPlayerFile? _player;

        private UWPlayerVitals? _vitals;

        /// <summary>The second game's original page: the points first, the words upper case.</summary>
        private bool _secondGamePage;

        public UWCharacterSheet(SpellingEnum spelling, int skillRows = 0)
        {
            Spelling = spelling;
            SkillRows = skillRows > 0 && skillRows < SkillEntries ? skillRows : SkillEntries;
        }

        /// <summary>The sources the sheet reads: the game's strings (the words), the record
        /// (the name and the class) and the live vitals (every number). Any may be null. game is
        /// whose page the original spelling follows (the second game's list, see above).</summary>
        public UWCharacterSheet Bind(UWGameTexts? texts, UWPlayerFile? player, UWPlayerVitals? vitals, UWGame game)
        {
            _texts = texts ?? UWGameTexts.None;
            _player = player;
            _vitals = vitals;
            _secondGamePage = game == UWGame.Uw2 && IsOriginal;

            // Another game's list may be shorter: the offset stays on it.
            if (SkillOffset > MaxSkillOffset)
                SkillOffset = MaxSkillOffset;

            return this;
        }

        private bool IsOriginal
        {
            get { return Spelling == SpellingEnum.Original; }
        }

        // ------------------------------------------------- Header

        /// <summary>The character's name in the page's spelling.</summary>
        public string Name
        {
            get
            {
                // The second game's page writes no name for none (uw2 STATS.C sp_hdr copies what is there).
                if (_player == null || string.IsNullOrEmpty(_player.Name))
                    return _secondGamePage ? string.Empty : IsOriginal ? "AVATAR" : "Avatar";

                if (!IsOriginal)
                    return _player.Name;

                string name = _player.Name.Length > OriginalNameLength ? _player.Name.Substring(0, OriginalNameLength) : _player.Name;

                return UWText.AllCaps(name);
            }
        }

        /// <summary>The class name from string block 2 (UWGameTexts.ClassName): upper case on
        /// the original's page, title case otherwise; empty without one.</summary>
        public string ClassName
        {
            get
            {
                string className = _player != null ? _texts.ClassName(_player.CharacterClass) : string.Empty;

                return IsOriginal ? UWText.AllCaps(className) : UWCharacterText.TitleCase(className);
            }
        }

        /// <summary>The level: 1ST, 2ND ... on the original's page (UWCharacterText.Ordinal), the
        /// plain number otherwise; empty without vitals.</summary>
        public string LevelText
        {
            get
            {
                if (_vitals == null)
                    return string.Empty;

                if (_secondGamePage)
                    return SecondGameLevelWord(_vitals.Skills.Level);

                return IsOriginal ? UWCharacterText.Ordinal(_vitals.Skills.Level) : _vitals.Skills.Level.ToString();
            }
        }

        /// <summary>THE SECOND GAME'S LEVEL WORD: its own translatable ids,
        /// hud.uw2.level_1 to _3 and _n ("{0}ST", "{0}ND", "{0}RD", "{0}TH" in English: the same as the first game's
        /// Ordinal for its levels 1 to 16).</summary>
        public static string SecondGameLevelWord(int level)
        {
            return level == 1 ? UWText.F("hud.uw2.level_1", level)
                : level == 2 ? UWText.F("hud.uw2.level_2", level)
                : level == 3 ? UWText.F("hud.uw2.level_3", level)
                : UWText.F("hud.uw2.level_n", level);
        }

        /// <summary>The modern panel's class line: "Fighter, level 3".</summary>
        public string ClassWithLevel
        {
            get { return UWText.F("hud.sheet.class_level", ClassName, LevelText); }
        }

        /// <summary>The help window's line under the name: "Level 3 Fighter".</summary>
        public string LevelWithClass
        {
            get { return UWText.F("hud.sheet.level_class", LevelText, ClassName); }
        }

        // ------------------------------------------------- Values

        /// <summary>
        /// One of the six values: strength, dexterity, intelligence; vitality and mana as current
        /// over maximum, rounded; the experience in whole points. Experience is stored in tenths in
        /// the file - divided by ten and truncated; internally the tenths go on, the thresholds in
        /// UWExperience are in that unit too. Empty without vitals or past the six.
        /// </summary>
        public string Value(int row)
        {
            if (_vitals == null)
                return string.Empty;

            string over = IsOriginal ? "/" : " / ";

            switch (row)
            {
                case 0: return _vitals.Skills.Strength.ToString();
                case 1: return _vitals.Skills.Dexterity.ToString();
                case 2: return _vitals.Skills.Intelligence.ToString();
                case 3: return _vitals.CurrentHP + over + _vitals.MaxHP;
                case 4: return _vitals.CurrentMana + over + _vitals.MaxMana;
                case 5: return (_vitals.Skills.Experience / 10).ToString();
                default: return string.Empty;
            }
        }

        /// <summary>The unspent skill points, and the modern panel's words for them.</summary>
        public int SkillPoints
        {
            get { return _vitals != null ? _vitals.Skills.SkillPoints : 0; }
        }

        public string SkillPointsText
        {
            get { return SkillPoints == 1 ? UWText.T("hud.sheet.point_to_spend") : UWText.F("hud.sheet.points_to_spend", SkillPoints); }

        }

        // ------------------------------------------------- Skills

        /// <summary>
        /// An entry of the skill list by its number (0 Attack, 1 Defense, then the skills as
        /// UWSkill + 2), its name in the page's spelling and its live value. The
        /// original's page shows nothing for an entry without its word (both empty), the readable
        /// pages "?" and the value. False (both empty) past the list.
        ///
        /// The defence is the live value (UWPlayerSkills.Defence), not the loaded save game's: a mantra at a shrine
        /// raises it ("You have advanced greatly in defense") and the page shows the new number.
        /// </summary>
        public bool TryGetSkill(int entry, out string name, out string value)
        {
            name = string.Empty;
            value = string.Empty;

            if (entry == PointsEntry && _secondGamePage)
            {
                string? points = _texts.SkillName(SecondGamePointsWord, null);

                if (points == null)
                    return true;

                name = UWText.AllCaps(points);
                value = _vitals != null ? SkillPoints.ToString() : string.Empty;

                return true;
            }

            if (entry < 0 || entry >= SkillEntries)
                return false;

            if (IsOriginal)
            {
                string? word = _texts.SkillName(entry, null);

                if (word == null)
                    return true;

                name = _secondGamePage ? UWText.AllCaps(word) : word;
            }
            else
                name = SkillName(entry);

            value = SkillValue(entry);

            return true;
        }

        /// <summary>An entry's name alone in the page's spelling (TryGetSkill) - for a page that
        /// writes the names once and the values every frame.</summary>
        public string SkillName(int entry)
        {
            if (entry < 0 || entry >= SkillEntries)
                return string.Empty;

            return IsOriginal
                ? _texts.SkillName(entry, string.Empty)
                : UWCharacterText.TitleCase(_texts.SkillName(entry, "?"));
        }

        /// <summary>An entry's live value alone (UWPlayerSkills.GetSkillByNumber: 0 attack, 1
        /// defence, then the skills); empty without vitals or past the list.</summary>
        public string SkillValue(int entry)
        {
            if (_vitals == null || entry < 0 || entry >= SkillEntries)
                return string.Empty;

            return _vitals.Skills.GetSkillByNumber(entry).ToString();
        }

        /// <summary>The entry a row of the shown list stands for (SkillOffset on); on the second game's
        /// page the list's first row is the points (PointsEntry).</summary>
        public int EntryAtRow(int row)
        {
            return SkillOffset + row - (_secondGamePage ? 1 : 0);
        }

        /// <summary>The list's length: the twenty entries, on the second game's page the points before them.</summary>
        public int ListLength
        {
            get { return SkillEntries + (_secondGamePage ? 1 : 0); }
        }

        /// <summary>The highest offset: the list's last page ends with its last entry.</summary>
        public int MaxSkillOffset
        {
            get { return ListLength - SkillRows; }
        }

        /// <summary>Pages the list by entries: -1 back, 1 forward, clamped to the list (the
        /// original's click pages one entry, ovr145_445, the offset clamped to 0..14; the second
        /// game's to 0..15). True when the offset moved.</summary>
        public bool PageSkills(int step)
        {
            int offset = SkillOffset + step;

            if (offset < 0)
                offset = 0;
            else if (offset > MaxSkillOffset)
                offset = MaxSkillOffset;

            if (offset == SkillOffset)
                return false;

            SkillOffset = offset;

            return true;
        }

        // ------------------------------------------------- Signature

        /// <summary>
        /// A signature of every number the sheet shows, so a page redraws as soon as one changes
        /// and not every frame. In the original the stats page updates while open - experience from
        /// exploring, hit points, mana. The name and the class do not change
        /// while a game runs.
        /// </summary>
        public int Signature
        {
            get
            {
                if (_vitals == null)
                    return 0;

                unchecked
                {
                    int signature = 17;

                    signature = (signature * 31) + _vitals.Skills.Strength;
                    signature = (signature * 31) + _vitals.Skills.Dexterity;
                    signature = (signature * 31) + _vitals.Skills.Intelligence;
                    signature = (signature * 31) + _vitals.CurrentHP;
                    signature = (signature * 31) + _vitals.MaxHP;
                    signature = (signature * 31) + _vitals.CurrentMana;
                    signature = (signature * 31) + _vitals.MaxMana;
                    signature = (signature * 31) + (_vitals.Skills.Experience / 10);
                    signature = (signature * 31) + _vitals.Skills.Level;
                    signature = (signature * 31) + _vitals.Skills.SkillPoints;

                    for (int skill = 0; skill < UWPlayerSkills.SkillNumberCount; skill++)
                        signature = (signature * 31) + _vitals.Skills.GetSkillByNumber(skill);

                    return signature;
                }
            }
        }
    }
}
