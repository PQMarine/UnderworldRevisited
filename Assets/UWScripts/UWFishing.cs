using UnityEngine;
using UWDataImport.UWData;
using UnderworldRevisited.Build;

/// <summary>
/// The fishing pole (0x12B), used from the pack (per user, 2026-09-18: "Die Angel kann man bei
/// uns noch nicht benutzen"). The cast is the core's since cleanup plan 2 phase G step G-b7
/// (UWFishingRules.Cast, 2026-12-18: the spot 0x0B eighths ahead of the motion core's player, the
/// water, the bite, the fish); here the first game's catch is given (the pointer, else the pack,
/// else the feet) and its line said. The pole is never used up. From the ground it does nothing
/// (the reference returns early).
/// </summary>
public static class UWFishing
{
    public const int FishingPoleObjectId = UWItemUse.FishingPoleObjectId;

    /// <summary>Always true - the pole is used even when there is nothing to fish.</summary>
    public static bool TryFish(UWLevelLoader pOLoader, UWInventory pOInventory, Interaction pOInteraction, int piTrackSkill)
    {
        IUWWorld lOWorld = UWGameSession.Current.World.LevelWorld;

        if (lOWorld == null || pOLoader.CurrentLevel == null)
            return true;

        UWFishingRules.CastOutcome leOutcome = UWFishingRules.Cast(lOWorld, pOInventory != null ? pOInventory.Model : null, piTrackSkill,
            out UWObject lOFish);

        // The pointer, as place_new puts it; else the backpack, else the feet
        // (UWInventoryModel.GiveToPlayer, one behaviour for the four gifts since 2026-10-12;
        // until then a full backpack let the fish get away a second time).
        if (leOutcome == UWFishingRules.CastOutcome.Caught)
            pOInventory.GiveToPlayer(lOFish, false);

        if (pOInteraction != null)
            pOInteraction.AddGeneralMessage(UWFishingRules.GeneralLineUw1(leOutcome));

        return true;
    }
}
