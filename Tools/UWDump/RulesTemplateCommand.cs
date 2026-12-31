using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>The rule set's template and the constant inventory - neither needs game data, so both
    /// skip the load.</summary>
    public static partial class Program
    {
        /// <summary>
        /// THE RULE SET'S TEMPLATE: every key of UWRules at the
        /// original's value, each with its one-line meaning as a comment above it - a valid
        /// rules.json as it stands (UWRulesJson reads the comments), generated from the defaults so
        /// it cannot drift from the code. A filter keeps the keys that contain it
        /// (rules-template magic.). --game uw2 writes the second game's set (its profile's
        /// CreateOriginalRules) with the note that not every key reaches it yet.
        /// </summary>
        private static int PrintRulesTemplate(DumpContext context, List<string> args)
        {
            string filter = args.Count > 0 ? args[0] : null;
            string template = UWRulesJson.Write(UWRules.CreateOriginal(context.Game), true, context.Game.Game);

            if (filter != null)
            {
                // The same file with only the matching keys (each with its comment line above it); the
                // last kept line loses its comma.
                string[] lines = template.Split('\n');
                List<string> kept = new List<string>();

                for (int at = 0; at < lines.Length; at++)
                {
                    string line = lines[at];

                    if (line.StartsWith("  \"", StringComparison.Ordinal))
                    {
                        if (line.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            kept.Add(lines[at - 1]);
                            kept.Add(line.TrimEnd(','));
                        }

                        continue;
                    }

                    if (!line.StartsWith("  //", StringComparison.Ordinal))
                        kept.Add(line);
                }

                for (int at = 0; at < kept.Count; at++)
                {
                    if (kept[at].StartsWith("  \"", StringComparison.Ordinal) && at + 2 < kept.Count
                        && kept[at + 2].StartsWith("  \"", StringComparison.Ordinal))
                        kept[at] += ",";
                }

                template = string.Join("\n", kept);
            }

            WriteRaw(template);

            return 0;
        }

        /// <summary>
        /// Every constant and table of the engine-free layer as "Type.Name = value", sorted - the
        /// inventory the rule set is cut from domain by domain: about
        /// 300 of them are gameplay numbers that become rules, the rest are file-format facts that
        /// stay. It is the self-check's constant pin (Pins/rule-constants.txt) byte for byte.
        /// A filter keeps the lines whose name contains it
        /// (constants UWSkillCheck).
        /// </summary>
        private static int PrintConstants(DumpContext context, List<string> args)
        {
            string filter = args.Count > 0 ? args[0] : null;
            SortedDictionary<string, string> constants = UWConstantScan.Scan(out int skipped);
            StringBuilder text = new StringBuilder();

            foreach (KeyValuePair<string, string> entry in constants)
            {
                if (filter != null && entry.Key.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                text.Append(entry.Key).Append(" = ").Append(entry.Value).Append('\n');
            }

            WriteRaw(text.ToString());

            if (skipped > 0)
                Console.Error.WriteLine(skipped + " type(s) could not be reflected.");

            return skipped == 0 ? 0 : 5;
        }

        /// <summary>Raw bytes, so the text is the pin's to the byte (no CRLF, no code page).</summary>
        private static void WriteRaw(string text)
        {
            byte[] bytes = new UTF8Encoding(false).GetBytes(text);

            using (Stream stdout = Console.OpenStandardOutput())
                stdout.Write(bytes, 0, bytes.Length);
        }
    }
}
