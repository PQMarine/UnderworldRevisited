using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// EVERY CONSTANT of the engine-free layer by name and value: the const fields and the static
    /// readonly scalars and primitive arrays (the tables), and all of UWClassicLayout. The same
    /// scan as the self-check's constant pin (Pins/rule-constants.txt, CheckConstants in PinChecks.cs),
    /// shared here so `uwdump constants` prints exactly that list; the pin check uses it too,
    /// so the two lists cannot drift apart.
    ///
    /// It is the inventory the rule set (UWRules) is cut from
    /// domain by domain; `uwdump rules-template` prints the rule set itself.
    /// </summary>
    internal static class UWConstantScan
    {
        /// <summary>Name to value, sorted ordinally; typesSkipped counts the types that could
        /// not be reflected.</summary>
        public static SortedDictionary<string, string> Scan(out int typesSkipped)
        {
            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);

            typesSkipped = 0;

            foreach (Type type in typeof(DataImport).Assembly.GetTypes())
            {
                FieldInfo[] fields;

                try
                {
                    fields = type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly);
                }
                catch
                {
                    typesSkipped++;

                    continue;
                }

                foreach (FieldInfo field in fields)
                {
                    string name = TypeName(type) + "." + field.Name;

                    try
                    {
                        if (field.IsLiteral)
                            now[name] = Format(field.GetRawConstantValue());
                        else if (field.IsInitOnly && (IsPinnable(field.FieldType) || IsLayoutTable(type)))
                            now[name] = Format(field.GetValue(null));
                    }
                    catch (Exception exception)
                    {
                        now[name] = "<unreadable: " + exception.GetType().Name + ">";
                    }
                }
            }

            return now;
        }

        public static string TypeName(Type type)
        {
            if (type.DeclaringType != null)
                return TypeName(type.DeclaringType) + "." + type.Name;

            return type.Name;
        }

        /// <summary>UWClassicLayout is the classic screen's pixel home: all
        /// of it is listed, its rectangles, colours and point tables too.</summary>
        private static bool IsLayoutTable(Type type)
        {
            return type.DeclaringType == typeof(UWClassicLayout) || type.DeclaringType == typeof(UWClassicLayoutUw2);
        }

        private static bool IsPinnable(Type type)
        {
            if (type.IsArray)
            {
                Type element = type.GetElementType();

                return element != null && (element.IsPrimitive || element == typeof(string) || element.IsEnum)
                    || (element != null && element.IsArray && IsPinnable(element));
            }

            return type.IsPrimitive || type == typeof(string) || type == typeof(decimal) || type.IsEnum;
        }

        public static string Format(object value)
        {
            if (value == null)
                return "null";

            if (value is string text)
                return "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"";

            if (value is float floatValue)
                return floatValue.ToString("R", CultureInfo.InvariantCulture) + "f";

            if (value is double doubleValue)
                return doubleValue.ToString("R", CultureInfo.InvariantCulture) + "d";

            if (value is char charValue)
                return "'" + charValue + "'";

            if (value is Array array)
            {
                // Rows flattened; a two-dimensional table prints as one row (its shape is in the
                // length).
                StringBuilder builder = new StringBuilder("[");
                bool first = true;

                foreach (object element in array)
                {
                    if (!first)
                        builder.Append(", ");

                    first = false;
                    builder.Append(Format(element));
                }

                return builder.Append("]").ToString();
            }

            if (value is IFormattable formattable)
                return formattable.ToString(null, CultureInfo.InvariantCulture);

            // A struct of the layout table (UWRectInt, UWColor32): its public fields by name. A
            // value tuple prints itself.
            Type valueType = value.GetType();

            if (valueType.IsValueType && !valueType.IsPrimitive && !valueType.IsEnum
                && !valueType.FullName.StartsWith("System.ValueTuple", StringComparison.Ordinal))
            {
                StringBuilder builder = new StringBuilder("{");
                bool first = true;

                foreach (FieldInfo field in valueType.GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (!first)
                        builder.Append(", ");

                    first = false;
                    builder.Append(field.Name).Append('=').Append(Format(field.GetValue(value)));
                }

                return builder.Append("}").ToString();
            }

            return value.ToString();
        }
    }
}
