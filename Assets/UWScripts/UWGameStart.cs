using UnityEngine;
using UnityEngine.SceneManagement;
using UWDataImport.UWData;

/// <summary>
/// STARTING AND LEAVING A GAME, ONE WAY FOR BOTH (cleanup plan 2, phase B step 1, 2026-11-28): every load of a save,
/// every new character's start and every way back to the main menu asks here, whichever game runs. Each restarts the
/// scene, and THE START REQUEST - what to start, from which save, with which new character - is kept here across the
/// restart for the level loader (UWLevelLoader.Start takes it once; the main menu and the opening read where this
/// scene came from).
///
/// Until step 1b each game had its own calls (UWSavegameSlots.Restore, the first game's creation's own reload,
/// UWSaveFlow.LeaveToMainMenu; UWGameStartUw2.Request and Leave); until step 1c the request lived in four holders
/// (UWSavegameSlots.PendingPath and IsRestoring, UWCharacterCreationScreen.PendingPlayerData and IsStartingNewGame,
/// UWCharacterCreationScreenUw2's pending character and IsStartingGame, UWGameStartUw2.IsPending and its save path).
/// </summary>
public static class UWGameStart
{
    public enum KindEnum
    {
        /// <summary>No game: the launch, a game left, a switch of game - the main menu.</summary>
        None,

        /// <summary>A save game (SavePath).</summary>
        Save,

        /// <summary>A character just made (the first game's record bytes, the second game's NewCharacter).</summary>
        NewCharacter
    }

    /// <summary>What the running scene was started from - kept for its whole life, as the holders before it were: the
    /// main menu stays away and the opening is left out after a load or a new character (UWMainMenu.WillAutoShow,
    /// UWSplashSequence.OnStart).</summary>
    public static KindEnum StartedFrom { get; private set; }

    /// <summary>The save this scene was started from, or null (the level loader's save to load).</summary>
    public static string SavePath { get; private set; }

    /// <summary>The first game's new character, its PLAYER.DAT bytes, taken once by the loader.</summary>
    private static byte[] myNewCharacterUw1;

    /// <summary>The second game's new character, taken once by the loader (UWSaveCodec.StartNewCharacterUw2).</summary>
    private static UWPlayerData.NewCharacter mONewCharacterUw2;

    /// <summary>The second game's session is owed at the next start (a save or a new character of the second game).</summary>
    private static bool mbSecondGameSessionOwed;

    /// <summary>The game the next start belongs to: the one chosen (UWSettings.Game, what UWGameSwitch.Chosen made it).</summary>
    private static bool fSecondGame => UnderworldRevisited.UWSettings.Game != null && UnderworldRevisited.UWSettings.Game.Game == UWGame.Uw2;

    // ------------------------------------------------- The requests

    /// <summary>
    /// Loads the save in psFolder (a slot or any folder with a LEV.ARK - the smoke run's scratch slots). The first game
    /// refuses a folder without LEV.ARK (false: "There is no saved game there."); the second game's callers asked before.
    /// </summary>
    public static bool LoadSave(string psFolder)
    {
        if (!fSecondGame && (string.IsNullOrEmpty(psFolder) || !System.IO.File.Exists(System.IO.Path.Combine(psFolder, "LEV.ARK"))))
            return false;

        fForget();
        StartedFrom = KindEnum.Save;
        SavePath = psFolder;
        mbSecondGameSessionOwed = fSecondGame;

        Debug.Log("[Session] Loading " + psFolder + " - rebuilding scene.");
        fRestart();

        return true;
    }

    /// <summary>LoadSave for slot piSlot (1 to 4) under psRoot.</summary>
    public static bool LoadSlot(string psRoot, int piSlot)
    {
        if (!fSecondGame && !UWSavegameSlots.Exists(psRoot, piSlot))
            return false;

        return LoadSave(UWSavegameSlots.GetSlotPath(psRoot, piSlot));
    }

    /// <summary>The first game's character just made starts its game (its creation's "Yes").</summary>
    public static void StartNewCharacter(byte[] pyPlayerData)
    {
        fForget();
        StartedFrom = KindEnum.NewCharacter;
        myNewCharacterUw1 = pyPlayerData;
        fRestart();
    }

    /// <summary>The second game's character just made starts its game (its creation's "Yes").</summary>
    public static void StartNewCharacter(UWPlayerData.NewCharacter pOCharacter)
    {
        fForget();
        StartedFrom = KindEnum.NewCharacter;
        mONewCharacterUw2 = pOCharacter;
        mbSecondGameSessionOwed = true;

        Debug.Log("[Session] Starting a game of " + UWGameProfiles.Uw2.Title + ".");
        fRestart();
    }

    /// <summary>
    /// THE GAME IS LEFT FOR THE MAIN MENU (the options' Quit, the victory, the final death, the second game's ending):
    /// the scene starts again without a game, as at launch, and the menu gets a session of its own (UWLevelLoader.Start).
    /// The request is cleared, so the restart loads nothing, and the opening (logos, title) is left out once. The held
    /// water voice outlives the scene (UWAudioMixer); it is stopped at the one leaving point (EndSession). One body for both games since step 1b.
    /// </summary>
    public static void LeaveToMainMenu()
    {
        Debug.Log("[Session] Leaving the game for the main menu.");

        ForgetStart();
        UWSplashSequence.SkipOpeningOnce();
        fRestart();
    }

    /// <summary>Whatever this run was started from stays behind (a switch of game, UWGameSwitch; LeaveToMainMenu): the next
    /// start is a launch.</summary>
    public static void ForgetStart()
    {
        fForget();
        StartedFrom = KindEnum.None;
    }

    /// <summary>A character creation opens: the start of the last new game is long done (its flag left standing made the
    /// menu believe this creation had started a game when Escape closed it, per user 2026-09-23).</summary>
    public static void CreationOpened()
    {
        if (StartedFrom == KindEnum.NewCharacter)
            StartedFrom = KindEnum.None;
    }

    private static void fForget()
    {
        SavePath = null;
        myNewCharacterUw1 = null;
        mONewCharacterUw2 = null;
        mbSecondGameSessionOwed = false;
    }

    private static void fRestart()
    {
        // With the busy line (UWBusy, 2026-12-06): this frame shows it before the new start stops to load.
        UWScreenUi.ShowLoadingCover(true);
        EndSession();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    /// <summary>
    /// THE ONE LEAVING POINT (cleanup plan 2, G-e1, 2026-12-18; D128 (a)): every path that leaves the running game for a
    /// new start goes through here right before the scene is loaded again - a load, a new character, the main menu (the
    /// final death and the ending too), a switch of game (UWGameSwitch), a new installation (UWSetupMenu), the test
    /// runners. The session ends (UWGameSession.End: no tick runs it any more, the core's holds and talking flag go), and
    /// the scene's statics of a game are reset here, at one point: the held time (Time.timeScale follows the empty holds),
    /// the first game's talk flags (its screen has no OnDestroy), the water's held voice (it outlives the scene in the
    /// mixer - stopped only on the way to the main menu until G-e1, so it rushed on into a loaded save or the other game
    /// until the new scene's water check). The second game's running flag stays the loader's (reset at its Start): the old
    /// scene's components still run the rest of this frame. Until G-e1 each path reset its own part.
    /// </summary>
    public static void EndSession()
    {
        UWGameSession.End();
        UWGameClock.ReleaseAll();
        UWConversationController.ForgetOpen();
        UWAudioService.StopWaterLoop();
    }

    // ------------------------------------------------- Taken by the level loader

    /// <summary>The first game's new character, once.</summary>
    public static byte[] TakeNewCharacterUw1()
    {
        byte[] lyData = myNewCharacterUw1;

        myNewCharacterUw1 = null;

        return lyData;
    }

    /// <summary>The second game's new character, once.</summary>
    public static UWPlayerData.NewCharacter TakeNewCharacterUw2()
    {
        UWPlayerData.NewCharacter lOCharacter = mONewCharacterUw2;

        mONewCharacterUw2 = null;

        return lOCharacter;
    }

    /// <summary>Whether this start builds the second game's session (a save or a new character of it), once.</summary>
    public static bool TakeSecondGameSession()
    {
        bool lbOwed = mbSecondGameSessionOwed;

        mbSecondGameSessionOwed = false;

        return lbOwed;
    }
}
