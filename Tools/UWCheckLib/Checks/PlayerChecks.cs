using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The player's own rules read out of the disassembly one by one: the sound settings in the
    /// save, the impact, the hit volume, the manual attributes, the orb's mana and the stealth.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// Music and sound belong to the SAVE, not to the program: PLAYER.DAT 0xB5 carries
        /// both, bits 0-1 the sound effects and bits 2-3 the music, and the loading routine
        /// hands them straight to the two toggles (ovr133 labels 1A4-1C2, 380792-380822; the
        /// writing side is labels 8E-B9). In the original, switching the music off, saving and
        /// loading again leaves it off, while another save keeps what it was saved with.
        ///
        /// The writer flips the same two bit pairs and leaves the detail bits.
        /// </summary>
        private static void CheckSoundInTheSave()
        {
            Check.Group("Sound settings in the save");

            // 0x35 is what the original writes into a fresh save: 01 sound, 01 music, 11 detail.
            ExpectBool("sound in save: the fresh 0x35 has the sound on",
                ReadSetting(0x35).SoundOn, true);
            ExpectBool("sound in save: and the music on", ReadSetting(0x35).MusicOn, true);

            ExpectBool("sound in save: clearing bits 0-1 turns the sound off",
                ReadSetting(0x34).SoundOn, false);
            ExpectBool("sound in save: and leaves the music alone",
                ReadSetting(0x34).MusicOn, true);

            ExpectBool("sound in save: clearing bits 2-3 turns the music off",
                ReadSetting(0x31).MusicOn, false);
            ExpectBool("sound in save: and leaves the sound alone",
                ReadSetting(0x31).SoundOn, true);

            ExpectBool("sound in save: the detail bits do not reach either",
                ReadSetting(0x05).SoundOn && ReadSetting(0x05).MusicOn, true);

            UWPlayerFile written = ReadSetting(0x35);
            string bytes = string.Empty;

            foreach (bool sound in new[] { false, true })
            {
                foreach (bool music in new[] { false, true })
                {
                    written.WriteSoundAndMusic(sound, music);
                    bytes += written.Record[0xB5].ToString("X2") + " ";
                }
            }

            Check.Str("sound in save: written off/off, music, sound, both - the detail kept", bytes, "30 34 31 35 ");
        }

        /// <summary>A plain PLAYER.DAT block with nothing in it but the settings byte.</summary>
        private static UWPlayerFile ReadSetting(int value)
        {
            byte[] plain = new byte[320];

            plain[0xB5] = (byte)value;

            return UWPlayerRecordUw1.FromPlain(plain);
        }

        /// <summary>
        /// The impact block of ApplyPlayerMotion_seg008_90D (labels AF3 to B95). The wall impact
        /// is hard to provoke because it depends on the Acrobat skill.
        /// </summary>
        private void CheckImpact()
        {
            Check.Group("Impact");

            // A full run is 0x3AC of momentum, so three points - enough to be heard, one short
            // of hurting.
            int value = UWImpactRules.GetImpactValue(0x3AC, false);

            ExpectInt("impact: a full run is worth three", value, 3);
            ExpectBool("impact: which is heard", UWImpactRules.PlaysSound(value, false), true);
            ExpectBool("impact: but does not hurt", Session.ImpactRules.CausesDamage(value), false);
            ExpectInt("impact: at volume three times four less sixty",
                UWImpactRules.GetVolume(value), -48);

            ExpectInt("impact: falling doubles it", UWImpactRules.GetImpactValue(0x3AC, true), 6);
            ExpectBool("impact: and that hurts", Session.ImpactRules.CausesDamage(6), true);

            // Half a run is one point: silent on dry ground, a splash over water.
            ExpectInt("impact: half a run is worth one", UWImpactRules.GetImpactValue(0x1D6, false), 1);
            ExpectBool("impact: one is not heard on dry ground",
                UWImpactRules.PlaysSound(1, false), false);
            ExpectBool("impact: over water it is", UWImpactRules.PlaysSound(1, true), true);
            ExpectBool("impact: and nothing at all is still heard over water",
                UWImpactRules.PlaysSound(0, true), true);

            // THE ACROBAT SKILL is why the user could not provoke it. Henrietta carries 25 in
            // PLAYER.DAT 0x32 in all four saves.
            ExpectInt("impact: a failed check leaves the three whole",
                Session.ImpactRules.ApplyAcrobat(3, 25, false), 3);
            ExpectInt("impact: Henrietta's Acrobat 25 takes it to nothing",
                Session.ImpactRules.ApplyAcrobat(3, 25, true), 0);
            ExpectBool("impact: so she hears no wall",
                UWImpactRules.PlaysSound(Session.ImpactRules.ApplyAcrobat(3, 25, true), false), false);
            ExpectInt("impact: a beginner keeps it even on a passed check",
                Session.ImpactRules.ApplyAcrobat(3, 0, true), 3);
            ExpectInt("impact: Acrobat 30 takes everything",
                Session.ImpactRules.ApplyAcrobat(9, 30, true), 0);
            ExpectInt("impact: the check is rolled against twice the value",
                Session.ImpactRules.GetAcrobatTarget(3), 6);

            // THE JUMP IS THE ANCHOR of the fall: it takes off with 0x263 and comes down at the
            // same speed, so it must sound and must not hurt. That is what our conversion of a
            // fall speed into momentum is calibrated on.
            int jump = UWImpactRules.GetImpactValue(UWImpactRules.JumpMomentum, false);

            ExpectInt("impact: a jump on the spot is worth two", jump, 2);
            ExpectBool("impact: it is heard", UWImpactRules.PlaysSound(jump, false), true);
            ExpectBool("impact: and does not hurt", Session.ImpactRules.CausesDamage(jump), false);
            ExpectInt("impact: at volume minus fifty-two", UWImpactRules.GetVolume(jump), -52);
            ExpectBool("impact: a fall of twice that speed does hurt",
                Session.ImpactRules.CausesDamage(UWImpactRules.GetImpactValue(UWImpactRules.JumpMomentum * 2, false)), true);
        }

        /// <summary>
        /// The volume of the hit sound comes from the damage BEFORE the armour
        /// (AttackerAppliesFinalDamage_seg022_8A5: effect 3 or 4 at label 938, the armour only
        /// at labels A04-A10). The player's own blow and the creature's blows both use it.
        /// </summary>
        private void CheckHitVolume()
        {
            Check.Group("Hit volume");

            // Armour that swallows everything: no damage, but the sound still has a value.
            int before;
            int damage = Session.Combat.ComputeDamage(20, false, 30, 0, 128, 1000, out before);

            ExpectInt("hit volume: armour that swallows the blow leaves no damage", damage, 0);
            ExpectBool("hit volume: the sound is still loud", before > 0, true);

            // Without armour the two are the same.
            damage = Session.Combat.ComputeDamage(20, false, 30, 0, 128, 0, out before);

            ExpectInt("hit volume: without armour both are the same", damage, before);

            // With armour the difference is exactly the armour.
            damage = Session.Combat.ComputeDamage(40, false, 30, 0, 128, 3, out before);

            ExpectBool("hit volume: with armour the sound is louder than the damage by it",
                damage == 0 || before - damage == 3, true);

            // THE EYES (do_damage, COMBAT.C): fx = hp * 3 / avghit, at most 2, frame 3 - fx.
            ExpectInt("eyes: at the table average healthy", UWCombat.GetEyesGroup(30, 30), 0);
            ExpectInt("eyes: above it healthy too", UWCombat.GetEyesGroup(50, 30), 0);
            ExpectInt("eyes: 20 of 30 still healthy", UWCombat.GetEyesGroup(20, 30), 0);
            ExpectInt("eyes: 19 of 30 wounded", UWCombat.GetEyesGroup(19, 30), 1);
            ExpectInt("eyes: 9 of 30 critical", UWCombat.GetEyesGroup(9, 30), 2);
            ExpectInt("eyes: an average of 0 is always critical", UWCombat.GetEyesGroup(40, 0), 2);

            // THE EFFECT'S PART (do_damage hitloc &= 4 for an armour byte 0xFF).
            UWObjectClassProperties.Critter row = new UWObjectClassProperties.Critter { Row = new byte[0x30] };

            row.Row[1] = 0xFF;
            ExpectInt("effect part: a part with its own armour keeps its height", UWCritterCombat.GetEffectPart(row, 2), 2);
            ExpectInt("effect part: a blow on an 0xFF part splashes at the body", UWCritterCombat.GetEffectPart(row, 1), 0);
            ExpectInt("effect part: a missile on it at the missile's height", UWCritterCombat.GetEffectPart(row, 5), 4);

            // THE BLOW'S PROBE (resolve_attack) and pickloc against it.
            UWCritterCombat.GetBlowProbe(0, 30, 9, 1, out int probeBottom, out int probeTop);
            ExpectInt("probe: ninth 9 sits a whole body up", probeBottom, 30);
            ExpectInt("probe: reach 1 is 12 high", probeTop - probeBottom, 12);
            UWCritterCombat.GetBlowProbe(0, 30, 2, 2, out probeBottom, out probeTop);
            ExpectInt("probe: ninth 2 stays at the feet", probeBottom, 0);
            UWCritterCombat.GetBlowProbe(0, 30, 3, 2, out probeBottom, out probeTop);
            ExpectInt("probe: ninth 3 (right column) is a third up", probeBottom, 10);
            ExpectInt("pickloc: a probe middle above the top is the head",
                Session.ArmourProtection.PickBodyPart(0, 20, 16, 28), UWArmourProtection.PartHead);
            ExpectInt("pickloc: a probe middle below the feet is the legs",
                Session.ArmourProtection.PickBodyPart(10, 30, 0, 12), UWArmourProtection.PartLegs);

            // THE CONDITION WORD (LOOK.C): step 0 only at quality 0, class 3 from quality 1.
            ExpectInt("condition: quality 0 is step 0", UWCombat.GetConditionStringIndex(10, 0), 60);
            ExpectInt("condition: a torch of quality 1 is step 1", UWCombat.GetConditionStringIndex(10, 1), 61);
            ExpectInt("condition: a lantern of 21 is step 2", UWCombat.GetConditionStringIndex(10, 21), 62);
            ExpectInt("condition: class 3 at quality 1 is the top word", UWCombat.GetConditionStringIndex(0, 1, 3), 5);
            ExpectInt("condition: quality 63 is step 4", UWCombat.GetConditionStringIndex(1, 63), 10);
        }

        /// <summary>The player deals a fighter's 12 bonus points himself (Str 20, Dex 16, Int 12):
        /// never below the class value, never above 30, done only with none left.</summary>
        private void CheckManualAttributes(DataImport data)
        {
            UWCharacterGeneration generation = new UWCharacterGeneration(data.GameData.Texts, data.GameData.MiscDataFiles, Session);

            if (!generation.IsLoaded)
            {
                Fail("manual attributes", "character creation data not loaded");
                return;
            }

            generation.ManualAttributes = true;
            generation.Begin();
            generation.Choose(0);
            generation.Choose(0);
            generation.Choose(0);

            ExpectBool("manual attributes: stage after the class", generation.CurrentStage == UWCharacterGeneration.Stage.Attributes, true);
            ExpectInt("manual attributes: points", generation.BonusPointsLeft, 12);

            generation.Choose(6);
            ExpectBool("manual attributes: no done with points left", generation.CurrentStage == UWCharacterGeneration.Stage.Attributes, true);

            generation.Choose(1);
            ExpectInt("manual attributes: not below the class value", generation.Strength, 20);

            for (int at = 0; at < 11; at++)
                generation.Choose(0);

            ExpectInt("manual attributes: capped at 30", generation.Strength, 30);
            ExpectInt("manual attributes: points after the cap", generation.BonusPointsLeft, 2);

            generation.Choose(1);
            generation.Choose(4);
            generation.Choose(4);
            generation.Choose(4);

            ExpectInt("manual attributes: strength given back", generation.Strength, 29);
            ExpectInt("manual attributes: intelligence", generation.Intelligence, 15);
            ExpectInt("manual attributes: none left", generation.BonusPointsLeft, 0);

            generation.Choose(6);
            ExpectBool("manual attributes: on to the skills", generation.CurrentStage == UWCharacterGeneration.Stage.Skill, true);
        }

        /// <summary>ovr143_95: a Mana gain in Tybal's lair goes into the orb's backup, the flask stays
        /// "0 of 0"; elsewhere, or with the orb broken, into the maximum. The maximum is recomputed
        /// by the shrine's player_compute (RecomputeMaxima), not by the raise itself.</summary>
        private void CheckOrbManaAside()
        {
            bool wasDestroyed = Session.Story.OrbDestroyed;
            int wasBackup = Session.Story.OrbManaBackup;
            int manaSkill = (int)UWSkill.Mana + 2;

            UWPlayerVitals.StartValues start = UWPlayerVitals.StartValues.Default;

            start.Intelligence = 24;
            start.ManaSkill = 5;

            FakeVitalsHost host = new FakeVitalsHost { DungeonLevelIndex = UWTybalOrbRules.LairLevelIndex };
            UWPlayerVitals vitals = new UWPlayerVitals(host, Session);

            vitals.Initialise(null, start);
            Session.Story.OrbDestroyed = false;
            Session.Story.OrbManaBackup = 18;
            vitals.SetMana(0, 0);

            ExpectBool("orb mana: a Mana gain in the lair", vitals.Skills.TryIncreaseSkill(manaSkill), true);
            vitals.RecomputeMaxima();
            ExpectInt("orb mana: the maximum stays 0", (int)vitals.MaxMana, 0);
            ExpectInt("orb mana: the backup holds the new maximum",
                Session.Story.OrbManaBackup, UWExperience.GetMaximumMana(vitals.Skills.GetSkill(UWSkill.Mana), 24));

            host.DungeonLevelIndex = UWTybalOrbRules.LairLevelIndex - 1;
            vitals.Skills.TryIncreaseSkill(manaSkill);
            vitals.RecomputeMaxima();
            ExpectInt("orb mana: elsewhere the maximum",
                (int)vitals.MaxMana, UWExperience.GetMaximumMana(vitals.Skills.GetSkill(UWSkill.Mana), 24));

            // Leaving the lair: the maximum from the backup, a quarter of it as current mana.
            host.DungeonLevelIndex = UWTybalOrbRules.LairLevelIndex;
            vitals.SetMana(0, 0);
            Session.Story.OrbManaBackup = 17;
            Session.TybalOrbRules.OnLevelChange(vitals, UWTybalOrbRules.LairLevelIndex, UWTybalOrbRules.LairLevelIndex - 1);
            ExpectInt("orb mana: leaving the lair, the maximum back", (int)vitals.MaxMana, 17);
            ExpectInt("orb mana: leaving the lair, a quarter as current", (int)vitals.CurrentMana, 4);

            Session.Story.OrbDestroyed = wasDestroyed;
            Session.Story.OrbManaBackup = wasBackup;
        }

        /// <summary>
        /// The stealth check: the three class-3 spells Stealth, Conceal and
        /// Invisibility become bits 1 to 3 of one accumulator (Class3_Bonuses_ovr133_38E,
        /// label 3BD: 1 shifted by minor class minus one), and the first loop of
        /// ApplyDefenceStealthBonuses_ovr133_65D turns them into the two bases that
        /// ApplyPlayerSneakScore_seg034_2F89_898 writes into the player's row byte 0x1D.
        /// The names come from string block 6 at 16 * major + minor + 1 - 51 Stealth,
        /// 52 Conceal, 53 Invisibilty.
        /// </summary>
        private void CheckStealth(DataImport data)
        {
            Check.Group("Stealth");

            // The bits themselves, the way the class-3 branch builds them.
            List<UWActiveSpellEffect> spells = new List<UWActiveSpellEffect>();
            UWArmourProtection.Status status = new UWArmourProtection.Status();

            spells.Add(new UWActiveSpellEffect { MajorClass = 3, MinorClass = 2, Stability = 1 });
            Session.ArmourProtection.Compute(null, data, spells, status);
            ExpectInt("stealth: the Stealth spell sets bit 1", status.StealthBonus,
                UWArmourProtection.StealthNoiseBit);

            spells.Clear();
            spells.Add(new UWActiveSpellEffect { MajorClass = 3, MinorClass = 3, Stability = 1 });
            Session.ArmourProtection.Compute(null, data, spells, status);
            ExpectInt("stealth: Conceal sets bit 2", status.StealthBonus,
                UWArmourProtection.ConcealVisibilityBit);

            spells.Clear();
            spells.Add(new UWActiveSpellEffect { MajorClass = 3, MinorClass = 4, Stability = 1 });
            Session.ArmourProtection.Compute(null, data, spells, status);
            ExpectInt("stealth: Invisibility sets bit 3", status.StealthBonus,
                UWArmourProtection.InvisibilityBit);

            // Minor class 1 is Curse, not a stealth bonus - the loop skips bit 0.
            spells.Clear();
            spells.Add(new UWActiveSpellEffect { MajorClass = 3, MinorClass = 1, Stability = 1 });
            Session.ArmourProtection.Compute(null, data, spells, status);
            ExpectInt("stealth: minor class 1 is no stealth bonus", status.StealthBonus, 0);

            // The noise half: bit 1 takes 0x10 off, everything else leaves the base alone.
            ExpectInt("stealth: without a spell the noise base stands",
                UWArmourProtection.ApplyToNoise(13, 0), 13);
            ExpectInt("stealth: Stealth takes the noise base to zero",
                UWArmourProtection.ApplyToNoise(13, UWArmourProtection.StealthNoiseBit), 0);
            ExpectInt("stealth: Conceal does not touch the noise",
                UWArmourProtection.ApplyToNoise(13, UWArmourProtection.ConcealVisibilityBit), 13);

            // The visibility half: Conceal five, Invisibility everything, together still zero.
            ExpectInt("stealth: without a spell the visibility base stands",
                UWArmourProtection.ApplyToVisibility(15, 0), 15);
            ExpectInt("stealth: Conceal takes five off",
                UWArmourProtection.ApplyToVisibility(15, UWArmourProtection.ConcealVisibilityBit), 10);
            ExpectInt("stealth: Conceal never goes below zero",
                UWArmourProtection.ApplyToVisibility(3, UWArmourProtection.ConcealVisibilityBit), 0);
            ExpectInt("stealth: Invisibility takes all of it",
                UWArmourProtection.ApplyToVisibility(15, UWArmourProtection.InvisibilityBit), 0);
            ExpectInt("stealth: both together are still zero",
                UWArmourProtection.ApplyToVisibility(15,
                    UWArmourProtection.ConcealVisibilityBit | UWArmourProtection.InvisibilityBit), 0);

            // The movement summand, an integer division of ten over the forward speed.
            ExpectInt("stealth: standing adds nothing", UWPlayerNoise.GetMovingNoise(Session.Rules, 0f), 0);
            ExpectInt("stealth: half speed adds five", UWPlayerNoise.GetMovingNoise(Session.Rules, 0.5f), 5);
            ExpectInt("stealth: a full run adds ten", UWPlayerNoise.GetMovingNoise(Session.Rules, 1f), 10);
            ExpectInt("stealth: a creeping step adds nothing yet", UWPlayerNoise.GetMovingNoise(Session.Rules, 0.09f), 0);

            // Which is why Stealth does not silence a running player: base 0, plus ten, minus five.
            ExpectInt("stealth: a runner under Stealth is still heard at five",
                UWArmourProtection.ApplyToNoise(13, UWArmourProtection.StealthNoiseBit)
                    + UWPlayerNoise.GetMovingNoise(Session.Rules, 1f) - UWCritterRules.PlayerNoiseMovingOffset, 5);
            ExpectInt("stealth: at half speed he is silent",
                Math.Max(0, UWArmourProtection.ApplyToNoise(13, UWArmourProtection.StealthNoiseBit)
                    + UWPlayerNoise.GetMovingNoise(Session.Rules, 0.5f) - UWCritterRules.PlayerNoiseMovingOffset), 0);
        }
    }
}
