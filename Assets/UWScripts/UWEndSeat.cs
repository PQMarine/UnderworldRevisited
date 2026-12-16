using UWDataImport.UWData;

/// <summary>
/// THE END'S SEAT IN THE SCENE (cleanup plan 2 phase E2 step E10e, 2026-12-12; IUWEndSeat): what UWEndFlow asks of the
/// engine in either game - the log, the end's hold (VictoryHold, the second game's DeathHold until E10b), the second game's
/// menu theme, the cutscenes and the two end screens on the intro player (each at once without one), the main menu.
/// </summary>
public sealed class UWEndSeat : IUWEndSeat
{
    public static readonly UWEndSeat Instance = new UWEndSeat();

    /// <summary>The end of the current game, both games' (the first game's end trap, UWLevelLoader; the second game's cs_check,
    /// UWConversationScreenUw2 - UWEndgame.PlayVictory and UWEndingUw2.Play until E10e): false when it runs already.</summary>
    public static bool PlayEnd()
    {
        UWGameSession lOSession = UWGameSession.Current;

        return new UWEndFlow(lOSession, lOSession.Game.End, Instance).Run();
    }

    public void Log(string psLine)
    {
        UnityEngine.Debug.Log(psLine);
    }

    public void HoldClock()
    {
        UWGameClock.Hold(UWGameClock.VictoryHold);
    }

    public void ReleaseClock()
    {
        UWGameClock.Release(UWGameClock.VictoryHold);
    }

    public void MenuTheme()
    {
        UWAudioService.MusicUw2?.Load(UWMusicSelectorUw2.MenuTheme);
    }

    /// <summary>The sequence player runs on the unscaled clock while the world stands.</summary>
    public void PlayCutscene(int piCutscene, System.Action pOThen)
    {
        UWIntroPlayer lOPlayer = UWScene.IntroPlayer;

        if (lOPlayer != null)
            lOPlayer.PlayCutscene(piCutscene, pOThen);
        else
            pOThen();
    }

    public void PlayScreens(System.Action pOThen)
    {
        UWIntroPlayer lOPlayer = UWScene.IntroPlayer;

        if (lOPlayer != null)
            lOPlayer.PlayVictoryScreens(pOThen);
        else
            pOThen();
    }

    /// <summary>The finished game is left for a main menu of its own (UWGameStart.LeaveToMainMenu, 2026-11-28; until then
    /// the menu lay over the finished world). Always: the reloaded scene builds its menu (UWLevelLoader). The first game asked
    /// for a UWMainMenu in the scene first, but that component exists only where this run built one - the second game's play
    /// from a save has none, and the smoke's 'ending' failed on it in E10e's first build.</summary>
    public bool LeaveToMenu()
    {
        UWGameStart.LeaveToMainMenu();

        return true;
    }
}
