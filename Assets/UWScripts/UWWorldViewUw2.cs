using System.Collections.Generic;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE SECOND GAME'S VIEW IN ITS SESSION. The light of its levels (UW2 plan phase 2 step 3, 2026-10-29: DL.DAT's
/// minimum, which the tile's light bit turns on or off) was this view's until cleanup plan 2 G-f4c-2, from the camera's
/// tile; it is the session's since (UWGameSession.StepLightMinimumUw2, the player's tile), and UWLighting follows it.
/// The first game never has this component.
///
/// ITS DOORS (step 4): the session has no interface to use things with, so the use key of the modern
/// scheme or a click opens and closes the door in front - the one the view's centre (or the free
/// pointer) points at within DoorReach. A locked door stays shut; its triggers and traps are the second game's
/// rules (G3, built).
/// </summary>
public class UWWorldViewUw2 : MonoBehaviour, IUWTickLoop
{
    private UWLevelLoader mOLoader;

    /// <summary>The session's view, for the modern HUD's target name.</summary>
    public static UWWorldViewUw2 Current { get; private set; }

    /// <summary>What the view's middle is on - the crosshair's thing, as the first game names it (Interaction.
    /// AimAtCrosshair through the crosshair's ray), never the free pointer's (per user 2026-11-24, UW2 plan stage U7: the
    /// name in the middle named what the free pointer was on, even with the pointer on Classic Wide's frame). The clicks
    /// still follow the pointer (fPointerRay).</summary>
    public UWEntityInfo PointedEntity()
    {
        return fCentreEntity();
    }

    /// <summary>The frontmost thing along the view's middle AS FAR AS ONE SEES (the camera's viewport middle: in Classic
    /// Wide the window's, which is this game's projection centre) - as the first game's crosshair (Interaction.AimAtCrosshair:
    /// UWWorldPicker.Measure's Frontmost within the sight). Per user 2026-11-26: UW2's crosshair named nothing beyond
    /// DoorReach, so a creature in sight had no name and E did not talk to it. What E uses keeps the reach (UWPlayerReach.ForUse).</summary>
    private UWEntityInfo fCentreEntity()
    {
        Camera lOCamera = UWViewpoint.Current;

        if (lOCamera == null)
            return null;

        UWWorldPicker.Measurement lOMeasured = UWWorldPicker.Measure(lOCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)));
        bool lbSeen = lOMeasured.HasFrontmost && Interaction.IsInSightBand(
            lOMeasured.FrontmostHit.Point + (lOMeasured.FrontmostHit.Normal * 0.5f));

        return lbSeen && lOMeasured.Frontmost != null && lOMeasured.Frontmost.ObjectData != null ? lOMeasured.Frontmost : null;
    }

    /// <summary>
    /// A LOCKED DOOR UNDER THE CROSSHAIR, as the first game's (UWModernWorldInput.GetCrosshairLock, part U4e step 2): true
    /// for a closed, locked door, with the id of the key at hand that fits (UWPlayerUse.KeyAtHand) or -1 for none - only
    /// with the automatic key (UWWorldUse.KeyUsedAutomatically, one switch for both).
    /// </summary>
    public bool CrosshairLock(out int piKeyId)
    {
        piKeyId = -1;

        if (!UWWorldUse.KeyUsedAutomatically || mOScreen == null)
            return false;

        // The door the name beside the key icon names: the view's middle's (PointedEntity).
        UWEntityInfo lOThing = fCentreEntity();

        if (lOThing == null || lOThing.ObjectData == null || UWModernWorldInput.HidesFromCrosshair(lOThing.ObjectData.ID))
            return false;

        UWDoor lODoor = lOThing.GetComponentInParent<UWDoor>();

        if (lODoor == null || !lODoor.IsClosed || !lODoor.IsLocked)
            return false;

        UWObject lOKey = UWPlayerUse.KeyAtHand(lODoor, UWSessionControllerUw2.Current.Inventory, mOLoader);

        piKeyId = lOKey != null ? lOKey.ID : -1;

        return true;
    }

    private void Start()
    {
        // The game tick runs this loop's stages (phase E step E4-11).
        UWTickStages.Join(this, UWTickStage.WorldViewUw2, UWTickStage.WorldViewInputUw2);

        Current = this;
        gameObject.AddComponent<UWVitalsUw2>();
        gameObject.AddComponent<UWAttackUw2>();
        gameObject.AddComponent<UWDeathUw2>();
        gameObject.AddComponent<UWSleepUw2>();

        // The creatures' frame tick, the session's clock with them (UWCritterDriver).
        if (GetComponent<UWCritterDriver>() == null)
            gameObject.AddComponent<UWCritterDriver>();

        mOLoader = GetComponent<UWLevelLoader>();

        // The session leaves the level loader before its sound starts: without this the effects were the first
        // game's after its menu, or none at all.
        if (mOLoader != null && mOLoader.UWDataImporter != null)
            UWAudioService.Init(mOLoader.UWDataImporter);

        // The game screen around the view (phase 3 step 1).
        if (mOLoader != null)
            mOScreen = UWGameScreenUw2.Attach(Camera.main, mOLoader.UWDataImporter);

        // The session's first theme, the world's first walking theme (MAINMENU.C:224 at the end of real_start; UW2 plan
        // phase 5 part A); the menu's theme gives way at once.
        UWAudioService.MusicUw2?.Walking(UWMusicSelectorUw2.PickFirst);
    }

    private UWGameScreenUw2 mOScreen;

    /// <summary>How far a door can be used from: two tiles (a tile is 64 units).</summary>
    public const float DoorReach = 128f;


    /// <summary>The loop's stages of the game tick (phase E step E4-11): the keys and the door's use with the input at the
    /// tick's end (WorldViewInputUw2, E4b-6), the engine's; the light of the player's tile after the movement (WorldViewUw2)
    /// is the session's rule since cleanup plan 2 G-f4c-2.</summary>
    bool IUWTickLoop.BeforeRule(UWTickStage peStage)
    {
        if (peStage == UWTickStage.WorldViewInputUw2)
        {
            fCampByKey();
            fUseDoor();
        }

        return false;
    }

    void IUWTickLoop.AfterRule(UWTickStage peStage, bool pbResult)
    {
    }

    /// <summary>The panels and the prompts that have the input while they are up.</summary>
    private bool fIsInputTaken()
    {
        // The modern game menu and its layout editor hold the world as the first game's (UWControlScheme.IsWorldInputBlocked,
        // the menu's modal hold; per user at the test of 198, 2026-11-24: things were taken in the world behind the editor).
        return UWControlScheme.SharedControls == null || UWSetupMenu.IsCapturingInput || UWGameScreenUw2.IsOptionsOpen || UWMapScreenUw2.IsOpen
            || (UWControlScheme.Shared != null && UWControlScheme.Shared.IsWorldInputBlocked)
            || UWConversationScreenUw2.IsOpen || UWGameScreenUw2.IsAskingCount || UWGameScreenUw2.IsAskingYesNo || UWGameScreenUw2.IsWaitingForPage || UWControls.IsTextEntryActive
            || UWClockHolds.IsHeldBy(UWClockHolds.NightHold) || UWRoamingSight.IsAnyRunning || UWSessionPlayer.CurrentParalysedUw2
            || UWGameScreenUw2.IsCutscenePlaying;
    }

    /// <summary>player_key_sleep: the session's (UWSessionUse.Camp, G-f3e-4b) through the second game's seat.</summary>
    private void fCampByKey()
    {
        // F10 alone, as the first game's hotkey rows want it: Shift+F10 is the debug panel's spell list (per user,
        // 2026-11-06: it made camp as well).
        if (!fIsInputTaken() && UWHotkeyHost.HeldMods == UWHotkeyMods.None && UWControlScheme.SharedControls[UWAct.KeyCamp].WasPressedThisFrame())
            UWUseSceneUw2.Use?.Camp();
    }

    /// <summary>
    /// THE VIEW'S BUTTONS (phase 3 step 1): the modern use key uses the door in front, as since step 4.
    /// On the classic screen the left button walks (UWPlayerInput, UWGameScreenUw2's window), and the
    /// right button does what the command bar has chosen, as mous_in_3d does with RightButtonThing: none
    /// or Look looks, Use uses a door, the rest are not in the session yet. A click on the frame does
    /// nothing here.
    /// </summary>
    private void fUseDoor()
    {
        UWControls lOControls = UWControlScheme.SharedControls;

        // The options panel, the map and a conversation have the input while they are up.
        if (lOControls == null || fIsInputTaken())
            return;

        bool lbClassic = UWControlScheme.Shared != null && UWControlScheme.Shared.Current != UWControlScheme.SchemeEnum.Modern;
        bool lbInView = UWPointer.HasMouse && (mOScreen == null || mOScreen.IsInView(UWPointer.Position));
        // A missile spell waiting for its aim has the right button (mous_in_3d's GameInputMode 3; UWAttackUw2).
        bool lbRight = lbClassic && lbInView && !UWMouseButtons.IsBlocked && UWPointer.RightPressed
            && (UWAttackUw2.Current == null || !UWAttackUw2.Current.SpellTookClick);

        UWInventoryModel lOInventory = UWSessionControllerUw2.Current.Inventory;

        // The look waiting for the button to come up, or for a drag that takes instead (step 3 part B).
        if (mbLookPending)
        {
            fFollowLookPress(lOInventory);

            return;
        }

        if (lbRight)
        {
            UWCommandMode leCommand = UWSessionControllerUw2.Current.Command;

            // An object on the pointer goes into the world (mous_in_3d with GameInputMode 1: ReturnObject).
            if (lOInventory != null && lOInventory.CursorItem != null)
            {
                if (UWAttackUw2.Current != null)
                    UWAttackUw2.Current.TakeDropPress();

                fDrop(lOInventory);
            }
            // The right click that jumps during a walk by pointer does nothing else (mous_in_3d, GameInputMode 0: with
            // the left button down every command but the fight breaks off; per user 2026-11-18 ours looked). A thing
            // on the pointer still goes (GameInputMode 1 asks no button).
            else if (UWPlayerInput.ConsumesRightClick())
                return;
            else if (leCommand == UWCommandMode.None || leCommand == UWCommandMode.Look)
                fBeginLookPress();
            else if (leCommand == UWCommandMode.Get)
                fTake(fPickableEntity(true), lOInventory, true);
            else if (leCommand == UWCommandMode.Use)
                fToggleDoor(true);
            else if (leCommand == UWCommandMode.Talk && mOScreen != null)
                UWSessionControllerUw2.Current.TalkTo(fTalkEntity());

            // The fight's click is UWAttackUw2's; the options icon is no command of the view (mous_in_3d's player_disp
            // knows use, attack, look, get and talk) - nothing here (per user 2026-11-22: no walk placeholder any more).

            return;
        }

        // The use and look keys and the free pointer on the world are the modern scheme's only (per user, 2026-11-06: E
        // took things in the classic scheme too).
        if (!lbClassic)
            fUpdateModernActions(lOControls, lOInventory);
    }

    // ------------------------------------------------- The modern scheme's way into the world, as the first game's

    /// <summary>
    /// THE MODERN SCHEME'S KEYS AND THE FREE POINTER ON THE WORLD AS THE FIRST GAME'S (UWModernWorldInput; UW2 plan, the
    /// modern interface, "the same mechanisms as UW1", per user 2026-11-23 - until then E acted on the press and had no
    /// hold, and the free pointer's click and drag on the world did nothing): Q looks (over a window at its slot), E
    /// TAPPED does the default and acts on the release, E HELD uses directly (ModernUseHoldSeconds, the ring at the
    /// crosshair), over a window E tapped uses the slot there; the free pointer's click on a thing opens its menu and its
    /// drag takes the thing onto the pointer. The rules behind them stay this game's (fModernUse, fUseAt, fTake, fLookAt).
    /// Nothing here while something hangs on the pointer.
    /// </summary>
    private void fUpdateModernActions(UWControls pOControls, UWInventoryModel pOInventory)
    {
        if (pOInventory != null && pOInventory.CursorItem != null)
        {
            mOModernUse.Cancel();
            mbWorldPress = false;

            return;
        }

        bool lbOverUi = UWModernPointer.IsFree && UWPointer.HasMouse && UWModernUi.IsOverUi(UWPointer.Position);
        UnityEngine.InputSystem.InputAction lOLook = pOControls[UWAct.ModernLook];

        // Q: over a window the slot there (the bags first, then the action bar), else the world.
        if (lOLook.WasPressedThisFrame() && !UWInput.PadPointerTakes(lOLook))
        {
            Vector2 lOAt = UWPointer.Position;

            if (!lbOverUi)
                fLook();
            else if ((UWModernBags.Instance == null || !UWModernBags.Instance.TryLookAt(lOAt)) && UWModernActionBar.Instance != null)
                UWModernActionBar.Instance.TryLookAt(lOAt);
        }

        fUpdateModernUseKey(pOControls[UWAct.ModernUse], lbOverUi);
        fUpdateModernPointerWorld(pOInventory);
    }

    /// <summary>How long E has to be held for the direct use (UWModernWorldInput's).</summary>
    private const float ModernUseHoldSeconds = 0.4f;

    /// <summary>E's tap and hold, the first game's UWHoldTap with its policy.</summary>
    private readonly UWHoldTap mOModernUse = new UWHoldTap(ModernUseHoldSeconds, UWHoldTap.UseKey);

    /// <summary>E went down with the free pointer over a window: its tap uses the slot there, its hold does nothing.</summary>
    private bool mbModernUseOnUi;

    /// <summary>How far the hold of E has come, 0 to 1, for the crosshair's ring; -1 while there is none to show.</summary>
    public float UseHoldProgress => mOModernUse.HeldSeconds >= 0.1f && !mOModernUse.HoldDone && !mbModernUseOnUi
        ? Mathf.Clamp01(mOModernUse.HeldSeconds / ModernUseHoldSeconds) : -1f;

    private void fUpdateModernUseKey(UnityEngine.InputSystem.InputAction pOKey, bool pbOverUi)
    {
        // The gamepad's pointer takes its A as the click (the PadPointer context).
        if (pOKey.WasPressedThisFrame() && UWInput.PadPointerTakes(pOKey))
        {
            mOModernUse.Cancel();

            return;
        }

        if (pOKey.WasPressedThisFrame())
        {
            // A key or a lockpick waiting for its lock (the classic page's wait) takes the use key as its click (G4 part A).
            if (!pbOverUi && UWAttackUw2.Current != null && UWAttackUw2.Current.ApplyWaitingUseOn())
            {
                mOModernUse.Cancel();

                return;
            }

            mOModernUse.Press(Time.unscaledTime);
            mbModernUseOnUi = pbOverUi;

            return;
        }

        if (!mOModernUse.IsPressed)
            return;

        // Begun on the world and the pointer went onto a window: that press is gone.
        if (!mbModernUseOnUi && pbOverUi)
        {
            mOModernUse.Cancel();

            return;
        }

        switch (mOModernUse.Update(pOKey.IsPressed(), pOKey.WasReleasedThisFrame(), Time.unscaledTime))
        {
            case UWHoldTap.ResultEnum.Hold:
                if (!mbModernUseOnUi)
                    fModernUse(true);

                break;

            case UWHoldTap.ResultEnum.Tap:
                if (!mbModernUseOnUi)
                    fModernUse(false);
                else if (pbOverUi)
                {
                    Vector2 lOAt = UWPointer.Position;

                    // The bags first, then the action bar (UWModernWorldInput.fUseAtUi).
                    if ((UWModernBags.Instance == null || !UWModernBags.Instance.TryUseAt(lOAt)) && UWModernActionBar.Instance != null)
                        UWModernActionBar.Instance.TryUseAt(lOAt);
                }

                break;
        }
    }

    /// <summary>Screen pixels the pointer moves before a press on the world becomes a drag (UWModernWorldInput's).</summary>
    private const float WorldDragPixels = 6f;

    private bool mbWorldPress;

    private Vector2 mOWorldPressAt;

    private UWEntityInfo mOWorldPressPickable;

    private UWEntityInfo mOWorldPressThing;

    private UWEntityInfo mOWorldPressBehind;

    /// <summary>What a use from the menu works: the door or thing under the press, within the use's reach.</summary>
    private UseTarget mOWorldPressUse;

    /// <summary>
    /// THE FREE POINTER ON THE WORLD (UWModernWorldInput.fUpdateModernPointerWorld): with the weapon put away, a CLICK on
    /// a thing opens its MENU (UWModernBags.OpenWorldMenu: talk or use, pick up, look); held and DRAGGED it TAKES the
    /// thing onto the pointer (the take's rules, fTake) and the bags carry it on (BeginWorldDrag). Not over a window, not
    /// in the use mode, the split box or the menu, not while a spell waits for its click or the rune page is open.
    /// </summary>
    private void fUpdateModernPointerWorld(UWInventoryModel pOInventory)
    {
        if (!UWPointer.HasMouse || !UWModernPointer.IsFree || UWSessionControllerUw2.Current.IsFightMode
            || UWModernBags.IsMenuOpen || UWModernBags.IsSplitting || UWModernQuestion.IsBlocking
            || (UWModernBags.Instance != null && UWModernBags.Instance.IsUsingOrTookClick)
            || (UWAttackUw2.Current != null && UWAttackUw2.Current.IsAnySpellWaiting) || mOScreen == null)
        {
            mbWorldPress = false;

            return;
        }

        Vector2 lOPointer = UWPointer.Position;

        if (UWMouseButtons.LeftPressed)
        {
            mbWorldPress = !UWModernUi.IsOverUi(lOPointer);

            if (mbWorldPress)
            {
                mOWorldPressAt = lOPointer;
                mOWorldPressPickable = fPickableEntity(false);
                mOWorldPressThing = fWorldThingNow(out mOWorldPressBehind);
                mOWorldPressUse = fUseTargetNow();
            }

            return;
        }

        if (!mbWorldPress)
            return;

        bool lbMoved = Vector2.Distance(lOPointer, mOWorldPressAt) >= WorldDragPixels;

        if (UWMouseButtons.LeftHeld && lbMoved)
        {
            mbWorldPress = false;

            if (mOWorldPressPickable != null && mOWorldPressPickable.CanBePickedUp && !fTalks(mOWorldPressPickable) && pOInventory != null)
            {
                fTake(mOWorldPressPickable, pOInventory, true);

                if (pOInventory.CursorItem != null && UWModernBags.Instance != null)
                    UWModernBags.Instance.BeginWorldDrag(mOWorldPressAt);
            }

            return;
        }

        if (!UWMouseButtons.LeftHeld)
        {
            mbWorldPress = false;

            if (!lbMoved && mOWorldPressThing != null && mOWorldPressThing.ObjectData != null && UWModernBags.Instance != null)
            {
                bool lbTalks = fTalks(mOWorldPressThing);

                UWModernBags.Instance.OpenWorldMenu(mOWorldPressThing.ObjectData,
                    mOWorldPressBehind != null ? mOWorldPressBehind.ObjectData : null, lbTalks,
                    mOWorldPressThing.CanBePickedUp && !lbTalks, mOWorldPressAt);
            }
        }
    }

    /// <summary>A creature or a wisp: talked to, not used or taken.</summary>
    private static bool fTalks(UWEntityInfo pOThing)
    {
        return pOThing != null && pOThing.ObjectData != null && (pOThing.ObjectData is UWNpc || UWTalkRulesUw2.IsWisp(pOThing.ObjectData));
    }

    /// <summary>The thing a menu is for under the pointer (UWModernWorldInput.fWorldThingAt): the frontmost thing, or the
    /// pickable one behind geometry; not a wall panel (a piece of wall).</summary>
    private UWEntityInfo fWorldThingNow(out UWEntityInfo pOPickableBehind)
    {
        pOPickableBehind = null;

        Camera lOCamera = UWViewpoint.Current;

        if (lOCamera == null)
            return null;

        UWWorldPicker.Measurement lOMeasured = fMeasureAtPointer(lOCamera);
        UWEntityInfo lOFront = lOMeasured.Frontmost != null && lOMeasured.Frontmost.ObjectData != null ? lOMeasured.Frontmost : null;
        UWEntityInfo lOTarget = lOFront ?? lOMeasured.Pickable;

        if (lOTarget == null || lOTarget.ObjectData == null || UWModernWorldInput.IsWallPanel(lOTarget.ObjectData.ID))
            return null;

        pOPickableBehind = lOTarget == lOFront && lOMeasured.Pickable != lOFront ? lOMeasured.Pickable : null;

        return lOTarget;
    }

    /// <summary>The world menu's Use and Talk (IUWModernWorld.UseThing): the direct use, as E held - a creature or a wisp
    /// is talked to, anything else used where the click measured it (within the use's reach; beyond it "You cannot use
    /// that.", as the Use command says there).</summary>
    public void UseFromMenu(UWEntityInfo pOThing)
    {
        if (pOThing == null || pOThing.ObjectData == null)
            return;

        if (fTalks(pOThing))
        {
            if (mOScreen != null)
                UWSessionControllerUw2.Current.TalkTo(pOThing);

            return;
        }

        UseTarget lOAt = mOWorldPressUse;
        bool lbSame = lOAt.Thing == pOThing || (lOAt.Door != null && pOThing.GetComponentInParent<UWDoor>() == lOAt.Door);

        fUseAt(lbSame ? lOAt : default(UseTarget), true);
    }

    /// <summary>The world menu's Look (IUWModernWorld.LookAt): the look at that thing, as Q at it.</summary>
    public void LookAtThing(UWEntityInfo pOThing)
    {
        if (pOThing != null)
            fLookAt(pOThing, null);
    }

    /// <summary>The world menu's Pick up and Split (IUWModernWorld.TakeToPointer): the take's rules, onto the pointer - the
    /// whole, or piCount of a stack without asking.</summary>
    public bool TakeToPointer(UWEntityInfo pOThing, int piCount = UWSessionHand.WholeStack)
    {
        UWInventoryModel lOInventory = UWSessionControllerUw2.Current.Inventory;

        if (pOThing == null || lOInventory == null || lOInventory.CursorItem != null)
            return false;

        fTake(pOThing, lOInventory, true, piCount);

        return lOInventory.CursorItem != null;
    }

    /// <summary>
    /// WHAT E WOULD DO with what the crosshair is on, for the pad's hint under it (UWModernWorldInput.GetCrosshairPadVerb):
    /// fModernUse's tap without acting - "Talk" to a creature or a wisp, "Pick up" what can be taken, "Use" a door or a
    /// thing in reach - and null where the tap does nothing; a closed secret door gives none, as the wall it looks like.
    /// </summary>
    public string CrosshairPadVerb()
    {
        if (!UWPointer.IsLookLocked)
            return null;

        if (fModernTalkPartner() != null)
            return UWText.T("hud.crosshair.talk");

        if (fPickableEntity(false) != null)
            return UWText.T("hud.crosshair.pick_up");

        UseTarget lOAt = fUseTargetNow();
        UWObject lOData = lOAt.Door != null ? lOAt.Door.Data : lOAt.Thing != null ? lOAt.Thing.ObjectData : null;

        // Only what the hand reaches offers its use (the ray goes to the full range since G10).
        if (lOData == null || UWModernWorldInput.HidesFromCrosshair(lOData.ID) || UWPlayerReach.ForUse(UWGameSession.Current, lOData, false) != UWPlayerReach.Result.Reached)
            return null;

        return UWText.T("hud.crosshair.use");
    }

    /// <summary>The thing on the pointer goes into the world, from the modern bags: dropped or thrown by the point
    /// the bags hand over, as the first game's (UWModernSessionUw1.DropOrThrowPointerItem). The system mouse is not
    /// asked there: captured, it stands in the middle of the screen, and every drop was a throw from the centre (test
    /// list 183, 2026-11-23).</summary>
    public void DropHeld(UWInventoryModel pOInventory, Vector2 pOPointer)
    {
        fDropHeld(pOInventory, pOPointer);
    }

    /// <summary>The modern use key: a creature in front is talked to; TAPPED (the default) what can be taken goes into the
    /// pack, else the door or thing in front is used; HELD (pbDirect) nothing is taken, the thing in front is used - a
    /// barrel emptied where it stands, as the first game's E held. The using itself is the second game's rules.</summary>
    private void fModernUse(bool pbDirect)
    {
        UWEntityInfo lOPartner = fModernTalkPartner();
        UWEntityInfo lOPickable = pbDirect ? null : fPickableEntity(false);

        UWInventoryModel lOInventory = UWSessionControllerUw2.Current.Inventory;

        if (lOPartner != null && mOScreen != null)
            UWSessionControllerUw2.Current.TalkTo(lOPartner);
        else if (lOPickable != null && lOInventory != null)
        {
            fTake(lOPickable, lOInventory, true);
            fStowTaken(lOInventory);
        }
        else
            fToggleDoor(true);
    }

    /// <summary>
    /// WHO THE MODERN USE KEY TALKS TO: a creature or a wisp in front within the use's reach, else, with nothing nearer on
    /// the ray, one as far as one sees (fTalkEntity) - as the first game's E (UWModernWorldInput.GetCrosshairPadVerb aims
    /// with Interaction.AimAtCrosshair over the whole sight) and this screen's right drag (fBeginLookPress). Per user
    /// 2026-11-26: standing far from a creature but in sight of it, E said nothing in UW2's modern scheme. Null when E
    /// talks to nobody.
    /// </summary>
    private UWEntityInfo fModernTalkPartner()
    {
        UWEntityInfo lONear = fFirstEntity();

        if (lONear != null)
            return fTalks(lONear) ? lONear : null;

        UWEntityInfo lOFar = fTalkEntity();

        return fTalks(lOFar) ? lOFar : null;
    }

    /// <summary>
    /// WHAT THE MODERN USE KEY TOOK GOES STRAIGHT INTO THE PACK, as on the first game (UWModernWorldInput: "straight
    /// into the backpack, as there is no pointer to put it on"; UW2 plan, the modern interface's part U4b step 3,
    /// 2026-11-23 - until then it stayed on the pointer and this screen's own bag cells opened). The take itself is
    /// the rule's (fTake: reach, weight, theft, triggers); the model then finds the place, a like stack first. Only
    /// where the pack has no room does the thing stay on the pointer, with the bag windows open and the pointer free
    /// to deal with it.
    /// </summary>
    private void fStowTaken(UWInventoryModel pOInventory)
    {
        if (pOInventory.CursorItem == null)
            return;

        if (pOInventory.ReturnCursorItem(default(UWCursorOrigin), UWInventoryModel.ReturnEnum.OrAnywhere))
        {
            pOInventory.ApplyCarriedLight();

            return;
        }

        if (mOScreen != null)
            mOScreen.OpenBags();
    }

    /// <summary>
    /// THE DEFAULT MODE'S RIGHT BUTTON (player_3dlook and player_3dget with def_mode, uw2 ui/INTERACT.C; G4 part A,
    /// per user 2026-11-13): the press looks at once, as the first game's (UWClickRules); with no command the press then
    /// waits for a drag. Dragged, a thing that can be taken is taken (or "too far away" / "cannot reach"); a creature or
    /// a wisp is talked to and anything else used when the button comes up (player_3dtalk, player_3duse, both after
    /// mouse_release) - the door, the switch or the lever under the pointer at the press. Look mode does not drag.
    /// </summary>
    private bool mbLookPending;

    /// <summary>The drag went past the threshold over a thing that is not taken: the talk or the use comes with the
    /// release.</summary>
    private bool mbDragUsePending;

    private Vector2 mOLookPressAt;

    private UWEntityInfo mOLookTarget;

    private UseTarget mOPressTarget;


    private void fBeginLookPress()
    {
        mOLookPressAt = UWPointer.Position;
        mOLookTarget = fPickableEntity(false);
        mOPressTarget = fUseTargetNow();
        mbDragUsePending = false;

        // A CREATURE IS TALKED TO AS FAR AS ONE SEES (player_3dget's def_mode branch calls player_3dtalk on the object
        // drawn under the pointer, with no reach; per user 2026-11-20 on the original: the trilkhai in Killorn Keep
        // answer a right drag from afar, ours only within the use's reach). Taking and using keep their reach.
        if (mOPressTarget.Door == null && mOPressTarget.Thing == null)
        {
            UWEntityInfo lOFar = fTalkEntity();

            if (lOFar != null && (lOFar.ObjectData is UWNpc || UWTalkRulesUw2.IsWisp(lOFar.ObjectData)))
                mOPressTarget = new UseTarget { Thing = lOFar };
        }

        fLook();

        // Look mode looks and is done (mouse_release); the default waits for the drag.
        mbLookPending = UWSessionControllerUw2.Current.Command == UWCommandMode.None;
    }

    private void fFollowLookPress(UWInventoryModel pOInventory)
    {
        if (!UWPointer.HasMouse || !UWPointer.RightHeld)
        {
            mbLookPending = false;

            if (mbDragUsePending)
            {
                mbDragUsePending = false;
                fTalkOrUse(mOPressTarget);
            }

            return;
        }

        if (mbDragUsePending || !UWDragDistance.Crossed(mOLookPressAt, UWPointer.Position))
            return;

        // The frontmost door or thing that is not taken goes to the release; else what can be taken is.
        bool lbFrontNotTaken = mOPressTarget.Door != null || (mOPressTarget.Thing != null && !mOPressTarget.Thing.CanBePickedUp);

        if (lbFrontNotTaken)
        {
            mbDragUsePending = true;

            return;
        }

        mbLookPending = false;

        if (mOLookTarget != null && mOLookTarget.CanBePickedUp)
            fTake(mOLookTarget, pOInventory, true);
    }

    /// <summary>player_3dget's def_mode branch: a creature or a wisp is talked to, anything else used.</summary>
    private void fTalkOrUse(UseTarget pOTarget)
    {
        UWObject lOData = pOTarget.Door == null && pOTarget.Thing != null ? pOTarget.Thing.ObjectData : null;

        if (lOData != null && (lOData is UWNpc || UWTalkRulesUw2.IsWisp(lOData)) && mOScreen != null)
            UWSessionControllerUw2.Current.TalkTo(pOTarget.Thing);
        else
            fUseAt(pOTarget, true);
    }

    /// <summary>
    /// WHAT TAKING AIMS AT: the first pickable thing along the pointer's ray over the look's whole range,
    /// stopped by a wall, a door, a creature or a solid thing (UWWorldPicker's Pickable, as the first
    /// game's Interaction takes). The reach is judged afterwards on the tile grid (fTake, UWReachRules), so
    /// a thing too far away says so, and Telekinesis takes it. Until 2026-11-11 taking used fFirstEntity,
    /// whose ray ends at DoorReach: beyond two tiles nothing was found, so Telekinesis could not take
    /// from afar (per user, test list 25.5). pbOrFrontmost: with nothing pickable the frontmost thing, so Get
    /// on a creature or a chest still says "You cannot pick that up." (player_3dget).
    /// </summary>
    private UWEntityInfo fPickableEntity(bool pbOrFrontmost)
    {
        Camera lOCamera = UWViewpoint.Current;

        if (lOCamera == null)
            return null;

        UWWorldPicker.Measurement lOMeasured = fMeasureAtPointer(lOCamera);

        return lOMeasured.Pickable != null || !pbOrFrontmost ? lOMeasured.Pickable : lOMeasured.Frontmost;
    }

    /// <summary>
    /// What the Talk command and a right drag talk to: the frontmost thing under the pointer as far as the light's band
    /// draws (TalkTo has no reach in the original; per user 2026-11-20) - the first game's aim (UWClassicWorldGesture:
    /// UWWorldPicker.Measure's Frontmost within Interaction.IsWithinSight) and this session's look (fLook) alike.
    /// </summary>
    private UWEntityInfo fTalkEntity()
    {
        Camera lOCamera = UWViewpoint.Current;

        if (lOCamera == null)
            return null;

        UWWorldPicker.Measurement lOMeasured = fMeasureAtPointer(lOCamera);
        bool lbSeen = lOMeasured.HasFrontmost && Interaction.IsInSightBand(
            lOMeasured.FrontmostHit.Point + (lOMeasured.FrontmostHit.Normal * 0.5f));

        return lbSeen && lOMeasured.Frontmost != null && lOMeasured.Frontmost.ObjectData != null ? lOMeasured.Frontmost : null;
    }

    /// <summary>The nearest thing with object data the pointer points at, within DoorReach - in the order of what is drawn
    /// along the ray (UWWorldPicker: a model at its shape, a sprite at its pixels).</summary>
    private UWEntityInfo fFirstEntity()
    {
        foreach (UWWorldPicker.Hit lOHit in fMeasuredHits(DoorReach))
        {
            if (lOHit.Entity != null && lOHit.Entity.ObjectData != null)
                return lOHit.Entity;
        }

        return null;
    }

    /// <summary>
    /// THE HITS ALONG THE POINTER'S RAY AS THE LOOK AND THE TAKING SEE THEM (UWWorldPicker.Measure; per user 2026-11-19:
    /// the potion on a shelf could be looked at but not taken - the drag asked a raw ray for its use target, whose order
    /// was the colliders' boxes, so the shelf's box round the potion came first and the drag became a use of the shelf).
    /// </summary>
    private List<UWWorldPicker.Hit> fMeasuredHits(float pfRange)
    {
        Camera lOCamera = UWViewpoint.Current;

        if (lOCamera == null)
            return new List<UWWorldPicker.Hit>();

        return fMeasureAtPointer(lOCamera, pfRange).Hits;
    }

    /// <summary>
    /// TAKING A THING FROM THE WORLD (player_3dget): the session's hand (UWSessionHand.Take, one path for both games since
    /// cleanup plan 2 G-f3e-1; this screen's copy until then) - the reach, a stack's count asked (UWHandSceneUw2.AskCount),
    /// the weight, the guarded book, the moonstone, the theft, the trigger and the plates. Here only what the picker found:
    /// pbSay, Get says look_nothing's "Nothing to get." for nothing and "You cannot pick that up." for what cannot be taken.
    /// piCount given (the modern world menu's Split box): taken without asking.
    /// </summary>
    private void fTake(UWEntityInfo pOEntity, UWInventoryModel pOInventory, bool pbSay, int piCount = UWSessionHand.AskCount)
    {
        DataImport lOData = mOLoader != null ? mOLoader.UWDataImporter : null;
        UWSessionHand lOHand = UWHandSceneUw2.Hand;

        if (pOInventory == null || pOInventory.CursorItem != null || lOData == null || lOHand == null || mOLoader.CurrentLevel == null)
            return;

        if (pOEntity == null || pOEntity.ObjectData == null || !pOEntity.CanBePickedUp)
        {
            if (pbSay)
                UWGameScreenUw2.Say(UWText.Block(lOData, 1, (pOEntity == null ? UWTalkRulesUw2.NothingFirstString + NothingGet : CannotPickUpString) + 1, string.Empty));

            return;
        }

        lOHand.Take(pOEntity.ObjectData, piCount, UWTakeDestination.Pointer);
    }

    private const int NothingGet = 3;

    /// <summary>look_nothing's how for the use command (0xA6 + 0: "You cannot use that.").</summary>
    private const int NothingUse = 0;

    private const int CannotPickUpString = 0x6D;

    /// <summary>
    /// PUTTING THE OBJECT ON THE POINTER DOWN OR THROWING IT (ReturnObject): the session's hand (UWSessionHand.DropOrThrow,
    /// one path for both games since cleanup plan 2 G-f3e-1; this screen's copy until then) from the pointer's place in
    /// the missile window (UWGameScreenUw2.PointerInMissileWindow).
    /// </summary>
    private void fDrop(UWInventoryModel pOInventory)
    {
        fDropHeld(pOInventory, UWPointer.Position);
    }

    /// <summary>punt_mouse_obj: what is on the pointer goes down.</summary>
    public void DropCursorItem()
    {
        UWInventoryModel lOInventory = UWSessionControllerUw2.Current.Inventory;

        if (lOInventory != null && lOInventory.CursorItem != null)
            fDropHeld(lOInventory, UWPointer.Position);
    }

    private void fDropHeld(UWInventoryModel pOInventory, Vector2 pOPointer)
    {
        UWSessionHand lOHand = UWHandSceneUw2.Hand;

        if (lOHand == null || pOInventory.CursorItem == null || UWGameScreenUw2.Current == null)
            return;

        UWGameScreenUw2.Current.PointerInMissileWindow(pOPointer, out int liX, out int liY);
        lOHand.DropOrThrow(liX, liY);
    }

    /// <summary>The classic screen captures the system mouse: our pointer says where it points
    /// (UWPointer.Position); the modern scheme's locked look aims through the middle.</summary>
    private static Ray fPointerRay(Camera pOCamera)
    {
        // Free is out of the modern look (UWPointer.IsLookLocked): the system pointer stays captured, ours is the pointer.
        return UWGameScreenUw2.IsClassicActive || (!UWPointer.IsLookLocked && UWPointer.HasMouse)
            ? pOCamera.ScreenPointToRay(UWPointer.Position)
            : pOCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
    }

    /// <summary>
    /// THE POINTER'S MEASUREMENT AS pick_3d MAKES IT (UW2 beta gate, 2026-11-25; uw2 ui/INTERACT.C pick_3d and check_around):
    /// the thing drawn under the pointer, and on the classic screen, where the pointer lands on a wall or the floor, the
    /// first thing found on a square spiral round it up to nine of the original's pixels out - the original reads its pick
    /// buffer so, and a click beside a small thing on the floor takes it. The second game only (Underworld Exhumed: the
    /// first has no check_around); the modern scheme keeps the first game's crosshair and pointer (the same mechanisms).
    /// The spiral is check_around's walk: from the pointer one step down, then turning, r steps on the r-th leg, 45 places;
    /// a step is one of the original's rows or columns of the view on the screen (its window may be widened, UWClassicWide).
    /// </summary>
    private static UWWorldPicker.Measurement fMeasureAtPointer(Camera pOCamera, float pfRange = UWWorldPicker.Range)
    {
        UWWorldPicker.Measurement lOMeasured = UWWorldPicker.Measure(fPointerRay(pOCamera), pfRange);

        // Only on a wall or the floor (the pick buffer's texture colours): a thing, a door or nothing at all stays as it is.
        if (!UWGameScreenUw2.IsClassicActive || !lOMeasured.HasFrontmost || lOMeasured.Frontmost != null)
            return lOMeasured;

        Rect lOView = pOCamera.pixelRect;

        if (lOView.width <= 0f || lOView.height <= 0f)
            return lOMeasured;

        float lfColumn = lOView.width / (UWClassicLayoutUw2.Frame.ViewWindowWidth + UWClassicWide.Extra);
        float lfRow = lOView.height / UWClassicLayoutUw2.Frame.ViewWindowHeight;
        Vector2 lOAt = UWPointer.Position;
        int liX = 0;
        int liY = 0;
        int liStepX = 0;
        int liStepY = 1;

        for (int liLeg = 1; liLeg <= AroundReach; liLeg++)
        {
            for (int liStep = 0; liStep < liLeg; liStep++)
            {
                liX += liStepX;
                liY += liStepY;

                // The original's rows count down the screen, ours up.
                Vector2 lOPoint = lOAt + new Vector2(liX * lfColumn, -liY * lfRow);

                if (!lOView.Contains(lOPoint))
                    continue;

                UWWorldPicker.Measurement lOAround = UWWorldPicker.Measure(pOCamera.ScreenPointToRay(lOPoint), pfRange);

                if (lOAround.Frontmost != null && lOAround.Frontmost.ObjectData != null)
                    return lOAround;
            }

            // Turn: a step along x becomes one up the other way, one along y becomes one along x.
            if (liStepX != 0)
            {
                liStepY = -liStepX;
                liStepX = 0;
            }
            else
            {
                liStepX = liStepY;
                liStepY = 0;
            }
        }

        return lOMeasured;
    }

    /// <summary>check_around's reach: legs of 1 to 9 steps.</summary>
    private const int AroundReach = 9;

    /// <summary>What a use aims at: the frontmost door or thing under the pointer within DoorReach (pick_3d).</summary>
    private struct UseTarget
    {
        public UWDoor Door;

        public UWEntityInfo Thing;
    }

    /// <summary>The frontmost door or thing along the pointer's ray, measured now. Until G4 part A (2026-11-13) a door
    /// anywhere along the ray came first; now the frontmost wins, so a switch beside a door is the switch.</summary>
    private UseTarget fUseTargetNow()
    {
        // pick_3d finds what the pointer shows at any distance; InPickRange and BlockingTerrain judge it afterwards
        // (fUseAt, UWPlayerReach): "You are unable to use that from here." Until 2026-11-26 the ray ended at DoorReach
        // and nothing was said beyond it (duplication audit G10). A wall or floor of the level ends the search: nothing
        // behind it is used.
        foreach (UWWorldPicker.Hit lOHit in fMeasuredHits(UWWorldPicker.Range))
        {
            UWDoor lODoor = lOHit.Body.GetComponentInParent<UWDoor>();

            if (lODoor != null)
                return new UseTarget { Door = lODoor };

            if (lOHit.Entity != null && lOHit.Entity.ObjectData != null)
                return new UseTarget { Thing = lOHit.Entity };

            if (lOHit.Body.GetComponent<UnderworldRevisited.Build.UWLevelChunk>() != null)
                break;
        }

        return default(UseTarget);
    }

    /// <summary>The Use command and the modern use: the door or thing under the pointer now.</summary>
    private void fToggleDoor(bool pbSayOther)
    {
        fUseAt(fUseTargetNow(), pbSayOther);
    }

    /// <summary>A door used as a click on it would (the smoke run, 2026-11-29): the reach, the lock, the spikes.</summary>
    internal void UseDoor(UWDoor pODoor)
    {
        fUseAt(new UseTarget { Door = pODoor }, true);
    }

    /// <summary>
    /// The door or thing under the pointer to the session's use (UWSessionUse, cleanup plan 2 G-f3e-2: player_3duse's reach
    /// and line, UseObj's dispatch, the use trigger and the thing's spell; pbByHand false for a rule that works a thing
    /// from afar). Nothing under the pointer (a wall, the floor): look_nothing with how 0, "You cannot use that." (per user
    /// 2026-11-22). Until G-f3e-2 the reach, the dispatch (UWWorldUseRulesUw2) and its effects were carried out here.
    /// </summary>
    private void fUseAt(UseTarget pOTarget, bool pbSayOther, bool pbByHand = true)
    {
        UWObject lOObject = pOTarget.Door != null ? pOTarget.Door.Data : pOTarget.Thing != null ? pOTarget.Thing.ObjectData : null;

        if (lOObject == null)
        {
            if (pbSayOther)
            {
                DataImport lOData = mOLoader != null ? mOLoader.UWDataImporter : null;

                UWGameScreenUw2.Say(UWText.Block(lOData, 1, UWTalkRulesUw2.NothingFirstString + NothingUse + 1, string.Empty));
            }

            return;
        }

        UWSessionUse lOUse = UWUseSceneUw2.Use;

        if (lOUse != null)
            lOUse.Use(lOObject, pbByHand);
    }

    /// <summary>UseObj(ThePlayer, thing, 0) for a rule that works a thing in the world from afar (UsePoleOn's switch).</summary>
    public void UseThing(UWEntityInfo pOThing)
    {
        if (pOThing != null)
            fUseAt(new UseTarget { Thing = pOThing }, false, false);
    }

    /// <summary>The look of the session: the first game's picker and look (player_3dlook), the thing in front or the
    /// texture behind nothing; what the light's band does not draw is not there (Interaction.IsWithinSight).</summary>
    private void fLook()
    {
        Camera lOCamera = UWViewpoint.Current;

        if (lOCamera == null || UWAttackUw2.Current == null)
            return;

        UWWorldPicker.Measurement lOMeasured = fMeasureAtPointer(lOCamera);
        bool lbSeen = lOMeasured.HasFrontmost && Interaction.IsInSightBand(
            lOMeasured.FrontmostHit.Point + (lOMeasured.FrontmostHit.Normal * 0.5f));
        UWEntityInfo lOThing = lbSeen ? lOMeasured.Frontmost : null;
        string lsChunk = lbSeen && lOThing == null
            ? Interaction.ChunkDescriptionAt(mOLoader != null ? mOLoader.UWDataImporter : null, lOMeasured.FrontmostHit) : null;

        fLookAt(lOThing, lsChunk);
    }

    /// <summary>player_3dlook on a thing (or a piece of the level): the session's look (UWSessionLook.LookAtWorld since
    /// G-f3e-4a) - the lines, the trap search with Look lit on the command bar or the modern look key (the deliberate look
    /// as in the first game, UWUiSchemePolicy.TrapSearchNeedsLookMode) and its question, the look triggers after the
    /// answer. NO BookLook IN THE WORLD (per user 2026-11-18 against the original: a scroll on the floor says "You see a
    /// ..." and is not read): player_3dlook gives the look its detail only within 0x48 AND for a thing that cannot be
    /// picked up (!releaseable, INTERACT.C:421), and every book and scroll can be.</summary>
    private void fLookAt(UWEntityInfo lOThing, string lsChunk)
    {
        if (UWAttackUw2.Current == null)
            return;

        UWAttackUw2.Current.Look.LookAtTarget(lOThing, lsChunk, mOScreen != null
            && (UWSessionControllerUw2.Current.Command == UWCommandMode.Look || !UWControlScheme.Ui.Policy.TrapSearchNeedsLookMode));
    }
}
