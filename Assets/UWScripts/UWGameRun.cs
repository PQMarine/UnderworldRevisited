using UWDataImport.UWData;

/// <summary>
/// WHICH GAME RUNS, ASKED ONE WAY (cleanup plan 2, phase B step 1, 2026-11-28): until then 95 places asked
/// UWGameStartUw2.IsRunning - the second game's start class - whether they were in the second game. That flag means "a
/// session of the second game with its world is running": false in the second game's main menu, and a word of the UW2
/// start where the question is which game. The places now ask here:
///
///   IsSecondGame       the running session's game is the second (UWGameSession.Current's profile) - for every place
///                      that runs inside a world, where it is what IsRunning answered;
///   IsWorldRunning     a world of either game runs (the first game's UWLevelLoader.HasWorld, the second game's session);
///   IsSecondGameWorld  both - exactly IsRunning, for the places that also run in a main menu (the pointer, the mouse
///                      buttons, the setup menu, the back chain, the music's level).
///
/// The session is made current before either flag is set (UWLevelLoader.Start: MakeCurrent, then HasWorld; UWFrontEndUw2.TryStart:
/// MakeCurrent, then IsRunning), so inside a world IsSecondGame and IsRunning agree. Later steps of phase B move the
/// branches behind these queries into the game modules.
/// </summary>
public static class UWGameRun
{
    /// <summary>The running session's game is the second.</summary>
    public static bool IsSecondGame => UWGameSession.Current.Game.Game == UWGame.Uw2;

    /// <summary>A world of either game runs.</summary>
    public static bool IsWorldRunning => UWGameStartUw2.IsRunning || (UWScene.LevelLoader != null && UWScene.LevelLoader.HasWorld);

    /// <summary>A world of the second game runs (what UWGameStartUw2.IsRunning answered).</summary>
    public static bool IsSecondGameWorld => UWGameStartUw2.IsRunning;
}
