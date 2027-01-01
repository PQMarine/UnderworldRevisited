using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnderworldRevisited.Setup;
using UnderworldRevisited.Uw1;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.Install;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE SCENE'S START, one way for both games and for every start: the game chosen is found, its files prepared, its data read
    /// (UWLevelArt), its session begun; then its main menu comes up or its world. What only one of the games does is its front
    /// end's (IUWGameFrontEnd). It sits on the level object of the scene, which carries what is drawn of the level too
    /// (UWLevelPicture), and takes the player out of the session when the scene goes.
    /// </summary>
    public class UWSceneStart : UWSceneBehaviour
    {
        // In the original the a_create object trap rolls whether it creates anything at all (see
        // UWTrapRules). That is annoying for testing - four of the five generators on level 1
        // only hit in 20 to 50 percent of cases.
        [SerializeField]
        [Tooltip("Create object traps (a_create object trap) ALWAYS create, instead of rolling as in the original. Testing only.")]
        private bool _alwaysFireCreateObjectTraps;

        /// <summary>See _alwaysFireCreateObjectTraps - test switch, the original
        /// rolls.</summary>
        public bool AlwaysFireCreateObjectTraps
        {
            get { return _alwaysFireCreateObjectTraps; }
        }

        /// <summary>The start's time, for the log.</summary>
        private readonly System.Diagnostics.Stopwatch _watch = new System.Diagnostics.Stopwatch();

        /// <summary>When the start put the busy line up (_watch), -1 where it did not.</summary>
        private long _busyMs = -1L;

        /// <summary>
        /// The scene's start. A COROUTINE (UWBusy: an indicator where it may take long): the
        /// search for the game, its extraction and mods, the search for its saves run on a worker thread, and where they
        /// take longer than UWBusy.WaitBeforeCover the black cover shows the busy line and the frames run until they are
        /// done. A start that finds everything in place goes through in its first frame.
        /// </summary>
        private IEnumerator Start()
        {
            _watch.Restart();

            // The level's picture, before anything can ask for it.
            Scene.Add<UWLevelPicture>(gameObject);

            // BLACK FROM THE FIRST FRAME when the main menu is going to come: otherwise the game UI
            // shows until the menu or the opening takes over. The first logo
            // or UWMainMenu.Show takes it down; the branch without game data below as well.
            if (Scene.GameStart.ShowsMainMenu)
                Scene.Cover.Show();

            // The clock holds are static and survive every scene change. Whoever held the clock
            // before a rebuild - main menu, character creation, [MORE] - would freeze the
            // new scene: black intro, character in mid-air, no movement.
            Scene.Holds.ReleaseAll();

            // The detail level from the options panel, before the palette renderer reads the render
            // mode (see UWGraphicsDetail).
            Scene.Graphics.EnsureApplied();

            // The games the installation holds - the first start looks for the game in the common folders here.
            // Held here: the worker asks no component for it.
            UWInstallation installation = Scene.Installation;
            Task work = Scene.Busy.Begin(installation, () => installation.Offered());

            CoverWhileBusy(work);

            while (!work.IsCompleted)
                yield return null;

            Scene.Busy.End(installation);

            // THE GAME THIS START BUILDS: the one chosen last when
            // the installation holds it - the first start and every switch (UWGameStart.SwitchGame) come through
            // here. Its command keys come with it (UWCommandKeys).
            installation.Game = installation.ChosenGame();
            Scene.Input.ApplySchemeKeys();

            // The mod folder's catalog to the log, and the editor's packages fixed for this start - before any data
            // is read, since they change the game's files (UWMods.PinGameFiles, UWInstallation.DataPath).
            Scene.Mods.ScanAndLog();
            Scene.Mods.PinGameFiles(installation.Game);

            // The game's files (extracted from game.gog on the first start, the mods applied to a copy) and its save folder
            // (another installation's searched for where the game has none) - read by everything below.
            work = Scene.Busy.Begin(installation, installation.Prepare);
            CoverWhileBusy(work);

            while (!work.IsCompleted)
                yield return null;

            Scene.Busy.End(installation);

            if (_busyMs >= 0L)
                Debug.Log("[Game] The start waited " + (_watch.ElapsedMilliseconds - _busyMs) + " ms for its slow part in the background, the busy line up.");

            // The session before stays current until this start's begins; its world is gone.
            Scene.Session.World.IsSecondGameRunning = false;

            if (StartChosenGame())
                yield break;

            // A game that could not start (its data unreadable): the second game shows its menu screen alone,
            // and where that cannot be read either the first game starts instead, as at launch.
            if (!installation.Game.IsPlayable)
            {
                if (ShowScreenOnly())
                    yield break;

                installation.Game = UWGameProfiles.Uw1;
                Scene.Input.ApplySchemeKeys();
                Scene.GameStart.ForgetStart();

                if (StartChosenGame())
                    yield break;
            }

            // Otherwise the screen would stay black forever. No game data: the setup screen asks
            // for the GOG folder and starts the scene again.
            Scene.Cover.Hide();
            UWSetupMenu.ShowFirstRun(Scene);
        }

        /// <summary>Waits UWBusy.WaitBeforeCover for the worker; where it is not done by then, the cover with the busy line goes
        /// up and the start waits for it frame by frame.</summary>
        private void CoverWhileBusy(Task work)
        {
            if (work.Wait(UWBusy.WaitBeforeCover))
                return;

            Scene.Cover.Show(true);

            if (_busyMs < 0L)
                _busyMs = _watch.ElapsedMilliseconds;
        }

        // ------------------------------------------------- The chosen game

        /// <summary>
        /// THE CHOSEN GAME: its data read, its session begun, then its main menu or its world (UWGameStart says which). False where
        /// the data cannot be read or its level is missing.
        /// </summary>
        private bool StartChosenGame()
        {
            if (!ReadData())
                return false;

            long dataMs = _watch.ElapsedMilliseconds;

            // EVERY START IS A NEW SESSION: a new character, a loaded save game and the main menu at launch each get a session
            // of their own, so quest flags, game variables, story flags, the creatures' clock and alarm, the lava quirk, the cast
            // pause, the light colours and the trap log of the previous game cannot leak into this one.
            // The data's reading made it (UWSaveCodec.Load). It begins here.
            Scene.Game.Begin(Scene.Data.Session);

            // THE PLAYER'S RULE SET: an optional rules.json in the game's folder beside settings.json (UWGameFolder), applied to
            // every new session before anything reads a rule - so a key taken out of the file is the original's again with the
            // next start or load. No file is the original's rules; the game never writes one.
            ApplyRules();

            IUWGameFrontEnd frontEnd = UWFrontEnd.For(Scene.Installation.Game.Game);

            if (!Scene.GameStart.ShowsMainMenu)
                return StartWorld(frontEnd);

            // LAUNCH: no world, only the main menu (the last save game is not loaded at start, loading happens from the menu
            // only). Nothing may move until a game is started - the player has no floor to stand on.
            // The logos, the intro and the menu run on the unscaled clock.
            Scene.Holds.Hold(UWClockHolds.NoWorldHold);
            frontEnd.ShowMenu(this);

            Debug.Log("[Game] " + Scene.Installation.Game.Title + ": main menu prepared in " + _watch.ElapsedMilliseconds + " ms (game data "
                + dataMs + " ms).");

            return true;
        }

        /// <summary>
        /// The game's data for this start: with the save chosen, else its untouched world, with the character just made in it.
        /// The help's notes belong to the save. False without a folder of the game's data or where it cannot be read.
        /// </summary>
        private bool ReadData()
        {
            if (!UWInstallation.IsDataFolder(Scene.Installation.DataPath))
            {
                // Not an error any more: the setup screen asks for the GOG folder (UWSetupMenu).
                Debug.Log("No game data found - showing the setup screen.");

                return false;
            }

            try
            {
                Scene.Data = Scene.LevelArt.Load(Scene.GameStart.SavePath);
            }
            catch (System.Exception error)
            {
                Debug.LogWarning("[Game] " + Scene.Installation.Game.Title + ": its data could not be read - " + error);

                return false;
            }

            UWGameSession session = Scene.Data.Session;
            UWNewCharacter newCharacter = Scene.GameStart.TakeNewCharacter();

            if (newCharacter != null)
            {
                session.Start.NewCharacter(newCharacter);
                Debug.Log("[Creation] New character " + newCharacter.Name + ".");
            }

            if (session.World.IsSavegame)
            {
                UWPlayerFile saved = session.PlayerState.Record.File;

                Scene.Game.Notes.LoadFrom(session.World.SavegamePath, session);
                ReportSaveMods();

                if (saved != null)
                    Debug.Log(string.Format("[Savegame] {0} loaded: {1}, level {2}, tile {3}/{4}.",
                        session.World.SavegamePath, saved.Name, saved.Level, saved.TileX, saved.TileY));
            }
            else
                Scene.Game.Notes.Clear(session);

            UWHelpLayout.RestoreAfterLoad(Scene);

            return true;
        }

        /// <summary>
        /// A SAVE OR A NEW CHARACTER: what all levels are drawn with and the scene's components, then the start itself, which is
        /// the session's (UWSessionStart: the level built, the player on his spot, his vitals and his inventory), the body drawn
        /// where the core placed him, and the game's screen around it. False when the level is missing.
        /// </summary>
        private bool StartWorld(IUWGameFrontEnd frontEnd)
        {
            // Every request puts the cover up (UWGameStart). The world is built in this same frame, so nothing half-built
            // becomes visible.
            Scene.Cover.Hide();

            frontEnd.BeforeWorld(Scene);

            // The object atlas, the walls' texture array with its material and Remastered's normals (1.4 s on the first game's
            // 518 textures) are built with the first world, behind the loading cover, not for a menu that draws none of them.
            Scene.LevelArt.Build();
            Scene.Materials.Build();
            AddComponents();

            UWGameSession session = Scene.Session;

            if (!session.Game.Save.Start(session, Scene.Data))
            {
                Debug.LogWarning("[Game] " + Scene.Installation.Game.Title + ": the level to start on is missing.");
                session.World.HasWorld = false;
                session.World.IsSecondGameRunning = false;

                return false;
            }

            if (Scene.PlayerMovement != null)
                Scene.PlayerMovement.FollowMotion();

            frontEnd.ShowWorld(Scene);
            Scene.Saves.SayRestored();

            return true;
        }

        /// <summary>The player's rules.json onto the current session (UWGameSession.ApplyRulesFile): what
        /// it changed goes to the log, every problem as a warning - a malformed file leaves the
        /// original's rules. The debug panel's Place section shows the summary (UWDebugOverlay).</summary>
        private void ApplyRules()
        {
            string rules = UWGameFolder.AdoptLegacyFile(Scene.UserFolder.Path, Scene.Session.Game, UWRulesJson.FileName,
                message => Debug.Log("[Rules] " + message), message => Debug.LogWarning("[Rules] " + message));
            UWRulesReport report = Scene.Session.ApplyRulesFile(rules, Settings.FixOriginalBugs, Settings.RemoveExploits);

            if (!report.Found)
                return;

            if (report.HasProblems)
                Debug.LogWarning("[Rules] " + report.Summary);
            else
                Debug.Log("[Rules] " + report.Summary);

            if (report.Applied.Count > 0)
                Debug.Log("[Rules] taken from " + report.Source + ": " + string.Join(", ", report.Applied));

            foreach (string problem in report.Problems)
                Debug.LogWarning("[Rules] " + problem);
        }

        // ------------------------------------------------- The scene's components

        /// <summary>What every world has beside its level - and the first game's main menu, which comes with the whole interface
        /// behind it. They stay across the level changes.</summary>
        internal void AddComponents()
        {
            // The render paths: the palette path starts by itself as soon as
            // everything is in place (UWPaletteRenderPath.TryStart), Remastered as soon as the
            // dungeon material is there. Remastered's light sources and ground shadows are theirs too
            // (UWRemasterRenderPath).
            Scene.Ensure<UWRenderPathHost>(gameObject);

            // The setup menu's bar, which folds out over the in-game menus:
            // a loaded game starts the scene again and the main menu's instance is gone with it.
            UWSetupMenu.EnsureInGame(Scene.Data, Scene);

            // Monitoring of graphics resources.
            if (GetComponent<UWResourceWatch>() == null)
                gameObject.AddComponent<UWResourceWatch>();

            // The light comes from the player, not from the level.
            Scene.Ensure<UWLighting>(gameObject).Init(Scene.Data);

            // Location and view target, so that places from screenshots can be found again; the jump box and the display of
            // invisible objects.
            Scene.Ensure<UWDebugOverlay>(gameObject);
            Scene.Ensure<UWDebugTools>(gameObject);

            AddPlayerTerrain();
        }

        /// <summary>Water and lava under the player's feet and the automap he writes while walking. Hangs on the body (the object
        /// UWPlayerMovement moves), not on the camera.</summary>
        private void AddPlayerTerrain()
        {
            Camera camera = Camera.main;
            UWPlayerMovement body = camera != null ? camera.GetComponentInParent<UWPlayerMovement>() : null;

            if (body != null)
                Scene.Ensure<UWPlayerTerrain>(body.gameObject).Init(camera.transform);
        }

        // ------------------------------------------------- Other starts

        /// <summary>
        /// The main menu screen of a game the port cannot play yet: no world, no
        /// data read beyond the screen, the menu bar over it to switch back. False when the screen cannot
        /// be read.
        /// </summary>
        private bool ShowScreenOnly()
        {
            UWSettings settings = Scene.Tuning;
            string data = Scene.Installation.DataPath;
            UWPicture screen = null;

            try
            {
                if (UWInstallation.IsDataFolder(data))
                    screen = UWScreensUw2.MainMenu(data);
            }
            catch (System.Exception error)
            {
                Debug.LogWarning("[Game] " + Scene.Installation.Game.Title + ": " + error.Message);
            }

            Camera camera = Camera.main;

            if (screen == null || camera == null)
            {
                Debug.LogWarning("[Game] No main menu screen of " + Scene.Installation.Game.Title + " in " + (data ?? "(no data)")
                    + " - starting " + UWGameProfiles.Uw1.Title + ".");

                return false;
            }

            Scene.Holds.Hold(UWClockHolds.NoWorldHold);

            // The first game's music may still play from the menu the switch came from; the second's is
            // not read yet.
            Scene.Audio.StopMusic();

            FilterMode filter = settings != null ? settings.TextureFilterMode : FilterMode.Point;

            Scene.Ensure<UWMainMenu>(camera.gameObject).ShowScreenOnly(UWTextureFactory.FromPicture(screen, filter, "UW2 main menu"));

            Debug.Log("[Game] " + Scene.Installation.Game.Title + ": its main menu screen only (the game could not start).");

            return true;
        }

        /// <summary>
        /// A SAVE MADE WITH OTHER MODS: where the loaded save's record (UWHelpNotes.SavedMods) and the
        /// editor's packages applied now differ, the message window says so once the game stands - which ones are missing
        /// and which are new - and the log keeps it. Nothing for a save without a record.
        /// </summary>
        private void ReportSaveMods()
        {
            List<string> lines = Scene.Mods.SaveDifference(Scene.Game.Notes.SavedMods, Scene.Installation.Game);

            if (lines != null)
                StartCoroutine(ReportWhenReady(lines));
        }

        private IEnumerator ReportWhenReady(List<string> lines)
        {
            // The message window is there a few frames after the scene starts; give up after a few seconds.
            for (int frame = 0; frame < 600 && Scene.GameUi == null; frame++)
                yield return null;

            yield return null;

            if (Scene.GameUi == null)
                yield break;

            foreach (string line in lines)
                Scene.Scroll.AddMessage(line);
        }

        // ------------------------------------------------- The scene's end

        /// <summary>
        /// THE SCENE GOES, AND ITS PLAYER WITH IT: the session stays current until the
        /// next scene's start has read its own, and in between nothing of this scene answers as the player -
        /// the vitals, the inventory, the motion and the light are this scene's components'.
        /// </summary>
        private void OnDestroy()
        {
            Scene.Session.PlayerState.Clear();

            // The view's black ends with the scene: its input and night holds go, a blink's end runs.
            Scene.Session.Black.Drop();

            // The scene's world goes with it: the next scene starts without one. Its
            // motion too: the next level's build makes its cores afresh.
            Scene.Session.World.HasWorld = false;
            Scene.Session.World.DropMotion();

            // A death cut off with the scene is over.
            if (Scene.Session.Flow.IsDying)
                Scene.Session.Flow.EndDeath();
        }
    }
}
