#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FIRST GAME'S COMBAT STEPS (IUWCombatVariant): the steps where the games differ;
    /// UWPlayerAttack, UWAttackResolution, UWDamageTypes and UWObjectDamageRules ask here.
    /// </summary>
    public sealed class UWCombatVariantUw1 : IUWCombatVariant
    {
        /// <summary>The first game has no special weapons.</summary>
        public int SpecialWeapon(int major, int minor) => 0;

        /// <summary>Only class 0xC enchants a weapon: (minor &amp; 7) + 1, to the damage when bit 3 of
        /// the minor is set, else to the attack score (the wielded weapon's, UWPlayerAttack).</summary>
        public void WeaponEnchantment(int major, int minor, out int accuracy, out int damage)
        {
            accuracy = 0;
            damage = 0;

            if (major != UWPlayerAttack.WeaponEnchantmentMajorClass)
                return;

            int amount = (minor & 7) + 1;

            if ((minor & UWPlayerAttack.DamageEnchantmentBit) != 0)
                damage = amount;
            else
                accuracy = amount;
        }

        /// <summary>No armour test: the resistance alone decides (UWCritterCombat.ShouldPoison).</summary>
        public bool PoisonGetsThrough(UWGameSession session, in UWAttackerStats attacker, in UWAttackOutcome outcome)
        {
            return true;
        }

        /// <summary>The first game has no doubling for vulnerability.</summary>
        public int Unresisted(int resistances, int damage, int damageType)
        {
            return damage;
        }

        /// <summary>The door direction bit (almost every trigger and trap carries it) or quality class 3.</summary>
        public bool ShrugsOff(bool isProtected, int qualityClass)
        {
            return isProtected || qualityClass >= UWObjectDamageRules.ImmuneQualityClass;
        }
        private const int Bow = 0x19;

        private const int Crossbow = 0x1A;

        /// <summary>0xD5 or 0xD6 (the game computes RNG * 2 / 0x8000).</summary>
        public int RollDebris(UWGameSession session)
        {
            return UWObjectDamageRules.FirstDebrisObjectId + ((session.Random.Next(0x8000) * UWObjectDamageRules.DebrisVariants) / 0x8000);
        }

        public int DebrisOf(UWGameSession session, int item, int damageType, DataImport? data)
        {
            return RollDebris(session);
        }
        public int PlayerWeaponKind(int weaponId)
        {
            return -1;
        }

        public int MeleeHitSound(int weaponKind)
        {
            return UWSoundEffectId.HitCritter;
        }

        public int OtherHitSound(int playersLastWeaponKind)
        {
            return UWSoundEffectId.HitCritter;
        }

        public int WallSound(int weaponKind)
        {
            return UWSoundEffectId.SpellImpact;
        }

        public int BlockedSound(int weaponKind, bool armourMetal)
        {
            return UWCritterCombat.GetBlockedSound(weaponKind, armourMetal);
        }

        /// <summary>Every launch plays effect 0xA (PrepareProjectileObject).</summary>

        public int ShotSound(int launcherId)
        {
            return UWSoundEffectId.Miss;
        }

        /// <summary>The two launchers that twang (MissileRelease_seg025_9F: weapon index 9 and 10 in the ranged
        /// table, which starts at 0x10), never the sling, and also when the shot failed for lack of room.</summary>
        public bool Twangs(int launcherId, bool fired)
        {
            return launcherId == Bow || launcherId == Crossbow;
        }

        public int SpellMissileLaunchSound(int projectileId) => UWSoundEffectId.Miss;

        public int MissileLaunchVolume(int launchSound, int projectileId) => 0;

        /// <summary>This game's UWCombatFacts.</summary>
        public static readonly UWCombatFacts Facts = new UWCombatFacts(
            doorsTakeDamage: false,
            debrisQuality: UWObjectDamageRules.DebrisQuality,
            missSoundsAtWall: true,
            puntForgetsTheSwing: true,
            throwSound: UWSoundEffectId.Miss,
            noRoomSound: UWAttackResolution.NoSound,
            noRoomToFireString: 0xFE + 1,
            missileDamageSounds: true,
            ownMissileImpactSound: UWSoundEffectId.SpellImpact,
            criticalFlashColour: UWCritterCombat.CriticalFlashColour,
            hasSatellites: false,
            altarasDaggerId: -1,
            stepAttack: false);
    }
}
