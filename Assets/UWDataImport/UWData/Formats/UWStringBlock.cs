#nullable enable

using System;
using System.Collections.Generic;
using System.Text;

namespace UWDataImport.UWData
{
    public class UWStringBlock : IComparable<UWStringBlock>
    {
        public short BlockNumber;

        public int BlockOffset;

        private List<string> _uwStrings;

        public List<string> Strings => _uwStrings;

        /// <summary>
        /// A block from STRINGS.PAK: a count word, then one start offset per string,
        /// then the Huffman-encoded strings.
        ///
        /// THE PLACEHOLDER STAYS ON PURPOSE. The whole project looks up strings with an
        /// offset of one - "the project's usual +1", in three dozen places, from
        /// the object names through the state words to the message numbers. So
        /// slot zero holds an empty string, and the last
        /// string is appended at the end. The numbers stay where they are.
        ///
        /// Anyone who wants to get rid of the offset one day removes the placeholder here and
        /// at the same time EVERY +1 in the project - after that our numbers match those of the
        /// reference.
        /// </summary>
        public UWStringBlock(byte[] blockData, ref byte[] stringFileData, List<UWStringNode> nodes)
        {
            BlockNumber = BitConverter.ToInt16(blockData, 0);
            BlockOffset = BitConverter.ToInt32(blockData, 2);
            _uwStrings = new List<string>();
            short num = BitConverter.ToInt16(stringFileData, BlockOffset);
            ushort[] array = new ushort[num];
            int num2 = BlockOffset + 2;
            for (int i = 0; i < num; i++)
            {
                array[i] = BitConverter.ToUInt16(stringFileData, num2);
                num2 += 2;
            }

            // Slot zero stays empty - see above.
            _uwStrings.Add(string.Empty);
            int num3 = BlockOffset + (num + 1) * 2;
            int num4 = nodes.Count - 1;
            int num5 = num3;
            for (int j = 0; j < array.Length; j++)
            {
                StringBuilder stringBuilder = new StringBuilder();
                char c = '|';
                num5 = num3 + array[j];
                int num6 = num4;
                byte b = 0;
                byte b2 = 0;
                do
                {
                    num6 = num4;
                    while (nodes[num6].LeftChild != 255 && nodes[num6].RightChild != 255)
                    {
                        if (b == 0)
                        {
                            b = 8;
                            b2 = stringFileData[num5];
                            num5++;
                        }
                        num6 = (((b2 & 0x80) >> 7 == 1) ? nodes[num6].RightChild : nodes[num6].LeftChild);
                        b2 <<= 1;
                        b--;
                    }
                    c = (char)nodes[num6].CharSymbol;
                    stringBuilder.Append(c);
                }
                while (c != '|');
                _uwStrings.Add(stringBuilder.ToString(0, stringBuilder.Length - 1));
            }
        }

        public int CompareTo(UWStringBlock other)
        {
            return other.BlockNumber.CompareTo(BlockNumber);
        }
    }
}
