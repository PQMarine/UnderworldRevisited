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

/// <summary>
/// THE FIRST GAME'S FRONT END OVER TODAY'S CODE (D77 (a)): its start stays the loader's (UWLevelLoader.Start's path
/// after the game is chosen) until phase G's session object takes the start.
/// </summary>
public sealed class UWFrontEndUw1 : IUWGameFrontEnd
{
    public UWGame Game => UWGame.Uw1;

    /// <summary>The loader's path goes on.</summary>
    public bool TryStart(UWLevelLoader pOLoader, bool pbStartGame)
    {
        return false;
    }

    public bool OpeningOncePerRun => false;

    /// <summary>THE MUSIC FROM THE FIRST LOGO (a Steam player, 2026-11-09): the original starts the Introduction in
    /// init_world right after loading PRES1.BYT, before the logos (see UWSplashSequence.Run).</summary>
    public void StartOpeningMusic()
    {
        UWAudioService.MusicUw1?.Request(UWMusicSelector.IntroTheme);
    }

    public bool TitleRepeats => true;

    public bool PlaysIntroductionAfterTitle()
    {
        return false;
    }

    public bool OwnCutscenePlayer => false;

    public bool MenuFollowsOpening => true;

    public void DrawVictoryStats(UWVictoryScreens pOScreens)
    {
        pOScreens.DrawStats();
    }

    public IUWHelpGame Help { get; } = new UWHelpGameUw1();
}

/// <summary>THE SECOND GAME'S FRONT END: its start (out of UWLevelLoader, F-f1).</summary>
public sealed class UWFrontEndUw2 : IUWGameFrontEnd
{
    public UWGame Game => UWGame.Uw2;

    public bool OpeningOncePerRun => true;

    /// <summary>No music under the logos: the menu asks for its theme.</summary>
    public void StartOpeningMusic()
    {
    }

    /// <summary>CS011 ends by itself at frame 37 (UW2 plan phase 5 part C).</summary>
    public bool TitleRepeats => false;

    /// <summary>Without a save (MAINMENU.C:65, UW2 plan phase 5 part D).</summary>
    public bool PlaysIntroductionAfterTitle()
    {
        return !UWMainMenuUw2.AnySave;
    }

    public bool OwnCutscenePlayer => true;

    public bool MenuFollowsOpening => false;

    public void DrawVictoryStats(UWVictoryScreens pOScreens)
    {
        pOScreens.DrawStatsUw2();
    }

    public IUWHelpGame Help { get; } = new UWHelpGameUw2();

    /// <summary>
    /// THE SECOND GAME'S START (UW2 plan phase 2 step 3, 2026-10-29): its data read (DataImport with its
    /// profile) and its session current; then either its main menu (UWMainMenu.InitWithPart) or the
    /// session - the level a new game starts on, built as the first game's are, seen through the noclip
    /// camera at the start tile (UWGameProfileUw2.NewGame...). Nothing of the first game's play runs:
    /// no rules file (the session has no rule set), no player (it stays off), no HUD, no creature
    /// driver, death or Void (UW1 components that read the rules). HasWorld stays false for them.
    /// False when the data cannot be read: the screen alone then (UWLevelLoader.fShowScreenOnly). Moved out of the
    /// loader with cleanup plan 2 phase F step F-f1; it calls the loader's steps.
    /// </summary>
    public bool TryStart(UWLevelLoader pOLoader, bool pbStartGame)
    {
        // A first-game character waiting from its creation does not belong to this game.
        pOLoader.DropFirstGameCharacter();

        try
        {
            bool lbLoaded = pOLoader.LoadDataTimed();

            if (!lbLoaded)
                return false;

            // A save chosen in the main menu's Journey Onward (step 6): its world and its PLAYER.DAT.
            string lsSave = pbStartGame ? UWGameStart.SavePath : null;

            if (lsSave != null)
            {
                pOLoader.UWDataImporter.LoadGame(lsSave);

                // The save's sound and music switches, as the first game's (read_player_data turns both, PLAYDATA.C:121;
                // per user 2026-11-17 ours kept no state in the second game's save).
                UWPlayerFile lOLoaded = pOLoader.UWDataImporter.Session != null ? pOLoader.UWDataImporter.Session.PlayerState.Record.FileUw2 : null;

                if (lOLoaded != null)
                    UWSoundOptions.ApplyFromSave(UWPlayerRecordUw2.MusicOn(lOLoaded), UWPlayerRecordUw2.SoundOn(lOLoaded));
            }

            // A character just created (step 5 part B): the new session is its game.
            UWPlayerData.NewCharacter lONewCharacter = UWGameStart.TakeNewCharacterUw2();

            if (pbStartGame && lsSave == null && lONewCharacter != null)
                UWSaveCodec.StartNewCharacterUw2(pOLoader.UWDataImporter.Session, lONewCharacter);
        }
        catch (System.Exception lOError)
        {
            Debug.LogWarning("[Game] " + UWSettings.Game.Title + ": its data could not be read - " + lOError.Message);

            return false;
        }

        UWGameSession.MakeCurrent(pOLoader.UWDataImporter.Session);
        // The player's rule set as the first game's start applies it (per user 2026-11-15: until then the second
        // game kept the original rule set with every fix on, so Fix bugs of the original, Remove exploits and a
        // UW2/rules.json did nothing there).
        UWLevelLoader.ApplyRules();
        pOLoader.HasWorld = false;

        // THE MENU'S PIECE PLAYS ON THROUGH A LOAD (per user 2026-11-18: loading a save from the second game's menu
        // cut the running theme at the start of the black, and the follow-up theme 10 started in the dark): a session
        // starts from this game's own menu or creation, whose music is this game's, and the session's first frames
        // change it (change_music_maybe). Only the menu's start stops what plays - a piece of the first game after a
        // switch of game.
        if (!pbStartGame)
        {
            UWAudioService.StopMusic();
            UWGameClock.Hold(UWGameClock.NoWorldHold);

            Camera lOCamera = Camera.main;
            UWMainMenu lOMenu = lOCamera != null ? lOCamera.GetComponent<UWMainMenu>() : null;

            if (lOCamera != null && lOMenu == null)
                lOMenu = lOCamera.gameObject.AddComponent<UWMainMenu>();

            if (lOMenu == null)
                return false;

            // The sound of this game before its menu asks for its theme (UW2 plan phase 5 part A).
            UWAudioService.Init(pOLoader.UWDataImporter);
            lOMenu.InitWithPart(pOLoader.UWDataImporter, new UWMainMenuUw2(lOMenu));
            Debug.Log("[Game] " + UWSettings.Game.Title + ": its main menu (Create Character starts a game).");
            pOLoader.LogMenuStart(string.Empty);

            return true;
        }

        UWGameStartUw2.IsRunning = true;
        UWMainMenu.ForgetOpen();
        pOLoader.RemoveFirstGameCharacter();

        // The arena's runtime flags (npp_func, running_away) belong to the session that set them, not to the next one.
        UWArenaRulesUw2.InArenaOnArrival = false;
        UWArenaRulesUw2.RunningAway = false;

        pOLoader.PrepareShared();
        pOLoader.InitialiseLighting();

        // The automap: UWPlayerTerrain is made with the first game's interface (fInitialiseUi), which does
        // not run here, so nothing was written while walking and the automap never came back on.
        if (Camera.main != null)
            pOLoader.InitialisePlayerTerrain(Camera.main);

        // From a save: where it was made (UWPlayerRecordUw2); else where a new game starts.
        UWPlayerFile lOPlayer = pOLoader.UWDataImporter.Session.PlayerState.Record.FileUw2;
        int liSavedLevel = lOPlayer != null ? UWPlayerRecordUw2.Level(lOPlayer) - 1 : -1;

        pOLoader.CurrentLevelIndex = liSavedLevel >= 0 && liSavedLevel < pOLoader.UWDataImporter.Levels.Count && pOLoader.UWDataImporter.Levels[liSavedLevel] != null
            ? liSavedLevel : UWGameProfileUw2.NewGameLevel - 1;

        if (pOLoader.CurrentLevel == null)
        {
            Debug.LogWarning("[Session] Level " + UWGameProfileUw2.NewGameLevel + " is missing from LEV.ARK.");

            return false;
        }

        pOLoader.BuildCurrentLevel();

        if (lOPlayer != null && liSavedLevel == pOLoader.CurrentLevelIndex)
        {
            pOLoader.SetPlayerHeading(UWPlayerRecordUw2.Heading(lOPlayer));
            // saved_z holds zpos times eight, as the first game's 0x58 (UWPlayerData reads it >> 3): until
            // 2026-11-07 the raw word went in, far above any floor, and the player always stood on the floor (per
            // user: saved on a bridge, loaded under it).
            pOLoader.PlacePlayerAtSavedPosition(UWPlayerRecordUw2.PositionX(lOPlayer), UWPlayerRecordUw2.PositionY(lOPlayer), UWPlayerRecordUw2.ZPosition(lOPlayer) >> 3);

            if (pOLoader.GetComponent<UWWorldViewUw2>() == null)
                pOLoader.gameObject.AddComponent<UWWorldViewUw2>();

            UWHelpNotes.LoadFrom(pOLoader.UWDataImporter.SavegamePath);
            pOLoader.ReportSaveMods();
            Debug.Log(string.Format("[Session] From {0}: {1}, level {2}, tile {3}/{4}.", pOLoader.UWDataImporter.SavegamePath, lOPlayer.Name,
                pOLoader.CurrentLevelIndex + 1, UWPlayerRecordUw2.PositionX(lOPlayer) >> 8, UWPlayerRecordUw2.PositionY(lOPlayer) >> 8));
        }
        else
        {
            UWHelpNotes.Clear();
            pOLoader.EnterGameView(UWGameProfileUw2.NewGameTileX, UWGameProfileUw2.NewGameTileY, UWGameProfileUw2.NewGameHeading);
        }

        // The debug jump (Shift+F7, "level,X,Y") for the session's tests, on the debug panel; the panel's
        // report (F1) reads the first game's character and is not for the session.
        pOLoader.InitialiseDebugOverlay();

        UWSetupMenu.EnsureInGame(pOLoader.UWDataImporter);
        UWScreenUi.HideLoadingCover();

        if (lOPlayer == null || liSavedLevel != pOLoader.CurrentLevelIndex)
            Debug.Log(string.Format("[Session] {0}: level {1}, tile {2}/{3} - walking with its motion (N for noclip, Page Down/Up there go a level deeper/back).",
                UWSettings.Game.Title, pOLoader.CurrentLevelIndex + 1, UWGameProfileUw2.NewGameTileX, UWGameProfileUw2.NewGameTileY));

        return true;
    }
}
