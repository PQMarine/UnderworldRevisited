using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// A worn set through the whole status pass, with the real OBJECTS.DAT tables - spec
        /// 8.8. It pins what PlayerStatusUpdate_ovr133_784 would write into the player's row:
        /// the four armour bytes, the protection slots and the weapon skill of the defence.
        /// </summary>
        private void CheckPlayerStatus(DataImport data)
        {
            Check.Group("Player status pass");

            FakeEquipment worn = new FakeEquipment(_context);

            // A full set at full quality. From the tables: chest 0x22 and helmet 0x2E carry 6,
            // gloves 0x28 and boots 0x2B carry 5, leggings 0x25 carry 6, the shield 0x3B 3.
            worn.Put(UWArmorItemMap.BodySlot.Chest, 0x22, UWPlayerCritterRow.MaxQuality);
            worn.Put(UWArmorItemMap.BodySlot.Helmet, 0x2E, UWPlayerCritterRow.MaxQuality);
            worn.Put(UWArmorItemMap.BodySlot.Gloves, 0x28, UWPlayerCritterRow.MaxQuality);
            worn.Put(UWArmorItemMap.BodySlot.Legs, 0x25, UWPlayerCritterRow.MaxQuality);
            worn.Put(UWArmorItemMap.BodySlot.Boots, 0x2B, UWPlayerCritterRow.MaxQuality);

            // Right-handed: the weapon in the right hand, the shield in the left (labels 7EB,
            // 887). A long sword (0x03) carries skill type 3, so the Sword skill.
            worn.Put(UWArmorItemMap.BodySlot.RightHandSlot, 0x03, UWPlayerCritterRow.MaxQuality);
            worn.Put(UWArmorItemMap.BodySlot.LeftHandSlot, 0x3B, UWPlayerCritterRow.MaxQuality);

            UWArmourProtection.Status status = new UWArmourProtection.Status();

            Session.ArmourProtection.Compute(worn.Model, data, null, status);

            ExpectInt("worn: body is chest 6 plus shield 3", status.Armour[UWArmourProtection.PartBody], 9);
            ExpectInt("worn: hands are gloves 5 plus shield 3", status.Armour[UWArmourProtection.PartHands], 8);
            ExpectInt("worn: legs are leggings 6 plus boots 5", status.Armour[UWArmourProtection.PartLegs], 11);
            ExpectInt("worn: the head is the helmet alone", status.Armour[UWArmourProtection.PartHead], 6);
            ExpectInt("worn: the sword decides the defence skill", (int)status.WeaponSkill, (int)UWSkill.Sword);
            ExpectInt("worn: defence 30 with sword 25 is 42",
                UWPlayerCritterRow.GetDefence(30, 25), 42);

            // Half quality halves the pieces (4, 4, 3, 3, 3 and the shield 2).
            worn.Put(UWArmorItemMap.BodySlot.Chest, 0x22, 32);
            worn.Put(UWArmorItemMap.BodySlot.LeftHandSlot, 0x3B, 32);

            Session.ArmourProtection.Compute(worn.Model, data, null, status);

            ExpectInt("worn: a half-worn chest and shield give 4 + 2", status.Armour[UWArmourProtection.PartBody], 6);

            // A bow in the weapon hand keeps the Unarmed skill (the ranged branch never sets
            // var_6), and it is no shield either.
            worn.Put(UWArmorItemMap.BodySlot.RightHandSlot, 0x10, UWPlayerCritterRow.MaxQuality);

            Session.ArmourProtection.Compute(worn.Model, data, null, status);

            ExpectInt("worn: a bow leaves the Unarmed skill", (int)status.WeaponSkill, (int)UWSkill.Unarmed);

            // The enchantments of class 0xC: leggings with minor 2 give protection 3 on the
            // legs, a ring with minor 0x0A (bit 3 set) gives armour 3 TWICE on the body and none
            // on the hands - player_affected_by adds it to armour[slots[0]] in both turns of its
            // loop.
            worn.Enchant(UWArmorItemMap.BodySlot.Legs, 0xC, 0x2);
            worn.Enchant(UWArmorItemMap.BodySlot.LeftRing, 0x36, 0xC, 0xA);

            Session.ArmourProtection.Compute(worn.Model, data, null, status);

            ExpectInt("enchantment: leggings of minor 2 protect the legs by 3",
                status.Protection[UWArmourProtection.PartLegs], 3);
            ExpectInt("enchantment: they do not protect the head",
                status.Protection[UWArmourProtection.PartHead], 0);
            ExpectInt("enchantment: a ring with bit 3 armours the body by 3 twice",
                status.Armour[UWArmourProtection.PartBody], 12);
            ExpectInt("enchantment: and the hands not at all",
                status.Armour[UWArmourProtection.PartHands], 7);

            // THE SWITCH for the original's dead resistance nibble
            // (UWArmourProtection.ResistBlowsAddsArmour, UWSettings of the same
            // name): a class-2 enchantment of minor 4 is seen either way - the value is what
            // the panel shows - but only with the switch on does it reach the armour. Off is
            // the original, where PlayerStatusUpdate writes the nibble that
            // ApplyDefenceStealthBonuses never reads.
            worn.Enchant(UWArmorItemMap.BodySlot.RightRing, 0x36, 0x2, 0x4);

            Session.ArmourProtection.ResistBlowsAddsArmour = false;
            Session.ArmourProtection.Compute(worn.Model, data, null, status);

            int withoutResistance = status.Armour[UWArmourProtection.PartHead];

            ExpectInt("resistance: the value is seen", status.DamageResistance, 4);
            ExpectInt("resistance: the switch off leaves the armour alone", withoutResistance, 6);

            Session.ArmourProtection.ResistBlowsAddsArmour = true;
            Session.ArmourProtection.Compute(worn.Model, data, null, status);

            ExpectInt("resistance: the switch on reaches every part",
                status.Armour[UWArmourProtection.PartHead], withoutResistance + 4);

            Session.ArmourProtection.ResistBlowsAddsArmour = false;

            // THE SHIELD HAND (ObjWorn, FixPlayerEquips): dragon skin boots held there
            // protect from lava; an enchanted plate helmet there casts its enchantment (onto body
            // and hands as a ring's would); an enchanted pair of dragon skin boots does not count.
            FakeEquipment hand = new FakeEquipment(_context);

            hand.Put(UWArmorItemMap.BodySlot.LeftHandSlot, 0x2F, UWPlayerCritterRow.MaxQuality);
            Session.ArmourProtection.Compute(hand.Model, data, null, status);
            ExpectBool("shield hand: dragon skin boots there protect from lava", status.HasDragonSkinBoots, true);

            hand.Enchant(UWArmorItemMap.BodySlot.LeftHandSlot, 0xC, 0x2);
            Session.ArmourProtection.Compute(hand.Model, data, null, status);
            ExpectBool("shield hand: ... not when enchanted", status.HasDragonSkinBoots, false);

            hand.Enchant(UWArmorItemMap.BodySlot.LeftHandSlot, 0x2E, 0xC, 0x2);
            Session.ArmourProtection.Compute(hand.Model, data, null, status);
            ExpectInt("shield hand: an enchanted plate helmet protects the body by 3",
                status.Protection[UWArmourProtection.PartBody], 3);
            ExpectInt("shield hand: ... but gives no armour", status.Armour[UWArmourProtection.PartBody], 0);

            // THROWN CLASS 1 OBJECTS (missile_newhit, OBJPHYS.C): ammunition (ammo byte -64) is of
            // type 0x40; a launcher's type is -ammo, and only ammunition is skill-scaled.
            ExpectInt("thrown: an arrow is ammunition", data.Session.PlayerAttack.GetMissileAmmoByte(0x12), UWPlayerAttack.AmmunitionMarker);
            ExpectInt("thrown: ... of type 0x40", data.Session.PlayerAttack.GetMissileDamageType(0x12), UWDamageTypes.Missile);
            ExpectInt("thrown: the lightning bolt's own type is 0x23", data.Session.PlayerAttack.GetMissileDamageType(0x15), 0x23);
            ExpectBool("thrown: a sling is no ammunition",
                data.Session.PlayerAttack.GetMissileAmmoByte(0x18) != UWPlayerAttack.AmmunitionMarker, true);

            CheckWornRegeneration(data, worn, status);
        }

        /// <summary>
        /// The Ring of Regeneration and its mana counterpart - class 11, minor 0xE and 0xF
        /// (ActiveEnchantedItem_Spells_ovr133_347, branches HealthRegeneration_ovr133_45D and
        /// ManaRegeneration_ovr133_468). Pinned here are the two halves of the rule: the
        /// status pass collecting the bits, and the tick turning one bit into exactly one
        /// point, capped at the maximum.
        ///
        /// The original gives about one hit point every twenty seconds. The disassembly says
        /// twenty-one: the player tick fires when the accumulated whole seconds exceed 0x14
        /// (PlayerUpdateTick_seg024_24DC_3A4, label 4D7), which is 21 s or 5376 PIT ticks.
        /// </summary>
        private void CheckWornRegeneration(DataImport data, FakeEquipment worn,
            UWArmourProtection.Status status)
        {
            // The rule in numbers.
            ExpectInt("regeneration: major class 11", UWWornRegeneration.MajorClass, 11);
            ExpectInt("regeneration: health is minor class 14", UWWornRegeneration.HealthMinorClass, 0xE);
            ExpectInt("regeneration: mana is minor class 15", UWWornRegeneration.ManaMinorClass, 0xF);
            ExpectInt("regeneration: one point per tick", UWWornRegeneration.Amount, 1);
            ExpectInt("regeneration: the interval is 21 seconds", UWWornRegeneration.IntervalSeconds, 21);
            ExpectInt("regeneration: which is 5376 PIT ticks", UWWornRegeneration.IntervalPitTicks, 5376);

            // THE SHARED TICK. Its length derives from UWPlayerTick everywhere, so
            // these checks guard that nothing drifts apart. The Unity hosts cannot be
            // reached from here - UWPlayerVariantUw1.TickSeconds takes the same constant, and the
            // swim check runs on the tick itself.
            ExpectInt("tick: one player tick is 21 seconds", UWPlayerTick.Seconds, 21);

            // THE DIFFICULTY in the attack score: seven points on easy, as two saves
            // made one per setting show - Standard writes 0 into PLAYER.DAT
            // byte 0xB4, Easy writes 1.
            ExpectInt("difficulty: easy gives seven points on the attack score",
                UWPlayerAttack.EasyDifficultyAttackBonus, 7);
            ExpectInt("tick: which is 5376 PIT ticks", UWPlayerTick.PitTicks, 5376);
            ExpectInt("tick: regeneration uses the shared tick",
                UWWornRegeneration.IntervalSeconds, UWPlayerTick.Seconds);
            ExpectInt("tick: three ticks are the minute", UWPlayerTick.MinuteTicks, 3);
            ExpectInt("tick: twenty-four ticks are the five minutes", UWPlayerTick.FiveMinuteTicks, 24);
            ExpectBool("tick: and the minute divides it, as the original's reset needs",
                UWPlayerTick.FiveMinuteTicks % UWPlayerTick.MinuteTicks == 0, true);
            ExpectInt("tick: so the block is eight and a half real minutes",
                UWPlayerTick.FiveMinuteTicks * UWPlayerTick.Seconds, 504);
            // The respawn roll sits in the block itself (YearlyCheckup group).

            // The names in string block 6 are (major << 4) | minor - the proof that the two
            // branches of the disassembly are these two enchantments.
            if (data != null && data.GameData.Strings != null)
            {
                ExpectBool("regeneration: 0xBE is named Regeneration",
                    SpellNameIs(data, UWWornRegeneration.MajorClass, UWWornRegeneration.HealthMinorClass, "Regeneration"), true);
                ExpectBool("regeneration: 0xBF is named Mana Regeneration",
                    SpellNameIs(data, UWWornRegeneration.MajorClass, UWWornRegeneration.ManaMinorClass, "Mana Regeneration"), true);
            }

            // The status pass: a ring in either ring slot sets the bit, a helmet of another
            // class sets nothing, and taking the ring off clears it again.
            FakeEquipment bare = new FakeEquipment(_context);

            bare.Enchant(UWArmorItemMap.BodySlot.LeftRing, 0x36,
                UWWornRegeneration.MajorClass, UWWornRegeneration.HealthMinorClass);

            Session.ArmourProtection.Compute(bare.Model, data, null, status);

            ExpectInt("regeneration: a worn ring sets the health bit",
                status.RegenerationBits, UWWornRegeneration.HealthBit);

            bare.Enchant(UWArmorItemMap.BodySlot.RightRing, 0x36,
                UWWornRegeneration.MajorClass, UWWornRegeneration.ManaMinorClass);

            Session.ArmourProtection.Compute(bare.Model, data, null, status);

            ExpectInt("regeneration: two rings set both bits",
                status.RegenerationBits, UWWornRegeneration.HealthBit | UWWornRegeneration.ManaBit);

            Session.ArmourProtection.Compute(worn.Model, data, null, status);

            ExpectInt("regeneration: without the rings the bits are gone", status.RegenerationBits, 0);

            // The tick: one point per tick and not one more, and the cap holds. Wounded at
            // 10 of 30, so there is room for the ring to work.
            FakeVitalsHost host = new FakeVitalsHost { Regeneration = UWWornRegeneration.HealthBit };
            UWPlayerVitals vitals = WoundedVitals(host);

            vitals.RunGameTick(0);

            ExpectInt("regeneration: one tick gives exactly one hit point", (int)vitals.CurrentHP, 11);

            for (int tick = 0; tick < 5; tick++)
                vitals.RunGameTick(0);

            ExpectInt("regeneration: five more ticks give five more", (int)vitals.CurrentHP, 16);

            // Up to the cap and no further. Twenty ticks are more than the missing fourteen.
            for (int tick = 0; tick < 20; tick++)
                vitals.RunGameTick(0);

            ExpectInt("regeneration: it stops at the maximum", (int)vitals.CurrentHP, 30);

            // The mana bit on its own, on the same tick. A fresh character, and only two
            // ticks, because the third is the minute tick on which the Mana skill regenerates
            // by its own rule (RegenerateMana) and would blur the number.
            FakeVitalsHost manaHost = new FakeVitalsHost { Regeneration = UWWornRegeneration.ManaBit };
            UWPlayerVitals manaVitals = WoundedVitals(manaHost);

            manaVitals.RunGameTick(0);
            manaVitals.RunGameTick(0);

            ExpectInt("regeneration: the mana bit gives one mana per tick", (int)manaVitals.CurrentMana, 7);
            ExpectInt("regeneration: and leaves the hit points alone", (int)manaVitals.CurrentHP, 10);

            // No ring, no point.
            FakeVitalsHost bareHost = new FakeVitalsHost();
            UWPlayerVitals bareVitals = WoundedVitals(bareHost);

            bareVitals.RunGameTick(0);
            bareVitals.RunGameTick(0);

            ExpectInt("regeneration: without a ring the hit points stay", (int)bareVitals.CurrentHP, 10);
            ExpectInt("regeneration: and so does the mana", (int)bareVitals.CurrentMana, 5);

            // NATURAL HEALING (PlayerUpdates, five-minute block): one point at most per block,
            // on a Strength check against 15 - not the sleep formula.
            UWPlayerVitals healVitals = WoundedVitals(new FakeVitalsHost());

            for (int tick = 0; tick < UWPlayerTick.FiveMinuteTicks; tick++)
                healVitals.RunGameTick(0);

            ExpectBool("healing: a five-minute block gives at most one hit point",
                healVitals.CurrentHP >= 10 && healVitals.CurrentHP <= 11, true);
            ExpectInt("healing: the meal counter counts the block", healVitals.Needs.MealHealCounter, 1);

            // A MEAL HEALS an eighth of the blocks since the last one (ChangeHunger_ovr143_1107):
            // after eight blocks one point, and the count starts again.
            for (int tick = 0; tick < 7 * UWPlayerTick.FiveMinuteTicks; tick++)
                healVitals.RunGameTick(0);

            float beforeMeal = healVitals.CurrentHP;

            ExpectBool("meal: eating succeeds", healVitals.Needs.ChangeHunger(1), true);
            ExpectInt("meal: eight blocks heal one point", (int)(healVitals.CurrentHP - beforeMeal), 1);
            ExpectInt("meal: and the counter starts again", healVitals.Needs.MealHealCounter, 0);
            ExpectBool("meal: beyond 255 nothing is eaten", healVitals.Needs.ChangeHunger(UWPlayerNeeds.FullHunger), false);
        }

        /// <summary>A character with 10 of 30 hit points and 5 of 20 mana, without a save game
        /// and without a skill preset - the latter would set the mana to its maximum.</summary>
        private UWPlayerVitals WoundedVitals(IUWVitalsHost host, UWGameSession session = null)
        {
            UWPlayerVitals.StartValues start = UWPlayerVitals.StartValues.Default;

            start.FallbackMaxHP = 30;
            start.FallbackMaxMana = 20;
            start.FallbackCurrentHP = 10;
            start.FallbackCurrentMana = 5;

            UWPlayerVitals vitals = new UWPlayerVitals(host, session ?? Session);

            vitals.Initialise(null, start);

            return vitals;
        }

        /// <summary>The name an enchantment gets from string block 6 - the index is
        /// (major &lt;&lt; 4) | minor, plus the project's usual one.</summary>
        private static bool SpellNameIs(DataImport data, int major, int minor, string expected)
        {
            try
            {
                string name = data.GameData.Strings.Blocks[UWEnchantment.SpellStringBlock]
                    .Strings[((major << 4) | minor) + 1];

                return name != null && name.TrimEnd('\r', '\n') == expected;
            }
            catch
            {
                return false;
            }
        }
    }
}
