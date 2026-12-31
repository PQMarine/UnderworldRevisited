#nullable enable

using System.Diagnostics.CodeAnalysis;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE GAME'S OWN TEXTS: the safe lookups over STRINGS.PAK, with the grammar its names are written for and the
    /// game's numbers of the shared sentences. One per installation (UWGameData.Texts); a rule reads its session's
    /// (UWGameSession.Texts), which is None without data, so no caller asks for the data first.
    ///
    /// The lookups are written once, so no caller needs its own try/catch or its own trim of the trailing CR/LF that the
    /// parsed strings carry: a missing block, a missing or empty entry and missing data all give the fallback (empty
    /// unless the caller says otherwise), and the result is trimmed.
    ///
    /// THE "+1" CONVENTION lives here too: the parsed blocks sit one entry higher than the original's numbering (see
    /// UWObjectMechanics.GetTextTrapStringIndex), so an object's name is block 4 at its id plus one. ObjectName and
    /// RawObjectName add that one; the message indices of block 1 are passed as the project numbers them (the
    /// index of the string export, already parsed).
    ///
    /// THE PORT'S OWN TEXTS (T, F, the language file) are UWText.
    /// </summary>
    public sealed class UWGameTexts
    {
        /// <summary>General game messages, the feedback not tied to a level.</summary>
        public const int GeneralBlock = 1;

        /// <summary>Object names, one per object id at id + 1, with the "&amp;" plural and the
        /// "_" article of UWObjectDescriptionFormatter.</summary>
        public const int ObjectNameBlock = 4;

        /// <summary>Block 2: the character words (classes, skills, attributes, mantras).</summary>
        public const int CharacterWordsBlock = 2;

        /// <summary>No texts: a session without data. Every lookup gives its fallback, the grammar is the English one.</summary>
        public static readonly UWGameTexts None = new UWGameTexts(null, UWGameProfiles.Uw1);

        /// <summary>The texts over a game's strings; game: whose numbers the shared sentences stand at.</summary>
        public UWGameTexts(UWStrings? strings, IUWGameProfile game)
        {
            Strings = strings;
            Game = game ?? throw new System.ArgumentNullException(nameof(game), "name the game whose texts these are");
            Items = new UWItemMessages(this);
        }

        /// <summary>The strings the lookups read; null without data.</summary>
        public UWStrings? Strings { get; }

        /// <summary>The game the texts belong to: the shared sentences stand at numbers of its own.</summary>
        public IUWGameProfile Game { get; }

        /// <summary>The grammar the strings' names are written for: the game-text pack's language's, English without a
        /// pack. It changes with the strings (UWGameData.UseGameText).</summary>
        public IUWGrammar Grammar { get; internal set; } = UWGrammar.English;

        /// <summary>The sentences built around an item's name.</summary>
        public UWItemMessages Items { get; }

        /// <summary>A line of any block, trimmed of CR/LF; the fallback when the block or the
        /// entry is missing or the entry is empty.</summary>
        [return: NotNullIfNotNull("fallback")]
        public string? Block(int block, int index, string? fallback = "")
        {
            return Strings != null ? Strings.Line(block, index, fallback) : fallback;
        }

        /// <summary>A general message (block 1) by the project's numbering.</summary>
        [return: NotNullIfNotNull("fallback")]
        public string? General(int index, string? fallback = "")
        {
            return Block(GeneralBlock, index, fallback);
        }

        /// <summary>The raw block 4 entry of an object, "a_torch&amp;torches", with the +1 applied -
        /// for the places that insert a condition word before formatting
        /// (UWItemDescriptions.InsertCondition).</summary>
        [return: NotNullIfNotNull("fallback")]
        public string? RawObjectName(int objectId, string? fallback = "")
        {
            return Block(ObjectNameBlock, objectId + 1, fallback);
        }

        /// <summary>
        /// The name of an object as a word: "torch", or "torches" with plural, or "a torch"
        /// with article - the name format resolved by the language's grammar (IUWGrammar.Name; in
        /// English the "&amp;" and "_" of UWObjectDescriptionFormatter), in a case where the language
        /// has them. The fallback when the name is missing or empty.
        /// </summary>
        [return: NotNullIfNotNull("fallback")]
        public string? ObjectName(int objectId, bool plural = false,
            bool article = false, string? fallback = "", UWGrammarCase grammarCase = UWGrammarCase.Nominative)
        {
            string? raw = RawObjectName(objectId, null);

            if (raw == null)
                return fallback;

            string name = Grammar.Name(raw, plural, article, grammarCase);

            return string.IsNullOrEmpty(name) ? fallback : name;
        }

        /// <summary>The plural where the original adds an "s" to the bare name - "arrows" (the reference's
        /// GetSimpleObjectNameUW plus "s"); the language's plural in a language with a grammar of its own
        /// (IUWGrammar.AddedPlural).</summary>
        public string ObjectNameAddedPlural(int objectId)
        {
            return Grammar.AddedPlural(RawObjectName(objectId, null));
        }

        /// <summary>An object's name as a message's frame takes it (IUWGrammar.TheName: English the bare
        /// singular for "The {0} is locked.", German with the definite article in the case); the
        /// fallback when the name is missing or empty.</summary>
        [return: NotNullIfNotNull("fallback")]
        public string? TheObjectName(int objectId, UWGrammarCase grammarCase, string? fallback = "")
        {
            string? raw = RawObjectName(objectId, null);

            if (raw == null)
                return fallback;

            string name = Grammar.TheName(raw, grammarCase);

            return string.IsNullOrEmpty(name) ? fallback : name;
        }

        /// <summary>The player's own object as a frame takes it (IUWGrammar.YourName: English the bare
        /// singular for "Your {0} was damaged.", German "dein Dolch"); the fallback as TheObjectName.</summary>
        [return: NotNullIfNotNull("fallback")]
        public string? YourObjectName(int objectId, UWGrammarCase grammarCase, string? fallback = "")
        {
            string? raw = RawObjectName(objectId, null);

            if (raw == null)
                return fallback;

            string name = Grammar.YourName(raw, grammarCase);

            return string.IsNullOrEmpty(name) ? fallback : name;
        }

        /// <summary>TheObjectName as a frame's argument that a select can choose by: the name with its
        /// gender and case (UWNamePhrase) - shown, the same text.</summary>
        public UWNamePhrase TheObject(int objectId, UWGrammarCase grammarCase, string fallback = "")
        {
            return Phrase(objectId, TheObjectName(objectId, grammarCase, fallback), grammarCase, 1);
        }

        /// <summary>YourObjectName as a frame's argument with gender and case (UWNamePhrase).</summary>
        public UWNamePhrase YourObject(int objectId, UWGrammarCase grammarCase, string fallback = "")
        {
            return Phrase(objectId, YourObjectName(objectId, grammarCase, fallback), grammarCase, 1);
        }

        /// <summary>ObjectName as a frame's argument with gender and case (UWNamePhrase); a plural
        /// without a count has none (count -1: a plural takes "other").</summary>
        public UWNamePhrase ObjectPhrase(int objectId, bool plural, bool article,
            UWGrammarCase grammarCase = UWGrammarCase.Nominative)
        {
            return Phrase(objectId, ObjectName(objectId, plural, article, string.Empty, grammarCase), grammarCase, plural ? -1 : 1);
        }

        /// <summary>ObjectNameAddedPlural as a frame's argument (UWNamePhrase, no count).</summary>
        public UWNamePhrase ObjectAddedPlural(int objectId)
        {
            return Phrase(objectId, ObjectNameAddedPlural(objectId), UWGrammarCase.Nominative, -1);
        }

        private UWNamePhrase Phrase(int objectId, string text, UWGrammarCase grammarCase, int count)
        {
            string? raw = RawObjectName(objectId, null);

            // The sound tags of the text's start: a frame's "de {0}" may elide to "d'un ...".
            string[]? tags = null;

            if (Grammar is UWGrammarGeneric)
            {
                UWNameFormat? name = UWNameFormat.Parse(raw);

                tags = UWGrammarGeneric.TagsOf(text, name, name?.Singular);
            }

            return new UWNamePhrase(text, Grammar.GenderOf(raw), Grammar.CaseKey(grammarCase), count, tags);
        }

        /// <summary>An object's name on the modern interface's label (the bags' tooltip):
        /// IUWGrammar.ItemLabel - "Torch", "3 Torches", "Cursed sword".</summary>
        public string ObjectLabel(int objectId, int count, bool cursed)
        {
            return Grammar.ItemLabel(RawObjectName(objectId, null), count, cursed);
        }

        /// <summary>A message line from its frame (F) as the language of the data's names writes a
        /// sentence (IUWGrammar.Sentence: German starts it with a capital, English leaves it).</summary>
        public string Sentence(string id, params object?[] args)
        {
            return Grammar.Sentence(UWText.F(id, args));
        }

        /// <summary>A conversation partner's name (block 7) as shown - IUWGrammar.PersonName; the
        /// fallback when it is missing or empty.</summary>
        [return: NotNullIfNotNull("fallback")]
        public string? PartnerName(int index, string? fallback = "")
        {
            string? raw = Block(UWConversations.PartnerNameStringBlock, index, null);

            return raw == null ? fallback : Grammar.PersonName(raw);
        }

        /// <summary>
        /// The level-up line (the first game's string block 1, number 148): the text ends with a space and without the
        /// number, the game appends it from a two-character buffer: a space and the digit below level 10, two digits
        /// from 10 on - so "level  2" with two spaces, and NO FULL STOP (level-up routine of
        /// overlay 143 and its buffer " 0\n" in UW.EXE). The frame msg.level_up goes around the line
        /// and the number, so a language can put words after the number.
        /// </summary>
        public string LevelUp(int level)
        {
            string text = General(Game.Facts.Player.LevelUpString, null) ?? UWText.T("msg.level_up.fallback");

            return Sentence("msg.level_up", UWText.Fragment(text), level < 10 ? " " + level : level.ToString());
        }

        /// <summary>The name of a character class as the file spells it (upper case on the
        /// original's pages comes from the caller), trimmed; the fallback for no class (below 0)
        /// or no string. Fighter is at 24, not at 23 - the export in AllStrings.txt writes the raw
        /// runtime indices, so there is no offset here.</summary>
        [return: NotNullIfNotNull("fallback")]
        public string? ClassName(int playerClass, string? fallback = "")
        {
            return playerClass < 0 ? fallback : CharacterWord(UWStringIds.ClassNameBase + playerClass, fallback);
        }

        /// <summary>An entry of the skill list by its number: 0 Attack, 1 Defense, then the skills
        /// (UWSkill + 2) - the numbering of the stats pages, the shrine and character
        /// creation alike. Trimmed; the fallback for no string.</summary>
        [return: NotNullIfNotNull("fallback")]
        public string? SkillName(int entry, string? fallback = "")
        {
            return entry < 0 ? fallback : CharacterWord(UWStringIds.SkillNameBase + entry, fallback);
        }

        /// <summary>A word of block 2, trimmed at both ends as every page trimmed it.</summary>
        [return: NotNullIfNotNull("fallback")]
        private string? CharacterWord(int index, string? fallback)
        {
            string? word = Block(CharacterWordsBlock, index, null);

            return word == null ? fallback : word.Trim();
        }
    }
}
