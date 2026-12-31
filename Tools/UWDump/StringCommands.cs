using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>The string commands: one block, a search over all, and the lossless export.</summary>
    public static partial class Program
    {
        private static int PrintStrings(DumpContext context, List<string> args)
        {
            if (args.Count < 1 || !Parse(args[0], out int blockNumber))
            {
                Console.Error.WriteLine("Which block? For example: uwdump strings <path> 1");

                return 1;
            }

            if (!context.Strings.Blocks.TryGetValue(blockNumber, out UWStringBlock block) || block.Strings == null)
            {
                Console.Error.WriteLine("Block " + blockNumber + " does not exist.");

                return 4;
            }

            int from = Argument(args, 1, 0);
            int count = Argument(args, 2, block.Strings.Count);

            for (int at = Math.Max(0, from); at < block.Strings.Count && at < from + count; at++)
                Console.WriteLine(string.Format("[{0}:{1}] {2}", blockNumber, at, OneLine(block.Strings[at])));

            return 0;
        }

        private static int FindString(DumpContext context, List<string> args)
        {
            if (args.Count < 1)
            {
                Console.Error.WriteLine("What should be searched for? For example: uwdump find <path> lockpick");

                return 1;
            }

            string needle = string.Join(" ", args);
            int hits = 0;

            foreach (KeyValuePair<int, UWStringBlock> pair in context.Strings.Blocks)
            {
                List<string> strings = pair.Value == null ? null : pair.Value.Strings;

                for (int at = 0; strings != null && at < strings.Count; at++)
                {
                    if (strings[at] == null
                        || strings[at].IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    Console.WriteLine(string.Format("[{0}:{1}] {2}", pair.Key, at, OneLine(strings[at])));
                    hits++;
                }
            }

            Console.WriteLine(hits + " hits.");

            return 0;
        }

        // ------------------------------------------------------------------ export

        /// <summary>
        /// EVERY STRING of STRINGS.PAK, one line each, LOSSLESS: "BBBB:NNN = text" with the block
        /// in hex and the index as our parsed lists count it (the project's usual +1 against the
        /// game's numbering), UTF-8. The fork-compatible TSV of strings-template (UWGameTextPack)
        /// is the translation overlay's format; this is the lossless dump. Line breaks, backslashes, other control characters and
        /// a space at either end are escaped, so every line stands alone, survives an editor that
        /// trims lines, and reads back to exactly the original text; the command reads its own
        /// output back and says so.
        ///
        /// The output is the original game's text: it goes to a file of the user's choosing and
        /// is never committed.
        /// </summary>
        private static int ExportStrings(DumpContext context, List<string> args)
        {
            string outputPath = TakeOption(args, "--out");

            List<int> blocks = new List<int>(context.Data.GameData.Strings.Blocks.Keys);
            blocks.Sort();

            StringBuilder builder = new StringBuilder();
            int total = 0;

            foreach (int block in blocks)
                total += Strings(context, block).Count;

            builder.Append("# Ultima Underworld strings (STRINGS.PAK), written by uwdump strings-export.\n");
            builder.Append("# One line per string: BBBB:NNN = text - the block in hex, the index as Underworld Revisited counts it.\n");
            builder.Append("# Escapes: \\\\ backslash, \\n line feed, \\r carriage return, \\t tab, \\xHH any other\n");
            builder.Append("# control character and a space at the start or end. Lines starting with # are comments.\n");
            builder.Append("#\n");
            builder.Append(string.Format(CultureInfo.InvariantCulture, "# {0} blocks, {1} strings in total:\n", blocks.Count, total));

            foreach (int block in blocks)
                builder.Append(string.Format(CultureInfo.InvariantCulture, "#   block {0} (0x{0:X4}): {1} strings\n",
                    block, Strings(context, block).Count));

            foreach (int block in blocks)
            {
                List<string> strings = Strings(context, block);

                builder.Append('\n');
                builder.Append(string.Format(CultureInfo.InvariantCulture, "# block {0} (0x{0:X4}), {1} strings\n",
                    block, strings.Count));

                for (int at = 0; at < strings.Count; at++)
                    builder.Append(ExportKey(block, at)).Append(" = ").Append(Escape(strings[at])).Append('\n');
            }

            string text = builder.ToString();

            // Proof that nothing was lost: read the text back and compare every string.
            Dictionary<string, string> read = ReadExport(text);
            int differing = 0;

            foreach (int block in blocks)
            {
                List<string> strings = Strings(context, block);

                for (int at = 0; at < strings.Count; at++)
                {
                    if (!read.TryGetValue(ExportKey(block, at), out string back) || back != (strings[at] ?? string.Empty))
                        differing++;
                }
            }

            byte[] bytes = new UTF8Encoding(false).GetBytes(text);

            if (outputPath != null)
            {
                File.WriteAllBytes(outputPath, bytes);
            }
            else
            {
                using (Stream stdout = Console.OpenStandardOutput())
                    stdout.Write(bytes, 0, bytes.Length);
            }

            Console.Error.WriteLine(string.Format("{0} strings from {1} blocks{2}; read back: {3}", total, blocks.Count,
                outputPath != null ? " written to " + outputPath : string.Empty,
                differing == 0 && read.Count == total ? "every string identical" : differing + " differ"));

            return differing == 0 && read.Count == total ? 0 : 5;
        }

        private static List<string> Strings(DumpContext context, int block)
        {
            UWStringBlock stringBlock = context.Data.GameData.Strings.Blocks[block];

            return stringBlock == null || stringBlock.Strings == null ? new List<string>() : stringBlock.Strings;
        }

        private static string ExportKey(int block, int index)
        {
            return block.ToString("X4", CultureInfo.InvariantCulture) + ":" + index.ToString("D3", CultureInfo.InvariantCulture);
        }

        private static string Escape(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            StringBuilder result = new StringBuilder(text.Length + 8);

            for (int at = 0; at < text.Length; at++)
            {
                char character = text[at];

                if (character == '\\')
                    result.Append("\\\\");
                else if (character == '\n')
                    result.Append("\\n");
                else if (character == '\r')
                    result.Append("\\r");
                else if (character == '\t')
                    result.Append("\\t");
                else if (character < 0x20 || character == 0x7F || (character == ' ' && (at == 0 || at == text.Length - 1)))
                    result.Append("\\x").Append(((int)character).ToString("X2", CultureInfo.InvariantCulture));
                else
                    result.Append(character);
            }

            return result.ToString();
        }

        /// <summary>Reads an export back into key and text; it proves the export lossless.</summary>
        private static Dictionary<string, string> ReadExport(string text)
        {
            Dictionary<string, string> read = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (string rawLine in text.Split('\n'))
            {
                string line = rawLine.TrimEnd('\r');

                if (line.Length == 0 || line[0] == '#')
                    continue;

                int equals = line.IndexOf(" =", StringComparison.Ordinal);

                if (equals < 0)
                    continue;

                string value = equals + 3 <= line.Length ? line.Substring(equals + 3) : string.Empty;

                read[line.Substring(0, equals)] = Unescape(value);
            }

            return read;
        }

        private static string Unescape(string text)
        {
            StringBuilder result = new StringBuilder(text.Length);

            for (int at = 0; at < text.Length; at++)
            {
                char character = text[at];

                if (character != '\\' || at + 1 >= text.Length)
                {
                    result.Append(character);

                    continue;
                }

                char next = text[++at];

                if (next == 'n')
                    result.Append('\n');
                else if (next == 'r')
                    result.Append('\r');
                else if (next == 't')
                    result.Append('\t');
                else if (next == 'x' && at + 2 < text.Length
                    && int.TryParse(text.Substring(at + 1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                {
                    result.Append((char)code);
                    at += 2;
                }
                else
                {
                    result.Append(next);
                }
            }

            return result.ToString();
        }
    }
}
