using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE SECOND GAME'S CLASS 0x12 THINGS ON THE UNITY SIDE (G4 rest part 2, 2026-11-16): leeches, the instruments, the
/// fishing pole, the oil flask and the rock hammer used from the pack (UseMagic, uw2 obj/USEITEMS.C:934). The rules and
/// lines are UWToolRulesUw2's; the second halves of the tools that ask for a target are the core's since G-f3e-3b
/// (UWUseOn.ActOnUw2). Here the begins, the instruments, the fishing and the pack.
/// </summary>
public static class UWToolUseUw2
{
    /// <summary>
    /// UseUtil in the world (how 0): the anvil and the pole ask for their target there too, the anvil standing where it
    /// is and the clicked thing in the pack repaired (uses part 2, 2026-11-18). False for anything else.
    /// </summary>
    public static bool UseInWorld(UWObject pOItem, DataImport pOData, UWInventoryModel pOInventory)
    {
        if (pOItem == null || (pOItem.ID != UWToolRulesUw2.Anvil && pOItem.ID != UWToolRulesUw2.Pole))
            return false;

        // From the world: the modern scheme's bag use mode opens the bags and frees the pointer for it (UWPlayerUseOn.Begin).
        Use(pOItem, pOData, pOInventory, null, UWPlayerUseOn.FromEnum.World);

        return true;
    }

    /// <summary>UseMagic from the pack. pOHost carries the instrument player; peFrom says where a thing that asks for
    /// its target is used from (UWPlayerUseOn.FromEnum).</summary>
    public static void Use(UWObject pOItem, DataImport pOData, UWInventoryModel pOInventory, GameObject pOHost,
        UWPlayerUseOn.FromEnum peFrom = UWPlayerUseOn.FromEnum.Carried)
    {
        switch (pOItem.ID)
        {
            case UWToolRulesUw2.Leeches:
                fLeeches(pOItem, pOData, pOInventory);
                break;

            case UWToolRulesUw2.Mandolin:
            case UWToolRulesUw2.Flute:
                UWInstrumentPlayer.BeginSecondGame(pOHost, pOItem, piLine => fSay(pOData, piLine));
                break;

            case UWToolRulesUw2.FishingPole:
                fFish(pOData, pOInventory);
                break;

            // UseThing: "Use <name> on what?" and the waiting pointer; the click's target comes back to ActOn. The
            // anvil repairs a carried thing, the pole works a switch out of reach (UseUtil, uses part 2).
            case UWToolRulesUw2.OilFlask:
            case UWToolRulesUw2.RockHammer:
            case UWToolRulesUw2.Anvil:
            case UWToolRulesUw2.Pole:
                UWPlayerUseOn.Current.Begin(pOItem, peFrom);
                break;

            // UseUnique (part 3): the stoppered bottle, the horn, the key gems.
            case UWToolRulesUw2.StopperedBottle:
                fSay(pOData, UWToolRulesUw2.StopperString);
                break;

            case UWToolRulesUw2.Horn:
                if (UWToolRulesUw2.HornSounds(UWPlayerStore.CurrentFileUw2))
                    UWInstrumentPlayer.BeginSecondGame(pOHost, UWToolRulesUw2.HornInstrument, piLine => fSay(pOData, piLine), UWToolRulesUw2.HornPlayedString);
                else
                    fSay(pOData, UWToolRulesUw2.HornFailsString);
                break;

            default:
                if (UWToolRulesUw2.IsKeyGem(pOItem.ID) || UWToolRulesUw2.IsBones(pOItem.ID))
                    UWPlayerUseOn.Current.Begin(pOItem, peFrom);
                break;
        }
    }

    private static void fSay(DataImport pOData, int piLine)
    {
        UWGameScreenUw2.Say(UWText.Block(pOData, 1, piLine, string.Empty));
    }

    /// <summary>
    /// The carried things whose target stands in the world: a key or a lockpick (a door's or a chest's lock), the rock
    /// hammer (a boulder), the pole (a switch), the bones (a gravestone). The modern action bar applies them to the
    /// crosshair's target at once (UWPlayerUseOn.FromEnum.Crosshair). The oil flask and the anvil work on carried things and the key
    /// gems on the large blackrock gem; they still ask, with the bags opened.
    /// </summary>
    public static bool TargetsWorld(UWObject pOItem)
    {
        return pOItem != null && (UWToolRulesUw2.IsKeyOrLockpick(pOItem) || pOItem.ID == UWToolRulesUw2.RockHammer
            || pOItem.ID == UWToolRulesUw2.Pole || UWToolRulesUw2.IsBones(pOItem.ID));
    }

    /// <summary>Leeches: the line when poisoned, the poison gone, backfire(2), used up.</summary>
    private static void fLeeches(UWObject pOItem, DataImport pOData, UWInventoryModel pOInventory)
    {
        UWPlayerPolicyUw2 lOPlayer = UWPlayerPolicyUw2.Current;

        if (lOPlayer == null || lOPlayer.Vitals == null)
            return;

        if (lOPlayer.Vitals.Poison > 0)
            fSay(pOData, UWToolRulesUw2.LeechesString);

        lOPlayer.Vitals.CurePoison();
        UWDamagePipeline.Apply(lOPlayer.Vitals, UWDamageRequest.Leeches());
        lOPlayer.WriteToRecord();
        UWCarriedUseUw2.UseUp(pOItem, pOInventory);
    }

    /// <summary>
    /// go_fish (UWFishingRules.Cast, the core's since phase G step G-b7): the water 0x0B eighths ahead of the motion core's
    /// player, the bite by the Track skill (one roll of 0 to 4 at most (Track + 7) / 8), the fish if it can be carried,
    /// onto the empty pointer (place_new; with the pointer busy the fish is lost, as there). The pole stays.
    /// </summary>
    private static void fFish(DataImport pOData, UWInventoryModel pOInventory)
    {
        UWPlayerPolicyUw2 lOPlayer = UWPlayerPolicyUw2.Current;
        IUWWorld lOWorld = UWGameSession.Current.World.LevelWorld;

        if (lOWorld == null || lOPlayer == null || lOPlayer.Vitals == null || pOInventory == null)
            return;

        UWFishingRules.CastOutcome leOutcome = UWFishingRules.Cast(lOWorld, pOInventory, lOPlayer.Vitals.GetSkill(UWPlayerData.Skill.Track),
            out UWObject lOFish);

        fSay(pOData, UWFishingRules.LineUw2(leOutcome));

        if (leOutcome == UWFishingRules.CastOutcome.Caught && pOInventory.CursorItem == null)
            pOInventory.PickUpToCursor(lOFish);
    }
}
