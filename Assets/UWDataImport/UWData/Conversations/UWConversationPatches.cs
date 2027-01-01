#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// FIXES OF BUGS IN THE ORIGINAL'S CONVERSATION SCRIPTS - a deliberate deviation. The VM runs a patched copy of the
    /// code (UWConversationVM); the loaded conversation, and with it every export and tool, keeps the
    /// original words. A patch only applies where the word it replaces is what is expected, so a
    /// different cnv.ark is left alone. A DEVIATION SWITCH (deviations.conversationPatches,
    /// PatchesApplied): off, the VM runs the loaded words.
    /// </summary>
    public static class UWConversationPatches
    {
        /// <summary>Our fixes are applied by default (the rule set's deviations.conversationPatches).</summary>
        public const bool PatchesApplied = true;

        private struct Patch
        {
            /// <summary>The game whose conversation it is: the slots mean other partners in each.</summary>
            public UWGame Game;

            public int Slot;

            /// <summary>The operand word; the instruction's opcode sits in the word before it.</summary>
            public int Address;

            public UWConversationDisassembler.Opcode Opcode;

            public ushort Expected;

            public ushort Replacement;

            /// <summary>Code appended to the program: the instruction at Address - 1 becomes a JMP
            /// to it (Replacement is ignored then). The block must end with a jump of its own.</summary>
            public ushort[] Appended;

            /// <summary>Applied with the switch off too: where the original's run does what the patch does and
            /// only our machine's leftovers differ (Trisch) - a matter of playing as the original,
            /// not a fix.</summary>
            public bool Always;
        }

        private const ushort Jmp = (ushort)UWConversationDisassembler.Opcode.JMP;

        private const ushort PushiEff = (ushort)UWConversationDisassembler.Opcode.PUSHI_EFF;

        private const ushort Pushi = (ushort)UWConversationDisassembler.Opcode.PUSHI;

        private const ushort Fetchm = (ushort)UWConversationDisassembler.Opcode.FETCHM;

        private const ushort Opadd = (ushort)UWConversationDisassembler.Opcode.OPADD;

        private const ushort Sto = (ushort)UWConversationDisassembler.Opcode.STO;

        private const ushort Offset = (ushort)UWConversationDisassembler.Opcode.OFFSET;

        private const ushort Tsteq = (ushort)UWConversationDisassembler.Opcode.TSTEQ;

        private const ushort Beq = (ushort)UWConversationDisassembler.Opcode.BEQ;

        private const ushort Swap = (ushort)UWConversationDisassembler.Opcode.SWAP;

        private const ushort Calli = (ushort)UWConversationDisassembler.Opcode.CALLI;

        private const ushort Pop = (ushort)UWConversationDisassembler.Opcode.POP;

        private const ushort PushReg = (ushort)UWConversationDisassembler.Opcode.PUSH_REG;

        private const ushort Opor = (ushort)UWConversationDisassembler.Opcode.OPOR;

        /// <summary>find_inv's number in the second game's import table.</summary>
        private const ushort FindInvUw2 = 57;

        private const ushort Cornucopia = 132;

        private static readonly Patch[] s_patches =
        {
            // TRISCH'S PLEA (conversation 139, routine at code 1304). Each "No" to showing the Taper gets one plea by a
            // counter - "Please, may I see it?", "Please reconsider.", "I beg of thee, let me but look at it." - built as a
            // chain of three tests whose three jumps should go past it to 1426 (the counter's step) but go to 1418, the
            // TSTEQ of the third test. That TSTEQ then compares two words below the stack, unused locals of the routine's
            // 62. The original found them different and went on: one plea a "No". Ours found them equal and repeated the
            // plea until a pair differed - a dozen lines at once. WHY (UnderworldExhumed BABL.C load_script, CONVERSE.C):
            // the original's script memory (globals plus 0x800 stack words) comes from bab_malloc in the shared screen
            // workspace (get_workspace, convoScreen + 0x400) and is never cleared, so those locals hold whatever the
            // buffer held before (art, an earlier conversation) - two such words are hardly ever equal. Ours is a fresh
            // zeroed array, where they always are. The leftovers cannot be rebuilt, so this patch stands. The same wrong
            // jump (the switch's end fixed up six words short) sits five times in conversation 4, each behind a call that
            // ends the conversation, so never reached; no other UW1 or UW2 conversation has a jump onto an operator.
            // The three jumps go to 1426, ALWAYS: it plays as the original showed it.
            new Patch { Game = UWGame.Uw1, Slot = 139, Address = 1399, Opcode = UWConversationDisassembler.Opcode.JMP, Expected = 1418, Replacement = 1426, Always = true },
            new Patch { Game = UWGame.Uw1, Slot = 139, Address = 1412, Opcode = UWConversationDisassembler.Opcode.JMP, Expected = 1418, Replacement = 1426, Always = true },
            new Patch { Game = UWGame.Uw1, Slot = 139, Address = 1425, Opcode = UWConversationDisassembler.Opcode.JMP, Expected = 1418, Replacement = 1426, Always = true },

            // THE GENERIC TROLLS' NEWS (conversation 288, routine at code 857). The routine collects the
            // untold news into a local array with a counter that starts at ONE and so ends one above
            // their number - two bugs follow: the test for "none left" compares it with zero, so "I
            // have no new news for you." and the reset of the six told flags never came, and
            // random(counter) picks one entry too many, an array slot never written in that call
            // (the original then repeats a stale answer or breaks its own conversation, ours said
            // nothing; the same right after the reset). The counter starts at ZERO (869)
            // and the array is written one word further on (895), so the entries land where they
            // are read: the count is right for both the test and the random pick. THIRD, the loop
            // that clears the six flags after "no new news" (938-956) never counts its index on -
            // an endless loop the original never reached (ours aborted it after a million steps
            // with only the first flag cleared, so "no news" and the first news alternated): its BRA
            // back at 955 goes to an appended local8 += 1, then on to 938.
            new Patch { Game = UWGame.Uw1, Slot = 288, Address = 870, Opcode = UWConversationDisassembler.Opcode.PUSHI, Expected = 1, Replacement = 0 },
            new Patch { Game = UWGame.Uw1, Slot = 288, Address = 896, Opcode = UWConversationDisassembler.Opcode.PUSHI_EFF, Expected = 1, Replacement = 2 },
            new Patch
            {
                Game = UWGame.Uw1, Slot = 288, Address = 956, Opcode = UWConversationDisassembler.Opcode.BRA, Expected = 65518,
                Appended = new ushort[] { PushiEff, 8, PushiEff, 8, Fetchm, Pushi, 1, Opadd, Sto, Jmp, 938 }
            },

            // GOLDTHIRST'S FIRST GIFT (conversation 3, routine at code 1356): the first-gift check sums the values of what
            // lies in the trade area and takes all of it, but never looks for the large gold nugget (175) the way the
            // later-gift check at 3104 does (3156-3166), so a nugget given first went for "This is indeed a goodly gift" and
            // the jeweled axe (3460, take_from_npc(11)) was lost, on every first-gift route. The loop body's first
            // instruction (1408) jumps to an appended test local1[local13] == 175; on a nugget it goes on in 3104's own
            // nugget code at 3168 (that item alone, "Zounds!", the axe, attitude 3, end: 3460 -> 177 -> 18, EXIT_OP, so the
            // other routine's frame does not matter; its locals 16 and 18 lie inside 1356's 39), else it runs the replaced
            // PUSHI_EFF 12 and goes back to 1410. The BEQ's offset counts from its operand word, as the original's.
            new Patch
            {
                Game = UWGame.Uw1, Slot = 3, Address = 1409, Opcode = UWConversationDisassembler.Opcode.PUSHI_EFF, Expected = 12,
                Appended = new ushort[] { PushiEff, 13, Fetchm, PushiEff, 1, Offset, Fetchm, Pushi, 175, Tsteq, Beq, 3, Jmp, 3168, PushiEff, 12, Jmp, 1410 }
            },

            // GOLDTHIRST'S PASSWORD FOR NOTHING (conversation 3; reported on the RPG Codex, bug plan C): "I bring thee
            // this gift." after "It would be difficult to flatter..." calls 1580 (CALL at 1053), his thanks for a gift
            // already checked - the trade area is never looked at, and "Deco Morono" follows for nothing. Every other
            // gift answer calls the check at 1356 (1213, 1313); this one does now.
            new Patch { Game = UWGame.Uw1, Slot = 3, Address = 1054, Opcode = UWConversationDisassembler.Opcode.CALL, Expected = 1580, Replacement = 1356 },

            // RANTHRU'S BOOK (conversation 191): the search of the trade area copies the book's handle into local 11 (1786-1798),
            // but give_to_npc gets local 6 (1826), the array of everything selected: the first thing went, book or not, and
            // the book stayed. It gets local 11.
            new Patch { Game = UWGame.Uw1, Slot = 191, Address = 1827, Opcode = UWConversationDisassembler.Opcode.PUSHI_EFF, Expected = 6, Replacement = 11 },

            // FELIX'S THANKS WITHOUT AN END (the second game, conversation 8): "'twas merely my duty" goes to his line at 3413,
            // whose jump at 3416 goes back to that line. It goes on to the menu at 3344, as after his line at 3341, which asks
            // the same question.
            new Patch { Game = UWGame.Uw2, Slot = 8, Address = 3417, Opcode = UWConversationDisassembler.Opcode.JMP, Expected = 3413, Replacement = 3344 },

            // FELIX'S REWARD (the same conversation, start routine at 858): global 35 offers "How may I help thee now?" and is set
            // to "Freemis lives" (863-881, quest 10), so with Freemis dead before Felix asked for it, the offer, its answer
            // "But I already HAVE killed him." and the cornucopia behind it were out of reach. The flag stays set while Felix
            // holds the cornucopia too: global 35 = global 35 or find_inv(132, partner), called as conversation 105 does at
            // 2852. Locals 2 and 3 are the routine's own for arguments. Then the replaced PUSHI_EFF 1, and on at 884.
            new Patch
            {
                Game = UWGame.Uw2, Slot = 8, Address = 883, Opcode = UWConversationDisassembler.Opcode.PUSHI_EFF, Expected = 1,
                Appended = new ushort[]
                {
                    Pushi, 35, Pushi, 35, Fetchm,
                    Pushi, Cornucopia, PushiEff, 2, Swap, Sto, PushiEff, 2,
                    Pushi, 0, PushiEff, 3, Swap, Sto, PushiEff, 3,
                    Pushi, 2, Calli, FindInvUw2, Pop, Pop, Pop, PushReg,
                    Opor, Sto, PushiEff, 1, Jmp, 884
                }
            },
        };

        /// <summary>The code the VM runs for this conversation: a patched copy, or the loaded
        /// words themselves when no patch applies.</summary>
        public static ushort[] GetCode(UWConversations.Conversation conversation, bool fixes = true)
        {
            ushort[] code = conversation.Code;

            foreach (Patch patch in s_patches)
            {
                if (!fixes && !patch.Always)
                    continue;

                if (patch.Game != conversation.Game || patch.Slot != conversation.Slot || patch.Address < 1 || patch.Address >= code.Length
                    || code[patch.Address - 1] != (ushort)patch.Opcode || code[patch.Address] != patch.Expected)
                    continue;

                if (code == conversation.Code)
                    code = (ushort[])conversation.Code.Clone();

                if (patch.Appended == null)
                {
                    code[patch.Address] = patch.Replacement;
                    continue;
                }

                int at = code.Length;

                System.Array.Resize(ref code, at + patch.Appended.Length);
                System.Array.Copy(patch.Appended, 0, code, at, patch.Appended.Length);

                code[patch.Address - 1] = Jmp;
                code[patch.Address] = (ushort)at;
            }

            return code;
        }
    }
}
