using System;
using UnderworldRevisited.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE PROGRAM'S START, ONE PLACE FOR ALL OF IT: everything that lives as long as the program is put in place here, in the
    /// order written down, in the three moments the engine offers. No other class starts itself (the self-check group
    /// ProgramStart keeps it so); only the test runs, which the game does not know, hand themselves in (IUWTestRuns).
    ///
    /// Before anything else the statics are emptied (the editor may keep them with its domain reload off) and the engine-free
    /// core gets its log. Before the first scene come the window, the scene's objects (UWSceneObjects), the clock that feeds the
    /// rules and the program's own ports.
    /// After it come the objects that stay across every scene: the pointer, the gamepad's, the camera flight, the resolution
    /// of the world; and the test runs, when the command line asks for one.
    ///
    /// STATIC, because the engine calls only static methods here. All it keeps is the one object the scenes hand themselves to.
    /// </summary>
    public static class UWProgramStart
    {
        private static UWSceneObjects s_scene;

        /// <summary>The scene's objects. Everybody else gets them handed.</summary>
        public static UWSceneObjects Scene => s_scene ??= new UWSceneObjects();

        /// <summary>Before any scene and before most of the engine is up. The log first, so the others can say something.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void BeforeEverything()
        {
            s_scene = null;

            Do(UWLogBridge.Connect);
            Do(UWGrTextures.Reset);
            Do(UWIconCache.Reset);
            Do(() => UWGuiTheme.Follow(Scene.Settings));
            Do(() => UWColourVision.Follow(Scene.Settings));
            Do(() => UWLanguage.ChooseAtStartup(Scene.Settings));
            Do(UWShaderGlobals.InvalidateAll);
            Do(UWTextureFactory.ResetFollowing);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BeforeFirstScene()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.sceneLoaded += SceneLoaded;

            Do(() => UWDisplayMode.ApplyAtStartup(Scene.Settings));
            Do(MakeClock);
            Do(() => Scene.TestRuns?.BeforeFirstScene());
            Do(() => Application.runInBackground = Scene.Settings.RunInBackground);
        }

        /// <summary>The input hooks belong here and not earlier: the Input System clears its callbacks before the first scene
        /// (UWGamepad). The test runs come before the world's resolution, which reads the settings they put in place.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AfterFirstScene()
        {
            Do(() => Make<UWCinematicCamera>("UW cinematic camera"));
            Do(Scene.Input.Start);
            Do(() => Scene.Input.PadPointer = Make<UWGamepadPointer>("UWGamepadPointer"));
            Do(() => Make<UWImguiHotControlGuard>("UW IMGUI Hot Control Guard"));
            Do(() => Scene.Input.Letters = Make<UWLetterGrid>("UWLetterGrid"));
            Do(() => Make<UWPadHintStrip>("UWPadHintStrip"));
            Do(() => Make<UWPointerDriver>("UWPointer"));
            Do(() => Scene.TestRuns?.AfterFirstScene());
            Do(() => Make<UWWorldResolution>("UW World Resolution"));
        }

        /// <summary>Every load of a scene: the first one, and each new game, loaded save, main menu or switch of game.</summary>
        private static void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Scene.Loaded(scene);
        }

        /// <summary>The clock and the game's tick on one object, and what the program itself gives the core: the player's choices,
        /// the engine's time scale after its holds and the combat log's switch.</summary>
        private static void MakeClock()
        {
            Scene.Add<UWGameTickDriver>(Make<UWSessionClockFeed>("UWSessionClockFeed").gameObject);

            new UWTimeScale(Scene.Holds);
            Scene.Program.Choices = Scene.Settings;
            UWSessionClockFeed.CombatLogSwitch(Scene.Program, Scene.Settings);
        }

        /// <summary>An object of its own that stays across every scene, with the scene's objects where it asks for them.</summary>
        private static T Make<T>(string name) where T : Component
        {
            GameObject host = new GameObject(name);

            UnityEngine.Object.DontDestroyOnLoad(host);

            T made = host.AddComponent<T>();

            if (made is UWSceneBehaviour behaviour)
                Scene.Take(behaviour);

            return made;
        }

        /// <summary>One step; an error in it is logged and the steps after it still run.</summary>
        private static void Do(Action step)
        {
            try
            {
                step();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }
    }
}
