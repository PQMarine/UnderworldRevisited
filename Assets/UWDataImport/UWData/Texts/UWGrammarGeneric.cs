#nullable enable

using System;
using System.Collections.Generic;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE GRAMMAR OF A LANGUAGE WITHOUT A CLASS OF ITS OWN: every
    /// code but English and German - a French, Russian, Japanese or Chinese pack starts without code.
    /// Its rules are a small HEADER of ids in the language's own Languages/&lt;code&gt;.tsv (UWText, read
    /// live, so the switch of language takes them at once); the English values are the defaults and
    /// leave a name as bare as English leaves a name without article:
    ///
    ///   grammar.rule.genders       the gender letters the names use ("m f", "m f n"; none)
    ///   grammar.rule.cases         the case keys the names may name forms for ("nom gen dat acc ins loc")
    ///   grammar.rule.case.subject  the case key of a subject (nom)
    ///   grammar.rule.case.object   the case key where the code asks for an object - "You read {0}" (acc)
    ///   grammar.rule.case.place    the case key after "on" - "the trap on {1}" (dat)
    ///   grammar.rule.case.look     the case key of the thing in the look sentence (acc)
    ///   grammar.rule.plural        a code whose CLDR plural rule to take (auto: the language's)
    ///   grammar.rule.capital       yes: a message line starts with a capital (no)
    ///   grammar.rule.letters       the letters beyond ASCII the text entries take (none)
    ///   grammar.rule.alphabet      the letter grid's letters in order, upper case (A-Z; read for every
    ///                              language - UWGrammarEnglish.Alphabet)
    ///   grammar.rule.alphabet.lower  their lower case, letter for letter (auto: char.ToLowerInvariant)
    ///   grammar.rule.font          the fonts that draw what the port's fonts lack (none; read for every
    ///                              language - UWLanguageFont); with one the letters beyond
    ///                              the classic fonts are typeable and drawn
    ///   grammar.rule.ime           yes: the text entries use the system's input method (no; UWLanguageFont)
    ///   grammar.rule.classic.font  modern: the classic texts start in the modern font (original; UWLanguageFont)
    ///   grammar.rule.classic.bold  yes: their CJK characters bold in the modern font (no; UWLanguageFont)
    ///   grammar.rule.allcaps      pairs of a character and what it becomes when a whole text is set in capitals
    ///                              (none; GitHub issue 44, read for every language - UWText.AllCaps): Greek
    ///                              "ΆΑ ΈΕ ΉΗ ΊΙ ΌΟ ΎΥ ΏΩ ΐΪ ΰΫ" drops the tonos
    ///   grammar.rule.tags          the sound tags a phrase's start gives it, for the frames' select (none;
    ///                              for elisions such as French): "v=a e i o u h; z=sb sc"
    ///                              - a phrase starting with one of a tag's beginnings has it, a name's
    ///                              prefix adds or takes one away when the phrase starts with its noun
    ///                              ("m-v:héros", UWNameFormat); select tries the tags before the gender
    ///                              (UWNamePhrase.SelectKeys): "{0,select,v{l'{0}}f{la {0}}other{le {0}}}"
    ///   grammar.article.indefinite the indefinite article around the noun phrase {0} ("{0}": none;
    ///                              "{0,select,f{une {0}}other{un {0}}}")
    ///   grammar.article.definite   the definite one, the same way ("{0,select,f{la {0}}other{le {0}}}")
    ///   grammar.article.your       the possessive of the player's own thing ("{0}")
    ///   grammar.phrase.words       a word before or after the noun: {0} the word, {1} the noun phrase
    ///                              ("{0} {1}"; "{1} {0}" puts it after; "{0}{1}" without a blank)
    ///   grammar.phrase.count       a count: {0} the number, {1} the phrase in the count's plural ("{0} {1}")
    /// The {0} of the article and word frames is the name (UWNamePhrase: gender, case, count), so they
    /// may select on its gender and case and count by plural. The WORDS (the condition words of block 5,
    /// the attitude words, grammar.word.magical and .cursed) are fragments with {0} the name: a word
    /// may agree ("{0,select,f{usée}other{usé}}"). The NAMES are in UWNameFormat (gender prefix, named
    /// cases, per-category plurals); a name without the prefix reads by the English rules, as in German.
    /// The look's frames (grammar.look.*) and the messages' (msg.*) are the language's as for every
    /// language. English and German keep their classes and do not read the header.
    /// </summary>
    public sealed class UWGrammarGeneric : UWGrammarEnglish
    {
        private readonly string _code;

        public UWGrammarGeneric(string code)
        {
            _code = code;
        }

        public override string Code => _code;

        /// <summary>The value "none" of a header list.</summary>
        public const string NoneValue = "none";

        // ------------------------------------------------- The header

        private static string Rule(string id)
        {
            return UWText.T(id).Trim();
        }

        /// <summary>The header's gender letters, empty for none.</summary>
        public static string Genders
        {
            get
            {
                StringBuilder letters = new StringBuilder();

                foreach (char letter in Rule("grammar.rule.genders").ToLowerInvariant())
                {
                    if (UWNameFormat.GenderLetters.IndexOf(letter) >= 0 && letters.ToString().IndexOf(letter) < 0)
                        letters.Append(letter);
                }

                return letters.ToString();
            }
        }

        /// <summary>The case keys the names may name forms for: the header's list and the four roles.</summary>
        public static string[] Cases
        {
            get
            {
                List<string> keys = new List<string>();

                foreach (string key in (Rule("grammar.rule.cases") + " " + Rule("grammar.rule.case.subject") + " " + Rule("grammar.rule.case.object")
                    + " " + Rule("grammar.rule.case.place") + " " + Rule("grammar.rule.case.look")).Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (key != NoneValue && !keys.Contains(key))
                        keys.Add(key);
                }

                return keys.ToArray();
            }
        }

        private static string CaseOf(string id)
        {
            string key = Rule(id);

            return key.Length == 0 ? UWNameFormat.Nominative : key;
        }

        private static string LookCase => CaseOf("grammar.rule.case.look");

        private static string SubjectCase => CaseOf("grammar.rule.case.subject");

        public override string CaseKey(UWGrammarCase grammarCase)
        {
            switch (grammarCase)
            {
                case UWGrammarCase.Accusative:
                    return CaseOf("grammar.rule.case.object");
                case UWGrammarCase.Dative:
                    return CaseOf("grammar.rule.case.place");
                default:
                    return SubjectCase;
            }
        }

        /// <summary>The letters beyond ASCII of the header that the classic fonts draw.</summary>
        public override string TypeableLetters
        {
            get
            {
                StringBuilder letters = new StringBuilder();
                string letterRule = Rule("grammar.rule.letters");

                if (letterRule == NoneValue)
                    return string.Empty;

                // With a font of its own (UWLanguageFont) the language draws them all.
                bool ownFont = UWLanguageFont.HasFont;

                foreach (char letter in letterRule)
                {
                    if (letter > '~' && (ownFont || Array.IndexOf(UWFontGlyphBuilder.Characters, letter) >= 0) && letters.ToString().IndexOf(letter) < 0)
                        letters.Append(letter);
                }

                return letters.ToString();
            }
        }

        public override bool NamesHaveGender => Genders.Length > 0;

        private string PluralCode => UWText.PluralCode;

        /// <summary>The header's ids, for the checks.</summary>
        public static readonly string[] HeaderIds =
        {
            "grammar.rule.genders", "grammar.rule.cases", "grammar.rule.case.subject", "grammar.rule.case.object", "grammar.rule.case.place",
            "grammar.rule.case.look", "grammar.rule.plural", "grammar.rule.capital", "grammar.rule.letters", "grammar.rule.alphabet",
            "grammar.rule.alphabet.lower", UWLanguageFont.FontRuleId, UWLanguageFont.ImeRuleId, UWLanguageFont.ClassicFontRuleId, UWLanguageFont.ClassicBoldRuleId, TagsRuleId, "grammar.article.indefinite",
            "grammar.article.definite", "grammar.article.your", "grammar.phrase.words", "grammar.phrase.count"
        };

        /// <summary>What is wrong with a header (text gives an id's text in the language, or null for
        /// one it leaves English): genders that are no letters of the format, a case key the format does
        /// not know, capital neither yes nor no, letters the classic fonts cannot draw (a warning-worthy
        /// note: they are left out), a plural rule that names no code; select and plural of the frames
        /// are the language file's own check. Empty when fine.</summary>
        public static List<string> CheckHeader(Func<string, string> text)
        {
            List<string> found = new List<string>();
            Func<string, string> ruleText = id => (text(id) ?? UWText.English(id) ?? string.Empty).Trim();

            foreach (string part in ruleText("grammar.rule.genders").Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (part != NoneValue && (part.Length != 1 || UWNameFormat.GenderLetters.IndexOf(char.ToLowerInvariant(part[0])) < 0))
                    found.Add("grammar.rule.genders: " + part + " is no gender letter (m f n c p)");
            }

            foreach (string ruleId in new[] { "grammar.rule.cases", "grammar.rule.case.subject", "grammar.rule.case.object", "grammar.rule.case.place", "grammar.rule.case.look" })
            {
                foreach (string key in ruleText(ruleId).Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (key != NoneValue && Array.IndexOf(UWNameFormat.CaseKeys, key) < 0)
                        found.Add(ruleId + ": " + key + " is no case key (" + string.Join(" ", UWNameFormat.CaseKeys) + ")");
                }
            }

            string capital = ruleText("grammar.rule.capital");

            if (capital != "yes" && capital != "no")
                found.Add("grammar.rule.capital: " + capital + " is neither yes nor no");

            string plural = ruleText("grammar.rule.plural");

            if (plural != UWText.AutoRule && (plural.Length < 2 || plural.IndexOf(' ') >= 0))
                found.Add("grammar.rule.plural: " + plural + " is no language code (or auto)");

            // A language with a font of its own (grammar.rule.font) draws the letters the
            // classic fonts lack from it: no letter is left out, no font is missing.
            bool ownFont = UWLanguageFont.Parse(ruleText(UWLanguageFont.FontRuleId), null).Count > 0;

            found.AddRange(UWLanguageFont.CheckHeader(text));

            string letters = ruleText("grammar.rule.letters");

            foreach (char letter in letters == NoneValue || ownFont ? string.Empty : letters)
            {
                if (letter > '~' && Array.IndexOf(UWFontGlyphBuilder.Characters, letter) < 0)
                    found.Add("grammar.rule.letters: the classic fonts cannot draw " + letter + " (U+" + ((int)letter).ToString("X4") + ") - left out");
            }

            // THE ALPHABET: letters only, the lower case letter for letter; letters the
            // classic fonts cannot draw are one note - such a language needs a font of its own.
            string alphabet = ruleText("grammar.rule.alphabet");
            string upper = ParseAlphabet(alphabet);

            foreach (char letter in alphabet == NoneValue || alphabet == AutoValue ? string.Empty : alphabet)
            {
                if (!char.IsWhiteSpace(letter) && !char.IsLetter(letter))
                    found.Add("grammar.rule.alphabet: " + letter + " is no letter - left out");
            }

            string lowerRule = ruleText("grammar.rule.alphabet.lower");
            int lower = 0;

            foreach (char letter in lowerRule == AutoValue ? string.Empty : lowerRule)
            {
                if (char.IsLetter(letter))
                    lower++;
            }

            if (lower > 0 && lower != upper.Length)
                found.Add("grammar.rule.alphabet.lower: " + lower + " letters for " + upper.Length + " - derived from the upper case instead");

            List<char> undrawn = new List<char>();

            foreach (char letter in upper + ParseAlphabetLower(lowerRule, upper))
            {
                if (letter > '~' && Array.IndexOf(UWFontGlyphBuilder.Characters, letter) < 0 && !undrawn.Contains(letter))
                    undrawn.Add(letter);
            }

            if (undrawn.Count > 0 && !ownFont)
                found.Add("grammar.rule.alphabet: the classic fonts cannot draw " + undrawn.Count + " of its letters (" + new string(undrawn.ToArray())
                    + ") - the language needs a font of its own");

            foreach (string problem in ParseTags(ruleText(TagsRuleId)).Problems)
                found.Add(TagsRuleId + ": " + problem);

            return found;
        }

        // ------------------------------------------------- The sound tags

        public const string TagsRuleId = "grammar.rule.tags";

        /// <summary>A language's sound tags: each tag with the beginnings that give it, in the rule's
        /// order, and what is wrong with the rule.</summary>
        public sealed class TagRule
        {
            public readonly List<KeyValuePair<string, string[]>> Tags = new List<KeyValuePair<string, string[]>>();

            public readonly List<string> Problems = new List<string>();

            public string[] Keys
            {
                get
                {
                    string[] keys = new string[Tags.Count];

                    for (int at = 0; at < Tags.Count; at++)
                        keys[at] = Tags[at].Key;

                    return keys;
                }
            }
        }

        /// <summary>grammar.rule.tags: "tag=beginning beginning ...; tag=..." ("none" or empty: no tags).
        /// A tag is letters a-z, no gender letter, case key or plural category (a select could not tell
        /// them apart); the beginnings are compared in lower case.</summary>
        public static TagRule ParseTags(string rule)
        {
            TagRule tagRule = new TagRule();
            string ruleText = (rule ?? string.Empty).Trim();

            if (ruleText.Length == 0 || ruleText == NoneValue)
                return tagRule;

            foreach (string part in ruleText.Split(';'))
            {
                string entry = part.Trim();

                if (entry.Length == 0)
                    continue;

                int equals = entry.IndexOf('=');

                if (equals < 1)
                {
                    tagRule.Problems.Add(entry + " is no tag=beginnings");

                    continue;
                }

                string key = entry.Substring(0, equals).Trim().ToLowerInvariant();
                bool letters = key.Length > 0;

                foreach (char letter in key)
                    letters &= letter >= 'a' && letter <= 'z';

                if (!letters)
                {
                    tagRule.Problems.Add("the tag " + key + " is not letters a-z only");

                    continue;
                }

                if ((key.Length == 1 && UWNameFormat.GenderLetters.IndexOf(key[0]) >= 0) || Array.IndexOf(UWNameFormat.CaseKeys, key) >= 0
                    || UWPluralRules.IsCategory(key))
                {
                    tagRule.Problems.Add("the tag " + key + " is a gender letter, case key or plural category - a select could not tell them apart");

                    continue;
                }

                bool twice = false;

                foreach (KeyValuePair<string, string[]> tag in tagRule.Tags)
                    twice |= tag.Key == key;

                if (twice)
                {
                    tagRule.Problems.Add("the tag " + key + " given twice");

                    continue;
                }

                // A tag without beginnings is one only a name's +tag gives ("x=").
                string[] beginnings = entry.Substring(equals + 1).ToLowerInvariant().Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);

                tagRule.Tags.Add(new KeyValuePair<string, string[]>(key, beginnings));
            }

            return tagRule;
        }

        private static string? s_tagsRaw;

        private static TagRule s_tags = new TagRule();

        /// <summary>The language's tag rule, read anew when its text changed (a switch of language).</summary>
        private static TagRule Tags
        {
            get
            {
                string raw = Rule(TagsRuleId);

                if (!string.Equals(raw, s_tagsRaw, StringComparison.Ordinal))
                {
                    s_tags = ParseTags(raw);
                    s_tagsRaw = raw;
                }

                return s_tags;
            }
        }

        /// <summary>
        /// The sound tags of a phrase (UWNamePhrase.Tags): every tag of the rule one of whose beginnings
        /// the phrase starts with, in lower case; then, when the phrase starts with the name's noun
        /// (noun - no word stands before it), the name's own: -tag takes one away, +tag adds one. A
        /// word before the noun ("{0} {1}") makes the phrase's start that word's, so only the rule
        /// counts. Null for none.
        /// </summary>
        public static string[]? TagsOf(string phrase, UWNameFormat? name, string? noun)
        {
            TagRule rule = Tags;
            bool own = name != null && noun != null && phrase.StartsWith(noun, StringComparison.Ordinal)
                && (name.TagsAdded.Count > 0 || name.TagsRemoved.Count > 0);

            if (rule.Tags.Count == 0 && !own)
                return null;

            string start = phrase.TrimStart().ToLowerInvariant();
            List<string> tags = new List<string>();

            foreach (KeyValuePair<string, string[]> tagEntry in rule.Tags)
            {
                foreach (string beginning in tagEntry.Value)
                {
                    if (start.StartsWith(beginning, StringComparison.Ordinal))
                    {
                        tags.Add(tagEntry.Key);

                        break;
                    }
                }
            }

            if (name != null && own)
            {
                foreach (string tag in name.TagsRemoved)
                    tags.Remove(tag);

                foreach (string tag in name.TagsAdded)
                {
                    if (!tags.Contains(tag))
                        tags.Add(tag);
                }
            }

            return tags.Count == 0 ? null : tags.ToArray();
        }

        /// <summary>The phrase as a frame takes it: gender, case, count and its sound tags.</summary>
        private static UWNamePhrase NamePhrase(UWNameFormat name, string phrase, string noun, string caseKey, int count)
        {
            return new UWNamePhrase(phrase, name.Gender, caseKey, count, TagsOf(phrase, name, noun));
        }

        // ------------------------------------------------- The name format

        private static UWNameFormat? Parse(string? raw)
        {
            return UWNameFormat.Parse(raw);
        }

        public override string? CheckName(string text)
        {
            UWNameFormat? name = Parse(text);

            if (name == null)
                return NamesHaveGender ? "no gender prefix (" + string.Join(":, ", Genders.ToCharArray()) + ": as in m:name&names) - the name reads by the English rules" : null;

            return name.Check(NamesHaveGender ? Genders : UWNameFormat.GenderLetters, Cases, PluralCode, Tags.Keys);
        }

        public override string? GenderOf(string? raw)
        {
            UWNameFormat? name = Parse(raw);

            return name == null ? base.GenderOf(raw) : name.Gender;
        }

        /// <summary>The noun in a case: the singular's form (a plural-only name its plural's).</summary>
        private static string NounIn(UWNameFormat name, string caseKey)
        {
            return name.IsPluralOnly ? name.PluralIn(caseKey) : name.SingularIn(caseKey);
        }

        /// <summary>The words joined to the noun phrase, the last word nearest (grammar.phrase.words),
        /// each word a fragment with {0} the name so far.</summary>
        private string WithWords(UWNameFormat name, string noun, List<string> words, string caseKey, int count)
        {
            string phrase = noun;

            for (int at = words.Count - 1; at >= 0; at--)
            {
                UWNamePhrase soFar = NamePhrase(name, phrase, noun, caseKey, count);
                string? word = Word(words[at], soFar);

                phrase = UWText.F("grammar.phrase.words", word, soFar);
            }

            return phrase;
        }

        /// <summary>A word (block 5's, grammar.word.*) as a fragment with {0} the name; as it stands
        /// when it does not read.</summary>
        private string? Word(string word, UWNamePhrase name)
        {
            if (word == null || word.IndexOf('{') < 0)
                return word;

            try
            {
                return UWMessageFormat.Format(word, new object[] { name }, PluralCode);
            }
            catch (FormatException)
            {
                return word;
            }
        }

        /// <summary>The phrase with the name's own article (i: the indefinite frame, d: the definite one,
        /// o: none); noun the noun the phrase was built on (its tags).</summary>
        private static string Article(UWNameFormat name, string phrase, string noun, string caseKey, int count)
        {
            UWNamePhrase namePhrase = NamePhrase(name, phrase, noun, caseKey, count);

            if (name.Article == UWNameFormat.Definite)
                return UWText.F("grammar.article.definite", namePhrase);

            if (name.Article == UWNameFormat.NoArticle)
                return phrase;

            return UWText.F("grammar.article.indefinite", namePhrase);
        }

        /// <summary>A count, the words and the plural of the count's category (grammar.phrase.count).</summary>
        private string Counted(UWNameFormat name, int count, List<string> words, string caseKey)
        {
            string noun = name.PluralFor(UWPluralRules.Category(PluralCode, count));
            string phrase = WithWords(name, noun, words, caseKey, count);

            return UWText.F("grammar.phrase.count", count, NamePhrase(name, phrase, noun, caseKey, count));
        }

        /// <summary>One thing with its words and its article, or a count.</summary>
        private string Phrase(UWNameFormat name, int count, List<string> words, string caseKey, bool article)
        {
            if (count > 1)
                return Counted(name, count, words, caseKey);

            string noun = NounIn(name, caseKey);
            string phrase = WithWords(name, noun, words, caseKey, 1);

            return article ? Article(name, phrase, noun, caseKey, 1) : phrase;
        }

        private static List<string> Words(params string?[] words)
        {
            List<string> wordList = new List<string>();

            foreach (string? word in words)
            {
                if (!string.IsNullOrEmpty(word))
                    wordList.Add(word);
            }

            return wordList;
        }

        // ------------------------------------------------- Names

        public override string Name(string raw, bool plural, bool article, UWGrammarCase grammarCase)
        {
            UWNameFormat? name = Parse(raw);

            if (name == null)
                return base.Name(raw, plural, article, grammarCase);

            string caseKey = CaseKey(grammarCase);

            string noun = NounIn(name, caseKey);

            if (!plural)
                return article ? Article(name, noun, noun, caseKey, 1) : noun;

            string pluralNoun = name.PluralIn(caseKey);

            // The indefinite plural has no article; the definite one has.
            return article && name.Article == UWNameFormat.Definite
                ? UWText.F("grammar.article.definite", NamePhrase(name, pluralNoun, pluralNoun, caseKey, -1))
                : pluralNoun;
        }

        public override string AddedPlural(string? raw)
        {
            UWNameFormat? name = Parse(raw);

            return name == null ? base.AddedPlural(raw) : name.Plural ?? name.Singular;
        }

        public override string PersonName(string raw)
        {
            UWNameFormat? name = Parse(raw);

            return name == null ? raw : name.Singular;
        }

        // ------------------------------------------------- The look

        public override string ItemPhrase(string raw, int count, string? condition, bool cursed, bool magical)
        {
            UWNameFormat? name = Parse(raw);

            if (name == null)
                return base.ItemPhrase(raw, count, condition, cursed, magical);

            // The original's order of the words: condition, cursed, magical (magical nearest the noun).
            return Phrase(name, count, Words(condition, cursed ? CursedWord : null, magical ? MagicalWord : null), LookCase, true);
        }

        public override string ScenePhrase(string raw, string? condition)
        {
            UWNameFormat? name = Parse(raw);

            return name == null ? base.ScenePhrase(raw, condition) : Phrase(name, 1, Words(condition), LookCase, true);
        }

        public override string ChunkPhrase(string text)
        {
            UWNameFormat? name = Parse(text);

            return name == null ? base.ChunkPhrase(text) : Phrase(name, 1, Words(), LookCase, true);
        }

        public override string LiteralPhrase(string text)
        {
            UWNameFormat? name = Parse(text);

            return name == null ? base.LiteralPhrase(text) : Phrase(name, 1, Words(), LookCase, true);
        }

        /// <summary>As German: a kind or name left English reads by the English rules; a block 7 name with
        /// the prefix replaces the kind, one without follows it (grammar.look.named, whose {0} is the
        /// kind's phrase with the kind's gender - "nommée"); the attitude word shows
        /// only with a kind.</summary>
        public override string? CreatureLook(string? attitude, string? kind, string? name)
        {
            if (kind == null && name == null)
                return null;

            UWNameFormat? kindFormat = kind != null ? Parse(kind) : null;
            UWNameFormat? nameFormat = name != null ? Parse(name) : null;

            if ((kind != null && kindFormat == null) || (name != null && nameFormat == null && char.IsLower(name[0])))
                return base.CreatureLook(attitude, kind, name);

            List<string> words = Words(kind != null ? attitude : null);
            string phrase;

            if (nameFormat != null)
                phrase = Phrase(nameFormat, 1, words, LookCase, true);
            else if (name != null)
                phrase = kindFormat != null
                    ? UWText.F("grammar.look.named", new UWNamePhrase(Phrase(kindFormat, 1, words, LookCase, true), kindFormat.Gender, LookCase), name.Replace('_', ' '))
                    : name.Replace('_', ' ');
            else if (kindFormat != null)
                phrase = Phrase(kindFormat, 1, words, LookCase, true);
            else
                return base.CreatureLook(attitude, kind, name);

            return LookSentence(phrase);
        }

        public override string IdentifyName(string? raw, int count, bool magical, bool cursed, bool article)
        {
            UWNameFormat? name = Parse(raw);

            if (name == null)
                return base.IdentifyName(raw, count, magical, cursed, article);

            return Phrase(name, count, Words(magical ? MagicalWord : cursed ? CursedWord : null), SubjectCase, article);
        }

        // ------------------------------------------------- The message lines

        public override string TheName(string raw, UWGrammarCase grammarCase)
        {
            UWNameFormat? name = Parse(raw);

            if (name == null)
                return base.TheName(raw, grammarCase);

            string caseKey = CaseKey(grammarCase);
            string noun = NounIn(name, caseKey);

            return UWText.F("grammar.article.definite", NamePhrase(name, noun, noun, caseKey, name.IsPluralOnly ? -1 : 1));
        }

        public override string YourName(string raw, UWGrammarCase grammarCase)
        {
            UWNameFormat? name = Parse(raw);

            if (name == null)
                return base.YourName(raw, grammarCase);

            string caseKey = CaseKey(grammarCase);
            string noun = NounIn(name, caseKey);

            return UWText.F("grammar.article.your", NamePhrase(name, noun, noun, caseKey, name.IsPluralOnly ? -1 : 1));
        }

        public override bool TakesPluralVerb(string? raw)
        {
            UWNameFormat? name = Parse(raw);

            return name == null ? base.TakesPluralVerb(raw) : name.IsPluralOnly;
        }

        /// <summary>Two or more blanks in a row become one (the level-up's number, as in German); a
        /// capital first letter where the header says so.</summary>
        public override string Sentence(string text)
        {
            string sentence = text;

            while (sentence.IndexOf("  ", StringComparison.Ordinal) >= 0)
                sentence = sentence.Replace("  ", " ");

            return Rule("grammar.rule.capital") == "yes" ? UWText.Capitalised(sentence) : sentence;
        }

        public override string ItemLabel(string? raw, int count, bool cursed)
        {
            UWNameFormat? name = Parse(raw);

            if (name == null)
                return base.ItemLabel(raw, count, cursed);

            return UWText.Capitalised(Phrase(name, count, Words(cursed ? CursedWord : null), SubjectCase, false));
        }

        public override string LiteralLabel(string text)
        {
            UWNameFormat? name = Parse(text);

            return name == null ? base.LiteralLabel(text) : UWText.Capitalised(Phrase(name, 1, Words(), SubjectCase, true));
        }

        public override string ChunkLabel(string text)
        {
            UWNameFormat? name = Parse(text);

            return name == null ? base.ChunkLabel(text) : Phrase(name, 1, Words(), SubjectCase, false);
        }
    }
}
