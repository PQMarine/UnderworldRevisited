using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using MeltySynth;
using UWDataImport;
using UWDataImport.Audio;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The sound's structure: the music devices (IUWMusicDevice), UWMusicDeviceSelector, UWEffectSynth,
    /// UWAudioSettings and the engine-free mix UWAudioMixCore, plus the XMIDI controller filter in UWXmiSequencer.
    ///
    /// THE MIX PINS: a scripted session (pieces, effects, the water's held voice, an instrument,
    /// gains changed, a switch of the device mid-piece and back, a stop) rendered through
    /// UWAudioMixCore.Mix, hashed over every output sample. The hashes pin the audible result sample for sample.
    /// The script plays AdLib files only (also as the MT-32 version on General MIDI), so it needs only what
    /// every installation has; General MIDI uses the soundfont in StreamingAssets.
    ///
    /// The effects' durations are read high byte first (UWSound.Effect), so the session's door and hits end
    /// when the original ends them.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The AdLib session, 48 kHz stereo, 300 buffers of 1024 frames.</summary>
        private const string AdlibMixHash = "5BC0AED45B5F682C70AA176F3E053B66BE37D3C194C54A21D0630D5EFB1C3ECC";

        /// <summary>The same session on General MIDI, the switch going to the AdLib and back.</summary>
        private const string GeneralMidiMixHash = "AF78BEACF0D7A8C0FDD7982EE374ED4998E03BB26FB918BC37AAD0ECD56C7D59";

        private static void CheckAudioMix(DataImport data)
        {
            Check.Group("Sound structure (music devices, effect synth, mix - cleanup step 6.6)");

            CheckXmidiFilter();
            CheckAudioSettings();
            CheckRecordings();

            UWSound sound = UWSoundFolders.Of(data.GameData);

            if (sound == null || !sound.IsAvailable || sound.AdlibBank == null || !sound.AdlibBank.IsLoaded)
            {
                Check.Pass("audio: mix", "skipped - no SOUND folder");

                return;
            }

            CheckDeviceSelector(sound);
            CheckEffectSynth(sound);

            Check.Str("audio: the AdLib session sounds as before the step", MixHash(sound, UWMusicDeviceId.AdLib, null), AdlibMixHash);

            string font = GeneralMidiSoundFont();

            CheckGeneralMidiVelocity();
            CheckGeneralMidiCoverage("the first game", sound, "");

            if (font == null)
                Check.Pass("audio: General MIDI session", "skipped - no soundfont outside the source tree");
            else
                Check.Str("audio: the General MIDI session sounds as before the step", MixHash(sound, UWMusicDeviceId.GeneralMidi, font), GeneralMidiMixHash);
        }

        /// <summary>The shipped soundfont in the source tree; null outside it.</summary>
        private static string GeneralMidiSoundFont()
        {
            string root = CheckContext.ProjectRoot;
            string font = root != null ? Path.Combine(root, "Assets", "StreamingAssets", "UWMusic", "UWGeneralMidi.sf2") : null;

            return font != null && File.Exists(font) ? font : null;
        }

        /// <summary>The MT-32's velocities as General MIDI ones: a note's end stays one, a part at velocity 1 stays
        /// audible (the celesta and the clarinet of UWR15 and UWR16), and no program falls as the velocity rises.</summary>
        private static void CheckGeneralMidiVelocity()
        {
            Check.Str("general midi: the velocities 0, 1, 64, 127 of the celesta (22), the clarinet (83) and the snare (38)",
                UWGmMusicDriver.ToGmVelocity(22, 0) + " " + UWGmMusicDriver.ToGmVelocity(22, 1) + " " + UWGmMusicDriver.ToGmVelocity(22, 64) + " "
                + UWGmMusicDriver.ToGmVelocity(22, 127) + " | " + UWGmMusicDriver.ToGmVelocity(83, 1) + " " + UWGmMusicDriver.ToGmVelocity(83, 127) + " | "
                + UWGmMusicDriver.ToGmRhythmVelocity(38, 0) + " " + UWGmMusicDriver.ToGmRhythmVelocity(38, 1) + " " + UWGmMusicDriver.ToGmRhythmVelocity(38, 127),
                "0 51 62 76 | 38 95 | 0 27 95");

            bool rising = true;

            for (int program = 0; program < 128; program++)
            {
                for (int velocity = 1; velocity < 127; velocity++)
                    rising &= UWGmMusicDriver.ToGmVelocity(program, velocity) <= UWGmMusicDriver.ToGmVelocity(program, velocity + 1);
            }

            Check.Bool("general midi: a harder note is never softer, on any program", rising, true);
        }

        /// <summary>
        /// THE SHIPPED SOUNDFONT HAS EVERY NOTE OF THE GAME'S PIECES: it is cut from a larger one (Tools/UWSoundFontTrim,
        /// presets.txt), and a preset it lacks is played on its first one, a key it lacks not at all. exceptions: what the
        /// full soundfont has no sample for either.
        /// </summary>
        private static void CheckGeneralMidiCoverage(string game, UWSound sound, string exceptions)
        {
            string font = GeneralMidiSoundFont();

            if (font == null)
            {
                Check.Pass("general midi: the soundfont and the pieces of " + game, "skipped - no soundfont outside the source tree");

                return;
            }

            Dictionary<int, HashSet<int>> keysOf = new Dictionary<int, HashSet<int>>();

            foreach (Preset preset in new SoundFont(font).Presets)
                keysOf[(preset.BankNumber << 8) | preset.PatchNumber] = KeysOf(preset);

            SortedSet<string> missing = new SortedSet<string>(StringComparer.Ordinal);
            int pieces = 0;

            for (int theme = 0; theme < 64; theme++)
            {
                UWXmi piece = sound.GetMusicTheme(theme, true);

                if (piece == null || !piece.IsLoaded)
                    continue;

                int[] programs = new int[16];

                pieces++;

                foreach (UWXmi.Event midiEvent in piece.Sequences[0].Events)
                {
                    int channel = midiEvent.Status & 0x0F;
                    int command = midiEvent.Status & 0xF0;

                    if (command == 0xC0)
                        programs[channel] = midiEvent.Data1 & 0x7F;

                    if (command != 0x90)
                        continue;

                    // The drum kit is the soundfont's bank 128.
                    int preset = channel == UWXmiSequencer.DrumChannel ? 128 << 8 : UWGmMusicDriver.Mt32ToGm[programs[channel]];

                    if (!keysOf.TryGetValue(preset, out HashSet<int> keys) || !keys.Contains(midiEvent.Data1))
                        missing.Add(UWSoundsDat.MusicName(sound.Game, theme, true) + " " + (preset >> 8) + ":" + (preset & 0xFF) + " " + midiEvent.Data1);
                }
            }

            Check.Bool("general midi: pieces of " + game + " found", pieces > 0, true);
            Check.Str("general midi: the notes of " + game + "'s pieces (piece, bank:preset, key) the soundfont lacks",
                string.Join(", ", missing), exceptions);
        }

        /// <summary>The keys a preset has a sample for.</summary>
        private static HashSet<int> KeysOf(Preset preset)
        {
            HashSet<int> keys = new HashSet<int>();

            foreach (PresetRegion zone in preset.Regions)
            {
                foreach (InstrumentRegion region in zone.Instrument.Regions)
                {
                    for (int key = Math.Max(zone.KeyRangeStart, region.KeyRangeStart); key <= Math.Min(zone.KeyRangeEnd, region.KeyRangeEnd); key++)
                        keys.Add(key);
                }
            }

            return keys;
        }

        /// <summary>The Miles driver's controllers 110-120 stop in the sequencer; the loop
        /// controllers 116/117 still loop; 109 and 121 pass.</summary>
        private static void CheckXmidiFilter()
        {
            Check.Bool("xmidi: 109 is a device's controller", UWXmiSequencer.IsXmidiController(109), false);
            Check.Bool("xmidi: 110 is the driver's", UWXmiSequencer.IsXmidiController(110), true);
            Check.Bool("xmidi: 120 is the driver's (General MIDI would read All Sound Off)", UWXmiSequencer.IsXmidiController(120), true);
            Check.Bool("xmidi: 121 is a device's (reset all controllers)", UWXmiSequencer.IsXmidiController(121), false);

            UWXmi.Sequence sequence = new UWXmi.Sequence();

            sequence.Events.Add(new UWXmi.Event { Tick = 0, Status = 0xB1, Data1 = 7, Data2 = 100 });
            sequence.Events.Add(new UWXmi.Event { Tick = 0, Status = 0xB1, Data1 = 110, Data2 = 1 });
            sequence.Events.Add(new UWXmi.Event { Tick = 0, Status = 0xB1, Data1 = 114, Data2 = 0 });
            sequence.Events.Add(new UWXmi.Event { Tick = 0, Status = 0xB1, Data1 = 120, Data2 = 0 });
            sequence.Events.Add(new UWXmi.Event { Tick = 0, Status = 0xB1, Data1 = 121, Data2 = 0 });
            sequence.Events.Add(new UWXmi.Event { Tick = 0, Status = 0xB1, Data1 = 116, Data2 = 2 });
            sequence.Events.Add(new UWXmi.Event { Tick = 1, Status = 0x91, Data1 = 60, Data2 = 127 });
            sequence.Events.Add(new UWXmi.Event { Tick = 5, Status = 0x81, Data1 = 60, Data2 = 0 });
            sequence.Events.Add(new UWXmi.Event { Tick = 6, Status = 0xB1, Data1 = 117, Data2 = 127 });
            sequence.Events.Add(new UWXmi.Event { Tick = 8, Status = 0xFF, Data1 = 0x2F });

            Check.Str("xmidi: the driver hears volume, reset and the looped note twice, nothing of 110/114/120",
                RunXmi(sequence), "B1 7 100, B1 121 0, 91 60 127, 81 60 0, 91 60 127, 81 60 0, notes off");

            // A NEXT below 64 BREAKS the loop (GitHub issue 34: the Introduction's endless FOR has a NEXT of
            // 0 and the original moves on after it): the note once, then the piece ends.
            sequence.Events[8] = new UWXmi.Event { Tick = 6, Status = 0xB1, Data1 = 117, Data2 = 0 };
            sequence.Events[5] = new UWXmi.Event { Tick = 0, Status = 0xB1, Data1 = 116, Data2 = 0 };
            Check.Str("xmidi: a NEXT of 0 breaks even an endless FOR, the note once (issue 34)",
                RunXmi(sequence), "B1 7 100, B1 121 0, 91 60 127, 81 60 0, notes off");

            // HOW LONG A PIECE PLAYS: 120 ticks a second, its loops taken.
            UWXmi.Sequence twoSeconds = new UWXmi.Sequence();

            twoSeconds.Events.Add(new UWXmi.Event { Tick = 0, Status = 0x91, Data1 = 60, Data2 = 127 });
            twoSeconds.Events.Add(new UWXmi.Event { Tick = 120, Status = 0x81, Data1 = 60, Data2 = 0 });
            twoSeconds.Events.Add(new UWXmi.Event { Tick = 240, Status = 0xFF, Data1 = 0x2F });
            // 2.01: the sum of 200 steps of 1.2 ticks falls a hair short of 240, so the end is taken a step later.
            Check.Str("xmidi: a piece ending at tick 240 plays 2 seconds (and a step)",
                UWXmiSequencer.PlayedSeconds(twoSeconds, 60).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), "2.01");

            UWXmi.Sequence endless = new UWXmi.Sequence();

            endless.Events.Add(new UWXmi.Event { Tick = 0, Status = 0xB1, Data1 = 116, Data2 = 0 });
            endless.Events.Add(new UWXmi.Event { Tick = 1, Status = 0x91, Data1 = 60, Data2 = 127 });
            endless.Events.Add(new UWXmi.Event { Tick = 60, Status = 0x81, Data1 = 60, Data2 = 0 });
            endless.Events.Add(new UWXmi.Event { Tick = 120, Status = 0xB1, Data1 = 117, Data2 = 127 });
            endless.Events.Add(new UWXmi.Event { Tick = 121, Status = 0xFF, Data1 = 0x2F });
            Check.Str("xmidi: an endless FOR plays up to the cap",
                UWXmiSequencer.PlayedSeconds(endless, 30).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), "30.00");
        }

        /// <summary>The events a recording driver hears from the sequence, at one tick a sample, up to 40 ticks.</summary>
        private static string RunXmi(UWXmi.Sequence sequence)
        {
            UWXmiSequencer sequencer = new UWXmiSequencer(sequence, 120);
            RecordingMidiDriver driver = new RecordingMidiDriver();

            for (int step = 0; step < 40 && !sequencer.IsFinished; step++)
                sequencer.Advance(1, driver);

            return string.Join(", ", driver.Events);
        }

        private static void CheckAudioSettings()
        {
            UWAudioSettings first = UWAudioSettings.Initial.With(0.6f, 0.8f, UWMusicDeviceId.AdLib);

            Check.Int("audio settings: a change counts one revision", first.Revision, UWAudioSettings.Initial.Revision + 1);
            Check.Bool("audio settings: the same values keep the snapshot", ReferenceEquals(first.With(0.6f, 0.8f, UWMusicDeviceId.AdLib), first), true);

            UWAudioSettings second = first.With(0.6f, 0.8f, UWMusicDeviceId.Mt32);

            Check.Int("audio settings: the device counts too", second.Revision, first.Revision + 1);
            Check.Bool("audio settings: the gains are clamped to 0..1",
                second.With(-0.5f, 1.5f, UWMusicDeviceId.Mt32).MusicGain == 0f && second.With(-0.5f, 1.5f, UWMusicDeviceId.Mt32).EffectGain == 1f, true);
        }

        /// <summary>The player's recordings (UWMusicRecordings): named by the game's piece numbers
        /// without a prefix, the extension in any case, Ogg before WAV, other names and formats left
        /// out, each piece counted once.</summary>
        private static void CheckRecordings()
        {
            string folder = Path.Combine(Path.GetTempPath(), "UWCheckRecordings_" + Guid.NewGuid().ToString("N"));

            try
            {
                Directory.CreateDirectory(folder);

                foreach (string name in new[] { "01.ogg", "01.wav", "15.WAV", "10.mp3", "08.ogg", "1.ogg", "UW02.ogg", "Intro.ogg" })
                    File.WriteAllBytes(Path.Combine(folder, name), new byte[0]);

                Check.Str("recordings: the introduction is 01, Ogg before WAV",
                    Path.GetFileName(UWMusicRecordings.Find(folder, UWMusicSelector.GetFileNumber(UWMusicSelector.IntroTheme))), "01.ogg");
                Check.Str("recordings: Maps and Legends is 15, the extension in any case",
                    Path.GetFileName(UWMusicRecordings.Find(folder, UWMusicSelector.GetFileNumber(UWMusicSelector.MapsAndLegendsTheme))), "15.WAV");
                Check.Bool("recordings: an MP3 is not taken (Armed, 10)",
                    UWMusicRecordings.Find(folder, UWMusicSelector.GetFileNumber(UWMusicSelector.ArmedTheme)) == null, true);
                Check.Bool("recordings: a name with the game file's prefix is not taken (UW02)",
                    UWMusicRecordings.Find(folder, UWMusicSelector.GetFileNumber(UWMusicSelector.FirstLevelTheme)) == null, true);
                Check.Int("recordings: counted once per piece, two octal digits only (01, 15)", UWMusicRecordings.Count(folder), 2);
                Check.Bool("recordings: no folder, none", UWMusicRecordings.Find(Path.Combine(folder, "missing"), "01") == null
                    && UWMusicRecordings.Count(Path.Combine(folder, "missing")) == 0, true);
            }
            finally
            {
                try
                {
                    Directory.Delete(folder, true);
                }
                catch (IOException)
                {
                }
            }
        }

        /// <summary>The fallback to the AdLib: no soundfont, no ROMs. General MIDI is tried once,
        /// the MT-32 on every wish (ROMs put in later are taken).</summary>
        private static void CheckDeviceSelector(UWSound sound)
        {
            string nowhere = Path.Combine(Path.GetTempPath(), "UWSelfCheck-no-such-folder-6.6");
            List<string> warnings = new List<string>();
            UWMusicDeviceSelector selector = new UWMusicDeviceSelector(new UWAdlibMusicDevice(sound.AdlibBank), 48000,
                Path.Combine(nowhere, "none.sf2"), () => nowhere, null, warnings.Add);

            Check.Bool("devices: General MIDI without a soundfont falls back to the AdLib",
                selector.Resolve(UWMusicDeviceId.GeneralMidi) == UWMusicDeviceId.AdLib, true);
            Check.Bool("devices: ... and is not tried again",
                selector.Resolve(UWMusicDeviceId.GeneralMidi) == UWMusicDeviceId.AdLib && warnings.Count == 1, true);
            Check.Bool("devices: the MT-32 without ROMs falls back to the AdLib",
                selector.Resolve(UWMusicDeviceId.Mt32) == UWMusicDeviceId.AdLib, true);
            Check.Bool("devices: ... and is asked again on the next wish",
                selector.Resolve(UWMusicDeviceId.Mt32) == UWMusicDeviceId.AdLib && warnings.Count == 3, true);
            Check.Str("devices: the AdLib plays the AW files", selector.Adlib.XmiVersion.ToString(), "AdLib");
            Check.Str("devices: no ROMs in a missing folder", new UWMt32RomFolder(() => nowhere).Problem, "no MT-32 or CM-32L ROMs in that folder");

            selector.Dispose();
        }

        /// <summary>Nine voices, one search: the tenth effect is dropped, as in the original.</summary>
        private static void CheckEffectSynth(UWSound sound)
        {
            UWEffectSynth synth = new UWEffectSynth(sound.AdlibBank);
            UWSound.Effect door = sound.Effects[UWSoundEffectId.Door];
            string voices = "";

            for (int at = 0; at < UWOpl2.ChannelCount; at++)
                voices += synth.Play(door, 0) + " ";

            Check.Str("effects: nine doors take the nine voices in order", voices.Trim(), "0 1 2 3 4 5 6 7 8");
            Check.Int("effects: a tenth is dropped", synth.Play(door, 0), -1);
            Check.Int("effects: ... and a held one as well", synth.StartHeld(sound.Effects[UWSoundEffectId.Water], 0), -1);
            Check.Bool("effects: voice 0 sounds", synth.IsSounding(0), true);
            Check.Bool("effects: there is no voice 9", synth.IsSounding(9), false);

            float[] samples = new float[UWOpl2.SampleRate];

            for (int second = 0; second < 8; second++)
                synth.Render(samples, samples.Length);

            Check.Bool("effects: after eight seconds the doors have ended", synth.IsSounding(0), false);

            // The durations as UW1 reads them, high byte first: a quarter, half, one and a half
            // seconds and 25 seconds in sixtieths, none held.
            SortedDictionary<int, int> lifetimeCounts = new SortedDictionary<int, int>();

            foreach (UWSound.Effect effect in sound.Effects)
                lifetimeCounts[effect.LifetimeTicks] = lifetimeCounts.TryGetValue(effect.LifetimeTicks, out int count) ? count + 1 : 1;

            List<string> lifetimes = new List<string>();

            foreach (KeyValuePair<int, int> pair in lifetimeCounts)
                lifetimes.Add(pair.Key + "x" + pair.Value);

            Check.Str("effects: the 24 lifetimes in sixtieths (lifetime x effects), the duration high byte first",
                string.Join(" ", lifetimes), "15x9 30x10 90x4 1500x1");
        }

        /// <summary>
        /// The scripted session through UWAudioMixCore as UWAudioMixer drives it (the calls one
        /// after the other, as the lock serialises them), hashed. Mirrored line for line by the
        /// transcription that recorded the pins - change both or neither.
        /// </summary>
        private static string MixHash(UWSound sound, UWMusicDeviceId device, string soundFont)
        {
            UWAudioMixCore core = new UWAudioMixCore(sound.AdlibBank, 48000, soundFont, () => null, null, null);
            core.SwitchDevice(core.ResolveDevice(device));

            UWXmiVersion version = device != UWMusicDeviceId.AdLib ? UWXmiVersion.Mt32 : UWXmiVersion.AdLib;
            float music = 0.6f, effects = 0.8f;
            int held = -1;
            string piece = null;
            float[] data = new float[1024 * 2];
            byte[] bytes = new byte[data.Length * 4];

            void Play(string number, UWXmiVersion xmiVersion)
            {
                piece = number;
                core.PlayMusic(sound.GetMusic(number, true).Sequences[0], false, xmiVersion);
            }

            void Switch(UWMusicDeviceId to, UWXmiVersion xmiVersion)
            {
                bool wasPlaying = core.IsMusicPlaying;

                if (core.SwitchDevice(core.ResolveDevice(to)) && wasPlaying)
                    Play(piece, xmiVersion);
            }

            using (IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                for (int buffer = 0; buffer < 300; buffer++)
                {
                    switch (buffer)
                    {
                        case 0: Play("01", version); break;
                        case 10: core.PlayEffect(sound.Effects[UWSoundEffectId.Door], -10); break;
                        case 20: held = core.StartHeldEffect(sound.Effects[UWSoundEffectId.Water], 0); break;
                        case 30: core.BeginInstrument(0x39); core.PlayInstrumentNote(60); break;
                        case 45: core.StopInstrumentNote(60); core.EndInstrument(); break;
                        case 60: Play("06", version); break;
                        case 100: core.StopHeldEffect(held); break;
                        case 120:
                            music = 0.3f;
                            effects = 1f;
                            core.PlayEffect(sound.Effects[UWSoundEffectId.HitCritter], 0);
                            core.PlayEffect(sound.Effects[UWSoundEffectId.HitPlayer], 4);
                            break;
                        case 150: Switch(UWMusicDeviceId.AdLib, UWXmiVersion.AdLib); break;
                        case 200: Switch(device, version); break;
                        case 250: core.StopMusic(); break;
                        case 260: Play("10", version); break;
                    }

                    Array.Clear(data, 0, data.Length);
                    core.Mix(data, 2, music, effects);
                    Buffer.BlockCopy(data, 0, bytes, 0, bytes.Length);
                    hash.AppendData(bytes);
                }

                core.Dispose();

                return Convert.ToHexString(hash.GetHashAndReset());
            }
        }

        /// <summary>SetInteractionMode_seg024_24DC_13D5: drawing the weapon keeps a combat theme,
        /// leaving combat mode keeps it too; Armed and the level theme only from the calm.</summary>
        private void CheckWeaponMusic()
        {
            MusicOutput output = new MusicOutput();
            UWMusicSelector selector = new UWMusicSelector(output, () => Session.PresentationRandom);

            selector.ChangeTheme(UWMusicSelector.EvenCombatTheme);
            selector.Refresh(false, 0f);
            selector.MarkCombat(0f);
            selector.OnWeaponDrawn();
            selector.Refresh(true, 1f);
            ExpectInt("weapon music: drawn during combat music, it goes on", selector.CurrentTheme, UWMusicSelector.EvenCombatTheme);

            selector.OnWeaponSheathed();
            selector.Refresh(false, 2f);
            ExpectInt("weapon music: put away during combat music, it goes on", selector.CurrentTheme, UWMusicSelector.EvenCombatTheme);

            UWMusicSelector calm = new UWMusicSelector(output, () => Session.PresentationRandom);

            calm.ChangeTheme(UWMusicSelector.FirstLevelTheme);
            calm.Refresh(false, 0f);
            calm.OnWeaponDrawn();
            calm.Refresh(true, 1f);
            ExpectInt("weapon music: drawn in the calm, Armed", calm.CurrentTheme, UWMusicSelector.ArmedTheme);

            calm.OnWeaponSheathed();
            calm.Refresh(false, 2f);
            ExpectBool("weapon music: put away from Armed, a level theme",
                calm.CurrentTheme >= UWMusicSelector.FirstLevelTheme && calm.CurrentTheme <= UWMusicSelector.LastLevelTheme, true);

            // RefreshMusic from label 1746: the fanfare ends with nothing requested - a level theme,
            // with the weapon drawn Armed; a request made during the fanfare plays after it.
            MusicOutput fanfareOutput = new MusicOutput();
            UWMusicSelector fanfare = new UWMusicSelector(fanfareOutput, () => Session.PresentationRandom);

            fanfare.ChangeTheme(UWMusicSelector.FanfareTheme);
            fanfare.Refresh(false, 0f);
            fanfareOutput.IsPlaying = false;
            fanfare.Refresh(false, 1f);
            ExpectBool("music: after the fanfare a level theme",
                fanfare.CurrentTheme >= UWMusicSelector.FirstLevelTheme && fanfare.CurrentTheme <= UWMusicSelector.LastLevelTheme, true);

            fanfareOutput.IsPlaying = true;
            fanfare.ChangeTheme(UWMusicSelector.FanfareTheme);
            fanfare.Refresh(false, 2f);
            fanfare.OnWeaponDrawn();
            fanfare.Refresh(true, 3f);
            ExpectInt("music: the fanfare is not interrupted", fanfare.CurrentTheme, UWMusicSelector.FanfareTheme);
            fanfareOutput.IsPlaying = false;
            fanfare.Refresh(true, 4f);
            ExpectInt("music: after the fanfare with the weapon drawn, Armed", fanfare.CurrentTheme, UWMusicSelector.ArmedTheme);
        }
    }
}
