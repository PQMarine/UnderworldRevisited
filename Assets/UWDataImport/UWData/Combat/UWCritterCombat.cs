#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// The execution of a creature's blow, missile, poison, death and remains - the arithmetic
    /// of NPCExecuteAttack_seg022_15DE (83437), CalculateAttackResults_seg022_230E_6B9 (80688),
    /// AttackerAppliesFinalDamage_seg022_8A5 (81050), MissileAttackHit_seg022_14BF (83234),
    /// AwardKillEXP_seg022_1725 (83677) and DropNPCRemains_seg006_5 (40801), without any engine
    /// dependency (deviation rows 45-51 of Docs/AI/creature-ai.md, spec 8.3-8.7).
    ///
    /// The host (UWCritter) does what needs the world - the reach scan for the defender, the
    /// heights for the body part, the sounds and the effects. The chain below runs in
    /// UWAttackResolution, for the creature's blow, the
    /// player's melee and a missile on the player alike, in the original's order:
    ///
    ///   score, damage      GetAttackScore, GetAttackDamage, the strong bonuses
    ///   to-hit             GetHitScore into UWSkillCheck.GetResult (2 crit, 1 hit, 0 miss, -1)
    ///   critical           GetCriticalMultiplier on the base damage, before the dice
    ///   dice               RollDamage: D = max(2, base), (D / 6)d6 + 1d(D % 6)
    ///   charge, flank      ScaleByCharge: rolled * charge / 128 + flank
    ///   sound              with THIS value, before the armour (label 938)
    ///   armour             GetCreatureArmour or the player's slot, SubtractArmour
    ///   difficulty         HalveOnEasy for the player as defender (label A28)
    ///   aftermath          GetEffectSize, GetHitZ, GetHitEffectObjectId
    ///
    /// Every roll a self-check wants to script is a parameter; the overloads without one
    /// draw from the session's generator.
    /// </summary>
    public sealed class UWCritterCombat
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.CritterCombat).</summary>
        public UWCritterCombat(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The sound of a blocked blow, metal on metal (do_miss).</summary>
        public const int BlockedMetalSound = 7;

        /// <summary>The sound of every other blocked blow (do_miss).</summary>
        public const int BlockedSound = 8;

        /// <summary>The kind that counts as metal, for a weapon and for armour.</summary>
        public const int MetalKind = 1;

        /// <summary>The player's own creature row (the adventurer, item 0x7F): do_miss takes the
        /// weapon kind of HIS blocked blows from this row, whatever he wields.</summary>
        public const int PlayerCritterObjectId = UWObjectIds.Adventurer;

        /// <summary>
        /// THE SOUND OF A BLOCKED BLOW (do_miss, UnderworldExhumed COMBAT.C): a blow that reached its target but failed the check plays at
        /// the TARGET - effect 7 when a metal weapon meets metal armour, else 8. The weapon kind is
        /// the attacker's row (the player's always his own row, 0x7F); the armour kind, for the
        /// player as target the piece on the struck part (none or leather is not metal), for a
        /// creature as target the ATTACKER's row - a slip of the original, kept. A swing at nothing
        /// stays effect 0xA at the attacker.
        /// </summary>
        public static int GetBlockedSound(int weaponKind, bool armourMetal)
        {
            return weaponKind == MetalKind && armourMetal ? BlockedMetalSound : BlockedSound;
        }

        /// <summary>The leather pieces, which do_miss does not count as metal: vest, leggings,
        /// gloves, boots, cap.</summary>
        public static bool IsLeatherArmour(int objectId)
        {
            return objectId == 0x20 || objectId == 0x23 || objectId == 0x26 || objectId == 0x29 || objectId == 0x2C;
        }

        // ------------------------------------------------- NPCExecuteAttack (83437)

        /// <summary>Row byte 0x13 + 3i for attack i.</summary>
        private const int AttackToHitOffset = 0x13;

        /// <summary>Row byte 0x14 + 3i for attack i.</summary>
        private const int AttackDamageOffset = 0x14;

        /// <summary>Row byte 5, a fifth of it goes into the damage.</summary>
        private const int StrengthOffset = 5;

        public const int AttackStride = 3;

        /// <summary>Three attacks per row; an attack number outside 0..2 is held to that range.</summary>
        private const int AttackCount = 3;

        /// <summary>AttackScore = (signed) row[0x13 + 3i] + (signed) row[0x11] &gt;&gt; 1 (labels
        /// 1656-1679: cbw, sar 1 - a negative base rounds towards minus infinity).</summary>
        public static int GetAttackScore(UWObjectClassProperties.Critter row, int attack)
        {
            int toHit = (sbyte)row.RowByte(AttackToHitOffset + (AttackStride * UWMath.Clamp(attack, 0, AttackCount - 1)));

            return toHit + (row.AttackScoreBase >> 1);
        }

        /// <summary>AttackDamage = row[0x14 + 3i] + row[5] / 5 (labels 1629-1648), both
        /// unsigned.</summary>
        public static int GetAttackDamage(UWObjectClassProperties.Critter row, int attack)
        {
            return row.RowByte(AttackDamageOffset + (AttackStride * UWMath.Clamp(attack, 0, AttackCount - 1)))
                + (row.RowByte(StrengthOffset) / 5);
        }

        /// <summary>A strong individual (word 0x0D bit 10) adds 7 + RNG(6) to the score
        /// (label 1679).</summary>
        public int GetStrongScoreBonus(int roll6)
        {
            UWRulesCritter rules = _session.Rules.Critter;

            return rules.Strong.ToHitBase + ClampRoll(roll6, rules.Strong.ToHitRoll);
        }

        public int GetStrongScoreBonus()
        {
            return GetStrongScoreBonus(_session.Random.Next(_session.Rules.Critter.Strong.ToHitRoll));
        }

        /// <summary>... and 4 + RNG(12) to the damage (label 1679).</summary>
        public int GetStrongDamageBonus(int roll12)
        {
            UWRulesCritter rules = _session.Rules.Critter;

            return rules.Strong.DamageBase + ClampRoll(roll12, rules.Strong.DamageRoll);
        }

        public int GetStrongDamageBonus()
        {
            return GetStrongDamageBonus(_session.Random.Next(_session.Rules.Critter.Strong.DamageRoll));
        }

        // ------------------------------------------------- CalculateAttackResults (80688)

        /// <summary>
        /// The value SkillCheck_seg037_32E6_C (123242) bands: score - protection + flank -
        /// defence + RNG(31). The protection is the player's enchantment of the part hit
        /// (label 76F, zero for a creature defender), the defence the defender's row byte 0x12
        /// (label 797). Hand the result to UWSkillCheck.GetResult: above 28 a critical hit,
        /// above 15 a hit, above 2 a miss, else a critical miss.
        /// </summary>
        public int GetHitScore(int attackScore, int flank, int protection, int defence, int roll31)
        {
            return attackScore - protection + flank - defence
                + ClampRoll(roll31, _session.Rules.Combat.SkillCheck.RollRange);
        }

        /// <summary>The roll's range is the rule set's (combat.skillCheck.rollRange; UWCritterRules.
        /// SkillCheckRoll is its default).</summary>
        public UWSkillCheck.ResultEnum ResolveHit(int attackScore, int flank, int protection, int defence)
        {
            return ResolveHit(attackScore, flank, protection, defence, out _);
        }

        /// <summary>ResolveHit with the roll it drew, for the combat log: the same one draw.</summary>
        public UWSkillCheck.ResultEnum ResolveHit(int attackScore, int flank, int protection, int defence,
            out int roll)
        {
            roll = _session.Random.Next(_session.Rules.Combat.SkillCheck.RollRange);

            return _session.SkillCheck.GetResult(GetHitScore(attackScore, flank, protection, defence, roll));
        }

        /// <summary>A critical hit multiplies the base damage BEFORE the dice by
        /// ((RNG &amp; 31) + 48) &gt;&gt; 5: 1 for a low nibble below 16, else 2 (label 7AE).</summary>
        public static int GetCriticalMultiplier(int rng)
        {
            return ((rng & 31) + 48) >> 5;
        }

        public int GetCriticalMultiplier()
        {
            return GetCriticalMultiplier(_session.Random.Next(32));
        }

        /// <summary>The red flash the player sees on a critical hit against him (label 7CB,
        /// j_FlashColour_ovr114_4D6).</summary>
        public const int CriticalFlashColour = 0xB8;

        /// <summary>
        /// The inventory slot of the player's piece a critical hit against him damages (labels
        /// 7D3-81B, the original's slot numbering: 0 helmet, 1 chest, 2 gloves, 3 legs, 4
        /// boots, 7/8 the hands): (part + 1) &amp; 3; 3 becomes boots 1 in 5; 1 and 2 become the
        /// OFF hand, 7 + the handedness bit (bit 0 of PLAYER.DAT 0x64, set for right-handed).
        /// The routine behind it is ovr120_C0F with MODE 1, the armour test (the call pushes 1, 1,
        /// 4): helmet, leggings
        /// and boots take it, the shield hand only with a shield in it - see UWEquipmentWear.
        /// </summary>
        public static int GetCriticalEquipmentSlot(int part, bool rightHanded, int roll5)
        {
            int slot = (part + 1) & 3;

            if (slot == 3)
                return ClampRoll(roll5, 5) == 0 ? 4 : 3;

            if (slot == 1 || slot == 2)
                return 7 + (rightHanded ? 1 : 0);

            return 0;
        }

        // ------------------------------------------------- AttackerAppliesFinalDamage (81050)

        /// <summary>The dice: D = max(2, base) (label 8C9), (D / 6) six-sided dice plus one
        /// die of D % 6 sides (labels 8FC, 910, DiceRoll_seg041_11E: count + sum of RNG(sides)).
        /// Bounds: D / 6 + (D % 6 &gt; 0 ? 1 : 0) .. D.</summary>
        public int RollDamage(int attackDamage)
        {
            int minimum = _session.Rules.Combat.Damage.MinimumBase;
            int baseDamage = attackDamage < minimum ? minimum : attackDamage;

            return _session.Combat.RollDamage(baseDamage);
        }

        /// <summary>The lowest and highest value RollDamage can return for a base value - for
        /// the self-check and the F1 overlay.</summary>
        public void GetDamageBounds(int attackDamage, out int minimum, out int maximum)
        {
            int minimumBase = _session.Rules.Combat.Damage.MinimumBase;
            int baseDamage = attackDamage < minimumBase ? minimumBase : attackDamage;

            minimum = (baseDamage / 6) + (baseDamage % 6 != 0 ? 1 : 0);
            maximum = baseDamage;
        }

        /// <summary>rolled * charge &gt;&gt; 7 plus the flanking bonus (labels 921-930). The
        /// charge is the table VALUE (UWCritterRules.ChargeTable, 50..255), 0x80 for a
        /// missile.</summary>
        public static int ScaleByCharge(int rolled, int charge, int flank)
        {
            return ((rolled * (charge & 0xFF)) >> 7) + flank;
        }

        /// <summary>
        /// The armour of a creature defender (labels 990-A02): row byte [part % 4], a byte of
        /// 0xFF falls back to byte 0 (Critter.ArmourOfPart); a strong defender's is a * 5 / 3.
        /// The player's armour is his equipment (UWCharacter.GetArmourAt) and is never scaled.
        /// </summary>
        public int GetCreatureArmour(UWObjectClassProperties.Critter row, int part, bool strongDefender)
        {
            UWRulesCritter rules = _session.Rules.Critter;

            int armour = row.ArmourOfPart(part);

            return strongDefender
                ? armour * rules.Strong.ArmourNumerator / rules.Strong.ArmourDenominator
                : armour;
        }

        /// <summary>a &gt;= damage leaves 0, else damage - a (labels A04-A10). No minimum
        /// damage.</summary>
        public static int SubtractArmour(int damage, int armour)
        {
            return armour >= damage ? 0 : damage - armour;
        }

        /// <summary>The easy difficulty (PLAYER.DAT 0xB4 != 0) halves the damage to the player
        /// (label A28, sar 1) - after the armour, before DamageObject. The halving can be switched
        /// off in the rule set (critter.easyHalvesDamage); the shift stays.</summary>
        public int HalveOnEasy(int damage, bool easy)
        {
            return easy && _session.Rules.Critter.EasyHalvesDamage ? damage >> 1 : damage;
        }

        /// <summary>The original halves on easy - the rule's default.</summary>
        public const bool EasyHalvesDamage = true;

        /// <summary>di = min(3, damage / 4) (labels A15-A25): the screen shake level for the
        /// player and the start frame of the blood or flash animation.</summary>
        public static int GetEffectSize(int damage)
        {
            int size = damage / 4;

            return size > 3 ? 3 : size;
        }

        /// <summary>HitZ (dseg 0x246, label B5B): the height of the effect on the defender's
        /// body per part, in eighths of its COMOBJ height (SpawnClass7Object 142838 multiplies
        /// it by height &gt;&gt; 3): body 5, hands 3, legs 1, head 7, a missile part (4) 0.</summary>
        public static readonly int[] HitZ = { 5, 3, 1, 7, 0 };

        public static int GetHitZ(int part)
        {
            return part >= 0 && part < HitZ.Length ? HitZ[part] : 0;
        }

        /// <summary>The effect a damaging hit leaves on a creature (labels B49-C17): table byte
        /// 8 bits 3-4 nonzero the blood splat, class 7 offset 0 (object 0x1C0 = 448, "some_blood";
        /// the spec's "offset 1" was the animation duration argument next to it), else the
        /// impact flash, class 7 offset 0x0B (459). Both start at frame GetEffectSize.</summary>
        public static int GetHitEffectObjectId(UWObjectClassProperties.Critter row)
        {
            return row.BleedsOnHit ? UWObjectMechanics.BloodEffectObjectId : UWObjectMechanics.FlashEffectObjectId;
        }

        // ------------------------------------------------- MissileAttackHit (83234)

        /// <summary>A missile's body part is PickBodyHitPoint + 4 (label 158B): the same
        /// armour byte (part % 4), HitZ 0 and no enchantment protection.</summary>
        public static int GetMissileBodyPart(int part)
        {
            return (part & 3) + MissilePartOffset;
        }

        /// <summary>
        /// THE BLOW'S PROBE IN HEIGHT (resolve_attack, UnderworldExhumed combat/COMBAT.C): its
        /// bottom is the attacker's z plus height * (ninth / 3) / 3, its height (reach * 2 + 1) * 4.
        /// pickloc picks the defender's part against THIS, not the attacker's body. The player adds his pitch.
        /// </summary>
        public static void GetBlowProbe(int attackerFeet, int attackerHeight, int ninth, int reach,
            out int bottom, out int top)
        {
            bottom = attackerFeet + (attackerHeight * (ninth / 3) / 3);
            top = bottom + (((reach * 2) + 1) * 4);
        }

        /// <summary>A creature's blow: wsize 2 (critter_attack) and a ninth of rand() % 9 (AI.C), so
        /// the probe sits at a random third of its body.</summary>
        public const int CritterBlowReach = 2;

        public const int CritterBlowNinths = 9;

        /// <summary>What missile_thwack adds to pickloc's part.</summary>
        public const int MissilePartOffset = 4;

        /// <summary>
        /// The part whose height the blood or flash takes: do_damage (UnderworldExhumed
        /// combat/COMBAT.C) sets hitloc &amp;= 4 when the row's armour byte of the part is 0xFF -
        /// part 0, the body, for a blow; the missile's own height (4) for a missile.
        /// </summary>
        public static int GetEffectPart(UWObjectClassProperties.Critter row, int part)
        {
            return row.RowByte(part & 3) == NoArmourByte ? part & MissilePartOffset : part;
        }

        /// <summary>An armour byte of 0xFF: the part has none of its own and falls back to byte 0.</summary>
        public const int NoArmourByte = 0xFF;

        /// <summary>The damage of a creature's missile: the ammunition table's byte 0 through
        /// the dice with charge 0x80 and flank 0 - no skill roll, the physics decides the hit.
        /// Every missile's dice are rolled at its hit (UWAttackResolution.RollMissile).</summary>
        public int RollMissileDamage(int ammoDamage)
        {
            return ScaleByCharge(RollDamage(ammoDamage), _session.Rules.Critter.Missile.Charge, 0);
        }

        // ------------------------------------------------- Poison (NPCExecuteAttack 16A4-16EC)

        /// <summary>
        /// After a hit on the player (even one the armour swallowed): his poison nibble
        /// (PLAYER.DAT 0x5F bits 2-5) must be below the row's byte 0x0F and
        /// ScaleDamageAgainstObject(player, 1, 0x10) nonzero - a Poison Resistance rules it
        /// out. No roll, no armour test.
        /// </summary>
        public bool ShouldPoison(int currentNibble, int poisonByte, int damageTypeProof)
        {
            if (currentNibble >= poisonByte)
                return false;

            return _session.DamageTypes.Scale(damageTypeProof, 1, UWCritterRules.PoisonResistanceType) != 0;
        }

        /// <summary>What is written: byte 0x0F &amp; 0xF (label 16E1).</summary>
        public static int GetPoisonNibble(int poisonByte)
        {
            return poisonByte & 0xF;
        }

        // ------------------------------------------------- AwardKillEXP (83677)

        /// <summary>
        /// exp = 4 * base + 2d(base) (row word 0x28, DiceRoll(2, base) = 2 + two RNG(base)),
        /// times (24 + RNG(24)) / 16 for a strong individual; then EXPChange_seg037_48 as it
        /// is, with no halving. strongRoll below 0 means not strong.
        /// </summary>
        public int GetKillExperience(int baseExperience, int twoDice, int strongRoll)
        {
            UWRulesCritter rules = _session.Rules.Critter;

            if (baseExperience <= 0)
                return 0;

            int experience = (_session.Rules.Experience.Kill.Factor * baseExperience) + twoDice;

            if (strongRoll >= 0)
                experience = experience * (rules.Strong.ExperienceBase + ClampRoll(strongRoll, rules.Strong.ExperienceRoll))
                    / rules.Strong.ExperienceDivisor;

            return experience;
        }

        public int GetKillExperience(int baseExperience, bool strong)
        {
            if (baseExperience <= 0)
                return 0;

            return GetKillExperience(baseExperience, _session.Random.RollDice(2, baseExperience),
                strong ? _session.Random.Next(_session.Rules.Critter.Strong.ExperienceRoll) : -1);
        }

        // ------------------------------------------------- DropNPCRemains (40801)

        /// <summary>The blood object 0xD8 + (table byte 8 &gt;&gt; 5 &amp; 7) at the creature's
        /// position, when nonzero (40872). -1 for none.</summary>
        public static int GetBloodObjectId(int bloodIndex)
        {
            return bloodIndex <= 0 ? -1 : UWObjectMechanics.FirstRemainsObjectId + bloodIndex;
        }

        /// <summary>The corpse 0xC0 + (table byte 0x0A &gt;&gt; 2 &amp; 7) when nonzero AND
        /// RNG(16) &lt; 7 (41019-41024).</summary>
        public bool ShouldDropCorpse(int corpseIndex, int roll16)
        {
            UWRulesCritter rules = _session.Rules.Critter;

            return corpseIndex > 0 && ClampRoll(roll16, rules.Corpse.Roll) < rules.Corpse.Chance;
        }

        public static int GetCorpseObjectId(int corpseIndex)
        {
            return corpseIndex <= 0 ? -1 : UWObjectMechanics.FirstCorpseObjectId + corpseIndex;
        }

        /// <summary>The corpse's OWNER carries the kind: item id &amp; 0x3F into word 3 bits 0-5
        /// (41041-41050; build_corpse in PATHFIND.C, remains->ol.f.owner = OBJ_INMAJOR(obj)) -
        /// BonesLook names the creature from it ("It looks to be that of a goblin."). The quality
        /// stays CreateObj's 40.</summary>
        public static int GetCorpseOwner(int critterItemId)
        {
            return critterItemId & 0x3F;
        }

        // ------------------------------------------------- helpers

        /// <summary>A scripted roll outside 0..n-1 is taken modulo n, as the fake host does.</summary>
        private static int ClampRoll(int roll, int n)
        {
            if (n <= 0)
                return 0;

            int wrapped = roll % n;

            return wrapped < 0 ? wrapped + n : wrapped;
        }
    }
}
