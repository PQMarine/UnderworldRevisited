using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// The Unity side of a conversation: what UWConversationSession and UWConversationTrade ask
/// for through IUWConversationHost, read from the components of the scene - UWCharacter for
/// the player, UWLevelLoader for the world, UWInventory for the backpack, Interaction for
/// the look descriptions and UWConversationController for the look text. Created per
/// conversation by UWConversationController; the components are looked up once when first needed.
///
/// THE WORLD (cleanup step 3.6, 2026-10-17): the level, its number, gronk_door's door, the
/// objects place_object puts down, the drops at the end of a barter, remove_talker and the
/// inventory are the world's (UWWorld), which the rules ask themselves; this host keeps the
/// player's numbers and the two text services. Per conversation: the long-lived world keeps
/// none of its state.
/// </summary>
public sealed class UWConversationHost : IUWConversationHost
{
    private UWCharacter mOCharacter;

    private Interaction mOInteraction;

    private UWConversationController mOScreen;

    private bool mbLookedUp;

    private void fLookUp()
    {
        if (mbLookedUp)
            return;

        mbLookedUp = true;

        mOCharacter = UWScene.Character;
        mOInteraction = UWScene.Interaction;
        mOScreen = UWScene.ConversationController;

    }

    /// <summary>The session's core world (cleanup plan 2 G-f4b, D152; the scene's world on the loader's object, looked up
    /// with the rest, from cleanup step 3.1 until then). Null without a level.</summary>
    public IUWWorld World => UWGameSession.Current.World.LevelWorld;


    private UWCharacter fCharacter
    {
        get
        {
            fLookUp();
            return mOCharacter;
        }
    }


    // ------------------------------------------------- The player

    public bool HasPlayer => fCharacter != null;

    public int PlayerHunger => fCharacter != null ? UWSessionPlayer.CurrentVitals.Hunger : 0;

    public int PlayerHitPoints => fCharacter != null ? UWSessionPlayer.CurrentVitals.CurrentHP : 0;

    public int PlayerMaxHitPoints => fCharacter != null ? UWSessionPlayer.CurrentVitals.MaxHP : 0;

    /// <summary>Mana ROUNDED TO THE NEAREST, as the flasks show it - the spell host rounds down
    /// (IUWSpellHost.PlayerMana); two conventions on purpose, kept apart by cleanup step 3.1
    /// (2026-10-17).</summary>
    public int PlayerMana => fCharacter != null ? UWSessionPlayer.CurrentVitals.CurrentMana : 0;

    public int PlayerAttack => fCharacter != null ? UWSessionPlayer.CurrentVitals.Attack : 0;

    public int PlayerStrength => fCharacter != null ? UWSessionPlayer.CurrentVitals.Strength : 0;

    public int PlayerDexterity => fCharacter != null ? UWSessionPlayer.CurrentVitals.Dexterity : 0;

    public int PlayerLevel => fCharacter != null ? UWSessionPlayer.CurrentVitals.Level : 0;

    public int PlayerClock => fCharacter != null ? UWSessionPlayer.CurrentVitals.ClockValue : 0;

    public int PlayerPoison => fCharacter != null ? UWSessionPlayer.CurrentVitals.Poison : 0;

    public int GetPlayerSkill(UWPlayerData.Skill peSkill)
    {
        return fCharacter != null ? UWSessionPlayer.CurrentVitals.GetSkill(peSkill) : 0;
    }

    public int GetPlayerSkillByNumber(int piSkillNumber)
    {
        return fCharacter != null ? UWSessionPlayer.CurrentVitals.GetSkillByNumber(piSkillNumber) : 0;
    }

    public void SetPlayerSkillByNumber(int piSkillNumber, int piValue)
    {
        if (fCharacter != null)
            UWSessionPlayer.CurrentVitals.SetSkillByNumber(piSkillNumber, piValue);
    }

    public bool TryIncreasePlayerSkill(int piSkillNumber)
    {
        return fCharacter != null && UWSessionPlayer.CurrentVitals.TryIncreaseSkill(piSkillNumber);
    }

    /// <summary>The second game's; the first game's conversations never spend a point this way.</summary>
    public bool AdvancePlayerSkillByPoint(int piWhich)
    {
        return false;
    }

    public void ApplyConversationValues(int piHunger, int piHitPoints, int piMana, int piPoison)
    {
        if (fCharacter != null)
            UWSessionPlayer.CurrentVitals.ApplyConversationValues(piHunger, piHitPoints, piMana, piPoison);
    }

    public void ChangeExperience(int piAmount, int piDungeonLevel)
    {
        if (fCharacter != null)
            UWSessionPlayer.CurrentVitals.ChangeExperience(piAmount, piDungeonLevel);
    }

    // ------------------------------------------------- Text

    public string DescribeItem(UWObject pOItem, int piDetail = UWItemDescriptions.DetailFromLoreCheck)
    {
        fLookUp();

        return mOInteraction != null && pOItem != null ? mOInteraction.DescribeInventoryItem(pOItem, piDetail) : null;
    }

    public bool ShowLookText(string psText)
    {
        fLookUp();

        if (mOScreen == null)
            return false;

        mOScreen.ShowLookText(psText);

        return true;
    }
}
