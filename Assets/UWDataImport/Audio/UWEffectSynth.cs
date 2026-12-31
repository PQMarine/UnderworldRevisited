#nullable enable

namespace UWDataImport.Audio
{
    /// <summary>
    /// The sound effects: a second emulated AdLib chip (UWOpl2) with nine UWTvfxVoice, one per chip channel, serviced
    /// sixty times a second. One voice search (Start) serves every effect, held or not.
    ///
    /// If all nine voices are busy, a new sound is dropped - the original does it the same way.
    /// </summary>
    public sealed class UWEffectSynth
    {
        /// <summary>The tick rate of the voice service.</summary>
        public const double TicksPerSecond = 60.0;

        private readonly UWOpl2 _chip;

        private readonly UWAdlibBank _bank;

        private readonly UWTvfxVoice[] _voices = new UWTvfxVoice[UWOpl2.ChannelCount];

        private double _tickAccumulator;

        public UWEffectSynth(UWAdlibBank bank)
        {
            _bank = bank;
            _chip = new UWOpl2();
            _chip.WriteRegister(0x01, 0x20);

            for (int at = 0; at < _voices.Length; at++)
                _voices[at] = new UWTvfxVoice(at);
        }

        public int VoiceCount => _voices.Length;

        /// <summary>
        /// Starts a sound effect from SOUNDS.DAT. velocityOffset is the offset to the entry's
        /// velocity, as supplied by the distance calculation (UWSoundAttenuation). Returns the
        /// voice, or -1 when none was free or the patch is missing.
        /// </summary>
        public int Play(UWSound.Effect effect, int velocityOffset)
        {
            return Start(effect, effect.LifetimeTicks, velocityOffset);
        }

        /// <summary>
        /// Starts an effect and HOLDS it: the voice is not released until Release, and it gets no
        /// lifetime, so it only ends through its own program. That is how the original keeps the
        /// water sound going while one is in the water.
        ///
        /// Returns the voice, or -1 when none was free. The caller keeps the number and asks
        /// IsSounding whether the program has ended in the meantime - the original starts it
        /// afresh as well.
        /// </summary>
        public int StartHeld(UWSound.Effect effect, int velocityOffset)
        {
            return Start(effect, -1, velocityOffset);
        }

        /// <summary>Whether a voice is still sounding - see StartHeld.</summary>
        public bool IsSounding(int voice)
        {
            return voice >= 0 && voice < _voices.Length && _voices[voice].Phase != UWTvfxVoice.PhaseEnum.Idle;
        }

        /// <summary>Ends a held effect - see StartHeld.</summary>
        public void Release(int voice)
        {
            if (voice >= 0 && voice < _voices.Length)
                _voices[voice].Release();
        }

        /// <summary>The first idle voice gets the effect (lifetime in sixtieths, -1 for held).</summary>
        private int Start(UWSound.Effect effect, int lifetimeTicks, int velocityOffset)
        {
            UWAdlibBank.TvfxPatch? patch = _bank.GetEffect(effect.Patch);

            if (patch == null)
                return -1;

            byte scale = UWTvfxVoice.ComputeVolumeScale(effect.Velocity, velocityOffset);

            for (int at = 0; at < _voices.Length; at++)
            {
                if (_voices[at].Phase != UWTvfxVoice.PhaseEnum.Idle)
                    continue;

                _voices[at].StartKeyOn(patch, lifetimeTicks, scale);

                return at;
            }

            return -1;
        }

        /// <summary>One chip sample at 49716 Hz (16-bit range): the sixtieth-of-a-second ticks of
        /// the voices run along per sample, so a hitch in the frame does not make them stutter.</summary>
        public int NextSample()
        {
            _tickAccumulator += TicksPerSecond / UWOpl2.SampleRate;

            if (_tickAccumulator >= 1.0)
            {
                _tickAccumulator -= 1.0;

                foreach (UWTvfxVoice voice in _voices)
                {
                    if (voice.Phase == UWTvfxVoice.PhaseEnum.Idle)
                        continue;

                    voice.ServiceTick();
                    voice.EmitRegisters(_chip);
                }
            }

            return _chip.GenerateSample();
        }

        /// <summary>count chip samples at 49716 Hz, scaled to -1..1 as the mixer scales them.</summary>
        public void Render(float[] samples, int count)
        {
            for (int at = 0; at < count; at++)
                samples[at] = NextSample() / 32768f;
        }
    }
}
