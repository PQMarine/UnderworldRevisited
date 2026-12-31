using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UWDataImport.UWData;
using UWDataImport;
using System.Collections.Generic;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// The HUD section "the paper doll slots, the backpack grid, the container view and the number labels".
    /// The owner hands in the game data, the frame, the character, the interaction and the inventory
    /// through _ui. UWGameUI keeps the public entry points as forwards.
    /// </summary>
    public sealed class UWHudInventory
    {
        private readonly UWGameUI _ui;

        internal UWHudInventory(UWGameUI ui)
        {
            _ui = ui;
        }

        /// <summary>What the page shows, read once a frame at the start of Update: the slots, the hands
        /// and rings, the open container's picture, the arrows and the weight - the same view the
        /// modern original page (UWModernInventoryPage) draws.</summary>
        private readonly UWInventoryView _view = new UWInventoryView();

        private Image[] _backpackSlotImages;
        internal UWObject[] _backpackItemsShown;

        /// <summary>The picture currently shown per backpack slot - an item can change its
        /// picture without changing slot (combining, lighting). See
        /// RefreshBackpackSlots.</summary>
        internal UWTexture[] _backpackSourcesShown;

        // Original: opened container (see UWInventoryModel.OpenContainer) - own panel,
        // laid exactly over the backpack grid (see BuildCanvas for the values taken over 1:1 there).
        // It replaces the backpack visually AND as hit target while a container is open (see
        // RefreshContainerVisibility/GetBackpackSlotUnderMouse).
        // A click on a scroll arrow pages by one whole row (UWInventoryView.ScrollStep).
        private const int ContainerColumns = BackpackColumns;
        internal const int ContainerSlotCount = UWInventoryModel.ContainerSlotCount;
        internal RectTransform _containerPanelRect;
        private Image[] _containerSlotImages;
        internal UWObject[] _containerItemsShown;

        internal UWTexture[] _containerSourcesShown;

        // Original: the picture of the open container, above and left-aligned to the container panel.
        // Left click on it closes (see UWItemDrag/IsContainerOpenIconUnderMouse). The
        // containers 128 to 139 show their open variant, urn, quiver and bowl (140 to
        // 142) have none and show themselves - see RefreshContainerOpenIcon.
        private const float ContainerOpenIconLeft = UWClassicLayout.Container.OpenIconLeft;
        private const float ContainerOpenIconTop = UWClassicLayout.Container.OpenIconTop;
        private Image _containerOpenIconImage;
        private UWObject _containerOpenIconShownFor;

        // Original: two scroll arrows at the container panel page its 8-slot window (see
        // UWInventoryModel.ScrollContainer) - for containers with more than 8 contents (from the
        // original level state, not reachable by dropping, see DropCursorItemInContainer).
        // The graphic comes from BUTTONS.GR (27 up, 28 down, loaded in Init);
        // BuildCanvas only creates placeholder squares for the prefab. Position:
        // same height as the container icon (ContainerOpenIconTop), but
        // right-aligned with the same ~5px margin as its left alignment, only measured from the right
        // panel edge (panel edge lies at about X 321, see ContainerInventory rect
        // in BuildCanvas) - both side by side (not stacked), down arrow at the edge,
        // up arrow directly next to it.
        internal const float ContainerScrollTop = ContainerOpenIconTop;
        private const float ContainerScrollDownRight = UWClassicLayout.Container.ScrollDownRight;
        internal const float ContainerScrollSize = UWClassicLayout.Container.ScrollSize;

        // UpArrow needs, beyond merely leaning on "directly left of the DownArrow" (see Init),
        // some additional spacing to the left.
        private const float ContainerScrollUpExtraLeftOffset = UWClassicLayout.Container.ScrollUpExtraLeft;
        private Image _containerScrollUpImage;
        private Image _containerScrollDownImage;

        // The equipment slots of the paper doll in a fixed order: the first ArmorSlotCount are the
        // armour pieces with a body-fitted sprite (helmet, chest, gloves, legs, boots); from index
        // ArmorSlotCount on the ring/hand/use slots, which have no such sprite but show
        // their own item icon directly (like a backpack slot), see _equipSlotIcons/
        // RefreshEquipSlotIcons. Which slot lies under the mouse is decided by UWClickRules from the
        // screen position (GetArmorHitZoneUnderMouse), not by the pictures - their RectTransform
        // shrinks to the currently displayed texture.
        internal const int ArmorSlotCount = 5;
        private Image[] _equipSlotIcons;
        internal UWObject[] _equipIconItemsShown;

        /// <summary>Additionally the shown PICTURE: a light source changes its picture when lit
        /// without the object changing - comparing only the object would leave the slot
        /// unchanged then.</summary>
        internal UWTexture[] _equipIconSourcesShown;
        internal static readonly UWArmorItemMap.BodySlot[] s_armorHitZoneSlots =
        {
            UWArmorItemMap.BodySlot.Helmet,
            UWArmorItemMap.BodySlot.Chest,
            UWArmorItemMap.BodySlot.Gloves,
            UWArmorItemMap.BodySlot.Legs,
            UWArmorItemMap.BodySlot.Boots,
            UWArmorItemMap.BodySlot.LeftRing,
            UWArmorItemMap.BodySlot.RightRing,
            UWArmorItemMap.BodySlot.RightHandSlot,    // was MainHand
            UWArmorItemMap.BodySlot.LeftHandSlot,     // was OffHand
            UWArmorItemMap.BodySlot.LeftOffHandSlot,  // was LeftUse
            UWArmorItemMap.BodySlot.RightOffHandSlot, // was RightUse
        };

        // Sits in the paper doll panel itself (4 columns x 2 rows, baked as circles into the
        // original background picture), not as a separate bar - roughly measured per
        // DOSBox screenshot comparison (window ~2x native 320x200,
        // content starts about 20px below the title bar), not yet pixel-exact -
        // to be corrected per further screenshot comparison.
        private const int BackpackColumns = UWClassicLayout.Backpack.Columns;
        private const int BackpackRows = UWClassicLayout.Backpack.Rows;
        internal const int BackpackSlotCount = UWInventoryModel.BackpackSize;
        private const float BackpackSlotSize = UWClassicLayout.Backpack.SlotSize;
        private const float BackpackSlotSpacingX = UWClassicLayout.Backpack.SpacingX;
        private const float BackpackSlotSpacingY = UWClassicLayout.Backpack.SpacingY;
        private const float BackpackGridTop = UWClassicLayout.Backpack.GridTop;
        private const float BackpackGridLeft = UWClassicLayout.Backpack.GridLeft;

        /// <summary>
        /// The arrow's edge needs no conversion here: UWPalette recognises the transparency marker
        /// (dark blue, HSV 240/100/1) as "red=green=0 AND blue&gt;0" (see UWPalette.cs constructor), so
        /// black edge pixels drawn on purpose stay opaque. The icon carries its edge by itself -
        /// UWIconTextureBuilder adds no extra outline (see there), identical to all other
        /// inventory icons.
        /// </summary>
        private void SetContainerScrollArrowSprite(Image image, UWTexture source)
        {
            if (image == null || source == null)
                return;

            Sprite sprite = UWIconCache.Sprite(source, _ui.TextureFilterMode);

            image.sprite = sprite;
            image.color = Color.white;
            UWIconPalette.Apply(image);
            ((RectTransform)image.transform).sizeDelta = new Vector2(sprite.texture.width, sprite.texture.height);
        }

        /// <summary>Occupied ring/hand/use slots as icons - exactly like RefreshBackpackSlots,
        /// only from the view's Hands (UWInventoryModel.GetEquipped, in the order of s_armorHitZoneSlots after
        /// its armour slots, which is UWPaperdollLayout.IconSlots) instead of Backpack[i].</summary>
        private void RefreshEquipSlotIcons()
        {
            if (_ui._inventory == null || _equipSlotIcons == null)
                return;

            for (int i = 0; i < _equipSlotIcons.Length; i++)
            {
                UWInventoryView.Slot slot = _view.Hands[i];
                UWObject item = slot.Item;

                // The stack count depends on the QUANTITY of the item, and that changes without
                // a different item lying in the slot. It is therefore updated BEFORE the shortcut
                // further below.
                RefreshEquipStackCount(i, slot);

                UWTexture source = slot.Picture;

                if (item == _equipIconItemsShown[i] && source == _equipIconSourcesShown[i])
                    continue;

                _equipIconItemsShown[i] = item;
                _equipIconSourcesShown[i] = source;

                Image image = _equipSlotIcons[i];

                if (source == null)
                {
                    image.sprite = null;
                    image.enabled = false;
                    continue;
                }

                // A burning torch or candle flickers - not as a picture sequence, but because
                // the original rotates colour ranges in a circle (see UWPaletteRotation). The lantern
                // drops out by itself, its colours lie outside. The icon is shared (UWIconCache).
                UWIconPalette.Apply(image);

                image.sprite = UWIconCache.Sprite(source, _ui.TextureFilterMode);
                image.enabled = true;
            }
        }

        /// <summary>Original: hides/shows backpack and container grid mutually, depending
        /// on whether UWInventoryModel.OpenContainer is currently set - both grids lie
        /// congruently on top of each other (see BuildCanvas), so never both
        /// active at once. Only switched on an actual state change (SetActive per
        /// frame is otherwise needless).</summary>
        private void RefreshContainerVisibility()
        {
            if (_containerPanelRect == null || _backpackSlotImages == null)
                return;

            bool open = _view.ShowsContainer;

            if (open == _containerPanelRect.gameObject.activeSelf)
                return;

            _containerPanelRect.gameObject.SetActive(open);

            foreach (Image icon in _containerSlotImages)
                icon.transform.parent.gameObject.SetActive(open);

            foreach (Image icon in _backpackSlotImages)
                icon.transform.parent.gameObject.SetActive(!open);
        }

        /// <summary>Occupied container slots as icons - exactly like RefreshBackpackSlots, only
        /// from the view's Container (UWInventoryModel.GetContainerItem, from the scroll offset on) instead
        /// of Backpack[i]. With the container closed it keeps
        /// its last state (slots are invisible then anyway, see
        /// RefreshContainerVisibility) instead of clearing - saves needless sprite changes
        /// on the next opening of the same container.</summary>
        private void RefreshContainerSlots()
        {
            if (_ui._inventory == null || _containerSlotImages == null || !_view.ShowsContainer)
                return;

            for (int i = 0; i < _containerSlotImages.Length; i++)
            {
                UWInventoryView.Slot slot = _view.Container[i];
                UWObject displayItem = slot.Item;

                RefreshContainerStackCount(i, slot);

                UWTexture source = slot.Picture;

                if (displayItem == _containerItemsShown[i] && source == _containerSourcesShown[i])
                    continue;

                _containerItemsShown[i] = displayItem;
                _containerSourcesShown[i] = source;

                Image image = _containerSlotImages[i];

                if (source == null)
                {
                    image.sprite = null;
                    image.enabled = false;
                    continue;
                }

                UWIconPalette.Apply(image);

                image.sprite = UWIconCache.Sprite(source, _ui.TextureFilterMode);
                image.enabled = true;
            }
        }

        /// <summary>For UWItemDrag: which container slot (if any) lies under the
        /// given screen position - returns -1 as long as no container is open (even
        /// if the hit zones themselves, congruent with the backpack, would hit
        /// geometrically).</summary>
        public int GetContainerSlotUnderMouse(Vector2 screenPos)
        {
            // Turned away: see IsInventoryClickable.
            if (!_ui.Panel.IsInventoryClickable())
                return -1;

            if (_containerSlotImages == null || _ui._inventory == null || _ui._inventory.Model.OpenContainer == null)
                return -1;

            // The container's slots lie on the backpack's (the same records of the table).
            int slot = UWClickRules.BackpackSlotOf(SpotAt(screenPos));

            return slot < _containerSlotImages.Length ? slot : -1;
        }

        /// <summary>
        /// THE SPOT UNDER THE POINTER from the original's table of the inventory page
        /// (UWClickRules.InventorySpotAt): the original's areas (the rings 4 by 4 pixels, the backpack
        /// circles 18 wide), not areas fitted to the paper doll's pictures.
        /// </summary>
        internal UWClickRules.InventorySpot SpotAt(Vector2 screenPos)
        {
            if (!_ui.ClassicScreen.TryGetOriginalPoint(screenPos, out int x, out int y)
                || !UWClickRules.InventoryPage.Contains(x, y))
                return UWClickRules.InventorySpot.None;

            return UWClickRules.InventorySpotAt(x, y);
        }

        /// <summary>For UWItemDrag: the container item at a given slot in the currently
        /// open container.</summary>
        public UWObject GetContainerItem(int slot)
        {
            return _ui._inventory?.Model.GetContainerItem(slot);
        }

        /// <summary>
        /// Original: the picture of the currently open container (OBJECTS.GR) - only reloaded on
        /// an actual change, as with the other icon refreshes. If an entry is missing, the icon
        /// stays invisible instead of crashing.
        ///
        /// Which picture stands above the open container - as in the reference
        /// (container.Use): the containers 128 to 139 show their open variant (bit 0 set),
        /// urn, quiver and bowl (140 to 142) have none and show themselves
        /// (UWObjectIds.OpenPicture; the picture itself from
        /// UWObjectAppearance.OpenContainerPicture, the one rule the modern bags and the modern
        /// original page take too; read through UWInventoryView.ContainerPicture).
        ///
        /// The picture is also the button for closing, so it must show for these three too: otherwise
        /// an opened bowl could not be closed. And instead of "+ 1" it says "| 1": an already open
        /// number would otherwise not stay itself but jump to the next container.
        /// </summary>
        private void RefreshContainerOpenIcon()
        {
            if (_containerOpenIconImage == null)
                return;

            UWObject container = _view.OpenContainer;

            if (container == _containerOpenIconShownFor)
                return;

            _containerOpenIconShownFor = container;

            UWTexture source = _view.ContainerPicture;

            if (source == null)
            {
                _containerOpenIconImage.enabled = false;
                return;
            }

            Sprite sprite = UWIconCache.Sprite(source, _ui.TextureFilterMode);

            _containerOpenIconImage.sprite = sprite;
            UWIconPalette.Apply(_containerOpenIconImage);
            ((RectTransform)_containerOpenIconImage.transform).sizeDelta = new Vector2(sprite.texture.width, sprite.texture.height);
            _containerOpenIconImage.enabled = true;
        }

        /// <summary>For UWItemDrag: does the given screen position lie on the
        /// container "opened" icon - only if it is actually visible right now (otherwise
        /// its rect, which persists independent of visibility, would wrongly
        /// hit).</summary>
        public bool IsContainerOpenIconUnderMouse(Vector2 screenPos)
        {
            // Turned away: see IsInventoryClickable.
            if (!_ui.Panel.IsInventoryClickable())
                return false;

            if (_containerOpenIconImage == null || !_containerOpenIconImage.enabled)
                return false;

            return UWInventoryView.ControlOf(SpotAt(screenPos)) == UWInventoryView.ControlEnum.ContainerIcon;
        }

        /// <summary>Original: the scroll arrows are only visible/active as long as there is anything
        /// left to page in the respective direction. The UpArrow INCREASES the
        /// offset (see UWInventoryModel.ScrollContainer/CanIncreaseContainerScrollOffset), so it shows
        /// when more content remains afterwards - not to be confused with a
        /// literal "CanScrollUp" reading. Only switched anew on an actual change. The condition is
        /// UWInventoryView.ShowsScrollUp/ShowsScrollDown.</summary>
        private void RefreshContainerScrollButtons()
        {
            if (_containerScrollUpImage == null || _containerScrollDownImage == null || _ui._inventory == null)
                return;

            bool canUp = _view.ShowsScrollUp;
            bool canDown = _view.ShowsScrollDown;

            if (_containerScrollUpImage.gameObject.activeSelf != canUp)
                _containerScrollUpImage.gameObject.SetActive(canUp);

            if (_containerScrollDownImage.gameObject.activeSelf != canDown)
                _containerScrollDownImage.gameObject.SetActive(canDown);
        }

        /// <summary>For UWItemDrag - only if the arrow is actually visible/active right now
        /// (see RefreshContainerScrollButtons), same pattern as
        /// IsContainerOpenIconUnderMouse.</summary>
        public bool IsContainerScrollUpUnderMouse(Vector2 screenPos)
        {
            // Turned away: see IsInventoryClickable.
            if (!_ui.Panel.IsInventoryClickable())
                return false;

            if (_containerScrollUpImage == null || !_containerScrollUpImage.gameObject.activeSelf)
                return false;

            // The up arrow is the left one of the two (see BuildContainerView, UWInventoryView.ControlOf).
            return UWInventoryView.ControlOf(SpotAt(screenPos)) == UWInventoryView.ControlEnum.ScrollUp;
        }

        public bool IsContainerScrollDownUnderMouse(Vector2 screenPos)
        {
            // Turned away: see IsInventoryClickable.
            if (!_ui.Panel.IsInventoryClickable())
                return false;

            if (_containerScrollDownImage == null || !_containerScrollDownImage.gameObject.activeSelf)
                return false;

            return UWInventoryView.ControlOf(SpotAt(screenPos)) == UWInventoryView.ControlEnum.ScrollDown;
        }

        /// <summary>Number labels at the backpack slots for stacks, and the total load.</summary>
        private RawImage[] _backpackCountLabels;

        private RawImage[] _containerCountLabels;

        private RawImage _weightLabel;

        /// <summary>
        /// Writes the item count into the corner of a backpack slot. Single items get
        /// no number - only what is there multiple times.
        /// </summary>
        private void RefreshStackCount(int slotIndex, UWInventoryView.Slot slot)
        {
            if (_backpackSlotImages == null || slotIndex < 0 || slotIndex >= _backpackSlotImages.Length)
                return;

            if (_backpackCountLabels == null)
                _backpackCountLabels = new RawImage[_backpackSlotImages.Length];

            SetStackLabel(ref _backpackCountLabels[slotIndex], _backpackSlotImages[slotIndex], slot);
        }

        /// <summary>The same for the hand and ring slots - a stack can lie there too,
        /// such as torches in the hand.</summary>
        private void RefreshEquipStackCount(int slotIndex, UWInventoryView.Slot slot)
        {
            if (_equipSlotIcons == null || slotIndex < 0 || slotIndex >= _equipSlotIcons.Length)
                return;

            if (_equipCountLabels == null)
                _equipCountLabels = new RawImage[_equipSlotIcons.Length];

            SetStackLabel(ref _equipCountLabels[slotIndex], _equipSlotIcons[slotIndex], slot);
        }

        private RawImage[] _equipCountLabels;

        /// <summary>The same for the slots of an opened container - that is where
        /// stacked things mostly lie.</summary>
        private void RefreshContainerStackCount(int slotIndex, UWInventoryView.Slot slot)
        {
            if (_containerSlotImages == null || slotIndex < 0 || slotIndex >= _containerSlotImages.Length)
                return;

            if (_containerCountLabels == null)
                _containerCountLabels = new RawImage[_containerSlotImages.Length];

            SetStackLabel(ref _containerCountLabels[slotIndex], _containerSlotImages[slotIndex], slot);
        }

        private void SetStackLabel(ref RawImage label, Image slotIcon, UWInventoryView.Slot slot)
        {
            int count = slot.Count;

            RawImage stackLabel = label;

            if (!slot.ShowsCount)
            {
                UWTextLabel.Hide(stackLabel);

                return;
            }

            if (stackLabel == null)
            {
                stackLabel = CreateNumberLabel(slotIcon.transform.parent);
                label = stackLabel;
            }

            // The small font (font4x5p) - in the original the number on a stack looks
            // superscript, not like normal text.
            SetNumberLabel(stackLabel, count.ToString(), UWFonts.FontType.Small);

            stackLabel.transform.SetAsLastSibling();
        }

        /// <summary>
        /// The remaining carrying capacity (maximum weight minus carried load), in whole stones.
        /// Counted as load are equipment, backpack and the contents of containers - see
        /// UWInventoryWeight.
        /// </summary>
        private void RefreshWeight()
        {
            if (_ui._inventory == null || _ui._uwData == null || _ui._gameFrame == null)
                return;

            // What is shown is the remaining carrying capacity, not the carried load.
            //
            // Computed from the inventory, so that the number follows every move. The
            // difference to the load the save game keeps lies in
            // UWInventoryModel.WeightOffsetTenthStones - see there for why.
            //
            // Never below 0, in whole stones - UWInventoryWeight.RemainingStones, the rule the modern
            // original page and the help window take too, read through
            // UWInventoryView.RemainingStones.
            int stones = _view.RemainingStones;

            if (_weightLabel == null)
            {
                _weightLabel = CreateNumberLabel(_ui._gameFrame);

                // Centred reference point: in the original the number stands centred in the circle, so a
                // two-digit one grows to both sides.
                // UWClassicLayout.Backpack.WeightCentre is therefore the CENTRE, not the top-left corner.
                RectTransform rect = (RectTransform)_weightLabel.transform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2(UWClassicLayout.Backpack.WeightCentreX, -UWClassicLayout.Backpack.WeightCentreY);

                // UNDER THE MAP: the label is made on the classic frame's first refresh, which in the
                // modern scheme is the first opening of the big map - made last, it would stand on the map.
                RawImage map = _ui.Map != null ? _ui.Map._mapBackgroundImage : null;

                if (map != null && map.transform.parent == _weightLabel.transform.parent)
                    _weightLabel.transform.SetSiblingIndex(map.transform.GetSiblingIndex());
            }

            // The original shows whole stones, no decimal place.
            SetNumberLabel(_weightLabel, stones.ToString(), UWFonts.FontType.Normal, UWUiKit.Colour(UWClassicLayout.Backpack.WeightColour),
                WeightRaise);
        }

        private RawImage CreateNumberLabel(Transform parent)
        {
            // Top left at the slot, as in the original; shown from the start.
            RawImage image = UWUiKit.CreateRawImage(parent, "Number", UWUiKit.TopLeft, UWUiKit.TopLeft, true);

            // One point to the right, otherwise the number sticks to the edge.
            image.rectTransform.anchoredPosition = new Vector2(1f, 0f);

            return image;
        }

        private void SetNumberLabel(RawImage label, string text, UWFonts.FontType font)
        {
            SetNumberLabel(label, text, font, UWUiKit.Colour(UWClassicLayout.Backpack.CountColour), QuantityRaise);
        }

        /// <summary>The weight's raise for the modern font, judged by eye against the other modern
        /// fields (the capital gap it depends on is measured by UWTextLabel.GetCapitalTopGap).</summary>
        private const float WeightRaise = 0.25f;

        private const float QuantityRaise = 0f;

        private const float NumberShiftRight = -1f;

        /// <summary>Carrying capacity and stack counts are set every frame; the label only asks
        /// UWTextTextures for a picture when the text changed. Without that every frame would create a
        /// new texture that is never released. The cache is the label's slot.</summary>
        private void SetNumberLabel(RawImage label, string text, UWFonts.FontType font, Color colour,
            float raise)
        {
            UWFont loadedFont = _ui._uwData != null ? _ui._uwData.GameData.Fonts.Get(font) : null;

            if (loadedFont == null || label == null)
                return;

            // Bold in the modern font - the numbers are small, this keeps them readable.
            // Moved by raise and NumberShiftRight (see WeightRaise).
            UWTextLabel.Get(label).SetLine(loadedFont, text, text.Length * (loadedFont.Height + 2), colour, true,
                _ui.TextureFilterMode, FontStyle.Bold, UWTextLabel.ModernExtraRaise + raise, NumberShiftRight);
        }

        /// <summary>Occupied backpack slots as icons - unlike UpdateSprite the
        /// RectTransform size is NOT set to the texture size, the slots keep their
        /// fixed tile size (BackpackSlotSize).</summary>
        private void RefreshBackpackSlots()
        {
            if (_ui._inventory == null || _backpackSlotImages == null)
                return;

            for (int i = 0; i < _backpackSlotImages.Length; i++)
            {
                // An item currently being dragged is already removed from UWInventoryModel.Backpack (see
                // UWInventoryModel.CursorItem/BeginDragFrom*), no hiding per reference comparison
                // needed here - the array is the complete truth during a drag.
                UWInventoryView.Slot slot = _view.Backpack[i];
                UWObject displayItem = slot.Item;

                RefreshStackCount(i, slot);

                UWTexture source = slot.Picture;

                if (displayItem == _backpackItemsShown[i] && source == _backpackSourcesShown[i])
                    continue;

                _backpackItemsShown[i] = displayItem;
                _backpackSourcesShown[i] = source;

                Image image = _backpackSlotImages[i];

                if (source == null)
                {
                    image.sprite = null;
                    image.enabled = false;
                    continue;
                }

                UWIconPalette.Apply(image);

                image.sprite = UWIconCache.Sprite(source, _ui.TextureFilterMode);
                image.enabled = true;
            }
        }

        /// <summary>For UWItemDrag: which backpack slot (if any) lies under the
        /// given screen position - returns -1 as long as a container is open (its
        /// panel lies congruently above, see GetContainerSlotUnderMouse), even if the
        /// backpack hit zones themselves (only hidden via SetActive, see
        /// RefreshContainerVisibility) would still hit geometrically.</summary>
        public int GetBackpackSlotUnderMouse(Vector2 screenPos)
        {
            // Turned away: see IsInventoryClickable.
            if (!_ui.Panel.IsInventoryClickable())
                return -1;

            if (_backpackSlotImages == null || (_ui._inventory != null && _ui._inventory.Model.OpenContainer != null))
                return -1;

            int slot = UWClickRules.BackpackSlotOf(SpotAt(screenPos));

            return slot < _backpackSlotImages.Length ? slot : -1;
        }

        /// <summary>
        /// For UWItemDrag: which equipment slot (if any) lies under the
        /// given screen position - by the original's fixed areas (UWClickRules), not
        /// via the individual armour pictures themselves: their RectTransform size is set by
        /// UpdateSprite to the currently displayed texture, and for an
        /// empty slot that is the tiny 1x1 placeholder texture ("no item") - the hit area
        /// would thus be practically unhittable until something is already equipped there.
        /// </summary>
        public UWArmorItemMap.BodySlot? GetArmorHitZoneUnderMouse(Vector2 screenPos)
        {
            // Turned away: see IsInventoryClickable.
            if (!_ui.Panel.IsInventoryClickable())
                return null;

            return UWClickRules.BodySlotOf(SpotAt(screenPos));
        }

        /// <summary>For UWItemDrag: the backpack item at a given backpack slot.</summary>
        public UWObject GetBackpackItem(int slot)
        {
            if (_ui._inventory == null || slot < 0 || slot >= _ui._inventory.Model.Backpack.Length)
                return null;

            return _ui._inventory.Model.Backpack[slot];
        }

        /// <summary>The eight backpack slots: invisible hit areas (the circles are in the panel picture) with an icon each.</summary>
        internal void BuildBackpackSlots()
        {
            _backpackSlotImages = new Image[BackpackSlotCount];

            for (int i = 0; i < BackpackSlotCount; i++)
            {
                int col = i % BackpackColumns;
                int row = i / BackpackColumns;
                float x = BackpackGridLeft + (col * (BackpackSlotSize + BackpackSlotSpacingX));
                float y = BackpackGridTop + (row * (BackpackSlotSize + BackpackSlotSpacingY));

                // Invisible (alpha 0) - the circle graphic is already in the original panel
                // background, this rectangle now serves only as hit area.
                Image slotBackground = UWUiKit.CreateFrameImage(_ui._gameFrame, $"BackpackSlot{i}", x, -y, BackpackSlotSize, BackpackSlotSize, new Color(1f, 1f, 1f, 0f));

                GameObject icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icon.transform.SetParent(slotBackground.transform, false);

                // The picture at the original's 16 x 16, a pixel round the hit area, one slot a pixel
                // further left (UWClassicLayout.Backpack.PictureSize, OddSlot).
                float inset = (UWClassicLayout.Backpack.PictureSize - BackpackSlotSize) * 0.5f;
                float odd = i == UWClassicLayout.Backpack.OddSlot ? -1f : 0f;
                RectTransform iconRect = (RectTransform)icon.transform;
                iconRect.anchorMin = Vector2.zero;
                iconRect.anchorMax = Vector2.one;
                iconRect.offsetMin = new Vector2(-inset + odd, -inset);
                iconRect.offsetMax = new Vector2(inset + odd, inset);

                Image iconImage = icon.GetComponent<Image>();
                iconImage.enabled = false;
                _backpackSlotImages[i] = iconImage;
            }
        }

        /// <summary>The container view over the backpack: the panel, its slots, the opened-container icon and the scroll arrows.</summary>
        internal void BuildContainerView()
        {
            // ContainerInventory: placed by the user in the former prefab editor directly over the
            // backpack panel, taken over 1:1 as read from the prefab (same procedure as for
            // equipIconSlots). Starts inactive - only becomes visible when
            // UWInventoryModel.OpenContainer != null (see RefreshContainerVisibility). The background
            // sprite (INV.GR image 6) is set in Init.
            Image containerPanel = UWUiKit.CreateFrameImage(_ui._gameFrame, "ContainerInventory", 0f, 0f, 0f, 0f, Color.white);
            _containerPanelRect = (RectTransform)containerPanel.transform;
            _containerPanelRect.anchorMin = Vector2.zero;
            _containerPanelRect.anchorMax = Vector2.one;
            _containerPanelRect.pivot = new Vector2(0.5f, 0.5f);
            _containerPanelRect.anchoredPosition = new Vector2(UWClassicLayout.Container.PanelAnchoredX, UWClassicLayout.Container.PanelAnchoredY);
            _containerPanelRect.sizeDelta = new Vector2(UWClassicLayout.Container.PanelSizeDeltaX, UWClassicLayout.Container.PanelSizeDeltaY);

            // Anchored to the frame's corners: in the widened classic frame it keeps its size and moves
            // with the panel (UWClassicWide).
            UWClassicWide.FrameSized(_containerPanelRect, UWClassicLayout.Container.FrameLeft, UWClassicLayout.Container.FrameTop);
            containerPanel.gameObject.SetActive(false);

            // Hit zones lie directly in the GameFrame (not in the ContainerInventory panel
            // itself) - congruent with the backpack grid (see above), an own parent position
            // would only be needless conversion.
            _containerSlotImages = new Image[ContainerSlotCount];

            for (int i = 0; i < ContainerSlotCount; i++)
            {
                int col = i % ContainerColumns;
                int row = i / ContainerColumns;
                float x = BackpackGridLeft + (col * (BackpackSlotSize + BackpackSlotSpacingX));
                float y = BackpackGridTop + (row * (BackpackSlotSize + BackpackSlotSpacingY));

                Image slotBackground = UWUiKit.CreateFrameImage(_ui._gameFrame, $"ContainerSlot{i}", x, -y, BackpackSlotSize, BackpackSlotSize, new Color(1f, 1f, 1f, 0f));
                slotBackground.gameObject.SetActive(false);

                GameObject icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icon.transform.SetParent(slotBackground.transform, false);

                RectTransform iconRect = (RectTransform)icon.transform;
                iconRect.anchorMin = Vector2.zero;
                iconRect.anchorMax = Vector2.one;
                iconRect.offsetMin = Vector2.zero;
                iconRect.offsetMax = Vector2.zero;

                Image iconImage = icon.GetComponent<Image>();
                iconImage.enabled = false;
                _containerSlotImages[i] = iconImage;
            }

            // Container "opened" icon: above and left-aligned to the panel, grows upwards
            // from a firmly anchored lower edge (pivot bottom-left) - so it stays anchored at
            // the same spot no matter how big the actual icon texture is
            // (varies per container, only known when displayed, see
            // RefreshContainerOpenIcon). Position is a first estimate (derived from the
            // panel position), not yet confirmed per screenshot.
            GameObject openIconObj = new GameObject("ContainerOpenIcon", typeof(RectTransform), typeof(Image));
            openIconObj.transform.SetParent(_ui._gameFrame, false);

            RectTransform openIconRect = (RectTransform)openIconObj.transform;
            openIconRect.anchorMin = new Vector2(0f, 1f);
            openIconRect.anchorMax = new Vector2(0f, 1f);
            openIconRect.pivot = new Vector2(0f, 0f);
            openIconRect.anchoredPosition = new Vector2(ContainerOpenIconLeft, -ContainerOpenIconTop);
            openIconRect.sizeDelta = Vector2.zero;

            _containerOpenIconImage = openIconObj.GetComponent<Image>();
            _containerOpenIconImage.raycastTarget = false;
            _containerOpenIconImage.enabled = false;

            // Scroll arrows (see field comment above) - placeholder squares (sprite only comes
            // at runtime via Init, see SetContainerScrollArrowSprite), visible/
            // invisible depending on RefreshContainerScrollButtons. Alpha 0.4 instead of 0 (unlike
            // pure hit zones such as the backpack slots), since without a
            // real graphic nothing at all would be visible to calibrate them. Pivot
            // bottom-right (not via UWUiKit.CreateFrameImage, which only knows top-left) - both hang
            // on the same right-aligned anchor line, grow upwards, down arrow at the edge,
            // up arrow directly left of it.
            _containerScrollDownImage = _ui.Classic.CreateScrollArrowPlaceholder("ContainerScrollDown", ContainerScrollDownRight);
            _containerScrollUpImage = _ui.Classic.CreateScrollArrowPlaceholder("ContainerScrollUp", ContainerScrollDownRight - ContainerScrollSize);
        }

        /// <summary>The ring and hand slots of the paper doll with their icons.</summary>
        internal void BuildEquipmentSlots()
        {
            // Ring/hand slots: positions and sizes taken over from the prefab editor
            // (UWPaperdollLayout.IconSlots) - rings much smaller
            // (4x4) than the four hand slots (16x16), since ring-shaped items are visually much smaller.
            // They show their own item icon (like a backpack slot), no body-fitted
            // sprite - hit zone and display are the same element. Order must match
            // s_armorHitZoneSlots (see there).
            UWPaperdollLayout.IconSlot[] equipIconSlots = UWPaperdollLayout.IconSlots;

            // Ring icons are themselves 16x16 despite the tiny 4x4 hit zone (see above) - at their
            // natural size from OBJECTS.GR, squashed onto the hit zone per stretch fill,
            // the ring icon would not sit right. Centred instead of
            // stretched, with a small Y offset - values taken over 1:1 from the prefab editor.
            const float RingIconSize = UWPaperdollLayout.RingIconSize;
            const float RingIconYOffset = UWPaperdollLayout.RingIconYOffset;

            _equipSlotIcons = new Image[s_armorHitZoneSlots.Length - ArmorSlotCount];

            for (int i = 0; i < _equipSlotIcons.Length; i++)
            {
                UWArmorItemMap.BodySlot slot = s_armorHitZoneSlots[ArmorSlotCount + i];
                Image slotBackground = UWUiKit.CreateFrameImage(_ui._gameFrame, $"EquipIcon_{slot}", equipIconSlots[i].X, -equipIconSlots[i].Y, equipIconSlots[i].Size, equipIconSlots[i].Size, new Color(1f, 1f, 1f, 0f));

                GameObject icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icon.transform.SetParent(slotBackground.transform, false);

                RectTransform iconRect = (RectTransform)icon.transform;
                bool isRing = slot == UWArmorItemMap.BodySlot.LeftRing || slot == UWArmorItemMap.BodySlot.RightRing;

                if (isRing)
                {
                    iconRect.anchorMin = new Vector2(0.5f, 0.5f);
                    iconRect.anchorMax = new Vector2(0.5f, 0.5f);
                    iconRect.sizeDelta = new Vector2(RingIconSize, RingIconSize);
                    iconRect.anchoredPosition = new Vector2(0f, RingIconYOffset);
                }
                else
                {
                    iconRect.anchorMin = Vector2.zero;
                    iconRect.anchorMax = Vector2.one;
                    iconRect.offsetMin = Vector2.zero;
                    iconRect.offsetMax = Vector2.zero;
                }

                Image iconImage = icon.GetComponent<Image>();
                iconImage.enabled = false;

                _equipSlotIcons[i] = iconImage;
            }
        }

        /// <summary>The fixed graphics of the container view, loaded once in Init: the background of an opened container (INV.GR image 6) and the scroll arrows.</summary>
        internal void LoadSprites()
        {
            _ui.Classic.SetStaticSprite(_containerPanelRect, UWTexture.TextureTypes.INV, 6);

            // Original: scroll arrows at the container panel - unlike
            // backpack/container icons a fixed, never changing graphic, therefore loaded here
            // once instead of via an Update() refresh like the item icons.
            UWTexture scrollDownSource = _ui._uwData.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.BUTTONS, 28);
            UWTexture scrollUpSource = _ui._uwData.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.BUTTONS, 27);

            SetContainerScrollArrowSprite(_containerScrollDownImage, scrollDownSource);
            SetContainerScrollArrowSprite(_containerScrollUpImage, scrollUpSource);

            // Position set here once more explicitly from the code constants (dates from the former
            // canvas prefab, whose baked values once made a position change seem ineffective).
            if (_containerScrollDownImage != null)
            {
                RectTransform downRect = (RectTransform)_containerScrollDownImage.transform;
                downRect.anchoredPosition = new Vector2(ContainerScrollDownRight, -ContainerScrollTop);
            }

            // Up arrow left of the down arrow, based on its ACTUAL width (not the
            // placeholder assumption from BuildCanvas) plus an additional spacing
            // (ContainerScrollUpExtraLeftOffset).
            if (scrollDownSource != null && _containerScrollUpImage != null)
            {
                RectTransform upRect = (RectTransform)_containerScrollUpImage.transform;
                float upRight = ContainerScrollDownRight - scrollDownSource.Width - ContainerScrollUpExtraLeftOffset;
                upRect.anchoredPosition = new Vector2(upRight, -ContainerScrollTop);
            }
        }

        /// <summary>The per-frame refresh of the container view, the backpack, the weight and the equipment icons.</summary>
        internal void Update()
        {
            _view.Refresh(_ui._inventory != null ? _ui._inventory.Model : null, _ui._uwData);

            RefreshContainerVisibility();
            RefreshBackpackSlots();
            RefreshWeight();

            RefreshEquipSlotIcons();
            RefreshContainerSlots();
            RefreshContainerOpenIcon();
            RefreshContainerScrollButtons();
        }
    }
}
