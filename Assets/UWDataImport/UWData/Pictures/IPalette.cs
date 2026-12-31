#nullable enable

namespace UWDataImport.UWData
{
    public interface IPalette
    {
        byte[] GetARGB(int index);

        byte[] GetBGRA(int index);

        byte[] GetRGB(int index);

        UWColor32 GetUWColor(int index);
    }
}
