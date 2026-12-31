#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// A THING IN FLIGHT IN THE LEVEL DATA: the nineteen extra bytes of a mobile record that is no creature, read into the
    /// motion's UWMobileRecord and written back from it.
    ///
    /// The original keeps a flying arrow, a thrown thing or a spell missile as a mobile object in its
    /// tile's list and on the active mobile list (Obj_Alloc appends it, UnderworldExhumed
    /// obj/OBJECTS.C:225-245), and its level block is a plain memory image (map/MAP.C:90-135), so a
    /// save holds it with its whole motion state. move_mobile (critter/AI.C:1539-1567) steps every
    /// entry of the active list, a non-creature through move_me_joe (critter/PATHFIND.C:174-198):
    /// get_phys_data reads the record (motion/OBJPHYS.C:211-274: heading byte 0x09, speed byte 0x13
    /// bits 0-6 times 0x2F, vertical speed (pitch - 16) &lt;&lt; 6 from byte 0x14, gravity byte 0x13
    /// bit 7, the fine position from words 0x0B, 0x0D, 0x0F), do_crit_phys moves it, set_phys_data
    /// writes it back (OBJPHYS.C:276-360) - the same step our UWMobileObjectMotion runs. Nothing in
    /// it depends on how the flight began: a loaded arrow flies on exactly as one just shot.
    ///
    /// The offsets are UWNpcRecordCodec's (record offset 0x08 + n is byte n); for a non-creature the
    /// creature's goal, attitude and destination words hold the fine x, y and z (object.h). The bytes
    /// the motion does not own (0x0A bit 7, 0x11, 0x15 bits 0-6, 0x16 bits 0-3, 0x18 bits 5-7, 0x19,
    /// 0x1A bits 3-7) stay as they were read.
    /// </summary>
    public static class UWMobileRecordCodec
    {
        /// <summary>Byte 0x12, last_hit: who launched it (UWMobileRecord.Owner).</summary>
        public const int OwnerByte = UWNpcRecordCodec.AttackerByte;

        /// <summary>Byte 0x15 bit 7: collided with a mobile already (OBJ_B15_7).</summary>
        public const int CollidedBit = UWNpcRecordCodec.HasPathBit;

        /// <summary>Byte 0x1A bits 0-2: the heading the thing lies in once it comes to rest -
        /// mob_to_static's SET_HEADING(st, obj->whoami), OBJPHYS.C:466.</summary>
        public const int StaticHeadingMask = 0x7;

        /// <summary>
        /// The record of a mobile non-creature lying in the list of tile tileX, tileY, from its
        /// nineteen bytes (raw, UWNpc.RawNpcBytes) and its first eight (the object: word 2's
        /// eighth, z and octant). The flight index is the host's to give.
        /// </summary>
        public static UWMobileRecord Read(UWObject obj, byte[] raw, int tileX, int tileY)
        {
            UWMobileRecord record = new UWMobileRecord
            {
                Object = obj,
                TileX = tileX & UWNpcRecordCodec.HomeMask,
                TileY = tileY & UWNpcRecordCodec.HomeMask,
                XPos = obj.XPos & 7,
                YPos = obj.YPos & 7,
                ZPos = obj.ZPos & UWObjectRecordCodec.ZPosMask,
                Octant = obj.Heading & UWObjectRecordCodec.HeadingMask
            };

            if (raw == null || raw.Length < UWNpcRecordCodec.ByteCount)
                return record;

            record.Hp = raw[UWNpcRecordCodec.HitPointsByte];
            record.HeadingByte = raw[UWNpcRecordCodec.FineHeadingByte];
            record.Phase = raw[UWNpcRecordCodec.StateByte] & UWNpcRecordCodec.DueSlotMask;
            record.ContactIndex = (raw[UWNpcRecordCodec.StateByte] >> UWNpcRecordCodec.TileStateShift) & UWNpcRecordCodec.TileStateMask;
            record.FineX = UWBinary.ReadU16(raw, UWNpcRecordCodec.GoalWord);
            record.FineY = UWBinary.ReadU16(raw, UWNpcRecordCodec.AttitudeWord);
            record.FineZ = UWBinary.ReadU16(raw, UWNpcRecordCodec.DestinationWord);
            record.Owner = raw[OwnerByte];
            record.SpeedByte = raw[UWNpcRecordCodec.SpeedByte] & UWNpcRecordCodec.SpeedMask;
            record.GravityBit = (raw[UWNpcRecordCodec.SpeedByte] & UWNpcRecordCodec.GravityBit) != 0;
            record.Period = raw[UWNpcRecordCodec.IntervalByte] & UWNpcRecordCodec.IntervalMask;
            record.VzField = (raw[UWNpcRecordCodec.IntervalByte] >> UWNpcRecordCodec.PitchShift) & UWNpcRecordCodec.PitchMask;
            record.CollidedWithMobile = (raw[UWNpcRecordCodec.AnimationByte] & CollidedBit) != 0;
            record.FineHeadingBits = raw[UWNpcRecordCodec.FacingByte] & UWNpcRecordCodec.FacingResidualMask;
            record.StaticHeading = raw[UWNpcRecordCodec.WhoAmIByte] & StaticHeadingMask;

            return record;
        }

        /// <summary>
        /// The nineteen bytes of the record: baseBytes (the bytes read, or null for a flight that began
        /// in ours - Obj_Alloc does not clear a record, mob_init and missile_fire set what the motion
        /// reads, so the rest is 0 here) with the motion's fields written over it.
        /// </summary>
        public static byte[] Write(UWMobileRecord record, byte[]? baseBytes)
        {
            byte[] raw = baseBytes != null && baseBytes.Length >= UWNpcRecordCodec.ByteCount
                ? (byte[])baseBytes.Clone()
                : new byte[UWNpcRecordCodec.ByteCount];

            raw[UWNpcRecordCodec.HitPointsByte] = (byte)record.Hp;
            raw[UWNpcRecordCodec.FineHeadingByte] = (byte)record.HeadingByte;
            raw[UWNpcRecordCodec.StateByte] = (byte)((raw[UWNpcRecordCodec.StateByte] & UWNpcRecordCodec.AttitudeLockedBit)
                | ((record.ContactIndex & UWNpcRecordCodec.TileStateMask) << UWNpcRecordCodec.TileStateShift)
                | (record.Phase & UWNpcRecordCodec.DueSlotMask));
            UWBinary.Write16(raw, UWNpcRecordCodec.GoalWord, record.FineX & 0xFFFF);
            UWBinary.Write16(raw, UWNpcRecordCodec.AttitudeWord, record.FineY & 0xFFFF);
            UWBinary.Write16(raw, UWNpcRecordCodec.DestinationWord, record.FineZ & 0xFFFF);
            raw[OwnerByte] = (byte)record.Owner;
            raw[UWNpcRecordCodec.SpeedByte] = (byte)((record.SpeedByte & UWNpcRecordCodec.SpeedMask)
                | (record.GravityBit ? UWNpcRecordCodec.GravityBit : 0));
            raw[UWNpcRecordCodec.IntervalByte] = (byte)(((record.VzField & UWNpcRecordCodec.PitchMask) << UWNpcRecordCodec.PitchShift)
                | (record.Period & UWNpcRecordCodec.IntervalMask));
            raw[UWNpcRecordCodec.AnimationByte] = (byte)((raw[UWNpcRecordCodec.AnimationByte] & ~CollidedBit)
                | (record.CollidedWithMobile ? CollidedBit : 0));

            int home = UWBinary.Read16(raw, UWNpcRecordCodec.HomeWord) & UWNpcRecordCodec.PathSlotMask;

            home |= ((record.TileY & UWNpcRecordCodec.HomeMask) << UWNpcRecordCodec.HomeYShift)
                | ((record.TileX & UWNpcRecordCodec.HomeMask) << UWNpcRecordCodec.HomeXShift);
            UWBinary.Write16(raw, UWNpcRecordCodec.HomeWord, home);

            raw[UWNpcRecordCodec.FacingByte] = (byte)((raw[UWNpcRecordCodec.FacingByte] & ~UWNpcRecordCodec.FacingResidualMask)
                | (record.FineHeadingBits & UWNpcRecordCodec.FacingResidualMask));
            raw[UWNpcRecordCodec.WhoAmIByte] = (byte)((raw[UWNpcRecordCodec.WhoAmIByte] & ~StaticHeadingMask)
                | (record.StaticHeading & StaticHeadingMask));

            return raw;
        }

        /// <summary>Word 2 of the record in flight (z, octant, eighths), from the motion's fields:
        /// set_phys_data keeps them current with every step (OBJPHYS.C:302-304), and missile_fire
        /// sets the octant from the launch heading (combat/MISSILE.C:274).</summary>
        public static int PositionWord(UWMobileRecord record)
        {
            return (record.ZPos & UWObjectRecordCodec.ZPosMask)
                | ((record.Octant & UWObjectRecordCodec.HeadingMask) << UWObjectRecordCodec.HeadingShift)
                | ((record.YPos & UWObjectRecordCodec.FinePositionMask) << UWObjectRecordCodec.YPosShift)
                | ((record.XPos & UWObjectRecordCodec.FinePositionMask) << UWObjectRecordCodec.XPosShift);
        }

        /// <summary>
        /// Whether a mobile object of the level data is IN FLIGHT: a non-creature on the active
        /// mobile list (move_mobile steps exactly that list) that is linked in a tile's list. A
        /// non-creature in a mobile slot off the list (our writer gives an item one when the static
        /// list is empty) lies still, as it would in the original.
        /// </summary>
        public static bool IsInFlight(UWObject obj, bool onActiveList, bool inTileList)
        {
            return obj is UWNpc && obj.ID != 0 && !UWObjectIds.IsCreature(obj.ID)
                && onActiveList && inTileList;
        }
    }
}
