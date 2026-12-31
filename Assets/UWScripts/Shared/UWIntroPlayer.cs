using System.Collections;
using System.IO;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// Plays the introduction and every other cutscene, the logos and the victory screens.
    ///
    /// THE CUTSCENE ITSELF is the game's (IUWCutscenePlayer: UWCutscenePlayerUw1, UWCutscenePlayerUw2): its script, the
    /// engine-free interpreter driven once per frame, and what that asks for - the picture, the speech, the subtitle.
    ///
    /// This component keeps the public surface, the Inspector values,
    /// Start/Update/LateUpdate and their order, the input lock and every pointer visibility write;
    /// UWCutsceneView draws (full screen, the view window, the leather frame), UWSplashSequence
    /// holds the opening (logos, title, the intro when it is due) and UWVictoryScreens the two
    /// pictures after the end sequence.
    /// </summary>
    public class UWIntroPlayer : UWSceneBehaviour
    {
        [Header("Intro")]
        [SerializeField]
        [Tooltip("Play automatically when the scene starts.")]
        private bool _playOnStart;

        [Header("Splash screens")]
        [SerializeField]
        [Tooltip("Display time per logo in seconds. Not from the data - in the original it depends on a busy-wait loop and thus on CPU speed.")]
        private float _splashSeconds = 4f;

        [SerializeField]
        [Tooltip("Black pause between the logos in seconds.")]
        private float _splashGapSeconds = 0.6f;

        [SerializeField]
        [Tooltip("How long the animated title stays before it ends by itself, in seconds. Ours, not the original's: its control file would run about twelve seconds (per user, 2026-09-22: four, like a logo).")]
        private float _titleSeconds = 4f;

        [Header("Intro")]
        [SerializeField]
        [Tooltip("Frame rate if an animation file does not specify its own.")]
        private int _fallbackFrameRate = 6;

        [SerializeField]
        [Tooltip("Seconds per character for lines without a speech recording.")]
        private float _secondsPerCharacter = 0.06f;

        [SerializeField]
        [Tooltip("Minimum duration of a line without a speech recording, in seconds.")]
        private float _minimumLineDuration = 1.5f;

        [SerializeField]
        [Tooltip("How long the subtitle stays up after the recording ends, in seconds.")]
        private float _subtitleHold = 0.3f;

        [SerializeField]
        [Tooltip("Height of the subtitle above the bottom screen edge, in original pixels (320x200).")]
        private float _subtitleBottomOffset = 8f;

        /// <summary>
        /// Which cutscene is running. Zero is the intro; Garamon's dreams are 24
        /// to 33 (see UWSleepRules).
        ///
        /// THE FILE NAMES ARE OCTAL, not decimal: 24 becomes CS030, 33 becomes CS041. The
        /// conversion is done by UWCutscene.FileName, which also serves the open-file commands in
        /// the script. CS030 to CS037, CS040 and CS041 are all in the data, so the two dream stages the
        /// random roll can reach beyond CS037 do exist.
        /// </summary>
        private int _cutscene;

        private DataImport _data;

        private UWSoundPlayer _soundPlayer;

        private Coroutine _playback;

        /// <summary>The canvas and the pictures.</summary>
        private readonly UWCutsceneView _view;

        /// <summary>The logos, the title, and when the opening is due.</summary>
        private readonly UWSplashSequence _splash;

        /// <summary>The logo standing now, null between and after them.</summary>
        internal UWTexture.TextureTypes? ShownLogo => _splash.ShownLogo;

        /// <summary>WIN1 and WIN2 after the end sequence.</summary>
        private readonly UWVictoryScreens _victory;

        /// <summary>The cutscenes of the data's game, null until a sequence first needed the data.</summary>
        private IUWCutscenePlayer _cutscenes;

        public UWIntroPlayer()
        {
            _view = new UWCutsceneView(this);
            _splash = new UWSplashSequence(this, _view);
            _victory = new UWVictoryScreens(this, _view);
        }

        /// <summary>Plays any cutscene - for the dreams while sleeping.</summary>
        public void PlayCutscene(int cutscene)
        {
            _cutscene = cutscene;
            Play();
        }

        /// <summary>As above; onFinished runs when the sequence ends or is cancelled with Escape
        /// - also immediately if it does not start at all. For the end sequence,
        /// after which the victory screens come.</summary>
        public void PlayCutscene(int cutscene, System.Action onFinished)
        {
            PlayCutscene(cutscene);

            if (IsPlaying)
                _onFinished = onFinished;
            else if (onFinished != null)
                onFinished();
        }

        /// <summary>What runs after the regular end. Stop alone - e.g. when another sequence
        /// starts - discards it.</summary>
        private System.Action _onFinished;

        /// <summary>Ends the playback and then invokes the callback.</summary>
        private void EndPlayback()
        {
            System.Action onFinished = _onFinished;

            _finishFrame = Time.frameCount;

            Stop();

            if (onFinished != null)
                onFinished();
        }

        /// <summary>Are the victory screens showing? Then continue only by key or click.
        /// </summary>
        private bool _showingVictory;

        /// <summary>
        /// The two victory screens after UW.EXE EndGameFunctions_ovr143_1186: WIN1.BYT until a
        /// key press or click, then WIN2.BYT with the character's stats, again until a
        /// key press. Both with palette 7 (see UWTextures).
        /// </summary>
        public void PlayVictoryScreens(System.Action onFinished)
        {
            Stop();

            if (!EnsureData())
            {
                if (onFinished != null)
                    onFinished();

                return;
            }

            _view.EnsureCanvas();
            SetInputLock(true);
            Input.Pointer.IsShown = false;

            _showingVictory = true;
            _onFinished = onFinished;
            _playback = StartCoroutine(_victory.Run());
        }

        public bool IsPlaying => _playback != null;

        /// <summary>The sequence last asked for (the smoke's steps 'opening' and 'introduction'); read only.</summary>
        internal int Cutscene => _cutscene;

        /// <summary>The frame a sequence last ended in (EndPlayback).</summary>
        private int _finishFrame = -1;

        /// <summary>
        /// Whether the game's keys must stay silent: a sequence plays, or one ended in this very
        /// frame - the Escape that cancelled a dream would otherwise also open the modern game menu, as the game's
        /// key routing (UWGameUI) runs after the cancel in the same frame.
        /// </summary>
        public bool HoldsKeys => IsPlaying || _finishFrame == Time.frameCount;

#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
        private float _nextLinuxCursorHide;
#endif

        protected override void Entered()
        {
            JoinInput(UWInputLayer.Cutscene, () => HoldsKeys);
        }

        private void Start()
        {
            // What the opening owes at this start - after character creation, loading, the
            // switch in the bar: UWSplashSequence.OnStart.
            _splash.OnStart();
        }

        /// <summary>Is an opening still owed that has not started yet? The main menu asks, so
        /// that it does not put itself in front of it (UWMainMenu.AutoShow).</summary>
        public bool IsOpeningPending
        {
            get { return _splash.IsOpeningPending; }
        }

        /// <summary>
        /// The two company logos before the game.
        ///
        /// Order and pictures come from the original: first PRES1.BYT ("origin
        /// presents") with palette 5, then PRES2.BYT ("a blue sky prod. game") with palette 6,
        /// then the animated title. The DISPLAY TIME, however, is stored nowhere - in the
        /// original a busy-wait loop counts there, which depends on CPU speed.
        /// In DOSBox with high cycles the pictures are therefore gone before you recognise them.
        /// Two seconds per logo are chosen, not measured.
        ///
        /// THE TITLE IS CUTSCENE 9 - the file name is octal, so CS011 - and
        /// it is the lettering "Ultima Underworld - the stygian abyss" over the stone, ten
        /// frames at five per second. Its control file fades in at frame 1, repeats the segment
        /// from frame 7 seven times at frame 8 and ends at frame 9; the player handles
        /// all three commands.
        /// </summary>
        public void PlaySplashScreens()
        {
            Stop();

            if (!EnsureData() || !_cutscenes.PrepareLogos(_cutscene))
                return;

            // As for every sequence (see Play): no other input, and the cursor is off - set
            // AFTER the lock, whose setter restores the cursor itself. The click that started it does not
            // count.
            SetInputLock(true);
            Input.Pointer.IsShown = false;
            _advanceRequested = false;
            _playStartFrame = Time.frameCount;

            _playback = StartCoroutine(_splash.Run());

            // Escape during a logo ends it the same way the title ends - EndPlayback calls this.
            _onFinished = _splash.AfterSplashScreens;
        }

        /// <summary>Whether a key or a pad button was pressed this frame - the logos and the
        /// victory screens move on by it.</summary>
        internal bool WasSkipPressed()
        {
            // Any gamepad button skips as well (UWGamepad).
            return Input.AnyKeyPressed || Input.Pad.AnyPressed(false);
        }

        /// <summary>The click that advances a running playback and Esc that ends it.</summary>
        private void Update()
        {
#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
            // LINUX: the pointer stayed visible over the logos: hidden before the window is fully up, the player
            // loses it, and setting the same value again does nothing. So while a sequence plays it
            // is shown and hidden again within one frame, twice a second; Windows does not need it
            // (UWPointer.ReassertHidden, where the Cursor is written).
            if (IsPlaying && Time.unscaledTime >= _nextLinuxCursorHide)
            {
                _nextLinuxCursorHide = Time.unscaledTime + 0.5f;
                Input.Pointer.ReassertHidden();
            }
#endif

            // The title's time, then the opening or the intro once the data is there - in this
            // order, where it stood before the split.
            _splash.Update();

            if (IsPlaying)
                _view.HideSubtitleWhenDue();

            // THE CLICK IS COLLECTED HERE, not in the coroutine. wasPressedThisFrame
            // only holds for one frame, and the wait steps of the sequence do not necessarily
            // run in that same frame, so the click would get lost.
            if (IsPlaying)
            {
                if (Input.Pointer.HasMouse
                    && (Input.Pointer.LeftPressed || Input.Pointer.RightPressed)
                    && Time.frameCount != _playStartFrame)
                {
                    // A cutscene's click goes to its interpreter; the logos' and the victory
                    // screens' to _advanceRequested.
                    if (IsCutsceneRunning)
                        _cutscenes.Click();
                    else
                        _advanceRequested = true;
                }
            }

            // The victory screens take every key themselves (UWVictoryScreens.WaitForKeyOrClick).
            if (!Input.HasKeyboard || _showingVictory)
                return;

            if (!IsPlaying)
                return;

            // The running cutscene's keys are its interpreter's; Escape at a logo ends the logos.
            if (IsCutsceneRunning)
                _cutscenes.ReadKeys(Time.frameCount == _playStartFrame);
            else if (Scene.InputLayers.Takes(UWInputLayer.Cutscene))
                EndPlayback();
        }

        private bool IsCutsceneRunning => _cutscenes != null && _cutscenes.IsRunning;

        /// <summary>Plays the sequence last asked for; the introduction before one was.</summary>
        public void Play()
        {
            Stop();

            if (!EnsureData())
                return;

            // The click that started the sequence must not skip it: the right click that confirms
            // the repair question starts the anvil sequence, and the same frame's click would then tear
            // through all of it, which has no text line to clear the flag.
            _advanceRequested = false;
            _playStartFrame = Time.frameCount;

            IEnumerator run = _cutscenes.Play(_cutscene);

            if (run == null)
                return;

            // DURING A SEQUENCE ALL OTHER INPUT IS OFF. The conversation uses the same
            // switch: it stops look, movement and interaction (see
            // UWControlScheme.IsUIModalOpen and the checks in UWPlayerLook, UWPlayerMovement
            // and UWWorldInputLoop). Without it the character would keep walking during a dream, and the
            // click to advance would have struck on the side as well.
            SetInputLock(true);

            // The cursor is off meanwhile - there is nothing to click. Set AFTER the lock:
            // its setter restores the cursor state itself.
            Input.Pointer.IsShown = false;

            _playback = StartCoroutine(run);
        }

        /// <summary>Frame in which Play was called - its click does not count, see Play.</summary>
        private int _playStartFrame = -1;

        public void Stop()
        {
            _onFinished = null;
            _showingVictory = false;
            _splash.OnStop();

            if (_playback != null)
            {
                StopCoroutine(_playback);
                _playback = null;
            }

            _cutscenes?.Stop();

            _view.ShowSubtitle(null, Color.white);

            // A spoken line stops with the sequence, so it does not keep playing after Escape.
            if (_soundPlayer != null)
                _soundPlayer.StopSpeech();

            _view.HidePicture();

            SetInputLock(false);

            Input.Pointer.IsShown = true;
        }

        /// <summary>Stops all input that does not belong to the sequence.</summary>
        private void SetInputLock(bool locked)
        {
            if (_controlScheme == null)
                _controlScheme = Scene.ControlScheme;

            if (_controlScheme != null)
                _controlScheme.SetUiModal("cutscene", locked);
        }

        private UWControlScheme _controlScheme;

        /// <summary>A click during the logos or the victory screens (both buttons count); a
        /// cutscene's click goes to its interpreter instead (UWCutsceneRunner.RequestAdvance).
        /// </summary>
        private bool _advanceRequested;

        private bool EnsureData()
        {
            if (_data == null)
                _data = Scene.Data;

            if (_data == null)
                Debug.LogWarning("UWIntroPlayer: no game data found.");

            if (_data != null && _cutscenes == null)
                _cutscenes = UWFrontEnd.OfData(_data).CreateCutscenePlayer(this, _view);

            return _data != null;
        }

        /// <summary>The black backdrop and the leather frame follow the picture - see
        /// UWCutsceneView.LateUpdate. After the coroutines and before drawing.</summary>
        private void LateUpdate()
        {
            // THE POINTER STAYS HIDDEN WHILE A SEQUENCE PLAYS (show_cutscene's mouse_hide in both games): a modal hold shows
            // it (UWControlScheme.ApplyCursorState), and one released during the sequence - the second game's conversation
            // that leaves the ending behind it closes after starting it - shows it again.
            if (IsPlaying && Input.Pointer.IsShown)
                Input.Pointer.IsShown = false;

            _view.LateUpdate();
        }

        // ------------------------------------------------- for the parts

        /// <summary>The game data, null until a sequence first needed it.</summary>
        internal DataImport Data => _data;

        /// <summary>The CUTS folder next to DATA.</summary>
        internal string CutsPath
        {
            get
            {
                string trimmed = _data.GameData.DataPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

                return Path.Combine(Path.GetDirectoryName(trimmed), "CUTS");
            }
        }

        /// <summary>The player of the recordings, made with the first that needs it.</summary>
        internal UWSoundPlayer Speech
        {
            get
            {
                if (_soundPlayer == null)
                    _soundPlayer = GetComponent<UWSoundPlayer>();

                if (_soundPlayer == null)
                    _soundPlayer = Scene.Add<UWSoundPlayer>(gameObject);

                return _soundPlayer;
            }
        }

        internal int FallbackFrameRate => _fallbackFrameRate;

        internal float SecondsPerCharacter => _secondsPerCharacter;

        internal float MinimumLineDuration => _minimumLineDuration;

        internal float SubtitleHold => _subtitleHold;

        internal float SubtitleBottomOffset => _subtitleBottomOffset;

        internal float SplashSeconds => _splashSeconds;

        internal float SplashGapSeconds => _splashGapSeconds;

        internal float TitleSeconds => _titleSeconds;

        internal bool PlayOnStart => _playOnStart;

        /// <summary>See _advanceRequested.</summary>
        internal bool AdvanceRequested
        {
            get { return _advanceRequested; }
            set { _advanceRequested = value; }
        }

        /// <summary>The regular end of a sequence: Stop, then what was to follow (EndPlayback).</summary>
        internal void Finish()
        {
            EndPlayback();
        }

        /// <summary>The logos are done and the title is about to start in their place: forget the
        /// logos' coroutine without stopping it, so the title's Stop does not end the routine that
        /// starts it.</summary>
        internal void ReleasePlayback()
        {
            _playback = null;
        }

        [ContextMenu("Play splash screens")]
        private void PlaySplashFromMenu()
        {
            PlaySplashScreens();
        }

        [ContextMenu("Play intro")]
        private void PlayFromMenu()
        {
            Play();
        }
    }
}
