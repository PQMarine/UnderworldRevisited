using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE GAME THAT RUNS, as the engine's side holds it: its session, from its begin to its end. One for the program, on the
    /// scene's objects (UWSceneObjects.Game, and its session short as UWSceneObjects.Session).
    ///
    /// WHO KEEPS A SESSION AND WHO ASKS FOR IT: a session's ports and their parts are made with it and keep it, they live as
    /// long as it does. EVERYTHING ELSE ASKS THE SCENE'S OBJECTS EACH TIME and keeps none: a scene's components are there
    /// before its game begins, the program's own objects outlive many games, and a kept session would go on answering for the
    /// game before.
    ///
    /// ONE START, ONE END: a game's session begins with Begin (UWFrontEndUw1, UWFrontEndUw2) and ends with End, called at the
    /// one point every leaving path goes through (UWGameStart.EndSession: a load, a new character, the main menu, a switch of
    /// game, a new installation, the test runners).
    /// </summary>
    public sealed class UWRunningGame
    {
        private readonly UWSceneObjects _scene;

        private UWGameSession _session;

        public UWRunningGame(UWSceneObjects scene)
        {
            _scene = scene;
            Notes = new UWHelpNotes(scene.Mods);
        }

        /// <summary>What a save keeps beside the original's files: the player's notes, the action bar, the open bags.</summary>
        public UWHelpNotes Notes { get; }

        /// <summary>
        /// The session of the running game. Never null: before the first start (the setup screen, the first frames of a scene,
        /// an editor window) it is an empty session of its own - THE FIRST GAME'S, named here, the one place that picks a game
        /// nobody asked for. After End the old session stays for whatever still reads it until the next Begin, but no tick
        /// runs it.
        /// </summary>
        public UWGameSession Session
        {
            get
            {
                if (_session == null)
                    Take(new UWGameSession(UWGameProfiles.Uw1, _scene.Program));

                return _session;
            }
        }

        /// <summary>Whether a session is between its Begin and its End: only then the game tick runs it (UWGameTickDriver).</summary>
        public bool HasBegun { get; private set; }

        /// <summary>A session made by the save codec (DataImport.LoadGame) begins: the tick runs it from now on.</summary>
        public void Begin(UWGameSession session)
        {
            Take(session);
            HasBegun = session != null;
        }

        /// <summary>THE ONE PLACE THE FRONT END'S PORTS ARE REGISTERED: with every session this class takes up, its game's
        /// (IUWGameFrontEnd.RegisterPorts), so none runs without them.</summary>
        private void Take(UWGameSession session)
        {
            _session = session;

            if (session != null)
                UWFrontEnd.For(session.Game.Game).RegisterPorts(session, _scene);
        }

        /// <summary>The game is left: no tick runs its session any more, and the program's holds and the talking flag go with it
        /// (UWProgramRun.EndGame; the engine's time scale follows, UWClockHolds).</summary>
        public void End()
        {
            HasBegun = false;
            _scene.Program.EndGame();
        }

        // ------------------------------------------------- Which game runs

        /// <summary>The running session's game is the second - for every place that runs inside a world, where it is what
        /// IsSecondGameWorld answers.</summary>
        public bool IsSecondGame => Session.Game.Game == UWGame.Uw2;

        /// <summary>A world of either game runs.</summary>
        public bool IsWorldRunning => Session.World.IsRunning;

        /// <summary>A world of the second game runs: false in its main menu. For the places that also run in a main menu (the
        /// pointer, the mouse buttons, the setup menu).</summary>
        public bool IsSecondGameWorld => Session.World.IsSecondGameRunning;
    }
}
