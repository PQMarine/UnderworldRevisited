using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN SCHEME'S POINTER: one state, free or locked for the mouse look, shared by everything that frees it.
    ///
    ///   - The RIGHT BUTTON switches it - by default a click toggles (holding a button all
    ///     the time is odd in a first-person game). As an option of the Interface window,
    ///     the MMO way round (UWUserSettings.ModernPointerHold; not for the gamepad, HoldToLook): the pointer is free
    ///     and the view turns only
    ///     while the right button is held; the left button on the world outside the windows then
    ///     strikes as with the locked pointer (WorldTakesClicks). Over a window of the modern UI the
    ///     right button stays theirs (use).
    ///   - Nothing else switches it: the bags (B), the character panel (C, its
    ///     handle, its pin) and the help (Tab) open and close without touching it.
    ///   - Locking with a thing on the pointer first puts it back (UWModernBags.ReturnCursorItem).
    ///
    /// The look is on Q (UWModernWorldInput), and the spells are cast from the action bar instead of
    /// a held right button.
    /// </summary>
    public sealed class UWModernPointer
    {
        private readonly UWSceneObjects _scene;

        public UWModernPointer(UWSceneObjects scene)
        {
            _scene = scene;
        }

        private UWModernUi Modern => _scene.Modern;

        private UWInput Input => _scene.Input;

        private const string Hold = "modern pointer";

        /// <summary>The gamepad's R3 locked the pointer (UWGamepadPointer): with the right button held
        /// to look around, free is the rest state - it stays locked until R3 again or the right button.</summary>
        public bool PadHoldsLock { get; set; }

        /// <summary>
        /// THE PANELS HOLD STILL WHILE A SPELL WAITS for its target or aim: the original's inventory takes nothing out in
        /// the aim mode and only the
        /// target in the target mode, as the classic scheme's does (UWItemDrag). Every modern panel
        /// asks this one rule before it takes a click - the bags, the paperdoll, the action bar's
        /// slots, the character panel and its pages, the minimap, the active spells and the heading,
        /// the classic frame of the modern presets. Only the bags let an item target spell take its
        /// target first (UWModernBagClicks.LeftPressed); Escape lets the spell go (UWGameUI); walking,
        /// the wheel and the aim into the world go on. The rune panel keeps the runes' own wider rule
        /// (UWHudRunes.InAnotherInputMode).
        /// </summary>
        public bool PanelsHeld => SpellHolds
            || (Modern.Session != null && Modern.Session.World.HoldsPanels);

        /// <summary>The spell's half alone: the panel that holds the help keeps its own tabs, and a link on
        /// the action bar's pointer still has to come down.</summary>
        public bool SpellHolds => Modern.IsSpellWaiting;

        // The switch holds its press for the frame (UWInput.HoldPress), its readers ask
        // UWInput.PressedUnheld.

        /// <summary>Holding the right button locked the pointer to look around; it frees again on the
        /// release.</summary>
        private bool _heldLook;

        /// <summary>The MMO way round: free by default, the view only while the right button is held. NOT WITH THE GAMEPAD:
        /// while the pad is in use (UWGamepad.IsActive) its R3 frees and locks as in the toggle mode,
        /// the locked view the rest state; the mouse brings the option back.</summary>
        public bool HoldToLook => _scene.Settings.ModernPointerHold && !Input.Pad.IsActive;

        private UWControlScheme Scheme()
        {
            return _scene.ControlScheme;
        }

        /// <summary>Whether ShowForBags hid the system pointer for the bags' thing on it.</summary>
        private bool _hidForBags;

        /// <summary>
        /// THE BAGS' THING IS THE POINTER, IN BOTH GAMES: hides the pointer behind the thing on the free pointer, and shows it
        /// again when the hand is empty - only if this hid it, and only while the pointer is free (locked, UWControlScheme
        /// keeps it hidden anyway). Called by the bags' layout every frame (UWModernBagDrag.LayoutPointerItem, through
        /// IUWModernWorld.ShowPointerForBags); it writes only when the visibility is to change. It is done here and not in
        /// the game's own Update, which runs before the bags' LateUpdate: the frame a thing was taken would show the game's
        /// own pointer once more at its full size beside the bags' smaller one (with the modern interface scaled down).
        /// </summary>
        public void ShowForBags(bool show)
        {
            if (!show)
            {
                if (IsFree && Input.Pointer.IsShown)
                {
                    Input.Pointer.IsShown = false;
                    _hidForBags = true;
                }

                return;
            }

            if (_hidForBags)
            {
                _hidForBags = false;

                if (IsFree)
                    Input.Pointer.IsShown = true;
            }
        }

        public bool IsFree
        {
            get
            {
                UWControlScheme scheme = Scheme();

                return scheme != null && scheme.IsPointerFree;
            }
        }

        /// <summary>The frame the freed pointer is to be put onto the backpack's first slot, -1 for none.</summary>
        private int _placeFrame = -1;

        /// <summary>
        /// Frees the pointer. WHERE IT APPEARS (one mostly needs it over the
        /// bags): freed by the GAMEPAD (onBackpack, UWGamepadPointer's R3) on the backpack's first
        /// slot, simpler than remembering a place; freed by the mouse in the middle of the screen, as
        /// unlocking leaves it - the mouse is quick enough anywhere. The slot
        /// is set the frame after the unlock (Tick) - with the right button held to look around as
        /// well, where the mouse's release leaves it where it was but the pad's R3 places it.
        /// </summary>
        public void Free(bool onBackpack = false)
        {
            UWControlScheme scheme = Scheme();

            if (scheme == null)
                return;

            bool wasLocked = !scheme.IsPointerFree && !scheme.IsUIModalOpen && !scheme.IsConversationOpen;

            scheme.HoldPointer(Hold);

            bool opened = wasLocked && OpenChosenWindows();

            // The pad's R3 places it in the hold-to-look option as well (else it frees after the
            // pad's own lock and stays in the middle). A frame later with windows just
            // opened: their layout and the bags' beside them (LateUpdate each, in no fixed order) both stand then.
            if (onBackpack && wasLocked)
                _placeFrame = Time.frameCount + (opened ? 2 : 1);
        }

        /// <summary>The freed pointer onto the backpack's first slot, a frame after the unlock (Free).</summary>
        private void PlaceFreedPointer()
        {
            if (_placeFrame < 0 || Time.frameCount < _placeFrame)
                return;

            _placeFrame = -1;

            if (!IsFree || !Input.Pointer.HasMouse || Modern.Bags == null
                || !Modern.Bags.TryGetFirstBackpackSlot(out Vector2 slot))
                return;

            // Our own pointer onto the slot (UWPointer.MoveTo).
            Input.Pointer.MoveTo(slot, UWPointer.SourceEnum.Pad);
        }

        /// <summary>Locks the pointer for the mouse look - unless a thing hangs on it and finds no
        /// place to go back to (false).</summary>
        public bool Lock()
        {
            UWModernBags bags = Modern.Bags;

            if (bags != null)
                bags.CancelUse();

            if (bags != null && !bags.ReturnCursorItem())
                return false;

            UWControlScheme scheme = Scheme();

            if (scheme != null)
                scheme.ReleasePointer(Hold);

            CloseOpenedWindows();

            return true;
        }

        /// <summary>
        /// THE WINDOWS THAT COME WITH THE FREE POINTER (the character panel, the rune
        /// panel and the bags, each its own switch, off by default - UWUserData.FreeOpens*): freeing the pointer opens
        /// those chosen that are shut, locking it closes again only what it opened - a window the player opened himself
        /// stays. WITH "HOLD TO LOOK AROUND" AS WELL: the windows are there at rest and go while the right button is held.
        /// They come and go at once (SnapNextLayout), never sliding. Nothing else touches the pointer's state for it, so a menu
        /// or a question that frees the pointer opens nothing.
        /// </summary>
        private bool _openedCharacter;

        private bool _openedRunes;

        private bool _openedBags;

        /// <summary>Opens the chosen windows that are shut; true when it opened one.</summary>
        private bool OpenChosenWindows()
        {
            bool opened = false;

            UWModernPanel panel = Modern.Panel;
            UWModernRunePanel runes = Modern.Runes;
            UWModernBags bags = Modern.Bags;

            if (_scene.Settings.FreeOpensCharacter && panel != null && !panel.IsOpen)
            {
                panel.Open(UWModernPanel.TabEnum.Character);
                panel.SnapNextLayout();
                _openedCharacter = true;
                opened = true;
            }

            if (_scene.Settings.FreeOpensRunes && runes != null && !runes.IsOpen)
            {
                runes.Open(UWModernRunePanel.TabEnum.Runes);

                // Classic Wide turns its frame's page instead (UWModernRunePanel.Open): nothing slides there.
                if (runes.IsOpen)
                    runes.SnapNextLayout();
                _openedRunes = true;
                opened = true;
            }

            if (_scene.Settings.FreeOpensBags && bags != null && !bags.IsOpen)
            {
                bags.Open();
                _openedBags = true;
                opened = true;
            }

            return opened;
        }

        private void CloseOpenedWindows()
        {
            if (_openedCharacter && Modern.Panel != null && Modern.Panel.IsOpen)
            {
                Modern.Panel.Close();
                Modern.Panel.SnapNextLayout();
            }

            if (_openedRunes && Modern.Runes != null && Modern.Runes.IsOpen)
            {
                Modern.Runes.Close();
                Modern.Runes.SnapNextLayout();
            }

            if (_openedBags && Modern.Bags != null && Modern.Bags.IsOpen)
                Modern.Bags.Close();

            _openedCharacter = false;
            _openedRunes = false;
            _openedBags = false;
        }

        /// <summary>Leaving the modern scheme: the hold goes, whatever hangs on the pointer stays
        /// for the classic drag (UWItemDrag).</summary>
        public void Release()
        {
            UWControlScheme scheme = Scheme();

            if (scheme != null)
                scheme.ReleasePointer(Hold);

            _heldLook = false;
            _openedCharacter = false;
            _openedRunes = false;
            _openedBags = false;
        }

        /// <summary>With the right button held to look and the pointer free otherwise, the left button
        /// on the world strikes as with the locked pointer - not over a window, not with a thing on
        /// the pointer (that one is dropped or thrown, UWModernBags).</summary>
        public bool WorldTakesClicks()
        {
            return HoldToLook && FreePointerOnWorld();
        }

        /// <summary>The free pointer lies on the world: not on a window, nothing on it, no split box,
        /// menu, question or use mode taking the click. With the weapon drawn the left button strikes
        /// there (UWModernWorldInput.MouseInWorld).</summary>
        public bool FreePointerOnWorld()
        {
            // The split box's clicks are its own (UWModernBagSplit), and so is the use mode's.
            if (!IsFree || !Input.Pointer.HasMouse || Modern.IsBagSplitOpen || Modern.IsBagMenuOpen
                || Modern.IsQuestionBlocking
                || (Modern.Bags != null && Modern.Bags.IsUsing))
                return false;

            UWInventoryModel inventory = Modern.Inventory;

            if (inventory != null && inventory.CursorItem != null)
                return false;

            return !Modern.IsOverUi(Input.Pointer.Position);
        }

        /// <summary>The right button, read once a frame by UWModernHud.</summary>
        public void Tick(bool active)
        {
            PlaceFreedPointer();

            UWControlScheme scheme = Scheme();

            if (scheme == null)
                return;

            if (!Modern.IsActive)
            {
                Release();
                return;
            }

            // The question box takes the right button as its Cancel (UWModernQuestion).
            if (!active || scheme.IsUIModalOpen || scheme.IsConversationOpen || scheme.IsInputHeld || !Input.Pointer.HasMouse
                || Modern.IsQuestionBlocking || Modern.IsBagMenuOpen)
                return;

            UWControls controls = scheme.Controls;

            if (controls == null)
                return;

            UnityEngine.InputSystem.InputAction button = controls.Player.Interact;
            Vector2 pointer = Input.Pointer.Position;
            bool overUi = IsFree && Modern.IsOverUi(pointer);

            // THE GAMEPAD'S RIGHT BUTTON does not switch the pointer - R3 does that for the pad (else the
            // pointer only gets locked again).
            bool padRight = Input.PadPointer.IsPadRightButton;

            if (button.WasPressedThisFrame() && !padRight)
                PadHoldsLock = false;

            if (HoldToLook)
            {
                if (_heldLook)
                {
                    if (!button.IsPressed())
                    {
                        _heldLook = false;
                        Free();
                    }

                    return;
                }

                // Free is the rest state - unless the pad's R3 locked it.
                if (!IsFree && !PadHoldsLock)
                    Free();

                if (button.WasPressedThisFrame() && !padRight && !overUi && Lock())
                {
                    _heldLook = true;
                    Input.HoldPress(UWAct.Interact);
                }

                return;
            }

            _heldLook = false;

            if (!button.WasPressedThisFrame() || overUi || padRight)
                return;

            // The switching press uses nothing else in this frame (the bags, the action bar, the rune panel).
            Input.HoldPress(UWAct.Interact);

            if (IsFree)
                Lock();
            else
                Free();
        }
    }
}
