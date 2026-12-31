#nullable enable

using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Disassembles the bytecode of a conversation into readable text (uw-formats.txt 7.4).
    ///
    /// The purpose is not beauty but traceability: as long as the machine itself
    /// does not run, this is the only way to see what a conversation actually
    /// does - which game variables it reads, which built-in functions it calls and at
    /// which point it outputs text.
    /// </summary>
    public static class UWConversationDisassembler
    {
        public enum Opcode
        {
            NOP = 0x00,
            OPADD = 0x01,
            OPMUL = 0x02,
            OPSUB = 0x03,
            OPDIV = 0x04,
            OPMOD = 0x05,
            OPOR = 0x06,
            OPAND = 0x07,
            OPNOT = 0x08,
            TSTGT = 0x09,
            TSTGE = 0x0A,
            TSTLT = 0x0B,
            TSTLE = 0x0C,
            TSTEQ = 0x0D,
            TSTNE = 0x0E,
            JMP = 0x0F,
            BEQ = 0x10,
            BNE = 0x11,
            BRA = 0x12,
            CALL = 0x13,
            CALLI = 0x14,
            RET = 0x15,
            PUSHI = 0x16,
            PUSHI_EFF = 0x17,
            POP = 0x18,
            SWAP = 0x19,
            PUSHBP = 0x1A,
            POPBP = 0x1B,
            SPTOBP = 0x1C,
            BPTOSP = 0x1D,
            ADDSP = 0x1E,
            FETCHM = 0x1F,
            STO = 0x20,
            OFFSET = 0x21,
            START = 0x22,
            SAVE_REG = 0x23,
            PUSH_REG = 0x24,
            STRCMP = 0x25,
            EXIT_OP = 0x26,
            SAY_OP = 0x27,
            RESPOND_OP = 0x28,
            OPNEG = 0x29
        }

        /// <summary>Instructions with an immediate operand in the next word.</summary>
        public static bool HasImmediateOperand(Opcode opcode)
        {
            switch (opcode)
            {
                case Opcode.JMP:
                case Opcode.BEQ:
                case Opcode.BNE:
                case Opcode.BRA:
                case Opcode.CALL:
                case Opcode.CALLI:
                case Opcode.PUSHI:
                case Opcode.PUSHI_EFF:
                    return true;

                default:
                    return false;
            }
        }

        /// <summary>
        /// Disassembles the whole program. strings may be null; if it is set, the matching
        /// conversation text is appended as a comment for PUSHI - that is what makes the
        /// output truly readable, because text output then appears right where it happens.
        /// </summary>
        public static string Disassemble(UWConversations.Conversation conversation, UWStrings strings)
        {
            StringBuilder output = new StringBuilder();

            output.AppendLine(string.Format("; Conversation {0}, string block 0x{1:X4}, {2} memory slots, {3} imports, {4} words of code",
                conversation.Slot, conversation.StringBlock, conversation.MemorySlots,
                conversation.Imports.Count, conversation.Code.Length));

            for (int index = 0; index < conversation.Imports.Count; index++)
            {
                UWConversations.Import import = conversation.Imports[index];
                output.AppendLine(string.Format(";   import {0,-24} {1,-4} {2}",
                    import.Name, import.IdOrAddress, import.IsFunction ? "function" : "variable"));
            }

            output.AppendLine();

            for (int position = 0; position < conversation.Code.Length; position++)
            {
                ushort word = conversation.Code[position];
                Opcode opcode = (Opcode)word;
                string name = word <= (int)Opcode.OPNEG ? opcode.ToString() : string.Format("?0x{0:X4}", word);

                if (word <= (int)Opcode.OPNEG && HasImmediateOperand(opcode) && position + 1 < conversation.Code.Length)
                {
                    ushort operand = conversation.Code[position + 1];
                    string comment = DescribeOperand(conversation, opcode, operand, strings);

                    output.AppendLine(string.Format("{0,5}: {1,-10} {2,-6}{3}", position, name, operand, comment));
                    position++;
                }
                else
                {
                    output.AppendLine(string.Format("{0,5}: {1}", position, name));
                }
            }

            return output.ToString();
        }

        private static string DescribeOperand(UWConversations.Conversation conversation, Opcode opcode,
            ushort operand, UWStrings strings)
        {
            if (opcode == Opcode.CALLI)
            {
                foreach (UWConversations.Import import in conversation.Imports)
                {
                    if (import.IsFunction && import.IdOrAddress == operand)
                        return "   ; " + import.Name;
                }

                return "   ; unknown built-in function";
            }

            if (opcode == Opcode.PUSHI && strings != null)
            {
                string? text = TryGetString(strings, conversation.StringBlock, operand);

                if (!string.IsNullOrEmpty(text))
                {
                    // With a question mark, because PUSHI has both roles: string number AND a quite
                    // ordinary number (variable offset, comparison value, loop counter).
                    // Statically this cannot be told apart - only whoever uses the value
                    // decides it. The annotation is therefore a hint, not a
                    // statement.
                    return "   ; ?\"" + text.Replace("\n", " ").Replace("\r", string.Empty) + "\"";
                }
            }

            return string.Empty;
        }

        private static string? TryGetString(UWStrings strings, int block, int index)
        {
            // The conversation's string n stands one higher in our numbering, as the session reads it when the
            // game plays (UWConversationSession.GetConversationString).
            if (index < 0 || !strings.TryGetString(block, index + 1, out string? result))
                return null;

            return string.IsNullOrWhiteSpace(result) ? null : result.TrimEnd('\r', '\n');
        }
    }
}
