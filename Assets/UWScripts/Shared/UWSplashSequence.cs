using System.Collections;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE OPENING: the company logos, the animated title and the intro - when they are due at startup and after character
    /// creation, and the logos themselves. Owned by UWIntroPlayer, whose Start and Update call OnStart and Update, so the
    /// startup order is unchanged; the input lock and the pointer stay with UWIntroPlayer.
    /// </summary>
    public sealed class UWSplashSequence
    {
        /// <summary>The animated title, CS011 - the file name is octal.</summary>
        internal const int TitleCutscene = 9;

        /// <summary>The logo standing now, null between and after them (the smoke's step 'opening'); read only.</summary>
        internal UWTexture.TextureTypes? ShownLogo { get; private set; }

        /// <summary>
        /// The game's own steps of the opening. ASKED ONE WAY: the opening does not ask the launch choice (UWInstallation.Game) in
        /// several places and the loaded data in another. Every use runs once the game's data is there (IsDataReady), and
        /// the scene's start makes that data's session current in the same frame (UWSceneStart), so the
        /// session's game is the data's.
        /// </summary>
        private IUWOpening Opening => UWFrontEnd.OfSession(_player.Scene.Session).Opening;

        private readonly UWIntroPlayer _player;

        private readonly UWCutsceneView _view;

        /// <summary>The opening at startup - logos and title - is due as soon as the game's data is there.</summary>
        private bool _splashWhenDataReady;

        /// <summary>Is the animated title of the opening running, and when does it end by itself?
        /// See UWIntroPlayer._titleSeconds.</summary>
        private bool _titleRunning;

        private float _titleEndsAt;

        /// <summary>Is the running opening the one at program start? Only then the main menu
        /// follows it, and only then AfterSplashScreens puts the black cover up for the step
        /// between the two - played at any other time it goes back to where it was instead.</summary>
        private bool _openingAtStartup;

        public UWSplashSequence(UWIntroPlayer player, UWCutsceneView view)
        {
            _player = player;
            _view = view;
        }

        /// <summary>Is an opening still owed that has not started yet? The main menu asks, so
        /// that it does not put itself in front of it (UWMainMenu.AutoShow).</summary>
        public bool IsOpeningPending
        {
            get { return _splashWhenDataReady; }
        }

        /// <summary>UWIntroPlayer.Start: what the opening owes at this start.</summary>
        public void OnStart()
        {
            ShownLogo = null;

            // NOT AFTER LOADING. Loading goes through a scene restart (see
            // UWSavegameSlots), and everything starts up again - including the company logos
            // and the intro. Whoever picks a savegame in the game does not want to see them.
            if (_player.Scene.GameStart.StartedFrom == UWGameStart.KindEnum.Save)
                return;

            // NOT AFTER CHARACTER CREATION EITHER: the new game restarts the scene the same way, and
            // the logos and the title would come up over the running game, the move cursor drawn on
            // top. The flag survives the restart (UWGameStart.StartedFrom).
            if (_player.Scene.GameStart.StartedFrom == UWGameStart.KindEnum.NewCharacter)
                return;

            // NOT AFTER LEAVING A GAME for the main menu (UWGameStart.LeaveToMainMenu), NOR AFTER A SWITCH of
            // game (UWGameStart.SwitchGame): straight to the menu.
            if (_player.Scene.GameStart.TakeSkippedOpening())
                return;

            // THE WHOLE OPENING CAN BE SWITCHED OFF: logos, title and intro, straight to the main
            // menu. The switch is in the Game menu of the bar (UWSetupMenu) and lives in
            // UWUserSettings.
            if (!_player.Scene.Settings.ShowOpeningSequence)
                return;

            // THE WHOLE OPENING RUNS HERE, logos and title. Switching it off is the player's business,
            // one line up.
            //
            // NOT RIGHT HERE, THOUGH: at this moment the game's data is usually not there yet and
            // Prepare would fail, so the opening would be swallowed with a warning in the log. So
            // the same as for the intro after character creation - the wish is noted and Update
            // starts it as soon as the data is there.
            _splashWhenDataReady = true;
        }

        /// <summary>UWIntroPlayer.Update, before anything else of it but the Linux pointer: the
        /// title's time, and the opening or the intro once the data is there.</summary>
        public void Update()
        {
            // The title's time is up: the regular end, so the main menu follows as after the last
            // frame.
            if (_titleRunning && _player.IsPlaying && Time.unscaledTime >= _titleEndsAt)
            {
                _titleRunning = false;
                _player.Finish();
            }

            if (_splashWhenDataReady && !_player.IsPlaying && IsDataReady())
            {
                _splashWhenDataReady = false;

                // Asked here, by the data loaded: at OnStart the game in the settings is not yet the one starting.
                if (!Opening.Begin(_player.Scene))
                    return;

                _openingAtStartup = true;
                _player.PlaySplashScreens();
            }
        }

        /// <summary>UWIntroPlayer.Stop: the title's own end is off.</summary>
        public void OnStop()
        {
            _titleRunning = false;
            ShownLogo = null;
        }

        private bool IsDataReady()
        {
            return _player.Scene.Data != null;
        }

        /// <summary>The logos, then the title - see UWIntroPlayer.PlaySplashScreens, which starts
        /// it.</summary>
        public IEnumerator Run()
        {
            Opening.StartMusic(_player.Scene);

            yield return ShowSplash(UWTexture.TextureTypes.PRES1);
            yield return ShowSplash(UWTexture.TextureTypes.PRES2);

            _player.ReleasePlayback();

            // Should a logo have failed to draw, the cover of the start would still be up and the
            // title would play invisibly beneath it. The title fades in from black anyway.
            _player.Scene.Cover.Hide();

            // The animated title between the logos and whatever follows - see the class comment
            // of PlaySplashScreens. When it has run it carries on by itself.
            _player.PlayCutscene(TitleCutscene, AfterSplashScreens);

            // ... and after _titleSeconds at the latest, which Update watches, where the title does not end by itself.
            if (_player.IsPlaying)
            {
                _titleRunning = true;
                _titleEndsAt = Time.unscaledTime + Opening.TitleLimit(Mathf.Max(0f, _player.TitleSeconds));
            }
        }

        public void AfterSplashScreens()
        {
            bool atStartup = _openingAtStartup;

            _openingAtStartup = false;

            if (_player.PlayOnStart)
            {
                _player.Play();
                return;
            }

            if (atStartup)
                Opening.Follow(_player);
        }

        /// <summary>Show a logo, then the black pause. A key press skips
        /// the current picture - company logos you cannot click away are an
        /// imposition, and the original lets you cancel them too.</summary>
        private IEnumerator ShowSplash(UWTexture.TextureTypes type)
        {
            // Wait one frame before checking for a key press: otherwise exactly the
            // key that started the playback counts immediately as a skip and the logo would be
            // gone again in the same frame.
            yield return null;

            if (!_view.DrawFullScreenBitmap(type))
                yield break;

            // The picture track is tinted with _brightness, which the interpreter (UWCutsceneRunner)
            // sets to 0 when the script fades in from black. Without the reset the logos would come
            // out black.
            _view.SetBrightness(1f);

            _view.ShowPicture();
            ShownLogo = type;

            // The black cover of the start (UWSceneStart) steps aside the moment the logo
            // stands - in the same frame, so the game never shows in between.
            _player.Scene.Cover.Hide();

            // THE LOGO'S TIME COUNTS FROM ITS FIRST DRAWN FRAME: counted from before, a long first frame (the second
            // game's start loads while the first logo goes up) would take it all.
            yield return null;

            float until = Time.unscaledTime + Mathf.Max(0f, _player.SplashSeconds);
            bool skipped = false;

            // A KEY OR A CLICK moves on to the next picture. The click is collected in Update, see
            // _advanceRequested.
            while (Time.unscaledTime < until)
            {
                if (_player.WasSkipPressed() || _player.AdvanceRequested)
                {
                    _player.AdvanceRequested = false;
                    skipped = true;

                    break;
                }

                yield return null;
            }

            // The pause stays black instead of revealing the game: the picture is
            // cleared and stays visible.
            _view.FillBlack();
            ShownLogo = null;

            // Whoever clicked the logo away wants the next one, not a black pause first.
            if (skipped)
                yield break;

            until = Time.unscaledTime + Mathf.Max(0f, _player.SplashGapSeconds);

            while (Time.unscaledTime < until)
            {
                if (_player.WasSkipPressed() || _player.AdvanceRequested)
                {
                    _player.AdvanceRequested = false;

                    break;
                }

                yield return null;
            }
        }
    }
}
