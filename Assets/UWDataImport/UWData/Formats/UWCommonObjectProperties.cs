#nullable enable

using System.Collections.Generic;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Properties that EVERY object has, from "comobj.dat" (uw-formats.txt 6.2). It supplies fundamentals:
    /// height and radius (collision), mass, value and a bit telling whether an object can be picked up.
    ///
    /// Layout: two header bytes, then 11 bytes per object id. The count is
    /// (file length - 2) / 11, so 512 entries in uw1 - exactly the object id range.
    ///
    /// Indexing is by the RAW object id, without the project's usual +1: that only applies when
    /// looking up strings, not to tables that are themselves sorted by object id.
    /// </summary>
    public class UWCommonObjectProperties
    {
        public struct Entry
        {
            /// <summary>According to the docs roughly half the pixel height of the object; 0 for objects
            /// that have no collision.</summary>
            public byte Height;

            /// <summary>Bits 0-2 of the mass word. 4 for bridge and anvil, 3 for doors,
            /// 2 for all creatures.</summary>
            public byte Radius;

            /// <summary>Mass in tenths of stones (bits 4-15 of the mass word).</summary>
            public int MassTenthStones;

            /// <summary>Bit 3 of the mass word: NPCs, 3D models and some animations.</summary>
            public bool IsAnimated;

            public int Value;

            /// <summary>Flags bit 1: set for most 3D models (not for doors,
            /// projectiles, pillar, gravestone).</summary>
            public bool Is3DModel;

            /// <summary>Byte 6 bit 1: thrown at something, the object is USED on what it hits
            /// (CollideObjects_seg029_29EE_173) - the orb rock on Tybal's orb. The same bit on the
            /// STRUCK object makes it use itself on the mover: the glowing rock that joins the
            /// carried one when walked over (UWGlowingRockRules).</summary>
            public bool UsedWhenThrown;

            /// <summary>Byte 6 bit 0: solid - the collision stops a mover at this object only when
            /// it is set (CollideObjects_seg029_29EE_173). Clear on everything of height 0 and, of
            /// the objects with a height, only on the glowing rock (and the move trigger).</summary>
            public bool IsSolid;

            /// <summary>Flags bit 2: set for all switches and levers.</summary>
            public bool IsSwitch;

            /// <summary>
            /// Flags bit 3: the object is not affected by gravity.
            ///
            /// Based on it, the reference sets the fall acceleration of a flying object to
            /// zero instead of minus four (ObjectCreator.InitMobileObject via
            /// UnkBit_0X13_Bit7, evaluated in motion_init). So it decides whether a
            /// projectile flies straight or follows a ballistic arc.
            ///
            /// TWELVE OBJECTS CARRY IT, and the selection is so plausible that it speaks for
            /// itself: fireball, lightning and magic missile - but NOT acid. Plus
            /// the pure images such as blood, mist, explosion, splash. Arrow, bolt,
            /// sling stone and rock do not carry it and fall.
            ///
            /// This matches the original: the fireball flies straight, the acid projectile in an arc.
            /// </summary>
            public bool IsWeightless;

            /// <summary>Byte 3 bit 5, struct ComObj's "pickup". The docs read it as "can be picked up", with exceptions that
            /// have it set anyway (urn, orb, campfire, fountain, cauldron); what the hand takes is Pickable below, for both games.</summary>
            public bool CanBePickedUp;

            /// <summary>Byte 7 bit 5 (struct ComObj's "pickable", uw2 include/object.h): what pick_3d lets the hand take
            /// (INTERACT.C: releaseable = co->pickable &amp;&amp; !IsMobElem). CanBePickedUp above is byte 3 bit 5, the struct's
            /// "pickup" - another bit (in the second game a campfire has "pickup" and cannot be taken).</summary>
            public bool Pickable;

            /// <summary>Flags bit 7: container (according to the docs except the cauldron).</summary>
            public bool IsContainer;

            /// <summary>Bits 6-7 of byte 3. For 0 and 2 a newly created object gets
            /// quantity 1 plus the quantity bit (UW.EXE PrepareNewObjectProps_seg035_3E).</summary>
            public int QuantityClass;

            /// <summary>Whether a newly created object starts with quantity 1, see QuantityClass.</summary>
            public bool StartsWithQuantity => QuantityClass == 0 || QuantityClass == 2;

            /// <summary>Bits 2-3 of byte 6. QualityClass*6 + quality gives the index into
            /// string block 5 (condition descriptions such as "sturdy", "badly damaged").</summary>
            public int QualityClass;

            /// <summary>
            /// Bits 5-8 of the word at byte 6, 0 to 15: how much of its vertical speed a
            /// flying object keeps when it strikes floor or ceiling. UW.EXE reads it into the
            /// motion parameters at +16h (InitMotionParams_seg029_29EE_3CC); on impact the
            /// vertical speed becomes -(speed / 15) * value and the horizontal loses
            /// (15 - value) / 30 of itself (reference: DoCollision_seg031_2CFA_D1F).
            /// Rock and sling stone 1, crossbow bolt 4, boulder 0.
            /// </summary>
            public int Elasticity;

            /// <summary>
            /// Bit 4 of byte 6: the object slides further. While it moves along the ground,
            /// UW.EXE rebuilds its momentum every motion tick from the stored momentum / 0x2F times
            /// 0x29 plus 4 for this bit, and stops it once that stored value is 2 plus 2 for this
            /// bit or less (InitMotionParams_seg029_29EE_3CC; reference motion_init). All
            /// ammunition has it, creatures do not.
            /// </summary>
            public bool SlidesFurther;

            /// <summary>
            /// Bits 1-4 of byte 7: how likely a projectile breaks when it comes to rest - the
            /// chance is value / 8, followed by the culling test (reference:
            /// ObjectHitsFloorTile_seg030_2BB7_DDF). Arrow 3, bolt and sling stone 4, rock 5; 9
            /// detonates (fireball, lightning), 10 is something else. Everything else has 0.
            /// </summary>
            public int ProjectileCulling;

            /// <summary>Bits 2-5 of byte 9 - the culling priority, see ProjectileCulling.</summary>
            public int CullingPriority => (Byte9 >> 2) & 0xF;

            /// <summary>Byte 8: which damage types the object is immune to, and whether it
            /// is undead. Interpretation and evidence see UWDamageTypes.</summary>
            public byte Resistances;

            /// <summary>Bits 0-3 of byte 10.</summary>
            public int QualityType;

            /// <summary>Bit 4 of byte 10: the object has a displayable
            /// "look at" description.</summary>
            public bool HasLookDescription;

            /// <summary>Bit 7 of byte 7: the object can have an owner
            /// ("belongs to ...").</summary>
            public bool CanHaveOwner;

            /// <summary>
            /// Byte 9, without meaning in the docs ("TODO unknown", only bit 0 for NPCs and
            /// flat texture objects is described). The values are all multiples of 4.
            ///
            /// In the original this value decides whether an item is lost in water - see SinksInLiquid.
            /// </summary>
            public byte Byte9;

            /// <summary>
            /// Whether the item is lost in water and lava AT THE LOWEST culling range. This is not the whole
            /// rule: the range is rolled per landing and the count of a stack helps as well, see
            /// UWLiquidCulling, which is also where the evidence sits. Kept because it says in one word
            /// what the value means.
            ///
            /// There is NO flag for it. Map and scroll are identical byte for
            /// byte in COMOBJ.DAT except for the money value, but behave differently in water -
            /// all 88 bit positions were checked against the observations, none separates them.
            /// Byte 9 as a number, on the other hand, separates them completely:
            ///
            ///   stayed:     shiny sword 60, shiny shield 60, wand 40,
            ///               cup 60, rune bag 60
            ///   destroyed:  gold ring 32, sack 32, scroll 32,
            ///               meat 24, red and green potion 24
            ///
            /// The threshold is 40: ruby (36) and sapphire (44) lie together in the same gold chest
            /// on level 1, tile 57/58 - same object class, same location. The sapphire stays,
            /// the ruby sinks. From above, the wand with 40 bounds it, which stays.
            ///
            /// Above the threshold are, among others, the Key of Infinity, the
            /// Keys of Truth, Love and Courage, the two-part keys and
            /// all rune stones - i.e. the things whose loss would make the game
            /// unwinnable. What else byte 9 means is open.
            /// </summary>
            public bool SinksInLiquid => UWLiquidCulling.AlwaysSwallows(CullingPriority);
        }

        /// <summary>From this value in byte 9 an item survives the water. From the
        /// user's throwing tests, see Entry.SinksInLiquid.</summary>
        public const int LiquidSurvivalThreshold = 40;

        private const int EntrySize = 11;

        private const int HeaderSize = 2;

        private readonly Entry[] _entries;

        public int Count => _entries.Length;

        public UWCommonObjectProperties(string dataPath)
        {
            string file = Path.Combine(dataPath, "COMOBJ.DAT");

            if (!File.Exists(file))
            {
                _entries = new Entry[0];
                return;
            }

            byte[] data = File.ReadAllBytes(file);
            int count = (data.Length - HeaderSize) / EntrySize;
            _entries = new Entry[count];

            for (int index = 0; index < count; index++)
            {
                int offset = HeaderSize + (index * EntrySize);
                int mass = data[offset + 1] | (data[offset + 2] << 8);
                byte flags = data[offset + 3];

                _entries[index] = new Entry
                {
                    Height = data[offset],
                    Radius = (byte)(mass & 0x7),
                    IsAnimated = (mass & 0x8) != 0,
                    MassTenthStones = mass >> 4,
                    Is3DModel = (flags & 0x02) != 0,
                    IsSwitch = (flags & 0x04) != 0,
                    IsWeightless = (flags & 0x08) != 0,
                    CanBePickedUp = (flags & 0x20) != 0,
                    Pickable = (data[offset + 7] & 0x20) != 0,
                    IsContainer = (flags & 0x80) != 0,
                    QuantityClass = (flags >> 6) & 0x3,
                    Value = data[offset + 4] | (data[offset + 5] << 8),
                    QualityClass = (data[offset + 6] >> 2) & 0x3,
                    UsedWhenThrown = (data[offset + 6] & 0x02) != 0,
                    IsSolid = (data[offset + 6] & 0x01) != 0,
                    Elasticity = ((data[offset + 6] | (data[offset + 7] << 8)) >> 5) & 0xF,
                    SlidesFurther = (data[offset + 6] & 0x10) != 0,
                    ProjectileCulling = (data[offset + 7] >> 1) & 0xF,
                    CanHaveOwner = (data[offset + 7] & 0x80) != 0,
                    Resistances = data[offset + 8],
                    Byte9 = data[offset + 9],
                    QualityType = data[offset + 10] & 0xF,
                    HasLookDescription = (data[offset + 10] & 0x10) != 0
                };
            }
        }

        /// <summary>Weightless by COMOBJ.DAT - false for an unknown object.</summary>
        public bool IsWeightless(int objectId)
        {
            Entry entry;

            return TryGet(objectId, out entry) && entry.IsWeightless;
        }

        /// <summary>CreateObj's stack rule: COMOBJ stack class 0 or 2 starts as a stack of one.
        /// An id the table does not know starts with none.</summary>
        public bool StartsWithQuantity(int objectId)
        {
            return TryGet(objectId, out Entry entry) && entry.StartsWithQuantity;
        }

        /// <summary>CreateObj's count for a new object of this kind: 1 for a stack class of 0
        /// or 2, else 0 (the loot and the barter pass it on as a quantity argument).</summary>
        public int NewQuantity(int objectId)
        {
            return StartsWithQuantity(objectId) ? 1 : 0;
        }

        // ------------------------------------------------- What things weigh

        /// <summary>Safeguard against container contents linked in a circle.</summary>
        private const int MaximumWeightDepth = 16;

        /// <summary>
        /// Weight in tenths of stones over a list of items, containers included.
        ///
        /// A stack counts multiple times - eleven loaves weigh eleven times as much as one. From 512 on,
        /// however, the quantity field is no longer a number but a special property
        /// (uw-formats.txt 4.3); then the item counts once.
        /// </summary>
        public int WeighTenthStones(IEnumerable<UWObject?> items)
        {
            return WeighAll(items, 0);
        }

        /// <summary>
        /// Weight of a single item including contents, in tenths of stones - ItemWeight (inv/INVDATA.C), BOTH GAMES'.
        /// </summary>
        public int WeighTenthStones(UWObject? item)
        {
            return item != null ? Weigh(item, 0) : 0;
        }

        private int WeighAll(IEnumerable<UWObject?> items, int depth)
        {
            if (depth > MaximumWeightDepth)
                return 0;

            int total = 0;

            foreach (UWObject? item in items)
            {
                if (item != null)
                    total += Weigh(item, depth);
            }

            return total;
        }

        private int Weigh(UWObject item, int depth)
        {
            int own = TryGet(item.ID, out Entry entry) ? entry.MassTenthStones : 0;

            // THE RAW COUNT: the original's ItemWeight (UnderworldExhumed inv/INVDATA.C) multiplies
            // the mass by the quantity field of a stack, so an is_quant object placed with a count of
            // 0 weighs nothing; a special link or no quantity bit weighs one piece.
            return (own * item.StackCount) + WeighAll(item.Contents, depth + 1);
        }

        public bool TryGet(int objectId, out Entry entry)
        {
            if (objectId < 0 || objectId >= _entries.Length)
            {
                entry = default;
                return false;
            }

            entry = _entries[objectId];
            return true;
        }
    }
}
