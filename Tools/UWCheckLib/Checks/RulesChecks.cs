using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE RULE SET (UWRules, UWRulesJson). Four things are asked of it:
    ///
    ///   - the original's set as a file (UWRulesJson.Write of CreateOriginal) equals the pinned
    ///     Pins/rules-original.json, so a default cannot change unnoticed (re-record with --record);
    ///   - every rule equals the const its attribute names, its anchor - so a field's initialiser
    ///     and that const cannot drift apart, and a table is a copy;
    ///   - a rules.json that sets EVERY key to another value is taken whole, key by key;
    ///   - the file's edges: no file, a malformed one, unknown keys, wrong kinds, values below a
    ///     rule's minimum, comments, the template itself - and the session that carries the set.
    ///
    /// Every other check of the self-check runs at the defaults, which is the proof that the moved
    /// call sites still compute the original's numbers; a few more here prove that a changed rule
    /// reaches the game.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const string RulesPinFile = "rules-original.json";

        /// <summary>A key: lowerCamel parts joined by dots, at least two of them.</summary>
        private static readonly Regex s_ruleKey = new Regex(@"^[a-z][A-Za-z0-9]*(\.[a-z][A-Za-z0-9]*)+$");

        /// <summary>The game's folder (UWGameFolder): rules.json lives in UW1; one left
        /// beside settings.json by an earlier version moves there, but never over one already there,
        /// and never into another game's folder.</summary>
        private static void CheckRulesFileFolder()
        {
            string root = Path.Combine(Path.GetTempPath(), "UWCheckGameFolder_" + Guid.NewGuid().ToString("N"));
            List<string> log = new List<string>();
            List<string> warn = new List<string>();

            try
            {
                Directory.CreateDirectory(root);

                string target = Path.Combine(root, UWGameFolder.Uw1, UWRulesJson.FileName);

                IUWGameProfile uw1 = UWGameProfiles.Uw1;

                Check.Str("game folder: rules.json lies in UW1",
                    UWGameFolder.AdoptLegacyFile(root, uw1, UWRulesJson.FileName, log.Add, warn.Add), target);
                Check.Int("game folder: ... nothing to move, nothing said", log.Count + warn.Count, 0);

                File.WriteAllText(Path.Combine(root, UWRulesJson.FileName), "{ \"magic.manaPerCircle\": 2 }");

                IUWGameProfile second = new TestProfile(UWGame.Uw2);

                Check.Str("game folder: another game's rules.json lies in its own folder",
                    UWGameFolder.AdoptLegacyFile(root, second, UWRulesJson.FileName, log.Add, warn.Add), Path.Combine(root, second.GameFolder, UWRulesJson.FileName));
                Check.Bool("game folder: ... and leaves the first game's old one where it is, saying nothing",
                    File.Exists(Path.Combine(root, UWRulesJson.FileName)) && log.Count + warn.Count == 0, true);

                UWGameFolder.AdoptLegacyFile(root, uw1, UWRulesJson.FileName, log.Add, warn.Add);
                Check.Bool("game folder: an old rules.json beside settings.json moves into UW1, its text kept",
                    !File.Exists(Path.Combine(root, UWRulesJson.FileName)) && File.Exists(target)
                    && File.ReadAllText(target).Contains("manaPerCircle") && log.Count == 1 && warn.Count == 0, true);

                File.WriteAllText(Path.Combine(root, UWRulesJson.FileName), "{ }");
                Check.Str("game folder: with both, UW1's counts",
                    UWGameFolder.AdoptLegacyFile(root, uw1, UWRulesJson.FileName, log.Add, warn.Add), target);
                Check.Bool("game folder: ... neither is overwritten, and a warning names both",
                    File.ReadAllText(target).Contains("manaPerCircle") && File.ReadAllText(Path.Combine(root, UWRulesJson.FileName)) == "{ }"
                    && warn.Count == 1, true);
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (IOException)
                {
                }
            }
        }

        private void CheckRules(CheckContext context)
        {
            Check.Group("Rule set (UWRules at the original's values, rules.json)");

            UWGameSession before = Session;

            try
            {
                CheckRulesPin(context);
                CheckRuleAnchors();
                CheckRulesAllKeys();
                CheckRulesFile();
                CheckRulesFileFolder();
                CheckRulesSession();
                CheckRulesReachTheGame();
                CheckRulesReachTheCreatures(context);
                CheckRulesReachTheGameWave2B();
                CheckOriginalBugFixes();
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>The original's set, written, against the pin.</summary>
        private static void CheckRulesPin(CheckContext context)
        {
            string now = UWRulesJson.Write(UWRules.CreateOriginal(), false, UWGame.Uw1);
            string folder = GetPinsFolder();

            if (folder == null)
            {
                Check.Pass("rules: pin", "no source tree here, nothing to compare");

                return;
            }

            string path = Path.Combine(folder, RulesPinFile);

            if (context.Record)
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(path, now);
                Check.Pass("rules: recorded", UWRules.Entries.Count + " keys into " + PinsFolder + "/" + RulesPinFile);

                return;
            }

            if (!File.Exists(path))
            {
                Check.Fail("rules: pin file " + PinsFolder + "/" + RulesPinFile, "missing - run once with --record");

                return;
            }

            string[] pinned = File.ReadAllText(path).Replace("\r\n", "\n").Split('\n');
            string[] lines = now.Split('\n');

            if (pinned.SequenceEqual(lines))
            {
                Check.Pass("rules: the original's set as pinned", UWRules.Entries.Count + " keys");

                return;
            }

            List<string> differ = new List<string>();

            foreach (string line in lines.Except(pinned))
                differ.Add("now    " + line.Trim());

            foreach (string line in pinned.Except(lines))
                differ.Add("pinned " + line.Trim());

            Check.Fail("rules: the original's set as pinned", differ.Count + " line(s) differ - re-record with --record if meant");

            for (int at = 0; at < differ.Count && at < 12; at++)
                Console.WriteLine("         " + differ[at]);
        }

        /// <summary>Every rule: a well-formed key, a meaning, an anchor that exists and equals the
        /// default, a table that is a copy of its anchor, a default not below the minimum.</summary>
        private static void CheckRuleAnchors()
        {
            UWRules rules = UWRules.CreateOriginal();
            List<string> wrong = new List<string>();
            SortedDictionary<string, int> perDomain = new SortedDictionary<string, int>(StringComparer.Ordinal);

            foreach (UWRuleEntry entry in UWRules.Entries)
            {
                string domain = entry.Key.Substring(0, entry.Key.IndexOf('.'));

                perDomain.TryGetValue(domain, out int count);
                perDomain[domain] = count + 1;

                if (!s_ruleKey.IsMatch(entry.Key))
                    wrong.Add(entry.Key + ": not a dotted lowerCamel key");

                if (!entry.IsDescribed)
                {
                    wrong.Add(entry.Key + ": no UWRule attribute");

                    continue;
                }

                if (string.IsNullOrWhiteSpace(entry.Meaning) || entry.Meaning.IndexOf('\n') >= 0)
                    wrong.Add(entry.Key + ": no one-line meaning");

                object anchor = entry.GetAnchorValue();
                object value = entry.GetValue(rules);

                if (anchor == null)
                {
                    wrong.Add(entry.Key + ": anchor " + entry.AnchorText + " not found");

                    continue;
                }

                if (value is int[] table)
                {
                    if (!(anchor is int[] anchorTable) || !table.SequenceEqual(anchorTable))
                        wrong.Add(entry.Key + ": " + RuleText(value) + ", anchor " + entry.AnchorText + " " + RuleText(anchor));
                    else if (ReferenceEquals(table, anchor))
                        wrong.Add(entry.Key + ": the anchor's table itself, not a copy");

                    if (table.Any(number => number < entry.Minimum))
                        wrong.Add(entry.Key + ": a default below the minimum " + entry.Minimum);

                    if (table.Any(number => number > entry.Maximum))
                        wrong.Add(entry.Key + ": a default above the maximum " + entry.Maximum);
                }
                else
                {
                    if (!Equals(value, anchor))
                        wrong.Add(entry.Key + ": " + RuleText(value) + ", anchor " + entry.AnchorText + " " + RuleText(anchor));

                    if (value is int number && number < entry.Minimum)
                        wrong.Add(entry.Key + ": the default below the minimum " + entry.Minimum);

                    if (value is int top && top > entry.Maximum)
                        wrong.Add(entry.Key + ": the default above the maximum " + entry.Maximum);
                }
            }

            Check.Pass("rules: keys per domain", string.Join(", ", perDomain.Select(pair => pair.Key + " " + pair.Value)));

            if (wrong.Count == 0)
                Check.Pass("rules: every rule at its anchor const", UWRules.Entries.Count + " of " + UWRules.Entries.Count);
            else
                foreach (string line in wrong)
                    Check.Fail("rules: every rule at its anchor const", line);
        }

        /// <summary>A file that sets every key to another value: each is taken, nothing is
        /// reported, the original's set stays untouched, and the changed set written and read again
        /// is the same.</summary>
        private static void CheckRulesAllKeys()
        {
            UWRules original = UWRules.CreateOriginal();
            StringBuilder json = new StringBuilder("{\n");
            Dictionary<string, object> wanted = new Dictionary<string, object>(StringComparer.Ordinal);

            foreach (UWRuleEntry entry in UWRules.Entries)
            {
                object other = OtherValue(entry.GetValue(original), entry.Maximum);

                wanted[entry.Key] = other;
                json.Append("  \"").Append(entry.Key).Append("\": ").Append(RuleText(other)).Append(",\n");
            }

            json.Append("}\n");

            UWRules changed = UWRules.CreateOriginal();
            UWRulesReport report = UWRulesJson.Apply(changed, json.ToString(), "every key");
            List<string> notTaken = new List<string>();

            foreach (UWRuleEntry entry in UWRules.Entries)
            {
                if (RuleText(entry.GetValue(changed)) != RuleText(wanted[entry.Key]))
                    notTaken.Add(entry.Key);
            }

            Check.Str("rules: every key set to another value, nothing reported", ReportText(report), "");
            Check.Int("rules: every key set to another value, each one taken", report.Applied.Count, UWRules.Entries.Count);
            Check.Str("rules: every key set to another value, each one holds it", string.Join(", ", notTaken), "");
            ExpectSameRules("rules: the original's set is untouched by it", UWRulesJson.Write(UWRules.CreateOriginal(), false, UWGame.Uw1),
                UWRulesJson.Write(original, false, UWGame.Uw1));

            UWRules again = UWRules.CreateOriginal();

            UWRulesJson.Apply(again, UWRulesJson.Write(changed, false, UWGame.Uw1));
            ExpectSameRules("rules: a changed set written and read again is the same", UWRulesJson.Write(again, false, UWGame.Uw1),
                UWRulesJson.Write(changed, false, UWGame.Uw1));
        }

        /// <summary>The edges of a rules.json.</summary>
        private static void CheckRulesFile()
        {
            string original = UWRulesJson.Write(UWRules.CreateOriginal(), false, UWGame.Uw1);

            // The template (uwdump rules-template) is a valid file as it stands: comments and all.
            UWRules rules = UWRules.CreateOriginal();
            UWRulesReport report = UWRulesJson.Apply(rules, UWRulesJson.Write(UWRules.CreateOriginal(), true, UWGame.Uw1), "template");

            Check.Str("rules file: the template reads cleanly", ReportText(report), "");
            Check.Int("rules file: the template sets every key", report.Applied.Count, UWRules.Entries.Count);
            ExpectSameRules("rules file: the template leaves the original's values", UWRulesJson.Write(rules, false, UWGame.Uw1), original);

            // The second game's template (uwdump rules-template --game uw2): valid too, its values
            // the second game's set, and the keys whose value is not the first game's name that value. It is
            // laid over the second game's set, as the game lays UW2/rules.json (a list keeps its length:
            // story.unpushableNpcs is empty there, one entry in the first game's).
            UWRules uw2 = UWRules.CreateOriginal(UWGameProfiles.Uw2);
            string uw2Template = UWRulesJson.Write(uw2, true, UWGame.Uw2);

            rules = UWRules.CreateOriginal(UWGameProfiles.Uw2);
            report = UWRulesJson.Apply(rules, uw2Template, "template uw2");
            Check.Str("rules file: the second game's template reads cleanly and sets every key",
                ReportText(report) + report.Applied.Count, UWRules.Entries.Count.ToString());
            ExpectSameRules("rules file: the second game's template gives the second game's values", UWRulesJson.Write(rules, false, UWGame.Uw1),
                UWRulesJson.Write(uw2, false, UWGame.Uw1));
            Check.Int("rules file: the second game's template names the first game's value where it differs",
                uw2Template.Split(new[] { "(The first game: " }, StringSplitOptions.None).Length - 1, 8);

            // Malformed: nothing of it counts.
            rules = UWRules.CreateOriginal();
            report = UWRulesJson.Apply(rules, "{\n  \"combat.player.easyAttackBonus\": 4,\n  \"combat.skillCheck.rollRange\" 41\n}");
            Check.Str("rules file: a malformed file is reported with its line", report.Error, "line 3: expected :");
            ExpectSameRules("rules file: a malformed file takes nothing", UWRulesJson.Write(rules, false, UWGame.Uw1), original);
            Check.Int("rules file: a malformed file applies no key", report.Applied.Count, 0);

            report = UWRulesJson.Apply(UWRules.CreateOriginal(), "{ \"combat.player.easyAttackBonus\": 4");
            Check.Str("rules file: a file that ends early", report.Error,
                "the file ends too early (expected , or } after the value of combat.player.easyAttackBonus)");

            report = UWRulesJson.Apply(UWRules.CreateOriginal(), "[1, 2]");
            Check.Str("rules file: a list instead of an object", report.Error, "line 1: expected {");

            // The forgiving part: each bad key is reported and skipped, the good ones count.
            rules = UWRules.CreateOriginal();
            report = UWRulesJson.Apply(rules,
                "// a comment\n{\n" +
                "  \"combat.player.easyAttackBonus\": 4, /* inline */\n" +
                "  \"combat.noSuchRule\": 1,\n" +
                "  \"Combat.Player.EasyAttackBonus\": 5,\n" +
                "  \"combat.skillCheck.rollRange\": \"41\",\n" +
                "  \"combat.damage.armedStrengthDivisor\": 0,\n" +
                "  \"combat.damage.unarmedBase\": 7.5,\n" +
                "  \"combat.skillCheck.successAtMost\": [1, 2, 3],\n" +
                "  \"combat.player.missileTarget\": 11,\n" +
                "  \"combat.player.missileTarget\": 12,\n" +
                "}\n");

            Check.Str("rules file: the keys taken", string.Join(", ", report.Applied),
                "combat.player.easyAttackBonus, combat.player.missileTarget");
            Check.Str("rules file: the problems, in the file's order", string.Join(" | ", report.Problems),
                "combat.noSuchRule: unknown key"
                + " | Combat.Player.EasyAttackBonus: unknown key (did you mean combat.player.easyAttackBonus?)"
                + " | combat.skillCheck.rollRange: wants a whole number - the default stays"
                + " | combat.damage.armedStrengthDivisor: must be at least 1 - the default stays"
                + " | combat.damage.unarmedBase: wants a whole number - the default stays"
                + " | combat.skillCheck.successAtMost: wants a whole number - the default stays"
                + " | combat.player.missileTarget: given twice, the last one counts");
            Check.Int("rules file: a taken key holds its value", rules.Combat.Player.EasyAttackBonus, 4);
            Check.Int("rules file: the last of a doubled key counts", rules.Combat.Player.MissileTarget, 12);
            Check.Int("rules file: a skipped key keeps its default", rules.Combat.SkillCheck.RollRange, UWSkillCheck.RollRange);
            Check.Int("rules file: a value below the minimum keeps the default", rules.Combat.Damage.ArmedStrengthDivisor,
                UWCombat.ArmedStrengthDivisor);
            Check.Str("rules file: the summary", report.Summary, "rules.json: 2 rules taken, 7 problems");

            CheckRulesTableLength();

            // THE 16-BIT CEILING (motion.speed.forward 1880 stopped the run):
            // a value above a rule's maximum is reported and the default stays.
            rules = UWRules.CreateOriginal();
            report = UWRulesJson.Apply(rules,
                "{ \"motion.speed.forward\": 1880, \"motion.speed.tenthsByState\": [10, 3, 5, 10, 1, 7, 11],"
                + " \"motion.speed.slide\": 400 }");
            Check.Str("rules file: values above the maximum, the problems", string.Join(" | ", report.Problems),
                "motion.speed.forward: must be at most " + UWRulesMotion.SpeedRules.MaxForward + " - the default stays"
                + " | motion.speed.tenthsByState: entry 6 must be at most 10 - the default stays");
            Check.Int("rules file: a value above the maximum keeps the default", rules.Motion.Speed.Forward,
                UWPlayerMotion.BaseForwardSpeed);
            Check.Int("rules file: the run's ceiling holds in 16 bits",
                (UWPlayerMotion.WalkRun >> 2) * UWRulesMotion.SpeedRules.MaxForward <= short.MaxValue ? 1 : 0, 1);
            Check.Int("rules file: the good key beside them is taken", rules.Motion.Speed.Slide, 400);

            // A file on disk, and none.
            string path = Path.Combine(Path.GetTempPath(), "uwselfcheck-rules-" + Guid.NewGuid().ToString("N") + ".json");

            try
            {
                File.WriteAllText(path, "{ \"combat.damage.unarmedBase\": 9 }");
                rules = UWRules.CreateOriginal();
                report = UWRulesJson.ApplyFile(rules, path);
                Check.Str("rules file: a file on disk is read", report.Summary + " / " + rules.Combat.Damage.UnarmedBase,
                    "rules.json: 1 rule taken / 9");
            }
            finally
            {
                File.Delete(path);
            }

            rules = UWRules.CreateOriginal();
            report = UWRulesJson.ApplyFile(rules, path);
            Check.Str("rules file: no file is the original's rules", report.Summary, "the original's rules (no rules.json)");
            Check.Bool("rules file: no file is no problem", report.HasProblems, false);
            ExpectSameRules("rules file: no file changes nothing", UWRulesJson.Write(rules, false, UWGame.Uw1), original);
        }

        /// <summary>The set on the session: a new one has the original's, two share nothing,
        /// and ApplyRulesFile starts from the original's each time.</summary>
        private void CheckRulesSession()
        {
            string original = UWRulesJson.Write(UWRules.CreateOriginal(), false, UWGame.Uw1);
            UWGameSession first = new UWGameSession(UWGameProfiles.Uw1, 1);
            UWGameSession second = new UWGameSession(UWGameProfiles.Uw1, 1);

            ExpectSameRules("rules session: a new session has the original's rules", UWRulesJson.Write(first.Rules, false, UWGame.Uw1), original);
            Check.Bool("rules session: two sessions share no rule set", ReferenceEquals(first.Rules, second.Rules)
                || ReferenceEquals(first.Rules.Combat, second.Rules.Combat), false);

            Session = first;

            string path = Path.Combine(Path.GetTempPath(), "uwselfcheck-rules-" + Guid.NewGuid().ToString("N") + ".json");

            try
            {
                File.WriteAllText(path, "{ \"combat.player.easyAttackBonus\": 5 }");
                first.ApplyRulesFile(path);
                Check.Int("rules session: ApplyRulesFile takes the file", Session.Rules.Combat.Player.EasyAttackBonus, 5);

                File.WriteAllText(path, "{ \"combat.player.missileTarget\": 9 }");
                first.ApplyRulesFile(path);
                Check.Str("rules session: a key taken out of the file goes back to its default",
                    Session.Rules.Combat.Player.EasyAttackBonus + " / " + Session.Rules.Combat.Player.MissileTarget,
                    UWPlayerAttack.EasyDifficultyAttackBonus + " / 9");
            }
            finally
            {
                File.Delete(path);
            }

            UWRulesReport report = first.ApplyRulesFile(path);

            ExpectSameRules("rules session: without the file the original's rules again", UWRulesJson.Write(first.Rules, false, UWGame.Uw1), original);
            Check.Bool("rules session: the report is kept on the session", ReferenceEquals(first.RulesReport, report), true);
        }

        /// <summary>
        /// A CHANGED RULE REACHES THE GAME: one call site per domain, first at the original's values
        /// and then with a rules.json of the current session - so a rule that is declared but still
        /// read from its const somewhere would show here.
        /// </summary>
        private void CheckRulesReachTheGame()
        {
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw1, 3);

            Session = session;

            UWRunicMagic.Spell circleThree = new UWRunicMagic.Spell(12, 0, 0, 0);
            UWPlayerVitals vitals = new UWPlayerVitals(null, Session);

            vitals.PoisonFromToadstool();

            string original = string.Join(" / ",
                Session.SkillCheck.GetResult(16),
                Session.Combat.GetRawBaseDamage(0, true, 18, 10, 0),
                Session.RunicMagic.ManaCostOf(circleThree),
                Session.Experience.GetMaximumHealth(20, 5),
                Session.Experience.GetNextLevelExperience(1),
                vitals.Poison);

            Check.Str("rules reach the game: at the original's values (band, unarmed base, mana, hit points, level, toadstool)",
                original, "Success / 11 / 9 / 50 / 500 / 4");

            UWRulesJson.Apply(session.Rules,
                "{ \"combat.skillCheck.failureAtMost\": 20, \"combat.damage.unarmedBase\": 10, \"magic.manaPerCircle\": 4,"
                + " \"experience.maxHealth.base\": 40, \"experience.pointsPerLevelUnit\": 1000, \"vitals.toadstool.poison\": 6,"
                + " \"magic.duration.longDice\": 0, \"magic.duration.longBonus\": 5 }");

            vitals = new UWPlayerVitals(null, Session);
            vitals.PoisonFromToadstool();

            string changed = string.Join(" / ",
                Session.SkillCheck.GetResult(16),
                Session.Combat.GetRawBaseDamage(0, true, 18, 10, 0),
                Session.RunicMagic.ManaCostOf(circleThree),
                Session.Experience.GetMaximumHealth(20, 5),
                Session.Experience.GetNextLevelExperience(1),
                vitals.Poison);

            Check.Str("rules reach the game: with a rules.json", changed, "Failure / 17 / 12 / 60 / 1000 / 6");
            Check.Int("rules reach the game: a long spell's duration from the set's dice", Session.SpellCasting.RollStability(0x80), 5);
        }

        /// <summary>
        /// THE SAME FOR THE CREATURES: one call site per domain of critter.*, respawn.* and
        /// motion.*, and the switch that left UWSettings - first at the original's values, then with a
        /// rules.json of the current session. The lava and the swing's charge step are
        /// read by the Unity hosts (UWPlayerTerrain, UWPlayerAttackController) and are checked by hand.
        /// </summary>
        private void CheckRulesReachTheCreatures(CheckContext context)
        {
            // The data first: loading it begins a session of its own.
            DataImport data = context.Data;
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw1, 3);

            Session = session;

            UWTilePos playerTile = new UWTilePos(10, 10);

            string original = string.Join(" / ",
                Session.CritterCombat.GetStrongScoreBonus(0),
                Session.CritterCombat.HalveOnEasy(5, true),
                Session.CritterCombat.ShouldDropCorpse(1, 6),
                Session.CritterCombat.GetKillExperience(10, 4, 0),
                UWCritterRules.IsFarFromBoth(10, 1, 10, 1, Session.Rules.Critter.Sense.FarTilesSquared),
                UWPlayerNoise.GetMovingNoise(Session.Rules, 1f),
                Session.RespawnRules.IsNearPlayer(playerTile, 18, 10),
                Session.ImpactRules.CausesDamage(4),
                Session.ImpactRules.ApplyAcrobat(3, 15, true),
                Session.ArmourProtection.ResistBlowsAddsArmour);

            Check.Str("rules reach the creatures: at the original's values (strong score, easy, corpse, strong kill, far,"
                + " noise, respawn near, impact, Acrobat, Resist Blows)",
                original, "7 / 2 / True / 66 / True / 10 / False / True / 1 / False");

            UWRulesJson.Apply(session.Rules,
                "{ \"critter.strong.toHitBase\": 10, \"critter.easyHalvesDamage\": false, \"critter.corpse.chance\": 3,"
                + " \"critter.strong.experienceBase\": 32, \"critter.sense.farTilesSquared\": 200, \"critter.noise.speedFactor\": 20,"
                + " \"respawn.playerNearTiles\": 9, \"motion.impact.damageThreshold\": 5, \"motion.impact.acrobatFull\": 60,"
                + " \"combat.resistBlowsAddsArmour\": true, \"motion.speed.forward\": 1000 }");

            string changed = string.Join(" / ",
                Session.CritterCombat.GetStrongScoreBonus(0),
                Session.CritterCombat.HalveOnEasy(5, true),
                Session.CritterCombat.ShouldDropCorpse(1, 6),
                Session.CritterCombat.GetKillExperience(10, 4, 0),
                UWCritterRules.IsFarFromBoth(10, 1, 10, 1, Session.Rules.Critter.Sense.FarTilesSquared),
                UWPlayerNoise.GetMovingNoise(Session.Rules, 1f),
                Session.RespawnRules.IsNearPlayer(playerTile, 18, 10),
                Session.ImpactRules.CausesDamage(4),
                Session.ImpactRules.ApplyAcrobat(3, 15, true),
                Session.ArmourProtection.ResistBlowsAddsArmour);

            Check.Str("rules reach the creatures: with a rules.json", changed, "10 / 5 / False / 88 / False / 20 / True / False / 2 / True");

            // The motion core reads its speeds when the player is made and placed.
            if (data == null || data.GameData.CommonObjectProperties == null)
            {
                Check.Pass("rules reach the motion core", "no COMOBJ.DAT here, nothing to place");

                return;
            }

            UWPlayerMotion player = new UWPlayerMotion(new FakeMotionWorld(_context), data.GameData.CommonObjectProperties);

            player.PlaceInTile(8, 8);
            Check.Int("rules reach the motion core: a placed player's forward speed from the set", player.ForwardSpeed, 1000);
        }

        /// <summary>A table keeps its length: the first table of the set given too short is reported
        /// and keeps its default (none before a domain brings one).</summary>
        private static void CheckRulesTableLength()
        {
            UWRuleEntry table = UWRules.Entries.FirstOrDefault(entry => entry.ValueType == typeof(int[]));

            if (table == null)
                return;

            UWRules rules = UWRules.CreateOriginal();
            int[] defaults = (int[])table.GetValue(rules);
            UWRulesReport report = UWRulesJson.Apply(rules, "{ \"" + table.Key + "\": [1, 2, 3] }");

            Check.Str("rules file: a table keeps its length", string.Join(" | ", report.Problems),
                table.Key + ": wants " + defaults.Length + " numbers, not 3 - the default stays");
            Check.Str("rules file: a table of the wrong length keeps its default", RuleText(table.GetValue(rules)),
                RuleText(table.GetAnchorValue()));
        }

        /// <summary>Another value of the same kind that every rule accepts: one more, or one less where one more
        /// would pass the rule's maximum (a table: each entry so; a switch: the other one).</summary>
        private static object OtherValue(object value, int maximum)
        {
            switch (value)
            {
                case bool flag:
                    return !flag;

                case int[] table:
                    return table.Select(number => number < maximum ? number + 1 : number - 1).ToArray();

                default:
                    return (int)value < maximum ? (int)value + 1 : (int)value - 1;
            }
        }

        private static string RuleText(object value)
        {
            switch (value)
            {
                case null:
                    return "null";

                case bool flag:
                    return flag ? "true" : "false";

                case int[] table:
                    return "[" + string.Join(", ", table.Select(number => number.ToString(CultureInfo.InvariantCulture))) + "]";

                default:
                    return Convert.ToString(value, CultureInfo.InvariantCulture);
            }
        }

        /// <summary>Two sets written as files are the same; on a difference the first differing
        /// line (a whole file is too long for the report).</summary>
        private static void ExpectSameRules(string name, string actual, string expected)
        {
            if (actual == expected)
            {
                Check.Pass(name, "the same");

                return;
            }

            string[] actualLines = actual.Split('\n');
            string[] expectedLines = expected.Split('\n');

            for (int at = 0; at < actualLines.Length || at < expectedLines.Length; at++)
            {
                string a = at < actualLines.Length ? actualLines[at] : "(end)";
                string e = at < expectedLines.Length ? expectedLines[at] : "(end)";

                if (a != e)
                {
                    Check.Fail(name, "now " + a.Trim() + ", expected " + e.Trim());

                    return;
                }
            }
        }

        private static string ReportText(UWRulesReport report)
        {
            return (report.Error ?? string.Empty) + string.Join(" | ", report.Problems);
        }
    }
}
