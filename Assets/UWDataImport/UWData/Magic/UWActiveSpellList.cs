#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE RUNNING SPELLS OF A PLAYER RECORD, at most three: a word each (UWActiveSpellEffect.Word) and their count, both games
    /// alike but for the count's place (UWPlayerFile.ActiveSpellCount). Nothing is kept here - every look reads the record and
    /// every change writes it.
    ///
    /// THE COUNT IS ESSENTIAL: the slots past it are left over from ended spells and are no spells.
    /// </summary>
    public sealed class UWActiveSpellList : IReadOnlyList<UWActiveSpellEffect>
    {
        private readonly UWPlayerFile _file;

        internal UWActiveSpellList(UWPlayerFile file)
        {
            _file = file;
        }

        public int Count => Math.Min(_file.ActiveSpellCount, UWPlayerFile.MaxActiveSpells);

        public UWActiveSpellEffect this[int index]
        {
            get
            {
                if (index < 0 || index >= Count)
                    throw new ArgumentOutOfRangeException(nameof(index));

                return UWActiveSpellEffect.FromWord(_file.ActiveSpellWord(index));
            }

            internal set => _file.WriteActiveSpellWord(index, value.Word);
        }

        /// <summary>One more spell; false when three are running already.</summary>
        internal bool TryAdd(UWActiveSpellEffect spell)
        {
            int count = Count;

            if (count >= UWPlayerFile.MaxActiveSpells)
                return false;

            _file.WriteActiveSpellWord(count, spell.Word);
            _file.ActiveSpellCount = count + 1;

            return true;
        }

        /// <summary>A spell ends the original's way (dispel_spell): the last one moves into its slot.</summary>
        internal void RemoveAt(int index)
        {
            int last = Count - 1;

            if (index < last)
                _file.WriteActiveSpellWord(index, _file.ActiveSpellWord(last));

            _file.ActiveSpellCount = last;
        }

        internal void Clear()
        {
            _file.ActiveSpellCount = 0;
        }

        public IEnumerator<UWActiveSpellEffect> GetEnumerator()
        {
            for (int at = 0; at < Count; at++)
                yield return this[at];
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
