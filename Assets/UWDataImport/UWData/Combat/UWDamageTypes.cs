#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// Damage types and the resistances against them.
    ///
    /// Every object carries a resistance byte in comobj.dat, byte 8. The meaning of the bits comes from the
    /// reference and is confirmed by the data
    /// itself - here the creatures for which anything is set at all:
    ///
    ///   Skeleton, ghoul, dark ghoul       0x80  undead
    ///   Ghost, dread spirit               0x90  undead and poison-proof
    ///   Fire elemental (and object 123)   0x08  fireproof
    ///   Object 124                        0x7F  immune to everything, magic level 3
    ///
    /// All other 60 creatures carry zero. Exactly the undead have the undead bit, and the
    /// ghost is the only one that is poison-proof - that fits every expectation and is thus an
    /// independent confirmation of the bit layout, not merely a copy.
    ///
    /// THE UNDEAD BIT is not a resistance type in the proper sense: the original queries it with
    /// damage type 0x80 to find out WHETHER something is undead (Smite Undead, Repel
    /// Undead). A "resistance against it" here simply means "yes, undead".
    ///
    /// The lower two bits are not a yes/no marker, but a LEVEL from zero to three:
    /// against magic damage a roll is made instead of a flat rejection. In uw1 only
    /// object 124 has a value there, so the rolling practically never happens.
    ///
    /// THE PLAYER CARRIES NOTHING IN THIS TABLE (object 127, the adventurer, has the byte
    /// at zero). His resistances come exclusively from the spells and
    /// enchantments of class 3 - see UWArmourProtection and UWCharacter.DamageTypeProof.
    /// Five of them are documented by name in string block 6 and together give exactly
    /// this bit layout:
    ///
    ///   Minor class 5  Missile Protection          0x40
    ///   Minor class 6  Flameproof                  0x08
    ///   Minor class 7  Poison Resistance           0x10
    ///   Minor class 8  Magic Protection            0x01   (magic level 1)
    ///   Minor class 9  Greater Magic Protection    0x02   (magic level 2)
    ///
    /// The two magic protection spells are thus the same level mechanism as above: one
    /// catches every third spell, the greater one two out of three, both together everything.
    /// </summary>
    public sealed class UWDamageTypes
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.DamageTypes).</summary>
        public UWDamageTypes(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>No type given - no resistance is checked. Fallback value
        /// for all places where the type of damage is not yet determined.</summary>
        public const int None = 0x00;

        /// <summary>Pure magic. Sheet Lightning and the effect of the lightning bolt.</summary>
        public const int Magic = 0x03;

        /// <summary>
        /// The blow - weapons, claws, teeth. The type with which every melee attack
        /// arrives (reference: combat.AttackerAppliesFinalDamage calls with 4).
        /// </summary>
        public const int Physical = 0x04;

        /// <summary>Fire. Carries the magic bits too, so it is magical at the same time - that is how
        /// the reference has it (0x0B, not 0x08).</summary>
        public const int Fire = 0x0B;

        /// <summary>
        /// Fire WITHOUT the magic bits - lava and fire traps. The reference passes a plain
        /// eight at these places (motion_player, runetrap), only the fire spell uses 0x0B.
        ///
        /// The difference is not hair-splitting: with 0x0B a magic protection would be allowed
        /// to roll against LAVA, and in the original it does not.
        /// </summary>
        public const int PlainFire = 0x08;

        public const int Poison = 0x10;

        /// <summary>
        /// THE LIGHTNING BOLT MISSILE'S HIT TYPE: magic 0x03 plus bit 0x20.
        /// UnderworldExhumed names bit 0x20 DMG_COLD (include/object.h, after UW2's
        /// Study Monster list), but no UW1 code deals it by name; it comes only from the missile
        /// table, -ammo of the lightning bolt's OBJECTS.DAT row (missile_newhit, ammo -35, see
        /// UWPlayerAttack.GetMissileDamageType). check_res (combat/DAMAGE.C) treats it like any
        /// other bit: after the magic roll an object whose resist byte holds 0x20 takes nothing -
        /// in UW1 only the "immune to everything" rows (resist 0x7F: object 124 and the
        /// animation objects) carry it, and those already shrug off the magic part. So it hits as
        /// pure magic in practice.
        /// </summary>
        public const int LightningBolt = 0x23;

        /// <summary>
        /// Missiles - arrows, bolts, sling stones.
        ///
        /// missile_newhit (UnderworldExhumed
        /// motion/OBJPHYS.C) hands missile_thwack the type -ammo of the missile table, and the
        /// ammunition carries ammo -64, so its type is 0x40 - the bit the spell Missile Protection
        /// sets. A thrown launcher has another ammo byte and so its own odd type
        /// (UWPlayerAttack.GetMissileDamageType); that is the reference's "0xFF", read right.
        /// </summary>
        public const int Missile = 0x40;

        /// <summary>No damage, but the QUESTION of whether the target is undead.</summary>
        public const int UndeadTest = 0x80;

        /// <summary>The magic bits - their presence triggers the level roll.</summary>
        private const int MagicBits = 0x03;

        /// <summary>
        /// Offsets the damage against the target's resistances. Zero means: it bounces off.
        ///
        /// The sequence comes from the reference (ScaleDamageUW1) and is closely rebuilt:
        ///
        /// 1. If the damage type touches none of the set resistance bits, it goes through
        ///    in full. That is the normal case - the vast majority of beings carry none at all.
        /// 2. If the damage type carries magic bits, a roll is made against the magic level: a roll
        ///    from zero to two. If it is below the level, everything bounces off. Otherwise the
        ///    magic bits are dropped and it continues with the rest - so fire stays fire, even
        ///    if the magic was caught.
        /// 3. If a resistance bit is still affected after that, the blow bounces off.
        ///
        /// UW1 has NO doubling for vulnerability; that only exists in uw2 - the step of an unresisted
        /// type asks the game (IUWCombatVariant.Unresisted, UW2 plan phase 0 step 2).
        /// </summary>
        /// <param name="resistances">Byte 8 from comobj.dat, see
        /// UWCommonObjectProperties.Entry.Resistances.</param>
        public int Scale(int resistances, int baseDamage, int damageType)
        {
            if (damageType == None)
                return baseDamage;

            // Resisted not at all: the game's step (IUWCombatVariant.Unresisted; the first game passes
            // the damage as it is, the second doubles fire and cold on the opposite resistance).
            if ((resistances & damageType) == 0)
                return _session.Game.Combat.Unresisted(resistances, baseDamage, damageType);

            if ((damageType & MagicBits) != 0)
            {
                if (_session.Random.Next(0, 3) < (resistances & MagicBits))
                    return 0;

                damageType &= ~MagicBits;
            }

            return (resistances & damageType) != 0 ? 0 : baseDamage;
        }

        /// <summary>Whether the target is undead. The original asks this question the same
        /// way as a resistance - see UndeadTest.</summary>
        public static bool IsUndead(int resistances)
        {
            return (resistances & UndeadTest) != 0;
        }
    }
}
