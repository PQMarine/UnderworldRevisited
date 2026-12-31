using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE BAGS' WINDOWS AND PAGES: the
    /// backpack's window and one window per open bag, 4 x 2 slots and more for a fuller bag, with the
    /// number badge - the close button - in the title, the scroll arrows, the frame while the pointer
    /// is on the window or its container's slot, and the window growing out of its slot when it opens.
    /// Also the hit tests (which slot, which window, which badge lies under the pointer) and what lies
    /// in a slot.
    ///
    /// THE ORIGINAL'S PAGE (Classic Wide, Classic Modular; UWModernInventoryPage): its eight slots
    /// are the backpack's, or the open container's from its offset on - window 0 stands in for them,
    /// never shown (PageWindow); the bag windows stay shut while it shows (IsPageShown).
    /// </summary>
    internal sealed class UWModernBagPages
    {
        public UWModernBagPages(UWModernBags bags)
        {
            _bags = bags;
        }

        private readonly UWModernBags _bags;

        private UWModernUi Modern => _bags.Scene.Modern;

        internal const int Columns = 4;

        /// <summary>The layout in original pixels: the slot pitch is the original's 19.</summary>
        private const int SlotGap = 2;

        private const int SidePad = 6;

        private const int TitleRows = 12;

        private const int BottomPad = 6;

        internal sealed class Slot
        {
            public RawImage Circle;

            public RawImage Icon;

            public Text Count;

            public Rect ScreenRect;

            public UWTexture ShownTexture;

            /// <summary>The ring while the pointer is on this slot's open container or its window.</summary>
            public RawImage Ring;

            /// <summary>The number badge of an open container lying here.</summary>
            public RawImage Badge;

            public Text BadgeText;
        }

        internal sealed class Window
        {
            public RectTransform Root;

            public RawImage Back;

            /// <summary>The window's leather, built for its size and the colours (UWVersionedTexture).</summary>
            public readonly UWVersionedTexture BackArt = new UWVersionedTexture();

            public Text Title;

            public Text Weight;

            public RawImage Badge;

            public Text BadgeText;

            /// <summary>Where the badge - the close button - is on the screen.</summary>
            public Rect BadgeRect;

            /// <summary>The frame while the pointer is on the window or its container's slot.</summary>
            public Image[] Frame;

            /// <summary>Fades the window in while it grows out of its slot.</summary>
            public CanvasGroup Group;

            public readonly List<Slot> Slots = new List<Slot>();

            public Rect ScreenRect;

            /// <summary>Null for the backpack.</summary>
            public UWObject Container;

            /// <summary>The contents index of the first slot (scrolled rows times four).</summary>
            public int FirstIndex;

            /// <summary>The arrows in the right margin while rows lie hidden above or below
            /// (ShowScrollArrows).</summary>
            public RawImage ScrollUp;

            public RawImage ScrollDown;

            public int SlotCount;
        }

        private readonly List<Window> _windows = new List<Window>();

        /// <summary>Where each open bag's slot is on the screen this frame, if it is visible.</summary>
        private readonly Dictionary<UWObject, Rect> _sourceRects = new Dictionary<UWObject, Rect>();

        /// <summary>How long a window takes to grow out of its slot.</summary>
        private const float OpenSeconds = 0.25f;

        /// <summary>The scroll arrow, pointing up (drawn flipped for down).</summary>
        private Texture2D _arrowTexture;

        /// <summary>The windows made so far, the backpack's first; the unused ones inactive.</summary>
        internal List<Window> Windows => _windows;

        /// <summary>Where each open bag's slot is on the screen this frame (cleared by the layout,
        /// filled by the slots as they are laid out).</summary>
        internal Dictionary<UWObject, Rect> SourceRects => _sourceRects;

        internal void Release()
        {
            if (_arrowTexture != null)
                UnityEngine.Object.Destroy(_arrowTexture);

            foreach (Window window in _windows)
                window.BackArt.Release();
        }

        // ------------------------------------------------- The original's page

        internal bool IsPageShown
        {
            get
            {
                // In Classic Wide the frame's panel is the inventory even while it shows the stats or the
                // tablet: no bag window then either (else the chain would bring up our backpack).
                return (Modern.InventoryPage != null && Modern.InventoryPage.IsShown) || Modern.Layout.IsClassic;
            }
        }

        /// <summary>The paperdoll slot under the pointer, if the panel or the original's page shows
        /// one there.</summary>
        internal bool PanelSlotAt(Vector2 pointer, out UWArmorItemMap.BodySlot slot)
        {
            slot = UWArmorItemMap.BodySlot.Helmet;

            if (Modern.Panel != null && Reaches(UWPointerLayer.CharacterPanel, pointer) && Modern.Panel.TryGetEquipSlotAt(pointer, out slot))
                return true;

            UWModernInventoryPage page = Modern.InventoryPage;

            return IsPageShown && page != null && Reaches(UWPointerLayer.InventoryPage, pointer) && page.TryGetEquipSlotAt(pointer, out slot);
        }

        /// <summary>A slot's place on the screen - the original page's for window 0 standing in for it.</summary>
        internal Rect SlotRect(Window window, int slot)
        {
            if (IsPageShown && window == GetWindow(0))
                return Modern.InventoryPage != null ? Modern.InventoryPage.BackpackSlotRect(slot) : Rect.zero;

            return window != null && slot >= 0 && slot < window.Slots.Count ? window.Slots[slot].ScreenRect : Rect.zero;
        }

        /// <summary>Whether a container is open: in a bag window, or with the original's page in its
        /// slots (the model's one open container).</summary>
        internal bool IsBagOpen(UWObject container, UWInventoryModel inventory)
        {
            if (IsPageShown)
                return inventory != null && inventory != null && inventory.OpenContainer == container;

            return _bags.OpenBags.Bags.Contains(container);
        }

        /// <summary>Window 0 standing in for the original page's eight slots: the backpack, or the
        /// open container from its offset on.</summary>
        internal Window PageWindow()
        {
            Window window = GetWindow(0);
            UWInventoryModel inventory = _bags.Inventory;
            UWInventoryModel model = inventory;

            window.Container = model != null ? model.OpenContainer : null;
            window.FirstIndex = model != null && model.OpenContainer != null ? model.ContainerScrollOffset : 0;

            return window;
        }

        /// <summary>
        /// The original page's container controls, as the classic frame's (UWItemDrag): the open
        /// container's icon closes it, one level up - or, with a thing on the pointer, takes the thing
        /// one level up (into the container it was opened from, else the first free backpack slot);
        /// the arrows scroll a row (the left one raises the offset), the thing staying on the pointer.
        /// True when the press was theirs. The meaning of the spots, the step and the "one level up"
        /// are UWInventoryView's, shared with the classic frame.
        /// </summary>
        internal bool PageControls(Vector2 pointer, UWInventoryModel inventory)
        {
            UWModernInventoryPage page = Modern.InventoryPage;
            UWInventoryModel model = inventory;

            if (!IsPageShown || page == null || model == null || model.OpenContainer == null
                || !Reaches(UWPointerLayer.InventoryPage, pointer))
                return false;

            UWInventoryView.ControlEnum control = UWInventoryView.ControlOf(page.SpotAt(pointer));

            if ((control == UWInventoryView.ControlEnum.ScrollUp && page.IsScrollUpShown)
                || (control == UWInventoryView.ControlEnum.ScrollDown && page.IsScrollDownShown))
            {
                model.ScrollContainer(UWInventoryView.ScrollDeltaOf(control));
                return true;
            }

            if (control != UWInventoryView.ControlEnum.ContainerIcon || !page.IsContainerIconShown)
                return false;

            if (inventory.CursorItem == null)
            {
                model.CloseContainer();
                return true;
            }

            // NO PLACE says so, as the classic frame does (message 259).
            UWInventoryModel.PutOutcomeEnum outcome = model.PutOneLevelUp();

            if (outcome == UWInventoryModel.PutOutcomeEnum.NoPlace)
            {
                if (Modern.Session != null)
                    Modern.Session.Messages.SayGeneral(UWInventoryView.NoPlaceMessage);
            }
            else if (outcome != UWInventoryModel.PutOutcomeEnum.Placed)
                _bags.Drag.ReportRejection(inventory);

            return true;
        }

        // ------------------------------------------------- What lies where

        internal UWObject GetItem(Window window, int slot)
        {
            UWInventoryModel inventory = _bags.Inventory;

            if (window.Container == null)
                return slot >= 0 && slot < inventory.Backpack.Length ? inventory.Backpack[slot] : null;

            // An invisible thing (an enchanted bag's spell) takes no place (UWInventoryModel.ContentIndexOfShown).
            List<UWObject> contents = window.Container.Contents;
            int index = UWInventoryModel.ContentIndexOfShown(contents, window.FirstIndex + slot);

            return contents != null && index >= 0 && index < contents.Count ? contents[index] : null;
        }

        internal void Scroll(Vector2 pointer, int rows)
        {
            Dictionary<UWObject, int> scroll = _bags.OpenBags.Scroll;

            foreach (Window window in _windows)
            {
                if (window.Container == null || !window.Root.gameObject.activeSelf
                    || !window.ScreenRect.Contains(pointer))
                    continue;

                scroll.TryGetValue(window.Container, out int scrolled);
                scroll[window.Container] = Mathf.Max(0, scrolled + rows);
                return;
            }
        }

        // ------------------------------------------------- Hit tests

        /// <summary>The middle of the backpack's first slot on the screen (pixels, bottom-left origin) -
        /// where the freed pointer appears (UWModernPointer). False while the bags are not laid out.</summary>
        internal bool TryGetFirstBackpackSlot(out Vector2 centre)
        {
            foreach (Window window in _windows)
            {
                if (window.Container != null || !window.Root.gameObject.activeSelf || window.SlotCount <= 0)
                    continue;

                Rect rect = window.Slots[0].ScreenRect;

                if (rect.width <= 0f)
                    break;

                centre = rect.center;
                return true;
            }

            centre = Vector2.zero;
            return false;
        }

        internal bool FindSlot(Vector2 pointer, out Window window, out int slot)
        {
            // The original's page: its eight slots are the backpack's, or the open container's from
            // its offset on (window 0 standing in for them, never shown).
            if (IsPageShown)
            {
                slot = Modern.InventoryPage != null && Reaches(UWPointerLayer.InventoryPage, pointer) ? Modern.InventoryPage.BackpackSlotAt(pointer) : -1;
                window = slot >= 0 ? PageWindow() : null;

                return slot >= 0;
            }

            bool isReached = Reaches(UWPointerLayer.ModernBags, pointer);

            foreach (Window candidate in _windows)
            {
                if (!isReached || !candidate.Root.gameObject.activeSelf)
                    continue;

                for (int index = 0; index < candidate.SlotCount; index++)
                {
                    if (candidate.Slots[index].ScreenRect.Contains(pointer))
                    {
                        window = candidate;
                        slot = index;
                        return true;
                    }
                }
            }

            window = null;
            slot = -1;
            return false;
        }

        /// <summary>The close button of a bag window under the pointer - only with nothing on the
        /// pointer; with a thing there a click on the window puts it in.</summary>
        internal bool FindCloseBadge(Vector2 pointer, out Window window)
        {
            UWInventoryModel inventory = _bags.Inventory;

            if (inventory != null && inventory.CursorItem == null && Reaches(UWPointerLayer.ModernBags, pointer))
            {
                foreach (Window candidate in _windows)
                {
                    if (candidate.Container != null && candidate.Root.gameObject.activeSelf && candidate.BadgeRect.Contains(pointer))
                    {
                        window = candidate;
                        return true;
                    }
                }
            }

            window = null;
            return false;
        }

        /// <summary>The bag window that has the click at a screen point: none under a window over the bags.</summary>
        internal bool FindWindow(Vector2 pointer, out Window window)
        {
            window = Reaches(UWPointerLayer.ModernBags, pointer) ? WindowAt(pointer) : null;

            return window != null;
        }

        /// <summary>Whether a bag window lies at a screen point, whatever lies over it.</summary>
        internal bool IsOverWindow(Vector2 pointer)
        {
            return WindowAt(pointer) != null;
        }

        private bool Reaches(UWPointerLayer layer, Vector2 pointer)
        {
            return _bags.Scene.PointerLayers.Reaches(layer, pointer.x, pointer.y);
        }

        private Window WindowAt(Vector2 pointer)
        {
            foreach (Window candidate in _windows)
            {
                if (candidate.Root.gameObject.activeSelf && candidate.ScreenRect.Contains(pointer))
                    return candidate;
            }

            return null;
        }

        // ------------------------------------------------- Laying a window out

        internal static int WindowRows(int rows)
        {
            return TitleRows + (rows * UWModernHudArt.SlotSize) + ((rows - 1) * SlotGap) + BottomPad;
        }

        internal static int WindowWidth()
        {
            return (2 * SidePad) + (Columns * UWModernHudArt.SlotSize) + ((Columns - 1) * SlotGap);
        }

        /// <summary>Lays a window out with its bottom right corner at the given screen point and
        /// fills its slots.</summary>
        internal void LayoutWindow(Window window, int rows, float right, float bottom, int number, string title,
            string weight)
        {
            int width = WindowWidth();
            int height = WindowRows(rows);
            float scale = _bags.View.Scale;

            window.Root.gameObject.SetActive(true);

            float left = right - (width * scale);

            UWUiKit.SetRect(window.Root, left, bottom, width * scale, height * scale);
            window.Root.localScale = Vector3.one;
            window.Group.alpha = 1f;
            window.ScreenRect = new Rect(left, bottom, width * scale, height * scale);

            UWArtStamp backStamp = UWVersionedTexture.Backs(width, height);

            if (!window.BackArt.IsCurrent(backStamp))
            {
                window.Back.texture = window.BackArt.Set(backStamp,
                    UWModernHudArt.BuildPartLeather(Modern.BackOf(UWModernLayout.ElementEnum.Bags), _bags.Data.GameData.Textures, width, height, Modern.Filter));
            }

            int titleSize = Mathf.Max(10, Mathf.RoundToInt(4.5f * scale));

            // The number badge left of the title, which moves over for it.
            bool badge = number > 0;
            float titleLeft = (badge ? SidePad + TitleBadgeShift : SidePad) * scale;

            ShowBadge(window.Badge, window.BadgeText, badge ? number : -1,
                (SidePad + 3f) * scale, (height - 6f) * scale, TitleBadgeSize * scale);

            // One original pixel more around it to hit.
            float hit = (TitleBadgeSize + 2f) * scale;

            window.BadgeRect = badge
                ? new Rect(left + ((SidePad + 3f) * scale) - (hit * 0.5f), bottom + ((height - 6f) * scale) - (hit * 0.5f), hit, hit)
                : Rect.zero;

            window.Title.fontSize = titleSize;
            window.Title.text = title;
            UWUiKit.SetRect(window.Title.rectTransform, titleLeft, (height - TitleRows) * scale,
                (width * scale) - titleLeft - (SidePad * scale), (TitleRows - 2) * scale);

            window.Weight.fontSize = Mathf.Max(9, Mathf.RoundToInt(3.6f * scale));
            window.Weight.text = weight;
            UWUiKit.SetRect(window.Weight.rectTransform, SidePad * scale, (height - TitleRows) * scale, (width - (2 * SidePad)) * scale, (TitleRows - 2) * scale);

            int slots = rows * Columns;

            while (window.Slots.Count < slots)
                window.Slots.Add(CreateSlot(window.Root));

            window.SlotCount = slots;

            for (int slotIndex = 0; slotIndex < window.Slots.Count; slotIndex++)
            {
                Slot slot = window.Slots[slotIndex];
                bool used = slotIndex < slots;

                slot.Circle.gameObject.SetActive(used);

                if (!used)
                    continue;

                int column = slotIndex % Columns;
                int row = slotIndex / Columns;
                float x = (SidePad + (column * (UWModernHudArt.SlotSize + SlotGap))) * scale;
                float y = (height - TitleRows - ((row + 1) * UWModernHudArt.SlotSize) - (row * SlotGap)) * scale;

                UWUiKit.SetRect(slot.Circle.rectTransform, x, y, UWModernHudArt.SlotSize * scale, UWModernHudArt.SlotSize * scale);
                slot.Circle.texture = _bags.View.SlotArt.Texture;
                slot.ScreenRect = new Rect(left + x, bottom + y, UWModernHudArt.SlotSize * scale, UWModernHudArt.SlotSize * scale);

                ShowItem(slot, GetItem(window, slotIndex));
            }

            ShowScrollArrows(window, rows, width, height);

            float line = Mathf.Max(2f, _bags.View.Scale * 0.75f);

            SetFrame(window.Frame, -line, -line, (width * scale) + (2f * line), (height * scale) + (2f * line), line);
        }

        /// <summary>The scroll arrow in original pixels: five wide, three high.</summary>
        private const int ArrowWidth = 5;

        private const int ArrowHeight = 3;

        /// <summary>
        /// THE SCROLL ARROWS: shown when a bag can be scrolled, in the right margin
        /// beside the top row while rows lie hidden above, beside the bottom row while more follows
        /// below - the same reckoning as the layout's (a spare empty row at the end, Layout).
        /// </summary>
        private void ShowScrollArrows(Window window, int rows, int width, int height)
        {
            int scrolled = window.FirstIndex / Columns;
            int needed = window.Container != null
                ? (UWInventoryModel.ShownCount(window.Container.Contents) / Columns) + 1
                : 0;
            bool up = window.Container != null && scrolled > 0;
            bool down = window.Container != null && scrolled < needed - rows;

            if (_arrowTexture == null)
                _arrowTexture = BuildArrow();

            float scale = _bags.View.Scale;
            float x = (width - SidePad + ((SidePad - ArrowWidth) * 0.5f)) * scale;
            float topY = (height - TitleRows - ArrowHeight) * scale;
            float bottomY = BottomPad * scale;

            window.ScrollUp.texture = _arrowTexture;
            window.ScrollUp.enabled = up;
            UWUiKit.SetRect(window.ScrollUp.rectTransform, x, topY, ArrowWidth * scale, ArrowHeight * scale);

            window.ScrollDown.texture = _arrowTexture;
            window.ScrollDown.enabled = down;
            UWUiKit.SetRect(window.ScrollDown.rectTransform, x, bottomY, ArrowWidth * scale, ArrowHeight * scale);
        }

        /// <summary>A gold triangle pointing up, five by three pixels, drawn sharp.</summary>
        private static Texture2D BuildArrow()
        {
            Color32[] pixels = new Color32[ArrowWidth * ArrowHeight];
            Color32 gold = UWModernPalette.Gold;

            // Row 0 is the bottom: five wide, then three, then the tip.
            for (int y = 0; y < ArrowHeight; y++)
            {
                for (int x = 0; x < ArrowWidth; x++)
                    pixels[(y * ArrowWidth) + x] = Mathf.Abs(x - (ArrowWidth / 2)) <= (ArrowHeight - 1 - y) ? gold : new Color32(0, 0, 0, 0);
            }

            return UWTextureFactory.FromColours(pixels, ArrowWidth, ArrowHeight, FilterMode.Point, TextureWrapMode.Clamp, "UWModernBags scroll arrow");
        }

        /// <summary>Badge sizes and places, in original pixels.</summary>
        private const float TitleBadgeSize = 6f;

        private const float TitleBadgeShift = 8f;

        private const float SlotBadgeSize = 6.5f;

        /// <summary>A number badge centred on a point, or hidden for a number below 1.</summary>
        private void ShowBadge(RawImage badge, Text text, int number, float centreX, float centreY, float size)
        {
            bool show = number > 0;

            badge.enabled = show;
            text.enabled = show;

            if (!show)
                return;

            badge.texture = _bags.View.DiscTexture;
            UWUiKit.SetRect(badge.rectTransform, centreX - (size * 0.5f), centreY - (size * 0.5f), size, size);

            text.text = number.ToString();
            text.fontSize = Mathf.Max(9, Mathf.RoundToInt(size * 0.66f));
            UWUiKit.SetRect(text.rectTransform, centreX - (size * 0.5f), centreY - (size * 0.5f), size, size);
        }

        /// <summary>The four lines of a frame around a rectangle.</summary>
        private static void SetFrame(Image[] frame, float x, float y, float width, float height, float line)
        {
            UWUiKit.SetRect(frame[0].rectTransform, x, y, width, line);
            UWUiKit.SetRect(frame[1].rectTransform, x, y + height - line, width, line);
            UWUiKit.SetRect(frame[2].rectTransform, x, y, line, height);
            UWUiKit.SetRect(frame[3].rectTransform, x + width - line, y, line, height);
        }

        /// <summary>
        /// The window grows out of its container's slot when it opens: from the slot's rectangle to
        /// its own over OpenSeconds, easing out, fading in from a third. Without a visible slot it is
        /// simply there.
        /// </summary>
        internal void AnimateOpening(Window window, UWObject bag)
        {
            Dictionary<UWObject, float> openedAt = _bags.OpenBags.OpenedAt;

            if (!openedAt.TryGetValue(bag, out float opened) || !_sourceRects.TryGetValue(bag, out Rect from))
                return;

            float time = (Time.unscaledTime - opened) / OpenSeconds;

            if (time >= 1f)
            {
                openedAt.Remove(bag);
                return;
            }

            float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(time), 3f);
            Rect to = window.ScreenRect;

            float x = Mathf.Lerp(from.xMin, to.xMin, ease);
            float y = Mathf.Lerp(from.yMin, to.yMin, ease);
            float width = Mathf.Lerp(from.width, to.width, ease);
            float height = Mathf.Lerp(from.height, to.height, ease);

            window.Root.anchoredPosition = new Vector2(x, y);
            window.Root.localScale = new Vector3(width / to.width, height / to.height, 1f);
            window.Group.alpha = Mathf.Min(1f, 0.35f + time);
        }

        private void ShowItem(Slot slot, UWObject item)
        {
            UWTexture source = null;
            bool isOpen = _bags.IsOpen;
            UWModernOpenBags open = _bags.OpenBags;

            if (item != null)
            {
                source = item.Icon ?? item.Texture;

                // An open bag shows its open picture, as the original's open container does (one rule
                // with the classic frame and the modern original page,
                // UWObjectAppearance.OpenContainerPicture; urn, quiver and bowl get their own picture).
                if (isOpen && open.Bags.Contains(item))
                    source = UWObjectAppearance.OpenContainerPicture(_bags.Data.GameData.Textures, item) ?? source;
            }

            float scale = _bags.View.Scale;
            int number = -1;

            if (isOpen && item != null && open.Numbers.TryGetValue(item, out int openNumber))
            {
                number = openNumber;
                _sourceRects[item] = slot.ScreenRect;
            }

            ShowBadge(slot.Badge, slot.BadgeText, number, 2.5f * scale,
                (UWModernHudArt.SlotSize - 2.5f) * scale, SlotBadgeSize * scale);

            float ring = (UWModernHudArt.SlotSize + 2) * scale;

            slot.Ring.texture = _bags.View.RingTexture;
            UWUiKit.SetRect(slot.Ring.rectTransform, -scale, -scale, ring, ring);

            if (source == null)
            {
                slot.Icon.enabled = false;
                slot.Count.enabled = false;
                slot.ShownTexture = null;
                return;
            }

            Texture2D icon = UWIconCache.Texture(source, Modern.Filter);

            slot.Icon.texture = icon;
            slot.Icon.enabled = true;
            slot.ShownTexture = source;

            UWUiKit.SetRect(slot.Icon.rectTransform, (UWModernHudArt.SlotSize - (icon.width * UWModernHudArt.PixelAspectX)) * 0.5f * scale,
                ((UWModernHudArt.SlotSize - icon.height) / 2) * scale, icon.width * UWModernHudArt.PixelAspectX * scale, icon.height * scale);

            int count = item.PieceCount;

            slot.Count.enabled = count > 1;

            if (count > 1)
            {
                slot.Count.text = count.ToString();
                slot.Count.fontSize = Mathf.Max(9, Mathf.RoundToInt(4f * scale));
                UWUiKit.SetRect(slot.Count.rectTransform, 0f, -scale, (UWModernHudArt.SlotSize + 1) * scale, UWModernHudArt.SlotSize * scale * 0.6f);
            }
        }

        internal string Title(UWObject item)
        {
            return UWText.Capitalised(_bags.Scene.Session.Texts.ObjectName(item.ID));
        }

        /// <summary>What a bag holds against what it takes; a bag without a limit (quiver, rune
        /// bag) shows only its contents.</summary>
        internal static string BagWeight(UWObject bag, DataImport data)
        {
            int held = data.GameData.CommonObjectProperties.WeighTenthStones(bag.Contents);

            if (data.GameData.ObjectClassProperties != null
                && data.GameData.ObjectClassProperties.TryGetContainer(bag.ID, out UWObjectClassProperties.Container entry)
                && entry.CapacityTenthStones > 0)
                return UWText.F("hud.bag.weight_of", UWInventoryWeight.Format(held), UWInventoryWeight.Format(entry.CapacityTenthStones));

            return UWText.F("hud.bag.weight", UWInventoryWeight.Format(held));
        }

        // ------------------------------------------------- Building

        internal Window GetWindow(int index)
        {
            while (_windows.Count <= index)
            {
                Window window = new Window();
                window.Root = UWUiKit.CreateGroup(_bags.View.Root, "Bag " + _windows.Count);

                window.Back = UWUiKit.CreateRawImage(window.Root, "Leather", true);
                UWPixelArtUI.Apply(window.Back);
                UWUiKit.Stretch(window.Back.rectTransform);

                window.Title = UWUiKit.CreateText(window.Root, "Title", TextAnchor.MiddleLeft, UWModernPalette.HudText);
                window.Title.color = UWModernPalette.Text;
                window.Weight = UWUiKit.CreateText(window.Root, "Weight", TextAnchor.MiddleRight, UWModernPalette.HudText);
                window.Weight.color = new Color(0.90f, 0.84f, 0.69f);

                window.ScrollUp = UWUiKit.CreateRawImage(window.Root, "Scroll up");
                window.ScrollDown = UWUiKit.CreateRawImage(window.Root, "Scroll down");
                window.ScrollDown.uvRect = new Rect(0f, 1f, 1f, -1f);

                window.Badge = UWUiKit.CreateRawImage(window.Root, "Badge");
                window.BadgeText = UWUiKit.CreateText(window.Root, "Badge number", TextAnchor.MiddleCenter, UWModernPalette.HudText);
                // The number in the disc's middle by its ink, whatever the font (UWCentredGlyph).
                window.BadgeText.gameObject.AddComponent<UWCentredGlyph>();
                window.BadgeText.color = UWModernPalette.LightText;

                window.Frame = new Image[4];

                for (int line = 0; line < window.Frame.Length; line++)
                {
                    window.Frame[line] = UWUiKit.CreateImage(window.Root, "Frame", UWModernPalette.Gold);
                    window.Frame[line].enabled = false;
                }

                window.Group = window.Root.gameObject.AddComponent<CanvasGroup>();
                window.Group.interactable = false;
                window.Group.blocksRaycasts = false;

                _windows.Add(window);

                // The hover line, the pointer item and the tooltip stay on top of every window.
                _bags.View.KeepOnTop();
            }

            return _windows[index];
        }

        private Slot CreateSlot(RectTransform parent)
        {
            Slot slot = new Slot();
            slot.Circle = UWUiKit.CreateRawImage(parent, "Slot", true);
            UWPixelArtUI.Apply(slot.Circle);

            slot.Icon = UWUiKit.CreateRawImage(slot.Circle.rectTransform, "Icon");
            UWIconPalette.ApplySmooth(slot.Icon);

            slot.Count = UWUiKit.CreateText(slot.Circle.rectTransform, "Count", TextAnchor.LowerRight, UWModernPalette.HudText);
            slot.Count.color = Color.white;

            slot.Ring = UWUiKit.CreateRawImage(slot.Circle.rectTransform, "Ring");
            slot.Badge = UWUiKit.CreateRawImage(slot.Circle.rectTransform, "Badge");
            slot.BadgeText = UWUiKit.CreateText(slot.Circle.rectTransform, "Badge number", TextAnchor.MiddleCenter, UWModernPalette.HudText);
            slot.BadgeText.gameObject.AddComponent<UWCentredGlyph>();
            slot.BadgeText.color = UWModernPalette.LightText;

            return slot;
        }
    }
}
