using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// KEYS AND LOCKPICKS IN THE SECOND GAME (UW2 plan G4 part A, 2026-11-13): UseKey (uw2 obj/OBJUSE.C) asks "Use &lt;name&gt;
/// on what?" and waits on the pointer (UseThing, UWPlayerUseOn.Begin); the next click hands the thing to UseKeyOn or
/// UseLockpickOn (obj/USEITEMS.C). The rules are the shared lock rules (UWLockRules.ToggleWithKey, PickLockSecondGame),
/// the lock found as the first game finds it (UWDoor.ResolveLockTarget in the world, UWLockRules.FindLoadedLock carried).
/// An unlock sets off the thing's unlock triggers (checkTrap 0xB) before the line, as checkLock does.
/// </summary>
public static class UWLockUseUw2
{
    /// <summary>play_effect_here(0x13) on a picked lock.</summary>
    private const int PickedSound = 0x13;

    /// <summary>UseKey from the inventory: the line and the waiting pointer (UWPlayerUseOn.Begin). False for anything but
    /// a key or the lockpick.</summary>
    public static bool Begin(UWObject pOItem, UWPlayerUseOn.FromEnum peFrom)
    {
        if (!UWCarriedUseRulesUw2.IsKeyOrLockpick(pOItem))
            return false;

        UWPlayerUseOn.Current.Begin(pOItem, peFrom);

        return true;
    }

    /// <summary>The click's target for a waiting key or lockpick (the use-on mode's row, UWUseSeatUw2): UseLockpickOn
    /// or UseKeyOn.</summary>
    public static void ActOn(UWObject pOItem, UWObject pOTarget, UWEntityInfo pOEntity, bool pbCarried, UWInventoryModel pOInventory)
    {
        if (pOItem.ID == UWObjectMechanics.LockpickObjectId)
            fPick(pOItem, pOTarget, pOEntity, pbCarried, pOInventory);
        else
            fKey(pOItem, pOTarget, pOEntity, pbCarried);
    }

    /// <summary>The lock of the thing: a door's, or the lock object in a thing's chain (world or carried).</summary>
    private static void fResolve(UWObject pOTarget, UWEntityInfo pOEntity, bool pbCarried, out UWLockState pODoorLock,
        out UWObject pOContainerLock, out UWDoor pODoor)
    {
        pODoorLock = null;
        pODoor = null;

        if (pbCarried || pOEntity == null)
        {
            pOContainerLock = UWLockRules.FindLoadedLock(pOTarget);

            return;
        }

        UWLevelLoader lOLoader = UWScene.LevelLoader;

        UWDoor.ResolveLockTarget(pOEntity, lOLoader != null ? lOLoader.CurrentLevel : null, out pODoorLock, out pOContainerLock);
        pODoor = pOEntity.GetComponentInParent<UWDoor>();
    }

    /// <summary>UseKeyOn: checkLock with the key's owner, game_sprint(result + 2).</summary>
    private static void fKey(UWObject pOKey, UWObject pOTarget, UWEntityInfo pOEntity, bool pbCarried)
    {
        UWAttackUw2 lOAttack = UWAttackUw2.Current;

        if (lOAttack == null || pOTarget == null)
            return;

        fResolve(pOTarget, pOEntity, pbCarried, out UWLockState lODoorLock, out UWObject lOContainerLock, out UWDoor lODoor);

        bool lbOpen = lODoor != null ? !lODoor.IsClosed : UWLockRules.IsOpenForKey(pOTarget);
        int liMessage = UWLockRules.ToggleWithKey(lODoorLock, lOContainerLock != null ? pOTarget : null, lOContainerLock, lbOpen, pOKey);

        if (liMessage < 0)
            return;

        if (liMessage == UWLockRules.FirstKeyMessage + (int)UWLockRules.Outcome.Unlocked)
            fUnlockTriggers(pOTarget);

        lOAttack.AddGeneralMessage(liMessage);
    }

    /// <summary>UseLockpickOn: Picklock + 1 against the lock, a fumble breaks the pick unless Dexterity saves it.</summary>
    private static void fPick(UWObject pOPick, UWObject pOTarget, UWEntityInfo pOEntity, bool pbCarried, UWInventoryModel pOInventory)
    {
        UWAttackUw2 lOAttack = UWAttackUw2.Current;
        UWPlayerVitals lOVitals = UWSessionPlayer.CurrentVitals;

        if (lOAttack == null || pOTarget == null || lOVitals == null)
            return;

        fResolve(pOTarget, pOEntity, pbCarried, out UWLockState lODoorLock, out UWObject lOContainerLock, out UWDoor _);

        UWLockRules.PickResult lOResult = UWLockRulesUw2.PickLock(lODoorLock, lOContainerLock != null ? pOTarget : null,
            lOContainerLock, lOVitals.GetSkill(UWPlayerData.Skill.Picklock), lOVitals.Dexterity);

        if (lOResult.Unlocked)
        {
            fUnlockTriggers(pOTarget);
            UWAudioService.PlayEffect(PickedSound);
        }

        // using_punt(ObjectActing, 1, 1): the broken pick is used up, one off a stack.
        if (lOResult.Broke && pOInventory != null)
        {
            if (UWStackRules.TryTakeOne(pOPick))
                pOInventory.NotifyChanged();
            else
                pOInventory.RemoveItem(pOPick);
        }

        lOAttack.AddGeneralMessage(lOResult.MessageIndex);
    }

    /// <summary>The automatic key used: the lock rule as UseKeyOn's (UWLockRules.ToggleWithKey, the unlock triggers), its
    /// line left to the caller, which names the key. True when the door came unlocked.</summary>
    public static bool UnlockDoorWithKey(UWObject pOKey, UWDoor pODoor)
    {
        if (pOKey == null || pODoor == null)
            return false;

        int liMessage = UWLockRules.ToggleWithKey(pODoor.LockState, null, null, !pODoor.IsClosed, pOKey);

        if (liMessage != UWLockRules.FirstKeyMessage + (int)UWLockRules.Outcome.Unlocked)
            return false;

        if (pODoor.Data != null)
            fUnlockTriggers(pODoor.Data);

        return true;
    }

    /// <summary>checkLock's checkTrap(who, door, 0xB) on an unlock.</summary>
    private static void fUnlockTriggers(UWObject pOTarget)
    {
        UWTriggerSystem.SetOff(UWTriggerKind.Unlock, pOTarget, UWScene.LevelLoader);
    }
}
