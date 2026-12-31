#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A GAME-TEXT PACK: the game's own strings of a language, laid over the English ones of the player's
    /// STRINGS.PAK right after they are read (UWGameData). An entry the pack does not hold stays
    /// English; the numbers stay as they are, so the conversations, the traps, the shrines and the
    /// cutscenes find their texts where they always did.
    ///
    /// THE FILE, Languages/&lt;code&gt;.strings.tsv beside the game (UWLanguage; FileSuffix) - the second
    /// game's Languages/UW2/&lt;code&gt;.strings.tsv (PathOf) - is the format of the higesho fork's
    /// Localization/ja.tsv, so a translation made for it runs as it is:
    ///   - UTF-8, a byte order mark allowed; one string per line: the block, a TAB, the index, a
    ///     TAB, the text. Block and index in decimal, as the port numbers them: the index of the
    ///     parsed list (UWStringBlock), where 1 is a block's first string and 0 the empty slot.
    ///   - Empty lines, lines of blanks and lines starting with # are skipped.
    ///   - An empty text keeps the English (the fork's validator refuses one; its loader would have
    ///     blanked the string), and so does a line of block and index alone - an editor that trims
    ///     the ends of lines takes the TAB before an empty text.
    ///   - In the text \n is a line break - the one escape the fork knows. Here \t (a TAB), \r and
    ///     \\ (a backslash) are read too; every other backslash stays, as the game's own codes need
    ///     (\m, \p, \0 in the conversations and the save messages). The English holds no backslash
    ///     before n, r, t or a backslash, so the two readers read every real file alike.
    ///   - A line that is not block, index and text, or names a string the player's STRINGS.PAK
    ///     does not have, is skipped and reported; two lines for one string: the later counts.
    /// Nothing in a pack can make the game fail.
    ///
    /// THE ORIGINAL'S TEXT IS NEVER SHIPPED: a translator starts from a template made of their
    /// own STRINGS.PAK (Template, `uwdump strings-template`), and `uwdump validate-tsv` checks a
    /// pack against it (Validate: the conversation VM's placeholders, the game's backslash codes,
    /// the line breaks).
    ///
    /// THE CHECKSUM OF THE ENGLISH: a line "#@ 1a2b3c4d" right before an entry names the
    /// English the entry translates by a short checksum of it (ChecksumOf: FNV-1a over its UTF-8, eight hex digits,
    /// from which the text cannot be read back). The game lays the entry over only where the English it has
    /// is that one - so a mod or another release of the game that changed the line shows its own English instead
    /// of a translation of something else - and keeps the English otherwise (Mismatched, the log). An entry
    /// without one is always laid over. Being a comment, it is skipped by every reader that does not know it:
    /// older versions of the port and the higesho fork read such a file as before. `uwdump strings-template`
    /// writes it, `uwdump strings-checksums` adds it to a pack made without it, `uwdump validate-tsv` checks it.
    ///
    /// LAYER 2: the sentences assembled in code - the look with its article,
    /// plural, condition word and owner, the creature's look, identify_inv's name - are the grammar's
    /// of the pack's language (IUWGrammar, chosen by the file's code: UWGameTexts.Grammar), their
    /// frames UWText ids. The words the player types or the code compares - the conversations'
    /// compare and contains against typed answers, the shrine's mantras and the hints that name them
    /// - must still be translated consistently, or a quest cannot be solved in the language: `uwdump
    /// typed-words` lists them (UWConversationTextRules).
    /// </summary>
    public sealed class UWGameTextPack
    {
        /// <summary>The end of a game-text pack's name: de.strings.tsv beside de.tsv, the port's own
        /// texts of the same language.</summary>
        public const string FileSuffix = ".strings.tsv";

        /// <summary>
        /// A PACK PER GAME: the second game's pack is Languages/UW2/&lt;code&gt;.strings.tsv, the same name one folder down,
        /// a folder of the game's own as the user folder keeps UW1 and UW2; the first game's is Languages/&lt;code&gt;.strings.tsv,
        /// where the higesho fork has it too. The second game does not take the first game's pack, whose lines with a
        /// checksum mostly keep the English there and whose lines without one change strings of other meaning. The port's own
        /// texts, Languages/&lt;code&gt;.tsv, serve both games.
        /// </summary>
        public static string FolderOf(UWGame game)
        {
            // The profile's TextPackFolder.
            return UWGameProfiles.Of(game)?.TextPackFolder ?? string.Empty;
        }

        /// <summary>A language's pack of a game in a Languages folder.</summary>
        public static string PathOf(string languagesFolder, UWGame game, string code)
        {
            string folder = FolderOf(game);

            return Path.Combine(folder.Length == 0 ? languagesFolder : Path.Combine(languagesFolder, folder), code + FileSuffix);
        }

        /// <summary>The pack's place as a translator writes it: "Languages/de.strings.tsv",
        /// "Languages/UW2/de.strings.tsv".</summary>
        public static string PlaceOf(UWGame game, string code)
        {
            string folder = FolderOf(game);

            return "Languages/" + (folder.Length == 0 ? string.Empty : folder + "/") + code + FileSuffix;
        }

        /// <summary>The port's own texts of a pack's language (de.tsv for de.strings.tsv): beside the pack,
        /// or one folder up for a pack in a game's folder (Languages/UW2/de.strings.tsv - Languages/de.tsv);
        /// null when there is none.</summary>
        public static string? OwnTextsOf(string packPath)
        {
            string? code = UWGrammar.CodeOfPackFile(packPath);

            if (string.IsNullOrEmpty(code))
                return null;

            string folder = Path.GetDirectoryName(Path.GetFullPath(packPath));
            string beside = Path.Combine(folder, code + ".tsv");

            if (File.Exists(beside))
                return beside;

            string up = Path.GetDirectoryName(folder);

            if (up == null || !string.Equals(Path.GetFileName(folder), FolderOf(UWGame.Uw2), StringComparison.OrdinalIgnoreCase))
                return null;

            string above = Path.Combine(up, code + ".tsv");

            return File.Exists(above) ? above : null;
        }

        /// <summary>One line with a text.</summary>
        public sealed class Row
        {
            /// <summary>The line in the file, from 1.</summary>
            public int Line;

            public int Block;

            public int Index;

            /// <summary>The text, escapes read.</summary>
            public string Text = string.Empty;

            /// <summary>The checksum of the English it translates (the "#@" line before it), null for none.</summary>
            public string? Checksum;

            public string Key => Block.ToString(CultureInfo.InvariantCulture) + ":" + Index.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>The lines with a text, in the file's order.</summary>
        public readonly List<Row> Rows = new List<Row>();

        /// <summary>Lines whose text is empty: those strings stay English.</summary>
        public int EmptyRows { get; private set; }

        /// <summary>One line per skipped line: "line 12: ...".</summary>
        public readonly List<string> Problems = new List<string>();

        /// <summary>How many strings the last Apply replaced.</summary>
        public int Applied { get; private set; }

        /// <summary>How many entries the last Apply left English because their checksum named other English.</summary>
        public int Mismatched { get; private set; }

        /// <summary>The beginning of a checksum line: "#@ " and the checksum.</summary>
        public const string ChecksumMark = "#@";

        /// <summary>The file it was read from, or null.</summary>
        public string FilePath { get; private set; } = string.Empty;

        /// <summary>The lines Parse skipped, for Validate.</summary>
        private readonly List<Finding> _skipped = new List<Finding>();

        // ------------------------------------------------- Reading

        public static UWGameTextPack Parse(string content)
        {
            UWGameTextPack pack = new UWGameTextPack();

            if (string.IsNullOrEmpty(content))
                return pack;

            string[] lines = content.Split('\n');
            string? checksum = null;

            for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
            {
                // A byte order mark (U+FEFF) at the start of a line is skipped.
                string line = lines[lineIndex].TrimEnd('\r').TrimStart((char)0xFEFF);

                // The checksum of the English the next entry translates.
                if (line.StartsWith(ChecksumMark, StringComparison.Ordinal))
                {
                    checksum = line.Substring(ChecksumMark.Length).Trim().ToLowerInvariant();

                    if (checksum.Length == 0)
                        checksum = null;

                    continue;
                }

                if (string.IsNullOrWhiteSpace(line) || line[0] == '#')
                    continue;

                string? rowChecksum = checksum;

                checksum = null;

                string[] fields = line.Split(new[] { '\t' }, 3);

                // Block and index alone: an empty text whose TAB an editor took off the line's end.
                if (fields.Length == 2)
                    fields = new[] { fields[0], fields[1], string.Empty };

                if (fields.Length != 3)
                {
                    pack.Skip(lineIndex + 1, "not block, TAB, index, TAB, text");

                    continue;
                }

                if (!int.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int block)
                    || !int.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int index))
                {
                    pack.Skip(lineIndex + 1, "block or index is no number");

                    continue;
                }

                if (fields[2].Length == 0)
                {
                    pack.EmptyRows++;

                    continue;
                }

                pack.Rows.Add(new Row { Line = lineIndex + 1, Block = block, Index = index, Text = Unescape(fields[2]), Checksum = rowChecksum });
            }

            return pack;
        }

        private void Skip(int line, string why)
        {
            Problems.Add("line " + line + ": " + why);
            _skipped.Add(new Finding { Line = line, Key = string.Empty, IsError = true, Message = why });
        }

        /// <summary>Lays the pack's texts over the strings; a row that names no string of theirs is
        /// reported and skipped. Returns how many strings were replaced.</summary>
        public int Apply(UWStrings strings)
        {
            Applied = 0;
            Mismatched = 0;

            HashSet<string> seen = new HashSet<string>();

            foreach (Row row in Rows)
            {
                if (!HasString(strings, row.Block, row.Index))
                {
                    Problems.Add("line " + row.Line + ": no string " + row.Key);

                    continue;
                }

                // Translated from other English (a mod, another release): the English stays.
                if (row.Checksum != null && row.Checksum != ChecksumOf(strings.Blocks[row.Block].Strings[row.Index]))
                {
                    Mismatched++;
                    Problems.Add("line " + row.Line + ": " + row.Key + " translates other English (its checksum), left English");

                    continue;
                }

                if (!seen.Add(row.Key))
                    Problems.Add("line " + row.Line + ": " + row.Key + " again, the later text counts");

                strings.KeepOriginal(row.Block, row.Index);
                strings.Blocks[row.Block].Strings[row.Index] = row.Text;
                Applied++;
            }

            return Applied;
        }

        /// <summary>Reads a pack and lays it over the strings. Null when the file cannot be read - the
        /// strings stay English then; never throws.</summary>
        public static UWGameTextPack? Load(string path, UWStrings strings)
        {
            UWGameTextPack pack;

            try
            {
                pack = Parse(File.ReadAllText(path, Encoding.UTF8));
            }
            catch (Exception)
            {
                return null;
            }

            pack.FilePath = path;
            pack.Apply(strings);

            return pack;
        }

        private static bool HasString(UWStrings strings, int block, int index)
        {
            return strings.Blocks.TryGetValue(block, out UWStringBlock stringBlock)
                && index >= 1 && index < stringBlock.Strings.Count;
        }

        // ------------------------------------------------- The checksum

        /// <summary>The checksum of an English string: FNV-1a (32 bits) over its UTF-8, as eight lower-case hex digits.
        /// Short, and the text cannot be read back from it, so a pack carrying it still carries nothing of the
        /// original.</summary>
        public static string ChecksumOf(string english)
        {
            uint hash = 2166136261u;

            foreach (byte utf8Byte in Encoding.UTF8.GetBytes(english ?? string.Empty))
                hash = (hash ^ utf8Byte) * 16777619u;

            return hash.ToString("x8", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// A pack's text with the checksums of the English added (uwdump strings-checksums): before every entry without
        /// a "#@" line one with the checksum of the English it names in these strings - the player's own STRINGS.PAK,
        /// against which the pack was made. Everything else stays as it was, line for line; with renew the existing
        /// checksum lines are written anew too. An entry naming no string of these is left without one.
        /// </summary>
        public static string AddChecksums(string content, UWStrings english, bool renew, out int added, out int kept)
        {
            added = 0;
            kept = 0;

            if (string.IsNullOrEmpty(content))
                return content;

            string lineBreak = content.Contains("\r\n") ? "\r\n" : "\n";
            string[] lines = content.Replace("\r\n", "\n").Split('\n');
            List<string> outputLines = new List<string>(lines.Length + 1024);
            bool hasChecksum = false;

            foreach (string raw in lines)
            {
                string line = raw.TrimStart((char)0xFEFF);

                if (line.StartsWith(ChecksumMark, StringComparison.Ordinal))
                {
                    if (renew)
                        continue;

                    hasChecksum = true;
                    outputLines.Add(raw);
                    continue;
                }

                if (string.IsNullOrWhiteSpace(line) || line[0] == '#')
                {
                    outputLines.Add(raw);
                    continue;
                }

                string[] fields = line.Split(new[] { '\t' }, 3);

                if (hasChecksum)
                    kept++;
                else if (fields.Length >= 2
                    && int.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int block)
                    && int.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int index)
                    && HasString(english, block, index))
                {
                    outputLines.Add(ChecksumMark + " " + ChecksumOf(english.Blocks[block].Strings[index]));
                    added++;
                }

                hasChecksum = false;
                outputLines.Add(raw);
            }

            return string.Join(lineBreak, outputLines);
        }

        // ------------------------------------------------- Escapes

        /// <summary>A text as a pack writes it: a line break as \n, a TAB as \t, a carriage return as
        /// \r; a backslash doubled only where it would otherwise read as one of these escapes, so the
        /// game's own codes (\m, \p, \0) stay as the fork's files have them.</summary>
        public static string Escape(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            StringBuilder escaped = new StringBuilder(text.Length + 8);

            for (int at = 0; at < text.Length; at++)
            {
                char ch = text[at];

                if (ch == '\n')
                    escaped.Append("\\n");
                else if (ch == '\r')
                    escaped.Append("\\r");
                else if (ch == '\t')
                    escaped.Append("\\t");
                else if (ch == '\\' && at + 1 < text.Length && "nrt\\".IndexOf(text[at + 1]) >= 0)
                    escaped.Append("\\\\");
                else
                    escaped.Append(ch);
            }

            return escaped.ToString();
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

                char next = text[at + 1];

                if (next == 'n')
                    unescaped.Append('\n');
                else if (next == 'r')
                    unescaped.Append('\r');
                else if (next == 't')
                    unescaped.Append('\t');
                else if (next == '\\')
                    unescaped.Append('\\');
                else
                {
                    // The game's own code: the backslash stays, the next character is read as usual.
                    unescaped.Append('\\');

                    continue;
                }

                at++;
            }

            return unescaped.ToString();
        }

        // ------------------------------------------------- The template

        /// <summary>
        /// A pack of every non-empty string of these strings - the player's own STRINGS.PAK - for a
        /// translator to start from: with the English as the text (a row left alone changes nothing),
        /// or with empty an empty text under the English as a comment. The original's text: written
        /// where the translator chooses, never shipped.
        /// </summary>
        public static string Template(UWStrings strings, string code, bool empty, UWGame game)
        {
            StringBuilder text = new StringBuilder();
            List<int> blocks = new List<int>(strings.Blocks.Keys);

            text.Append("# Underworld Revisited, the texts of ").Append(game == UWGame.Uw2 ? "Ultima Underworld II" : "Ultima Underworld I")
                .Append(" (STRINGS.PAK) in the language ").Append(code).Append(": ").Append(PlaceOf(game, code)).Append(" beside the game.\n");
            text.Append("# One string per line: block TAB index TAB text, in decimal as Underworld Revisited numbers them (index 1 is a block's first string).\n");
            text.Append("# In the text \\n is a line break, \\t a TAB, \\\\ a backslash before n, r, t or another backslash;\n");
            text.Append("# every other backslash is the game's own code (\\m, \\p, \\0) and stays. Keep the placeholders (@SS1, @GI3C2).\n");
            text.Append("# An empty text keeps the English; lines starting with # are comments.\n");
            text.Append("# A line #@ before an entry is the checksum of the English it translates: the game uses the entry only\n");
            text.Append("# where its English is that one, so a mod or another release that changed a line keeps its own text. Leave it be.\n");
            text.Append("# Made from the player's own STRINGS.PAK (uwdump strings-template): the original's text, not to be published as it is.\n");
            text.Append("# block\tindex\ttext\n");

            blocks.Sort();

            foreach (int block in blocks)
            {
                List<string> blockStrings = strings.Blocks[block].Strings;

                for (int index = 1; index < blockStrings.Count; index++)
                {
                    string english = blockStrings[index];

                    if (string.IsNullOrEmpty(english))
                        continue;

                    string key = block.ToString(CultureInfo.InvariantCulture) + "\t" + index.ToString(CultureInfo.InvariantCulture) + "\t";

                    string checksum = ChecksumMark + " " + ChecksumOf(english) + "\n";

                    if (empty)
                        text.Append("# ").Append(Escape(english)).Append('\n').Append(checksum).Append(key).Append('\n');
                    else
                        text.Append(checksum).Append(key).Append(Escape(english)).Append('\n');
                }
            }

            return text.ToString();
        }

        // ------------------------------------------------- Checking a pack

        /// <summary>What Validate found at a line.</summary>
        public sealed class Finding
        {
            public int Line;

            /// <summary>"block:index", empty for a line that is no row.</summary>
            public string? Key;

            /// <summary>An error makes the string wrong in the game; a warning is worth a look.</summary>
            public bool IsError;

            public string Message = string.Empty;

            public override string ToString()
            {
                return (IsError ? "error" : "warning") + " line " + Line + (string.IsNullOrEmpty(Key) ? string.Empty : " (" + Key + ")")
                    + ": " + Message;
            }
        }

        /// <summary>
        /// THE CONVERSATION VM'S PLACEHOLDERS as UWConversationVM.GetSubstitutedString reads them:
        /// @, the source G S or P, a type character, an optional minus and digits; then an optional SI
        /// with digits (a shift read from the stack - the VM takes the SI even without digits) and an
        /// optional C with digits (an array index). A translation must keep each of them whole, in any
        /// order: "@SS1" followed by "SIE" would turn into a shift and swallow the letters.
        /// </summary>
        private static readonly Regex s_placeholder = new Regex(@"@[GSP][\s\S]-?[0-9]+(?:SI[0-9]*)?(?:C[0-9]+)?", RegexOptions.CultureInvariant);

        /// <summary>The game's backslash codes (\m, \p, \0, \4 ...) and printf-style formats, as the
        /// fork's validator compares them.</summary>
        private static readonly Regex s_code = new Regex(@"\\[A-Za-z0-9]|%[0-9]*[$]?[dfs]", RegexOptions.CultureInvariant);

        /// <summary>A text's placeholders, sorted ("@GS8,@SS1"): two texts that fill in the same ones
        /// have the same signature.</summary>
        public static string PlaceholderSignature(string text)
        {
            return Signature(s_placeholder, text);
        }

        /// <summary>A text's backslash codes and formats, sorted.</summary>
        public static string CodeSignature(string text)
        {
            return Signature(s_code, text);
        }

        private static string Signature(Regex regex, string text)
        {
            List<string> found = new List<string>();

            foreach (Match match in regex.Matches(text ?? string.Empty))
                found.Add(match.Value);

            found.Sort(StringComparer.Ordinal);

            return string.Join(",", found);
        }

        /// <summary>
        /// Checks the pack against the English strings (the player's STRINGS.PAK, no pack laid over):
        /// ERRORS - a line that is no row, a string the English does not have (index 0 included), a
        /// string given twice, an English string that is empty, the VM's placeholders or the game's
        /// codes not kept, a line break at the end lost or added; WARNINGS - another number of line
        /// breaks inside, a blank at the start or end lost or added, a control character of the
        /// English missing; with the language's grammar (grammar) an object name of
        /// block 4 its name format cannot read (German: no gender prefix - IUWGrammar.CheckName). The
        /// same English text is no finding (a template row left alone).
        ///
        /// SLOTS, SELECT AND PLURAL: a string that is a piece of a frame
        /// (UWTextFragments) is read as the frames are - braces that pair, "other" present, nesting one
        /// level, each {n} an argument of its frame (ERRORS), a plural category the language
        /// (pluralCode) never takes (WARNING); a word of block 5 the same with {0} the name; a brace in
        /// any other string is shown as written (WARNING). A name of blocks 1, 7 and 10 written in the
        /// name format is checked like block 4's. With the language's own texts (frame, the frame text
        /// of an id or null - Languages/&lt;code&gt;.tsv beside the pack): a frame that leaves an argument of
        /// the English to its fragments ("{0}." for msg.repair.result) needs every fragment of it to name
        /// that argument, else the name is lost (ERROR at the fragment's row, or at line 0 for a
        /// fragment the pack leaves English). game: the game whose STRINGS.PAK english is - its own
        /// pieces of the frames (UWTextFragments).
        /// </summary>
        public List<Finding> Validate(UWStrings english, UWGame game, IUWGrammar? grammar = null, Func<string, string>? frame = null,
            string? pluralCode = null)
        {
            List<Finding> found = new List<Finding>(_skipped);

            ValidateFrames(found, english, frame, game);

            HashSet<string> seen = new HashSet<string>();

            foreach (Row row in Rows)
            {
                if (!HasString(english, row.Block, row.Index))
                {
                    Find(found, row, true, "the English has no string " + row.Key);

                    continue;
                }

                if (!seen.Add(row.Key))
                {
                    Find(found, row, true, "given twice (the later counts)");

                    continue;
                }

                string englishText = english.Blocks[row.Block].Strings[row.Index] ?? string.Empty;
                string text = row.Text;

                if (englishText.Length == 0)
                {
                    Find(found, row, true, "the English string is empty");

                    continue;
                }

                // Translated from other English: the game keeps the English there (checksum).
                if (row.Checksum != null && row.Checksum != ChecksumOf(englishText))
                {
                    Find(found, row, true, "translates other English than this game's (checksum " + row.Checksum + ", this English "
                        + ChecksumOf(englishText) + ") - the game shows the English; translate it anew and write the checksum anew");

                    continue;
                }

                if (text == englishText)
                    continue;

                string wanted = PlaceholderSignature(englishText);
                string given = PlaceholderSignature(text);

                if (wanted != given)
                    Find(found, row, true, "placeholders [" + given + "], the English has [" + wanted + "]");

                wanted = CodeSignature(englishText);
                given = CodeSignature(text);

                if (wanted != given)
                    Find(found, row, true, "codes [" + given + "], the English has [" + wanted + "]");

                if (englishText.EndsWith("\n", StringComparison.Ordinal) != text.EndsWith("\n", StringComparison.Ordinal))
                    Find(found, row, true, englishText.EndsWith("\n", StringComparison.Ordinal)
                        ? "the English ends with a line break (\\n), the text does not"
                        : "the text ends with a line break (\\n), the English does not");
                else if (Count(englishText, '\n') != Count(text, '\n'))
                    Find(found, row, false, Count(text, '\n') + " line breaks, the English has " + Count(englishText, '\n'));

                // A piece of a frame with slots places the frame's arguments itself: its blanks at
                // the ends do not join it to them.
                bool slotted = text.IndexOf('{') >= 0 && UWTextFragments.Find(row.Block, row.Index, game) != null;

                if (!slotted && StartsBlank(englishText) != StartsBlank(text))
                    Find(found, row, false, StartsBlank(englishText) ? "the English starts with a blank, the text does not" : "the text starts with a blank, the English does not");

                if (!slotted && EndsBlank(englishText) != EndsBlank(text))
                    Find(found, row, false, EndsBlank(englishText) ? "the English ends with a blank, the text does not" : "the text ends with a blank, the English does not");

                foreach (char ch in englishText)
                {
                    if (ch < ' ' && ch != '\n' && text.IndexOf(ch) < 0)
                    {
                        Find(found, row, false, "the English's control character 0x" + ((int)ch).ToString("X2", CultureInfo.InvariantCulture) + " is missing");

                        break;
                    }
                }

                // The language's name format: an object name of block 4 the grammar
                // cannot read - in German one without its gender prefix (IUWGrammar.CheckName).
                string? nameProblem = grammar != null && row.Block == UWGameTexts.ObjectNameBlock ? grammar.CheckName(text) : null;

                // A name of blocks 1, 7 and 10 written in the format too (one without the
                // prefix is fine there: most of those strings are no names).
                if (grammar != null && row.Block != UWGameTexts.ObjectNameBlock && Array.IndexOf(s_nameBlocks, row.Block) >= 0
                    && UWNameFormat.Parse(text) != null)
                    nameProblem = grammar.CheckName(text);

                if (grammar != null && nameProblem != null)
                    Find(found, row, false, "name format (" + grammar.Code + "): " + nameProblem);

                ValidateSlots(found, row, pluralCode ?? (grammar != null ? grammar.Code : null), game);
            }

            // By line, the findings of one line in the order found (OrderBy is stable).
            return new List<Finding>(System.Linq.Enumerable.OrderBy(found, finding => finding.Line));
        }

        /// <summary>The blocks besides 4 whose strings a grammar may read as names (talismans in 1, the
        /// partners in 7, walls and floors in 10).</summary>
        private static readonly int[] s_nameBlocks = { 1, 7, 10 };

        /// <summary>The block of the words a grammar puts beside a name (conditions, attitudes).</summary>
        private const int WordBlock = 5;

        /// <summary>A row's slots, select and plural: read as its frame reads them.</summary>
        private static void ValidateSlots(List<Finding> found, Row row, string? pluralCode, UWGame game)
        {
            string text = row.Text;

            if (text.IndexOf('{') < 0 && text.IndexOf('}') < 0)
                return;

            UWTextFragments.Use? use = UWTextFragments.Find(row.Block, row.Index, game);
            int arguments;
            string what;

            if (use != null)
            {
                arguments = UWText.PlaceholderCount(UWText.English(use.Frame) ?? string.Empty);
                what = "a piece of the frame " + use.Frame + " (" + use.Arguments + ")";
            }
            else if (row.Block == WordBlock)
            {
                arguments = 1;
                what = "a word beside a name ({0} the name)";
            }
            else
            {
                Find(found, row, false, "a brace in a string that is no piece of a frame: the game shows it as written");

                return;
            }

            foreach (UWMessageFormat.Problem problem in UWMessageFormat.Check(text, arguments, pluralCode))
                Find(found, row, problem.IsError, "slots of " + what + ": " + problem.Message);
        }

        /// <summary>A frame of the language's own texts that leaves an argument of the English to its
        /// fragments: every fragment of it must name the argument.</summary>
        private void ValidateFrames(List<Finding> found, UWStrings english, Func<string, string>? frame, UWGame game)
        {
            if (frame == null)
                return;

            List<string> frames = new List<string>();

            foreach (UWTextFragments.Use use in UWTextFragments.Uses)
            {
                if (use.Game == game && !frames.Contains(use.Frame))
                    frames.Add(use.Frame);
            }

            foreach (string frameId in frames)
            {
                string left = UWTextLanguageFile.LeftOut(frameId, frame(frameId));

                if (left.Length == 0)
                    continue;

                foreach (UWTextFragments.Use use in UWTextFragments.Of(frameId, game))
                {
                    for (int index = use.First; index <= use.Last; index++)
                    {
                        Row? row = LastRow(use.Block, index);
                        string? text = row != null ? row.Text : english.Line(use.Block, index, null);

                        if (text == null)
                            continue;

                        SortedSet<int> named = UWMessageFormat.Arguments(text);

                        foreach (string number in left.Split(','))
                        {
                            if (named.Contains(int.Parse(number, CultureInfo.InvariantCulture)))
                                continue;

                            string key = use.Block.ToString(CultureInfo.InvariantCulture) + ":" + index.ToString(CultureInfo.InvariantCulture);

                            found.Add(new Finding
                            {
                                Line = row != null ? row.Line : 0,
                                Key = key,
                                IsError = true,
                                Message = "the frame " + frameId + " leaves {" + number + "} to its pieces (" + use.Arguments + "), this one does not name it"
                                    + (row == null ? " (the pack leaves it English)" : string.Empty)
                            });
                        }
                    }
                }
            }
        }

        /// <summary>The row that counts for a string (the later of two), or null.</summary>
        private Row? LastRow(int block, int index)
        {
            Row? found = null;

            foreach (Row row in Rows)
            {
                if (row.Block == block && row.Index == index)
                    found = row;
            }

            return found;
        }

        private static void Find(List<Finding> found, Row row, bool error, string message)
        {
            found.Add(new Finding { Line = row.Line, Key = row.Key, IsError = error, Message = message });
        }

        private static int Count(string text, char wanted)
        {
            int count = 0;

            foreach (char ch in text)
            {
                if (ch == wanted)
                    count++;
            }

            return count;
        }

        private static bool StartsBlank(string text)
        {
            return text.Length > 0 && text[0] == ' ';
        }

        private static bool EndsBlank(string text)
        {
            string trimmed = text.TrimEnd('\n');

            return trimmed.Length > 0 && trimmed[trimmed.Length - 1] == ' ';
        }
    }
}
