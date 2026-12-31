using System.Collections.Generic;
using UnityEngine;
using UWDataImport;
using UWDataImport.Audio;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// Plays the original SPEECH RECORDINGS. The VOC files are converted into
    /// AudioClips on first access and kept.
    ///
    /// Caution, common misunderstanding: these are not sound effects, but the 42
    /// spoken lines of the intro (see UWSound). Ultima Underworld 1 has no
    /// sampled effects at all - those are produced via MIDI. So this class can voice the
    /// intro, but not a creaking door.
    ///
    /// Playback runs through a dedicated AudioSource without a position. This requires
    /// an AudioListener in the scene - which was missing here and is created when needed,
    /// see UWAudioListenerGuard.
    /// </summary>
    public class UWSoundPlayer : UWSceneBehaviour
    {
        [Header("Sound")]
        [SerializeField]
        [Tooltip("Volume, 0 to 1.")]
        [Range(0f, 1f)]
        private float _volume = 1f;

        [SerializeField]
        [Tooltip("Number of a speech recording without extension, e.g. 00 or 23 - for the " +
            "context menu test of this component in Play mode.")]
        private string _testSoundName = "00";

        private DataImport _data;

        private AudioSource _source;

        private bool _listenerChecked;

        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();

        public float Volume
        {
            get { return _volume; }
            set { _volume = Mathf.Clamp01(value); }
        }

        /// <summary>Whether the SOUND folder exists at all. If it is missing (with an
        /// incomplete copy of the game data it is often only on the CD image), this
        /// class simply does nothing instead of throwing errors.</summary>
        public bool IsAvailable
        {
            get
            {
                EnsureData();

                return _data != null && UWDataImport.Audio.UWSoundFolders.Of(_data?.GameData) != null && UWDataImport.Audio.UWSoundFolders.Of(_data?.GameData).IsAvailable;
            }
        }

        /// <summary>Converts a recording into an AudioClip. The result is kept; null
        /// if the file does not exist or cannot be read.</summary>
        public AudioClip GetClip(string name)
        {
            if (string.IsNullOrEmpty(name) || !IsAvailable)
                return null;

            if (_clips.TryGetValue(name, out AudioClip cached))
                return cached;

            UWVoc voc = UWDataImport.Audio.UWSoundFolders.Of(_data?.GameData).GetSpeech(name);
            AudioClip clip = null;

            if (voc != null && voc.IsLoaded)
            {
                clip = AudioClip.Create("UW_" + name, voc.Samples.Length / voc.Channels,
                    voc.Channels, voc.SampleRate, false);
                clip.SetData(voc.Samples, 0);
            }

            _clips[name] = clip;

            return clip;
        }

        /// <summary>Plays a recording without a position - for speech accompanying subtitles
        /// and user interface feedback.</summary>
        public bool Play(string name)
        {
            AudioClip clip = GetClip(name);

            if (clip == null)
                return false;

            EnsureSource();
            _source.PlayOneShot(clip, _volume);

            return true;
        }

        /// <summary>Stops a running recording - for clicking onwards in a
        /// cutscene (see UWIntroPlayer).</summary>
        public void StopSpeech()
        {
            if (_source != null)
                _source.Stop();
        }

        /// <summary>Makes sure there is an AudioListener, once per player (UWAudioListenerGuard);
        /// without a main camera this object gets it.</summary>
        private void EnsureListener()
        {
            if (_listenerChecked)
                return;

            _listenerChecked = true;

            UWAudioListenerGuard.Ensure(gameObject);
        }

        private void EnsureSource()
        {
            EnsureListener();

            if (_source != null)
                return;

            _source = GetComponent<AudioSource>();

            if (_source == null)
                _source = gameObject.AddComponent<AudioSource>();

            // Play without position - the speech accompanies subtitles, it has no place in the world.
            _source.spatialBlend = 0f;
            _source.playOnAwake = false;
        }

        private void EnsureData()
        {
            if (_data != null)
                return;

            _data = Scene.Data;
        }

        [ContextMenu("Play test sound")]
        private void PlayTest()
        {
            if (!Play(_testSoundName))
                Debug.LogWarning("UWSoundPlayer: recording '" + _testSoundName + "' cannot be played.");
        }

        /// <summary>
        /// Reports everything that can stand between file and speaker. Meant for the case
        /// "there is no sound, but there is no error message either" - because Unity stays
        /// completely silent in that case.
        ///
        /// The most common cause is not in the code but in the UI: the
        /// "Mute Audio" toggle in the toolbar of the Game window. It survives restarts and
        /// mutes sound ONLY in the editor, while the operating system keeps playing sound.
        /// </summary>
        [ContextMenu("Check audio output")]
        private void Diagnose()
        {
            System.Text.StringBuilder report = new System.Text.StringBuilder();

            report.AppendLine("UWSoundPlayer diagnosis:");
            report.AppendLine("  Game data found: " + (_data != null || IsAvailable));
            report.AppendLine("  SOUND folder available: " + IsAvailable);

            AudioClip clip = GetClip(_testSoundName);

            report.AppendLine("  Test recording '" + _testSoundName + "': "
                + (clip == null ? "NOT CREATED" : clip.length.ToString("0.00") + " s, "
                    + clip.frequency + " Hz, " + clip.channels + " channel(s)"));

            EnsureListener();

            int listeners = 0;
            int activeListeners = 0;

            foreach (AudioListener listener in Object.FindObjectsByType<AudioListener>())
            {
                listeners++;

                if (listener.enabled && listener.gameObject.activeInHierarchy)
                    activeListeners++;
            }

            report.AppendLine("  AudioListener: " + listeners + " present, " + activeListeners + " active");
            report.AppendLine("  AudioListener.volume: " + AudioListener.volume);
            report.AppendLine("  AudioListener.pause: " + AudioListener.pause);
            report.AppendLine("  own volume: " + _volume);

            EnsureSource();

            report.AppendLine("  AudioSource: volume " + _source.volume + ", mute " + _source.mute
                + ", spatialBlend " + _source.spatialBlend + ", active " + _source.isActiveAndEnabled);
            report.AppendLine("  Time.timeScale: " + Time.timeScale);

            report.AppendLine("  If everything looks fine here and there is still nothing to hear: "
                + "check 'Mute Audio' in the toolbar of the Game window.");

            Debug.Log(report.ToString());
        }
    }
}
