using System.Collections.Generic;
using System.IO;
using System.Linq;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE COMBAT LOG'S WORDS (Todo 11.11, step L2, 2026-12-08): the lines as UWCombatLogText builds them - the player's
    /// blow with its part, critical, damage, death and experience; a creature's miss; lava; the markers; the detail line -
    /// the roles behind the words, the style table's rich text, a creature kind's name from its id in the language of today
    /// (a pack's name, not the recorded one), German from Languages/de.tsv; and the view's list (UWCombatLogList): built
    /// once, the newest line again, the filters showing earlier lines, the line found for a scroll; repeated lines of one
    /// source grouped into one (the lava, 2026-12-09).
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckCombatLogText(CheckContext pOContext, DataImport pOData, UWNpc pOFoe)
        {
            string lsName = UWCombatNames.GameName(pOData.Strings, pOFoe);
            UWCombatParty lOPlayer = new UWCombatParty(UWCritterCombat.PlayerCritterObjectId, UWCritterBrain.PlayerIndex, UWCombatNames.PlayerName, UWCombatNames.PlayerName);
            UWCombatParty lOFoe = new UWCombatParty(pOFoe.ID, 5, lsName, lsName);
            UWCombatParty lOBragit = new UWCombatParty(pOFoe.ID, 6, "Bragit", "Bragit");
            List<UWCombatSegment> lOSegments = new List<UWCombatSegment>();

            UWCombatEntry lOBlow = new UWCombatEntry
            {
                Clock = 7 * UWCombatLog.ClockPerSecond + 100, Kind = UWCombatKind.PlayerBlow, Actor = lOPlayer, Target = lOFoe,
                Part = UWArmourProtection.PartHead, Result = UWCombatResult.Critical, Damage = 7, Source = "PlayerBlow", Death = true,
                Experience = 15, Roll = 25, Attack = 14, Defence = 9, Rolled = 9, Armour = 2, HitPointsLeft = 0
            };

            UWCombatLogText.Line(lOBlow, pOData, lOSegments);
            Check.Str("words: the player's blow", UWCombatLogText.Plain(lOSegments),
                "0:07 You hit the " + lsName + " on the head, critical: 7 damage. It dies. +15 experience.");
            Check.Str("words: its roles", string.Join(",", lOSegments.Select(pOSegment => pOSegment.Role.ToString())),
                "Time,Text,Hit,Target,Hit,Part,Critical,Text,DamageByPlayer,Text,Text,Death,Experience,Experience,Experience");

            string lsRich = UWCombatLogStyles.Rich(lOSegments);

            fExpectBool("style: the player's damage yellow and bold", lsRich.Contains("<color=#ffd84d><b>7</b></color>"), true);
            fExpectBool("style: the time dimmed", lsRich.StartsWith("<color=#b4b4b4>0:07</color>"), true);
            fExpectBool("style: a name cannot open a tag",
                UWCombatLogStyles.Rich(new[] { new UWCombatSegment("<b>x", UWCombatRole.Actor) }) == "<color=#e6d6aa>(b)x</color>", true);

            UWCombatLogText.Detail(lOBlow, lOSegments);
            Check.Str("words: the detail line", UWCombatLogText.Plain(lOSegments),
                "roll 25, attack 14, defence 9, rolled 9, armour 2, 0 hit points left");
            fExpectBool("style: the detail line dimmed", UWCombatLogStyles.Rich(lOSegments, true).StartsWith("<color=#b4b4b4>roll "), true);

            UWCombatEntry lOMiss = new UWCombatEntry
            {
                Clock = 125 * 60 * UWCombatLog.ClockPerSecond + 40 * UWCombatLog.ClockPerSecond, Kind = UWCombatKind.CreatureBlow,
                Actor = lOBragit, Target = lOPlayer, Part = UWArmourProtection.PartBody, Result = UWCombatResult.Miss, Damage = 0
            };

            UWCombatLogText.Line(lOMiss, pOData, lOSegments);
            Check.Str("words: a named creature's miss", UWCombatLogText.Plain(lOSegments), "2:05:40 Bragit misses you.");

            UWCombatEntry lOLava = new UWCombatEntry { Kind = UWCombatKind.Other, Target = lOPlayer, Source = "Lava", Damage = 3, Death = true };

            int liSecond = UWCombatLog.ClockPerSecond;

            Check.Str("time: as short as it goes", UWCombatLogText.TimeText(7 * liSecond) + " | " + UWCombatLogText.TimeText(845 * liSecond)
                + " | " + UWCombatLogText.TimeText((2 * 3600 + 14 * 60 + 5) * liSecond)
                + " | " + UWCombatLogText.TimeText(((3L * 24 + 2) * 3600 + 14 * 60 + 5) * liSecond), "0:07 | 14:05 | 2:14:05 | 3d 2:14:05");

            UWCombatLogText.Line(lOLava, pOData, lOSegments);
            Check.Str("words: lava", UWCombatLogText.Plain(lOSegments), "0:00 Lava hurts you: 3 damage. You die.");
            fExpectBool("style: damage on the player red", UWCombatLogStyles.Rich(lOSegments).Contains("<color=#ff5c4d><b>3</b></color>"), true);

            UWCombatEntry lOHold = new UWCombatEntry { Kind = UWCombatKind.PlayerBlow, Actor = lOPlayer, Target = lOFoe, Source = "PowerHold" };

            UWCombatLogText.Line(lOHold, pOData, lOSegments);
            Check.Str("words: a weapon's power (hand test 351)", UWCombatLogText.Plain(lOSegments),
                "0:00 Your weapon casts Paralyze on the " + lsName + ".");

            UWCombatEntry lOHeal = new UWCombatEntry { Kind = UWCombatKind.PlayerBlow, Actor = lOPlayer, Target = lOFoe, Source = "PowerHeal", Note = "4" };

            UWCombatLogText.Line(lOHeal, pOData, lOSegments);
            Check.Str("words: the healing power", UWCombatLogText.Plain(lOSegments), "0:00 Your weapon heals you by 4.");
            fExpectBool("style: the healing blue", UWCombatLogStyles.Rich(lOSegments).Contains("<color=#7fd4ff>4</color>"), true);

            UWCombatParty lOSoldier = new UWCombatParty(pOFoe.ID, 7, "soldier", "soldier");
            UWCombatEntry lORole = new UWCombatEntry
            {
                Kind = UWCombatKind.CreatureBlow, Actor = lOSoldier, Target = lOPlayer, Result = UWCombatResult.Miss
            };

            UWCombatLogText.Line(lORole, pOData, lOSegments);
            Check.Str("words: a conversation name in lower case is a role (hand test 351)", UWCombatLogText.Plain(lOSegments),
                "0:00 The soldier misses you.");

            UWCombatEntry lOLeftOut = new UWCombatEntry { Kind = UWCombatKind.Marker, Marker = UWCombatMarker.LeftOut, Note = "saved-over" };

            UWCombatLogText.Line(lOLeftOut, pOData, lOSegments);
            Check.Str("words: a marker", UWCombatLogText.Plain(lOSegments),
                "0:00 The earlier log of this save was left out: the save was written without it");
            UWCombatLogText.Detail(lOLeftOut, lOSegments);
            Check.Int("words: a marker has no detail line", lOSegments.Count, 0);

            fCheckCombatLogTextLanguage(pOContext, pOData, pOFoe, lOBlow);
            fCheckCombatLogList(pOData, lOPlayer, lOFoe);
            fCheckCombatLogGroups(pOData, lOPlayer, lOFoe);
        }

        /// <summary>A kind's name from its id in the language of today; German from the project's file.</summary>
        private static void fCheckCombatLogTextLanguage(CheckContext pOContext, DataImport pOData, UWNpc pOFoe, UWCombatEntry pOBlow)
        {
            UWStrings lOStrings = pOData.Strings;
            int liIndex = pOFoe.ID + 1;
            List<UWCombatSegment> lOSegments = new List<UWCombatSegment>();

            if (lOStrings.TryGetString(UWText.ObjectNameBlock, liIndex, out string lsBefore))
            {
                try
                {
                    lOStrings.KeepOriginal(UWText.ObjectNameBlock, liIndex);
                    lOStrings.Blocks[UWText.ObjectNameBlock].Strings[liIndex] = "a_testname";
                    UWCombatLogText.Line(pOBlow, pOData, lOSegments);
                    Check.Str("language: a kind named by its id as the game shows it today", UWCombatLogText.Plain(lOSegments),
                        "0:07 You hit the testname on the head, critical: 7 damage. It dies. +15 experience.");
                }
                finally
                {
                    lOStrings.Blocks[UWText.ObjectNameBlock].Strings[liIndex] = lsBefore;
                }
            }

            string lsRoot = CheckContext.ProjectRoot;

            if (lsRoot == null || !File.Exists(Path.Combine(lsRoot, "Languages", "de.tsv")))
            {
                Check.Pass("language: German", "skipped - no source tree");

                return;
            }

            try
            {
                UWText.UseLanguage("de", UWTextLanguageFile.Parse(File.ReadAllText(Path.Combine(lsRoot, "Languages", "de.tsv"))));
                UWCombatLogText.Line(pOBlow, null, lOSegments);
                Check.Str("language: German", UWCombatLogText.Plain(lOSegments),
                    "0:07 Du triffst " + pOBlow.Target.Name + " am Kopf, kritisch: 7 Schaden. Tödlich. +15 Erfahrung.");
            }
            finally
            {
                UWText.UseEnglish();
            }
        }

        /// <summary>The view's list: built once, the newest again, the filters, the scroll's first line.</summary>
        private static void fCheckCombatLogList(DataImport pOData, UWCombatParty pOPlayer, UWCombatParty pOFoe)
        {
            UWCombatLog lOLog = new UWCombatLog();
            List<UWCombatEntry> lOEntries = new List<UWCombatEntry>();

            for (int liAt = 0; liAt < 6; liAt++)
            {
                bool lbMine = liAt % 2 == 0;

                lOEntries.Add(new UWCombatEntry
                {
                    Clock = liAt * UWCombatLog.ClockPerSecond, Kind = lbMine ? UWCombatKind.PlayerBlow : UWCombatKind.CreatureBlow,
                    Actor = lbMine ? pOPlayer : pOFoe, Target = lbMine ? pOFoe : pOPlayer, Result = UWCombatResult.Hit, Damage = liAt,
                    Roll = lbMine ? 10 : -1
                });
            }

            lOLog.ReplaceWith(lOEntries);

            UWCombatLogList lOList = new UWCombatLogList();
            UWCombatFilter leMine = UWCombatFilter.PlayerBlows | UWCombatFilter.Details;

            lOList.Refresh(lOLog, leMine, pOData, 0);
            Check.Int("list: built once", lOList.BuiltCount, 6);
            Check.Str("list: the player's lines", string.Join(",", lOList.Shown), "0,2,4");

            lOList.Layout(20f, 10f);
            Check.Str("list: three lines with their detail lines", lOList.Height.ToString(System.Globalization.CultureInfo.InvariantCulture), "90");
            Check.Int("list: the first line in sight at 0", lOList.FirstBelow(0f), 0);
            Check.Int("list: the first line in sight at 35", lOList.FirstBelow(35f), 1);
            Check.Int("list: the first line in sight below the end", lOList.FirstBelow(95f), 3);

            int liCounted = 0;
            System.Func<string, bool, int> lFRows = (psRich, pbDetail) => { liCounted++; return pbDetail ? 1 : 2; };

            lOList.Layout(20f, 15f, 10f, 8f, 1, lFRows);
            Check.Str("list: wrapped lines take their rows (hand test 351)",
                lOList.Height.ToString(System.Globalization.CultureInfo.InvariantCulture), "135");
            Check.Int("list: each line and detail line counted once", liCounted, 6);
            lOList.Layout(20f, 15f, 10f, 8f, 1, lFRows);
            Check.Int("list: the same width counts nothing again", liCounted, 6);
            lOList.Layout(20f, 15f, 10f, 8f, 2, lFRows);
            Check.Int("list: another width counts anew", liCounted, 12);
            lOList.Layout(20f, 10f);

            fExpectBool("list: nothing new builds only the newest again", lOList.Refresh(lOLog, leMine, pOData, 0) == false && lOList.BuiltCount == 7, true);

            lOList.Refresh(lOLog, UWCombatFilter.All, pOData, 0);
            Check.Str("list: a filter switched on shows the earlier lines", string.Join(",", lOList.Shown), "0,1,2,3,4,5");
            Check.Int("list: a filter builds nothing new", lOList.BuiltCount, 8);

            lOLog.Mark(UWCombatMarker.Loaded, "SAVE1", 0);
            lOList.Refresh(lOLog, UWCombatFilter.CreatureBlows, pOData, 0);
            Check.Str("list: a marker shows whatever is chosen", string.Join(",", lOList.Shown), "1,3,5,6");

            lOList.Refresh(lOLog, UWCombatFilter.CreatureBlows, pOData, 1);
            Check.Int("list: another language builds anew", lOList.BuiltCount, 8 + 1 + 1 + 7);
        }

        /// <summary>
        /// REPEATED LINES GROUPED (the second game's lava wrote a line per hit): lava on the player three times within the
        /// gap is one line with the damage added up and "(3 times)"; the player's blow between ends the run, a filter
        /// hiding it joins the runs; a longer pause, another source, a creature's line and a death start a new line; the
        /// group grows as new lines come, built anew only while it is the last.
        /// </summary>
        private static void fCheckCombatLogGroups(DataImport pOData, UWCombatParty pOPlayer, UWCombatParty pOFoe)
        {
            int liSecond = UWCombatLog.ClockPerSecond;
            List<UWCombatEntry> lOEntries = new List<UWCombatEntry>
            {
                fLava(pOPlayer, 0, 1, 49, false),
                fLava(pOPlayer, liSecond / 4, 1, 48, false),
                fLava(pOPlayer, liSecond / 2, 2, 46, false),
                new UWCombatEntry
                {
                    Clock = liSecond, Kind = UWCombatKind.PlayerBlow, Actor = pOPlayer, Target = pOFoe, Result = UWCombatResult.Hit,
                    Damage = 4, Source = "PlayerBlow"
                },
                fLava(pOPlayer, liSecond + liSecond / 4, 1, 45, false),
                fLava(pOPlayer, 5 * liSecond, 1, 44, false),
                new UWCombatEntry
                {
                    Clock = 5 * liSecond + 10, Kind = UWCombatKind.Other, Target = pOPlayer, Result = UWCombatResult.Hit, Damage = 3,
                    Source = "Fall", HitPointsLeft = 41
                },
                fLava(pOFoe, 5 * liSecond + 20, 1, 9, false),
                fLava(pOPlayer, 5 * liSecond + 30, 1, 40, true),
                fLava(pOPlayer, 5 * liSecond + 40, 1, 0, false)
            };

            UWCombatLog lOLog = new UWCombatLog();
            UWCombatLogList lOList = new UWCombatLogList();
            List<UWCombatSegment> lOSegments = new List<UWCombatSegment>();

            lOLog.ReplaceWith(lOEntries.Take(2));
            lOList.Refresh(lOLog, UWCombatFilter.All, pOData, 0);
            Check.Str("groups: two lava hits are one line", string.Join(",", lOList.Shown) + " x" + lOList.TimesOf(0), "0 x2");

            lOLog.ReplaceWith(lOEntries);
            lOList.Refresh(lOLog, UWCombatFilter.All, pOData, 0);
            Check.Str("groups: the lines shown", string.Join(",", Enumerable.Range(0, lOList.Shown.Count)
                .Select(piShown => lOList.Shown[piShown] + "x" + lOList.TimesOf(piShown))), "0x3,3x1,4x1,5x1,6x1,7x1,8x1,9x1");

            UWCombatLogText.Line(UWCombatLogList.GroupOf(lOEntries, 0, 2, UWCombatFilter.All), pOData, lOSegments, 3);
            Check.Str("groups: the words", UWCombatLogText.Plain(lOSegments), "0:00 Lava hurts you: 4 damage (3 times).");
            UWCombatLogText.Detail(UWCombatLogList.GroupOf(lOEntries, 0, 2, UWCombatFilter.All), lOSegments);
            Check.Str("groups: the detail line, the last hit points", UWCombatLogText.Plain(lOSegments), "rolled 4, 46 hit points left");

            lOList.Refresh(lOLog, UWCombatFilter.Other, pOData, 0);
            Check.Str("groups: a hidden blow joins the runs", string.Join(",", Enumerable.Range(0, lOList.Shown.Count)
                .Select(piShown => lOList.Shown[piShown] + "x" + lOList.TimesOf(piShown))), "0x4,5x1,6x1,7x1,8x1,9x1");
            fExpectBool("groups: the text is the list's", lOList.MainOf(0).Contains("(4 times)"), true);
        }

        private static UWCombatEntry fLava(UWCombatParty pOTarget, int piClock, int piDamage, int piLeft, bool pbDeath)
        {
            return new UWCombatEntry
            {
                Clock = piClock, Kind = UWCombatKind.Other, Target = pOTarget, Result = UWCombatResult.Hit, Damage = piDamage,
                Rolled = piDamage, Source = "Lava", HitPointsLeft = piLeft, Death = pbDeath
            };
        }
    }
}
