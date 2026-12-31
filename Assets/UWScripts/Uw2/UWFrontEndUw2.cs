using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>THE SECOND GAME'S FRONT END. Its screen (UWGameScreenUw2) is made with its world.</summary>
    public sealed class UWFrontEndUw2 : IUWGameFrontEnd
    {
        public IUWConversationGame CreateConversation(UWSceneObjects scene) => new UWConversationUw2(scene);

        public IUWWorldInputGame WorldInput { get; } = new UWWorldInputGameUw2();

        public UWGame Game => UWGame.Uw2;

        public void RegisterPorts(UWGameSession session, UWSceneObjects scene)
        {
            session.Ports.Presentation = new UWPresentationPort(scene);
            session.Ports.Black = new UWBlackPortUw2(scene);
            session.Ports.Player = new UWPlayerPortUw2(scene);
            session.Ports.Talk = new UWTalkPortUw2(scene);
            session.Ports.Attack = new UWAttackPortUw2(session, scene);
            session.Ports.Hand = new UWHandPortUw2(session, scene);
            session.Ports.Use = new UWUsePortUw2(session, scene);
            session.Ports.Cast = new UWCastPortUw2(session, scene);
            session.Ports.Level = new UWLevelPort(session, scene);
            session.Ports.World = new UWWorldPortUw2(scene);
            session.Ports.Creatures = new UWCreaturePort(session, scene);
            session.Ports.Motion = new UWMotionPort(session, scene);
            session.Ports.Traps = new UWTrapPort(scene);
            session.Ports.Sequence = new UWSequencePort(scene);
            session.Ports.End = new UWEndPort(scene);
            session.Ports.Moongate = new UWMoongatePort(scene);
            session.Ports.Void = new UWVoidPort(scene);
            session.Ports.Stages = scene.Stages;
        }

        public IUWOpening Opening { get; } = new UWOpeningUw2();

        public IUWCutscenePlayer CreateCutscenePlayer(UWIntroPlayer player, UWCutsceneView view) => new UWCutscenePlayerUw2(player, view);

        public void DrawVictoryStats(UWVictoryScreens screens)
        {
            screens.DrawStatsUw2();
        }

        /// <summary>
        /// The menu with this game's lines (UWMainMenuUw2), shown at once. THE MENU'S PIECE PLAYS ON THROUGH A LOAD: a session
        /// starts from this game's own menu or creation, whose music is this game's, and the session's first frames change it
        /// (change_music_maybe). Only the menu's start stops what plays - a piece of the first game after a switch of game.
        /// </summary>
        public void ShowMenu(UWSceneStart start)
        {
            UWSceneObjects scene = start.Scene;

            scene.Audio.StopMusic();

            if (Camera.main == null)
                return;

            UWMainMenu menu = scene.Ensure<UWMainMenu>(Camera.main.gameObject);

            // The sound of this game before its menu asks for its theme.
            scene.Audio.Init(scene.Data);
            menu.InitWithPart(scene.Data, new UWMainMenuUw2(menu));
        }

        public void BeforeWorld(UWSceneObjects scene)
        {
            // Before the scene's components: some ask which game's world runs as they are made.
            scene.Session.World.IsSecondGameRunning = true;
            scene.Screens.MainMenuGone();
            RemoveFirstGameCharacter();
        }

        public void ShowWorld(UWSceneObjects scene)
        {
            // The save's sound and music switches (read_player_data turns both, PLAYDATA.C:121); a new character's record has
            // none.
            UWPlayerFile player = scene.Session.PlayerState.Record.File;

            if (scene.Session.World.IsSavegame && player != null)
                scene.SoundOptions.ApplyFromSave(player.MusicOn, player.SoundOn);

            // The game's screen, its creatures' driver and its sound come with its view.
            scene.Ensure<UWWorldViewUw2>(scene.LevelObject);
        }

        /// <summary>
        /// THE FIRST GAME'S CHARACTER LEAVES THE SECOND GAME'S SCENE. The
        /// scene is one for both games, and UWCharacter would stand in the second game's world idle - never initialised, its
        /// Update returning at its first line, with vitals of its own that nothing runs. Whatever reached it there would get
        /// nothing or lose its effect.
        /// The second game's player is the session's (UWVitalsUw2, UWSessionPlayer).
        ///
        /// AT THE FRAME'S END, not at once (Destroy): the scene's UWGameUI may make the first game's modern host from
        /// this component in its Start, when that runs after this one and before the second game's screen is there. That
        /// host is replaced as the screen starts (UWGameScreenUw2.Init).
        /// </summary>
        private static void RemoveFirstGameCharacter()
        {
            UWCharacter character = Object.FindAnyObjectByType<UWCharacter>(FindObjectsInactive.Include);

            if (character == null)
                return;

            // Off at once: no Update of it in the frame it leaves in.
            character.enabled = false;
            Object.Destroy(character);
        }
    }
}
