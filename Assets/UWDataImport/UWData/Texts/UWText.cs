#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace UWDataImport.UWData
{
    /// <summary>
    /// CAPITALS of the language in force: a whole text in capitals and a capital first letter. The other half of this
    /// class, the port's own texts (T, F, the language file), is in UWText.Ui.cs; the game's strings are UWGameTexts.
    /// </summary>
    public static partial class UWText
    {
        /// <summary>The rule of the capitals (see AllCaps).</summary>
        public const string AllCapsRuleId = "grammar.rule.allcaps";

        /// <summary>
        /// A WHOLE TEXT IN CAPITALS FOR THE SCREEN (GitHub issue 44): the stats page's class and skills, the
        /// labels written in capitals, the words painted into the pictures. The upper case of every language
        /// (ToUpperInvariant: never the system's culture - a Turkish Windows would make "i" an "İ"), then the language's
        /// capitals rule (grammar.rule.allcaps, read for every language): pairs of a character and what it becomes,
        /// blanks between them - Greek drops the tonos in capitals and keeps the dialytika ("ΆΑ ΈΕ ΉΗ ΊΙ ΌΟ ΎΥ ΏΩ ΐΪ ΰΫ";
        /// ΐ and ΰ have no single capital, so the upper case leaves them small and the rule takes them). A plain list
        /// rather than Unicode's decomposition: the same everywhere, no normalisation tables. Not for a first letter
        /// alone (Capitalised): "Άβαταρ" keeps its tonos.
        /// </summary>
        public static string AllCaps(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            return ApplyAllCaps(text.ToUpperInvariant(), AllCapsMap());
        }

        /// <summary>The rule's pairs: each blank-separated entry of exactly two characters maps the first to the second;
        /// anything else (none, a lone character, a longer word) is left out.</summary>
        public static Dictionary<char, char> ParseAllCaps(string rule)
        {
            Dictionary<char, char> map = new Dictionary<char, char>();

            foreach (string pair in rule.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (pair.Length == 2 && !map.ContainsKey(pair[0]))
                    map.Add(pair[0], pair[1]);
            }

            return map;
        }

        /// <summary>A text with the map's characters replaced (the text as it is without any).</summary>
        public static string ApplyAllCaps(string text, Dictionary<char, char> map)
        {
            if (string.IsNullOrEmpty(text) || map == null || map.Count == 0)
                return text;

            char[] chars = text.ToCharArray();

            for (int at = 0; at < chars.Length; at++)
            {
                if (map.TryGetValue(chars[at], out char to))
                    chars[at] = to;
            }

            return new string(chars);
        }

        private static Dictionary<char, char>? s_allCaps;

        private static int s_allCapsVersion = -1;

        /// <summary>The language in force's map, read again when the language changes.</summary>
        private static Dictionary<char, char> AllCapsMap()
        {
            if (s_allCaps == null || s_allCapsVersion != LanguageVersion)
            {
                s_allCaps = ParseAllCaps(T(AllCapsRuleId));
                s_allCapsVersion = LanguageVersion;
            }

            return s_allCaps;
        }

        /// <summary>The first letter upper-case, the rest as it is - a name as a title or a
        /// heading ("Wisp", "Map case"). Null and empty stay as they are.</summary>
        [return: NotNullIfNotNull("text")]
        public static string? Capitalised(string? text)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            return char.ToUpperInvariant(text[0]) + text.Substring(1);
        }
    }
}
