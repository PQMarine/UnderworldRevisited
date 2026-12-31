#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S TEXTURE MAP (phase 1 step 2; UE FORMATS.md "The texture map", TEXTMAPS.C:64
    /// and :93): 64 words, texture numbers in T64.TR, for walls and floors alike; then three words of
    /// the six door textures, low byte first. The first game's (48 walls, 10 floors, the doors) is
    /// UWLevel's.
    /// </summary>
    public sealed class UWTextureMapUw2
    {
        public const int TextureCount = 64;

        public const int DoorCount = 6;

        public readonly int[] Textures = new int[TextureCount];

        public readonly int[] Doors = new int[DoorCount];

        /// <summary>A texture map block; null when it is shorter than 0x86.</summary>
        public static UWTextureMapUw2? Read(byte[] block)
        {
            if (block.Length < UWLevArkFile.Uw2TextureMapSize)
                return null;

            UWTextureMapUw2 map = new UWTextureMapUw2();

            for (int at = 0; at < TextureCount; at++)
                map.Textures[at] = UWBinary.ReadU16(block, 2 * at);

            for (int at = 0; at < DoorCount; at++)
                map.Doors[at] = block[(2 * TextureCount) + at];

            return map;
        }
    }
}
