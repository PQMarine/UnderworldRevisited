#nullable enable

using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE ENGLISH GRAMMAR: the sentence building of the look, of identify_inv and of the creature's look. The names follow
    /// the original's block 4 format: "&amp;" between singular and plural, "_" after the article
    /// (UWObjectDescriptionFormatter); the article is chosen anew for the word that follows it. Every English sentence
    /// is pinned byte for byte by the self-check's look catalog (Pins/look-strings.txt).
    ///
    /// The frames and the words of UW.EXE come through UWText (UWTextEnglish.Grammar): a language
    /// without a grammar of its own (every code but German) keeps these rules with its own frames.
    /// UWGrammarGerman builds on this class: a name without the German format falls back to these
    /// rules, so an entry a pack leaves English reads as English.
    /// </summary>
    public class UWGrammarEnglish : IUWGrammar
    {
        public virtual string Code => "en";

        public virtual string TypeableLetters => string.Empty;

        // ------------------------------------------------- The alphabet

        /// <summary>The letter grid's letters as they always were, and the default of every language.</summary>
        public const string LatinAlphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";

        /// <summary>The value of the lower-case list that derives it from the upper case.</summary>
        public const string AutoValue = "auto";

        /// <summary>The header's alphabet (grammar.rule.alphabet) - read for EVERY language, English and
        /// German too, whose files may name one; the English text table's value is LatinAlphabet.</summary>
        public string Alphabet => ParseAlphabet(UWText.T("grammar.rule.alphabet"));

        public string AlphabetLower => ParseAlphabetLower(UWText.T("grammar.rule.alphabet.lower"), Alphabet);

        /// <summary>An alphabet as the header writes it: its letters in order, blanks between them
        /// allowed, each letter once, anything that is no letter left out; LatinAlphabet for an empty
        /// list, "none" or "auto".</summary>
        public static string ParseAlphabet(string rule)
        {
            StringBuilder letters = new StringBuilder();
            string trimmedRule = (rule ?? string.Empty).Trim();

            if (trimmedRule != "none" && trimmedRule != AutoValue)
            {
                foreach (char letter in trimmedRule)
                {
                    if (char.IsLetter(letter) && letters.ToString().IndexOf(letter) < 0)
                        letters.Append(letter);
                }
            }

            return letters.Length == 0 ? LatinAlphabet : letters.ToString();
        }

        /// <summary>The lower-case alphabet: the header's list when it has a letter for each of the
        /// upper case's, else each upper-case letter's char.ToLowerInvariant.</summary>
        public static string ParseAlphabetLower(string rule, string upper)
        {
            StringBuilder letters = new StringBuilder();

            foreach (char letter in (rule ?? string.Empty).Trim() == AutoValue ? string.Empty : rule ?? string.Empty)
            {
                if (char.IsLetter(letter))
                    letters.Append(letter);
            }

            return letters.Length == upper.Length ? letters.ToString() : upper.ToLowerInvariant();
        }

        public virtual bool NamesHaveGender => false;

        public virtual string? CheckName(string text)
        {
            return null;
        }

        // ------------------------------------------------- The words of UW.EXE

        /// <summary>"magical", the word Lore's middle result puts before an enchanted name.</summary>
        protected static string MagicalWord => UWText.T("grammar.word.magical");

        /// <summary>"cursed", the word a curse puts before the name at the full detail.</summary>
        protected static string CursedWord => UWText.T("grammar.word.cursed");

        // ------------------------------------------------- Names

        /// <summary>The name's resolution: FormatItemName with the article,
        /// FormatBareItemName without.</summary>
        public virtual string Name(string raw, bool plural, bool article, UWGrammarCase grammarCase)
        {
            return article
                ? UWObjectDescriptionFormatter.FormatItemName(raw, plural)
                : UWObjectDescriptionFormatter.FormatBareItemName(raw, plural);
        }

        /// <summary>The bare singular with an "s" (GetSimpleObjectNameUW plus "s" in the reference).</summary>
        public virtual string AddedPlural(string? raw)
        {
            return (raw == null ? string.Empty : UWObjectDescriptionFormatter.FormatBareItemName(raw, false)) + "s";
        }

        public virtual string PersonName(string raw)
        {
            return raw;
        }

        // ------------------------------------------------- The look

        /// <summary>
        /// LookAt's name. In the original the words
        /// before the name come in this order: condition, cursed, magical. They are inserted BEFORE the
        /// article is resolved so that the "a" can become "an". For a stack the number replaces the
        /// article - "a loaf of bread" becomes "11 loaves of bread" - and the words go between the count
        /// and the plural in the same order: LookAt (UnderworldExhumed obj/LOOK.C) writes the count, the
        /// quality word, the modifiers, then the plural ("5 day old ears of corn"). Without a plural form the article goes
        /// ("2 a dagger" would come out) and the name takes an "s", as fix_name_string does ("10 arrows").
        /// </summary>
        public virtual string ItemPhrase(string raw, int count, string? condition, bool cursed, bool magical)
        {
            string rawWithCondition = raw;

            if (magical)
                rawWithCondition = UWItemDescriptions.InsertCondition(rawWithCondition, MagicalWord);

            if (cursed)
                rawWithCondition = UWItemDescriptions.InsertCondition(rawWithCondition, CursedWord);

            if (!string.IsNullOrEmpty(condition))
                rawWithCondition = UWItemDescriptions.InsertCondition(rawWithCondition, condition);

            string name = UWObjectDescriptionFormatter.FormatItemName(rawWithCondition, count > 1);

            if (count <= 1)
                return name;

            string plural = raw.Contains("&")
                ? UWObjectDescriptionFormatter.FormatItemName(raw, true)
                : UWObjectDescriptionFormatter.FormatBareItemName(raw, true);

            StringBuilder words = new StringBuilder();

            if (!string.IsNullOrEmpty(condition))
                words.Append(condition).Append(' ');

            if (cursed)
                words.Append(CursedWord).Append(' ');

            if (magical)
                words.Append(MagicalWord).Append(' ');

            return count + " " + words + plural;
        }

        /// <summary>The door's condition word goes after the article ("a_door" becomes "a_sturdy door").</summary>
        public virtual string ScenePhrase(string raw, string? condition)
        {
            string rawWithCondition = string.IsNullOrEmpty(condition) ? raw : UWItemDescriptions.InsertCondition(raw, condition);

            return UWObjectDescriptionFormatter.FormatItemName(rawWithCondition, false);
        }

        /// <summary>The texture names of block 10 carry their article ("a stone wall").</summary>
        public virtual string ChunkPhrase(string text)
        {
            return UWObjectDescriptionFormatter.FormatItemName(text, false);
        }

        public virtual string LiteralPhrase(string text)
        {
            return text;
        }

        public virtual string LookSentence(string phrase)
        {
            return UWText.F("grammar.look.you_see", phrase);
        }

        /// <summary>
        /// do_of (LOOK.C) at the full detail: " of &lt;enchantment&gt;" and the charges. The original
        /// ends with "with N full charges" - without "remaining", and for a single charge in the
        /// singular: "with 1 full charge".
        /// </summary>
        public virtual string EnchantmentPart(string? name, int charges)
        {
            string suffix = !string.IsNullOrEmpty(name) ? UWText.F("grammar.look.of", name) : string.Empty;

            if (charges >= 0)
                suffix += charges == 0
                    ? UWText.T("grammar.look.charges.none")
                    : charges == 1
                        ? UWText.T("grammar.look.charges.one")
                        : UWText.F("grammar.look.charges.many", charges);

            return suffix;
        }

        /// <summary>" belonging to" and the owner as block 1 has him, with his leading blank.</summary>
        public virtual string OwnerPart(string owner)
        {
            return UWText.F("grammar.look.owner", owner);
        }

        /// <summary>
        /// CritterLook (UnderworldExhumed obj/LOOK.C): the attitude word with its own "a" or "an" (only with a kind), the kind
        /// without its article after the attitude word, with it otherwise, and the name. A NAME IN LOWER CASE
        /// REPLACES THE KIND ("You see a hostile head bandit."); one in upper case follows it with
        /// "named"; without a kind the name stands alone with its article.
        /// </summary>
        public virtual string? CreatureLook(string? attitude, string? kind, string? name)
        {
            if (kind == null && name == null)
                return null;

            bool upperName = name != null && name[0] >= 'A' && name[0] <= 'Z';
            string text = string.Empty;

            if (kind != null && attitude != null)
                text += (UWObjectDescriptionFormatter.StartsWithVowel(attitude) ? "an " : "a ") + attitude + " ";

            if (kind != null && (name == null || upperName))
                text += FixName(kind, attitude == null);

            if (name != null)
            {
                if (kind != null && upperName)
                    text = UWText.F("grammar.look.named", text, FixName(name, false));
                else
                    text += FixName(name, kind == null);
            }

            return LookSentence(text);
        }

        /// <summary>fix_name_string (ui/GAMESTRN.C) for the singular: the plural after "&amp;" is
        /// cut, and the "_" after the article becomes a space (article) or takes the article
        /// with it.</summary>
        protected static string FixName(string raw, bool article)
        {
            string name = raw;
            int plural = name.IndexOf('&');

            if (plural >= 0)
                name = name.Substring(0, plural);

            int separator = name.IndexOf('_');

            if (separator < 0)
                return name;

            return article
                ? name.Substring(0, separator) + " " + name.Substring(separator + 1)
                : name.Substring(separator + 1);
        }

        /// <summary>
        /// conv_inv_name (CONVERSE.C): a pile of more than one starts with its count and takes the plural; otherwise
        /// the article only when the script asks for it. do_mods' "magical " decides the article: its
        /// 'm' takes "a ". A cursed thing is "cursed" before the article the name brings, as the
        /// original builds it ("cursed a crown"). get_name with fix_name_string: the plural after the
        /// "&amp;", or the singular with an "s".
        /// </summary>
        public virtual string IdentifyName(string? raw, int count, bool magical, bool cursed, bool article)
        {
            bool needsArticle = article;
            string name = string.Empty;

            if (magical && needsArticle && count == 1)
            {
                name = "a ";
                needsArticle = false;
            }
            else if (count > 1)
            {
                name = count + " ";
                needsArticle = false;
            }

            if (magical)
                name += MagicalWord + " ";
            else if (cursed)
                name += CursedWord + " ";

            if (!string.IsNullOrEmpty(raw))
                name += count > 1 && raw.IndexOf('&') < 0
                    ? AddedPlural(raw)
                    : Name(raw, count > 1, needsArticle, UWGrammarCase.Nominative);

            return name;
        }

        // ------------------------------------------------- The message lines
        //
        // The sentences UW.EXE assembles around a name ("The ", the bare name, " is locked."): their frames are UWText ids
        // (UWTextEnglish.Messages) and the name comes from here, the bare singular (UWGameTexts.ObjectName).

        public virtual string TheName(string raw, UWGrammarCase grammarCase)
        {
            return Name(raw, false, false, grammarCase);
        }

        public virtual string YourName(string raw, UWGrammarCase grammarCase)
        {
            return Name(raw, false, false, grammarCase);
        }

        /// <summary>Whether the bare name ending in "s" takes "were" (the equipment wear messages).</summary>
        public virtual bool TakesPluralVerb(string? raw)
        {
            return raw != null && Name(raw, false, false, UWGrammarCase.Nominative).EndsWith("s");
        }

        public virtual string Sentence(string text)
        {
            return text;
        }

        /// <summary>The bags' tooltip: the bare name, plural for a
        /// pile, with a capital; a cursed thing "Cursed" and the name with its first letter small
        /// (the frame hud.item.cursed); the count before it all.</summary>
        public virtual string ItemLabel(string? raw, int count, bool cursed)
        {
            string name = raw == null ? string.Empty : UWText.Capitalised(Name(raw, count > 1, false, UWGrammarCase.Nominative));

            if (cursed && name.Length > 0)
                name = UWText.F("hud.item.cursed", char.ToLowerInvariant(name[0]) + name.Substring(1));

            if (count > 1)
                name = count + " " + name;

            return name;
        }

        public virtual string LiteralLabel(string text)
        {
            return UWText.Capitalised(text);
        }

        /// <summary>The articles block 10 starts its names with ("a trapdoor", "an ankh"; "outer space" has none).</summary>
        private static readonly string[] s_chunkArticles = { "a ", "an ", "some " };

        public virtual string ChunkLabel(string text)
        {
            string name = UWObjectDescriptionFormatter.FormatItemName(text, false);

            foreach (string article in s_chunkArticles)
            {
                if (name.Length > article.Length && name.StartsWith(article, System.StringComparison.OrdinalIgnoreCase))
                {
                    name = name.Substring(article.Length);
                    break;
                }
            }

            return name;
        }

        // ------------------------------------------------- What a frame's select chooses by

        /// <summary>English names have no gender: a select takes its "other".</summary>
        public virtual string? GenderOf(string? raw)
        {
            return null;
        }

        public virtual string CaseKey(UWGrammarCase grammarCase)
        {
            return UWNameFormat.CaseKeyOf(grammarCase);
        }
    }
}
