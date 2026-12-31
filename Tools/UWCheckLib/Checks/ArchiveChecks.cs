using System.Collections.Generic;
using System.IO;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE ARCHIVES OF BOTH GAMES: UWArk
    /// reads and writes each game's layout, and UWLzss encodes as the original did.
    ///
    /// - The compression on its own: encoded and decoded again gives the data back, for an empty
    ///   input, a byte, runs and a pseudo-random block.
    /// - A read and a write give every shipped archive back byte for byte: the first game's LEV.ARK
    ///   and CNV.ARK, the save games' LEV.ARK, the second game's LEV.ARK, CNV.ARK, BYT.ARK, SCD.ARK.
    /// - The encoder gives every shipped compressed stream of the second game back byte for byte.
    /// - Every block of the second game's archives written again through the writer (compression,
    ///   flags, room) gives the shipped file back: the original's rules reproduced, not only its bytes.
    ///   The first game's archives and saves too: a block
    ///   written again with its own bytes keeps its place, before its LEV.ARK goes through the writer.
    /// - A grown block with the room flag gets its length plus 15%, a shrunk one keeps its room, a
    ///   block that compresses to no gain is stored plain.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckArchives(CheckContext context)
        {
            Check.Group("The archives of both games (UW2 plan, phase 1 step 1)");

            CheckLzssRoundTrips();
            CheckArchiveRules();

            if (context.DataPath != null)
            {
                foreach (string name in new[] { "LEV.ARK", "CNV.ARK" })
                    CheckArchiveRoundTrip("UW1 " + name, Path.Combine(context.DataPath, name), UWArk.LayoutEnum.Uw1, true);
            }

            if (context.SavesPath != null && Directory.Exists(context.SavesPath))
            {
                foreach (string save in Directory.GetDirectories(context.SavesPath, "SAVE?"))
                {
                    string file = Path.Combine(save, "LEV.ARK");

                    if (File.Exists(file))
                        CheckArchiveRoundTrip("UW1 " + Path.GetFileName(save) + " LEV.ARK", file, UWArk.LayoutEnum.Uw1, true);
                }
            }

            if (context.Uw2DataPath != null)
            {
                foreach (string name in new[] { "LEV.ARK", "CNV.ARK", "BYT.ARK", "SCD.ARK" })
                    CheckArchiveRoundTrip("UW2 " + name, Path.Combine(context.Uw2DataPath, name), UWArk.LayoutEnum.Uw2, true);
            }

            // The second game's saves written by DOS's put_arc itself (--uw2-saves; phase 1 step 4): its room
            // and its order, reproduced by the writer.
            if (context.Uw2SavesPath != null && Directory.Exists(context.Uw2SavesPath))
            {
                foreach (string save in Directory.GetDirectories(context.Uw2SavesPath, "SAVE?"))
                {
                    foreach (string name in new[] { "LEV.ARK", "SCD.ARK" })
                        CheckArchiveRoundTrip("UW2 " + Path.GetFileName(save) + " " + name, Path.Combine(save, name), UWArk.LayoutEnum.Uw2, true);
                }
            }
        }

        /// <summary>Encoded and decoded again, the data comes back.</summary>
        private static void CheckLzssRoundTrips()
        {
            System.Random random = new System.Random(1);
            byte[] noise = new byte[20000];

            // Bytes from a small alphabet, so matches of every length occur.
            for (int at = 0; at < noise.Length; at++)
                noise[at] = (byte)(random.Next(6) * 37);

            byte[] run = new byte[5000];

            for (int at = 0; at < run.Length; at++)
                run[at] = (byte)(at % 7 == 0 ? 0x20 : 0x41);

            string bad = string.Empty;

            foreach (byte[] data in new[] { new byte[0], new byte[] { 0x55 }, new byte[18], run, noise })
            {
                byte[] stream = UWLzss.Encode(data);
                byte[] back = UWLzss.Decode(stream, 0, stream.Length, data.Length);

                if (!SameBytes(back, data))
                    bad += data.Length + " ";
            }

            Check.Str("lzss: encoded and decoded again (0, 1, 18 zeros, 5000 of runs, 20000 of noise)", bad, string.Empty);
            Check.Bool("lzss: a run compresses, and the stream starts with the ring's spaces in mind (18 spaces: one reference)",
                UWLzss.Encode(run).Length < run.Length / 4 && UWLzss.Encode(System.Text.Encoding.ASCII.GetBytes(new string(' ', 18))).Length == 3, true);
        }

        /// <summary>The writer's rules (put_arc): room kept, room grown, plain where compression gains nothing.</summary>
        private static void CheckArchiveRules()
        {
            UWArk ark = UWArk.Create(UWArk.LayoutEnum.Uw2, 3);
            byte[] run = new byte[1000];

            for (int at = 0; at < run.Length; at++)
                run[at] = (byte)(at & 3);

            // A new block with room: compressed, its stored length plus 15%.
            ark.WriteBlock(0, run, UWArk.CompressFlag | UWArk.RoomFlag);

            int stored = ark.StoredLength(0);

            Check.Str("ark: a new block with room is compressed and gets 15% beyond its length",
                ark.IsCompressed(0) + " " + (ark.RoomOf(0) == stored + (15 * stored / 100)), "True True");

            // Smaller again: it keeps its room.
            int room = ark.RoomOf(0);

            ark.WriteBlock(0, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
            Check.Str("ark: a smaller block keeps its room and is stored plain (no gain from compressing 8 bytes)",
                (ark.RoomOf(0) == room) + " " + ark.IsCompressed(0) + " " + ark.StoredLength(0), "True False 8");

            // Without the room flag a block of another length gets exactly its own.
            ark.WriteBlock(1, new byte[] { 9, 9 }, UWArk.CompressFlag);
            ark.WriteBlock(1, new byte[] { 1, 2, 3 });
            Check.Str("ark: without room a block of another length gets exactly its length", ark.RoomOf(1) + " " + ark.StoredLength(1), "3 3");

            // Read back from the bytes written: the same blocks, block 2 absent.
            UWArk back = UWArk.Read(ark.ToBytes(), UWArk.LayoutEnum.Uw2);

            Check.Bool("ark: written and read back, the blocks are the same and the absent one absent",
                SameBytes(back.ReadBlock(0), new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }) && SameBytes(back.ReadBlock(1), new byte[] { 1, 2, 3 })
                && !back.IsPresent(2) && back.RoomOf(0) == room, true);

            // Outgrowing its room, block 0 moves to the file's end, as put_arc appends it.
            byte[] before = ark.ToBytes();

            // Random bytes do not compress: stored plain, longer than the room.
            byte[] big = new byte[room + 50];

            new System.Random(2).NextBytes(big);
            ark.WriteBlock(0, big);

            byte[] after = ark.ToBytes();

            Check.Str("ark: a block that outgrows its room goes to the file's end (block 0 before block 1, then after)",
                (System.BitConverter.ToUInt32(before, 6) < System.BitConverter.ToUInt32(before, 10)) + " "
                + (System.BitConverter.ToUInt32(after, 6) > System.BitConverter.ToUInt32(after, 10)), "True True");

            UWArk first = UWArk.Create(UWArk.LayoutEnum.Uw1, 2);

            first.WriteBlock(1, new byte[] { 7, 8, 9 });

            byte[] firstBytes = first.ToBytes();

            Check.Str("ark: the first game's layout (count, offsets, then the blocks plain)", System.BitConverter.ToString(firstBytes), "02-00-00-00-00-00-0A-00-00-00-07-08-09");

            // The first game's rules (put_arc, uw1 sys/ARC.C:89): the same length in place, another length to the end;
            // a block taken away (ours, UWArk.RemoveBlock) has offset 0 and comes back as a new one at the end.
            UWArk three = UWArk.Create(UWArk.LayoutEnum.Uw1, 3);

            three.WriteBlock(0, new byte[] { 1, 1 });
            three.WriteBlock(1, new byte[] { 2, 2 });
            three.WriteBlock(2, new byte[] { 3, 3 });
            three = UWArk.Read(three.ToBytes(), UWArk.LayoutEnum.Uw1);
            three.WriteBlock(1, new byte[] { 5, 5 });
            Check.Str("ark: the first game's block of the same length is written in place",
                System.BitConverter.ToString(three.ToBytes()), "03-00-0E-00-00-00-10-00-00-00-12-00-00-00-01-01-05-05-03-03");
            three.WriteBlock(0, new byte[] { 6, 6, 6 });
            Check.Str("ark: ... one of another length goes to the file's end and the others move up",
                System.BitConverter.ToString(three.ToBytes()), "03-00-12-00-00-00-0E-00-00-00-10-00-00-00-05-05-03-03-06-06-06");
            three.RemoveBlock(1);
            Check.Str("ark: ... one taken away has offset 0 and is not there",
                System.BitConverter.ToString(three.ToBytes()) + " " + three.IsPresent(1) + " " + three.ReadBlock(1).Length,
                "03-00-10-00-00-00-00-00-00-00-0E-00-00-00-03-03-06-06-06 False 0");
            three = UWArk.Read(three.ToBytes(), UWArk.LayoutEnum.Uw1);
            three.WriteBlock(1, new byte[] { 7 });
            Check.Str("ark: ... and written again it is a new block at the end",
                System.BitConverter.ToString(three.ToBytes()), "03-00-10-00-00-00-13-00-00-00-0E-00-00-00-03-03-06-06-06-07");
        }

        /// <summary>A read and a write give the file back; for the second game also the encoder and the writer.</summary>
        private static void CheckArchiveRoundTrip(string label, string path, UWArk.LayoutEnum layout, bool rewrite)
        {
            if (!File.Exists(path))
                return;

            byte[] file = File.ReadAllBytes(path);
            UWArk ark = UWArk.Read(file, layout);

            Check.Bool("ark: " + label + " read and written gives the file back (" + ark.BlockCount + " blocks)", SameBytes(ark.ToBytes(), file), true);

            if (!rewrite)
                return;

            int streams = 0;
            List<int> other = new List<int>();

            for (int block = 0; block < ark.BlockCount; block++)
            {
                byte[] stream = ark.StoredStream(block);

                if (stream == null)
                    continue;

                streams++;

                if (!SameBytes(UWLzss.Encode(ark.ReadBlock(block)), stream))
                    other.Add(block);
            }

            Check.Str("ark: " + label + "'s " + streams + " compressed streams encoded again as shipped", string.Join(" ", other), string.Empty);

            UWArk rewritten = UWArk.Read(file, layout);

            for (int block = 0; block < rewritten.BlockCount; block++)
            {
                if (rewritten.IsPresent(block))
                    rewritten.WriteBlock(block, rewritten.ReadBlock(block));
            }

            Check.Bool("ark: " + label + " with every block written again (compression, flags, room) gives the file back",
                SameBytes(rewritten.ToBytes(), file), true);
        }
    }
}
