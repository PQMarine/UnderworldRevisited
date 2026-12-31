#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE RULE SET AS A FILE: rules.json holds flat dotted keys and
    /// only the ones to change -
    ///
    ///     { "magic.manaPerCircle": 2, "combat.skillCheck.rollRange": 41 }
    ///
    /// Apply takes such a text onto a UWRules; Write gives the whole set back, with a one-line
    /// meaning above each key when asked (the template of `uwdump rules-template`).
    ///
    /// FORGIVING WHERE IT CAN BE: an unknown key, a value of the wrong kind or below the rule's
    /// minimum is reported and skipped, the other keys still count; a file that is no JSON at all is
    /// reported and nothing of it is taken. Comments (// to the end of the line, /* ... */) and a
    /// comma after the last entry are accepted, so the template is a valid file as it stands.
    ///
    /// Own parser, no engine and no library: whole numbers, true and false, and lists of whole
    /// numbers are all a rule holds, which also keeps the format simple enough for a C++ port to
    /// read or to generate a header from.
    /// </summary>
    public static class UWRulesJson
    {
        /// <summary>The player's file, beside settings.json (the host knows that folder).</summary>
        public const string FileName = "rules.json";

        // ------------------------------------------------- Reading

        /// <summary>Applies the keys of json to rules; source names the text in the report.</summary>
        public static UWRulesReport Apply(UWRules rules, string json, string source = FileName)
        {
            UWRulesReport report = new UWRulesReport { Source = source, Found = true };
            List<KeyValuePair<string, object?>> pairs;

            try
            {
                pairs = new Parser(json).ReadObject();
            }
            catch (FormatException error)
            {
                report.Error = error.Message;

                return report;
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);

            foreach (KeyValuePair<string, object?> pair in pairs)
            {
                UWRuleEntry? entry = UWRules.Find(pair.Key);

                if (entry == null)
                {
                    report.Problems.Add(Unknown(pair.Key));

                    continue;
                }

                if (!seen.Add(pair.Key))
                    report.Problems.Add(pair.Key + ": given twice, the last one counts");

                string? why = Take(rules, entry, pair.Value);

                if (why != null)
                    report.Problems.Add(pair.Key + ": " + why + " - the default stays");
                else if (!report.Applied.Contains(pair.Key))
                    report.Applied.Add(pair.Key);
            }

            return report;
        }

        /// <summary>Applies the file at path to rules. No file (or no path) is no error: the
        /// report says so (Found false) and the rules stay as they are.</summary>
        public static UWRulesReport ApplyFile(UWRules rules, string? path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return new UWRulesReport { Source = path, Found = false };

            string text;

            try
            {
                text = File.ReadAllText(path);
            }
            catch (Exception error)
            {
                return new UWRulesReport { Source = path, Found = true, Error = "not readable: " + error.Message };
            }

            return Apply(rules, text, path);
        }

        private static string Unknown(string key)
        {
            foreach (UWRuleEntry entry in UWRules.Entries)
            {
                if (string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase))
                    return key + ": unknown key (did you mean " + entry.Key + "?)";
            }

            return key + ": unknown key";
        }

        /// <summary>Sets one rule, or says why not (null when taken).</summary>
        private static string? Take(UWRules rules, UWRuleEntry entry, object? value)
        {
            if (entry.ValueType == typeof(bool))
            {
                if (!(value is bool flag))
                    return "wants true or false";

                entry.SetValue(rules, flag);

                return null;
            }

            if (entry.ValueType == typeof(int))
            {
                string? why = ToInt(value, entry.Minimum, entry.Maximum, out int number);

                if (why != null)
                    return why;

                entry.SetValue(rules, number);

                return null;
            }

            if (entry.ValueType == typeof(int[]))
            {
                int[] defaults = (int[])entry.GetValue(rules);

                if (!(value is List<object?> list))
                    return "wants a list of " + defaults.Length + " whole numbers";

                if (list.Count != defaults.Length)
                    return "wants " + defaults.Length + " numbers, not " + list.Count;

                int[] table = new int[list.Count];

                for (int at = 0; at < list.Count; at++)
                {
                    string? why = ToInt(list[at], entry.Minimum, entry.Maximum, out table[at]);

                    if (why != null)
                        return "entry " + at + " " + why;
                }

                entry.SetValue(rules, table);

                return null;
            }

            return "has a kind of value the file cannot set";
        }

        private static string? ToInt(object? value, int minimum, int maximum, out int number)
        {
            number = 0;

            if (value is NotWhole)
                return "wants a whole number";

            if (!(value is long longValue))
                return "wants a whole number";

            if (longValue < int.MinValue || longValue > int.MaxValue)
                return "is out of range";

            if (longValue < minimum)
                return "must be at least " + minimum.ToString(CultureInfo.InvariantCulture);

            if (longValue > maximum)
                return "must be at most " + maximum.ToString(CultureInfo.InvariantCulture);

            number = (int)longValue;

            return null;
        }

        // ------------------------------------------------- Writing

        /// <summary>
        /// The whole set, one key per line in ordinal order, LF line ends. With meanings every key
        /// gets its one-line meaning as a comment above it and the file a header - the template a
        /// player copies the lines he wants from; without, it is the plain JSON the self-check pins
        /// (Pins/rules-original.json).
        ///
        /// For the given game: its folder in the header, and for the second game its template with a plain note
        /// that not every key reaches it yet - much of its rules is still
        /// code of its own - and, in the comment of each key whose value is not the first game's, that value.
        /// </summary>
        public static string Write(UWRules rules, bool meanings, UWGame game)
        {
            StringBuilder text = new StringBuilder();
            IReadOnlyList<UWRuleEntry> entries = UWRules.Entries;
            bool isUw2 = game == UWGame.Uw2;
            UWRules? firstRules = isUw2 ? UWRules.CreateOriginal() : null;

            if (meanings)
            {
                if (isUw2)
                {
                    text.Append("// The rule set of Underworld Revisited for Ultima Underworld II at its original's values\n");
                    text.Append("// (uwdump rules-template --game uw2). To change a rule, put its line into rules.json in the UW2 folder\n");
                    text.Append("// beside settings.json; a key left out keeps the original's value. The file is read when a game starts\n");
                    text.Append("// or is loaded. The second game reads the same keys, but much of its rules is still code of its own,\n");
                    text.Append("// so not every key changes it yet. A key whose value is not the first game's names that value.\n");
                }
                else
                {
                    text.Append("// The rule set of Underworld Revisited at the original's values (uwdump rules-template).\n");
                    text.Append("// To change a rule, put its line into rules.json in the UW1 folder beside settings.json; a key left out\n");
                    text.Append("// keeps the original's value. The file is read when a game starts or is loaded.\n");
                }
            }

            text.Append("{\n");

            for (int at = 0; at < entries.Count; at++)
            {
                UWRuleEntry entry = entries[at];

                if (meanings)
                {
                    text.Append("  // ").Append(entry.Meaning);

                    string? first = firstRules != null ? Format(entry.GetValue(firstRules)) : null;

                    if (first != null && first != Format(entry.GetValue(rules)))
                        text.Append(" (The first game: ").Append(first).Append(".)");

                    text.Append('\n');
                }

                text.Append("  \"").Append(entry.Key).Append("\": ").Append(Format(entry.GetValue(rules)));

                if (at < entries.Count - 1)
                    text.Append(',');

                text.Append('\n');
            }

            return text.Append("}\n").ToString();
        }

        private static string Format(object value)
        {
            if (value is bool flag)
                return flag ? "true" : "false";

            if (value is int[] table)
            {
                StringBuilder text = new StringBuilder("[");

                for (int at = 0; at < table.Length; at++)
                {
                    if (at > 0)
                        text.Append(", ");

                    text.Append(table[at].ToString(CultureInfo.InvariantCulture));
                }

                return text.Append(']').ToString();
            }

            return ((int)value).ToString(CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------- The parser

        /// <summary>A number with a fraction or an exponent - read, but no rule takes it.</summary>
        private sealed class NotWhole
        {
        }

        /// <summary>
        /// One JSON object of the shape a rule file has. Values come out as long (a whole number),
        /// NotWhole, bool, string, null or List&lt;object&gt;; a nested object is read and handed on
        /// as a dictionary only so that it can be reported as the wrong kind. Errors name the line.
        /// </summary>
        private sealed class Parser
        {
            private readonly string _text;

            private int _at;

            public Parser(string text)
            {
                _text = text;
            }

            public List<KeyValuePair<string, object?>> ReadObject()
            {
                Skip();

                // A byte order mark is no error.
                if (_at < _text.Length && _text[_at] == '﻿')
                {
                    _at++;
                    Skip();
                }

                List<KeyValuePair<string, object?>> pairs = Object();

                Skip();

                if (_at < _text.Length)
                    throw Error("unexpected text after the closing }");

                return pairs;
            }

            private List<KeyValuePair<string, object?>> Object()
            {
                Expect('{');

                List<KeyValuePair<string, object?>> pairs = new List<KeyValuePair<string, object?>>();

                while (true)
                {
                    Skip();

                    if (Peek() == '}')
                    {
                        _at++;

                        return pairs;
                    }

                    if (Peek() != '"')
                        throw Error("expected a key in double quotes or }");

                    string key = String();

                    Skip();
                    Expect(':');
                    Skip();

                    pairs.Add(new KeyValuePair<string, object?>(key, Value()));

                    Skip();

                    if (Peek() == ',')
                    {
                        _at++;

                        continue;
                    }

                    if (Peek() != '}')
                        throw Error("expected , or } after the value of " + key);
                }
            }

            private object? Value()
            {
                char at = Peek();

                switch (at)
                {
                    case '"':
                        return String();

                    case '[':
                        return List();

                    case '{':
                        return Object();

                    case 't':
                        Word("true");

                        return true;

                    case 'f':
                        Word("false");

                        return false;

                    case 'n':
                        Word("null");

                        return null;
                }

                if (at == '-' || (at >= '0' && at <= '9'))
                    return Number();

                throw Error("expected a value");
            }

            private List<object?> List()
            {
                Expect('[');

                List<object?> items = new List<object?>();

                while (true)
                {
                    Skip();

                    if (Peek() == ']')
                    {
                        _at++;

                        return items;
                    }

                    items.Add(Value());
                    Skip();

                    if (Peek() == ',')
                    {
                        _at++;

                        continue;
                    }

                    if (Peek() != ']')
                        throw Error("expected , or ] in a list");
                }
            }

            private object Number()
            {
                int start = _at;

                if (Peek() == '-')
                    _at++;

                while (_at < _text.Length && char.IsDigit(_text[_at]))
                    _at++;

                bool whole = true;

                while (_at < _text.Length && (_text[_at] == '.' || _text[_at] == 'e' || _text[_at] == 'E'
                    || _text[_at] == '+' || _text[_at] == '-' || char.IsDigit(_text[_at])))
                {
                    whole = false;
                    _at++;
                }

                string number = _text.Substring(start, _at - start);

                if (number == "-")
                    throw Error("expected a number");

                if (!whole)
                    return new NotWhole();

                // Too long for a long is out of any rule's range as well.
                return long.TryParse(number, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long value)
                    ? value
                    : (object)(number[0] == '-' ? long.MinValue : long.MaxValue);
            }

            private string String()
            {
                Expect('"');

                StringBuilder text = new StringBuilder();

                while (true)
                {
                    if (_at >= _text.Length || _text[_at] == '\n')
                        throw Error("a text in double quotes is not closed");

                    char at = _text[_at++];

                    if (at == '"')
                        return text.ToString();

                    if (at != '\\')
                    {
                        text.Append(at);

                        continue;
                    }

                    if (_at >= _text.Length)
                        throw Error("a text in double quotes is not closed");

                    char escaped = _text[_at++];

                    switch (escaped)
                    {
                        case 'n': text.Append('\n'); break;
                        case 't': text.Append('\t'); break;
                        case 'r': text.Append('\r'); break;
                        case 'b': text.Append('\b'); break;
                        case 'f': text.Append('\f'); break;

                        case 'u':
                            if (_at + 4 > _text.Length
                                || !int.TryParse(_text.Substring(_at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                                throw Error("a \\u escape wants four hexadecimal digits");

                            text.Append((char)code);
                            _at += 4;
                            break;

                        default: text.Append(escaped); break;
                    }
                }
            }

            private void Word(string word)
            {
                if (string.CompareOrdinal(_text, _at, word, 0, word.Length) != 0)
                    throw Error("expected a value");

                _at += word.Length;
            }

            private void Expect(char wanted)
            {
                if (Peek() != wanted)
                    throw Error("expected " + wanted);

                _at++;
            }

            private char Peek()
            {
                return _at < _text.Length ? _text[_at] : '\0';
            }

            /// <summary>White space and comments.</summary>
            private void Skip()
            {
                while (_at < _text.Length)
                {
                    char at = _text[_at];

                    if (char.IsWhiteSpace(at))
                    {
                        _at++;

                        continue;
                    }

                    if (at == '/' && _at + 1 < _text.Length && _text[_at + 1] == '/')
                    {
                        while (_at < _text.Length && _text[_at] != '\n')
                            _at++;

                        continue;
                    }

                    if (at == '/' && _at + 1 < _text.Length && _text[_at + 1] == '*')
                    {
                        int end = _text.IndexOf("*/", _at + 2, StringComparison.Ordinal);

                        if (end < 0)
                            throw Error("a /* comment is not closed");

                        _at = end + 2;

                        continue;
                    }

                    return;
                }
            }

            private FormatException Error(string what)
            {
                int line = 1;

                for (int at = 0; at < _at && at < _text.Length; at++)
                {
                    if (_text[at] == '\n')
                        line++;
                }

                return new FormatException(_at >= _text.Length
                    ? "the file ends too early (" + what + ")"
                    : "line " + line.ToString(CultureInfo.InvariantCulture) + ": " + what);
            }
        }
    }

    /// <summary>What applying a rules.json found (UWRulesJson.Apply, UWGameSession.RulesReport).</summary>
    public sealed class UWRulesReport
    {
        /// <summary>The file's path, or what the text was called.</summary>
        public string? Source;

        /// <summary>False: there was no file, the original's rules stand.</summary>
        public bool Found;

        /// <summary>Why nothing of the file was taken (not readable, no JSON); null when it was read.</summary>
        public string? Error;

        /// <summary>The keys taken, in the file's order.</summary>
        public readonly List<string> Applied = new List<string>();

        /// <summary>The keys skipped or doubtful, each with the reason, in the file's order.</summary>
        public readonly List<string> Problems = new List<string>();

        public bool HasProblems => Error != null || Problems.Count > 0;

        /// <summary>One line for the log and the debug panel.</summary>
        public string Summary
        {
            get
            {
                if (!Found)
                    return "the original's rules (no " + UWRulesJson.FileName + ")";

                if (Error != null)
                    return UWRulesJson.FileName + " not used, the original's rules: " + Error;

                string text = UWRulesJson.FileName + ": " + Applied.Count + (Applied.Count == 1 ? " rule" : " rules") + " taken";

                return Problems.Count == 0 ? text : text + ", " + Problems.Count + (Problems.Count == 1 ? " problem" : " problems");
            }
        }
    }
}
