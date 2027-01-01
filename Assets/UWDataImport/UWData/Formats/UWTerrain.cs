#nullable enable

using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Terrain properties of the wall and floor textures from "terrain.dat"
    /// (uw-formats.txt 4.9). One 16-bit word per texture, 256 wall textures from the start of the file and
    /// 256 floor textures from 0x200.
    ///
    /// This is the file that marks water and lava as such: it tells a water tile from a normal one.
    /// Along the way it also names windows, gratings, drains and stairs, which can be cross-checked
    /// against the texture names from string block 10.
    /// </summary>
    public class UWTerrain
    {
        public enum TerrainType
        {
            Normal = 0x0000,
            AnkhMural = 0x0002,
            StairsUp = 0x0003,
            StairsDown = 0x0004,
            Pipe = 0x0005,
            Grating = 0x0006,
            Drain = 0x0007,
            ChainedPrincess = 0x0008,
            Window = 0x0009,
            Tapestry = 0x000A,
            TexturedDoor = 0x000B,
            Water = 0x0010,
            Lava = 0x0020
        }

        private const int TextureCount = 256;

        private const int FloorOffset = 0x200;

        private readonly ushort[] _wall = new ushort[TextureCount];

        private readonly ushort[] _floor = new ushort[TextureCount];

        public bool IsLoaded { get; private set; }

        /// <summary>The second game's words, its own layout (null for the first game's data).</summary>
        public UWTerrainUw2? Uw2 { get; private set; }

        /// <summary>
        /// The terrain of either game. The second game's file is a
        /// word per T64.TR texture, walls and floors alike, read by UWTerrainUw2; this class serves its
        /// water and lava classes as Water and Lava for both lookups, everything else (ice, currents,
        /// stairs) as Normal - those are read from Uw2 by the second game's own rules.
        /// </summary>
        public UWTerrain(string dataPath, UWGame game)
        {
            string file = Path.Combine(dataPath, "TERRAIN.DAT");

            if (game == UWGame.Uw2)
            {
                if (!File.Exists(file))
                    return;

                Uw2 = new UWTerrainUw2(File.ReadAllBytes(file));

                for (int index = 0; index < TextureCount; index++)
                {
                    int terrainClass = Uw2.Class(index);
                    TerrainType type = terrainClass == UWTerrainUw2.ClassWater ? TerrainType.Water
                        : terrainClass == UWTerrainUw2.ClassLava ? TerrainType.Lava : TerrainType.Normal;

                    _wall[index] = (ushort)type;
                    _floor[index] = (ushort)type;
                }

                IsLoaded = true;

                return;
            }

            if (!File.Exists(file))
                return;

            byte[] data = File.ReadAllBytes(file);

            if (data.Length < FloorOffset + (TextureCount * 2))
                return;

            for (int index = 0; index < TextureCount; index++)
            {
                _wall[index] = (ushort)(data[index * 2] | (data[(index * 2) + 1] << 8));
                _floor[index] = (ushort)(data[FloorOffset + (index * 2)]
                    | (data[FloorOffset + (index * 2) + 1] << 8));
            }

            IsLoaded = true;
        }

        public TerrainType GetWallTerrain(int textureIndex)
        {
            return textureIndex >= 0 && textureIndex < TextureCount
                ? (TerrainType)_wall[textureIndex]
                : TerrainType.Normal;
        }

        /// <summary>Whether this is the wall decoration with the chained princess on it: Arial in her cell.</summary>
        public bool IsChainedPrincess(UWObject obj)
        {
            return IsLoaded && obj.ID == UWClickRules.SpecialDecorationObjectId && obj.Texture != null
                && GetWallTerrain(obj.Texture.Index) == TerrainType.ChainedPrincess;
        }

        public TerrainType GetFloorTerrain(int textureIndex)
        {
            return textureIndex >= 0 && textureIndex < TextureCount
                ? (TerrainType)_floor[textureIndex]
                : TerrainType.Normal;
        }

        /// <summary>Floor on which the player swims instead of walking.</summary>
        public bool IsWaterFloor(int textureIndex)
        {
            return GetFloorTerrain(textureIndex) == TerrainType.Water;
        }

        /// <summary>Floor that causes damage.</summary>
        public bool IsLavaFloor(int textureIndex)
        {
            return GetFloorTerrain(textureIndex) == TerrainType.Lava;
        }

        /// <summary>Window texture - the wall decoration 366/367 uses it to show the window
        /// onto the volcano's maw (see UWObjectMechanics.IsWindowTexture).</summary>
        public bool IsWindowWall(int textureIndex)
        {
            return GetWallTerrain(textureIndex) == TerrainType.Window;
        }
    }
}
