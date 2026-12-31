#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A store of numbered values of one session - the quest flags and the game variables
    /// (UWGameSession.Quests and .Variables). Unset numbers read as zero; All lists only what has been set, in the order
    /// it was first set.
    /// </summary>
    public sealed class UWSessionNumbers
    {
        /// <summary>No mask: the value is stored as given.</summary>
        public const int NoMask = -1;

        private readonly Dictionary<int, int> _values = new Dictionary<int, int>();

        private readonly int _mask;

        /// <summary>The record the numbers live in, or null while there is none (the second game, a session before its
        /// player) - see Record.</summary>
        private readonly Func<UWPlayerRecordUw1?>? _record;

        private readonly Func<UWPlayerRecordUw1, int, int> _read;

        private readonly Action<UWPlayerRecordUw1, int, int> _write;

        private readonly int _recordCount;

        /// <summary>mask is ANDed into every value stored (the game variables keep six bits).</summary>
        public UWSessionNumbers(int mask)
        {
            _mask = mask;
            _read = (_, _) => 0;
            _write = (_, _, _) => { };
        }

        /// <summary>
        /// THE NUMBERS IN A RECORD: numbers 0 to count - 1 are read with read and written with write in the record record
        /// gives, while it gives one - the first game's quest flags and variables in its PLAYER.DAT record (UWPlayerRecordUw1),
        /// as the second game's are in its. Numbers beyond the record and every number while there is no record stay in the
        /// store.
        /// </summary>
        public UWSessionNumbers(int mask, Func<UWPlayerRecordUw1?> record, int count, Func<UWPlayerRecordUw1, int, int> read, Action<UWPlayerRecordUw1, int, int> write)
            : this(mask)
        {
            _record = record;
            _recordCount = count;
            _read = read;
            _write = write;
        }

        /// <summary>The record the numbers live in now, or null.</summary>
        private UWPlayerRecordUw1? Record() => _record != null ? _record() : null;

        private bool InRecord(int number) => number >= 0 && number < _recordCount;

        public int Get(int number)
        {
            UWPlayerRecordUw1? record = Record();

            if (record != null && InRecord(number))
                return _read(record, number);

            int value;

            return _values.TryGetValue(number, out value) ? value : 0;
        }

        public void Set(int number, int value)
        {
            UWPlayerRecordUw1? record = Record();

            if (record != null && InRecord(number))
                _write(record, number, value & _mask);
            else
                _values[number] = value & _mask;
        }

        /// <summary>Every number that has been set, for debugging - with a record, those of it that are not zero and the
        /// store's beyond it.</summary>
        public IReadOnlyDictionary<int, int> All
        {
            get
            {
                UWPlayerRecordUw1? record = Record();

                if (record == null)
                    return _values;

                // The store's numbers, those of the record's range replaced by the record's.
                Dictionary<int, int> all = new Dictionary<int, int>(_values);

                for (int at = 0; at < _recordCount; at++)
                {
                    int number = _read(record, at);

                    all.Remove(at);

                    if (number != 0)
                        all[at] = number;
                }

                return all;
            }
        }

        /// <summary>Every number to zero, the record's too.</summary>
        public void Clear()
        {
            _values.Clear();

            UWPlayerRecordUw1? record = Record();

            for (int at = 0; record != null && at < _recordCount; at++)
                _write(record, at, 0);
        }
    }
}
