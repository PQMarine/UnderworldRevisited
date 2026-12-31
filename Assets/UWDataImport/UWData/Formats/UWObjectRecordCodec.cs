#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE EIGHT-BYTE OBJECT RECORD, read and written in one place. The layout is the original's struct Object
    /// (object.h), whose macros are cited at the fields:
    ///
    ///   word 0  bits 0-8 item id, 9-12 flags, 13 doordir, 14 invisible, 15 is_quant
    ///   word 1  bits 0-6 zpos, 7-9 heading, 10-12 ypos, 13-15 xpos
    ///   word 2  bits 0-5 quality, 6-15 next (the chain link)
    ///   word 3  bits 0-5 owner, 6-15 quantity or special link
    ///
    /// THE FLAGS ARE FOUR BITS (ID_FLAGS 0x1E00; OBJ_FLAGS reads four, SET_FLAGS writes four)
    /// and the enchanted bit is the top one of them (ID_ENCHANT 0x1000, bit 3 of the field).
    /// UWObject.Flags carries the four bits and IsEnchanted is a view on bit 3. The writer
    /// must not re-add a stale bit 12 after a four-bit value has been written over it: the
    /// chain-removal trap counts down through SET_FLAGS (trigger_obj_del, TRIGGER.C), and a
    /// count that crossed 8 would come back as 15 after a save.
    ///
    /// The same record is the first eight bytes of a mobile object (UWNpcRecordCodec holds the
    /// nineteen after them) and of an inventory record in PLAYER.DAT.
    /// </summary>
    public static class UWObjectRecordCodec
    {
        public const int RecordSize = 8;

        // ------------------------------------------------- Word 0: id and flags

        /// <summary>ID_ITEM: bits 0-8.</summary>
        public const int IdMask = 0x1FF;

        /// <summary>ID_FLAGS 0x1E00: bits 9-12, four bits; FlagsMask applies to the field.</summary>
        public const int FlagsShift = 9;

        public const int FlagsMask = 0xF;

        /// <summary>ID_ENCHANT 0x1000, bit 12 of the word - bit 3 of the four-bit field.</summary>
        public const int EnchantedFlag = 0x8;

        /// <summary>ID_DOORDIR: bit 13.</summary>
        public const int DoorDirectionBit = 0x2000;

        /// <summary>ID_INVIS: bit 14, not drawn (the port's IsHidden).</summary>
        public const int InvisibleBit = 0x4000;

        /// <summary>ID_ISQUANT: bit 15, the last field is a quantity or a special property, not
        /// an object link (the port's HasQuantity).</summary>
        public const int IsQuantityBit = 0x8000;

        // ------------------------------------------------- Word 1: position

        /// <summary>POS_Z: bits 0-6.</summary>
        public const int ZPosMask = 0x7F;

        /// <summary>POS_HEADING 0x380: bits 7-9, eighths of a turn.</summary>
        public const int HeadingShift = 7;

        public const int HeadingMask = 0x7;

        /// <summary>POS_YFINE and POS_XFINE: bits 10-12 and 13-15, eighths of a tile.</summary>
        public const int YPosShift = 10;

        public const int XPosShift = 13;

        public const int FinePositionMask = 0x7;

        // ------------------------------------------------- Word 2: quality and chain link

        public const int QualityMask = 0x3F;

        /// <summary>The chain link ("next"): bits 6-15, an object number.</summary>
        public const int LinkShift = 6;

        public const int LinkMask = 0x3FF;

        // ------------------------------------------------- Word 3: owner and quantity

        public const int OwnerMask = 0x3F;

        /// <summary>Bits 6-15: a quantity (with IsQuantityBit and a value below SpecialLinkBit),
        /// a special property (with IsQuantityBit and SpecialLinkBit set) or the first object
        /// of the contents (without IsQuantityBit).</summary>
        public const int QuantityShift = 6;

        public const int QuantityMask = 0x3FF;

        /// <summary>LINK_SPECIAL 0x200 within the quantity field.</summary>
        public const int SpecialLinkBit = 0x200;

        // ------------------------------------------------- Reading

        /// <summary>The item id, for choosing the object's class before Read fills it.</summary>
        public static int ReadId(byte[] data, int at)
        {
            return UWBinary.Read16(data, at) & IdMask;
        }

        /// <summary>Fills every field of the record except the id (the constructor's).</summary>
        public static void Read(byte[] data, int at, UWObject obj)
        {
            int word0 = UWBinary.Read16(data, at);
            int word1 = UWBinary.Read16(data, at + 2);
            int word2 = UWBinary.Read16(data, at + 4);
            int word3 = UWBinary.Read16(data, at + 6);

            obj.Flags = (ushort)((word0 >> FlagsShift) & FlagsMask);
            obj.DoorDirection = (word0 & DoorDirectionBit) != 0;
            obj.IsHidden = (word0 & InvisibleBit) != 0;
            obj.HasQuantity = (word0 & IsQuantityBit) != 0;
            obj.ZPos = word1 & ZPosMask;
            obj.Heading = (ushort)((word1 >> HeadingShift) & HeadingMask);
            obj.YPos = (ushort)((word1 >> YPosShift) & FinePositionMask);
            obj.XPos = (ushort)((word1 >> XPosShift) & FinePositionMask);
            obj.Quality = (ushort)(word2 & QualityMask);
            obj.Link = (ushort)((word2 >> LinkShift) & LinkMask);
            obj.Owner = (ushort)(word3 & OwnerMask);
            obj.Quantity = (ushort)((word3 >> QuantityShift) & QuantityMask);
        }

        /// <summary>Word 2's link, for walking the chains in the bytes themselves.</summary>
        public static int ReadLink(byte[] data, int at)
        {
            return (UWBinary.Read16(data, at + 4) >> LinkShift) & LinkMask;
        }

        /// <summary>Word 3's quantity or special link.</summary>
        public static int ReadQuantityOrLink(byte[] data, int at)
        {
            return (UWBinary.Read16(data, at + 6) >> QuantityShift) & QuantityMask;
        }

        public static bool ReadIsQuantity(byte[] data, int at)
        {
            return (UWBinary.Read16(data, at) & IsQuantityBit) != 0;
        }

        // ------------------------------------------------- Writing

        /// <summary>The record as the object holds it: its own id, link and quantity.</summary>
        public static void Write(byte[] data, int at, UWObject obj)
        {
            Write(data, at, obj, obj.ID, obj.Link, obj.Quantity);
        }

        /// <summary>
        /// The record with the three fields a writer decides itself: the id (an open sack at
        /// the top of the inventory is written closed), the chain link (recomputed from the
        /// order of the lists) and the last field (a quantity, or the new number of the first
        /// contained object).
        /// </summary>
        public static void Write(byte[] data, int at, UWObject obj, int id, int link, int quantityOrLink)
        {
            int word0 = (id & IdMask)
                | ((obj.Flags & FlagsMask) << FlagsShift)
                | (obj.DoorDirection ? DoorDirectionBit : 0)
                | (obj.IsHidden ? InvisibleBit : 0)
                | (obj.HasQuantity ? IsQuantityBit : 0);

            int word1 = (obj.ZPos & ZPosMask)
                | ((obj.Heading & HeadingMask) << HeadingShift)
                | ((obj.YPos & FinePositionMask) << YPosShift)
                | ((obj.XPos & FinePositionMask) << XPosShift);

            int word2 = (obj.Quality & QualityMask) | ((link & LinkMask) << LinkShift);

            int word3 = (obj.Owner & OwnerMask) | ((quantityOrLink & QuantityMask) << QuantityShift);

            UWBinary.Write16(data, at, word0);
            UWBinary.Write16(data, at + 2, word1);
            UWBinary.Write16(data, at + 4, word2);
            UWBinary.Write16(data, at + 6, word3);
        }

        /// <summary>A released slot loses its item id and keeps the rest - that is how the
        /// original frees (Obj_Free leaves the record, the next CreateObj fills it; the
        /// reference's ReleaseFreeObject sets item_id to zero).</summary>
        public static void ClearId(byte[] data, int at)
        {
            UWBinary.Write16(data, at, UWBinary.Read16(data, at) & ~IdMask);
        }
    }
}
