#nullable enable

namespace UWDataImport.UWData
{
    public struct UWColor32
    {
        public byte A;

        public byte B;

        public byte G;

        public byte R;

        public UWColor32(byte r, byte g, byte b, byte a)
        {
            A = a;
            B = b;
            G = g;
            R = r;
        }
    }
}
