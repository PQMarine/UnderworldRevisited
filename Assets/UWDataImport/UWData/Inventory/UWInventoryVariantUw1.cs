#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>The first game's inventory steps: UWArmorItemMap's tables, as before the variant.</summary>
    public sealed class UWInventoryVariantUw1 : IUWInventoryVariant
    {
        public bool FitsBodySlot(UWObject item, UWArmorItemMap.BodySlot slot, UWArmorItemMap.BodySlot mainHand,
            UWObjectClassProperties classes)
        {
            // The weapon hand: no stack of melee weapons (uw1 inv/INVPANEL.C:585-586, as the second game's variant). The same
            // weapon already there swaps, as in the original.
            if (item != null && slot == mainHand && item.ID <= UWInventoryVariantUw2.LastMeleeWeaponId
                && item.StackCount > 1)
                return false;

            return UWArmorItemMap.Fits(item, slot);
        }

        public bool TryGetPreferredBodySlot(UWObject item, UWObjectClassProperties classes, out UWArmorItemMap.BodySlot slot)
        {
            return UWArmorItemMap.TryGetPreferredSlot(item, out slot);
        }

        /// <summary>Type class of the mask minus UWObjectClassProperties.ContainerMaskFirstClass.</summary>
        private const int ClassRunes = 0;

        private const int ClassAmmunition = 1;

        private const int ClassScrolls = 2;

        private const int ClassEdibles = 3;

        /// <summary>
        /// The type classes behind the mask, AS THE ORIGINAL TESTS THEM (the inventory drop routine
        /// of overlay 121 that also feeds the paperdoll, labels 1003 to 10CD). The object classes are the usual uw division of the object id: major =
        /// id >> 6, minor = (id >> 4) &amp; 3, index = id &amp; 0xF.
        ///
        ///   0x200 runes         major 3 and minor 3, or minor 2 with index above 7 (0xE8-0xFF)
        ///   0x201 ammunition    major 0, minor 1, index below 3 - sling stone, bolt and arrow;
        ///                       not the plain stone 0x13
        ///   0x202 scrolls       major 4, minor 3, index 8 and up - the scrolls 0x138-0x13F, not
        ///                       the books 0x130-0x137
        ///   0x203 edibles       major 2, minor 3 (0xB0-0xBF), and six more by id: the candle
        ///                       0x92, the plants 0xCE and 0xCF, the leeches 0x125, the rotworm
        ///                       stew 0x11B and the dead rotworm 0xD9
        ///   anything higher     fits nothing (no uw1 container carries a further class)
        /// </summary>
        public bool MatchesContainerMask(int mask, UWObject item, UWObjectClassProperties classes)
        {
            int objectId = item.ID;

            if (mask == UWObjectClassProperties.ContainerMaskAll)
                return true;

            // Below the class range the mask would be a single object id. No uw1 container
            // uses that, but the original would compare it directly.
            if (mask < UWObjectClassProperties.ContainerMaskFirstClass)
                return objectId == mask;

            int major = UWObjectIds.Major(objectId);
            int minor = UWObjectIds.Minor(objectId);
            int index = objectId & 0xF;

            switch (mask - UWObjectClassProperties.ContainerMaskFirstClass)
            {
            case ClassRunes:
                return major == 3 && (minor == 3 || (minor == 2 && index > 7));

            case ClassAmmunition:
                return major == 0 && minor == 1 && index < 3;

            case ClassScrolls:
                return major == 4 && minor == 3 && index >= 8;

            case ClassEdibles:
                return (major == 2 && minor == 3) || System.Array.IndexOf(s_bowlExtras, objectId) >= 0;
            }

            return false;
        }

        /// <summary>What else goes into a bowl besides the food class - see MatchesContainerMask.</summary>
        private static readonly int[] s_bowlExtras = { 0xCE, 0xCF, 0x92, 0x125, 0x11B, 0xD9 };

        /// <summary>This game's UWInventoryFacts.</summary>
        public static readonly UWInventoryFacts Facts = new UWInventoryFacts(
            loreLookTarget: UWLoreCheck.LoreTarget);
    }
}
