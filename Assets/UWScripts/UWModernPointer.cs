using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

/// <summary>
/// THE MODERN SCHEME'S POINTER (per user, 2026-10-03: "we are very close to the MMO controls"):
/// one state, free or locked for the mouse look, shared by everything that frees it.
///
///   - The RIGHT BUTTON switches it - by default a click toggles (per user: holding a button all
///     the time is odd in a first-person game). As an option of the Interface window (the game menu's
///     button left on 2026-11-19), the MMO way round (UWUserSettings.ModernPointerHold, per user;
///     not for the gamepad, HoldToLook): the pointer is free and the view turns only
///     while the right button is held; the left button on the world outside the windows then
///     strikes as with the locked pointer (WorldTakesClicks). Over a window of the modern UI the
///     right button stays theirs (use).
///   - Nothing else switches it (per user, 2026-10-04): the bags (B), the character panel (C, its
///     handle, its pin) and the help (Tab) open and close without touching it.
///   - Locking with a thing on the pointer first puts it back (UWModernBags.ReturnCursorItem).
///
/// The look moved to Q (Interaction), and the spells will be cast from the action bar instead of
/// a held right button.
/// </summary>
public static class UWModernPointer
{
    private const string Hold = "modern pointer";

    /// <summary>The gamepad's R3 locked the pointer (UWGamepadPointer): with the right button held
    /// to look around, free is the rest state - it stays locked until R3 again or the right button.</summary>
    public static bool PadHoldsLock { get; set; }

    /// <summary>
    /// THE PANELS HOLD STILL WHILE A SPELL WAITS for its target or aim (per user, 2026-10-13: "lock
    /// all panels"): the original's inventory takes nothing out in the aim mode and only the
    /// target in the target mode, as the classic scheme's does (UWItemDrag). Every modern panel
    /// asks this one rule before it takes a click - the bags, the paperdoll, the action bar's
    /// slots, the character panel and its pages, the minimap, the active spells and the heading,
    /// the classic frame of the modern presets. Only the bags let an item target spell take its
    /// target first (UWModernBagClicks.LeftPressed); Escape lets the spell go (UWGameUI); walking,
    /// the wheel and the aim into the world go on. The rune panel keeps the runes' own wider rule
    /// (UWHudRunes.InAnotherInputMode). THEY ALSO HOLD UNDER THE HELP (UWModernUi.IsHelpUnderPointer).
    /// </summary>
    public static bool PanelsHeld => SpellHolds || UWModernUi.IsHelpUnderPointer
        || (UWModernUi.Session != null && UWModernUi.Session.World.HoldsPanels);

    /// <summary>The spell's half alone: the panel that holds the help keeps its own tabs, and a link on
    /// the action bar's pointer still has to come down.</summary>
    public static bool SpellHolds => UWModernUi.IsSpellWaiting;

    // The frame the right button switched the pointer (SwitchedFrame, until cleanup step 7.8): the
    // switch holds its press for the frame now (UWInput.HoldPress), its readers ask
    // UWInput.PressedUnheld.

    /// <summary>Holding the right button locked the pointer to look around; it frees again on the
    /// release.</summary>
    private static bool msbHeldLook;

    /// <summary>The MMO way round: free by default, the view only while the right button is held. NOT WITH THE GAMEPAD
    /// (per user 2026-11-19): while the pad is in use (UWGamepad.IsActive) its R3 frees and locks as in the toggle mode,
    /// the locked view the rest state; the mouse brings the option back.</summary>
    public static bool HoldToLook => UWUserSettings.ModernPointerHold && !UWGamepad.IsActive;

    private static UWControlScheme fScheme()
    {
        return UWScene.ControlScheme;
    }

    /// <summary>Whether ShowForBags hid the system pointer for the bags' thing on it.</summary>
    private static bool msbHidForBags;

    /// <summary>
    /// THE BAGS' THING IS THE POINTER, IN BOTH GAMES: hides the pointer behind the thing on the free pointer, and shows it
    /// again when the hand is empty - only if this hid it, and only while the pointer is free (locked, UWControlScheme
    /// keeps it hidden anyway). Called by the bags' layout every frame (UWModernBagDrag.LayoutPointerItem, through
    /// IUWModernWorld.ShowPointerForBags); it writes only when the visibility is to change. The first game's own until
    /// 2026-11-29 (UWPointerCursor.ShowSystemPointerForBags); the second game only cleared its pointer's picture, decided
    /// in its Update before the bags' LateUpdate, so the frame a thing was taken showed it once more as its own pointer at
    /// the game's full size beside the bags' smaller one (per user: with the modern interface scaled down).
    /// </summary>
    public static void ShowForBags(bool pbShow)
    {
        if (!pbShow)
        {
            if (IsFree && UWPointer.IsShown)
            {
                UWPointer.IsShown = false;
                msbHidForBags = true;
            }

            return;
        }

        if (msbHidForBags)
        {
            msbHidForBags = false;

            if (IsFree)
                UWPointer.IsShown = true;
        }
    }

    public static bool IsFree
    {
        get
        {
            UWControlScheme lOScheme = fScheme();

            return lOScheme != null && lOScheme.IsPointerFree;
        }
    }

    /// <summary>The frame the freed pointer is to be put onto the backpack's first slot, -1 for none.</summary>
    private static int msiPlaceFrame = -1;

    /// <summary>
    /// Frees the pointer. WHERE IT APPEARS (per user, 2026-10-07: "mostly one needs it over the
    /// bags"): freed by the GAMEPAD (pbOnBackpack, UWGamepadPointer's R3) on the backpack's first
    /// slot, simpler than remembering a place; freed by the mouse in the middle of the screen, as
    /// unlocking leaves it - the mouse is quick enough anywhere (per user, the same day). The slot
    /// is set the frame after the unlock (Tick) - with the right button held to look around as
    /// well, where the mouse's release leaves it where it was but the pad's R3 places it.
    /// </summary>
    public static void Free(bool pbOnBackpack = false)
    {
        UWControlScheme lOScheme = fScheme();

        if (lOScheme == null)
            return;

        bool lbWasLocked = !lOScheme.IsPointerFree && !lOScheme.IsUIModalOpen && !lOScheme.IsConversationOpen;

        lOScheme.HoldPointer(Hold);

        bool lbOpened = lbWasLocked && fOpenChosenWindows();

        // The pad's R3 places it in the hold-to-look option as well: there it freed after the
        // pad's own lock and stayed in the middle (per user, 2026-10-08). A frame later with windows just
        // opened: their layout and the bags' beside them (LateUpdate each, in no fixed order) both stand then.
        if (pbOnBackpack && lbWasLocked)
            msiPlaceFrame = Time.frameCount + (lbOpened ? 2 : 1);
    }

    /// <summary>The freed pointer onto the backpack's first slot, a frame after the unlock (Free).</summary>
    private static void fPlaceFreedPointer()
    {
        if (msiPlaceFrame < 0 || Time.frameCount < msiPlaceFrame)
            return;

        msiPlaceFrame = -1;

        if (!IsFree || !UWPointer.HasMouse || UWModernBags.Instance == null
            || !UWModernBags.Instance.TryGetFirstBackpackSlot(out Vector2 lOSlot))
            return;

        // Our own pointer onto the slot (UWPointer.MoveTo; a warp of the system pointer until cleanup
        // step 7.7B).
        UWPointer.MoveTo(lOSlot, UWPointer.SourceEnum.Pad);
    }

    /// <summary>Locks the pointer for the mouse look - unless a thing hangs on it and finds no
    /// place to go back to (false).</summary>
    public static bool Lock()
    {
        UWModernBags lOBags = UWModernBags.Instance;

        if (lOBags != null)
            lOBags.CancelUse();

        if (lOBags != null && !lOBags.ReturnCursorItem())
            return false;

        UWControlScheme lOScheme = fScheme();

        if (lOScheme != null)
            lOScheme.ReleasePointer(Hold);

        fCloseOpenedWindows();

        return true;
    }

    /// <summary>
    /// THE WINDOWS THAT COME WITH THE FREE POINTER (2026-11-19, a wish from a forum post: the character panel, the rune
    /// panel and the bags, each its own switch, off by default - UWUserSettings.FreeOpens*): freeing the pointer opens
    /// those chosen that are shut, locking it closes again only what it opened - a window the player opened himself
    /// stays. WITH "HOLD TO LOOK AROUND" AS WELL (per user the same day, after first leaving it out against the flicker:
    /// "whoever sets it so shall have it so"): the windows are there at rest and go while the right button is held. They
    /// come and go at once (SnapNextLayout), never sliding. Nothing else touches the pointer's state for it, so a menu
    /// or a question that frees the pointer opens nothing.
    /// </summary>
    private static bool msbOpenedCharacter;

    private static bool msbOpenedRunes;

    private static bool msbOpenedBags;

    /// <summary>Opens the chosen windows that are shut; true when it opened one.</summary>
    private static bool fOpenChosenWindows()
    {
        bool lbOpened = false;

        UWModernPanel lOPanel = UWModernPanel.Instance;
        UWModernRunePanel lORunes = UWModernRunePanel.Instance;
        UWModernBags lOBags = UWModernBags.Instance;

        if (UWUserSettings.FreeOpensCharacter && lOPanel != null && !lOPanel.IsOpen)
        {
            lOPanel.Open(UWModernPanel.TabEnum.Character);
            lOPanel.SnapNextLayout();
            msbOpenedCharacter = true;
            lbOpened = true;
        }

        if (UWUserSettings.FreeOpensRunes && lORunes != null && !lORunes.IsOpen)
        {
            lORunes.Open(UWModernRunePanel.TabEnum.Runes);

            // Classic Wide turns its frame's page instead (UWModernRunePanel.Open): nothing slides there.
            if (lORunes.IsOpen)
                lORunes.SnapNextLayout();
            msbOpenedRunes = true;
            lbOpened = true;
        }

        if (UWUserSettings.FreeOpensBags && lOBags != null && !lOBags.IsOpen)
        {
            lOBags.Open();
            msbOpenedBags = true;
            lbOpened = true;
        }

        return lbOpened;
    }

    private static void fCloseOpenedWindows()
    {
        if (msbOpenedCharacter && UWModernPanel.Instance != null && UWModernPanel.Instance.IsOpen)
        {
            UWModernPanel.Instance.Close();
            UWModernPanel.Instance.SnapNextLayout();
        }

        if (msbOpenedRunes && UWModernRunePanel.Instance != null && UWModernRunePanel.Instance.IsOpen)
        {
            UWModernRunePanel.Instance.Close();
            UWModernRunePanel.Instance.SnapNextLayout();
        }

        if (msbOpenedBags && UWModernBags.Instance != null && UWModernBags.Instance.IsOpen)
            UWModernBags.Instance.Close();

        msbOpenedCharacter = false;
        msbOpenedRunes = false;
        msbOpenedBags = false;
    }

    /// <summary>Leaving the modern scheme: the hold goes, whatever hangs on the pointer stays
    /// for the classic drag (UWItemDrag).</summary>
    public static void Release()
    {
        UWControlScheme lOScheme = fScheme();

        if (lOScheme != null)
            lOScheme.ReleasePointer(Hold);

        msbHeldLook = false;
        msbOpenedCharacter = false;
        msbOpenedRunes = false;
        msbOpenedBags = false;
    }

    /// <summary>With the right button held to look and the pointer free otherwise, the left button
    /// on the world strikes as with the locked pointer - not over a window, not with a thing on
    /// the pointer (that one is dropped or thrown, UWModernBags).</summary>
    public static bool WorldTakesClicks()
    {
        return HoldToLook && FreePointerOnWorld();
    }

    /// <summary>The free pointer lies on the world: not on a window, nothing on it, no split box,
    /// menu, question or use mode taking the click. With the weapon drawn the left button strikes
    /// there (Interaction.MouseInWorld, per user 2026-10-04).</summary>
    public static bool FreePointerOnWorld()
    {
        // The split box's clicks are its own (UWModernBagSplit), and so is the use mode's.
        if (!IsFree || !UWPointer.HasMouse || UWModernBags.IsSplitting || UWModernBags.IsMenuOpen
            || UWModernQuestion.IsBlocking
            || (UWModernBags.Instance != null && UWModernBags.Instance.IsUsing))
            return false;

        UWInventoryModel lOInventory = UWModernUi.Inventory;

        if (lOInventory != null && lOInventory.CursorItem != null)
            return false;

        return !UWModernUi.IsOverUi(UWPointer.Position);
    }

    /// <summary>The right button, read once a frame by UWModernHud.</summary>
    public static void Tick(bool pbActive)
    {
        fPlaceFreedPointer();

        UWControlScheme lOScheme = fScheme();

        if (lOScheme == null)
            return;

        if (!UWModernUi.IsActive)
        {
            Release();
            return;
        }

        // The question box takes the right button as its Cancel (UWModernQuestion).
        if (!pbActive || lOScheme.IsUIModalOpen || lOScheme.IsConversationOpen || lOScheme.IsInputHeld || !UWPointer.HasMouse
            || UWModernQuestion.IsBlocking || UWModernBags.IsMenuOpen)
            return;

        UWControls lOControls = lOScheme.Controls;

        if (lOControls == null)
            return;

        UnityEngine.InputSystem.InputAction lOButton = lOControls.Player.Interact;
        Vector2 lOPointer = UWPointer.Position;
        bool lbOverUi = IsFree && UWModernUi.IsOverUi(lOPointer);

        // THE GAMEPAD'S RIGHT BUTTON does not switch the pointer - R3 does that for the pad (per
        // user, 2026-10-07: the pointer only got locked again).
        bool lbPadRight = UWGamepadPointer.IsPadRightButton;

        if (lOButton.WasPressedThisFrame() && !lbPadRight)
            PadHoldsLock = false;

        if (HoldToLook)
        {
            if (msbHeldLook)
            {
                if (!lOButton.IsPressed())
                {
                    msbHeldLook = false;
                    Free();
                }

                return;
            }

            // Free is the rest state - unless the pad's R3 locked it.
            if (!IsFree && !PadHoldsLock)
                Free();

            if (lOButton.WasPressedThisFrame() && !lbPadRight && !lbOverUi && Lock())
            {
                msbHeldLook = true;
                UWInput.HoldPress(UWAct.Interact);
            }

            return;
        }

        msbHeldLook = false;

        if (!lOButton.WasPressedThisFrame() || lbOverUi || lbPadRight)
            return;

        // The switching press uses nothing else in this frame (the bags, the action bar, the rune panel).
        UWInput.HoldPress(UWAct.Interact);

        if (IsFree)
            Lock();
        else
            Free();
    }
}
