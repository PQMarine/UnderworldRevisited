#nullable enable

using System.Collections.Generic;
using System.IO;
using UWDataImport.UWData;

namespace UWDataImport.Audio
{
    /// <summary>
    /// Access to the "sound" folder, which lies NEXT TO "data" - just like "cuts" and "crit".
    ///
    /// Contents: 42 SPEECH RECORDINGS (*.VOC), 24 music pieces (*.XMI, twelve titles, each once
    /// for General MIDI and once for AdLib), the timbre libraries UW.AD and UW.MT,
    /// the output drivers (*.ADV) and SOUNDS.DAT.
    ///
    /// IMPORTANT: the VOC files are NOT sound effects but spoken dialogue lines from
    /// the intro (see SpeechLineIndices). Ultima Underworld 1 has no sampled effects at all;
    /// creaking doors and sword blows are synthesised on the AdLib, SOUNDS.DAT names the
    /// TVFX program and note for each (see Effect). Anyone looking for a door sound here is looking in the wrong place.
    ///
    /// Loaded on demand and cached.
    /// </summary>
    public class UWSound
    {
        /// <summary>The twelve music pieces with their names according to uw-formats.txt 2.3.1. The
        /// file name is "UW" plus number for General MIDI and "AW" plus number for
        /// AdLib.</summary>
        public static readonly Dictionary<string, string> MusicTrackNames = new Dictionary<string, string>
        {
            { "01", "Introduction" },
            { "02", "Dark Abyss" },
            { "03", "Descent" },
            { "04", "Wanderer" },
            { "05", "Battlefield" },
            { "06", "Combat" },
            { "07", "Injured" },
            { "10", "Armed" },
            { "11", "Victory" },
            { "12", "Death" },
            { "13", "Fleeing" },
            { "15", "Maps & Legends" }
        };

        private readonly string _soundPath;

        private readonly Dictionary<string, UWVoc> _vocCache = new Dictionary<string, UWVoc>();

        private readonly Dictionary<string, UWXmi> _xmiCache = new Dictionary<string, UWXmi>();

        /// <summary>SOUNDS.DAT raw. For uw1 there is NO format description - the
        /// documentation only describes the uw2 version. From the file size, however, one can
        /// derive its layout: 121 bytes, first byte 24, and
        /// 1 + 24 * 5 = 121 works out exactly. So 24 entries of five bytes; their
        /// meaning is decoded in Effect.</summary>
        public byte[] RawSoundsDat { get; private set; }

        public int SoundsDatEntryCount { get; private set; }

        public const int SoundsDatEntrySize = 5;

        /// <summary>
        /// A sound from SOUNDS.DAT (reference:
        /// SoundsDatLoader): number of the TVFX program in UW.AD bank 1, MIDI note (for the
        /// MT-32 path, the AdLib path ignores it), velocity, then a word of duration.
        ///
        /// THE DURATION IS STORED HIGH BYTE FIRST (read_fx_data, Underworld Exhumed uw1 SOUND.C:703-708).
        /// It is in 1/256 seconds; fx_play counts length / 16
        /// down at 16 Hz (SOUND.C:780, :666), so the shipped 0x40, 0x80, 0x180 and 0x1900 last a quarter,
        /// half and one and a half seconds and 25 seconds. 0xFFFF reaches fx_play as -1, which holds; any
        /// other value with bit 15 set gives a count that never reaches 0, so it holds too: plays until the
        /// program itself ends.
        /// </summary>
        public struct Effect
        {
            public byte Patch;

            public byte Note;

            public byte Velocity;

            public ushort Duration;

            /// <summary>Lifetime in sixtieths for UWTvfxVoice, -1 for unlimited: the
            /// original divides the word by 16 and counts it down at 16 Hz.</summary>
            public int LifetimeTicks =>
                Duration == 0xFFFF || (Duration & 0x8000) != 0 ? -1 : Duration * 15 / 64;
        }

        private readonly List<Effect> _effects = new List<Effect>();

        /// <summary>The game's 24 sounds, by number.</summary>
        public IReadOnlyList<Effect> Effects => _effects;

        private UWAdlibBank? _adlibBank;

        /// <summary>The AdLib timbres (UW.AD), loaded on demand.</summary>
        public UWAdlibBank? AdlibBank
        {
            get
            {
                if (_adlibBank == null && IsAvailable)
                    _adlibBank = new UWAdlibBank(Path.Combine(_soundPath, "UW.AD"));

                return _adlibBank;
            }
        }

        public bool IsAvailable { get; private set; }

        /// <summary>The game whose sound folder this is (UW2 plan phase 2 step 1).</summary>
        public UWGame Game { get; }

        /// <summary>SOUNDS.DAT as the game reads it, with the second game's digital flag and priority
        /// (null without the file or when its size does not fit the game's entries).</summary>
        public UWSoundsDat? SoundsDat { get; private set; }

        /// <summary>
        /// The sound folder of either game: the second game's
        /// SOUNDS.DAT has entries of eight bytes (UWSoundsDat), its digital effects play SPnn.VOC and
        /// UWnn.VOC (GetEffectVoc), its music is UWRnn and UWAnn (GetMusicTheme).
        /// </summary>
        public UWSound(string dataPath, UWGame game)
        {
            Game = game;

            string root = Path.GetDirectoryName(dataPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            _soundPath = Path.Combine(root, "SOUND");
            RawSoundsDat = new byte[0];

            if (!Directory.Exists(_soundPath))
                return;

            IsAvailable = true;

            string soundsDat = Path.Combine(_soundPath, "SOUNDS.DAT");

            if (File.Exists(soundsDat))
            {
                RawSoundsDat = File.ReadAllBytes(soundsDat);

                // First byte is the count - only accept it if the file size
                // matches, otherwise it would be a guess. The entries as the game reads them
                // (UWSoundsDat: the duration high byte first).
                if (RawSoundsDat.Length > 0
                    && 1 + (RawSoundsDat[0] * UWSoundsDat.EntrySize(game)) == RawSoundsDat.Length)
                {
                    SoundsDatEntryCount = RawSoundsDat[0];
                    SoundsDat = new UWSoundsDat(RawSoundsDat, game);

                    foreach (UWSoundsDat.Effect entry in SoundsDat.Effects)
                    {
                        _effects.Add(new Effect
                        {
                            Patch = (byte)entry.Patch,
                            Note = (byte)entry.Note,
                            Velocity = (byte)entry.Volume,
                            Duration = (ushort)entry.Length
                        });
                    }
                }
            }
        }

        /// <summary>
        /// For each sound number the string index of the spoken sentence, derived from the
        /// cutscene control files: their text-play command names string number and sound number
        /// together (see UWCutsceneScript). All 42 recordings come from CS000, the intro,
        /// and the mapping works out completely - 42 lines for 42 files.
        ///
        /// The text is thus in string block 0x0C00. This is needed for subtitles:
        /// speech without the matching text would be worthless in the remake.
        /// </summary>
        public IReadOnlyDictionary<int, int>? SpeechLineIndices
        {
            get
            {
                EnsureSpeechMapping();

                return _speechLines;
            }
        }

        /// <summary>String block containing the spoken sentences - the intro.</summary>
        public const int SpeechStringBlock = 0x0C00;

        private Dictionary<int, int>? _speechLines;

        private void EnsureSpeechMapping()
        {
            if (_speechLines != null)
                return;

            _speechLines = new Dictionary<int, int>();

            string root = Path.GetDirectoryName(_soundPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            string scriptPath = Path.Combine(Path.Combine(root, "CUTS"), "CS000.N00");

            UWCutsceneScript script = new UWCutsceneScript(scriptPath, Game);

            if (!script.IsLoaded)
                return;

            foreach (KeyValuePair<int, int> pair in script.GetSpokenLines())
            {
                // Key is the string index, value the sound number.
                if (!_speechLines.ContainsKey(pair.Value))
                    _speechLines[pair.Value] = pair.Key;
            }
        }

        /// <summary>A speech recording, e.g. "00" for 00.VOC.</summary>
        public UWVoc? GetSpeech(string name)
        {
            if (!IsAvailable)
                return null;

            if (_vocCache.TryGetValue(name, out UWVoc cached))
                return cached;

            UWVoc voc = new UWVoc(Path.Combine(_soundPath, name + ".VOC"));
            _vocCache[name] = voc;

            return voc;
        }

        /// <summary>The second game's recording of a digital effect (SPnn.VOC, UWnn.VOC; the effects
        /// whose SOUNDS.DAT entry has the digital flag); null for the first game's data.</summary>
        public UWVoc? GetEffectVoc(int effect)
        {
            return Game == UWGame.Uw2 && effect >= 0 ? GetSpeech(UWSoundsDat.Uw2VocName(effect)) : null;
        }

        /// <summary>A theme's music in either game (UWSoundsDat.MusicName): roland the MT-32 file
        /// (the first game's UW.., the second's UWR..), else the other (AW.., UWA..).</summary>
        public UWXmi? GetMusicTheme(int theme, bool roland)
        {
            if (!IsAvailable)
                return null;

            string name = UWSoundsDat.MusicName(Game, theme, roland);

            if (_xmiCache.TryGetValue(name, out UWXmi cached))
                return cached;

            UWXmi xmi = new UWXmi(Path.Combine(_soundPath, name + ".XMI"));
            _xmiCache[name] = xmi;

            return xmi;
        }

        /// <summary>A music piece by its file number. adlib selects the AdLib version (the first game's AW.., the
        /// second's UWA..) instead of the MT-32 one (UW.., UWR..; UWSoundsDat.MusicPrefix - until UW2 plan phase 5 part
        /// A always the first game's names, so the second game found no piece).</summary>
        public UWXmi? GetMusic(string number, bool adlib = false)
        {
            if (!IsAvailable)
                return null;

            string name = UWSoundsDat.MusicPrefix(Game, !adlib) + number;

            if (_xmiCache.TryGetValue(name, out UWXmi cached))
                return cached;

            UWXmi xmi = new UWXmi(Path.Combine(_soundPath, name + ".XMI"));
            _xmiCache[name] = xmi;

            return xmi;
        }
    }
}
