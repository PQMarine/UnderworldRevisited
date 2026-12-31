using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The game's own texts beyond ASCII and the game-text packs
    /// (UWGameTextPack, layer 1). Data-free: the string decoder (UWStringNode, UWStringBlock) on a
    /// STRINGS.PAK built here with a byte above 0x7F; a pack's lines, escapes and the template's
    /// format. With the data: the made-up pack of Tools/Fixtures/i18n laid over the English (the
    /// strings it names change, no other; UWGameData lays it as the game does), its findings, the
    /// template read back as the English, and a conversation run on translated strings - the VM's
    /// placeholders filled in as in English. Every string of a fixture is made up; the English is
    /// only compared, never written out.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const string GameTextFixture = "Tools/Fixtures/i18n/made-up.strings.tsv";

        private static void CheckGameText()
        {
            Check.Group("Game texts (STRINGS.PAK beyond ASCII, game-text packs - translation wave 1)");

            CheckGameTextDecoder();
            CheckGameTextParse();
            CheckGameTextPackPlaces();
        }

        /// <summary>A pack per game: the second game's in Languages/UW2, the port's own
        /// texts of its language one folder up; a pack in another folder looks only beside itself.</summary>
        private static void CheckGameTextPackPlaces()
        {
            Check.Str("pack places: the first game's, the second game's",
                UWGameTextPack.PlaceOf(UWGame.Uw1, "xz") + " | " + UWGameTextPack.PlaceOf(UWGame.Uw2, "xz"), "Languages/xz.strings.tsv | Languages/UW2/xz.strings.tsv");
            Check.Str("pack paths in a Languages folder",
                UWGameTextPack.PathOf("L", UWGame.Uw1, "xz") + " | " + UWGameTextPack.PathOf("L", UWGame.Uw2, "xz"),
                Path.Combine("L", "xz.strings.tsv") + " | " + Path.Combine("L", "UW2", "xz.strings.tsv"));

            string root = Path.Combine(Path.GetTempPath(), "UWSelfCheckPacks" + Guid.NewGuid().ToString("N"));
            string languages = Path.Combine(root, "Languages");
            string other = Path.Combine(languages, "Other");

            try
            {
                Directory.CreateDirectory(Path.Combine(languages, "UW2"));
                Directory.CreateDirectory(other);
                File.WriteAllText(Path.Combine(languages, "UW2", "xz.strings.tsv"), string.Empty);
                File.WriteAllText(Path.Combine(other, "xz.strings.tsv"), string.Empty);

                string none = UWGameTextPack.OwnTextsOf(Path.Combine(languages, "UW2", "xz.strings.tsv")) ?? "none";

                File.WriteAllText(Path.Combine(languages, "xz.tsv"), string.Empty);
                File.WriteAllText(Path.Combine(languages, "xz.strings.tsv"), string.Empty);

                Check.Str("pack's own texts: none yet, one folder up from UW2, beside the first game's, not up from another folder",
                    none + " | " + (UWGameTextPack.OwnTextsOf(Path.Combine(languages, "UW2", "xz.strings.tsv")) == Path.Combine(languages, "xz.tsv"))
                    + " | " + (UWGameTextPack.OwnTextsOf(Path.Combine(languages, "xz.strings.tsv")) == Path.Combine(languages, "xz.tsv"))
                    + " | " + (UWGameTextPack.OwnTextsOf(Path.Combine(other, "xz.strings.tsv")) ?? "none"),
                    "none | True | True | none");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch (IOException) { }
            }
        }

        private void CheckGameTextData(DataImport data)
        {
            Check.Group("Game-text packs on the English strings (translation wave 1)");

            if (data == null)
            {
                Check.Fail("game texts: data", "not loaded");

                return;
            }

            string pak = Path.Combine(data.GameData.DataPath, "STRINGS.PAK");

            CheckGameTextFixture(data.GameData.DataPath, pak);
            CheckGameTextTemplate(pak);
            CheckGameTextChecksums(pak);
            CheckGameTextConversation(data, pak);
        }

        // ------------------------------------------------- A pack's lines

        /// <summary>The lines of a pack: a byte order mark, CR LF, comments, a line of blanks, an empty
        /// text with and without its TAB, the escapes, the game's own backslash codes, bad lines.</summary>
        private static void CheckGameTextParse()
        {
            string bom = ((char)0xFEFF).ToString();
            string file = bom + "# a comment\r\n"
                + "1\t2\tplain text \r\n"
                + "   \t \r\n"
                + "1\t3\t\r\n"
                + "1\t4\n"
                + "1\t5\tline\\nbreak\\ttab\\\\n back\\mslash \\0 end\\\n"
                + "1\t6\ttext\twith a TAB\n"
                + "no tabs here\n"
                + "1\tx\tbad index\n"
                + " 2\t+7\tblanks and a sign\n";

            UWGameTextPack pack = UWGameTextPack.Parse(file);

            Check.Int("pack: rows with a text", pack.Rows.Count, 4);
            Check.Int("pack: empty texts stay English (with and without the TAB)", pack.EmptyRows, 2);
            Check.Str("pack: lines skipped", string.Join(" | ", pack.Problems),
                "line 8: not block, TAB, index, TAB, text | line 9: block or index is no number");

            if (pack.Rows.Count == 4)
            {
                Check.Str("pack: a text keeps its blanks, the CR goes", pack.Rows[0].Text, "plain text ");
                Check.Str("pack: the escapes read, the game's codes stay", Codes(pack.Rows[1].Text),
                    Codes("line\nbreak\ttab\\n back\\mslash \\0 end\\"));
                Check.Str("pack: a TAB in the text is the text's", pack.Rows[2].Text, "text\twith a TAB");
                Check.Str("pack: numbers as int.Parse reads them", pack.Rows[3].Key + " line " + pack.Rows[3].Line, "2:7 line 10");
            }

            // Escape and Unescape: lossless, and the game's codes written as the fork's files have them.
            string[] texts = { "a\nb", "\\m and \\p", "\\n literal", "\\\\", "end\\", "tab\there\r\n", string.Empty };
            StringBuilder bad = new StringBuilder();

            foreach (string text in texts)
            {
                if (UWGameTextPack.Unescape(UWGameTextPack.Escape(text)) != text)
                    bad.Append(Codes(text)).Append("; ");
            }

            Check.Str("pack: escaping is lossless", bad.ToString(), string.Empty);
            Check.Str("pack: a code stays one backslash", UWGameTextPack.Escape("\\mHi\n\\0"), "\\mHi\\n\\0");

            // The VM's placeholders as GetSubstitutedString reads them, in any order.
            Check.Str("pack: placeholders", UWGameTextPack.PlaceholderSignature("@SS2 x @GI3C2 @SI4 @PS-1 @GS8SI2 @ss1 @GS 8 @"),
                "@GI3C2,@GS8SI2,@PS-1,@SI4,@SS2");
            Check.Str("pack: an SI right after a placeholder belongs to it", UWGameTextPack.PlaceholderSignature("@SS15SIE"), "@SS15SI");
            Check.Str("pack: codes", UWGameTextPack.CodeSignature("\\4a\\0 \\m %d %2$s"), "%2$s,%d,\\0,\\4,\\m");
        }

        // ------------------------------------------------- The made-up pack on the English

        private static void CheckGameTextFixture(string dataPath, string pak)
        {
            string root = CheckContext.ProjectRoot;

            if (root == null)
            {
                Check.Pass("pack fixture", "outside the source tree, skipped");

                return;
            }

            string fixture = Path.Combine(root, GameTextFixture.Replace('/', Path.DirectorySeparatorChar));

            if (!File.Exists(fixture))
            {
                Check.Fail("pack fixture", "no " + GameTextFixture);

                return;
            }

            UWStrings english = new UWStrings(File.ReadAllBytes(pak));
            UWStrings laid = new UWStrings(File.ReadAllBytes(pak));
            UWGameTextPack pack = UWGameTextPack.Parse(File.ReadAllText(fixture, Encoding.UTF8));

            // Its findings, by line - the made-up mistakes, each where it was put.
            List<string> found = new List<string>();

            foreach (UWGameTextPack.Finding finding in pack.Validate(english, UWGame.Uw1))
                found.Add((finding.IsError ? "E" : "W") + finding.Line + (finding.Key.Length > 0 ? " " + finding.Key : string.Empty));

            Check.Str("fixture: findings", string.Join(", ", found),
                "E11 3586:34, E13 3586:113, W14 3:3, W14 3:3, E15, E16, E17 99999:1, E18 7:0, E19 7:1");

            int applied = pack.Apply(laid);

            Check.Int("fixture: strings laid over (the later 7:1 twice)", applied, 11);
            Check.Str("fixture: what the game reports", string.Join(" | ", pack.Problems),
                "line 15: not block, TAB, index, TAB, text | line 16: block or index is no number"
                + " | line 17: no string 99999:1 | line 18: no string 7:0 | line 19: 7:1 again, the later text counts");

            // Each named string holds the pack's last text for it; every other string is the English.
            Dictionary<string, string> wanted = new Dictionary<string, string>();

            foreach (UWGameTextPack.Row row in pack.Rows)
            {
                if (english.Blocks.TryGetValue(row.Block, out UWStringBlock block) && row.Index >= 1 && row.Index < block.Strings.Count)
                    wanted[row.Key] = row.Text;
            }

            int same = 0;
            StringBuilder differ = new StringBuilder();

            foreach (KeyValuePair<int, UWStringBlock> pair in english.Blocks)
            {
                List<string> before = pair.Value.Strings;
                List<string> after = laid.Blocks[pair.Key].Strings;

                for (int index = 0; index < before.Count; index++)
                {
                    string key = pair.Key + ":" + index;

                    if (wanted.TryGetValue(key, out string text))
                    {
                        if (after[index] != text)
                            differ.Append(key).Append(" not the pack's; ");
                    }
                    else if (after[index] != before[index])
                        differ.Append(key).Append(" changed; ");
                    else
                        same++;
                }
            }

            Check.Str("fixture: the named strings the pack's, no other changed", differ.ToString(), string.Empty);
            Check.Pass("fixture: strings left English", same.ToString());

            string umlauts = laid.Blocks[7].Strings[1];

            Check.Bool("fixture: the later 7:1 counts, its umlauts kept", umlauts.IndexOf((char)0xE4) > 0 && umlauts.EndsWith("\n"), true);
            Check.Str("fixture: the save message's codes and line break", Codes(laid.Blocks[1].Strings[164]).Substring(0, 5) + " .. "
                + Codes(laid.Blocks[1].Strings[164].Substring(laid.Blocks[1].Strings[164].Length - 3)), "5C 34 .. 0A 5C 30");

            // The game's way: UWGameData lays the pack over the strings as it reads them.
            try
            {
                UWGameData game = new UWGameData(dataPath, fixture, UWGameProfiles.Uw1);

                Check.Bool("fixture: UWGameData lays it over", game.GameText != null && game.GameText.Applied == 11
                    && game.Strings.Blocks[10].Strings[1] == laid.Blocks[10].Strings[1]
                    && game.Strings.Blocks[4].Strings[145] == english.Blocks[4].Strings[145], true);
                Check.Bool("fixture: an object name through UWText", game.Strings.Line(UWGameTexts.ObjectNameBlock, 146) == laid.Blocks[4].Strings[146], true);
                Check.Bool("fixture: a pack that is not there keeps the English",
                    new UWGameData(dataPath, fixture + ".missing", UWGameProfiles.Uw1).GameText == null, true);
            }
            catch (Exception error)
            {
                Check.Fail("fixture: UWGameData with a pack", error.Message);
            }
        }

        // ------------------------------------------------- The template

        /// <summary>The template of the player's STRINGS.PAK read back is the English, string for
        /// string; with empty texts it changes nothing. Its rows are counted, never written out.</summary>
        private static void CheckGameTextTemplate(string pak)
        {
            UWStrings english = new UWStrings(File.ReadAllBytes(pak));
            int nonEmpty = 0;

            foreach (UWStringBlock block in english.Blocks.Values)
            {
                for (int index = 1; index < block.Strings.Count; index++)
                {
                    if (!string.IsNullOrEmpty(block.Strings[index]))
                        nonEmpty++;
                }
            }

            foreach (bool empty in new[] { false, true })
            {
                string name = empty ? "template with empty texts" : "template";
                UWStrings back = new UWStrings(File.ReadAllBytes(pak));
                UWGameTextPack pack = UWGameTextPack.Parse(UWGameTextPack.Template(english, "xx", empty, UWGame.Uw1));

                pack.Apply(back);

                Check.Int(name + ": rows", empty ? pack.EmptyRows : pack.Rows.Count, nonEmpty);
                Check.Int(name + ": nothing skipped, no finding", pack.Problems.Count + pack.Validate(english, UWGame.Uw1).Count, 0);
                Check.Int(name + ": read back, strings that differ from the English", Differing(english, back), 0);
            }
        }

        /// <summary>
        /// THE CHECKSUM OF THE ENGLISH: a template carries one per entry and lays over as before; a
        /// line whose English a mod changed keeps that English and is counted; a pack without checksums lays over as
        /// before and gets them added (strings-checksums) without any other line changing; validate-tsv names an
        /// entry translated from other English.
        /// </summary>
        private static void CheckGameTextChecksums(string pak)
        {
            UWStrings english = new UWStrings(File.ReadAllBytes(pak));
            string hello = english.Blocks[1].Strings[1];
            string oldText = "#\tan old pack\n1\t1\tHallo\n1\t2\tZwei\n";
            UWGameTextPack old = UWGameTextPack.Parse(oldText);

            Check.Str("checksum: FNV-1a of the English's UTF-8, eight hex digits", UWGameTextPack.ChecksumOf("a") + " " + UWGameTextPack.ChecksumOf(string.Empty),
                "e40c292c 811c9dc5");

            // A pack made before the checksums: as before, then with them added.
            UWStrings plain = new UWStrings(File.ReadAllBytes(pak));

            old.Apply(plain);
            Check.Str("checksum: a pack without them lays over as before", old.Applied + " " + old.Mismatched + " " + plain.Blocks[1].Strings[1], "2 0 Hallo");

            string withChecksums = UWGameTextPack.AddChecksums(oldText, english, false, out int added, out int kept);

            Check.Str("checksum: added before each entry, every other line as it was",
                added + " " + kept + " | " + withChecksums.Replace("\n", "/"),
                "2 0 | #\tan old pack/#@ " + UWGameTextPack.ChecksumOf(hello) + "/1\t1\tHallo/#@ " + UWGameTextPack.ChecksumOf(english.Blocks[1].Strings[2])
                + "/1\t2\tZwei/");
            Check.Str("checksum: added again, the existing kept", UWGameTextPack.AddChecksums(withChecksums, english, false, out added, out kept) == withChecksums
                ? added + " " + kept : "changed", "0 2");

            // A mod changed string 1:1: the entry made for the original's English keeps the mod's English.
            UWStrings modded = new UWStrings(File.ReadAllBytes(pak));

            modded.Blocks[1].Strings[1] = hello + " (changed by a mod)";

            UWGameTextPack checksummed = UWGameTextPack.Parse(withChecksums);

            checksummed.Apply(modded);
            Check.Str("checksum: the line a mod changed keeps the mod's English, the other is translated",
                checksummed.Applied + " " + checksummed.Mismatched + " | " + (modded.Blocks[1].Strings[1] == hello + " (changed by a mod)") + " " + modded.Blocks[1].Strings[2],
                "1 1 | True Zwei");
            Check.Bool("checksum: validate-tsv names it as translated from other English",
                checksummed.Validate(modded, UWGame.Uw1).Exists(finding => finding.IsError && finding.Key == "1:1" && finding.Message.StartsWith("translates other English")), true);

            // The template carries them, and still lays over everything.
            UWGameTextPack template = UWGameTextPack.Parse(UWGameTextPack.Template(english, "xx", false, UWGame.Uw1));
            int with = template.Rows.FindAll(row => row.Checksum != null).Count;

            Check.Str("checksum: the template has one per entry", (with == template.Rows.Count && with > 0).ToString(), "True");
        }

        private static int Differing(UWStrings left, UWStrings right)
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

        // ------------------------------------------------- The conversation VM on translated strings

        /// <summary>
        /// A conversation (Slot 2) run twice, answering 1 each time: on the English and on a pack that
        /// changes every a, o, u of its string block to an umlaut (an invented "translation" that keeps
        /// every placeholder, since they are capitals and digits). What the VM says, prints and offers
        /// on the translation must be the English run's words with the same change - the placeholders
        /// filled in alike, the umlauts kept, the run as long.
        /// </summary>
        private void CheckGameTextConversation(DataImport data, string pak)
        {
            const int Slot = 2;
            UWConversations.Conversation conversation = data.GameData.Conversations != null ? data.GameData.Conversations.GetConversation(Slot) : null;

            if (conversation == null)
            {
                Check.Fail("conversation: slot " + Slot, "no conversation");

                return;
            }

            UWStrings english = new UWStrings(File.ReadAllBytes(pak));
            UWStrings translated = new UWStrings(File.ReadAllBytes(pak));
            StringBuilder packText = new StringBuilder();
            List<string> block = english.Blocks[conversation.StringBlock].Strings;

            for (int index = 1; index < block.Count; index++)
            {
                if (!string.IsNullOrEmpty(block[index]))
                    packText.Append(conversation.StringBlock).Append('\t').Append(index).Append('\t')
                        .Append(UWGameTextPack.Escape(Umlauts(block[index]))).Append('\n');
            }

            UWGameTextPack pack = UWGameTextPack.Parse(packText.ToString());

            pack.Apply(translated);

            Check.Int("conversation: the pack's findings", pack.Validate(english, UWGame.Uw1).Count, 0);

            List<string> englishLines = RunConversation(conversation, english);
            List<string> translatedLines = RunConversation(conversation, translated);
            StringBuilder differ = new StringBuilder();
            int placeholders = 0;

            for (int at = 0; at < englishLines.Count && at < translatedLines.Count; at++)
            {
                if (Umlauts(englishLines[at]) != translatedLines[at] && differ.Length == 0)
                    differ.Append("line ").Append(at).Append(" differs");
            }

            foreach (string text in block)
                placeholders += UWGameTextPack.PlaceholderSignature(text).Length > 0 ? 1 : 0;

            Check.Int("conversation: as many lines translated as in English", translatedLines.Count, englishLines.Count);
            Check.Str("conversation: each line the English one translated", differ.ToString(), string.Empty);
            Check.Bool("conversation: the run has umlauts and the block placeholders", translatedLines.Exists(line => line.IndexOf((char)0xE4) >= 0)
                && placeholders > 0 && englishLines.Count > 10, true);
        }

        /// <summary>The invented translation: a o u become a-umlaut o-umlaut u-umlaut.</summary>
        private static string Umlauts(string text)
        {
            return text == null ? null : text.Replace('a', (char)0xE4).Replace('o', (char)0xF6).Replace('u', (char)0xFC);
        }

        /// <summary>What a run says (S), prints (P) and offers (C) and how it ends (E), answering 1 up to 40
        /// times - the tags without a, o, u, so the invented translation leaves them alone.</summary>
        private List<string> RunConversation(UWConversations.Conversation conversation, UWStrings strings)
        {
            GameTextHost host = new GameTextHost();
            List<string> block = strings.Blocks[conversation.StringBlock].Strings;
            UWConversationVM vm = new UWConversationVM(conversation, host,
                index => index + 1 >= 0 && index + 1 < block.Count ? block[index + 1].TrimEnd('\r', '\n') : string.Empty, Session.Rules.Deviations.ConversationPatches);

            vm.SetImportedGlobal("play_name", 1);
            vm.SetImportedGlobal("npc_attitude", 2);

            for (int choices = 0; choices <= 40; choices++)
            {
                UWConversationVM.RunState state = vm.Run();

                if (state != UWConversationVM.RunState.AwaitingChoice)
                {
                    host.Lines.Add("E " + (int)state);

                    break;
                }

                foreach (string choice in vm.PendingChoices)
                    host.Lines.Add("C " + choice);

                vm.SupplyChoice(1);
            }

            return host.Lines;
        }

        /// <summary>Records what the VM says and prints; answers every question with its default.</summary>
        private sealed class GameTextHost : UWConversationVM.IHost
        {
            public readonly List<string> Lines = new List<string>();

            public void Say(string text) { Lines.Add("S " + text); }

            public void Print(string text) { Lines.Add("P " + text); }

            public int GetQuest(int flag) { return 0; }

            public void SetQuest(int flag, int value) { }

            public int Random(int maximum) { return 1; }

            public int CallUnknown(string name, int functionId, IReadOnlyList<int> arguments,
                IReadOnlyList<int> addresses, UWConversationVM vm)
            {
                return 0;
            }
        }

        /// <summary>
        /// A STRINGS.PAK of three leaves under two inner nodes - 0xE4 (a-umlaut in Latin-1), 'x' and
        /// the terminator '|' - and one block 77 with the strings a-umlaut x and x a-umlaut a-umlaut. The
        /// decoder starts at the last node, the root, and walks left on a 0 bit and right on a 1 bit
        /// until a leaf. The leaf's byte is read unsigned, so 0xE4 stays U+00E4.
        /// </summary>
        private static void CheckGameTextDecoder()
        {
            // Nodes: symbol, parent, left, right (255 = none). 0 a-umlaut, 1 'x', 2 '|', 3 inner (x | |),
            // 4 the root (a-umlaut | inner). Codes: a-umlaut 0, x 10, | 11.
            uint[] nodes =
            {
                Node(0xE4, 4, 255, 255),
                Node('x', 3, 255, 255),
                Node('|', 3, 255, 255),
                Node(0, 4, 1, 2),
                Node(0, 255, 0, 3)
            };

            // "a-umlaut x |" = 0 10 11 -> 01011000; "x a-umlaut a-umlaut |" = 10 0 0 11 -> 10001100.
            byte[] first = { 0x58 };
            byte[] second = { 0x8C };

            List<byte> file = new List<byte>();

            file.AddRange(BitConverter.GetBytes((ushort)nodes.Length));

            foreach (uint node in nodes)
                file.AddRange(BitConverter.GetBytes(node));

            file.AddRange(BitConverter.GetBytes((ushort)1));

            int blockOffset = file.Count + 6;

            file.AddRange(BitConverter.GetBytes((short)77));
            file.AddRange(BitConverter.GetBytes(blockOffset));

            // The block: the count, an offset per string (from the end of the offsets), the bits.
            file.AddRange(BitConverter.GetBytes((short)2));
            file.AddRange(BitConverter.GetBytes((ushort)0));
            file.AddRange(BitConverter.GetBytes((ushort)first.Length));
            file.AddRange(first);
            file.AddRange(second);

            UWStrings strings;

            try
            {
                strings = new UWStrings(file.ToArray());
            }
            catch (Exception error)
            {
                Check.Fail("decoder: a STRINGS.PAK with a byte above 0x7F reads", error.Message);

                return;
            }

            UWStringBlock block;
            bool found = strings.Blocks.TryGetValue(77, out block);

            Check.Bool("decoder: the made-up block is there", found, true);

            if (!found)
                return;

            Check.Int("decoder: slot zero and two strings", block.Strings.Count, 3);
            Check.Str("decoder: byte 0xE4 reads as U+00E4", Codes(block.Strings.Count > 1 ? block.Strings[1] : null), "E4 78");
            Check.Str("decoder: the second string", Codes(block.Strings.Count > 2 ? block.Strings[2] : null), "78 E4 E4");
            Check.Int("decoder: a leaf's symbol is unsigned", new UWStringNode(Node(0xFF, 0, 255, 255)).CharSymbol, 0xFF);
        }

        private static uint Node(int symbol, int parent, int left, int right)
        {
            return (uint)(symbol & 0xFF) | (uint)(parent & 0xFF) << 8 | (uint)(left & 0xFF) << 16 | (uint)(right & 0xFF) << 24;
        }

        /// <summary>A text as its characters' codes in hex, "E4 78"; "null" for none.</summary>
        private static string Codes(string text)
        {
            if (text == null)
                return "null";

            List<string> codes = new List<string>();

            foreach (char ch in text)
                codes.Add(((int)ch).ToString("X2"));

            return string.Join(" ", codes);
        }
    }
}
