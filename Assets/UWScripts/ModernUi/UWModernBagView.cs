using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;
using Window = UnderworldRevisited.ModernUi.UWModernBagPages.Window;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE BAGS' CANVAS AND HOW THEY LIE ON THE SCREEN: bottom right the backpack, ALWAYS shown, with the load in the title and
    /// as a bar above it; the open bags' windows stacked from it, left of the docked character panel
    /// and around the minimap and the action bar (UWBagPlacement, engine-free); the
    /// pointer on a bag window or the slot of an open bag frames the window, rings the slot and joins
    /// them with a line; hovering shows the name and the weight (the tooltip). The windows themselves
    /// are UWModernBagPages', the thing on the pointer UWModernBagDrag's, the split box and the menu
    /// their own; UWModernBags lays them out in this order every frame.
    /// </summary>
    internal sealed class UWModernBagView
    {
        public UWModernBagView(UWModernBags bags)
        {
            _bags = bags;
        }

        private readonly UWModernBags _bags;

        private UWModernUi Modern => _bags.Scene.Modern;

        private UWInput Input => _bags.Scene.Input;

        private const int MinRows = 2;

        private const int MaxRows = 6;

        private const int ScreenMargin = 4;

        private const int WindowGap = 4;

        private const int LoadBarRows = 2;

        private Canvas _canvas;

        private RectTransform _root;

        private Image _loadBack;

        private Image _loadFill;

        private Image _tooltipBack;

        private Text _tooltip;

        private readonly UWVersionedTexture _slotArt = new UWVersionedTexture();

        private Texture2D _discTexture;

        /// <summary>The badge under the pointer, lighter, as a button.</summary>
        private Texture2D _discHoverTexture;

        private static readonly Color s_badgeHoverFill = new Color(0.45f, 0.26f, 0.09f, 1f);

        private const string CloseMark = "×";

        private Texture2D _ringTexture;

        private Image _hoverLine;

        /// <summary>The bags' scale this frame: the UI's times the element's own size (UWModernLayout).</summary>
        internal float Scale { get; private set; } = 1f;

        /// <summary>The bags' canvas, which their windows, the split box and the menu are made under.</summary>
        internal RectTransform Root => _root;

        /// <summary>A slot's circle, built for the colours and the backs.</summary>
        internal UWVersionedTexture SlotArt => _slotArt;

        /// <summary>The number badge's disc, and the lighter one under the pointer (also the split
        /// box's round buttons).</summary>
        internal Texture2D DiscTexture => _discTexture;

        internal Texture2D DiscHoverTexture => _discHoverTexture;

        /// <summary>The ring around an open bag's slot.</summary>
        internal Texture2D RingTexture => _ringTexture;

        internal void Release()
        {
            _slotArt.Release();

            if (_discTexture != null)
                UnityEngine.Object.Destroy(_discTexture);

            if (_discHoverTexture != null)
                UnityEngine.Object.Destroy(_discHoverTexture);

            if (_ringTexture != null)
                UnityEngine.Object.Destroy(_ringTexture);
        }

        /// <summary>Not shown: the canvas off, no edge for the conversation to keep left of.</summary>
        internal void Hide()
        {
            if (_canvas != null)
                _canvas.enabled = false;

            _bags.LeftEdge = float.MaxValue;
        }

        /// <summary>The tooltip hidden under the split box or the menu.</summary>
        internal void HideTooltip()
        {
            _tooltip.enabled = false;
            _tooltipBack.enabled = false;
        }

        /// <summary>The hover line, the pointer item and the tooltip on top of every window.</summary>
        internal void KeepOnTop()
        {
            _hoverLine.transform.SetAsLastSibling();
            _bags.Drag.KeepPointerItemOnTop();
            _tooltipBack.transform.SetAsLastSibling();
            _tooltip.transform.SetAsLastSibling();
        }

        // ------------------------------------------------- Drawing

        /// <summary>The backpack and the open bags' windows where they go this frame.</summary>
        internal void Layout()
        {
            if (_canvas == null)
                Build();

            _canvas.enabled = true;

            // Left of the docked character panel and its handle (UWModernPanel). Where the backpack
            // and the bag windows go is worked out engine-free in UWBagPlacement.
            UWModernPanel panel = Modern.Panel;

            // Its own size and place (UWModernLayout): the backpack, the bag windows stacking from it.
            Scale = Modern.PixelScale * Modern.Layout.Scale(UWModernLayout.ElementEnum.Bags);

            EnsureArt();

            UWInventoryModel inventory = _bags.Inventory;
            DataImport data = _bags.Data;
            UWModernBagPages pages = _bags.Pages;
            UWModernOpenBags open = _bags.OpenBags;
            List<Window> windows = pages.Windows;

            pages.SourceRects.Clear();

            // With the original's character page the page is the backpack: no window of our own, no
            // bag windows; window 0 stands in for the page's slots.
            if (_bags.Pages.IsPageShown)
            {
                pages.PageWindow();

                foreach (Window hidden in windows)
                    hidden.Root.gameObject.SetActive(false);

                _loadBack.enabled = false;
                _loadFill.enabled = false;
                // The conversation keeps left of the page as of the bags (UWModernConversation).
                Rect pageRect = Modern.InventoryPage != null ? Modern.InventoryPage.ScreenRect : Rect.zero;

                _bags.LeftEdge = pageRect.width > 0f ? Mathf.Min(Screen.width, pageRect.xMin) : Screen.width;
                return;
            }

            // The backpack, always.
            Window pack = pages.GetWindow(0);
            pack.Container = null;
            pack.FirstIndex = 0;

            float bottom = ScreenMargin * Modern.PixelScale;
            bool free = Modern.Layout.IsPlaced(UWModernLayout.ElementEnum.Bags);

            // The backpack with its load bar above it.
            float packWidth = UWModernBagPages.WindowWidth() * Scale;
            float packHeight = (UWModernBagPages.WindowRows(2) + LoadBarRows + 2) * Scale;

            // LEFT OF THE CHARACTER PANEL ONLY WHERE IT LIES AT THE BACKPACK'S HEIGHT: open, or its handle, reaching down to
            // the backpack's rows. An open panel high above it does not move the backpack aside; the bag windows above it
            // keep clear of the panel by themselves (UWBagPlacement, a new column where there is no room).
            float edge = Screen.width;

            if (panel != null)
            {
                float packTop = bottom + packHeight;
                Rect panelOpen = panel.OpenRect;
                Rect handle = panel.HandleRect;
                bool atHeight = (panelOpen.width > 0f && panelOpen.yMin < packTop && panelOpen.yMax > bottom)
                    || (handle.width > 0f && handle.yMin < packTop && handle.yMax > bottom);

                if (atHeight)
                    edge = Mathf.Min(Screen.width, panel.LeftEdge);
            }

            float right = edge - (ScreenMargin * Modern.PixelScale);
            Rect placed = Modern.Layout.Place(UWModernLayout.ElementEnum.Bags,
                new Rect(right - packWidth, bottom, packWidth, packHeight));

            // The open bags' rows (their scrolling kept within them) and heights, in their order.
            List<UWObject> shownBags = new List<UWObject>();
            List<int> bagRows = new List<int>();
            List<int> bagHeights = new List<int>();

            if (_bags.IsOpen)
            {
                foreach (UWObject bag in open.Bags)
                {
                    int count = bag.Contents.Count;
                    int needed = (count / UWModernBagPages.Columns) + 1;
                    int rows = Mathf.Clamp(needed, MinRows, MaxRows);

                    open.Scroll.TryGetValue(bag, out int scrolled);
                    scrolled = Mathf.Clamp(scrolled, 0, Mathf.Max(0, needed - rows));
                    open.Scroll[bag] = scrolled;

                    shownBags.Add(bag);
                    bagRows.Add(rows);
                    bagHeights.Add(UWModernBagPages.WindowRows(rows));
                }
            }

            // The backpack pushed out left of an open character panel lying on it, the bag windows
            // stacked from it around the panel, the minimap and the action bar (UWBagPlacement).
            UWModernActionBar bar = Modern.ActionBar;
            UWBagPlacement.Result place = UWBagPlacement.Place(new UWBagPlacement.Input
            {
                ScreenWidth = Screen.width,
                ScreenHeight = Screen.height,
                Scale = Scale,
                PixelScale = Modern.PixelScale,
                Pack = placed.ToUW(),
                PackPlaced = free,
                PackWindowHeight = UWModernBagPages.WindowRows(2),
                WindowWidth = UWModernBagPages.WindowWidth(),
                BagHeights = bagHeights.ToArray(),
                Panel = (panel != null ? panel.OpenRect : Rect.zero).ToUW(),
                Minimap = (Modern.Minimap != null ? Modern.Minimap.ScreenRect : Rect.zero).ToUW(),
                ActionBar = (bar != null ? bar.ScreenRect : Rect.zero).ToUW(),
                ScreenMargin = ScreenMargin,
                WindowGap = WindowGap,
                LoadBarRows = LoadBarRows
            });

            placed = place.Pack.ToUnity();
            right = placed.xMax;
            bottom = placed.y;
            Modern.Layout.Report(UWModernLayout.ElementEnum.Bags, placed);

            int carried = inventory.GetCarriedTenthStones();
            // The game's own most (IUWModernCharacter.MaxLoad; the first game's player data alone step 3).
            int max = Modern.Session != null ? Modern.Session.Character.MaxLoad : 0;
            string loadText = UWText.F("hud.bag.weight_of", UWInventoryWeight.Format(carried), UWInventoryWeight.Format(max));

            pages.LayoutWindow(pack, 2, right, bottom, -1, UWText.T("hud.bag.backpack"), loadText);

            _loadBack.enabled = true;
            _loadFill.enabled = true;

            // The load bar over the backpack's inner width.
            float barLeft = pack.ScreenRect.xMin + ((UWModernHudArt.LeatherLeft + 1) * Scale);
            float barWidth = pack.ScreenRect.width - ((UWModernHudArt.LeatherLeft + UWModernHudArt.LeatherRight + 2) * Scale);
            float barY = pack.ScreenRect.yMax + (2 * Scale);
            float load = max > 0 ? Mathf.Clamp01(carried / (float)max) : 0f;

            UWUiKit.SetRect(_loadBack.rectTransform, barLeft, barY, barWidth, LoadBarRows * Scale);
            UWUiKit.SetRect(_loadFill.rectTransform, barLeft, barY, barWidth * load, LoadBarRows * Scale);

            // The open bags where UWBagPlacement put them.
            int windowNumber = 1;

            for (int bagIndex = 0; bagIndex < shownBags.Count; bagIndex++)
            {
                UWObject bag = shownBags[bagIndex];
                Window window = pages.GetWindow(windowNumber++);

                open.Scroll.TryGetValue(bag, out int scrolled);
                window.Container = bag;
                window.FirstIndex = scrolled * UWModernBagPages.Columns;

                open.Numbers.TryGetValue(bag, out int number);

                UWBagPlacement.Spot spot = place.Bags[bagIndex];

                pages.LayoutWindow(window, bagRows[bagIndex], spot.Right, spot.Bottom, number, pages.Title(bag),
                    UWModernBagPages.BagWeight(bag, data));
                pages.AnimateOpening(window, bag);
            }

            for (int at = windowNumber; at < windows.Count; at++)
                windows[at].Root.gameObject.SetActive(false);

            float leftEdge = Screen.width;

            foreach (Window shown in windows)
            {
                if (shown.Root.gameObject.activeSelf && shown.ScreenRect.width > 0f)
                    leftEdge = Mathf.Min(leftEdge, shown.ScreenRect.xMin);
            }

            _bags.LeftEdge = leftEdge;
        }

        /// <summary>
        /// The pointer on a bag window or on the slot of an open bag: the window gets its frame, the
        /// slot its ring, and a line joins them (3 of the look).
        /// </summary>
        internal void UpdateHover()
        {
            UWObject hovered = null;
            UWModernBagPages pages = _bags.Pages;
            bool open = _bags.IsOpen;

            if (open && Modern.Pointer.IsFree && Input.Pointer.HasMouse)
            {
                Vector2 pointer = Input.Pointer.Position;

                if (pages.FindSlot(pointer, out Window slotWindow, out int slot))
                {
                    UWObject item = pages.GetItem(slotWindow, slot);

                    if (item != null && _bags.OpenBags.Bags.Contains(item))
                        hovered = item;
                }

                if (hovered == null && pages.FindWindow(pointer, out Window window) && window.Container != null)
                    hovered = window.Container;
            }

            Window hoveredWindow = null;
            Window closeWindow = null;

            if (open && Modern.Pointer.IsFree && Input.Pointer.HasMouse)
                pages.FindCloseBadge(Input.Pointer.Position, out closeWindow);

            if (closeWindow != null)
            {
                closeWindow.Badge.texture = _discHoverTexture;
                closeWindow.BadgeText.text = CloseMark;
            }

            foreach (Window window in pages.Windows)
            {
                bool mine = hovered != null && window.Container == hovered && window.Root.gameObject.activeSelf;

                foreach (Image line in window.Frame)
                    line.enabled = mine;

                if (mine)
                    hoveredWindow = window;

                for (int slot = 0; slot < window.Slots.Count; slot++)
                {
                    window.Slots[slot].Ring.enabled = hovered != null && slot < window.SlotCount
                        && pages.GetItem(window, slot) == hovered;
                }
            }

            if (hoveredWindow == null || !pages.SourceRects.TryGetValue(hovered, out Rect source))
            {
                _hoverLine.enabled = false;
                return;
            }

            // From the ring's edge to the nearest point of the window's frame.
            Rect target = hoveredWindow.ScreenRect;
            Vector2 centre = source.center;
            Vector2 nearest = new Vector2(Mathf.Clamp(centre.x, target.xMin, target.xMax),
                Mathf.Clamp(centre.y, target.yMin, target.yMax));
            Vector2 direction = nearest - centre;
            float radius = (source.width * 0.5f) + Scale;
            float length = direction.magnitude - radius;

            if (length <= 1f)
            {
                _hoverLine.enabled = false;
                return;
            }

            direction.Normalize();

            RectTransform rect = _hoverLine.rectTransform;
            rect.anchoredPosition = centre + (direction * radius);
            rect.sizeDelta = new Vector2(length, Mathf.Max(2f, Scale * 0.75f));
            rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            _hoverLine.enabled = true;
        }

        /// <summary>The name and the weight of the thing under the pointer.</summary>
        internal void UpdateTooltip(UWInventoryModel inventory, DataImport data)
        {
            UWObject item = null;
            Vector2 pointer = Vector2.zero;

            if (_bags.IsActive && Modern.Pointer.IsFree && inventory.CursorItem == null && Input.Pointer.HasMouse)
            {
                pointer = Input.Pointer.Position;

                if (_bags.Pages.PanelSlotAt(pointer, out UWArmorItemMap.BodySlot equip))
                    item = inventory.GetEquipped(equip);
                else if (_bags.Pages.FindSlot(pointer, out Window window, out int slot))
                    item = _bags.Pages.GetItem(window, slot);
            }

            if (item == null)
            {
                _tooltip.enabled = false;
                _tooltipBack.enabled = false;
                return;
            }

            int count = item.PieceCount;
            string effect = KnownEffect(item, data, out string talisman, out bool cursed);

            // The name as the language's grammar puts it on a label: the count, the
            // plural, "Cursed" (IUWGrammar.ItemLabel); a talisman takes its own name.
            string name = talisman != null ? _bags.Scene.Session.Texts.Grammar.LiteralLabel(talisman) : _bags.Scene.Session.Texts.ObjectLabel(item.ID, count, cursed);

            if (talisman != null && count > 1)
                name = count + " " + name;

            string weight = UWText.F("hud.bag.weight", UWInventoryWeight.Format(data.GameData.CommonObjectProperties.WeighTenthStones(item)));

            int fontSize = Modern.FontSize;
            int lines = string.IsNullOrEmpty(effect) ? 2 : 3;

            _tooltip.fontSize = fontSize;
            _tooltip.text = name + (string.IsNullOrEmpty(effect) ? string.Empty : "\n" + effect) + "\n" + weight;

            float width = Mathf.Max(fontSize * 6f, _tooltip.preferredWidth + fontSize);
            float height = fontSize * (lines + 1f);
            float x = Mathf.Clamp(pointer.x - width, 0f, Screen.width - width);
            float y = Mathf.Clamp(pointer.y + (4 * Scale), 0f, Screen.height - height);

            UWUiKit.SetRect(_tooltipBack.rectTransform, x, y, width, height);
            UWUiKit.SetRect(_tooltip.rectTransform, x + (fontSize * 0.5f), y, width - fontSize, height);

            _tooltip.enabled = true;
            _tooltipBack.enabled = true;
        }

        /// <summary>
        /// What is KNOWN of a thing (an identified thing shows its full name, its
        /// magic on a line of its own): only with the full Lore result already in the thing - from an
        /// earlier look or Name Enchantment (UWLoreCheck: bits 0-1 of its heading, level 3); the
        /// tooltip rolls nothing. A talisman takes its own name, a cursed thing the word before its
        /// name; the enchantment ("of Very Great Damage") and a wand's charges are the second line,
        /// as the look words them (UWItemDescriptions.DescribeItem). Empty when nothing more is known.
        /// The talisman's name (talisman, else null) and the curse (cursed) go to the name's label.
        /// </summary>
        private string KnownEffect(UWObject item, DataImport data, out string talisman, out bool cursed)
        {
            talisman = null;
            cursed = false;

            // BOTH GAMES: the second game's tooltip names an identified wand as its look does ("a wand of Mending with 4 full
            // charges"). The look reads both games through the same tables (UWEnchantment with the data's
            // strings, no talismans on the second game - UWTalismans asks its variant), and so does this.
            if (!UWLoreCheck.CanBeIdentified(item, data.GameData.CommonObjectProperties)
                || (item.Heading & 0x3) != UWLoreCheck.ResultNamed)
                return string.Empty;

            string talismanName = _bags.Scene.Session.Talismans.GetName(item.ID, data.GameData.Strings);

            if (!string.IsNullOrEmpty(talismanName))
            {
                talisman = talismanName;
                return string.Empty;
            }

            UWEnchantment.Result enchantment = UWEnchantment.Get(item, data.GameData.Strings);
            string effect = string.Empty;

            if (enchantment.IsCursed && !string.IsNullOrEmpty(_bags.Scene.Session.Texts.ObjectName(item.ID, item.PieceCount > 1)))
                cursed = true;
            else if (!string.IsNullOrEmpty(enchantment.Name))
                effect = UWText.F("hud.item.of", enchantment.Name);

            if (enchantment.Charges >= 0)
            {
                string charges = enchantment.Charges == 0 ? UWText.T("hud.item.no_charges")
                    : enchantment.Charges == 1 ? UWText.T("hud.item.one_charge")
                    : UWText.F("hud.item.charges", enchantment.Charges);

                effect = effect.Length > 0 ? effect + " " + charges : charges;
            }

            return effect;
        }

        private void EnsureArt()
        {
            UWArtStamp stamp = UWVersionedTexture.Backs();

            if (_slotArt.IsCurrent(stamp))
                return;

            _slotArt.Set(stamp, UWModernHudArt.BuildPartSlot(Modern.BackOf(UWModernLayout.ElementEnum.Bags), _bags.Data.GameData.Textures, Modern.Filter));

            if (_discTexture == null)
                _discTexture = BuildCircle(64, 29f, 3.5f, UWModernPalette.BadgeFill, UWModernPalette.Gold);

            if (_discHoverTexture == null)
                _discHoverTexture = BuildCircle(64, 29f, 3.5f, s_badgeHoverFill, UWModernPalette.Gold);

            if (_ringTexture == null)
                _ringTexture = BuildCircle(128, 60f, 6f, Color.clear, UWModernPalette.Gold);
        }

        /// <summary>A smooth disc with a rim, for the number badges and the hover ring (the fill
        /// clear for the ring).</summary>
        private static Texture2D BuildCircle(int size, float radius, float rimWidth, Color fill, Color rim)
        {
            Color32[] pixels = new Color32[size * size];
            float centre = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Mathf.Sqrt(((x - centre) * (x - centre)) + ((y - centre) * (y - centre)));
                    float outside = Mathf.Clamp01(distance - radius + 0.5f);
                    float inRim = Mathf.Clamp01(distance - (radius - rimWidth) + 0.5f);
                    Color colour = Color.Lerp(fill, rim, inRim);

                    colour.a *= 1f - outside;
                    pixels[(y * size) + x] = colour;
                }
            }

            return UWTextureFactory.FromColours(pixels, size, size, FilterMode.Bilinear, TextureWrapMode.Clamp, "UWModernBags circle");
        }

        // ------------------------------------------------- Building

        private void Build()
        {
            // Above the character panel, whose backpack it draws.
            _canvas = UWUiKit.CreateOverlayCanvas(_bags.transform, "Modern bags", UWUiSorting.ModernBags);

            _root = (RectTransform)_canvas.transform;

            _loadBack = UWUiKit.CreateImage(_root, "Load", new Color(0.24f, 0.20f, 0.16f, 0.9f));
            _loadFill = UWUiKit.CreateImage(_root, "Load fill", UWModernPalette.Accent);

            _hoverLine = UWUiKit.CreateImage(_root, "Hover line", UWModernPalette.Gold);
            _hoverLine.rectTransform.pivot = new Vector2(0f, 0.5f);
            _hoverLine.enabled = false;

            _bags.Drag.BuildPointerItem(_root);

            _tooltipBack = UWUiKit.CreateImage(_root, "Tooltip", new Color(0.05f, 0.05f, 0.06f, 0.88f));
            _tooltip = UWUiKit.CreateText(_root, "Tooltip text", TextAnchor.MiddleLeft, UWModernPalette.HudText);
        }
    }
}
