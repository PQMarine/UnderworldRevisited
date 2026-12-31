#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// What happens when an item is used on the character itself, as an ordered list of
    /// (predicate, handler) rows: the first row whose predicate holds takes the item, and its
    /// handler's answer is the answer of the use - unless the row passes on when its handler
    /// declines (the charged-item row: a spell that cannot be cast leaves the item to the rows
    /// after it). The rows are UWItemUse's (UWItemUse.UseTable).
    ///
    /// The table is data, built once and sealed; it holds no game state.
    /// </summary>
    public sealed class UWItemUseTable
    {
        /// <summary>One use: the item and what the rows work with.</summary>
        public sealed class Use
        {
            public readonly UWObject Item;

            public readonly DataImport? Data;

            public readonly UWPlayerVitals? Vitals;

            public readonly UWInventoryModel? Inventory;

            /// <summary>Where the item leaves from when it is used up.</summary>
            public readonly UWUsedFrom From;

            public Use(UWObject item, DataImport? data, UWPlayerVitals? vitals, UWInventoryModel? inventory,
                UWUsedFrom from)
            {
                Item = item;
                Data = data;
                Vitals = vitals;
                Inventory = inventory;
                From = from;
            }
        }

        public delegate bool Predicate(Use use);

        /// <summary>True when the use is handled.</summary>
        public delegate bool Handler(Use use);

        public readonly struct Row
        {
            public readonly string Name;

            public readonly Predicate Applies;

            public readonly Handler Run;

            /// <summary>When the handler answers false, the rows after this one still get the item.</summary>
            public readonly bool PassesOnWhenDeclined;

            public Row(string name, Predicate applies, Handler run, bool passesOnWhenDeclined)
            {
                Name = name;
                Applies = applies;
                Run = run;
                PassesOnWhenDeclined = passesOnWhenDeclined;
            }
        }

        private readonly List<Row> _rows = new List<Row>();

        private bool _sealed;

        /// <summary>Appends a row; the order of the calls is the order of precedence.</summary>
        public UWItemUseTable Add(string name, Predicate applies, Handler run, bool passesOnWhenDeclined = false)
        {
            if (_sealed)
                throw new InvalidOperationException("The table is sealed.");

            _rows.Add(new Row(name, applies ?? throw new ArgumentNullException(nameof(applies)),
                run ?? throw new ArgumentNullException(nameof(run)), passesOnWhenDeclined));

            return this;
        }

        /// <summary>After this, Add throws.</summary>
        public void Seal()
        {
            _sealed = true;
        }

        public IReadOnlyList<Row> Rows
        {
            get { return _rows; }
        }

        /// <summary>Runs the first row that applies (and the next ones while a row passes on).
        /// False when no row handles the item.</summary>
        public bool TryUse(Use use)
        {
            foreach (Row row in _rows)
            {
                if (!row.Applies(use))
                    continue;

                bool handled = row.Run(use);

                if (handled || !row.PassesOnWhenDeclined)
                    return handled;
            }

            return false;
        }

        /// <summary>The index of the first row whose predicate holds, or -1 - for the
        /// dispatch-coverage check; runs no handler.</summary>
        public int FindRow(Use use)
        {
            for (int at = 0; at < _rows.Count; at++)
            {
                if (_rows[at].Applies(use))
                    return at;
            }

            return -1;
        }
    }
}
