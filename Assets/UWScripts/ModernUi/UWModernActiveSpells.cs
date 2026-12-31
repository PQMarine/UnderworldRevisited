using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN HUD'S ACTIVE SPELLS (SPELLS.GR through the palette shader, as on the classic shelf),
    /// a buff row at the top right (PlaceSpells). The clicks on them are the HUD's routing (UWModernHudInput).
    ///
    /// IN THE HOLLOW (UWModernLayout.IsSpellHollowShown): the second game's left hollow of its
    /// marble ledge as the element's picture, the spells at the frame's places in it (the first at the right), the
    /// hollow's outline as the rune hollow's.
    /// </summary>
    public class UWModernActiveSpells : UWModernPart
    {
        private RawImage[] _spellIcons;

        private Texture2D[] _spellTextures;

        /// <summary>The active spells' places this frame (screen pixels), and the hover text.</summary>
        private readonly Rect[] _spellRects = new Rect[UWPlayerFile.MaxActiveSpells];

        private Text _spellTip;

        /// <summary>The spell under the free pointer, -1 for none (UWModernHudInput sets it).</summary>
        public int HoveredSpell { get; set; } = -1;

        private int _spellVersion = -1;

        public UWModernActiveSpells(UWModernHud hud) : base(hud)
        {
        }

        /// <summary>The hollow behind the spells (IsSpellHollowShown), under the icons.</summary>
        private RawImage _hollow;

        private readonly UWVersionedTexture _hollowArt = new UWVersionedTexture();

        public override void Build(Transform root)
        {
            _hollow = UWUiKit.CreateRawImage(root, "Spell hollow", Vector2.zero, Vector2.zero);
            UWPixelArtUI.Apply(_hollow);
            _hollow.enabled = false;

            _spellIcons = new RawImage[UWPlayerFile.MaxActiveSpells];
            _spellTextures = new Texture2D[UWPlayerFile.MaxActiveSpells];

            for (int slot = 0; slot < _spellIcons.Length; slot++)
                _spellIcons[slot] = UWUiKit.CreateRawImage(root, "Spell " + slot, Vector2.zero, Vector2.zero);

            // The hover text on a canvas of its own over the Classic frame's dragons (UWUiSorting.ModernSpellTip).
            Canvas tipLayer = UWUiKit.CreateLayerCanvas(root, "Spell hover layer", UWUiSorting.ModernSpellTip);
            RectTransform tipSpace = (RectTransform)tipLayer.transform;

            tipSpace.anchorMin = Vector2.zero;
            tipSpace.anchorMax = Vector2.one;
            tipSpace.offsetMin = Vector2.zero;
            tipSpace.offsetMax = Vector2.zero;
            _spellTip = UWUiKit.CreateText(tipSpace, "Spell hover", Vector2.zero, new Vector2(1f, 1f), TextAnchor.UpperRight, UWModernPalette.HudText, UWUiKit.HudText);
        }

        /// <summary>A new scale builds the icons again.</summary>
        public override void OnPixelScale(float pixelScale)
        {
            base.OnPixelScale(pixelScale);
            _spellVersion = -1;
        }

        protected override void UpdateFrame()
        {
            UpdateSpells();
            PlaceSpells();
        }

        /// <summary>The active spells, rebuilt when they change (IUWModernMagic.ActiveSpellVersion), from the
        /// pictures the game's host names (the first game's as the classic shelf builds them, UWHudRunes).</summary>
        private void UpdateSpells()
        {
            IUWModernMagic magic = Session.Magic;

            if (_spellVersion == magic.ActiveSpellVersion)
                return;

            _spellVersion = magic.ActiveSpellVersion;

            for (int slot = 0; slot < _spellIcons.Length; slot++)
            {
                RawImage image = _spellIcons[slot];

                _spellTextures[slot] = null;

                UWTexture source = null;

                if (slot < magic.ActiveSpellCount)
                {
                    int icon = magic.ActiveSpellPicture(slot);

                    if (icon >= 0)
                        source = Session.Data.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.SPELLS, icon);
                }

                if (source == null)
                {
                    image.enabled = false;
                    continue;
                }

                UWIconPalette.ApplySmooth(image);
                _spellTextures[slot] = UWIconCache.Texture(source, UWTextureFilter.ToUnity(Session.Filter));
                image.texture = _spellTextures[slot];
                image.enabled = true;
            }
        }

        /// <summary>
        /// THE ACTIVE SPELLS: at the top
        /// right, left of the minimap - or of the character panel while it is out - as a buff row;
        /// the pointer over one shows its name and state. The rune panel covers the top left.
        /// </summary>
        private void PlaceSpells()
        {
            if (Modern.Layout.IsSpellHollowShown && PlaceInHollow())
                return;

            _hollow.enabled = false;

            float scale = ScaleOf(UWModernLayout.ElementEnum.Spells);
            float margin = 4f * _pixelScale;
            float right = Screen.width - margin;
            UWModernMinimap map = Modern.Minimap;
            UWModernPanel panel = Modern.Panel;

            if (map != null && map.ScreenRect.width > 0f)
                right = Mathf.Min(right, map.ScreenRect.xMin - margin);

            float top = Screen.height - margin;

            // Left of the open character panel only where it reaches up to the row
            // (the Modern preset stands it on the bottom, far below).
            Rect open = panel != null ? panel.OpenRect : Rect.zero;

            if (open.width > 0f && open.yMax + (12f * _pixelScale) > top - (17f * scale))
                right = Mathf.Min(right, Mathf.Min(open.xMin, panel.LeftEdge) - margin);
            float x = right;

            // Right-aligned, the first spell leftmost as on the classic page.
            float width = 0f;

            for (int slot = 0; slot < _spellIcons.Length; slot++)
            {
                if (_spellIcons[slot].enabled && _spellTextures[slot] != null)
                    width += ((_spellTextures[slot].width * UWModernHudArt.PixelAspectX) + 3) * scale;
            }

            // Its own place (UWModernLayout): right-aligned at its anchor, as wide as the spells - three
            // places' room while the layout is edited without any.
            float rowHeight = 17f * scale;
            float rowWidth = width > 0f ? width - (3 * scale) : (Modern.Layout.IsEditing ? 3f * 20f * scale : 0f);

            if (rowWidth > 0f)
            {
                Rect defaultRect = new Rect(right - rowWidth, top - rowHeight, rowWidth, rowHeight);
                Rect placed = Modern.Layout.Place(UWModernLayout.ElementEnum.Spells, defaultRect);

                right = placed.xMax;
                top = placed.yMax;
                Modern.Layout.Report(UWModernLayout.ElementEnum.Spells, placed);
            }

            x = Mathf.Round(right - width + (3 * scale));

            for (int slotIndex = 0; slotIndex < _spellIcons.Length; slotIndex++)
            {
                RawImage image = _spellIcons[slotIndex];
                Texture2D texture = _spellTextures[slotIndex];

                if (!image.enabled || texture == null)
                {
                    _spellRects[slotIndex] = Rect.zero;
                    continue;
                }

                Rect rect = new Rect(x, top - (texture.height * scale), texture.width * scale * UWModernHudArt.PixelAspectX, texture.height * scale);

                // In the classic frame each icon at the original's slot, the first at the right.
                if (Modern.ClassicArea.TryGetSpellIcon(slotIndex, texture.width, texture.height, out Rect slot))
                    rect = slot;

                _spellRects[slotIndex] = rect;
                ((RectTransform)image.transform).anchoredPosition = rect.position;
                ((RectTransform)image.transform).sizeDelta = rect.size;
                x += ((texture.width * UWModernHudArt.PixelAspectX) + 3) * scale;
            }

            // The hover text below the row, right-aligned to it.
            string tip = HoveredSpell >= 0 ? Session.Magic.ActiveSpellText(HoveredSpell) : string.Empty;

            _spellTip.enabled = !string.IsNullOrEmpty(tip);
            _spellTip.text = tip;
            _spellTip.fontSize = FontOf(UWModernLayout.ElementEnum.Spells);

            PlaceTip(right, top, top - (17f * scale), 2f * scale);
        }

        /// <summary>
        /// The hover text right-aligned to the spells, below them - or above them where the screen has no room below (the hollow
        /// at the bottom of the screen would show its text under the screen's edge).
        /// </summary>
        private void PlaceTip(float right, float top, float bottom, float gap)
        {
            RectTransform tip = (RectTransform)_spellTip.transform;
            float height = FontSize * 2f;
            bool above = bottom - gap - height < 0f;

            // KEPT ON THE SCREEN (Classic Wide and 4:3 at narrow resolutions: a long text such as "... is
            // unstable" would run out at the left): right-aligned to the spells while it fits, else pushed right until its start
            // is on the screen, never past the right edge.
            Modern.ApplyFont(_spellTip);

            RectTransform space = tip.parent as RectTransform;
            float width = _spellTip.preferredWidth;
            float tipRight = right;

            if (space != null && width > 0f)
                tipRight = Mathf.Min(Mathf.Max(right, width + gap), Mathf.Max(width + gap, space.rect.width - gap));

            _spellTip.alignment = above ? TextAnchor.LowerRight : TextAnchor.UpperRight;
            tip.anchoredPosition = new Vector2(tipRight, above ? top + gap + height : bottom - gap);
            tip.sizeDelta = new Vector2(600f, height);
        }

        /// <summary>
        /// The spells in the hollow: the hollow's picture as the element (by default where the row stands, at the top right),
        /// each spell at its frame place in it; false without the picture (the row then).
        /// </summary>
        private bool PlaceInHollow()
        {
            bool outline = Modern.ClassicPlus.RuneHollowOutline;
            UWArtStamp stamp = UWVersionedTexture.Colours(outline ? 1 : 0);

            if (!_hollowArt.IsCurrent(stamp))
            {
                UWPicture picture = UWDataImport.Presentation.UWFrameCutBuilder.BuildSpellHollow(Session.Data.GameData.Textures, outline);

                _hollowArt.Set(stamp, picture != null ? UWTextureFactory.FromPicture(picture, UWTextureFilter.ToUnity(Session.Filter), "UWModernActiveSpells hollow") : null);
            }

            Texture2D hollow = _hollowArt.Texture;

            if (hollow == null)
                return false;

            int pad = outline ? 1 : 0;
            float scale = ScaleOf(UWModernLayout.ElementEnum.Spells);
            float aspect = scale * UWModernHudArt.PixelAspectX;
            float margin = 4f * _pixelScale;
            float width = hollow.width * aspect;
            float height = hollow.height * scale;
            float right = Screen.width - margin;
            UWModernMinimap map = Modern.Minimap;

            if (map != null && map.ScreenRect.width > 0f)
                right = Mathf.Min(right, map.ScreenRect.xMin - margin);

            Rect placed = Modern.Layout.Place(UWModernLayout.ElementEnum.Spells,
                new Rect(right - width, Screen.height - margin - height, width, height));

            Modern.Layout.Report(UWModernLayout.ElementEnum.Spells, placed);

            _hollow.texture = hollow;
            _hollow.enabled = true;
            ((RectTransform)_hollow.transform).anchoredPosition = placed.position;
            ((RectTransform)_hollow.transform).sizeDelta = placed.size;

            for (int slot = 0; slot < _spellIcons.Length; slot++)
            {
                RawImage image = _spellIcons[slot];
                Texture2D texture = _spellTextures[slot];

                if (!image.enabled || texture == null || slot >= UWClassicLayoutUw2.Runes.SpellX.Length)
                {
                    _spellRects[slot] = Rect.zero;
                    continue;
                }

                UWDataImport.Presentation.UWFrameCutBuilder.SpellHollowIcon(slot, out int x, out int y);

                Rect rect = new Rect(placed.x + ((pad + x) * aspect), placed.yMax - ((pad + y + texture.height) * scale),
                    texture.width * aspect, texture.height * scale);

                _spellRects[slot] = rect;
                ((RectTransform)image.transform).anchoredPosition = rect.position;
                ((RectTransform)image.transform).sizeDelta = rect.size;
            }

            // The hover text below the hollow, right-aligned to it - above it at the screen's bottom.
            string tip = HoveredSpell >= 0 ? Session.Magic.ActiveSpellText(HoveredSpell) : string.Empty;

            _spellTip.enabled = !string.IsNullOrEmpty(tip);
            _spellTip.text = tip;
            _spellTip.fontSize = FontOf(UWModernLayout.ElementEnum.Spells);

            PlaceTip(placed.xMax, placed.yMax, placed.y, 2f * scale);

            return true;
        }

        /// <summary>The active spell under a screen point, -1 for none.</summary>
        public int SpellAt(Vector2 pointer)
        {
            for (int slot = 0; slot < _spellRects.Length; slot++)
            {
                if (_spellRects[slot].width > 0f && _spellRects[slot].Contains(pointer))
                    return slot;
            }

            return -1;
        }
    }
}
