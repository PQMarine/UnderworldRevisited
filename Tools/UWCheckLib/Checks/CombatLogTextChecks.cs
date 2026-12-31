using System.Collections.Generic;
using System.IO;
using System.Linq;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE COMBAT LOG'S WORDS: the lines as UWCombatLogText builds them - the player's
    /// blow with its part, critical, damage, death and experience; a creature's miss; lava; the markers; the detail line -
    /// the roles behind the words, the style table's rich text, a creature kind's name from its id in the current
    /// language (a pack's name, not the recorded one), German from Languages/de.tsv; and the view's list (UWCombatLogList): built
    /// once, the newest line again, the filters showing earlier lines, the line found for a scroll; repeated lines of one
    /// source grouped into one (the lava).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckCombatLogText(CheckContext context, DataImport data, UWNpc foe)
        {
            string name = UWCombatNames.GameName(Session.Game, data.GameData.Strings, foe);
            UWCombatParty player = new UWCombatParty(UWCritterCombat.PlayerCritterObjectId, UWCritterBrain.PlayerIndex, UWCombatNames.PlayerName, UWCombatNames.PlayerName);
            UWCombatParty foeParty = new UWCombatParty(foe.ID, 5, name, name);
            UWCombatParty bragit = new UWCombatParty(foe.ID, 6, "Bragit", "Bragit");
            List<UWCombatSegment> segments = new List<UWCombatSegment>();

            UWCombatEntry blow = new UWCombatEntry
            {
                Clock = 7 * UWCombatLog.ClockPerSecond + 100, Kind = UWCombatKind.PlayerBlow, Actor = player, Target = foeParty,
                Part = UWArmourProtection.PartHead, Result = UWCombatResult.Critical, Damage = 7, Source = "PlayerBlow", Death = true,
                Experience = 15, Roll = 25, Attack = 14, Defence = 9, Rolled = 9, Armour = 2, HitPointsLeft = 0
            };

            UWCombatLogText.Line(blow, data.GameData.Texts, segments);
            Check.Str("words: the player's blow", UWCombatLogText.Plain(segments),
                "0:07 You hit the " + name + " on the head, critical: 7 damage. It dies. +15 experience.");
            Check.Str("words: its roles", string.Join(",", segments.Select(segment => segment.Role.ToString())),
                "Time,Text,Hit,Target,Hit,Part,Critical,Text,DamageByPlayer,Text,Text,Death,Experience,Experience,Experience");

            string rich = UWCombatLogStyles.Rich(segments);

            ExpectBool("style: the player's damage yellow and bold", rich.Contains("<color=#ffd84d><b>7</b></color>"), true);
            ExpectBool("style: the time dimmed", rich.StartsWith("<color=#b4b4b4>0:07</color>"), true);
            ExpectBool("style: a name cannot open a tag",
                UWCombatLogStyles.Rich(new[] { new UWCombatSegment("<b>x", UWCombatRole.Actor) }) == "<color=#e6d6aa>(b)x</color>", true);

            UWCombatLogText.Detail(blow, segments);
            Check.Str("words: the detail line", UWCombatLogText.Plain(segments),
                "roll 25, attack 14, defence 9, rolled 9, armour 2, 0 hit points left");
            ExpectBool("style: the detail line dimmed", UWCombatLogStyles.Rich(segments, true).StartsWith("<color=#b4b4b4>roll "), true);

            UWCombatEntry miss = new UWCombatEntry
            {
                Clock = 125 * 60 * UWCombatLog.ClockPerSecond + 40 * UWCombatLog.ClockPerSecond, Kind = UWCombatKind.CreatureBlow,
                Actor = bragit, Target = player, Part = UWArmourProtection.PartBody, Result = UWCombatResult.Miss, Damage = 0
            };

            UWCombatLogText.Line(miss, data.GameData.Texts, segments);
            Check.Str("words: a named creature's miss", UWCombatLogText.Plain(segments), "2:05:40 Bragit misses you.");

            UWCombatEntry lava = new UWCombatEntry { Kind = UWCombatKind.Other, Target = player, Source = "Lava", Damage = 3, Death = true };

            int second = UWCombatLog.ClockPerSecond;

            Check.Str("time: as short as it goes", UWCombatLogText.TimeText(7 * second) + " | " + UWCombatLogText.TimeText(845 * second)
                + " | " + UWCombatLogText.TimeText((2 * 3600 + 14 * 60 + 5) * second)
                + " | " + UWCombatLogText.TimeText(((3L * 24 + 2) * 3600 + 14 * 60 + 5) * second), "0:07 | 14:05 | 2:14:05 | 3d 2:14:05");

            UWCombatLogText.Line(lava, data.GameData.Texts, segments);
            Check.Str("words: lava", UWCombatLogText.Plain(segments), "0:00 Lava hurts you: 3 damage. You die.");
            ExpectBool("style: damage on the player red", UWCombatLogStyles.Rich(segments).Contains("<color=#ff5c4d><b>3</b></color>"), true);

            UWCombatEntry hold = new UWCombatEntry { Kind = UWCombatKind.PlayerBlow, Actor = player, Target = foeParty, Source = "PowerHold" };

            UWCombatLogText.Line(hold, data.GameData.Texts, segments);
            Check.Str("words: a weapon's power (hand test 351)", UWCombatLogText.Plain(segments),
                "0:00 Your weapon casts Paralyze on the " + name + ".");

            UWCombatEntry heal = new UWCombatEntry { Kind = UWCombatKind.PlayerBlow, Actor = player, Target = foeParty, Source = "PowerHeal", Note = "4" };

            UWCombatLogText.Line(heal, data.GameData.Texts, segments);
            Check.Str("words: the healing power", UWCombatLogText.Plain(segments), "0:00 Your weapon heals you by 4.");
            ExpectBool("style: the healing blue", UWCombatLogStyles.Rich(segments).Contains("<color=#7fd4ff>4</color>"), true);

            UWCombatParty soldier = new UWCombatParty(foe.ID, 7, "soldier", "soldier");
            UWCombatEntry role = new UWCombatEntry
            {
                Kind = UWCombatKind.CreatureBlow, Actor = soldier, Target = player, Result = UWCombatResult.Miss
            };

            UWCombatLogText.Line(role, data.GameData.Texts, segments);
            Check.Str("words: a conversation name in lower case is a role (hand test 351)", UWCombatLogText.Plain(segments),
                "0:00 The soldier misses you.");

            UWCombatEntry leftOut = new UWCombatEntry { Kind = UWCombatKind.Marker, Marker = UWCombatMarker.LeftOut, Note = "saved-over" };

            UWCombatLogText.Line(leftOut, data.GameData.Texts, segments);
            Check.Str("words: a marker", UWCombatLogText.Plain(segments),
                "0:00 The earlier log of this save was left out: the save was written without it");
            UWCombatLogText.Detail(leftOut, segments);
            Check.Int("words: a marker has no detail line", segments.Count, 0);

            CheckCombatLogTextLanguage(context, data, foe, blow);
            CheckCombatLogList(data, player, foeParty);
            CheckCombatLogGroups(data, player, foeParty);
        }

        /// <summary>A kind's name from its id in the language of today; German from the project's file.</summary>
        private static void CheckCombatLogTextLanguage(CheckContext context, DataImport data, UWNpc foe, UWCombatEntry blow)
        {
            UWStrings strings = data.GameData.Strings;
            int index = foe.ID + 1;
            List<UWCombatSegment> segments = new List<UWCombatSegment>();

            if (strings.TryGetString(UWGameTexts.ObjectNameBlock, index, out string before))
            {
                try
                {
                    strings.KeepOriginal(UWGameTexts.ObjectNameBlock, index);
                    strings.Blocks[UWGameTexts.ObjectNameBlock].Strings[index] = "a_testname";
                    UWCombatLogText.Line(blow, data.GameData.Texts, segments);
                    Check.Str("language: a kind named by its id as the game shows it today", UWCombatLogText.Plain(segments),
                        "0:07 You hit the testname on the head, critical: 7 damage. It dies. +15 experience.");
                }
                finally
                {
                    strings.Blocks[UWGameTexts.ObjectNameBlock].Strings[index] = before;
                }
            }

            string root = CheckContext.ProjectRoot;

            if (root == null || !File.Exists(Path.Combine(root, "Languages", "de.tsv")))
            {
                Check.Pass("language: German", "skipped - no source tree");

                return;
            }

            try
            {
                UWText.UseLanguage("de", UWTextLanguageFile.Parse(File.ReadAllText(Path.Combine(root, "Languages", "de.tsv"))));
                UWCombatLogText.Line(blow, UWGameTexts.None, segments);
                Check.Str("language: German", UWCombatLogText.Plain(segments),
                    "0:07 Du triffst " + blow.Target.Name + " am Kopf, kritisch: 7 Schaden. Tödlich. +15 Erfahrung.");
            }
            finally
            {
                UWText.UseEnglish();
            }
        }

        /// <summary>The view's list: built once, the newest again, the filters, the scroll's first line.</summary>
        private void CheckCombatLogList(DataImport data, UWCombatParty player, UWCombatParty foe)
        {
            UWCombatLog log = new UWCombatLog(Session);
            List<UWCombatEntry> entries = new List<UWCombatEntry>();

            for (int at = 0; at < 6; at++)
            {
                bool mine = at % 2 == 0;

                entries.Add(new UWCombatEntry
                {
                    Clock = at * UWCombatLog.ClockPerSecond, Kind = mine ? UWCombatKind.PlayerBlow : UWCombatKind.CreatureBlow,
                    Actor = mine ? player : foe, Target = mine ? foe : player, Result = UWCombatResult.Hit, Damage = at,
                    Roll = mine ? 10 : -1
                });
            }

            log.ReplaceWith(entries);

            UWCombatLogList list = new UWCombatLogList();
            UWCombatFilter mineFilter = UWCombatFilter.PlayerBlows | UWCombatFilter.Details;

            list.Refresh(log, mineFilter, data.GameData.Texts, 0);
            Check.Int("list: built once", list.BuiltCount, 6);
            Check.Str("list: the player's lines", string.Join(",", list.Shown), "0,2,4");

            list.Layout(20f, 10f);
            Check.Str("list: three lines with their detail lines", list.Height.ToString(System.Globalization.CultureInfo.InvariantCulture), "90");
            Check.Int("list: the first line in sight at 0", list.FirstBelow(0f), 0);
            Check.Int("list: the first line in sight at 35", list.FirstBelow(35f), 1);
            Check.Int("list: the first line in sight below the end", list.FirstBelow(95f), 3);

            int counted = 0;
            System.Func<string, bool, int> rows = (rich, detail) => { counted++; return detail ? 1 : 2; };

            list.Layout(20f, 15f, 10f, 8f, 1, rows);
            Check.Str("list: wrapped lines take their rows (hand test 351)",
                list.Height.ToString(System.Globalization.CultureInfo.InvariantCulture), "135");
            Check.Int("list: each line and detail line counted once", counted, 6);
            list.Layout(20f, 15f, 10f, 8f, 1, rows);
            Check.Int("list: the same width counts nothing again", counted, 6);
            list.Layout(20f, 15f, 10f, 8f, 2, rows);
            Check.Int("list: another width counts anew", counted, 12);
            list.Layout(20f, 10f);

            ExpectBool("list: nothing new builds only the newest again", list.Refresh(log, mineFilter, data.GameData.Texts, 0) == false && list.BuiltCount == 7, true);

            list.Refresh(log, UWCombatFilter.All, data.GameData.Texts, 0);
            Check.Str("list: a filter switched on shows the earlier lines", string.Join(",", list.Shown), "0,1,2,3,4,5");
            Check.Int("list: a filter builds nothing new", list.BuiltCount, 8);

            log.Mark(UWCombatMarker.Loaded, "SAVE1", 0);
            list.Refresh(log, UWCombatFilter.CreatureBlows, data.GameData.Texts, 0);
            Check.Str("list: a marker shows whatever is chosen", string.Join(",", list.Shown), "1,3,5,6");

            list.Refresh(log, UWCombatFilter.CreatureBlows, data.GameData.Texts, 1);
            Check.Int("list: another language builds anew", list.BuiltCount, 8 + 1 + 1 + 7);
        }

        /// <summary>
        /// REPEATED LINES GROUPED (the second game's lava wrote a line per hit): lava on the player three times within the
        /// gap is one line with the damage added up and "(3 times)"; the player's blow between ends the run, a filter
        /// hiding it joins the runs; a longer pause, another source, a creature's line and a death start a new line; the
        /// group grows as new lines come, built anew only while it is the last.
        /// </summary>
        private void CheckCombatLogGroups(DataImport data, UWCombatParty player, UWCombatParty foe)
        {
            int second = UWCombatLog.ClockPerSecond;
            List<UWCombatEntry> entries = new List<UWCombatEntry>
            {
                Lava(player, 0, 1, 49, false),
                Lava(player, second / 4, 1, 48, false),
                Lava(player, second / 2, 2, 46, false),
                new UWCombatEntry
                {
                    Clock = second, Kind = UWCombatKind.PlayerBlow, Actor = player, Target = foe, Result = UWCombatResult.Hit,
                    Damage = 4, Source = "PlayerBlow"
                },
                Lava(player, second + second / 4, 1, 45, false),
                Lava(player, 5 * second, 1, 44, false),
                new UWCombatEntry
                {
                    Clock = 5 * second + 10, Kind = UWCombatKind.Other, Target = player, Result = UWCombatResult.Hit, Damage = 3,
                    Source = "Fall", HitPointsLeft = 41
                },
                Lava(foe, 5 * second + 20, 1, 9, false),
                Lava(player, 5 * second + 30, 1, 40, true),
                Lava(player, 5 * second + 40, 1, 0, false)
            };

            UWCombatLog log = new UWCombatLog(Session);
            UWCombatLogList list = new UWCombatLogList();
            List<UWCombatSegment> segments = new List<UWCombatSegment>();

            log.ReplaceWith(entries.Take(2));
            list.Refresh(log, UWCombatFilter.All, data.GameData.Texts, 0);
            Check.Str("groups: two lava hits are one line", string.Join(",", list.Shown) + " x" + list.TimesOf(0), "0 x2");

            log.ReplaceWith(entries);
            list.Refresh(log, UWCombatFilter.All, data.GameData.Texts, 0);
            Check.Str("groups: the lines shown", string.Join(",", Enumerable.Range(0, list.Shown.Count)
                .Select(shown => list.Shown[shown] + "x" + list.TimesOf(shown))), "0x3,3x1,4x1,5x1,6x1,7x1,8x1,9x1");

            UWCombatLogText.Line(UWCombatLogList.GroupOf(entries, 0, 2, UWCombatFilter.All), data.GameData.Texts, segments, 3);
            Check.Str("groups: the words", UWCombatLogText.Plain(segments), "0:00 Lava hurts you: 4 damage (3 times).");
            UWCombatLogText.Detail(UWCombatLogList.GroupOf(entries, 0, 2, UWCombatFilter.All), segments);
            Check.Str("groups: the detail line, the last hit points", UWCombatLogText.Plain(segments), "rolled 4, 46 hit points left");

            list.Refresh(log, UWCombatFilter.Other, data.GameData.Texts, 0);
            Check.Str("groups: a hidden blow joins the runs", string.Join(",", Enumerable.Range(0, list.Shown.Count)
                .Select(shown => list.Shown[shown] + "x" + list.TimesOf(shown))), "0x4,5x1,6x1,7x1,8x1,9x1");
            ExpectBool("groups: the text is the list's", list.MainOf(0).Contains("(4 times)"), true);
        }

        private static UWCombatEntry Lava(UWCombatParty target, int clock, int damage, int left, bool death)
        {
            return new UWCombatEntry
            {
                Clock = clock, Kind = UWCombatKind.Other, Target = target, Result = UWCombatResult.Hit, Damage = damage,
                Rolled = damage, Source = "Lava", HitPointsLeft = left, Death = death
            };
        }
    }
}
