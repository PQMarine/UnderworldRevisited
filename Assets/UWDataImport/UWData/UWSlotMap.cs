using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// WHAT BELONGS TO THE OBJECTS OF THE LEVEL IN PLAY, KEPT BY THEIR SLOT (cleanup plan 2, phase D2 step W13e,
	/// 2026-12-03, decision D17): a picture, a body - one value per object, under the object's index in the level's
	/// list (UWLevel.ObjectIndexOf), as the original names every object by its place in the list. Since slots are
	/// given at creation (D15, W13c) every creature and every lying thing has one from the moment it joins the level.
	/// Until this step these tables were dictionaries keyed by the object's reference.
	///
	/// THE WAY FROM AN OBJECT TO ITS VALUE is its slot: the level says which slot the object holds, the table says
	/// what is kept there - and answers only if it was kept for THAT object, so a slot handed on to a new object never
	/// gives the old one's value.
	///
	/// THE REST, BY REFERENCE ON PURPOSE, is what has no number or lost it: a thing in flight or an effect that is in
	/// no list, and a value whose object's slot went to another while it was kept (a creature gone, its slot taken by
	/// the next in the same frame) - such a value stays findable by its object until it is removed, exactly as the
	/// dictionaries kept it. A value kept under a slot its object has left since is found by a walk of the table.
	/// So an object finds its value in every case the old dictionary found it, and nothing else does.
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

		private readonly Entry[] mOBySlot = new Entry[UWLevArkLayout.ObjectCount];

		private int miSlotCount;

		private readonly Dictionary<UWObject, T> mOWithoutSlot = new Dictionary<UWObject, T>();

		/// <summary>The values kept under a slot.</summary>
		public int SlotCount => miSlotCount;

		/// <summary>The values kept by reference: their object has no slot, or lost it.</summary>
		public int RestCount => mOWithoutSlot.Count;

		public int Count => miSlotCount + mOWithoutSlot.Count;

		/// <summary>Keeps the value for the object, in place of one kept for it before: under its slot in the level's
		/// list, by reference when it has none.</summary>
		public void Set(UWLevel pOLevel, UWObject pOObject, T pOValue)
		{
			if (pOObject == null)
				return;

			Remove(pOLevel, pOObject);
			fKeep(pOLevel != null ? pOLevel.ObjectIndexOf(pOObject) : 0, pOObject, pOValue);
		}

		/// <summary>The whole table anew from a list of objects with their values, a later one of the same object in
		/// place of an earlier - the level's list is read once (a level's build registers some hundred pictures).</summary>
		public void SetAll(UWLevel pOLevel, IEnumerable<KeyValuePair<UWObject, T>> pOValues)
		{
			Clear();

			if (pOValues == null)
				return;

			Dictionary<UWObject, int> lOSlots = new Dictionary<UWObject, int>();
			List<UWObject> lOList = pOLevel != null ? pOLevel.Masterlist : null;

			// The first place of an object, as UWLevel.ObjectIndexOf finds it.
			for (int liIndex = lOList != null ? lOList.Count - 1 : -1; liIndex >= UWLevArkLayout.FirstFreeMobileSlot; liIndex--)
			{
				if (lOList[liIndex] != null)
					lOSlots[lOList[liIndex]] = liIndex;
			}

			foreach (KeyValuePair<UWObject, T> lOPair in pOValues)
			{
				if (lOPair.Key == null)
					continue;

				mOWithoutSlot.Remove(lOPair.Key);
				fKeep(lOSlots.TryGetValue(lOPair.Key, out int liSlot) ? liSlot : 0, lOPair.Key, lOPair.Value);
			}
		}

		private void fKeep(int piIndex, UWObject pOObject, T pOValue)
		{
			if (piIndex <= 0 || piIndex >= mOBySlot.Length)
			{
				mOWithoutSlot[pOObject] = pOValue;

				return;
			}

			Entry lOBefore = mOBySlot[piIndex];

			// The slot went from another object to this one while that one's value was kept: it stays findable by
			// its object.
			if (lOBefore.Object != null && !ReferenceEquals(lOBefore.Object, pOObject))
				mOWithoutSlot[lOBefore.Object] = lOBefore.Value;

			if (lOBefore.Object == null)
				miSlotCount++;

			mOBySlot[piIndex] = new Entry { Object = pOObject, Value = pOValue };
		}

		/// <summary>Whether this slot keeps a value for exactly this object.</summary>
		private bool fKeepsAt(int piIndex, UWObject pOObject)
		{
			return piIndex > 0 && piIndex < mOBySlot.Length && ReferenceEquals(mOBySlot[piIndex].Object, pOObject);
		}

		/// <summary>The value kept for the object; false when none is.</summary>
		public bool TryGet(UWLevel pOLevel, UWObject pOObject, out T pOValue)
		{
			pOValue = null;

			if (pOObject == null)
				return false;

			int liIndex = pOLevel != null ? pOLevel.ObjectIndexOf(pOObject) : 0;

			if (fKeepsAt(liIndex, pOObject))
			{
				pOValue = mOBySlot[liIndex].Value;

				return true;
			}

			if (mOWithoutSlot.TryGetValue(pOObject, out pOValue))
				return true;

			int liKept = fSlotKeptFor(pOObject);

			if (liKept <= 0)
				return false;

			pOValue = mOBySlot[liKept].Value;

			return true;
		}

		/// <summary>The value of the object in this slot of the level's list - what the object there finds for itself
		/// (TryGet); false for slot 0, an empty slot and an object nothing is kept for.</summary>
		public bool TryGetAt(UWLevel pOLevel, int piIndex, out T pOValue)
		{
			pOValue = null;

			return piIndex > 0 && pOLevel != null && TryGet(pOLevel, pOLevel.ObjectAt(piIndex), out pOValue);
		}

		/// <summary>Whether the object's value is kept under the slot it holds now - not by reference, not under a
		/// slot it has left (the guards count these).</summary>
		public bool IsKeptBySlot(UWLevel pOLevel, UWObject pOObject)
		{
			return pOLevel != null && pOObject != null && fKeepsAt(pOLevel.ObjectIndexOf(pOObject), pOObject);
		}

		/// <summary>Forgets the value kept for the object, wherever it is kept. False when none was.</summary>
		public bool Remove(UWLevel pOLevel, UWObject pOObject)
		{
			if (pOObject == null)
				return false;

			bool lbRemoved = mOWithoutSlot.Remove(pOObject);
			int liIndex = pOLevel != null ? pOLevel.ObjectIndexOf(pOObject) : 0;

			// Under the slot it holds, else under one it has left since.
			int liKept = fKeepsAt(liIndex, pOObject) ? liIndex : fSlotKeptFor(pOObject);

			if (liKept > 0)
			{
				mOBySlot[liKept] = default;
				miSlotCount--;
				lbRemoved = true;
			}

			return lbRemoved;
		}

		public void Clear()
		{
			System.Array.Clear(mOBySlot, 0, mOBySlot.Length);
			miSlotCount = 0;
			mOWithoutSlot.Clear();
		}

		/// <summary>The slot a value is kept under for this object, 0 for none - a walk of the table in the slots'
		/// order.</summary>
		private int fSlotKeptFor(UWObject pOObject)
		{
			if (miSlotCount == 0)
				return 0;

			for (int liIndex = UWLevArkLayout.FirstFreeMobileSlot; liIndex < mOBySlot.Length; liIndex++)
			{
				if (ReferenceEquals(mOBySlot[liIndex].Object, pOObject))
					return liIndex;
			}

			return 0;
		}
	}
}
