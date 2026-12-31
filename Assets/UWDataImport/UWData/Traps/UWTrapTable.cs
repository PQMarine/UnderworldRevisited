#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// One trap kind or one a_do action: the trap, the trigger that supplies the target tile, the
    /// switch that started the chain (the eight-position switch reads its flags), and the host.
    /// True means the kind is built and did its work; false is recorded as NOT BUILT in the trap
    /// log (UWTrapLog). The chain goes on either way (UWTrapRules.RunTrapChain).
    /// </summary>
    public delegate bool UWTrapHandler(UWObject trap, UWObject trigger, UWObject? switchObject, IUWTrapHost host);

    /// <summary>
    /// A fixed array of trap handlers with a name per entry, the common part of UWTrapTable and
    /// UWDoActionTable. Filled once and then sealed: the tables
    /// are data, not global state, so a UWGameSession can hold its own copy and a mod can
    /// register into an unsealed one before the session starts.
    /// </summary>
    public abstract class UWTrapHandlerArray
    {
        private readonly UWTrapHandler[] _handlers;

        private readonly string[] _names;

        private bool _sealed;

        protected UWTrapHandlerArray(int count)
        {
            _handlers = new UWTrapHandler[count];
            _names = new string[count];
        }

        /// <summary>How many entries the array has (32 kinds, 64 actions).</summary>
        public int Count
        {
            get { return _handlers.Length; }
        }

        /// <summary>After this, Register throws.</summary>
        public void Seal()
        {
            _sealed = true;
        }

        /// <summary>The entry for a key, or -1 when the key is outside the array.</summary>
        protected abstract int IndexOf(int key);

        /// <summary>Registers the handler of one key. A key may be registered once.</summary>
        protected void RegisterAt(int key, string name, UWTrapHandler handler)
        {
            if (_sealed)
                throw new InvalidOperationException("The table is sealed.");

            int index = IndexOf(key);

            if (index < 0)
                throw new ArgumentOutOfRangeException(nameof(key), key, "outside the table");

            if (_handlers[index] != null)
                throw new InvalidOperationException(string.Format("0x{0:X} is registered twice.", key));

            _handlers[index] = handler ?? throw new ArgumentNullException(nameof(handler));
            _names[index] = name;
        }

        /// <summary>Whether a handler is registered for this key.</summary>
        public bool IsHandled(int key)
        {
            int index = IndexOf(key);

            return index >= 0 && _handlers[index] != null;
        }

        /// <summary>The name the handler was registered with, or null.</summary>
        public string? NameOf(int key)
        {
            int index = IndexOf(key);

            return index >= 0 ? _names[index] : null;
        }

        /// <summary>Runs the handler of the key; false (not built) when there is none.</summary>
        protected bool RunAt(int key, UWObject trap, UWObject trigger, UWObject? switchObject, IUWTrapHost host)
        {
            int index = IndexOf(key);
            UWTrapHandler? handler = index >= 0 ? _handlers[index] : null;

            return handler != null && handler(trap, trigger, switchObject, host);
        }
    }

    /// <summary>
    /// The trap kinds by object id - the switch over OBJ_INMAJOR(trap) in UseTrap (TRIGGER.C):
    /// 32 entries for 0x180-0x19F, indexed by id &amp; 0x1F. A kind without an entry - and any object
    /// that is not a trap at all - is not built: the log says so and the chain goes on, as
    /// UseTrap does for the kinds it has no case for.
    /// </summary>
    public sealed class UWTrapTable : UWTrapHandlerArray
    {
        /// <summary>The first trap id (a_damage trap).</summary>
        public const int FirstId = UWObjectIds.FirstTrigger - KindCount;

        /// <summary>0x180-0x19F; from 0x1A0 on they are triggers.</summary>
        public const int KindCount = 32;

        public UWTrapTable()
            : base(KindCount)
        {
        }

        protected override int IndexOf(int key)
        {
            return key >= FirstId && key < FirstId + KindCount ? key & (KindCount - 1) : -1;
        }

        public UWTrapTable Register(int trapId, string name, UWTrapHandler handler)
        {
            RegisterAt(trapId, name, handler);

            return this;
        }

        /// <summary>Fires the trap by its kind. False when the kind is not built.</summary>
        public bool Run(UWObject trap, UWObject trigger, UWObject? switchObject, IUWTrapHost host)
        {
            return RunAt(trap.ID, trap, trigger, switchObject, host);
        }
    }

    /// <summary>
    /// The a_do trap's actions by quality - the switch in do_trap_hack (TRIGGER.C): 64 entries,
    /// one per six-bit quality. A quality without an entry is not built (the original returns 2 and does nothing).
    /// </summary>
    public sealed class UWDoActionTable : UWTrapHandlerArray
    {
        /// <summary>The quality field has six bits.</summary>
        public const int ActionCount = 64;

        public UWDoActionTable()
            : base(ActionCount)
        {
        }

        protected override int IndexOf(int key)
        {
            return key >= 0 && key < ActionCount ? key : -1;
        }

        public UWDoActionTable Register(int quality, string name, UWTrapHandler handler)
        {
            RegisterAt(quality, name, handler);

            return this;
        }

        /// <summary>Runs the action the trap's quality names. False when it is not built.</summary>
        public bool Run(UWObject trap, UWObject trigger, UWObject? switchObject, IUWTrapHost host)
        {
            return trap != null && RunAt(trap.Quality, trap, trigger, switchObject, host);
        }
    }

    /// <summary>
    /// The set-variable trap's operations by the trap's heading, each with the sign the trap log
    /// shows: UseTrap's TRAP_SET_VARIABLE case (TRIGGER.C) - add, subtract, set, and, or, xor,
    /// shift left. The quest-flag form (variable number zero)
    /// reads the heading differently and is not in this table (UWTrapRules.SetQuestFlagFromTrap).
    /// </summary>
    public static class UWVariableTrapOperations
    {
        private readonly struct Operation
        {
            public readonly string Name;

            public readonly Func<int, int, int> Apply;

            public Operation(string name, Func<int, int, int> apply)
            {
                Name = name;
                Apply = apply;
            }
        }

        private static readonly Operation[] s_operations =
        {
            new Operation("+", (old, operand) => old + operand),
            new Operation("-", (old, operand) => old - operand),
            new Operation(":=", (old, operand) => operand),
            new Operation("&", (old, operand) => old & operand),
            new Operation("|", (old, operand) => old | operand),
            new Operation("^", (old, operand) => old ^ operand),
            new Operation("<<", (old, operand) => old << operand),
        };

        /// <summary>Headings 0 to 6 are operations.</summary>
        public static int Count
        {
            get { return s_operations.Length; }
        }

        /// <summary>The operation's sign for the trap log, "?" for an unknown heading.</summary>
        public static string NameOf(int operation)
        {
            return operation >= 0 && operation < s_operations.Length ? s_operations[operation].Name : "?";
        }

        /// <summary>Applies the operation; false for an unknown heading (the result is then the
        /// old value).</summary>
        public static bool TryApply(int operation, int old, int operand, out int result)
        {
            if (operation < 0 || operation >= s_operations.Length)
            {
                result = old;

                return false;
            }

            result = s_operations[operation].Apply(old, operand);

            return true;
        }
    }
}
