using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// THE FIRST GAME'S FRONT END. Its interface (UWGameUI) is in the scene from the start and stands behind the main menu
    /// too.
    /// </summary>
    public sealed class UWFrontEndUw1 : IUWGameFrontEnd
    {
        public UWGame Game => UWGame.Uw1;

        public void RegisterPorts(UWGameSession session, UWSceneObjects scene)
        {
            session.Ports.Presentation = new UWPresentationPort(scene);
            session.Ports.Black = new UWBlackPortUw1(scene);
            session.Ports.Player = new UWPlayerPortUw1(scene);
            session.Ports.Talk = new UWTalkPortUw1(scene);
            session.Ports.Attack = new UWAttackPortUw1(session, scene);
            session.Ports.Hand = new UWHandPortUw1(scene);
            session.Ports.Use = new UWUsePortUw1(session, scene);
            session.Ports.Cast = new UWCastPortUw1(session, scene);
            session.Ports.Level = new UWLevelPort(session, scene);
            session.Ports.World = new UWWorldPortUw1(scene);
            session.Ports.Creatures = new UWCreaturePort(session, scene);
            session.Ports.Motion = new UWMotionPort(session, scene);
            session.Ports.Traps = new UWTrapPort(scene);
            session.Ports.Sequence = new UWSequencePort(scene);
            session.Ports.End = new UWEndPort(scene);
            session.Ports.Moongate = new UWMoongatePort(scene);
            session.Ports.Void = new UWVoidPort(scene);
            session.Ports.Stages = scene.Stages;
        }

        /// <summary>The menu lives in the interface, so all of it is set up at launch; the world's textures wait for a
        /// world.</summary>
        public void ShowMenu(UWSceneStart start)
        {
            ApplyModPictures(start.Scene);
            start.AddComponents();
            InitialiseUi(start.Scene);
            start.Scene.Audio.Init(start.Scene.Data);
        }

        /// <summary>The frame tick of the creatures (UWCritterDriver); the second game's comes with its view.</summary>
        public void BeforeWorld(UWSceneObjects scene)
        {
            ApplyModPictures(scene);
            scene.Ensure<UWCritterDriver>(scene.LevelObject);
        }

        /// <summary>The mods' extended pictures to the textures: this game's alone, whose weapon view draws them.</summary>
        private static void ApplyModPictures(UWSceneObjects scene)
        {
            scene.Mods.ApplyPictures(scene.Data.GameData.Textures);
        }

        public void ShowWorld(UWSceneObjects scene)
        {
            UWSessionPlayer player = scene.Session.PlayerState;

            // The original keeps the sound switches in the save; a fresh character's are both on
            // (UWPlayerRecordUw1.WriteSoundAndMusic).
            if (player.Record.File != null)
                scene.SoundOptions.ApplyFromSave(player.Record.File.MusicOn, player.Record.File.SoundOn);

            InitialiseUi(scene);

            // The inventory was loaded before the interface listened: its change is announced here - the paperdoll,
            // the panel and the status pass take it.
            player.Inventory?.NotifyChanged();

            // The sound: chips, theme logic, sound effects. The level theme starts right away - unless a piece from the menu
            // still plays (its Introduction after a new game or a load): that one plays to its end first, like the intro music
            // after loading in the original.
            scene.Audio.Init(scene.Data);
            scene.Audio.MusicUw1?.WorldStarted();

            // A SAVE WITH THE WEAPON DRAWN: the restore's punt_fightmode starts a walking theme at once in the first game
            // (set_random_walking_music), the Armed theme does not play on, as in the original.
            if (player.WeaponPutAwayOnLoad)
                scene.Audio.MusicUw1?.PickLevelTheme();
        }

        public IUWOpening Opening { get; } = new UWOpeningUw1();

        public IUWCutscenePlayer CreateCutscenePlayer(UWIntroPlayer player, UWCutsceneView view) => new UWCutscenePlayerUw1(player, view);

        public void DrawVictoryStats(UWVictoryScreens screens)
        {
            screens.DrawStats();
        }

        public IUWConversationGame CreateConversation(UWSceneObjects scene) => new UWConversationUw1(scene);

        public IUWWorldInputGame WorldInput { get; } = new UWWorldInputGameUw1();

        /// <summary>The first game's interface. A game's start made the inventory and the vitals on the session
        /// (UWSessionStart), which the components take - the launch's main menu has none, and they make their own.</summary>
        private static void InitialiseUi(UWSceneObjects scene)
        {
            Camera camera = Camera.main;

            if (camera == null)
                return;

            UWCharacter character = camera.GetComponent<UWCharacter>();

            if (character != null)
                character.Init(scene.Data);

            // The first game's inventory to the session's player, as the character's vitals just above.
            UWInventory carried = scene.Inventory;

            if (carried != null)
                carried.HandToSession();

            UWGameUI gameUi = camera.GetComponent<UWGameUI>();

            if (gameUi != null)
                gameUi.Init(scene.Data);

            // No manual wiring in the scene needed: they are made here.
            scene.Ensure<UWItemDrag>(camera.gameObject);

            // Main menu and character creation - both only show when they are needed (see UWGameStart.ShowsMainMenu).
            scene.Ensure<UWCharacterCreationScreen>(camera.gameObject).Init(scene.Data);
            scene.Ensure<UWMainMenu>(camera.gameObject).Init(scene.Data);

            // The detached camera creates itself - it hangs on no scene object,
            // so that it does not accidentally inherit the debug tool on the observer camera.
            UWRemoteCamera.Ensure(scene);
        }
    }
}
