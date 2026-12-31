#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE NINETEEN EXTRA BYTES OF A MOBILE OBJECT - record offsets 0x08 to 0x1A, the
    /// creature's mind as the original keeps it (object.h's OBJ_* macros from OBJ_HP on,
    /// Docs/AI/creature-ai.md 2.1) - where each value sits, for UWNpc,
    /// the level's reading and UWLevelWriter alike.
    /// The offsets here count from the first extra byte, so record offset 0x08 + n is byte n
    /// (UWNpc.RawNpcBytes[n]).
    ///
    /// They stay bytes in the port too: UWNpc's properties read and write them, so a level takes them over as they are
    /// and gives them back the same way.
    /// </summary>
    public static class UWNpcRecordCodec
    {
        public const int ByteCount = 19;

        // ------------------------------------------------- Offsets within the nineteen bytes

        /// <summary>0x08: hit points, one byte (OBJ_HP).</summary>
        public const int HitPointsByte = 0;

        /// <summary>0x09: the moving heading, 256 steps per turn.</summary>
        public const int FineHeadingByte = 1;

        /// <summary>0x0A: due slot, tile state, attitude locked (OBJ_BIN, OBJ_TERRAIN, OBJ_LONER).</summary>
        public const int StateByte = 2;

        /// <summary>0x0B: goal, gtarg, frame (OBJ_GOAL, OBJ_GTARG, OBJ_FRAME).</summary>
        public const int GoalWord = 3;

        /// <summary>0x0D: the attitude word (OBJ_OLDGOAL, OBJ_TARGETZ, OBJ_TEMP, OBJ_NOHEAL,
        /// OBJ_POWERFUL, OBJ_HAS_INV, OBJ_TALKEDTO, OBJ_ATTITUDE).</summary>
        public const int AttitudeWord = 5;

        /// <summary>0x0F: destination tile and swing charge (OBJ_DESTX, OBJ_DESTY, OBJ_ATKFRAME).</summary>
        public const int DestinationWord = 7;

        /// <summary>0x11: damage taken since the last decision (OBJ_DAMAGE).</summary>
        public const int DamageByte = 9;

        /// <summary>0x12: the last attacker's object number.</summary>
        public const int AttackerByte = 10;

        /// <summary>0x13: speed and the gravity bit (OBJ_SPEED).</summary>
        public const int SpeedByte = 11;

        /// <summary>0x14: update interval and pitch (OBJ_RATE, OBJ_PITCH).</summary>
        public const int IntervalByte = 12;

        /// <summary>0x15: the animation sequence and two flags (OBJ_SEQ, OBJ_B15_6, OBJ_B15_7).</summary>
        public const int AnimationByte = 13;

        /// <summary>0x16: path slot and the current tile (OBJ_PATH, OBJ_HOMEY, OBJ_HOMEX).</summary>
        public const int HomeWord = 14;

        /// <summary>0x18: the fine facing and three path bits (OBJ_FINEHEAD, OBJ_B18_5..7).</summary>
        public const int FacingByte = 16;

        /// <summary>0x19: perception and temper flags, the spell slot, ally, fed (OBJ_B19_*,
        /// OBJ_CAST, OBJ_ALLY, OBJ_FED).</summary>
        public const int FlagsByte = 17;

        /// <summary>0x1A: the conversation slot (npc_whoami).</summary>
        public const int WhoAmIByte = 18;

        // ------------------------------------------------- StateByte

        public const int DueSlotMask = 0xF;

        public const int TileStateShift = 4;

        public const int TileStateMask = 0x7;

        /// <summary>OBJ_LONER, bit 7: exempt from its race's attitude changes.</summary>
        public const int AttitudeLockedBit = 0x80;

        // ------------------------------------------------- GoalWord

        public const int GoalMask = 0xF;

        public const int GTargShift = 4;

        public const int GTargMask = 0xFF;

        public const int FrameShift = 12;

        public const int FrameMask = 0xF;

        // ------------------------------------------------- AttitudeWord

        /// <summary>OBJ_OLDGOAL, bits 0-3: the goal saved while another runs.</summary>
        public const int BackupGoalMask = 0xF;

        public const int DestinationHeightShift = 4;

        public const int DestinationHeightMask = 0xF;

        /// <summary>OBJ_TEMP, bit 8: made during play, deleted on leaving the level.</summary>
        public const int SpawnedBit = 0x100;

        /// <summary>OBJ_NOHEAL, bit 9: no healing on leaving the level.</summary>
        public const int NoHealingBit = 0x200;

        /// <summary>OBJ_POWERFUL, bit 10: a strong individual.</summary>
        public const int StrongBit = 0x400;

        /// <summary>OBJ_HAS_INV, bit 12: the belongings have been rolled.</summary>
        public const int LootSpawnedBit = 0x1000;

        /// <summary>OBJ_TALKEDTO, bit 13.</summary>
        public const int TalkedToBit = 0x2000;

        /// <summary>OBJ_ATTITUDE, bits 14-15: 0 hostile, 1 upset, 2 mellow, 3 friendly.</summary>
        public const int AttitudeShift = 14;

        public const int AttitudeMask = 0x3;

        // ------------------------------------------------- DestinationWord

        public const int DestinationXMask = 0x3F;

        public const int DestinationYShift = 6;

        public const int DestinationYMask = 0x3F;

        public const int ChargeShift = 12;

        public const int ChargeMask = 0xF;

        // ------------------------------------------------- SpeedByte

        public const int SpeedMask = 0x7F;

        public const int GravityBit = 0x80;

        // ------------------------------------------------- IntervalByte

        public const int IntervalMask = 0x7;

        public const int PitchShift = 3;

        public const int PitchMask = 0x1F;

        // ------------------------------------------------- AnimationByte

        public const int AnimationMask = 0x3F;

        public const int StandingBit = 0x40;

        public const int HasPathBit = 0x80;

        // ------------------------------------------------- HomeWord

        public const int PathSlotMask = 0xF;

        /// <summary>OBJ_HOMEY bits 4-9 and OBJ_HOMEX bits 10-15: the CURRENT tile (uw-formats
        /// calls it npc_xhome/npc_yhome; the home post is in quality and owner).</summary>
        public const int HomeYShift = 4;

        public const int HomeXShift = 10;

        public const int HomeMask = 0x3F;

        // ------------------------------------------------- FacingByte

        public const int FacingResidualMask = 0x1F;

        public const int NewDestinationBit = 0x20;

        public const int BlockedBit = 0x40;

        public const int StraightLineKnownBit = 0x80;

        // ------------------------------------------------- FlagsByte

        public const int TargetConfirmedBit = 0x1;

        public const int HeardSomethingBit = 0x2;

        public const int SpellSlotShift = 2;

        public const int SpellSlotMask = 0x3;

        public const int MadeStandBit = 0x10;

        public const int RelentlessBit = 0x20;

        /// <summary>OBJ_ALLY, bit 6: on the player's side.</summary>
        public const int AllyBit = 0x40;

        /// <summary>OBJ_FED, bit 7: the hunger bit of the conversation import.</summary>
        public const int HungryBit = 0x80;

        // ------------------------------------------------- Reading and writing

        /// <summary>The nineteen bytes of the file into the creature's own.</summary>
        public static void Read(byte[] data, int at, UWNpc npc)
        {
            System.Array.Copy(data, at, npc.RawNpcBytes, 0, ByteCount);
        }

        /// <summary>The creature's nineteen bytes into the file, as they are.</summary>
        public static void Write(byte[] data, int at, UWNpc npc)
        {
            System.Array.Copy(npc.RawNpcBytes, 0, data, at, ByteCount);
        }
    }
}
