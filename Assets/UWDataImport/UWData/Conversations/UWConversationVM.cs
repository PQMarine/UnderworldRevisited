#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The virtual machine that executes a conversation (uw-formats.txt 7.3 to 7.5).
    ///
    /// A conversation is a small program: 16-bit words as instructions, a memory of
    /// 64k words, three registers (BP base pointer, SP stack pointer, RV return value). The
    /// texts are not in the program but in a separate string block; the program
    /// only names numbers.
    ///
    /// Everything that acts from the conversation on the world - showing text, presenting
    /// a choice, reading quest flags, trading items - goes through IHost. This class
    /// knows neither Unity nor the savegame.
    ///
    /// PAUSING AND RESUMING: a choice needs the player. Instead of blocking,
    /// Run() then reports AwaitingChoice and remembers the position; as soon as the answer
    /// is there, it continues with SupplyChoice(). That is why the whole state is a field of this
    /// class and not a local variable.
    /// </summary>
    public class UWConversationVM
    {
        public enum RunState
        {
            /// <summary>Still running - call Run() again.</summary>
            Running,

            /// <summary>Needs an answer from the player, see PendingChoices.</summary>
            AwaitingChoice,

            /// <summary>Needs typed text (babl_ask), see SupplyTypedInput.</summary>
            AwaitingInput,

            /// <summary>The conversation is over.</summary>
            Finished,

            /// <summary>Aborted, see Error.</summary>
            Failed
        }

        /// <summary>
        /// What the virtual machine needs from outside. The numbers are the
        /// function numbers from the import table (uw-formats.txt 7.6).
        /// </summary>
        public interface IHost
        {
            /// <summary>The NPC says something (SAY_OP and "say").</summary>
            void Say(string text);

            /// <summary>Text without a speaker ("print"), such as scene descriptions.</summary>
            void Print(string text);

            /// <summary>Read a quest flag.</summary>
            int GetQuest(int flag);

            /// <summary>Set a quest flag.</summary>
            void SetQuest(int flag, int value);

            /// <summary>Random number from 1 up to and including maximum.</summary>
            int Random(int maximum);

            /// <summary>
            /// A function this machine does not know itself. The return value is the value
            /// for the result register. arguments[0] is the FIRST argument in the
            /// order the caller pushed them - the values have already been fetched
            /// from behind the pointers. addresses are the pointers themselves, for
            /// functions that WRITE SOMETHING BACK (find_barter_total fills an array),
            /// and vm the machine, to read and write there (trade: the lists
            /// of preferences lie in the conversation's memory). The game's session looks the name
            /// up in UWConversationFunctionTable.
            /// </summary>
            int CallUnknown(string name, int functionId, IReadOnlyList<int> arguments,
                IReadOnlyList<int> addresses, UWConversationVM vm);
        }

        /// <summary>An argument of CallUnknown by its index, 0 when the call passed fewer - one
        /// helper for all hosts.</summary>
        internal static int Argument(IReadOnlyList<int>? arguments, int index)
        {
            return arguments != null && index < arguments.Count ? arguments[index] : 0;
        }

        /// <summary>
        /// Fills the start of memory from the conversation's persistent memory (see
        /// UWConversationGlobals) - before the imported globals, which are set on top of it,
        /// as in the reference.
        /// </summary>
        public void LoadMemory(int[]? words)
        {
            if (words == null)
                return;

            for (int index = 0; index < words.Length && index < StackStartAddress; index++)
                _memory[index] = (ushort)words[index];
        }

        /// <summary>The counterpart at the end: the same addresses back into persistent memory.</summary>
        public void SaveMemory(int[]? words)
        {
            if (words == null)
                return;

            for (int index = 0; index < words.Length && index < StackStartAddress; index++)
                words[index] = _memory[index];
        }

        /// <summary>A word of the conversation memory, signed.</summary>
        public int ReadMemory(int address)
        {
            return Read(address);
        }

        public void WriteMemory(int address, int value)
        {
            Write(address, value);
        }

        /// <summary>Reads an imported game global, if the conversation imports it
        /// at all. Without this distinction, writing back would write a zero for everything
        /// a conversation does not know - Bragit would turn hostile after the conversation because
        /// his attitude would end up at zero.</summary>
        public bool TryGetImportedGlobal(string name, out int value)
        {
            foreach (UWConversations.Import import in Imports)
            {
                if (!import.IsFunction && import.Name == name)
                {
                    value = Read(import.IdOrAddress);
                    return true;
                }
            }

            value = 0;
            return false;
        }

        /// <summary>An imported game global, or 0 if the conversation does not
        /// know it.</summary>
        public int GetImportedGlobal(string name)
        {
            foreach (UWConversations.Import import in Imports)
            {
                if (!import.IsFunction && import.Name == name)
                    return Read(import.IdOrAddress);
            }

            return 0;
        }

        private const int MemorySize = 0x10000;

        private const int StackStartAddress = 0x1000;

        private const string BablMenuFunction = "babl_menu";

        private const string BablFMenuFunction = "babl_fmenu";

        private const string PrintFunction = "print";

        /// <summary>babl_ask: the player types an answer; the result is the
        /// string number of what was typed (the reference appends the text to the string block).
        /// </summary>
        private const string BablAskFunction = "babl_ask";

        private const string RandomFunction = "random";

        private const string SayFunction = "say";

        private const string GetQuestFunction = "get_quest";

        private const string SetQuestFunction = "set_quest";

        /// <summary>Guard against infinite loops in foreign code. A conversation does not need
        /// a million steps; if the number is reached, something is wrong.</summary>
        private const int MaxSteps = 1000000;

        /// <summary>A CALL with this target has none (see CALL): the conversation ends there.</summary>
        private const int NoTarget = 0xFFFF;

        private readonly UWConversations.Conversation? _conversation;

        /// <summary>The code this machine runs - the conversation's own words with the script fixes
        /// of UWConversationPatches.</summary>
        private IReadOnlyList<UWConversations.Import> Imports =>
            _conversation != null ? _conversation.Imports : (IReadOnlyList<UWConversations.Import>)Array.Empty<UWConversations.Import>();

        private readonly ushort[] _code;

        private readonly IHost _host;

        private readonly Func<int, string>? _getString;

        private readonly ushort[] _memory = new ushort[MemorySize];

        private int _instructionPointer;
        private int _basePointer;
        private int _stackPointer;
        private int _resultRegister;
        private bool _finished;
        private bool _started;

        /// <summary>After RunState.AwaitingChoice: the texts the player
        /// chooses from. The answer is the ONE-based index into this list.</summary>
        public List<string> PendingChoices { get; } = new List<string>();

        /// <summary>What went wrong, if RunState.Failed came.</summary>
        public string? Error { get; private set; }

        /// <summary>The partner said or the script printed the conversation's string of this number (the machine's numbering) - for
        /// what the character learns from it (UWKnowledge, GitHub issue 19).</summary>
        public Action<int>? Said { get; set; }

        public UWConversationVM(UWConversations.Conversation? conversation, IHost host, Func<int, string>? getString, bool patches)
        {
            _conversation = conversation;
            // The fixes with the switch on (patches, deviations.conversationPatches); the patches that only make ours play as the original always.
            _code = conversation == null ? Array.Empty<ushort>()
                : UWConversationPatches.GetCode(conversation, patches);
            _host = host;
            _getString = getString;

            // The stack starts far above the variables: 0 to 31 are the imported
            // game globals (the import table names their addresses, up to 31), from 32
            // on are the private globals. 0x1000 leaves plenty of room in between, and the
            // memory holds 64k words.
            _stackPointer = StackStartAddress;
            _basePointer = _stackPointer;
        }

        /// <summary>Sets an imported game global at its address from the
        /// import table.</summary>
        public void SetImportedGlobal(string name, int value)
        {
            foreach (UWConversations.Import import in Imports)
            {
                if (import.IsFunction || import.Name != name)
                    continue;

                if (import.IdOrAddress >= 0 && import.IdOrAddress < _memory.Length)
                    _memory[import.IdOrAddress] = (ushort)value;

                return;
            }
        }

        /// <summary>The answer to a choice, one-based as in the original.</summary>
        public void SupplyChoice(int choice)
        {
            // babl_fmenu returns the string number of the chosen entry, babl_menu the position.
            if (_pendingChoiceIsString && choice >= 1 && choice <= _pendingChoiceStrings.Count)
                SetCallResult(_pendingChoiceStrings[choice - 1]);
            else
                SetCallResult(choice);

            PendingChoices.Clear();
            _pendingChoiceStrings.Clear();
            _pendingChoiceIsString = false;
        }

        private readonly List<int> _pendingChoiceStrings = new List<int>();

        private bool _pendingChoiceIsString;

        /// <summary>The typed answer to babl_ask, as a string number.</summary>
        public void SupplyTypedInput(int stringNumber)
        {
            SetCallResult(stringNumber);
        }

        /// <summary>
        /// The result of an imported function: into the result register AND over the word on
        /// top of the stack, the argument count, as CallImportedFunction_ovr093_1FBD does. The
        /// caller pops that word, but a broken frame (see PUSHBP) can read it again later.
        /// </summary>
        private void SetCallResult(int value)
        {
            _resultRegister = value;

            if (_stackPointer >= 0 && _stackPointer < _memory.Length)
                _memory[_stackPointer] = (ushort)value;
        }

        /// <summary>
        /// Runs until the conversation needs an answer or is over.
        /// </summary>
        public RunState Run()
        {
            if (_finished)
                return RunState.Finished;

            if (_conversation == null || _code.Length == 0)
            {
                Error = "No program present.";
                return RunState.Failed;
            }

            for (int step = 0; step < MaxSteps; step++)
            {
                if (_instructionPointer < 0 || _instructionPointer >= _code.Length)
                {
                    Error = string.Format("Instruction pointer {0} lies outside the program.", _instructionPointer);
                    return RunState.Failed;
                }

                RunState state = ExecuteOne();

                if (state != RunState.Running)
                    return state;
            }

            Error = "Too many steps - probably an infinite loop.";

            return RunState.Failed;
        }

        private RunState ExecuteOne()
        {
            UWConversationDisassembler.Opcode opcode =
                (UWConversationDisassembler.Opcode)_code[_instructionPointer];

            int operand = 0;

            if (UWConversationDisassembler.HasImmediateOperand(opcode))
            {
                if (_instructionPointer + 1 >= _code.Length)
                {
                    Error = "Operand missing at end of program.";
                    return RunState.Failed;
                }

                operand = _code[_instructionPointer + 1];
            }

            int next = _instructionPointer + (UWConversationDisassembler.HasImmediateOperand(opcode) ? 2 : 1);

            switch (opcode)
            {
                case UWConversationDisassembler.Opcode.NOP:
                    break;

                case UWConversationDisassembler.Opcode.OPADD:
                    Binary((a, b) => a + b);
                    break;

                case UWConversationDisassembler.Opcode.OPMUL:
                    Binary((a, b) => a * b);
                    break;

                // For the non-commutative operations s[1] is the left value: the one pushed
                // first is on the left. Hence b - a and not a - b.
                case UWConversationDisassembler.Opcode.OPSUB:
                    Binary((a, b) => b - a);
                    break;

                case UWConversationDisassembler.Opcode.OPDIV:
                    Binary((a, b) => a == 0 ? 0 : b / a);
                    break;

                case UWConversationDisassembler.Opcode.OPMOD:
                    Binary((a, b) => a == 0 ? 0 : b % a);
                    break;

                case UWConversationDisassembler.Opcode.OPOR:
                    Binary((a, b) => (a != 0 || b != 0) ? 1 : 0);
                    break;

                case UWConversationDisassembler.Opcode.OPAND:
                    Binary((a, b) => (a != 0 && b != 0) ? 1 : 0);
                    break;

                case UWConversationDisassembler.Opcode.OPNOT:
                    Push(Pop() == 0 ? 1 : 0);
                    break;

                case UWConversationDisassembler.Opcode.TSTGT:
                    Binary((a, b) => b > a ? 1 : 0);
                    break;

                case UWConversationDisassembler.Opcode.TSTGE:
                    Binary((a, b) => b >= a ? 1 : 0);
                    break;

                case UWConversationDisassembler.Opcode.TSTLT:
                    Binary((a, b) => b < a ? 1 : 0);
                    break;

                case UWConversationDisassembler.Opcode.TSTLE:
                    Binary((a, b) => b <= a ? 1 : 0);
                    break;

                case UWConversationDisassembler.Opcode.TSTEQ:
                    Binary((a, b) => a == b ? 1 : 0);
                    break;

                case UWConversationDisassembler.Opcode.TSTNE:
                    Binary((a, b) => a != b ? 1 : 0);
                    break;

                case UWConversationDisassembler.Opcode.JMP:
                    _instructionPointer = operand;
                    return RunState.Running;

                case UWConversationDisassembler.Opcode.BEQ:
                    if (Pop() == 0)
                    {
                        _instructionPointer = next + ToSigned(operand) - 1;
                        return RunState.Running;
                    }

                    break;

                case UWConversationDisassembler.Opcode.BNE:
                    if (Pop() != 0)
                    {
                        _instructionPointer = next + ToSigned(operand) - 1;
                        return RunState.Running;
                    }

                    break;

                case UWConversationDisassembler.Opcode.BRA:
                    _instructionPointer = next + ToSigned(operand) - 1;
                    return RunState.Running;

                case UWConversationDisassembler.Opcode.CALL:
                    // A CALL TO 65535 ENDS THE CONVERSATION: the jump target the data never got (Sseetharee,
                    // conversation 15 at 1411, answer "Why not?" - the only one in the first game). The original
                    // checks nothing and runs on past the code; in DOSBox the conversation simply ends, after the
                    // usual two seconds. Ours ends it the same way, not as an error.
                    if (operand == NoTarget)
                    {
                        _finished = true;
                        return RunState.Finished;
                    }

                    Push(next);
                    _instructionPointer = operand;
                    return RunState.Running;

                case UWConversationDisassembler.Opcode.CALLI:
                {
                    _instructionPointer = next;

                    RunState state = CallImported(operand);

                    return state;
                }

                // AN EMPTY STACK ENDS THE CONVERSATION (RET_ovr093_1EFB: StackPtr <= 0 returns 0,
                // which stops Conversation_VM_ovr093_176E). A main function that returns ends
                // here, and so does a conversation whose frames a callee has broken: the generic
                // Gray Goblin's trade leaves its caller one word below the stack (see PUSHBP), and
                // its next return ends the talk - in the original after "Farewell".
                case UWConversationDisassembler.Opcode.RET:
                    if (_stackPointer - StackStartAddress <= 0)
                    {
                        _finished = true;
                        return RunState.Finished;
                    }

                    _instructionPointer = Pop();
                    return RunState.Running;

                case UWConversationDisassembler.Opcode.PUSHI:
                    Push(operand);
                    break;

                case UWConversationDisassembler.Opcode.PUSHI_EFF:
                    Push(_basePointer + ToSigned(operand));
                    break;

                // Discard, NOT into the result register: after a call the caller
                // clears its arguments with POP and then fetches the result with
                // PUSH_REG. If POP overwrote the register, it would be destroyed
                // exactly when it is needed.
                case UWConversationDisassembler.Opcode.POP:
                    Pop();
                    break;

                case UWConversationDisassembler.Opcode.SWAP:
                {
                    int top = Pop();
                    int below = Pop();

                    Push(top);
                    Push(below);

                    break;
                }

                // THE SAVED BASE POINTER IS RELATIVE TO THE STACK, as in UW.EXE (PUSHBP_ovr093_19B2,
                // POPBP_ovr093_19CE): there the stack begins right after the conversation's memory
                // slots and BasePtr counts from that start (PUSHI_EFF_ovr093_1A54 adds
                // NoOfMemorySlots). Some compiled code writes element 0 of a local array, which
                // OFFSET (base + index - 1, same in UW.EXE) puts on the saved base pointer - the
                // generic Gray Goblin's do_offer function stores -1 there. In the original the
                // caller's frame then starts one word below the stack, its locals still inside
                // the stack. With an absolute address -1 would make the caller's locals
                // addresses 0 to 31 - the imported globals: after a trade the goblin conversation
                // would write 0 into play_hp and the player would die.
                case UWConversationDisassembler.Opcode.PUSHBP:
                    Push(_basePointer - StackStartAddress);
                    break;

                case UWConversationDisassembler.Opcode.POPBP:
                    _basePointer = StackStartAddress + Pop();
                    break;

                case UWConversationDisassembler.Opcode.SPTOBP:
                    _basePointer = _stackPointer;
                    break;

                case UWConversationDisassembler.Opcode.BPTOSP:
                    _stackPointer = _basePointer;
                    break;

                case UWConversationDisassembler.Opcode.ADDSP:
                    _stackPointer += Pop();
                    break;

                case UWConversationDisassembler.Opcode.FETCHM:
                    Push(Read(Pop()));
                    break;

                case UWConversationDisassembler.Opcode.STO:
                {
                    int value = Pop();
                    int address = Pop();

                    TraceStore?.Invoke(_instructionPointer, address, value);

                    Write(address, value);

                    break;
                }

                case UWConversationDisassembler.Opcode.OFFSET:
                {
                    int index = Pop();
                    int address = Pop();

                    Push(address + index - 1);

                    break;
                }

                case UWConversationDisassembler.Opcode.START:
                    _started = true;
                    break;

                // Reads the top without taking it (SAVE_REG_ovr093_1A8B) - the compiled code
                // follows it with a POP of its own.
                case UWConversationDisassembler.Opcode.SAVE_REG:
                    _resultRegister = _stackPointer >= 0 && _stackPointer < _memory.Length
                        ? ToSigned(_memory[_stackPointer])
                        : 0;
                    break;

                case UWConversationDisassembler.Opcode.PUSH_REG:
                    Push(_resultRegister);
                    break;

                case UWConversationDisassembler.Opcode.EXIT_OP:
                    _finished = true;
                    return RunState.Finished;

                case UWConversationDisassembler.Opcode.SAY_OP:
                {
                    int said = Pop();

                    _host.Say(GetSubstitutedString(said));
                    Said?.Invoke(said);
                    break;
                }

                case UWConversationDisassembler.Opcode.OPNEG:
                    Push(-Pop());
                    break;

                // According to uw-formats.txt, STRCMP and RESPOND_OP do not occur in uw1 ("I
                // haven't yet encountered these in the wild"). They are deliberately
                // skipped instead of guessed - if one of them does turn up, it will show
                // up at the latest when comparing with the original.
                case UWConversationDisassembler.Opcode.STRCMP:
                case UWConversationDisassembler.Opcode.RESPOND_OP:
                    break;

                default:
                    Error = string.Format("Unknown instruction 0x{0:X4} at position {1}.",
                        _code[_instructionPointer], _instructionPointer);

                    return RunState.Failed;
            }

            _instructionPointer = next;

            return RunState.Running;
        }

        /// <summary>
        /// Calls an imported function. The known ones are served here, everything else
        /// goes to the host.
        /// </summary>
        private RunState CallImported(int functionId)
        {
            string name = GetImportName(functionId);

            // BY NAME, as bab_fun binds them: the numbers are the conversation's import table's, and the second
            // game's run on from the first's (get_quest 0x12 there, 0xF here).
            switch (name)
            {
                case BablMenuFunction:
                case BablFMenuFunction:
                {
                    // babl_menu gets a pointer to a 0-terminated list of
                    // string numbers as its only argument, babl_fmenu two lists:
                    // first argument the flag list, second the string list.
                    // Only entries with a non-zero flag appear, and the result is
                    // the STRING NUMBER, not the list position - the conversation code then compares
                    // against string numbers (the reference babl_fmenu.cs; with Garamon "Might Tyball's
                    // Orb..." does not appear in the original).
                    bool filtered = name == BablFMenuFunction;
                    int pointer = filtered ? GetArgumentAddress(2, 2) : GetArgumentAddress(1, 1);
                    int flagPointer = filtered ? GetArgumentAddress(1, 2) : 0;

                    PendingChoices.Clear();
                    _pendingChoiceStrings.Clear();
                    _pendingChoiceIsString = filtered;

                    for (int index = 0; index < 64; index++)
                    {
                        int stringIndex = Read(pointer + index);

                        if (stringIndex == 0)
                            break;

                        if (filtered && Read(flagPointer + index) == 0)
                            continue;

                        PendingChoices.Add(GetSubstitutedString(stringIndex).TrimEnd('\r', '\n'));
                        _pendingChoiceStrings.Add(stringIndex);
                    }

                    if (PendingChoices.Count == 0)
                    {
                        SetCallResult(0);
                        return RunState.Running;
                    }

                    return RunState.AwaitingChoice;
                }

                // Printed text is seen as well (Said): Murgo's mimes come by print, which his lessons
                // need to teach a lizard word.
                case PrintFunction:
                {
                    int printed = GetArgumentValue(1, 1);

                    _host.Print(GetSubstitutedString(printed));
                    Said?.Invoke(printed);
                    break;
                }

                // Like the menus: the machine pauses until the host supplies the answer
                // (SupplyTypedInput sets the result register), and then continues after the
                // call.
                case BablAskFunction:
                    return RunState.AwaitingInput;

                case SayFunction:
                {
                    int said = GetArgumentValue(1, 1);

                    _host.Say(GetSubstitutedString(said));
                    Said?.Invoke(said);
                    break;
                }

                case RandomFunction:
                    SetCallResult(_host.Random(GetArgumentValue(1, 1)));
                    break;

                case GetQuestFunction:
                    SetCallResult(_host.GetQuest(GetArgumentValue(1, 1)));
                    break;

                case SetQuestFunction:
                    // First argument the flag number, second the value. Confirmed with Dorna
                    // Ironfist (conversation 12): there flag 32 is set to 0, and according to the
                    // flag list 32 is exactly the state of the Crux Ansata quest. The docs, however,
                    // call arg1 "new flag value", which does not fit the data.
                    if (HasArguments(SetQuestArguments))
                        _host.SetQuest(GetArgumentValue(1, SetQuestArguments), GetArgumentValue(2, SetQuestArguments));

                    break;

                default:
                {
                    int count = Math.Max(1, Read(_stackPointer));

                    if (s_argumentCounts.TryGetValue(name, out int taken))
                    {
                        if (!HasArguments(taken))
                        {
                            SetCallResult(0);
                            break;
                        }

                        count = taken;
                    }

                    List<int> arguments = new List<int>();
                    List<int> addresses = new List<int>();

                    for (int index = 1; index <= count; index++)
                    {
                        arguments.Add(GetArgumentValue(index, count));
                        addresses.Add(GetArgumentAddress(index, count));
                    }

                    SetCallResult(_host.CallUnknown(name, functionId, arguments, addresses, this));

                    break;
                }
            }

            return RunState.Running;
        }


        /// <summary>
        /// The address of a call argument, one-based in the order in which the caller pushed them, for a function that
        /// takes "taken" of them.
        ///
        /// The caller pushes the arguments, then their count, then comes CALLI, and afterwards it cleans up with just as
        /// many POPs. The original's functions never look at the count: they take as many arguments as they need from the
        /// top of the stack, the last one pushed first (uw2 conv/BABLHACK.C, set_quest: args[-2] the quest, args[-1] the
        /// value). The two menu functions push a count of 0 although they have arguments, and a Trilkhai's get_quest
        /// (conversation 59 of the second game) pushes two, of which only the last counts.
        ///
        /// The arguments are pointers: what is pushed is PUSHI_EFF, i.e. an address.
        /// </summary>
        private int GetArgumentAddress(int argument, int taken)
        {
            return Read(_stackPointer - taken + (argument - 1));
        }

        /// <summary>The value behind an argument pointer.</summary>
        private int GetArgumentValue(int argument, int taken)
        {
            return Read(GetArgumentAddress(argument, taken));
        }

        /// <summary>Whether the script gave all the arguments a function takes. Five calls do not (the second game's
        /// conversations 1, 9 and 45, the first one's 15). The original then takes a word nobody has written for the one
        /// that is missing; ours leaves such a call without effect (DEVIATIONS).</summary>
        private bool HasArguments(int taken)
        {
            return Read(_stackPointer) >= taken;
        }

        private const int SetQuestArguments = 2;

        /// <summary>What the host's functions take whose calls in the scripts do not all give the same count.</summary>
        private static readonly Dictionary<string, int> s_argumentCounts = new Dictionary<string, int>
        {
            { "contains", 2 },
            { "set_attitude", 2 },
            { "set_race_attitude", 3 }
        };

        private string GetImportName(int functionId)
        {
            foreach (UWConversations.Import import in Imports)
            {
                if (import.IsFunction && import.IdOrAddress == functionId)
                    return import.Name;
            }

            return "?" + functionId;
        }

        /// <summary>A string of the conversation with its placeholders put in, as SAY_OP shows it (for the self-check).</summary>
        public string SubstitutedString(int stringNumber)
        {
            return GetSubstitutedString(stringNumber);
        }

        /// <summary>
        /// Fetches a conversation text and fills in the placeholders (uw-formats.txt 7.5):
        /// @XY&lt;number&gt;, where X is the source (G global, S stack, P pointer) and Y the type
        /// (S string number, I integer).
        /// </summary>
        private string GetSubstitutedString(int stringNumber)
        {
            return Substitute(_getString != null ? _getString(stringNumber) : null, 0);
        }

        /// <summary>How deep a string put in for a placeholder is itself resolved (convert_string calls itself without a
        /// limit; the limit only guards against a string that names itself).</summary>
        private const int MaxSubstitutionDepth = 8;

        /// <summary>AtIndex (conv/BABL.C): the index part of an @-variable at cursor, a variable of its own - G, S or P with
        /// the type I (another type gives 0), or C a constant - with its own index in turn; its value, the cursor moved past
        /// it.</summary>
        private int AtIndex(string text, ref int cursor)
        {
            char kind = text[cursor++];
            char type = 'I';

            if (kind != 'C')
            {
                if (cursor >= text.Length)
                    return 0;

                type = text[cursor++];
            }

            if (type != 'I')
                return 0;

            int start = cursor;

            while (cursor < text.Length && (char.IsDigit(text[cursor]) || text[cursor] == '-'))
                cursor++;

            int.TryParse(text.Substring(start, cursor - start), out int parsed);

            int extra = 0;

            if (cursor < text.Length && (text[cursor] == 'G' || text[cursor] == 'S' || text[cursor] == 'P'
                || text[cursor] == 'C'))
                extra = AtIndex(text, ref cursor) - 1;

            switch (kind)
            {
                case 'G': return Read(parsed + extra);
                case 'P': return Read(Read(_basePointer + parsed) + extra);
                case 'S': return Read(_basePointer + parsed + extra);
                default: return parsed;
            }
        }

        private string Substitute(string? text, int depth)
        {
            string? input = text;

            if (string.IsNullOrEmpty(input) || input.IndexOf('@') < 0)
                return input ?? string.Empty;

            System.Text.StringBuilder result = new System.Text.StringBuilder(input.Length);

            for (int index = 0; index < input.Length; index++)
            {
                if (input[index] != '@' || index + 3 >= input.Length)
                {
                    result.Append(input[index]);
                    continue;
                }

                char source = input[index + 1];
                char type = input[index + 2];

                int cursor = index + 3;
                bool negative = false;

                if (cursor < input.Length && input[cursor] == '-')
                {
                    negative = true;
                    cursor++;
                }

                int number = 0;
                int digits = 0;

                while (cursor < input.Length && input[cursor] >= '0' && input[cursor] <= '9')
                {
                    number = (number * 10) + (input[cursor] - '0');
                    cursor++;
                    digits++;
                }

                if (digits == 0)
                {
                    result.Append(input[index]);
                    continue;
                }

                if (negative)
                    number = -number;

                // AN INDEX MAY FOLLOW, ITSELF A VARIABLE (convert_string and AtIndex, conv/BABL.C of both games):
                // G, S or P with the type I, or C, then its number and, in turn, an index of its own; its value
                // minus one is added. G reads mem[number + extra], S the local stack[bp + number + extra], P the address in
                // stack[bp + number] plus extra. So @S with SI reads the local whose number stands in the local at the
                // shift: Miranda's "@SS1SI10" names one of two cut lines of power.
                int extra = 0;

                if (cursor < input.Length && (input[cursor] == 'G' || input[cursor] == 'S' || input[cursor] == 'P'
                    || input[cursor] == 'C'))
                    extra = AtIndex(input, ref cursor) - 1;

                int value;

                switch (source)
                {
                    case 'G':
                        value = Read(number + extra);
                        break;

                    case 'S':
                        value = Read(_basePointer + number + extra);
                        break;

                    case 'P':
                        value = Read(Read(_basePointer + number) + extra);
                        break;

                    default:
                        result.Append(input[index]);
                        continue;
                }

                // A STRING PUT IN IS RESOLVED IN TURN (convert_string, conv/BABL.C of both games, calls itself on it):
                // Nelson of the second game says "@GS70SI1", a line chosen from a list, and the
                // line "Ah, @GS8, I long to know more..." must not show its own placeholder.
                result.Append(type == 'S'
                    ? (_getString != null
                        ? (depth < MaxSubstitutionDepth ? Substitute(_getString(value), depth + 1) : _getString(value))
                        : value.ToString())
                    : value.ToString());

                index = cursor - 1;
            }

            return result.ToString();
        }

        private static int ToSigned(int word)
        {
            return word >= 0x8000 ? word - 0x10000 : word;
        }

        private void Binary(Func<int, int, int> operation)
        {
            int top = Pop();
            int below = Pop();

            Push(operation(top, below));
        }

        // The stack pointer points at the TOPMOST word, not at the next free one:
        // PUSH increments first and then writes, POP reads and then decrements (like the
        // reference). Only this way, after CALL, PUSHBP, SPTOBP, is the first argument at BP-2
        // and the return address at BP-1. With the opposite convention a
        // call with a pointer argument would read the return address as a pointer.
        private void Push(int value)
        {
            if (_stackPointer < -1 || _stackPointer + 1 >= _memory.Length)
                return;

            _stackPointer++;
            _memory[_stackPointer] = (ushort)value;
        }

        private int Pop()
        {
            int value = _stackPointer >= 0 && _stackPointer < _memory.Length
                ? ToSigned(_memory[_stackPointer])
                : 0;

            _stackPointer--;

            return value;
        }

        private int Read(int address)
        {
            return address >= 0 && address < _memory.Length ? ToSigned(_memory[address]) : 0;
        }

        private void Write(int address, int value)
        {
            if (address >= 0 && address < _memory.Length)
                _memory[address] = (ushort)value;
        }

        /// <summary>Whether START was executed. For debugging only.</summary>
        public bool HasStarted => _started;

        /// <summary>For debugging only: called on every STO with (instruction pointer, address,
        /// value), if set.</summary>
        public System.Action<int, int, int>? TraceStore;
    }
}
