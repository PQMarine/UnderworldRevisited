using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>The help's STATS tab - see OnFlow.</summary>
    public sealed class UWHelpStatsTab : UWHelpTab
    {
        public override UWHelpTabId Id => UWHelpTabId.Stats;

        public override string TitleId => "help.tab.stats";

        /// <summary>The panel with the values the original never shows as numbers - closed until
        /// asked for.</summary>
        private bool _showHiddenStats;

        /// <summary>What the tab shows of the character (UWCharacterSheet, readable).</summary>
        private readonly UWCharacterSheet _sheet = new UWCharacterSheet(UWCharacterSheet.SpellingEnum.Readable);

        /// <summary>The list being drawn, in either form (IUWHelpFlow).</summary>
        private IUWHelpFlow _flow;

        /// <summary>
        /// THE STATS TAB: what the character panel shows, in readable type and all twenty skills at
        /// once, live while the help is open. Below it, folded away, the values the game keeps but only
        /// hints at: food, fatigue, poison, the unspent skill points, the exact experience and the next
        /// level's threshold, the load.
        ///
        /// THE SECOND GAME: the player's numbers run in UWVitalsUw2 and the things in its screen; the
        /// UWCharacter and the UWGameUI of that scene stand idle. Its worn magic is listed as the
        /// first game's (DrawWornMagic).
        /// </summary>
        protected override void OnFlow(IUWHelpFlow flow)
        {
            _flow = flow;

            UWHelpFacts game = Scene.Session.Game.Facts.Help;
            UWPlayerVitals vitals = Vitals();
            DataImport data = Data();

            if (vitals == null || data == null)
            {
                _flow.Line(UWText.T("help.stats.title"), UWHelpLookEnum.Heading);
                _flow.Line(UWText.T("help.stats.no_character"), UWHelpLookEnum.Dim);

                return;
            }

            UWPlayerFile player = Scene.Session.PlayerState.Record.File;

            // What the panel shows, readable (UWCharacterSheet: title case, "a / b").
            UWCharacterSheet sheet = _sheet.Bind(Scene.Session.Texts, player, vitals, data.GameData.Profile.Game);

            _flow.Line(sheet.Name, UWHelpLookEnum.Heading);
            _flow.Line(sheet.LevelWithClass, UWHelpLookEnum.Text);

            string condition = Scene.Session.StatusReport.ConditionLine();

            if (!string.IsNullOrEmpty(condition))
                _flow.Line(condition.Trim(), UWHelpLookEnum.Dim);

            _flow.Space(10f);
            _flow.Line(UWText.T("help.stats.attributes"), UWHelpLookEnum.SubHeading);

            for (int row = 0; row < UWCharacterSheet.ValueCount; row++)
                StatRow(UWCharacterSheet.ValueLabel(row), sheet.Value(row));


            int carried = -1;
            UWInventoryModel inventory = Scene.Session.PlayerState.Inventory;

            if (inventory != null)
            {
                carried = inventory.GetCarriedTenthStones();

                // What the circle below the paper doll shows: the capacity left, in whole stones.
                StatRow(UWText.T("help.stats.can_carry"), UWText.F("help.stats.stones", UWInventoryWeight.RemainingStones(player != null ? player.MaxWeight : 0, carried)));
            }

            _flow.Space(10f);
            _flow.Line(UWText.T("help.stats.skills"), UWHelpLookEnum.SubHeading);

            // THE SECOND GAME'S PANEL SHOWS THE UNSPENT POINTS as the first row of its skill list (uw2 ui/STATS.C sp_skill:
            // "Skill Pt" at the list's top); the first game's keeps them hidden.
            if (game.SkillPointsInSkillList)
                SkillPointRows(vitals);

            // Attack and Defense first, then the eighteen skills - the order of the panel's list
            // (UWCharacterSheet.TryGetSkill).
            for (int entry = 0; entry < UWCharacterSheet.SkillEntries; entry++)
            {
                sheet.TryGetSkill(entry, out string name, out string value);
                StatRow(name, value);
            }

            _flow.Space(16f);

            if (_flow.Fold(_showHiddenStats ? UWText.T("help.stats.hide_hidden") : UWText.T("help.stats.show_hidden")))
                _showHiddenStats = !_showHiddenStats;

            if (!_showHiddenStats)
                return;

            _flow.Space(10f);
            _flow.Line(UWText.T("help.stats.hidden_intro"), UWHelpLookEnum.Dim);
            _flow.Space(4f);

            StatRow(UWText.T("help.stats.food"), vitals.Needs.Hunger + " / " + UWPlayerNeeds.FullHunger);
            _flow.Line(UWText.T("help.stats.food_note"), UWHelpLookEnum.Dim);
            StatRow(UWText.T("help.stats.fatigue"), vitals.Needs.Fatigue + " / 255");
            _flow.Line(UWText.T("help.stats.fatigue_note"), UWHelpLookEnum.Dim);
            StatRow(UWText.T("help.stats.poison"), vitals.Poison + " / 15");
            StatRow(UWText.T("help.stats.hallucination"), vitals.Needs.Hallucination + " / " + UWPlayerNeeds.MaxHallucination
                + HallucinationEffectText());
            _flow.Line(UWText.T("help.stats.hallucination_note"),
                UWHelpLookEnum.Dim);
            if (!game.SkillPointsInSkillList)
                SkillPointRows(vitals);

            StatRow(UWText.T("help.stats.experience"), Tenths(vitals.Skills.Experience));

            int next = Scene.Session.Experience.GetNextLevelExperience(vitals.Skills.Level);

            // THE SECOND GAME'S LEVELS STOP WHEN THE EXPERIENCE PASSES THE CAP (uw2 game/SKILLCHK.C player_get_exp: it
            // returns before the level count once exp > 0x17700, UWPlayerVariantUw2.ExperienceGate), while the experience
            // goes on growing - a character past it below level 16 stays where he is (level 15 at 12937.8 shows
            // "9600 (0.0 to go)"). The first game stops the experience itself there.
            if (game.LevelsStopAtExperienceCap && next >= 0 && vitals.Skills.Experience > Scene.Session.Rules.Experience.AwardCap)
                StatRow(UWText.T("help.stats.next_level"), UWText.F("help.stats.next_level_capped",
                    Scene.Session.Rules.Experience.AwardCap / 10));
            else if (next < 0)
                StatRow(UWText.T("help.stats.next_level"), UWText.T("help.stats.next_level_none"));
            else
                StatRow(UWText.T("help.stats.next_level_at"), UWText.F("help.stats.next_level_value", next / 10,
                    Tenths(Mathf.Max(0, next - vitals.Skills.Experience))));

            if (carried >= 0 && player != null)
                StatRow(UWText.T("help.stats.load"), UWText.F("help.stats.load_value", Tenths(carried), Tenths(player.MaxWeight)));

            DrawWornMagic(data, inventory, game.HasDragonSkinBoots);
        }

        /// <summary>The unspent skill points and where they come from: one every PerSkillPoint of the experience (in
        /// tenths, as the experience is shown: 300 in the first game, 150 in the second) and one a level; spent at a
        /// shrine in the first game, by a trainer in the second (grant_skill_advance, conv/BABLHACK.C).</summary>
        private void SkillPointRows(UWPlayerVitals vitals)
        {
            StatRow(UWText.T("help.stats.skill_points"), vitals.Skills.SkillPoints.ToString());
            _flow.Line(UWText.F(Scene.Session.Game.Facts.Help.SkillPointsNoteId,
                Scene.Session.Rules.Experience.PerSkillPoint / 10), UWHelpLookEnum.Dim);
        }

        /// <summary>The live numbers of the game in force, null before they run.</summary>
        private UWPlayerVitals Vitals()
        {
            return Scene.Session.PlayerState.Vitals;
        }

        /// <summary>The worn equipment's own effects, without cast spells - see DrawWornMagic.</summary>
        private readonly UWArmourProtection.Status _wornStatus = new UWArmourProtection.Status();

        /// <summary>
        /// WHAT THE WORN MAGIC DOES: the effect of the equipped magic items, in the hidden values.
        /// First every enchanted item on the paper doll with the name
        /// of its enchantment - whether identified or not -, then the sum of them as the status pass
        /// counts it (UWArmourProtection.Compute without the active spells): only the five armour
        /// pieces, the two rings and a shield cast theirs; a weapon's acts only when it strikes.
        /// THE SECOND GAME TOO: its status pass is the same UWArmourProtection.Compute over its
        /// inventory (UWVitalsUw2.RefreshStatus); only the dragon skin boots stay the first game's (0x2F is the second
        /// game's swamp boots, which nothing reads). A wand or other charged thing in a hand is cast on use, not worn,
        /// and stays out of the list (its look names the spell and charges).
        /// </summary>
        private void DrawWornMagic(DataImport data, UWInventoryModel inventory, bool dragonBoots)
        {
            _flow.Space(10f);
            _flow.Line(UWText.T("help.stats.worn_magic"), UWHelpLookEnum.SubHeading);

            if (inventory == null)
            {
                _flow.Line(UWText.T("help.stats.no_inventory"), UWHelpLookEnum.Dim);
                return;
            }

            bool leftHanded = inventory.IsLeftHanded;
            UWArmorItemMap.BodySlot weaponSlot = UWArmourProtection.GetWeaponSlot(leftHanded);
            UWArmorItemMap.BodySlot shieldSlot = UWArmourProtection.GetShieldSlot(leftHanded);
            bool any = false;

            foreach (UWArmorItemMap.BodySlot slot in s_wornMagicSlots)
            {
                UWObject item = inventory.GetEquipped(slot);

                if (item == null)
                    continue;

                UWEnchantment.Result enchantment = UWEnchantment.Get(item, data.GameData.Strings);

                if (!enchantment.HasEnchantment || enchantment.Charges >= 0)
                    continue;

                string effect = enchantment.IsCursed ? UWText.T("help.stats.curse") : enchantment.Name;

                if (slot == weaponSlot)
                    effect = UWText.F("help.stats.when_striking", effect);
                else if (slot == shieldSlot && !UWPlayerCritterRow.IsWornInShieldHand(item.ID))
                    effect = UWText.F("help.stats.not_in_effect", effect);

                // The slot alone, not the item's name - it saves the room.
                StatRow(SlotName(slot, weaponSlot, shieldSlot), effect);
                any = true;
            }

            if (!any)
            {
                _flow.Line(UWText.T("help.stats.nothing_enchanted"), UWHelpLookEnum.Dim);
                return;
            }

            Scene.Session.ArmourProtection.Compute(inventory, data, null, _wornStatus);

            _flow.Space(6f);
            _flow.Line(UWText.T("help.stats.together"), UWHelpLookEnum.Dim);

            int[] protection = _wornStatus.Protection;

            if (protection[UWArmourProtection.PartBody] + protection[UWArmourProtection.PartHands]
                + protection[UWArmourProtection.PartLegs] + protection[UWArmourProtection.PartHead] > 0)
                StatRow(UWText.T("help.stats.protection"), UWText.F("help.stats.protection_value",
                    protection[UWArmourProtection.PartHead], protection[UWArmourProtection.PartBody],
                    protection[UWArmourProtection.PartHands], protection[UWArmourProtection.PartLegs]));

            if (_wornStatus.DamageResistance > 0)
                StatRow(UWText.T("help.stats.resistance"), SpellName(data, ResistanceClass, _wornStatus.DamageResistance));

            if (_wornStatus.Brightness > 0)
                StatRow(UWText.T("help.stats.light"), SpellName(data, LightClass, _wornStatus.Brightness));

            BitRow(data, UWText.T("help.stats.movement"), MotionClass, 1, 5, _wornStatus.MotionAbilities, minor => 1 << (minor - 1));
            BitRow(data, UWText.T("help.stats.stealth"), BonusClass, 2, 4, _wornStatus.StealthBonus, minor => 1 << (minor - 1));
            BitRow(data, UWText.T("help.stats.immunity"), BonusClass, 5, 9, _wornStatus.DamageTypeProof, minor => s_proofBitOfMinor[minor - 5]);
            BitRow(data, UWText.T("help.stats.regeneration"), UWWornRegeneration.MajorClass, 0xE, 0xF, _wornStatus.RegenerationBits,
                minor => UWWornRegeneration.GetBits(UWWornRegeneration.MajorClass, minor));

            if (_wornStatus.CurseDice > 0)
                StatRow(UWText.T("help.stats.curse"), UWText.F("help.stats.curse_value", _wornStatus.CurseDice));

            if (_wornStatus.HasMazeNavigation)
                StatRow(UWText.T("help.stats.maze"), UWText.T("help.stats.maze_value"));

            if (_wornStatus.HasDragonSkinBoots && dragonBoots)
                StatRow(UWText.T("help.stats.dragon_boots"), UWText.T("help.stats.dragon_boots_value"));
        }

        /// <summary>The slots that can carry worn magic: the five armour pieces, the rings and the
        /// two front hands.</summary>
        private static readonly UWArmorItemMap.BodySlot[] s_wornMagicSlots =
        {
            UWArmorItemMap.BodySlot.Helmet, UWArmorItemMap.BodySlot.Chest, UWArmorItemMap.BodySlot.Gloves,
            UWArmorItemMap.BodySlot.Legs, UWArmorItemMap.BodySlot.Boots, UWArmorItemMap.BodySlot.LeftRing,
            UWArmorItemMap.BodySlot.RightRing, UWArmorItemMap.BodySlot.RightHandSlot, UWArmorItemMap.BodySlot.LeftHandSlot
        };

        // The enchantment classes the summary names (UWArmourProtection.ApplyEnchantment).
        private const int LightClass = 0;

        private const int MotionClass = 1;

        private const int ResistanceClass = 2;

        private const int BonusClass = 3;

        /// <summary>The immunities' bits, minor class 5 to 9 (UWArmourProtection.s_proofBits).</summary>
        private static readonly int[] s_proofBitOfMinor = { 0x40, 0x08, 0x10, 0x01, 0x02 };

        /// <summary>One row naming every enchantment of a class whose bit is set.</summary>
        private void BitRow(DataImport data, string label, int major, int firstMinor, int lastMinor,
            int bits, System.Func<int, int> bitOf)
        {
            List<string> names = new List<string>();

            for (int minor = firstMinor; minor <= lastMinor; minor++)
            {
                if ((bits & bitOf(minor)) != 0)
                    names.Add(SpellName(data, major, minor));
            }

            if (names.Count > 0)
                StatRow(label, string.Join(", ", names));
        }

        /// <summary>A spell name from string block 6, (major &lt;&lt; 4) | minor plus the project's one.</summary>
        private static string SpellName(DataImport data, int major, int minor)
        {
            try
            {
                return data.GameData.Strings.Blocks[UWEnchantment.SpellStringBlock].Strings[((major << 4) | minor) + 1].Trim();
            }
            catch
            {
                return "?";
            }
        }

        private static string SlotName(UWArmorItemMap.BodySlot slot, UWArmorItemMap.BodySlot weaponSlot,
            UWArmorItemMap.BodySlot shieldSlot)
        {
            if (slot == weaponSlot)
                return UWText.T("help.stats.slot.weapon_hand");

            if (slot == shieldSlot)
                return UWText.T("help.stats.slot.shield_hand");

            switch (slot)
            {
                case UWArmorItemMap.BodySlot.LeftRing: return UWText.T("help.stats.slot.left_ring");
                case UWArmorItemMap.BodySlot.RightRing: return UWText.T("help.stats.slot.right_ring");
                case UWArmorItemMap.BodySlot.Helmet: return UWText.T("help.stats.slot.helmet");
                case UWArmorItemMap.BodySlot.Chest: return UWText.T("help.stats.slot.chest");
                case UWArmorItemMap.BodySlot.Gloves: return UWText.T("help.stats.slot.gloves");
                case UWArmorItemMap.BodySlot.Legs: return UWText.T("help.stats.slot.legs");
                case UWArmorItemMap.BodySlot.Boots: return UWText.T("help.stats.slot.boots");
                default: return slot.ToString();
            }
        }

        /// <summary>Which of the three pictures the hallucination shows (UWHallucinationState), or
        /// nothing while none runs.</summary>
        private string HallucinationEffectText()
        {
            UWRenderPathHost paths = Scene.RenderPaths;

            if (paths == null)
                return string.Empty;

            switch (paths.HallucinationEffect)
            {
                case UWDataImport.UWData.UWHallucinationState.ScrambleEffect:
                    return ", " + UWText.T("help.stats.hallucination.scrambled");

                case UWDataImport.UWData.UWHallucinationState.PaletteEffect:
                    return ", " + UWText.F("help.stats.hallucination.palette", paths.HallucinationPalette);

                case UWDataImport.UWData.UWHallucinationState.LightTableEffect:
                    return ", " + UWText.T("help.stats.hallucination.light_table");

                default:
                    return string.Empty;
            }
        }

        /// <summary>A label on the left, its value on the right (IUWHelpFlow.StatRow; the drawing is
        /// UWHelpKitFlow's).</summary>
        private void StatRow(string label, string value)
        {
            _flow.StatRow(label, value);
        }

        /// <summary>A value kept in tenths, with its decimal place.</summary>
        private static string Tenths(int tenths)
        {
            return (tenths / 10) + "." + Mathf.Abs(tenths % 10);
        }
    }
}
