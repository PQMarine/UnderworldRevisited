using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE ORIGINAL'S STATS PANEL IN THE MODERN INTERFACE (Classic+): the page PANELS.GR 2 as an element
    /// of its own (UWModernLayout.ElementEnum.StatsPanel), placed by the layout editor - by default at
    /// the right edge, above the middle.
    ///
    /// On it, as the classic frame's page (UWHudPanel) has them, at its places: the
    /// name centred, the class and the level, the six values right-aligned beside the labels the
    /// page carries (strength, dexterity, intelligence, vitality, mana, experience), and the skill
    /// list - six rows of twenty entries (attack, defence, the eighteen skills), names in the
    /// skills' blue-grey. The texts are the interface's (UWUiFonts: modern or the original's font).
    /// What they say, the list's offset and its paging are UWCharacterSheet's in the original's
    /// spelling, as on the classic page.
    ///
    /// THE LIST PAGES as in the original (ovr145_445): a left click in the page's bottom eight rows,
    /// left of x 37 back, from 37 on forward, one entry per click; the wheel over the page does the
    /// same. With the pointer free; the page counts as interface (UWModernHud.IsOverParts).
    ///
    /// PER GAME: the places, the colours, the paging strip and
    /// whether the page is opaque are the running game's (UWStatsPageGeometry), the list is the
    /// host's sheet (the second game's begins with the skill points). The first game's numbers are the
    /// ones the page keeps as constants.
    /// </summary>
    public class UWModernStatsPage : IUWModernPart
    {
        private UWInput Input => Modern.Hud.Scene.Input;

        private const int SkillRows = UWStatsPageGeometry.SkillRows;

        private const int RowHeight = UWStatsPageGeometry.RowHeight;

        /// <summary>The running game's measures, as of the last drawing.</summary>
        private UWStatsPageGeometry _geometry = UWStatsPageGeometry.Uw1;

        private RawImage _page;

        private Texture2D _pageTexture;

        /// <summary>Name, class, level, the six values, then six skill names and six skill values.</summary>
        private Text[] _lines;

        /// <summary>What the page says, and the list's offset.</summary>
        private readonly UWCharacterSheet _sheet = new UWCharacterSheet(UWCharacterSheet.SpellingEnum.Original, SkillRows);

        private float _scale = 1f;

        /// <summary>Where it was drawn (bottom-left origin); empty while hidden.</summary>
        public Rect ScreenRect { get; private set; }

        private UWModernUi Modern { get; }

        public UWModernStatsPage(UWModernUi modern)
        {
            Modern = modern;
        }

        /// <summary>The page's parts in one group, which the classic frame's panel turn squeezes
        /// (UWModernClassicArea.ApplySquash).</summary>
        private RectTransform _content;

        public void Build(Transform parent)
        {
            _content = UWUiKit.CreateGroup(parent, "Stats page content");
            _content.sizeDelta = Vector2.zero;

            Transform root = _content;

            _page = UWUiKit.CreateRawImage(root, "Stats page");
            UWPixelArtUI.Apply(_page);
            _lines = new Text[9 + (2 * SkillRows)];

            // Unity's own alignment and colour: each line gets its own when it is placed (Line).
            for (int at = 0; at < _lines.Length; at++)
                _lines[at] = UWUiKit.CreateText(root, "Stats line " + at, TextAnchor.UpperLeft, Color.white, UWUiKit.StatsText);
        }

        /// <summary>Once a frame while the modern HUD shows; pixelScale is UWModernUi.PixelScale.</summary>
        public void Update(float pixelScale)
        {
            ScreenRect = Rect.zero;

            if (_page == null)
                return;

            Modern.ClassicArea.ApplySquash(_content);

            if (!Modern.Layout.IsStatsPanelShown || Modern.Session == null || Modern.Data == null)
            {
                Hide();
                return;
            }

            // The original's stats page, shared and following the colour help in place (UWGrTextures); the second game's
            // opaque everywhere (its near black is no clear colour).
            _geometry = UWStatsPageGeometry.Of(Modern.Data.GameData.Textures);
            _pageTexture = UWGrTextures.Get(Modern.Data.GameData.Textures, UWTexture.TextureTypes.PANELS, 2, Modern.Filter,
                _geometry.IsPageOpaque ? UWGrTextures.ModeEnum.Opaque : UWGrTextures.ModeEnum.Picture);

            if (_pageTexture == null)
            {
                Hide();
                return;
            }

            _scale = pixelScale * Modern.Layout.Scale(UWModernLayout.ElementEnum.StatsPanel);

            float width = _pageTexture.width * _scale * UWModernHudArt.PixelAspectX;
            float height = _pageTexture.height * _scale;
            Rect placed = Modern.Layout.Place(UWModernLayout.ElementEnum.StatsPanel,
                new Rect(Screen.width - width - (4f * pixelScale), (Screen.height * 0.5f) + (4f * pixelScale), width, height));

            Modern.Layout.Report(UWModernLayout.ElementEnum.StatsPanel, placed);
            ScreenRect = placed;

            _page.texture = _pageTexture;
            _page.enabled = true;
            UWUiKit.SetRect(_page.rectTransform, placed.x, placed.y, placed.width, placed.height);

            UWCharacterSheet sheet = Modern.Session.Character.BindSheet(_sheet);
            int font = Mathf.Max(8, Mathf.RoundToInt(6.8f * _scale));
            UWStatsPageGeometry at = _geometry;
            Color valueColour = UWUiKit.Colour(at.ValueColour(Modern.Data.GameData.Palettes));
            Color skill = UWUiKit.Colour(at.SkillColour(Modern.Data.GameData.Palettes));

            Line(0, sheet.Name, at.NameTop, TextAnchor.MiddleCenter, at.NameCentreX, valueColour, font, placed);
            Line(1, sheet.ClassName, at.ClassTop, TextAnchor.MiddleLeft, at.LabelLeft, valueColour, font, placed);
            Line(2, sheet.LevelText, at.ClassTop, TextAnchor.MiddleRight, at.ValueRight, valueColour, font, placed);

            for (int row = 0; row < UWCharacterSheet.ValueCount; row++)
                Line(3 + row, sheet.Value(row), at.ValueTop(row), TextAnchor.MiddleRight, at.ValueRight, valueColour, font, placed);

            for (int row = 0; row < SkillRows; row++)
            {
                sheet.TryGetSkill(sheet.EntryAtRow(row), out string name, out string value);

                int y = at.SkillTop(row);

                Line(9 + row, name, y, TextAnchor.MiddleLeft, at.LabelLeft, skill, font, placed);
                Line(9 + SkillRows + row, value, y, TextAnchor.MiddleRight, at.ValueRight, skill, font, placed);
            }
        }

        /// <summary>The list's paging by the left button and the wheel - with the pointer free.</summary>
        public void UpdateClicks(UWControls controls)
        {
            if (controls == null || !Input.Pointer.HasMouse || ScreenRect.width <= 0f || !Modern.Pointer.IsFree
                || !Modern.Hud.Scene.PointerLayers.Reaches(UWPointerLayer.HudParts))
                return;

            Vector2 pointer = Input.Pointer.Position;

            // No paging while the Classic Wide panel turns, as the classic
            // stats page (UWHudPanel asks UWPanelTurn.IsAtRestOn): the page stands squeezed then.
            if (!ScreenRect.Contains(pointer) || Modern.ClassicArea.IsTurning)
                return;

            int step = 0;
            float wheel = Input.Pointer.Scroll.y;

            if (Mathf.Abs(wheel) > 0.01f)
                step = wheel > 0f ? -1 : 1;
            else if (controls.Player.CursorDrag.WasPressedThisFrame() && !Modern.Pointer.PanelsHeld)
            {
                float x = (pointer.x - ScreenRect.x) / (_scale * UWModernHudArt.PixelAspectX);
                float y = (ScreenRect.yMax - pointer.y) / _scale;

                // The running game's strip: the first game's bottom eight rows split at 37, the second game's
                // bottom ten of the panel's mouse region split at 43 (UWStatsPageGeometry).
                step = _geometry.PagingStepAt(x, y);
            }

            if (step != 0)
                _sheet.PageSkills(step);
        }

        public void Hide()
        {
            ScreenRect = Rect.zero;

            if (_page != null)
                _page.enabled = false;

            if (_lines == null)
                return;

            foreach (Text line in _lines)
                line.enabled = false;
        }

        /// <summary>A line at a page row: left from x, right-aligned to x, or centred on x.</summary>
        private void Line(int at, string text, int y, TextAnchor align, float x, Color colour, int font, Rect page)
        {
            Text label = _lines[at];

            label.enabled = !string.IsNullOrEmpty(text);

            if (!label.enabled)
                return;

            label.text = text;
            label.color = colour;
            label.fontSize = font;
            label.alignment = align;

            float aspect = _scale * UWModernHudArt.PixelAspectX;
            float top = page.yMax - (y * _scale);
            float height = RowHeight * _scale;
            float left = align == TextAnchor.MiddleCenter ? page.x + (x * aspect) - (page.width * 0.5f)
                : align == TextAnchor.MiddleRight ? page.x + (x * aspect) - page.width
                : page.x + (x * aspect);

            UWUiKit.SetRect(label.rectTransform, left, top - height, page.width, height);
        }
    }
}
