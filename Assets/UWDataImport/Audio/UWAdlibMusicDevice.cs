#nullable enable

namespace UWDataImport.Audio
{
    /// <summary>
    /// The music on the AdLib: its own emulated chip (UWOpl2) with UWAdlibMusicDriver on it, the
    /// timbres from UW.AD.
    ///
    /// THE PIECE TICKS PER CHIP SAMPLE: NextSample first advances the sequencer by one sample at
    /// 49716 Hz, then lets the chip make it, without asking which driver the sequencer feeds. The chip always runs,
    /// whatever the device: the AdLib version of a piece plays on it when a game lacks the MT-32 one, and the
    /// instruments sound on it while the AdLib is the device.
    /// </summary>
    public sealed class UWAdlibMusicDevice : UWMusicDevice
    {
        private readonly UWOpl2 _chip;

        private UWAdlibMusicDriver _driver;

        public UWAdlibMusicDevice(UWAdlibBank bank)
        {
            _chip = new UWOpl2();
            _driver = new UWAdlibMusicDriver(_chip, bank);
        }

        /// <summary>The timbres of the game now running (UW2 plan phase 5 part A): each game's UW.AD has its own, and
        /// the second game's pieces ask for its timbres. The piece playing stops; the chip starts afresh.</summary>
        public void UseBank(UWAdlibBank bank)
        {
            _sequencer = null;
            _driver = new UWAdlibMusicDriver(_chip, bank);
        }

        protected override IUWMidiDriver Driver => _driver;

        public override string Name => "AdLib";

        public override UWXmiVersion XmiVersion => UWXmiVersion.AdLib;

        public override int SampleRate => UWOpl2.SampleRate;

        /// <summary>One chip sample (16-bit range): the piece advanced by one sample first.</summary>
        public int NextSample()
        {
            if (_sequencer != null)
                _sequencer.Advance(1, _driver);

            return _chip.GenerateSample();
        }

        /// <summary>count chip samples at 49716 Hz, scaled to -1..1 as the mixer scales them.</summary>
        public override void Render(float[] left, float[] right, int count)
        {
            for (int at = 0; at < count; at++)
            {
                float value = NextSample() / 32768f;

                left[at] = value;

                if (right != null)
                    right[at] = value;
            }
        }
    }
}
