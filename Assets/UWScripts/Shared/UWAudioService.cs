using UnderworldRevisited.Uw1;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport;
using UWDataImport.Audio;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// The game's one door to the sound: the effects, the music themes, the instruments. One for the program
    /// (UWSceneObjects.Audio), as the music goes on over the scenes: it holds the one reference to the game data and to
    /// UWAudioMixer. The effect numbers are engine-free in UWSoundEffectId, the themes in UWMusicSelector.
    ///
    /// THE MUSIC: which theme plays when is engine-free in UWMusicSelector; this class plays the pieces through
    /// UWAudioMixer, which picks the file for the device (UWAudioMixCore.SelectPiece).
    /// Each game has its music director (IUWMusicDirector, made by its profile), Music is the running
    /// game's; this class hands it the look at the game (UWMusicFrame) and asks no game itself.
    ///
    /// DISTANCE as in the original (seg014_8AE): distance in eighths of a tile, full volume
    /// up to 8, nothing from 48, linear in between. Stereo panning is dropped - the AdLib is
    /// mono, and it was in 1992 too.
    ///
    /// WHERE ONE HEARS FROM: the player object's place, the session's motion core (TryGetListenerPosition, the one place that
    /// decides it), as the original measures from the player (seg014_8AE) and the rules see him. Not Camera.main: the
    /// camera on the body sits 8 units beside the core, and in noclip, where that camera is off, every sound would play at
    /// full volume - all the creatures' steps of the level at once.
    /// Never UWViewpoint.Current: that one follows a detached camera, and during Roaming Sight the sounds would then be
    /// measured from the flying eye instead of from the figure. Before a world (no core) Camera.main.
    /// </summary>
    public sealed class UWAudioService
    {
        private readonly UWSceneObjects _scene;

        private readonly UWMusicOutput _output;

        private readonly MusicHost _host;

        private UWAudioMixer _mixer;

        private DataImport _data;

        public UWAudioService(UWSceneObjects scene)
        {
            _scene = scene;
            _output = new UWMusicOutput(this);
            _host = new MusicHost(this);
            Mt32 = new UWMt32RomFolder(() => !string.IsNullOrEmpty(scene.Settings.Mt32RomPath) ? scene.Settings.Mt32RomPath : scene.UserFolder.Combine("MT32"));
        }

        /// <summary>The sound engine; null before the first game data and once it is destroyed.</summary>
        private UWAudioMixer Mixer => _mixer != null ? _mixer : null;

        /// <summary>The game's sound data; null before the first game data and without the files.</summary>
        private UWSound Sound => UWSoundFolders.Of(_data?.GameData);

        /// <summary>Is the sound the second game's? Its effects play the UWnn recordings and follow their source (PlayEffectAt,
        /// FollowDigitalSource); the music asks its director (Music).</summary>
        public bool IsUw2 => Sound != null && Sound.Game == UWGame.Uw2;

        // ------------------------------------------------------------------
        // The music directors
        // ------------------------------------------------------------------

        /// <summary>Each game's director, made once by its profile on the one output, kept over the scenes.</summary>
        private readonly System.Collections.Generic.Dictionary<UWGame, IUWMusicDirector> _directors =
            new System.Collections.Generic.Dictionary<UWGame, IUWMusicDirector>();

        /// <summary>The running game's music director: the data's game, before any data the session's.</summary>
        public IUWMusicDirector Music
        {
            get
            {
                IUWGameProfile game = _data != null && _data.GameData != null ? _data.GameData.Profile : _scene.Session.Game;

                if (!_directors.TryGetValue(game.Game, out IUWMusicDirector director))
                {
                    director = game.CreateMusicDirector(_output, _host);
                    _directors[game.Game] = director;
                }

                return director;
            }
        }

        /// <summary>The first game's director while the first game's music runs, else null - for its own screens and rules,
        /// whose calls do nothing in the other game.</summary>
        public UWMusicDirectorUw1 MusicUw1 => Music as UWMusicDirectorUw1;

        /// <summary>The second game's director while its music runs, else null (as MusicUw1).</summary>
        public UWMusicDirectorUw2 MusicUw2 => Music as UWMusicDirectorUw2;

        /// <summary>The first game's combat mode as the mixer saw it on the last frame (RefreshMusic).</summary>
        private bool _combatMode;

        /// <summary>The look at the game the directors read (UWMusicFrame): both games' screens, no game asked.</summary>
        private sealed class MusicHost : IUWMusicFramePort
        {
            private readonly UWAudioService _audio;

            public MusicHost(UWAudioService audio)
            {
                _audio = audio;
            }

            private UWSceneObjects Scene => _audio._scene;

            public IUWRandom Random => Scene.Session.PresentationRandom;

            public UWMusicFrame Frame
            {
                get
                {
                    UWGameUI ui = Scene.GameUi;
                    UWIntroPlayer sequence = Scene.IntroPlayer;
                    bool gameScreenUp = Scene.Uw2.Screen != null;

                    return new UWMusicFrame
                    {
                        Now = Time.time,
                        MusicEnabled = Scene.SoundOptions.MusicEnabled,
                        HasScene = Scene.LevelObject != null,
                        HasWorld = Scene.Session.World.HasWorld,
                        WeaponDrawn = _audio._combatMode || (gameScreenUp && Scene.Session.PlayerState.IsWeaponDrawn),
                        MenuOpen = Scene.Screens.IsMainMenuOpen,
                        ConversationOpen = Scene.Screens.IsConversationOpen,
                        MapOpen = (ui != null && ui.Map != null && ui.Map.IsMapVisible) || Scene.Uw2.IsMapOpen,
                        OutsideWorld = Scene.Holds.IsOutsideTheWorld,
                        CutscenePlaying = sequence != null && sequence.IsPlaying,
                        GameScreenUp = gameScreenUp,
                        // The world's level (the second game's walking themes' world); the first game's director does not ask.
                        Level = Scene.LevelIndex + 1
                    };
                }
            }
        }

        /// <summary>At the start of a scene: the sound engine (made once, it survives the scene),
        /// the theme logic and the effects get the game data. If a piece from the previous scene is
        /// still playing - the sound survives the restart (see UWAudioMixer.Make) -, it stays,
        /// theme included. NOT THE OTHER GAME'S: after a switch of game its piece ends here. Each director keeps the theme it
        /// played last, and with the other game's piece running it would take that for its own and start nothing.</summary>
        public void Init(DataImport data)
        {
            if (Mixer != null)
                Mixer.FollowEffectBank(data);
            else
                _mixer = UWAudioMixer.Make(data, _scene);

            IUWMusicDirector before = _data != null ? Music : null;

            _data = data;

            if (before != null && before != Music)
                StopMusic();

            Music.Reset();
        }

        // ------------------------------------------------------------------
        // Effects
        // ------------------------------------------------------------------

        /// <summary>The distance counts in eighths of a tile (see UWSoundAttenuation).</summary>
        private const float UnitsPerTile = 8f;

        /// <summary>
        /// THE SOUNDS THE GAME ASKS FOR, for the session trace: an effect with its number as
        /// asked ("e12", "e12+5" with an offset, "e12@90" at a place with the volume the distance gave), the water's rushing
        /// begun and ended ("water", "water off") and the music's pieces ("music 3", "music off"). What the game asks, not
        /// what the mixer took: whether the one digital channel was free depends on the real time a recording plays, and the
        /// trace runs at its own rate. Null outside the trace.
        /// </summary>
        internal System.Action<string> Heard;

        /// <summary>PlayEffectAt names its effect itself (with the volume), the PlayEffect it calls then names nothing.</summary>
        private bool _heardNamed;

        private void RaiseHeard(string what)
        {
            Heard?.Invoke(what);
        }

        /// <summary>Without a position, with an offset to the entry's velocity.</summary>
        public void PlayEffect(int effect, int velocityOffset = 0)
        {
            if (Heard != null && !_heardNamed)
                RaiseHeard("e" + effect + (velocityOffset > 0 ? "+" : string.Empty) + (velocityOffset != 0 ? velocityOffset.ToString() : string.Empty));

            effect = RemapUw2(effect);

            UWAudioMixer mixer = Mixer;

            if (mixer == null || Sound == null)
                return;

            // THE SECOND GAME'S RECORDINGS FROM EFFECT 100 (the effect trap on level 72 laughs): play_effect takes an
            // effect above 0x63 without a SOUNDS.DAT entry, at full volume in the
            // middle, and digi_fx_play plays SOUND/UWnn.VOC (nn = effect - 100) with the priority 0x7D00 (uw2
            // sound/SOUND.C). No such effect is dropped at the table's end.
            if (effect >= UWSoundsDat.FirstUwVocEffect && PlayUwVoc(mixer, effect))
                return;

            if (effect < 0 || effect >= Sound.Effects.Count)
                return;

            if (!PlayDigital(mixer, effect, velocityOffset))
                mixer.PlayEffect(Sound.Effects[effect], velocityOffset);
        }

        /// <summary>play_effect's two aliases (uw2 SOUND.C:1095): the game's sound variant's
        /// (IUWSoundVariant.PlayedEffect).</summary>
        private int RemapUw2(int effect)
        {
            if (_data == null || _data.GameData == null)
                return effect;

            return _data.GameData.Profile.Sound.PlayedEffect(effect);
        }

        /// <summary>digi_fx_play's priority for the UWnn recordings.</summary>
        private const int UwVocPriority = 0x7D00;

        /// <summary>A UWnn.VOC recording at full volume (the second game only; GetEffectVoc gives nothing for the first).</summary>
        private bool PlayUwVoc(UWAudioMixer mixer, int effect)
        {
            UWVoc voc = Sound.GetEffectVoc(effect);

            if (voc == null || !voc.IsLoaded)
                return false;

            mixer.PlayDigitalEffect(voc.Samples, voc.SampleRate, 1f, UwVocPriority);

            return true;
        }

        /// <summary>The volume at which the original's channel plays a recording to the full.</summary>
        private const int FullVolume = 0x7F;

        /// <summary>
        /// play_effect tries the one digital channel first (uw2 sound/SOUND.C:1117): an effect whose SOUNDS.DAT entry
        /// has the flag plays its SPnn.VOC there, when its priority (the entry's plus the volume) is at least the
        /// playing one's. False falls back to the note on the AdLib, as the original does. The first game has no flag.
        /// </summary>
        private bool PlayDigital(UWAudioMixer mixer, int effect, int velocityOffset)
        {
            UWSoundsDat table = Sound.SoundsDat;

            if (table == null || effect >= table.Effects.Count || table.Effects[effect].Digital == 0)
                return false;

            UWVoc voc = Sound.GetEffectVoc(effect);

            if (voc == null || !voc.IsLoaded)
                return false;

            int volume = Mathf.Clamp(table.Effects[effect].Volume + velocityOffset, 0, FullVolume);

            return mixer.PlayDigitalEffect(voc.Samples, voc.SampleRate, volume / (float)FullVolume, table.Effects[effect].Priority + volume);
        }

        /// <summary>At a position in the world, with distance attenuation relative to the player. In the second game a
        /// recording on the digital channel keeps its volume to the player's place while it plays, from this point or from
        /// follow while that lives (FollowDigitalSource).</summary>
        public void PlayEffectAt(int effect, Vector3 worldPosition, int volumeDelta = 0, Transform follow = null)
        {
            int asked = effect;

            effect = RemapUw2(effect);

            if (Sound == null || effect < 0 || effect >= Sound.Effects.Count)
                return;

            Vector3 listener;

            if (!TryGetListenerPosition(out listener))
            {
                PlayEffect(effect, volumeDelta);
                return;
            }

            float dx = (worldPosition.x - listener.x) / UWWorldScale.TileSize * UnitsPerTile;
            float dz = (worldPosition.z - listener.z) / UWWorldScale.TileSize * UnitsPerTile;
            int distance = Mathf.FloorToInt(Mathf.Sqrt((dx * dx) + (dz * dz)));

            // The attenuation is the original's (UWSoundAttenuation, P3 of the engine separation).
            int baseVolume = Sound.Effects[effect].Velocity;
            int volume = UWSoundAttenuation.GetVolume(distance, baseVolume, volumeDelta);

            if (volume < 0)
                return;

            UWAudioMixer mixer = Mixer;
            int tokenBefore = mixer != null ? mixer.DigitalToken : 0;

            if (Heard != null)
                RaiseHeard("e" + asked + "@" + volume);

            _heardNamed = true;

            try
            {
                PlayEffect(effect, volume - baseVolume);
            }
            finally
            {
                _heardNamed = false;
            }

            // update_digi_playback (uw2 sound/SOUND.C:612): digi_src type 1 (play_effect's point) or 2 (the missile
            // play_effect_on_mobile_src follows) - the first game re-reads nothing.
            if (IsUw2 && mixer != null && mixer.DigitalToken != tokenBefore)
            {
                _followToken = mixer.DigitalToken;
                _followEffect = effect;
                _followDelta = volumeDelta;
                _followPoint = worldPosition;
                _followTransform = follow;
            }
        }

        private int _followToken = -1;

        private int _followEffect;

        private int _followDelta;

        private Vector3 _followPoint;

        private Transform _followTransform;

        /// <summary>
        /// THE DIGITAL SOUND FOLLOWS THE PLAYER'S PLACE: the second game re-reads
        /// the digital channel's volume every pass of its loop (update_digi_playback with sound_move) - from the point the
        /// sound came from, or from the missile that launched it - so walking away from a creaking door makes it fainter
        /// while it plays. Called by the mixer every frame; nothing once another recording has the channel. Stereo, which
        /// sound_move works out as well, stays out (UWSoundAttenuation).
        /// </summary>
        public void FollowDigitalSource()
        {
            UWAudioMixer mixer = Mixer;

            if (mixer == null || _followToken < 0 || Sound == null || !IsUw2)
                return;

            if (_followToken != mixer.DigitalToken)
            {
                _followToken = -1;
                _followTransform = null;

                return;
            }

            if (_followTransform != null)
                _followPoint = _followTransform.position;

            UWSoundsDat table = Sound.SoundsDat;
            Vector3 listener;

            if (table == null || _followEffect >= table.Effects.Count || _followEffect >= Sound.Effects.Count
                || !TryGetListenerPosition(out listener))
                return;

            float dx = (_followPoint.x - listener.x) / UWWorldScale.TileSize * UnitsPerTile;
            float dz = (_followPoint.z - listener.z) / UWWorldScale.TileSize * UnitsPerTile;
            int distance = Mathf.FloorToInt(Mathf.Sqrt((dx * dx) + (dz * dz)));
            int baseVolume = Sound.Effects[_followEffect].Velocity;
            int volume = UWSoundAttenuation.GetVolume(distance, baseVolume, _followDelta);

            // Out of reach the card plays on at nothing (sound_move gives 0), as the original's.
            int digital = volume < 0 ? 0 : Mathf.Clamp(table.Effects[_followEffect].Volume + (volume - baseVolume), 0, FullVolume);

            if (!mixer.SetDigitalVolume(_followToken, digital / (float)FullVolume))
                _followToken = -1;
        }

        /// <summary>Where the sounds are heard from - see the class comment: the session's player's feet, else the main
        /// camera. False with neither: the sound then plays at full volume.</summary>
        public bool TryGetListenerPosition(out Vector3 position)
        {
            UWPlayerMotion motion = _scene.Session.PlayerState.Motion;

            if (motion != null)
            {
                position = UWPlayerMovement.FeetPointOf(motion);

                return true;
            }

            Camera camera = Camera.main;

            position = camera != null ? camera.transform.position : Vector3.zero;

            return camera != null;
        }

        /// <summary>
        /// THE RUSHING OF THE WATER: while the player is in water, the original keeps effect 0
        /// going and ends it when he leaves - SurfaceFootsteps_seg034_2F89_713 plays it in place
        /// of the footsteps while PLAYER.DAT byte 0xB8 bit 0 is set, keeps the handle in
        /// dseg_5c99_77E and gives it back after 0x1800 counts, which starts it afresh. That is
        /// what one hears as a continuous rushing.
        ///
        /// Called every frame from UWPlayerTerrain: it starts the sound, starts it again when the
        /// program has ended, and cuts it off on leaving the water.
        /// </summary>
        public void UpdateWaterLoop(bool inWater)
        {
            UWAudioMixer mixer = Mixer;

            if (mixer == null)
                return;

            // NOT BEHIND THE MAIN MENU (both games): in the water, then to the main menu, and the rushing
            // would go on - the world stands behind the menu with the player still in the water). The original leaves the game
            // loop there, so nothing restarts the sound. The stop comes before the data test: the second game leaves for its
            // menu by loading the scene again, where the service has no game data yet.
            if (!inWater || _scene.Holds.IsOutsideTheWorld)
            {
                StopWaterLoop();

                return;
            }

            if (Sound == null || UWSoundEffectId.Water >= Sound.Effects.Count)
                return;

            if (!_waterHeard)
            {
                RaiseHeard("water");
                _waterHeard = true;
            }

            if (_waterVoice >= 0 && mixer.IsHeldEffectPlaying(_waterVoice))
                return;

            _waterVoice = mixer.StartHeldEffect(Sound.Effects[UWSoundEffectId.Water], 0);
        }

        /// <summary>Ends the water's rushing at once (UpdateWaterLoop; the second game's Leave, which loads the scene again:
        /// the rushing would go on in its main menu).</summary>
        public void StopWaterLoop()
        {
            UWAudioMixer mixer = Mixer;

            if (_waterVoice >= 0 && mixer != null)
                mixer.StopHeldEffect(_waterVoice);

            _waterVoice = -1;

            if (_waterHeard)
            {
                RaiseHeard("water off");
                _waterHeard = false;
            }
        }

        /// <summary>The rushing was named to Heard as begun, not yet as ended.</summary>
        private bool _waterHeard;

        /// <summary>The voice of the water rushing, or -1 - see UpdateWaterLoop.</summary>
        private int _waterVoice = -1;

        // ------------------------------------------------------------------
        // Music
        // ------------------------------------------------------------------

        /// <summary>The theme playing (the running game's director).</summary>
        public int CurrentTheme => Music.CurrentTheme;

        public int NewTheme => Music.NewTheme;

        /// <summary>Is a piece currently playing?</summary>
        public bool IsMusicPlaying => _output.IsPlaying;

        /// <summary>Every frame, from UWAudioMixer.Update: the director reconciles the request with what is playing
        /// (reference: RefreshMusic; the second game's change_music_maybe). weaponDrawn is the first game's combat mode.</summary>
        public void RefreshMusic(bool weaponDrawn)
        {
            _combatMode = weaponDrawn;
            Music.Tick();
        }

        /// <summary>The music device was switched while a piece played (UWAudioMixer): that theme
        /// starts again on the new one.</summary>
        public void ReplayMusic()
        {
            int theme = CurrentTheme;

            if (_output.IsReady && theme > 0)
                _output.Play(theme);
        }

        /// <summary>The music switched off (UWSoundOptions).</summary>
        public void StopMusic()
        {
            _output.Stop();
        }

        /// <summary>The pieces: the theme number in octal as the file number, played through the
        /// mixer, which takes the version for the device.</summary>
        private sealed class UWMusicOutput : IUWMusicOutputPort
        {
            private readonly UWAudioService _audio;

            public UWMusicOutput(UWAudioService audio)
            {
                _audio = audio;
            }

            public bool IsReady => _audio.Mixer != null && _audio.Mixer.IsReady && _audio._data != null;

            public bool IsPlaying => _audio._scene.Program.Script.Seconds.HasValue
                ? _started && _audio._scene.Scroll.Now - _startedAt < _seconds
                : _audio.Mixer != null && _audio.Mixer.IsMusicPlaying;

            /// <summary>The piece on a test run's clock (UWRunScript.Seconds): started and not stopped since, when, and for how long.</summary>
            private bool _started;

            private float _startedAt;

            private double _seconds;

            public void Play(int theme)
            {
                UWAudioMixer mixer = _audio.Mixer;

                _audio.RaiseHeard("music " + theme);
                _started = false;

                if (mixer == null)
                    return;

                // The second game's pieces in the log, one line a piece (its test list compares them with the original).
                if (_audio.IsUw2)
                    Debug.Log("[Music] Theme " + theme + " (" + UWSoundsDat.MusicName(UWGame.Uw2, theme, false) + ").");

                mixer.PlayPiece(_audio.Sound, UWMusicSelector.GetFileNumber(theme));
                _started = true;
                _startedAt = _audio._scene.Scroll.Now;
                _seconds = mixer.LastPieceSeconds;
            }

            public void Stop()
            {
                _audio.RaiseHeard("music off");
                _started = false;

                if (_audio.Mixer != null)
                    _audio.Mixer.StopMusic();
            }
        }

        // ------------------------------------------------------------------
        // The player's own music files
        // ------------------------------------------------------------------

        /// <summary>The MT-32 ROMs: looked for in the folder chosen in the settings, else in "MT32" beside settings.json.</summary>
        public UWMt32RomFolder Mt32 { get; }

        /// <summary>Where the player's recordings of the music are looked for: "Music" in the running
        /// game's folder beside settings.json, UW1/Music (UWGameFolder, UWMusicRecordings).</summary>
        public string RecordingFolder =>
            System.IO.Path.Combine(UWGameFolder.Under(_scene.UserFolder.Path, _scene.Installation.Game), UWMusicRecordings.FolderName);

        private string _recordingsCountedFor;

        private int _recordingCount;

        /// <summary>How many pieces have a recording in RecordingFolder, counted again when the folder
        /// or its contents changed (its last write time is the key, as for the MT-32 ROMs).</summary>
        public int RecordingCount
        {
            get
            {
                string folder = RecordingFolder;
                string key = folder + "|" + (System.IO.Directory.Exists(folder)
                    ? System.IO.Directory.GetLastWriteTimeUtc(folder).Ticks.ToString() : "-");

                if (key != _recordingsCountedFor)
                {
                    _recordingsCountedFor = key;
                    _recordingCount = UWMusicRecordings.Count(folder);
                }

                return _recordingCount;
            }
        }

        // ------------------------------------------------------------------
        // Instruments (UWInstrumentPlayer)
        // ------------------------------------------------------------------

        /// <summary>See UWAudioMixCore.BeginInstrument.</summary>
        public void BeginInstrument(int program)
        {
            if (Mixer != null)
                Mixer.BeginInstrument(program);
        }

        public void PlayInstrumentNote(int note)
        {
            if (Mixer != null)
                Mixer.PlayInstrumentNote(note);
        }

        public void StopInstrumentNote(int note)
        {
            if (Mixer != null)
                Mixer.StopInstrumentNote(note);
        }

        /// <summary>See UWAudioMixCore.EndInstrument.</summary>
        public void EndInstrument()
        {
            if (Mixer != null)
                Mixer.EndInstrument();
        }
    }
}
