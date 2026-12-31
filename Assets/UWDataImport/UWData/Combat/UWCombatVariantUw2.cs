#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S COMBAT STEPS (UW2 plan phase 4), from Underworld Exhumed's uw2 combat/COMBAT.C and DAMAGE.C.
    /// The special weapons' powers fire after a hit (SpecialWeapon, PowerFires; the deeds in UWWeaponPowersUw2).
    /// </summary>
    public sealed class UWCombatVariantUw2 : IUWCombatVariant
    {
        private const int WeaponEnchantmentClass = 0xC;

        private const int LowEnchantments = 4;

        private const int PlainEnchantments = 8;

        /// <summary>specweap 8's damage: spec_damage[8] reads the byte after the eight zeros, COMBAT.C:59.</summary>
        private const int LastSpecialEffect = 15;

        private const int LastSpecialDamage = 5;

        /// <summary>check_res' fire and cold bits, in the resist byte and in a damage type.</summary>
        private const int Fire = 8;

        private const int Cold = 0x20;

        private const int MostDamage = 0xFF;

        private const int LastDoubled = 0x7F;

        /// <summary>debris_type's pile of debris, ITEM_PILE_OF_DEBRIS_D6.</summary>
        private const int DebrisPile = 0xD6;

        private const int WoodChips = 0xDC;

        private const int BrokenDagger = 0xC7;

        /// <summary>A broken weapon is its skill's: Weapons[].skill + 0xC5, a sword 0xC8.</summary>
        private const int FirstBrokenWeapon = 0xC5;

        private const int Dagger = 3;

        private const int FurnitureClass = 0x15;

        /// <summary>Pure fire leaves no broken weapon (DAMAGE.C:114).</summary>
        private const int PureFire = 8;

        /// <summary>player_weapon: bare hands, a weapon that is not sharp, a sharp one.</summary>
        public const int FistWeapon = 0;

        public const int BluntWeapon = 1;

        public const int SharpWeapon = 2;

        /// <summary>Items 0x10 and up are no weapons to swing; the cudgel and the two after it are blunt.</summary>
        private const int WeaponClassEnd = 0x10;

        private const int FirstBluntWeapon = 7;

        private const int BluntWeaponEnd = 10;

        private const int SharpHitSound = 0x1B;

        /// <summary>An effect below 4 adds 2e + 1 to the damage, from 4 to 7 2e - 7 to the attack score; 8 and up
        /// are the special weapons, their tables with the player's blows (COMBAT.C:641).</summary>
        public void WeaponEnchantment(int major, int minor, out int accuracy, out int damage)
        {
            accuracy = 0;
            damage = 0;

            if (major != WeaponEnchantmentClass)
                return;

            if (minor >= PlainEnchantments)
            {
                if (minor == LastSpecialEffect)
                    damage = LastSpecialDamage;

                return;
            }

            if (minor < LowEnchantments)
                damage = (minor * 2) + 1;
            else
                accuracy = (minor * 2) - 7;
        }

        /// <summary>DoPlayerWeapon's specweap: effect - 7 for a weapon enchantment of effect 8 and up, 0 otherwise.</summary>
        public int SpecialWeapon(int major, int minor)
        {
            return major == WeaponEnchantmentClass && minor >= PlainEnchantments ? minor - (PlainEnchantments - 1) : 0;
        }

        // ------------------------------------------------- The special weapons' powers (player_attack, COMBAT.C:790)

        /// <summary>Heals the player by the damage done (get_hp_back).</summary>
        public const int HealPower = 1;

        /// <summary>sp_ward_undead on the target.</summary>
        public const int WardUndeadPower = 2;

        /// <summary>A fireball on the target's square: the explosion, its flames and damage_square kind 1.</summary>
        public const int FireballPower = 3;

        /// <summary>sp_hold on the target.</summary>
        public const int HoldPower = 4;

        /// <summary>On a door: the Open spell's lock pick (obj_spells 0xC), then OpenDoor.</summary>
        public const int OpenDoorPower = 5;

        /// <summary>As OpenDoorPower, and it fires on every hit, not only a critical.</summary>
        public const int EveryHitPower = 6;

        /// <summary>
        /// WHETHER THE POWER FIRES after a hit (player_attack: do_attack() and specweap and (criti or specweap == 6)). criti
        /// is UWAttackResolution.LastCritical, the original's flag: on a door it keeps the last creature roll's value, so
        /// power 5 opens a door only when that happens to be set (as the original; no shipped weapon has power 5).
        /// </summary>
        public static bool PowerFires(int power, bool critical)
        {
            return power > 0 && (critical || power == EveryHitPower);
        }

        /// <summary>rand() % (poison + 6) must beat twice the armour at the hit (COMBAT.C:911).</summary>
        public bool PoisonGetsThrough(UWGameSession session, in UWAttackerStats attacker, in UWAttackOutcome outcome)
        {
            // The armour on the part hit.
            int armour = session.PlayerState.Host?.GetArmourAt(outcome.Part) ?? 0;

            return session.Random.Next(attacker.PoisonByte + 6) > armour * 2;
        }

        /// <summary>Fire on a creature resisting cold, or cold on one resisting fire but not cold, doubled up to
        /// 255 (DAMAGE.C:225).</summary>
        public int Unresisted(int resistances, int damage, int damageType)
        {
            bool fireOnCold = (damageType & Fire) != 0 && (resistances & Cold) != 0;
            bool coldOnFire = (damageType & Cold) != 0 && (resistances & Fire) != 0 && (resistances & (Fire | Cold)) != (Fire | Cold);

            if (!fireOnCold && !coldOnFire)
                return damage;

            return damage < LastDoubled ? damage << 1 : MostDamage;
        }

        public bool ShrugsOff(bool isProtected, int qualityClass)
        {
            return isProtected || qualityClass >= UWObjectDamageRules.ImmuneQualityClass;
        }

        /// <summary>The bit spares everything but a door (DAMAGE.C:265).</summary>

        private const int ThrownSound = 0x1C;

        private const int SpaceSound = 0x2D;

        private const int Sling = 0x18;

        private const int Bow = 0x19;

        private const int Crossbow = 0x1A;

        /// <summary>player_fire: using_bow for weapons 8, 9 and 10.</summary>
        public int ShotSound(int launcherId)
        {
            return launcherId == Sling || launcherId == Bow || launcherId == Crossbow ? UWSoundEffectId.Miss : ThrownSound;
        }

        public bool Twangs(int launcherId, bool fired)
        {
            return fired && (launcherId == Bow || launcherId == Crossbow);
        }

        /// <summary>mts_doanim plays no sound (a lightning bolt's impact sounds as a
        /// magic arrow's in the original, not as the sword's clank on a wall).</summary>

        /// <summary>spell_fire: 0x28 on the missile, 0xA for the acid (0x16) and the snowball (0x1C); a creature's spell
        /// plays the 0x28, not the miss's 0xA.</summary>
        public int SpellMissileLaunchSound(int projectileId) => projectileId == 0x16 || projectileId == 0x1C ? UWSoundEffectId.Miss : 0x28;

        /// <summary>See IUWCombatVariant.MissileLaunchVolume.</summary>
        public int MissileLaunchVolume(int launchSound, int projectileId)
        {
            if (launchSound == ThrowLaunchSound)
                return 0;

            if (launchSound == UWSoundEffectId.Miss && (projectileId == 0x16 || projectileId == 0x1C))
                return 0;

            return LaunchVolume;
        }

        /// <summary>missile_fire's own sound for a throw (neither bow nor spell): 0x1C at its plain volume.</summary>
        private const int ThrowLaunchSound = 0x1C;

        private const int LaunchVolume = 0x14;

        /// <summary>fill_FB(0x23) on a critical against the player (COMBAT.C:332).</summary>
        public const int CriticalFlash = 0x23;

        /// <summary>The pile, for what names no item.</summary>
        public int RollDebris(UWGameSession session)
        {
            return DebrisPile;
        }

        /// <summary>debris_type (DAMAGE.C:190).</summary>
        public int DebrisOf(UWGameSession session, int item, int damageType, DataImport? data)
        {
            if ((item >> 4) == 0 && damageType != PureFire)
            {
                if (item == Dagger)
                    return BrokenDagger;

                if (data != null
                    && data.GameData.ObjectClassProperties.TryGetMeleeWeapon(item, out UWObjectClassProperties.MeleeWeapon melee))
                    return melee.SkillType + FirstBrokenWeapon;
            }

            return (item >> 4) == FurnitureClass ? WoodChips : DebrisPile;
        }

        /// <summary>remove_object sets hp and quality of the new debris to 0x28 (DAMAGE.C:178-180).</summary>

        /// <summary>GetPlayerWeapon and is_sharp (COMBAT.C:275): the missile class is no melee weapon.</summary>
        public int PlayerWeaponKind(int weaponId)
        {
            if (weaponId < 0 || weaponId >= WeaponClassEnd - 1)
                return FistWeapon;

            return weaponId >= FirstBluntWeapon && weaponId < BluntWeaponEnd ? BluntWeapon : SharpWeapon;
        }

        public int MeleeHitSound(int weaponKind)
        {
            return weaponKind == SharpWeapon ? SharpHitSound : UWSoundEffectId.HitCritter;
        }

        public int OtherHitSound(int playersLastWeaponKind)
        {
            return MeleeHitSound(playersLastWeaponKind);
        }

        /// <summary>GetPlayerWeapon's other kinds: a bow or sling with its ammunition (3), without (4).</summary>
        public const int LauncherWeapon = 3;

        public const int LauncherWithoutAmmunition = 4;

        public int WallSound(int weaponKind)
        {
            return weaponKind == BluntWeapon || weaponKind == SharpWeapon ? UWCritterCombat.BlockedMetalSound : UWCritterCombat.BlockedSound;
        }

        public int BlockedSound(int weaponKind, bool armourMetal)
        {
            return weaponKind == BluntWeapon || (weaponKind == SharpWeapon && armourMetal)
                ? UWCritterCombat.BlockedMetalSound : UWCritterCombat.BlockedSound;
        }

        /// <summary>This game's UWCombatFacts.</summary>
        public static readonly UWCombatFacts Facts = new UWCombatFacts(
            doorsTakeDamage: true,
            debrisQuality: 0x28,
            missSoundsAtWall: false,
            puntForgetsTheSwing: false,
            throwSound: ThrownSound,
            noRoomSound: SpaceSound,
            noRoomToFireString: 0x10E + 1,
            missileDamageSounds: false,
            ownMissileImpactSound: UWAttackResolution.NoSound,
            criticalFlashColour: CriticalFlash,
            hasSatellites: true,
            altarasDaggerId: UWSpecialDeathsUw2.JewelledDaggerId,
            stepAttack: true);
    }
}
