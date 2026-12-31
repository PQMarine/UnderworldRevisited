using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport.Audio;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Writes the game's sound effects out as WAV files.
    ///
    /// WHY: the effects are AdLib patches, not samples, so one cannot simply listen to a file
    /// in the game data. Whenever a sound has to be IDENTIFIED - which number is the splash,
    /// which the swimming - this renders the candidates and one can hear them.
    ///
    /// It runs the same chain as the game: UWSound gives patch, note, velocity and duration
    /// per effect number, UWTvfxVoice turns that into OPL registers at sixty ticks a second,
    /// and UWOpl2 makes the samples at 49716 Hz - see UWEffectSynth, which does exactly this
    /// in Unity's audio thread (UWAudioMixCore under UWAudioMixer).
    ///
    ///   uwsounddump &lt;data path&gt; &lt;output folder&gt; [number ...]
    ///
    /// MUSIC: the MT-32 versions of the pieces (UW*.XMI) on General MIDI, through
    /// UWXmiSequencer and UWGmMusicDriver as in UWGmMusicDevice, stereo at 44.1 kHz - to hear what
    /// the instrument table does without starting the game:
    ///
    ///   uwsounddump &lt;data path&gt; &lt;output folder&gt; music &lt;soundfont.sf2&gt; [piece number ...]
    ///
    /// The same on the MT-32 emulation (UWMt32MusicDriver; mt32emu.dll beside the tool), with the
    /// ROMs from a folder:
    ///
    ///   uwsounddump &lt;data path&gt; &lt;output folder&gt; mt32 &lt;ROM folder&gt; [piece number ...]
    /// </summary>
    internal static class Program
    {
        /// <summary>The tick rate of the voice service, as in UWEffectSynth.</summary>
        private const double TicksPerSecond = UWEffectSynth.TicksPerSecond;

        /// <summary>How long a rendered file may get at most.</summary>
        private const double MaxSeconds = 6.0;

        /// <summary>A little silence after the voice has finished, so nothing is cut off.</summary>
        private const double TailSeconds = 0.25;

        private static int Main(string[] args)
        {
            if (args.Length < 2)
            {
                Console.WriteLine("uwsounddump <data path> <output folder> [number ...]");

                return 1;
            }

            // --uw2 anywhere: the second game's sound folder, its music UWRnn by the piece's two digits.
            bool isUw2 = Array.IndexOf(args, "--uw2") >= 0;

            if (isUw2)
                args = Array.FindAll(args, arg => arg != "--uw2");

            UWSound sound = new UWSound(args[0], isUw2 ? UWGame.Uw2 : UWGame.Uw1);

            if (!sound.IsAvailable || sound.AdlibBank == null)
            {
                Console.WriteLine("no sound data under " + args[0]);

                return 1;
            }

            Directory.CreateDirectory(args[1]);

            if (args.Length >= 4 && (args[2] == "music" || args[2] == "mt32"))
            {
                bool mt32 = args[2] == "mt32";
                List<string> numbers = new List<string>();

                for (int arg = 4; arg < args.Length; arg++)
                    numbers.Add(args[arg]);

                if (numbers.Count == 0)
                    numbers.AddRange(UWSound.MusicTrackNames.Keys);

                foreach (string number in numbers)
                {
                    IUWRenderingMidiDriver driver;

                    if (mt32)
                    {
                        driver = UWMt32MusicDriver.TryCreate(args[3], MusicRate, out string error);

                        if (driver == null)
                        {
                            Console.WriteLine("MT-32: " + error);

                            return 1;
                        }
                    }
                    else
                    {
                        driver = new UWGmMusicDriver(args[3], MusicRate);
                    }

                    WriteMusic(sound, args[1], driver, mt32 ? "mt32" : "gm", number);

                    if (driver is IDisposable disposable)
                        disposable.Dispose();
                }

                return 0;
            }

            for (int arg = 2; arg < args.Length || (args.Length == 2 && arg == 2); arg++)
            {
                if (args.Length == 2)
                {
                    for (int effect = 0; effect < sound.Effects.Count; effect++)
                        Write(sound, args[1], effect);

                    break;
                }

                Write(sound, args[1], int.Parse(args[arg]));
            }

            return 0;
        }

        /// <summary>One effect into one file.</summary>
        private static void Write(UWSound sound, string folder, int effect)
        {
            if (effect < 0 || effect >= sound.Effects.Count)
            {
                Console.WriteLine("effect " + effect + ": there is no such number");

                return;
            }

            UWSound.Effect soundEffect = sound.Effects[effect];
            UWAdlibBank.TvfxPatch patch = sound.AdlibBank.GetEffect(soundEffect.Patch);

            if (patch == null)
            {
                Console.WriteLine("effect " + effect + ": patch " + soundEffect.Patch + " is missing");

                return;
            }

            UWOpl2 chip = new UWOpl2();
            UWTvfxVoice voice = new UWTvfxVoice(0);

            voice.StartKeyOn(patch, soundEffect.LifetimeTicks, UWTvfxVoice.ComputeVolumeScale(soundEffect.Velocity, 0));

            int maxSamples = (int)(MaxSeconds * UWOpl2.SampleRate);
            int tail = (int)(TailSeconds * UWOpl2.SampleRate);
            int silence = 0;
            double accumulator = 0.0;

            using (MemoryStream samples = new MemoryStream())
            {
                for (int sample = 0; sample < maxSamples; sample++)
                {
                    accumulator += TicksPerSecond / UWOpl2.SampleRate;

                    if (accumulator >= 1.0)
                    {
                        accumulator -= 1.0;

                        if (voice.Phase != UWTvfxVoice.PhaseEnum.Idle)
                        {
                            voice.ServiceTick();
                            voice.EmitRegisters(chip);
                        }
                    }

                    int value = chip.GenerateSample();

                    samples.WriteByte((byte)(value & 0xFF));
                    samples.WriteByte((byte)((value >> 8) & 0xFF));

                    // Stop once the voice is done and the chip has gone quiet.
                    if (voice.Phase == UWTvfxVoice.PhaseEnum.Idle)
                    {
                        silence++;

                        if (silence > tail)
                            break;
                    }
                }

                string path = Path.Combine(folder, "effect" + effect.ToString("00") + ".wav");

                WriteWav(path, samples.ToArray());

                Console.WriteLine("effect " + effect + ": patch " + soundEffect.Patch + ", note " + soundEffect.Note
                    + ", velocity " + soundEffect.Velocity + ", duration " + soundEffect.Duration
                    + " -> " + Path.GetFileName(path) + " (" + (samples.Length / 2 / (double)UWOpl2.SampleRate).ToString("0.00") + " s)");
            }
        }

        /// <summary>The rate of the music files.</summary>
        private const int MusicRate = 44100;

        /// <summary>The longest piece runs under four minutes; a looping one stops here.</summary>
        private const double MaxMusicSeconds = 300.0;

        /// <summary>One piece's MT-32 version on General MIDI or the MT-32 into one file, with two
        /// seconds for the last notes to fade.</summary>
        private static void WriteMusic(UWSound sound, string folder, IUWRenderingMidiDriver driver, string suffix, string number)
        {
            // The second game's pieces by their file's two digits (octal: theme = first * 8 + second, UWSoundsDat.MusicName).
            UWXmi xmi = sound.Game == UWGame.Uw2 && number.Length == 2
                ? sound.GetMusicTheme(((number[0] - '0') << 3) + (number[1] - '0'), true)
                : sound.GetMusic(number, false);

            if (xmi == null || !xmi.IsLoaded || xmi.Sequences.Count == 0)
            {
                Console.WriteLine("UW" + number + ".XMI: not there");

                return;
            }

            IUWRenderingMidiDriver activeDriver = driver;
            UWXmiSequencer sequencer = new UWXmiSequencer(xmi.Sequences[0], MusicRate);
            const int Block = 64;
            float[] left = new float[Block];
            float[] right = new float[Block];
            int maxBlocks = (int)(MaxMusicSeconds * MusicRate / Block);
            int tailBlocks = 2 * MusicRate / Block;
            int afterEnd = 0;

            using (MemoryStream samples = new MemoryStream())
            {
                for (int block = 0; block < maxBlocks && afterEnd < tailBlocks; block++)
                {
                    sequencer.Advance(Block, activeDriver);
                    activeDriver.Render(left, right, Block);

                    for (int at = 0; at < Block; at++)
                    {
                        WriteSample(samples, left[at]);
                        WriteSample(samples, right[at]);
                    }

                    if (sequencer.IsFinished)
                        afterEnd++;
                }

                string name = UWSound.MusicTrackNames.TryGetValue(number, out string title) ? title : number;
                string path = Path.Combine(folder, "music" + number + "-" + suffix + ".wav");

                WriteWav(path, samples.ToArray(), MusicRate, 2);
                Console.WriteLine("UW" + number + ".XMI (" + name + ") -> " + Path.GetFileName(path)
                    + " (" + (samples.Length / 4 / (double)MusicRate).ToString("0.0") + " s)");
            }
        }

        private static void WriteSample(MemoryStream output, float value)
        {
            int sample = (int)Math.Round(Math.Max(-1f, Math.Min(1f, value)) * 32767f);

            output.WriteByte((byte)(sample & 0xFF));
            output.WriteByte((byte)((sample >> 8) & 0xFF));
        }

        /// <summary>Mono, sixteen bit, at the chip's own rate - no resampling, so nothing is
        /// coloured by it.</summary>
        private static void WriteWav(string path, byte[] samples)
        {
            WriteWav(path, samples, UWOpl2.SampleRate, 1);
        }

        private static void WriteWav(string path, byte[] samples, int rate, int channels)
        {
            using (FileStream file = File.Create(path))
            using (BinaryWriter writer = new BinaryWriter(file))
            {
                writer.Write(new char[] { 'R', 'I', 'F', 'F' });
                writer.Write(36 + samples.Length);
                writer.Write(new char[] { 'W', 'A', 'V', 'E' });
                writer.Write(new char[] { 'f', 'm', 't', ' ' });
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)channels);
                writer.Write(rate);
                writer.Write(rate * 2 * channels);
                writer.Write((short)(2 * channels));
                writer.Write((short)16);
                writer.Write(new char[] { 'd', 'a', 't', 'a' });
                writer.Write(samples.Length);
                writer.Write(samples);
            }
        }
    }
}
