#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// Hit effect and condition description - the arithmetic side of combat, without
    /// any Unity dependency.
    ///
    /// WHAT COMES FROM THE DATA: the damage values of the weapons per attack kind, the vitality
    /// and armour of the creatures (both UWObjectClassProperties) and the condition words
    /// (string block 5).
    ///
    /// THE FORMULA that turns these into a hit is not in uw-formats.txt: it describes the
    /// tables, but nowhere how the original calculates. It is bundled in one place so that it
    /// can be replaced. The first version here was invented; base value, critical factor,
    /// dice roll and charge now follow the reference (combat.cs), see the members below.
    /// </summary>
    public sealed class UWCombat
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.Combat).</summary>
        public UWCombat(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The original's three attack kinds. The table in OBJECTS.DAT lists
        /// exactly these three damage values for every weapon.</summary>
        public enum AttackKind
        {
            Slash,
            Bash,
            Stab
        }

        /// <summary>Skill type of the fist in the melee table (3 sword, 4 axe,
        /// 5 mace, 6 unarmed). Safer than comparing the object id, because a
        /// weapon without a table entry falls back to the fist.</summary>
        public const int UnarmedSkillType = 6;

        /// <summary>Object id of the fist - the table lists it as a full weapon, so
        /// there is no special case for unarmed attacks.</summary>
        public const int FistObjectId = 15;

        /// <summary>At this charge value the dice roll stays unchanged - in the original the damage is
        /// multiplied by the charge and divided by 128.</summary>
        public const int NeutralCharge = 128;

        /// <summary>Maximum of the charge counter while winding up. MinCharge also lies on this
        /// scale, the threshold from which a strike is possible at all.</summary>
        public const int FullCharge = 100;

        /// <summary>Below this base value it is rounded up before rolling.</summary>
        public const int MinimumBaseDamage = 2;

        /// <summary>The unarmed base (GetRawBaseDamage): 4 + strength / 6 + skill * 2 / 5.</summary>
        public const int UnarmedBaseDamage = 4;

        public const int UnarmedStrengthDivisor = 6;

        public const int UnarmedSkillNumerator = 2;

        public const int UnarmedSkillDenominator = 5;

        /// <summary>The armed base: strength / 9 plus the weapon's value.</summary>
        public const int ArmedStrengthDivisor = 9;

        /// <summary>Damage value of a weapon for an attack kind, directly from the
        /// melee table.</summary>
        public static int GetWeaponDamage(UWObjectClassProperties.MeleeWeapon weapon, AttackKind kind)
        {
            switch (kind)
            {
                case AttackKind.Slash:
                    return weapon.SlashDamage;

                case AttackKind.Bash:
                    return weapon.BashDamage;

                default:
                    return weapon.StabDamage;
            }
        }

        /// <summary>
        /// Which weapon animation belongs to a melee weapon. The same source as for the
        /// skill: the SkillType field of the melee table.
        /// </summary>
        public static WeaponTypes GetWeaponTypeForWeapon(UWObjectClassProperties.MeleeWeapon weapon, bool leftHanded = false)
        {
            WeaponTypes type;

            switch (weapon.SkillType)
            {
                case 3: type = WeaponTypes.RightHandSword; break;
                case 4: type = WeaponTypes.RightHandAxe; break;
                case 5: type = WeaponTypes.RightHandMace; break;
                default: type = WeaponTypes.RightHandFist; break;
            }

            // A left-hander uses the second half of WEAPONS.GR, the same four weapons in the left
            // hand (the reference adds 28 animations for isLefty, combat.WeaponAnimHandednessOffset).
            return leftHanded ? type + (WeaponTypes.LeftHandSword - WeaponTypes.RightHandSword) : type;
        }

        /// <summary>
        /// Which skill belongs to a melee weapon. The weapon says so itself: according to
        /// uw-formats.txt the SkillType field of the melee table holds 3 for sword,
        /// 4 for axe, 5 for mace and 6 for unarmed.
        /// </summary>
        public static UWSkill GetSkillForWeapon(UWObjectClassProperties.MeleeWeapon weapon)
        {
            switch (weapon.SkillType)
            {
                case 3: return UWSkill.Sword;
                case 4: return UWSkill.Axe;
                case 5: return UWSkill.Mace;
                default: return UWSkill.Unarmed;
            }
        }

        /// <summary>
        /// Damage of a hit.
        ///
        /// WHAT COMES FROM THE DATA: the value from the weapon table is explicitly called
        /// "damage modifier for Slash/Bash/Stab attack" there - a BONUS, not damage. And the
        /// armour is subtracted ("armor: amount of damage subtracted from attacks"). Both
        /// are stated like this in uw-formats.txt.
        ///
        /// WHAT THE BONUS IS ADDED TO is the reference's base value (see GetBaseDamage).
        /// The original's results fit strength / 2.8 as well as (strength + attack) / 4
        /// as that base; the two could not be told apart.
        ///
        /// The WEAPON SKILL does NOT go into the damage. A mage with low
        /// unarmed skill still reaches the same damage as the numbers above give, so it cannot have a large share there;
        /// but he misses very often, which points to a hit roll. That is where
        /// the skill belongs (the hit check before this call, see UWSkillCheck).
        /// </summary>
        public int ComputeDamage(int weaponDamage, bool unarmed, int strength,
            int unarmedSkill, int charge, int targetArmour)
        {
            return ComputeDamage(weaponDamage, unarmed, strength, unarmedSkill, charge,
                targetArmour, out int unused);
        }

        /// <summary>
        /// The same, and it also hands out the damage BEFORE the armour. That is what the hit
        /// SOUND is played with: AttackerAppliesFinalDamage_seg022_8A5 plays effect 3 or 4 with
        /// the volume offset at label 938, four lines before it subtracts the armour at labels
        /// A04 to A10. So a blow the armour swallows entirely is still heard at full volume.
        ///
        /// THE MISSILES' DAMAGE: no critical and no flank. The
        /// player's melee blow, which takes both, goes through UWAttackResolution with the
        /// creatures' blows (the critical's multiplier and the flank are there). A missile's dice are rolled at its hit
        /// (UWAttackResolution.RollMissile), and the game does not call this; the self-check's pins on it stay.
        /// </summary>
        public int ComputeDamage(int weaponDamage, bool unarmed, int strength,
            int unarmedSkill, int charge, int targetArmour, out int beforeArmour)
        {
            int baseDamage = GetRawBaseDamage(weaponDamage, unarmed, strength, unarmedSkill, 0);
            int minimum = _session.Rules.Combat.Damage.MinimumBase;

            if (baseDamage < minimum)
                baseDamage = minimum;

            int rolled = RollDamage(baseDamage);

            beforeArmour = (rolled * charge) >> 7;

            // Armour is subtracted and can swallow the hit completely. In the original
            // there is no minimum damage for this.
            return beforeArmour <= targetArmour ? 0 : beforeArmour - targetArmour;
        }

        /// <summary>
        /// The base value from which the roll is made.
        ///
        /// Unarmed, the unarmed skill counts, armed it does not - there the
        /// weapon carries the main part and strength only a one-ninth bonus (the reference:
        /// combat.cs). Unarmed: 4 + strength / 6 + two fifths of the unarmed skill. That
        /// explains the user's observation that a mage with skill 0 knocks down an opponent just
        /// as well as a fighter: the weapon skill lies in the hit roll, not here.
        /// </summary>
        /// <param name="bonus">Added before the minimum: the wielded weapon's damage enchantment
        /// (UWPlayerAttack.GetWeaponEnchantment, DoPlayerWeapon).</param>
        public int GetBaseDamage(int weaponDamage, bool unarmed, int strength, int unarmedSkill, int bonus = 0)
        {
            int baseDamage = GetRawBaseDamage(weaponDamage, unarmed, strength, unarmedSkill, bonus);
            int minimum = _session.Rules.Combat.Damage.MinimumBase;

            return baseDamage < minimum ? minimum : baseDamage;
        }

        /// <summary>The base value before the minimum - see GetBaseDamage. The player's blow hands
        /// it to UWAttackResolution, whose critical multiplies it BEFORE the minimum. Its coefficients are the rule set's
        /// (combat.damage.*).</summary>
        public int GetRawBaseDamage(int weaponDamage, bool unarmed, int strength, int unarmedSkill, int bonus)
        {
            UWRulesCombat.DamageRules rules = _session.Rules.Combat.Damage;

            return (unarmed
                ? rules.UnarmedBase + (strength / rules.UnarmedStrengthDivisor)
                    + ((unarmedSkill * rules.UnarmedSkillNumerator) / rules.UnarmedSkillDenominator)
                : (strength / rules.ArmedStrengthDivisor) + weaponDamage) + bonus;
        }

        /// <summary>
        /// The dice roll over the base value: as many six-sided dice as six fits
        /// into it, plus one die for the remainder. Base value 8 thus becomes 1d6 + 1d2.
        ///
        /// That is the spread the user took for a hidden crit chance while testing
        /// - it is simply dice. Critical hits do exist, but only on a critical hit check
        /// (see ComputeDamage).
        /// </summary>
        public int RollDamage(int baseDamage)
        {
            int dice = baseDamage / 6;
            int rest = baseDamage % 6;

            int total = 0;

            for (int roll = 0; roll < dice; roll++)
                total += _session.Random.Next(1, 7);

            if (rest != 0)
                total += _session.Random.Next(1, rest + 1);

            return total;
        }

        /// <summary>
        /// Converts the charge bar to the weapon's damage factor.
        ///
        /// While winding up, the original counts a value from 0 to 100 and on striking
        /// maps it onto the range between the weapon's MinCharge and MaxCharge. Only
        /// this value multiplies the damage. MinCharge is thus two things: the threshold
        /// from which a strike happens at all, and the lower edge of the damage factor.
        /// </summary>
        public static int MapCharge(int minCharge, int maxCharge, float chargeFraction)
        {
            float fraction = chargeFraction < 0f ? 0f : (chargeFraction > 1f ? 1f : chargeFraction);

            return minCharge + (int)((maxCharge - minCharge) * fraction);
        }

        /// <summary>
        /// Index in string block 5 for the condition of an object.
        ///
        /// The block is built in groups of six, ascending from broken to intact.
        ///
        /// Which group applies is given by the QUALITY TYPE from byte 10 of COMOBJ.DAT - not the
        /// quality class from byte 6. Examples verified
        /// against the data: weapons and shields have type 1 and thus ruined, badly
        /// worn, worn, servicable, excellent. Doors have type 0 and thus broken, badly
        /// damaged, damaged, sturdy, massive - exactly the words the door shows
        /// in the original. A torch has type 10 and burns down from unused to burned
        /// out, a sack has type 15 and thus no condition at all.
        ///
        /// With the class, door 321 would end up at ruined and worn, and the torch too.
        ///
        /// HOW THE QUALITY MAPS ONTO THE SIX STEPS: the original
        /// calculates with the upper nibble (UnderworldExhumed obj/LOOK.C, the look text):
        ///
        ///     Quality 0          step 0
        ///     Quality 1 and up   step 5 for quality class 3, else 1 + (quality >> 4), so 1 to 4
        ///
        /// Nothing ordinary reaches the fifth step: it is reserved for quality class 3,
        /// which always shows the top word. In most groups slots four and five hold
        /// the same words anyway ("full" and "full"), which is why this is
        /// hardly noticeable.
        ///
        /// EXAMPLE: Henrietta's burning lantern in SAVE3 has quality
        /// 21. The original calls it "half full": 1 + (21 >> 4) = 2, and slot 2 of the lantern group is exactly "half full".
        ///
        /// NO EXCEPTION FOR LIGHT SOURCES: the reference keeps a torch or lantern of
        /// quality 1 at step 0 and a class 3 object of quality 1 at step 1; LOOK.C knows neither -
        /// step 0 only for quality 0, class 3 from quality 1.
        /// </summary>
        /// <param name="qualityClass">From byte 6 of COMOBJ.DAT. Class 3 always shows the
        /// top word.</param>
        public static int GetConditionStringIndex(int qualityType, int quality, int qualityClass = 0)
        {
            int step = 0;

            if (quality > 0)
                step = qualityClass == AlwaysBestQualityClass ? 5 : 1 + (quality >> 4);

            if (step > 5)
                step = 5;

            return (qualityType * 6) + step;
        }

        /// <summary>
        /// THE EYES after the player's hit on a creature - 0 healthy (green), 1 wounded (yellow),
        /// 2 critical (red). do_damage (UnderworldExhumed combat/COMBAT.C) takes fx = hp * 3 /
        /// avghit, the creature's hit points left over its TABLE average (critter byte 4), at most
        /// 2, and shows frame 3 - fx; an avghit of 0 gives fx 0. Comparing with max(table value, the creature's own
        /// hit points) would turn a creature tougher than its table's average yellow and red too early.
        /// </summary>
        public static int GetEyesGroup(int hitPoints, int averageHitPoints)
        {
            int fx = averageHitPoints != 0 ? (hitPoints * 3) / averageHitPoints : 0;

            if (fx > EyesHealthyFx)
                fx = EyesHealthyFx;

            if (fx < 0)
                fx = 0;

            return EyesHealthyFx - fx;
        }

        /// <summary>do_damage's cap on fx - the healthy eyes.</summary>
        public const int EyesHealthyFx = 2;

        /// <summary>This quality class always shows the top condition word. In uw1
        /// 142 of the 461 objects carry it.</summary>
        public const int AlwaysBestQualityClass = 3;

        /// <summary>Quality level 0 to 63 from a health fraction - the inverse of
        /// GetConditionStringIndex, so that a damaged door reports its condition.</summary>
        public static int GetQualityFromHealthFraction(float fraction)
        {
            float clamped = fraction < 0f ? 0f : (fraction > 1f ? 1f : fraction);

            return UWRounding.Truncate(clamped * 63f);
        }
    }
}
