using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The creature brain, part of the CritterBrain group: the execution arithmetic of
    /// UWCritterCombat and the player as the defender.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// Spec 8.3-8.7, deviation rows 45-51: the execution arithmetic of
        /// UWCritterCombat - the skill check bands at the four thresholds, the flank bonus at
        /// four facing differences, the strong bonuses at their ends, the dice bounds for a
        /// base value, the charge table, the missile charge, the poison gate, the armour byte
        /// fallback, the experience with and without the strong factor, the corpse roll.
        /// </summary>
        private void CheckCombatExecution()
        {
            // To-hit: score - protection + flank - defence + roll, banded by SkillCheck_seg037_32E6_C.
            ExpectInt("to-hit: 2 is a critical miss", (int)Session.SkillCheck.GetResult(Session.CritterCombat.GetHitScore(10, 0, 0, 8, 0)), (int)UWSkillCheck.ResultEnum.CriticalFailure);
            ExpectInt("to-hit: 3 is a miss", (int)Session.SkillCheck.GetResult(Session.CritterCombat.GetHitScore(10, 0, 0, 8, 1)), (int)UWSkillCheck.ResultEnum.Failure);
            ExpectInt("to-hit: 15 is a miss", (int)Session.SkillCheck.GetResult(Session.CritterCombat.GetHitScore(10, 0, 0, 8, 13)), (int)UWSkillCheck.ResultEnum.Failure);
            ExpectInt("to-hit: 16 is a hit", (int)Session.SkillCheck.GetResult(Session.CritterCombat.GetHitScore(10, 0, 0, 8, 14)), (int)UWSkillCheck.ResultEnum.Success);
            ExpectInt("to-hit: 28 is a hit", (int)Session.SkillCheck.GetResult(Session.CritterCombat.GetHitScore(10, 0, 0, 8, 26)), (int)UWSkillCheck.ResultEnum.Success);
            ExpectInt("to-hit: 29 is a critical hit", (int)Session.SkillCheck.GetResult(Session.CritterCombat.GetHitScore(10, 0, 0, 8, 27)), (int)UWSkillCheck.ResultEnum.CriticalSuccess);
            ExpectInt("to-hit: flank adds, protection subtracts", Session.CritterCombat.GetHitScore(10, 4, 3, 8, 0), 3);
            ExpectInt("to-hit: the roll is taken modulo 31", Session.CritterCombat.GetHitScore(0, 0, 0, 0, 31), 0);

            // CalcFlankingBonus_seg022_230E_D48: d = (defender + 12 - attacker) & 7, d or 8 - d.
            ExpectInt("flank: from the front is 0", UWCritterRules.GetFlankingBonus(0, 4), 0);
            ExpectInt("flank: one eighth off the front is 1", UWCritterRules.GetFlankingBonus(0, 3), 1);
            ExpectInt("flank: from the side is 2", UWCritterRules.GetFlankingBonus(0, 2), 2);
            ExpectInt("flank: from the other side is 2", UWCritterRules.GetFlankingBonus(0, 6), 2);
            ExpectInt("flank: from behind is 4", UWCritterRules.GetFlankingBonus(0, 0), 4);
            ExpectInt("flank: wraps at 7 to 1", UWCritterRules.GetFlankingBonus(7, 3), 0);

            // The strong individual's bonuses (NPCExecuteAttack label 1679).
            ExpectInt("strong: to-hit at least 7", Session.CritterCombat.GetStrongScoreBonus(0), 7);
            ExpectInt("strong: to-hit at most 12", Session.CritterCombat.GetStrongScoreBonus(5), 12);
            ExpectInt("strong: damage at least 4", Session.CritterCombat.GetStrongDamageBonus(0), 4);
            ExpectInt("strong: damage at most 15", Session.CritterCombat.GetStrongDamageBonus(11), 15);

            // The score and damage of an attack from the row: signed to-hit and byte 0x11.
            byte[] row = new byte[48];

            row[5] = 12;
            row[0x11] = 0xFD;
            row[0x13] = 5;
            row[0x14] = 4;
            row[0x16] = 0xFE;
            row[0x17] = 9;

            UWObjectClassProperties.Critter kind = new UWObjectClassProperties.Critter { Row = row };

            ExpectInt("attack: score = to-hit + (signed 0x11 >> 1)", UWCritterCombat.GetAttackScore(kind, 0), 3);
            ExpectInt("attack: a negative to-hit byte counts", UWCritterCombat.GetAttackScore(kind, 1), -4);
            ExpectInt("attack: damage = byte + strength / 5", UWCritterCombat.GetAttackDamage(kind, 0), 6);
            ExpectInt("attack: the second attack's damage", UWCritterCombat.GetAttackDamage(kind, 1), 11);

            // The critical multiplier ((RNG & 31) + 48) >> 5.
            ExpectInt("critical: low nibble below 16 gives x1", UWCritterCombat.GetCriticalMultiplier(15), 1);
            ExpectInt("critical: 16 gives x2", UWCritterCombat.GetCriticalMultiplier(16), 2);
            ExpectInt("critical: only the low five bits count", UWCritterCombat.GetCriticalMultiplier(32 + 3), 1);

            // The dice: D = max(2, base), (D / 6)d6 + 1d(D % 6), over many rolls within the bounds.
            Session.Random.Reseed(1220);

            int minimum;
            int maximum;

            Session.CritterCombat.GetDamageBounds(8, out minimum, out maximum);
            ExpectInt("dice: bounds of 8 are 2..8, low", minimum, 2);
            ExpectInt("dice: bounds of 8 are 2..8, high", maximum, 8);
            ExpectBool("dice: 400 rolls of 8 stay within 2..8", RollsWithin(8, 2, 8, 400), true);
            ExpectBool("dice: a base below 2 rolls as 2 (1..2)", RollsWithin(1, 1, 2, 200), true);
            ExpectBool("dice: 6 is one die (1..6)", RollsWithin(6, 1, 6, 400), true);
            ExpectBool("dice: 12 is two dice (2..12)", RollsWithin(12, 2, 12, 400), true);

            Session.Random.Use(null);

            // The charge table seg060 and rolled * charge >> 7 + flank.
            ExpectInt("charge: table starts at 50", UWCritterRules.ChargeTable[0], 50);
            ExpectInt("charge: index 5 is 100", UWCritterRules.ChargeTable[5], 100);
            ExpectInt("charge: table ends at 255", UWCritterRules.ChargeTable[UWCritterRules.ChargeIndexMax], 255);
            ExpectInt("charge: 16 entries", UWCritterRules.ChargeTable.Length, 16);
            ExpectInt("charge: 128 leaves the roll", UWCritterCombat.ScaleByCharge(10, 128, 0), 10);
            ExpectInt("charge: 50 gives 10 * 50 >> 7 = 3", UWCritterCombat.ScaleByCharge(10, 50, 0), 3);
            ExpectInt("charge: 255 gives 19, plus flank 2", UWCritterCombat.ScaleByCharge(10, 255, 2), 21);

            // Missiles: charge 0x80, part + 4, no roll.
            ExpectInt("missile: charge is 0x80", UWCritterRules.MissileCharge, 0x80);
            ExpectInt("missile: body part + 4", UWCritterCombat.GetMissileBodyPart(2), 6);
            ExpectInt("missile: part 7 uses armour byte 3", new UWObjectClassProperties.Critter { Row = new byte[] { 3, 2, 2, 8 } }.ArmourOfPart(7), 8);

            Session.Random.Reseed(7);
            ExpectBool("missile: damage 6 at charge 0x80 rolls 1..6", MissileRollsWithin(6, 1, 6, 400), true);
            Session.Random.Use(null);

            // Poison: nibble below byte 0x0F and no resistance, nothing else.
            ExpectBool("poison: 0 below 4 poisons", Session.CritterCombat.ShouldPoison(0, 4, 0), true);
            ExpectBool("poison: 3 below 4 poisons", Session.CritterCombat.ShouldPoison(3, 4, 0), true);
            ExpectBool("poison: 4 is not below 4", Session.CritterCombat.ShouldPoison(4, 4, 0), false);
            ExpectBool("poison: a byte of 0 never poisons", Session.CritterCombat.ShouldPoison(0, 0, 0), false);
            ExpectBool("poison: a Poison Resistance rules it out", Session.CritterCombat.ShouldPoison(0, 4, UWDamageTypes.Poison), false);
            ExpectInt("poison: writes byte 0x0F & 0xF", UWCritterCombat.GetPoisonNibble(0x14), 4);

            // The armour bytes: row[part % 4], 0xFF falls back to byte 0, strong x 5 / 3.
            UWObjectClassProperties.Critter oneValue = new UWObjectClassProperties.Critter { Row = new byte[] { 2, 0xFF, 0xFF, 0xFF } };
            UWObjectClassProperties.Critter fourValues = new UWObjectClassProperties.Critter { Row = new byte[] { 3, 2, 2, 8 } };

            ExpectInt("armour: byte 0 is part 0", fourValues.ArmourOfPart(0), 3);
            ExpectInt("armour: byte 3 is part 3", fourValues.ArmourOfPart(3), 8);
            ExpectInt("armour: part 4 wraps to byte 0", fourValues.ArmourOfPart(4), 3);
            ExpectInt("armour: 0xFF in byte 1 falls back to byte 0", oneValue.ArmourOfPart(1), 2);
            ExpectInt("armour: 0xFF in byte 3 falls back to byte 0", oneValue.ArmourOfPart(3), 2);
            ExpectInt("armour: a strong defender has 3 * 5 / 3 = 5", Session.CritterCombat.GetCreatureArmour(fourValues, 0, true), 5);
            ExpectInt("armour: a strong defender's 8 becomes 13", Session.CritterCombat.GetCreatureArmour(fourValues, 3, true), 13);
            ExpectInt("armour: equal to the damage leaves 0", UWCritterCombat.SubtractArmour(5, 5), 0);
            ExpectInt("armour: one above leaves 1", UWCritterCombat.SubtractArmour(6, 5), 1);
            ExpectInt("difficulty: easy halves 5 to 2", Session.CritterCombat.HalveOnEasy(5, true), 2);
            ExpectInt("difficulty: standard keeps 5", Session.CritterCombat.HalveOnEasy(5, false), 5);

            // The aftermath: effect size, HitZ, blood or flash.
            ExpectInt("effect: size is damage / 4", UWCritterCombat.GetEffectSize(11), 2);
            ExpectInt("effect: size caps at 3", UWCritterCombat.GetEffectSize(16), 3);
            ExpectInt("effect: HitZ of the head is 7", UWCritterCombat.GetHitZ(UWArmourProtection.PartHead), 7);
            ExpectInt("effect: HitZ of a missile part is 0", UWCritterCombat.GetHitZ(4), 0);
            ExpectInt("effect: byte 8 bits 3-4 set bleeds (448)", UWObjectMechanics.GetHitEffectObjectId(0x28), UWObjectMechanics.BloodEffectObjectId);
            ExpectInt("effect: byte 8 bits 3-4 clear flashes (459)", UWObjectMechanics.GetHitEffectObjectId(0x80), UWObjectMechanics.FlashEffectObjectId);
            ExpectInt("effect: blood is class 7 offset 0", UWObjectMechanics.BloodEffectObjectId, 0x1C0);
            ExpectInt("effect: flash is class 7 offset 0x0B", UWObjectMechanics.FlashEffectObjectId, 0x1CB);
            ExpectInt("critical: the off hand for a body hit, right-handed", UWCritterCombat.GetCriticalEquipmentSlot(0, true, 0), 8);
            ExpectInt("critical: the off hand for a hands hit, left-handed", UWCritterCombat.GetCriticalEquipmentSlot(1, false, 0), 7);
            ExpectInt("critical: the helmet for a head hit", UWCritterCombat.GetCriticalEquipmentSlot(3, true, 0), 0);
            ExpectInt("critical: the boots for a leg hit 1 in 5", UWCritterCombat.GetCriticalEquipmentSlot(2, true, 0), 4);
            ExpectInt("critical: else the leggings", UWCritterCombat.GetCriticalEquipmentSlot(2, true, 1), 3);

            // AwardKillEXP: 4 * base + 2d(base), strong x (24 + RNG(24)) / 16, no halving.
            ExpectInt("experience: 4 * 6 + dice 7 = 31", Session.CritterCombat.GetKillExperience(6, 7, -1), 31);
            ExpectInt("experience: strong at the low roll is 31 * 24 / 16", Session.CritterCombat.GetKillExperience(6, 7, 0), 46);
            ExpectInt("experience: strong at the high roll is 31 * 47 / 16", Session.CritterCombat.GetKillExperience(6, 7, 23), 91);
            ExpectInt("experience: base 0 yields nothing", Session.CritterCombat.GetKillExperience(0, 2, -1), 0);

            Session.Random.Reseed(3);
            ExpectBool("experience: 200 rolls for base 6 stay within 26..36", ExperienceWithin(6, 26, 36, 200), true);
            Session.Random.Use(null);

            // EXPChange_seg037_48 (123406-123418): above 96000 tenths nothing is awarded any
            // more, as in the original with a character at 100000.
            UWExperience.State at100000 = MakeExperienceState(100000, 16, 4, 34);

            ExpectInt("experience gate: nothing above 96000", ApplyChange(ref at100000, 30, 1), 100000);
            ExpectInt("experience gate: no skill point above 96000", at100000.SkillPoints, 4);

            UWExperience.State atCap = MakeExperienceState(UWExperience.AwardCap, 16, 4, 34);

            ExpectInt("experience gate: exactly at 96000 still counts", ApplyChange(ref atCap, 30, 7), UWExperience.AwardCap + 30);

            UWExperience.State shallow = MakeExperienceState(1000, 16, 0, 0);

            ExpectInt("experience: a level 16 character on dungeon level 1 gets 1 + half",
                ApplyChange(ref shallow, 30, 1), 1016);

            UWExperience.State deep = MakeExperienceState(1000, 16, 0, 0);

            ExpectInt("experience: from dungeon level 7 the full amount", ApplyChange(ref deep, 30, 7), 1030);

            UWExperience.State loss = MakeExperienceState(100000, 16, 4, 34);

            ExpectInt("experience: a loss still works above the gate", ApplyChange(ref loss, -1000, 1), 99000);

            // DropNPCRemains: corpse 0xC0 + n with RNG(16) < 7, blood 0xD8 + n.
            ExpectBool("corpse: roll 6 drops", Session.CritterCombat.ShouldDropCorpse(6, 6), true);
            ExpectBool("corpse: roll 7 does not", Session.CritterCombat.ShouldDropCorpse(6, 7), false);
            ExpectBool("corpse: index 0 never drops", Session.CritterCombat.ShouldDropCorpse(0, 0), false);
            ExpectInt("corpse: index 6 is object 0xC6", UWCritterCombat.GetCorpseObjectId(6), 0xC6);
            ExpectInt("corpse: byte 0x0A 0x38 gives index 6", new UWObjectClassProperties.Critter { Row = RowWith(0x0A, 0x38) }.CorpseIndex, 6);
            ExpectInt("corpse: the owner carries the kind (build_corpse)", UWCritterCombat.GetCorpseOwner(0x4E), 0x0E);
            ExpectInt("blood: byte 8 0x28 gives object 217", UWCritterCombat.GetBloodObjectId(new UWObjectClassProperties.Critter { Row = RowWith(8, 0x28) }.BloodIndex), 217);
            ExpectInt("blood: index 0 gives none", UWCritterCombat.GetBloodObjectId(0), -1);
            ExpectInt("blood: GetRemainsObjectId agrees", UWObjectMechanics.GetRemainsObjectId(0xE8), 0xD8 + 7);
        }

        private static byte[] RowWith(int offset, byte value)
        {
            byte[] row = new byte[48];

            row[offset] = value;

            return row;
        }

        private bool RollsWithin(int baseDamage, int minimum, int maximum, int count)
        {
            for (int roll = 0; roll < count; roll++)
            {
                int value = Session.CritterCombat.RollDamage(baseDamage);

                if (value < minimum || value > maximum)
                    return false;
            }

            return true;
        }

        private bool MissileRollsWithin(int ammoDamage, int minimum, int maximum, int count)
        {
            for (int roll = 0; roll < count; roll++)
            {
                int value = Session.CritterCombat.RollMissileDamage(ammoDamage);

                if (value < minimum || value > maximum)
                    return false;
            }

            return true;
        }

        /// <summary>A character's experience state for the checks above.</summary>
        private static UWExperience.State MakeExperienceState(int experience, int level,
            int skillPoints, int skillPointsTotal)
        {
            return new UWExperience.State
            {
                Experience = experience,
                Level = level,
                SkillPoints = skillPoints,
                SkillPointsTotal = skillPointsTotal,
            };
        }

        /// <summary>Applies a change and returns the experience afterwards.</summary>
        private int ApplyChange(ref UWExperience.State state, int amount, int dungeonLevel)
        {
            Session.Experience.Change(ref state, amount, dungeonLevel);

            return state.Experience;
        }

        private bool ExperienceWithin(int baseExperience, int minimum, int maximum, int count)
        {
            for (int roll = 0; roll < count; roll++)
            {
                int value = Session.CritterCombat.GetKillExperience(baseExperience, false);

                if (value < minimum || value > maximum)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Spec 8.8: the player is row 63 of the creature table, and
        /// PlayerStatusUpdate_ovr133_784 (382211) fills it. Pinned here without data: the
        /// defence value of row byte 0x12 and the quality scaling of the armour bytes. The
        /// whole pass over a worn set is in CheckPlayerStatus, which needs OBJECTS.DAT.
        /// </summary>
        private void CheckPlayerAsDefender()
        {
            // Row byte 0x12 = PLAYER.DAT[0x22] + PLAYER.DAT[0x21 + var_6] / 2 (labels 86A-938).
            ExpectInt("defence: an empty hand is the Defence skill alone", UWPlayerCritterRow.GetDefence(30, 0), 30);
            ExpectInt("defence: skill 30 with a weapon skill of 25 is 42", UWPlayerCritterRow.GetDefence(30, 25), 42);
            ExpectInt("defence: the weapon skill is halved downwards", UWPlayerCritterRow.GetDefence(0, 7), 3);
            ExpectInt("defence: a weapon skill of 1 adds nothing", UWPlayerCritterRow.GetDefence(10, 1), 10);

            // In the original a reaper (item 119, attack 0
            // to-hit 18 and row byte 0x11 = 25, so an attack score of 18 + 12 = 30) NEVER
            // flashes the critical colour 0xB8 at a character with Defence skill 30.
            // A critical needs score - check + RNG(31) > 28, and the roll reaches 30,
            // so it is impossible from check >= score + 2 on. The skill alone leaves 2 of 31
            // rolls; half a weapon skill of 4 already closes it.
            const int ReaperAttackScore = 30;

            ExpectInt("reaper: the bare Defence skill leaves 2 critical rolls of 31",
                CountCriticalRolls(ReaperAttackScore, UWPlayerCritterRow.GetDefence(30, 0)), 2);
            ExpectInt("reaper: skill 30 plus unarmed 3 leaves 1 of 31",
                CountCriticalRolls(ReaperAttackScore, UWPlayerCritterRow.GetDefence(30, 3)), 1);
            ExpectInt("reaper: skill 30 plus unarmed 4 makes a critical impossible",
                CountCriticalRolls(ReaperAttackScore, UWPlayerCritterRow.GetDefence(30, 4)), 0);
            ExpectInt("reaper: skill 30 plus sword 25 makes a critical impossible",
                CountCriticalRolls(ReaperAttackScore, UWPlayerCritterRow.GetDefence(30, 25)), 0);
            // It still lands blows: with the check at 42 the roll has to reach 28 of 30, so
            // roughly one swing in ten gets through - and none of them as a critical.
            ExpectInt("reaper: skill 30 plus sword 25 still lets 3 of 31 rolls hit",
                CountHitRolls(ReaperAttackScore, UWPlayerCritterRow.GetDefence(30, 25)), 3);
            ExpectInt("reaper: against the bare skill 15 of 31 rolls hit",
                CountHitRolls(ReaperAttackScore, UWPlayerCritterRow.GetDefence(30, 0)), 15);

            // The armour bytes: ((table protection * quality) >> 6) + 1 per piece (ovr133_72D).
            // A full plate mail is 6 of 6, a worn one less, a ruined one still 1.
            ExpectInt("armour: plate mail (6) at full quality gives 6", UWPlayerCritterRow.ScaleArmourValue(6, 63), 6);
            ExpectInt("armour: the same at quality 40 gives 4", UWPlayerCritterRow.ScaleArmourValue(6, 40), 4);
            ExpectInt("armour: the same at quality 10 gives 1", UWPlayerCritterRow.ScaleArmourValue(6, 10), 1);
            ExpectInt("armour: a ruined piece still gives 1", UWPlayerCritterRow.ScaleArmourValue(6, 0), 1);
            ExpectInt("armour: a tower shield (3) at full quality gives 3", UWPlayerCritterRow.ScaleArmourValue(3, 63), 3);

            // Only 0x3B to 0x3F count as a shield in the off hand (labels 80E-840).
            ExpectBool("shield: 0x3B counts", UWPlayerCritterRow.IsShield(0x3B), true);
            ExpectBool("shield: 0x3F counts", UWPlayerCritterRow.IsShield(0x3F), true);
            ExpectBool("shield: 0x3A does not", UWPlayerCritterRow.IsShield(0x3A), false);
            ExpectBool("shield: a sword does not", UWPlayerCritterRow.IsShield(0x03), false);
        }

        /// <summary>How many of the 31 rolls of SkillCheck_seg037_32E6_C end as a critical hit -
        /// the red flash at the player.</summary>
        private int CountCriticalRolls(int attackScore, int defence)
        {
            int criticals = 0;

            for (int roll = 0; roll < UWCritterRules.SkillCheckRoll; roll++)
            {
                if (Session.SkillCheck.GetResult(Session.CritterCombat.GetHitScore(attackScore, 0, 0, defence, roll))
                    == UWSkillCheck.ResultEnum.CriticalSuccess)
                    criticals++;
            }

            return criticals;
        }

        /// <summary>How many of the 31 rolls land as a hit or a critical hit.</summary>
        private int CountHitRolls(int attackScore, int defence)
        {
            int hits = 0;

            for (int roll = 0; roll < UWCritterRules.SkillCheckRoll; roll++)
            {
                if (UWSkillCheck.IsSuccess(Session.SkillCheck.GetResult(
                    Session.CritterCombat.GetHitScore(attackScore, 0, 0, defence, roll))))
                    hits++;
            }

            return hits;
        }
    }
}
