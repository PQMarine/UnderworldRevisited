#nullable enable

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT BELONGS TO THE OBJECTS OF THE LEVEL IN PLAY, KEPT BY THEIR SLOT: a picture, a body - one value per object,
    /// under the object's index in the level's list (UWLevel.ObjectIndexOf), as the original names every object by its
    /// place in the list. Slots are given at creation, so every creature and every lying thing has one from the moment it
    /// joins the level.
    ///
    /// THE WAY FROM AN OBJECT TO ITS VALUE is its slot: the level says which slot the object holds, the table says
    /// what is kept there - and answers only if it was kept for THAT object, so a slot handed on to a new object never
    /// gives the old one's value.
    ///
    /// THE REST, BY REFERENCE ON PURPOSE, is what has no number or lost it: a thing in flight or an effect that is in
    /// no list, and a value whose object's slot went to another while it was kept (a creature gone, its slot taken by
    /// the next in the same frame) - such a value stays findable by its object until it is removed. A value kept under
    /// a slot its object has left since is found by a walk of the table.
    ///
    /// THE TABLE IS AN ARRAY OVER THE LEVEL'S SLOTS, one place per slot of the file, walked in the slots' order - no
    /// order of the runtime's in it (the determinism lint). An object is kept in at most one place: Set and Remove
    /// clear the one it had.
    /// </summary>
    public sealed class UWSlotMap<T> where T : class
    {
        private struct Entry
        {
            public UWObject Object;

            public T Value;
        }

        private readonly Entry[] _bySlot = new Entry[UWLevArkLayout.ObjectCount];

        private int _slotCount;

        private readonly Dictionary<UWObject, T> _withoutSlot = new Dictionary<UWObject, T>();

        /// <summary>The values kept under a slot.</summary>
        public int SlotCount => _slotCount;

        /// <summary>The values kept by reference: their object has no slot, or lost it.</summary>
        public int RestCount => _withoutSlot.Count;

        public int Count => _slotCount + _withoutSlot.Count;

        /// <summary>Keeps the value for the object, in place of one kept for it before: under its slot in the level's
        /// list, by reference when it has none.</summary>
        public void Set(UWLevel? level, UWObject obj, T value)
        {
            if (obj == null)
                return;

            Remove(level, obj);
            Keep(level != null ? level.ObjectIndexOf(obj) : 0, obj, value);
        }

        /// <summary>The whole table anew from a list of objects with their values, a later one of the same object in
        /// place of an earlier - the level's list is read once (a level's build registers some hundred pictures).</summary>
        public void SetAll(UWLevel? level, IEnumerable<KeyValuePair<UWObject, T>> values)
        {
            Clear();

            Dictionary<UWObject, int> slots = new Dictionary<UWObject, int>();
            List<UWObject?>? list = level != null ? level.Masterlist : null;

            // The first place of an object, as UWLevel.ObjectIndexOf finds it.
            for (int index = list != null ? list.Count - 1 : -1; index >= UWLevArkLayout.FirstFreeMobileSlot; index--)
            {
                UWObject? there = list?[index];

                if (there != null)
                    slots[there] = index;
            }

            foreach (KeyValuePair<UWObject, T> pair in values)
            {
                if (pair.Key == null)
                    continue;

                _withoutSlot.Remove(pair.Key);
                Keep(slots.TryGetValue(pair.Key, out int slot) ? slot : 0, pair.Key, pair.Value);
            }
        }

        private void Keep(int index, UWObject obj, T value)
        {
            if (index <= 0 || index >= _bySlot.Length)
            {
                _withoutSlot[obj] = value;

                return;
            }

            Entry before = _bySlot[index];

            // The slot went from another object to this one while that one's value was kept: it stays findable by
            // its object.
            if (before.Object != null && !ReferenceEquals(before.Object, obj))
                _withoutSlot[before.Object] = before.Value;

            if (before.Object == null)
                _slotCount++;

            _bySlot[index] = new Entry { Object = obj, Value = value };
        }

        /// <summary>Whether this slot keeps a value for exactly this object.</summary>
        private bool KeepsAt(int index, UWObject obj)
        {
            return index > 0 && index < _bySlot.Length && ReferenceEquals(_bySlot[index].Object, obj);
        }

        /// <summary>The value kept for the object; false when none is.</summary>
        public bool TryGet(UWLevel? level, UWObject? obj, [NotNullWhen(true)] out T? value)
        {
            value = null;

            if (obj == null)
                return false;

            int index = level != null ? level.ObjectIndexOf(obj) : 0;

            if (KeepsAt(index, obj))
            {
                value = _bySlot[index].Value;

                return true;
            }

            if (_withoutSlot.TryGetValue(obj, out value))
                return true;

            int kept = SlotKeptFor(obj);

            if (kept <= 0)
                return false;

            value = _bySlot[kept].Value;

            return true;
        }

        /// <summary>The value of the object in this slot of the level's list - what the object there finds for itself
        /// (TryGet); false for slot 0, an empty slot and an object nothing is kept for.</summary>
        public bool TryGetAt(UWLevel? level, int index, [NotNullWhen(true)] out T? value)
        {
            value = null;

            return index > 0 && level != null && TryGet(level, level.ObjectAt(index), out value);
        }

        /// <summary>Whether the object's value is kept under the slot it holds now - not by reference, not under a
        /// slot it has left (the guards count these).</summary>
        public bool IsKeptBySlot(UWLevel? level, UWObject obj)
        {
            return level != null && obj != null && KeepsAt(level.ObjectIndexOf(obj), obj);
        }

        /// <summary>Forgets the value kept for the object, wherever it is kept. False when none was.</summary>
        public bool Remove(UWLevel? level, UWObject obj)
        {
            if (obj == null)
                return false;

            bool removed = _withoutSlot.Remove(obj);
            int index = level != null ? level.ObjectIndexOf(obj) : 0;

            // Under the slot it holds, else under one it has left since.
            int kept = KeepsAt(index, obj) ? index : SlotKeptFor(obj);

            if (kept > 0)
            {
                _bySlot[kept] = default;
                _slotCount--;
                removed = true;
            }

            return removed;
        }

        public void Clear()
        {
            System.Array.Clear(_bySlot, 0, _bySlot.Length);
            _slotCount = 0;
            _withoutSlot.Clear();
        }

        /// <summary>The slot a value is kept under for this object, 0 for none - a walk of the table in the slots'
        /// order.</summary>
        private int SlotKeptFor(UWObject obj)
        {
            if (_slotCount == 0)
                return 0;

            for (int index = UWLevArkLayout.FirstFreeMobileSlot; index < _bySlot.Length; index++)
            {
                if (ReferenceEquals(_bySlot[index].Object, obj))
                    return index;
            }

            return 0;
        }
    }
}
