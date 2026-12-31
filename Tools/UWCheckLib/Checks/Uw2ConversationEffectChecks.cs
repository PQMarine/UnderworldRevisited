using System.Collections.Generic;
using System.Linq;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S CONVERSATION EFFECTS ON THE PLAYER: x_skills' values, the advance by a skill point
    /// (grant_skill_advance and get_skill, uw2 game/SKILLS.C:152-216), skill_rng, babl_hack 10's signet ring and
    /// babl_hack 7's charges (uw2 conv/BABLHACK.C).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckUw2ConversationEffects()
        {
            Check.Group("UW2 conversation effects: x_skills, grant_skill_advance, the signet ring, a wand's charges");

            // x_skills' values: the trainers' 10001, get_skill's 10000, a set up to 30, the data's 9999 a read.
            string calls = string.Join(" ", new[] { 10001, 10000, 30, 0, 31, 9999, -1 }
                .Select(value => UWConversationRulesUw2.SkillCall(value).ToString()));
            Check.Str("x_skills: above 10000 a point, 10000 get_skill, 0..30 set, else read", calls,
                "AdvanceByPoint RaiseWithoutPoint Set Set Read Read Read");

            // skill_rng: the second game's ranges, the first game's beside them.
            Check.Str("skill_rng: Strength 25, Dexterity 30, Intelligence 15 (the first game's 25 40 10)",
                string.Join(" ", UWGameProfiles.Uw2.CreateOriginalRules().Experience.SkillRaise.ChanceRange) + " / "
                + string.Join(" ", UWGameProfiles.Uw1.CreateOriginalRules().Experience.SkillRaise.ChanceRange), "25 30 15 / 25 40 10");

            // The signet ring on either hand; another ring or none is not it.
            UWObject signet = new UWObject(UWConversationRulesUw2.GuardianSignetRing);
            UWObject other = new UWObject(UWConversationRulesUw2.GuardianSignetRing + 1);
            Check.Str("babl_hack 10: the Guardian's signet ring on the right, the left, another ring, none",
                UWConversationRulesUw2.WearsSignetRing(signet, null) + " " + UWConversationRulesUw2.WearsSignetRing(other, signet) + " "
                + UWConversationRulesUw2.WearsSignetRing(other, null) + " " + UWConversationRulesUw2.WearsSignetRing(null, null),
                "True True False False");

            // Merzan's recharge: useNSpellCharges(wand, -5) adds five, a full wand stops at 63; a wand without its spell gives 0.
            UWObject spell = new UWObject(UWEnchantSpellRulesUw2.SpellObjectId) { Quality = 2, Quantity = 17, Flags = 0x4 };
            UWObject wand = new UWObject(UWCarriedSpellRulesUw2.FirstWand) { Quantity = 1 };
            wand.SetContents(new List<UWObject> { spell });
            int left = Session.ConversationRulesUw2.ChangeCharges(wand, -5);
            string afterFive = left + ":" + spell.Quality;
            spell.Quality = 60;
            Session.ConversationRulesUw2.ChangeCharges(wand, -5);
            UWObject empty = new UWObject(UWCarriedSpellRulesUw2.FirstWand) { Quantity = 1 };
            empty.SetContents(new List<UWObject>());
            Check.Str("babl_hack 7: -5 gives five charges, at most 63, nothing without the spell",
                afterFive + " " + spell.Quality + " " + Session.ConversationRulesUw2.ChangeCharges(empty, -5), "7:7 63 0");

            CheckUw2SkillAdvance();
        }

        /// <summary>grant_skill_advance with scripted rolls: one skill (get_skill's +1 and the chance point), the cap at 30,
        /// the cap at twice the attribute, and the magic group (mana while below 8 on a roll with bit 2, then a random one
        /// of the three) with player_compute's mana afterwards.</summary>
        private void CheckUw2SkillAdvance()
        {
            UWPlayerVitals.StartValues start = UWPlayerVitals.StartValues.Default;

            start.Strength = 20;
            start.Dexterity = 15;
            start.Intelligence = 24;
            start.ManaSkill = 5;
            start.CastingSkill = 4;

            ScriptedAreaRandom random = new ScriptedAreaRandom(0, 2, 0, 2, 30);
            Session.Random.Use(random);

            try
            {
                UWPlayerVitals vitals = new UWPlayerVitals(new FakeVitalsHost(), Session);
                vitals.Initialise(null, start);

                // Attack 5, Strength 20: +1, no half point for Strength, the chance point on roll 0 (0 < 20 - 6).
                vitals.Skills.SetSkillByNumber(UWPlayerSkills.AttackSkillNumber, 5);
                bool attack = vitals.Skills.GrantSkillAdvance(UWPlayerSkills.AttackSkillNumber);
                string attackText = attack + ":" + vitals.Skills.GetSkillByNumber(UWPlayerSkills.AttackSkillNumber);

                // At 30 nothing rises (no roll drawn).
                vitals.Skills.SetSkillByNumber(UWPlayerSkills.DefenceSkillNumber, 30);
                string capped = vitals.Skills.GrantSkillAdvance(UWPlayerSkills.DefenceSkillNumber) + ":" + vitals.Skills.GetSkillByNumber(UWPlayerSkills.DefenceSkillNumber);

                // The magic group: roll 2 picks mana (5 -> 6, the half point -> 7, roll 0 the chance point -> 8); mana is 8
                // now, so the second try rolls among the three: 2 is casting (4 -> 5, half point -> 6, roll 30 no point).
                bool magic = vitals.Skills.GrantSkillAdvance(UWPlayerSkills.MagicSkillGroup);
                string magicText = magic + ":" + vitals.Skills.GetSkillByNumber(UWPlayerSkills.ManaSkillNumber) + ":"
                    + vitals.Skills.GetSkillByNumber(UWPlayerSkills.ManaSkillNumber + 2) + ":" + vitals.MaxMana;

                Check.Str("grant_skill_advance: attack 5 -> 7, defence at 30 stays, the magic group mana 5 -> 8 and casting 4 -> 6, mana (8 + 1) * 24 / 8",
                    attackText + " " + capped + " " + magicText, "True:7 False:30 True:8:6:27");

                // Twice the attribute is the other cap: Strength 4, attack 9.
                UWPlayerVitals.StartValues weak = start;
                weak.Strength = 4;
                UWPlayerVitals weakVitals = new UWPlayerVitals(new FakeVitalsHost(), Session);
                weakVitals.Initialise(null, weak);
                weakVitals.Skills.SetSkillByNumber(UWPlayerSkills.AttackSkillNumber, 9);
                Check.Str("get_skill: nothing above twice the attribute (Strength 4, attack 9)",
                    weakVitals.Skills.GrantSkillAdvance(UWPlayerSkills.AttackSkillNumber) + ":" + weakVitals.Skills.GetSkillByNumber(UWPlayerSkills.AttackSkillNumber),
                    "False:9");
            }
            finally
            {
                Session.Random.Use(null);
            }
        }
    }
}
