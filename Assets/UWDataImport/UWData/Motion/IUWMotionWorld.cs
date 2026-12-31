#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// An object as the motion core's collision scan sees it (ScanForCollisions_seg026_BF6): what
    /// the original reads from the object record and the level's tile lists. The host fills these
    /// for a tile; the COMOBJ properties the core reads itself by the item id.
    /// </summary>
    public struct UWMotionBody
    {
        /// <summary>The object index; a mover never collides with itself. 1 is the player.</summary>
        public int Index;

        /// <summary>Word 0 bits 0-8.</summary>
        public int ItemId;

        /// <summary>The eighth inside the tile, 0..7, and the coarse height 0..127.</summary>
        public int XPos;

        public int YPos;

        public int ZPos;

        /// <summary>A mobile record (index below 0x100 in the original): creatures, the player, a
        /// flying object.</summary>
        public bool IsMobile;

        /// <summary>Major class 1 (the player included).</summary>
        public bool IsCreature;

        /// <summary>Byte +0x15 bit 7 of a mobile non-creature: it has collided with a mobile already
        /// and is skipped by the scans of other mobiles.</summary>
        public bool CollidedWithMobile;

        /// <summary>Byte +0x12 of a thing in flight: who launched it (last_hit) - the magic satellite's source, which it
        /// never strikes (UWMotionCore.CollideObjects).</summary>
        public int Owner;

        /// <summary>Word 2 bits 7-9: the heading octant (a lying object's, a creature's facing); the
        /// tile routes read a closed door's orientation from it (UWTileTraverse).</summary>
        public int Direction;
    }

    /// <summary>
    /// WHAT THE MOTION CORE ASKS OF THE WORLD (UWMotionCore): the tiles, the objects of a tile, the random numbers,
    /// and the side effects of
    /// a collision that belong to the game - object use, triggers, the missile's hit, the push of
    /// what was struck, sounds. Everything in the original's units: tiles 0..63, eighths, coarse
    /// z, 16-bit headings.
    ///
    /// The host is the Unity side; the self-check builds a fake with a small tile map and a
    /// scripted RNG.
    /// </summary>
    public interface IUWMotionWorld
    {
        /// <summary>A modern motor for this world (the motor is the engine's own, so the
        /// world makes it; ours is UWCharacterMotor).</summary>
        IUWModernMotor CreateModernMotor(UWCommonObjectProperties properties);

        /// <summary>The tile's type (0 solid, 1 open, 2-5 diagonals, 6-9 slopes), floor height
        /// nibble 0..15 and terrain 0..3 (TERRAIN.DAT floor value &gt;&gt; 4: 1 water, 2 lava). False
        /// off the map; the core then treats the tile as solid.</summary>
        bool TryGetTile(int tileX, int tileY, out int type, out int floorNibble, out int terrain);

        /// <summary>The objects linked in this tile's list, in the list's order, appended to
        /// into. The mover itself may be among them; the core skips its own index.</summary>
        void GetBodiesInTile(int tileX, int tileY, List<UWMotionBody> into);

        /// <summary>RNG_seg005_DE7: 0..0x7FFF.</summary>
        int Random();

        /// <summary>The running game: the rule set the motion reads its speeds and quirks from.</summary>
        UWGameSession Session { get; }

        // ------------------------------------------------- CollideObjects_seg029_29EE_173

        /// <summary>The struck object USES ITSELF on the mover (COMOBJ byte 6 bit 1 of the struck
        /// one): the glowing rock joining the carried one.</summary>
        void UseOnMover(int otherIndex, int moverIndex, int hitTileX, int hitTileY);

        /// <summary>The struck object is a trigger (class 6): the move trigger fires. Returns the
        /// CollideObjects result it stands for (2 nothing, 4 obstacle, 8 end the step, 0x10 stop).</summary>
        int TriggerMove(int moverIndex, int otherIndex, int hitTileX, int hitTileY);

        /// <summary>The mover is a missile (COMOBJ byte 6 bit 1 of the mover) and strikes the
        /// object: MissileAttackHit_seg022_14BF. True when the struck object is gone afterwards
        /// (Tybal's orb) - the mover then stops dead.</summary>
        bool MissileHits(int moverIndex, int otherIndex, int moverTileX, int moverTileY);

        /// <summary>The momentum transfer seg029_29EE_3: the struck object gets the mover's heading,
        /// speed 0xEB and this vertical speed - a creature stores them in its record, a lying object
        /// is knocked loose (static to mobile) and moves on its own from the next update.</summary>
        void PushObject(int otherIndex, int heading, int speed, int vz, int hitTileX, int hitTileY);

        /// <summary>LoadSoundAtCoordinate(id, x, y, volume argument): the position in eighths.</summary>
        void PlaySoundAt(int sound, int x8, int y8, int volume);
    }
}
