#nullable enable

namespace UWDataImport.UWData
{
    public static partial class UWTextEnglish
    {
        /// <summary>
        /// The grammar's sentence frames and the words the original keeps in UW.EXE (IUWGrammar): the look sentence, the
        /// owner's and the enchantment's parts, the charges, "named", "magical" and "cursed", the bones' adventurer. The
        /// English is the game's own wording, blanks included; a language gives its own in
        /// Languages/&lt;code&gt;.tsv (the German grammar inflects the two words: write them uninflected, "magisch",
        /// "verflucht").
        /// </summary>
        private static void Grammar()
        {
            Add("grammar.look.you_see", "You see {0}.");
            Add("grammar.look.named", "{0} named {1}");
            Add("grammar.look.owner", " belonging to{0}");
            Add("grammar.look.of", " of {0}");
            Add("grammar.look.charges.none", " with no full charges");
            Add("grammar.look.charges.one", " with 1 full charge");
            Add("grammar.look.charges.many", " with {0} full charges");

            Add("grammar.word.magical", "magical");
            Add("grammar.word.cursed", "cursed");

            Add("grammar.bones.adventurer", "an adventurer");

            // THE PLURAL RULE: the language code whose CLDR cardinal rule the
            // frames' {n,plural,...} and a name's per-category plurals take (UWPluralRules); empty: the
            // language's own code (auto).
            Add("grammar.rule.plural", "auto");

            // THE HEADER OF A LANGUAGE WITHOUT A GRAMMAR CLASS OF ITS OWN
            // (UWGrammarGeneric, which describes each): every code but English and German. The English
            // values are the defaults - no genders, no articles, the words before the noun. English and
            // German do not read them.
            Add("grammar.rule.genders", "none");
            Add("grammar.rule.cases", "nom acc dat");
            Add("grammar.rule.case.subject", "nom");
            Add("grammar.rule.case.object", "acc");
            Add("grammar.rule.case.place", "dat");
            Add("grammar.rule.case.look", "acc");
            Add("grammar.rule.capital", "no");
            Add("grammar.rule.letters", "none");

            // THE ALPHABET (IUWGrammar.Alphabet): the gamepad letter grid's letter keys in order, upper case, and their lower
            // case ("auto": char.ToLowerInvariant) - read for every language, English and German too; the typed fields take its
            // letters.
            Add("grammar.rule.alphabet", UWGrammarEnglish.LatinAlphabet);
            Add("grammar.rule.alphabet.lower", UWGrammarEnglish.AutoValue);

            // THE LANGUAGE'S FONT AND INPUT METHOD (UWLanguageFont): the fonts that draw what the port's own fonts lack (a file
            // in Languages, os:<family> for an installed one, a list in order; none) and whether the text entries use the
            // system's input method (yes/no) - read for every language.
            Add("grammar.rule.font", UWGrammarGeneric.NoneValue);
            Add("grammar.rule.ime", "no");

            // THE CLASSIC TEXTS' FONT (UWLanguageFont.ClassicFontRuleId): modern switches the classic texts to the modern font
            // when the language is chosen (Chinese, Japanese, Korean).
            Add("grammar.rule.classic.font", "original");

            // yes: the classic texts' Chinese, Japanese and Korean characters bold in the modern font.
            Add("grammar.rule.classic.bold", "no");

            // ALL CAPS (GitHub issue 44; UWText.AllCaps): pairs of a character and what it becomes when
            // a whole text is set in capitals, after the upper case - Greek drops the tonos ("ΆΑ ΈΕ ... ΐΪ ΰΫ"); none.
            // Read for every language.
            Add(UWText.AllCapsRuleId, UWGrammarGeneric.NoneValue);

            // THE SOUND TAGS (UWGrammarGeneric.TagsOf): "tag=beginnings; ..." - none.
            Add(UWGrammarGeneric.TagsRuleId, UWGrammarGeneric.NoneValue);

            // {0} the noun phrase (its gender, case and count for select and plural).
            Add("grammar.article.indefinite", "{0}");
            Add("grammar.article.definite", "{0}");
            Add("grammar.article.your", "{0}");

            // {0} a word (a condition, attitude, "magical", "cursed"), {1} the noun phrase.
            Add("grammar.phrase.words", "{0} {1}");

            // {0} the count, {1} the noun phrase in the count's plural.
            Add("grammar.phrase.count", "{0} {1}");
        }
    }
}
