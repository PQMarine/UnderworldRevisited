using System.Collections.Generic;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE SECOND GAME'S CLASS 0x12 THINGS ON THE UNITY SIDE (G4 rest part 2, 2026-11-16): leeches, the instruments, the
/// fishing pole, the oil flask and the rock hammer used from the pack (UseMagic, uw2 obj/USEITEMS.C:934). The rules and
/// lines are UWToolRulesUw2's; here the pointer, the pack and the pieces in the world.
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
    /// The click's target for a waiting tool (the use-on mode's row, UWUseSeatUw2; ObjectActor): UseOilOn, the rock
    /// hammer, UseAnvilOn, UsePoleOn, the key gems and the bones. Until E7d each begin handed its own closure to the wait.
    /// </summary>
    public static void ActOn(UWObject pOItem, UWObject pOTarget, UWEntityInfo pOEntity, bool pbCarried, DataImport pOData,
        UWInventoryModel pOInventory)
    {
        switch (pOItem.ID)
        {
            case UWToolRulesUw2.OilFlask:
                fOil(pOItem, pOTarget, pbCarried, pOData, pOInventory);
                break;

            case UWToolRulesUw2.RockHammer:
                fRockHammer(pOTarget, pOEntity, pbCarried, pOData);
                break;

            // UseAnvilOn: a carried thing only (repair_item, both games' UWPlayerUse.Repair).
            case UWToolRulesUw2.Anvil:
                if (pbCarried)
                    UWPlayerUse.Current.Repair(pOTarget);

                break;

            case UWToolRulesUw2.Pole:
                fPole(pOTarget, pOEntity, pOData);
                break;

            default:
                if (UWToolRulesUw2.IsKeyGem(pOItem.ID))
                    fKeyGem(pOItem, pOTarget, pbCarried, pOData, pOInventory);
                else if (UWToolRulesUw2.IsBones(pOItem.ID))
                    fBones(pOItem, pOTarget, pOData, pOInventory);
                break;
        }
    }

    /// <summary>
    /// The carried things whose target stands in the world: a key or a lockpick (a door's or a chest's lock), the rock
    /// hammer (a boulder), the pole (a switch), the bones (a gravestone). The modern action bar applies them to the
    /// crosshair's target at once (UWPlayerUseOn.FromEnum.Crosshair). The oil flask and the anvil work on carried things and the key
    /// gems on the large blackrock gem; they still ask, with the bags opened.
    /// </summary>
    public static bool TargetsWorld(UWObject pOItem)
    {
        return pOItem != null && (UWCarriedUseRulesUw2.IsKeyOrLockpick(pOItem) || pOItem.ID == UWToolRulesUw2.RockHammer
            || pOItem.ID == UWToolRulesUw2.Pole || UWToolRulesUw2.IsBones(pOItem.ID));
    }

    /// <summary>One of the pack's things used up (using_punt): one off a stack, else the thing.</summary>
    public static void UseUp(UWObject pOItem, UWInventoryModel pOInventory)
    {
        if (pOInventory == null)
            return;

        if (!UWStackRules.TryTakeOne(pOItem))
            pOInventory.RemoveItem(pOItem);

        pOInventory.NotifyChanged();
    }

    /// <summary>Leeches: the line when poisoned, the poison gone, backfire(2), used up.</summary>
    private static void fLeeches(UWObject pOItem, DataImport pOData, UWInventoryModel pOInventory)
    {
        UWVitalsUw2 lOPlayer = UWVitalsUw2.Current;

        if (lOPlayer == null || lOPlayer.Vitals == null)
            return;

        if (lOPlayer.Vitals.Poison > 0)
            fSay(pOData, UWToolRulesUw2.LeechesString);

        lOPlayer.Vitals.CurePoison();
        UWDamagePipeline.Apply(lOPlayer.Vitals, UWDamageRequest.Leeches());
        lOPlayer.WriteToRecord();
        UseUp(pOItem, pOInventory);
    }

    /// <summary>
    /// go_fish: the water 11 eighths ahead (UWFishing.CanFishAhead), the bite by the Track skill (one roll of 0 to 4 at
    /// most (Track + 7) / 8), the fish if it can be carried, onto the empty pointer (place_new; with the pointer busy
    /// the fish is lost, as there). The pole stays.
    /// </summary>
    private static void fFish(DataImport pOData, UWInventoryModel pOInventory)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWVitalsUw2 lOPlayer = UWVitalsUw2.Current;
        Transform lOViewer = Camera.main != null ? Camera.main.transform : null;

        if (lOLoader == null || lOPlayer == null || lOPlayer.Vitals == null || pOInventory == null)
            return;

        if (!UWFishing.CanFishAhead(lOLoader, lOViewer))
        {
            fSay(pOData, UWToolRulesUw2.FishNotThereString);

            return;
        }

        if (!UWGameSession.Current.Game.Traps.Bites(lOPlayer.Vitals.GetSkill(UWPlayerData.Skill.Track)))
        {
            fSay(pOData, UWToolRulesUw2.FishNoLuckString);

            return;
        }

        UWObject lOFish = UWFishing.CreateFish(lOLoader);

        if (lOFish == null || !pOInventory.CanCarry(lOFish))
        {
            fSay(pOData, UWToolRulesUw2.FishGetsAwayString);

            return;
        }

        fSay(pOData, UWToolRulesUw2.FishCaughtString);

        if (pOInventory.CursorItem == null)
            pOInventory.PickUpToCursor(lOFish);
    }

    /// <summary>UseOilOn: a carried thing only; one taken off a stack onto the pointer before it changes.</summary>
    private static void fOil(UWObject pOFlask, UWObject pOTarget, bool pbCarried, DataImport pOData, UWInventoryModel pOInventory)
    {
        if (pOTarget == null || !pbCarried || pOInventory == null)
            return;

        UWToolRulesUw2.OilResult lOResult = UWToolRulesUw2.Oil(pOTarget.ID, pOTarget.Quality);
        UWObject lOChanged = pOTarget;

        if (lOResult.Changes && UWStackRules.IsStack(pOTarget) && pOInventory.CursorItem == null)
        {
            lOChanged = pOTarget.CloneWithQuantity(1);
            UWStackRules.TryTakeOne(pOTarget);
            pOInventory.PickUpToCursor(lOChanged);
        }

        fSay(pOData, lOResult.Message);

        if (lOResult.FlaskUsed)
            UseUp(pOFlask, pOInventory);

        if (!lOResult.Changes)
            return;

        lOChanged.ID = (ushort)lOResult.NewId;
        lOChanged.Quality = (ushort)lOResult.NewQuality;
        UWObjectAppearance.Apply(lOChanged, pOData.Textures, null);
        pOInventory.NotifyChanged();
    }

    /// <summary>UseBonesOn: on a gravestone the bones find their rest and are used up, on anything else no effect.</summary>
    private static void fBones(UWObject pOBones, UWObject pOTarget, DataImport pOData, UWInventoryModel pOInventory)
    {
        int liLine = UWToolRulesUw2.BonesOn(pOTarget != null ? pOTarget.ID : 0, out bool lbUsedUp);

        fSay(pOData, liLine);

        if (lbUsedUp)
            UseUp(pOBones, pOInventory);
    }

    /// <summary>UsePoleOn: a switch is worked as a use in the world (UseObj with how 0), with its line; anything else
    /// cannot be.</summary>
    private static void fPole(UWObject pOTarget, UWEntityInfo pOEntity, DataImport pOData)
    {
        if (pOTarget == null || pOEntity == null || !UWToolRulesUw2.IsSwitch(pOTarget.ID) || UWWorldViewUw2.Current == null)
        {
            fSay(pOData, UWToolRulesUw2.PoleCannotString);

            return;
        }

        fSay(pOData, UWToolRulesUw2.PoleTriggersString);
        UWWorldViewUw2.Current.UseThing(pOEntity);
    }

    /// <summary>UseKeyGem: a treated key gem on the large blackrock gem fuses with its lines and sounds and is used up.</summary>
    private static void fKeyGem(UWObject pOKeyGem, UWObject pOTarget, bool pbCarried, DataImport pOData, UWInventoryModel pOInventory)
    {
        UWToolRulesUw2.KeyGemResult lOResult = UWToolRulesUw2.UseKeyGem(pOKeyGem, pOTarget != null ? pOTarget.ID : 0, pbCarried,
            UWPlayerStore.CurrentFileUw2);

        // do_sfx(4, ...): the tremor, before the lines (per user, 2026-11-16: the view did not shake).
        if (lOResult.Fused)
        {
            UWScreenShake lOShake = UWScreenShake.Ensure();

            if (lOShake != null)
                lOShake.Shake(UWScreenShake.LargeChannel, lOResult.ShakeRounds);
        }

        foreach (int liLine in lOResult.Lines)
            fSay(pOData, liLine);

        if (!lOResult.Fused)
            return;

        UWAudioService.PlayEffect(UWToolRulesUw2.KeyGemSound, UWToolRulesUw2.KeyGemSoundVolume);
        UWAudioService.PlayEffect(lOResult.AllUsed ? UWToolRulesUw2.KeyGemAllSound : UWToolRulesUw2.KeyGemAfterSound,
            UWToolRulesUw2.KeyGemAfterSoundVolume);
        UseUp(pOKeyGem, pOInventory);
    }

    /// <summary>UseRockHammerOn: a boulder in the world breaks; the boulder goes first, the new pieces around its spot.</summary>
    private static void fRockHammer(UWObject pOTarget, UWEntityInfo pOEntity, bool pbCarried, DataImport pOData)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (pOTarget == null || pbCarried || pOEntity == null || lOLoader == null)
            return;

        List<UWToolRulesUw2.RockPiece> lOPieces = UWToolRulesUw2.BreakRock(pOTarget.ID, out bool lbBroken);

        if (!lbBroken)
        {
            fSay(pOData, UWToolRulesUw2.NoEffectString);

            return;
        }

        fSay(pOData, UWToolRulesUw2.RockBreaksString);

        UWTilePos lOTile = new UWTilePos(pOTarget.TileX, pOTarget.TileY);
        Vector3 lOSpot = pOEntity.transform.position;
        int liZ = pOTarget.ZPos;

        lOLoader.RemoveObjectFromWorld(pOTarget);

        foreach (UWToolRulesUw2.RockPiece lOPiece in lOPieces)
        {
            UWObject lORock = UWObjectFactory.Create(lOPiece.ObjectId, pOData, lOPiece.Quantity > 0 ? lOPiece.Quantity : UWObjectFactory.Unset);

            if (lORock == null)
                break;

            lORock.WasSpawned = true;
            lOLoader.SpawnScatteredAround(lORock, lOSpot, UWToolRulesUw2.PieceRange, lOTile, pbFitsLikeCanPlace: true, piZ: liZ);
        }
    }
}
