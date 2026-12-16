using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE HELP'S DIFFERENCES BETWEEN THE GAMES (cleanup plan 2 phase F step F-f4): what the stats, mantras/teachers and map
/// tabs asked the game for, one member per difference, from the game's front end (IUWGameFrontEnd.Help). The stats and
/// map tabs ask the running world's (UWFrontEnd.OfWorld), the mantras tab the stored character's (OfCharacter), as
/// before.
/// </summary>
public interface IUWHelpGame
{
    /// <summary>The condition line under the name (hungry, tired and the like).</summary>
    string ConditionLine(DataImport pOData, UWPlayerVitals pOVitals);

    /// <summary>Whether the unspent skill points head the skill list (the second game's panel: uw2 ui/STATS.C sp_skill)
    /// or stand among the hidden values (the first game keeps them hidden).</summary>
    bool SkillPointsInSkillList { get; }

    /// <summary>The note under the skill points: spent at a shrine in the first game, by a trainer in the second.</summary>
    string SkillPointsNoteId { get; }

    /// <summary>Whether the levels stop when the experience passes the cap while it grows on (the second game's
    /// player_get_exp); the first game stops the experience itself.</summary>
    bool LevelsStopAtExperienceCap { get; }

    /// <summary>Whether the dragon skin boots are the game's (0x2F is the second game's swamp boots, which nothing
    /// reads).</summary>
    bool HasDragonSkinBoots { get; }

    /// <summary>The inventory the worn magic and the load are read from, null before it runs.</summary>
    UWInventoryModel Inventory();

    /// <summary>The name, the class and the load's limit.</summary>
    UWPlayerData Character(DataImport pOData);

    /// <summary>Whether the map tab shows the game's own map (UWHelpMapUw2).</summary>
    bool OwnMap { get; }

    /// <summary>The title of the skills tab: the mantras, or the teachers.</summary>
    string SkillTabTitleId { get; }

    /// <summary>Whether the skills tab lists the teachers (the second game has no shrines).</summary>
    bool ShowsTeachers { get; }

    /// <summary>Whether the lizardmen's words Murgo mimed are the game's (UWLizardWords, the first game's only).</summary>
    bool HasLizardWords { get; }
}

/// <summary>The first game's help (UWHelpStatsTab, UWHelpMantrasTab, UWHelpMapTab).</summary>
public sealed class UWHelpGameUw1 : IUWHelpGame
{
    public string ConditionLine(DataImport pOData, UWPlayerVitals pOVitals)
    {
        return UWStatusReport.GetConditionLine(pOData, pOVitals.Hunger, pOVitals.Fatigue);
    }

    public bool SkillPointsInSkillList => false;

    public string SkillPointsNoteId => "help.stats.skill_points_note";

    public bool LevelsStopAtExperienceCap => false;

    public bool HasDragonSkinBoots => true;

    public UWInventoryModel Inventory()
    {
        UWGameUI lOUi = UWScene.GameUi;

        return lOUi != null && lOUi.mOInventory != null ? lOUi.mOInventory.Model : null;
    }

    public UWPlayerData Character(DataImport pOData)
    {
        return pOData.Session.PlayerState.Record.CharacterUw1;
    }

    public bool OwnMap => false;

    public string SkillTabTitleId => "help.tab.mantras";

    public bool ShowsTeachers => false;

    public bool HasLizardWords => true;
}

/// <summary>The second game's help.</summary>
public sealed class UWHelpGameUw2 : IUWHelpGame
{
    public string ConditionLine(DataImport pOData, UWPlayerVitals pOVitals)
    {
        return UWStatusReportUw2.ConditionLine(pOData, UWPlayerStore.CurrentFileUw2);
    }

    public bool SkillPointsInSkillList => true;

    public string SkillPointsNoteId => "help.stats.skill_points_note_uw2";

    public bool LevelsStopAtExperienceCap => true;

    public bool HasDragonSkinBoots => false;

    public UWInventoryModel Inventory()
    {
        return UWSessionControllerUw2.Current.Inventory;
    }

    /// <summary>The second game's come from its record, once for a save (the store's character, phase E step
    /// E3e).</summary>
    public UWPlayerData Character(DataImport pOData)
    {
        return UWGameSession.Current.PlayerState.Record.Character;
    }

    public bool OwnMap => true;

    public string SkillTabTitleId => "help.tab.teachers";

    public bool ShowsTeachers => true;

    public bool HasLizardWords => false;
}
