using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// What the character pages show (UWCharacterSheet) for the
    /// classic UWHudPanel, the modern original stats page, the modern panel's Character tab and the
    /// help window's Stats tab: both spellings, the six
    /// values with Unity's rounding, the skill list and its paging, the signature.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckCharacterSheet()
        {
            Check.Group("Character sheet (UWCharacterSheet - cleanup step 5.9)");

            UWPlayerFile player = UWPlayerRecordUw1.NewCharacter(new UWNewCharacter(Session.Rules)
            {
                Name = "Sir Selfcheck of the Abyss"
            });

            UWPlayerVitals.StartValues start = UWPlayerVitals.StartValues.Default;

            start.Strength = 21;
            start.Dexterity = 17;
            start.Intelligence = 14;
            start.Attack = 5;
            start.Level = 3;
            start.FallbackMaxHP = 30;
            start.FallbackCurrentHP = 12;

            UWPlayerVitals vitals = new UWPlayerVitals(null, Session);

            vitals.Initialise(null, start);
            vitals.SetMana(20, 8);

            UWCharacterSheet original = new UWCharacterSheet(UWCharacterSheet.SpellingEnum.Original, 6).Bind(null, player, vitals, UWGame.Uw1);
            UWCharacterSheet readable = new UWCharacterSheet(UWCharacterSheet.SpellingEnum.Readable).Bind(null, player, vitals, UWGame.Uw1);

            Check.Str("name: the original's page cuts to fifteen, upper case (STATS.C sp_hdr)", original.Name, "SIR SELFCHECK O");
            Check.Str("name: the readable pages keep it whole", readable.Name, "Sir Selfcheck of the Abyss");
            Check.Str("name: without one AVATAR / Avatar",
                new UWCharacterSheet(UWCharacterSheet.SpellingEnum.Original).Name + " " + new UWCharacterSheet(UWCharacterSheet.SpellingEnum.Readable).Name,
                "AVATAR Avatar");
            Check.Str("level: 3RD on the original's page", original.LevelText, "3RD");
            Check.Str("level: the modern panel's and the help window's lines", readable.ClassWithLevel + "|" + readable.LevelWithClass,
                ", level 3|Level 3 ");

            // Vitality 12 and mana 8 of 20: the vitals are whole numbers, the page shows them as such.
            string values = string.Empty;

            for (int row = 0; row < UWCharacterSheet.ValueCount; row++)
                values += original.Value(row) + ";";

            Check.Str("values: the original's page, a/b", values, "21;17;14;12/30;8/20;0;");
            Check.Str("values: the readable pages, a / b", readable.Value(3) + ";" + readable.Value(4), "12 / 30;8 / 20");
            Check.Str("values: past the six, nothing", original.Value(6) + original.Value(-1), string.Empty);
            Check.Str("values: the labels the modern panel and the help window write",
                string.Join(",", UWCharacterSheet.ValueLabels), "Strength,Dexterity,Intelligence,Vitality,Mana,Experience");

            // Without the strings: the original's page leaves a row empty, the readable ones say "?".
            original.TryGetSkill(0, out string name, out string value);
            Check.Str("skills: no word, no line on the original's page", name + "|" + value, "|");
            readable.TryGetSkill(0, out name, out value);
            Check.Str("skills: no word, '?' and the attack on the readable pages", name + "|" + value, "?|5");
            ExpectBool("skills: past the list, nothing", readable.TryGetSkill(UWCharacterSheet.SkillEntries, out name, out value)
                || name.Length + value.Length > 0, false);
            Check.Str("skills: entry 1 is the defence, the value alone", readable.SkillValue(1), vitals.Skills.Defence.ToString());

            // Paging: one entry per click, clamped to 0..14 for six rows (ovr145_445).
            ExpectBool("paging: back at the top does nothing", original.PageSkills(-1), false);
            ExpectBool("paging: forward moves one", original.PageSkills(1) && original.SkillOffset == 1 && original.EntryAtRow(5) == 6, true);

            for (int click = 0; click < 30; click++)
                original.PageSkills(1);

            ExpectInt("paging: the last page ends with entry 19", original.SkillOffset, 14);
            ExpectInt("paging: the readable pages show the whole list", readable.MaxSkillOffset, 0);

            // THE SECOND GAME'S ORIGINAL PAGE (UW2 plan, stage U5 step 1): the skill points first, 21 entries, the
            // offset 0 to 15 (uw2 STATS.C sp_skill row + skill_top - 1, mous_in_stat's mvcheck to 0xF).
            UWCharacterSheet second = new UWCharacterSheet(UWCharacterSheet.SpellingEnum.Original, 6).Bind(null, player, vitals, UWGame.Uw2);

            ExpectBool("uw2 page: the first row is the skill points", second.EntryAtRow(0) == UWCharacterSheet.PointsEntry
                && second.EntryAtRow(1) == 0, true);
            ExpectInt("uw2 page: 21 entries", second.ListLength, 21);
            ExpectInt("uw2 page: the offset up to 15 for six rows", second.MaxSkillOffset, 15);
            second.TryGetSkill(UWCharacterSheet.PointsEntry, out name, out value);
            Check.Str("uw2 page: no word for the points, no line", name + "|" + value, "|");

            for (int click = 0; click < 30; click++)
                second.PageSkills(1);

            ExpectBool("uw2 page: the last page ends with entry 19", second.SkillOffset == 15 && second.EntryAtRow(5) == 19, true);
            second.Bind(null, player, vitals, UWGame.Uw1);
            ExpectBool("uw2 page: back on the first game's list the offset stays on it", second.SkillOffset == 14
                && second.EntryAtRow(0) == 14, true);
            ExpectBool("uw2 page: the readable spelling keeps the first game's list",
                new UWCharacterSheet(UWCharacterSheet.SpellingEnum.Readable).Bind(null, player, vitals, UWGame.Uw2).EntryAtRow(0) == 0, true);

            // The signature follows every number shown.
            int before = original.Signature;

            vitals.SetMana(20, 9);
            ExpectBool("signature: mana changes it", original.Signature != before, true);
            ExpectInt("signature: without vitals 0", new UWCharacterSheet(UWCharacterSheet.SpellingEnum.Original).Signature, 0);
        }

        private void CheckCharacterSheetData(DataImport data)
        {
            Check.Group("Character sheet with the game's data (cleanup step 5.9)");

            UWPlayerFile player = UWPlayerRecordUw1.NewCharacter(new UWNewCharacter(Session.Rules)
            {
                Name = "Selfcheck", CharacterClass = 0
            });
            UWPlayerVitals vitals = new UWPlayerVitals(null, Session);

            vitals.Initialise(null, UWPlayerVitals.StartValues.Default);

            UWCharacterSheet original = new UWCharacterSheet(UWCharacterSheet.SpellingEnum.Original, 6).Bind(data.GameData.Texts, player, vitals, UWGame.Uw1);
            UWCharacterSheet readable = new UWCharacterSheet(UWCharacterSheet.SpellingEnum.Readable).Bind(data.GameData.Texts, player, vitals, UWGame.Uw1);

            Check.Str("class: upper case on the original's page", original.ClassName, "FIGHTER");
            Check.Str("class: the modern panel's line", readable.ClassWithLevel, "Fighter, level 1");
            Check.Str("class: the help window's line", readable.LevelWithClass, "Level 1 Fighter");

            original.TryGetSkill(original.EntryAtRow(0), out string name, out string value);
            Check.Str("skills: the original's first row, the word as the file has it", name,
                data.GameData.Texts.SkillName(0));
            Check.Str("skills: the readable pages in title case", readable.SkillName(0) + " " + readable.SkillName(19), "Attack Swimming");
            Check.Str("skills: the original's name alone as TryGetSkill's", original.SkillName(2), data.GameData.Texts.SkillName(2));
        }

        /// <summary>
        /// The stats page per game: the first game's measures are the ones the
        /// modern stats page has as constants; the second game's lines stand where RedispStat writes them (uw2
        /// STATS.C), and every point of the page pages the list as mous_in_stat does, written out here as the classic
        /// page of UWGameScreenUw2 computes it on the screen.
        /// </summary>
        private static void CheckStatsPageGeometry()
        {
            Check.Group("Stats page per game (UWStatsPageGeometry - UW2 plan stage U5 step 1)");

            UWStatsPageGeometry uw1 = UWStatsPageGeometry.Uw1;
            UWStatsPageGeometry uw2 = UWStatsPageGeometry.Uw2;

            Check.Str("uw1: the lines where the modern page had them",
                uw1.NameTop + " " + uw1.NameCentreX.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + uw1.ClassTop + " "
                + uw1.LabelLeft + " " + uw1.ValueRight + " " + uw1.ValueTop(0) + " " + uw1.ValueTop(5) + " " + uw1.SkillTop(0) + " "
                + uw1.SkillTop(5), "7 41.5 14 6 76 21 56 64 99");
            Check.Str("uw1: the paging strip, the bottom eight rows split at 37",
                uw1.PagingLeft + " " + uw1.PagingRight + " " + uw1.PagingTop + " " + uw1.PagingBottom + " " + uw1.PagingSplit, "0 83 106 114 37");
            Check.Str("uw2: the lines of RedispStat on the page (show at 0xEB, 0xC0)",
                uw2.NameTop + " " + uw2.NameCentreX.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + uw2.ClassTop + " "
                + uw2.LabelLeft + " " + uw2.ValueRight + " " + uw2.ValueTop(0) + " " + uw2.ValueTop(5) + " " + uw2.SkillTop(0) + " "
                + uw2.SkillTop(5), "3 41 10 5 74 17 52 60 95");
            Check.Str("uw2: the page and its colours", uw2.PageWidth + "x" + uw2.PageHeight + " " + uw2.ValueColourIndex + " "
                + uw2.SkillColourIndex + " " + uw2.IsPageOpaque + " " + uw1.IsPageOpaque, "79x112 196 201 True False");

            // Every row against the screen's y of RedispStat: sp_att (2 - i) * 7 + 0xA1, sp_hp 0x9A, sp_mp 0x93, sp_xp
            // 0x8C; sp_skill 0x84 - i * 7. A string's top y counted up, the page's top at row 7 of the screen.
            int[] valueY = { 0xAF, 0xA8, 0xA1, 0x9A, 0x93, 0x8C };
            int wrong = 0;

            for (int row = 0; row < 6; row++)
            {
                if (uw2.ValueTop(row) != 199 - valueY[row] - 7)
                    wrong++;

                if (uw2.SkillTop(row) != 199 - (0x84 - (row * 7)) - 7)
                    wrong++;
            }

            ExpectInt("uw2: every value and skill row as RedispStat's", wrong, 0);

            int differ = 0;
            int back = 0;
            int forward = 0;

            for (int row = 0; row < uw2.PageHeight; row++)
            {
                for (int x = 0; x < uw2.PageWidth; x++)
                {
                    // The classic page: the screen's x and y counted up, in the region from (0xF0, 0x51) to 0x13B, its
                    // bottom ten rows, left of 0x26 back.
                    int screenX = x + 0xEB;
                    int screenY = 199 - (row + 7);
                    int classic = 0;

                    if (screenX >= 0xF0 && screenX <= 0x13B && screenY >= 0x51 && screenY < 0x51 + 10)
                        classic = screenX - 0xF0 < 0x26 ? -1 : 1;

                    int ours = uw2.PagingStepAt(x + 0.5f, row + 0.5f);

                    if (ours != classic)
                        differ++;
                    else if (ours < 0)
                        back++;
                    else if (ours > 0)
                        forward++;
                }
            }

            ExpectInt("uw2: every pixel pages as mous_in_stat", differ, 0);
            // The region reaches to 0x13B, two columns past the page's 79: 36 of its 38 forward columns lie on the page.
            Check.Str("uw2: the strip's halves on the page, 38 columns back and 36 forward, ten rows", back + " " + forward, "380 360");
        }

        /// <summary>The second game's words on its original page (stage U5 step 1): its block 2, upper case.</summary>
        private void CheckUw2StatsPageWords(CheckContext context)
        {
            Check.Group("The second game's stats page words (UW2 plan stage U5 step 1)");

            if (context.Uw2DataPath == null)
            {
                Check.Pass("uw2", "no second game here: skipped");

                return;
            }

            UWStrings strings = new UWStrings(System.IO.File.ReadAllBytes(System.IO.Path.Combine(context.Uw2DataPath, "STRINGS.PAK")));
            UWPlayerFile player = UWPlayerRecordUw1.NewCharacter(new UWNewCharacter(Session.Rules)
            {
                Name = "Selfcheck", CharacterClass = 0
            });
            UWPlayerVitals vitals = new UWPlayerVitals(null, Session);

            vitals.Initialise(null, UWPlayerVitals.StartValues.Default);

            UWCharacterSheet sheet = new UWCharacterSheet(UWCharacterSheet.SpellingEnum.Original, 6).Bind(new UWGameTexts(strings, UWGameProfiles.Uw2), player, vitals, UWGame.Uw2);
            string rows = string.Empty;

            for (int row = 0; row < 4; row++)
            {
                sheet.TryGetSkill(sheet.EntryAtRow(row), out string name, out string value);
                rows += name + ";";
            }

            Check.Str("uw2: the class upper case (0x17 + class)", sheet.ClassName, "FIGHTER");
            Check.Str("uw2: the list's first rows, the skill points' word 0x1F + 100 first", rows, "SKILL PT;ATTACK;DEFENSE;BAREHAND;");
        }
    }
}
