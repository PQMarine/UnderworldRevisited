#nullable enable

using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// LIGHT.DAT: 16 blocks of 256 bytes each, one per brightness level. Each block maps
    /// a palette index (palette 0) to the palette index that is actually to be shown
    /// at this brightness - block 0 is the original colours, block 15 is "almost
    /// black" (see UWFileInfo.txt 3.1.3). This presumably also resolves the small
    /// per-vertex values from the 3D model Gouraud nodes (00D4) - see
    /// UWObjectSpawner.Spawn3DModel.
    /// </summary>
    public class UWLightLevels
    {
        public const int LevelCount = 16;
        private const int BlockSize = 256;

        private readonly byte[][] _levels;

        public UWLightLevels(string dataDirectory)
        {
            _levels = new byte[LevelCount][];

            string path = Path.Combine(dataDirectory, "LIGHT.DAT");
            byte[] data = File.ReadAllBytes(path);

            for (int i = 0; i < LevelCount; i++)
            {
                _levels[i] = new byte[BlockSize];

                if ((i * BlockSize) + BlockSize <= data.Length)
                    System.Array.Copy(data, i * BlockSize, _levels[i], 0, BlockSize);
            }
        }

        /// <summary>Maps paletteIndex at brightness level level (0=original colours,
        /// 15=almost black) to the palette index that is actually to be shown.</summary>
        public byte Remap(int level, int paletteIndex)
        {
            int clampedLevel = level < 0 ? 0 : (level >= LevelCount ? LevelCount - 1 : level);
            int index = paletteIndex < 0 ? 0 : (paletteIndex >= BlockSize ? BlockSize - 1 : paletteIndex);

            return _levels[clampedLevel][index];
        }
    }
}
