using System.Collections.Generic;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;
using UnderworldRevisited;

/// <summary>
/// THE FIRST GAME'S FRONT END: its start (out of UWLevelLoader, cleanup plan 2 G-e2; the loader's own path after the
/// game was chosen until then, D77), with the steps only that start takes - the interface, the restore line, the stored
/// state and the kin alarm (D132 (a)).
/// </summary>
public sealed class UWFrontEndUw1 : IUWGameFrontEnd
{
    public UWGame Game => UWGame.Uw1;

    /// <summary>
    /// THE FIRST GAME'S START after the game is chosen (UWLevelLoader.Start): its data and its session, then either the
    /// launch's main menu (no world, the clock held) or the world - from a save, a new character or the Inspector's
    /// start point. False only where the data cannot be read: the loader shows the setup screen. pbStartGame is the
    /// second game's request; the first game's comes from UWGameStart (the new character, a save).
    /// </summary>
    public bool TryStart(UWLevelLoader pOLoader, bool pbStartGame)
    {
        // No game data: the loader shows the setup screen.
        if (!pOLoader.LoadDataTimed(null))
            return false;

        DataImport lOData = pOLoader.UWDataImporter;
        bool lbNewCharacter = pOLoader.HasNewFirstGameCharacter;

        // EVERY START IS A NEW SESSION (cleanup step 2.7, 2026-10-14): a new character, a loaded
        // save game and the main menu at launch each get a session of their own, so quest flags,
        // game variables, story flags, the creatures' clock and alarm, the lava quirk, the cast
        // pause, the light colours and the trap log of the previous game cannot leak into this one.
        // LoadDataTimed just loaded it (DataImport.LoadGame -> UWSaveCodec.Load, since step 2.9). It begins here (G-e1).
        UWGameSession.Begin(lOData.Session);

        // THE PLAYER'S RULE SET (cleanup phase 10, 2026-10-25): an optional rules.json in the game's
        // folder beside settings.json (UW1/rules.json since 2026-10-27, UWGameFolder; one left beside
        // settings.json by 0.9.2 to 0.10.0 moves there), applied to every new session before anything reads a rule - so a key taken
        // out of the file is the original's again with the next start or load. No file is the
        // original's rules; the game never writes one.
        UWLevelLoader.ApplyRules();
        // The mods' pictures to the textures (UWMods; the catalog was scanned at the loader's start).
        UWMods.ApplyPictures(lOData.Textures);

        // Character creation leaves a black cover up during the rebuild. Until 2026-09-14 the
        // intro that followed removed it; without the intro the screen stayed black (per user).
        // This start builds the world in this same frame, so nothing half-built becomes visible. A LOADED SAVE TOO (per user
        // 2026-11-28: black after loading, the pointer there): since phase B step 1c every start request puts the cover up
        // (UWGameStart), the first game's load did not before.
        if (lbNewCharacter || UWGameStart.StartedFrom == UWGameStart.KindEnum.Save)
            UWScreenUi.HideLoadingCover();

        // LAUNCH: no world, only the main menu (per user, 2026-09-14: the last save game is
        // no longer loaded at start, loading happens from the menu only). The UI is still
        // initialised - the main menu lives there. THE WORLD'S TEXTURES WAIT FOR A WORLD (per user,
        // 2026-12-05: a switch from the second game to the first took two seconds, the other way
        // none): the object atlas, the walls' texture array with its material and Remastered's
        // normals (1.4 s on the first game's 518 textures) were built here for a menu that draws
        // none of them; now they are built with the first world, behind the loading cover, as the
        // second game's menu always did.
        bool lbLaunch = !lbNewCharacter && UWGameStart.StartedFrom != UWGameStart.KindEnum.Save;

        pOLoader.PrepareShared(!lbLaunch);
        pOLoader.InitialiseLighting();
        pOLoader.InitialiseDebugOverlay();

        if (lbLaunch)
        {
            pOLoader.HasWorld = false;

            // Nothing may move until a game is started - the player has no floor to stand on.
            // The logos, the intro and the menu run on the unscaled clock.
            UWGameClock.Hold(UWGameClock.NoWorldHold);

            System.Diagnostics.Stopwatch lOUiWatch = System.Diagnostics.Stopwatch.StartNew();

            fInitialiseUi(pOLoader, false);

            long llUi = lOUiWatch.ElapsedMilliseconds;

            UWAudioService.Init(lOData);
            pOLoader.LogMenuStart(", the game's interface " + llUi + " ms");

            return true;
        }

        // THE START IS THE SESSION'S (cleanup plan 2 G-f4a, 2026-12-20): the level the save names built, the kin alarm, the
        // player on the saved spot, the carried things' arrival, the vitals and the inventory (UWSessionStart). Here the
        // save's sound switches (the original keeps them in the save, a fresh character's both on: UWPlayerData.SettingsOffset),
        // the body drawn where the core placed it, and the test start at the Inspector's point without a save.
        UWPlayerData lOPlayer = lOData.Session.PlayerState.Record.CharacterUw1;

        // The character shows the vitals from their beginning, as when it began them (its Init takes them over below): a
        // save's Roaming Sight, the flasks, the crown's maze.
        if (UWScene.Character != null)
            lOData.Session.PlayerState.UsePresenter(UWScene.Character);

        if (!UWSessionStart.StartFirstGame(lOData.Session, lOData, lbNewCharacter, pOLoader.CurrentLevelIndex, pOLoader))
            pOLoader.PlacePlayerAtStartPoint();
        else if (lOPlayer.IsLoaded)
            UWSoundOptions.ApplyFromSave(lOPlayer.MusicEnabled, lOPlayer.SoundEnabled);

        UWScene.PlayerMovement?.FollowMotion();

        fInitialiseUi(pOLoader, true);
        fReportRestore(lOData);

        // The sound: chips, theme logic, sound effects (since 2026-09-11). The level theme
        // starts right away - unless the main menu comes (it brings its own) or
        // a piece from the previous scene is still playing: that plays to the end, like the
        // intro music after loading in the original (per user, 2026-09-11).
        UWAudioService.Init(lOData);

        // A piece still playing (the menu's Introduction after a new game or a load from the title screen) plays to
        // its end, then a level theme follows (GitHub issue 34: the menu's request stayed and the piece looped) - the
        // first game's director (IUWMusicDirector.SceneStarted).
        UWAudioService.Music.SceneStarted(UWMainMenu.WillAutoShow);

        // A SAVE WITH THE WEAPON DRAWN (hand test 365, 2026-12-09): the restore's punt_fightmode starts a walking theme at
        // once in the first game (set_random_walking_music), the Armed theme does not play on (per user on the original).
        UWGameSession lOLoaded = lOData != null ? lOData.Session : null;

        if (!UWMainMenu.WillAutoShow && lOLoaded != null && lOLoaded.PlayerState.WeaponPutAwayOnLoad)
            UWAudioService.MusicUw1?.PickLevelTheme();

        // Physics.IgnoreLayerCollision(9, 8) used to be here - the sprite layer was
        // excluded wholesale from player collision, so that one would not get stuck on items
        // lying around. But that ALSO switched off collision with creatures,
        // which is why one could walk through enemies (per user, 2026-08-30).
        //
        // The rule has been unnecessary since 30.08.: which sprite stops the player
        // is now decided by COMOBJ.DAT. Height 0 means "no collision", and exactly the things
        // one walks over - bones, sacks, poles, campfires - are at 0 there
        // and get a trigger instead of a solid body (see
        // UWObjectSpawner.fHasNoCollision). Creatures and massive scenery have a height and
        // block.

        return true;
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

    public void AddWorldComponents(GameObject pOLoader)
    {
        // The frame tick of the creatures: the 16-slot clock and the walk over every creature that is due (UWCritterDriver).
        if (pOLoader.GetComponent<UWCritterDriver>() == null)
            pOLoader.AddComponent<UWCritterDriver>();

        // Death and resurrection at the silver tree, see UWDeath.
        if (pOLoader.GetComponent<UWDeath>() == null)
            pOLoader.AddComponent<UWDeath>();

        // The effects of the Ethereal Void on level 9, see UWVoidEffects.
        if (pOLoader.GetComponent<UWVoidEffects>() == null)
            pOLoader.AddComponent<UWVoidEffects>();
    }

    public bool CanTalk => !UWConversationController.IsAnyOpen && UWScene.Interaction != null;

    public bool TalkTo(UWLevelLoader pOLoader, UWObject pONpc, Interaction pOInteraction)
    {
        return pOInteraction != null && pOInteraction.TryTalkToNpcData(pONpc);
    }

    public void LeaveFight()
    {
        Interaction lOInteraction = UWScene.Interaction;

        if (lOInteraction != null)
            lOInteraction.LeaveCombatMode();
    }

    public void ClearFight()
    {
        if (UWScene.Character != null)
            UWScene.Character.ClearFight();
    }

    public bool RedrawCarried() => false;

    public System.Collections.Generic.List<UWObject> WorkspaceRecords => null;

    public UWConversationController OpenScrollConversation
    {
        get
        {
            if (!UWConversationController.IsAnyOpen)
                return null;

            UWConversationController lOConversation = UWScene.ConversationController;

            return lOConversation != null && !lOConversation.IsClosing ? lOConversation : null;
        }
    }

    public bool RunsInteraction => true;

    public IUWMissileHost PlayersMissileHost => UWScene.Interaction;

    public bool CampsByItemDrag => true;

    /// <summary>
    /// After loading a save game the original shows "Restoring Game ", then the dots
    /// fill up, then "Restore Game Complete." - all on one line (per user,
    /// 2026-09-12). For us loading is already over, so it appears in full right away.
    /// </summary>
    private static void fReportRestore(DataImport pOData)
    {
        if (pOData == null || !pOData.IsSavegame)
            return;

        Interaction lOInteraction = UWScene.Interaction;

        if (lOInteraction == null)
            return;

        lOInteraction.ResetMessages();
        lOInteraction.AddMessage(pOData.GetGeneralMessage(RestoringGameMessage)
            + UWHudOptions.ProgressDots
            + pOData.GetGeneralMessage(RestoreGameCompleteMessage).TrimEnd('\r', '\n'));
    }

    private const int RestoringGameMessage = 167;

    private const int RestoreGameCompleteMessage = 163;

    /// <summary>The first game's interface; pbStarted: a game's start made the inventory and the vitals on the session
    /// (UWSessionStart), which the components take - the launch's main menu has none, and they make their own.</summary>
    private static void fInitialiseUi(UWLevelLoader pOLoader, bool pbStarted)
    {
        Camera lOCamera = Camera.main;

        if (lOCamera == null)
            return;

        UWCharacter lOCharacter = lOCamera.GetComponent<UWCharacter>();

        if (lOCharacter != null)
            lOCharacter.Init(pOLoader.UWDataImporter);

        // The first game's inventory to the session's player, as the character's vitals just above (phase E step E2a).
        UWInventory lOCarried = UWScene.Inventory;

        if (lOCarried != null)
            lOCarried.HandToSession();

        UWGameUI lOGameUi = lOCamera.GetComponent<UWGameUI>();

        if (lOGameUi != null)
            lOGameUi.Init(pOLoader.UWDataImporter);

        // No manual wiring in the scene needed - same self-creation pattern
        // as UWDebugOverlay in InitialiseDebugOverlay(). (The modern scheme's armour panel
        // UWInventoryUI was created here until 2026-10-03; the character panel UWModernPanel
        // replaced it.)
        if (lOCamera.GetComponent<UWItemDrag>() == null)
            lOCamera.gameObject.AddComponent<UWItemDrag>();

        // Main menu and character creation - both only show when they are
        // needed (see UWMainMenu.fAutoShow).
        UWCharacterCreationScreen lOCreation = lOCamera.GetComponent<UWCharacterCreationScreen>();

        if (lOCreation == null)
            lOCreation = lOCamera.gameObject.AddComponent<UWCharacterCreationScreen>();

        lOCreation.Init(pOLoader.UWDataImporter);

        UWMainMenu lOMenu = lOCamera.GetComponent<UWMainMenu>();

        if (lOMenu == null)
            lOMenu = lOCamera.gameObject.AddComponent<UWMainMenu>();

        lOMenu.Init(pOLoader.UWDataImporter);

        // The detached camera creates itself - it hangs on no scene object,
        // so that it does not accidentally inherit the debug tool on the observer camera.
        UWRemoteCamera.Ensure();

        pOLoader.InitialisePlayerTerrain(lOCamera);

        // The started inventory was loaded before these components listened: its change now, where the load's came until
        // G-f4a - the paperdoll, the panel and the status pass take it.
        if (pbStarted)
        {
            UWGameSession.Current.PlayerState.Inventory?.NotifyChanged();

            return;
        }

        UWInventory lOInventory = lOCamera.GetComponentInChildren<UWInventory>();

        if (lOInventory == null)
            lOInventory = lOCamera.GetComponentInParent<UWInventory>();

        // Handedness applies to a new character too: it has no save game path, so the
        // branch below is skipped, and a left-hander still fought with the right hand
        // (per user, 2026-09-14).
        if (lOInventory != null && pOLoader.UWDataImporter.Session.PlayerState.Record.CharacterUw1 != null && pOLoader.UWDataImporter.Session.PlayerState.Record.CharacterUw1.IsLoaded)
            lOInventory.IsLeftHanded = pOLoader.UWDataImporter.Session.PlayerState.Record.CharacterUw1.IsLeftHanded;

        // Equipment and backpack from the save game. Without a save game the inventory stays
        // empty, as before.
        if (pOLoader.UWDataImporter.IsSavegame && lOInventory != null)
            lOInventory.LoadFromPlayerData(pOLoader.UWDataImporter.Session.PlayerState.Record.CharacterUw1);
    }
}
