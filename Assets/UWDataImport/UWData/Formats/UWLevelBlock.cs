#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// ONE LEVEL BLOCK OF EITHER GAME, READ AS THE FORMAT HAS IT:
    /// the tile words, the free and active lists, the magic word - the part both games share
    /// (UWLevArkLayout) - and the second game's animation overlays and timers after it (UWLevArkFile).
    /// The tile's fields as Underworld Exhumed's docs/FORMATS.md "The tile" gives them (map.h:44):
    /// word 0 bits 0-3 the type, 4-7 the floor height, 10-13 the floor texture (an index into the
    /// level's texture map), 14 no magic, 15 a door; word 2 bits 0-5 the wall texture, 6-15 the first
    /// object. The first game's world is built by UWLevel; this reader serves the second game's and the checks of both.
    ///
    /// TIMERS (level.h:29): 64 words, counted up to the first 0 (Anim_Load, MAP.C:147).
    /// </summary>
    public sealed class UWLevelBlock
    {
        private readonly byte[] _block;

        private UWLevelBlock(byte[] block, UWLevArkFile file)
        {
            _block = block;
            File = file;
        }

        /// <summary>A decoded level block; null when it is shorter than its game's block.</summary>
        public static UWLevelBlock? Read(byte[] block, UWLevArkFile file)
        {
            return block.Length < file.BlockSize ? null : new UWLevelBlock(block, file);
        }

        public UWLevArkFile File { get; }

        public bool HasMagic => UWBinary.ReadU16(_block, UWLevArkLayout.MagicOffset) == UWLevArkLayout.Magic;

        /// <summary>The tile's two words as one, word 0 low (x + 64 y).</summary>
        public uint TileWord(int tile) => UWBinary.Read32(_block, tile * UWLevArkLayout.TileRecordSize);

        public int TileType(int tile) => (int)(TileWord(tile) & 0xF);

        public int FloorHeight(int tile) => (int)((TileWord(tile) >> 4) & 0xF);

        /// <summary>The floor texture: an index into the level's texture map.</summary>
        public int FloorTexture(int tile) => (int)((TileWord(tile) >> 10) & 0xF);

        public bool IsNoMagic(int tile) => ((TileWord(tile) >> 14) & 1) != 0;

        public bool HasDoor(int tile) => ((TileWord(tile) >> 15) & 1) != 0;

        /// <summary>The wall texture: an index into the level's texture map.</summary>
        public int WallTexture(int tile) => (int)((TileWord(tile) >> 16) & 0x3F);

        public int FirstObject(int tile) => (int)(TileWord(tile) >> UWLevArkLayout.TileFirstObjectShift);

        public List<int> MobileFreeList => UWLevArkCodec.ReadMobileFreeList(_block, 0);

        public List<int> StaticFreeList => UWLevArkCodec.ReadStaticFreeList(_block, 0);

        public List<int> ActiveMobiles => UWLevArkCodec.ReadActiveMobiles(_block, 0);

        /// <summary>The second game's animation overlays inside the block; null for the first game, whose
        /// are a block of their own.</summary>
        public UWAnimationOverlay? Overlays => File.OverlayOffset < 0 ? null : UWAnimationOverlay.Load(_block, File.OverlayOffset, null);

        /// <summary>The second game's timers up to the first 0; empty for the first game.</summary>
        public List<int> Timers
        {
            get
            {
                List<int> timers = new List<int>();

                for (int at = 0; File.TimerOffset >= 0 && at < File.TimerCount; at++)
                {
                    int timer = UWBinary.ReadU16(_block, File.TimerOffset + (2 * at));

                    if (timer == 0)
                        break;

                    timers.Add(timer);
                }

                return timers;
            }
        }
    }
}
