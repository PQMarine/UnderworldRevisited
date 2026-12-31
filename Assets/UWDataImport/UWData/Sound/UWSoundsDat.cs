#nullable enable

using System.Collections.Generic;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// SOUNDS.DAT OF EITHER GAME, AND THE SOUND FILES' NAMES (Underworld Exhumed, docs/FORMATS.md "Sound and music",
    /// SOUND.C:1294, UW1 SOUND.C:695).
    ///
    /// THE FILE: a byte, the number of effects, then per effect the patch, the note, the volume and
    /// the length HIGH BYTE FIRST - 5 bytes in the first game; the second adds a byte "digital" (nonzero
    /// plays a VOC file) and the priority, byte 6 + byte 7 x 200 (8 bytes).
    ///
    /// THE FIRST GAME'S EFFECTS come from here too (UWSound): UW1 reads len_hi before len_lo (UW1 SOUND.C:703-708).
    ///
    /// THE NAMES: an effect's VOC in the second game is UWnn.VOC from effect 100 (nn = effect - 100),
    /// SPnn.VOC below it, nn decimal (SOUND.C:383-394); the first game's speech is nn.VOC. A music theme is
    /// the theme number in octal behind "UWR" for the Roland card and "UWA" for the others in the second
    /// game (SOUND.C:876-880), "UW" (MT-32, General MIDI) and "AW" (AdLib) in the first (UWSound.GetMusic).
    /// </summary>
    public sealed class UWSoundsDat
    {
        public const int Uw1EntrySize = 5;

        public const int Uw2EntrySize = 8;

        /// <summary>The second game's priority: byte 6 plus byte 7 times this.</summary>
        public const int PriorityHighFactor = 200;

        /// <summary>From this effect on, the second game plays UWnn.VOC.</summary>
        public const int FirstUwVocEffect = 100;

        /// <summary>play_effect's aliases (uw2 SOUND.C:1095): 0x5A plays as effect 1, 0x5B as effect 2.</summary>
        public const int AliasOfFirst = 0x5A;

        public const int AliasOfSecond = 0x5B;

        public struct Effect
        {
            public int Patch;

            public int Note;

            public int Volume;

            /// <summary>High byte first, as both games read it.</summary>
            public int Length;

            /// <summary>The second game's: nonzero plays the effect's VOC file.</summary>
            public int Digital;

            public int Priority;
        }

        public readonly List<Effect> Effects = new List<Effect>();

        public static int EntrySize(UWGame game) => game == UWGame.Uw1 ? Uw1EntrySize : Uw2EntrySize;

        /// <summary>The file's bytes; the count byte decides, a short file gives the effects it holds.</summary>
        public UWSoundsDat(byte[] file, UWGame game)
        {
            if (file.Length < 1)
                return;

            int size = EntrySize(game);

            for (int at = 0; at < file[0] && 1 + ((at + 1) * size) <= file.Length; at++)
            {
                int entryStart = 1 + (at * size);

                Effects.Add(new Effect
                {
                    Patch = file[entryStart],
                    Note = file[entryStart + 1],
                    Volume = file[entryStart + 2],
                    Length = (file[entryStart + 3] << 8) | file[entryStart + 4],
                    Digital = game == UWGame.Uw1 ? 0 : file[entryStart + 5],
                    Priority = game == UWGame.Uw1 ? 0 : file[entryStart + 6] + (file[entryStart + 7] * PriorityHighFactor)
                });
            }
        }

        /// <summary>The second game's VOC of an effect, without the folder: "UW00", "SP05".</summary>
        public static string Uw2VocName(int effect)
        {
            return effect >= FirstUwVocEffect ? "UW" + (effect - FirstUwVocEffect).ToString("00") : "SP" + effect.ToString("00");
        }

        /// <summary>A theme's music file, without the folder and ".XMI": the octal number behind each
        /// game's prefix for the device - the first game "UW" (MT-32 and General MIDI) or "AW" (AdLib), the
        /// second "UWR" (Roland) or "UWA".</summary>
        public static string MusicName(UWGame game, int theme, bool roland)
        {
            string number = new StringBuilder().Append((char)('0' + (theme >> 3))).Append((char)('0' + (theme & 7))).ToString();

            return MusicPrefix(game, roland) + number;
        }

        /// <summary>The music files' prefix: the first game's UW (MT-32) and AW (AdLib), the second's UWR and UWA
        /// (uw2 sound/SOUND.C load_new_music).</summary>
        public static string MusicPrefix(UWGame game, bool roland)
        {
            if (game == UWGame.Uw1)
                return roland ? "UW" : "AW";

            return roland ? "UWR" : "UWA";
        }
    }
}
