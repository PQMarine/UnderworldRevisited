using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Builds the content of Docs/RULES-INDEX.md: which place of the ORIGINAL each of our
    /// files implements. The tool `Tools/UWRuleIndex` writes it to disk, the self-check runs
    /// the same scan and fails when a place turns up in two rule classes or when the file on
    /// disk no longer matches the sources.
    ///
    /// WHY IT EXISTS. A list of what is missing does not say where a rule already
    /// lives, and that is what one needs before building something new; without it the same rule
    /// gets written a second time in another class because nobody can see the first one.
    ///
    /// HOW IT WORKS. Our comments name the original's routines and labels the way the
    /// disassembly does - AttackerAppliesFinalDamage, seg007_1798_3383, ovr133_347. The tool
    /// collects those tokens out of the sources and turns them round: one entry per routine,
    /// with the files that cite it. A routine cited from TWO engine-free classes is the signal
    /// for a rule implemented twice; a rules class plus its Unity host is the normal case.
    ///
    /// IT IS GENERATED, never edited, so it cannot go stale like a hand-kept list:
    ///
    ///   dotnet run --project Tools/UWRuleIndex -- [project root]
    /// </summary>
    internal static class UWRuleIndexScan
    {
        /// <summary>
        /// A routine or label of the original: an optional readable name, then the segment
        /// (seg044) or overlay (ovr133) and at least one hexadecimal part. That is exactly how
        /// the disassembly names them, and how our comments quote them.
        /// </summary>
        private static readonly Regex s_routine = new Regex(
            @"(?<name>[A-Za-z][A-Za-z0-9]*(?:_[A-Za-z0-9]+)*?_)?(?<core>(?:seg|ovr)[0-9]{3}(?:_[0-9A-Fa-f]{1,6})+)",
            RegexOptions.Compiled);

        /// <summary>Where the sources live, relative to the project root.</summary>
        private static readonly string[] s_sourceFolders = { "Assets", "Tools", "Core", "Docs" };

        /// <summary>Folders that hold generated or foreign code. UWOriginalCoverage is skipped
        /// as well: it TALKS ABOUT the original, its judgement table names routines it does not
        /// implement, and counting those as implementations would spoil the index.</summary>
        private static readonly string[] s_skipFolders =
        {
            "obj", "bin", "Library", "Temp", "Logs", "StandardAssets", "UWOriginalCoverage"
        };

        /// <summary>One citation.</summary>
        private sealed class Citation
        {
            public string File;

            public int Line;

            public string Token;

            /// <summary>Whether the line only POINTS at the place instead of implementing it -
            /// see IsReference.</summary>
            public bool IsReference;
        }

        /// <summary>
        /// Words with which our comments point somewhere else. A line that carries one of them
        /// does not implement the place, it refers to whoever does - without that distinction
        /// every well cross-referenced rule looks like a duplicate.
        /// </summary>
        private static readonly string[] s_referenceWords =
        {
            "see ", "see:", "as in ", "like ", "compare ", "cf. ", "same as", "unlike ",
            "agrees with", "counterpart", "described in", "explained in"
        };

        /// <summary>
        /// A citation that only points elsewhere: the line uses one of the reference words, or
        /// the file is an INTERFACE, which by its nature only describes what the host must do.
        /// </summary>
        private static bool IsReference(string file, string line)
        {
            string name = Path.GetFileName(file);

            if (name.Length > 1 && name[0] == 'I' && char.IsUpper(name[1]))
                return true;

            string lower = line.ToLowerInvariant();

            foreach (string word in s_referenceWords)
            {
                if (lower.Contains(word))
                    return true;
            }

            return false;
        }

        /// <summary>The project root from the tool's own position, for a run without arguments.</summary>
        private static string FindRoot()
        {
            DirectoryInfo directory = new DirectoryInfo(Directory.GetCurrentDirectory());

            while (directory != null)
            {
                if (Directory.Exists(Path.Combine(directory.FullName, "Assets")))
                    return directory.FullName;

                directory = directory.Parent;
            }

            return null;
        }

        /// <summary>Every citation in every source file.</summary>
        private static List<Citation> Collect(string root)
        {
            List<Citation> citations = new List<Citation>();

            foreach (string folder in s_sourceFolders)
            {
                string full = Path.Combine(root, folder);

                if (!Directory.Exists(full))
                    continue;

                foreach (string file in Directory.EnumerateFiles(full, "*.cs", SearchOption.AllDirectories))
                {
                    if (IsSkipped(file))
                        continue;

                    string relative = file.Substring(root.Length).TrimStart('\\', '/').Replace('\\', '/');
                    string[] lines = File.ReadAllLines(file);

                    for (int line = 0; line < lines.Length; line++)
                    {
                        foreach (Match match in s_routine.Matches(lines[line]))
                        {
                            citations.Add(new Citation
                            {
                                File = relative,
                                Line = line + 1,
                                Token = match.Value,
                                IsReference = IsReference(relative, lines[line])
                            });
                        }
                    }
                }
            }

            return citations;
        }

        private static bool IsSkipped(string file)
        {
            string path = file.Replace('\\', '/');

            foreach (string skip in s_skipFolders)
            {
                if (path.Contains("/" + skip + "/"))
                    return true;
            }

            return false;
        }

        /// <summary>The routine without its readable name: seg044_A33 out of
        /// SpawnClass7Object_seg044_A33.</summary>
        private static string Core(string token)
        {
            Match match = s_routine.Match(token);

            return match.Success ? match.Groups["core"].Value : token;
        }

        /// <summary>The readable name a citation carries, or an empty string.</summary>
        private static string Name(string token)
        {
            Match match = s_routine.Match(token);
            string name = match.Success ? match.Groups["name"].Value : string.Empty;

            return name.TrimEnd('_');
        }

        /// <summary>
        /// The files whose job is to DESCRIBE the game's tables and records rather than to hold
        /// a rule. They name a routine to prove what a byte means, which is why they turn up
        /// beside the rule that uses the byte - a split by intent, not a duplicate.
        /// UWClassicLayout is the classic screen's layout table: its
        /// source tags name the routine a place or size was read in, beside the rule that draws it.
        /// UWSoundEffectId is the table of SOUNDS.DAT numbers: it names
        /// the routines that play a number to prove what the number is.
        /// </summary>
        private static readonly string[] s_describers =
        {
            "UWObjectClassProperties.cs", "UWCommonObjectProperties.cs", "UWNpc.cs",
            "UWPlayerFile.cs", "UWPlayerRecordUw1.cs", "UWObjectMechanics.cs", "UWCritterAnimations.cs", "UWClassicLayout.cs",
            "UWSoundEffectId.cs"
        };

        private static bool IsDescriber(string file)
        {
            return s_describers.Contains(Path.GetFileName(file));
        }

        /// <summary>
        /// Pairs of files that SHARE a place of the original on purpose, with the reason. They
        /// are the architecture, not a duplicate, and without this list the shortlist is nothing
        /// but the architecture: on the first run 32 of 38 shared places were the pair
        /// "brain and rules" and their like.
        ///
        /// A NEW PAIR MAY ONLY BE ADDED WITH A REASON. That is the whole point: whatever is not
        /// declared here shows up, and then someone has to look.
        /// </summary>
        private static readonly string[,] s_expectedPairs =
        {
            // The creature AI: the flow in the brain, the numbers in the rules,
            // the clock and the alarm beside them, the blows in the combat class.
            { "UWCritterBrain.cs", "UWCritterRules.cs" },
            // The brain asks whether a named creature refuses its death, UWSpecialDeaths answers
            // it - both quote ProcessDeath, one as the caller and one as the case behind it.
            { "UWCritterBrain.cs", "UWSpecialDeaths.cs" },
            { "UWCritterCombat.cs", "UWCritterRules.cs" },
            { "UWCritterClock.cs", "UWCritterRules.cs" },
            { "UWCritterAlarm.cs", "UWCritterRules.cs" },
            { "UWCritterAlarm.cs", "UWCritterBrain.cs" },
            { "UWCritterBrain.cs", "UWCritterCombat.cs" },
            { "UWCritterClock.cs", "UWCritterBrain.cs" },

            // The player's own row is the defender of the same combat routines.
            { "UWCritterCombat.cs", "UWPlayerCritterRow.cs" },
            { "UWCritterRules.cs", "UWPlayerCritterRow.cs" },
            { "UWArmourProtection.cs", "UWPlayerCritterRow.cs" },

            // The player tick: its length alone, its block in the vitals, the enchantments
            // that hang on it, and the status pass that sets their bits.
            { "UWPlayerVitals.cs", "UWPlayerTick.cs" },
            { "UWPlayerVitals.cs", "UWWornRegeneration.cs" },
            { "UWPlayerTick.cs", "UWWornRegeneration.cs" },
            { "UWArmourProtection.cs", "UWWornRegeneration.cs" },
            { "UWArmourProtection.cs", "UWCritterRules.cs" },
            // The same status pass, two aspects: it clears the regeneration bits, and it also
            // holds the players loudness and visibility, which the creature rules read.
            { "UWCritterRules.cs", "UWWornRegeneration.cs" },
            // SkillGain_ovr143_271 raises a skill, which is UWPlayerSkills; UWLoreCheck names
            // it only for the two lines at its end that reset the identification and then
            // write a per-level record nothing reads.
            { "UWLoreCheck.cs", "UWPlayerSkills.cs" },

            // The blow execution of AttackerAppliesFinalDamage_seg022_8A5 lives in
            // UWCritterCombat; UWCombat names it only for the ORDER inside it - the hit sound
            // is played before the armour is subtracted, which is what the player's own blow
            // takes its volume from. UWPlayerCritterRow names it as the row the armour is
            // read from.
            { "UWCombat.cs", "UWCritterCombat.cs" },
            { "UWCombat.cs", "UWPlayerCritterRow.cs" },
            // UWAttackResolution runs that chain for every attacker
            // on UWCritterCombat's and UWCombat's numbers; it names AttackerAppliesFinalDamage for
            // the flank added before the armour.
            { "UWAttackResolution.cs", "UWCritterCombat.cs" },
            { "UWAttackResolution.cs", "UWCombat.cs" },
            { "UWAttackResolution.cs", "UWPlayerCritterRow.cs" },

            // Neither of the two implements RegisterEventHandler_seg010_105 - UWClickRules
            // names it as the place where the original's click areas are registered,
            // UWEasyMovement as the place where its own three arrows are.
            { "UWClickRules.cs", "UWEasyMovement.cs" },

            // The spell class itself lives in UWMiscSpellRules; UWPlayerCritterRow only names
            // MajorSpellClassB_seg038_1645 in its list of the 26 places from which the original
            // refills the row. A cross-reference, not a second implementation.
            { "UWMiscSpellRules.cs", "UWPlayerCritterRow.cs" },

            // Experience: the player's skills hold the store, UWExperience the rule, and the kill
            // reward itself sits once in the combat class (UWExperience.GetKillReward only
            // hands it through).
            { "UWPlayerSkills.cs", "UWExperience.cs" },
            { "UWCritterCombat.cs", "UWExperience.cs" },
            { "UWCritterRules.cs", "UWExperience.cs" },
            { "UWPlayerSkills.cs", "UWCritterCombat.cs" },
            { "UWPlayerSkills.cs", "UWCritterRules.cs" },

            // What the liquid swallows: the roll in UWLiquidCulling, the query that applies it
            // to an object and its contents in UWTileQueries.
            { "UWLiquidCulling.cs", "UWTileQueries.cs" },

            // The map: the level data on one side, the rule for revealing on the other.
            { "UWExplorationRules.cs", "UWLevel.cs" },

            // CalculateAttackResults_seg022_230E_6B9 has two halves: the hit check with the
            // critical doubling, which the combat classes and the player's row hold, and the
            // three branches that hand a piece of equipment to ovr120_C0F, which UWEquipmentWear
            // holds.
            { "UWCritterCombat.cs", "UWEquipmentWear.cs" },
            { "UWPlayerCritterRow.cs", "UWEquipmentWear.cs" },

            // MissileAttackHit_seg022_14BF: the missile's charge (UWCritterRules) and the armour
            // arithmetic (UWCritterCombat) are numbers it shares with the blows; UWMissileHitRules
            // holds what the hit does with them on a creature, the player and an object.
            { "UWCritterCombat.cs", "UWMissileHitRules.cs" },
            { "UWCritterRules.cs", "UWMissileHitRules.cs" },

            // RunCodeOnObjectsInArea_seg038_3307_9C7 is the original's area walker, called by
            // both: the theft and trespass take its inclusive bounds (UWCritterRules), the night
            // its column-by-column order for the creatures around the sleeper (UWSleepRules).
            // Neither implements the walker; each names the part it relies on.
            { "UWCritterRules.cs", "UWSleepRules.cs" },

            // UWCreatureActor and its parts are the creature's engine-free host: their members' comments name the places the
            // brain's events come from (NPCExecuteAttack, CheckForAttackHit, MissileAttackHit, CastSpells) and the
            // rules they call for them - the blow's arithmetic (UWAttackResolution, UWCritterCombat,
            // UWCombat, UWPlayerCritterRow, UWEquipmentWear), the missile hit (UWMissileHitRules,
            // UWCritterRules), the straight line (UWTileRoute) and the lockpick (UWLockRules). UWCritter, the
            // Unity side, is not counted; the actor is the same caller, not a second
            // implementation.
            { "UWCreatureMelee.cs", "UWAttackResolution.cs" },
            { "UWCreatureMelee.cs", "UWCombat.cs" },
            { "UWCreatureMelee.cs", "UWCritterCombat.cs" },
            { "UWCreatureMelee.cs", "UWPlayerCritterRow.cs" },
            { "UWCreatureMelee.cs", "UWEquipmentWear.cs" },
            { "UWCreatureMelee.cs", "UWCritterRules.cs" },
            { "UWCreatureMelee.cs", "UWCritterBrain.cs" },
            { "UWCreatureMissiles.cs", "UWPlayerCritterRow.cs" },
            { "UWCreatureMissiles.cs", "UWMissileHitRules.cs" },
            { "UWCreatureMovement.cs", "UWTileRoute.cs" },
            { "UWCreatureHost.cs", "UWLockRules.cs" },
            { "UWCreatureActor.cs", "UWCritterRules.cs" },
            { "UWCreatureActor.cs", "UWMissileHitRules.cs" },

            // UWMissileWorld carries out a
            // thing in flight destroyed (DamageObject_Debris_seg023_D6) - the flight ended, the id changed, the debris flying
            // on - and asks UWObjectDamageRules for what remains. The same
            // caller, not a second implementation.
            { "UWMissileWorld.cs", "UWObjectDamageRules.cs" },

            // What the conversation shows is engine-free, with
            // the classic screen's comments. The view counts the vine edges' frame and steps it where
            // seg043_37F0_8EB does (a cleared parchment); which strips and how many steps is
            // UWScrollEdgeRules'. getInputText_ovr103_1117 has two halves: the layout keeps
            // wdialog's limits on what may be typed, the session hands the typed text to the
            // machine as it was typed. The Unity screen is not counted.
            { "UWConversationView.cs", "UWScrollEdgeRules.cs" },
            { "UWConversationLayout.cs", "UWConversationSession.cs" },

            // The message log is engine-free, with the classic
            // box's and the message log's comments. The model names the print routine seg043_37F0_4BF for
            // its colour codes (the immediates it writes into the font colour) and seg043_37F0_8EB as
            // the scroll that paging moves; it counts the main edges' frame where those routines
            // scroll, which strips and how many frames is UWScrollEdgeRules'. The conversation view
            // names 8EB for its own scroll, the parchment's. The Unity box and the message log
            // are not counted.
            { "UWMessageLogModel.cs", "UWScrollEdgeRules.cs" },
            { "UWMessageLogModel.cs", "UWConversationView.cs" },

            // PlayMusicalInstrument_seg014_1195 asks the music driver for a channel of its own:
            // the mix sends the instrument's events on one (UWAudioMixCore),
            // the MT-32 driver is the driver side that lends it a part.
            { "UWAudioMixCore.cs", "UWMt32MusicDriver.cs" },
        };

        /// <summary>Whether these two files are declared as an intended pair.</summary>
        private static bool IsExpectedPair(string left, string right)
        {
            string leftName = Path.GetFileName(left);
            string rightName = Path.GetFileName(right);

            for (int at = 0; at < s_expectedPairs.GetLength(0); at++)
            {
                string a = s_expectedPairs[at, 0];
                string b = s_expectedPairs[at, 1];

                if ((a == leftName && b == rightName) || (a == rightName && b == leftName))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Whether a place is shared only in ways that were declared: every pair of rule files
        /// on it stands in s_expectedPairs. Then it is architecture and no finding.
        /// </summary>
        private static bool IsDeclaredSplit(List<string> ruleFiles)
        {
            for (int left = 0; left < ruleFiles.Count; left++)
            {
                for (int right = left + 1; right < ruleFiles.Count; right++)
                {
                    if (!IsExpectedPair(ruleFiles[left], ruleFiles[right]))
                        return false;
                }
            }

            return true;
        }

        /// <summary>Engine-free means: under Assets/UWDataImport. Those are the rules; the rest
        /// is host, tool or check.</summary>
        private static bool IsRules(string file)
        {
            return file.StartsWith("Assets/UWDataImport/", StringComparison.Ordinal);
        }

        /// <summary>
        /// The engine-free files that IMPLEMENT a place, rather than pointing at it.
        ///
        /// TWO FILTERS, both learned from the first run, which called fifty places suspicious
        /// and was therefore useless: a line that points somewhere else does not count
        /// (IsReference), and a file that names the place only ONCE does not count either as
        /// long as another file names it repeatedly. Whoever writes a rule quotes its routine
        /// several times - once per rule of it; whoever only borrows a fact quotes it once.
        /// </summary>
        private static List<string> Implementers(List<Citation> citations)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);

            foreach (Citation citation in citations)
            {
                if (citation.IsReference || !IsRules(citation.File))
                    continue;

                counts.TryGetValue(citation.File, out int count);
                counts[citation.File] = count + 1;
            }

            int most = counts.Count == 0 ? 0 : counts.Values.Max();

            return counts
                .Where(pair => most < 2 || pair.Value > 1)
                .Select(pair => pair.Key)
                .OrderBy(file => file, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>
        /// The places worth looking at: named from at least two DIFFERENT engine-free files.
        /// One rules class plus a host, a tool or a check is the normal split and no suspect.
        /// </summary>
        private static List<KeyValuePair<string, List<Citation>>> Suspects(
            Dictionary<string, List<Citation>> byRoutine)
        {
            return byRoutine
                .Where(pair => Implementers(pair.Value).Count > 1)
                .OrderByDescending(pair => pair.Value.Select(citation => citation.File).Distinct().Count())
                .ThenBy(pair => pair.Key, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>The whole file.</summary>
        private static string Build(Dictionary<string, List<Citation>> byRoutine)
        {
            StringBuilder output = new StringBuilder();

            output.AppendLine("# Where the original is implemented");
            output.AppendLine();
            output.AppendLine("GENERATED by `Tools/UWRuleIndex` - do not edit. Rebuild with:");
            output.AppendLine();
            output.AppendLine("```");
            output.AppendLine("dotnet run --project Tools/UWRuleIndex");
            output.AppendLine("```");
            output.AppendLine();
            output.AppendLine("Every routine and label of UW.EXE that our sources quote, with the files that");
            output.AppendLine("quote it. Look here BEFORE building a rule: if the place is already listed, it");
            output.AppendLine("has an owner. Todo.md says what is missing, this says where something lives.");
            output.AppendLine();
            output.AppendLine("The disassembly itself is not part of the repository and must not be published;");
            output.AppendLine("what stands here are names and labels, never code.");
            output.AppendLine();

            List<KeyValuePair<string, List<Citation>>> all = Suspects(byRoutine);
            List<KeyValuePair<string, List<Citation>>> suspects = all
                .Where(pair => IsSuspect(pair.Value))
                .ToList();
            List<KeyValuePair<string, List<Citation>>> split = all.Except(suspects).ToList();

            output.AppendLine("## Named from more than one engine-free class");
            output.AppendLine();
            output.AppendLine("The signal for a rule implemented twice. Counted are only lines that do NOT point");
            output.AppendLine("somewhere else (\"see\", \"as in\", \"like\" and the rest of s_referenceWords) and do not");
            output.AppendLine("sit in an interface - otherwise every well cross-referenced rule would show up here.");
            output.AppendLine("A rules class together with its Unity host, a tool or a self-check is the normal");
            output.AppendLine("split and does not appear either.");
            output.AppendLine();

            output.AppendLine("### Look at these first");
            output.AppendLine();
            output.AppendLine("Two or more RULE classes on the same place of the original, and their pairing is");
            output.AppendLine("not declared as intended in s_expectedPairs. Everything here wants a look: either");
            output.AppendLine("the rule is written twice, or the pair belongs in that list with its reason.");
            output.AppendLine();
            Table(output, suspects);
            output.AppendLine();
            output.AppendLine("### Declared splits and table descriptions");
            output.AppendLine();
            output.AppendLine("Expected: either the pairing stands in s_expectedPairs with its reason, or one of");
            output.AppendLine("the files only describes what a byte of the game's tables means (s_describers).");
            output.AppendLine();
            Table(output, split);

            output.AppendLine();
            output.AppendLine("## All places, by segment");
            output.AppendLine();

            foreach (IGrouping<string, KeyValuePair<string, List<Citation>>> routineGroup in byRoutine
                .GroupBy(pair => pair.Key.Substring(0, 6))
                .OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                output.AppendLine("### " + routineGroup.Key);
                output.AppendLine();
                output.AppendLine("| Place | Files |");
                output.AppendLine("|---|---|");

                foreach (KeyValuePair<string, List<Citation>> routineEntry in routineGroup
                    .OrderBy(pair => pair.Key, StringComparer.Ordinal))
                {
                    output.AppendLine("| " + Label(routineEntry) + " | "
                        + string.Join(", ", routineEntry.Value.Select(o => o.File).Distinct()
                            .OrderBy(o => o, StringComparer.Ordinal).Select(Short)) + " |");
                }

                output.AppendLine();
            }

            return output.ToString();
        }

        /// <summary>
        /// A place worth looking at: more than one RULE file on it, and at least one of the
        /// pairs among them is not declared in s_expectedPairs.
        /// </summary>
        private static bool IsSuspect(List<Citation> citations)
        {
            List<string> rules = Implementers(citations)
                .Where(file => !IsDescriber(file))
                .ToList();

            return rules.Count > 1 && !IsDeclaredSplit(rules);
        }

        /// <summary>One of the two tables of the head section.</summary>
        private static void Table(StringBuilder output, List<KeyValuePair<string, List<Citation>>> rows)
        {
            if (rows.Count == 0)
            {
                output.AppendLine("None.");

                return;
            }

            output.AppendLine("| Place of the original | Engine-free files |");
            output.AppendLine("|---|---|");

            foreach (KeyValuePair<string, List<Citation>> pair in rows)
            {
                output.AppendLine("| " + Label(pair) + " | "
                    + string.Join(", ", Implementers(pair.Value).Select(Short)) + " |");
            }
        }

        /// <summary>The routine with the readable name our comments give it, if any does.</summary>
        private static string Label(KeyValuePair<string, List<Citation>> pair)
        {
            string name = pair.Value.Select(o => Name(o.Token))
                .FirstOrDefault(o => !string.IsNullOrEmpty(o));

            return string.IsNullOrEmpty(name)
                ? "`" + pair.Key + "`"
                : "`" + name + "` (" + pair.Key + ")";
        }

        /// <summary>The file without its folder, which is enough to recognise it.</summary>
        private static string Short(string file)
        {
            return Path.GetFileName(file);
        }
        /// <summary>What one scan found - see Scan.</summary>
        internal sealed class Result
        {
            /// <summary>The whole RULES-INDEX.md, ready to write.</summary>
            public string Markdown;

            /// <summary>How many times the sources name a place of the original.</summary>
            public int Citations;

            /// <summary>How many places that is.</summary>
            public int Places;

            /// <summary>Places named from more than one engine-free file.</summary>
            public int Shared;

            /// <summary>Of those, the ones worth looking at - see IsSuspect. Each entry is
            /// the place with the files that implement it.</summary>
            public List<string> Suspects = new List<string>();
        }

        /// <summary>
        /// Reads the sources under the project root and builds everything the index needs. No
        /// file is written; the caller decides what to do with it.
        /// </summary>
        internal static Result Scan(string root)
        {
            List<Citation> citations = Collect(root);

            if (citations.Count == 0)
                return null;

            // Group by the routine itself, without the readable name: the same place is quoted
            // once as seg007_1798_2C4A and once as NPCBehaviours_seg007_1798_2C4A.
            Dictionary<string, List<Citation>> byRoutine = new Dictionary<string, List<Citation>>(StringComparer.Ordinal);

            foreach (Citation citation in citations)
            {
                string key = Core(citation.Token);

                if (!byRoutine.TryGetValue(key, out List<Citation> list))
                {
                    list = new List<Citation>();
                    byRoutine[key] = list;
                }

                list.Add(citation);
            }

            List<KeyValuePair<string, List<Citation>>> shared = Suspects(byRoutine);

            Result result = new Result
            {
                Markdown = Build(byRoutine),
                Citations = citations.Count,
                Places = byRoutine.Count,
                Shared = shared.Count
            };

            foreach (KeyValuePair<string, List<Citation>> pair in shared)
            {
                if (IsSuspect(pair.Value))
                {
                    result.Suspects.Add(pair.Key + " in "
                        + string.Join(", ", Implementers(pair.Value).Select(Short)));
                }
            }

            return result;
        }

        /// <summary>
        /// Every place of the original our sources name, without the readable prefix. The
        /// coverage tool asks for this to see what of UW.EXE we have never touched.
        /// </summary>
        internal static HashSet<string> CollectCitedCores(string root)
        {
            HashSet<string> cores = new HashSet<string>(StringComparer.Ordinal);

            foreach (Citation citation in Collect(root))
                cores.Add(Core(citation.Token));

            return cores;
        }

        /// <summary>Where the index belongs.</summary>
        internal static string GetIndexPath(string root)
        {
            return Path.Combine(root, "Docs", "RULES-INDEX.md");
        }

        /// <summary>The project root from the caller's position - the folder with Assets.
        /// Public because the self-check has to find it too.</summary>
        internal static string FindProjectRoot()
        {
            return FindRoot();
        }
    }
}
