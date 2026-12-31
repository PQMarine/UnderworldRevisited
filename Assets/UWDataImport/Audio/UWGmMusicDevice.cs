#nullable enable

namespace UWDataImport.Audio
{
    /// <summary>
    /// The music on General MIDI: the MT-32 version of the pieces through UWGmMusicDriver
    /// (MeltySynth with the soundfont that ships with the game), stereo at the output rate.
    /// </summary>
    public sealed class UWGmMusicDevice : UWSynthMusicDevice
    {
        /// <summary>The General MIDI music's level: 3 dB up, what UWGmMusicDriver.VelocityTrim leaves under the
        /// MT-32's, checked by ear.</summary>
        public const float GeneralMidiGain = 1.41f;

        private readonly UWGmMusicDriver _driver;

        /// <summary>Loads the soundfont; throws if it cannot be read.</summary>
        public UWGmMusicDevice(string soundFontPath, int sampleRate)
        {
            _driver = new UWGmMusicDriver(soundFontPath, sampleRate);
        }

        protected override IUWRenderingMidiDriver Synth => _driver;

        public override string Name => "General MIDI";

        public override int SampleRate => _driver.SampleRate;

        public override float Gain => GeneralMidiGain;
    }
}
