using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// A store of numbered values of one session - the quest flags and the game variables
	/// (UWGameSession.Quests and .Variables; cleanup step 2.7, 2026-10-14). Unset numbers read as
	/// zero; All lists only what has been set, in the order it was first set, as the static
	/// dictionaries of UWQuestFlags and UWGameVariables did before.
	/// </summary>
	public sealed class UWSessionNumbers
	{
		/// <summary>No mask: the value is stored as given.</summary>
		public const int NoMask = -1;

		private readonly Dictionary<int, int> mOValues = new Dictionary<int, int>();

		private readonly int miMask;

		/// <summary>The record the numbers live in, or null while there is none (the second game, a session before its
		/// player) - see Record.</summary>
		private readonly Func<byte[]> mFRecord;

		private readonly Func<byte[], int, int> mFRead;

		private readonly Action<byte[], int, int> mFWrite;

		private readonly int miRecordCount;

		/// <summary>piMask is ANDed into every value stored (the game variables keep six bits).</summary>
		public UWSessionNumbers(int piMask)
		{
			miMask = piMask;
		}

		/// <summary>
		/// THE NUMBERS IN A RECORD (phase E step E11a-3, 2026-12-05, D24 a): numbers 0 to piCount - 1 are read with pFRead
		/// and written with pFWrite in the record pFRecord gives, while it gives one - the first game's quest flags and
		/// variables in its PLAYER.DAT record (UWPlayerRecordUw1), as the second game's are in its. Numbers beyond the
		/// record and every number while there is no record stay in the store as before.
		/// </summary>
		public UWSessionNumbers(int piMask, Func<byte[]> pFRecord, int piCount, Func<byte[], int, int> pFRead, Action<byte[], int, int> pFWrite)
			: this(piMask)
		{
			mFRecord = pFRecord;
			miRecordCount = piCount;
			mFRead = pFRead;
			mFWrite = pFWrite;
		}

		/// <summary>The record the numbers live in now, or null.</summary>
		private byte[] fRecord() => mFRecord != null ? mFRecord() : null;

		private bool fInRecord(int piNumber) => piNumber >= 0 && piNumber < miRecordCount;

		public int Get(int piNumber)
		{
			byte[] lyRecord = fRecord();

			if (lyRecord != null && fInRecord(piNumber))
				return mFRead(lyRecord, piNumber);

			int liValue;

			return mOValues.TryGetValue(piNumber, out liValue) ? liValue : 0;
		}

		public void Set(int piNumber, int piValue)
		{
			byte[] lyRecord = fRecord();

			if (lyRecord != null && fInRecord(piNumber))
				mFWrite(lyRecord, piNumber, piValue & miMask);
			else
				mOValues[piNumber] = piValue & miMask;
		}

		/// <summary>Every number that has been set, for debugging - with a record, those of it that are not zero and the
		/// store's beyond it.</summary>
		public IReadOnlyDictionary<int, int> All
		{
			get
			{
				byte[] lyRecord = fRecord();

				if (lyRecord == null)
					return mOValues;

				// The store's numbers, those of the record's range replaced by the record's.
				Dictionary<int, int> lOAll = new Dictionary<int, int>(mOValues);

				for (int liAt = 0; liAt < miRecordCount; liAt++)
				{
					int liValue = mFRead(lyRecord, liAt);

					lOAll.Remove(liAt);

					if (liValue != 0)
						lOAll[liAt] = liValue;
				}

				return lOAll;
			}
		}

		/// <summary>Every number to zero, the record's too.</summary>
		public void Clear()
		{
			mOValues.Clear();

			byte[] lyRecord = fRecord();

			for (int liAt = 0; lyRecord != null && liAt < miRecordCount; liAt++)
				mFWrite(lyRecord, liAt, 0);
		}
	}
}
