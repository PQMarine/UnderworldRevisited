using UnderworldRevisited.Uw1;
using UnderworldRevisited.Uw2;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// A game's front end on the Unity side: what one game brings to the shared scene - its own steps of the start
    /// (UWSceneStart), its opening, its cutscenes and its ending. One per game (UWFrontEndUw1, UWFrontEndUw2),
    /// chosen by the game this start builds (UWInstallation.Game).
    /// </summary>
    public interface IUWGameFrontEnd
    {
        /// <summary>The game this front end is.</summary>
        UWGame Game { get; }

        /// <summary>The game's ports into the session (UWGameSession.Ports), once for each session (UWRunningGame): they reach
        /// the scene's components when asked, so they are there before the scene and after it.</summary>
        void RegisterPorts(UWGameSession session, UWSceneObjects scene);

        /// <summary>The main menu, with what the game keeps behind it, and the sound: the game's data is read, its session
        /// begun, there is no world and the clock is held.</summary>
        void ShowMenu(UWSceneStart start);

        /// <summary>Before a save's or a new character's world is built: what the game changes in the scene for it.</summary>
        void BeforeWorld(UWSceneObjects scene);

        /// <summary>The level is built and the player stands in it: the game's screen, its own components and its sound.</summary>
        void ShowWorld(UWSceneObjects scene);

        /// <summary>The opening's steps that are the game's own (UWSplashSequence).</summary>
        IUWOpening Opening { get; }

        /// <summary>The player of the game's cutscenes, one for the scene's UWIntroPlayer.</summary>
        IUWCutscenePlayer CreateCutscenePlayer(UWIntroPlayer player, UWCutsceneView view);

        /// <summary>The numbers on the victory's second picture (UWVictoryScreens.DrawStats or DrawStatsUw2).</summary>
        void DrawVictoryStats(UWVictoryScreens screens);

        // ------------------------------------------------- The routes to the game's screen
        // The first game's screen is UWGameUI and its windows, the second game's UWGameScreenUw2.

        /// <summary>The game's part of its conversations, one for the scene's UWConversationScreen.</summary>
        IUWConversationGame CreateConversation(UWSceneObjects scene);

        /// <summary>The game's screens and waiting clicks in the order of the frame's input (UWWorldInputLoop).</summary>
        IUWWorldInputGame WorldInput { get; }
    }

    /// <summary>The front end of a game: of the one this start builds (UWInstallation.Game), of the running session, or of
    /// the loaded data - each place asks by what it asked before.</summary>
    public static class UWFrontEnd
    {
        private static readonly IUWGameFrontEnd s_uw1 = new UWFrontEndUw1();

        private static readonly IUWGameFrontEnd s_uw2 = new UWFrontEndUw2();

        public static IUWGameFrontEnd For(UWGame game) => game == UWGame.Uw2 ? s_uw2 : s_uw1;

        /// <summary>The session's game (what UWRunningGame.IsSecondGame asks).</summary>
        public static IUWGameFrontEnd OfSession(UWGameSession session) => For(session.Game.Game);

        /// <summary>The game of the loaded data; the first game's while there is none.</summary>
        public static IUWGameFrontEnd OfData(DataImport data) =>
            For(data != null && data.GameData != null ? data.GameData.Profile.Game : UWGame.Uw1);

        /// <summary>The game of the running world; the first game's in a menu (what UWRunningGame.IsSecondGameWorld asks).</summary>
        public static IUWGameFrontEnd OfWorld(UWGameSession session) => For(session.World.IsSecondGameRunning ? UWGame.Uw2 : UWGame.Uw1);
    }
}
