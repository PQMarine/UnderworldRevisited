using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The conversations of CNV.ARK: as readable bytecode (the editor's conversation dump), and
    /// run without the game (the editor's conversation run) - the cross-check for the virtual
    /// machine (UWConversationVM): if the instruction set, jump targets and calling convention
    /// are right, readable dialogue comes out; if something is wrong, gibberish, an error or an
    /// endless loop - all three are noticeable at once.
    /// </summary>
    public static partial class Program
    {
        /// <summary>Answers before a single run is aborted, so that a conversation with a return
        /// loop does not run forever.</summary>
        private const int ConversationChoiceLimit = 12;

        /// <summary>The same for the run over every conversation.</summary>
        private const int ConversationAllChoiceLimit = 40;

        private static int DumpConversation(DumpContext context, List<string> args)
        {
            UWConversations conversations = context.Data.GameData.Conversations;

            if (conversations == null || !conversations.IsLoaded)
            {
                Console.Error.WriteLine("CNV.ARK not loaded.");

                return 4;
            }

            string run = TakeOption(args, "--run");
            string outputPath = TakeOption(args, "--out");
            string which = run ?? (args.Count > 0 ? args[0] : "all");
            bool all = string.Equals(which, "all", StringComparison.OrdinalIgnoreCase);
            int slot = 0;

            if (!all && (!Parse(which, out slot) || slot < 0 || slot >= conversations.SlotCount))
            {
                Console.Error.WriteLine("Which conversation? A slot from 0 to " + (conversations.SlotCount - 1) + ", or all.");

                return 1;
            }

            if (run != null)
                return all ? RunAllConversations(context.Data) : RunConversation(context.Data, slot);

            return all ? DisassembleAll(context.Data, outputPath) : DisassembleOne(context.Data, slot);
        }

        /// <summary>One conversation's bytecode with its name and string block.</summary>
        private static int DisassembleOne(DataImport data, int slot)
        {
            UWConversations.Conversation conversation = data.GameData.Conversations.GetConversation(slot);

            if (conversation == null)
            {
                Console.Error.WriteLine("Slot " + slot + " holds no conversation.");

                return 4;
            }

            Console.WriteLine(string.Format("--- Slot {0}, name '{1}', string block 0x{2:X4} ---",
                slot, PartnerName(data, slot), conversation.StringBlock));
            Console.Write(UWConversationDisassembler.Disassemble(conversation, data.GameData.Strings));

            return 0;
        }

        /// <summary>
        /// The overview of every conversation - doubles as the test of the parser: the names of
        /// the built-in functions must match uw-formats.txt 7.6.1 (babl_menu, babl_fmenu, print,
        /// get_quest, set_quest, ...), and each conversation's string block the blocks from
        /// 0x0E01 upwards. With --out every conversation's bytecode goes to conv_NNN.txt there
        /// (the original's content: never into the repository).
        /// </summary>
        private static int DisassembleAll(DataImport data, string outputPath)
        {
            UWConversations conversations = data.GameData.Conversations;
            int used = 0;
            int codeWords = 0;
            Dictionary<string, int> functionUse = new Dictionary<string, int>();

            if (outputPath != null)
                Directory.CreateDirectory(outputPath);

            for (int slot = 0; slot < conversations.SlotCount; slot++)
            {
                UWConversations.Conversation conversation = conversations.GetConversation(slot);

                if (conversation == null)
                    continue;

                used++;
                codeWords += conversation.Code.Length;

                foreach (UWConversations.Import import in conversation.Imports)
                {
                    if (!import.IsFunction)
                        continue;

                    functionUse.TryGetValue(import.Name, out int count);
                    functionUse[import.Name] = count + 1;
                }

                if (outputPath != null)
                    File.WriteAllText(Path.Combine(outputPath, string.Format("conv_{0:000}.txt", slot)),
                        UWConversationDisassembler.Disassemble(conversation, data.GameData.Strings));
            }

            Console.WriteLine(string.Format("{0} slots in CNV.ARK, {1} of them used, {2} words of code in total",
                conversations.SlotCount, used, codeWords));
            Console.WriteLine();
            Console.WriteLine("--- built-in functions, by frequency ---");

            // Most used first; equal counts by name, so the list is the same on every run.
            List<KeyValuePair<string, int>> sorted = new List<KeyValuePair<string, int>>(functionUse);
            sorted.Sort((a, b) => a.Value != b.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key));

            foreach (KeyValuePair<string, int> pair in sorted)
                Console.WriteLine(string.Format("  {0,-28} in {1} conversations", pair.Key, pair.Value));

            if (outputPath != null)
            {
                Console.WriteLine();
                Console.WriteLine("Full disassembly in " + outputPath);
            }

            return 0;
        }

        /// <summary>Runs every existing conversation, answering 1 every time, and counts how
        /// they end: errors grouped by message, and the functions no host implements here.</summary>
        private static int RunAllConversations(DataImport data)
        {
            int total = 0;
            int finished = 0;
            Dictionary<string, int> errors = new Dictionary<string, int>();
            Dictionary<string, int> unknown = new Dictionary<string, int>();

            for (int slot = 1; slot < data.GameData.Conversations.SlotCount; slot++)
            {
                UWConversations.Conversation conversation = data.GameData.Conversations.GetConversation(slot);

                if (conversation == null || conversation.Code == null || conversation.Code.Length == 0)
                    continue;

                total++;

                RecordingHost host = new RecordingHost(new StringBuilder());
                UWConversationVM vm = new UWConversationVM(conversation, host,
                    index => ConversationString(data, conversation.StringBlock, index), data.Session.Rules.Deviations.ConversationPatches);

                vm.SetImportedGlobal("play_name", 1);
                vm.SetImportedGlobal("npc_whoami", slot);
                vm.SetImportedGlobal("npc_attitude", 2);

                int choices = 0;

                while (true)
                {
                    UWConversationVM.RunState state = vm.Run();

                    if (state == UWConversationVM.RunState.Finished)
                    {
                        finished++;
                        break;
                    }

                    if (state == UWConversationVM.RunState.Failed)
                    {
                        // Numbers stripped from the message, so that similar errors are grouped.
                        Count(errors, System.Text.RegularExpressions.Regex.Replace(vm.Error, "[0-9]+", "N"));
                        break;
                    }

                    if (state != UWConversationVM.RunState.AwaitingChoice)
                        break;

                    choices++;

                    if (choices > ConversationAllChoiceLimit)
                    {
                        Count(errors, "too many choices");
                        break;
                    }

                    vm.SupplyChoice(1);
                }

                foreach (string name in host.UnknownCalls)
                    Count(unknown, name);
            }

            Console.WriteLine(string.Format("{0} of {1} conversations run through to the end.", finished, total));

            if (errors.Count > 0)
            {
                Console.WriteLine("Errors:");

                foreach (KeyValuePair<string, int> pair in errors)
                    Console.WriteLine(string.Format("  {0}x  {1}", pair.Value, pair.Key));
            }

            Console.WriteLine("Functions called but not implemented by this run's host:");

            foreach (KeyValuePair<string, int> pair in unknown)
                Console.WriteLine(string.Format("  {0,-24} {1}x", pair.Key, pair.Value));

            return 0;
        }

        private static void Count(Dictionary<string, int> counts, string key)
        {
            counts.TryGetValue(key, out int count);
            counts[key] = count + 1;
        }

        /// <summary>One conversation as a transcript: what the NPC says, the choices, the
        /// quest flags it sets and the functions it calls.</summary>
        private static int RunConversation(DataImport data, int slot)
        {
            StringBuilder output = new StringBuilder();
            UWConversations.Conversation conversation = data.GameData.Conversations.GetConversation(slot);

            output.AppendLine("=== Conversation " + slot + " (" + PartnerName(data, slot) + ")");

            if (conversation == null)
            {
                output.AppendLine("  no program");
                Console.Write(output.ToString());

                return 0;
            }

            RecordingHost host = new RecordingHost(output);
            UWConversationVM vm = new UWConversationVM(conversation, host,
                index => ConversationString(data, conversation.StringBlock, index), data.Session.Rules.Deviations.ConversationPatches);

            // A few game globals, so that placeholders like @GS name have something to show.
            vm.SetImportedGlobal("play_name", 1);
            vm.SetImportedGlobal("play_level", 5);
            vm.SetImportedGlobal("npc_whoami", slot);
            vm.SetImportedGlobal("npc_attitude", 2);
            vm.SetImportedGlobal("npc_talkedto", 0);
            vm.SetImportedGlobal("dungeon_level", 1);

            int choices = 0;

            while (true)
            {
                UWConversationVM.RunState state = vm.Run();

                if (state == UWConversationVM.RunState.Finished)
                {
                    output.AppendLine("  [End]");
                    break;
                }

                if (state == UWConversationVM.RunState.Failed)
                {
                    output.AppendLine("  [ERROR] " + vm.Error);
                    break;
                }

                if (state != UWConversationVM.RunState.AwaitingChoice)
                    break;

                for (int at = 0; at < vm.PendingChoices.Count; at++)
                    output.AppendLine(string.Format("    {0}) {1}", at + 1, CleanLine(vm.PendingChoices[at])));

                choices++;

                if (choices > ConversationChoiceLimit)
                {
                    output.AppendLine("  [aborted after " + ConversationChoiceLimit + " answers]");
                    break;
                }

                output.AppendLine("  -> choose 1");

                vm.SupplyChoice(1);
            }

            output.AppendLine();
            Console.Write(output.ToString());

            return 0;
        }

        private static string ConversationString(DataImport data, int block, int index)
        {
            try
            {
                if (!data.GameData.Strings.Blocks.ContainsKey(block))
                    return string.Empty;

                UWStringBlock stringBlock = data.GameData.Strings.Blocks[block];

                // The same offset by one as everywhere in this project: our parsed string blocks
                // lie one entry above the game's numbering. Without it Hagbard speaks a line too
                // early, and his greeting appears as the player's first answer option.
                int entryIndex = index + 1;

                if (entryIndex < 0 || entryIndex >= stringBlock.Strings.Count)
                    return string.Empty;

                return stringBlock.Strings[entryIndex].TrimEnd('\r', '\n');
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string PartnerName(DataImport data, int slot)
        {
            try
            {
                // As the game shows it: a German name's prefix comes off (IUWGrammar.PersonName).
                return data.GameData.Texts.Grammar.PersonName(data.GameData.Strings.Blocks[UWConversations.PartnerNameStringBlock]
                    .Strings[UWConversations.GetPartnerNameIndex(slot)].TrimEnd('\r', '\n'));
            }
            catch
            {
                return "?";
            }
        }

        private static string CleanLine(string text)
        {
            return text == null ? string.Empty : text.Replace("\n", " ").Replace("\r", string.Empty);
        }

        /// <summary>The host of a run without the game: records what is said and answers every
        /// question with a default (quest flags 0, random 1, unknown functions 0).</summary>
        private sealed class RecordingHost : UWConversationVM.IHost
        {
            private readonly StringBuilder _out;

            /// <summary>Names of the functions this host does not know, in the order first met.</summary>
            public readonly List<string> UnknownCalls = new List<string>();

            public RecordingHost(StringBuilder output)
            {
                _out = output;
            }

            public void Say(string text)
            {
                _out.AppendLine("  NPC: " + CleanLine(text));
            }

            public void Print(string text)
            {
                _out.AppendLine("  --  " + CleanLine(text));
            }

            public int GetQuest(int flag)
            {
                return 0;
            }

            public void SetQuest(int flag, int value)
            {
                _out.AppendLine(string.Format("  [Quest {0} := {1}]", flag, value));
            }

            public int Random(int maximum)
            {
                return 1;
            }

            public int CallUnknown(string name, int functionId, IReadOnlyList<int> arguments,
                IReadOnlyList<int> addresses, UWConversationVM vm)
            {
                StringBuilder argumentText = new StringBuilder();

                foreach (int argument in arguments)
                    argumentText.Append(argument).Append(' ');

                if (!UnknownCalls.Contains(name))
                    UnknownCalls.Add(name);

                _out.AppendLine(string.Format("  [{0}({1})]", name, argumentText.ToString().Trim()));

                return 0;
            }
        }
    }
}
