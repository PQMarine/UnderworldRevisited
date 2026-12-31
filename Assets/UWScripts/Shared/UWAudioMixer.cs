using UnityEngine;
using UWDataImport;
using UWDataImport.Audio;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// The sound of the game in Unity: two emulated AdLib chips (UWOpl2), one for the music
    /// (UWAdlibMusicDevice), one for the sound effects (UWEffectSynth), or the music on General MIDI
    /// or the MT-32 (UWMusicDeviceSelector), mixed in Unity's audio thread via OnAudioFilterRead.
    ///
    /// The engine-free UWAudioMixCore holds the devices, the effects and the mix. What is here is what
    /// needs Unity: the AudioSource the filter hangs on, the audio thread, the lock, the settings
    /// read every frame, the device switch from the menu and the paths of the soundfont and the ROMs.
    ///
    /// THE LOCK: whatever comes from the game thread - a sound effect, a new piece - goes into the
    /// core under _lock, and OnAudioFilterRead mixes under it; nothing on the audio thread
    /// allocates. Making a device (a soundfont or ROMs loaded) happens outside it.
    ///
    /// Volumes and switches come from the settings (UWSettings), read anew every frame into one
    /// UWAudioSettings snapshot, so they can be adjusted in the Inspector.
    /// </summary>
    public class UWAudioMixer : UWSceneBehaviour
    {
        /// <summary>The device the music plays on now: the one the settings ask for, unless it
        /// could not start - then the AdLib.</summary>
        public UWMusicDeviceId MusicDevice => _core != null ? _core.MusicDevice : UWMusicDeviceId.AdLib;

        /// <summary>The soundfont of the General MIDI music, cut from FluidR3_GM by
        /// Tools/UWSoundFontTrim.</summary>
        public static string GeneralMidiSoundFontPath =>
            System.IO.Path.Combine(Application.streamingAssetsPath, "UWMusic", "UWGeneralMidi.sf2");

        public static bool IsGeneralMidiAvailable => System.IO.File.Exists(GeneralMidiSoundFontPath);

        private readonly object _lock = new object();

        private UWAudioMixCore _core;

        /// <summary>The player's recordings (UWMusicRecordings), played in place of the device.</summary>
        private UWMusicRecordingPlayer _recordings;

        /// <summary>The recordings that could not be played this run: their pieces go to the device.</summary>
        private readonly System.Collections.Generic.HashSet<string> _failedRecordings = new System.Collections.Generic.HashSet<string>();

        private int _requestedDevice = -1;

        // ------------------------------------------------------------------
        // THE AUDIO THREAD'S HEALTH IN THE LOG. The filter counts the frames it
        // mixed and the time it took; every HealthSeconds the game thread compares them with the output's rate and writes one
        // line when the filter was fed too little (the source starved or suspended) or mixing took too long (the CPU). No line
        // means our side delivered: a gap is after the filter. At most MaxHealthReports lines a run.
        // ------------------------------------------------------------------

        private const float HealthSeconds = 5f;

        private const int MaxHealthReports = 12;

        private int _outputRate;

        private long _framesMixed;

        private long _mixTicks;

        private float _healthSince = -1f;

        private long _framesAtCheck;

        private long _ticksAtCheck;

        private int _healthReports;

        private bool _requestedRecordings;

        private volatile bool _ready;

        /// <summary>The settings the audio thread reads, replaced (never changed) by the game
        /// thread.</summary>
        private volatile UWAudioSettings _settings = UWAudioSettings.Initial;

        /// <summary>The settings now (see UWAudioSettings).</summary>
        public UWAudioSettings Settings => _settings;

        /// <summary>Is a piece playing? One that has played to the end does not count. A recording
        /// counts while it loads.</summary>
        public bool IsMusicPlaying
        {
            get
            {
                if (_core == null)
                    return false;

                if (_recordings != null && _recordings.IsBusy)
                    return true;

                lock (_lock)
                {
                    return _core.IsMusicPlaying;
                }
            }
        }

        public bool IsReady => _ready;

        /// <summary>The sound engine on an object of its own, for UWAudioService.</summary>
        internal static UWAudioMixer Make(DataImport data, UWSceneObjects scene)
        {
            GameObject soundObject = new GameObject("UW Sound");

            // SURVIVES THE SCENE RESTART. Loading and starting a new character rebuild the
            // scene; in the original the music simply keeps playing through that - the
            // intro music until its end, then a random level theme follows. The timbres are pure data and apply to every scene.
            DontDestroyOnLoad(soundObject);

            UWAudioMixer mixer = scene.Add<UWAudioMixer>(soundObject);

            mixer.Initialise(data);

            return mixer;
        }

        /// <summary>The bank the effects and the AdLib music play from: this object outlives a change of game.</summary>
        private UWAdlibBank _effectBank;

        /// <summary>The game may have changed: its timbres (each game has its own).</summary>
        internal void FollowEffectBank(DataImport data)
        {
            UWAdlibBank bank = UWSoundFolders.Of(data?.GameData)?.AdlibBank;

            if (_core == null || bank == null || !bank.IsLoaded || bank == _effectBank)
                return;

            lock (_lock)
            {
                _core.UseBank(bank);
            }

            _effectBank = bank;
        }

        private void Initialise(DataImport data)
        {
            UWAdlibBank bank = UWSoundFolders.Of(data?.GameData)?.AdlibBank;

            if (bank == null || !bank.IsLoaded)
            {
                Debug.LogWarning("UWAudioMixer: UW.AD not found - no sound.");
                return;
            }

            int outputRate = AudioSettings.outputSampleRate;

            if (outputRate <= 0)
                outputRate = 48000;

            _outputRate = outputRate;
            LogConfiguration();

            _effectBank = bank;
            _core = new UWAudioMixCore(bank, outputRate, GeneralMidiSoundFontPath, () => Scene.Audio.Mt32.Path,
                message => Debug.Log("UWAudioMixer: " + message),
                message => Debug.LogWarning("UWAudioMixer: " + message));

            ReadSettings();

            // A silent loop, so the source plays and the filter gets called.
            AudioClip silence = AudioClip.Create("UW Silence", outputRate, 1, outputRate, false);
            silence.SetData(new float[outputRate], 0);

            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.clip = silence;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 1f;

            UWAudioListenerGuard.Ensure(null);

            // THE RECORDINGS ON AN OBJECT OF THEIR OWN: this object's AudioSource carries the
            // filter (OnAudioFilterRead), and Unity supports such a filter on one AudioSource only; with the
            // recordings' source beside it every log would warn "GameObject has multiple
            // AudioSources". A child survives the scene restart with this object.
            GameObject recordings = new GameObject("UW Music Recordings");

            recordings.transform.SetParent(transform, false);
            _recordings = recordings.AddComponent<UWMusicRecordingPlayer>();
            _requestedRecordings = Scene.Settings.MusicRecordings;

            // The device from the settings before the first piece can start, so the intro does not
            // begin on the AdLib for a moment and start again on it.
            _requestedDevice = (int)_settings.MusicDevice;
            SelectDevice(_settings.MusicDevice);

            _ready = true;
            source.Play();
        }

        private void Update()
        {
            ReadSettings();
            Scene.Audio.FollowDigitalSource();
            CheckHealth();

            if (_recordings != null)
                _recordings.Volume = _settings.MusicGain;

            // A device chosen in the menu takes over at once: the piece playing starts again on it -
            // unless a recording plays it, which the device does not touch.
            int wanted = (int)_settings.MusicDevice;

            if (_ready && wanted != _requestedDevice)
            {
                _requestedDevice = wanted;

                bool wasPlaying = IsMusicPlaying;
                bool recording = _recordings != null && _recordings.IsBusy;

                if (SelectDevice((UWMusicDeviceId)wanted) && wasPlaying && !recording)
                    Scene.Audio.ReplayMusic();
            }

            // The recordings switched on or off in the menu: the piece playing starts again, now from
            // its recording or from the device.
            bool recordings = Scene.Settings.MusicRecordings;

            if (_ready && recordings != _requestedRecordings)
            {
                _requestedRecordings = recordings;

                if (IsMusicPlaying)
                    Scene.Audio.ReplayMusic();
            }

            Scene.Audio.RefreshMusic(Scene.Controller.IsFightMode);
        }

        /// <summary>Switches the music to a device, the AdLib if that one cannot start; whatever was
        /// playing stops. True when the device changed. The device is made outside the lock.</summary>
        private bool SelectDevice(UWMusicDeviceId wanted)
        {
            UWMusicDeviceId device = _core.ResolveDevice(wanted);

            lock (_lock)
            {
                return _core.SwitchDevice(device);
            }
        }

        private void ReadSettings()
        {
            // The saved values themselves (UWSoundOptions, settings.json).
            float music = Scene.SoundOptions.MusicEnabled ? Scene.SoundOptions.MusicVolume : 0f;
            float effects = Scene.SoundOptions.SoundEnabled ? Scene.SoundOptions.SoundVolume : 0f;

            _settings = _settings.With(music, effects, (UWMusicDeviceId)Scene.Settings.MusicDevice);
        }

        // ------------------------------------------------------------------
        // Game thread
        // ------------------------------------------------------------------

        /// <summary>How long the piece started last plays on the device, in seconds (UWXmiSequencer.PlayedSeconds); worked
        /// out only on a test run's clock (UWRunScript.Seconds), 0 otherwise and when none started.</summary>
        public double LastPieceSeconds { get; private set; }

        /// <summary>Plays a theme's piece from the start: the player's recording of it when the
        /// recordings are on and it has one (UWMusicRecordings), else the device's version
        /// (UWAudioMixCore.SelectPiece chooses the file, outside the lock); without one the music
        /// stops.</summary>
        public void PlayPiece(UWSound sound, string number)
        {
            LastPieceSeconds = 0;

            if (!_ready)
                return;

            // A piece a mod changed plays on the device, which reads the changed file (the recording is the original's).
            UWDataImport.UWData.UWModGameFiles modFiles = Scene.Mods.GameFiles(Scene.Installation.Game);
            bool modded = modFiles != null && sound != null && UWMusicRecordings.IsChangedByMods(modFiles.Changed, sound.Game, number);
            string recording = Scene.Settings.MusicRecordings && !modded ? UWMusicRecordings.Find(Scene.Audio.RecordingFolder, number) : null;

            if (recording != null && !_failedRecordings.Contains(recording))
            {
                lock (_lock)
                {
                    _core.StopMusic();
                }

                // A file that cannot be played is left out for the rest of the run, and its piece
                // plays on the device - the theme logic would otherwise ask for it again and again.
                _recordings.Play(recording, () =>
                {
                    _failedRecordings.Add(recording);
                    PlayOnDevice(sound, number);
                });

                return;
            }

            PlayOnDevice(sound, number);
        }

        /// <summary>The piece on the music device; a recording playing stops.</summary>
        private void PlayOnDevice(UWSound sound, string number)
        {
            if (_recordings != null)
                _recordings.Stop();

            UWXmiVersion version;
            UWXmi.Sequence sequence = _core.SelectPiece(sound, number, out version);

            if (sequence == null)
            {
                StopMusic();
                return;
            }

            if (Scene.Program.Script.Seconds.HasValue)
                LastPieceSeconds = UWXmiSequencer.PlayedSeconds(sequence, PieceCapSeconds);

            lock (_lock)
            {
                _core.PlayMusic(sequence, false, version);
            }
        }

        /// <summary>A piece that has not ended by then is taken as endless (PlayedSeconds).</summary>
        private const double PieceCapSeconds = 3600;

        public void StopMusic()
        {
            if (!_ready)
                return;

            if (_recordings != null)
                _recordings.Stop();

            lock (_lock)
            {
                _core.StopMusic();
            }
        }

        // The second game's one digital channel, mixed in the audio thread after the core, under _lock.
        private float[] _digital;

        private double _digitalAt;

        private double _digitalStep;

        private float _digitalVolume;

        private int _digitalPriority;

        /// <summary>digi_fx_play: the recording (mono) takes the channel when its priority is at least the playing
        /// one's, else false. True with the sound off: there is nothing to fall back to.</summary>
        public bool PlayDigitalEffect(float[] samples, int sampleRate, float volume, int priority)
        {
            if (!_ready || _settings.EffectGain <= 0f)
                return true;

            int outputRate = AudioSettings.outputSampleRate;

            lock (_lock)
            {
                if (_digital != null && priority < _digitalPriority)
                    return false;

                _digital = samples;
                _digitalAt = 0d;
                _digitalStep = sampleRate / (double)(outputRate > 0 ? outputRate : 48000);
                _digitalVolume = volume;
                _digitalPriority = priority;
                DigitalToken++;
            }

            return true;
        }

        /// <summary>Counts the recordings the channel took: a caller that remembers it can change that one's volume
        /// while it plays (SetDigitalVolume), and no later one.</summary>
        public int DigitalToken { get; private set; }

        /// <summary>update_digi_playback's AIL_set_digital_playback_volume: the volume of the recording token names,
        /// while it still plays. False when another has taken the channel or it has ended.</summary>
        public bool SetDigitalVolume(int token, float volume)
        {
            lock (_lock)
            {
                if (_digital == null || token != DigitalToken)
                    return false;

                _digitalVolume = volume;

                return true;
            }
        }

        /// <summary>The channel into the output: each sample held until the next, as the card plays it.</summary>
        private void MixDigital(float[] data, int channels, float gain)
        {
            if (_digital == null)
                return;

            float digitalGain = _digitalVolume * gain;

            for (int frame = 0; frame + channels <= data.Length; frame += channels)
            {
                int at = (int)_digitalAt;

                if (at >= _digital.Length)
                {
                    _digital = null;

                    return;
                }

                float sample = _digital[at] * digitalGain;

                for (int channel = 0; channel < channels; channel++)
                    data[frame + channel] += sample;

                _digitalAt += _digitalStep;
            }
        }

        /// <summary>Starts a sound effect from SOUNDS.DAT (UWEffectSynth.Play); none while the
        /// sound is off.</summary>
        public void PlayEffect(UWSound.Effect effect, int velocityOffset)
        {
            if (!_ready || _settings.EffectGain <= 0f)
                return;

            lock (_lock)
            {
                _core.PlayEffect(effect, velocityOffset);
            }
        }

        /// <summary>Starts an effect and holds it (UWEffectSynth.StartHeld): the voice, or -1.</summary>
        public int StartHeldEffect(UWSound.Effect effect, int velocityOffset)
        {
            if (!_ready || _settings.EffectGain <= 0f)
                return -1;

            lock (_lock)
            {
                return _core.StartHeldEffect(effect, velocityOffset);
            }
        }

        /// <summary>Whether a held effect is still sounding - see StartHeldEffect.</summary>
        public bool IsHeldEffectPlaying(int voice)
        {
            if (_core == null)
                return false;

            lock (_lock)
            {
                return _core.IsHeldEffectPlaying(voice);
            }
        }

        /// <summary>Ends a held effect - see StartHeldEffect.</summary>
        public void StopHeldEffect(int voice)
        {
            if (_core == null)
                return;

            lock (_lock)
            {
                _core.StopHeldEffect(voice);
            }
        }

        /// <summary>See UWAudioMixCore.BeginInstrument.</summary>
        public void BeginInstrument(int program)
        {
            if (!_ready)
                return;

            lock (_lock)
            {
                _core.BeginInstrument(program);
            }
        }

        public void PlayInstrumentNote(int note)
        {
            if (!_ready)
                return;

            lock (_lock)
            {
                _core.PlayInstrumentNote(note);
            }
        }

        public void StopInstrumentNote(int note)
        {
            if (!_ready)
                return;

            lock (_lock)
            {
                _core.StopInstrumentNote(note);
            }
        }

        /// <summary>See UWAudioMixCore.EndInstrument.</summary>
        public void EndInstrument()
        {
            if (!_ready)
                return;

            lock (_lock)
            {
                _core.EndInstrument();
            }
        }

        // ------------------------------------------------------------------
        // Audio thread
        // ------------------------------------------------------------------

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (!_ready || channels <= 0)
                return;

            UWAudioSettings settings = _settings;
            long start = System.Diagnostics.Stopwatch.GetTimestamp();

            lock (_lock)
            {
                _core.Mix(data, channels, settings.MusicGain, settings.EffectGain);
                MixDigital(data, channels, settings.EffectGain);
            }

            System.Threading.Interlocked.Add(ref _mixTicks, System.Diagnostics.Stopwatch.GetTimestamp() - start);
            System.Threading.Interlocked.Add(ref _framesMixed, data.Length / channels);
        }

        /// <summary>The output as Unity set it up, once at the start (see the health check above).</summary>
        private void LogConfiguration()
        {
            AudioConfiguration config = AudioSettings.GetConfiguration();
            int length;
            int buffers;

            AudioSettings.GetDSPBufferSize(out length, out buffers);
            Debug.Log("UWAudioMixer: output " + config.sampleRate + " Hz, " + config.speakerMode + ", DSP buffer "
                + length + " x " + buffers + ", driver " + AudioSettings.driverCapabilities + ".");
        }

        /// <summary>Every HealthSeconds of real time: one line in the log when the filter mixed less than nine tenths of
        /// what the output plays, or mixing took more than half the time.</summary>
        private void CheckHealth()
        {
            if (!_ready || _outputRate <= 0 || _healthReports >= MaxHealthReports)
                return;

            float now = Time.realtimeSinceStartup;
            long frames = System.Threading.Interlocked.Read(ref _framesMixed);
            long ticks = System.Threading.Interlocked.Read(ref _mixTicks);

            if (_healthSince < 0f)
            {
                _healthSince = now;
                _framesAtCheck = frames;
                _ticksAtCheck = ticks;

                return;
            }

            float seconds = now - _healthSince;

            if (seconds < HealthSeconds)
                return;

            double fed = (frames - _framesAtCheck) / (seconds * (double)_outputRate);
            double busy = (ticks - _ticksAtCheck) / (double)System.Diagnostics.Stopwatch.Frequency / seconds;

            _healthSince = now;
            _framesAtCheck = frames;
            _ticksAtCheck = ticks;

            if (fed >= 0.9 && busy <= 0.5)
                return;

            _healthReports++;
            Debug.LogWarning(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[Audio] In the last {0:0.0} s the filter mixed {1:0} % of the output's samples and mixing took {2:0} % of the time (music on {3}).",
                seconds, fed * 100.0, busy * 100.0, MusicDevice));
        }

        private void OnDestroy()
        {
            _ready = false;

            if (_core == null)
                return;

            lock (_lock)
            {
                _core.Dispose();
            }
        }
    }
}
