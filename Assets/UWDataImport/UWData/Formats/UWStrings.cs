#nullable enable

using System.Diagnostics.CodeAnalysis;
using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    public class UWStrings
    {
        private List<UWStringNode> _stringNodes;

        private List<UWStringBlock> _stringBlocks;

        private Dictionary<int, UWStringBlock> _blockDict;

        public Dictionary<int, UWStringBlock> Blocks => _blockDict;

        /// <summary>The game's own text of the strings a translation pack replaced, by block and index (KeepOriginal).</summary>
        private Dictionary<long, string>? _originals;

        /// <summary>A translation pack is about to replace a string: its own text is kept, the first time only (UWGameTextPack.Apply).</summary>
        public void KeepOriginal(int block, int index)
        {
            long key = ((long)block << 32) | (uint)index;

            if (_originals != null && _originals.ContainsKey(key))
                return;

            if (!TryGetString(block, index, out string? text))
                return;

            if (_originals == null)
                _originals = new Dictionary<long, string>();

            _originals[key] = text;
        }

        /// <summary>The game's own text of a string whatever pack replaced it (the combat log's English names);
        /// null when it is missing.</summary>
        public string? Original(int block, int index)
        {
            if (_originals != null && _originals.TryGetValue(((long)block << 32) | (uint)index, out string original))
                return original;

            return TryGetString(block, index, out string? text) ? text : null;
        }

        /// <summary>
        /// A string of a block as parsed (the CR/LF it carries kept, our numbering one above the original's), or false when
        /// the block, the entry or the string is missing: the lookups need no try/catch around the indexing, and a
        /// port without exceptions can follow. Line is the
        /// trimmed lookup with a fallback built on the same tests.
        /// </summary>
        public bool TryGetString(int block, int index, [NotNullWhen(true)] out string? text)
        {
            text = null;

            if (index < 0 || !_blockDict.TryGetValue(block, out UWStringBlock stringBlock) || index >= stringBlock.Strings.Count)
                return false;

            text = stringBlock.Strings[index];

            return text != null;
        }

        /// <summary>A line of a block, trimmed of CR/LF; the fallback when the block or the entry is missing or the entry is
        /// empty.</summary>
        [return: NotNullIfNotNull("fallback")]
        public string? Line(int block, int index, string? fallback = "")
        {
            if (!TryGetString(block, index, out string? text))
                return fallback;

            text = text.TrimEnd('\r', '\n');

            return text.Length == 0 ? fallback : text;
        }

        public UWStrings(byte[] stringData)
        {
            _stringNodes = new List<UWStringNode>();
            _stringBlocks = new List<UWStringBlock>();
            uint num = BitConverter.ToUInt16(stringData, 0);
            int num2 = 2;
            for (int i = 0; i < num; i++)
            {
                _stringNodes.Add(new UWStringNode(BitConverter.ToUInt32(stringData, num2)));
                num2 += 4;
            }
            ushort num3 = BitConverter.ToUInt16(stringData, num2);
            num2 += 2;
            for (int j = 0; j < num3; j++)
            {
                byte[] array = new byte[6];
                Array.Copy(stringData, num2, array, 0, 6);
                _stringBlocks.Add(new UWStringBlock(array, ref stringData, _stringNodes));
                num2 += 6;
            }
            _stringBlocks.Sort();
            _stringBlocks.Reverse();
            _blockDict = new Dictionary<int, UWStringBlock>();
            foreach (UWStringBlock stringBlock in _stringBlocks)
            {
                _blockDict.Add(stringBlock.BlockNumber, stringBlock);
            }
        }
    }
}
