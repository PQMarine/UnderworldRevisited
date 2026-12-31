using System.Reflection;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// A CHANGED RULE REACHES THE GAME, part B: one call site
    /// per domain of trade, inventory, lights, story and levels, and each quirk and deviation
    /// switch both ways where an engine-free call shows it - first at the original's values, then
    /// with a rules.json on the current session. A rule declared but still read from its const
    /// somewhere, or a switch whose other branch is not reached, would show here.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The game window's "Fix bugs of the original" (bug plan A): Judy takes no push with it on, every
        /// creature does with it off, a creature off the list always does, and a rules.json key decides one switch
        /// against the option.</summary>
        private void CheckOriginalBugFixes()
        {
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw1, 3);
            string noFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "uwr-no-rules-here.json");

            Session = session;

            session.ApplyRulesFile(noFile, true);

            string on = UWCreatureMovement.TakesPush(session.Rules, 23) + " " + UWCreatureMovement.TakesPush(session.Rules, 6) + " "
                + session.Rules.Deviations.ConversationPatches + " " + session.Rules.Deviations.TidyLeakedObjects;

            session.ApplyRulesFile(noFile, false);

            string off = UWCreatureMovement.TakesPush(session.Rules, 23) + " " + UWCreatureMovement.TakesPush(session.Rules, 6) + " "
                + session.Rules.Deviations.ConversationPatches + " " + session.Rules.Deviations.TidyLeakedObjects;

            Check.Str("bug fixes: Judy is not pushed, others are, the patches run, leaked copies are freed (option on / off)",
                on + " / " + off, "False True True True / True True False False");

            session.ApplyRulesFile(noFile, true);
            UWRulesJson.Apply(session.Rules, "{ \"deviations.unpushableNpcs\": false }");

            Check.Str("bug fixes: a rules.json key takes back one switch, the other stays",
                UWCreatureMovement.TakesPush(session.Rules, 23) + " " + session.Rules.Deviations.ConversationPatches, "True True");

            // "Remove exploits of the original": off by default, apart from the bug option.
            session.ApplyRulesFile(noFile);

            string defaultValue = session.Rules.Deviations.DebrisLosesSpell.ToString();

            session.ApplyRulesFile(noFile, false, true);

            string removed = session.Rules.Deviations.DebrisLosesSpell + " " + session.Rules.Deviations.UnpushableNpcs;

            session.ApplyRulesFile(noFile, true, false);

            Check.Str("exploits: the debris spell stays by default, goes with the option alone, the bug option leaves it",
                defaultValue + " / " + removed + " / " + session.Rules.Deviations.DebrisLosesSpell, "False / True False / False");

            Session = new UWGameSession(UWGameProfiles.Uw1, 3);
        }

        private void CheckRulesReachTheGameWave2B()
        {
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw1, 3);

            Session = session;

            string original = Wave2BSites();

            Check.Str("rules reach the game, wave 2 B: at the original's values"
                + " (appraisal, reach, light, start tile, volcano, lair, taper, orb mana)",
                original, "68 / 144 / 3 False / 32 2 / Flame / False / False / False");

            UWRulesReport report = UWRulesJson.Apply(session.Rules,
                "{ \"trade.appraisal.base\": 25, \"inventory.reach.useDistanceSquared\": 200,"
                + " \"lights.sources.paletteLightLevel\": [2, 1, 5, 3, 3, 1, 1, 2, 2],"
                + " \"lights.sources.openFire\": [1, 1, 1, 1, 1, 0, 0, 0, 0],"
                + " \"story.start.tileX\": 10, \"story.volcano.centre\": 20, \"levels.lair\": 5,"
                + " \"quirks.litTaperStaysLit\": false, \"deviations.orbManaAsideOnlyWhileOrbStands\": false }");

            Check.Str("rules reach the game, wave 2 B: the file taken", report.Summary, "rules.json: 9 rules taken");
            Check.Str("rules reach the game, wave 2 B: with a rules.json",
                Wave2BSites(), "113 / 200 / 5 True / 10 2 / NotApplicable / True / True / True");
        }

        /// <summary>The sites, as one line: the partner's appraisal error (trade.appraisal), the bare
        /// hand's pickup reach (inventory.reach), the lantern's palette level and open fire
        /// (lights.sources), a new character's start tile (story.start), a talisman at 32/32 on the
        /// volcano's level (story.volcano), the orb standing on level index 5 (levels.lair), a lit taper put into the
        /// world going out (quirks.litTaperStaysLit), and the mana held back on the lair's level
        /// after the orb broke (deviations.orbManaAsideOnlyWhileOrbStands).</summary>
        private string Wave2BSites()
        {
            UWRules rules = Session.Rules;
            UWConversationTrade trade = new UWConversationTrade(null, null, new UWConversationPlayer(Session), null, line => { }, line => { }, text => 0,
                Session);
            object accuracy = typeof(UWConversationTrade)
                .GetField("_accuracy", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(trade);

            Session.LightSourceTable.TryGet(UWObjectIds.Lantern, out UWLightSourceTable.Row lantern);

            UWNewCharacter character = new UWNewCharacter(Session.Rules);
            int talismans = Session.Quests.Get(UWEndgameRules.TalismanQuestFlag);

            Session.Quests.Set(UWEndgameRules.TalismanQuestFlag, 2);

            string talisman = Session.EndgameRules.DropTalismanInLava(310, UWLevelIds.Volcano, 32, 32, true, true, out _).ToString();

            Session.Quests.Set(UWEndgameRules.TalismanQuestFlag, talismans);

            Session.Story.OrbDestroyed = false;

            bool orbStands = Session.TybalOrbRules.OrbStands(5);
            UWObject taper = new UWObject(UWObjectIds.LitTaper);
            bool taperOut = Session.ObjectMechanics.ExtinguishInWorld(taper, null);

            Session.Story.OrbDestroyed = true;

            bool manaAside = Session.TybalOrbRules.KeepsMaxManaAside(rules.Levels.Lair);

            Session.Story.OrbDestroyed = false;

            return string.Join(" / ",
                accuracy,
                Session.ReachRules.GetPickupDistanceSquared(false),
                (int)lantern.PaletteLightLevel + " " + lantern.OpenFire,
                character.StartTileX + " " + character.StartTileY,
                talisman,
                orbStands,
                taperOut,
                manaAside);
        }
    }
}
