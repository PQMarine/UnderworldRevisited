using UnityEngine;
using UnityEngine.SceneManagement;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// STARTING AND LEAVING A GAME, ONE WAY FOR BOTH: every load of a save, every new character's start and every way back to
    /// the main menu asks here, whichever game runs. Each restarts the scene, and THE START REQUEST - what to start, from
    /// which save, with which new character - is kept here across the restart for the next scene's start (UWSceneStart takes
    /// it; the main menu and the opening read where this scene came from).
    ///
    /// ONE FOR THE PROGRAM (UWSceneObjects.GameStart), as the request outlives the scene.
    ///
    /// SWITCHING BETWEEN THE GAMES is a start too: the installation's game.gog holds both (UWInstallation.Offered); the Game
    /// window of the menu bar offers the ones it holds, and a switch is the same as a new start - the choice is kept in
    /// settings.json (UWUserSettings.Game) and the scene starts again, so the start builds the chosen game on the one
    /// path every start takes (UWSceneStart: UWInstallation.ChosenGame, then the data of that game, or its main menu
    /// screen only where the second game's start fails, IUWGameProfile.IsPlayable). Offered over the main menu only, as the game
    /// folder is: in a running game a switch would end it without the question whether to save, which the original's Quit does
    /// not ask either.
    /// </summary>
    public sealed class UWGameStart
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
        /// main menu stays away and the opening is left out after a load or a new character (ShowsMainMenu,
        /// UWSplashSequence.OnStart).</summary>
        public KindEnum StartedFrom { get; private set; }

        /// <summary>The save this scene was started from, or null.</summary>
        public string SavePath { get; private set; }

        /// <summary>The new character of the game chosen, taken once by the scene's start (UWSessionStart.NewCharacter).</summary>
        private UWNewCharacter _newCharacter;

        /// <summary>The game the next start belongs to: the one chosen (UWInstallation.Game, what ChosenGame made it).</summary>
        private bool IsUw2 => _scene.Installation.Game.Game == UWGame.Uw2;

        private readonly UWSceneObjects _scene;

        public UWGameStart(UWSceneObjects scene)
        {
            _scene = scene;
        }

        /// <summary>A launch, not a loaded save and no new character: the main menu comes up by itself.</summary>
        public bool ShowsMainMenu => StartedFrom == KindEnum.None;

        /// <summary>The second game's opening has been shown in this run (UWSplashSequence): it plays once.</summary>
        public bool OpeningShownUw2 { get; set; }

        /// <summary>The next start leaves the opening out: a game left for the menu, or the other game chosen.</summary>
        private bool _skipOpeningOnce;

        // ------------------------------------------------- The requests

        /// <summary>
        /// Loads the save in folder (a slot or any folder with a LEV.ARK - the smoke run's scratch slots). The first game
        /// refuses a folder without LEV.ARK or without a PLAYER.DAT that can be read (false: "There is no saved game there."):
        /// without the character's record the counter of the talismans reads 0, and the game's end would begin. The second
        /// game's callers asked before.
        /// </summary>
        public bool LoadSave(string folder)
        {
            if (!IsUw2 && (string.IsNullOrEmpty(folder) || !System.IO.File.Exists(System.IO.Path.Combine(folder, "LEV.ARK"))))
                return false;

            if (!IsUw2 && UWPlayerRecordUw1.Load(folder) == null)
            {
                Debug.LogWarning("[Session] " + folder + " is not loaded: its PLAYER.DAT is missing or too short.");

                return false;
            }

            Forget();
            StartedFrom = KindEnum.Save;
            SavePath = folder;

            Debug.Log("[Session] Loading " + folder + " - rebuilding scene.");
            Restart();

            return true;
        }

        /// <summary>LoadSave for slot slot (1 to 4) under root.</summary>
        public bool LoadSlot(string root, int slot)
        {
            if (!IsUw2 && !UWSavegameSlots.Exists(root, slot))
                return false;

            return LoadSave(UWSavegameSlots.GetSlotPath(root, slot));
        }

        /// <summary>The character just made starts the game chosen (the creation's "Yes").</summary>
        public void StartNewCharacter(UWNewCharacter character)
        {
            Forget();
            StartedFrom = KindEnum.NewCharacter;
            _newCharacter = character;

            Debug.Log("[Session] Starting a game of " + _scene.Installation.Game.Title + ".");
            Restart();
        }

        /// <summary>
        /// THE GAME IS LEFT FOR THE MAIN MENU (the options' Quit, the victory, the final death, the second game's ending):
        /// the scene starts again without a game, as at launch, and the menu gets a session of its own (UWSceneStart).
        /// The request is cleared, so the restart loads nothing, and the opening (logos, title) is left out once. The held
        /// water voice outlives the scene (UWAudioMixer); it is stopped at the one leaving point (EndSession).
        /// </summary>
        public void LeaveToMainMenu()
        {
            Debug.Log("[Session] Leaving the game for the main menu.");

            ForgetStart();
            _skipOpeningOnce = true;
            Restart();
        }

        /// <summary>
        /// Keeps game as the chosen one and starts the scene again, which builds it. Nothing for the game already running.
        /// NO OPENING AFTER A SWITCH: with the opening on, every switch to the first game would play its logos and title again,
        /// about 13 s; the second game's plays once a run.
        /// </summary>
        public void SwitchGame(IUWGameProfile game)
        {
            if (game == null || game == _scene.Installation.Game)
                return;

            _scene.Settings.Game = game == UWGameProfiles.Uw1 ? string.Empty : game.Game.ToString();
            _scene.Settings.Save();

            Debug.Log("[Game] Switching to " + game.Title + ".");

            _switchedAt = Time.realtimeSinceStartup;
            _skipOpeningOnce = true;
            StartOver();
        }

        /// <summary>The scene starts again as at launch: a switch of game, or a new installation (UWSetupMenu), so the restart
        /// does not load the save the run had come from.</summary>
        public void StartOver()
        {
            ForgetStart();
            Restart();
        }

        /// <summary>Whatever this run was started from stays behind (SwitchGame, LeaveToMainMenu): the next
        /// start is a launch.</summary>
        public void ForgetStart()
        {
            Forget();
            StartedFrom = KindEnum.None;
        }

        /// <summary>A character creation opens: the start of the last new game is long done (its flag left standing would make
        /// the menu believe this creation had started a game when Escape closed it).</summary>
        public void CreationOpened()
        {
            if (StartedFrom == KindEnum.NewCharacter)
                StartedFrom = KindEnum.None;
        }

        private void Forget()
        {
            SavePath = null;
            _newCharacter = null;
        }

        private void Restart()
        {
            // With the busy line (UWBusy): this frame shows it before the new start stops to load.
            _scene.Cover.Show(true);
            EndSession();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>
        /// THE ONE LEAVING POINT: every path that leaves the running game for a new start goes through here right before the
        /// scene is loaded again - a load, a new character, the main menu (the final death and the ending too), a switch of
        /// game (SwitchGame), a new installation (UWSetupMenu), the test runners. The session ends (UWRunningGame.End: no tick
        /// runs it any more, the core's holds and talking flag go), and the scene's statics of a game are reset here, at one
        /// point: the held time (Time.timeScale follows the empty holds), the first game's talk flags (its screen has no
        /// OnDestroy), the water's held voice (it outlives the scene in the mixer, so it would rush on into a loaded save or the
        /// other game until the new scene's water check). The second game's running flag stays the start's (reset in
        /// UWSceneStart): the old scene's components still run the rest of this frame.
        /// </summary>
        public void EndSession()
        {
            _scene.Game.End();
            _scene.Holds.ReleaseAll();
            _scene.Screens.ConversationGone();
            _scene.Audio.StopWaterLoop();
        }

        // ------------------------------------------------- Taken by the scene's start

        /// <summary>The new character, once.</summary>
        public UWNewCharacter TakeNewCharacter()
        {
            UWNewCharacter character = _newCharacter;

            _newCharacter = null;

            return character;
        }

        /// <summary>Whether this start leaves the opening out, once.</summary>
        public bool TakeSkippedOpening()
        {
            bool skipped = _skipOpeningOnce;

            _skipOpeningOnce = false;

            return skipped;
        }

        /// <summary>When the last switch was asked for (Time.realtimeSinceStartup), or below 0 before any: the main menu tells the
        /// log how long the way to it took (UWMainMenu.Show).</summary>
        private float _switchedAt = -1f;

        /// <summary>The switch's time taken by the menu that ended it, so the next show is not counted again.</summary>
        public float TakeSwitchTime()
        {
            float at = _switchedAt;

            _switchedAt = -1f;

            return at < 0f ? -1f : Time.realtimeSinceStartup - at;
        }
    }
}
