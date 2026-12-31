using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// The sound settings that the player changes and that have to survive the program: music and
    /// sound on or off, and the two volumes.
    ///
    /// THE ORIGINAL HAS ONLY ON AND OFF, in the options panel of the button bar. The volumes are
    /// ours (the Sound entry of the menu bar of the main screen): an AdLib card was set up outside
    /// the game, so the game had nothing to offer there.
    ///
    /// WHY A CLASS OF ITS OWN: everything that CHANGES a value goes through here - the in-game
    /// options panel (UWHudOptions), the Sound menu of UWSetupMenu and a loaded save - so that each
    /// change is saved at once and switching the music off stops it. The values live in
    /// UWUserSettings (settings.json) and nowhere else; UWAudioMixer asks here.
    /// </summary>
    public sealed class UWSoundOptions
    {
        private readonly UWUserSettings _settings;

        private readonly UWAudioService _audio;

        public UWSoundOptions(UWUserSettings settings, UWAudioService audio)
        {
            _settings = settings;
            _audio = audio;
        }

        /// <summary>The steps the volume sliders snap to, and what their arrows move by. Five
        /// percent, so a round value can be hit (as with the easy movement interval).</summary>
        public const float VolumeStep = UWUserSettingsTable.VolumeStep;

        public bool MusicEnabled
        {
            get
            {
                return _settings.MusicEnabled;
            }

            set
            {
                _settings.MusicEnabled = value;
                _settings.Save();

                if (!value)
                    _audio.StopMusic();
            }
        }

        public bool SoundEnabled
        {
            get
            {
                return _settings.SoundEnabled;
            }

            set
            {
                _settings.SoundEnabled = value;
                _settings.Save();
            }
        }

        // THE VOLUMES ARE SAVED ONLY WHEN THEY CHANGE: the sound dialog assigns its sliders' values
        // on every OnGUI pass, and each assignment would write settings.json, several times a frame
        // while the dialog is open.
        public float MusicVolume
        {
            get
            {
                return _settings.MusicVolume;
            }

            set
            {
                float volume = Mathf.Clamp01(value);

                // Only a change is saved: the sound dialog assigns its sliders on every pass.
                if (volume == _settings.MusicVolume)
                    return;

                _settings.MusicVolume = volume;
                _settings.Save();
            }
        }

        public float SoundVolume
        {
            get
            {
                return _settings.SoundVolume;
            }

            set
            {
                float volume = Mathf.Clamp01(value);

                // Only a change is saved: the sound dialog assigns its sliders on every pass.
                if (volume == _settings.SoundVolume)
                    return;

                _settings.SoundVolume = volume;
                _settings.Save();
            }
        }

        /// <summary>
        /// A LOADED SAVE BRINGS ITS OWN TWO SWITCHES. In the original they live in PLAYER.DAT
        /// 0xB5 and nowhere else, so switching the music off and saving leaves it off in that save
        /// while another one keeps what it was saved with; the loading routine hands both bits
        /// straight to the two toggles (UWPlayerRecordUw1.WriteSoundAndMusic). We do the same and let it
        /// stand in settings.json as well, so the state one played with is also the one a fresh
        /// start begins with.
        ///
        /// THE VOLUMES STAY OURS and are not touched here - the original has no place for them.
        /// </summary>
        public void ApplyFromSave(bool music, bool sound)
        {
            _settings.MusicEnabled = music;
            _settings.SoundEnabled = sound;
            _settings.Save();

            if (!music)
                _audio.StopMusic();
        }
    }
}
