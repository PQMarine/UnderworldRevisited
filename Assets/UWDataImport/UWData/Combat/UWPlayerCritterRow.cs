#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PLAYER IS A CREATURE ROW LIKE ANY OTHER. UW.EXE keeps him as row 63 of the
    /// in-memory creature table (PlayerCritterData_dseg_7272 = Critters_0_dseg_4A52 +
    /// (playerObject.word0 &amp; 0x3F) * 0x30, set in ovr134_152, line 383401). In OBJECTS.DAT
    /// that row is all zeros - the game FILLS it at runtime, and
    /// PlayerStatusUpdate_ovr133_784 (382211-383111) is what fills it.
    ///
    /// This matters because an attacking creature does not ask the player object anything
    /// special: CalculateAttackResults_seg022_230E_6B9 (80688) takes the DEFENDER'S ROW and
    /// rolls SkillCheck_seg037_32E6_C(score + flank, row[0x12]) (label 797). Row byte 0x12 is
    /// therefore the player's defence value in every blow, and row bytes 0-3 his armour per
    /// body part (AttackerAppliesFinalDamage_seg022_8A5, label 990).
    ///
    /// This class holds the three pieces of arithmetic that were missing from the port; the
    /// walk over the equipment itself lives in UWArmourProtection, which fills the same row.
    ///
    ///   row[0x12]  = PLAYER.DAT[0x22] (the Defence skill, label 86A)
    ///              + PLAYER.DAT[0x21 + var_6] / 2 (label 921-938), where var_6 names the
    ///                skill of the weapon in the WEAPON HAND: 2 unarmed, 3 sword, 4 axe,
    ///                5 mace - see GetDefenceWeaponSkill.
    ///
    ///   row[0-3]   = per armour piece ((protection * quality) / 64) + 1 - see GetArmourValue
    ///                (ovr133_72D, 382128-382205), NOT the raw table byte
    ///              + the same value of a SHIELD in the off hand onto parts 0 and 1
    ///                (labels 7EB-867)
    ///              + the enchantments, see UWArmourProtection.
    ///
    /// WHEN THE ORIGINAL RUNS IT: not per frame. It is called from 26 places - after character
    /// generation (InitPlayer_ovr098_0, 326408), on every change to the inventory
    /// (ovr120_57 365544, RemoveObjectFromInventory_ovr120_5D0, ClickOnInventorySlot_ovr117_0,
    /// ovr121_48), when a spell is cast or expires (CastSpells_seg038_3307_78 124292,
    /// MajorSpellClassB_seg038_1645, PlayerStatusEffectSpells_seg028_589 99297), on eating,
    /// lighting, repairing, sleeping, resurrecting and on a level change
    /// (SetCameraAtObject_ovr134_CA8 385912). Our port recomputes the same values every frame
    /// instead (UWCharacter.RefreshStatus), which is the same result for more work.
    /// </summary>
    public static class UWPlayerCritterRow
    {
        /// <summary>Row byte 0x12 - the check value of the attacker's skill check.</summary>
        public const int DefenceRowByte = 0x12;

        /// <summary>Object ids 0x00-0x0F are the melee weapons, 0x10-0x1F the ranged ones,
        /// 0x20-0x3F the wearables. ovr133_72D tests exactly these bit fields.</summary>
        public const int MeleeLastId = 0x0F;

        /// <summary>The shields, the last five wearables. PlayerStatusUpdate takes the object in
        /// the off hand only when its id lies in this range (labels 80E-840: bits 6-8 clear,
        /// bits 4-5 both set, low nibble 0x0B to 0x0F).</summary>
        public const int ShieldFirstId = 0x3B;

        public const int ShieldLastId = 0x3F;

        /// <summary>An object's quality sits in six bits, so a full piece is 63 of 64.</summary>
        public const int MaxQuality = UWObjectIds.MaxQuality;

        /// <summary>Skill type 3 sword, 4 axe, 5 mace in the melee table; the value is clamped
        /// into this band before it is used as a skill index (labels 8E3-8FB).</summary>
        public const int FirstWeaponSkillType = 3;

        public const int LastWeaponSkillType = 5;

        /// <summary>PLAYER.DAT 0x21 is Attack, 0x22 Defence, 0x23 the first named skill
        /// (Unarmed). The original indexes [0x21 + var_6], so var_6 2 is our Skill.Unarmed 0.
        /// </summary>
        public const int SkillTypeToSkillIndex = 2;

        /// <summary>
        /// What one worn piece adds to its body part - ovr133_72D (382128-382205).
        ///
        /// THE QUALITY SCALES THE PROTECTION, and a worn-out piece still gives 1: the routine
        /// returns ((tableProtection * (quality &amp; 0x3F)) &gt;&gt; 6) + 1. A weapon (id below
        /// 0x20) returns 0 - and without the +1, which is why an empty hand is not worth a
        /// point.
        ///
        /// So a fresh chain coif gives ((3 * 40) / 64) + 1 = 2, and a ruined one 1, not the raw table byte 3.
        /// </summary>
        public static int GetArmourValue(UWObject? item, UWObjectClassProperties properties)
        {
            if (item == null)
                return 0;

            // A weapon has no armour value at all - the original leaves before the +1.
            if (item.ID <= MeleeLastId)
                return 0;

            UWObjectClassProperties.Wearable wearable;

            if (!properties.TryGetWearable(item.ID, out wearable))
                return 0;

            return ScaleArmourValue(wearable.Protection, item.Quality);
        }

        /// <summary>The arithmetic of ovr133_72D on its own, so that a self-check can pin it
        /// without a loaded OBJECTS.DAT.</summary>
        public static int ScaleArmourValue(int tableProtection, int quality)
        {
            return ((tableProtection * (quality & MaxQuality)) >> 6) + 1;
        }

        /// <summary>A shield in the meaning of PlayerStatusUpdate (labels 80E-840) - what gives
        /// armour from the off hand.</summary>
        public static bool IsShield(int objectId)
        {
            return objectId >= ShieldFirstId && objectId <= ShieldLastId;
        }

        /// <summary>
        /// WORN IN THE SHIELD HAND (ObjWorn, UnderworldExhumed inv/INVDATA.C): a wearable of minor
        /// 2 or 3 with in-class 0xB-0xF - the shields 0x3B-0x3F AND 0x2B-0x2F (plate boots,
        /// leather cap, chain cowl, plate helmet, dragon skin boots). FixPlayerEquips casts the
        /// enchantment of what counts as worn there, and a critical can wear it (DamageInventory
        /// how 1); its armour value still comes from the shields alone (IsShield).
        /// </summary>
        public static bool IsWornInShieldHand(int objectId)
        {
            int inClass = objectId & 0xF;

            return (objectId >> 6) == 0 && ((objectId >> 4) & 0x3) >= WornHandFirstMinor
                && inClass >= WornHandFirstInClass;
        }

        /// <summary>ObjWorn's hand test: minor class 2 or 3 of the weapons and armour (major 0),
        /// in-class from 0xB (to 0xF).</summary>
        public const int WornHandFirstMinor = 2;

        public const int WornHandFirstInClass = 0xB;

        /// <summary>
        /// WHICH SKILL HALF GOES INTO THE DEFENCE - PlayerStatusUpdate labels 887-92D.
        ///
        /// The original reads the object in the WEAPON HAND (inventory slot 8 minus the
        /// handedness bit of PLAYER.DAT 0x64) and asks the melee table for its skill type,
        /// clamped to 3..5. Everything else - an empty hand, a shield, a bow or a sling - keeps
        /// the default var_6 = 2, the Unarmed skill. A ranged weapon therefore does NOT give
        /// its Missile skill to the defence.
        /// </summary>
        public static UWSkill GetDefenceWeaponSkill(UWObject? weapon, UWObjectClassProperties properties)
        {
            if (weapon == null)
                return UWSkill.Unarmed;

            if (weapon.ID < UWObjectClassProperties.MeleeFirstId || weapon.ID > MeleeLastId)
                return UWSkill.Unarmed;

            UWObjectClassProperties.MeleeWeapon meleeWeapon;

            if (!properties.TryGetMeleeWeapon(weapon.ID, out meleeWeapon))
                return UWSkill.Unarmed;

            int type = meleeWeapon.SkillType;

            // The clamp is the original's and is not cosmetic: the fist carries skill type 6 and
            // would become Mace here. It cannot be held, so the case never arises in the game.
            if (type < FirstWeaponSkillType)
                type = FirstWeaponSkillType;
            else if (type > LastWeaponSkillType)
                type = LastWeaponSkillType;

            return (UWSkill)(type - SkillTypeToSkillIndex);
        }

        /// <summary>
        /// Row byte 0x12: the Defence skill plus HALF the weapon skill (labels 86A-938).
        ///
        /// THIS IS THE WHOLE POINT OF THE ROUTINE for combat. A character with Defence 30 and
        /// Sword 25 defends with 42, not with the bare Defence skill of 30. A reaper (attack
        /// score 30) never scores a critical against Defence 30 - possible only once the check is
        /// at least 32, which the weapon-skill half supplies.
        /// </summary>
        public static int GetDefence(int defenceSkill, int weaponSkillValue)
        {
            return defenceSkill + (weaponSkillValue / 2);
        }
    }
}
