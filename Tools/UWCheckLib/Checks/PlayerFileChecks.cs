using System.IO;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// A SAVE GAME'S PLAYER.DAT OF EITHER GAME: UWPlayerFile
    /// reads and writes it back byte for byte. The second game's (--uw2-saves, an UNDEROM2 folder of saves the DOS game
    /// wrote) are held to what the game writes: the key the name's first letter xor 0xAA, the length
    /// 1 + 0x37D + 2 + 0x5B + 8 x the count word (UE FORMATS.md "PLAYER.DAT"), the inventory's objects
    /// within the saved ones, the position on the map. Nothing of the saves is pinned or copied: they
    /// are the player's. The key's rule is held for the DOS game's saves; the first game's saves an older
    /// version of this port wrote carry its old fixed key 0x2A until they are saved again (the port keys
    /// by the name as DOS does, UWPlayerFile.KeyFromName), reported, not held.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckPlayerFiles(CheckContext context)
        {
            Check.Group("A save game's PLAYER.DAT of either game (UW2 plan, phase 1 step 3)");

            // Each cipher is its own inverse, a block shorter than two bytes left as it is (the second game's).
            byte[] data = new byte[UWPlayerFile.Uw2RecordSize + 1];

            new System.Random(3).NextBytes(data);

            string bad = string.Empty;

            foreach (UWGame game in new[] { UWGame.Uw1, UWGame.Uw2 })
            {
                byte[] once = UWPlayerFile.Cipher(data, 0x5A, game);

                if (SameBytes(once, data) || !SameBytes(UWPlayerFile.Cipher(once, 0x5A, game), data))
                    bad += game + " ";
            }

            Check.Str("player file: each game's cipher changes the bytes and is its own inverse", bad, string.Empty);
            // Eleven whole blocks and one byte: that byte stays as it is.
            byte[] oneOver = new byte[(11 * UWPlayerFile.CipherBlock) + 1];

            System.Array.Copy(data, oneOver, oneOver.Length);
            Check.Bool("player file: the second game's cipher leaves a last block of one byte as it is",
                UWPlayerFile.Cipher(oneOver, 0x5A, UWGame.Uw2)[oneOver.Length - 1] == oneOver[oneOver.Length - 1], true);

            if (context.SavesPath != null && Directory.Exists(context.SavesPath))
            {
                foreach (string save in Directory.GetDirectories(context.SavesPath, "SAVE?"))
                    CheckPlayerFile(Path.Combine(save, "PLAYER.DAT"), UWGame.Uw1, "UW1 " + Path.GetFileName(save));
            }

            if (context.Uw2SavesPath == null)
            {
                Check.Pass("player file: UW2", "no --uw2-saves folder given: the second game's saves are skipped");

                return;
            }

            foreach (string save in Directory.GetDirectories(context.Uw2SavesPath, "SAVE?"))
                CheckPlayerFile(Path.Combine(save, "PLAYER.DAT"), UWGame.Uw2, "UW2 " + Path.GetFileName(save));
        }

        private static void CheckPlayerFile(string path, UWGame game, string label)
        {
            if (!File.Exists(path))
                return;

            byte[] fileBytes = File.ReadAllBytes(path);
            UWPlayerFile file = UWPlayerFile.Read(fileBytes, game);

            // DATA's PLAYER.DAT is the plain template, not a save (UWPlayerRecordUw1.IsPlainTemplate).
            if (file == null || UWPlayerRecordUw1.IsPlainTemplate(fileBytes))
                return;

            int expected = 1 + UWPlayerFile.RecordSize(game) + 2 + UWPlayerFile.WorkspaceHeaderSize + (UWPlayerFile.SavedObjectSize * file.CountWord);
            bool inventory = file.InventoryHead <= file.SavedObjectCount;

            for (int slot = 0; slot < UWPlayerFile.UsedSlotCount; slot++)
                inventory &= file.Slot(slot) <= file.SavedObjectCount;

            Check.Str("player file: " + label + " length by the count word, read and written back",
                (fileBytes.Length == expected) + " " + SameBytes(file.ToBytes(), fileBytes), "True True");

            if (game == UWGame.Uw2)
                Check.Bool("player file: " + label + " key the name's first letter xor 0xAA, as DOS writes it", file.KeyFitsName, true);
            else
                Check.Pass("player file: " + label + " key", file.KeyFitsName ? "the DOS game's (from the name)" : "this port's 0x" + file.Key.ToString("X2"));
            Check.Bool("player file: " + label + " inventory head and slots name saved objects", inventory, true);

            // The shared head to 0x5D: the position (0x54, 0x56, the tile in the high byte) and the level (0x5C).
            int tileX = UWBinary.ReadU16(file.Record, 0x54) >> 8;
            int tileY = UWBinary.ReadU16(file.Record, 0x56) >> 8;
            int level = UWBinary.ReadU16(file.Record, 0x5C);
            int levels = game == UWGame.Uw1 ? UWLevArkFile.Uw1.LevelCount : UWLevArkFile.Uw2.LevelCount;

            Check.Bool("player file: " + label + " position on the map and level within the game's",
                tileX < 64 && tileY < 64 && level >= 1 && level <= levels, true);
        }
    }
}
