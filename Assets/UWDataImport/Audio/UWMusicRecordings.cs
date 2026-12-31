#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport.UWData;

namespace UWDataImport.Audio
{
    /// <summary>
    /// MUSIC FROM RECORDINGS: recordings the
    /// player supplies, one file per piece, played in place of the synthesizer when present. A
    /// piece without a recording plays on the music device as before, so a folder may hold only
    /// some of them.
    ///
    /// A FOLDER PER GAME: Music in the game's
    /// folder beside settings.json (UWGameFolder), UW1/Music, and UW2/Music for Ultima Underworld
    /// II (Docs/UW2-PLAN.md - its pieces are named UWRnn, so the game's own names stay apart
    /// as well).
    ///
    /// THE NAMES are the numbers of the game's own pieces, two octal digits as in the game's SOUND
    /// folder: 01.ogg is UW01.XMI, the introduction, 15.ogg is UW15.XMI, Maps and Legends
    /// (UWMusicSelector lists the themes). No prefix: the game's folder already says which game.
    /// The case of the extension does not matter, on Linux either. Ogg Vorbis and WAV, the two formats Unity reads at run time on every platform the
    /// port runs on; with both present, Ogg wins.
    ///
    /// Engine-free: the folder comes from the host (UWAudioService.RecordingFolder), the playing is
    /// Unity's (UWMusicRecordingPlayer).
    /// </summary>
    public static class UWMusicRecordings
    {
        /// <summary>The recordings' folder in the game's folder (UWGameFolder).</summary>
        public const string FolderName = "Music";

        /// <summary>The formats, in the order they are preferred.</summary>
        public static readonly string[] Extensions = { ".ogg", ".wav" };

        /// <summary>The name a recording of a piece carries, without its extension: the piece's file
        /// number (UWMusicSelector.GetFileNumber), "01" for UW01.XMI.</summary>
        public static string BaseName(string number)
        {
            return number;
        }

        /// <summary>
        /// A PIECE A MOD CHANGED: true where the game files the mods changed
        /// (UWModGameFiles.Changed, '/'-separated) hold either of the piece's files, the MT-32 or the AdLib version
        /// (UWSoundsDat.MusicName: SOUND/UWnn.XMI and AWnn.XMI in the first game, UWRnn and UWAnn in the second). Such a
        /// piece plays on the device, which reads the changed file; a recording is of the original's piece.
        /// </summary>
        public static bool IsChangedByMods(IEnumerable<string> changed, UWGame game, string number)
        {
            if (changed == null || string.IsNullOrEmpty(number))
                return false;

            string roland = "SOUND/" + UWSoundsDat.MusicPrefix(game, true) + number + ".XMI";
            string adlib = "SOUND/" + UWSoundsDat.MusicPrefix(game, false) + number + ".XMI";

            foreach (string path in changed)
            {
                if (string.Equals(path, roland, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(path, adlib, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        /// <summary>The recording of a piece in a folder, null when there is none (or no folder).</summary>
        public static string? Find(string folder, string number)
        {
            if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(number) || !Directory.Exists(folder))
                return null;

            string baseName = BaseName(number);
            string[] files = Files(folder);

            foreach (string extension in Extensions)
            {
                foreach (string file in files)
                {
                    if (string.Equals(Path.GetFileName(file), baseName + extension, StringComparison.OrdinalIgnoreCase))
                        return file;
                }
            }

            return null;
        }

        /// <summary>How many of the pieces have a recording in the folder - each piece counted once,
        /// whatever its formats.</summary>
        public static int Count(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                return 0;

            bool[] found = new bool[64];
            int count = 0;

            foreach (string file in Files(folder))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                string extension = Path.GetExtension(file);

                if (name.Length != 2
                    || Array.FindIndex(Extensions, known => string.Equals(known, extension, StringComparison.OrdinalIgnoreCase)) < 0)
                    continue;

                int high = name[0] - '0';
                int low = name[1] - '0';

                if (high < 0 || high > 7 || low < 0 || low > 7 || found[(high << 3) | low])
                    continue;

                found[(high << 3) | low] = true;
                count++;
            }

            return count;
        }

        private static string[] Files(string folder)
        {
            try
            {
                return Directory.GetFiles(folder);
            }
            catch (Exception)
            {
                return new string[0];
            }
        }
    }
}
