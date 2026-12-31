#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A SMALL JSON READER for the files mods bring (mod.json of ours and of the editor's .uwmod packages).
    /// Objects come out as Dictionary&lt;string, object&gt; (the
    /// keys as written, the last of a repeated key), arrays as List&lt;object&gt;, numbers as double, then
    /// string, bool and null. A byte order mark is skipped; an error names the line. The rule set keeps its
    /// own reader (UWRulesJson), which reports a rule file's mistakes key by key.
    /// </summary>
    public static class UWJsonReader
    {
        /// <summary>The value of a JSON text; throws FormatException where it is not JSON.</summary>
        public static object? Parse(string text)
        {
            Reader reader = new Reader(text);

            return reader.ReadDocument();
        }

        /// <summary>The object of a JSON text, or null with the reason where it is not JSON or not an object.</summary>
        public static Dictionary<string, object?>? TryParseObject(string text, out string? error)
        {
            error = null;

            try
            {
                if (Parse(text) is Dictionary<string, object?> jsonObject)
                    return jsonObject;

                error = "not a JSON object";
            }
            catch (FormatException exception)
            {
                error = exception.Message;
            }

            return null;
        }

        // ------------------------------------------------- Reading values out

        public static string? GetString(Dictionary<string, object?> jsonObject, string key)
        {
            return jsonObject.TryGetValue(key, out object? value) ? value as string : null;
        }

        public static List<object?>? GetList(Dictionary<string, object?> jsonObject, string key)
        {
            return jsonObject != null && jsonObject.TryGetValue(key, out object? value) ? value as List<object?> : null;
        }

        public static Dictionary<string, object?>? GetObject(Dictionary<string, object?> jsonObject, string key)
        {
            return jsonObject != null && jsonObject.TryGetValue(key, out object? value) ? value as Dictionary<string, object?> : null;
        }

        /// <summary>A number, or fallback where there is none.</summary>
        public static double GetNumber(Dictionary<string, object?> jsonObject, string key, double fallback)
        {
            return jsonObject.TryGetValue(key, out object? raw) && raw is double value ? value : fallback;
        }

        /// <summary>The strings of a list (others left out), or of a single string; empty where there is none.</summary>
        public static List<string> GetStrings(Dictionary<string, object?> jsonObject, string key)
        {
            List<string> result = new List<string>();

            if (!jsonObject.TryGetValue(key, out object? value))
                return result;

            if (value is string one)
                result.Add(one);
            else if (value is List<object?> list)
            {
                foreach (object? item in list)
                {
                    if (item is string text)
                        result.Add(text);
                }
            }

            return result;
        }

        // ------------------------------------------------- The reader

        private sealed class Reader
        {
            private readonly string _text;

            private int _at;

            public Reader(string text)
            {
                _text = text;
            }

            public object? ReadDocument()
            {
                if (_at < _text.Length && _text[_at] == '﻿')
                    _at++;

                Skip();

                object? value = Value();

                Skip();

                if (_at < _text.Length)
                    throw Error("unexpected text after the value");

                return value;
            }

            private object? Value()
            {
                Skip();

                if (_at >= _text.Length)
                    throw Error("unexpected end");

                char ch = _text[_at];

                switch (ch)
                {
                    case '{':
                        return Object();

                    case '[':
                        return Array();

                    case '"':
                        return String();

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

                if (ch == '-' || (ch >= '0' && ch <= '9'))
                    return Number();

                throw Error("unexpected '" + ch + "'");
            }

            private Dictionary<string, object?> Object()
            {
                _at++;

                Dictionary<string, object?> jsonObject = new Dictionary<string, object?>();

                Skip();

                if (Peek() == '}')
                {
                    _at++;

                    return jsonObject;
                }

                while (true)
                {
                    Skip();

                    if (Peek() != '"')
                        throw Error("expected a key in double quotes");

                    string key = String();

                    Skip();

                    if (Peek() != ':')
                        throw Error("expected ':'");

                    _at++;
                    jsonObject[key] = Value();
                    Skip();

                    char next = Peek();

                    _at++;

                    if (next == '}')
                        return jsonObject;

                    if (next != ',')
                        throw Error("expected ',' or '}'");
                }
            }

            private List<object?> Array()
            {
                _at++;

                List<object?> list = new List<object?>();

                Skip();

                if (Peek() == ']')
                {
                    _at++;

                    return list;
                }

                while (true)
                {
                    list.Add(Value());
                    Skip();

                    char next = Peek();

                    _at++;

                    if (next == ']')
                        return list;

                    if (next != ',')
                        throw Error("expected ',' or ']'");
                }
            }

            private string String()
            {
                _at++;

                StringBuilder text = new StringBuilder();

                while (true)
                {
                    if (_at >= _text.Length)
                        throw Error("a string without its closing quote");

                    char ch = _text[_at++];

                    if (ch == '"')
                        return text.ToString();

                    if (ch != '\\')
                    {
                        text.Append(ch);
                        continue;
                    }

                    if (_at >= _text.Length)
                        throw Error("a string without its closing quote");

                    char escape = _text[_at++];

                    switch (escape)
                    {
                        case '"': text.Append('"'); break;
                        case '\\': text.Append('\\'); break;
                        case '/': text.Append('/'); break;
                        case 'b': text.Append('\b'); break;
                        case 'f': text.Append('\f'); break;
                        case 'n': text.Append('\n'); break;
                        case 'r': text.Append('\r'); break;
                        case 't': text.Append('\t'); break;

                        case 'u':
                            if (_at + 4 > _text.Length
                                || !int.TryParse(_text.Substring(_at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                                throw Error("a bad \\u escape");

                            text.Append((char)code);
                            _at += 4;
                            break;

                        default:
                            throw Error("a bad escape \\" + escape);
                    }
                }
            }

            private double Number()
            {
                int start = _at;

                while (_at < _text.Length && "+-0123456789.eE".IndexOf(_text[_at]) >= 0)
                    _at++;

                if (!double.TryParse(_text.Substring(start, _at - start), NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                    throw Error("a bad number");

                return value;
            }

            private void Word(string word)
            {
                if (string.CompareOrdinal(_text, _at, word, 0, word.Length) != 0)
                    throw Error("expected " + word);

                _at += word.Length;
            }

            private void Skip()
            {
                while (_at < _text.Length && char.IsWhiteSpace(_text[_at]))
                    _at++;
            }

            private char Peek()
            {
                return _at < _text.Length ? _text[_at] : '\0';
            }

            private FormatException Error(string what)
            {
                int line = 1;

                for (int i = 0; i < _at && i < _text.Length; i++)
                {
                    if (_text[i] == '\n')
                        line++;
                }

                return new FormatException("line " + line + ": " + what);
            }
        }
    }
}
