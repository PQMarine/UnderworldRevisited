using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE DOCKED PANEL'S STATE MACHINE, shared by the
    /// character panel (UWModernPanel, docked at the right edge) and the rune panel
    /// (UWModernRunePanel, its mirror at the left edge):
    ///
    ///   - closed, only its HANDLE shows, a tab of leather that is one piece with the panel; with the
    ///     pointer free and near the handle the panel PEEKS out a little (not while it is placed
    ///     freely); a click on the handle or the peeking edge opens it, a click on the handle closes it;
    ///   - it SLIDES out and in (SlideRate), its height glides to what its tab needs;
    ///   - the TAB HEADERS and the PIN on the row over its top edge, once it is out; the pin keeps it
    ///     out (each panel's own setting) and takes its handle away;
    ///   - moved in the layout editor it is a FREE window: no handle, no peeking, no sliding;
    ///   - Escape and the pad's B close it through UWModernUi's chain (IUWModernClosable) - each panel
    ///     says when it has something to close and what closing means.
    ///
    /// What differs stays in the panels: the side (DockedLeft, the mirrored handle and pin), what a
    /// click opens, the tabs' content, the help (UWModernPanel) and the tablet and the spells
    /// (UWModernRunePanel).
    /// </summary>
    public abstract class UWModernDockedPanel : UWSceneBehaviour, IUWModernClosable
    {
        /// <summary>The layout in original pixels, the same for both panels.</summary>
        protected const int TopMargin = 14;

        protected const int HandleWidth = 9;

        protected const int HandleHeight = 40;

        /// <summary>Below the minimap (UWModernMinimap: 4 margin + 96) and a gap of 4.</summary>
        protected const int HandleTop = 104;

        /// <summary>How far the panel peeks out while the pointer is near the handle.</summary>
        protected const int PeekWidth = 15;

        /// <summary>How near (original pixels left of the character panel's handle, right of the rune
        /// panel's - away from the panel) counts as near.</summary>
        protected const int PeekReach = 14;

        protected const int TabHeaderWidth = 30;

        protected const int TabHeaderHeight = 9;

        /// <summary>The pin at the right end of the tab row.</summary>
        protected const int PinWidth = 11;

        protected const int ContentPad = 6;

        /// <summary>How fast the panel slides: the share of the way left that is covered per second
        /// (exponentially).</summary>
        protected const float SlideRate = 14f;

        protected UWControlScheme _scheme;

        protected Canvas _canvas;

        protected RectTransform _root;

        protected RawImage _back;

        protected RawImage _handle;

        protected Text _handleText;

        protected RawImage[] _tabBacks;

        protected Text[] _tabTexts;

        protected RawImage _pin;

        protected RawImage _pinIcon;

        /// <summary>The leather, built for the panel's size and the backs' and colours' version
        /// (UWModernBacks.ArtVersion) - UWVersionedTexture.</summary>
        protected readonly UWVersionedTexture _backArt = new UWVersionedTexture();

        protected Texture2D _tabTexture;

        protected Texture2D _pinTexture;

        protected Texture2D _pinIconTexture;

        protected bool _open;

        protected bool _peek;

        /// <summary>How many screen pixels of the panel are out now - it glides towards its target.</summary>
        protected float _shown;

        /// <summary>The panel's height in original rows, gliding as the width.</summary>
        protected float _rows;

        protected float _scale = 1f;

        // Screen rectangles (pixels, bottom-left origin) of the last layout, for the clicks.
        protected Rect _panelRect;

        protected Rect _handleRect;

        protected Rect _pinRect;

        protected readonly Rect[] _tabRects = new Rect[2];

        public bool IsOpen => _open;

        /// <summary>
        /// THE HIGHEST A DOCKED PANEL'S TOP MAY GO (screen pixels from the bottom): the screen's top margin -
        /// or, where the player put the action bar over the panel's column in the upper half of the screen,
        /// below the bar with room for the tab row. The bar stays where it was put; the docked panel makes room, as the
        /// parts do.
        /// </summary>
        protected float TopLimit(float left, float right, float scale)
        {
            float top = Screen.height - (TopMargin * scale);
            UWModernActionBar bar = Modern.ActionBar;

            if (bar == null)
                return top;

            Rect barRect = bar.ScreenRect;

            if (barRect.width <= 0f || barRect.xMax <= left || barRect.xMin >= right || barRect.center.y < Screen.height * 0.5f)
                return top;

            return Mathf.Round(Mathf.Min(top, barRect.yMin - (TabHeaderHeight * scale)));
        }

        /// <summary>The handle where it was laid out last (the layout editor drags it along the edge).</summary>
        public Rect HandleRect => _handleRect;

        /// <summary>Whether Escape has something to close here (UWModernUi's closable chain).</summary>
        public abstract bool IsClosable { get; }

        public abstract void Close();

        /// <summary>Docked at the left edge, its handle at its right (the rune panel); else at the
        /// right edge, its handle at its left (the character panel).</summary>
        protected abstract bool DockedLeft { get; }

        /// <summary>The layout editor's element of the panel (free when placed there).</summary>
        protected abstract UWModernLayout.ElementEnum Element { get; }

        /// <summary>Pinned: always out (the panel's own setting).</summary>
        protected abstract bool IsPinned { get; }

        protected abstract void SetPinnedSetting(bool pinned);

        /// <summary>Whether the panel is on the screen at all.</summary>
        protected abstract bool IsShown();

        /// <summary>A click on the closed panel's handle or peeking edge: open it on the tab it opens on.</summary>
        protected abstract void OpenByClick();

        /// <summary>Whether a screen point lies on the panel, its handle, tabs or pin - nothing goes
        /// into the world through it.</summary>
        public bool Contains(Vector2 pointer)
        {
            return IsShown() && (_panelRect.Contains(pointer) || _handleRect.Contains(pointer)
                || _tabRects[0].Contains(pointer) || _tabRects[1].Contains(pointer) || _pinRect.Contains(pointer));
        }

        // ------------------------------------------------- Input

        /// <summary>The pointer near the closed panel's handle, or on its peeking edge: it peeks out
        /// (not while it is placed freely).</summary>
        protected void UpdatePeek(Vector2 pointer)
        {
            if (IsCovered)
            {
                _peek = false;
                return;
            }

            float left = DockedLeft ? _handleRect.xMin : _handleRect.xMin - (PeekReach * _scale);
            Rect near = new Rect(left, _handleRect.yMin - (4 * _scale),
                _handleRect.width + (PeekReach * _scale), _handleRect.height + (8 * _scale));

            _peek = !_open && !Modern.Layout.IsPlaced(Element)
                && (near.Contains(pointer) || _panelRect.Contains(pointer));
        }

        /// <summary>The panel's place among what lies under the pointer.</summary>
        protected abstract UWPointerLayer PointerLayer { get; }

        protected override void Entered()
        {
            JoinPointer(PointerLayer, Contains);
        }

        /// <summary>
        /// A WINDOW OVER THE PANEL TAKES THE POINTER (GitHub issue 25): where one covers the panel, its handle or its
        /// edge, the panel neither peeks nor takes the click.
        /// </summary>
        protected bool IsCovered => !Scene.PointerLayers.Reaches(PointerLayer);

        /// <summary>A left press on the panel's own controls: the pin pins or unpins, the handle opens
        /// or closes, the closed panel's edge opens it. True when the press was theirs.</summary>
        protected bool ClickChrome(Vector2 pointer)
        {
            if (_pinRect.Contains(pointer))
            {
                SetPinnedSetting(!IsPinned);
                return true;
            }

            if (_handleRect.Contains(pointer))
            {
                if (_open)
                    Close();
                else
                    OpenByClick();

                return true;
            }

            if (!_open && _panelRect.Contains(pointer))
            {
                OpenByClick();
                return true;
            }

            return false;
        }

        /// <summary>The tab header under a screen point, -1 for none.</summary>
        protected int TabAt(Vector2 pointer)
        {
            for (int tab = 0; tab < _tabRects.Length; tab++)
            {
                if (_tabRects[tab].Contains(pointer))
                    return tab;
            }

            return -1;
        }

        // ------------------------------------------------- Sliding

        /// <summary>The share of the way the panel glides this frame.</summary>
        protected static float SlideStep()
        {
            return 1f - Mathf.Exp(-SlideRate * Time.unscaledDeltaTime);
        }

        /// <summary>The next layout puts the panel where it is going at once (SnapNextLayout).</summary>
        private bool _snapNext;

        /// <summary>
        /// NO SLIDE FOR THE NEXT OPEN OR CLOSE: the windows the free pointer opens and closes
        /// (UWModernPointer, the FreeOpens* settings of UWUserData) are there at once, so the pad's pointer placed on the backpack
        /// lands on the slot and not on the character panel sliding in over it. Its keys and its handle keep the slide.
        /// </summary>
        public void SnapNextLayout()
        {
            _snapNext = true;
        }

        /// <summary>The share of the way the panel glides in this layout: all of it once after SnapNextLayout.</summary>
        protected float TakeSlideStep()
        {
            if (!_snapNext)
                return SlideStep();

            _snapNext = false;
            return 1f;
        }

        /// <summary>A value gliding towards its target, there once it is nearer than snap.</summary>
        protected static float Glide(float value, float target, float step, float snap)
        {
            return Mathf.Abs(value - target) < snap ? target : Mathf.Lerp(value, target, step);
        }

        /// <summary>How far the panel is to be out: its width when open, the peek near the handle
        /// (not when free), else nothing.</summary>
        protected float TargetShown(float openWidth, bool free)
        {
            return _open ? openWidth : _peek && !free ? PeekWidth * _scale : 0f;
        }

        // ------------------------------------------------- Drawing

        /// <summary>The leather at the panel's size in original pixels, built for it and the backs'
        /// and colours' version; shown while the panel is out.</summary>
        protected void LayoutBack(int width, int height, float left, float bottom)
        {
            UWArtStamp backStamp = UWVersionedTexture.Backs(width, height);

            if (!_backArt.IsCurrent(backStamp))
            {
                _back.texture = _backArt.Set(backStamp, UWModernHudArt.BuildPartLeather(Modern.BackOf(Element), Modern.Data.GameData.Textures,
                    width, height, Modern.Filter));
            }

            _back.enabled = _shown > 0.5f;
            UWUiKit.SetRect(_back.rectTransform, left, bottom, width * _scale, height * _scale);
        }

        /// <summary>The handle out of the panel's open side and over its frame there - not when pinned
        /// or free - with its label turned along it.</summary>
        protected void LayoutHandle(Rect handle, bool pinned, bool free)
        {
            float scale = _scale;

            RelabelChrome();

            _handleRect = pinned || free ? Rect.zero : handle;
            _handle.enabled = !pinned && !free;
            _handleText.enabled = !pinned && !free;
            UWUiKit.SetRect(_handle.rectTransform, DockedLeft ? handle.x - (UWModernHudArt.LeatherLeft * scale) : handle.x, handle.y,
                (HandleWidth + UWModernHudArt.LeatherLeft) * scale, handle.height);

            RectTransform label = _handleText.rectTransform;
            label.pivot = new Vector2(0.5f, 0.5f);
            label.anchoredPosition = handle.center;
            label.sizeDelta = new Vector2(handle.height, handle.width);
            label.localRotation = Quaternion.Euler(0f, 0f, DockedLeft ? -90f : 90f);
            _handleText.fontSize = Mathf.Max(9, Mathf.RoundToInt(4f * scale));
        }

        /// <summary>
        /// The tab headers and the pin over the top edge, once the panel is out (width its width in
        /// original pixels, tab the tab shown). The pin at the right end of the row: upright and
        /// bright when pinned, tilted otherwise (to the panel's open side). Whether the row shows.
        /// </summary>
        protected bool LayoutTabRow(float left, float top, int width, int tab, bool pinned)
        {
            float scale = _scale;
            bool rowShown = _open && _shown > PeekWidth * scale;

            for (int tabIndex = 0; tabIndex < _tabBacks.Length; tabIndex++)
            {
                Rect tabRect = new Rect(left + ((ContentPad + (tabIndex * (TabHeaderWidth + 2))) * scale), top - (2 * scale),
                    TabHeaderWidth * scale, TabHeaderHeight * scale);

                _tabRects[tabIndex] = rowShown ? tabRect : Rect.zero;
                _tabBacks[tabIndex].enabled = rowShown;
                _tabTexts[tabIndex].enabled = rowShown;
                _tabBacks[tabIndex].color = tab == tabIndex ? Color.white : new Color(0.68f, 0.68f, 0.68f, 1f);
                _tabTexts[tabIndex].color = tab == tabIndex ? UWModernPalette.Text : UWModernPalette.Dim;
                _tabTexts[tabIndex].fontSize = Mathf.Max(9, Mathf.RoundToInt(4.2f * scale));
                UWUiKit.SetRect(_tabBacks[tabIndex].rectTransform, tabRect.x, tabRect.y, tabRect.width, tabRect.height);
                UWUiKit.SetRect(_tabTexts[tabIndex].rectTransform, tabRect.x, tabRect.y + scale, tabRect.width, tabRect.height);
            }

            // The pin at the right end of the row: upright and bright when pinned, tilted otherwise.
            Rect pin = new Rect(left + ((width - ContentPad - PinWidth) * scale), top - (2 * scale),
                PinWidth * scale, TabHeaderHeight * scale);

            _pinRect = rowShown ? pin : Rect.zero;
            _pin.enabled = rowShown;
            _pinIcon.enabled = rowShown;
            _pin.color = pinned ? Color.white : new Color(0.68f, 0.68f, 0.68f, 1f);
            _pinIcon.color = pinned ? Color.white : new Color(0.78f, 0.78f, 0.78f, 1f);
            UWUiKit.SetRect(_pin.rectTransform, pin.x, pin.y, pin.width, pin.height);

            RectTransform pinIcon = _pinIcon.rectTransform;
            pinIcon.pivot = new Vector2(0.5f, 0.5f);
            pinIcon.anchoredPosition = pin.center + new Vector2(0f, 0.5f * scale);
            pinIcon.sizeDelta = new Vector2(7f * scale, 7f * scale);
            pinIcon.localRotation = Quaternion.Euler(0f, 0f, pinned ? 0f : DockedLeft ? -35f : 35f);

            return rowShown;
        }

        // ------------------------------------------------- Building

        /// <summary>The panel's own controls under root, in this order: the tab headers, the pin and
        /// its icon, the leather, the handle (mirrored at the left edge: its open side joins the
        /// panel) and its label.</summary>
        protected void BuildChrome(Transform root, string[] tabIds, string handleId)
        {
            _tabBacks = new RawImage[2];
            _tabTexts = new Text[2];
            _tabIds = tabIds;
            _handleId = handleId;

            for (int tab = 0; tab < 2; tab++)
            {
                _tabBacks[tab] = UWUiKit.CreateRawImage(root, "Tab " + tabIds[tab]);
                UWPixelArtUI.Apply(_tabBacks[tab]);
                _tabTexts[tab] = UWUiKit.CreateText(root, tabIds[tab], TextAnchor.MiddleCenter, UWModernPalette.Text);
            }

            _pin = UWUiKit.CreateRawImage(root, "Pin");
            UWPixelArtUI.Apply(_pin);
            _pinIcon = UWUiKit.CreateRawImage(root, "Pin icon");

            _back = UWUiKit.CreateRawImage(root, "Leather");
            UWPixelArtUI.Apply(_back);

            // The handle is the character panel's, mirrored: its open side joins the panel.
            _handle = UWUiKit.CreateRawImage(root, "Handle");
            UWPixelArtUI.Apply(_handle);

            if (DockedLeft)
                _handle.uvRect = new Rect(1f, 0f, -1f, 1f);

            _handleText = UWUiKit.CreateText(root, "Handle label", TextAnchor.MiddleCenter, UWModernPalette.Text);
            _chromeLanguage = -1;
            RelabelChrome();
        }

        /// <summary>The text ids of the tab headers and the handle (BuildChrome).</summary>
        private string[] _tabIds;

        private string _handleId;

        /// <summary>The language the chrome's texts were set in (UWText.LanguageVersion).</summary>
        private int _chromeLanguage = -1;

        /// <summary>The tab headers' and the handle's texts set anew when the language changed (translation
        /// step 3R: a language switched while the game runs shows at once); called on every layout.</summary>
        protected void RelabelChrome()
        {
            if (_chromeLanguage == UWText.LanguageVersion || _tabTexts == null || _tabIds == null)
                return;

            _chromeLanguage = UWText.LanguageVersion;

            for (int tab = 0; tab < _tabTexts.Length && tab < _tabIds.Length; tab++)
                _tabTexts[tab].text = UWText.T(_tabIds[tab]);

            if (_handleText != null)
                _handleText.text = UWText.T(_handleId);
        }

        /// <summary>The tab headers' and the pin's leather in the panel's back and the pin's icon -
        /// the handle's picture is each panel's own.</summary>
        protected void BuildChromeArt(UWTextures textures, FilterMode filter)
        {
            _tabTexture = UWModernHudArt.BuildPartLeather(Modern.BackOf(Element), textures, TabHeaderWidth, TabHeaderHeight, filter);
            _pinTexture = UWModernHudArt.BuildPartLeather(Modern.BackOf(Element), textures, PinWidth, TabHeaderHeight, filter);
            _pinIconTexture = UWModernPanel.BuildPinIcon(48);

            _pin.texture = _pinTexture;
            _pinIcon.texture = _pinIconTexture;

            foreach (RawImage tab in _tabBacks)
                tab.texture = _tabTexture;
        }

        /// <summary>The leather, the tab headers', the pin's and its icon's pictures go.</summary>
        protected void DestroyChromeArt()
        {
            _backArt.Release();

            foreach (Texture2D texture in new[] { _tabTexture, _pinTexture, _pinIconTexture })
            {
                if (texture != null)
                    Destroy(texture);
            }

            _tabTexture = null;
            _pinTexture = null;
            _pinIconTexture = null;
        }
    }
}
