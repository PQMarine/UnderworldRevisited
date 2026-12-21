using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;
using UnderworldRevisited;

/// <summary>
/// A GAME'S FRONT END ON THE UNITY SIDE (cleanup plan 2 phase F step F-f, D77/D78): what one game brings to the shared
/// scene - its start (the menu or the session), and with the next steps its main menu's part, its title and ending and
/// the help's differences. One per game (UWFrontEndUw1, UWFrontEndUw2), chosen by the game this start builds
/// (UWFrontEnd.Current).
/// </summary>
public interface IUWGameFrontEnd
{
    /// <summary>The game this front end is.</summary>
    UWGame Game { get; }

    /// <summary>The game's own start after its files are in place (UWLevelLoader.Start): true when it took the start
    /// (its menu or its session is up), false when the loader's path goes on.</summary>
    bool TryStart(UWLevelLoader pOLoader, bool pbStartGame);

    /// <summary>Whether its opening (the logos and the title) plays once a run only (F-f3; the second game's: the original
    /// shows them at program start, and its session loads through a scene restart - UWSplashSequence).</summary>
    bool OpeningOncePerRun { get; }

    /// <summary>The music from the first logo, where the game has it (the first game's Introduction theme,
    /// UWSplashSequence.Run).</summary>
    void StartOpeningMusic();

    /// <summary>Whether its animated title repeats and is ended after the title's time (the first game's); the second
    /// game's ends by itself.</summary>
    bool TitleRepeats { get; }

    /// <summary>Whether the introduction follows the title at program start (the second game's without a save,
    /// real_start's do_intro_scene(1)). Asked only at program start: it may look for saves on disk.</summary>
    bool PlaysIntroductionAfterTitle();

    /// <summary>Whether its cutscenes have a player of their own (the second game's, UWIntroPlayer.fPlayUw2).</summary>
    bool OwnCutscenePlayer { get; }

    /// <summary>Whether its main menu comes up after the opening (the first game's: black covers the step); the second
    /// game's stands behind the opening already.</summary>
    bool MenuFollowsOpening { get; }

    /// <summary>The numbers on the victory's second picture (UWVictoryScreens.DrawStats or DrawStatsUw2).</summary>
    void DrawVictoryStats(UWVictoryScreens pOScreens);

    /// <summary>The help's differences (F-f4, UWHelpGame).</summary>
    IUWHelpGame Help { get; }

    /// <summary>The world's own components on the level loader's object: the first game's creature driver (UWCritterDriver),
    /// death at the silver tree (UWDeath) and the Ethereal Void's effects (UWVoidEffects); the second game's session drives its
    /// creatures, death and Void itself (per-game ifs I2, 2026-12-17; a game test in UWLevelLoader until then).</summary>
    void AddWorldComponents(GameObject pOLoader);

    // ------------------------------------------------- The routes to the game's screen (per-game ifs I3, 2026-12-17)
    // Each was a game test at its place until then; the first game's screen is the Interaction and its windows, the
    // second game's UWGameScreenUw2 with its session controller.

    /// <summary>Whether a creature's own talk can open now (UWCreatureWorld.CanTalk): no talk open and the screen there.</summary>
    bool CanTalk { get; }

    /// <summary>A talk with pONpc on the game's screen (a creature's own, UWCreatureWorld.Talk, or a trap's,
    /// UWTrapHost.TalkTo); the first game's through pOInteraction. False when it did not open.</summary>
    bool TalkTo(UWLevelLoader pOLoader, UWObject pONpc, Interaction pOInteraction);

    /// <summary>The scene's part of LeaveCombatMode (UWWorld): the drawn weapon put away on the game's screen.</summary>
    void LeaveFight();

    /// <summary>ChangeLevel's clear_fight_state (UWLevelLoader's IUWTravelSeat.EndFightAndUseOn): the game's attack.</summary>
    void ClearFight();

    /// <summary>A carried thing's picture built anew where the world has none (UWLevelLoader.RedrawObject): the second
    /// game's pack redraws; false where nothing was drawn.</summary>
    bool RedrawCarried();

    /// <summary>The records the carried things are in (UWLookService), null for the level's list (the first game's).</summary>
    System.Collections.Generic.List<UWObject> WorkspaceRecords { get; }

    /// <summary>The first game's talk that is open and not closing, which the scroll's lines go to (UWMessageLog); null
    /// in the second game, whose talk has its own screen.</summary>
    UWConversationController OpenScrollConversation { get; }

    /// <summary>Whether the Interaction's loop runs (the first game's use, fight and prompts); the second game's session
    /// uses nothing through it.</summary>
    bool RunsInteraction { get; }

    /// <summary>Who the player is to his missiles (UWMissiles): the Interaction or the second game's attack.</summary>
    IUWMissileHost PlayersMissileHost { get; }

    /// <summary>Whether camp is made through the item drag (UWGameActions.CanCamp); the second game camps by its own screen.</summary>
    bool CampsByItemDrag { get; }
}

/// <summary>The front end of a game: of the one this start builds (UWSettings.Game), of the running session, or of
/// the loaded data - each place asks by what it asked before (F-f3).</summary>
public static class UWFrontEnd
{
    private static readonly IUWGameFrontEnd msOUw1 = new UWFrontEndUw1();

    private static readonly IUWGameFrontEnd msOUw2 = new UWFrontEndUw2();

    public static IUWGameFrontEnd For(UWGame peGame) => peGame == UWGame.Uw2 ? msOUw2 : msOUw1;

    /// <summary>The game this start builds.</summary>
    public static IUWGameFrontEnd Current => For(UWSettings.Game.Game);

    /// <summary>The running session's game (what UWGameRun.IsSecondGame asks).</summary>
    public static IUWGameFrontEnd OfSession => For(UWGameSession.Current.Game.Game);

    /// <summary>The game of the loaded data; the first game's while there is none.</summary>
    public static IUWGameFrontEnd OfData(DataImport pOData) =>
        For(pOData != null && pOData.GameData != null ? pOData.GameData.Profile.Game : UWGame.Uw1);

    /// <summary>The game of the running world; the first game's in a menu (what UWGameRun.IsSecondGameWorld asks).</summary>
    public static IUWGameFrontEnd OfWorld => For(UWGameRun.IsSecondGameWorld ? UWGame.Uw2 : UWGame.Uw1);

    /// <summary>The game whose character the player store holds: the second game's while it has its record.</summary>
    public static IUWGameFrontEnd OfCharacter => For(UWPlayerStore.CurrentFileUw2 != null ? UWGame.Uw2 : UWGame.Uw1);
}
