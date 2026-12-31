#nullable enable

using System.Collections.Generic;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE GERMAN GRAMMAR: articles by gender and case, the words
    /// before a name inflected as adjectives, counts with the plural - from a name format the German
    /// game-text pack writes into block 4 (and wherever else a name is built from: the talismans of
    /// block 1, the names of block 7, the walls and floors of block 10).
    ///
    /// THE NAME FORMAT:   &lt;gender&gt;[&lt;article&gt;]:&lt;singular&gt;[|&lt;oblique&gt;][&amp;&lt;plural&gt;]
    ///   gender   m (der), f (die), n (das), p (a plural only, die: "p:Stiefel")
    ///   article  none: the indefinite one ("einen Dolch"); d the definite one ("md:Ring der Demut":
    ///            "den Ring der Demut"); o none at all ("fo:Säure": "Säure")
    ///   oblique  the singular in the accusative and dative where it differs, a weak masculine
    ///            ("m:Drache|Drachen&amp;Drachen": "einen Drachen", "ein Drache")
    ///   plural   after "&amp;" ("m:Dolch&amp;Dolche"); without one the singular stands for it
    ///   (read by UWNameFormat, which adds named forms German may use: a case
    ///   "|dat=..." before the oblique form, a plural in a case "&amp;dat=..."; the gender c is not German)
    /// Examples: "m:Dolch&amp;Dolche", "f:Fackel&amp;Fackeln", "n:Seil&amp;Seile". The prefix's letters may be
    /// capitals; a "_" in the text reads as a blank. A NAME WITHOUT THE PREFIX is read by the English
    /// rules ("a_torch&amp;torches"), so an entry the pack leaves English reads as English inside the German
    /// frame; `uwdump validate-tsv` warns about a block 4 name without one.
    ///
    /// THE WORDS BEFORE A NAME - the condition word of block 5, "verflucht", "magisch" (the frames'
    /// grammar.word.*), the creature's attitude word - are written uninflected ("etwas abgenutzt"); the
    /// phrase's last word takes the ending of the case, gender and article: "einen etwas abgenutzten
    /// Dolch", "eine stark beschädigte Fackel", "3 abgenutzte Dolche" (a count is no article: the strong
    /// ending). A word ending in e takes the ending without its own e ("müde": "einen müden").
    ///
    /// THE CASES: the look sentence names its thing in the accusative ("Du siehst einen Dolch." - the
    /// frame grammar.look.you_see in de.tsv), identify_inv's name for a conversation in the nominative,
    /// the bones' "that of" in the dative ("von einem Goblin"). A creature's block 7 name WITH the
    /// prefix replaces its kind (the English rule for a name in lower case: "einen feindseligen
    /// Banditenhauptmann"); a name without it follows the kind ("einen gelassenen Ausgestoßenen namens
    /// Bragit", the frame grammar.look.named). The owner is block 1's text after the frame
    /// grammar.look.owner as it stands (", Eigentum eines grünen Goblins": the genitive is the
    /// translator's).
    ///
    /// THE MESSAGE LINES (the frames msg.* in de.tsv): a known thing
    /// with the definite article in the frame's case ("Die Truhe ist verschlossen.", "Du liest die
    /// Schriftrolle...", "... an dem Dolch"), the player's own with "dein" ("Dein Dolch wurde
    /// beschädigt."; a plural-only name takes the plural frame, "Deine Stiefel wurden ..."), every line
    /// starting with a capital so a frame may begin with its name; the bags' label in the nominative
    /// without article ("Verfluchter Dolch", "3 Dolche").
    /// </summary>
    public sealed class UWGrammarGerman : UWGrammarEnglish
    {
        public const string LanguageCode = "de";

        public override string Code => LanguageCode;

        /// <summary>a-, o-, u-umlaut, their capitals and the sharp s: the letters the classic fonts
        /// draw beyond ASCII (UWFontGlyphBuilder.Characters).</summary>
        public override string TypeableLetters => "äöüÄÖÜß";

        public override bool NamesHaveGender => true;

        /// <summary>The case the look sentence names its thing in.</summary>
        private const UWGrammarCase LookCase = UWGrammarCase.Accusative;

        // ------------------------------------------------- The name format

        private const int Masculine = 0;

        private const int Feminine = 1;

        private const int Neuter = 2;

        private const int PluralOnly = 3;

        private const char Indefinite = 'i';

        private const char Definite = 'd';

        private const char NoArticle = 'o';

        /// <summary>The gender letters German knows, in the order of the tables' columns.</summary>
        private const string GermanGenders = "mfnp";

        /// <summary>The case keys the German grammar asks a name for (UWNameFormat.CaseKeyOf).</summary>
        private static readonly string[] s_caseKeys = { "nom", "acc", "dat" };

        /// <summary>A name in the format, parsed (UWNameFormat; the German
        /// reads only its genders m f n p).</summary>
        private sealed class Noun
        {
            public int Gender;

            public char Article;

            public readonly string Singular;

            /// <summary>The whole name as the shared format read it: the named case and plural forms.</summary>
            public readonly UWNameFormat Format;

            public Noun(UWNameFormat format)
            {
                Format = format;
                Singular = format.Singular;
            }

            /// <summary>The singular in a case: a form named for it ("|dat=..."), else outside the
            /// nominative the oblique one ("m:Drache|Drachen"), else the singular.</summary>
            public string In(UWGrammarCase grammarCase)
            {
                return Format.SingularIn(UWNameFormat.CaseKeyOf(grammarCase));
            }

            /// <summary>The plural without a count, in a case where one is named ("&amp;dat=...").</summary>
            public string PluralIn(UWGrammarCase grammarCase)
            {
                return Format.PluralIn(UWNameFormat.CaseKeyOf(grammarCase));
            }
        }

        /// <summary>The name in the format, or null for a text without the prefix.</summary>
        private static Noun? Parse(string? raw)
        {
            UWNameFormat? format = UWNameFormat.Parse(raw, GermanGenders);

            if (format == null)
                return null;

            return new Noun(format)
            {
                Gender = GermanGenders.IndexOf(format.Gender[0]),
                Article = format.Article
            };
        }

        public override string? CheckName(string text)
        {
            Noun? noun = Parse(text);

            if (noun == null)
                return "no gender prefix (m:, f:, n: or p:, as in m:Dolch&Dolche) - the name reads by the English rules";

            if (noun.Singular.Length == 0)
                return "no name after the prefix";

            if (text.IndexOf('&') >= 0 && noun.Format.Plural == null && noun.Format.PluralForms.Count == 0)
                return "an empty plural after &";

            return noun.Format.Check(GermanGenders, s_caseKeys, LanguageCode);
        }

        /// <summary>The gender letter of a name in the format (m f n p), null for one without.</summary>
        public override string? GenderOf(string? raw)
        {
            Noun? noun = Parse(raw);

            return noun == null ? base.GenderOf(raw) : noun.Format.Gender;
        }

        // ------------------------------------------------- Articles and endings, [case][gender]

        private static readonly string[][] s_indefinite =
        {
            new[] { "ein", "eine", "ein", "" },
            new[] { "einen", "eine", "ein", "" },
            new[] { "einem", "einer", "einem", "" }
        };

        private static readonly string[][] s_definite =
        {
            new[] { "der", "die", "das", "die" },
            new[] { "den", "die", "das", "die" },
            new[] { "dem", "der", "dem", "den" }
        };

        /// <summary>After the indefinite article (the plural has none and takes the strong ending).</summary>
        private static readonly string[][] s_mixed =
        {
            new[] { "er", "e", "es", "e" },
            new[] { "en", "e", "es", "e" },
            new[] { "en", "en", "en", "en" }
        };

        /// <summary>After the definite article.</summary>
        private static readonly string[][] s_weak =
        {
            new[] { "e", "e", "e", "en" },
            new[] { "en", "e", "e", "en" },
            new[] { "en", "en", "en", "en" }
        };

        /// <summary>Without an article, and after a count.</summary>
        private static readonly string[][] s_strong =
        {
            new[] { "er", "e", "es", "e" },
            new[] { "en", "e", "es", "e" },
            new[] { "em", "er", "em", "en" }
        };

        /// <summary>An uninflected word or phrase with the ending on its last word: "etwas abgenutzt" and
        /// "en" give "etwas abgenutzten", "müde" and "en" give "müden". A phrase that does not end in a
        /// letter stays as it is.</summary>
        public static string Inflect(string words, string ending)
        {
            if (string.IsNullOrEmpty(words) || string.IsNullOrEmpty(ending))
                return words;

            char last = words[words.Length - 1];

            if (!char.IsLetter(last))
                return words;

            return last == 'e' && ending[0] == 'e' ? words + ending.Substring(1) : words + ending;
        }

        /// <summary>The words inflected alike, each with the ending, joined by blanks.</summary>
        private static string Adjectives(List<string> words, string ending)
        {
            StringBuilder text = new StringBuilder();

            foreach (string word in words)
            {
                if (string.IsNullOrEmpty(word))
                    continue;

                if (text.Length > 0)
                    text.Append(' ');

                text.Append(Inflect(word.Trim(), ending));
            }

            return text.ToString();
        }

        private static string Join(params string?[] parts)
        {
            StringBuilder text = new StringBuilder();

            foreach (string? part in parts)
            {
                if (string.IsNullOrEmpty(part))
                    continue;

                if (text.Length > 0)
                    text.Append(' ');

                text.Append(part);
            }

            return text.ToString();
        }

        /// <summary>The noun as a phrase in a case: the article (when wanted and the name has one), the
        /// words inflected for it, the singular or its oblique form.</summary>
        private static string NounPhrase(Noun noun, List<string>? words, UWGrammarCase grammarCase, bool article)
        {
            int caseIndex = (int)grammarCase;
            int gender = noun.Gender;
            string articleWord = string.Empty;
            string[][] endings = s_strong;

            if (article && noun.Article == Definite)
            {
                articleWord = s_definite[caseIndex][gender];
                endings = s_weak;
            }
            else if (article && noun.Article == Indefinite && gender != PluralOnly)
            {
                articleWord = s_indefinite[caseIndex][gender];
                endings = s_mixed;
            }

            string nounForm = gender == PluralOnly ? noun.PluralIn(grammarCase) : noun.In(grammarCase);

            return Join(articleWord, words != null ? Adjectives(words, endings[caseIndex][gender]) : null, nounForm);
        }

        /// <summary>A count and the plural, the words with the strong plural ending: "3 abgenutzte Dolche"
        /// (the plural of the count's category, UWNameFormat.PluralFor - in German every count above
        /// one is "other", the plain plural).</summary>
        private static string CountPhrase(Noun noun, int count, List<string> words, UWGrammarCase grammarCase)
        {
            return Join(count.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Adjectives(words, s_strong[(int)grammarCase][PluralOnly]), noun.Format.PluralFor(UWPluralRules.Category(LanguageCode, count)));
        }

        private static List<string> Words(params string?[] words)
        {
            List<string> keptWords = new List<string>();

            foreach (string? word in words)
            {
                if (!string.IsNullOrEmpty(word))
                    keptWords.Add(word);
            }

            return keptWords;
        }

        // ------------------------------------------------- Names

        public override string Name(string raw, bool plural, bool article, UWGrammarCase grammarCase)
        {
            Noun? noun = Parse(raw);

            if (noun == null)
                return base.Name(raw, plural, article, grammarCase);

            if (plural)
            {
                string pluralForm = noun.PluralIn(grammarCase);

                // The indefinite plural has no article; the definite one has.
                return article && noun.Article == Definite ? Join(s_definite[(int)grammarCase][PluralOnly], pluralForm) : pluralForm;
            }

            return NounPhrase(noun, null, grammarCase, article);
        }

        public override string AddedPlural(string? raw)
        {
            Noun? noun = Parse(raw);

            return noun == null ? base.AddedPlural(raw) : noun.Format.Plural ?? noun.Singular;
        }

        public override string PersonName(string raw)
        {
            Noun? noun = Parse(raw);

            return noun == null ? raw : noun.Singular;
        }

        // ------------------------------------------------- The look

        public override string ItemPhrase(string raw, int count, string? condition, bool cursed, bool magical)
        {
            Noun? noun = Parse(raw);

            if (noun == null)
                return base.ItemPhrase(raw, count, condition, cursed, magical);

            // The original's order of the words: condition, cursed, magical.
            List<string> words = Words(condition, cursed ? CursedWord : null, magical ? MagicalWord : null);

            return count > 1 ? CountPhrase(noun, count, words, LookCase) : NounPhrase(noun, words, LookCase, true);
        }

        public override string ScenePhrase(string raw, string? condition)
        {
            Noun? noun = Parse(raw);

            return noun == null ? base.ScenePhrase(raw, condition) : NounPhrase(noun, Words(condition), LookCase, true);
        }

        public override string ChunkPhrase(string text)
        {
            Noun? noun = Parse(text);

            return noun == null ? base.ChunkPhrase(text) : NounPhrase(noun, null, LookCase, true);
        }

        public override string LiteralPhrase(string text)
        {
            Noun? noun = Parse(text);

            return noun == null ? base.LiteralPhrase(text) : NounPhrase(noun, null, LookCase, true);
        }

        /// <summary>The creature: a kind or name left English reads by the English rules; a block 7 name
        /// with the prefix replaces the kind, one without follows it with "namens".</summary>
        public override string? CreatureLook(string? attitude, string? kind, string? name)
        {
            if (kind == null && name == null)
                return null;

            Noun? kindNoun = kind != null ? Parse(kind) : null;
            Noun? nameNoun = name != null ? Parse(name) : null;

            if ((kind != null && kindNoun == null) || (name != null && nameNoun == null && char.IsLower(name[0])))
                return base.CreatureLook(attitude, kind, name);

            // The attitude word shows only with a kind (CritterLook).
            List<string> words = Words(kind != null ? attitude : null);
            string phrase;

            if (nameNoun != null)
                phrase = NounPhrase(nameNoun, words, LookCase, true);
            else if (name != null)
                phrase = kindNoun != null
                    ? UWText.F("grammar.look.named", NounPhrase(kindNoun, words, LookCase, true), name.Replace('_', ' '))
                    : name.Replace('_', ' ');
            else if (kindNoun != null)
                phrase = NounPhrase(kindNoun, words, LookCase, true);
            else
                return base.CreatureLook(attitude, kind, name);

            return LookSentence(phrase);
        }

        // ------------------------------------------------- The message lines

        /// <summary>The possessive "dein" by case and gender, [case][gender] (the plural: "deine").</summary>
        private static readonly string[][] s_your =
        {
            new[] { "dein", "deine", "dein", "deine" },
            new[] { "deinen", "deine", "dein", "deine" },
            new[] { "deinem", "deiner", "deinem", "deinen" }
        };

        /// <summary>The noun in a case with a determiner before it: the singular or its oblique form, a
        /// plural-only name's plural.</summary>
        private static string NounIn(Noun noun, UWGrammarCase grammarCase)
        {
            return noun.Gender == PluralOnly ? noun.PluralIn(grammarCase) : noun.In(grammarCase);
        }

        /// <summary>"die Truhe", "den Dolch", "dem Dolch", "die Stiefel": the definite article whatever
        /// article the name takes in the look (a name written with o: has none there, but "die Säure"
        /// here); an adjective written into the name takes the weak ending ("der rote Trank", "an dem
        /// glänzenden Schwert" - WeakAdjectives).</summary>
        public override string TheName(string raw, UWGrammarCase grammarCase)
        {
            Noun? noun = Parse(raw);

            return noun == null
                ? base.TheName(raw, grammarCase)
                : Join(s_definite[(int)grammarCase][noun.Gender], WeakAdjectives(NounIn(noun, grammarCase), noun.Gender, grammarCase));
        }

        /// <summary>Words that may stand before a name's noun but are no adjective to inflect.</summary>
        private static readonly HashSet<string> s_noAdjective = new HashSet<string>
        {
            "ein", "eine", "einer", "einem", "einen", "eines", "der", "die", "das", "dem", "den", "des",
            "an", "auf", "aus", "in", "mit", "von", "zu", "und"
        };

        /// <summary>
        /// THE ADJECTIVES INSIDE A NAME AFTER THE DEFINITE ARTICLE. The name format
        /// writes them as the indefinite article wants them ("m:roter Trank|roten Trank", "n:glänzendes
        /// Schwert", "f:zerbrochene Axt"), so after "der", "das" and "dem" they read "der roter Trank", "an
        /// dem glänzendes Schwert". The words before the noun - the name's first word with a capital - that
        /// are in lower case lose their strong ending (masculine -er, neuter -es, feminine and plural -e)
        /// and take the weak one of the case: "der rote Trank", "an dem glänzenden Schwert", "an der
        /// zerbrochenen Axt", "die roten Ranken". A word without such an ending stays ("leuchtend", "grob",
        /// the weak "verschlossenen" of a "pd:" name); a name with an article or a preposition before its
        /// noun ("an eine Ziegelwand gekettete Prinzessin") stays as written.
        /// </summary>
        private static string WeakAdjectives(string noun, int gender, UWGrammarCase grammarCase)
        {
            if (string.IsNullOrEmpty(noun) || noun.IndexOf(' ') < 0)
                return noun;

            string[] words = noun.Split(' ');
            int head = 0;

            while (head < words.Length && (words[head].Length == 0 || !char.IsUpper(words[head][0])))
                head++;

            if (head == 0 || head >= words.Length)
                return noun;

            for (int at = 0; at < head; at++)
            {
                string word = words[at];

                if (word.Length == 0 || !char.IsLetter(word[word.Length - 1]) || s_noAdjective.Contains(word))
                    return noun;
            }

            string strong = gender == Masculine ? "er" : gender == Neuter ? "es" : "e";
            string weak = s_weak[(int)grammarCase][gender];

            for (int at = 0; at < head; at++)
            {
                string word = words[at];

                if (word.Length > strong.Length + 1 && word.EndsWith(strong, System.StringComparison.Ordinal))
                    words[at] = word.Substring(0, word.Length - strong.Length) + weak;
            }

            return string.Join(" ", words);
        }

        /// <summary>"dein Dolch", "deine Fackel", "deinen Dolch", "deine Stiefel".</summary>
        public override string YourName(string raw, UWGrammarCase grammarCase)
        {
            Noun? noun = Parse(raw);

            return noun == null ? base.YourName(raw, grammarCase) : Join(s_your[(int)grammarCase][noun.Gender], NounIn(noun, grammarCase));
        }

        public override bool TakesPluralVerb(string? raw)
        {
            Noun? noun = Parse(raw);

            return noun == null ? base.TakesPluralVerb(raw) : noun.Gender == PluralOnly;
        }

        /// <summary>The first letter a capital (umlauts included): "{0} ist verschlossen." with "die
        /// Truhe" gives "Die Truhe ist verschlossen.". Two or more blanks in a row become one (step 3D):
        /// the level-up's number comes as UW.EXE writes it, a blank before a single digit, so a piece
        /// ending in a blank and words after the number ("Du hast Erfahrungsstufe " + " 5" + " erreicht.")
        /// read right below level 10 and from it on.</summary>
        public override string Sentence(string text)
        {
            string result = text;

            while (result.IndexOf("  ", System.StringComparison.Ordinal) >= 0)
                result = result.Replace("  ", " ");

            return UWText.Capitalised(result);
        }

        /// <summary>"Fackel", "3 Fackeln", "Verfluchter Dolch", "3 verfluchte Dolche": nominative without
        /// article, the word inflected strong, the first letter a capital.</summary>
        public override string ItemLabel(string? raw, int count, bool cursed)
        {
            Noun? noun = Parse(raw);

            if (noun == null)
                return base.ItemLabel(raw, count, cursed);

            List<string> words = Words(cursed ? CursedWord : null);

            return UWText.Capitalised(count > 1
                ? CountPhrase(noun, count, words, UWGrammarCase.Nominative)
                : NounPhrase(noun, words, UWGrammarCase.Nominative, false));
        }

        /// <summary>A talisman's name in the format, in the nominative with its article ("Das Schwert
        /// der Gerechtigkeit"); one without the format as it stands.</summary>
        public override string LiteralLabel(string text)
        {
            Noun? noun = Parse(text);

            return noun == null ? base.LiteralLabel(text) : UWText.Capitalised(NounPhrase(noun, null, UWGrammarCase.Nominative, true));
        }

        /// <summary>A wall or floor in the nominative without article ("Falltür"); one without the format by the English rule.</summary>
        public override string ChunkLabel(string text)
        {
            Noun? noun = Parse(text);

            return noun == null ? base.ChunkLabel(text) : NounPhrase(noun, null, UWGrammarCase.Nominative, false);
        }

        /// <summary>identify_inv's name in the nominative: "ein magisches Schwert", "magisches Schwert",
        /// "3 Dolche".</summary>
        public override string IdentifyName(string? raw, int count, bool magical, bool cursed, bool article)
        {
            Noun? noun = Parse(raw);

            if (noun == null)
                return base.IdentifyName(raw, count, magical, cursed, article);

            List<string> words = Words(magical ? MagicalWord : cursed ? CursedWord : null);

            return count > 1
                ? CountPhrase(noun, count, words, UWGrammarCase.Nominative)
                : NounPhrase(noun, words, UWGrammarCase.Nominative, article);
        }
    }
}
