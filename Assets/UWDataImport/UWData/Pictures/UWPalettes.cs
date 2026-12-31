#nullable enable

using System;
using System.Collections.Generic;
using System.IO;

namespace UWDataImport.UWData
{
    public class UWPalettes
    {
        private readonly List<UWPalette> _palettes;

        private readonly List<UWAuxPalette> _auxPalettes;

        public UWPalettes(string paletteDirectory)
        {
            // Path.Combine and the image's upper-case names keep a Linux build working: backslash paths and
            // lower-case patterns gave a black screen there.
            string path = Path.Combine(paletteDirectory, "PALS.DAT");
            string path2 = Path.Combine(paletteDirectory, "ALLPALS.DAT");
            byte[] array = File.ReadAllBytes(path);
            _palettes = new List<UWPalette>();
            for (int i = 0; i < array.Length; i += 768)
            {
                byte[] array2 = new byte[768];
                Array.Copy(array, i, array2, 0, 768);
                _palettes.Add(new UWPalette(array2));
            }
            array = File.ReadAllBytes(path2);
            _auxPalettes = new List<UWAuxPalette>();
            for (int j = 0; j < array.Length - 2; j += 16)
            {
                byte[] array3 = new byte[16];
                Array.Copy(array, j, array3, 0, 16);
                _auxPalettes.Add(new UWAuxPalette(array3, _palettes[0]));
            }
        }

        public byte[] GetMainPaletteBGRA(int paletteIndex, int colorIndex)
        {
            return _palettes[paletteIndex].GetBGRA(colorIndex);
        }

        public byte[] GetMainPaletteRGB(int paletteIndex, int colorIndex)
        {
            return _palettes[paletteIndex].GetRGB(colorIndex);
        }

        public UWPalette GetPalette(int index)
        {
            return _palettes[index];
        }

        public UWAuxPalette GetAuxPalette(int index)
        {
            return _auxPalettes[index];
        }

        public byte[] GetAuxPaletteBGRA(int paletteIndex, int colorIndex)
        {
            return _auxPalettes[paletteIndex].GetBGRA(colorIndex);
        }
    }
}
