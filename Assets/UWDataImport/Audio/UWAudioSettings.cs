#nullable enable

namespace UWDataImport.Audio
{
    /// <summary>
    /// What the sound plays at: the music and effect gains (0 with the switch off) and the music
    /// device asked for.
    ///
    /// WHY A SNAPSHOT: the game thread captures one immutable snapshot per frame (With) - every frame,
    /// so the Inspector can change the live UWSettings while playing - and only makes a new one,
    /// with the next Revision, when something changed. The audio thread takes the reference once
    /// per buffer and reads nothing else; nothing is allocated there.
    /// </summary>
    public sealed class UWAudioSettings
    {
        /// <summary>Before the first capture: nothing to hear, the AdLib.</summary>
        public static readonly UWAudioSettings Initial = new UWAudioSettings(0f, 0f, UWMusicDeviceId.AdLib, 0);

        public float MusicGain { get; }

        public float EffectGain { get; }

        public UWMusicDeviceId MusicDevice { get; }

        /// <summary>Counts the changes: a reader that remembers it knows whether anything moved.</summary>
        public int Revision { get; }

        private UWAudioSettings(float music, float effects, UWMusicDeviceId device, int revision)
        {
            MusicGain = music;
            EffectGain = effects;
            MusicDevice = device;
            Revision = revision;
        }

        /// <summary>The snapshot for these values: this one when nothing changed, else a new one
        /// with the next revision. The gains are clamped to 0..1.</summary>
        public UWAudioSettings With(float music, float effects, UWMusicDeviceId device)
        {
            float clampedMusic = Clamp01(music);
            float clampedEffects = Clamp01(effects);

            if (clampedMusic == MusicGain && clampedEffects == EffectGain && device == MusicDevice)
                return this;

            return new UWAudioSettings(clampedMusic, clampedEffects, device, Revision + 1);
        }

        /// <summary>The same comparisons as Unity's Mathf.Clamp01, which this replaced.</summary>
        public static float Clamp01(float value)
        {
            if (value < 0f)
                return 0f;

            if (value > 1f)
                return 1f;

            return value;
        }
    }
}
