using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN SCHEME'S BAGS (WoW-like bags, no all-in-one bag):
    ///
    ///   - bottom right the 8 backpack slots of the original, ALWAYS shown, 4 x 2 on the leather,
    ///     the load in the title and as a bar above them;
    ///   - B (or Escape) opens and closes them - only the windows: the pointer is the right
    ///     button's alone (UWModernPointer; with the pinned character panel a key that freed the pointer
    ///     as well would be the same key as C); C is the
    ///     character panel's (UWModernPanel);
    ///   - a container in a slot opens its own window above the backpack on the right button,
    ///     several at once, stacked upwards in the order they opened and then in columns to the left
    ///     (a bag inside another one is appended as well - the player chooses the order);
    ///     its slot shows the open picture, as the original's open container does;
    ///   - WHICH WINDOW BELONGS TO WHICH CONTAINER: a number
    ///     badge in the window's title and on the container's slot (the lowest free number when it
    ///     opens); the pointer over a window or an open container's slot frames the window, rings
    ///     the slot and joins them with a line; a window grows out of its slot when it opens;
    ///   - the window's badge is its CLOSE BUTTON: under the pointer its
    ///     number turns into an x, a click closes the window and the bags inside it - the left
    ///     button or the right one (a container opens on the right
    ///     button, so it closes on it as well; the right button on its slot toggles too);
    ///   - the LEFT button takes a thing and puts it down - held and dragged, or click and click;
    ///     onto a slot, a container (it goes inside), a bag window, or into the world (low on the
    ///     screen dropped in front, higher thrown - the original's rule, UWPlayerThrow);
    ///   - the RIGHT button opens a thing's CONTEXT MENU: use, open, equip or take off, look, pick up, split,
    ///     cancel (UWModernBagMenu); a container opens or closes at once instead, Shift
    ///     with it gives its menu; food and drink put down on the paperdoll's head
    ///     are eaten, as on the classic page;
    ///   - hovering shows the name and the weight;
    ///   - THE USE MODE: the right button on
    ///     a thing that is applied to something else (oil flask, key, lockpick, pole ... -
    ///     UWItemTargetRules.Classify) asks "Use ... on what?" and hangs its picture on the pointer;
    ///     the next left click applies it - onto a carried thing in a slot, or onto the world under
    ///     the pointer (UWPlayerUseOn). The right button, Escape, locking the pointer or
    ///     closing the bags let it go. The anvil in the world comes the same way (UWPlayerUseOn.Begin).
    ///
    /// CLICKING THE BACKPACK with the pointer free and the bags shut opens them, as B does - on a
    /// container its window as well. THE OPEN CONTAINERS, their order and
    /// numbers are kept with the save game (UWR.json through UWHelpNotes, as inventory paths) and
    /// are open again after loading.
    ///
    /// WITH THE CHARACTER PANEL (UWModernPanel) the bags work while it is open as well,
    /// but the bag windows, their numbers and the open pictures show only while the bags are open
    /// (else B and Escape would seem not to close them); the paperdoll's slots
    /// on its Character tab take part in the dragging, the right button and the tooltip like any
    /// slot. Nothing goes into the world through the panel. THE BACKPACK ALWAYS STAYS WITH THE BAGS
    /// (the bag windows stacking beside the panel would make the panel hard to place in the layout editor).
    ///
    /// The work is the inventory model's (UWInventoryModel: the pointer item, stacking, combining,
    /// capacity); this class only lays it out and maps the clicks. SHIFT AND THE LEFT BUTTON on a
    /// stack split it (UWModernBagSplit). IN A CONVERSATION the bags stay for the trade, its
    /// areas are slots of theirs (UWModernBagTrade, UWModernConversation).
    ///
    /// This component keeps the bags' state (open or shut), the routing of the keys and clicks in a
    /// fixed order (Update) and the layout in a fixed order (LateUpdate), and the members the rest of
    /// the game asks. The pieces are classes of their own: which bags are open
    /// (UWModernOpenBags), the windows and the original page's stand-in (UWModernBagPages), the canvas
    /// and the placement (UWModernBagView), the thing on the pointer and the use mode
    /// (UWModernBagDrag), the clicks (UWModernBagClicks), the context menu (UWModernBagMenu), the
    /// split box (UWModernBagSplit) and the trade (UWModernBagTrade). Escape and the pad's B close
    /// the open bags through UWModernUi's closable chain, of which this component is a link.
    /// </summary>
    public class UWModernBags : UWSceneBehaviour, IUWModernClosable
    {
        /// <summary>Whether the bag windows are open.</summary>
        public bool IsOpen => _open;

        private UWControlScheme _scheme;

        private bool _open;

        // ------------------------------------------------- The pieces (made in Awake)

        /// <summary>Which bags are open, their numbers, scrolling and persistence.</summary>
        internal UWModernOpenBags OpenBags { get; private set; }

        /// <summary>The windows, the original page's stand-in and the hit tests.</summary>
        internal UWModernBagPages Pages { get; private set; }

        /// <summary>The canvas, where the windows go, the hover and the tooltip.</summary>
        internal UWModernBagView View { get; private set; }

        /// <summary>The thing on the pointer, where it came from and the use mode.</summary>
        internal UWModernBagDrag Drag { get; private set; }

        /// <summary>The presses: take and put, click and click, the right button.</summary>
        internal UWModernBagClicks Clicks { get; private set; }

        /// <summary>The context menu.</summary>
        internal UWModernBagMenu Menu { get; private set; }

        /// <summary>The split box.</summary>
        internal UWModernBagSplit Split { get; private set; }

        /// <summary>The trade slots of a conversation.</summary>
        internal UWModernBagTrade Trade { get; private set; }

        /// <summary>The scene's UI, interaction and control scheme, found in Start - for the pieces.</summary>
        internal UWInventoryModel Inventory => CurrentInventory();

        internal DataImport Data => CurrentData();

        protected override void Entered()
        {
            JoinInput(UWInputLayer.BagMenu, () => IsMenuOpen);
            JoinInput(UWInputLayer.BagSplit, () => IsSplitting);
            JoinPointer(UWPointerLayer.ModernBags, Covers);
        }

        private void Awake()
        {
            OpenBags = new UWModernOpenBags(this);
            Pages = new UWModernBagPages(this);
            View = new UWModernBagView(this);
            Drag = new UWModernBagDrag(this);
            Clicks = new UWModernBagClicks(this);
            Menu = new UWModernBagMenu(this);
            Split = new UWModernBagSplit(this);
            Trade = new UWModernBagTrade(this);
        }

        private void OnDestroy()
        {
            DestroyTextures();
        }

        private void Start()
        {
            _scheme = GetComponentInParent<UWControlScheme>();
        }

        private void DestroyTextures()
        {
            View.Release();
            Pages.Release();
            Split.Release();
            Menu.Release();
        }

        /// <summary>The running game's inventory model, through the session.</summary>
        private UWInventoryModel CurrentInventory()
        {
            return Modern.Inventory;
        }

        private DataImport CurrentData()
        {
            return Modern.Data;
        }

        /// <summary>Shown where the modern HUD is shown (not in a conversation, a screen menu or a
        /// cutscene).</summary>
        private bool IsShown()
        {
            return Modern.IsActive && Modern.IsShowingOrTalking && CurrentInventory() != null;
        }

        /// <summary>The left edge of the bag windows shown, in screen pixels (the screen's width
        /// when none) - the modern conversation keeps left of them.</summary>
        public float LeftEdge { get; internal set; } = float.MaxValue;

        // ------------------------------------------------- Opening and closing

        /// <summary>Opens the bag windows (the modern conversation, for the trade; B, a click on the
        /// shut backpack, a bag opened from the panel, the anvil's use mode).</summary>
        public void Open()
        {
            // With the original's character page the bag windows stay shut.
            if (Pages.IsPageShown)
                return;

            _open = true;
        }

        /// <summary>B: the bag windows open or shut; the pointer stays as it is.</summary>
        private void Toggle()
        {
            if (_open)
                Close();
            else
                Open();
        }

        /// <summary>How long the gamepad's Y is held to open every bag - a little longer than the
        /// use's hold (UWModernWorldInput, 0.4 s).</summary>
        private const float PadOpenAllSeconds = 0.5f;

        /// <summary>The pad's panel button's tap and hold (UWHoldTap): the hold due PadOpenAllSeconds
        /// after the press by the unscaled clock ends the press; the button up before that taps.</summary>
        private readonly UWHoldTap _padPanel = new UWHoldTap(PadOpenAllSeconds, UWHoldTap.PadButton);

        /// <summary>
        /// THE GAMEPAD'S PANEL BUTTON, d-pad down (UWGamepad): TAPPED, on the release, the character panel - the bags alone
        /// while the panel is pinned, where it has nothing to do; HELD,
        /// every carried bag opens (UWModernOpenBags.OpenAll).
        /// </summary>
        private void UpdatePadPanelKey(InputAction key)
        {
            // Not while the pad's pointer takes the button (the PadPointer context,
            // UWInput.PadPointerTakes).
            if (key.WasPressedThisFrame())
            {
                if (UWGamepad.IsFromGamepad(key) && !Input.PadPointerTakes(key))
                    _padPanel.Press(Time.unscaledTime);
                else
                    _padPanel.Cancel();

                return;
            }

            switch (_padPanel.Update(key.IsPressed(), key.WasReleasedThisFrame(), Time.unscaledTime))
            {
                case UWHoldTap.ResultEnum.Hold:
                    OpenBags.OpenAll();
                    break;
                case UWHoldTap.ResultEnum.Tap:
                    if (Settings.ModernPanelPinned)
                        Toggle();
                    else
                        TogglePanel();

                    break;
            }
        }

        /// <summary>C: the character panel slides out or in (on its Character tab); the pointer stays
        /// as it is, and a pinned panel has nothing to do.</summary>
        private void TogglePanel()
        {
            UWModernPanel panel = Modern.Panel;

            // The original's character page is always out (UWModernInventoryPage).
            if (panel == null || Settings.ModernPanelPinned || Pages.IsPageShown)
                return;

            if (panel.IsOpen && panel.Tab == UWModernPanel.TabEnum.Character)
                panel.Close();
            else
                panel.Open(UWModernPanel.TabEnum.Character);
        }

        /// <summary>Shuts the bag windows. What hangs on the pointer goes back where it came from, else
        /// wherever there is room (DropCursorItemAnywhere); if there is none it stays, and so do the
        /// bags (false).</summary>
        public bool Close()
        {
            if (!_open)
                return true;

            if (!Drag.ReturnCursorItem())
            {
                if (Modern.Session != null)
                    Modern.Session.Messages.SayGeneral(UWStringIds.NoPlaceToPutMessage);

                return false;
            }

            GiveUpPointer();

            return true;
        }

        private void GiveUpPointer()
        {
            _open = false;
            Clicks.EndPress();
        }

        /// <summary>
        /// The open bags are a link of UWModernUi's closable chain: Escape and the pad's B close them (Close) while
        /// there is something to see close - a bag window, or a thing on the pointer that goes back. THE BAGS STAY
        /// "OPEN" WITH NO WINDOW (GitHub issue 27): every bag closed one by one by its badge or a right
        /// click leaves _open set, and Escape would spend a press closing nothing visible before the menu came. _open
        /// itself stays, as a drag from the world opens the bags without a window too.
        /// </summary>
        bool IUWModernClosable.IsClosable
        {
            get
            {
                if (!IsOpen)
                    return false;

                UWInventoryModel inventory = CurrentInventory();

                return OpenBags.Bags.Count > 0 || (inventory != null && inventory != null && inventory.CursorItem != null);
            }
        }

        void IUWModernClosable.Close()
        {
            Close();
        }

        /// <summary>For the character panel closing while the bags are shut: what hangs on the
        /// pointer goes back where it came from, else wherever there is room; false if it stays.</summary>
        public bool ReturnCursorItem()
        {
            return Drag.ReturnCursorItem();
        }

        /// <summary>
        /// THE SHUT BACKPACK WITH THE CHARACTER PANEL OPEN: the
        /// panel makes the bags take clicks (IsActive), so a click on the backpack would go on as if the bags were open - and
        /// with them shut nothing would show. A click on the backpack's own window opens them as with the panel shut, unless a
        /// thing hangs on the pointer (it goes into the slot) or a spell waits (the panels hold). Off a container the click
        /// then goes on as with the bags open (ClickShutBackpack).
        /// </summary>
        private bool ShutBackpackTakesClick()
        {
            UWInventoryModel inventory = CurrentInventory();

            return !Modern.Pointer.PanelsHeld && (inventory == null || inventory.CursorItem == null)
                && Clicks.IsOverBackpack(Input.Pointer.Position);
        }

        /// <summary>The bags take clicks while their pointer is out, the character panel is open or
        /// the original's character page shows (UWModernInventoryPage).</summary>
        internal bool IsActive => _open || (Modern.Panel != null && Modern.Panel.IsOpen) || Pages.IsPageShown;

        // ------------------------------------------------- Input

        private void Update()
        {
            if (!IsShown())
            {
                // Leaving the modern scheme puts the pointer item back and gives the pointer up; a
                // thing with no room stays on it, the classic drag takes it over (UWItemDrag).
                if (_open && !Modern.IsActive && !Close())
                    GiveUpPointer();

                Split.End();
                Menu.Close();
                return;
            }

            // The question box has the mouse (UWModernQuestion).
            if (Modern.IsQuestionBlocking)
                return;

            // The split box has the keys and the clicks while it is open (UWModernBagSplit).
            if (Split.IsOpen)
            {
                if (Modern.IsMenuOpen || !Modern.Pointer.IsFree || _scheme.Controls == null || Modern.IsMapOpen)
                    Split.End();
                else
                    Split.Update(_scheme.Controls);

                return;
            }

            // The context menu likewise (UWModernBagMenu).
            if (Menu.IsOpen)
            {
                if (Modern.IsMenuOpen || !Modern.Pointer.IsFree || _scheme.Controls == null || Modern.IsMapOpen)
                    Menu.Close();
                else
                    Menu.Update(_scheme.Controls);

                return;
            }

            if (Modern.IsMenuOpen || Input.IsTextEntryActive || Modern.IsMapOpen)
                return;

            UWControls controls = _scheme.Controls;

            if (controls == null)
                return;

            OpenBags.Resolve();

            // IN A CONVERSATION THE PANEL STAYS (the d-pad's down, which steps the
            // answers there, would close it) - the conversation opened it on its Character tab for the trade
            // (UWModernConversation.Begin); neither the pad nor C toggles it meanwhile.
            bool talking = Modern.IsConversationOpen;

            // The gamepad's panel button has its own tap and hold (UpdatePadPanelKey); C acts on the press.
            if (!talking)
                UpdatePadPanelKey(controls.Player.ToggleInventory);
            else
                _padPanel.Cancel();

            if (controls.Player.ToggleInventory.WasPressedThisFrame())
            {
                if (!UWGamepad.IsFromGamepad(controls.Player.ToggleInventory) && !talking)
                    TogglePanel();
            }
            else if (controls.Player.ModernBags.WasPressedThisFrame())
                Toggle();
            else if (!_open && Modern.Pointer.IsFree && Input.Pointer.HasMouse && Scene.PointerLayers.Reaches(UWPointerLayer.ModernBags)
                && (controls.Player.CursorDrag.WasPressedThisFrame()
                    || Input.PressedUnheld(controls, UWAct.Interact))
                && (!IsActive || ShutBackpackTakesClick()))
            {
                // The click that opens the bags on a container does nothing else - handled below as
                // well it would close the container it had just opened. Any other click on the backpack goes
                // on below with the bags now open.
                if (Clicks.ClickShutBackpack(Input.Pointer.Position))
                    return;
            }

            if (!IsActive)
            {
                if (Drag.IsUsing)
                    CancelUse();

                return;
            }

            OpenBags.Prune();

            // The right button locked the pointer for a look around: the windows stay, the mouse is
            // the view's until it switches back.
            if (!Modern.Pointer.IsFree)
            {
                Clicks.EndPress();
                return;
            }

            if (!Input.Pointer.HasMouse)
                return;

            Vector2 pointer = Input.Pointer.Position;
            UWInventoryModel inventory = CurrentInventory();

            float wheel = Input.Pointer.Scroll.y;

            // What lies under a window over the bags hears none of its clicks; a press that began here still ends
            // (UWModernBagDrag.Place).
            bool isCovered = !Scene.PointerLayers.Reaches(UWPointerLayer.ModernBags);

            if (Mathf.Abs(wheel) > 0.01f && !isCovered)
                Pages.Scroll(pointer, wheel > 0f ? -1 : 1);

            if (controls.Player.CursorDrag.WasPressedThisFrame())
            {
                if (!isCovered)
                    Clicks.LeftPressed(pointer, inventory);
            }
            else if (controls.Player.CursorDrag.WasReleasedThisFrame() && !Trade.IsPressing)
                Clicks.LeftReleased(pointer, inventory);

            Trade.UpdatePress(controls, pointer, inventory);

            if (isCovered)
                return;

            // Not the press that switched the pointer (UWInput.PressedUnheld).
            if (Input.PressedUnheld(controls, UWAct.Interact) && Drag.IsUsing)
                CancelUse();
            else if (Input.PressedUnheld(controls, UWAct.Interact) && inventory.CursorItem == null)
                Clicks.RightPressed(pointer, inventory);
        }

        // ------------------------------------------------- Drawing

        /// <summary>THE ORDER THE BAGS ARE LAID OUT IN every frame, as one LateUpdate did it until
        /// The windows (or the original page's stand-in), the hover, the thing on the
        /// pointer, the tooltip, the split box, the menu - the last two over everything and the
        /// tooltip hidden under them.</summary>
        private void LateUpdate()
        {
            // Hidden with the interface (H, UWInterfaceHide) too: the backpack window of the modern layout, and
            // Classic Modular's stand-in for the original page, which goes with the HUD.
            if (!IsShown() || Modern.InterfaceHide.IsHidden)
            {
                View.Hide();
                return;
            }

            View.Layout();

            UWInventoryModel inventory = CurrentInventory();

            View.UpdateHover();
            Drag.LayoutPointerItem(inventory);
            View.UpdateTooltip(inventory, CurrentData());
            Split.Layout();
            Menu.Layout();
        }

        // ------------------------------------------------- What the rest of the game asks

        /// <summary>Whether the bags' use mode waits for its target (UWModernBagDrag).</summary>
        public bool IsUsing => Drag.IsUsing;

        /// <summary>Whether the bags draw the pointer's thing this frame (LateUpdate, UWModernBagDrag.LayoutPointerItem): shown,
        /// not hidden with the interface, taking clicks, a mouse there and a thing on the pointer or in the use mode. Asked
        /// when a game sets its pointer earlier in the same frame, so that it does not put the thing on it as well.</summary>
        public bool DrawsPointerThing(UWInventoryModel inventory)
        {
            return IsShown() && !Modern.InterfaceHide.IsHidden && IsActive && Input.Pointer.HasMouse
                && ((inventory != null && inventory.CursorItem != null) || Drag.IsUsing);
        }

        /// <summary>The use mode or its click this frame (UWPlayerUseOn.TookClickThisFrame): the world's pointer input
        /// leaves both alone.</summary>
        public bool IsUsingOrTookClick => Drag.IsUsing || UWPlayerUseOn.Of(Scene.Session).TookClickThisFrame;

        /// <summary>The use mode begins in these windows (UWPlayerUseOn.Begin; UWModernBagDrag.PresentUse): the anvil from
        /// the world, a carried thing applied to something else.</summary>
        public void PresentUse(bool fromWorld)
        {
            Drag.PresentUse(fromWorld);
        }

        /// <summary>The use mode ended (UWPlayerUseOn; UWModernBagDrag.EndUsePresentation).</summary>
        public void EndUsePresentation()
        {
            Drag.EndUsePresentation();
        }

        /// <summary>The use mode ends (UWModernBagDrag.CancelUse).</summary>
        public void CancelUse()
        {
            Drag.CancelUse();
        }

        /// <summary>Q over the interface (UWModernBagClicks.TryLookAt).</summary>
        public bool TryLookAt(Vector2 pointer)
        {
            return Clicks.TryLookAt(pointer);
        }

        /// <summary>E tapped over the interface (UWModernBagClicks.TryUseAt).</summary>
        public bool TryUseAt(Vector2 pointer)
        {
            return Clicks.TryUseAt(pointer);
        }

        /// <summary>Looks at a carried thing as the menu's Look does - for the action bar's slots.</summary>
        public void LookAt(UWObject item)
        {
            if (item != null)
                Clicks.Look(item);
        }

        /// <summary>Puts a carried piece on wherever it lies (UWModernBagDrag.EquipCarried) - for the
        /// action bar's weapons.</summary>
        internal bool EquipCarried(UWObject item, UWArmorItemMap.BodySlot slot)
        {
            return Drag.EquipCarried(item, slot);
        }

        /// <summary>The menu of a thing in the world (UWModernBagMenu.OpenWorld), by the thing's record and the record of the
        /// thing to take behind it, if any (D82 (b)).</summary>
        public void OpenWorldMenu(UWObject target, UWObject pickableBehind, bool creature, bool pickable, Vector2 at)
        {
            Menu.OpenWorld(target, pickableBehind, creature, pickable, at);
        }

        /// <summary>A thing taken from the world by the free pointer's drag (UWModernBagClicks.BeginWorldDrag).</summary>
        public void BeginWorldDrag(Vector2 start)
        {
            Clicks.BeginWorldDrag(start);
        }

        /// <summary>The middle of the backpack's first slot on the screen (UWModernBagPages) - where the
        /// freed pointer appears (UWModernPointer).</summary>
        public bool TryGetFirstBackpackSlot(out Vector2 centre)
        {
            return Pages.TryGetFirstBackpackSlot(out centre);
        }

        /// <summary>What the bags cover: their windows, the backpack, the split box and the menu.</summary>
        private bool Covers(Vector2 pointer)
        {
            return IsShown() && (Pages.IsOverWindow(pointer) || (IsSplitting && Split.ScreenRect.Contains(pointer))
                || (IsMenuOpen && Menu.ScreenRect.Contains(pointer)));
        }

        /// <summary>The menu has the keys and the mouse (UWInputLayers.HoldsLetters, UWModernPointer) -
        /// also in the frame it closed, so its click and its right button do nothing more.</summary>
        public bool IsMenuOpen => Menu.HasInput;

        /// <summary>Whether the split box has the keys (UWInputLayers.HoldsLetters) - also in the frame
        /// it closed, so its Escape or Enter does nothing more.</summary>
        public bool IsSplitting => Split.HasInput;
    }
}
