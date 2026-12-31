using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The game-text packs (UWGameTextPack): the template a
    /// translator starts from, made of the player's own STRINGS.PAK, and the check of a pack against
    /// it. Both read STRINGS.PAK afresh, so a --strings pack never stands in for the English.
    /// </summary>
    public static partial class Program
    {
        /// <summary>
        /// uwdump strings-template [path] &lt;code&gt; [--out file] [--empty]: every non-empty string as
        /// a row of a pack for the language code - the English as the text, or with --empty an empty
        /// text under the English as a comment. To stdout (UTF-8) or the file. The original's text: it
        /// goes where the translator chooses and is never committed or shipped.
        /// </summary>
        private static int StringsTemplate(DumpContext context, List<string> args)
        {
            string outputPath = TakeOption(args, "--out");
            bool empty = TakeFlag(args, "--empty");

            if (args.Count < 1 || !IsLanguageCode(args[0]))
            {
                Console.Error.WriteLine("Which language? A code of letters, digits, - and _, for example: uwdump strings-template de --out de.strings.tsv"
                    + " (the second game: uwdump strings-template --game uw2 de --out UW2/de.strings.tsv)");

                return 1;
            }

            string code = args[0];
            UWStrings english = EnglishStrings(context);
            byte[] text = new UTF8Encoding(false).GetBytes(UWGameTextPack.Template(english, code, empty, GameOf(context)));

            // The template read back is the English unchanged - the proof that nothing was lost.
            UWStrings back = EnglishStrings(context);
            UWGameTextPack pack = UWGameTextPack.Parse(Encoding.UTF8.GetString(text));

            pack.Apply(back);

            int differing = CountDiffering(english, back);

            if (outputPath != null)
            {
                File.WriteAllBytes(outputPath, text);
            }
            else
            {
                using (Stream stdout = Console.OpenStandardOutput())
                    stdout.Write(text, 0, text.Length);
            }

            Console.Error.WriteLine(string.Format("{0} strings{1}{2}; read back: {3}", empty ? pack.EmptyRows : pack.Rows.Count,
                empty ? " with empty texts" : string.Empty, outputPath != null ? " written to " + outputPath : string.Empty,
                differing == 0 && pack.Problems.Count == 0 ? "the English unchanged" : differing + " differ, " + pack.Problems.Count + " problems"));

            return differing == 0 && pack.Problems.Count == 0 ? 0 : 5;
        }

        /// <summary>
        /// uwdump validate-tsv [path] &lt;file&gt; [--language code]: a pack against the player's English
        /// strings - every error and warning by line (UWGameTextPack.Validate), the rows per block, and
        /// that laying the pack over the English changes exactly the strings it names. The language's
        /// name format is checked too: the code from --language or the file's name
        /// (de.strings.tsv), its grammar (UWGrammar.For) - German warns about a block 4 name without its
        /// gender prefix. Also the slots, select and plural of the strings that
        /// are pieces of a frame (UWTextFragments) and of block 5's words, names in the format in blocks
        /// 1, 7 and 10, and - with the language's own texts beside the pack (de.tsv beside
        /// de.strings.tsv, loaded for this) - that every piece of a frame that leaves an argument to its
        /// pieces names it, the generic grammar's header (UWGrammarGeneric.CheckHeader) and which frames
        /// leave what. Exit 0 without errors, 4 with, 5 for a file that is no UTF-8.
        /// </summary>
        private static int ValidateTsv(DumpContext context, List<string> args)
        {
            string language = TakeOption(args, "--language");

            if (args.Count < 1 || !File.Exists(args[0]))
            {
                Console.Error.WriteLine("Which pack? An existing UTF-8 file, for example: uwdump validate-tsv Languages/de.strings.tsv");

                return 1;
            }

            string content;

            try
            {
                content = File.ReadAllText(args[0], new UTF8Encoding(false, true));
            }
            catch (DecoderFallbackException error)
            {
                Console.Error.WriteLine("Not UTF-8: " + error.Message);

                return 5;
            }

            UWStrings english = EnglishStrings(context);
            UWGameTextPack pack = UWGameTextPack.Parse(content);
            string code = language ?? UWGrammar.CodeOfPackFile(args[0]);
            IUWGrammar grammar = UWGrammar.For(code);

            // The language's own texts beside the pack (Languages/de.tsv beside de.strings.tsv):
            // the frames whose arguments the fragments name, the generic grammar's header.
            // (Languages/de.tsv one folder up for the second game's Languages/UW2/de.strings.tsv).
            string textsPath = string.IsNullOrEmpty(code) ? null
                : UWGameTextPack.OwnTextsOf(args[0]) ?? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[0])), code + ".tsv");
            UWTextLanguageFile texts = textsPath != null && File.Exists(textsPath) ? UWText.LoadLanguage(code, textsPath) : null;
            Func<string, string> frame = texts == null ? null : (Func<string, string>)(id => texts.Texts.TryGetValue(id, out string text) ? text : null);
            string pluralCode = texts != null ? UWText.PluralCode : grammar.Code;
            List<UWGameTextPack.Finding> findings = pack.Validate(english, GameOf(context), grammar, frame, pluralCode);
            int errors = 0;
            int warnings = 0;

            if (grammar is UWGrammarGeneric)
            {
                foreach (string problem in UWGrammarGeneric.CheckHeader(id => texts != null && texts.Texts.TryGetValue(id, out string text) ? text : null))
                    findings.Insert(0, new UWGameTextPack.Finding { Line = 0, Key = string.Empty, IsError = false, Message = "header of " + textsPath + ": " + problem });
            }

            foreach (UWGameTextPack.Finding finding in findings)
            {
                if (finding.IsError)
                    errors++;
                else
                    warnings++;

                Console.WriteLine(finding.ToString());
            }

            // Laid over a fresh copy: the strings it names change, no other.
            UWStrings translated = EnglishStrings(context);
            HashSet<string> keys = new HashSet<string>();
            SortedDictionary<int, int> perBlock = new SortedDictionary<int, int>();
            int same = 0;

            pack.Apply(translated);

            foreach (UWGameTextPack.Row row in pack.Rows)
            {
                if (!english.Blocks.TryGetValue(row.Block, out UWStringBlock block) || row.Index < 1 || row.Index >= block.Strings.Count)
                    continue;

                if (!keys.Add(row.Key))
                    continue;

                if (block.Strings[row.Index] == row.Text)
                    same++;

                perBlock.TryGetValue(row.Block, out int count);
                perBlock[row.Block] = count + 1;
            }

            int changedElsewhere = 0;

            foreach (KeyValuePair<int, UWStringBlock> pair in english.Blocks)
            {
                List<string> before = pair.Value.Strings;
                List<string> after = translated.Blocks[pair.Key].Strings;

                for (int index = 0; index < before.Count; index++)
                {
                    if (!keys.Contains(pair.Key + ":" + index) && before[index] != after[index])
                        changedElsewhere++;
                }
            }

            if (changedElsewhere > 0)
            {
                Console.WriteLine("error: " + changedElsewhere + " strings the pack does not name changed");
                errors++;
            }

            foreach (KeyValuePair<int, int> pair in perBlock)
                Console.WriteLine(string.Format("block {0} (0x{0:X4}): {1} strings", pair.Key, pair.Value));

            if (grammar is UWGrammarGeneric)
                Console.WriteLine("grammar: " + grammar.Code + " - no class of its own, the header of " + (texts != null ? textsPath : "(no " + code + ".tsv beside it: the defaults)")
                    + ": genders " + (UWGrammarGeneric.Genders.Length > 0 ? UWGrammarGeneric.Genders : "none") + ", cases " + string.Join(" ", UWGrammarGeneric.Cases)
                    + ", plural rule " + pluralCode + " (" + string.Join(" ", UWPluralRules.CategoriesOf(pluralCode)) + ")");
            else
                Console.WriteLine("grammar: " + grammar.Code + (grammar.NamesHaveGender
                    ? " - the names of block 4 with a gender prefix (m:, f:, n:, p:)" : " - the English rules for the names"));

            if (texts != null)
            {
                List<string> left = new List<string>();

                foreach (UWTextFragments.Use use in UWTextFragments.Uses)
                {
                    if (use.Game != GameOf(context))
                        continue;

                    string leftOut = UWTextLanguageFile.LeftOut(use.Frame, frame(use.Frame));
                    string entryText = use.Frame + " leaves {" + leftOut.Replace(",", "},{") + "}";

                    if (leftOut.Length > 0 && !left.Contains(entryText))
                        left.Add(entryText);
                }

                Console.WriteLine("frames of " + textsPath + (left.Count == 0 ? ": none leaves an argument to its game pieces"
                    : " that leave an argument to their game pieces: " + string.Join("; ", left)));
            }

            // THE CLASSIC FIXED BOXES (UWClassicFit): a string wider than its box is clipped.
            // Characters the pixel fonts lack (Chinese, Japanese) are drawn by the language's font, which only
            // the game rasterises: their width is not known here, said once.
            int unmeasured = 0;
            string unmeasuredSample = string.Empty;

            // The boxes and the pictures are the first game's: the second game's pack (--game uw2, read without
            // DataImport) is not measured.
            List<UWClassicFit.Entry> measured = new List<UWClassicFit.Entry>();

            if (context.Data != null)
            {
                measured.AddRange(new UWClassicFit(context.Data.Session).Measure(new UWGameTexts(translated, context.Data.GameData.Profile)));

                // The pictures' words (UWPictureWords), with the port's texts of the pack's language.
                measured.AddRange(UWClassicFit.MeasurePictures(context.Data.GameData.Textures?.Words));
            }
            else
            {
                Console.WriteLine("the classic look's fixed boxes and the pictures' words are measured for the first game only;"
                    + " look at character creation and the stats page in the game");
            }

            foreach (UWClassicFit.Entry entry in measured)
            {
                if (entry.IsUnmeasured)
                {
                    unmeasured++;

                    if (unmeasuredSample.Length < 8)
                        unmeasuredSample += entry.Missing;

                    continue;
                }

                if (!entry.IsOver)
                    continue;

                Console.WriteLine("warning: " + entry.Key + ": \"" + entry.Text + "\" is " + entry.Width + " pixels in a box of " + entry.Box
                    + (entry.OverRows ? ", more lines than it holds" : string.Empty) + " (" + entry.Place + ") - clipped; uwdump fit lists them all");
                warnings++;
            }

            // The language's own pictures beside the pack (Languages/<code>/pictures, UWPicturePack).
            if (!string.IsNullOrEmpty(code) && context.Data != null)
                CheckPictureFolder(context, Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[0])), code, UWPicturePack.FolderName),
                    ref errors, ref warnings);

            if (unmeasured > 0)
            {
                Console.WriteLine("warning: " + unmeasured + " strings in the classic look's fixed boxes hold characters the pixel fonts lack ("
                    + unmeasuredSample + "...) - drawn by the language's font in the game only, so their width is not measured here; look at"
                    + " character creation and the stats page in the game");
                warnings++;
            }

            Console.WriteLine(string.Format("{0} rows: {1} strings with a text ({2} of them the English as it is), {3} empty (stay English); {4} errors, {5} warnings",
                pack.Rows.Count + pack.EmptyRows, keys.Count, same, pack.EmptyRows, errors, warnings));

            return errors == 0 ? 0 : 4;
        }

        /// <summary>
        /// uwdump fit [path] [--strings pack] [--over]: every game string the classic look draws into a box of
        /// fixed width (UWClassicFit: character creation's questions, buttons, sex and class line, attribute
        /// labels, skill list and name prompt; the classic stats page's class and skill names) with its width
        /// in pixels in that place's font, its box, and OVER where it is clipped - with --strings in that
        /// language (its .tsv beside it gives the port's own words). --over prints only the clipped ones.
        /// Exit 0 when everything fits, 6 when something is over.
        /// </summary>
        private static int Fit(DumpContext context, List<string> args)
        {
            bool overOnly = TakeFlag(args, "--over");
            // By place, in the order the places come first.
            List<UWClassicFit.Entry> measured = new UWClassicFit(context.Data.Session).Measure(context.Data.GameData.Texts);

            measured.AddRange(UWClassicFit.MeasurePictures(context.Data.GameData.Textures?.Words));

            List<UWClassicFit.Entry> entries = new List<UWClassicFit.Entry>(System.Linq.Enumerable.SelectMany(System.Linq.Enumerable.GroupBy(
                measured, entry => entry.Place), group => group));
            int over = 0;
            int unmeasured = 0;
            string place = null;

            foreach (UWClassicFit.Entry fit in entries)
            {
                if (fit.IsUnmeasured)
                    unmeasured++;
                else if (fit.IsOver)
                    over++;
                else if (overOnly)
                    continue;

                if (fit.Place != place)
                {
                    place = fit.Place;
                    Console.WriteLine(place + " (box " + fit.Box + ")");
                }

                Console.WriteLine(string.Format("  {0,-4} {1,-10} {2,3}/{3,-3} \"{4}\"", fit.IsUnmeasured ? "?" : fit.IsOver ? "OVER" : "ok", fit.Key,
                    fit.IsUnmeasured ? "?" : fit.Width.ToString(), fit.Box, fit.Text));
            }

            Console.WriteLine(entries.Count + " strings measured" + (context.StringsPath != null ? " with " + context.StringsPath : " (English)") + ", "
                + over + " over their box"
                + (unmeasured == 0 ? string.Empty : ", " + unmeasured + " not measurable here (?): characters the pixel fonts lack, drawn by the"
                    + " language's font in the game only - look at them in the game"));

            return over == 0 ? 0 : 6;
        }

        /// <summary>
        /// uwdump strings-checksums [path] file.strings.tsv [--out file] [--renew]: a game-text pack made without the
        /// checksums of the English gets them from the player's own STRINGS.PAK - a "#@" line
        /// before every entry, everything else left as it was. In place unless --out names another file; --renew
        /// writes the existing ones anew too (after the pack was checked against this English). Run it on a pack
        /// made for this release of the game, as it was translated from it.
        /// </summary>
        private static int StringsChecksums(DumpContext context, List<string> args)
        {
            string outputPath = TakeOption(args, "--out");
            bool renew = TakeFlag(args, "--renew");

            if (args.Count < 1 || !File.Exists(args[0]))
            {
                Console.Error.WriteLine("Which pack? An existing UTF-8 file, for example: uwdump strings-checksums Languages/de.strings.tsv");

                return 1;
            }

            string content;

            try
            {
                content = File.ReadAllText(args[0], new UTF8Encoding(false, true));
            }
            catch (DecoderFallbackException error)
            {
                Console.Error.WriteLine("Not UTF-8: " + error.Message);

                return 5;
            }

            bool bom = File.ReadAllBytes(args[0]) is byte[] bytes && bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            string result = UWGameTextPack.AddChecksums(content, EnglishStrings(context), renew, out int added, out int kept);
            string target = outputPath ?? args[0];

            File.WriteAllText(target, result, new UTF8Encoding(bom));
            Console.WriteLine(added + " checksums written" + (kept > 0 ? ", " + kept + " kept" : string.Empty) + " - " + target
                + ". Check it with: uwdump validate-tsv " + target);

            return 0;
        }

        /// <summary>The game the command reads (--game).</summary>
        private static UWGame GameOf(DumpContext context)
        {
            return context.Game != null ? context.Game.Game : UWGame.Uw1;
        }

        /// <summary>The player's STRINGS.PAK, read afresh: the English, whatever --strings says.</summary>
        private static UWStrings EnglishStrings(DumpContext context)
        {
            return new UWStrings(File.ReadAllBytes(Path.Combine(context.DataPath, "STRINGS.PAK")));
        }

        private static int CountDiffering(UWStrings left, UWStrings right)
        {
            int differing = 0;

            foreach (KeyValuePair<int, UWStringBlock> pair in left.Blocks)
            {
                List<string> leftStrings = pair.Value.Strings;
                List<string> rightStrings = right.Blocks[pair.Key].Strings;

                for (int index = 0; index < leftStrings.Count; index++)
                {
                    if (index >= rightStrings.Count || leftStrings[index] != rightStrings[index])
                        differing++;
                }
            }

            return differing;
        }

        /// <summary>A language code as the game takes one (UWLanguage): letters, digits, - and _.</summary>
        private static bool IsLanguageCode(string code)
        {
            if (string.IsNullOrEmpty(code))
                return false;

            foreach (char ch in code)
            {
                if (!char.IsLetterOrDigit(ch) && ch != '-' && ch != '_')
                    return false;
            }

            return true;
        }
    }
}
