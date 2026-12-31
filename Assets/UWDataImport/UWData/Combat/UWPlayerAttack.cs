#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// The numbers of the player's own blows and shots: the hit check and the damage of a
    /// melee strike, the damage of a missile. Engine-free; the strike (UWPlayerStrikeRules) finds the target,
    /// the port has the sounds, the effects and the eyes.
    /// </summary>
    public sealed class UWPlayerAttack
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.PlayerAttack).</summary>
        public UWPlayerAttack(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>Target value of the Missile check when shooting - the reference checks against ten.
        /// </summary>
        internal const int MissileSkillTarget = 0xA;

        /// <summary>The outcome of a melee strike against one target.</summary>
        public struct MeleeResult
        {
            /// <summary>No melee entry for the weapon, and none for the fist either - the strike
            /// fizzles.</summary>
            public bool NoWeapon;

            /// <summary>What the hit check was rolled with, for the log.</summary>
            public int Accuracy;

            public UWSkillCheck.ResultEnum Check;

            public bool Hit;

            /// <summary>The damage after armour; zero leaves no visible trace.</summary>
            public int Damage;

            /// <summary>The damage BEFORE armour - what the hit sound is played with, see
            /// UWCombat.ComputeDamage.</summary>
            public int DamageBeforeArmour;

            /// <summary>The flanking bonus the blow carried (0 to 4).</summary>
            public int Flank;

            /// <summary>The whole of it as UWAttackResolution answered: the blocked sound of a miss, the hit volume,
            /// the blow that lands.</summary>
            public UWAttackOutcome Outcome;
        }

        /// <summary>
        /// What the EASY difficulty gives the player on his attack score
        /// (CalculateAttackScorePlayer_seg022_FF6: seven points when PLAYER.DAT byte 0xB4 is
        /// not zero). A character created on Standard has 0 there, one on
        /// Easy has 1. Seven is a lot on a score that usually
        /// runs around twenty to thirty.
        ///
        /// The other half of the difficulty is that on easy the player takes half
        /// damage (UWCritterCombat.HalveOnEasy).
        /// </summary>
        public const int EasyDifficultyAttackBonus = 7;

        /// <summary>The player's attack score: weapon skill + Attack / 2 + Dexterity / 7.</summary>
        public const int AttackScoreDivisor = 2;

        public const int DexterityScoreDivisor = 7;

        /// <summary>frp_check's Poison Weapon: damage * (Casting + 30) / 40.</summary>
        private const int PoisonShareDivisor = 40;

        /// <summary>The major class of the weapon enchantments, Accuracy and Damage (DoPlayerWeapon).</summary>
        public const int WeaponEnchantmentMajorClass = 0xC;

        /// <summary>The minor's bit that makes it a damage enchantment; without it it is accuracy.</summary>
        internal const int DamageEnchantmentBit = 8;

        /// <summary>
        /// THE WIELDED WEAPON'S ENCHANTMENT (DoPlayerWeapon, UnderworldExhumed COMBAT.C): an enchantment of major class 0xC in
        /// the spell field's plain form (decode_obj_spell without the format flag) adds (minor &amp; 7) + 1 - to
        /// the damage when bit 3 of the minor is set, else to the attack score. An enchanted weapon so strikes
        /// differently from a plain one.
        /// </summary>
        public void GetWeaponEnchantment(UWObject? weapon, out int accuracy, out int damage)
        {
            accuracy = 0;
            damage = 0;

            if (weapon == null || !_session.ObjectMechanics.TryGetEnchantmentClass(weapon, out int major, out int minor))
                return;

            // What the class adds is the game's (IUWCombatVariant; UW2 plan phase 0 step 2).
            _session.Game.Combat.WeaponEnchantment(major, minor, out accuracy, out damage);
        }

        /// <summary>The wielded weapon's special power (DoPlayerWeapon's specweap; the game's IUWCombatVariant), 0 for none.</summary>
        public int GetSpecialWeapon(UWObject? weapon)
        {
            if (weapon == null || !_session.ObjectMechanics.TryGetEnchantmentClass(weapon, out int major, out int minor))
                return 0;

            return _session.Game.Combat.SpecialWeapon(major, minor);
        }

        /// <summary>
        /// A melee strike: the hit check and the damage.
        ///
        /// Strength goes into the base value - according to the docs the weapon's table value is
        /// only a bonus on top (see UWCombat). Weapon skill belongs in the hit check, not in
        /// the damage.
        ///
        /// Our charge bar runs from 0 to 1; the original maps it onto the span
        /// between the weapon's MinCharge and MaxCharge and multiplies the damage by it.
        ///
        /// HIT CHECK. Accuracy is made up of weapon skill, half the
        /// attack value and one seventh of dexterity; the target value is the
        /// creature's defence value. So a mage misses very often, while a fighter almost
        /// always hits - skill and attack only go in here, not into the damage.
        /// </summary>
        /// <param name="weaponId">The wielded weapon, or UWCombat.FistObjectId.</param>
        /// <param name="enchantAccuracy">The weapon's accuracy enchantment (GetWeaponEnchantment).</param>
        /// <param name="enchantDamage">The weapon's damage enchantment, on the base damage.</param>
        /// <param name="defender">The struck creature, or UWAttackResolution.ObjectDefender for a
        /// thing (null is taken as a thing).</param>
        /// <param name="part">The creature's part the blow's probe picked (pickloc), or
        /// UWAttackResolution.NoPart.</param>
        /// <param name="targetObjectId">The struck thing's object id - a door may wear the weapon.</param>
        /// <param name="targetWearsWeapon">The struck creature does not spare a weapon on a bad miss.</param>
        /// <param name="wearWeapon">Rolls the dice (count, range) and wears the weapon in the hand;
        /// called between the check and the dice (UWAttackResolution.PlayerBlow), none without it.</param>
        /// <param name="weaponKind">IUWCombatVariant.PlayerWeaponKind; below 0 the player's row's kind.</param>
        /// <param name="poisonShare">Poison Weapon's share of the base in fortieths (frp_check), 0 without it.</param>
        public MeleeResult ResolveMelee(int weaponId, UWCombat.AttackKind kind,
            float chargeFraction, int strength, int attack, int dexterity, int unarmedSkill,
            System.Func<UWSkill, int>? getSkill, IUWAttackDefender defender, int part,
            bool easyDifficulty = false, int flank = 0, int enchantAccuracy = 0, int enchantDamage = 0,
            int targetObjectId = -1, bool targetWearsWeapon = false, System.Action<int, int>? wearWeapon = null,
            int weaponKind = -1, int poisonShare = 0)
        {
            MeleeResult result = new MeleeResult();

            if (_session.Data == null)
            {
                result.NoWeapon = true;
                return result;
            }

            if (!_session.Data.ObjectClassProperties.TryGetMeleeWeapon(weaponId, out UWObjectClassProperties.MeleeWeapon melee))
            {
                // No melee entry - then strike with the fist instead of letting the strike
                // fizzle out without effect.
                if (!_session.Data.ObjectClassProperties.TryGetMeleeWeapon(UWCombat.FistObjectId, out melee))
                {
                    result.NoWeapon = true;
                    return result;
                }
            }

            bool unarmed = melee.SkillType == UWCombat.UnarmedSkillType;

            int charge = UWCombat.MapCharge(melee.MinCharge, melee.MaxCharge, chargeFraction);

            int weaponSkill = getSkill != null ? getSkill(UWCombat.GetSkillForWeapon(melee)) : 0;

            // The coefficients are the rule set's (combat.player.*).
            UWRulesCombat.PlayerRules rules = _session.Rules.Combat.Player;

            result.Accuracy = weaponSkill + (attack / rules.AttackDivisor) + (dexterity / rules.DexterityDivisor);

            if (easyDifficulty)
                result.Accuracy += rules.EasyAttackBonus;

            result.Accuracy += enchantAccuracy;

            // THE FLANKING BONUS (UWCritterRules.GetFlankingBonus, 0 from the front, 4 from
            // behind) goes into the check, not into the score itself (as UWCritterCombat.GetHitScore
            // adds it for a creature), and again into the damage.
            result.Flank = flank;

            // A BLOW AT A THING ALWAYS LANDS: frp_check (UnderworldExhumed COMBAT.C) answers "hit"
            // for anything that is no creature before any roll - no miss, no critical; the angle
            // bonus still goes into the damage (do_damage). A Level 1 character with Attack and Unarmed 0
            // hits a door with every blow in the original (UWAttackResolution.Check).
            //
            // THE CHECK AND THE DAMAGE are the creatures': do_attack is one routine for every attacker
            // (UWAttackResolution). The weapon's damage, the strength and the enchantment make the base
            // before the minimum (UWCombat.GetRawBaseDamage); the blocked sound takes the kinds of his
            // own row, 0x7F (do_miss).
            UWObjectClassProperties.Critter ownRow;

            _session.Data.ObjectClassProperties.TryGetCritter(UWCritterCombat.PlayerCritterObjectId, out ownRow);

            int baseDamage = _session.Combat.GetRawBaseDamage(UWCombat.GetWeaponDamage(melee, kind), unarmed, strength, unarmedSkill, enchantDamage);

            baseDamage += (baseDamage * poisonShare) / PoisonShareDivisor;

            UWAttackerStats attacker = new UWAttackerStats(UWCritterBrain.PlayerIndex, result.Accuracy, baseDamage,
                charge, flank, weaponKind >= 0 ? weaponKind : ownRow.WeaponKind, ownRow.ArmourKind == UWCritterCombat.MetalKind);

            // THE WEAPON WEARS IN frp_check, between the check and the dice (UWAttackResolution.PlayerBlow),
            // as the original does it.
            UWAttackOutcome outcome = _session.AttackResolution.PlayerBlow(attacker,
                defender, part, targetObjectId, targetWearsWeapon, wearWeapon);

            result.Outcome = outcome;
            result.Check = outcome.Result;
            result.Hit = outcome.Hit;
            result.Damage = outcome.Damage;
            result.DamageBeforeArmour = outcome.Rolled;

            return result;
        }

        /// <summary>PickBlowTarget: no object in the probe at all - the terrain decides
        /// (resolve_attack's TerrainCheck and find_wall_coll, FindWallCollision).</summary>
        public const int BlowFoundNothing = -2;

        /// <summary>The terrain's wall bits (hits0 | hits1 &amp; 0x300): a wall or a floor above the probe.</summary>
        public const int WallBits = 0x300;

        /// <summary>find_wall_coll's step: 0x10 sixteenths, one eighth of a tile along the heading.</summary>
        public const int WallWalkStep = 0x10;

        /// <summary>find_wall_coll's box: radius 1 eighth.</summary>
        public const int WallWalkRadius = 1;

        /// <summary>The spark stands this many z units above the probe's bottom (SET_Z(obj, curP-&gt;z + 8)).</summary>
        public const int WallSparkRaise = 8;

        /// <summary>
        /// WHERE A BLOW THAT FOUND NO OBJECT MEETS THE WALL, as resolve_attack and find_wall_coll (UnderworldExhumed uw1
        /// combat/COMBAT.C:186-272) decide it. First TerrainCheck(0) on the blow's own probe - its
        /// centre wsize + 3 eighths ahead (pre-moved by the caller), radius wsize + 1, its bottom and height: without
        /// the wall bits there is no wall and no spark, even with a wall a step further on. Then the walk from the
        /// attacker's own eighth at the probe's bottom and height with a box of radius 1: TerrainCheck, and if the wall
        /// bits are set the spark goes there, z + 8; else move_along one eighth (0x10 in sixteenths of an eighth) along
        /// the 256-step heading, wsize + 4 tests in all. A walk that never enters the wall makes no spark although the
        /// probe touched one (a wall met only at the probe's side). Uses the core's calc; the caller's step must be done.
        /// </summary>
        public static bool FindWallCollision(UWMotionCore core, int probeX8, int probeY8, int z, int weaponSize,
            int height, int attackerX8, int attackerY8, int heading, out int sparkX8, out int sparkY8, out int sparkZ)
        {
            sparkX8 = 0;
            sparkY8 = 0;
            sparkZ = 0;

            // resolve_attack: TerrainCheck(0) on the probe that met no object.
            core.SetCalc(probeX8, probeY8, z, weaponSize + 1, height, 1);
            core.ProcessMotionTileHeights(0);

            if (((core.Flags | core.AllFlags) & WallBits) == 0)
                return false;

            // find_wall_coll: from the attacker's eighth, dist + 1 tests with dist = wsize + 3.
            int fx = attackerX8 << 4;
            int fy = attackerY8 << 4;
            int x = attackerX8;
            int y = attackerY8;

            for (int left = weaponSize + 3 + 1; left > 0; left--)
            {
                core.SetCalc(x, y, z, WallWalkRadius, height, 0);
                core.ProcessMotionTileHeights(0);

                if (((core.Flags | core.AllFlags) & WallBits) != 0)
                {
                    sparkX8 = x;
                    sparkY8 = y;
                    sparkZ = z + WallSparkRaise;

                    return true;
                }

                UWAreaSpellRules.MoveAlong(ref fx, ref fy, heading, WallWalkStep);
                x = fx >> 4;
                y = fy >> 4;
            }

            return false;
        }

        /// <summary>PickBlowTarget: objects in the probe, none struck (all below or above the blow,
        /// or skipped) - resolve_attack returns without the wall test.</summary>
        public const int BlowStruckNothing = -1;

        /// <summary>
        /// WHAT A BLOW STRIKES, as resolve_attack and set_hitobj (UnderworldExhumed combat/COMBAT.C)
        /// decide it - from the objects' boxes in the level data, not from the drawn bodies. The core
        /// holds the blow's probe (SetCalc: the centre in eighths, z, radius weapon + 1, height,
        /// index 1; Mover the player, a creature, so the probe and every creature's box shrink by
        /// one and switches are skipped). ObjectCheck(0, 1) is ScanForCollisions(false, true), the
        /// touchable objects; process_objlist is SortCollisions. Of those in the blow's height the
        /// one whose position lies nearest the attacker's is struck - traps and the attacker never,
        /// an ally only as the last record when nothing came before. Returns the record index or
        /// BlowFoundNothing / BlowStruckNothing. So from
        /// one spot the door's frame is struck - a door's box is radius 3 around its position and
        /// reaches far into the next tile - and closer by the goblin round the corner.
        /// </summary>
        public static int PickBlowTarget(UWMotionCore core, int attackerX8, int attackerY8,
            System.Func<UWMotionBody, bool>? isAlly)
        {
            core.ScanForCollisions(false, true);

            if (core.Count == 0)
                return BlowFoundNothing;

            core.SortCollisions();

            int last = core.First + core.Overlap;
            int found = BlowStruckNothing;
            long best = 100000L;
            int tileX = core.CalcX >> 3;
            int tileY = core.CalcY >> 3;

            for (int at = core.First; at < last; at++)
            {
                UWMotionCore.Record record = core.Records[at];
                UWMotionBody body = record.Body;

                if ((body.ItemId >> 6) == UWObjectMechanics.TrapMajorClass || body.Index == core.CalcIndex)
                    continue;

                if (body.IsMobile && isAlly != null && isAlly(body) && (last - 1 != at || best != 100000L))
                    continue;

                int dx = attackerX8 - ((((tileX + record.Dx) & 0x3F) << 3) + body.XPos);
                int dy = attackerY8 - ((((tileY + record.Dy) & 0x3F) << 3) + body.YPos);
                long distance = ((long)dx * dx) + ((long)dy * dy);

                if (distance < best)
                {
                    best = distance;
                    found = at;
                }
            }

            return found;
        }

        /// <summary>
        /// The damage of a missile - shot or thrown.
        ///
        /// It runs through the same chain as any other hit, with one addition
        /// that only exists here: the MISSILE skill stretches or squeezes it before
        /// the roll (reference: combat.MissileImpact). It enters as (skill times eight
        /// plus 192) divided by 256 - so at skill 0 three quarters remain, at 8 it becomes
        /// one and a half times. A check against ten subtracts another half from that or
        /// adds three quarters.
        ///
        /// THE BASE ONLY: the dice are rolled at the hit (UWAttackResolution.Missile, missile_thwack ->
        /// do_damage), with charge 0x80 there, as the original does. The skill
        /// check stays at the launch - the original makes it in missile_newhit at the hit
        /// (UnderworldExhumed motion/OBJPHYS.C:114), but ours keeps the base as the
        /// launch computes it. Without data NoMissileDamage (0 at the hit).
        /// </summary>
        public int GetMissileBaseDamage(int ammunitionId, int missileSkill)
        {
            if (_session.Data == null)
                return UWAttackResolution.NoMissileDamage;

            int baseDamage = _session.Data.ObjectProperties.GetRangedDamage(ammunitionId);

            int factor = (missileSkill << 3) + 0xC0;

            switch (_session.SkillCheck.Check(missileSkill, _session.Rules.Combat.Player.MissileTarget))
            {
                case UWSkillCheck.ResultEnum.CriticalFailure:
                    factor -= 0x80;
                    break;

                case UWSkillCheck.ResultEnum.CriticalSuccess:
                    factor += 0xC0;
                    break;
            }

            if (factor < 0)
                factor = 0;

            return (baseDamage * factor) >> 8;
        }

        /// <summary>The ammunition byte of the missile table (OBJECTS.DAT 0x82 + 3n + 2, signed)
        /// that marks a piece of ammunition: -64.</summary>
        public const int AmmunitionMarker = -64;

        /// <summary>The missile table's signed ammunition byte of a class 1 object (0x10-0x1F).</summary>
        public int GetMissileAmmoByte(int objectId)
        {
            if (_session.Data == null)
                return AmmunitionMarker;

            return (sbyte)_session.Data.ObjectProperties.GetRangedType(objectId);
        }

        /// <summary>The damage type a class 1 object hits with: -ammo as a byte (missile_newhit,
        /// UnderworldExhumed motion/OBJPHYS.C) - 0x40 for ammunition, the launcher's own odd
        /// value for a thrown bow, sling or crossbow.</summary>
        public int GetMissileDamageType(int objectId)
        {
            return (-GetMissileAmmoByte(objectId)) & 0xFF;
        }

        /// <summary>
        /// THE BASE OF A MISSILE'S HIT BY ITS RECORD ALONE, as missile_newhit takes it
        /// (UnderworldExhumed motion/OBJPHYS.C:102-132): the Missile[] damage of the item, scaled by
        /// the Missile skill and its check when the owner byte (last_hit) is the player's 1 and the
        /// table marks the item as ammunition (GetThrownMissileBaseDamage), else the table damage. The
        /// original keeps nothing else of the launch, so a flight read from the level data (a save,
        /// a level re-entered) takes its base here, at the hit. Only the missile objects
        /// hurt (UWMissileHitRules.HurtsWhatItHits, UseObj's class 0 minor 1); anything else has
        /// UWAttackResolution.NoMissileDamage.
        /// </summary>
        public int GetMissileHitBaseDamage(int itemId, int owner, int missileSkill)
        {
            if (_session.Data == null || !UWMissileHitRules.HurtsWhatItHits(itemId))
                return UWAttackResolution.NoMissileDamage;

            if (owner == UWMissileHitRules.PlayerOwner)
                return GetThrownMissileBaseDamage(itemId, missileSkill);

            return _session.Data.ObjectProperties.GetRangedDamage(itemId);
        }

        /// <summary>
        /// The damage of a class 1 object the PLAYER THROWS by hand. missile_newhit
        /// (UnderworldExhumed motion/OBJPHYS.C) scales by the Missile skill only when the table
        /// marks the object as ammunition (ammo byte -64); a thrown bow, sling or crossbow does
        /// its table damage unscaled. The base
        /// only: the dice are rolled at the hit, see GetMissileBaseDamage.
        /// </summary>
        public int GetThrownMissileBaseDamage(int objectId, int missileSkill)
        {
            if (_session.Data == null)
                return UWAttackResolution.NoMissileDamage;

            if (GetMissileAmmoByte(objectId) == AmmunitionMarker)
                return GetMissileBaseDamage(objectId, missileSkill);

            return _session.Data.ObjectProperties.GetRangedDamage(objectId);
        }
    }
}
