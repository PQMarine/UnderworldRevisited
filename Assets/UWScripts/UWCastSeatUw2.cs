using UWDataImport.UWData;

/// <summary>
/// THE SECOND GAME'S SEAT AT THE PLAYER'S CAST (cleanup plan 2 phase E2 step E6c, 2026-12-10; UWSpellHostUw2's own parts
/// until then): the tile's anti-magic bit alone, paralysis, the cast's lines to the night scroll (UWSleepUw2.ScrollOf),
/// the record write and the screen's runes, Roaming Sight through UWVitalsUw2, the screen's inventory and shelf, the look
/// trigger through UseTriggerUw2, do_teleport. The cast itself is UWPlayerSpellHost, the way to it UWPlayerCasting.
/// </summary>
public sealed class UWCastSeatUw2 : IUWCastSeat
{
    /// <summary>anti_magic_p: the tile's bit alone, the second game has no void without magic (SPELLS.C:89).</summary>
    public bool IsMagicBlockedAt(UWLevelLoader pOLoader, UWTilePos pOTile)
    {
        return pOLoader.CurrentLevel != null && UWEndgameRules.IsAntiMagicTile(pOLoader.CurrentLevel, pOTile);
    }

    /// <summary>The tym rune's paralysis: no rune cast begins (RUNES.C:174).</summary>
    public bool CanAct => !UWSessionPlayer.CurrentParalysedUw2;

    /// <summary>The guards UWGameScreenUw2's casts had: the vitals, the world and the night (UWSleepUw2) there.</summary>
    public bool IsReady => UWPlayerPolicyUw2.Current != null && UWPlayerPolicyUw2.Current.Vitals != null
        && UWWorld.Of(UWScene.LevelLoader) != null && UWSleepUw2.Current != null;

    public bool InAnotherInputMode => UWGameScreenUw2.Current != null && UWGameScreenUw2.Current.IsInAnotherInputMode;

    public IUWPresentation PresentationOf(UWWorld pOWorld)
    {
        return UWSleepUw2.ScrollOf(pOWorld);
    }

    public void RefreshSpellIcons()
    {
        if (UWPlayerPolicyUw2.Current != null)
            UWPlayerPolicyUw2.Current.WriteToRecord();

        if (UWGameScreenUw2.Current != null)
            UWGameScreenUw2.Current.ShowRuneState();
    }

    /// <summary>Roaming Sight with all slots taken: the view leaves all the same (UWExtraSpellRulesUw2).</summary>
    public void BeginRoamingSightWithoutSpell()
    {
        if (UWPlayerPolicyUw2.Current != null)
            UWVitalsUw2.BeginRoamingSightWithoutSpell();
    }

    /// <summary>FreePlayerInv and the weight (the model's ClearAll sets the running load to 0), clear_shelf.</summary>
    public void ClearInventoryAndShelf()
    {
        UWGameScreenUw2 lOScreen = UWGameScreenUw2.Current;

        if (lOScreen == null)
            return;

        if (UWSessionControllerUw2.Current.Inventory != null)
            UWSessionControllerUw2.Current.Inventory.ClearAll();

        // A thing waiting for what it is used on is gone with the rest.
        UWPlayerUseOn.Current.Cancel();

        UWSessionControllerUw2.Current.ClearShelf();
    }

    public void FireBullfrog(int piMode)
    {
    }

    /// <summary>sp_true_sight (uw2 SPELLS2.C:439): the first look trigger (0x1A3) in the thing's chain goes off with mode 5
    /// as by the player, his Search raised to piSearchSkill for the call (G3 part H4).</summary>
    public bool FireLookTrigger(UWObject pOObject, int piSearchSkill)
    {
        // Through the one entry (D50, E9b): UWTrapRulesUw2.RevealLook.
        return UWTriggerSystem.SetOff(UWTriggerKind.RevealLook, pOObject, UWTrapRules.Setter.Player, piSearchSkill);
    }

    /// <summary>do_teleport for a spell (Portal, Gate Travel): on the same level only with room at the target, the move
    /// faded (UWLevelLoader.Travel).</summary>
    public void MovePlayer(int piLevel, UWTilePos pOTile)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (lOLoader != null)
            lOLoader.Travel(UWTravelTarget.Faded(piLevel, pOTile.X, pOTile.Y));
    }
}
