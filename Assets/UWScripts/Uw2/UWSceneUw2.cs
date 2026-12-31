using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// WHAT ONLY THE SECOND GAME HAS IN THE SCENE: its classic screen, the world's view, the map,
    /// the view's black and the player's part. In the first game's world the parts are null and every question about them answers
    /// no.
    ///
    /// ONE FOR THE PROGRAM, as the scene's objects (UWSceneObjects.Uw2). ITS PARTS STAY KNOWN WHILE THEIR OBJECT IS SWITCHED OFF (noclip switches the camera's off, on which the screen
    /// sits), unlike the scene's services: the map or the options that were up are still up then.
    /// </summary>
    public sealed class UWSceneUw2
    {
        private readonly UWSceneObjects _scene;

        private UWGameScreenUw2 _screen;
        private UWWorldViewUw2 _worldView;
        private UWMapScreenUw2 _map;
        private UWViewBlackUw2 _black;
        private UWVitalsUw2 _vitals;

        public UWSceneUw2(UWSceneObjects scene)
        {
            _scene = scene;
            MenuPointer = new UWMenuPointerUw2(scene.Input.Pointer);
            Waiting = new UWWaitingClickUw2(scene);
        }

        // ------------------------------------------------- The parts

        /// <summary>The game's own pointer in its menus.</summary>
        public UWMenuPointerUw2 MenuPointer { get; }

        /// <summary>The clicks that belong to a waiting spell, a thing used on another or a drop.</summary>
        public UWWaitingClickUw2 Waiting { get; }

        /// <summary>The classic screen of the running session, in the modern scheme too (hidden); null without a session.</summary>
        public UWGameScreenUw2 Screen => There(_screen);

        public UWWorldViewUw2 WorldView => There(_worldView);

        /// <summary>The map's screen: made with the first look at it, it stays after it.</summary>
        public UWMapScreenUw2 Map => There(_map);

        public UWViewBlackUw2 Black => There(_black);

        public UWVitalsUw2 Vitals => There(_vitals);

        /// <summary>A part takes its place; false for a component that is none of the second game's.</summary>
        public bool Keep(UWSceneBehaviour component)
        {
            switch (component)
            {
                case UWGameScreenUw2 screen: _screen = screen; return true;
                case UWWorldViewUw2 worldView: _worldView = worldView; return true;
                case UWMapScreenUw2 map: _map = map; return true;
                case UWViewBlackUw2 black: _black = black; return true;
                case UWVitalsUw2 vitals: _vitals = vitals; return true;
                default: return false;
            }
        }

        /// <summary>The part until it is destroyed: a destroyed one compares equal to null, and null is handed on.</summary>
        private static T There<T>(T part) where T : Component
        {
            return part != null ? part : null;
        }

        // ------------------------------------------------- What is up

        /// <summary>The modern scheme is in force.</summary>
        public bool IsModernScheme => _scene.UiScheme.Policy.ClassicScreenOnlyUnderMap;

        /// <summary>The classic screen is up: its pointer is ours, captured (UWPointer).</summary>
        public bool IsClassicActive => Screen != null && Screen.ClassicScreen.IsShown;

        /// <summary>Whether the options panel is up: the session's buttons and doors wait (UWWorldViewUw2).</summary>
        public bool IsOptionsOpen => Screen != null && Screen.Hud.Options.IsOpen;

        /// <summary>"Move how many?" is up, or was answered in this frame: the game has no input.</summary>
        public bool IsAskingCount => Screen != null && Screen.CountAsk.IsBusy;

        public bool IsMapOpen => Map != null && Map.IsOpen;

        /// <summary>A long text holds the input (UWMessageLog.HoldsInput), or a look's in the conversation - for the world,
        /// the attack and the pad's owners.</summary>
        public bool IsWaitingForPage => _scene.Scroll.HoldsInput || (_scene.Conversation != null && _scene.Conversation.IsLookPaging);

        /// <summary>The screens in front of the session during which player_attack and the weapon's steps do not run (the game
        /// loop is theirs): a conversation, the map, the options, the count and yes/no prompts, [MORE].</summary>
        public bool IsModalOpen => _scene.Screens.IsConversationOpen || IsMapOpen || IsOptionsOpen || IsAskingCount
            || _scene.Prompts.IsAskingYesNo || (Screen != null && _scene.Session.Prompt.HoldsInput) || IsWaitingForPage || IsCutscenePlaying;

        /// <summary>The attack and the waiting clicks wait; the modern game menu and its layout editor hold the world as the first
        /// game's (UWControlScheme.IsWorldInputBlocked).</summary>
        public bool IsBusy => _scene.Screens.IsConversationOpen || IsMapOpen || IsOptionsOpen || IsAskingCount
            || (_scene.Scheme != null && _scene.Scheme.IsWorldInputBlocked)
            || _scene.Prompts.IsAskingYesNo || IsWaitingForPage
            || _scene.IsRoaming || _scene.Session.PlayerState.IsParalysedUw2 || _scene.Session.PlayerState.IsAsleepInVoidUw2;

        /// <summary>The modern scheme's attack button; null without a control scheme.</summary>
        public InputAction ModernAttack => _scene.PlayerControls != null ? _scene.PlayerControls[UWAct.ModernAttack] : null;

        /// <summary>
        /// A CUTSCENE HAS THE GAME (show_cutscene, uw2 gfx/CUTS.C: mouse_hide, then show_anm's loop eats every input through
        /// gobble_input_events): the ending, the credits, a book's or a dream's cutscene, the victory screens, and the frame
        /// one of them ended in (UWIntroPlayer.HoldsKeys - the click or key that ended it is not the game's).
        /// </summary>
        public bool IsCutscenePlaying => Screen != null && _scene.IntroPlayer != null && _scene.IntroPlayer.HoldsKeys;
    }
}
