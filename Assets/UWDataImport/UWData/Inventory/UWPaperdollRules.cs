#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// Which pictures the paper doll shows: the body by the player record, and for each armour slot
    /// the material, condition and type of what is worn there (the textures are UWPaperdollView's).
    /// </summary>
    public static class UWPaperdollRules
    {
        /// <summary>The body picture when nothing better is known (the Inspector's default).</summary>
        public const int FallbackBodyIndex = 9;

        /// <summary>How many body pictures BODIES.BYT has: five types, each for a man and a woman.
        /// </summary>
        public const int BodyCount = 10;

        /// <summary>The body types per sex.</summary>
        private const int BodyTypes = 5;

        /// <summary>
        /// The body picture. THE BODY TYPE COMES FROM THE SAVE GAME, if one is loaded, so the paper doll
        /// shows the figure of whom you loaded.
        ///
        /// The composition is in the reference (uimanager_paperdoll.SetBody): body type zero to
        /// four, plus five for a woman. Both sit in the same byte as the character class (see
        /// UWPlayerFile).
        /// </summary>
        public static int GetBodyIndex(int bodyType, bool isFemale)
        {
            int body = bodyType < 0 ? 0 : (bodyType > BodyTypes - 1 ? BodyTypes - 1 : bodyType);

            return body + (isFemale ? BodyTypes : 0);
        }

        /// <summary>A body picture's number as it is, the fallback for one BODIES.BYT does not have: the Inspector's value,
        /// kept without loaded player data.</summary>
        public static int ValidBodyIndex(int index)
        {
            return index > BodyCount - 1 || index < 0 ? FallbackBodyIndex : index;
        }

        /// <summary>The figure's sex by its body picture: the first five are men.</summary>
        public static UWWearables.Sex GetSex(int bodyIndex)
        {
            return bodyIndex < BodyTypes ? UWWearables.Sex.Male : UWWearables.Sex.Female;
        }

        /// <summary>
        /// Maps the quality of an armour piece (0 to 63) to one of the four
        /// paper doll conditions.
        ///
        /// The original has its own sprite for each condition.
        ///
        /// QUARTERS OF THE QUALITY RANGE, quality >> 4: 0-15, 16-31, 32-47, 48-63 (the reference
        /// computes the frame as (quality / 16) * 15 plus the item's class index). The six condition-word
        /// levels are not mapped onto the four images: a breastplate at quality 20 is worn in the original,
        /// not damaged.
        /// </summary>
        public static UWWearables.ArmorConditions GetArmorCondition(int quality)
        {
            int quarter = quality >> 4;

            switch (quarter < 0 ? 0 : (quarter > 3 ? 3 : quarter))
            {
                case 0: return UWWearables.ArmorConditions.Damaged;
                case 1: return UWWearables.ArmorConditions.Worn;
                case 2: return UWWearables.ArmorConditions.Servicable;
                default: return UWWearables.ArmorConditions.Excellent;
            }
        }

        /// <summary>What one armour slot of the paper doll shows.</summary>
        public struct SlotLook
        {
            public UWWearables.ArmorMaterials Material;

            public UWWearables.ArmorConditions Condition;

            /// <summary>None when nothing is worn there.</summary>
            public UWWearables.ArmorTypes Type;

            /// <summary>How many rows lower the picture is drawn (UWWearables.GetArmorDrop).</summary>
            public int Drop;
        }

        /// <summary>
        /// The look of a slot from the actually equipped item - colour/condition/slot via
        /// UWArmorItemMap. If nothing is equipped (or it is no armour), the slot shows no armour
        /// (ArmorTypes.None).
        /// </summary>
        public static SlotLook GetSlotLook(UWObject item, UWWearables.Sex sex)
        {
            SlotLook look;

            if (item != null && UWArmorItemMap.TryGet(item.ID, out UWArmorItemMap.Entry entry))
            {
                look.Material = entry.Material;
                look.Type = entry.RenderType;

                // The condition comes from the item's quality.
                look.Condition = GetArmorCondition(item.Quality);
            }
            else
            {
                // Nothing equipped = nothing visible, the same for all 5 slots.
                look.Type = UWWearables.ArmorTypes.None;
                look.Material = UWWearables.ArmorMaterials.Leather;
                look.Condition = UWWearables.ArmorConditions.Servicable;
            }

            look.Drop = look.Type == UWWearables.ArmorTypes.None ? 0
                : UWWearables.GetArmorDrop(sex, look.Material, look.Type);

            return look;
        }
    }
}
