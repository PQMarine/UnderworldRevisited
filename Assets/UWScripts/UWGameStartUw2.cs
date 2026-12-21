using UnityEngine;
using UnityEngine.SceneManagement;
using UWDataImport.UWData;

/// <summary>
/// STARTING AND LEAVING A GAME OF THE SECOND GAME (Docs/UW2-PLAN.md phase 2 step 3, 2026-10-29; named
/// UWWalkUw2 until 2026-11-23, from the time the second game was only a walk through its world): its
/// main menu's Create Character (UWCharacterCreationScreenUw2) and Journey Onward ask here, the scene
/// starts again and the level loader builds the session from the new character or the save
/// (UWFrontEndUw2.TryStart). Quit in the options panel leaves it for the main menu the same way.
/// IsRunning says whether the running scene is such a session, not the second game's main menu.
/// The first game has no counterpart: its level loader starts a game by itself.
///
/// SINCE PHASE B STEP 1 (2026-11-28) only IsRunning stays here: the request (Request, Take, the save path) is
/// UWGameStart's, one for both games.
/// </summary>
public static class UWGameStartUw2
{
    /// <summary>Whether the running scene is a session of the second game (set by the level loader when it builds one). The
    /// current session's since G-f3a (UWSessionWorld.IsSecondGameRunning).</summary>
    public static bool IsRunning
    {
        get { return UWGameSession.Current.World.IsSecondGameRunning; }
        set { UWGameSession.Current.World.IsSecondGameRunning = value; }
    }

}
