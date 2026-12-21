using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// THE FIRST GAME'S SEAT AT THE PLAYER'S CAST (cleanup plan 2 phase E2 step E6c, 2026-12-10; UWSpellHost's own parts
/// until then): the Void and the anti-magic tile, no paralysis, the cast's lines to Interaction's message scroll, the
/// HUD's rune icons and shelf, Roaming Sight without a spell on UWCharacter, the bullfrog and the look trigger through
/// UWTriggerSystem. The cast itself is UWPlayerSpellHost.
/// </summary>
public sealed class UWCastSeatUw1 : IUWCastSeat
{
    /// <summary>The Void's level and the tile's no-magic bit (UWEndgameRules.IsMagicBlocked).</summary>
    public bool IsMagicBlockedAt(UWLevelLoader pOLoader, UWTilePos pOTile)
    {
        return UWEndgameRules.IsMagicBlocked(pOLoader.CurrentLevel, pOLoader.CurrentLevelIndex, pOTile);
    }

    public bool CanAct => true;

    /// <summary>The guards UWHudRunes' casts had: Interaction, UWCharacter and the data there.</summary>
    public bool IsReady => UWScene.Interaction != null && UWScene.Character != null && UWScene.LevelLoader != null
        && UWScene.LevelLoader.UWDataImporter != null;

    public bool InAnotherInputMode => UWScene.GameUi != null && UWScene.GameUi.Runes.InAnotherInputMode;

    /// <summary>The cast's lines go to Interaction, silent without one.</summary>
    public IUWPresentation PresentationOf(UWWorld pOWorld)
    {
        return UWPresentation.For(pOWorld, UWScene.Interaction);
    }

    public void RefreshSpellIcons()
    {
        if (UWScene.GameUi != null)
            UWScene.GameUi.Runes.RefreshSpellIcons();
    }

    /// <summary>The view leaves without the spell: the one start (UWRoamingSight.Start, one player host H3), its component
    /// on UWCharacter as the spell's own.</summary>
    public void BeginRoamingSightWithoutSpell()
    {
        UWCharacter lOCharacter = UWScene.Character;

        if (lOCharacter != null)
            UWRoamingSight.Start(lOCharacter.gameObject, true, null);
    }

    public void ClearInventoryAndShelf()
    {
        if (UWScene.Inventory != null)
            UWScene.Inventory.ClearAll();

        // A thing waiting for what it is used on is gone with the rest.
        UWPlayerUseOn.Current.Cancel();

        // The shelf is the session's (G-b1): emptied whether or not a HUD draws it.
        if (UWSessionPlayer.Current != null)
            UWSessionPlayer.Current.RuneShelf.Clear();

        if (UWScene.GameUi != null)
            UWScene.GameUi.Runes.RedrawRuneShelf();
    }

    public void FireBullfrog(int piMode)
    {
        UWTriggerSystem.FireBullfrog(piMode);
    }

    /// <summary>sp_true_sight: UWTrapRules.TryFireLookTriggerInChain (cleanup plan 2, G12).</summary>
    public bool FireLookTrigger(UWObject pOObject, int piSearchSkill)
    {
        return UWTriggerSystem.SetOff(UWTriggerKind.RevealLook, pOObject, UWTrapRules.Setter.Player, piSearchSkill);
    }

    public void MovePlayer(int piLevel, UWTilePos pOTile)
    {
    }
}
