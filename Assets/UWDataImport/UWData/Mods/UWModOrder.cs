#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE LOAD ORDER AND THE MODS SWITCHED OFF (the Mods window): a file order.json in the
    /// mod folder itself, beside the mods - so it travels with a portable copy, and another program (the
    /// Underworld Editor's mod manager, if it wants) can write it without touching the port's settings:
    ///
    ///   { "order": ["pqmarine.widescreen-weapons", "my.uw1.mod"], "disabled": ["test.hello"] }
    ///
    /// The ids as the mods' mod.json name them. A mod the file does not name comes after those it names,
    /// alphabetically by id, and is on - active when installed. A mod still comes after
    /// what it requires, whatever the order says. No file, or one that cannot be read: every mod on,
    /// alphabetically (with a warning for the latter).
    /// </summary>
    public sealed class UWModOrder
    {
        public const string FileName = "order.json";

        /// <summary>The ids in the order the mods load.</summary>
        public List<string> Order { get; } = new List<string>();

        /// <summary>The ids of the mods switched off.</summary>
        public HashSet<string> Disabled { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>The order of a mod folder, empty where it has no order.json; warning says why one was not read.</summary>
        public static UWModOrder Read(string folder, out string? warning)
        {
            warning = null;

            UWModOrder order = new UWModOrder();
            string? file = string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, FileName);

            if (file == null || !File.Exists(file))
                return order;

            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                warning = FileName + ": " + error.Message + " - every mod on, alphabetically";

                return order;
            }

            Dictionary<string, object?>? json = UWJsonReader.TryParseObject(text, out string? parseError);

            if (json == null)
            {
                warning = FileName + ": " + parseError + " - every mod on, alphabetically";

                return order;
            }

            foreach (string id in UWJsonReader.GetStrings(json, "order"))
            {
                if (!order.Order.Contains(id))
                    order.Order.Add(id);
            }

            foreach (string id in UWJsonReader.GetStrings(json, "disabled"))
                order.Disabled.Add(id);

            return order;
        }

        /// <summary>Writes order.json into the folder (made where it is missing); the error, or null.</summary>
        public string? Write(string folder)
        {
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, FileName), ToJson(), new UTF8Encoding(false));

                return null;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                return error.Message;
            }
        }

        /// <summary>The file's text: one id a line, the switched-off ones sorted.</summary>
        public string ToJson()
        {
            StringBuilder json = new StringBuilder();
            List<string> disabled = new List<string>(Disabled);

            disabled.Sort(StringComparer.Ordinal);
            json.Append("{\n  \"order\": [");
            List(json, Order);
            json.Append("],\n  \"disabled\": [");
            List(json, disabled);
            json.Append("]\n}\n");

            return json.ToString();
        }

        private static void List(StringBuilder json, List<string> ids)
        {
            for (int at = 0; at < ids.Count; at++)
                json.Append(at == 0 ? "\n    \"" : ",\n    \"").Append(ids[at].Replace("\\", "\\\\").Replace("\"", "\\\"")).Append('"');

            if (ids.Count > 0)
                json.Append("\n  ");
        }

        /// <summary>Where an id stands: its place in Order, or after every named one.</summary>
        public int Rank(string id)
        {
            int at = Order.IndexOf(id);

            return at >= 0 ? at : int.MaxValue;
        }

        /// <summary>Sorts ids as the file orders them, the ones it does not name after them alphabetically.</summary>
        public int Compare(string a, string b)
        {
            int byRank = Rank(a).CompareTo(Rank(b));

            return byRank != 0 ? byRank : string.CompareOrdinal(a, b);
        }
    }
}
