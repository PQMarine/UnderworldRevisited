using System.Collections;
using UnderworldRevisited.Uw1;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE VICTORY SCREENS after the end sequence: WIN1.BYT, then WIN2.BYT with the character's stats, each until a key or a
    /// click. UWIntroPlayer.PlayVictoryScreens starts it (the input lock and the pointer stay
    /// there); the pictures go through UWCutsceneView.
    /// </summary>
    public sealed class UWVictoryScreens
    {
        private readonly UWIntroPlayer _player;

        private readonly UWCutsceneView _view;

        public UWVictoryScreens(UWIntroPlayer player, UWCutsceneView view)
        {
            _player = player;
            _view = view;
        }

        /// <summary>
        /// The two victory screens after UW.EXE EndGameFunctions_ovr143_1186: WIN1.BYT until a
        /// key press or click, then WIN2.BYT with the character's stats, again until a
        /// key press. Both with palette 7 (see UWTextures).
        /// </summary>
        public IEnumerator Run()
        {
            _view.SetBrightness(1f);

            if (_view.DrawFullScreenBitmap(UWTexture.TextureTypes.WIN1))
            {
                _view.ShowPicture();
                yield return WaitForKeyOrClick();
            }

            if (_view.DrawFullScreenBitmap(UWTexture.TextureTypes.WIN2))
            {
                UWFrontEnd.OfData(_player.Data).DrawVictoryStats(this);
                _view.ShowPicture();
                yield return WaitForKeyOrClick();
            }

            _player.Finish();
        }

        /// <summary>Waits for a key or a click. First wait one frame so that the
        /// click that led here does not count right away.</summary>
        private IEnumerator WaitForKeyOrClick()
        {
            yield return null;

            _player.AdvanceRequested = false;

            while (!_player.AdvanceRequested && !_player.WasSkipPressed())
                yield return null;

            _player.AdvanceRequested = false;
        }

        /// <summary>Height of the first line on WIN2, in pixels from the bottom (UW.EXE: di = 0xB4).
        /// </summary>
        private const int VictoryFirstLineY = 0xB4;

        /// <summary>Horizontal centre around which the four header lines are placed.</summary>
        private const int VictoryCentreX = 0xA0;

        /// <summary>Left column of the six attributes, right column, offset to the value.</summary>
        private const int VictoryAttributeLeftX = 0x50;

        private const int VictoryAttributeRightX = 0xBE;

        private const int VictoryAttributeValueOffset = 0x2D;

        /// <summary>The skills: three columns from 50 spaced 74 apart, value right-aligned at
        /// column plus 70.</summary>
        private const int VictorySkillFirstX = 0x32;

        private const int VictorySkillColumnWidth = 0x4A;

        private const int VictorySkillValueRight = 0x46;

        /// <summary>Font colour 0x5C (UW.EXE FontColour), with the palette of the pictures.</summary>
        private const int VictoryFontColour = 0x5C;

        private const int VictoryPalette = 7;

        /// <summary>
        /// The stats on WIN2 - line by line after UW.EXE VictoryScreen_ovr143_76F, font
        /// fontchar.sys:
        ///   Name                                                  centred
        ///   "A level " level " " class                            centred
        ///   "Banished the Slasher of Veils"                       centred
        ///   "after " days " days in the Abyss"                    centred
        ///   Str/Dex/Int left at 80, Vit/Mana/Exp right at 190, value 45 beside it, Exp divided by 10
        ///   (one line lower than the header lines)
        ///   the twenty skills in three columns, directly below the attributes
        /// Days = clock / 0x1C2000 / 12. In the original the lines count from the bottom; whether the height
        /// means the foot or the head of a line is not stated there. We take it as the head, so everything
        /// sits one font height lower than with the foot (an assumption, not exactly visible in the original because of DOSBox).
        /// </summary>
        internal void DrawStats()
        {
            DataImport data = _player.Data;
            UWFont font = data.GameData.Fonts.Get(UWFonts.FontType.CharacterGeneration);
            UWCharacter character = _player.Scene.Character;
            UWPlayerFile player = data.Session.PlayerState.Record.FileUw1;

            if (font == null || !font.IsLoaded || character == null)
                return;

            Color32 colour = GetPaletteColour(VictoryPalette, VictoryFontColour);
            int height = font.Height;
            int y = VictoryFirstLineY;

            DrawCentred(font, player != null ? player.Name : string.Empty, y, colour);

            y -= height;
            DrawCentred(font, GetString(1, 0xBB) + _player.Scene.Session.PlayerState.Vitals.Skills.Level + " "
                + GetString(2, 0x17 + (player != null ? player.CharacterClass : 0)), y, colour);

            y -= height;
            DrawCentred(font, GetString(1, 0xBC), y, colour);

            int days = (int)((uint)_player.Scene.Session.PlayerState.Vitals.ClockValue / 0x1C2000u) / 12;

            y -= height;
            DrawCentred(font, GetString(1, 0xBD) + days + GetString(1, 0xBE), y, colour);

            y -= height;

            int[] values =
            {
                _player.Scene.Session.PlayerState.Vitals.Skills.Strength,
                _player.Scene.Session.PlayerState.Vitals.Skills.Dexterity,
                _player.Scene.Session.PlayerState.Vitals.Skills.Intelligence,
                _player.Scene.Session.PlayerState.Vitals.MaxHP,
                _player.Scene.Session.PlayerState.Vitals.MaxMana,
                _player.Scene.Session.PlayerState.Vitals.Skills.Experience / 10
            };

            for (int at = 0; at < values.Length; at++)
            {
                int x = at / 3 != 0 ? VictoryAttributeRightX : VictoryAttributeLeftX;
                int rowY = y - ((at % 3) * height);

                DrawText(font, GetString(2, 0x11 + at), x, rowY, colour);
                DrawText(font, values[at].ToString(), x + VictoryAttributeValueOffset, rowY, colour);
            }

            y -= 2 * height;

            for (int at = 0; at < UWPlayerSkills.SkillNumberCount; at++)
            {
                if (at % 3 == 0)
                    y -= height;

                int x = ((at % 3) * VictorySkillColumnWidth) + VictorySkillFirstX;
                string value = _player.Scene.Session.PlayerState.Vitals.Skills.GetSkillByNumber(at).ToString();

                DrawText(font, GetString(2, 0x1F + at), x, y, colour);
                DrawText(font, value,
                    x + VictorySkillValueRight - font.MeasureText(value, 0, UWFontRenderer.CharacterSpacing), y, colour);
            }

            _view.UploadPicture();
        }

        /// <summary>The second game's WIN2 lines (uw2 game/SKILLS.C game_stats, UW2 plan phase 5 part D).</summary>
        private const int Uw2FirstLineY = 0xAB;

        private const int Uw2FontColour = 0x52;

        /// <summary>game_stats' get_string(0x2CA) and on: block n >> 9 (1, the general strings), string n & 0x1FF (the full
        /// number as the index finds nothing in block 1).</summary>
        private const int Uw2LevelString = 0x2CA & 0x1FF;

        private const int Uw2FreedString = 0x2CB & 0x1FF;

        private const int Uw2AfterString = 0x2CC & 0x1FF;

        private const int Uw2DaysString = 0x2CD & 0x1FF;

        private const int Uw2CheatedString = 0x2CE & 0x1FF;

        private const int Uw2CheatedColour = 0x1F;

        private const int Uw2CheatedX = 0x32;

        private const int Uw2CheatedY = 0x14;

        /// <summary>Strength, dexterity and intelligence above this together: chargen's rolls cannot get there.</summary>
        private const int Uw2CheatedSum = 0x40;

        /// <summary>The gap after "A level n class" before "freed Castle British".</summary>
        private const int Uw2FreedGap = 4;

        /// <summary>
        /// game_stats: the name; "A level N class" and "freed Castle British" on one line, centred together; "after D days
        /// imprisoned within the Jewel."; the attributes, hit points, mana and experience / 10 in two columns; the twenty
        /// skills in three; "AND CHEATED ON THEIR CHARACTER" when strength, dexterity and intelligence add up to more than
        /// 64. FONT_CHAR in colour 0x52 of palette 7 (display_screen(7, 8) left it), the days the clock / 0x1C2000 / 12.
        /// </summary>
        internal void DrawStatsUw2()
        {
            DataImport data = _player.Data;
            UWFont font = data.GameData.Fonts.Get(UWFonts.FontType.CharacterGeneration);
            UWPlayerRecordUw2 file = _player.Scene.Session.PlayerState.Record.FileUw2;
            UWPlayerVitals vitals = _player.Scene.Session.PlayerState.Vitals;

            if (font == null || !font.IsLoaded || file == null || vitals == null)
                return;

            Color32 colour = GetPaletteColour(VictoryPalette, Uw2FontColour);
            int height = font.Height;
            int y = Uw2FirstLineY;

            DrawCentred(font, file.Name, y, colour);

            string level = GetString(1, Uw2LevelString) + vitals.Skills.Level + " " + GetString(2, 0x17 + file.CharacterClass);
            string freed = GetString(1, Uw2FreedString);
            int levelWidth = font.MeasureText(level, 0, UWFontRenderer.CharacterSpacing);
            int x = VictoryCentreX - ((levelWidth + font.MeasureText(freed, 0, UWFontRenderer.CharacterSpacing)) / 2);

            y -= height;
            DrawText(font, level, x, y, colour);
            DrawText(font, freed, x + levelWidth + Uw2FreedGap, y, colour);

            int days = (int)((uint)file.GameClock / 0x1C2000u) / 12;

            y -= height;
            DrawCentred(font, GetString(1, Uw2AfterString) + days + GetString(1, Uw2DaysString), y, colour);

            y -= height;

            int[] values = { vitals.Skills.Strength, vitals.Skills.Dexterity, vitals.Skills.Intelligence, vitals.MaxHP, vitals.MaxMana, vitals.Skills.Experience / 10 };

            for (int at = 0; at < values.Length; at++)
            {
                int column = at / 3 != 0 ? VictoryAttributeRightX : VictoryAttributeLeftX;
                int rowY = y - ((at % 3) * height);

                DrawText(font, GetString(2, 0x11 + at), column, rowY, colour);
                DrawText(font, values[at].ToString(), column + VictoryAttributeValueOffset, rowY, colour);
            }

            y -= 2 * height;

            for (int at = 0; at < UWPlayerSkills.SkillNumberCount; at++)
            {
                if (at % 3 == 0)
                    y -= height;

                int column = ((at % 3) * VictorySkillColumnWidth) + VictorySkillFirstX;
                string value = vitals.Skills.GetSkillByNumber(at).ToString();

                DrawText(font, GetString(2, 0x1F + at), column, y, colour);
                DrawText(font, value, column + VictorySkillValueRight - font.MeasureText(value, 0, UWFontRenderer.CharacterSpacing), y, colour);
            }

            if (vitals.Skills.Strength + vitals.Skills.Dexterity + vitals.Skills.Intelligence > Uw2CheatedSum)
                DrawText(font, GetString(1, Uw2CheatedString), Uw2CheatedX, Uw2CheatedY, GetPaletteColour(VictoryPalette, Uw2CheatedColour));

            _view.UploadPicture();
        }

        /// <summary>A string by game numbering - our export is one higher.</summary>
        private string GetString(int block, int index)
        {
            return _player.Data.GameData.Texts.Block(block, index + 1);
        }

        private Color32 GetPaletteColour(int palette, int index)
        {
            try
            {
                byte[] rgb = _player.Data.GameData.Palettes.GetPalette(palette).GetRGB((byte)index);

                return new Color32(rgb[0], rgb[1], rgb[2], 255);
            }
            catch
            {
                return new Color32(255, 255, 255, 255);
            }
        }

        private void DrawCentred(UWFont font, string text, int y, Color32 colour)
        {
            int width = font.MeasureText(text, 0, UWFontRenderer.CharacterSpacing);

            DrawText(font, text, VictoryCentreX - (width / 2), y, colour);
        }

        /// <summary>Writes text into the picture track; x/y is the top-left corner, counted from
        /// the bottom as in the original.</summary>
        private void DrawText(UWFont font, string text, int x, int y, Color32 colour)
        {
            Color32[] buffer = _view.PictureBuffer;

            if (string.IsNullOrEmpty(text) || buffer == null)
                return;

            int cursor = x;

            for (int at = 0; at < text.Length; at++)
            {
                char character = text[at];

                if (character == ' ')
                {
                    cursor += font.SpaceWidth + UWFontRenderer.CharacterSpacing;
                    continue;
                }

                if (!font.TryGetGlyph(character, out UWFont.Glyph glyph))
                    continue;

                for (int row = 0; row < font.Height; row++)
                {
                    int targetY = y - row;

                    if (targetY < 0 || targetY >= UWCutsceneView.ScreenHeight)
                        continue;

                    for (int column = 0; column < glyph.Width; column++)
                    {
                        int targetX = cursor + column;

                        if (glyph.Pixels[(row * glyph.Width) + column] == 0 || targetX < 0 || targetX >= UWCutsceneView.ScreenWidth)
                            continue;

                        buffer[(targetY * UWCutsceneView.ScreenWidth) + targetX] = colour;
                    }
                }

                cursor += glyph.Width + UWFontRenderer.CharacterSpacing;
            }
        }
    }
}
