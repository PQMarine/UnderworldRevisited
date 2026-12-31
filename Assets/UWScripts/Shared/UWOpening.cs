using UnderworldRevisited.Uw2;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE OPENING'S STEPS WHERE THE GAMES PART: the logos and the title are shown by UWSplashSequence for both; when they are
    /// due, their music, the title's end and what follows them are each game's (IUWGameFrontEnd.Opening).
    /// </summary>
    public interface IUWOpening
    {
        /// <summary>The opening is about to start; false when this game shows it no more in this run.</summary>
        bool Begin(UWSceneObjects scene);

        /// <summary>The music from the first logo, where the game has it.</summary>
        void StartMusic(UWSceneObjects scene);

        /// <summary>The seconds after which the animated title is ended, from the set ones; infinite for a title that ends by
        /// itself.</summary>
        float TitleLimit(float seconds);

        /// <summary>What follows the title at program start.</summary>
        void Follow(UWIntroPlayer player);
    }

    /// <summary>The first game's opening: the Introduction from the first logo, a title that repeats, then the main menu.</summary>
    public sealed class UWOpeningUw1 : IUWOpening
    {
        public bool Begin(UWSceneObjects scene) => true;

        /// <summary>The original starts the Introduction in init_world right after loading PRES1.BYT
        /// (load_new_music(MUSIC_THEME, 1)), before the logos - it plays through them, the animated title and the menu. The
        /// menu's later request for the same theme does not restart it (UWMusicSelector: a theme already playing stays).</summary>
        public void StartMusic(UWSceneObjects scene)
        {
            scene.Audio.MusicUw1?.Request(UWMusicSelector.IntroTheme);
        }

        public float TitleLimit(float seconds) => seconds;

        /// <summary>THE GAME MUST NOT FLASH UP between the title and the main menu. The menu only appears in its own Update, a
        /// frame later - so black goes up right here, in the same frame the picture goes, and UWMainMenu.Show takes it down.
        /// </summary>
        public void Follow(UWIntroPlayer player)
        {
            if (player.Scene.GameStart.ShowsMainMenu)
                player.Scene.Cover.Show();
        }
    }

    /// <summary>The second game's opening: once a run, without music, its menu already standing behind it.</summary>
    public sealed class UWOpeningUw2 : IUWOpening
    {
        /// <summary>The introduction, cutscenes 0 and 1.</summary>
        private const int IntroductionCutscene = 0;

        private const int IntroductionSecondCutscene = 1;

        /// <summary>ONCE A RUN: the original shows the logos and the title at program start only (main: titlescr), and the
        /// session starts and loads through a scene restart that none of the first game's flags marks.</summary>
        public bool Begin(UWSceneObjects scene)
        {
            if (scene.GameStart.OpeningShownUw2)
                return false;

            scene.GameStart.OpeningShownUw2 = true;

            return true;
        }

        /// <summary>No music under the logos: the menu asks for its theme.</summary>
        public void StartMusic(UWSceneObjects scene)
        {
        }

        /// <summary>CS011 ends by itself at frame 37.</summary>
        public float TitleLimit(float seconds) => float.PositiveInfinity;

        /// <summary>THE INTRODUCTION WITHOUT A SAVE (real_start's do_intro_scene(1), MAINMENU.C:65): cutscenes 0 and 1, before
        /// the menu. With one the menu, which stands behind the opening already and takes no cover down.</summary>
        public void Follow(UWIntroPlayer player)
        {
            if (!UWMainMenuUw2.AnySave(player.Scene.Installation))
                player.PlayCutscene(IntroductionCutscene, () => player.PlayCutscene(IntroductionSecondCutscene));
        }
    }
}
