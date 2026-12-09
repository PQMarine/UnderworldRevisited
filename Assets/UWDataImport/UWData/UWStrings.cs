using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	public class UWStrings
	{
		private List<UWStringNode> mOStringNodes;

		private List<UWStringBlock> mOStringBlocks;

		private Dictionary<int, UWStringBlock> mOBlockDict;

		public Dictionary<int, UWStringBlock> Blocks => mOBlockDict;

		/// <summary>The game's own text of the strings a translation pack replaced, by block and index (KeepOriginal).</summary>
		private Dictionary<long, string> mOOriginals;

		/// <summary>A translation pack is about to replace a string: its own text is kept, the first time only (UWGameTextPack.Apply).</summary>
		public void KeepOriginal(int piBlock, int piIndex)
		{
			long llKey = ((long)piBlock << 32) | (uint)piIndex;

			if (mOOriginals != null && mOOriginals.ContainsKey(llKey))
				return;

			if (!TryGetString(piBlock, piIndex, out string lsText))
				return;

			if (mOOriginals == null)
				mOOriginals = new Dictionary<long, string>();

			mOOriginals[llKey] = lsText;
		}

		/// <summary>The game's own text of a string whatever pack replaced it (the combat log's English names, Todo 11.11);
		/// null when it is missing.</summary>
		public string Original(int piBlock, int piIndex)
		{
			if (mOOriginals != null && mOOriginals.TryGetValue(((long)piBlock << 32) | (uint)piIndex, out string lsOriginal))
				return lsOriginal;

			return TryGetString(piBlock, piIndex, out string lsText) ? lsText : null;
		}

		/// <summary>
		/// A string of a block as parsed (the CR/LF it carries kept, our numbering one above the original's), or false when
		/// the block, the entry or the string is missing (cleanup plan 2, phase C step 5: the lookups that wrapped the
		/// indexing in a try/catch ask here instead - a C++ twin has no exception to catch them with). UWText.Block is the
		/// trimmed lookup with a fallback built on the same tests.
		/// </summary>
		public bool TryGetString(int piBlock, int piIndex, out string psText)
		{
			psText = null;

			if (mOBlockDict == null || piIndex < 0 || !mOBlockDict.TryGetValue(piBlock, out UWStringBlock lOBlock)
				|| lOBlock == null || lOBlock.Strings == null || piIndex >= lOBlock.Strings.Count)
				return false;

			psText = lOBlock.Strings[piIndex];

			return psText != null;
		}

		public UWStrings(byte[] pyStringData)
		{
			mOStringNodes = new List<UWStringNode>();
			mOStringBlocks = new List<UWStringBlock>();
			uint num = BitConverter.ToUInt16(pyStringData, 0);
			int num2 = 2;
			for (int i = 0; i < num; i++)
			{
				mOStringNodes.Add(new UWStringNode(BitConverter.ToUInt32(pyStringData, num2)));
				num2 += 4;
			}
			ushort num3 = BitConverter.ToUInt16(pyStringData, num2);
			num2 += 2;
			for (int j = 0; j < num3; j++)
			{
				byte[] array = new byte[6];
				Array.Copy(pyStringData, num2, array, 0, 6);
				mOStringBlocks.Add(new UWStringBlock(array, ref pyStringData, mOStringNodes));
				num2 += 6;
			}
			mOStringBlocks.Sort();
			mOStringBlocks.Reverse();
			mOBlockDict = new Dictionary<int, UWStringBlock>();
			foreach (UWStringBlock mOStringBlock in mOStringBlocks)
			{
				mOBlockDict.Add(mOStringBlock.BlockNumber, mOStringBlock);
			}
		}
	}
}
