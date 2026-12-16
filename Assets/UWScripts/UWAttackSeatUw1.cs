using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

/// <summary>
/// THE FIRST GAME'S SEAT AT THE ATTACK (cleanup plan 2 phase E2 step E5d, 2026-12-09; UWPlayerAttackInput until then, out
/// of Interaction since cleanup step 5.14): the weapon button by the scheme - the right one in the original, the left one
/// or the pad's trigger in the modern scheme -, where its press went down, the pointer in the classic view window, the
/// screens that hold the attack (the mantra, a window of the modern scheme, a page waiting; the caller stops it for a
/// conversation, a prompt and a window picture), and the weapon in hand following the equipment. The attack itself is
/// UWPlayerAttackHost, for both games.
/// </summary>
public sealed class UWAttackSeatUw1 : IUWAttackSeat
{
    private readonly Interaction mOInteraction;

    private readonly UWPlayerMissiles mOMissiles;

    public UWAttackSeatUw1(Interaction pOInteraction, UWPlayerMissiles pOMissiles)
    {
        mOInteraction = pOInteraction;
        mOMissiles = pOMissiles;
    }

    private UWDataImport.DataImport fData()
    {
        return mOInteraction.GameData;
    }

    private UWCharacter fCharacter()
    {
        return mOInteraction.Character;
    }

    private UWInventory fInventory()
    {
        return mOInteraction.Inventory;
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

    public void OnBegin(bool pbFireMode, bool pbRefused)
    {
    }

    public void BeforeStrike()
    {
    }

    /// <summary>The button came up: the pointer's world gesture ends with it.</summary>
    public void OnLetGo()
    {
        mOInteraction.CancelWorldPointer();
    }

    /// <summary>
    /// The weapon in hand follows the equipment, in Interaction's frame before its modal gates. This is checked
    /// continuously because the weapon can be changed in the original even in the middle of combat mode - then first the
    /// old one is sheathed and then the new one drawn (see UWWeaponSwing.SetWeaponType). The call is cheap: it only does
    /// something when the weapon has actually changed.
    /// </summary>
    public void UpdateWeaponInHand()
    {
        if (mOInteraction.IsCombatModeActive)
            fUpdateWeaponType();
    }

    /// <summary>
    /// Takes the weapon from the main hand into the display. Called every frame while
    /// combat mode is active, because the weapon can be changed in the middle of combat
    /// mode (see UpdateWeaponInHand and UWWeaponSwing.SetWeaponType); it only does something when the
    /// weapon has actually changed.
    ///
    /// Which animation belongs to which weapon is given by the SkillType field of the
    /// melee table - the same source as for the skill.
    /// </summary>
    private void fUpdateWeaponType()
    {
        UWCharacter lOCharacter = fCharacter();
        UWInventory lOInventory = fInventory();
        UWDataImport.DataImport lOData = fData();

        if (lOCharacter == null || lOData == null)
            return;

        UWObject lOWeapon = lOInventory == null ? null : lOInventory.GetEquipped(lOInventory.MainHandSlot);
        int liWeaponId = lOWeapon == null ? UWCombat.FistObjectId : lOWeapon.ID;

        // WITH BOW OR SLING NOTHING IS VISIBLE - see UWWeaponSwing.HasRangedWeapon.
        int liAmmunitionId;

        // What was in view a moment ago decides whether the change needs the two motions -
        // see UWWeaponSwing.SetWeaponType. With a bow in hand nothing was.
        bool lbNothingWasVisible = lOCharacter.Weapon.HasRangedWeapon;

        lOCharacter.Weapon.HasRangedWeapon = mOMissiles.TryGetAmmunitionId(liWeaponId, out liAmmunitionId);

        if (lOCharacter.Weapon.HasRangedWeapon)
            return;

        UWObjectClassProperties.MeleeWeapon lOMelee;
        WeaponTypes leType = WeaponTypes.RightHandFist;

        if (lOData.ObjectClassProperties.TryGetMeleeWeapon(liWeaponId, out lOMelee))
            leType = UWCombat.GetWeaponTypeForWeapon(lOMelee, lOInventory != null && lOInventory.IsLeftHanded);
        else if (lOInventory != null && lOInventory.IsLeftHanded)
            leType = WeaponTypes.LeftHandFist;

        // AN EMPTY HAND IS THE FIST, not whatever was held before. Without this the weapon
        // type simply kept its last value, which is how an axe could turn up in a hand that
        // held none (per user, 2026-09-20).
        lOCharacter.Weapon.SetWeaponType(leType, lbNothingWasVisible);
    }
}
