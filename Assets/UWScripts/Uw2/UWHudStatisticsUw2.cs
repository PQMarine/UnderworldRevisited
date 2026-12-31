using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S STATISTICS PAGE on the classic screen (UW1's statistics are UWHudPanel's): PANELS.GR 2 and its
    /// lines, what they say from UWCharacterSheet, followed while the page is open, and the press that pages the skills. The
    /// panel's window and its slide are UWHudPanelUw2's.
    /// </summary>
    internal sealed class UWHudStatisticsUw2
    {
        private UWInput Input => _screen.Scene.Input;

        internal UWHudStatisticsUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
        }

        private readonly UWGameScreenUw2 _screen;

        private UWPlayerRecordUw2 Record => _screen.Record;

        /// <summary>The panel's statistics page, the group the lines are on.</summary>
        private RectTransform _page;

        private RawImage _statName;

        private RawImage _statClass;

        private RawImage _statLevel;

        private RawImage[] _statAttributes;

        private RawImage _statVitality;

        private RawImage _statMana;

        private RawImage _statExperience;

        private RawImage[] _skillNames;

        private RawImage[] _skillValues;

        /// <summary>The statistics page: PANELS.GR 2 and the places of its lines.</summary>
        internal void Build(RectTransform page)
        {
            _page = page;

            Sprite pageSprite = UWHudKitUw2.WholeSprite(_screen.Pictures.Picture(UWTexture.TextureTypes.PANELS, 2, false));

            UWHudKitUw2.ImageIn(_page, "StatisticsPicture", UWClassicLayoutUw2.Panel.Left, UWClassicLayoutUw2.Panel.Top, UWHudKitUw2.SpriteWidth(pageSprite), UWHudKitUw2.SpriteHeight(pageSprite), pageSprite);

            _statName = UWHudKitUw2.TextImage(_page, "StatName", UWClassicLayoutUw2.Statistics.Left, UWHudKitUw2.Row(UWClassicLayoutUw2.Statistics.NameY));
            _statClass = UWHudKitUw2.TextImage(_page, "StatClass", UWClassicLayoutUw2.Statistics.Left, UWHudKitUw2.Row(UWClassicLayoutUw2.Statistics.ClassY));
            _statLevel = UWHudKitUw2.TextImage(_page, "StatLevel", UWClassicLayoutUw2.Statistics.Right, UWHudKitUw2.Row(UWClassicLayoutUw2.Statistics.ClassY));
            _statAttributes = new RawImage[3];

            for (int at = 0; at < _statAttributes.Length; at++)
            {
                _statAttributes[at] = UWHudKitUw2.TextImage(_page, "StatAttribute" + at, UWClassicLayoutUw2.Statistics.Right,
                    UWHudKitUw2.Row(((2 - at) * UWClassicLayoutUw2.Statistics.RowStep) + UWClassicLayoutUw2.Statistics.AttributeBaseY));
            }

            _statVitality = UWHudKitUw2.TextImage(_page, "StatVitality", UWClassicLayoutUw2.Statistics.Right, UWHudKitUw2.Row(UWClassicLayoutUw2.Statistics.VitalityY));
            _statMana = UWHudKitUw2.TextImage(_page, "StatMana", UWClassicLayoutUw2.Statistics.Right, UWHudKitUw2.Row(UWClassicLayoutUw2.Statistics.ManaY));
            _statExperience = UWHudKitUw2.TextImage(_page, "StatExperience", UWClassicLayoutUw2.Statistics.Right, UWHudKitUw2.Row(UWClassicLayoutUw2.Statistics.ExperienceY));
            _skillNames = new RawImage[UWClassicLayoutUw2.Statistics.SkillRows];
            _skillValues = new RawImage[UWClassicLayoutUw2.Statistics.SkillRows];

            for (int row = 0; row < _skillNames.Length; row++)
            {
                float top = UWHudKitUw2.Row(UWClassicLayoutUw2.Statistics.SkillY - (row * UWClassicLayoutUw2.Statistics.RowStep));

                _skillNames[row] = UWHudKitUw2.TextImage(_page, "SkillName" + row, UWClassicLayoutUw2.Statistics.Left, top);
                _skillValues[row] = UWHudKitUw2.TextImage(_page, "SkillValue" + row, UWClassicLayoutUw2.Statistics.Right, top);
            }
        }

        /// <summary>What the statistics page shows of the numbers that move: experience, vitality, mana.</summary>
        private long _statsExperience = -1;

        private int _statsVitals = -1;

        private int StatsVitals => Record.Vitality | (Record.Mana << 8);

        /// <summary>The open page follows them (player_get_exp's redraw, panel_check_hpmp).</summary>
        internal void Follow()
        {
            if (Record != null && _page.gameObject.activeSelf
                && (Record.Experience != _statsExperience || StatsVitals != _statsVitals
                    || BindSheet(_sheet).Signature != _sheetSignature))
                Update();
        }

        /// <summary>Every number the sheet showed last (UWCharacterSheet.Signature): the vitals' own, which the page reads.</summary>
        private int _sheetSignature;

        /// <summary>The statistics page's lines (RedispStat): FONT_5X6I, the header and numbers in 0xC4, the
        /// skill rows in 0xC9 - what they say from UWCharacterSheet: the record's character, the live vitals, this
        /// game's list and words.</summary>
        internal void Update()
        {
            UWPlayerRecordUw2 player = Record;
            int header = UWClassicLayoutUw2.Statistics.HeaderColour;
            float right = UWClassicLayoutUw2.Statistics.Right;
            UWFonts.FontType font = UWFonts.FontType.Italic;

            if (player == null)
            {
                foreach (RawImage image in _page.GetComponentsInChildren<RawImage>(true))
                    UWTextLabel.Hide(image);

                return;
            }

            UWCharacterSheet sheet = BindSheet(_sheet);

            _screen.Pictures.SetText(_statName, font, sheet.Name, header, UWHudPicturesUw2.AlignEnum.Centre,
                UWClassicLayoutUw2.Statistics.Left + (UWClassicLayoutUw2.Statistics.NameWidth / 2));
            _screen.Pictures.SetText(_statClass, font, sheet.ClassName, header, UWHudPicturesUw2.AlignEnum.Left, UWClassicLayoutUw2.Statistics.Left);
            _screen.Pictures.SetText(_statLevel, font, sheet.LevelText, header, UWHudPicturesUw2.AlignEnum.Right, right);
            _screen.Pictures.SetText(_statAttributes[0], font, sheet.Value(0), header, UWHudPicturesUw2.AlignEnum.Right, right);
            _screen.Pictures.SetText(_statAttributes[1], font, sheet.Value(1), header, UWHudPicturesUw2.AlignEnum.Right, right);
            _screen.Pictures.SetText(_statAttributes[2], font, sheet.Value(2), header, UWHudPicturesUw2.AlignEnum.Right, right);
            _screen.Pictures.SetText(_statVitality, font, sheet.Value(3), header, UWHudPicturesUw2.AlignEnum.Right, right);
            _screen.Pictures.SetText(_statMana, font, sheet.Value(4), header, UWHudPicturesUw2.AlignEnum.Right, right);
            _statsExperience = player.Experience;
            _statsVitals = StatsVitals;
            _sheetSignature = sheet.Signature;
            _screen.Pictures.SetText(_statExperience, font, sheet.Value(5), header, UWHudPicturesUw2.AlignEnum.Right, right);

            UpdateSkillRows();
        }

        /// <summary>The page's sheet: the original's spelling, this game's list (the points first), six rows.</summary>
        private readonly UWCharacterSheet _sheet = new UWCharacterSheet(UWCharacterSheet.SpellingEnum.Original, UWClassicLayoutUw2.Statistics.SkillRows);

        /// <summary>The sheet bound as the modern page binds it (UWModernSession.BindSheet): the record, the live vitals.</summary>
        private UWCharacterSheet BindSheet(UWCharacterSheet sheet)
        {
            return sheet.Bind(_screen.Scene.Session.Texts, Record, _screen.Scene.Session.PlayerState.Vitals, UWGame.Uw2);
        }

        /// <summary>The six skill rows from skill_top (sp_skill, the sheet's offset): the skill points first at the top.</summary>
        internal void UpdateSkillRows()
        {
            if (Record == null)
                return;

            UWCharacterSheet sheet = BindSheet(_sheet);

            for (int row = 0; row < _skillNames.Length; row++)
            {
                sheet.TryGetSkill(sheet.EntryAtRow(row), out string name, out string value);
                _screen.Pictures.SetText(_skillNames[row], UWFonts.FontType.Italic, name, UWClassicLayoutUw2.Statistics.SkillColour,
                    UWHudPicturesUw2.AlignEnum.Left, UWClassicLayoutUw2.Statistics.Left);
                _screen.Pictures.SetText(_skillValues[row], UWFonts.FontType.Italic, value, UWClassicLayoutUw2.Statistics.SkillColour,
                    UWHudPicturesUw2.AlignEnum.Right, UWClassicLayoutUw2.Statistics.Right);
            }
        }

        /// <summary>mvcheck: the skill rows paged one row up (-1) or down (1), the offset clamped (the sheet's
        /// MaxSkillOffset); true when it moved.</summary>
        internal bool PageSkills(int step)
        {
            return BindSheet(_sheet).PageSkills(step);
        }

        /// <summary>A click on the page: the strip scrolls the list, and the held button scrolls on.</summary>
        internal void Click(int x, int y)
        {
            if (!ScrollSkills(x, y))
                return;

            _skillScrollHeld = true;
            _skillScrollTime = 0f;
        }

        /// <summary>mous_in_stat's scroll strip: a row back left of the split, on right of it, within 0 to LastSkillTop. False
        /// when the point is not in the strip of the shown statistics page.</summary>
        private bool ScrollSkills(int x, int y)
        {
            if (!_screen.Hud.Panel.Turn.IsAtRestOn(UWPanelTurn.SideEnum.Stats) || Record == null || x < UWClassicLayoutUw2.Statistics.Left
                || x > UWClassicLayoutUw2.Statistics.AreaRight || y < UWClassicLayoutUw2.Statistics.AreaBottomY
                || y >= UWClassicLayoutUw2.Statistics.AreaBottomY + UWClassicLayoutUw2.Statistics.ScrollStrip)
                return false;

            // mvcheck: one row, the offset clamped to 0..LastSkillTop (the sheet's MaxSkillOffset, 15).
            if (PageSkills(x - UWClassicLayoutUw2.Statistics.Left < UWClassicLayoutUw2.Statistics.ScrollSplit ? -1 : 1))
                UpdateSkillRows();

            return true;
        }

        /// <summary>
        /// THE HELD BUTTON SCROLLS ON (UWClassicLayoutUw2.Statistics.HoldStepSeconds): while either button stays down after a
        /// click in the strip, a row every step wherever the pointer stands in the strip - out of it nothing, back in it goes
        /// on, as the original takes the held button as a new click each time.
        /// </summary>
        internal void HoldScroll()
        {
            if (!_skillScrollHeld)
                return;

            if (!Input.Pointer.HasMouse || !(Input.Mouse.LeftHeld || Input.Mouse.RightHeld))
            {
                _skillScrollHeld = false;

                return;
            }

            // The pages take nothing while the player is paralysed or asleep in the Void (UWPanelClicksUw2).
            if (_screen.Scene.Session.PlayerState.IsParalysedUw2 || _screen.Scene.Session.PlayerState.IsAsleepInVoidUw2)
                return;

            _skillScrollTime += Time.deltaTime;

            while (_skillScrollTime >= UWClassicLayoutUw2.Statistics.HoldStepSeconds)
            {
                _skillScrollTime -= UWClassicLayoutUw2.Statistics.HoldStepSeconds;

                if (_screen.ClassicScreen.TryGetOriginalPoint(Input.Pointer.Position, out float column, out float row))
                    ScrollSkills(Mathf.FloorToInt(column), (int)UWUiFit.FrameHeight - 1 - Mathf.FloorToInt(row));
            }
        }

        /// <summary>A click in the skill list's scroll strip whose button is still down (HoldScroll).</summary>
        private bool _skillScrollHeld;

        /// <summary>The time towards the held button's next row.</summary>
        private float _skillScrollTime;
    }
}
