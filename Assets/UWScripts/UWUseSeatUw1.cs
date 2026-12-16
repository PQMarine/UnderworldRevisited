using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// The first game's seat of the player's use controller (UWPlayerUse; cleanup plan 2 phase E2, E7c, 2026-12-10): its
/// lines go to Interaction's scroll, the automatic key unlocks as UseKeyOn's state change, the door's tail is its a_use
/// trigger, the theft UWWorldPickup's with the knights; E7e: a destroyed thing's use triggers from its chain, the
/// anvil's picture before the repair, the minutes onto the game clock. AND OF THE USE-ON MODE (UWPlayerUseOn, E7d): the classic
/// pointer is the item drag's icon, the modern scheme's bag windows show the thing instead; a thing in the world is
/// Interaction's pick and reach, and the rows are UWItemTargetUse's over UWItemTargetRules.
/// </summary>
public sealed class UWUseSeatUw1 : IUWUseSeat, IUWUseOnSeat
{
    public void Say(string psLine)
    {
        if (UWScene.Interaction != null)
            UWScene.Interaction.AddMessage(psLine);
    }

    public UWInventoryModel Inventory => UWScene.Inventory != null ? UWScene.Inventory.Model : null;

    public bool UnlockWithKey(UWObject pOKey, UWDoor pODoor)
    {
        pODoor.Unlock();

        return true;
    }

    public string LockedFallbackKey => "msg.door.locked";

    public void AfterLockedLine(UWDoor pODoor)
    {
    }

    /// <summary>
    /// A DOOR DOES NOT SWALLOW ITS a_use trigger. The reference calls the trigger unconditionally after the door handling
    /// (use.cs). Of 216 reachable doors in the whole game exactly one has an a_use trigger in its chain - the talking door
    /// on level 6, tile 4/2 (see UWObjectMechanics.DoTrapConversationAction).
    /// </summary>
    public void AfterDoorUse(UWObject pODoor)
    {
        UWTriggerSystem.TryFireSwitch(pODoor, UWScene.LevelLoader);
    }

    /// <summary>player_grabbed, the core's for both games (UWTheftRules, E9a); the lines to the first game's scroll.</summary>
    public void ReportGrabbed(UWObject pOItem)
    {
        Interaction lOInteraction = UWScene.Interaction;

        UWTheftRules.ThingGrabbed(UWScene.World, pOItem, lOInteraction != null ? new System.Action<string>(lOInteraction.AddMessage) : null);
    }

    // ------------------------------------------------- Spill and dump, the light, repair (E7e)

    /// <summary>The use triggers in the destroyed thing's chain, in order.</summary>
    public void FireDestroyedUseTriggers(UWEntityInfo pOEntity)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWObject lOThing = pOEntity.ObjectData;

        if (lOLoader == null || lOLoader.CurrentLevel == null)
            return;

        lOThing.EnsureContentsLoaded(lOLoader.CurrentLevel.Masterlist);

        foreach (UWObject lOTrigger in UWSpillRules.UseTriggers(lOThing.Contents))
            UWTriggerSystem.FireTraps(lOTrigger, lOThing, lOLoader, UWScene.Interaction);
    }

    public void AfterDump(int piOwner)
    {
    }

    public void AfterLit()
    {
    }

    public bool IsAsking => UWScene.Interaction != null && UWScene.Interaction.IsAskingYesNo;

    public void AskYesNo(string psQuestion, System.Action<bool> pOAnswered)
    {
        if (UWScene.Interaction != null)
            UWScene.Interaction.AskYesNo(psQuestion, pOAnswered);
    }

    /// <summary>CS404, the anvil (UW.EXE PlayCutscene 0x104).</summary>
    private const int RepairCutscene = 0x104;

    /// <summary>
    /// THE ANVIL SEQUENCE before the attempt: UW.EXE ItemRepair_ovr107_1754 calls PlayCutscene(0x104) - CS404, played
    /// inside the view window - and only then rolls (ovr107_163C) and prints the result. Its control file holds nothing
    /// but four "chime" commands at frames 4, 13, 22 and 31, the hammer strokes, and the end at 36; UWIntroPlayer plays
    /// that sound for the command already. The player locks input while it runs. Without a player or without the files
    /// the attempt follows at once.
    /// </summary>
    public void ShowAnvil(System.Action pOThen)
    {
        UWIntroPlayer lOPlayer = UWScene.IntroPlayer;

        if (lOPlayer == null)
        {
            pOThen();

            return;
        }

        lOPlayer.PlayCutscene(RepairCutscene, pOThen);
    }

    public void PassMinutes(int piMinutes)
    {
        if (UWSessionPlayer.CurrentVitals != null)
            UWSessionPlayer.CurrentVitals.AdvanceClockMinutes(piMinutes);
    }

    /// <summary>The first game's disarm (UWTrapDisarming.Disarm; Interaction.fDisarmTrap until E7f): its line, and a
    /// critical failure sets the trap off on the thing's tile.</summary>
    public void DisarmTrap(UWObject pOThing, int piSkill)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        Interaction lOInteraction = UWScene.Interaction;

        if (lOLoader == null || lOLoader.CurrentLevel == null || lOInteraction == null)
            return;

        UWTrapDisarming.Result lOResult = UWTrapDisarming.Disarm(pOThing, lOLoader.CurrentLevel, piSkill, lOLoader.UWDataImporter);

        if (!string.IsNullOrEmpty(lOResult.Message))
            lOInteraction.AddMessage(lOResult.Message);

        if (lOResult.TrapToFire != null)
            UWTriggerSystem.SetOffDisarmableTrap(lOResult.TrapToFire, lOResult.TriggerToFire, pOThing,
                pOThing.TileX, pOThing.TileY, lOLoader, lOInteraction);
    }

    // ------------------------------------------------- The use-on mode (IUWUseOnSeat)

    public DataImport Data => UWScene.Interaction != null ? UWScene.Interaction.GameData : null;

    /// <summary>The scheme without the inventory on the frame is the modern one: its bag windows show the thing.</summary>
    public UWModernBags BagsForUse => UWControlScheme.Ui.Policy.InventoryOnFrame ? null : UWModernBags.Instance;

    public void HoldOnPointer(UWObject pOItem)
    {
        if (UWScene.ItemDrag != null)
            UWScene.ItemDrag.HoldUseIcon(pOItem);
    }

    public void ReleasePointer()
    {
        if (UWScene.ItemDrag != null)
            UWScene.ItemDrag.ReleaseUseIcon();
    }

    /// <summary>The anvil and the oil flask act only on a carried thing (UseAnvilOn and UseOilOn return at once without
    /// one); a click in the view ends their mode and nothing else.</summary>
    public bool TakesWorldTarget(UWObject pOItem)
    {
        return !UWItemTargetRules.TakesCarriedTarget(pOItem.ID);
    }

    public UWEntityInfo TargetAt(Vector2 pOScreenPoint, UWObject pOItem)
    {
        return UWScene.Interaction != null ? UWScene.Interaction.TryGetEntityAt(pOScreenPoint, pOItem) : null;
    }

    public UWEntityInfo TargetAtCrosshair(UWObject pOItem)
    {
        return UWScene.Interaction != null ? UWScene.Interaction.TryGetEntityAtCrosshair(pOItem) : null;
    }

    public bool IsPole(UWObject pOItem)
    {
        return pOItem != null && pOItem.ID == UWObjectMechanics.PoleObjectId;
    }

    /// <summary>
    /// THE REFUSAL IS THE TARGET MODE'S "You cannot reach that." (mous_in_3d, UnderworldExhumed INTERACT.C: game_sprint
    /// 0x5E, as for a target spell); until 2026-10-13 ours printed the plain use's "You are unable to use that from here."
    /// (reference audit, finding of the fix agents).
    /// </summary>
    public void SayCannotReach()
    {
        if (UWScene.Interaction != null)
            UWScene.Interaction.AddGeneralMessage(UWReachRules.CannotReachMessage);
    }

    public void OnWorld(UWObject pOItem, UWEntityInfo pOTarget)
    {
        UWItemTargetUse.OnWorld(UWScene.Interaction, pOItem, pOTarget);
    }

    /// <summary>The pole alone stays after a carried target (UWItemTargetRules.KeepsUseMode, 2026-10-15).</summary>
    public bool KeepsOnCarried(UWObject pOItem)
    {
        return UWItemTargetRules.KeepsUseMode(UWItemTargetRules.OnTarget(pOItem, UWItemTargetRules.TargetSort.Carried));
    }

    public void OnCarried(UWObject pOItem, UWObject pOTarget)
    {
        UWItemTargetUse.OnCarried(UWScene.Interaction, pOItem, pOTarget);
    }
}
