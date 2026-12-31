using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE ORIGINAL'S CHARACTER PANEL IN THE MODERN INTERFACE (Classic+): the original's inventory page
    /// PANELS.GR 0 as an element of its own
    /// (UWModernLayout.ElementEnum.CharacterPage), placed by the layout editor - by default at the
    /// right edge, at the top.
    ///
    /// On it, at the classic frame's places (the page lies at 236/7 of the 320 x 200 frame): the
    /// body and the armour as UWCharacter draws them, the things in the hands, on the shoulders and
    /// on the fingers (UWPaperdollLayout.IconSlots), and the eight backpack slots from the original's
    /// table of the page (UWClickRules.InventorySpotAt). All of it at the original's pixel proportion
    /// (UWModernHudArt.PixelAspectX), as the other original pieces.
    ///
    /// The things are taken and put down by UWModernBags, which asks this page for its slots
    /// (TryGetEquipSlotAt, BackpackSlotAt, SpotAt), as it asks the modern character panel; while the
    /// page shows, the bags' own windows stay shut (UWModernBagPages.IsPageShown).
    ///
    /// THE OPEN CONTAINER as in the original (UWInventoryModel.OpenContainer, one at a time): its
    /// things in the eight slots from the scroll offset on, on the container view's back (INV.GR 6
    /// over the backpack's place), the container's own icon above the slots at the left (a click
    /// closes it, one level up; a thing dropped on it goes one level up), the two arrows at the right
    /// (BUTTONS.GR 27 and 28, shown only where they can scroll; a row per click) - the classic
    /// UWHudInventory's places.
    ///
    /// PER GAME: every place on the page is the running game's
    /// (UWPaperdollGeometry): the page's place on the screen, the figure, the armour in the game's
    /// drawing order, the six things, the backpack's boxes and middles, the weight with its colour, the
    /// open bag's back, icon and arrows, and which spot a point is. The second game's page and the bag's
    /// back are opaque everywhere, its arrows clear in their own colour 0, as its classic page draws them.
    /// </summary>
    public class UWModernInventoryPage : IUWModernPart
    {
        /// <summary>The running game's places (stage U5 step 2), as of the last drawing; the screen's pixels.</summary>
        private UWPaperdollGeometry _geometry = UWPaperdollGeometry.Uw1;

        /// <summary>The geometry the armour's drawing order was set for.</summary>
        private UWPaperdollGeometry _orderedFor;

        /// <summary>Where the whole page lies on the game's screen (the first game's 236/7, the second game's 235/7).</summary>
        private int PageX => _geometry.PanelLeft;

        private int PageY => _geometry.PanelTop;

        private RawImage _page;

        private Texture2D _pageTexture;

        private RawImage[] _armour;

        private RawImage[] _icons;

        private RawImage[] _backpack;

        /// <summary>The stack counts: the eight slots, then the six equipment slots - in the bags' look (UWModernBags' slot count).</summary>
        private Text[] _counts;

        /// <summary>The remaining carrying capacity in whole stones, in the page's circle as the classic
        /// UWHudInventory shows it - its centre at the frame's 305/62 (UWClassicLayout.Backpack.WeightCentre), in its colour;
        /// the second game's centred on 305 under row 56, in palette colour 0x88 (UWPaperdollGeometry).</summary>
        private Text _weight;

        /// <summary>The open container's back, its icon and the two scroll arrows.</summary>
        private RawImage _containerBack;

        private RawImage _containerIcon;

        private RawImage _scrollUp;

        private RawImage _scrollDown;

        private Texture2D _containerBackTexture;

        private Texture2D _scrollUpTexture;

        private Texture2D _scrollDownTexture;

        // The container view's places (its back, the icon, the arrows) are the game's: UWPaperdollGeometry.

        private float _scale = 1f;

        /// <summary>What the page shows, read once a frame while it shows: the same view the classic frame (UWHudInventory) draws.</summary>
        private readonly UWInventoryView _view = new UWInventoryView();

        /// <summary>Its own canvas (above the HUD, under the bags' pointer item and menu): it shows in
        /// a conversation as well, for the trade, where the HUD's canvas is off.</summary>
        private Canvas _canvas;

        /// <summary>Where it was drawn (bottom-left origin); empty while hidden.</summary>
        public Rect ScreenRect { get; private set; }

        /// <summary>Whether the page shows (the bags take clicks then, UWModernBags.IsActive).</summary>
        public bool IsShown => ScreenRect.width > 0f;

        private UWModernUi Modern { get; }

        public UWModernInventoryPage(UWModernUi modern)
        {
            Modern = modern;
        }

        private RectTransform _content;

        public void Build(Transform parent)
        {
            _canvas = UWUiKit.CreateOverlayCanvas(parent, "Original character page", UWUiSorting.ModernInventoryPage);
            _canvas.enabled = false;

            // The page's parts in one group, which the classic frame's panel turn squeezes
            // (UWModernClassicArea.ApplySquash).
            _content = UWUiKit.CreateGroup(_canvas.transform, "Content");
            _content.sizeDelta = Vector2.zero;

            Transform root = _content;

            _page = UWUiKit.CreateRawImage(root, "Inventory page");
            UWPixelArtUI.Apply(_page);

            _armour = new RawImage[6];

            for (int at = 0; at < _armour.Length; at++)
            {
                _armour[at] = UWUiKit.CreateRawImage(root, "Paperdoll " + at);
                UWPixelArtUI.Apply(_armour[at]);
            }

            _icons = new RawImage[UWPaperdollLayout.IconSlots.Length];

            for (int at = 0; at < _icons.Length; at++)
            {
                _icons[at] = UWUiKit.CreateRawImage(root, "Equipped " + UWPaperdollLayout.IconSlots[at].Slot);
                UWIconPalette.Apply(_icons[at]);
            }

            _containerBack = UWUiKit.CreateRawImage(root, "Container back");
            UWPixelArtUI.Apply(_containerBack);

            _backpack = new RawImage[UWInventoryModel.BackpackSize];

            for (int at = 0; at < _backpack.Length; at++)
            {
                _backpack[at] = UWUiKit.CreateRawImage(root, "Backpack " + at);
                UWIconPalette.Apply(_backpack[at]);
            }

            _counts = new Text[UWInventoryModel.BackpackSize + UWPaperdollLayout.IconSlots.Length];

            for (int at = 0; at < _counts.Length; at++)
                _counts[at] = UWUiKit.CreateText(root, "Count " + at, TextAnchor.LowerRight, UWModernPalette.HudText, UWUiKit.PageText);

            _weight = UWUiKit.CreateText(root, "Weight", TextAnchor.LowerRight, UWModernPalette.HudText, UWUiKit.PageText);
            _weight.alignment = TextAnchor.MiddleCenter;

            _containerIcon = UWUiKit.CreateRawImage(root, "Open container");
            UWIconPalette.Apply(_containerIcon);
            _scrollUp = UWUiKit.CreateRawImage(root, "Container scroll up");
            UWPixelArtUI.Apply(_scrollUp);
            _scrollDown = UWUiKit.CreateRawImage(root, "Container scroll down");
            UWPixelArtUI.Apply(_scrollDown);
        }

        /// <summary>Once a frame while the modern HUD shows; pixelScale is UWModernUi.PixelScale.</summary>
        public void Update(float pixelScale)
        {
            ScreenRect = Rect.zero;

            if (_page == null)
                return;

            // In Classic Wide only while the frame's panel shows it (UWModernClassicArea.Page).
            if (!Modern.Layout.IsCharacterPageShown || Modern.Session == null || Modern.Data == null
                || (Modern.Layout.IsClassic && Modern.ClassicArea.Page != UWModernClassicArea.PageEnum.Inventory))
            {
                Hide();
                return;
            }

            Modern.ClassicArea.ApplySquash(_content);

            // The original's pictures, shared and following the colour help in place (UWGrTextures): the running game's,
            // the second game's page and bag back opaque, its arrows clear in their own colour 0 (stage U5 step 2).
            UWTextures textures = Modern.Data.GameData.Textures;

            _geometry = UWPaperdollGeometry.Of(textures);

            UWPaperdollGeometry at = _geometry;
            UWGrTextures.ModeEnum opaque = at.PicturesOpaque ? UWGrTextures.ModeEnum.Opaque : UWGrTextures.ModeEnum.Picture;
            UWGrTextures.ModeEnum arrows = at.PicturesOpaque ? UWGrTextures.ModeEnum.ZeroClear : UWGrTextures.ModeEnum.Picture;

            _pageTexture = UWGrTextures.Get(textures, UWTexture.TextureTypes.PANELS, 0, Modern.Filter, opaque);
            _containerBackTexture = UWGrTextures.Get(textures, UWTexture.TextureTypes.INV, at.BagBackPicture, Modern.Filter, opaque);
            _scrollUpTexture = UWGrTextures.Get(textures, UWTexture.TextureTypes.BUTTONS, at.UpArrowPicture, Modern.Filter, arrows);
            _scrollDownTexture = UWGrTextures.Get(textures, UWTexture.TextureTypes.BUTTONS, at.DownArrowPicture, Modern.Filter, arrows);

            if (_pageTexture == null)
            {
                Hide();
                return;
            }

            _scale = pixelScale * Modern.Layout.Scale(UWModernLayout.ElementEnum.CharacterPage);

            float width = _pageTexture.width * _scale * UWModernHudArt.PixelAspectX;
            float height = _pageTexture.height * _scale;
            Rect placed = Modern.Layout.Place(UWModernLayout.ElementEnum.CharacterPage,
                new Rect(Screen.width - width - (4f * pixelScale), Screen.height - height - (4f * pixelScale), width, height));

            Modern.Layout.Report(UWModernLayout.ElementEnum.CharacterPage, placed);
            ScreenRect = placed;
            _canvas.enabled = true;

            _page.texture = _pageTexture;
            _page.enabled = true;
            UWUiKit.SetRect(_page.rectTransform, placed.x, placed.y, placed.width, placed.height);

            IUWModernArt art = Modern.Session.Art;

            Place(_armour[0], art.FigureTexture(UWModernFigurePiece.Body), new Vector2Int(at.BodyX, at.BodyY));
            Place(_armour[1 + UWPaperdollGeometry.Helmet], art.FigureTexture(UWModernFigurePiece.Helmet), ArmourAt(UWPaperdollGeometry.Helmet));
            Place(_armour[1 + UWPaperdollGeometry.Gloves], art.FigureTexture(UWModernFigurePiece.Gloves), ArmourAt(UWPaperdollGeometry.Gloves));
            // The first game's legs' picture carries its drop itself (UWPaperdollView.LegsDrop).
            Place(_armour[1 + UWPaperdollGeometry.Legs], art.FigureTexture(UWModernFigurePiece.Legs), ArmourAt(UWPaperdollGeometry.Legs));
            Place(_armour[1 + UWPaperdollGeometry.Chest], art.FigureTexture(UWModernFigurePiece.Chest), ArmourAt(UWPaperdollGeometry.Chest));
            Place(_armour[1 + UWPaperdollGeometry.Boots], art.FigureTexture(UWModernFigurePiece.Boots), ArmourAt(UWPaperdollGeometry.Boots));
            OrderArmour();

            UWInventoryModel inventory = Modern.Inventory;

            _view.Refresh(inventory != null ? inventory : null, Modern.Data, Modern.Session.Character.MaxLoad);

            for (int slot = 0; slot < at.IconSlots.Length; slot++)
            {
                (UWArmorItemMap.BodySlot _, float x, float y, float size) = at.IconSlots[slot];
                UWInventoryView.Slot handSlot = _view.Hands[slot];

                PlaceIcon(_icons[slot], handSlot.Picture, x + (size * 0.5f), y + (size * 0.5f) - (size < 16f ? at.RingIconYOffset : 0f));
                PlaceCount(_counts[UWInventoryModel.BackpackSize + slot], handSlot, x + Mathf.Max(size, 16f), y + Mathf.Max(size, 16f));
            }

            // The backpack's things in the eight places - the pictures centred on the game's middles, the counts at
            // the boxes' bottom right - or the open container's from its offset on.
            PlaceContainerView();

            for (int slot = 0; slot < _backpack.Length; slot++)
            {
                UWInventoryView.Slot pageSlot = _view.PageSlot(slot);
                UWRectInt box = at.BackpackBoxes[slot];

                PlaceIcon(_backpack[slot], pageSlot.Picture, at.BackpackCentreX[slot], at.BackpackCentreRow[slot]);
                PlaceCount(_counts[slot], pageSlot, box.X + box.Width, box.Y + box.Height);
            }

            PlaceWeight(inventory);
        }

        /// <summary>A piece of armour's place (UWPaperdollGeometry.Helmet to Boots) on the game's screen.</summary>
        private Vector2Int ArmourAt(int piece)
        {
            return new Vector2Int(_geometry.ArmourX[piece], _geometry.ArmourY[piece]);
        }

        /// <summary>The armour drawn in the game's order (UWPaperdollGeometry.ArmourOrder: the first game's helmet to
        /// boots, the second game's ArmorSlots - leggings, chest, boots, gloves, helmet), right above the body.</summary>
        private void OrderArmour()
        {
            if (_orderedFor == _geometry)
                return;

            _orderedFor = _geometry;

            int body = _armour[0].transform.GetSiblingIndex();

            for (int at = 0; at < _geometry.ArmourOrder.Length; at++)
                _armour[1 + _geometry.ArmourOrder[at]].transform.SetSiblingIndex(body + 1 + at);
        }

        /// <summary>The remaining carrying capacity (maximum weight minus the load, at least 0) in
        /// whole stones, centred in the circle - as UWHudInventory.RefreshWeight shows it, both from
        /// UWInventoryWeight.RemainingStones (UWInventoryView.RemainingStones).</summary>
        private void PlaceWeight(UWInventoryModel inventory)
        {
            if (inventory == null || Modern.Session == null || !Modern.Session.Character.IsLoaded)
            {
                _weight.enabled = false;
                return;
            }

            int stones = _view.RemainingStones;
            Vector2 centre = new Vector2(_geometry.WeightCentreX, _geometry.WeightCentreRow);
            float aspect = _scale * UWModernHudArt.PixelAspectX;
            float width = 30f * aspect;
            float height = 10f * _scale;

            _weight.enabled = true;
            _weight.color = UWUiKit.Colour(_geometry.WeightColour(Modern.Data.GameData.Palettes));
            _weight.text = stones.ToString();
            _weight.fontSize = Mathf.Max(9, Mathf.RoundToInt(5f * _scale));
            UWUiKit.SetRect(_weight.rectTransform, ScreenRect.x + ((centre.x - PageX) * aspect) - (width * 0.5f),
                ScreenRect.yMax - ((centre.y - PageY) * _scale) - (height * 0.5f), width, height);
        }

        public void Hide()
        {
            ScreenRect = Rect.zero;

            if (_page == null)
                return;

            _page.enabled = false;
            _canvas.enabled = false;

            foreach (RawImage image in _armour)
                image.enabled = false;

            foreach (RawImage image in _icons)
                image.enabled = false;

            foreach (RawImage image in _backpack)
                image.enabled = false;

            foreach (Text count in _counts)
                count.enabled = false;

            _weight.enabled = false;

            _containerBack.enabled = false;
            _containerIcon.enabled = false;
            _scrollUp.enabled = false;
            _scrollDown.enabled = false;
        }

        /// <summary>The open container's back, icon and arrows at the classic frame's places, or none.</summary>
        private void PlaceContainerView()
        {
            bool open = _view.ShowsContainer;
            float aspect = _scale * UWModernHudArt.PixelAspectX;

            _containerBack.enabled = open && _containerBackTexture != null;

            if (_containerBack.enabled)
            {
                _containerBack.texture = _containerBackTexture;
                UWUiKit.SetRect(_containerBack.rectTransform, ScreenRect.x + ((_geometry.BagBackLeft - PageX) * aspect),
                    ScreenRect.yMax - ((_geometry.BagBackTop - PageY + _containerBackTexture.height) * _scale),
                    _containerBackTexture.width * aspect, _containerBackTexture.height * _scale);
            }

            // The open variant (UWObjectAppearance.OpenContainerPicture, read through UWInventoryView.ContainerPicture), as the
            // classic frame and the modern bags show it, not the closed picture.
            UWTexture source = _view.ContainerPicture;

            if (source != null)
            {
                Texture2D icon = Icon(source);

                _containerIcon.texture = icon;
                _containerIcon.enabled = true;
                UWUiKit.SetRect(_containerIcon.rectTransform, ScreenRect.x + ((_geometry.BagIconLeft - PageX) * aspect),
                    ScreenRect.yMax - ((_geometry.BagIconBottom - PageY) * _scale), icon.width * aspect, icon.height * _scale);
            }
            else
                _containerIcon.enabled = false;

            bool up = _view.ShowsScrollUp && _scrollUpTexture != null;
            bool down = _view.ShowsScrollDown && _scrollDownTexture != null;
            int upWidth = _scrollUpTexture != null ? _scrollUpTexture.width : 0;
            int downWidth = _scrollDownTexture != null ? _scrollDownTexture.width : 0;

            PlaceArrow(_scrollDown, _scrollDownTexture, down, _geometry.ArrowLeft(false, upWidth, downWidth));
            PlaceArrow(_scrollUp, _scrollUpTexture, up, _geometry.ArrowLeft(true, upWidth, downWidth));
        }

        /// <summary>An arrow by its left edge and the game's row below the arrows (UWPaperdollGeometry.ArrowBottom).</summary>
        private void PlaceArrow(RawImage image, Texture2D texture, bool shown, int left)
        {
            image.enabled = shown;

            if (!shown)
                return;

            float aspect = _scale * UWModernHudArt.PixelAspectX;

            image.texture = texture;
            UWUiKit.SetRect(image.rectTransform, ScreenRect.x + ((left - PageX) * aspect),
                ScreenRect.yMax - ((_geometry.ArrowBottom - PageY) * _scale), texture.width * aspect, texture.height * _scale);
        }

        /// <summary>Whether the up arrow (it raises the offset, UWInventoryModel) and the down arrow show.</summary>
        public bool IsScrollUpShown => _scrollUp != null && _scrollUp.enabled;

        public bool IsScrollDownShown => _scrollDown != null && _scrollDown.enabled;

        public bool IsContainerIconShown => _containerIcon != null && _containerIcon.enabled;

        /// <summary>Whether a screen point lies on the page - nothing goes into the world through it.</summary>
        public bool Contains(Vector2 pointer)
        {
            return ScreenRect.width > 0f && ScreenRect.Contains(pointer);
        }

        /// <summary>The equipment slot under a screen point, by the game's table of the page
        /// (UWPaperdollGeometry.SpotAt), as UWModernPanel.TryGetEquipSlotAt.</summary>
        public bool TryGetEquipSlotAt(Vector2 pointer, out UWArmorItemMap.BodySlot slot)
        {
            slot = UWArmorItemMap.BodySlot.Helmet;

            if (!TryGetSpotAt(pointer, out UWClickRules.InventorySpot spot))
                return false;

            UWArmorItemMap.BodySlot? bodySlot = UWClickRules.BodySlotOf(spot);

            if (!bodySlot.HasValue)
                return false;

            slot = bodySlot.Value;
            return true;
        }

        /// <summary>A slot's place on the screen (for the bags' split box and menu), empty while hidden.</summary>
        public Rect BackpackSlotRect(int slot)
        {
            if (!IsShown || slot < 0 || slot >= UWInventoryModel.BackpackSize)
                return Rect.zero;

            UWRectInt box = _geometry.BackpackBoxes[slot];
            float aspect = _scale * UWModernHudArt.PixelAspectX;

            return new Rect(ScreenRect.x + ((box.X - PageX) * aspect), ScreenRect.yMax - ((box.Y + box.Height - PageY) * _scale),
                box.Width * aspect, box.Height * _scale);
        }

        /// <summary>The backpack slot (0 to 7) under a screen point, -1 for none.</summary>
        public int BackpackSlotAt(Vector2 pointer)
        {
            return TryGetSpotAt(pointer, out UWClickRules.InventorySpot spot) ? UWClickRules.BackpackSlotOf(spot) : -1;
        }

        /// <summary>The spot of the page under a screen point (the original's table), None for none.</summary>
        public UWClickRules.InventorySpot SpotAt(Vector2 pointer)
        {
            return TryGetSpotAt(pointer, out UWClickRules.InventorySpot spot) ? spot : UWClickRules.InventorySpot.None;
        }

        /// <summary>
        /// The spot of the page under a screen point, in the game's screen coordinates (the game's table,
        /// UWPaperdollGeometry.SpotAt). NONE WHILE THE
        /// CLASSIC WIDE PANEL TURNS: turning to the stats or the rune tablet, the page's slots, paperdoll and arrows
        /// must not take clicks, as the classic panel locks its
        /// slots during the turn (UWHudPanel.IsInventoryClickable): the page stands squeezed then and
        /// the spots do not lie where they appear. The page still counts as UI (Contains), so
        /// nothing goes into the world through it meanwhile.
        /// </summary>
        private bool TryGetSpotAt(Vector2 pointer, out UWClickRules.InventorySpot spot)
        {
            spot = UWClickRules.InventorySpot.None;

            if (!Contains(pointer) || Modern.ClassicArea.IsTurning)
                return false;

            int x = PageX + Mathf.FloorToInt((pointer.x - ScreenRect.x) / (_scale * UWModernHudArt.PixelAspectX));
            int row = PageY + Mathf.FloorToInt((ScreenRect.yMax - pointer.y) / _scale);

            spot = _geometry.SpotAt(x, row);

            return spot != UWClickRules.InventorySpot.None;
        }

        /// <summary>A picture of the figure at its place on the frame (MAIN.BYT pixels); an empty
        /// slot's placeholder (1 x 1) is not shown.</summary>
        private void Place(RawImage image, Texture2D texture, Vector2Int at)
        {
            if (texture == null || texture.width <= 1)
            {
                image.enabled = false;
                return;
            }

            float aspect = _scale * UWModernHudArt.PixelAspectX;

            image.texture = texture;
            image.enabled = true;
            UWUiKit.SetRect(image.rectTransform, ScreenRect.x + ((at.x - PageX) * aspect),
                ScreenRect.yMax - ((at.y - PageY + texture.height) * _scale), texture.width * aspect, texture.height * _scale);
        }

        /// <summary>A thing's picture (UWInventoryView.Slot.Picture) centred on a point of the frame
        /// (MAIN.BYT pixels, rows from the top).</summary>
        private void PlaceIcon(RawImage image, UWTexture source, float centreX, float centreRow)
        {
            UWTexture picture = source;

            if (picture == null)
            {
                image.enabled = false;
                return;
            }

            Texture2D texture = Icon(picture);
            float aspect = _scale * UWModernHudArt.PixelAspectX;

            image.texture = texture;
            image.enabled = true;
            UWUiKit.SetRect(image.rectTransform, Mathf.Round(ScreenRect.x + ((centreX - PageX - (texture.width * 0.5f)) * aspect)),
                Mathf.Round(ScreenRect.yMax - ((centreRow - PageY + (texture.height * 0.5f)) * _scale)),
                texture.width * aspect, texture.height * _scale);
        }

        /// <summary>A stack's count at the bottom right of its slot (frame pixels: the slot's right
        /// edge and bottom row), none for a single thing.</summary>
        private void PlaceCount(Text text, UWInventoryView.Slot slot, float right, float bottomRow)
        {
            int count = slot.Count;

            text.enabled = slot.ShowsCount;

            if (!slot.ShowsCount)
                return;

            float aspect = _scale * UWModernHudArt.PixelAspectX;
            float height = 10f * _scale;

            text.text = count.ToString();
            text.fontSize = Mathf.Max(9, Mathf.RoundToInt(4f * _scale));
            UWUiKit.SetRect(text.rectTransform, ScreenRect.x + ((right - PageX) * aspect) - (40f * _scale) + _scale,
                ScreenRect.yMax - ((bottomRow - PageY) * _scale) - _scale, 40f * _scale, height);
        }

        /// <summary>An icon (palette indices, UWIconPalette), shared (UWIconCache).</summary>
        private Texture2D Icon(UWTexture source)
        {
            return UWIconCache.Texture(source, Modern.Filter);
        }
    }
}
