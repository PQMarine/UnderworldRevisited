using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport.Presentation;
using UWDataImport.UWData;
using Window = UnderworldRevisited.ModernUi.UWModernBagPages.Window;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE BAGS' CONTEXT MENU: the right button on a thing in a bag window or on the paperdoll opens a
    /// small leather menu at the pointer.
    ///
    ///   - First what the thing is for: a container OPEN or CLOSE (the rune bag opens the rune panel),
    ///     armour, rings and weapons in a bag EQUIP, on the paperdoll USE (what is not worn as such)
    ///     and TAKE OFF, anything else USE - at once, or the use mode for what goes onto something
    ///     else (IUWModernInventory.Use);
    ///   - then LOOK, PICK UP (onto the pointer, as a click), SPLIT for a stack (the split box) and
    ///     CANCEL.
    ///
    /// The left button chooses; the right button, Escape or a click beside it close it. While it is
    /// open the keys are its own and its clicks do nothing else (IsMenuOpen, as the split box).
    /// </summary>
    internal sealed class UWModernBagMenu
    {
        public UWModernBagMenu(UWModernBags bags)
        {
            _bags = bags;
        }

        private readonly UWModernBags _bags;

        private UWModernUi Modern => _bags.Scene.Modern;

        private UWInput Input => _bags.Scene.Input;

        internal enum MenuActionEnum
        {
            Use,
            Open,
            Close,
            OpenRunes,
            Equip,
            TakeOff,
            Look,
            PickUp,
            Split,
            Cancel,
            Talk,
            WorldUse,
            WorldLook,
            WorldPickUp,
            WorldSplit
        }

        /// <summary>The ids of the entries' texts in the text table (UWText).</summary>
        private static readonly Dictionary<MenuActionEnum, string> s_menuLabels = new Dictionary<MenuActionEnum, string>
        {
            { MenuActionEnum.Use, "hud.menu.use" },
            { MenuActionEnum.Open, "hud.menu.open" },
            { MenuActionEnum.Close, "hud.menu.close" },
            { MenuActionEnum.OpenRunes, "hud.menu.open_runes" },
            { MenuActionEnum.Equip, "hud.menu.equip" },
            { MenuActionEnum.TakeOff, "hud.menu.take_off" },
            { MenuActionEnum.Look, "hud.menu.look" },
            { MenuActionEnum.PickUp, "hud.menu.pick_up" },
            { MenuActionEnum.Split, "hud.menu.split" },
            { MenuActionEnum.Cancel, "hud.menu.cancel" },
            { MenuActionEnum.Talk, "hud.menu.talk" },
            { MenuActionEnum.WorldUse, "hud.menu.world_use" },
            { MenuActionEnum.WorldLook, "hud.menu.world_look" },
            { MenuActionEnum.WorldPickUp, "hud.menu.world_pick_up" },
            { MenuActionEnum.WorldSplit, "hud.menu.split" }
        };

        /// <summary>The menu in original pixels.</summary>
        private const int MenuWidth = 52;

        private const int MenuRow = 8;

        private const int MenuPad = 4;

        /// <summary>The thing the menu is for; null while none is open.</summary>
        private UWObject _menuItem;

        /// <summary>Where it lies: a window's slot, or (window null) a paperdoll slot.</summary>
        private Window _menuWindow;

        private int _menuSlot = -1;

        private UWArmorItemMap.BodySlot _menuEquip;

        private Vector2 _menuAt;

        private int _menuOpenedFrame = -1;

        /// <summary>The menu is for a thing in the world (OpenWorldMenu), not in a slot.</summary>
        private bool _menuWorld;

        private UWObject _menuThing;

        private UWObject _menuPickable;

        private int _menuClosedFrame = -1;

        private readonly List<MenuActionEnum> _menuActions = new List<MenuActionEnum>();

        private readonly List<Rect> _menuRects = new List<Rect>();

        private Rect _menuRect;

        private RectTransform _menuRoot;

        private RawImage _menuBack;

        private readonly UWVersionedTexture _menuBackArt = new UWVersionedTexture();

        private Image _menuHighlight;

        private readonly List<Text> _menuTexts = new List<Text>();

        /// <summary>A menu is open (its thing taken; it runs instead of the bags' own clicks).</summary>
        internal bool IsOpen => _menuItem != null;

        /// <summary>The menu has the keys and the mouse (UWInputLayers.HoldsLetters, UWModernPointer) -
        /// also in the frame it closed, so its click and its right button do nothing more
        /// (UWModernBags.IsMenuOpen).</summary>
        internal bool HasInput => _menuItem != null || _menuClosedFrame == Time.frameCount;

        /// <summary>Where the open menu lies on the screen, empty while none is open.</summary>
        internal Rect ScreenRect => _menuRect;

        /// <summary>The open menu's entries in order.</summary>
        internal IReadOnlyList<MenuActionEnum> Entries => _menuActions;

        /// <summary>The open menu is a thing's in the world (OpenWorld).</summary>
        internal bool IsWorldMenu => IsOpen && _menuWorld;

        internal void Open(UWObject item, Window window, int slot, UWArmorItemMap.BodySlot equip, Vector2 at)
        {
            UWInventoryModel inventory = _bags.Inventory;

            _menuActions.Clear();

            bool worn = UWModernBagDrag.TryGetEquipSlot(item, inventory, out UWArmorItemMap.BodySlot _);

            if (item.GetCategory() == UWObject.ObjectCategoryEnum.Containers)
            {
                if (item.ID == UWObjectMechanics.RuneBagId)
                    _menuActions.Add(MenuActionEnum.OpenRunes);
                else
                    _menuActions.Add(_bags.Pages.IsBagOpen(item, inventory) ? MenuActionEnum.Close : MenuActionEnum.Open);
            }
            else if (window == null)
            {
                if (!worn)
                    _menuActions.Add(MenuActionEnum.Use);
            }
            else
            {
                _menuActions.Add(worn ? MenuActionEnum.Equip : MenuActionEnum.Use);
            }

            if (window == null)
                _menuActions.Add(MenuActionEnum.TakeOff);

            _menuActions.Add(MenuActionEnum.Look);
            _menuActions.Add(MenuActionEnum.PickUp);

            if (item.PieceCount >= 2)
                _menuActions.Add(MenuActionEnum.Split);

            _menuActions.Add(MenuActionEnum.Cancel);

            // In a conversation nothing is used, as in the original (the rune panel is hidden there too).
            if (_bags.Trade.IsConversing)
            {
                _menuActions.Remove(MenuActionEnum.Use);
                _menuActions.Remove(MenuActionEnum.OpenRunes);
            }

            _menuItem = item;
            _menuWindow = window;
            _menuSlot = slot;
            _menuEquip = equip;
            _menuAt = at;
            _menuOpenedFrame = Time.frameCount;
            _bags.Clicks.EndPress();
            _menuStepper.Opened(Input);

            // The keys are the menu's from now on, not only from the next frame.
            Input.SetTextEntryActive(true);
        }

        internal void Close()
        {
            if (_menuItem == null)
                return;

            _menuItem = null;
            _menuWindow = null;
            _menuWorld = false;
            _menuThing = null;
            _menuPickable = null;
            _menuClosedFrame = Time.frameCount;
        }

        /// <summary>
        /// THE MENU OF A THING IN THE WORLD: a left click on it with the free
        /// pointer and the weapon put away (UWModernWorldInput) - a creature TALK, anything else USE (the direct use,
        /// as E held), PICK UP for what can be taken (onto the pointer), LOOK, CANCEL.
        /// </summary>
        internal void OpenWorld(UWObject target, UWObject pickableBehind, bool creature, bool pickable, Vector2 at)
        {
            if (target == null)
                return;

            _menuActions.Clear();
            _menuActions.Add(creature ? MenuActionEnum.Talk : MenuActionEnum.WorldUse);

            if (pickable)
                _menuActions.Add(MenuActionEnum.WorldPickUp);

            // A STACK IN THE WORLD can be split too: a stack too heavy to take whole could otherwise not be taken in
            // part on the modern scheme (the classic drag asks "Move how many?"): the bags' Split box, taking from the world.
            if (pickable && target.PieceCount >= 2)
                _menuActions.Add(MenuActionEnum.WorldSplit);

            _menuActions.Add(MenuActionEnum.WorldLook);
            _menuActions.Add(MenuActionEnum.Cancel);

            _menuItem = target;
            _menuWindow = null;
            _menuSlot = -1;
            _menuWorld = true;
            _menuThing = target;
            _menuPickable = pickableBehind;
            _menuAt = at;
            _menuOpenedFrame = Time.frameCount;
            _bags.Clicks.EndPress();
            _menuStepper.Opened(Input);

            Input.SetTextEntryActive(true);
        }

        /// <summary>The thing lying where the menu was opened now.</summary>
        private UWObject MenuSource()
        {
            UWInventoryModel inventory = _bags.Inventory;

            if (inventory == null)
                return null;

            // A thing in the world: as long as it is there (the game's answer).
            if (_menuWorld)
            {
                IUWModernSession game = Modern.Session;

                return game != null && game.World.IsInWorld(_menuThing) ? _menuThing : null;
            }

            if (_menuWindow == null)
                return inventory.GetEquipped(_menuEquip);

            UWModernBagPages pages = _bags.Pages;

            // The original page's slots: window 0 stands in for them, never shown (the menu there would close again at once).
            if (_bags.Pages.IsPageShown && _menuWindow == pages.GetWindow(0))
                return pages.GetItem(pages.PageWindow(), _menuSlot);

            return _menuWindow.Root.gameObject.activeSelf ? pages.GetItem(_menuWindow, _menuSlot) : null;
        }

        /// <summary>Keys and clicks while the menu is open; called by UWModernBags.Update instead of the bags' own.</summary>
        internal void Update(UWControls controls)
        {
            if (MenuSource() != _menuItem)
            {
                Close();
                return;
            }

            if (Input.HasKeyboard && _bags.Scene.InputLayers.Takes(UWInputLayer.BagMenu, UWBackKey.Escape))
            {
                Close();
                return;
            }

            if (!Input.Pointer.HasMouse || Time.frameCount == _menuOpenedFrame)
                return;

            // THE GAMEPAD: the d-pad moves through buttons and options. B closes
            // the menu, up and down put the pointer onto the next entry - A then chooses it with the
            // pad's click, the highlight follows as with the mouse.
            if (_bags.Scene.InputLayers.Takes(UWInputLayer.BagMenu, UWBackKey.PadBack))
            {
                Close();
                return;
            }

            _menuStepper.Update(Input, _menuRects);

            // A window over the menu has the click.
            if (!_bags.Scene.PointerLayers.Reaches(UWPointerLayer.ModernBags))
                return;

            if (controls.Player.Interact.WasPressedThisFrame())
            {
                Close();
                return;
            }

            if (!controls.Player.CursorDrag.WasPressedThisFrame())
                return;

            Vector2 pointer = Input.Pointer.Position;

            for (int at = 0; at < _menuRects.Count && at < _menuActions.Count; at++)
            {
                if (_menuRects[at].Contains(pointer))
                {
                    RunMenu(_menuActions[at]);
                    return;
                }
            }

            Close();
        }

        /// <summary>The gamepad steps through the entries (UWPadEntryStepper).</summary>
        private readonly UWPadEntryStepper _menuStepper = new UWPadEntryStepper();

        internal void RunMenu(MenuActionEnum action)
        {
            UWObject item = _menuItem;
            Window window = _menuWindow;
            int slot = _menuSlot;
            UWArmorItemMap.BodySlot equip = _menuEquip;
            Vector2 at = _menuAt;
            UWObject obj = _menuThing;
            UWObject pickable = _menuPickable;
            UWInventoryModel inventory = _bags.Inventory;
            IUWModernSession game = Modern.Session;

            Close();

            if (inventory == null || game == null)
                return;

            switch (action)
            {
                case MenuActionEnum.Talk:
                case MenuActionEnum.WorldUse:
                    if (obj != null)
                        game.World.UseThing(obj, pickable);

                    break;

                case MenuActionEnum.WorldLook:
                    if (obj != null)
                        game.World.LookAt(obj);

                    break;

                case MenuActionEnum.WorldPickUp:
                    if (obj != null && game.World.TakeToPointer(obj))
                    {
                        if (!_bags.IsOpen)
                            _bags.Open();

                        _bags.Clicks.EndPress();
                    }

                    break;

                case MenuActionEnum.Use:
                    game.Inventory.Use(item, UWModernUseFrom.Menu);
                    break;

                case MenuActionEnum.Open:
                case MenuActionEnum.Close:
                    _bags.OpenBags.Toggle(item);
                    break;

                case MenuActionEnum.OpenRunes:
                    Modern.OpenRunes();
                    break;

                case MenuActionEnum.Equip:
                    if (window != null && UWModernBagDrag.TryGetEquipSlot(item, inventory, out UWArmorItemMap.BodySlot equipSlot))
                        _bags.Drag.Equip(window, slot, equipSlot, inventory);

                    break;

                case MenuActionEnum.TakeOff:
                    if (inventory.TryUnequipAnywhere(equip))
                        inventory.ApplyCarriedLight();
                    else
                        game.Messages.SayGeneral(UWStringIds.NoPlaceToPutMessage);

                    break;

                case MenuActionEnum.Look:
                    _bags.Clicks.Look(item);
                    break;

                case MenuActionEnum.PickUp:
                    if (window != null)
                        _bags.Drag.Take(window, slot, inventory);
                    else
                        _bags.Drag.TakeEquipped(equip, inventory);

                    // It stays on the pointer until the next click puts it down.
                    _bags.Clicks.EndPress();
                    break;

                case MenuActionEnum.Split:
                    _bags.Split.TryBegin(item, window, slot, equip,
                        window != null && slot >= 0 && slot < window.Slots.Count ? _bags.Pages.SlotRect(window, slot) : new Rect(at, Vector2.zero),
                        true);
                    break;

                case MenuActionEnum.WorldSplit:
                    if (obj != null)
                    {
                        if (!_bags.IsOpen)
                            _bags.Open();

                        _bags.Split.TryBeginWorld(obj, new Rect(at, Vector2.zero));
                    }

                    break;
            }
        }

        // ------------------------------------------------- Drawing

        internal void Layout()
        {
            if (_menuRoot == null)
                BuildMenu();

            bool open = _menuItem != null;

            _menuRoot.gameObject.SetActive(open);

            if (!open)
            {
                _menuRect = Rect.zero;
                _menuRects.Clear();
                return;
            }

            float scale = _bags.View.Scale;
            int artHeight = (2 * MenuPad) + (_menuActions.Count * MenuRow);

            UWArtStamp stamp = UWVersionedTexture.Colours(artHeight);

            if (!_menuBackArt.IsCurrent(stamp))
                _menuBack.texture = _menuBackArt.Set(stamp, UWModernHudArt.BuildLeather(_bags.Data.GameData.Textures, MenuWidth, artHeight, Modern.Filter));

            // Over everything of the bags, the tooltip hidden.
            _menuRoot.SetAsLastSibling();
            _bags.View.HideTooltip();

            // Down and right of the pointer, inside the screen.
            float width = MenuWidth * scale;
            float height = artHeight * scale;
            float x = Mathf.Round(Mathf.Clamp(_menuAt.x + (2 * scale), 0f, Screen.width - width));
            float y = Mathf.Round(Mathf.Clamp(_menuAt.y - height - (2 * scale), 0f, Screen.height - height));

            _menuRect = new Rect(x, y, width, height);
            UWUiKit.SetRect(_menuBack.rectTransform, x, y, width, height);

            while (_menuTexts.Count < _menuActions.Count)
            {
                Text text = UWUiKit.CreateText(_menuRoot, "Entry", TextAnchor.MiddleLeft, UWModernPalette.HudText);
                _menuTexts.Add(text);
            }

            Vector2 pointer = Input.Pointer.HasMouse ? Input.Pointer.Position : new Vector2(-1f, -1f);
            float rowTop = y + height - (MenuPad * scale);

            _menuRects.Clear();
            _menuHighlight.enabled = false;

            for (int at = 0; at < _menuTexts.Count; at++)
            {
                Text text = _menuTexts[at];

                if (at >= _menuActions.Count)
                {
                    text.enabled = false;
                    continue;
                }

                Rect row = new Rect(x + (UWModernHudArt.LeatherLeft * scale), rowTop - ((at + 1) * MenuRow * scale),
                    (MenuWidth - UWModernHudArt.LeatherLeft - UWModernHudArt.LeatherRight) * scale, MenuRow * scale);
                bool hover = row.Contains(pointer);

                _menuRects.Add(row);
                text.enabled = true;
                text.text = UWText.T(s_menuLabels[_menuActions[at]]);
                text.color = _menuActions[at] == MenuActionEnum.Cancel ? UWModernPalette.Dim : hover ? UWModernPalette.Gold : UWModernPalette.Text;
                text.fontSize = Mathf.Max(9, Mathf.RoundToInt(4.2f * scale));
                UWUiKit.SetRect(text.rectTransform, row.x + (2 * scale), row.y + (0.5f * scale), row.width - (2 * scale), row.height);

                if (hover)
                {
                    _menuHighlight.enabled = true;
                    UWUiKit.SetRect(_menuHighlight.rectTransform, row.x, row.y, row.width, row.height);
                }
            }
        }

        private void BuildMenu()
        {
            _menuRoot = UWUiKit.CreateGroup(_bags.View.Root, "Context menu");

            _menuBack = UWUiKit.CreateRawImage(_menuRoot, "Leather", true);
            UWPixelArtUI.Apply(_menuBack);

            _menuHighlight = UWUiKit.CreateImage(_menuRoot, "Hover", UWModernPalette.WithAlpha(UWModernPalette.Gold, 0.18f));
        }

        internal void Release()
        {
            _menuBackArt.Release();
        }
    }
}
