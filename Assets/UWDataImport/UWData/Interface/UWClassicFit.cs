#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FIT CHECK OF THE CLASSIC FIXED BOXES: a game string drawn in an
    /// original pixel font into a box of fixed width is clipped where it is wider (the raster draws no
    /// wider than its box, UWTextRaster.Render) - the German "Streitkolbe" would lose its end on a character
    /// creation button. This measures, engine-free, every such string in the places the classic look
    /// draws them, in the font of that place, against the box, so a translation shows its overflows
    /// before it is played (uwdump fit, uwdump validate-tsv's warnings, the self-check).
    ///
    /// THE PLACES COVERED: character creation (UWCharacterCreationScreen, the creation font FONTCHAR.SYS):
    /// the questions, the choice buttons (every answer of CHRGEN.DAT, every skill a class chooses from,
    /// the manual attributes' "Str +" and the port's "done"), the sex and class line, the attribute
    /// labels, the skill list and the name prompt; the classic panel's stats page (UWHudPanel, the italic
    /// font FONT5X6I.SYS, upper case): the class name beside the level and the skill names beside their
    /// value. The boxes are the constants below, which the screens use themselves.
    /// </summary>
    public sealed class UWClassicFit
    {
        private readonly UWGameSession _session;

        /// <summary>A measuring with a session's data: its fonts, its character creation.</summary>
        public UWClassicFit(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>Character creation's boxes, in the creation screen's pixels (UWCharacterCreationScreen).</summary>
        public static class Creation
        {
            /// <summary>A choice button (CHRBTNS.GR 0), the answer centred on it.</summary>
            public const int ButtonWidth = 67;

            /// <summary>The question above the buttons, centred, as wide as the right page.</summary>
            public const int QuestionWidth = 140;

            /// <summary>The name on the left page and the typed name.</summary>
            public const int LabelWidth = 120;

            public const int ValueWidth = 30;

            /// <summary>The sex and the class on the left page, each its own line.</summary>
            public const int SexClassWidth = ValueWidth * 2;

            /// <summary>The attribute labels (Str: Dex: Int: Vit:) left of their values.</summary>
            public const int StatLabelWidth = ValueWidth + 10;

            /// <summary>The skill list on the left page.</summary>
            public const int SkillLabelWidth = LabelWidth - 20;

            /// <summary>The name question's prompt ("Name: ") in the name box.</summary>
            public const int NamePromptWidth = ValueWidth + 10;
        }

        /// <summary>One string in one place.</summary>
        public sealed class Entry
        {
            /// <summary>Where it is drawn ("creation button" ...).</summary>
            public string Place = string.Empty;

            /// <summary>"block:index" of a game string, or the id of a port text.</summary>
            public string Key = string.Empty;

            /// <summary>The text as drawn (upper case where the place writes it so).</summary>
            public string Text = string.Empty;

            public int Width;

            public int Box;

            /// <summary>More lines than the box holds (the pictures' words, MeasurePictures).</summary>
            public bool OverRows;

            public bool IsOver => Width > Box || OverRows;

            /// <summary>The characters of the text the place's font cannot draw here, each once:
            /// a language's own font (grammar.rule.font) is rasterised by the game only, so outside it - uwdump,
            /// the self-check - a Chinese or Japanese character has no glyph and no width, and the text's
            /// Width says nothing. Empty when every character was measured.</summary>
            public string Missing = string.Empty;

            public bool IsUnmeasured => Missing.Length > 0;
        }

        /// <summary>The questions of CHRGEN.DAT that ask with buttons (sex, handedness, class, skill,
        /// difficulty, keep) and the name question.</summary>
        private static readonly int[] s_buttonQuestions = { 0, 1, 2, 3, 5, 7 };

        private const int NameQuestion = 6;

        /// <summary>The skill question, whose answers in CHRGEN.DAT are a placeholder (the skills come from SKILLS.DAT).</summary>
        private const int SkillQuestion = 3;

        /// <summary>
        /// THE WORDS OF THE PICTURES (UWPictureWords): every box whose text in the language in
        /// force differs from the English, its widest line against the box's width and its lines against its
        /// rows - the boxes are the buttons of the options panel, written in FONT4X5P. A text the language
        /// leaves English is not measured: the picture stays as it is.
        /// </summary>
        public static List<Entry> MeasurePictures(UWPictureWords words)
        {
            List<Entry> entries = new List<Entry>();
            HashSet<string> seen = new HashSet<string>();

            if (words == null)
                return entries;

            foreach ((UWTexture.TextureTypes Type, int Index) picture in words.Pictures)
            {
                foreach (UWPictureWords.Box box in words.BoxesOf(picture.Type, picture.Index) ?? System.Array.Empty<UWPictureWords.Box>())
                {
                    string text = UWText.T(box.TextId);

                    if (text == UWText.English(box.TextId) || !seen.Add(box.TextId + "|" + box.Width + "x" + box.Height))
                        continue;

                    bool fits = words.Fits(box, text, out int widest, out int lines);

                    entries.Add(new Entry
                    {
                        Place = "picture " + picture.Type + ".GR " + picture.Index.ToString("X2") + " (" + lines + " lines in " + box.Height + " rows)",
                        Key = box.TextId, Text = text, Width = widest, Box = box.Width, OverRows = !fits && widest <= box.Width
                    });
                }
            }

            return entries;
        }

        /// <summary>Every string of the places covered, measured. The texts are the game's (a
        /// game-text pack laid over them shows the language), the fonts the session's; a place without its font is left out.</summary>
        public List<Entry> Measure(UWGameTexts texts)
        {
            List<Entry> entries = new List<Entry>();
            HashSet<string> seen = new HashSet<string>();
            UWFonts? fonts = _session.Data?.Fonts;
            UWFont? creation = fonts != null ? fonts.Get(UWFonts.FontType.CharacterGeneration) : null;
            UWFont? italic = fonts != null ? fonts.Get(UWFonts.FontType.Italic) : null;

            if (creation != null && creation.IsLoaded)
                CreationPage(entries, seen, texts, creation);

            if (italic != null && italic.IsLoaded)
                StatsPage(entries, seen, texts, italic);

            return entries;
        }

        private static void Add(List<Entry> entries, HashSet<string> seen, string place, string key, string? text, UWFont font, int box)
        {
            if (string.IsNullOrEmpty(text) || !seen.Add(place + "|" + key))
                return;

            // Blanks at the end ("Name: ") draw nothing: a box may cut them.
            entries.Add(new Entry
            {
                Place = place, Key = key, Text = text, Width = font.MeasureText(text.TrimEnd(), 0, UWTextLayout.CharacterSpacing), Box = box,
                Missing = Missing(text, font)
            });
        }

        /// <summary>The characters of a text a font has no glyph for (its own, its base letters, the
        /// language's font where one is in force), each once.</summary>
        private static string Missing(string text, UWFont font)
        {
            System.Text.StringBuilder? missing = null;

            foreach (char letter in text)
            {
                if (letter <= ' ' || font.TryGetGlyph(letter, out UWFont.Glyph _))
                    continue;

                missing = missing ?? new System.Text.StringBuilder();

                if (missing.ToString().IndexOf(letter) < 0)
                    missing.Append(letter);
            }

            return missing == null ? string.Empty : missing.ToString();
        }

        private static string Key(int index)
        {
            return UWGameTexts.CharacterWordsBlock + ":" + index;
        }

        private static string? Word(UWGameTexts texts, int index)
        {
            return texts.Block(UWGameTexts.CharacterWordsBlock, index, null);
        }

        private void CreationPage(List<Entry> entries, HashSet<string> seen, UWGameTexts texts, UWFont font)
        {
            UWMiscDataFiles? misc = _session.Data?.MiscDataFiles;
            UWCharacterGeneration generation = new UWCharacterGeneration(texts, misc, _session);

            if (generation.IsLoaded)
            {
                foreach (int question in s_buttonQuestions)
                {
                    int text = generation.QuestionStringIndex(question);

                    Add(entries, seen, "creation question", Key(text), Word(texts, text), font, Creation.QuestionWidth);

                    if (question == SkillQuestion)
                        continue;

                    foreach (int choice in generation.ChoiceStringIndices(question))
                        Add(entries, seen, "creation button", Key(choice), Word(texts, choice), font, Creation.ButtonWidth);
                }

                int prompt = generation.QuestionStringIndex(NameQuestion);

                Add(entries, seen, "creation name prompt", Key(prompt), Word(texts, prompt), font, Creation.NamePromptWidth);
            }

            // The skills a class chooses from are buttons; every skill is a line of the list.
            if (misc != null && misc.SkillChoices.IsLoaded)
            {
                for (int playerClass = 0; playerClass < UWCharacterGeneration.ClassCount; playerClass++)
                {
                    foreach (byte[] group in misc.SkillChoices.GetGroups(playerClass) ?? System.Array.Empty<byte[]>())
                    {
                        if (group.Length < 2)
                            continue;

                        foreach (byte skill in group)
                            Add(entries, seen, "creation button", Key(UWStringIds.SkillNameBase + skill),
                                texts.SkillName(skill), font, Creation.ButtonWidth);
                    }
                }
            }

            for (int skill = 0; skill < UWCharacterText.SkillEntryCount; skill++)
                Add(entries, seen, "creation skill list", Key(UWStringIds.SkillNameBase + skill), texts.SkillName(skill),
                    font, Creation.SkillLabelWidth);

            for (int sex = 0; sex < 2; sex++)
                Add(entries, seen, "creation sex/class line", Key(UWCharacterGeneration.SexStringBase + sex),
                    Word(texts, UWCharacterGeneration.SexStringBase + sex), font, Creation.SexClassWidth);

            for (int playerClass = 0; playerClass < UWCharacterGeneration.ClassCount; playerClass++)
                Add(entries, seen, "creation sex/class line", Key(UWStringIds.ClassNameBase + playerClass),
                    texts.ClassName(playerClass), font, Creation.SexClassWidth);

            for (int attribute = 0; attribute < UWCharacterGeneration.AttributeLabelCount; attribute++)
            {
                int index = UWCharacterGeneration.AttributeStringBase + attribute;
                string? label = Word(texts, index);

                Add(entries, seen, "creation attribute label", Key(index), label, font, Creation.StatLabelWidth);

                // The manual attributes' buttons (off by default): the first three labels with + and -.
                if (attribute < 3 && label != null)
                    Add(entries, seen, "creation button", Key(index) + " +", label.Trim().TrimEnd(':') + " +", font, Creation.ButtonWidth);
            }

            Add(entries, seen, "creation button", UWCharacterGeneration.DoneTextId, UWText.T(UWCharacterGeneration.DoneTextId), font, Creation.ButtonWidth);
            Add(entries, seen, "creation question", UWCharacterGeneration.PointsLeftTextId, UWText.T(UWCharacterGeneration.PointsLeftTextId) + "99",
                font, Creation.QuestionWidth);
        }

        /// <summary>The highest level whose ordinal the stats page can show beside the class.</summary>
        private const int HighestLevel = 16;

        /// <summary>The widest value of the skill list.</summary>
        private const string WidestSkillValue = "30";

        /// <summary>
        /// The classic panel's stats page: the class from UWClassicLayout.Stats.LabelLeft up to the level,
        /// right-aligned at LevelRight - the box is what the widest ordinal (1ST to 16TH) leaves less a space;
        /// a skill name up to its value, right-aligned at ValueRight - what "30" leaves less a space. Both
        /// upper case, as the page writes them (UWCharacterSheet, the original's spelling).
        /// </summary>
        private static void StatsPage(List<Entry> entries, HashSet<string> seen, UWGameTexts texts, UWFont font)
        {
            int level = 0;

            for (int at = 1; at <= HighestLevel; at++)
                level = Math.Max(level, UWTextRaster.TightWidth(font, UWCharacterText.Ordinal(at)));

            int classBox = UWClassicLayout.Stats.LevelRight - level - font.SpaceWidth - UWClassicLayout.Stats.LabelLeft;
            int skillBox = UWClassicLayout.Stats.ValueRight - UWTextRaster.TightWidth(font, WidestSkillValue) - font.SpaceWidth
                - UWClassicLayout.Stats.LabelLeft;

            for (int playerClass = 0; playerClass < UWCharacterGeneration.ClassCount; playerClass++)
                Add(entries, seen, "stats page class", Key(UWStringIds.ClassNameBase + playerClass),
                    UWText.AllCaps(texts.ClassName(playerClass)), font, classBox);

            for (int skill = 0; skill < UWCharacterText.SkillEntryCount; skill++)
                Add(entries, seen, "stats page skill", Key(UWStringIds.SkillNameBase + skill),
                    UWText.AllCaps(texts.SkillName(skill)), font, skillBox);
        }
    }
}
