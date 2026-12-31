#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S ENCHANTMENT SPELL (Underworld Exhumed uw2 combat/SPELLS2.C sp_enchant, chargeable, charge_object,
    /// obj/OBJUSE.C decode_obj_spell and useNSpellCharges, combat/DAMAGE.C debris_type): class 7 minor 14 on a clicked
    /// thing, in the world or carried.
    ///
    ///   the thing                                    what happens
    ///   carries a cast-on-use spell (a wand)         chargeable: recharged by 1 + Casting / 15, or with the chance
    ///                                                ((16 - diff + q) * 1024) / (q + 24) in 1024 it blows up into debris,
    ///                                                diff = (level + 1) / 2 - circle + 8, q = charges / diff;
    ///                                                not chargeable (food, reagents, books, two spells): destroyed
    ///   a weapon or armour enchanted with major 0xC  the next tier while the tier is within the caster's reach
    ///                                                (weapons (level - 8) / 4 + Casting / 11, armour level + Casting / 11
    ///                                                - 10), past it destroyed; the top tiers cannot go on
    ///   a plain weapon or armour without contents    the lowest tier of one of its two kinds at random
    ///   anything else                                "You cannot enchant that."
    ///
    /// The mana is paid whatever happens (obj_spells' case 14). The cast (UWObjectSpellCastUw2) shows the blast and
    /// takes away what is destroyed.
    /// </summary>
    public sealed class UWEnchantSpellRulesUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.EnchantSpellRulesUw2).</summary>
        public UWEnchantSpellRulesUw2(UWGameSession session)
        {
            _session = session;
        }

        public enum OutcomeEnum
        {
            /// <summary>"You cannot enchant that."</summary>
            CannotEnchant,

            /// <summary>"You have enchanted the ...": a new tier, a first enchantment or new charges.</summary>
            Enchanted,

            /// <summary>charge_object failed: the blast, the spell gone and the thing turned to its debris in place.</summary>
            Blown,

            /// <summary>sp_enchant_destroy: the blast, and the thing is destroyed (carried: its debris by the player).</summary>
            Destroyed
        }

        /// <summary>The spell object a thing carries in its contents (MAJOR_SPEC minor 2 index 0).</summary>
        public const int SpellObjectId = 0x120;

        /// <summary>The major of the weapon and armour enchantments that have tiers.</summary>
        public const int TierMajor = 0xC;

        public const int CannotEnchantString = 0x12C + 1;

        /// <summary>"You have enchanted the " - then the thing's name and string 0x60.</summary>
        public const int EnchantedString = 0x12D + 1;

        /// <summary>"Your attempt to enchant the " - then the name and " destroys it in a blaze of fire!".</summary>
        public const int AttemptString = 0x13E + 1;

        public const int BlazeString = 0x13F + 1;

        /// <summary>damage_square's first kind: 10d6 of magic and fire on the thing's square.</summary>
        public const int BlastDice = 10;

        public const int BlastSides = 6;

        public const int BlastDamageType = UWDamageTypes.Fire | UWDamageTypes.Magic;

        /// <summary>The explosion sp_enchant_faildestroymess builds (ITEM_EXPLOSION_1C2).</summary>
        public const int ExplosionId = UWExplosionRules.ExplosionObjectId;

        private const int MajorHack = 0;

        private const int ClassWeapon = 0x00;

        private const int ClassFood = 0x0B;

        private const int ClassReagent = 0x0E;

        private const int ClassBook = 0x13;

        private const int ClassFurniture = 0x15;

        private const int DaggerId = 0x003;

        private const int BrokenDaggerId = 0x0C7;

        private const int DebrisId = 0x0D6;

        private const int WoodChipsId = 0x0DC;

        /// <summary>Weapons[].skill + 0xC5 is the broken weapon of that skill (SKILL_SWORD 3 gives 0xC8).</summary>
        private const int BrokenWeaponBase = 0xC5;

        /// <summary>Bit 11 of the id word (ID_FLAG11), bit 2 of UWObject.Flags: a spell cast on use, its charges shown.</summary>
        private const int CastOnUseFlag = 0x4;

        /// <summary>The link's special bit (LINK_SPECIAL).</summary>
        private const int SpecialLink = 0x200;

        // decode_obj_spell and the spell object in a thing's contents are both games': UWObjectMechanics.TryDecodeSpell and
        // FindChainedSpellObject.

        /// <summary>chargeable: not food, reagents or books, and not the spells major 7 effect 14 and major 13 effects 12 to 15.</summary>
        public static bool Chargeable(int objectId, int major, int effect)
        {
            if (major == 7 && effect == 0xE)
                return false;

            if (major == 0xD && effect >= 0xC && effect <= 0xF)
                return false;

            int objectClass = (objectId & 0x1F0) >> 4;

            return objectClass != ClassFood && objectClass != ClassReagent && objectClass != ClassBook;
        }

        /// <summary>debris_type(item, 0): a weapon its skill's broken weapon (a dagger the broken dagger), furniture wood
        /// chips, anything else a pile of debris.</summary>
        public static int DebrisOf(int objectId, UWObjectClassProperties? properties)
        {
            int objectClass = (objectId & 0x1F0) >> 4;

            if (objectClass == ClassWeapon)
            {
                if (objectId == DaggerId)
                    return BrokenDaggerId;

                if (properties != null && properties.TryGetMeleeWeapon(objectId, out UWObjectClassProperties.MeleeWeapon weapon))
                    return weapon.SkillType + BrokenWeaponBase;

                return DebrisId;
            }

            return objectClass == ClassFurniture ? WoodChipsId : DebrisId;
        }

        /// <summary>
        /// sp_enchant on obj, for a caster of level and
        /// casting. Changes the thing as the original: a tier or a first enchantment into its quantity field, new charges
        /// into its spell object; for Blown the spell object is taken out (spellGone) and the thing's id is its debris.
        /// Destroyed leaves the thing as it is for the engine side to destroy.
        /// </summary>
        public OutcomeEnum Enchant(UWObject obj, int level, int casting,
            UWObjectClassProperties? properties, out UWObject? spellGone)
        {
            spellGone = null;

            bool already = _session.ObjectMechanics.TryDecodeSpell(obj, false, out UWObject? spell, out int major, out int effect, out bool castOnUse);

            if (already)
            {
                if (castOnUse && Chargeable(obj.ID, major, effect))
                    return Charge(obj, effect, level, casting, properties, out spellGone);

                if (castOnUse)
                    return OutcomeEnum.Destroyed;

                if (major == TierMajor)
                    return NextTier(obj, effect, level, casting);

                return OutcomeEnum.CannotEnchant;
            }

            if (UWObjectIds.Major(obj.ID) != MajorHack || !(obj.HasQuantity || obj.Contents.Count == 0))
                return OutcomeEnum.CannotEnchant;

            // A plain weapon or armour: the lowest tier of one of its two kinds (0 or 4 for a weapon, 0 or 8 for armour).
            int minor = UWObjectIds.Minor(obj.ID);
            int kind = minor <= 1 ? (_session.Random.Next(0x8000) % 2) << 2 : (_session.Random.Next(0x8000) % 2) << 3;

            obj.HasQuantity = true;
            obj.IsEnchanted = true;
            obj.Flags = (ushort)(obj.Flags & ~CastOnUseFlag);
            obj.Quantity = (ushort)(SpecialLink | (TierMajor << 4) | kind);

            return OutcomeEnum.Enchanted;
        }

        /// <summary>A weapon's or armour's next tier: weapons the effects 0..2 and 4..6, armour 0..6 and 8..14, each tier
        /// allowed while it is within the caster's reach; past it the thing is destroyed. Anything else cannot.</summary>
        private static OutcomeEnum NextTier(UWObject obj, int effect, int level, int casting)
        {
            if (UWObjectIds.Major(obj.ID) != MajorHack)
                return OutcomeEnum.CannotEnchant;

            int minor = UWObjectIds.Minor(obj.ID);
            int tier;
            int reach;

            if (minor <= 1 && effect < 8 && (effect & ~4) < 3)
            {
                tier = effect & ~4;
                reach = ((level - 8) / 4) + (casting / 11);
            }
            else if (minor >= 2 && (effect & ~8) < 7)
            {
                tier = effect & ~8;
                reach = level + (casting / 11) - 10;
            }
            else
                return OutcomeEnum.CannotEnchant;

            if (tier > reach)
                return OutcomeEnum.Destroyed;

            obj.Quantity = (ushort)((obj.Quantity & 0x1F0) | ((effect + 1) & 0xF) | SpecialLink);

            return OutcomeEnum.Enchanted;
        }

        /// <summary>charge_object: the spell's circle (effect / 8 + 1, 4 from 0x40), diff = (level + 1) / 2 - circle + 8,
        /// q = charges / diff; with the chance it blows up, else 1 + Casting / 15 more charges (useNSpellCharges with a
        /// negative count, at most 63).</summary>
        private OutcomeEnum Charge(UWObject obj, int effect, int level, int casting,
            UWObjectClassProperties? properties, out UWObject? spellGone)
        {
            spellGone = null;

            UWObject? spell = UWObjectMechanics.FindChainedSpellObject(obj);

            if (spell == null)
                return OutcomeEnum.Enchanted;

            int circle = effect < 0x40 ? (effect / 8) + 1 : 4;
            int diff = ((level + 1) / 2) - circle + 8;

            if (diff < 1)
                diff = 1;

            int q = spell.Quality / diff;
            int chance = ((0x10 - diff + q) << 10) / (q + 0x18);

            if ((_session.Random.Next(0x8000) & 0x3FF) < chance)
            {
                spellGone = spell;
                obj.ID = (ushort)DebrisOf(obj.ID, properties);

                return OutcomeEnum.Blown;
            }

            int charges = spell.Quality + 1 + (casting / 15);

            spell.Quality = (ushort)System.Math.Min(charges, 0x3F);

            return OutcomeEnum.Enchanted;
        }
    }
}
