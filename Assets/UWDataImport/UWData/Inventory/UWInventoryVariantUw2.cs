#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// The second game's inventory steps, as ItemFitsSlot has them (Underworld Exhumed uw2
    /// inv/INVPANEL.C:496): the five armour places take a hack-class object of minor class 2 or 3 (ids
    /// 0x20 to 0x3F) whose OBJECTS.DAT armour row has the place's category - 8 the head, 1 the body, 4 the
    /// gloves, 3 the legs, 5 the feet -, the rings category 9; the weapon hand refuses a stack of more than
    /// one melee weapon; the other hands and shoulders take anything. Food in the head's place is eaten
    /// (UWFoodUw2.IsEatenFromHead); the lights' lit and unlit ids are the first game's.
    /// </summary>
    public sealed class UWInventoryVariantUw2 : IUWInventoryVariant
    {
        /// <summary>inv_look's skill_check(Lore, 8) + 1 (UnderworldExhumed uw2 ui/INTERACT.C): the first
        /// game rolls against 0x0A.</summary>
        public const int Uw2LoreLookTarget = 8;

        public const int FirstArmourId = 0x20;

        public const int LastArmourId = 0x3F;

        public const int LastMeleeWeaponId = 0x0F;

        public const int BodyCategory = 1;

        public const int LegsCategory = 3;

        public const int GlovesCategory = 4;

        public const int FeetCategory = 5;

        public const int HeadCategory = 8;

        public const int RingCategory = 9;

        public bool FitsBodySlot(UWObject item, UWArmorItemMap.BodySlot slot, UWArmorItemMap.BodySlot mainHand,
            UWObjectClassProperties classes)
        {
            if (item == null)
                return false;

            int category = Category(item, classes);

            switch (slot)
            {
                case UWArmorItemMap.BodySlot.Helmet:
                    return category == HeadCategory;
                case UWArmorItemMap.BodySlot.Chest:
                    return category == BodyCategory;
                case UWArmorItemMap.BodySlot.Gloves:
                    return category == GlovesCategory;
                case UWArmorItemMap.BodySlot.Legs:
                    return category == LegsCategory;
                case UWArmorItemMap.BodySlot.Boots:
                    return category == FeetCategory;
                case UWArmorItemMap.BodySlot.RightRing:
                case UWArmorItemMap.BodySlot.LeftRing:
                    return category == RingCategory;
            }

            // The weapon hand: no stack of melee weapons (INVPANEL.C:569-572).
            if (slot == mainHand && item.ID <= LastMeleeWeaponId && item.StackCount > 1)
                return false;

            return true;
        }

        public bool TryGetPreferredBodySlot(UWObject item, UWObjectClassProperties classes, out UWArmorItemMap.BodySlot slot)
        {
            slot = UWArmorItemMap.BodySlot.RightHandSlot;

            switch (Category(item, classes))
            {
                case HeadCategory:
                    slot = UWArmorItemMap.BodySlot.Helmet;
                    break;
                case BodyCategory:
                    slot = UWArmorItemMap.BodySlot.Chest;
                    break;
                case GlovesCategory:
                    slot = UWArmorItemMap.BodySlot.Gloves;
                    break;
                case LegsCategory:
                    slot = UWArmorItemMap.BodySlot.Legs;
                    break;
                case FeetCategory:
                    slot = UWArmorItemMap.BodySlot.Boots;
                    break;
                case RingCategory:
                    slot = UWArmorItemMap.BodySlot.LeftRing;
                    break;
            }

            return true;
        }

        /// <summary>The masks' kinds above 0x200 (object.h CONT_RUNES to CONT_KEYS).</summary>
        public const int RunesMask = 0x200;

        public const int MissilesMask = 0x201;

        public const int ScrollsMask = 0x202;

        public const int FoodMask = 0x203;

        public const int KeysMask = 0x204;

        /// <summary>The drinks the food mask leaves out, and what it takes besides the food class (items.h:
        /// the bottles of ale, water and wine; two plants, a third, the lump of wax, the stick, a bone).</summary>
        private static readonly int[] s_notFood = { 0xBB, 0xBC, 0xBD };

        private static readonly int[] s_foodExtras = { 0xCE, 0xCF, 0x114, 0xD2, 0x13E, 0xC5 };

        /// <summary>
        /// ItemFitsSlot's masks (Underworld Exhumed uw2 inv/INVPANEL.C:610-645): an id below 0x200 is that
        /// item alone; the rune bag takes runestones (major 3, minor 3, or minor 2 above class 7); the key
        /// ring keys (major 4, minor 0, not class 0) and a container that is itself a key ring; the quiver
        /// sling stones, bolts and arrows (major 0, minor 1, class below 3) and wands (major 2, minor 1, class
        /// 8 and up); the scroll case scrolls of classes 4 to 7, 9 and 10 (major 4, minor 3); the food mask the
        /// food class but the three drinks, and six more by id.
        /// </summary>
        public bool MatchesContainerMask(int mask, UWObject item, UWObjectClassProperties classes)
        {
            int id = item.ID;

            // The mask read as an unsigned word: 0xFFFF is the original's -1, anything.
            if (mask == UWObjectClassProperties.ContainerMaskAll || mask < 0)
                return true;

            if (mask < RunesMask)
                return id == mask;

            int major = UWObjectIds.Major(id);
            int minor = UWObjectIds.Minor(id);
            int itemClass = id & 0xF;

            switch (mask)
            {
                case RunesMask:
                    return major == 3 && (minor == 3 || (minor == 2 && itemClass > 7));
                case KeysMask:
                    if (major == 4 && minor == 0 && itemClass != 0)
                        return true;

                    return classes.TryGetContainer(id, out UWObjectClassProperties.Container inner)
                        && inner.ObjectMask == KeysMask;
                case MissilesMask:
                    return (major == 0 && minor == 1 && itemClass < 3) || (major == 2 && minor == 1 && itemClass >= 8);
                case ScrollsMask:
                    return major == 4 && minor == 3 && ((itemClass >= 4 && itemClass < 8) || itemClass == 9 || itemClass == 10);
                case FoodMask:
                    return (major == 2 && minor == 3 && System.Array.IndexOf(s_notFood, id) < 0)
                        || System.Array.IndexOf(s_foodExtras, id) >= 0;
            }

            return false;
        }

        /// <summary>The armour row's category of an armour id, -1 for anything else (get_class_data's
        /// byte 3).</summary>
        private static int Category(UWObject item, UWObjectClassProperties classes)
        {
            if (item.ID < FirstArmourId || item.ID > LastArmourId)
                return -1;

            return classes.TryGetWearable(item.ID, out UWObjectClassProperties.Wearable wearable) ? wearable.PaperdollSlot : -1;
        }

        /// <summary>This game's UWInventoryFacts.</summary>
        public static readonly UWInventoryFacts Facts = new UWInventoryFacts(
            loreLookTarget: Uw2LoreLookTarget);
    }
}
