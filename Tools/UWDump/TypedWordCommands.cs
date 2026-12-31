using System;
using System.Collections.Generic;
using System.Globalization;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE WORDS THE PLAYER TYPES: what a translation must keep
    /// consistent, or a quest cannot be solved in the language. The shrine's mantras (block 2 from
    /// 52, compared ignoring case with what is chanted, UWShrineRules) and the words the conversations
    /// compare a typed answer with (compare and contains, UWConversationTextRules), each with how many
    /// other strings name it as a whole word - the hints a player learns it from. A word no other
    /// string names is worth a look: its hint may say it in other words, or in a picture. With
    /// --strings the pack's words, so a translation is checked the same way.
    /// </summary>
    public static partial class Program
    {
        /// <summary>uwdump typed-words [path]: the mantras and the conversations' compared words.</summary>
        private static int TypedWords(DumpContext context, List<string> args)
        {
            DataImport data = context.Data;
            UWStrings strings = data.GameData.Strings;
            List<KeyValuePair<string, string>> all = AllStrings(strings);

            Console.WriteLine("Mantras (block 2 from 52, chanted at a shrine, compared ignoring case):");

            for (int at = 0; at < UWShrineRules.MantraCount; at++)
            {
                const int FirstMantra = 52;
                string key = "2:" + (FirstMantra + at);
                string mantra = strings.Line(2, FirstMantra + at, null);

                if (mantra == null)
                    continue;

                Console.WriteLine(string.Format("  {0,-7} {1,-12} named in {2}", key, mantra.Trim(), NamedIn(all, mantra.Trim(), key)));
            }

            Console.WriteLine();
            Console.WriteLine("Words the conversations hand to compare or contains, mostly against a typed answer (a static scan of");
            Console.WriteLine("the code: a string put into a variable that is then handed to the function; contains: its keyword):");

            int found = 0;
            int unresolved = 0;

            for (int slot = 1; slot < data.GameData.Conversations.SlotCount; slot++)
            {
                UWConversations.Conversation conversation = data.GameData.Conversations.GetConversation(slot);

                if (conversation == null || conversation.Code == null || conversation.Code.Length == 0)
                    continue;

                foreach (KeyValuePair<string, int> call in ComparedStrings(conversation, ref unresolved))
                {
                    // The VM's string numbers are one below the parsed list's (UWConversationVM).
                    int index = call.Value + 1;
                    string key = conversation.StringBlock.ToString(CultureInfo.InvariantCulture) + ":" + index;
                    string word = strings.Line(conversation.StringBlock, index, null);

                    if (word == null)
                        continue;

                    found++;
                    Console.WriteLine(string.Format("  slot {0,3} {1,-18} {2,-8} {3,-12} {4,-24} named in {5}", slot,
                        OneLine(PartnerName(data, slot)), call.Key, key, OneLine(word), NamedIn(all, word.Trim(), key)));
                }
            }

            Console.WriteLine();
            Console.WriteLine(found + " compared words found, " + unresolved + " calls whose word is no constant string (the player's name, a typed");
            Console.WriteLine("text compared with another). A translation keeps each word and its hints the same; the case does not count.");

            return 0;
        }

        /// <summary>Every non-empty string as (block:index, text).</summary>
        private static List<KeyValuePair<string, string>> AllStrings(UWStrings strings)
        {
            List<KeyValuePair<string, string>> all = new List<KeyValuePair<string, string>>();

            foreach (KeyValuePair<int, UWStringBlock> block in strings.Blocks)
            {
                for (int index = 1; index < block.Value.Strings.Count; index++)
                {
                    string text = block.Value.Strings[index];

                    if (!string.IsNullOrEmpty(text))
                        all.Add(new KeyValuePair<string, string>(block.Key.ToString(CultureInfo.InvariantCulture) + ":" + index, text));
                }
            }

            return all;
        }

        /// <summary>"3 strings (3586:12, 3:40, ...)" - the other strings that hold the word as a whole
        /// word, ignoring case; "no other string" when none does.</summary>
        private static string NamedIn(List<KeyValuePair<string, string>> all, string word, string ownKey)
        {
            List<string> keys = new List<string>();

            if (string.IsNullOrEmpty(word))
                return "(empty)";

            foreach (KeyValuePair<string, string> entry in all)
            {
                if (entry.Key != ownKey && UWConversationTextRules.ContainsWord(entry.Value, word))
                    keys.Add(entry.Key);
            }

            if (keys.Count == 0)
                return "no other string";

            return keys.Count + (keys.Count == 1 ? " string (" : " strings (") + string.Join(", ", keys.GetRange(0, Math.Min(4, keys.Count)))
                + (keys.Count > 4 ? ", ..." : string.Empty) + ")";
        }

        /// <summary>
        /// The calls of compare and contains whose argument is a variable holding a constant string -
        /// "PUSHI s, PUSHI_EFF v, SWAP, STO" puts string s into v; the call pushes its arguments' addresses
        /// (PUSHI_EFF), then their count (PUSHI), then CALLI. The function's name and the string's VM
        /// number; unresolved counts the calls without such an argument.
        /// </summary>
        private static List<KeyValuePair<string, int>> ComparedStrings(UWConversations.Conversation conversation, ref int unresolved)
        {
            List<KeyValuePair<string, int>> found = new List<KeyValuePair<string, int>>();
            Dictionary<int, string> functions = new Dictionary<int, string>();

            foreach (UWConversations.Import import in conversation.Imports)
            {
                if (import.IsFunction && (import.Name == "compare" || import.Name == "contains"))
                    functions[import.IdOrAddress] = import.Name;
            }

            if (functions.Count == 0)
                return found;

            // The instructions with their operands, in order.
            List<int> opcodes = new List<int>();
            List<int> operands = new List<int>();
            ushort[] code = conversation.Code;

            for (int at = 0; at < code.Length; at++)
            {
                int opcode = code[at];
                bool operand = opcode <= (int)UWConversationDisassembler.Opcode.OPNEG
                    && UWConversationDisassembler.HasImmediateOperand((UWConversationDisassembler.Opcode)opcode) && at + 1 < code.Length;

                opcodes.Add(opcode);
                operands.Add(operand ? code[++at] : -1);
            }

            const int Pushi = (int)UWConversationDisassembler.Opcode.PUSHI;
            const int PushiEff = (int)UWConversationDisassembler.Opcode.PUSHI_EFF;
            Dictionary<int, int> held = new Dictionary<int, int>();

            for (int at = 0; at < opcodes.Count; at++)
            {
                if (opcodes[at] == Pushi && at + 3 < opcodes.Count && opcodes[at + 1] == PushiEff
                    && opcodes[at + 2] == (int)UWConversationDisassembler.Opcode.SWAP && opcodes[at + 3] == (int)UWConversationDisassembler.Opcode.STO)
                {
                    held[operands[at + 1]] = operands[at];

                    continue;
                }

                if (opcodes[at] != (int)UWConversationDisassembler.Opcode.CALLI || !functions.TryGetValue(operands[at], out string name))
                    continue;

                bool resolved = false;

                // The count, then the arguments' addresses below it.
                if (at >= 1 && opcodes[at - 1] == Pushi)
                {
                    int count = operands[at - 1];

                    // contains(keyword, text): only the keyword, argument 0, the first pushed (UWConversationVM
                    // reads argument N at SP - count + N - 1); compare: either argument.
                    for (int argument = 0; argument < count && at - 2 - argument >= 0; argument++)
                    {
                        int push = at - 2 - argument;

                        if (name == "contains" && argument != count - 1)
                            continue;

                        if (opcodes[push] == PushiEff && held.TryGetValue(operands[push], out int stringNumber))
                        {
                            found.Add(new KeyValuePair<string, int>(name, stringNumber));
                            resolved = true;
                        }
                    }
                }

                if (!resolved)
                    unresolved++;
            }

            return found;
        }
    }
}
