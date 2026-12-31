#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE NAME FORMAT OF A TRANSLATED NAME: how a game-text pack writes an object's name (block 4, and the names built from
    /// in blocks 1, 7 and 10) so that a grammar can put it in a case, a number and after an article.
    ///
    ///   &lt;gender&gt;[&lt;article&gt;][+&lt;tag&gt;|-&lt;tag&gt;]...:&lt;singular&gt;[|&lt;oblique&gt;][|&lt;case&gt;=&lt;form&gt;]...[&amp;&lt;plural&gt;][&amp;&lt;key&gt;=&lt;form&gt;]...
    ///
    ///   gender   m, f, n, c (common: the Dutch and Scandinavian "de/en" words) or p (a plural only);
    ///            capitals allowed. German knows m f n p.
    ///   article  none: the indefinite one; d the definite one; o none at all.
    ///   tag      (a French translator's elision) a sound tag a frame's select may choose by
    ///            ("l'homme", Italian "lo zaino"): +v gives the name the tag v, -v takes away the tag
    ///            v the language's rule grammar.rule.tags gives it by its first letters ("m-v:héros",
    ///            the h aspiré). Letters only; the generic grammar reads them (UWGrammarGeneric.TagsOf).
    ///   oblique  a segment after "|" WITHOUT "=": the singular in every case but the nominative where
    ///            no named form is given (the German weak masculine: "m:Drache|Drachen").
    ///   case     a segment after "|" WITH a case key and "=": the singular in that case
    ///            ("|gen=Dolches|dat=Dolch"). The keys: nom gen dat acc ins loc voc abl par ess tra ine
    ///            ela ill ade all abe com (CaseKeys).
    ///   plural   the first segment after "&amp;" without "=": the plural ("&amp;Dolche").
    ///   key=form after "&amp;": a CLDR plural category (zero one two few many other: the form after
    ///            a count of that category, "&amp;few=kinżały&amp;many=kinżałów") or a case key (the plural
    ///            in that case, uncounted: "&amp;dat=Stiefeln").
    /// A "_" reads as a blank. A segment "x=y" whose x is no known key is plain text, so a name may
    /// hold "=" ("m:Dolch&amp;Dolche", "md:Ring der Demut", "m:Drache|Drachen&amp;Drachen"). A text without the prefix is no name in the format (null): the
    /// grammars read it by the English rules.
    ///
    /// THE FORM A GRAMMAR ASKS FOR: a case - its named form, else (not the nominative) the oblique,
    /// else the singular (SingularIn); a count's category - its named form, else for "one" the
    /// singular (one is the singular-like category: ru 21, fr 0), else the plural, else the singular
    /// (PluralFor); an uncounted plural in a case - its named form, else the plural (PluralIn).
    /// </summary>
    public sealed class UWNameFormat
    {
        /// <summary>The gender letters of the format.</summary>
        public const string GenderLetters = "mfncp";

        public const char Indefinite = 'i';

        public const char Definite = 'd';

        public const char NoArticle = 'o';

        /// <summary>The case keys a name may give a form for, and a language's header may name.</summary>
        public static readonly string[] CaseKeys =
        {
            "nom", "gen", "dat", "acc", "ins", "loc", "voc", "abl", "par", "ess", "tra", "ine", "ela", "ill", "ade", "all", "abe", "com"
        };

        public const string Nominative = "nom";

        /// <summary>The gender letter, lower case: m f n c p.</summary>
        public string Gender = string.Empty;

        /// <summary>i (indefinite), d (definite) or o (none).</summary>
        public char Article;

        public string Singular = string.Empty;

        /// <summary>The singular outside the nominative where no case form is named; null if none.</summary>
        public string? Oblique;

        /// <summary>The plain plural; null when the name gives none.</summary>
        public string? Plural;

        /// <summary>The named singular forms by case key, in the order written.</summary>
        public readonly List<KeyValuePair<string, string>> CaseForms = new List<KeyValuePair<string, string>>();

        /// <summary>The named plural forms by category or case key, in the order written.</summary>
        public readonly List<KeyValuePair<string, string>> PluralForms = new List<KeyValuePair<string, string>>();

        /// <summary>What reads oddly (a second oblique or plain plural, an empty form) - validate-tsv's
        /// findings; the name still reads.</summary>
        public readonly List<string> Problems = new List<string>();

        /// <summary>The tags the prefix gives the name (+v), lower case, in the order written.</summary>
        public readonly List<string> TagsAdded = new List<string>();

        /// <summary>The tags the prefix takes away from what the language's rule gives (-v).</summary>
        public readonly List<string> TagsRemoved = new List<string>();

        public bool IsPluralOnly => Gender == "p";

        /// <summary>The prefix: a gender letter, an article letter or none, the tags, the colon.</summary>
        private static readonly Regex s_prefix = new Regex(@"^([A-Za-z])([A-Za-z])?((?:[+-][A-Za-z]+)*):", RegexOptions.CultureInvariant);

        private static readonly Regex s_tag = new Regex(@"([+-])([A-Za-z]+)", RegexOptions.CultureInvariant);

        /// <summary>A name in the format, or null for a text without the prefix (or with a gender not in
        /// genders, the letters a language knows).</summary>
        public static UWNameFormat? Parse(string? raw, string genders = GenderLetters)
        {
            if (string.IsNullOrEmpty(raw))
                return null;

            Match prefix = s_prefix.Match(raw);

            if (!prefix.Success)
                return null;

            char gender = char.ToLowerInvariant(raw[0]);
            bool hasArticle = prefix.Groups[2].Success;
            char article = hasArticle ? char.ToLowerInvariant(prefix.Groups[2].Value[0]) : Indefinite;

            if (genders.IndexOf(gender) < 0 || (hasArticle && article != Definite && article != NoArticle))
                return null;

            UWNameFormat name = new UWNameFormat { Gender = gender.ToString(), Article = article };

            foreach (Match tagMatch in s_tag.Matches(prefix.Groups[3].Value))
            {
                string tag = tagMatch.Groups[2].Value.ToLowerInvariant();
                List<string> list = tagMatch.Groups[1].Value == "+" ? name.TagsAdded : name.TagsRemoved;

                if (name.TagsAdded.Contains(tag) || name.TagsRemoved.Contains(tag))
                    name.Problems.Add("the tag " + tag + " given twice in the prefix");
                else
                    list.Add(tag);
            }

            string[] plurals = raw.Substring(prefix.Length).Replace('_', ' ').Split('&');
            string[] cases = plurals[0].Split('|');

            name.Singular = cases[0].Trim();

            for (int at = 1; at < cases.Length; at++)
            {
                string segment = cases[at].Trim();
                string? key = Key(segment, false);

                if (key != null)
                    Named(name, name.CaseForms, key, segment.Substring(key.Length + 1).Trim(), "|");
                else if (name.Oblique == null && segment.Length > 0)
                    name.Oblique = segment;
                else
                    name.Problems.Add(segment.Length == 0 ? "an empty form after |" : "a second form without a case key after |: " + segment);
            }

            for (int at = 1; at < plurals.Length; at++)
            {
                string segment = plurals[at].Trim();
                string? key = Key(segment, true);

                if (key != null)
                    Named(name, name.PluralForms, key, segment.Substring(key.Length + 1).Trim(), "&");
                else if (name.Plural == null && segment.Length > 0)
                    name.Plural = segment;
                else
                    name.Problems.Add(segment.Length == 0 ? "an empty plural after &" : "a second plural without a key after &: " + segment);
            }

            return name;
        }

        /// <summary>The key of a "key=form" segment if it is one the place takes (a case key; after "&amp;"
        /// a plural category too), else null.</summary>
        private static string? Key(string segment, bool plural)
        {
            int equals = segment.IndexOf('=');

            if (equals < 1)
                return null;

            string key = segment.Substring(0, equals).Trim();

            if (Array.IndexOf(CaseKeys, key) >= 0 || (plural && UWPluralRules.IsCategory(key)))
                return segment.Substring(0, equals);

            return null;
        }

        private static void Named(UWNameFormat name, List<KeyValuePair<string, string>> forms, string key, string form, string separator)
        {
            string trimmedKey = key.Trim();

            if (form.Length == 0)
            {
                name.Problems.Add("an empty form for " + trimmedKey + " after " + separator);

                return;
            }

            foreach (KeyValuePair<string, string> pair in forms)
            {
                if (pair.Key == trimmedKey)
                {
                    name.Problems.Add(trimmedKey + " given twice after " + separator);

                    return;
                }
            }

            forms.Add(new KeyValuePair<string, string>(trimmedKey, form));
        }

        private static string? Find(List<KeyValuePair<string, string>> forms, string key)
        {
            foreach (KeyValuePair<string, string> pair in forms)
            {
                if (pair.Key == key)
                    return pair.Value;
            }

            return null;
        }

        /// <summary>The singular in a case: the named form, else (outside the nominative) the oblique,
        /// else the singular.</summary>
        public string SingularIn(string caseKey)
        {
            string? form = caseKey != null ? Find(CaseForms, caseKey) : null;

            if (form != null)
                return form;

            return caseKey != null && caseKey != Nominative && Oblique != null ? Oblique : Singular;
        }

        /// <summary>The form after a count of a CLDR category: the named form, else for "one" the
        /// singular, else the plural, else the singular.</summary>
        public string PluralFor(string category)
        {
            string? form = Find(PluralForms, category);

            if (form != null)
                return form;

            if (category == UWPluralRules.One && !IsPluralOnly)
                return Singular;

            return Plural ?? Singular;
        }

        /// <summary>The uncounted plural in a case: the named form, else the plural, else the singular.</summary>
        public string PluralIn(string caseKey)
        {
            string? form = Find(PluralForms, caseKey);

            return form ?? Plural ?? Singular;
        }

        /// <summary>What is wrong with the name for a language: its problems, a gender it does not know
        /// (genders), a case key it does not use (cases, null for any), a plural category it never
        /// takes (pluralCode, null for any), a tag its rule grammar.rule.tags does not name (tags,
        /// null for any). Null when nothing.</summary>
        public string? Check(string genders, string[] cases, string pluralCode, string[]? tags = null)
        {
            List<string> found = new List<string>(Problems);

            foreach (string tag in TagsAdded.Concat(TagsRemoved))
            {
                if (tags != null && Array.IndexOf(tags, tag) < 0)
                    found.Add("the tag " + tag + " is none of grammar.rule.tags (" + (tags.Length == 0 ? "none" : string.Join(" ", tags)) + ")");
            }

            if (Singular.Length == 0)
                found.Add("no name after the prefix");

            if (genders.IndexOf(Gender[0]) < 0)
                found.Add("the gender " + Gender + " is none of the language's (" + genders + ")");

            foreach (KeyValuePair<string, string> pair in CaseForms)
            {
                if (cases != null && Array.IndexOf(cases, pair.Key) < 0)
                    found.Add("the case " + pair.Key + " is none the language asks for (" + string.Join(" ", cases) + ")");
            }

            foreach (KeyValuePair<string, string> pair in PluralForms)
            {
                if (UWPluralRules.IsCategory(pair.Key))
                {
                    if (pluralCode != null && Array.IndexOf(UWPluralRules.CategoriesOf(pluralCode), pair.Key) < 0)
                        found.Add("the plural category " + pair.Key + " is none of " + pluralCode + "'s ("
                            + string.Join(" ", UWPluralRules.CategoriesOf(pluralCode)) + ")");
                }
                else if (cases != null && Array.IndexOf(cases, pair.Key) < 0)
                    found.Add("the case " + pair.Key + " is none the language asks for (" + string.Join(" ", cases) + ")");
            }

            return found.Count == 0 ? null : string.Join("; ", found);
        }

        /// <summary>The case key of the grammar's case roles in a language with the usual names:
        /// nom, acc, dat.</summary>
        public static string CaseKeyOf(UWGrammarCase grammarCase)
        {
            switch (grammarCase)
            {
                case UWGrammarCase.Accusative:
                    return "acc";
                case UWGrammarCase.Dative:
                    return "dat";
                default:
                    return Nominative;
            }
        }

        /// <summary>A count as the look writes it, invariant.</summary>
        public static string Number(int count)
        {
            return count.ToString(CultureInfo.InvariantCulture);
        }
    }
}
