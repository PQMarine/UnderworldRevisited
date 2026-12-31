using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE EDITOR'S PACKAGES (.uwmod, the Underworld Editor's mod format 2): the
    /// delta (COPY, ADD, BLOCK over a second-game archive, and what it refuses), the start square moved by a
    /// delta on the player's own program, and the game files with packages applied to a made-up extraction - a
    /// good one, a conflicting one, one for another release, one with a forbidden path, one with a damaged delta.
    /// The deltas are made here with the simplest encoder (the common start and end copied, the middle added).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckModGameFiles(DataImport data)
        {
            Check.Group("Mods: the editor's packages (UWModDelta, UWModGameFiles)");

            // The delta itself.
            byte[] original = Encoding.ASCII.GetBytes("The quick brown fox jumps over the lazy dog.");
            byte[] edited = Encoding.ASCII.GetBytes("The quick red fox leaps over the lazy dog!");

            Check.Str("delta: copy, add, copy gives the edited file", Encoding.ASCII.GetString(UWModDelta.Apply(original, TestDelta(original, edited))),
                Encoding.ASCII.GetString(edited));
            Check.Str("delta: refused for an original of another length", DeltaError(new byte[10], TestDelta(original, edited)),
                "made from a file of 44 bytes, not 10");

            byte[] cut = TestDelta(original, edited);

            Array.Resize(ref cut, cut.Length - 3);
            Check.Str("delta: refused where it ends early", DeltaError(original, cut), "the delta ends early");

            List<byte> outside = new List<byte>(Encoding.ASCII.GetBytes("UWD2"));

            Varint(outside, (ulong)original.Length);
            Varint(outside, 4);
            outside.Add(0x01);
            Varint(outside, Zigzag(original.Length - 2));
            Varint(outside, 4);
            outside.Add(0x00);
            Check.Str("delta: refused where it copies from outside the original", DeltaError(original, outside.ToArray()), "copies from outside the original");

            // BLOCK: a second-game archive of a plain block and a packed one; the packed one changed.
            byte[] block0 = Encoding.ASCII.GetBytes("plain block, left as it is");
            byte[] block1 = new byte[600];

            for (int at = 0; at < block1.Length; at++)
                block1[at] = (byte)("ABCDEFGH"[(at / 7) % 8]);

            byte[] block1Edited = (byte[])block1.Clone();

            block1Edited[300] = (byte)'z';
            block1Edited[301] = (byte)'z';

            byte[] archive = TestArchive(block0, block1, out int header);
            byte[] archiveEdited = TestArchive(block0, block1Edited, out _);
            List<byte> blockDelta = new List<byte>(Encoding.ASCII.GetBytes("UWD2"));

            Varint(blockDelta, (ulong)archive.Length);
            Varint(blockDelta, (ulong)archiveEdited.Length);
            // The header changed (block 1's stored length), the plain block copied, block 1 by a nested delta.
            blockDelta.Add(0x02);
            Varint(blockDelta, (ulong)header);
            blockDelta.AddRange(new ArraySegment<byte>(archiveEdited, 0, header));
            blockDelta.Add(0x01);
            Varint(blockDelta, Zigzag(header));
            Varint(blockDelta, (ulong)block0.Length);
            blockDelta.Add(0x03);
            Varint(blockDelta, 1);
            blockDelta.Add(0x01);
            blockDelta.AddRange(TestDelta(block1, block1Edited, true));
            blockDelta.Add(0x00);

            byte[] blockResult = null;
            string blockError = null;

            try
            {
                blockResult = UWModDelta.Apply(archive, blockDelta.ToArray());
            }
            catch (InvalidDataException error)
            {
                blockError = error.Message;
            }

            Check.Str("delta: BLOCK unpacks a second-game block, changes it and packs it again",
                blockError ?? (UWModGameFiles.Sha256(blockResult) == UWModGameFiles.Sha256(archiveEdited)).ToString(), "True");

            // The start square moved by a delta on the player's own program.
            string programPath = data != null ? Path.Combine(Path.GetDirectoryName(data.GameData.DataPath.TrimEnd('\\', '/')), "UW.EXE") : null;

            if (programPath != null && File.Exists(programPath))
            {
                byte[] program = File.ReadAllBytes(programPath);
                byte[] moved = (byte[])program.Clone();
                int found = -1;

                for (int at = 0; at + 13 <= moved.Length && found < 0; at++)
                {
                    if (moved[at] == 0x6A && moved[at + 1] == 0x01 && moved[at + 2] == 0x6A && moved[at + 4] == 0x6A
                        && moved[at + 6] == 0x9A && moved[at + 7] == 0xD1 && moved[at + 8] == 0x06 && moved[at + 9] == 0x48
                        && moved[at + 10] == 0x00)
                        found = at;
                }

                if (found >= 0)
                {
                    moved[found + 3] = 33;
                    moved[found + 5] = 7;
                }

                UWStartSquare.TryRead(UWModDelta.Apply(program, TestDelta(program, moved)), out int x, out int y);
                Check.Str("start square: a delta on the player's UW.EXE moves it (as the editor's Mark as start)", x + "," + y, "7,33");
            }
            else
                Check.Fail("start square from a delta", "no UW.EXE beside the data");

            // A save's record of its mods against the ones in force (UWModSaveRecord).
            List<UWModSaveRecord.Package> saved = UWModSaveRecord.Parse(new[]
            {
                UWModSaveRecord.Line("my.uw1.mod", "1.0.0", "My UW1 mod"), UWModSaveRecord.Line("a.kept", "2", "Kept"), "broken line"
            });
            List<UWModSaveRecord.Package> now = UWModSaveRecord.Parse(new[]
            {
                UWModSaveRecord.Line("a.kept", "2", "Kept"), UWModSaveRecord.Line("my.uw1.mod", "1.1.0", "My UW1 mod"),
                UWModSaveRecord.Line("Conversation test.mod", "1.0.0", "Conversation\ttest")
            });
            bool differs = UWModSaveRecord.Compare(saved, now, out List<UWModSaveRecord.Package> missing, out List<UWModSaveRecord.Package> added);

            Check.Str("save's mods: another version is missing and new, an id with spaces kept, a broken line left out",
                differs + " | " + string.Join(", ", missing.ConvertAll(package => package.Shown)) + " | " + string.Join(", ", added.ConvertAll(package => package.Shown))
                + " | " + UWModSaveRecord.Compare(saved, saved, out _, out _),
                "True | My UW1 mod 1.0.0 | My UW1 mod 1.1.0, Conversation test 1.0.0 | False");

            // A piece a mod changed plays on the device, not from the recording.
            List<string> music = new List<string> { "DATA/LEV.ARK", "SOUND/AW06.XMI", "sound/uw01.xmi" };

            Check.Str("music: a piece whose AW or UW file a mod changed, by its number; the second game's UWR/UWA names",
                ModMusic(music, UWGame.Uw1, "01") + " " + ModMusic(music, UWGame.Uw1, "06") + " " + ModMusic(music, UWGame.Uw1, "02")
                + " " + ModMusic(null, UWGame.Uw1, "01") + " | " + ModMusic(music, UWGame.Uw2, "06")
                + " " + ModMusic(new List<string> { "SOUND/UWA06.XMI", "sound/uwr01.xmi" }, UWGame.Uw2, "06")
                + " " + ModMusic(new List<string> { "SOUND/UWA06.XMI", "sound/uwr01.xmi" }, UWGame.Uw2, "01"),
                "True True False False | False True True");

            // The game files: a made-up extraction and five packages.
            string root = Path.Combine(Path.GetTempPath(), "uwselfcheck-gamefiles-" + Guid.NewGuid().ToString("N"));

            try
            {
                string extraction = Path.Combine(root, "GameData", "UW1");
                string mods = Path.Combine(root, "Mods");
                byte[] level = Encoding.ASCII.GetBytes("LEVEL ARCHIVE: tiles, objects and the rest of the original world");
                byte[] levelEdited = Encoding.ASCII.GetBytes("LEVEL ARCHIVE: tiles, objects MOVED and the rest of the original world");
                byte[] objects = Encoding.ASCII.GetBytes("OBJECT TABLE of the original");
                byte[] speech = Encoding.ASCII.GetBytes("a speech of the mod's own");

                Directory.CreateDirectory(Path.Combine(extraction, "DATA"));
                Directory.CreateDirectory(Path.Combine(extraction, "SOUND"));
                Directory.CreateDirectory(mods);
                File.WriteAllBytes(Path.Combine(extraction, "UW.EXE"), Encoding.ASCII.GetBytes("program"));
                File.WriteAllBytes(Path.Combine(extraction, "DATA", "LEV.ARK"), level);
                File.WriteAllBytes(Path.Combine(extraction, "DATA", "OBJECTS.DAT"), objects);
                File.WriteAllText(Path.Combine(extraction, UWModGameFiles.ExtractionMarker), "image 123");

                byte[] other = Encoding.ASCII.GetBytes("OBJECT TABLE of another release");

                TestPackage(Path.Combine(mods, "a.uwmod"), "a.good", ("DATA/LEV.ARK", level, levelEdited, false), ("SOUND/05.VOC", null, speech, false));
                TestPackage(Path.Combine(mods, "b.uwmod"), "b.conflict", ("DATA/LEV.ARK", level, Encoding.ASCII.GetBytes("LEVEL ARCHIVE: something else"), false));
                TestPackage(Path.Combine(mods, "c.uwmod"), "c.release", ("DATA/OBJECTS.DAT", other, Encoding.ASCII.GetBytes("OBJECT TABLE changed"), false));
                TestPackage(Path.Combine(mods, "d.uwmod"), "d.path", ("UW.CFG", objects, objects, false));
                TestPackage(Path.Combine(mods, "e.uwmod"), "e.damaged", ("DATA/OBJECTS.DAT", objects, Encoding.ASCII.GetBytes("OBJECT TABLE damaged"), true));

                List<UWModCatalog.Entry> packages = new List<UWModCatalog.Entry>(UWModCatalog.Scan(mods).SetFor("uw1").Mods);
                string copy = extraction + "-mods";
                UWModGameFiles files = UWModGameFiles.Build(extraction, copy, packages, "uw1");
                string refused = string.Join(" | ", files.Refused);

                Check.Str("game files: the good package applied, its files listed, the copy read", string.Join(",", files.Applied) + " "
                    + string.Join(",", files.Changed) + " " + (files.Root == copy) + " " + (files.Problem ?? "-"), "a.good 1.0.0 DATA/LEV.ARK,SOUND/05.VOC True -");
                Check.Bool("game files: refused - the conflict, another release, a forbidden path, a damaged delta (" + files.Refused.Count + ")",
                    files.Refused.Count == 4 && refused.Contains("b.conflict: DATA/LEV.ARK was changed by a.good before")
                    && refused.Contains("c.release: DATA/OBJECTS.DAT is not the file the mod was made for")
                    && refused.Contains("d.path: UW.CFG: not a file a mod may change") && refused.Contains("e.damaged: deltas/DATA/OBJECTS.DAT.uwd is damaged"), true);
                Check.Str("game files: the copy holds the result, the added file and the untouched rest; the extraction stays as it was",
                    (UWModGameFiles.Sha256(File.ReadAllBytes(Path.Combine(copy, "DATA", "LEV.ARK"))) == UWModGameFiles.Sha256(levelEdited)) + " "
                    + File.Exists(Path.Combine(copy, "SOUND", "05.VOC")) + " " + File.Exists(Path.Combine(copy, "UW.EXE")) + " "
                    + (UWModGameFiles.Sha256(File.ReadAllBytes(Path.Combine(extraction, "DATA", "LEV.ARK"))) == UWModGameFiles.Sha256(level)) + " "
                    + File.Exists(Path.Combine(extraction, "SOUND", "05.VOC")), "True True True True False");

                File.WriteAllText(Path.Combine(copy, "kept.txt"), "made by the first build");
                UWModGameFiles.Build(extraction, copy, packages, "uw1");
                Check.Bool("game files: the same packages keep the copy", File.Exists(Path.Combine(copy, "kept.txt")), true);

                UWModGameFiles none = UWModGameFiles.Build(extraction, copy, packages.FindAll(entry => entry.Id != "a.good" && entry.Id != "b.conflict"), "uw1");

                Check.Str("game files: with none applied the extraction itself is read", (none.Root == extraction) + " " + none.Refused.Count, "True 3");

                TestPackage(Path.Combine(mods, "f.uwmod"), "f.adds", ("SOUND/05.VOC", null, speech, false));
                Directory.Delete(copy, true);

                UWModGameFiles twice = UWModGameFiles.Build(extraction, copy, new List<UWModCatalog.Entry>(UWModCatalog.Scan(mods).SetFor("uw1").Mods), "uw1");

                Check.Bool("game files: a file two packages add - the second is refused",
                    string.Join(" | ", twice.Refused).Contains("f.adds: SOUND/05.VOC was added by a.good before - " + UWModGameFiles.ConflictMark), true);

                // The Mods window's conflicts, from the order and the file lists alone (UWModCatalog.ConflictOf).
                UWModCatalog ordered = UWModCatalog.Scan(mods);
                UWModCatalog.Conflict b = ordered.ConflictOf("uw1", "b.conflict");
                UWModCatalog.Conflict f = ordered.ConflictOf("uw1", "f.adds");

                Check.Str("conflicts at once: the later package gives way, with the earlier one and the shared files",
                    (b == null ? "none" : b.With.Id + " " + string.Join(",", b.Files)) + " | " + (f == null ? "none" : f.With.Id + " " + string.Join(",", f.Files))
                    + " | " + (ordered.ConflictOf("uw1", "a.good") == null) + " " + (ordered.ConflictOf("uw1", "c.release") == null),
                    "a.good DATA/LEV.ARK | a.good SOUND/05.VOC | True True");
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (IOException)
                {
                }
            }
        }

        /// <summary>A package of format 2 with the given changes (path, original or null for an added file, result,
        /// whether to damage the delta after hashing it).</summary>
        private static void TestPackage(string zip, string id, params (string Path, byte[] Base, byte[] Target, bool Damaged)[] files)
        {
            StringBuilder json = new StringBuilder();

            json.Append("{ \"format\": 2, \"game\": \"uw1\", \"id\": \"").Append(id).Append("\", \"name\": \"").Append(id)
                .Append("\", \"version\": \"1.0.0\", \"authors\": [\"Test\"], \"files\": [");

            using (ZipArchive archive = ZipFile.Open(zip, ZipArchiveMode.Create))
            {
                for (int at = 0; at < files.Length; at++)
                {
                    (string Path, byte[] Base, byte[] Target, bool Damaged) file = files[at];
                    byte[] delta = TestDelta(file.Base ?? new byte[0], file.Target);
                    string deltaPath = "deltas/" + file.Path + ".uwd";
                    string deltaSha = UWModGameFiles.Sha256(delta);

                    if (file.Damaged)
                        delta[delta.Length - 2] ^= 0xFF;

                    using (Stream entry = archive.CreateEntry(deltaPath).Open())
                        entry.Write(delta, 0, delta.Length);

                    json.Append(at > 0 ? ", " : string.Empty).Append("{ \"path\": \"").Append(file.Path).Append("\", \"base\": ")
                        .Append(file.Base == null ? "null" : "{ \"sha256\": \"" + UWModGameFiles.Sha256(file.Base) + "\", \"size\": " + file.Base.Length + " }")
                        .Append(", \"target\": { \"sha256\": \"").Append(UWModGameFiles.Sha256(file.Target)).Append("\", \"size\": ").Append(file.Target.Length)
                        .Append(" }, \"delta\": { \"path\": \"").Append(deltaPath).Append("\", \"sha256\": \"").Append(deltaSha).Append("\" } }");
                }

                json.Append("] }");
                ZipText(archive, UWModManifest.FileName, json.ToString());
            }
        }

        /// <summary>The simplest delta: the common start and end copied, the middle added (nested: no header, for a BLOCK).</summary>
        private static byte[] TestDelta(byte[] original, byte[] edited, bool nested = false)
        {
            int start = 0;

            while (start < original.Length && start < edited.Length && original[start] == edited[start])
                start++;

            int end = 0;

            while (end < original.Length - start && end < edited.Length - start
                && original[original.Length - 1 - end] == edited[edited.Length - 1 - end])
                end++;

            List<byte> delta = new List<byte>();

            if (!nested)
            {
                delta.AddRange(Encoding.ASCII.GetBytes("UWD2"));
                Varint(delta, (ulong)original.Length);
                Varint(delta, (ulong)edited.Length);
            }

            if (start > 0)
            {
                delta.Add(0x01);
                Varint(delta, 0);
                Varint(delta, (ulong)start);
            }

            int middle = edited.Length - start - end;

            if (middle > 0)
            {
                delta.Add(0x02);
                Varint(delta, (ulong)middle);
                delta.AddRange(new ArraySegment<byte>(edited, start, middle));
            }

            if (end > 0)
            {
                delta.Add(0x01);
                Varint(delta, Zigzag(original.Length - end - start));
                Varint(delta, (ulong)end);
            }

            delta.Add(0x00);

            return delta.ToArray();
        }

        /// <summary>A second-game archive of two blocks: block 0 plain, block 1 packed (length prefix and LZSS).</summary>
        private static byte[] TestArchive(byte[] block0, byte[] block1, out int header)
        {
            byte[] stream = UWLzss.Encode(block1);
            byte[] stored1 = new byte[stream.Length + 4];

            BitConverter.GetBytes(block1.Length).CopyTo(stored1, 0);
            stream.CopyTo(stored1, 4);
            header = 6 + (16 * 2);

            byte[] archive = new byte[header + block0.Length + stored1.Length];

            archive[0] = 2;
            BitConverter.GetBytes(header).CopyTo(archive, 6);
            BitConverter.GetBytes(header + block0.Length).CopyTo(archive, 10);
            BitConverter.GetBytes(0).CopyTo(archive, 14);
            BitConverter.GetBytes(UWArk.CompressFlag | UWArk.CompressedFlag).CopyTo(archive, 18);
            BitConverter.GetBytes(block0.Length).CopyTo(archive, 22);
            BitConverter.GetBytes(stored1.Length).CopyTo(archive, 26);
            BitConverter.GetBytes(block0.Length).CopyTo(archive, 30);
            BitConverter.GetBytes(stored1.Length).CopyTo(archive, 34);
            block0.CopyTo(archive, header);
            stored1.CopyTo(archive, header + block0.Length);

            return archive;
        }

        private static string DeltaError(byte[] original, byte[] delta)
        {
            try
            {
                UWModDelta.Apply(original, delta);

                return "applied";
            }
            catch (InvalidDataException error)
            {
                return error.Message;
            }
        }

        private static ulong Zigzag(long value)
        {
            return ((ulong)value << 1) ^ (ulong)(value >> 63);
        }

        private static void Varint(List<byte> bytes, ulong value)
        {
            while (value >= 0x80)
            {
                bytes.Add((byte)(value | 0x80));
                value >>= 7;
            }

            bytes.Add((byte)value);
        }

        private static bool ModMusic(List<string> changed, UWGame game, string number)
        {
            return UWDataImport.Audio.UWMusicRecordings.IsChangedByMods(changed, game, number);
        }
    }
}
