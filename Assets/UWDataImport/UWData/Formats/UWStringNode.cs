#nullable enable

namespace UWDataImport.UWData
{
    public class UWStringNode
    {
        /// <summary>The character of a leaf, 0 to 255, unsigned: a byte is the Latin-1 character of its value
        /// (0xE4 is a-umlaut), so a STRINGS.PAK with umlauts (a translated one) keeps them. The English
        /// STRINGS.PAK holds no byte above 0x7F.</summary>
        public int CharSymbol;

        public int ParentNode;

        public int LeftChild;

        public int RightChild;

        public UWStringNode(uint stringData)
        {
            CharSymbol = (byte)(stringData & 0xFF);
            ParentNode = (byte)((stringData & 0xFF00) >> 8);
            LeftChild = (byte)((stringData & 0xFF0000) >> 16);
            RightChild = (byte)((stringData & 0xFF000000u) >> 24);
        }
    }
}
