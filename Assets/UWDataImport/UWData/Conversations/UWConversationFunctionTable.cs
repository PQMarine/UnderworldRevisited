#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The conversation functions by their import name, the way the original binds them: load_script
    /// (BABL.C) and Converse (CONVERSE.C) call bab_fun(name, function) for each built-in, and an
    /// import the game never bound runs "unbound". The virtual machine keeps its eight built-ins
    /// (UWConversationVM.CallImported: the menus, print, babl_ask, random, say, get_quest,
    /// set_quest); everything else it hands to the host, and UWConversationSession.CallUnknown
    /// looks the name up here. A name with no entry is noted in MissingFunctions and answered with 0.
    ///
    /// Each function is registered once by the class that implements it (UWConversationSession.RegisterFunctions,
    /// UWConversationTrade.RegisterFunctions with its parts). gronk_door is found by its name like the rest;
    /// the dispatch-coverage check of the self-check proves that every conversation in CNV.ARK
    /// imports it under the id 0x25, and that no CALLI reaches an id without
    /// an import, so the name and the id select the same calls.
    ///
    /// The table is data, built once and sealed; it holds no game state, so each game's profile owns
    /// one (IUWGameProfile.ConversationFunctions) and a mod can register into
    /// an unsealed copy.
    /// </summary>
    public sealed class UWConversationFunctionTable
    {
        /// <summary>Who implements a function: the session itself or its trade
        /// (UWConversationTrade). A trade function is carried out only while the session has a
        /// trade, and an accepted deal is swapped right after it.</summary>
        public enum Provider
        {
            Session,
            Trade
        }

        /// <summary>One call from the machine: the import name and id, the argument values in
        /// push order, the pointers behind them, and the machine to read and write its memory.
        /// </summary>
        public sealed class Call
        {
            public readonly string Name;

            public readonly int FunctionId;

            public readonly IReadOnlyList<int> Arguments;

            public readonly IReadOnlyList<int> Addresses;

            public readonly UWConversationVM Vm;

            public Call(string name, int functionId, IReadOnlyList<int> arguments,
                IReadOnlyList<int> addresses, UWConversationVM vm)
            {
                Name = name;
                FunctionId = functionId;
                Arguments = arguments;
                Addresses = addresses;
                Vm = vm;
            }

            /// <summary>An argument by its index, 0 when the call passed fewer.</summary>
            public int Argument(int index)
            {
                return UWConversationVM.Argument(Arguments, index);
            }

            /// <summary>The pointer behind an argument - for the arrays a conversation hands over; 0 when the call passed fewer.</summary>
            public int Address(int index)
            {
                return Addresses != null && index < Addresses.Count ? Addresses[index] : 0;
            }
        }

        /// <summary>A function: its result is the value of the result register.</summary>
        public delegate int Function(UWConversationSession session, Call call);

        public readonly struct Entry
        {
            public readonly string Name;

            public readonly Provider Provider;

            public readonly Function Function;

            public Entry(string name, Provider provider, Function function)
            {
                Name = name;
                Provider = provider;
                Function = function;
            }
        }

        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);

        private bool _sealed;

        /// <summary>Registers a function under its import name. A name may be registered once.</summary>
        public UWConversationFunctionTable Register(string name, Provider provider, Function function)
        {
            if (_sealed)
                throw new InvalidOperationException("The table is sealed.");

            if (string.IsNullOrEmpty(name))
                throw new ArgumentException("A function needs a name.", nameof(name));

            if (_entries.ContainsKey(name))
                throw new InvalidOperationException(name + " is registered twice.");

            _entries.Add(name, new Entry(name, provider, function ?? throw new ArgumentNullException(nameof(function))));

            return this;
        }

        /// <summary>Registers a function of the trade or of one of its parts: the session's trade runs it with the call's
        /// machine.</summary>
        internal void RegisterTrade(string name, Func<UWConversationTrade, Call, int> function)
        {
            Register(name, Provider.Trade, (session, call) =>
            {
                UWConversationTrade trade = session.Trade
                    ?? throw new InvalidOperationException("A trade function needs a running conversation.");

                trade.Vm = call.Vm;

                return function(trade, call);
            });
        }

        /// <summary>After this, Register throws.</summary>
        public void Seal()
        {
            _sealed = true;
        }

        public bool TryGet(string name, out Entry entry)
        {
            return _entries.TryGetValue(name, out entry);
        }

        public bool Contains(string name)
        {
            return _entries.ContainsKey(name);
        }

        /// <summary>The registered names, sorted - for the coverage check.</summary>
        public IReadOnlyList<string> Names
        {
            get
            {
                List<string> names = new List<string>(_entries.Keys);

                names.Sort(StringComparer.Ordinal);

                return names;
            }
        }

        /// <summary>The second game's: the shared built-ins (sex, x_skills and x_traps reading the game's way through
        /// IUWConversationVariant) and its new ones
        /// (UWConversationSession.RegisterFunctionsUw2), sealed.</summary>
        public static UWConversationFunctionTable CreateUw2()
        {
            UWConversationFunctionTable table = new UWConversationFunctionTable();

            UWConversationSession.RegisterFunctions(table);
            UWConversationSession.RegisterFunctionsUw2(table);
            UWConversationTrade.RegisterFunctions(table);
            UWConversationTrade.RegisterFunctionsUw2(table);

            table.Seal();

            return table;
        }

        /// <summary>The first game's functions: the session's and the trade's, sealed - a new table each
        /// call, for its profile (IUWGameProfile.ConversationFunctions).</summary>
        public static UWConversationFunctionTable CreateDefault()
        {
            UWConversationFunctionTable table = new UWConversationFunctionTable();

            UWConversationSession.RegisterFunctions(table);
            UWConversationTrade.RegisterFunctions(table);

            table.Seal();

            return table;
        }
    }
}
