using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;
using UnderworldRevisited;

/// <summary>THE SECOND GAME'S FRONT END: its start (out of UWLevelLoader, F-f1).</summary>
public sealed class UWFrontEndUw2 : IUWGameFrontEnd
{
    public void AddWorldComponents(GameObject pOLoader)
    {
    }

    public bool CanTalk => !UWConversationScreenUw2.IsOpen && UWGameScreenUw2.Current != null;

    public bool TalkTo(UWLevelLoader pOLoader, UWObject pONpc, Interaction pOInteraction)
    {
        if (pONpc == null || !CanTalk || pOLoader == null || !pOLoader.TryGetEntity(pONpc, out UWEntityInfo lOEntity))
            return false;

        UWSessionControllerUw2.Current.TalkTo(lOEntity);

        return true;
    }

    public void LeaveFight()
    {
        UWSessionControllerUw2.Current.LeaveFight();
    }

    public void ClearFight()
    {
        if (UWAttackUw2.Current != null)
            UWAttackUw2.Current.ClearFight();
    }

    public bool RedrawCarried()
    {
        if (UWGameScreenUw2.Current == null)
            return false;

        UWSessionControllerUw2.Current.OnInventoryChanged();

        return true;
    }

    public System.Collections.Generic.List<UWObject> WorkspaceRecords
        => UWGameScreenUw2.Current != null ? UWSessionControllerUw2.Current.WorkspaceRecords : null;

    public UWConversationController OpenScrollConversation => null;

    public bool RunsInteraction => false;

    public IUWMissileHost PlayersMissileHost => UWAttackUw2.Current;

    public bool CampsByItemDrag => false;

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
            // A save chosen in the main menu's Journey Onward (step 6): its world and its PLAYER.DAT, read with the data into
            // the one session of this start (G-e1; the data folder's world was read first and thrown away until then).
            string lsSave = pbStartGame ? UWGameStart.SavePath : null;
            bool lbLoaded = pOLoader.LoadDataTimed(lsSave);

            if (!lbLoaded)
                return false;

            if (lsSave != null)
            {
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

        UWGameSession.Begin(pOLoader.UWDataImporter.Session);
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

        pOLoader.PrepareShared();
        pOLoader.InitialiseLighting();

        // The automap: UWPlayerTerrain is made with the first game's interface (fInitialiseUi), which does
        // not run here, so nothing was written while walking and the automap never came back on.
        if (Camera.main != null)
            pOLoader.InitialisePlayerTerrain(Camera.main);

        // THE START IS THE SESSION'S (cleanup plan 2 G-f4a, 2026-12-20): the level the record names, else the new game's,
        // built; the player on the saved spot facing the saved heading, else on the new game's tile; the arena's runtime
        // flags reset; the inventory made from the record (UWSessionStart.StartSecondGame). Here the body drawn there, the
        // level's light following the view (UWWorldViewUw2) and our help's notes.
        UWPlayerFile lOPlayer = pOLoader.UWDataImporter.Session.PlayerState.Record.FileUw2;

        if (!UWSessionStart.StartSecondGame(pOLoader.UWDataImporter.Session, pOLoader.UWDataImporter, pOLoader, out bool lbFromSave))
        {
            Debug.LogWarning("[Session] Level " + UWGameProfileUw2.NewGameLevel + " is missing from LEV.ARK.");

            return false;
        }

        UWScene.PlayerMovement?.FollowMotion();

        if (pOLoader.GetComponent<UWWorldViewUw2>() == null)
            pOLoader.gameObject.AddComponent<UWWorldViewUw2>();

        if (lbFromSave)
        {
            UWHelpNotes.LoadFrom(pOLoader.UWDataImporter.SavegamePath, pOLoader.UWDataImporter.Session);
            pOLoader.ReportSaveMods();
            Debug.Log(string.Format("[Session] From {0}: {1}, level {2}, tile {3}/{4}.", pOLoader.UWDataImporter.SavegamePath, lOPlayer.Name,
                pOLoader.CurrentLevelIndex + 1, UWPlayerRecordUw2.PositionX(lOPlayer) >> 8, UWPlayerRecordUw2.PositionY(lOPlayer) >> 8));
        }
        else
            UWHelpNotes.Clear(pOLoader.UWDataImporter.Session);

        // The debug jump (Shift+F7, "level,X,Y") for the session's tests, on the debug panel; the panel's
        // report (F1) reads the first game's character and is not for the session.
        pOLoader.InitialiseDebugOverlay();

        UWSetupMenu.EnsureInGame(pOLoader.UWDataImporter);
        UWScreenUi.HideLoadingCover();

        if (!lbFromSave)
            Debug.Log(string.Format("[Session] {0}: level {1}, tile {2}/{3} - walking with its motion (N for noclip, Page Down/Up there go a level deeper/back).",
                UWSettings.Game.Title, pOLoader.CurrentLevelIndex + 1, UWGameProfileUw2.NewGameTileX, UWGameProfileUw2.NewGameTileY));

        return true;
    }
}
