using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// THE FIRST GAME'S SEAT AT THE WAITING SPELL (cleanup plan 2 phase E2 step E6b, 2026-12-10; UWPendingSpell's own Unity
/// side until then): the click by the scheme (IUWUiScheme.TryGetSpellTargetPoint - the classic right button in the view
/// window, the left one keeps walking; the modern left button under the free pointer or through the crosshair, not on a
/// window), the classic aim from the pointer in the view window (InitPlayerProjectilesValues), the use reach without the
/// terrain test (D37, until E7), and the class 11 and class 7 handlers. The waiting spell itself is UWPendingSpell.
/// </summary>
public sealed class UWSpellSeatUw1 : IUWSpellSeat
{
    /// <summary>"There is not enough room to release that spell." (string block 1).</summary>
    private const int NoRoomForSpellMessage = 256;

    /// <summary>Message when a class 7 spell hits nothing: string block 1, our 272, "The spell has no discernable effect."
    /// (UW.EXE DoorAndTrapSpells_seg038_3307_1560 prints it as 0x10F; until 2026-09-14 ours printed 143, "You cannot repair
    /// that.").</summary>
    private const int NothingHappensMessage = UWStringIds.SpellNoEffectMessage;

    private readonly Interaction mOInteraction;

    public UWSpellSeatUw1(Interaction pOInteraction)
    {
        mOInteraction = pOInteraction;
    }

    /// <summary>Interaction does not tick the waiting spell while its screens hold the world.</summary>
    public bool IsBusy => false;

    public bool TryReadClick(out Ray pORay)
    {
        pORay = default(Ray);

        bool lbRightButton = UWMouseButtons.PressedFree(mOInteraction.Input.Interact);

        if (!lbRightButton && !UWMouseButtons.LeftPressed)
            return false;

        if (!UWControlScheme.Ui.TryGetSpellTargetPoint(lbRightButton, UWMouseButtons.LeftPressed, out Vector2 lOAt))
            return false;

        pORay = Camera.main != null ? Camera.main.ScreenPointToRay(lOAt) : mOInteraction.InteractionRay();

        return true;
    }

    public bool AimIsLocked => !UWControlScheme.Ui.IsPointerUnlocked;

    /// <summary>The original's aim from the pointer in the view window in the classic scheme (InitPlayerProjectilesValues);
    /// the modern scheme along the click's ray, a wand's along the view.</summary>
    public void AimMissile(Ray? pOAim, int piSpeedByte, out int piHeading, out int piPitch)
    {
        UWGameUI lOUi = mOInteraction.GameUi;

        if (UWControlScheme.Ui.Policy.AimSource == UWAimSource.PointerInView && lOUi != null)
        {
            UWPlayerThrow.GetPointerInView(lOUi, UWPointer.Position, out int liX, out int liY);
            UWPlayerThrow.GetMissileAim(liX, liY, out piHeading, out piPitch);

            return;
        }

        Ray lORay = pOAim ?? mOInteraction.InteractionRay();

        UWMissiles.AimFromDirection(lORay.direction, piSpeedByte, out piHeading, out piPitch);
    }

    public IUWMissileHost Shooter => mOInteraction;

    public int NoRoomString => NoRoomForSpellMessage;

    public int CannotReachString => UWMiscSpellRules.TargetOutOfReachMessage;

    public bool Accepts(UWEntityInfo pOTarget)
    {
        return true;
    }

    /// <summary>
    /// Class 11 (UWMiscSpell) on a thing in the world or carried; class 7 (UWTargetSpellRules) on a creature in the world, "The
    /// spell has no discernable effect." when it missed. A carried thing takes class 11 alone: any other waiting spell is
    /// used up on it without a word (per user 2026-09-10: no message on a miss in the inventory).
    /// </summary>
    public void CastOnTarget(int piMinor, int piMajor, int piHeldMana, IUWSpellHost pIHost, UWObject pOTarget,
        UWEntityInfo pOEntity, bool pbCarried)
    {
        if (pbCarried)
        {
            if (piMajor == UWMiscSpell.MajorClass)
                UWMiscSpell.CastOnItem(piMinor, pOTarget, mOInteraction);

            return;
        }

        if (piMajor == UWMiscSpell.MajorClass)
            UWMiscSpell.CastOnTarget(piMinor, pOEntity, mOInteraction, mOInteraction.LevelLoader);
        else if (fCastOnCreature(piMinor, pIHost, pOEntity) == UWTargetSpellRules.Result.Missed)
            mOInteraction.AddGeneralMessage(NothingHappensMessage);
    }

    /// <summary>Class 7 on the clicked thing: a creature by its index through the world (UWTargetSpellRules.Cast, the
    /// core's since G-b1); anything else is missed.</summary>
    private static UWTargetSpellRules.Result fCastOnCreature(int piMinor, IUWSpellHost pIHost, UWEntityInfo pOEntity)
    {
        UWObject lOObject = pOEntity != null ? pOEntity.ObjectData : null;
        IUWWorld lIWorld = pIHost != null ? pIHost.World : null;

        if (lOObject == null || lIWorld == null || UWObjectIds.Major(lOObject.ID) != UWObjectIds.CreatureMajorClass)
            return UWTargetSpellRules.Result.Missed;

        return lIWorld.CastTargetSpellOnCreature(UWWorldCreatures.IndexOf(lIWorld, lOObject), piMinor);
    }
}
