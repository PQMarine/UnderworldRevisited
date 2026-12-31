using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// settings.json as JsonUtility reads and writes it, without Unity - for the self-check only
    /// (the game itself uses JsonUtility). Reading: keys map to the table's entries by name,
    /// unknown keys are skipped, a missing key keeps UWUserData's initializer. Writing: every
    /// entry in the table's order, pretty printed with four spaces, no newline at the end, floats
    /// as the shortest form of their double without an exponent and with ".0" when whole, texts
    /// with \" and \\ escaped and other letters as they are, a missing text as "", an empty list
    /// as []. Control characters in a text are escaped as JSON has them; no fixture has one, so
    /// that part is not tied to JsonUtility.
    /// </summary>
    internal static class UWSettingsJson
    {
        public static UWUserData Read(string json)
        {
            int at = 0;
            object value = ParseValue(json, ref at);

            if (!(value is List<KeyValuePair<string, object>> jsonObject))
                throw new FormatException("not a JSON object");

            UWUserData data = new UWUserData();

            foreach (KeyValuePair<string, object> pair in jsonObject)
            {
                UWSettingDef def = UWUserSettingsTable.Find(pair.Key);

                if (def == null)
                    continue;

                switch (def)
                {
                    case UWBoolSettingDef _:
                        def.SetRaw(data, (bool)pair.Value);
                        break;

                    case UWIntSettingDef _:
                        def.SetRaw(data, int.Parse((string)((NumberToken)pair.Value).Text, CultureInfo.InvariantCulture));
                        break;

                    case UWFloatSettingDef _:
                        def.SetRaw(data, float.Parse(((NumberToken)pair.Value).Text, CultureInfo.InvariantCulture));
                        break;

                    case UWTextSettingDef _:
                        def.SetRaw(data, pair.Value as string ?? string.Empty);
                        break;

                    case UWListSettingDef _:
                        List<string> items = new List<string>();

                        foreach (object item in (List<object>)pair.Value)
                            items.Add((string)item);

                        def.SetRaw(data, items);
                        break;
                }
            }

            return data;
        }

        public static string Write(UWUserData data)
        {
            StringBuilder text = new StringBuilder();

            text.Append("{\n");

            UWSettingDef[] defs = UWUserSettingsTable.All;

            for (int at = 0; at < defs.Length; at++)
            {
                text.Append("    \"").Append(defs[at].Key).Append("\": ");
                WriteValue(text, defs[at].RawOf(data), defs[at]);

                if (at < defs.Length - 1)
                    text.Append(',');

                text.Append('\n');
            }

            text.Append('}');

            return text.ToString();
        }

        private static void WriteValue(StringBuilder text, object value, UWSettingDef def)
        {
            switch (def)
            {
                case UWBoolSettingDef _:
                    text.Append((bool)value ? "true" : "false");
                    break;

                case UWIntSettingDef _:
                    text.Append(((int)value).ToString(CultureInfo.InvariantCulture));
                    break;

                case UWFloatSettingDef _:
                    text.Append(FormatFloat((float)value));
                    break;

                case UWTextSettingDef _:
                    WriteString(text, (string)value ?? string.Empty);
                    break;

                case UWListSettingDef _:
                    List<string> items = (List<string>)value;

                    if (items == null || items.Count == 0)
                    {
                        text.Append("[]");
                        break;
                    }

                    text.Append("[\n");

                    for (int at = 0; at < items.Count; at++)
                    {
                        text.Append("        ");
                        WriteString(text, items[at] ?? string.Empty);

                        if (at < items.Count - 1)
                            text.Append(',');

                        text.Append('\n');
                    }

                    text.Append("    ]");
                    break;
            }
        }

        /// <summary>A float as JsonUtility writes it: its double in the shortest form that reads
        /// back, never with an exponent (1E-05f is 0.000009999999747378752), ".0" when whole.</summary>
        public static string FormatFloat(float value)
        {
            string text = ((double)value).ToString("R", CultureInfo.InvariantCulture);
            int exponent = text.IndexOfAny(new[] { 'E', 'e' });

            if (exponent >= 0)
            {
                bool negative = text.StartsWith("-", StringComparison.Ordinal);
                string mantissa = text.Substring(negative ? 1 : 0, exponent - (negative ? 1 : 0));
                int power = int.Parse(text.Substring(exponent + 1), CultureInfo.InvariantCulture);
                int point = mantissa.IndexOf('.');
                string digits = mantissa.Replace(".", string.Empty);
                int pointAt = (point < 0 ? mantissa.Length : point) + power;

                if (pointAt <= 0)
                    text = "0." + new string('0', -pointAt) + digits;
                else if (pointAt >= digits.Length)
                    text = digits + new string('0', pointAt - digits.Length);
                else
                    text = digits.Substring(0, pointAt) + "." + digits.Substring(pointAt);

                if (negative)
                    text = "-" + text;
            }

            if (text.IndexOf('.') < 0 && text.IndexOf('N') < 0 && text.IndexOf('I') < 0)
                text += ".0";

            return text;
        }

        private static void WriteString(StringBuilder text, string value)
        {
            text.Append('"');

            foreach (char ch in value)
            {
                switch (ch)
                {
                    case '"': text.Append("\\\""); break;
                    case '\\': text.Append("\\\\"); break;
                    case '\n': text.Append("\\n"); break;
                    case '\r': text.Append("\\r"); break;
                    case '\t': text.Append("\\t"); break;
                    case '\b': text.Append("\\b"); break;
                    case '\f': text.Append("\\f"); break;

                    default:
                        if (ch < ' ')
                            text.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            text.Append(ch);

                        break;
                }
            }

            text.Append('"');
        }

        /// <summary>A number as it stood in the file, read by the field's type.</summary>
        private sealed class NumberToken
        {
            public string Text;
        }

        private static object ParseValue(string json, ref int at)
        {
            SkipSpace(json, ref at);

            if (at >= json.Length)
                throw new FormatException("unexpected end");

            char ch = json[at];

            if (ch == '{')
            {
                List<KeyValuePair<string, object>> pairs = new List<KeyValuePair<string, object>>();

                at++;
                SkipSpace(json, ref at);

                if (json[at] == '}')
                {
                    at++;

                    return pairs;
                }

                while (true)
                {
                    SkipSpace(json, ref at);

                    string key = ParseString(json, ref at);

                    SkipSpace(json, ref at);
                    Expect(json, ref at, ':');

                    object value = ParseValue(json, ref at);

                    pairs.Add(new KeyValuePair<string, object>(key, value));
                    SkipSpace(json, ref at);

                    if (json[at] == ',')
                    {
                        at++;
                        continue;
                    }

                    Expect(json, ref at, '}');

                    return pairs;
                }
            }

            if (ch == '[')
            {
                List<object> items = new List<object>();

                at++;
                SkipSpace(json, ref at);

                if (json[at] == ']')
                {
                    at++;

                    return items;
                }

                while (true)
                {
                    items.Add(ParseValue(json, ref at));
                    SkipSpace(json, ref at);

                    if (json[at] == ',')
                    {
                        at++;
                        continue;
                    }

                    Expect(json, ref at, ']');

                    return items;
                }
            }

            if (ch == '"')
                return ParseString(json, ref at);

            if (string.CompareOrdinal(json, at, "true", 0, 4) == 0)
            {
                at += 4;

                return true;
            }

            if (string.CompareOrdinal(json, at, "false", 0, 5) == 0)
            {
                at += 5;

                return false;
            }

            if (string.CompareOrdinal(json, at, "null", 0, 4) == 0)
            {
                at += 4;

                return null;
            }

            int start = at;

            while (at < json.Length && "+-0123456789.eE".IndexOf(json[at]) >= 0)
                at++;

            if (at == start)
                throw new FormatException("unexpected '" + ch + "' at " + at);

            return new NumberToken { Text = json.Substring(start, at - start) };
        }

        private static string ParseString(string json, ref int at)
        {
            Expect(json, ref at, '"');

            StringBuilder text = new StringBuilder();

            while (json[at] != '"')
            {
                char ch = json[at++];

                if (ch != '\\')
                {
                    text.Append(ch);
                    continue;
                }

                char escape = json[at++];

                switch (escape)
                {
                    case 'n': text.Append('\n'); break;
                    case 'r': text.Append('\r'); break;
                    case 't': text.Append('\t'); break;
                    case 'b': text.Append('\b'); break;
                    case 'f': text.Append('\f'); break;

                    case 'u':
                        text.Append((char)int.Parse(json.Substring(at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        at += 4;
                        break;

                    default:
                        text.Append(escape);
                        break;
                }
            }

            at++;

            return text.ToString();
        }

        private static void SkipSpace(string json, ref int at)
        {
            while (at < json.Length && char.IsWhiteSpace(json[at]))
                at++;
        }

        private static void Expect(string json, ref int at, char wanted)
        {
            if (at >= json.Length || json[at] != wanted)
                throw new FormatException("expected '" + wanted + "' at " + at);

            at++;
        }
    }
}
