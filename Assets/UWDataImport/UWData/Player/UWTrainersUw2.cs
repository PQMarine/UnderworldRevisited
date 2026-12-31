#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S TEACHERS, read from the conversations themselves (the help's Mantras tab
    /// means nothing in the second game, which has no shrines - its skills are trained by people). A conversation
    /// teaches a skill where it calls x_skills(skill, value) with a value above 10000: the original then spends one of
    /// the player's skill points to advance that skill (uw2 conv/BABLHACK.C x_skills; 10000 only asks, 0 to 30 sets).
    /// Both arguments are constants the script stores into its memory just before the call - PUSHI c, PUSHI_EFF m,
    /// SWAP, STO - and then pushes by address (PUSHI_EFF m) with the argument count; this scan follows exactly that.
    /// Whatever a teacher wants first (a quest done, a mood) lies in each script's own branches and is not read: the
    /// list says who CAN teach what. Shipped: 16 conversations (self-check).
    ///
    /// ONLY CODE THE SCRIPT CAN REACH COUNTS: Dupre's script holds a sword lesson - its x_skills call and its two
    /// lines - that no CALL, JMP or branch leads to, left over from the writing; his offer is only axe and mace.
    /// The scan walks the code from its entry the way the machine runs it
    /// (Reachable) and takes only the calls on that path.
    /// </summary>
    public sealed class UWTrainersUw2
    {
        /// <summary>x_skills advances the skill for a skill point with a value above this.</summary>
        public const int AdvanceAbove = 10000;

        /// <summary>The import's name in the conversations.</summary>
        public const string SkillsFunction = "x_skills";

        private readonly UWConversations _conversations;

        private Dictionary<int, List<int>>? _all;

        /// <summary>The teachers of one conversation archive (UWGameData.TrainersUw2).</summary>
        public UWTrainersUw2(UWConversations conversations)
        {
            _conversations = conversations;
        }

        /// <summary>Every teaching conversation's slot with the skills it advances (in the order its script has them),
        /// read once.</summary>
        public Dictionary<int, List<int>> All => _all ?? (_all = Read());

        private Dictionary<int, List<int>> Read()
        {
            Dictionary<int, List<int>> all = new Dictionary<int, List<int>>();

            for (int slot = 0; slot < _conversations.SlotCount; slot++)
            {
                UWConversations.Conversation? conversation = null;

                try
                {
                    conversation = _conversations.GetConversation(slot);
                }
                catch (System.Exception)
                {
                    conversation = null;
                }

                List<int> skills = SkillsTaught(conversation);

                if (skills.Count > 0)
                    all[slot] = skills;
            }

            return all;
        }

        /// <summary>
        /// The name a teacher's conversation shows, as UWConversationSession takes it: the personal name of block 7, or -
        /// as the second game's get_name falls through - the object name of a creature that holds the conversation in the
        /// levels (slot 144's goblin has no personal name). Empty when
        /// neither is found.
        /// </summary>
        public string NameOf(int slot, UWGameSession session)
        {
            string name = session.Texts.Block(UWConversations.PartnerNameStringBlock, slot + UWConversations.PartnerNameOffset, string.Empty).Trim();

            if (name.Length > 0 || session.World.Levels == null)
                return name;

            foreach (UWLevel? level in session.World.Levels)
            {
                if (level == null || level.Masterlist == null)
                    continue;

                for (int at = 1; at < level.Masterlist.Count && at < MobileSlots; at++)
                    if (level.Masterlist[at] is UWNpc npc && npc.ID >= FirstCreature && npc.ID < CreatureEnd && npc.WhoAmI == slot)
                        return UWText.Capitalised(session.Texts.ObjectName(npc.ID));
            }

            return string.Empty;
        }

        /// <summary>The mobile objects of a level and the creatures' ids (0x40 to 0x7F).</summary>
        private const int MobileSlots = 256;

        private const int FirstCreature = 0x40;

        private const int CreatureEnd = 0x80;

        /// <summary>Whether the conversation in slot teaches anything.</summary>
        public bool Teaches(int slot)
        {
            return All.ContainsKey(slot);
        }

        /// <summary>The skills one conversation advances for a skill point, each once.</summary>
        public static List<int> SkillsTaught(UWConversations.Conversation? conversation)
        {
            List<int> skills = new List<int>();

            if (conversation == null)
                return skills;

            int function = -1;

            foreach (UWConversations.Import import in conversation.Imports)
                if (import.IsFunction && import.Name == SkillsFunction)
                    function = import.IdOrAddress;

            if (function < 0)
                return skills;

            ushort[] code = conversation.Code;
            bool[] reachable = Reachable(code);
            Dictionary<int, int> stored = new Dictionary<int, int>();
            List<int> opcodes = new List<int>();
            List<int> operands = new List<int>();

            for (int at = 0; at < code.Length; at++)
            {
                int op = code[at];
                int address = at;
                bool hasOperand = UWConversationDisassembler.HasImmediateOperand((UWConversationDisassembler.Opcode)op);
                int operand = hasOperand && at + 1 < code.Length ? code[at + 1] : 0;

                opcodes.Add(op);
                operands.Add(operand);

                if (hasOperand)
                    at++;

                int n = opcodes.Count;

                // PUSHI c, PUSHI_EFF m, SWAP, STO: memory m holds c.
                if (op == (int)UWConversationDisassembler.Opcode.STO && n >= 4
                    && opcodes[n - 2] == (int)UWConversationDisassembler.Opcode.SWAP
                    && opcodes[n - 3] == (int)UWConversationDisassembler.Opcode.PUSHI_EFF
                    && opcodes[n - 4] == (int)UWConversationDisassembler.Opcode.PUSHI)
                    stored[operands[n - 3]] = (short)operands[n - 4];

                if (op != (int)UWConversationDisassembler.Opcode.CALLI || operand != function || !reachable[address])
                    continue;

                // Back from the call: the argument count, then the two addresses pushed last (value, then skill) -
                // a PUSHI_EFF that a SWAP follows is a store's, not an argument.
                List<int> addresses = new List<int>();

                for (int back = n - 3; back >= 0 && addresses.Count < 2; back--)
                {
                    if (opcodes[back] != (int)UWConversationDisassembler.Opcode.PUSHI_EFF)
                        continue;

                    if (back + 1 < n && opcodes[back + 1] == (int)UWConversationDisassembler.Opcode.SWAP)
                        continue;

                    addresses.Add(operands[back]);
                }

                if (addresses.Count == 2 && stored.TryGetValue(addresses[0], out int value) && value > AdvanceAbove
                    && stored.TryGetValue(addresses[1], out int skill) && skill >= 0 && !skills.Contains(skill))
                    skills.Add(skill);
            }

            return skills;
        }

        /// <summary>
        /// The instructions the script can reach from its entry (address 0), as UWConversationVM runs it: JMP and CALL to
        /// their operand (a CALL also on, after its return), BRA to next + operand - 1, BEQ and BNE there and on, RET and
        /// EXIT_OP nowhere, every other instruction on to the next. No address is computed at run time - RET only goes
        /// back behind a CALL.
        /// </summary>
        private static bool[] Reachable(ushort[] code)
        {
            bool[] reachable = new bool[code.Length];
            Stack<int> open = new Stack<int>();

            open.Push(0);

            while (open.Count > 0)
            {
                int at = open.Pop();

                if (at < 0 || at >= code.Length || reachable[at])
                    continue;

                reachable[at] = true;

                UWConversationDisassembler.Opcode op = (UWConversationDisassembler.Opcode)code[at];
                bool hasOperand = UWConversationDisassembler.HasImmediateOperand(op);
                int operand = hasOperand && at + 1 < code.Length ? code[at + 1] : 0;
                int next = at + (hasOperand ? 2 : 1);
                int relative = next + (short)operand - 1;

                switch (op)
                {
                    case UWConversationDisassembler.Opcode.JMP:
                        open.Push(operand);
                        break;

                    case UWConversationDisassembler.Opcode.BRA:
                        open.Push(relative);
                        break;

                    case UWConversationDisassembler.Opcode.BEQ:
                    case UWConversationDisassembler.Opcode.BNE:
                        open.Push(relative);
                        open.Push(next);
                        break;

                    case UWConversationDisassembler.Opcode.CALL:
                        open.Push(operand);
                        open.Push(next);
                        break;

                    case UWConversationDisassembler.Opcode.RET:
                    case UWConversationDisassembler.Opcode.EXIT_OP:
                        break;

                    default:
                        open.Push(next);
                        break;
                }
            }

            return reachable;
        }
    }
}
