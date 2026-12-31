#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Writes a savegame slot from a snapshot of the game. The host (UWSavegameWriter) reads the camera position and the
    /// components into a Snapshot; everything that touches files lives here.
    ///
    /// WHAT GOES IN
    ///
    ///   DESC           the typed-in name, raw ASCII text
    ///   PLAYER.DAT     the session's record (the character with all his numbers, quest flags, game variables, story
    ///                  flags, runes, shelf, clock, spells) with the sound switches, the kin alarm, position, heading, level and the inventory including contents
    ///   LEV.ARK        the levels (tiles and objects), map notes and automap
    ///   BGLOBALS.DAT   the memory of the conversations
    ///
    /// INTO AN EMPTY SLOT the loaded savegame is copied first and then overwritten - the same base as
    /// when saving into its own slot. A NEWLY CREATED CHARACTER has no savegame: then LEV.ARK from the
    /// data folder and the PLAYER.DAT from character creation are the base, and the slot becomes the
    /// loaded state.
    ///
    /// BACKUPS: the first write into a slot creates .bak copies. The slots are the original game's
    /// savegames.
    ///
    /// The writing itself is UWSaveCodec.Save, on the session (the save's entry is UWSessionSave.Write); this class keeps
    /// the first game's Snapshot and the description's encoding.
    /// </summary>
    public static class UWSavegameStore
    {
        public const int MaxDescriptionLength = 30;

        /// <summary>A folder name of a save: SAVE and what follows (SAVE1 to SAVE4, SAVE0, the names
        /// MoveSaveFolders gives a slot it could not put in its place). No folder of the image starts so.</summary>
        public static bool IsSaveFolderName(string name)
        {
            return !string.IsNullOrEmpty(name) && name.StartsWith("SAVE", System.StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// THE SAVES OUT OF A FOLDER THAT IS MADE AGAIN: a game started without an installation of its own would put its saves
        /// into the extraction cache (GameData/UW2, or GameData/UW2-mods with packages), and the next extraction or package copy
        /// deletes the whole folder. Moves every save folder (IsSaveFolderName) of from into to, nothing overwritten: a slot
        /// already there keeps its place and the moved one gets the name SAVEn-moved, SAVEn-moved2 and so on. Both
        /// folders lie on one drive (the user folder's, or the cache's own). Returns the names moved, as
        /// "SAVE1" or "SAVE1 -> SAVE1-moved".
        /// </summary>
        public static List<string> MoveSaveFolders(string from, string to)
        {
            List<string> moved = new List<string>();

            if (string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to) || !System.IO.Directory.Exists(from))
                return moved;

            foreach (string folder in System.IO.Directory.GetDirectories(from))
            {
                string name = System.IO.Path.GetFileName(folder);

                if (!IsSaveFolderName(name))
                    continue;

                System.IO.Directory.CreateDirectory(to);

                string target = System.IO.Path.Combine(to, name);
                string shown = name;

                for (int attempt = 1; System.IO.Directory.Exists(target) || System.IO.File.Exists(target); attempt++)
                {
                    shown = name + "-moved" + (attempt > 1 ? attempt.ToString() : string.Empty);
                    target = System.IO.Path.Combine(to, shown);
                }

                System.IO.Directory.Move(folder, target);
                moved.Add(shown == name ? name : name + " -> " + shown);
            }

            return moved;
        }

        /// <summary>Everything the host collects before writing.</summary>
        public sealed class Snapshot
        {
            /// <summary>Zero-based index of the level the character is on.</summary>
            public int LevelIndex;

            /// <summary>Tile in the upper byte, position within the tile (0-255) in the lower one.</summary>
            public int PositionX;

            public int PositionY;

            /// <summary>Eighths of a zpos step, from the floor below the character.</summary>
            public int PositionZ;

            /// <summary>Full circle in 16 bits, 0 north, clockwise.</summary>
            public int Heading;

            public bool SoundEnabled;

            public bool MusicEnabled;
        }

        /// <summary>As in the original: printable ASCII only, at most thirty characters, no
        /// terminator - plus the Latin-1 letters a language's save
        /// name may hold (UWLevel.IsLatin1Letter; the German umlauts and sharp s), as their byte. The
        /// original has no glyph for them (its fonts end at 0x7E) and shows such a name differently;
        /// an English name is written as in the original.</summary>
        public static byte[] EncodeDescription(string description)
        {
            List<byte> result = new List<byte>();

            if (!string.IsNullOrEmpty(description))
            {
                foreach (char letter in description)
                {
                    if (result.Count >= MaxDescriptionLength)
                        break;

                    if ((letter >= 0x20 && letter <= 0x7E) || UWLevel.IsLatin1Letter(letter))
                        result.Add((byte)letter);
                }
            }

            return result.ToArray();
        }
    }
}
