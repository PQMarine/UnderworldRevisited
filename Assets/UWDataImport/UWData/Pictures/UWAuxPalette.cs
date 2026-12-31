#nullable enable

namespace UWDataImport.UWData
{
    public class UWAuxPalette : IPalette
    {
        private readonly byte[] _auxPaletteData;

        private readonly UWPalette _palette;

        public UWAuxPalette(byte[] auxPaletteData, UWPalette palette)
        {
            _auxPaletteData = auxPaletteData;
            _palette = palette;
        }

        public byte[] GetBGRA(int index)
        {
            return _palette.GetBGRA(_auxPaletteData[index]);
        }

        public byte[] GetARGB(int index)
        {
            return _palette.GetARGB(_auxPaletteData[index]);
        }

        public byte[] GetRGB(int index)
        {
            return _palette.GetRGB(_auxPaletteData[index]);
        }

        public UWColor32 GetUWColor(int index)
        {
            return _palette.GetUWColor(_auxPaletteData[index]);
        }

        /// <summary>The index in the main palette that this 4-bit index points to.
        /// Needed where not the colour matters but the index itself has a
        /// meaning - for example the transparency triggers from XFER.DAT (see
        /// UWTransparencyTables).</summary>
        public byte GetMainPaletteIndex(int index)
        {
            return _auxPaletteData[index];
        }
    }
}
