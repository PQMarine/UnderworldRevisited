using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE WAY IN: the opening with its logos and its title, the main menu by its keys, the save loaded from its list, the
    /// introduction and a new character up to the first level; and what the search for installations costs.
    /// </summary>
    internal sealed class UWSmokeMenus : UWSmokeStep
    {
        public UWSmokeMenus(UWSmokeRun run) : base(run)
        {
        }

        internal bool IsWorldReady => WorldReady();

        /// <summary>The opening to the main menu, which lists the scratch root's saves (UWRunScript.SavegameRoot, set before
        /// the menu counts its buttons), and the save loaded from there as a player does; straight when the menu fails.</summary>
        internal IEnumerator ToTheWorld()
        {
            Scene.Program.Script.SavegameRoot = Root;

            try
            {
                yield return Opening();
                yield return MenuLoad();
            }
            finally
            {
                Scene.Program.Script.SavegameRoot = null;
            }

            if (!_menuLoaded)
                yield return Load(Path.Combine(Root, "SAVE1"), 1, "load");
        }

        /// <summary>The opening from here on: what it showed before belonged to the other game.</summary>
        internal void WatchAnew()
        {
            _opening = new OpeningWatch();
        }

        /// <summary>
        /// A START SEARCHES NO DRIVE (GitHub issue 49): with a folder chosen in the Game window the game is found there, the
        /// Game window's installation list waits for the window, and Steam's libraries are not looked for. Skipped without a
        /// chosen folder: a first start searches once and keeps the find (UWUserSettings.FoundInstallPath).
        /// </summary>
        internal void StartSearch()
        {
            int candidates = Scene.Installation.CandidateSearches;
            int steam = UWDataImport.Install.UWGogInstall.SteamLibrarySearches;
            int saveWalks = Scene.Installation.OtherSaveSearches;
            string text = "the common folders searched " + candidates + " times, the drives for Steam " + steam + " times";

            // The second game started from the first game's installation, without a folder of its own (issue 49, second
            // follow-up): its saves are looked for once per run, Steam's libraries with them - named, not failed.
            if (saveWalks > 0)
                text += ", " + saveWalks + " of them for the saves of a game without a folder of its own";

            if (string.IsNullOrEmpty(Scene.Settings.GogInstallPath))
                Skip("start search", "no folder chosen in the Game window (" + text + ")");
            else if (candidates != 0 || steam > saveWalks || saveWalks > 1)
                Fail("start search", text);
            else
                Ok("start search", text);
        }

        /// <summary>A main menu button by the keys (UWMainMenu.StepByKeys, both games): Home, Down to it, Enter.</summary>
        private IEnumerator MenuButton(int button)
        {
            yield return Keyboard.Press(UnityEngine.InputSystem.Key.Home);

            for (int step = 0; step < button; step++)
                yield return Keyboard.Press(UnityEngine.InputSystem.Key.DownArrow);

            yield return Keyboard.Press(UnityEngine.InputSystem.Key.Enter);
        }

        /// <summary>The main menu stands with its buttons: open, no sequence over it, the loading cover gone.</summary>
        private bool MenuButtonsUp()
        {
            UWIntroPlayer player = Scene.IntroPlayer;

            return Scene.Screens.IsMainMenuOpen && Scene.Screens.MainMenuTakesBar && !Scene.Screens.IsMainMenuPictureOnly && !Scene.Cover.IsShown
                && (player == null || !player.IsPlaying) && !Scene.Screens.IsCreationOpen;
        }

        /// <summary>Up to five seconds for the menu's buttons (a switch of game or a sequence may still be settling); the state
        /// told when they do not come.</summary>
        private IEnumerator AwaitMenu(string[] state)
        {
            float until = Time.realtimeSinceStartup + 5f;

            while (!MenuButtonsUp() && Time.realtimeSinceStartup < until)
                yield return null;

            UWIntroPlayer player = Scene.IntroPlayer;

            state[0] = MenuButtonsUp() ? null : "no main menu with its buttons: open " + Scene.Screens.IsMainMenuOpen + ", taking the bar "
                + Scene.Screens.MainMenuTakesBar + ", screen only " + Scene.Screens.IsMainMenuPictureOnly + ", loading cover " + Scene.Cover.IsShown
                + ", a sequence " + (player != null && player.IsPlaying) + ", a creation " + CreationOpen();
        }

        /// <summary>The pointer kept in the corner while the keys drive a menu: the menus light what the pointer moves over,
        /// and the system's mouse stands wherever it stood on the desktop.</summary>
        private static readonly Vector2 s_pointerOutOfTheWay = new Vector2(1f, 1f);

        /// <summary>What the opening showed, frame by frame from the run's start (WatchOpening); a new one after the switch of
        /// game in the first step.</summary>
        private sealed class OpeningWatch
        {
            public readonly List<UWTexture.TextureTypes> Logos = new List<UWTexture.TextureTypes>();

            /// <summary>The frames each of Logos was seen in.</summary>
            public readonly List<int> LogoFrames = new List<int>();

            public int ThemeUnderLogos = -1;

            public int TitleFrames;

            public bool Done;
        }

        private OpeningWatch _opening = new OpeningWatch();

        /// <summary>The logos in their order, the music under them, the title's frames - until the step 'opening' has read it.</summary>
        internal IEnumerator WatchOpening()
        {
            while (!_opening.Done)
            {
                OpeningWatch watch = _opening;
                UWIntroPlayer player = Scene.IntroPlayer;
                UWTexture.TextureTypes? logo = Scene.IntroPlayer != null ? Scene.IntroPlayer.ShownLogo : null;

                if (logo.HasValue)
                {
                    if (watch.Logos.Count == 0 || watch.Logos[watch.Logos.Count - 1] != logo.Value)
                    {
                        watch.Logos.Add(logo.Value);
                        watch.LogoFrames.Add(0);
                    }

                    watch.LogoFrames[watch.LogoFrames.Count - 1]++;

                    if (Scene.Audio.IsMusicPlaying)
                        watch.ThemeUnderLogos = Scene.Audio.CurrentTheme;
                }
                else if (player != null && player.IsPlaying && player.Cutscene == UWSplashSequence.TitleCutscene)
                {
                    watch.TitleFrames++;
                }

                yield return null;
            }
        }

        /// <summary>
        /// THE OPENING TO THE MAIN MENU: switched on for the run, it must show the two logos in their order (PRES1, PRES2), the
        /// first game's Introduction theme under them (the second game's opening starts none itself; its menu, standing behind
        /// the opening, asks for its theme 1, which the runs saw under the logos too - told, not judged), the animated title
        /// (CS011), then the main menu with its buttons and its music, within 45 s.
        /// </summary>
        private IEnumerator Opening()
        {
            float start = Time.realtimeSinceStartup;

            while (!MenuButtonsUp() && Time.realtimeSinceStartup - start < 45f)
                yield return null;

            float menuAt = Time.realtimeSinceStartup - start;

            // The menu's theme a moment to start.
            yield return Until("the menu's theme", () => Scene.Audio.IsMusicPlaying, 3f);

            OpeningWatch watch = _opening;

            watch.Done = true;

            bool menu = MenuButtonsUp();
            bool logos = watch.Logos.Count == 2 && watch.Logos[0] == UWTexture.TextureTypes.PRES1
                && watch.Logos[1] == UWTexture.TextureTypes.PRES2;
            bool music = IsUw2 || watch.ThemeUnderLogos == UWMusicSelector.IntroTheme;
            bool menuMusic = Scene.Audio.IsMusicPlaying;
            string text = "logos " + (watch.Logos.Count > 0
                    ? string.Join(", ", watch.Logos.Select((logo, at) => logo + " (" + watch.LogoFrames[at] + " frames)")) : "none")
                + ", music under them " + (watch.ThemeUnderLogos >= 0 ? "theme " + watch.ThemeUnderLogos : "none")
                + ", the title " + watch.TitleFrames + " frames, "
                + (menu ? "the main menu " + menuAt.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s after the step began"
                    : "no main menu after 45 s")
                + ", its music " + (menuMusic ? "theme " + Scene.Audio.CurrentTheme : "silent");

            yield return Shot("main menu");

            if (menu && logos && music && watch.TitleFrames > 0 && menuMusic)
                Ok("opening", text);
            else
                Fail("opening", text);
        }

        /// <summary>The run's save was loaded from the main menu (MenuLoad); else the run loads it straight.</summary>
        private bool _menuLoaded;

        /// <summary>
        /// JOURNEY ONWARD: the main menu's button by the keys, the save list of the scratch root, its first save chosen with
        /// Enter - the save the run copied to SAVE1 - and the world up as after any load.
        /// </summary>
        private IEnumerator MenuLoad()
        {
            string[] menu = new string[1];

            yield return AwaitMenu(menu);

            if (menu[0] != null)
            {
                Fail("menu load", menu[0]);
                yield break;
            }

            Scene.Input.Script.PointerAt = s_pointerOutOfTheWay;

            try
            {
                yield return null;
                yield return MenuButton(UWMainMenu.JourneyOnwardButton);
                yield return Frames(5);
                yield return Shot("save list");
                yield return Keyboard.Press(UnityEngine.InputSystem.Key.Home);
                yield return Keyboard.Press(UnityEngine.InputSystem.Key.Enter);

                float until = Time.realtimeSinceStartup + 3f;

                while (Scene.GameStart.StartedFrom != UWGameStart.KindEnum.Save && Time.realtimeSinceStartup < until)
                    yield return null;
            }
            finally
            {
                Scene.Input.Script.PointerAt = null;
            }

            string wanted = Path.GetFullPath(Path.Combine(Root, "SAVE1"));

            if (Scene.GameStart.StartedFrom != UWGameStart.KindEnum.Save || string.IsNullOrEmpty(Scene.GameStart.SavePath)
                || !string.Equals(Path.GetFullPath(Scene.GameStart.SavePath).TrimEnd('\\', '/'), wanted.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
            {
                Fail("menu load", "Journey Onward and Enter on the first save started " + Scene.GameStart.StartedFrom
                    + (Scene.GameStart.SavePath != null ? " from " + Scene.GameStart.SavePath : "") + ", wanted the save from " + wanted);
                yield break;
            }

            _menuLoaded = true;
            Ok("menu load", "Journey Onward, the first save of the list, " + wanted);

            yield return AwaitWorld("load");
        }

        /// <summary>
        /// THE INTRODUCTION FROM THE MAIN MENU: the button by the keys; the first sequence must play for three seconds, Escape
        /// ends it as a player ends it - in the second game the introduction's second part follows (MAINMENU.C:211-212),
        /// watched and ended the same way -, and the menu's buttons stand again.
        /// </summary>
        internal IEnumerator Introduction()
        {
            string[] menu = new string[1];

            yield return AwaitMenu(menu);

            if (menu[0] != null)
            {
                Fail("introduction", menu[0]);
                yield break;
            }

            UWIntroPlayer player = Scene.IntroPlayer;
            List<int> seen = new List<int>();
            string problem = null;

            Scene.Input.Script.PointerAt = s_pointerOutOfTheWay;

            try
            {
                yield return null;
                yield return MenuButton(UWMainMenu.IntroductionButton);

                foreach (int wanted in IsUw2 ? new[] { 0, 1 } : new[] { 0 })
                {
                    float until = Time.realtimeSinceStartup + 5f;

                    while ((player == null || !player.IsPlaying || player.Cutscene != wanted) && Time.realtimeSinceStartup < until)
                    {
                        yield return null;
                        player = Scene.IntroPlayer;
                    }

                    if (player == null || !player.IsPlaying || player.Cutscene != wanted)
                    {
                        problem = "sequence " + wanted + " did not start";
                        break;
                    }

                    seen.Add(wanted);
                    yield return Stay(3f, "the sequence plays on");

                    if (!player.IsPlaying || player.Cutscene != wanted)
                    {
                        problem = "sequence " + wanted + " ended within three seconds";
                        break;
                    }

                    if (wanted == 0)
                        yield return Shot("introduction");

                    // Escape as a player cancels; the second game's player ends where its script lets it, so a press a second.
                    until = Time.realtimeSinceStartup + 8f;

                    while (player.IsPlaying && player.Cutscene == wanted && Time.realtimeSinceStartup < until)
                    {
                        yield return Keyboard.Press(UnityEngine.InputSystem.Key.Escape);
                        yield return UpTo(1f, () => !player.IsPlaying || player.Cutscene != wanted);
                    }

                    if (player.IsPlaying && player.Cutscene == wanted)
                    {
                        problem = "Escape did not end sequence " + wanted;
                        break;
                    }
                }

                float menuUntil = Time.realtimeSinceStartup + 10f;

                while (problem == null && !MenuButtonsUp() && Time.realtimeSinceStartup < menuUntil)
                    yield return null;
            }
            finally
            {
                Scene.Input.Script.PointerAt = null;
            }

            string text = "sequence(s) " + (seen.Count > 0 ? string.Join(", ", seen) : "none") + " played three seconds each, ended by Escape";

            if (problem == null && !MenuButtonsUp())
                problem = "the menu's buttons did not come back";

            if (problem == null)
                Ok("introduction", text + ", the menu back");
            else
                Fail("introduction", text + "; " + problem);
        }

        /// <summary>The name the run gives its new character.</summary>
        private const string NewCharacterName = "Smoke";

        private bool CreationOpen() => Scene.Screens.IsCreationOpen;

        private bool TypingName() => Scene.Screens.IsTypingName;

        /// <summary>
        /// A NEW CHARACTER TO THE ENTRY: Create Character by the keys, every question answered with its first answer (Home,
        /// Enter - "Keep this character?" too, whose first answer is yes), the name typed through the text events, and the world
        /// must come up with that name. The first game starts at once, without a sequence; the step fails on one there.
        /// </summary>
        internal IEnumerator NewCharacter()
        {
            string[] menu = new string[1];

            yield return AwaitMenu(menu);

            if (menu[0] != null)
            {
                Fail("new character", menu[0]);
                yield break;
            }

            int answers = 0;
            bool named = false;
            bool opened = false;

            Scene.Input.Script.PointerAt = s_pointerOutOfTheWay;

            try
            {
                yield return null;
                yield return MenuButton(UWMainMenu.CreateCharacterButton);

                float until = Time.realtimeSinceStartup + 3f;

                while (!CreationOpen() && Time.realtimeSinceStartup < until)
                    yield return null;

                opened = CreationOpen();

                if (opened)
                    yield return Shot("creation");

                until = Time.realtimeSinceStartup + 40f;

                while (opened && Scene.GameStart.StartedFrom != UWGameStart.KindEnum.NewCharacter && Time.realtimeSinceStartup < until)
                {
                    if (TypingName())
                    {
                        if (!named)
                        {
                            yield return Keyboard.Type(NewCharacterName);
                            named = true;
                        }

                        yield return Keyboard.Press(UnityEngine.InputSystem.Key.Enter);
                    }
                    else if (CreationOpen())
                    {
                        yield return Keyboard.Press(UnityEngine.InputSystem.Key.Home);
                        yield return Keyboard.Press(UnityEngine.InputSystem.Key.Enter);
                        answers++;
                    }

                    yield return null;
                }
            }
            finally
            {
                Scene.Input.Script.PointerAt = null;
            }

            if (!opened)
            {
                Fail("new character", "Create Character did not open the creation");
                yield break;
            }

            if (Scene.GameStart.StartedFrom != UWGameStart.KindEnum.NewCharacter)
            {
                Fail("new character", answers + " answers" + (named ? ", the name typed" : ", no name asked") + ", but no game started in 40 s");
                yield break;
            }

            yield return AwaitWorld("new character");

            if (!WorldReady())
                yield break;

            // The first game's world comes without a sequence; watched for two seconds.
            int sequenceFrames = 0;
            float watch = Time.realtimeSinceStartup + 2f;

            while (Time.realtimeSinceStartup < watch)
            {
                if (Scene.IntroPlayer != null && Scene.IntroPlayer.IsPlaying)
                    sequenceFrames++;

                yield return null;
            }

            UWPlayerFile file = Scene.Session.PlayerState.Record.File;
            string name = file != null ? file.Name : null;
            UWPlayerVitals vitals = VitalsOfPlayer();
            UWTilePos at = PlayerTile();
            string text = answers + " answers, the name typed, the world of \"" + name + "\" on level "
                + (Scene.LevelIndex + 1) + ", tile " + at.X + "/" + at.Y + ", hit points "
                + (vitals != null ? vitals.CurrentHP + " of " + vitals.MaxHP : "?")
                + (sequenceFrames > 0 ? ", a sequence played " + sequenceFrames + " frames" : ", no sequence");

            yield return Shot("new character");

            if (name == NewCharacterName && named && vitals != null && vitals.CurrentHP > 0 && (IsUw2 || sequenceFrames == 0))
                Ok("new character", text);
            else
                Fail("new character", text);
        }
    }
}
