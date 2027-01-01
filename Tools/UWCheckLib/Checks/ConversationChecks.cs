using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The conversation's small rules: who answers, the patches, the keyword test and the saved
    /// base pointer of the virtual machine.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>UWClickRules.CreatureAnswers, see TalkTo_ovr100_0: Oradinar fleeing the
        /// player does not answer in the original.</summary>
        private void CheckTalkRefusal()
        {
            ExpectBool("talk: Oradinar withdrawing from the player, upset", UWClickRules.CreatureAnswers(136, 6, 1, 1, false, Session.Game.Conversation), false);
            ExpectBool("talk: the same, mellow and wandering", UWClickRules.CreatureAnswers(136, 8, 0, 2, false, Session.Game.Conversation), true);
            ExpectBool("talk: attacking someone else", UWClickRules.CreatureAnswers(136, 5, 7, 1, false, Session.Game.Conversation), true);
            ExpectBool("talk: hostile", UWClickRules.CreatureAnswers(136, 8, 0, 0, false, Session.Game.Conversation), false);
            ExpectBool("talk: hostile with goal 10", UWClickRules.CreatureAnswers(136, 10, 1, 0, false, Session.Game.Conversation), true);
            ExpectBool("talk: an ally attacking the player still answers", UWClickRules.CreatureAnswers(136, 5, 1, 3, true, Session.Game.Conversation), true);
            ExpectBool("talk: Rodrick always", UWClickRules.CreatureAnswers(0x8E, 5, 1, 0, false, Session.Game.Conversation), true);
        }

        /// <summary>UWConversationPatches: the trolls' news counter (conversation 288) starts at 0
        /// and the array is written one word on - in the VM's copy only.</summary>
        private void CheckConversationPatches(DataImport data)
        {
            UWConversations.Conversation trolls = data.GameData.Conversations != null ? data.GameData.Conversations.GetConversation(288) : null;

            if (trolls == null || trolls.Code == null || trolls.Code.Length < 927)
            {
                Fail("conversation patch: the generic trolls (288)", "not loaded");
                return;
            }

            ushort[] run = UWConversationPatches.GetCode(trolls);

            // Goldthirst (3): the gift answer that skipped the check calls it, and the first-gift loop jumps to the
            // appended nugget test, which goes on at 3168 or back to 1410.
            UWConversations.Conversation gold = data.GameData.Conversations.GetConversation(3);

            if (gold != null && gold.Code != null && gold.Code.Length > 1410)
            {
                ushort[] goldCode = UWConversationPatches.GetCode(gold);
                int blockStart = gold.Code.Length;

                Check.Str("conversation patch: Goldthirst's gift answer at 1053 calls 1580, patched 1356",
                    gold.Code[1054] + " " + goldCode[1054], "1580 1356");
                Check.Str("conversation patch: Goldthirst's first-gift loop jumps to the nugget test, which goes on at 3168 or 1410",
                    (goldCode[1408] == (ushort)UWConversationDisassembler.Opcode.JMP) + " " + (goldCode[1409] == blockStart) + " " + goldCode[blockStart + 13]
                    + " " + goldCode[blockStart + 17] + " " + goldCode[blockStart + 8], "True True 3168 1410 175");
            }
            else
                Fail("conversation patch: Goldthirst (3)", "not loaded");

            // Trisch (139): the plea chain's three jumps go past it, with the fixes and without them; without
            // them Goldthirst stays as loaded.
            UWConversations.Conversation trisch = data.GameData.Conversations.GetConversation(139);

            if (trisch != null && trisch.Code != null && trisch.Code.Length > 1426)
            {
                ushort[] with = UWConversationPatches.GetCode(trisch, true);
                ushort[] without = UWConversationPatches.GetCode(trisch, false);

                Check.Str("conversation patch: Trisch's three plea jumps, loaded, with the fixes, without them",
                    trisch.Code[1399] + " " + trisch.Code[1412] + " " + trisch.Code[1425] + " / " + with[1399] + " " + with[1412] + " "
                    + with[1425] + " / " + without[1399] + " " + without[1412] + " " + without[1425],
                    "1418 1418 1418 / 1426 1426 1426 / 1426 1426 1426");

                if (gold != null && gold.Code != null)
                    Check.Bool("conversation patch: without the fixes Goldthirst runs as loaded", UWConversationPatches.GetCode(gold, false) == gold.Code, true);
            }
            else
                Fail("conversation patch: Trisch (139)", "not loaded");

            // A patch takes only the words it expects: a copy with another word at 1054 is left alone.
            if (gold != null && gold.Code != null && gold.Code.Length > 1410)
            {
                ushort[] otherCode = (ushort[])gold.Code.Clone();

                otherCode[1054] = 1581;
                otherCode[1409] = 11;

                UWConversations.Conversation other = new UWConversations.Conversation { Game = UWGame.Uw1, Slot = 3, Code = otherCode };

                ExpectBool("conversation patch: other words at Goldthirst's places are left alone",
                    UWConversationPatches.GetCode(other) == otherCode, true);
            }

            ExpectInt("conversation patch: 869 is PUSHI 1 in the original", trolls.Code[870], 1);
            ExpectInt("conversation patch: the counter starts at 0 in the VM", run[870], 0);
            ExpectInt("conversation patch: 895 is PUSHI_EFF 1 in the original", trolls.Code[896], 1);
            ExpectInt("conversation patch: the array is written from local 2 in the VM", run[896], 2);
            ExpectInt("conversation patch: the none-left test stays at 0", run[926], 0);
            ExpectBool("conversation patch: the loaded code is untouched", run != trolls.Code, true);

            // The whole routine, run: one conversation per question, as the troll ends it after
            // the news. Six different ones, then "no new news" with every flag cleared, then again.
            var block = data.GameData.Strings.Blocks[trolls.StringBlock];
            int[] memory = new int[trolls.MemorySlots];
            List<string> heard = new List<string>();
            bool failed = false;

            for (int talk = 0; talk < 8; talk++)
            {
                FakeScriptHost host = new FakeScriptHost(_context) { RollDice = true };
                UWConversationVM vm = new UWConversationVM(trolls, host,
                    index => index + 1 >= 0 && index + 1 < block.Strings.Count ? block.Strings[index + 1].Trim() : string.Empty, Session.Rules.Deviations.ConversationPatches);

                vm.LoadMemory(memory);

                for (int step = 0; step < 20; step++)
                {
                    UWConversationVM.RunState state = vm.Run();

                    if (state == UWConversationVM.RunState.Failed)
                        failed = true;

                    if (state != UWConversationVM.RunState.AwaitingChoice)
                        break;

                    int newsIndex = vm.PendingChoices.FindIndex(choice => choice.Contains("news"));

                    vm.SupplyChoice((newsIndex < 0 ? vm.PendingChoices.Count - 1 : newsIndex) + 1);
                }

                vm.SaveMemory(memory);
                heard.Add(host.Said.Count > 0 ? host.Said[host.Said.Count - 1] : string.Empty);
            }

            ExpectBool("troll news: no conversation runs into the endless loop", failed, false);
            ExpectInt("troll news: six different news first", new HashSet<string>(heard.GetRange(0, 6)).Count, 6);
            ExpectBool("troll news: then \"no new news\"", heard[6].StartsWith("I have no new news"), true);
            ExpectBool("troll news: and it starts over", heard[7].Length > 0 && !heard[7].StartsWith("I have no new news"), true);
        }

        /// <summary>convert_string resolves a string put in for a placeholder in turn (Nelson's
        /// "@GS70SI1" chooses "Ah, @GS8, ..." and its @GS8 is resolved too); a string that names itself ends.</summary>
        private void CheckNestedPlaceholders()
        {
            Dictionary<int, string> strings = new Dictionary<int, string>
            {
                { 10, "@GS70" }, { 11, "Ah, @GS8, I long to know more." }, { 12, "Avatar" }, { 20, "@GS71" },
            };
            UWConversationVM vm = new UWConversationVM(null, new FakeScriptHost(_context),
                id => strings.TryGetValue(id, out string text) ? text : string.Empty, Session.Rules.Deviations.ConversationPatches);

            vm.WriteMemory(70, 11);
            vm.WriteMemory(8, 12);
            vm.WriteMemory(71, 20);

            Check.Str("placeholders: a line put in has its own placeholder resolved", vm.SubstitutedString(10), "Ah, Avatar, I long to know more.");
            Check.Bool("placeholders: a string that names itself ends", vm.SubstitutedString(20) != null, true);

            // AN INDEX IS A VARIABLE OF ITS OWN, ITS VALUE MINUS ONE ADDED (convert_string and AtIndex, conv/BABL.C; Miranda's
            // "@SS1SI10" names one of two cut lines). The fresh VM's frame starts at 0x1000
            // (UWConversationVM's StackStartAddress): the local n is memory 0x1000 + n; the globals 1, 2 and 10 hold the same
            // list and index for the G form, the local 6 the address 1 for the P form.
            Dictionary<int, string> list = new Dictionary<int, string>
            {
                { 30, "Talorus." }, { 31, "The Prison Tower." }, { 40, "@SS1SI10" }, { 41, "@SI1SI10" }, { 42, "@GI50C3" },
                { 43, "@PI6SI10" }, { 44, "@GS1GI10" },
            };
            UWConversationVM listVm = new UWConversationVM(null, new FakeScriptHost(_context),
                id => list.TryGetValue(id, out string text) ? text : string.Empty, Session.Rules.Deviations.ConversationPatches);

            const int Frame = 0x1000;

            listVm.WriteMemory(1, 30);
            listVm.WriteMemory(2, 31);
            listVm.WriteMemory(Frame + 1, 30);
            listVm.WriteMemory(Frame + 2, 31);
            listVm.WriteMemory(Frame + 6, 1);
            listVm.WriteMemory(52, 7);

            List<string> said = new List<string>();

            foreach (int at in new[] { 2, 1 })
            {
                listVm.WriteMemory(10, at);
                listVm.WriteMemory(Frame + 10, at);
                said.Add(listVm.SubstitutedString(40) + "|" + listVm.SubstitutedString(41) + "|" + listVm.SubstitutedString(43)
                    + "|" + listVm.SubstitutedString(44));
            }

            Check.Str("placeholders: an index variable picks the entry (@SS1SI10, @SI1SI10, @PI6SI10, @GS1GI10 with local 10 at 2, then 1; @GI50C3)",
                string.Join(" ; ", said) + " ; " + listVm.SubstitutedString(42),
                "The Prison Tower.|31|31|The Prison Tower. ; Talorus.|30|30|Talorus. ; 7");
        }

        /// <summary>UWConversationTextRules.ContainsWord after Contains_ovr093_ED4: the keyword as a
        /// whole word of the typed text, case aside.</summary>
        private static void CheckContainsWord()
        {
            ExpectBool("contains: the word itself", UWConversationTextRules.ContainsWord("rawstag", "rawstag"), true);
            ExpectBool("contains: any case", UWConversationTextRules.ContainsWord("Tell me of RAWSTAG!", "rawstag"), true);
            ExpectBool("contains: in a sentence", UWConversationTextRules.ContainsWord("the knight, please", "knight"), true);
            ExpectBool("contains: not a part of a word", UWConversationTextRules.ContainsWord("knightly", "knight"), false);
            ExpectBool("contains: not a part typed", UWConversationTextRules.ContainsWord("kn", "knight"), false);
            ExpectBool("contains: a later whole word after a part", UWConversationTextRules.ContainsWord("knights knight", "knight"), true);
            ExpectBool("contains: a digit is no boundary", UWConversationTextRules.ContainsWord("pit2", "pit"), false);
            ExpectBool("contains: empty text", UWConversationTextRules.ContainsWord("", "pit"), false);
        }

        /// <summary>UWConversationVM PUSHBP/POPBP: the saved base pointer counts from
        /// the stack, as in UW.EXE. A called function that writes element 0 of a local array
        /// overwrites its caller's saved base pointer with -1 (the generic Gray Goblin's do_offer
        /// function); the caller's locals must stay in the stack, not fall onto play_hp.</summary>
        private void CheckConversationBasePointer()
        {
            Check.Group("Conversation base pointer");

            const int PlayHpAddress = 4;

            ushort[] code =
            {
                0x22,               //  0 START
                0x13, 5,            //  1 CALL 5
                0x26,               //  3 EXIT_OP
                0x00,               //  4 NOP
                0x1A, 0x1C,         //  5 PUSHBP, SPTOBP - the caller
                0x16, 5, 0x1E,      //  7 PUSHI 5, ADDSP
                0x13, 20,           // 10 CALL 20
                0x17, 5,            // 12 PUSHI_EFF 5 - its fifth local
                0x16, 0, 0x20,      // 14 PUSHI 0, STO
                0x1D, 0x1B, 0x15,   // 17 BPTOSP, POPBP, RET
                0x1A, 0x1C,         // 20 PUSHBP, SPTOBP - the callee
                0x16, 3, 0x1E,      // 22 PUSHI 3, ADDSP
                0x16, 0, 0x17, 1,   // 25 PUSHI 0, PUSHI_EFF 1
                0x21,               // 29 OFFSET - element 0: the saved base pointer
                0x16, 1, 0x29,      // 30 PUSHI 1, OPNEG
                0x20,               // 33 STO
                0x1D, 0x1B, 0x15    // 34 BPTOSP, POPBP, RET
            };

            UWConversations.Conversation conversation = new UWConversations.Conversation
            {
                MemorySlots = 35,
                Code = code
            };

            conversation.Imports.Add(new UWConversations.Import
            {
                Name = "play_hp",
                IdOrAddress = PlayHpAddress,
                ImportType = UWConversations.VariableImportType
            });

            UWConversationVM vm = new UWConversationVM(conversation, new FakeScriptHost(_context), null, Session.Rules.Deviations.ConversationPatches);

            vm.SetImportedGlobal("play_hp", 113);

            UWConversationVM.RunState state = UWConversationVM.RunState.Running;

            for (int step = 0; step < 100 && state == UWConversationVM.RunState.Running; step++)
                state = vm.Run();

            ExpectBool("conversation: the hand-made program finishes", state == UWConversationVM.RunState.Finished, true);
            ExpectInt("conversation: play_hp untouched after a callee wrote -1 on the saved base pointer",
                vm.GetImportedGlobal("play_hp"), 113);
        }

        /// <summary>A built-in takes the arguments it needs from the top of the stack, whatever count the script gives; where
        /// one is missing, nothing happens (UWConversationVM.GetArgumentAddress). The calls are the scripts' own: a
        /// Trilkhai's get_quest, Altara's set_quest and a goblin guard's set_attitude in the second game,
        /// Sseetharee's set_race_attitude in the first.</summary>
        private void CheckConversationArguments()
        {
            Check.Str("arguments: get_quest with one", CalledWith("get_quest", 18), "get 18");
            Check.Str("arguments: get_quest with two asks for the last (conversation 59)", CalledWith("get_quest", 18, 1), "get 1");
            Check.Str("arguments: set_quest with two", CalledWith("set_quest", 11, 1), "set 11 1");
            Check.Str("arguments: set_quest with one sets nothing (conversation 45)", CalledWith("set_quest", 11), string.Empty);
            Check.Str("arguments: set_attitude with two", CalledWith("set_attitude", 140, 0), "set_attitude 140 0");
            Check.Str("arguments: set_attitude with one turns nobody (conversation 1)", CalledWith("set_attitude", 1), string.Empty);
            Check.Str("arguments: set_race_attitude with one turns nobody (conversation 15)", CalledWith("set_race_attitude", 3), string.Empty);
            Check.Str("arguments: a function of any count gets all it is given", CalledWith("babl_hack", 3, 2, 1), "babl_hack 3 2 1");
        }

        /// <summary>What a script's call of one function with these values brings to the host.</summary>
        private string CalledWith(string function, params int[] values)
        {
            const int FunctionId = 5;

            List<ushort> code = new List<ushort>();

            void Word(UWConversationDisassembler.Opcode opcode, int? operand = null)
            {
                code.Add((ushort)opcode);

                if (operand.HasValue)
                    code.Add((ushort)operand.Value);
            }

            // One local each, as the scripts' compiler lays them out, and one above them nobody writes.
            Word(UWConversationDisassembler.Opcode.START);
            Word(UWConversationDisassembler.Opcode.PUSHBP);
            Word(UWConversationDisassembler.Opcode.SPTOBP);
            Word(UWConversationDisassembler.Opcode.PUSHI, values.Length + 1);
            Word(UWConversationDisassembler.Opcode.ADDSP);

            for (int index = 0; index < values.Length; index++)
            {
                Word(UWConversationDisassembler.Opcode.PUSHI, values[index]);
                Word(UWConversationDisassembler.Opcode.PUSHI_EFF, index + 1);
                Word(UWConversationDisassembler.Opcode.SWAP);
                Word(UWConversationDisassembler.Opcode.STO);
                Word(UWConversationDisassembler.Opcode.PUSHI_EFF, index + 1);
            }

            Word(UWConversationDisassembler.Opcode.PUSHI, values.Length);
            Word(UWConversationDisassembler.Opcode.CALLI, FunctionId);
            Word(UWConversationDisassembler.Opcode.EXIT_OP);

            UWConversations.Conversation conversation = new UWConversations.Conversation { Code = code.ToArray() };
            conversation.Imports.Add(new UWConversations.Import { Name = function, IdOrAddress = FunctionId, ImportType = UWConversations.FunctionImportType });

            FakeScriptHost host = new FakeScriptHost(_context);
            UWConversationVM.RunState state = new UWConversationVM(conversation, host, null, false).Run();

            return state == UWConversationVM.RunState.Finished ? string.Join("; ", host.Calls) : state.ToString();
        }
    }
}
