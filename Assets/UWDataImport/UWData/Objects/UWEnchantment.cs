#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// The suffix an enchantment appends to an item's name - that is how
    /// "a_shiny sword" becomes the Sword of Justice.
    ///
    /// WHERE THE ENCHANTMENT IS STORED
    ///
    /// In the field after the owner, i.e. the same word that otherwise holds the quantity
    /// (for us UWObject.Quantity). Two cases:
    ///
    ///   Quantity bit set: the value is stored right there, provided the enchantment bit
    ///   is set as well.
    ///
    ///   Quantity bit not set: the value points to another object. From there the
    ///   chain is searched for a spell object (Id 288); its own field then
    ///   carries the enchantment and its quality the number of charges. This is how
    ///   wands do it, which need both at the same time.
    ///
    /// HOW A NAME IS MADE FROM IT
    ///
    /// The value splits into a major and a minor class, and how it splits depends
    /// on the third flag bit of the carrying object. From that a number in string block 6
    /// is computed - the block of spell names.
    ///
    /// Source: uw-formats.txt 4.3.1 describes the mapping only in prose and itself admits
    /// uncertainties. The calculation implemented here comes from UnderworldGodot
    /// (MIT), src/magic/MagicEnchantment.cs, which is disassembled from the original.
    ///
    /// NOT PART OF THIS CLASS: the lore check that decides in the original whether the player
    /// recognises the enchantment at all - that is UWLoreCheck, applied by the caller; this
    /// class always returns the name.
    ///
    /// NO SPECIAL CASE FOR POISONED POTIONS: the reference names one "of poison", but
    /// MagicItemDescription_ovr122_3AC has no such branch - its enchantment lookup
    /// searches the chain for a spell object only, finds none behind the poisoned potion's damage
    /// trap and reports nothing, so the original shows the plain "a red potion". The one poisoned
    /// potion in the game lies on level 2 at 14/51 (damage trap, quality 10, owner 1).
    /// </summary>
    public static class UWEnchantment
    {
        /// <summary>Object id of the spell object to which wands attach their enchantment.</summary>
        public const int SpellObjectId = UWObjectMechanics.SpellObjectId;

        /// <summary>String block of the spell names. The reference addresses it as 0xC00 and
        /// divides by 512 - which gives exactly this block.</summary>
        public const int SpellStringBlock = 6;

        /// <summary>Traps and triggers never carry an enchantment.</summary>
        private const int TrapMajorClass = UWObjectMechanics.TrapMajorClass;

        /// <summary>Major class 9 means cursed - then there is no name suffix.</summary>
        private const int CursedMajorClass = 9;

        public struct Result
        {
            /// <summary>The bare name of the enchantment, e.g. "Very Great Damage" - without
            /// the connecting word. The caller adds the " of ", because a curse is attached
            /// differently. Empty if there is no enchantment.</summary>
            public string? Name;

            /// <summary>Cursed. In the original the word stands BEFORE the item name,
            /// not as an "of" suffix after it.</summary>
            public bool IsCursed;

            /// <summary>The charges a look shows, or -1 for none: the quality of a chained spell
            /// object in the charged form (ID_FLAG11), not for a curse (do_of).</summary>
            public int Charges;

            /// <summary>
            /// An enchantment is attached at all - regardless of whether we find a
            /// name for it.
            ///
            /// Needed for the middle tier of the lore check (see UWLoreCheck): there
            /// only "magical" stands before the name, and for that it is enough to know THAT
            /// something is on it.
            /// </summary>
            public bool HasCarrier;

            public bool HasEnchantment => !string.IsNullOrEmpty(Name) || IsCursed;
        }

        /// <summary>
        /// Determines the name suffix.
        /// </summary>
        public static Result Get(UWObject item, UWStrings strings)
        {
            Result result = new Result { Charges = -1 };

            int charges = -1;

            UWObject? carrier = FindCarrier(item, ref charges);

            if (carrier == null)
                return result;

            result.HasCarrier = true;

            int value = carrier.Quantity;
            bool flag2 = ((carrier.Flags >> 2) & 1) != 0;

            int major;
            int minor;

            if (flag2)
            {
                major = (value & 0x1FF) >> 6;
                major = major == 0 ? -1 : major + 0xC;
                minor = value & 0x3F;
            }
            else
            {
                major = (value & 0x1FF) >> 4;
                minor = value & 0xF;
            }

            result.IsCursed = major == CursedMajorClass;

            if (!result.IsCursed)
                result.Name = GetName(item, major, minor, flag2, strings);

            // CHARGES ONLY FOR THE CHARGED FORM, NEVER FOR A CURSE: do_of (UnderworldExhumed obj/LOOK.C) returns before anything
            // for major 9 and counts the spell object's quality only when it carries ID_FLAG11 (Flags bit 2).
            result.Charges = !result.IsCursed && flag2 ? charges : -1;

            return result;
        }

        /// <summary>
        /// Which object carries the enchantment: the item itself or a chained
        /// spell. Returns null if there is none.
        /// </summary>
        private static UWObject? FindCarrier(UWObject item, ref int charges)
        {
            if (UWObjectIds.Major(item.ID) == TrapMajorClass)
                return null;

            if (item.HasQuantity)
            {
                // No enchantment bit, or an item of class 5 - there the field
                // means something else.
                if (!item.IsEnchanted || UWObjectIds.Major(item.ID) == UWObjectMechanics.DoorMajorClass)
                    return null;

                return item;
            }

            UWObject? spell = UWObjectMechanics.FindChainedSpellObject(item);

            if (spell == null)
                return null;

            charges = spell.Quality;

            return spell;
        }

        private static string? GetName(UWObject item, int major, int minor, bool flag2, UWStrings strings)
        {
            int stringNumber;

            if (major == 0xC)
            {
                // Weapons and armour: accuracy, damage, protection, toughness. Armour
                // is sixteen entries further on.
                stringNumber = 0x1C0;

                if (UWObjectIds.Minor(item.ID) >= 2)
                    stringNumber += 16;

                stringNumber += minor;
            }
            else if (flag2 && major <= 0)
            {
                stringNumber = 0x100 + minor;
            }
            else
            {
                stringNumber = minor + (major << 4);
            }

            // The project's usual +1 on the string index.
            if (!strings.TryGetString(SpellStringBlock, stringNumber + 1, out string? name))
                return null;

            return string.IsNullOrWhiteSpace(name) ? null : name.TrimEnd('\r', '\n');
        }
    }
}
