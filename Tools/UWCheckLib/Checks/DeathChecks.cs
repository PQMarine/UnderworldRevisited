using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Death as an event. Pinned: the vitals raise Died once, on the
    /// crossing to zero, from a hit, the Void's drain or a conversation's hit points, never from a
    /// backfire; UWDeathRules decides as player_is_dead (SKILLS.C) and restores as do_resurrect.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckDeath()
        {
            Check.Group("Death (UWPlayerVitals.Died, UWDeathRules - cleanup step 4.3)");

            List<string> told = new List<string>();
            UWPlayerVitals vitals = PipelineVitals(new FakeVitalsHost(), told);
            int deaths = 0;

            vitals.Died += () => { deaths++; told.Add("died"); };

            Session.DamagePipeline.Apply(vitals, UWDamageRequest.Lava(29));
            ExpectInt("death: 29 of 30 is no death", deaths, 0);

            UWDamageOutcome outcome = Session.DamagePipeline.Apply(vitals, UWDamageRequest.PoisonTick(5, 0));
            ExpectBool("death: the crossing raises Died once, and the outcome says so", deaths == 1 && outcome.Died, true);
            ExpectInt("death: after the flasks were told, before the word to the host",
                IndexOfSequence(told, "vitals", "died", "damaged PoisonTick landed"), 0);

            Session.DamagePipeline.Apply(vitals, UWDamageRequest.Lava(3));
            ExpectInt("death: more damage at zero is no second death", deaths, 1);

            vitals.ApplyConversationValues(vitals.Needs.Hunger, UWDeathRules.SparedVitality, 0, 0);
            ExpectInt("death: spared, four hit points", (int)vitals.CurrentHP, 4);

            Session.DamagePipeline.Apply(vitals, UWDamageRequest.Curse(30));
            ExpectInt("death: a backfire cannot kill", deaths, 1);

            Session.DamagePipeline.Apply(vitals, UWDamageRequest.VoidDrain(10));
            ExpectInt("death: the Void's drain to zero is a death", deaths, 2);

            vitals.ApplyConversationValues(vitals.Needs.Hunger, 10, 0, 0);
            vitals.ApplyConversationValues(vitals.Needs.Hunger, 0, 0, 0);
            ExpectInt("death: a conversation setting zero hit points is a death", deaths, 3);

            // A conversation's values are stored as they are, as bytes and the 4-bit poison - not
            // cut to the maximum (CONVVARS.C).
            vitals.ApplyConversationValues(0x1FE, vitals.MaxHP + 20, vitals.MaxMana + 7, 0x1F);
            ExpectInt("conversation: hit points above the maximum stay", (int)vitals.CurrentHP, vitals.MaxHP + 20);
            ExpectInt("conversation: mana above the maximum stays", (int)vitals.CurrentMana, vitals.MaxMana + 7);
            ExpectInt("conversation: hunger is a byte", vitals.Needs.Hunger, 0xFE);
            ExpectInt("conversation: poison is a 4-bit field", vitals.Poison, 0xF);

            ExpectInt("rules: no talisman left, spared (player_is_dead)",
                (int)Session.DeathRules.Decide(0, 3, 4, 9), (int)UWDeathRules.Outcome.Spared);
            ExpectInt("rules: a tree planted, back at it",
                (int)Session.DeathRules.Decide(8, 3, 4, 9), (int)UWDeathRules.Outcome.Resurrect);
            ExpectInt("rules: no tree, final death", (int)Session.DeathRules.Decide(8, 0, 4, 9), (int)UWDeathRules.Outcome.Final);
            ExpectInt("rules: in the Void the tree does not help",
                (int)Session.DeathRules.Decide(8, 3, UWLevelIds.Void, 9), (int)UWDeathRules.Outcome.Final);
            ExpectInt("rules: a tree level beyond the levels counts as none",
                (int)Session.DeathRules.Decide(8, 10, 4, 9), (int)UWDeathRules.Outcome.Final);
            ExpectInt("rules: no talisman left beats the Void", (int)Session.DeathRules.Decide(0, 0, UWLevelIds.Void, 9),
                (int)UWDeathRules.Outcome.Spared);

            ExpectInt("rules: death costs an eighth of the experience", UWDeathRules.ExperienceLoss(800), 100);

            int hp = Session.DeathRules.ResurrectionHitPoints(40);

            ExpectBool("resurrection: the maximum less 2 to 4 above 8", hp >= 36 && hp <= 38, true);
            ExpectInt("resurrection: all of it up to 8", Session.DeathRules.ResurrectionHitPoints(8), 8);
            ExpectInt("resurrection: mana less an eighth and 2 above 8", UWDeathRules.ResurrectionMana(40), 33);
            ExpectInt("resurrection: all the mana up to 8", UWDeathRules.ResurrectionMana(8), 8);
        }
    }
}
