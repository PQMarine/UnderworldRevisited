#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PORT'S OWN TEXTS: every word the
    /// port itself shows - the setup bar and its dialogs, the help window, the layout editor, the key
    /// and button names, the effects screen, the letter grid, the modern game menu and the modern
    /// interface's own words - by a stable id ("setup.bar.motion", "help.tab.spells"). T(id) gives the
    /// text, F(id, ...) the text with its {0} {1} filled in. The game's own strings (STRINGS.PAK,
    /// conversations, object names) are not here: they stay in the player's data (UWGameTexts).
    ///
    /// WHY IDS AND NOT THE ENGLISH AS THE KEY: a word like "Look" or "Open" means different things in
    /// different places and a language may need two words for it; an id names the place. The
    /// English text is the table built in here (UWTextEnglish, C# source, so it is compiled and
    /// checked with the code); it is the default and the fallback for every id.
    ///
    /// A LANGUAGE FILE replaces texts id
    /// by id. Its format, kept small on purpose so a translator needs nothing but a text editor or a
    /// spreadsheet:
    ///   - UTF-8 (a byte order mark is allowed), one text per line: the id, one TAB, the text.
    ///   - Empty lines and lines starting with # are skipped.
    ///   - In the text \n stands for a line break, \t for a TAB, \\ for a backslash.
    ///   - An id the table does not know, a line without a TAB, a text that names a {n} the English
    ///     does not have, and a select or plural that does not read (UWMessageFormat) are reported
    ///     and skipped - that id stays English. A frame with game fragments among its arguments
    ///     (UWTextFragments) may leave one out: a fragment names it in a slot.
    ///   - An id the file does not hold stays English. Nothing in a file can make the game fail.
    /// The Unity side (UWLanguage) decides which file is read and when: once at startup, before any
    /// window is built, so texts taken when a window is built are the language's as well.
    ///
    /// THE PSEUDO-LANGUAGE (UsePseudo) is a test language built from the English: every letter doubled,
    /// vowels twice over, the text in brackets and padded with ~ to at least 2.8 times the length, the
    /// extreme case. Its words grow, not only its end, so
    /// lines wrap as a long language's would. It shows at a glance a text that does not come through the
    /// table (no brackets) and where a longer language clips.
    /// </summary>
    public static partial class UWText
    {
        /// <summary>The name UsePseudo gives the language.</summary>
        public const string PseudoLanguage = "pseudo";

        /// <summary>The texts of the language in force, by id; null while English is in force.</summary>
        private static Dictionary<string, string>? s_language;

        /// <summary>"English", PseudoLanguage, or the name a language file was loaded under.</summary>
        public static string LanguageName { get; private set; } = "English";

        /// <summary>Counts the changes of language, for whoever keeps texts it took (the setting
        /// rows' choice texts).</summary>
        public static int LanguageVersion { get; private set; }

        /// <summary>The text of an id: the language's where it has one, else the English. An id the
        /// table does not know comes back as itself, so a missing entry shows on screen instead of a
        /// blank (the self-check finds every such id in the code).</summary>
        public static string T(string id)
        {
            if (id == null)
                return string.Empty;

            if (s_language != null && s_language.TryGetValue(id, out string text))
                return text;

            if (UWTextEnglish.Table.TryGetValue(id, out text))
                return text;

            return id;
        }

        /// <summary>The text of an id with its placeholders filled in (string.Format, as the code
        /// wrote it before; also select, plural and the slots of a game
        /// fragment - UWMessageFormat, which hands a text that needs none of them to string.Format as
        /// it was). A language's text that does not format falls back to the English one; never
        /// throws.</summary>
        public static string F(string id, params object?[] args)
        {
            string format = T(id);

            try
            {
                return UWMessageFormat.Format(format, args, PluralCode);
            }
            catch (FormatException)
            {
            }

            if (UWTextEnglish.Table.TryGetValue(id ?? string.Empty, out string english))
            {
                try
                {
                    return UWMessageFormat.Format(english, args, PluralCode);
                }
                catch (FormatException)
                {
                }
            }

            return format;
        }

        /// <summary>A string of the game used as a piece of a frame (block 1's fragments): its slots
        /// are filled with the frame's arguments (UWTextFragment).</summary>
        public static UWTextFragment Fragment(string text)
        {
            return new UWTextFragment(text);
        }

        /// <summary>The code of the language in force: "en" for English, the code a language file was
        /// put in force under otherwise ("de", "pseudo").</summary>
        public static string LanguageCode => s_language == null ? "en" : LanguageName;

        /// <summary>The language whose CLDR plural rule the frames' plural takes (UWPluralRules): the
        /// header grammar.rule.plural where the language file names a code, else ("auto") the
        /// language's own code.</summary>
        public static string PluralCode
        {
            get
            {
                string rule = UWText.T("grammar.rule.plural").Trim();

                return rule.Length == 0 || rule == AutoRule ? LanguageCode : rule;
            }
        }

        /// <summary>A header rule's value for "the language's own" (grammar.rule.plural).</summary>
        public const string AutoRule = "auto";

        /// <summary>Whether the table knows the id.</summary>
        public static bool HasText(string id)
        {
            return UWTextEnglish.Table.ContainsKey(id);
        }

        /// <summary>The English text of an id, whatever language is in force (null if unknown).</summary>
        public static string? English(string id)
        {
            return id != null && UWTextEnglish.Table.TryGetValue(id, out string text) ? text : null;
        }

        /// <summary>Every id of the table, in the table's order.</summary>
        public static IReadOnlyList<string> TextIds => UWTextEnglish.Order;

        /// <summary>Ids the English table gives twice (the self-check wants none).</summary>
        public static IReadOnlyList<string> TextIdsGivenTwice => UWTextEnglish.Twice;

        // ------------------------------------------------- Choosing the language

        /// <summary>The game's strings changed language while the game runs (UWGameData.UseGameText):
        /// counted as a change of language too, so whoever keeps a text it took
        /// takes it anew.</summary>
        public static void MarkGameTextChanged()
        {
            LanguageVersion++;
        }

        /// <summary>English again.</summary>
        public static void UseEnglish()
        {
            s_language = null;
            LanguageName = "English";
            LanguageVersion++;
        }

        /// <summary>The pseudo-language: every text lengthened and bracketed (see the class).</summary>
        public static void UsePseudo()
        {
            Dictionary<string, string> texts = new Dictionary<string, string>(UWTextEnglish.Table.Count);

            foreach (KeyValuePair<string, string> pair in UWTextEnglish.Table)
                texts[pair.Key] = Pseudo(pair.Value);

            s_language = texts;
            LanguageName = PseudoLanguage;
            LanguageVersion++;
        }

        /// <summary>Puts a parsed language file in force under a name; its skipped lines stay English.</summary>
        public static void UseLanguage(string name, UWTextLanguageFile file)
        {
            if (file == null)
            {
                UseEnglish();

                return;
            }

            s_language = new Dictionary<string, string>(file.Texts);
            LanguageName = name;
            LanguageVersion++;
        }

        /// <summary>Reads a language file and puts it in force; English stays when the file cannot be
        /// read. Returns the parsed file (null when unreadable) so the caller can log its problems.</summary>
        public static UWTextLanguageFile? LoadLanguage(string name, string path)
        {
            UWTextLanguageFile file;

            try
            {
                file = UWTextLanguageFile.Parse(File.ReadAllText(path, Encoding.UTF8));
            }
            catch (Exception)
            {
                UseEnglish();

                return null;
            }

            UseLanguage(name, file);

            return file;
        }

        // ------------------------------------------------- The pseudo-language

        /// <summary>The pseudo form of a text: "[SSaaaavveeee ggaaaammeeee~~~~]". Placeholders ({0}), rich text
        /// tags (&lt;b&gt;), blanks, punctuation and line breaks stay as they are; at least 2.8 times the English.</summary>
        public static string Pseudo(string english)
        {
            if (string.IsNullOrEmpty(english))
                return "[]";

            StringBuilder text = new StringBuilder(english.Length * 4 + 8);
            int shown = 0;
            int vowels = 0;
            int visible = 2;
            int at = 0;

            text.Append('[');

            while (at < english.Length)
            {
                char ch = english[at];
                int skip = SkipMarkup(english, at);

                if (skip > at)
                {
                    text.Append(english, at, skip - at);
                    at = skip;

                    continue;
                }

                bool vowel = "aeiouAEIOU".IndexOf(ch) >= 0;
                int copies = (char.IsLetterOrDigit(ch) ? 2 : 1) * (vowel ? 2 : 1);

                text.Append(ch, copies);
                visible += copies;
                shown++;

                if (vowel)
                    vowels++;

                at++;
            }

            // Twice what a 40 % language would come to, the brackets and the doubled vowels counted; ~ for the rest.
            int wanted = 2 * Math.Max((shown * 14 + 9) / 10 + 2, shown + vowels + 2);

            if (visible < wanted)
                text.Append('~', wanted - visible);

            text.Append(']');

            return text.ToString();
        }

        /// <summary>Where a placeholder ({0}, {1,5}, {0:0.0}) or a rich text tag (&lt;b&gt;,
        /// &lt;/color&gt;, &lt;color=#AABBCC&gt;) starting at the index ends; the index itself where
        /// none starts there.</summary>
        private static int SkipMarkup(string text, int at)
        {
            char ch = text[at];

            if (ch == '{')
            {
                int end = text.IndexOf('}', at);

                return end > at + 1 && char.IsDigit(text[at + 1]) ? end + 1 : at;
            }

            if (ch == '<')
            {
                int end = text.IndexOf('>', at);

                if (end < 0)
                    return at;

                string tag = text.Substring(at + 1, end - at - 1).TrimStart('/');

                foreach (string known in s_richTags)
                {
                    if (tag == known || tag.StartsWith(known + "="))
                        return end + 1;
                }

                return at;
            }

            if (ch == '\n' || ch == '\r' || ch == '\t')
                return at + 1;

            return at;
        }

        private static readonly string[] s_richTags = { "b", "i", "color", "size" };

        // ------------------------------------------------- Placeholders

        /// <summary>How many arguments a format text takes: its highest {n} plus one (0 for none).
        /// Doubled braces ({{ }}) are no placeholder; a text with select or plural is read by
        /// UWMessageFormat (the {n} of its branches count).</summary>
        public static int PlaceholderCount(string format)
        {
            int count = 0;

            if (format == null)
                return 0;

            if (UWMessageFormat.IsExtended(format))
            {
                SortedSet<int> used = UWMessageFormat.Arguments(format);

                return used.Count == 0 ? 0 : used.Max + 1;
            }

            for (int at = 0; at < format.Length; at++)
            {
                if (format[at] != '{')
                    continue;

                if (at + 1 < format.Length && format[at + 1] == '{')
                {
                    at++;

                    continue;
                }

                int number = 0;
                int digit = at + 1;

                while (digit < format.Length && char.IsDigit(format[digit]))
                {
                    number = number * 10 + (format[digit] - '0');
                    digit++;
                }

                if (digit > at + 1)
                    count = Math.Max(count, number + 1);
            }

            return count;
        }

        /// <summary>The placeholders of a format text as a set, sorted ("0,1"): two texts that fill in
        /// the same arguments have the same set.</summary>
        public static string PlaceholderSet(string format)
        {
            SortedSet<int> found = new SortedSet<int>();

            if (UWMessageFormat.IsExtended(format))
                return string.Join(",", UWMessageFormat.Arguments(format));

            if (format != null)
            {
                for (int at = 0; at < format.Length; at++)
                {
                    if (format[at] != '{')
                        continue;

                    if (at + 1 < format.Length && format[at + 1] == '{')
                    {
                        at++;

                        continue;
                    }

                    int number = 0;
                    int digit = at + 1;

                    while (digit < format.Length && char.IsDigit(format[digit]))
                    {
                        number = number * 10 + (format[digit] - '0');
                        digit++;
                    }

                    if (digit > at + 1)
                        found.Add(number);
                }
            }

            return string.Join(",", found);
        }
    }

    /// <summary>
    /// A LANGUAGE FILE, parsed: the texts it gives by id and what was
    /// wrong with the lines it skipped. The format is described at UWText. Write gives the same
    /// format back, so the English table written out is a template for a translator.
    /// </summary>
    public sealed class UWTextLanguageFile
    {
        public readonly Dictionary<string, string> Texts = new Dictionary<string, string>();

        /// <summary>One line per skipped or doubtful line: "line 12: unknown id x.y".</summary>
        public readonly List<string> Problems = new List<string>();

        public static UWTextLanguageFile Parse(string? content)
        {
            UWTextLanguageFile file = new UWTextLanguageFile();

            if (string.IsNullOrEmpty(content))
                return file;

            string[] lines = content.TrimStart('\uFEFF').Split('\n');

            for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
            {
                string line = lines[lineIndex].TrimEnd('\r');

                if (line.Length == 0 || line[0] == '#')
                    continue;

                int tab = line.IndexOf('\t');

                if (tab <= 0)
                {
                    file.Problems.Add("line " + (lineIndex + 1) + ": no id and TAB");

                    continue;
                }

                string id = line.Substring(0, tab).Trim();
                string text = Unescape(line.Substring(tab + 1));
                string? english = UWText.English(id);

                if (english == null)
                {
                    file.Problems.Add("line " + (lineIndex + 1) + ": unknown id " + id);

                    continue;
                }

                // A frame with game fragments among its arguments (UWTextFragments) may
                // leave out an argument of the English - a fragment names it in a slot ("{0}." with "Halb
                // geflickt hast du {1}"); a word a grammar puts beside a name (UWTextFragments.WordIds) may
                // name {0}, the name; every other text has the English's; select and plural must read.
                string given = UWText.PlaceholderSet(text);
                string wanted = UWText.PlaceholderSet(english);

                bool fits = UWTextFragments.TakesFragments(id) ? Subset(given, wanted)
                    : UWTextFragments.IsWord(id) ? Subset(given, "0")
                    : given == wanted;

                if (!fits)
                {
                    file.Problems.Add("line " + (lineIndex + 1) + ": " + id + " has other placeholders than the English");

                    continue;
                }

                string? syntax = SyntaxError(text);

                if (syntax != null)
                {
                    file.Problems.Add("line " + (lineIndex + 1) + ": " + id + " " + syntax);

                    continue;
                }

                if (file.Texts.ContainsKey(id))
                    file.Problems.Add("line " + (lineIndex + 1) + ": " + id + " again, the later text counts");

                file.Texts[id] = text;
            }

            return file;
        }

        /// <summary>Whether every number of the set "0,2" is in the other set.</summary>
        private static bool Subset(string set, string of)
        {
            if (set.Length == 0)
                return true;

            HashSet<string> otherSet = new HashSet<string>(of.Split(','));

            foreach (string number in set.Split(','))
            {
                if (!otherSet.Contains(number))
                    return false;
            }

            return true;
        }

        /// <summary>The first error of a text's select or plural (UWMessageFormat.Check), or null.</summary>
        private static string? SyntaxError(string text)
        {
            if (!UWMessageFormat.IsExtended(text))
                return null;

            foreach (UWMessageFormat.Problem problem in UWMessageFormat.Check(text))
            {
                if (problem.IsError)
                    return problem.Message;
            }

            return null;
        }

        /// <summary>The arguments of the English an id's text leaves out ("1" for "{0}." where the
        /// English is "{0}{1}."), "" when it names them all - a frame that leaves an argument to the
        /// game fragments among its arguments.</summary>
        public static string LeftOut(string id, string text)
        {
            string? english = UWText.English(id);

            if (english == null || text == null)
                return string.Empty;

            HashSet<string> given = new HashSet<string>(UWText.PlaceholderSet(text).Split(','));
            List<string> left = new List<string>();

            foreach (string number in UWText.PlaceholderSet(english).Split(','))
            {
                if (number.Length > 0 && !given.Contains(number))
                    left.Add(number);
            }

            return string.Join(",", left);
        }

        /// <summary>Texts as file lines, in the given order of ids (ids without a text left out).</summary>
        public static string Write(IEnumerable<string> ids, Func<string, string?> text)
        {
            StringBuilder file = new StringBuilder();

            foreach (string id in ids)
            {
                string? value = text(id);

                if (value != null)
                    file.Append(id).Append('\t').Append(Escape(value)).Append('\n');
            }

            return file.ToString();
        }

        public static string Escape(string text)
        {
            return text.Replace("\\", "\\\\").Replace("\r", string.Empty).Replace("\n", "\\n").Replace("\t", "\\t");
        }

        public static string Unescape(string text)
        {
            if (text.IndexOf('\\') < 0)
                return text;

            StringBuilder unescaped = new StringBuilder(text.Length);

            for (int at = 0; at < text.Length; at++)
            {
                char ch = text[at];

                if (ch != '\\' || at + 1 >= text.Length)
                {
                    unescaped.Append(ch);

                    continue;
                }

                char next = text[++at];

                if (next == 'n')
                    unescaped.Append('\n');
                else if (next == 't')
                    unescaped.Append('\t');
                else if (next == '\\')
                    unescaped.Append('\\');
                else
                    unescaped.Append('\\').Append(next);
            }

            return unescaped.ToString();
        }
    }
}
