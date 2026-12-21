using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

/// <summary>
/// THE FIRST GAME'S SEAT AT THE ATTACK (cleanup plan 2 phase E2 step E5d, 2026-12-09; UWPlayerAttackInput until then, out
/// of Interaction since cleanup step 5.14): the weapon button by the scheme - the right one in the original, the left one
/// or the pad's trigger in the modern scheme -, where its press went down, the pointer in the classic view window, the
/// screens that hold the attack (the mantra, a window of the modern scheme, a page waiting; the caller stops it for a
/// conversation, a prompt and a window picture: HoldsWeapon). The weapon in hand following the equipment is the session's
/// since cleanup plan 2 G-f4c-2 (UWGameSession.StepWeaponInHand). The attack itself is the session's (UWSessionAttack,
/// cleanup plan 2 G-f3d-2), for both games.
/// </summary>
public sealed class UWAttackSeatUw1 : IUWAttackSeat
{
    private readonly Interaction mOInteraction;

    public UWAttackSeatUw1(Interaction pOInteraction)
    {
        mOInteraction = pOInteraction;
    }

    private UWGameUI fUi()
    {
        return mOInteraction.GameUi;
    }

    /// <summary>The button that charges and releases the weapon: the right one in the original,
    /// the left one in the modern scheme - or the gamepad's right trigger (ModernAttack).</summary>
    public InputAction AttackButton()
    {
        return UWControlScheme.Ui.Policy.RightButtonAttacks ? mOInteraction.Input.Interact : mOInteraction.Input.ModernAttack;
    }

    /// <summary>
    /// A CONVERSATION STOPS THE WEAPON (UWCharacter's weapon stage until G-f3d-2). In the original the conversation is a
    /// modal loop and the game loop stands still meanwhile: a combat mode toggled from the weapon hand during the
    /// conversation (see UWItemDrag) draws the weapon only once the conversation has ended, the same for sheathing and
    /// for a strike (per user on the original, 2026-09-18). THE OTHER MODAL SCREENS STOP IT TOO (cleanup plan 2, G8,
    /// 2026-11-27): the swing's frames and its blow are jobs of the original's main loop (uw1 ui/PANELS.C:336-379
    /// adjust_weapon, ui/INTERACT.C:225 player_attack, game/UWEDIT.C:119), which stands still under the map, a yes/no
    /// question or a window picture; paging and the options hold the clock already. Until then a blow released before M
    /// landed behind the map.
    /// </summary>
    public bool HoldsWeapon
    {
        get
        {
            if (UWConversationController.IsAnyOpen)
                return true;

            UWControlScheme lOScheme = UWScene.ControlScheme;
            UWGameUI lOUi = UWScene.GameUi;

            return (lOScheme != null && lOScheme.IsUIModalOpen)
                || mOInteraction.IsAskingYesNo
                || (lOUi != null && lOUi.Pictures != null && lOUi.Pictures.IsWindowPictureVisible);
        }
    }

    /// <summary>The first game's hand reads the session player's drawn weapon; it has no fight command.</summary>
    public bool FightCommand => false;

    public bool IsModal => false;

    /// <summary>The mantra, a window of the modern scheme (the world input blocked), a page waiting: player_attack does
    /// not run, and afterwards the button as it is then decides.</summary>
    public bool HoldsAttack
    {
        get
        {
            UWControlScheme lOScheme = mOInteraction.ControlScheme;

            return mOInteraction.IsChanting || (lOScheme != null && lOScheme.IsWorldInputBlocked) || mOInteraction.IsWaitingForPage;
        }
    }

    public bool IsBusy => false;

    /// <summary>
    /// What the attack button did (cleanup plan 2 phase E2, E5-0, D34), from AttackButton and the scheme. WHERE THE BUTTON
    /// WENT DOWN decides for the whole time it is held (per user on the original, 2026-09-19): a press over the UI never
    /// charges the weapon, not even while the button stays down and the weapon becomes ready. THE WEAPON BUTTON: the right
    /// one in the original, the left one in the modern scheme (concept per user, 2026-10-03), where the right button looks.
    /// </summary>
    public UWAttackFrameInput ReadDevices()
    {
        InputAction lOButton = AttackButton();
        UWAttackFrameInput lOFrame = new UWAttackFrameInput
        {
            WentDown = lOButton.WasPressedThisFrame(),
            Held = lOButton.IsPressed(),
            WentUp = lOButton.WasReleasedThisFrame(),
            PointerAimsAtWorld = UWControlScheme.Ui.PressAimsAtWorld(false),
            PointerInWorld = mOInteraction.MouseInWorld()
        };

        if (lOFrame.WentDown)
        {
            // While the gamepad's pointer drives, its trigger is the left mouse button
            // (the PadPointer context, UWInput.PadPointerTakes): the strike goes where the pointer is,
            // as with the mouse.
            lOFrame.FromPad = UWGamepad.IsFromGamepad(lOButton) && !UWInput.PadPointerTakes(lOButton);

            // In the classic view window; the modern scheme: on the world, not on a window of its
            // UI (a drag from a bag onto the world must not strike) - IUWUiScheme.PressAimsAtWorld.
            lOFrame.AimsAtWorld = UWControlScheme.Ui.PressAimsAtWorld(lOFrame.FromPad);
        }

        return lOFrame;
    }

    /// <summary>The pointer's height in the classic view window, 0 the bottom (the middle without the interface).</summary>
    public float UpInView(Vector2 pOPointer)
    {
        UWGameUI lOUi = fUi();

        return lOUi != null ? lOUi.ClassicScreen.GetVerticalFractionInGameArea(pOPointer) : 0.5f;
    }

    /// <summary>The pointer across the classic view window, 0 the left: THE COLUMN COUNTS TOO (by the user's decision of
    /// 2026-10-12 to follow the original, combat C6).</summary>
    public float AcrossInView(Vector2 pOPointer)
    {
        UWGameUI lOUi = fUi();

        return lOUi != null ? lOUi.ClassicScreen.GetHorizontalFractionInGameArea(pOPointer) : 0.5f;
    }

    /// <summary>Not the press that pages a long text (cleanup plan 2, U2, 2026-11-27: in combat mode the right click
    /// through [MORE] started a swing once the last page came).</summary>
    public bool PressFree(in UWAttackFrameInput pOFrame)
    {
        return !mOInteraction.IsPagingPress;
    }

    /// <summary>
    /// IN COMBAT MODE THE WEAPON BUTTON IS THE WEAPON AND NOTHING ELSE (per user, 2026-09-18), and no striking while
    /// sheathing or drawing (the attack waits for the ready hand, per user 2026-08-30). Not while a held button drives
    /// the cursor (UWPlayerInput.ConsumesRightClick); the mouse's pointer in the world (a detached camera's held button
    /// once struck with the weapon animation), the pad's wherever.
    /// </summary>
    public bool CanBegin(in UWAttackFrameInput pOFrame)
    {
        return mOInteraction.IsCombatModeActive && !UWPlayerInput.ConsumesRightClick()
            && (mOInteraction.AttackState.FromPad || pOFrame.PointerInWorld);
    }

    /// <summary>The button came up: the pointer's world gesture ends with it.</summary>
    public void OnLetGo()
    {
        mOInteraction.CancelWorldPointer();
    }
}
