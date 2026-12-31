using System;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE FRONT END'S PORT OF THE END (IUWEndPort), the same in both games: the two end screens on the cutscene player, which runs
    /// on the unscaled clock while the world stands, and the main menu.
    /// </summary>
    public sealed class UWEndPort : IUWEndPort
    {
        private readonly UWSceneObjects _scene;

        public UWEndPort(UWSceneObjects scene)
        {
            _scene = scene;
        }

        public void ShowEndScreens(Action then)
        {
            UWIntroPlayer player = _scene.IntroPlayer;

            if (player != null)
                player.PlayVictoryScreens(then);
            else
                then();
        }

        /// <summary>The finished or lost game is left for a main menu of its own (UWGameStart.LeaveToMainMenu). Always: the
        /// reloaded scene builds its menu (UWSceneStart). A UWMainMenu in the scene cannot be asked for first, because that
        /// component exists only where this run built one - the second game's play from a save has none.</summary>
        public bool LeaveToMenu()
        {
            _scene.GameStart.LeaveToMainMenu();

            return true;
        }
    }
}
