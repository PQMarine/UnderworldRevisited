#nullable enable

namespace UWDataImport.Audio
{
    /// <summary>
    /// The music on the MT-32: the MT-32 version of the pieces through UWMt32MusicDriver (Munt's
    /// libmt32emu with the player's own ROMs), stereo at the output rate.
    ///
    /// Its reset differs from the others': the driver's Reset already releases the notes (and
    /// gives the instrument's part back), and a switch of the device resets it rather than only
    /// releasing the notes.
    /// </summary>
    public sealed class UWMt32MusicDevice : UWSynthMusicDevice
    {
        /// <summary>The MT-32's level beside the AdLib's, set by ear.</summary>
        public const float Mt32Gain = 1f;

        private readonly UWMt32MusicDriver _driver;

        private UWMt32MusicDevice(UWMt32MusicDriver driver)
        {
            _driver = driver;
        }

        /// <summary>The emulation for the ROMs in a folder, or null with the reason - no ROMs, or
        /// no library on this system (UWMt32MusicDriver.TryCreate).</summary>
        public static UWMt32MusicDevice? TryCreate(string? romFolder, int sampleRate, out string? error)
        {
            UWMt32MusicDriver? driver = UWMt32MusicDriver.TryCreate(romFolder, sampleRate, out error);

            return driver != null ? new UWMt32MusicDevice(driver) : null;
        }

        /// <summary>The ROMs the emulation runs on, for the log.</summary>
        public string Description => _driver.Description;

        protected override IUWRenderingMidiDriver Synth => _driver;

        public override string Name => "MT-32";

        public override int SampleRate => _driver.SampleRate;

        public override float Gain => Mt32Gain;

        public override void Reset()
        {
            _sequencer = null;
            _driver.Reset();
        }

        public override void OnDeviceSwitch()
        {
            _sequencer = null;
            _driver.Reset();
        }

        public override void ReleaseInstrumentChannel()
        {
            _driver.ReleaseLockedChannel();
        }

        public override void Dispose()
        {
            _driver.Dispose();
        }
    }
}
