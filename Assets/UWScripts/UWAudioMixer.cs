using UnityEngine;
using UWDataImport;
using UWDataImport.Audio;
using UWDataImport.UWData;

/// <summary>
/// The sound of the game in Unity: two emulated AdLib chips (UWOpl2), one for the music
/// (UWAdlibMusicDevice), one for the sound effects (UWEffectSynth), or the music on General MIDI
/// or the MT-32 (UWMusicDeviceSelector), mixed in Unity's audio thread via OnAudioFilterRead.
///
/// Cleanup step 6.6 (2026-10-24): UWAudioEngine became this class and the engine-free
/// UWAudioMixCore, which holds the devices, the effects and the mix. What stays here is what
/// needs Unity: the AudioSource the filter hangs on, the audio thread, the lock, the settings
/// read every frame, the device switch from the menu and the paths of the soundfont and the ROMs.
///
/// THE LOCK: whatever comes from the game thread - a sound effect, a new piece - goes into the
/// core under mOLock, and OnAudioFilterRead mixes under it; nothing on the audio thread
/// allocates. Making a device (a soundfont or ROMs loaded) happens outside it.
///
/// Volumes and switches come from the settings (UWSettings), read anew every frame into one
/// UWAudioSettings snapshot, so they can be adjusted in the Inspector.
/// </summary>
public class UWAudioMixer : MonoBehaviour
{
    public static UWAudioMixer Instance { get; private set; }

    /// <summary>The device the music plays on now: the one the settings ask for, unless it
    /// could not start - then the AdLib.</summary>
    public UWMusicDeviceId MusicDevice => mOCore != null ? mOCore.MusicDevice : UWMusicDeviceId.AdLib;

    /// <summary>The soundfont of the General MIDI music, cut from FluidR3_GM by
    /// Tools/UWSoundFontTrim.</summary>
    public static string GeneralMidiSoundFontPath =>
        System.IO.Path.Combine(Application.streamingAssetsPath, "UWMusic", "UWGeneralMidi.sf2");

    public static bool IsGeneralMidiAvailable => System.IO.File.Exists(GeneralMidiSoundFontPath);

    /// <summary>Where the player's MT-32 ROMs are looked for: the folder chosen in the settings,
    /// else "MT32" beside settings.json.</summary>
    public static string Mt32RomFolder =>
        !string.IsNullOrEmpty(UWUserSettings.Mt32RomPath) ? UWUserSettings.Mt32RomPath
            : UWUserFolder.Combine("MT32");

    /// <summary>The MT-32 ROMs in Mt32RomFolder, looked for again when the folder or its contents
    /// changed; null when there are none, Mt32Problem then says why.</summary>
    public static UWMt32MusicDriver.RomSet Mt32Roms => UWMusicDeviceSelector.GetMt32Roms(Mt32RomFolder);

    public static string Mt32Problem => UWMusicDeviceSelector.GetMt32Problem(Mt32RomFolder);

    /// <summary>Where the player's recordings of the music are looked for: "Music" in the running
    /// game's folder beside settings.json, UW1/Music (UWGameFolder, UWMusicRecordings).</summary>
    public static string RecordingFolder =>
        System.IO.Path.Combine(UWGameFolder.Under(UWUserFolder.Path, UnderworldRevisited.UWSettings.Game), UWMusicRecordings.FolderName);

    private static string msRecordingsCountedFor;

    private static int miRecordingCount;

    /// <summary>How many pieces have a recording in RecordingFolder, counted again when the folder
    /// or its contents changed (its last write time is the key, as for the MT-32 ROMs).</summary>
    public static int RecordingCount
    {
        get
        {
            string lsFolder = RecordingFolder;
            string lsKey = lsFolder + "|" + (System.IO.Directory.Exists(lsFolder)
                ? System.IO.Directory.GetLastWriteTimeUtc(lsFolder).Ticks.ToString() : "-");

            if (lsKey != msRecordingsCountedFor)
            {
                msRecordingsCountedFor = lsKey;
                miRecordingCount = UWMusicRecordings.Count(lsFolder);
            }

            return miRecordingCount;
        }
    }

    private readonly object mOLock = new object();

    private UWAudioMixCore mOCore;

    /// <summary>The player's recordings (UWMusicRecordings), played in place of the device.</summary>
    private UWMusicRecordingPlayer mORecordings;

    /// <summary>The recordings that could not be played this run: their pieces go to the device.</summary>
    private readonly System.Collections.Generic.HashSet<string> mOFailedRecordings = new System.Collections.Generic.HashSet<string>();

    private int miRequestedDevice = -1;

    // ------------------------------------------------------------------
    // THE AUDIO THREAD'S HEALTH IN THE LOG (2026-11-26, per user: on a Kubuntu laptop the music sounded only a moment
    // every second, on AdLib as on General MIDI, the main menu included; on Windows fine). The filter counts the frames it
    // mixed and the time it took; every HealthSeconds the game thread compares them with the output's rate and writes one
    // line when the filter was fed too little (the source starved or suspended) or mixing took too long (the CPU). No line
    // means our side delivered: the gap is after the filter. At most MaxHealthReports lines a run.
    // ------------------------------------------------------------------

    private const float HealthSeconds = 5f;

    private const int MaxHealthReports = 12;

    private int miOutputRate;

    private long mlFramesMixed;

    private long mlMixTicks;

    private float mfHealthSince = -1f;

    private long mlFramesAtCheck;

    private long mlTicksAtCheck;

    private int miHealthReports;

    private bool mbRequestedRecordings;

    private volatile bool mbReady;

    /// <summary>The settings the audio thread reads, replaced (never changed) by the game
    /// thread.</summary>
    private volatile UWAudioSettings mOSettings = UWAudioSettings.Initial;

    /// <summary>The settings now (see UWAudioSettings).</summary>
    public UWAudioSettings Settings => mOSettings;

    /// <summary>Is a piece playing? One that has played to the end no longer counts. A recording
    /// counts while it loads.</summary>
    public bool IsMusicPlaying
    {
        get
        {
            if (mOCore == null)
                return false;

            if (mORecordings != null && mORecordings.IsBusy)
                return true;

            lock (mOLock)
            {
                return mOCore.IsMusicPlaying;
            }
        }
    }

    public bool IsReady => mbReady;

    /// <summary>Creates the sound engine if it does not exist yet.</summary>
    public static UWAudioMixer Ensure(DataImport pOData)
    {
        if (Instance != null)
        {
            Instance.fFollowEffectBank(pOData);

            return Instance;
        }

        GameObject lOObject = new GameObject("UW Sound");

        // SURVIVES THE SCENE RESTART. Loading and starting a new character rebuild the
        // scene; in the original the music simply keeps playing through that - the
        // intro music until its end, then a random level theme follows (per user,
        // 2026-09-11). The timbres are pure data and apply to every scene.
        DontDestroyOnLoad(lOObject);

        Instance = lOObject.AddComponent<UWAudioMixer>();
        Instance.fInitialise(pOData);

        return Instance;
    }

    /// <summary>The bank the effects and the AdLib music play from: this object outlives a change of game.</summary>
    private UWAdlibBank mOEffectBank;

    private void fFollowEffectBank(DataImport pOData)
    {
        UWAdlibBank lOBank = UWDataImport.Audio.UWSoundFolders.Of(pOData) != null ? UWDataImport.Audio.UWSoundFolders.Of(pOData).AdlibBank : null;

        if (mOCore == null || lOBank == null || !lOBank.IsLoaded || lOBank == mOEffectBank)
            return;

        lock (mOLock)
        {
            mOCore.UseBank(lOBank);
        }

        mOEffectBank = lOBank;
    }

    private void fInitialise(DataImport pOData)
    {
        UWAdlibBank lOBank = UWDataImport.Audio.UWSoundFolders.Of(pOData) != null ? UWDataImport.Audio.UWSoundFolders.Of(pOData).AdlibBank : null;

        if (lOBank == null || !lOBank.IsLoaded)
        {
            Debug.LogWarning("UWAudioMixer: UW.AD not found - no sound.");
            return;
        }

        int liOutputRate = AudioSettings.outputSampleRate;

        if (liOutputRate <= 0)
            liOutputRate = 48000;

        miOutputRate = liOutputRate;
        fLogConfiguration();

        mOEffectBank = lOBank;
        mOCore = new UWAudioMixCore(lOBank, liOutputRate, GeneralMidiSoundFontPath, () => Mt32RomFolder,
            psMessage => Debug.Log("UWAudioMixer: " + psMessage),
            psMessage => Debug.LogWarning("UWAudioMixer: " + psMessage));

        fReadSettings();

        // A silent loop, so the source plays and the filter gets called.
        AudioClip lOSilence = AudioClip.Create("UW Silence", liOutputRate, 1, liOutputRate, false);
        lOSilence.SetData(new float[liOutputRate], 0);

        AudioSource lOSource = gameObject.AddComponent<AudioSource>();
        lOSource.clip = lOSilence;
        lOSource.loop = true;
        lOSource.playOnAwake = false;
        lOSource.spatialBlend = 0f;
        lOSource.volume = 1f;

        UWAudioListenerGuard.Ensure(null);

        // THE RECORDINGS ON AN OBJECT OF THEIR OWN (2026-11-08): this object's AudioSource carries the
        // filter (OnAudioFilterRead), and Unity supports such a filter on one AudioSource only; with the
        // recordings' source beside it (since 2026-10-27) every log warned "GameObject has multiple
        // AudioSources", a suspect of the native heap corruption (Todo: native crash). A child survives
        // the scene restart with this object.
        GameObject lORecordings = new GameObject("UW Music Recordings");

        lORecordings.transform.SetParent(transform, false);
        mORecordings = lORecordings.AddComponent<UWMusicRecordingPlayer>();
        mbRequestedRecordings = UWUserSettings.MusicRecordings;

        // The device from the settings before the first piece can start, so the intro does not
        // begin on the AdLib for a moment and start again on it (per user, 2026-10-08).
        miRequestedDevice = (int)mOSettings.MusicDevice;
        fSelectDevice(mOSettings.MusicDevice);

        mbReady = true;
        lOSource.Play();
    }

    private Interaction mOInteraction;

    private void Update()
    {
        fReadSettings();
        UWAudioService.FollowDigitalSource();
        fCheckHealth();

        if (mOInteraction == null)
            mOInteraction = UWScene.Interaction;

        if (mORecordings != null)
            mORecordings.Volume = mOSettings.MusicGain;

        // A device chosen in the menu takes over at once: the piece playing starts again on it -
        // unless a recording plays it, which the device does not touch.
        int liWanted = (int)mOSettings.MusicDevice;

        if (mbReady && liWanted != miRequestedDevice)
        {
            miRequestedDevice = liWanted;

            bool lbWasPlaying = IsMusicPlaying;
            bool lbRecording = mORecordings != null && mORecordings.IsBusy;

            if (fSelectDevice((UWMusicDeviceId)liWanted) && lbWasPlaying && !lbRecording)
                UWAudioService.ReplayMusic();
        }

        // The recordings switched on or off in the menu: the piece playing starts again, now from
        // its recording or from the device.
        bool lbRecordings = UWUserSettings.MusicRecordings;

        if (mbReady && lbRecordings != mbRequestedRecordings)
        {
            mbRequestedRecordings = lbRecordings;

            if (IsMusicPlaying)
                UWAudioService.ReplayMusic();
        }

        UWAudioService.RefreshMusic(mOInteraction != null && mOInteraction.IsCombatModeActive);
    }

    /// <summary>Switches the music to a device, the AdLib if that one cannot start; whatever was
    /// playing stops. True when the device changed. The device is made outside the lock.</summary>
    private bool fSelectDevice(UWMusicDeviceId peWanted)
    {
        UWMusicDeviceId leDevice = mOCore.ResolveDevice(peWanted);

        lock (mOLock)
        {
            return mOCore.SwitchDevice(leDevice);
        }
    }

    private void fReadSettings()
    {
        // The saved values themselves (UWSoundOptions, settings.json) - until cleanup step 8.8
        // (2026-10-24) a live copy of them in UWSettings, filled here at the latest.
        float lfMusic = UWSoundOptions.MusicEnabled ? UWSoundOptions.MusicVolume : 0f;
        float lfEffects = UWSoundOptions.SoundEnabled ? UWSoundOptions.SoundVolume : 0f;

        mOSettings = mOSettings.With(lfMusic, lfEffects, (UWMusicDeviceId)UWUserSettings.MusicDevice);
    }

    // ------------------------------------------------------------------
    // Game thread
    // ------------------------------------------------------------------

    /// <summary>Plays a theme's piece from the start: the player's recording of it when the
    /// recordings are on and it has one (UWMusicRecordings), else the device's version
    /// (UWAudioMixCore.SelectPiece chooses the file, outside the lock); without one the music
    /// stops.</summary>
    /// <summary>How long the piece started last plays on the device, in seconds (UWXmiSequencer.PlayedSeconds); worked
    /// out only for the session trace (UWAudioService.ScriptedPieceEnds), 0 otherwise and when none started.</summary>
    public double LastPieceSeconds { get; private set; }

    public void PlayPiece(UWSound pOSound, string psNumber)
    {
        LastPieceSeconds = 0;

        if (!mbReady)
            return;

        // A piece a mod changed plays on the device, which reads the changed file (the recording is the original's).
        UWDataImport.UWData.UWModGameFiles lOModded = UWMods.GameFiles(UnderworldRevisited.UWSettings.Game);
        bool lbModded = lOModded != null && pOSound != null && UWMusicRecordings.IsChangedByMods(lOModded.Changed, pOSound.Game, psNumber);
        string lsRecording = UWUserSettings.MusicRecordings && !lbModded ? UWMusicRecordings.Find(RecordingFolder, psNumber) : null;

        if (lsRecording != null && !mOFailedRecordings.Contains(lsRecording))
        {
            lock (mOLock)
            {
                mOCore.StopMusic();
            }

            // A file that cannot be played is left out for the rest of the run, and its piece
            // plays on the device - the theme logic would otherwise ask for it again and again.
            mORecordings.Play(lsRecording, () =>
            {
                mOFailedRecordings.Add(lsRecording);
                fPlayOnDevice(pOSound, psNumber);
            });

            return;
        }

        fPlayOnDevice(pOSound, psNumber);
    }

    /// <summary>The piece on the music device; a recording playing stops.</summary>
    private void fPlayOnDevice(UWSound pOSound, string psNumber)
    {
        if (mORecordings != null)
            mORecordings.Stop();

        UWXmiVersion leVersion;
        UWXmi.Sequence lOSequence = mOCore.SelectPiece(pOSound, psNumber, out leVersion);

        if (lOSequence == null)
        {
            StopMusic();
            return;
        }

        if (UWAudioService.ScriptedPieceEnds)
            LastPieceSeconds = UWXmiSequencer.PlayedSeconds(lOSequence, PieceCapSeconds);

        lock (mOLock)
        {
            mOCore.PlayMusic(lOSequence, false, leVersion);
        }
    }

    /// <summary>A piece that has not ended by then is taken as endless (PlayedSeconds).</summary>
    private const double PieceCapSeconds = 3600;

    public void StopMusic()
    {
        if (!mbReady)
            return;

        if (mORecordings != null)
            mORecordings.Stop();

        lock (mOLock)
        {
            mOCore.StopMusic();
        }
    }

    // The second game's one digital channel, mixed in the audio thread after the core, under mOLock.
    private float[] mfyDigital;

    private double mdDigitalAt;

    private double mdDigitalStep;

    private float mfDigitalVolume;

    private int miDigitalPriority;

    /// <summary>digi_fx_play: the recording (mono) takes the channel when its priority is at least the playing
    /// one's, else false. True with the sound off: there is nothing to fall back to.</summary>
    public bool PlayDigitalEffect(float[] pfySamples, int piSampleRate, float pfVolume, int piPriority)
    {
        if (!mbReady || mOSettings.EffectGain <= 0f)
            return true;

        int liOutputRate = AudioSettings.outputSampleRate;

        lock (mOLock)
        {
            if (mfyDigital != null && piPriority < miDigitalPriority)
                return false;

            mfyDigital = pfySamples;
            mdDigitalAt = 0d;
            mdDigitalStep = piSampleRate / (double)(liOutputRate > 0 ? liOutputRate : 48000);
            mfDigitalVolume = pfVolume;
            miDigitalPriority = piPriority;
            DigitalToken++;
        }

        return true;
    }

    /// <summary>Counts the recordings the channel took: a caller that remembers it can change that one's volume
    /// while it plays (SetDigitalVolume), and no later one.</summary>
    public int DigitalToken { get; private set; }

    /// <summary>update_digi_playback's AIL_set_digital_playback_volume: the volume of the recording piToken names,
    /// while it still plays. False when another has taken the channel or it has ended.</summary>
    public bool SetDigitalVolume(int piToken, float pfVolume)
    {
        lock (mOLock)
        {
            if (mfyDigital == null || piToken != DigitalToken)
                return false;

            mfDigitalVolume = pfVolume;

            return true;
        }
    }

    /// <summary>The channel into the output: each sample held until the next, as the card plays it.</summary>
    private void fMixDigital(float[] pfData, int piChannels, float pfGain)
    {
        if (mfyDigital == null)
            return;

        float lfGain = mfDigitalVolume * pfGain;

        for (int liFrame = 0; liFrame + piChannels <= pfData.Length; liFrame += piChannels)
        {
            int liAt = (int)mdDigitalAt;

            if (liAt >= mfyDigital.Length)
            {
                mfyDigital = null;

                return;
            }

            float lfSample = mfyDigital[liAt] * lfGain;

            for (int liChannel = 0; liChannel < piChannels; liChannel++)
                pfData[liFrame + liChannel] += lfSample;

            mdDigitalAt += mdDigitalStep;
        }
    }

    /// <summary>Starts a sound effect from SOUNDS.DAT (UWEffectSynth.Play); none while the
    /// sound is off.</summary>
    public void PlayEffect(UWSound.Effect pOEffect, int piVelocityOffset)
    {
        if (!mbReady || mOSettings.EffectGain <= 0f)
            return;

        lock (mOLock)
        {
            mOCore.PlayEffect(pOEffect, piVelocityOffset);
        }
    }

    /// <summary>Starts an effect and holds it (UWEffectSynth.StartHeld): the voice, or -1.</summary>
    public int StartHeldEffect(UWSound.Effect pOEffect, int piVelocityOffset)
    {
        if (!mbReady || mOSettings.EffectGain <= 0f)
            return -1;

        lock (mOLock)
        {
            return mOCore.StartHeldEffect(pOEffect, piVelocityOffset);
        }
    }

    /// <summary>Whether a held effect is still sounding - see StartHeldEffect.</summary>
    public bool IsHeldEffectPlaying(int piVoice)
    {
        if (mOCore == null)
            return false;

        lock (mOLock)
        {
            return mOCore.IsHeldEffectPlaying(piVoice);
        }
    }

    /// <summary>Ends a held effect - see StartHeldEffect.</summary>
    public void StopHeldEffect(int piVoice)
    {
        if (mOCore == null)
            return;

        lock (mOLock)
        {
            mOCore.StopHeldEffect(piVoice);
        }
    }

    /// <summary>See UWAudioMixCore.BeginInstrument.</summary>
    public void BeginInstrument(int piProgram)
    {
        if (!mbReady)
            return;

        lock (mOLock)
        {
            mOCore.BeginInstrument(piProgram);
        }
    }

    public void PlayInstrumentNote(int piNote)
    {
        if (!mbReady)
            return;

        lock (mOLock)
        {
            mOCore.PlayInstrumentNote(piNote);
        }
    }

    public void StopInstrumentNote(int piNote)
    {
        if (!mbReady)
            return;

        lock (mOLock)
        {
            mOCore.StopInstrumentNote(piNote);
        }
    }

    /// <summary>See UWAudioMixCore.EndInstrument.</summary>
    public void EndInstrument()
    {
        if (!mbReady)
            return;

        lock (mOLock)
        {
            mOCore.EndInstrument();
        }
    }

    // ------------------------------------------------------------------
    // Audio thread
    // ------------------------------------------------------------------

    private void OnAudioFilterRead(float[] pfData, int piChannels)
    {
        if (!mbReady || piChannels <= 0)
            return;

        UWAudioSettings lOSettings = mOSettings;
        long llStart = System.Diagnostics.Stopwatch.GetTimestamp();

        lock (mOLock)
        {
            mOCore.Mix(pfData, piChannels, lOSettings.MusicGain, lOSettings.EffectGain);
            fMixDigital(pfData, piChannels, lOSettings.EffectGain);
        }

        System.Threading.Interlocked.Add(ref mlMixTicks, System.Diagnostics.Stopwatch.GetTimestamp() - llStart);
        System.Threading.Interlocked.Add(ref mlFramesMixed, pfData.Length / piChannels);
    }

    /// <summary>The output as Unity set it up, once at the start (see the health check above).</summary>
    private void fLogConfiguration()
    {
        AudioConfiguration lOConfig = AudioSettings.GetConfiguration();
        int liLength;
        int liBuffers;

        AudioSettings.GetDSPBufferSize(out liLength, out liBuffers);
        Debug.Log("UWAudioMixer: output " + lOConfig.sampleRate + " Hz, " + lOConfig.speakerMode + ", DSP buffer "
            + liLength + " x " + liBuffers + ", driver " + AudioSettings.driverCapabilities + ".");
    }

    /// <summary>Every HealthSeconds of real time: one line in the log when the filter mixed less than nine tenths of
    /// what the output plays, or mixing took more than half the time.</summary>
    private void fCheckHealth()
    {
        if (!mbReady || miOutputRate <= 0 || miHealthReports >= MaxHealthReports)
            return;

        float lfNow = Time.realtimeSinceStartup;
        long llFrames = System.Threading.Interlocked.Read(ref mlFramesMixed);
        long llTicks = System.Threading.Interlocked.Read(ref mlMixTicks);

        if (mfHealthSince < 0f)
        {
            mfHealthSince = lfNow;
            mlFramesAtCheck = llFrames;
            mlTicksAtCheck = llTicks;

            return;
        }

        float lfSeconds = lfNow - mfHealthSince;

        if (lfSeconds < HealthSeconds)
            return;

        double ldFed = (llFrames - mlFramesAtCheck) / (lfSeconds * (double)miOutputRate);
        double ldBusy = (llTicks - mlTicksAtCheck) / (double)System.Diagnostics.Stopwatch.Frequency / lfSeconds;

        mfHealthSince = lfNow;
        mlFramesAtCheck = llFrames;
        mlTicksAtCheck = llTicks;

        if (ldFed >= 0.9 && ldBusy <= 0.5)
            return;

        miHealthReports++;
        Debug.LogWarning(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "[Audio] In the last {0:0.0} s the filter mixed {1:0} % of the output's samples and mixing took {2:0} % of the time (music on {3}).",
            lfSeconds, ldFed * 100.0, ldBusy * 100.0, MusicDevice));
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        mbReady = false;

        if (mOCore == null)
            return;

        lock (mOLock)
        {
            mOCore.Dispose();
        }
    }
}
