using System.Collections.Generic;
using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Setup;
using UnderworldRevisited.Uw1;
using UnderworldRevisited.Uw2;
using UnderworldRevisited.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE SCENE'S OBJECTS, handed to everybody who works with them: the scene's start, the player, the interface and the other
    /// services of the scene. Nobody searches the scene. A service is known here from the moment its scene is loaded (Loaded)
    /// or it is added to an object (Add), and every component gets this object handed at the same moment
    /// (UWSceneBehaviour.Scene).
    ///
    /// ONE FOR THE PROGRAM, made by UWProgramStart: the clock, the pointer and the session's ports live longer than one scene
    /// and keep it. Its answers follow the scene that is loaded: a service is null before its scene is loaded, after it is
    /// destroyed and WHILE ITS OBJECT IS SWITCHED OFF. The last is a rule the callers rely on: noclip switches the player's
    /// body off, and with it the interface and everything else on the camera is not there.
    /// </summary>
    public sealed class UWSceneObjects
    {
        private readonly List<UWSceneBehaviour> _found = new List<UWSceneBehaviour>();

        private UWNoclipCamera _noclipCamera;

        private UWSceneStart _sceneStart;
        private UWLevelPicture _levelPicture;
        private UWCharacter _character;
        private UWInventory _inventory;
        private UWGameUI _gameUi;
        private UWItemDrag _itemDrag;
        private UWIntroPlayer _introPlayer;
        private UWControlScheme _controlScheme;
        private UWLighting _lighting;
        private UWPlayerMovement _playerMovement;
        private UWMainMenu _mainMenu;
        private UWConversationScreen _conversation;

        // Known while their object is switched off.
        private UWRemoteCamera _remoteCamera;
        private UWRoamingSight _roamingSight;
        private UWHelpWindow _help;
        private UWDebugTools _debugTools;
        private UWDoorShutSounds _doorShutSounds;
        private UWRenderPathHost _renderPaths;
        private UWWorldResolution _worldResolution;

        /// <summary>The interface without a scheme component.</summary>
        private readonly UWClassicUiScheme _uiWithoutScheme;

        public UWSceneObjects()
        {
            UserFolder = new UWUserFolder();

            UWUserSettingsPort settingsPort = new UWUserSettingsPort(UserFolder);

            Settings = new UWDataImport.UWData.UWUserSettings(settingsPort);
            Input = new UWInput(this);
            settingsPort.KeysChanged = Input.Bindings.Follow;
            _uiWithoutScheme = new UWClassicUiScheme(null, Input);
            Mods = new UWMods(UserFolder);
            Updates = new UWUpdateChecker(Settings, UserFolder);
            Graphics = new UWGraphicsDetail(this);
            Audio = new UWAudioService(this);
            SoundOptions = new UWSoundOptions(Settings, Audio);
            Busy = new UWBusy();
            Cover = new UWLoadingCover(Busy);
            Installation = new UWDataImport.Install.UWInstallation(new UWInstallationPort(UserFolder, Mods, () => Tuning, Busy), Settings, Program.Script);
            GameStart = new UWGameStart(this);
            Game = new UWRunningGame(this);
            Modern = new UWModernUi(this);
            Uw2 = new UWSceneUw2(this);
            Sight = new UWWorldSight(this);
            Saves = new UWSessionSaves(this);
            WorldInput = new UWWorldInput(this);
            Scroll = new UWMessageLog(this);
            Prompts = new UWPromptController(this);
            Controller = new UWSessionController(this);
            InputLayers = NewInputLayers();
            PointerLayers = new UWDataImport.UWData.UWPointerLayers();
            LevelArt = new UWLevelArt(this);
            Materials = new UWLevelMaterials(this);
            Effects = new UWEffectPictures(this);
        }

        // ------------------------------------------------- The program

        /// <summary>The program run: handed to every session the game makes, which plays in it (UWGameSession.Program).</summary>
        public UWDataImport.UWData.UWProgramRun Program { get; } = new UWDataImport.UWData.UWProgramRun();

        /// <summary>The program's holds: every pause is a named one, the world stands while any is there. They outlive the
        /// scene, so a scene's start lets them all go - the screens that held them are gone.</summary>
        public UWDataImport.UWData.UWClockHolds Holds => Program.ClockHolds;

        /// <summary>Where the port keeps its own files.</summary>
        public UWUserFolder UserFolder { get; }

        /// <summary>The mod folder and what is in force of it.</summary>
        public UWMods Mods { get; }

        /// <summary>The check for a newer release.</summary>
        public UWUpdateChecker Updates { get; }

        /// <summary>Starting and leaving a game, and the request that outlives the scene.</summary>
        public UWGameStart GameStart { get; }

        /// <summary>The player's settings (settings.json).</summary>
        public UWDataImport.UWData.UWUserSettings Settings { get; }

        private UWSettings _tuning;

        /// <summary>The test runs (the assembly UnderworldRevisited.Diagnostics), null in a program built without them.</summary>
        public IUWTestRuns TestRuns { get; set; }

        /// <summary>The project's own values (the settings asset): what the player does not choose. Null without the asset.
        /// </summary>
        public UWSettings Tuning
        {
            get
            {
                // By reference: the background start asks it too (UWBusy), and the asset loaded from Resources is never
                // destroyed, so Unity's own comparison has nothing to add.
                if ((object)_tuning == null)
                    _tuning = UWSettings.Load();

                return _tuning;
            }
        }

        /// <summary>How the world is drawn: the mode, its effects, the path that draws.</summary>
        public UWGraphicsDetail Graphics { get; }

        /// <summary>The sound: effects, music, instruments.</summary>
        public UWAudioService Audio { get; }

        /// <summary>Music and sound as the player sets them.</summary>
        public UWSoundOptions SoundOptions { get; }

        /// <summary>The game this start builds and its folders. One for the program.</summary>
        public UWDataImport.Install.UWInstallation Installation { get; }

        /// <summary>What the Game window's search for installations found in this run.</summary>
        public UWFoundInstallations FoundInstallations { get; } = new UWFoundInstallations();

        /// <summary>What the port is busy with while the screen is black.</summary>
        public UWBusy Busy { get; }

        /// <summary>The black cover over a start and a fade.</summary>
        public UWLoadingCover Cover { get; }

        /// <summary>Which screens are up and hold the keys.</summary>
        public UWOpenScreens Screens { get; } = new UWOpenScreens();

        /// <summary>The game's data and what is built from it for every level, kept across the scenes.</summary>
        public UWLevelArt LevelArt { get; }

        /// <summary>The rule loops of the game tick, by its stages.</summary>
        public UWTickStages Stages { get; } = new UWTickStages();

        /// <summary>The game's printed documents in the help.</summary>
        public UWManual Manual { get; } = new UWManual();

        // ------------------------------------------------- The services

        /// <summary>The object carrying UWSceneStart, UWLevelPicture, UWLighting and the palette renderer.</summary>
        public GameObject LevelObject => ObjectOf(SceneStart);

        /// <summary>The player's body, which UWPlayerMovement moves.</summary>
        public GameObject Player => ObjectOf(PlayerMovement);

        /// <summary>The free camera of the debug tools.</summary>
        public GameObject SpectatorCamera => ObjectOf(Live(_noclipCamera));

        /// <summary>The camera that shows the world: the main camera, else the spectator camera,
        /// else null.</summary>
        public Camera ActiveCamera
        {
            get
            {
                if (Camera.main != null)
                    return Camera.main;

                GameObject spectator = SpectatorCamera;

                return spectator != null ? spectator.GetComponent<Camera>() : null;
            }
        }

        /// <summary>
        /// The camera currently rendering: the detached one while one is running, otherwise the
        /// player character's, otherwise the tools' spectator camera.
        ///
        /// WHAT IS MEANT IS THE VIEWPOINT, not the player. Whoever wants to know where the FIGURE stands
        /// still asks Camera.main - it stays with the body, even while a detached
        /// camera is running. That is exactly why creatures do not follow the flying
        /// camera during Roaming Sight.
        /// </summary>
        public Camera ViewCamera
        {
            get
            {
                UWRemoteCamera remote = RemoteCamera;

                if (remote != null && remote.IsActive && remote.ViewCamera != null)
                    return remote.ViewCamera;

                return ActiveCamera;
            }
        }

        public UWSceneStart SceneStart => Live(_sceneStart);

        /// <summary>The level as it is drawn, null until the scene's start.</summary>
        public UWLevelPicture LevelPicture => Live(_levelPicture);

        /// <summary>The pictures of the objects of the level drawn, null without one.</summary>
        public UWWorldView Pictures => LevelPicture != null ? LevelPicture.Objects : null;

        /// <summary>The picture of a thing or a creature while it is in the world, else null.</summary>
        public UWEntityInfo PictureOf(UWDataImport.UWData.UWObject obj)
        {
            UWWorldView pictures = Pictures;

            return obj != null && pictures != null && pictures.TryGetEntity(obj, out UWEntityInfo entity) && entity != null ? entity : null;
        }

        /// <summary>The materials the world is drawn with, made anew with every scene that shows one.</summary>
        public UWLevelMaterials Materials { get; private set; }

        /// <summary>The effects' pictures and what flies.</summary>
        public UWEffectPictures Effects { get; }

        /// <summary>The game's data this scene plays, null until its start has read it.</summary>
        public UWDataImport.DataImport Data { get; set; }

        /// <summary>The level in play, null before one is built (the main menu has none).</summary>
        public UWDataImport.UWData.UWLevel Level => Data != null ? Data.Session.World.CurrentLevel : null;

        /// <summary>The number of the level in play, zero-based; 0 without a level.</summary>
        public int LevelIndex => Level != null ? Data.Session.World.LevelIndex : 0;

        /// <summary>
        /// The first game's character, on the player's camera. NULL IN THE SECOND GAME'S WORLD: its front
        /// end takes the component out of that scene (UWFrontEndUw2.RemoveFirstGameCharacter), where it
        /// would stand idle with vitals nothing runs. Whoever needs the place of the eye in both games asks PlayerEye.
        /// </summary>
        public UWCharacter Character => Live(_character);

        /// <summary>
        /// THE PLAYER'S CAMERA OBJECT, the eye: where UWGameUI sits in both games, and in the first game UWCharacter on
        /// the same object. The drawn eye, not the
        /// rules' place (the world's Player answers that from the motion core); null without the object. No rule reads it
        /// but the culling's centre before a motion core is made (UWSessionWorld.PlayerTile).
        /// </summary>
        public Transform PlayerEye
        {
            get
            {
                UWGameUI eye = GameUi;

                return eye != null ? eye.transform : null;
            }
        }

        public UWInventory Inventory => Live(_inventory);

        public UWGameUI GameUi => Live(_gameUi);

        public UWItemDrag ItemDrag => Live(_itemDrag);

        public UWIntroPlayer IntroPlayer => Live(_introPlayer);

        public UWControlScheme ControlScheme => Live(_controlScheme);

        public UWLighting Lighting => Live(_lighting);

        public UWPlayerMovement PlayerMovement => Live(_playerMovement);

        public UWMainMenu MainMenu => Live(_mainMenu);

        /// <summary>The conversation of either game; whether one is open says Screens.IsConversationOpen.</summary>
        public UWConversationScreen Conversation => There(_conversation);

        /// <summary>The world on the level object (UWWorld), made when
        /// missing; null without a level object.</summary>
        public UWWorld World => UWWorld.Of(this);

        /// <summary>The game that runs, its begin and its end.</summary>
        public UWRunningGame Game { get; }

        /// <summary>The running game's session. ASKED EACH TIME, NOT KEPT: every load is a new one (UWRunningGame).</summary>
        public UWDataImport.UWData.UWGameSession Session => Game.Session;

        /// <summary>The modern interface of both games: its windows, their layout and their pointer. ITS WINDOWS STAY KNOWN WHILE
        /// THEIR OBJECT IS SWITCHED OFF, unlike the services.</summary>
        public UWModernUi Modern { get; }

        /// <summary>What the eye sees of the world, for the look, the use and the talk of both games.</summary>
        public UWWorldSight Sight { get; }

        /// <summary>The player's clicks and keys into the world, of both games.</summary>
        public UWWorldInput WorldInput { get; private set; }

        /// <summary>The message scroll, one for both games and made anew with every scene.</summary>
        public UWMessageLog Scroll { get; private set; }

        /// <summary>The scroll's questions, the yes/no and the mantra, for both games and made anew with every scene.</summary>
        public UWPromptController Prompts { get; private set; }

        /// <summary>What the screens decide together: the commands and the fight, partway through an action, the holds of a
        /// conversation. For both games and made anew with every scene.</summary>
        public UWSessionController Controller { get; private set; }

        /// <summary>What can have the input, topmost first: whose Escape, pad press and keys the frame's are. For both games and
        /// made anew with every scene; its windows join as they come into it (UWSceneBehaviour.JoinInput).</summary>
        public UWDataImport.UWData.UWInputLayers InputLayers { get; private set; }

        /// <summary>What lies under the pointer, topmost first: whose the click and the wheel are. For both games and made anew with
        /// every scene; its windows join as they come into it (UWSceneBehaviour.JoinPointer).</summary>
        public UWDataImport.UWData.UWPointerLayers PointerLayers { get; private set; }

        /// <summary>Saving, restoring and leaving a game, for both games.</summary>
        public UWSessionSaves Saves { get; }

        /// <summary>What only the second game has in the scene: its screen, its conversation, its map.</summary>
        public UWSceneUw2 Uw2 { get; }

        /// <summary>
        /// Is the main menu, a character creation or the second game's map showing? Then the only pointer is theirs, and the
        /// special keys F11 and N stay silent (DebugFunctions). Otherwise, typing the name
        /// would toggle brightness and spectator mode as a side effect. The game's own keys ask
        /// UWOpenScreens.IsBeforeGame, which leaves the map out: the font switches over it in both games.
        /// </summary>
        public bool IsScreenMenuOpen => Screens.IsBeforeGame || Uw2.IsMapOpen;

        // ------------------------------------------------- Known while switched off

        /// <summary>
        /// THE CONTROL SCHEME WHEREVER ITS OBJECT IS: it stays known while the player object is switched off (noclip), where
        /// ControlScheme is null. The holds and the player's controls are asked here. Null without a scheme component - the main
        /// menu, a scene before the player exists.
        /// </summary>
        public UWControlScheme Scheme => There(_controlScheme);

        /// <summary>
        /// THE ONE SCHEME TEST. Callers ask this instead of their own cached component or ControlScheme, each with its own null
        /// rule; all of them read the same UWControlScheme.Current. Null-safe: without a scheme component it is the Original
        /// scheme.
        ///
        /// Where a caller holds its own reference it keeps that reference's null check: ControlScheme is null while the player
        /// object is off (noclip), and the caller's answer for that case stays as it is. Not a scheme test: the change detection
        /// of UWPlayerLook and the scheme selector of UWSetupMenu.
        /// </summary>
        public bool IsModernScheme => Scheme != null && Scheme.Current == UWControlScheme.SchemeEnum.Modern;

        /// <summary>
        /// THE INTERFACE THE GAME LOGIC TALKS TO: UWClassicUiScheme or UWModernUiScheme, swapped with the scheme - the game logic
        /// asks it what the interface in force does instead of testing IsModernScheme and branching (IUWUiScheme). The same null
        /// rule as there: without a scheme component it is the classic one.
        /// </summary>
        public IUWUiScheme UiScheme => Scheme != null ? Scheme.Ui : _uiWithoutScheme;

        /// <summary>The right button makes the classic walk jump and does nothing else (UWPlayerInput.ConsumesRightClick), also
        /// asked while the player object is switched off.</summary>
        public bool JumpTakesRightClick
        {
            get
            {
                UWPlayerInput input = _playerMovement != null ? _playerMovement.PlayerInput : null;

                return input != null && input.ConsumesRightClick();
            }
        }

        /// <summary>The input: the pointer, the buttons, the keys and the gamepad. One for the program.</summary>
        public UWInput Input { get; }

        /// <summary>The player's controls, the scheme's; null without a scheme component. What UWInput reads.</summary>
        public UWControls PlayerControls => Scheme != null ? Scheme.Controls : null;

        /// <summary>The detached camera, null until one was asked for (UWRemoteCamera.Ensure).</summary>
        public UWRemoteCamera RemoteCamera => There(_remoteCamera);

        /// <summary>Roaming Sight's view, null until the spell was cast in this scene.</summary>
        public UWRoamingSight RoamingSight => There(_roamingSight);

        /// <summary>Whether the player's view is roaming right now (either game's) - the options button does not open meanwhile
        /// (UWHudOptions), as in the original.</summary>
        public bool IsRoaming => RoamingSight != null && RoamingSight.IsRunning;

        /// <summary>Escape ended the roaming view in this very frame - the game's key routing (UWGameUI) must not open the menu
        /// with the same press, as it does not for a cancelled dream.</summary>
        public bool RoamingEndedByEscape => RoamingSight != null && RoamingSight.EndedByEscapeThisFrame;

        public UWHelpWindow Help => There(_help);

        /// <summary>The help has the keyboard - typing in the notes or reading the manual (UWHelpWindow.BlocksGameKeys, see
        /// UWInputLayers.HoldsLetters).</summary>
        public bool HelpBlocksGameKeys => Help != null && Help.BlocksGameKeys;

        /// <summary>The debug tools, null before the scene's start made them.</summary>
        public UWDebugTools DebugTools => There(_debugTools);

        /// <summary>Is the debug tools' tab open? Then the special keys stay silent, see UWInput.IsTextEntryActive.</summary>
        public bool IsDebugToolsOpen => DebugTools != null && DebugTools.IsOpen;

        /// <summary>The render paths on the level object, null while no level object has started.</summary>
        public UWRenderPathHost RenderPaths => There(_renderPaths);

        /// <summary>The world at the original's resolution; one for the program.</summary>
        public UWWorldResolution WorldResolution => There(_worldResolution);

        /// <summary>The sounds of doors falling shut in this scene, made when the first door asks.</summary>
        public UWDoorShutSounds DoorShutSounds => There(_doorShutSounds) ?? Add<UWDoorShutSounds>(new GameObject("UW Door Shut Sounds"));

        /// <summary>The world's derived texture arrays, kept across the scenes.</summary>
        public UWTextureCache TextureCache { get; } = new UWTextureCache();

        // ------------------------------------------------- Coming in

        /// <summary>
        /// A scene is loaded (SceneManager.sceneLoaded: after every Awake and OnEnable of it, before the first Start). Its
        /// services are known first, then every component gets this object, so each finds the others whatever the order.
        /// Switched-off objects count too.
        /// </summary>
        public void Loaded(Scene scene)
        {
            WorldInput = new UWWorldInput(this);
            Scroll = new UWMessageLog(this);
            Prompts = new UWPromptController(this);
            Controller = new UWSessionController(this);
            InputLayers = NewInputLayers();
            PointerLayers = new UWDataImport.UWData.UWPointerLayers();
            Materials = new UWLevelMaterials(this);
            Data = null;
            _found.Clear();

            foreach (GameObject root in scene.GetRootGameObjects())
                _found.AddRange(root.GetComponentsInChildren<UWSceneBehaviour>(true));

            TakeFound();
        }

        /// <summary>The layers of a new scene, with the program's own in them, which no scene hands in.</summary>
        private UWDataImport.UWData.UWInputLayers NewInputLayers()
        {
            UWDataImport.UWData.UWInputLayers layers = new UWDataImport.UWData.UWInputLayers();

            layers.Join(UWDataImport.UWData.UWInputLayer.Rebind, () => Input.Bindings.HoldsKeys);
            layers.Join(UWDataImport.UWData.UWInputLayer.LetterGrid, () => Input.Letters != null && Input.Letters.IsShown);
            layers.Join(UWDataImport.UWData.UWInputLayer.KitText, () => UWKitRows.IsTyping);

            return layers;
        }

        /// <summary>AddComponent for the scene's components: the new one is known here and has this object when the call returns.
        /// NOT YET IN ITS Awake AND OnEnable, which the engine runs inside AddComponent. Components its Awake added are taken
        /// along.</summary>
        public T Add<T>(GameObject host) where T : UWSceneBehaviour
        {
            T added = host.AddComponent<T>();

            _found.Clear();

            foreach (UWSceneBehaviour component in host.GetComponents<UWSceneBehaviour>())
            {
                if (component.Scene == null)
                    _found.Add(component);
            }

            TakeFound();

            return added;
        }

        /// <summary>The scene's component on this object, added where it is missing.</summary>
        public T Ensure<T>(GameObject host) where T : UWSceneBehaviour
        {
            T there = host.GetComponent<T>();

            return there != null ? there : Add<T>(host);
        }

        /// <summary>A component of the program's own, on an object that stays across the scenes (UWProgramStart).</summary>
        public void Take(UWSceneBehaviour component)
        {
            Keep(component);
            component.Enter(this);
        }

        private void TakeFound()
        {
            UWSceneBehaviour[] found = _found.ToArray();

            _found.Clear();

            foreach (UWSceneBehaviour component in found)
                Keep(component);

            foreach (UWSceneBehaviour component in found)
                component.Enter(this);
        }

        /// <summary>A service takes its place; everything else only gets this object.</summary>
        private void Keep(UWSceneBehaviour component)
        {
            switch (component)
            {
                case UWNoclipCamera noclipCamera: _noclipCamera = noclipCamera; break;
                case UWSceneStart sceneStart: _sceneStart = sceneStart; break;
                case UWLevelPicture levelPicture: _levelPicture = levelPicture; break;
                case UWCharacter character: _character = character; break;
                case UWInventory inventory: _inventory = inventory; break;
                case UWGameUI gameUi: _gameUi = gameUi; break;
                case UWItemDrag itemDrag: _itemDrag = itemDrag; break;
                case UWIntroPlayer introPlayer: _introPlayer = introPlayer; break;
                case UWControlScheme controlScheme: _controlScheme = controlScheme; break;
                case UWLighting lighting: _lighting = lighting; break;
                case UWPlayerMovement playerMovement: _playerMovement = playerMovement; break;
                case UWMainMenu mainMenu: _mainMenu = mainMenu; break;
                case UWConversationScreen conversation: _conversation = conversation; break;
                case UWRemoteCamera remoteCamera: _remoteCamera = remoteCamera; break;
                case UWRoamingSight roamingSight: _roamingSight = roamingSight; break;
                case UWHelpWindow help: _help = help; break;
                case UWDebugTools debugTools: _debugTools = debugTools; break;
                case UWRenderPathHost renderPaths: _renderPaths = renderPaths; break;
                case UWWorldResolution worldResolution: _worldResolution = worldResolution; break;
                case UWDoorShutSounds doorShutSounds: _doorShutSounds = doorShutSounds; break;
                default:
                    if (!Uw2.Keep(component))
                        Modern.Keep(component);

                    break;
            }
        }

        /// <summary>The control scheme goes, before its object does: what is torn down after it sets no pointer any more.</summary>
        public void Leave(UWControlScheme scheme)
        {
            if (_controlScheme == scheme)
                _controlScheme = null;
        }

        /// <summary>The service until it is destroyed: a destroyed one compares equal to null, and null is handed on.</summary>
        private static T There<T>(T service) where T : Component
        {
            return service != null ? service : null;
        }

        /// <summary>The service while its object is switched on; a destroyed one compares equal to null.</summary>
        private static T Live<T>(T service) where T : Component
        {
            return service != null && service.gameObject.activeInHierarchy ? service : null;
        }

        private static GameObject ObjectOf(Component service)
        {
            return service != null ? service.gameObject : null;
        }
    }
}
