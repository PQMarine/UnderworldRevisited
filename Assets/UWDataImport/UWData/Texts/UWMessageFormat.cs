#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A PIECE OF THE GAME'S TEXT USED IN A FRAME: a string of
    /// STRINGS.PAK (block 1's "You have fully repaired the ", the taste's " tasted great.") passed to
    /// a frame as one of its arguments. Its text may hold SLOTS - {n} for the frame's argument n,
    /// select and plural as in a frame - which UWMessageFormat fills with the frame's own arguments,
    /// so a language can put the name inside the fragment ("Halb geflickt hast du {1}"). Only a
    /// fragment is read for slots: a name, a number or anything the player typed is put in as it
    /// stands, braces and all. Without a brace in it (every English string: STRINGS.PAK has none) it
    /// is its text.
    /// </summary>
    public sealed class UWTextFragment
    {
        public readonly string Text;

        public UWTextFragment(string text)
        {
            Text = text;
        }

        /// <summary>Whether the text holds a slot (a brace) at all.</summary>
        public bool HasSlots => Text.IndexOf('{') >= 0;

        public override string ToString()
        {
            return Text;
        }
    }

    /// <summary>
    /// A NAME PASSED TO A FRAME: the name as the grammar wrote it
    /// (Text - what the frame shows), with what a frame's select and plural choose by: its gender
    /// (the name format's letter m, f, n, c or p; null for a name without one - English), the case it
    /// is in (a case key of UWNameFormat: "nom", "acc", "dat" ...; null where it does not matter) and
    /// its count (1 for a single thing, -1 for a plural without one). {0,select,f{...}other{...}} tries "gender.case", then
    /// "gender", then "other"; {0,plural,...} takes the count. Shown, it is its text, so English
    /// frames that only write {0} read plainly.
    /// THE SOUND TAGS (UWGrammarGeneric.TagsOf): the tags of the phrase's start - "v" for
    /// "homme" by a French rule - come before the gender: for each tag "gender.tag.case" and
    /// "gender.tag", then for each "tag.case" and "tag", then "gender.case" and "gender". So
    /// "{0,select,v{l'{0}}f{la {0}}other{le {0}}}" elides for both genders.
    /// </summary>
    public sealed class UWNamePhrase
    {
        public readonly string Text;

        public readonly string? Gender;

        public readonly string? Case;

        public readonly int Count;

        /// <summary>The sound tags of the phrase's start, in the rule's order; empty for none.</summary>
        public readonly string[] Tags;

        public UWNamePhrase(string text, string? gender, string? grammarCase = null, int count = 1, string[]? tags = null)
        {
            Text = text;
            Gender = string.IsNullOrEmpty(gender) ? null : gender;
            Case = string.IsNullOrEmpty(grammarCase) ? null : grammarCase;
            Count = count;
            Tags = tags ?? new string[0];
        }

        /// <summary>The keys a select tries for it, the most special first ("other" is tried last by
        /// the select itself).</summary>
        public IEnumerable<string> SelectKeys()
        {
            if (Gender == null)
                yield break;

            foreach (string tag in Tags)
            {
                if (Case != null)
                    yield return Gender + "." + tag + "." + Case;

                yield return Gender + "." + tag;
            }

            foreach (string tag in Tags)
            {
                if (Case != null)
                    yield return tag + "." + Case;

                yield return tag;
            }

            if (Case != null)
                yield return Gender + "." + Case;

            yield return Gender;
        }

        public override string ToString()
        {
            return Text;
        }
    }

    /// <summary>
    /// THE FRAMES' FORMAT: string.Format's {0} {1}, plus a SUBSET OF ICU MessageFormat that translators know, for the frames of
    /// Languages/&lt;code&gt;.tsv and the fragments of &lt;code&gt;.strings.tsv alike:
    ///
    ///   {n}                              argument n (a fragment's slots filled - UWTextFragment)
    ///   {n,select,KEY{...}...other{...}} by argument n: a name (UWNamePhrase) by its sound tags, then
    ///                                    "gender.case", then its gender (m f n c p), then other
    ///                                    (UWNamePhrase.SelectKeys); any other argument by its text
    ///   {n,plural,=N{...}CAT{...}...other{...}}
    ///                                    by the number of argument n (a whole number, a name's count, or
    ///                                    a text that reads as one): first an exact =N, then the CLDR
    ///                                    category of the language (zero one two few many other,
    ///                                    UWPluralRules); inside, # is the number
    ///   '{' '}' '#'                      a brace or a # as a character
    /// "other" is required; a branch may hold one more select or plural (one level of nesting) and
    /// any {n}. At the top level of a text {{ and }} stay string.Format's literal braces; inside a
    /// branch a { always opens a placeholder.
    ///
    /// THE ENGLISH IS BYTE-EXACT: a text without select or plural whose fragments hold no brace goes
    /// to string.Format unchanged (NeedsEngine); the English texts and STRINGS.PAK have
    /// neither. Deterministic: no culture beyond what string.Format uses, # written in the
    /// invariant culture, branches chosen by their keys in the order written.
    /// </summary>
    public static class UWMessageFormat
    {
        /// <summary>How deep fragments may fill fragments (a fragment naming itself stops here).</summary>
        public const int MaxFragmentDepth = 2;

        /// <summary>How deep select and plural may nest - the outer one and one inside it.</summary>
        public const int MaxNesting = 2;

        private static readonly Regex s_extended = new Regex(@"\{\s*[0-9]+\s*,\s*(select|plural)\s*,", RegexOptions.CultureInvariant);

        /// <summary>Whether a text uses select or plural.</summary>
        public static bool IsExtended(string pattern)
        {
            return pattern != null && pattern.IndexOf(',') >= 0 && s_extended.IsMatch(pattern);
        }

        /// <summary>Whether a text with these arguments needs more than string.Format: select or plural
        /// in it, or a fragment argument with slots.</summary>
        public static bool NeedsEngine(string pattern, object?[] args)
        {
            if (IsExtended(pattern))
                return true;

            foreach (object? arg in args)
            {
                if (arg is UWTextFragment fragment && fragment.HasSlots)
                    return true;
            }

            return false;
        }

        /// <summary>The text with its arguments filled in; string.Format where that is all it needs.
        /// Throws FormatException for a text it cannot read, as string.Format does.</summary>
        public static string Format(string pattern, object?[] args, string pluralCode)
        {
            if (!NeedsEngine(pattern, args))
                return string.Format(pattern, args);

            return Render(pattern, args, pluralCode);
        }

        /// <summary>The text formatted by this reader whatever it holds - for a text string.Format can
        /// read too, the same result (the self-check MessageFormat compares every text of the table).</summary>
        public static string Render(string pattern, object?[] args, string pluralCode)
        {
            Context context = new Context { Args = args, Code = pluralCode };
            StringBuilder text = new StringBuilder(pattern.Length + 32);
            int at = 0;

            Pattern(pattern, ref at, text, context, false, null, 0, 0);

            return text.ToString();
        }

        // ------------------------------------------------- Checking a text

        /// <summary>What Check found.</summary>
        public sealed class Problem
        {
            public bool IsError;

            public string Message = string.Empty;

            public override string ToString()
            {
                return (IsError ? "error: " : "warning: ") + Message;
            }
        }

        /// <summary>
        /// What is wrong with a text: braces that do not pair, a placeholder that is no number, a
        /// select or plural without "other", nesting deeper than one level, a select or plural key
        /// that is no word (a plural's: no CLDR category or =N), an argument at or beyond arguments
        /// (when known, else -1), and - as a warning - a plural category the language
        /// (pluralCode, when known) never takes. Empty when the text is fine.
        /// </summary>
        public static List<Problem> Check(string pattern, int arguments = -1, string? pluralCode = null)
        {
            Findings found = new Findings();
            Context context = new Context { Found = found, ArgumentCount = arguments, Code = pluralCode };

            if (string.IsNullOrEmpty(pattern))
                return found.Problems;

            int at = 0;

            try
            {
                Pattern(pattern, ref at, new StringBuilder(), context, false, null, 0, 0);
            }
            catch (FormatException error)
            {
                found.Problems.Add(new Problem { IsError = true, Message = error.Message });
            }

            return found.Problems;
        }

        /// <summary>The argument numbers a text uses, in branches too, sorted; what can be read of a
        /// text that has a mistake.</summary>
        public static SortedSet<int> Arguments(string pattern)
        {
            Findings found = new Findings();
            Context context = new Context { Found = found, ArgumentCount = -1 };

            if (string.IsNullOrEmpty(pattern))
                return found.Indices;

            int at = 0;

            try
            {
                Pattern(pattern, ref at, new StringBuilder(), context, false, null, 0, 0);
            }
            catch (FormatException)
            {
            }

            return found.Indices;
        }

        // ------------------------------------------------- The reader

        /// <summary>What checking a text finds: its mistakes and the argument numbers it uses.</summary>
        private sealed class Findings
        {
            public readonly List<Problem> Problems = new List<Problem>();

            public readonly SortedSet<int> Indices = new SortedSet<int>();
        }

        private sealed class Context
        {
            public object?[] Args = Array.Empty<object?>();

            public string? Code;

            /// <summary>Where a checked text's findings go, null while a text is only written.</summary>
            public Findings? Found;

            public bool Analyse => Found != null;

            public int ArgumentCount;
        }

        private static void Add(Context context, bool error, string message)
        {
            if (context.Found == null)
                return;

            foreach (Problem problem in context.Found.Problems)
            {
                if (problem.Message == message)
                    return;
            }

            context.Found.Problems.Add(new Problem { IsError = error, Message = message });
        }

        /// <summary>Reads text up to the end (the top level) or to the "}" that closes a branch (not
        /// taken), writing what it reads. number is the innermost plural's number as # shows it.</summary>
        private static void Pattern(string text, ref int at, StringBuilder output, Context context, bool branch,
            string? number, int nesting, int depth)
        {
            while (at < text.Length)
            {
                char ch = text[at];

                if (ch == '\'' && at + 2 < text.Length && "{}#".IndexOf(text[at + 1]) >= 0 && text[at + 2] == '\'')
                {
                    output.Append(text[at + 1]);
                    at += 3;

                    continue;
                }

                if (ch == '{')
                {
                    if (!branch && at + 1 < text.Length && text[at + 1] == '{')
                    {
                        output.Append('{');
                        at += 2;

                        continue;
                    }

                    Placeholder(text, ref at, output, context, number, nesting, depth);

                    continue;
                }

                if (ch == '}')
                {
                    if (branch)
                        return;

                    if (at + 1 < text.Length && text[at + 1] == '}')
                    {
                        output.Append('}');
                        at += 2;

                        continue;
                    }

                    throw new FormatException("a } that closes nothing at " + at);
                }

                if (ch == '#' && branch && number != null)
                {
                    output.Append(number);
                    at++;

                    continue;
                }

                output.Append(ch);
                at++;
            }

            if (branch)
                throw new FormatException("a branch is not closed with }");
        }

        private static void SkipBlanks(string text, ref int at)
        {
            while (at < text.Length && char.IsWhiteSpace(text[at]))
                at++;
        }

        /// <summary>A placeholder from its "{" on: {n}, {n,select,...}, {n,plural,...}, or string.Format's
        /// {n,alignment:format}.</summary>
        private static void Placeholder(string text, ref int at, StringBuilder output, Context context, string? number,
            int nesting, int depth)
        {
            int start = at;

            at++;
            SkipBlanks(text, ref at);

            int index = 0;
            int digits = at;

            while (at < text.Length && text[at] >= '0' && text[at] <= '9')
            {
                index = index * 10 + (text[at] - '0');
                at++;

                if (index > 1000000)
                    throw new FormatException("an argument number too large at " + start);
            }

            if (at == digits)
                throw new FormatException("a { not followed by an argument number at " + start);

            SkipBlanks(text, ref at);

            if (at >= text.Length)
                throw new FormatException("a placeholder not closed at " + start);

            Use(context, index);

            if (text[at] == '}')
            {
                at++;
                output.Append(Argument(context, index, depth));

                return;
            }

            if (text[at] == ',')
            {
                int afterComma = at + 1;
                int word = afterComma;

                SkipBlanks(text, ref word);

                int wordEnd = word;

                while (wordEnd < text.Length && char.IsLetter(text[wordEnd]))
                    wordEnd++;

                string kind = text.Substring(word, wordEnd - word);
                int next = wordEnd;

                SkipBlanks(text, ref next);

                if ((kind == "select" || kind == "plural") && next < text.Length && text[next] == ',')
                {
                    at = next + 1;
                    Choice(text, ref at, output, context, index, kind == "plural", number, nesting + 1, depth, start);

                    return;
                }
            }

            if (text[at] == ',' || text[at] == ':')
            {
                // string.Format's alignment and format, handed to it as they stand.
                int close = text.IndexOf('}', at);

                if (close < 0)
                    throw new FormatException("a placeholder not closed at " + start);

                string spec = text.Substring(at, close - at);

                at = close + 1;

                if (!context.Analyse)
                    output.Append(string.Format("{0" + spec + "}", Raw(context, index)));

                return;
            }

            throw new FormatException("a placeholder that is neither {n}, select nor plural at " + start);
        }

        /// <summary>Records an argument number (analysis) or checks it exists (formatting).</summary>
        private static void Use(Context context, int index)
        {
            if (context.Found != null)
            {
                context.Found.Indices.Add(index);

                if (context.ArgumentCount >= 0 && index >= context.ArgumentCount)
                    Add(context, true, "{" + index + "} names an argument the frame does not have (it has " + context.ArgumentCount + ")");

                return;
            }

            if (index >= context.Args.Length)
                throw new FormatException("{" + index + "}: there are only " + context.Args.Length + " arguments");
        }

        private static object? Raw(Context context, int index)
        {
            return context.Analyse ? null : context.Args[index];
        }

        /// <summary>An argument as shown: a fragment with its slots filled (as deep as MaxFragmentDepth),
        /// anything else as string.Format shows it.</summary>
        private static string Argument(Context context, int index, int depth)
        {
            if (context.Analyse)
                return string.Empty;

            object? arg = context.Args[index];

            if (arg is UWTextFragment fragment && fragment.HasSlots && depth < MaxFragmentDepth)
            {
                StringBuilder text = new StringBuilder();
                int at = 0;

                Pattern(fragment.Text, ref at, text, context, false, null, 0, depth + 1);

                return text.ToString();
            }

            return string.Format(CultureInfo.CurrentCulture, "{0}", arg);
        }

        /// <summary>The branches of a select or plural after its second comma, up to and with its
        /// closing "}"; the chosen one written.</summary>
        private static void Choice(string text, ref int at, StringBuilder output, Context context, int index, bool plural,
            string? number, int nesting, int depth, int start)
        {
            if (context.Analyse && nesting > MaxNesting)
                Add(context, true, "select or plural nested more than one level deep at " + start);

            object? arg = Raw(context, index);
            long numberValue = 0;
            bool isNumber = false;
            string? numberText = null;

            if (plural && !context.Analyse)
            {
                isNumber = Number(arg, out numberValue);
                numberText = isNumber ? numberValue.ToString(CultureInfo.InvariantCulture) : string.Format(CultureInfo.CurrentCulture, "{0}", arg).Trim();
            }

            string? innerNumber = plural ? numberText ?? string.Empty : number;
            List<string> keys = new List<string>();
            List<string> texts = new List<string>();

            while (true)
            {
                SkipBlanks(text, ref at);

                if (at >= text.Length)
                    throw new FormatException((plural ? "a plural" : "a select") + " not closed at " + start);

                if (text[at] == '}')
                {
                    at++;

                    break;
                }

                int keyStart = at;

                while (at < text.Length && text[at] != '{' && text[at] != '}' && !char.IsWhiteSpace(text[at]))
                    at++;

                string key = text.Substring(keyStart, at - keyStart);

                SkipBlanks(text, ref at);

                if (key.Length == 0 || at >= text.Length || text[at] != '{')
                    throw new FormatException((plural ? "a plural" : "a select") + " key without its {...} at " + keyStart);

                if (context.Analyse)
                    CheckKey(context, key, plural, keyStart);

                at++;

                StringBuilder branch = new StringBuilder();

                Pattern(text, ref at, branch, context, true, innerNumber, nesting, depth);
                at++;

                keys.Add(key);
                texts.Add(branch.ToString());
            }

            if (context.Analyse)
            {
                if (!keys.Contains(UWPluralRules.Other))
                    Add(context, true, (plural ? "a plural" : "a select") + " without its other{...} at " + start);

                return;
            }

            int chosen = -1;

            if (plural)
            {
                if (isNumber)
                    chosen = keys.IndexOf("=" + numberValue.ToString(CultureInfo.InvariantCulture));

                if (chosen < 0 && isNumber)
                    chosen = keys.IndexOf(UWPluralRules.Category(context.Code, numberValue));
            }
            else if (arg is UWNamePhrase phrase)
            {
                foreach (string candidate in phrase.SelectKeys())
                {
                    chosen = keys.IndexOf(candidate);

                    if (chosen >= 0)
                        break;
                }
            }
            else
            {
                chosen = keys.IndexOf(string.Format(CultureInfo.CurrentCulture, "{0}", arg));
            }

            if (chosen < 0)
                chosen = keys.IndexOf(UWPluralRules.Other);

            if (chosen >= 0)
                output.Append(texts[chosen]);
        }

        /// <summary>A select key is a word ([A-Za-z0-9_.-]); a plural key a CLDR category or =N, and a
        /// category the language takes (a warning).</summary>
        private static void CheckKey(Context context, string key, bool plural, int at)
        {
            if (plural)
            {
                if (key[0] == '=')
                {
                    if (key.Length < 2 || !long.TryParse(key.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out _))
                        Add(context, true, "plural key " + key + " is no =number at " + at);

                    return;
                }

                if (!UWPluralRules.IsCategory(key))
                {
                    Add(context, true, "plural key " + key + " is no CLDR category (zero, one, two, few, many, other) at " + at);

                    return;
                }

                if (context.Code != null && Array.IndexOf(UWPluralRules.CategoriesOf(context.Code), key) < 0)
                    Add(context, false, "plural key " + key + ": the language " + context.Code + " never takes it (it has "
                        + string.Join(", ", UWPluralRules.CategoriesOf(context.Code)) + ")");

                return;
            }

            foreach (char ch in key)
            {
                if (!(ch >= 'a' && ch <= 'z') && !(ch >= 'A' && ch <= 'Z') && !(ch >= '0' && ch <= '9')
                    && ch != '_' && ch != '.' && ch != '-')
                {
                    Add(context, true, "select key " + key + " is no word at " + at);

                    return;
                }
            }
        }

        /// <summary>The number of a plural's argument: a whole number, a name's count, or a text that
        /// reads as one (the level-up's " 5").</summary>
        private static bool Number(object? arg, out long number)
        {
            number = 0;

            switch (arg)
            {
                case int value:
                    number = value;
                    return true;
                case long value:
                    number = value;
                    return true;
                case short shortValue:
                    number = shortValue;
                    return true;
                case byte byteValue:
                    number = byteValue;
                    return true;
                case uint value:
                    number = value;
                    return true;
                case UWNamePhrase phrase:
                    number = phrase.Count;
                    return phrase.Count >= 0;
                case string text:
                    return long.TryParse(text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out number);
                default:
                    return false;
            }
        }
    }
}
