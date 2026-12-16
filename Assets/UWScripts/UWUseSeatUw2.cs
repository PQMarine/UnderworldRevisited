using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// The second game's seat of the player's use controller (UWPlayerUse; cleanup plan 2 phase E2, E7c, 2026-12-10): its
/// lines go to the second game's scroll, the automatic key through its lock rule with the unlock triggers, the locked
/// door rattles, the door's tail is UseObj's checkTrap with mode 4 and checkSpell, the theft player_grabbed (UWTheftRules since E9a); E7e: a
/// destroyed thing's checkTrap, the bad deed after a dump, the light's sound, pass_time after a repair.
/// AND OF THE USE-ON MODE (UWPlayerUseOn, E7d): the classic pointer's picture is the screen's (UWGameScreenUw2 reads
/// UWPlayerUseOn.PointerItem), the modern scheme's bag windows show the thing instead; a thing in the world is the
/// picker's spell target (mous_in_3d's case 2), and the rows are UWLockUseUw2's and
/// UWToolUseUw2's (ActOn).
/// </summary>
public sealed class UWUseSeatUw2 : IUWUseSeat, IUWUseOnSeat
{
    /// <summary>The rattle of a locked door (UseRect's minor 0, play_effect(0x2D)).</summary>
    private const int LockedDoorSound = 0x2D;

    public void Say(string psLine)
    {
        UWGameScreenUw2.Say(psLine);
    }

    public UWInventoryModel Inventory => UWSessionControllerUw2.Current.Inventory;

    public bool UnlockWithKey(UWObject pOKey, UWDoor pODoor)
    {
        return UWLockUseUw2.UnlockDoorWithKey(pOKey, pODoor);
    }

    public string LockedFallbackKey => "hud.uw2.door_locked";

    public void AfterLockedLine(UWDoor pODoor)
    {
        UWAudioService.PlayEffect(LockedDoorSound);
    }

    /// <summary>UseObj's checkTrap with mode 4 after the use, locked or not (G3 part H4), and its checkSpell (G20), as
    /// UWWorldViewUw2.fAfterUse runs them for every other handler.</summary>
    public void AfterDoorUse(UWObject pODoor)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        UWTriggerSystem.SetOff(UWTriggerKind.Use, pODoor, lOLoader);

        if (UWGameScreenUw2.Current != null && lOLoader != null && lOLoader.CurrentLevel != null)
            UWCarriedSpellRulesUw2.CheckSpellInWorld(pODoor, lOLoader.CurrentLevel.Masterlist, UWPlayerCasting.OnPlayer);
    }

    /// <summary>player_grabbed, the core's for both games (UWTheftRules, E9a); the lines to the second game's scroll.</summary>
    public void ReportGrabbed(UWObject pOItem)
    {
        UWTheftRules.ThingGrabbed(UWScene.World, pOItem, UWGameScreenUw2.Say);
    }

    // ------------------------------------------------- Spill and dump, the light, repair (E7e)

    public void FireDestroyedUseTriggers(UWEntityInfo pOEntity)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (lOLoader == null)
            return;

        UWTilePos lOTile = lOLoader.WorldPositionToTile(pOEntity.transform.position);

        UWTriggerSystem.SetOff(UWTriggerKind.Use, pOEntity.ObjectData, lOLoader, UWTrapRules.Setter.Player, 0, lOTile.X, lOTile.Y);
    }

    public void AfterDump(int piOwner)
    {
        UWTheftRules.PlayerDidBad(UWScene.World, piOwner, UWGameScreenUw2.Say);
    }

    public void AfterLit()
    {
        UWAudioService.PlayEffect(UWObjectVariantUw2.LightSound);
    }

    public bool IsAsking => UWGameScreenUw2.IsAskingYesNo;

    public void AskYesNo(string psQuestion, System.Action<bool> pOAnswered)
    {
        if (UWGameScreenUw2.Current != null)
            UWGameScreenUw2.Current.AskYesNo(psQuestion, pOAnswered);
    }

    public void ShowAnvil(System.Action pOThen)
    {
        pOThen();
    }

    /// <summary>pass_time(time * 60): the record first (the day clock is read from it), the vitals take the new clock,
    /// the schedules catch up - as the jail's night (UWDeathUw2).</summary>
    public void PassMinutes(int piMinutes)
    {
        UWVitalsUw2 lOPlayer = UWVitalsUw2.Current;
        UWPlayerFile lOFile = UWPlayerStore.CurrentFileUw2;

        if (lOPlayer == null || lOPlayer.Vitals == null || lOFile == null || piMinutes <= 0)
            return;

        lOPlayer.WriteToRecord();
        UWDeathRulesUw2.PassTime(lOFile, piMinutes * 60);
        lOPlayer.Vitals.TakeClock(UWPlayerRecordUw2.GameClock(lOFile));
        UWScheduleHostUw2.RunAll();
    }

    /// <summary>The second game's RemoveTrap (UWTrapRulesUw2.RemoveTrap through UWTriggerSystem.RemoveTrapUw2): its lines
    /// in the scroll, a fumbled one sets the trigger off.</summary>
    public void DisarmTrap(UWObject pOThing, int piSkill)
    {
        UWTriggerSystem.RemoveTrapUw2(pOThing, piSkill, UWScene.LevelLoader);
    }

    // ------------------------------------------------- The use-on mode (IUWUseOnSeat)

    public DataImport Data => UWScene.LevelLoader != null ? UWScene.LevelLoader.UWDataImporter : null;

    /// <summary>THE MODERN SCHEME WAITS AS THE FIRST GAME DOES (the modern interface's part U4b, per user 2026-11-23 at
    /// test list 182: a key kept waiting after the right button): the bag windows hold the thing.</summary>
    public UWModernBags BagsForUse => UWGameScreenUw2.IsModernScheme && UWModernUi.Session != null
        && UWModernUi.Session.Has(UWModernPartEnum.Bags) ? UWModernBags.Instance : null;

    /// <summary>The screen draws its pointer from UWPlayerUseOn.PointerItem every frame (force_mouse_cursor(item)).</summary>
    public void HoldOnPointer(UWObject pOItem)
    {
    }

    public void ReleasePointer()
    {
    }

    /// <summary>Unlike a target spell the mode ends with any click in the view (mous_in_3d's case 2 clears it when
    /// CursorObjPtr is set), and every thing that waits looks at what was clicked.</summary>
    public bool TakesWorldTarget(UWObject pOItem)
    {
        return true;
    }

    /// <summary>The thing under the pointer (UWWorldPicker's spell target, the pickable thing first).</summary>
    public UWEntityInfo TargetAt(Vector2 pOScreenPoint, UWObject pOItem)
    {
        if (UWAttackUw2.Current == null)
            return null;

        Camera lOCamera = UWViewpoint.Current;

        return fWithRecord(UWWorldPicker.Measure(lOCamera != null ? lOCamera.ScreenPointToRay(pOScreenPoint)
            : UWAttackUw2.Current.InteractionRay()).SpellTarget);
    }

    public UWEntityInfo TargetAtCrosshair(UWObject pOItem)
    {
        return UWAttackUw2.Current != null
            ? fWithRecord(UWWorldPicker.Measure(UWAttackUw2.Current.InteractionRay()).SpellTarget) : null;
    }

    private static UWEntityInfo fWithRecord(UWEntityInfo pOTarget)
    {
        return pOTarget != null && pOTarget.ObjectData != null ? pOTarget : null;
    }

    /// <summary>UsingPole (UseUtil, uses part 2): the pole waiting for its switch reaches twice as far.</summary>
    public bool IsPole(UWObject pOItem)
    {
        return pOItem != null && pOItem.ID == UWToolRulesUw2.Pole;
    }

    public void SayCannotReach()
    {
        if (UWAttackUw2.Current != null)
            UWAttackUw2.Current.AddGeneralMessage(UWAttackUw2.CannotReachString);
    }

    public void OnWorld(UWObject pOItem, UWEntityInfo pOTarget)
    {
        fActOn(pOItem, pOTarget.ObjectData, pOTarget, false);
    }

    /// <summary>No thing keeps the mode on this game.</summary>
    public bool KeepsOnCarried(UWObject pOItem)
    {
        return false;
    }

    public void OnCarried(UWObject pOItem, UWObject pOTarget)
    {
        fActOn(pOItem, pOTarget, null, true);
    }

    /// <summary>ObjectActor: the thing's second half on its target - the thing, its node in the world (null when
    /// carried) and whether it is carried.</summary>
    private void fActOn(UWObject pOItem, UWObject pOTarget, UWEntityInfo pOEntity, bool pbCarried)
    {
        if (UWCarriedUseRulesUw2.IsKeyOrLockpick(pOItem))
            UWLockUseUw2.ActOn(pOItem, pOTarget, pOEntity, pbCarried, Inventory);
        else
            UWToolUseUw2.ActOn(pOItem, pOTarget, pOEntity, pbCarried, Data, Inventory);
    }
}
