#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    public class UWTile
    {
        public enum TileTypeEnum
        {
            solid,
            open,
            diagonal_se,
            diagonal_sw,
            diagonal_ne,
            diagonal_nw,
            slope_n,
            slope_s,
            slope_e,
            slope_w
        }

        public const int NorthTileIndex = 0;

        public const int EastTileIndex = 1;

        public const int SouthTileIndex = 2;

        public const int WestTileIndex = 3;

        public TileTypeEnum TileType;

        /// <summary>
        /// One height step of the original, already in world units.
        ///
        /// The tile carries its floor height in four bits, and we take it shifted four places
        /// to the left - so one step is sixteen. The same sixteen appears
        /// below at Slope and is the height a stair step has in the game.
        /// </summary>
        public const float HeightLevel = 16f;

        public ushort FloorHeight;

        public ushort CeilingHeight;

        public byte Slope;

        public ushort TextureWall;

        public ushort TextureFloor;

        public ushort TextureCeiling;

        public ushort FirstObjectIndex;

        public uint RawTileData;

        public int[] AdjacentTileIndices;

        public bool NoMagicAllowed;

        public bool HasDoor;

        public int NorthTile;

        public int EastTile;

        public int SouthTile;

        public int WestTile;

        public List<UWObject> ObjectsInTile { get; set; }

        public int X { get; set; }

        public int Z { get; set; }

        /// <summary>Whether the tile's texture indices name entries of the second game's texture map
        /// (UW2 plan phase 2 step 2): the wall's 6 bits and the floor's 4 bits index its 64 entries
        /// directly, the ceiling is entry 15 (Underworld Exhumed uw2 map/TEXTMAPS.C:9, TxmID; 3d/GRIDDB.C:585,
        /// the ceiling drawn with index 0xF). The first game's: walls 0 to 47, floors from 48, the
        /// ceiling 57.</summary>
        public bool Uw2TextureMap { get; }

        /// <summary>Where the floors start in the level's texture map: 48 in the first game's, 0 in the second's.</summary>
        public int FloorSlotBase => Uw2TextureMap ? 0 : 48;

        /// <summary>The second game's ceiling entry.</summary>
        public const int Uw2CeilingSlot = 15;

        public UWTile(int tileIndex, uint data, ushort[] textureInfos)
            : this(tileIndex, data, textureInfos, false)
        {
        }

        public UWTile(int tileIndex, uint data, ushort[] textureInfos, bool uw2TextureMap)
        {
            Uw2TextureMap = uw2TextureMap;
            ObjectsInTile = new List<UWObject>();
            AdjacentTileIndices = new int[4];
            NorthTile = (AdjacentTileIndices[0] = tileIndex + 64);
            EastTile = (AdjacentTileIndices[1] = tileIndex + 1);
            SouthTile = (AdjacentTileIndices[2] = tileIndex - 64);
            WestTile = (AdjacentTileIndices[3] = tileIndex - 1);
            X = tileIndex % 64;
            Z = tileIndex / 64;
            RawTileData = data;
            TileType = (TileTypeEnum)(data & 0xF);
            FloorHeight = (ushort)(data & 0xF0);
            CeilingHeight = 128;
            if (TileType == TileTypeEnum.slope_e || TileType == TileTypeEnum.slope_n || TileType == TileTypeEnum.slope_s || TileType == TileTypeEnum.slope_w)
            {
                Slope = 16;
            }
            else
            {
                Slope = 0;
            }
            byte b = (byte)((data & 0x3F0000) >> 16);
            byte b2 = (byte)((data & 0x3C00) >> 10);
            bool flag = false;
            if (uw2TextureMap)
            {
                NoMagicAllowed = (byte)((data & 0x4000) >> 14) == 1;
                HasDoor = (byte)((data & 0x8000) >> 15) == 1;
                TextureWall = textureInfos[b];
                TextureFloor = textureInfos[b2];
                TextureCeiling = textureInfos[Uw2CeilingSlot];
                FirstObjectIndex = (ushort)((data & 0xFFC00000u) >> 22);

                return;
            }
            if (!flag)
            {
                if (b >= 48)
                {
                    b = 0;
                }
                if (b2 >= 10)
                {
                    b2 = 0;
                }
            }
            NoMagicAllowed = (byte)((data & 0x4000) >> 14) == 1;
            HasDoor = (byte)((data & 0x8000) >> 15) == 1;
            TextureWall = textureInfos[b];
            TextureFloor = textureInfos[b2 + ((!flag) ? 48 : 0)];
            TextureCeiling = textureInfos[flag ? 32 : 57];
            if (data != 240)
            {
            }
            if (HasDoor)
            {
            }
            FirstObjectIndex = (ushort)((data & 0xFFC00000u) >> 22);
        }

        /// <summary>
        /// Sets the floor texture via its slot in the texture table (0 to 9) - and also writes
        /// the slot into the tile word (bits 10-13), so that UWLevelWriter writes it.
        /// Setting only TextureFloor is not enough for that: the field holds the texture value, not
        /// the slot, and the maze sense changes it purely for display.
        /// </summary>
        public void SetFloorTexture(int slot, ushort[] textureInfos)
        {
            TextureFloor = textureInfos[slot + FloorSlotBase];
            RawTileData = (RawTileData & ~0x3C00u) | ((uint)(slot & 0xF) << 10);
        }

        /// <summary>Like SetFloorTexture, for the wall (slot 0 to 47, bits 16-21).</summary>
        public void SetWallTexture(int index, ushort[] textureInfos)
        {
            TextureWall = textureInfos[index];
            RawTileData = (RawTileData & ~0x3F0000u) | ((uint)(index & 0x3F) << 16);
        }

        public void LoadObjects(List<UWObject?> masterList, UWTextures? textures)
        {
            UWObject? obj = masterList[FirstObjectIndex];

            if (obj == null)
                return;

            obj.TileX = X;
            obj.TileY = Z;
            CheckForSpecialProperty(obj, textures);
            ObjectsInTile.Add(obj);
            do
            {
                obj = obj.GetNextObjectInLine(masterList);
                if (obj != null)
                {
                    obj.TileX = X;
                    obj.TileY = Z;
                    CheckForSpecialProperty(obj, textures);
                    ObjectsInTile.Add(obj);
                }
            }
            while (obj != null);
        }

        private void CheckForSpecialProperty(UWObject uwObject, UWTextures? textures)
        {
            // The closed secret door wears the tile's wall texture.
            if (uwObject.ID == UWObjectIds.SecretDoor && textures != null)
            {
                uwObject.Texture = textures.GetTextureByType(UWTexture.TextureTypes.WALL, TextureWall);
            }
            if (uwObject.ID == UWObjectIds.Bridge && uwObject.Flags != 2)
            {
            }
        }

        public override string ToString()
        {
            return TileType.ToString();
        }
    }
}
