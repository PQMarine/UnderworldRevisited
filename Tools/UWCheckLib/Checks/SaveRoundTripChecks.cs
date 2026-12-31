using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE SAVE ROUND TRIP: the level writer, given a level as loaded and the block it came
        /// from, must produce that block again byte for byte; the whole LEV.ARK written into a
        /// copy must equal the file read; PLAYER.DAT survives decrypt and encrypt; BGLOBALS.DAT
        /// survives load and serialise. Over the nine DATA levels always, and over every save
        /// folder under --saves when given. Every step that touches the data layer leans on it.
        /// </summary>
        private void CheckSaveRoundTrip(CheckContext context)
        {
            Check.Group("Save round trip (UWLevelWriter, UWPlayerFile, UWConversationGlobals)");

            CheckWorldRoundTrip(context.Data, context.DataPath, "DATA");

            byte[] template = File.ReadAllBytes(Path.Combine(context.DataPath, "PLAYER.DAT"));

            Check.Bool("round trip: DATA\\PLAYER.DAT is the plain template", UWPlayerRecordUw1.IsPlainTemplate(template), true);
            Check.Bool("round trip: the template through the record",
                SameBytes(UWPlayerRecordUw1.FromPlain(template).ToPlain(), template, out _), true);

            if (string.IsNullOrEmpty(context.SavesPath))
            {
                Check.Pass("round trip: saves", "none given (--saves <folder> checks every SAVE* in it)");

                return;
            }

            int saves = 0;

            foreach (string save in Directory.GetDirectories(context.SavesPath))
            {
                if (!File.Exists(Path.Combine(save, "LEV.ARK")) || !File.Exists(Path.Combine(save, "PLAYER.DAT")))
                    continue;

                string name = Path.GetFileName(save);
                DataImport data;

                // A backup folder may hold saves of the second game beside the first's.
                if (BitConverter.ToUInt16(File.ReadAllBytes(Path.Combine(save, "LEV.ARK")), 0) != Uw1ArkBlockCount)
                    continue;

                try
                {
                    data = new DataImport(context.DataPath, save, null, UWGameProfiles.Uw1);
                }
                catch (Exception exception)
                {
                    Check.Fail("round trip: " + name + " loads", exception.Message);

                    continue;
                }

                saves++;
                CheckWorldRoundTrip(data, save, name);

                byte[] raw = File.ReadAllBytes(Path.Combine(save, "PLAYER.DAT"));
                byte[] again = UWPlayerRecordUw1.Read(raw).ToBytes();

                Check.Bool("round trip: " + name + " PLAYER.DAT decrypt then encrypt", SameBytes(again, raw, out _), true);

                string globals = Path.Combine(save, "BGLOBALS.DAT");

                if (File.Exists(globals) && data.Session.ConversationMemory != null)
                {
                    byte[] file = File.ReadAllBytes(globals);
                    int first;
                    bool same = SameBytes(data.Session.ConversationMemory.Serialize(), file, out first);

                    if (same)
                        Check.Pass("round trip: " + name + " BGLOBALS.DAT serialises identically", file.Length + " bytes");
                    else
                        Check.Fail("round trip: " + name + " BGLOBALS.DAT serialises identically", "differs at " + first);
                }
            }

            Check.Bool("round trip: at least one save folder found under " + context.SavesPath, saves > 0, true);
        }

        /// <summary>How many blocks the first game's LEV.ARK has (nine levels, fifteen blocks each).</summary>
        private const int Uw1ArkBlockCount = 135;

        /// <summary>The nine level blocks through BuildBlock, then the whole file through
        /// UWSaveCodec.SaveWorld into a scratch copy of the folder.</summary>
        private void CheckWorldRoundTrip(DataImport data, string folder, string label)
        {
            byte[] ark = File.ReadAllBytes(Path.Combine(folder, "LEV.ARK"));
            int count = ark[0] | (ark[1] << 8);

            for (int level = 0; level < 9 && level < count; level++)
            {
                uint offset = BitConverter.ToUInt32(ark, 2 + (level * 4));
                string name = string.Format("round trip: {0} level {1} block through BuildBlock", label, level + 1);

                if (offset == 0 || offset + UWLevArkFile.Uw1.BlockSize > ark.Length || data.Session.World.Levels == null || data.Session.World.Levels.Count <= level)
                {
                    Check.Fail(name, "no block or no level");

                    continue;
                }

                byte[] original = new byte[UWLevArkFile.Uw1.BlockSize];

                Array.Copy(ark, (int)offset, original, 0, original.Length);

                Session.LevelWriter.Warnings.Clear();

                byte[] built = Session.LevelWriter.BuildBlock(data.Session.World.Levels[level], original);
                byte[] expected = (byte[])original.Clone();
                int repaired = RepairActiveList(expected, 0);
                int tidied = TidyLeakedCopies(expected, 0);
                int first = -1;

                if (built != null && SameBytes(built, expected, out first))
                    Check.Pass(name, "identical" + (repaired > 0 ? ", active list repaired by " + repaired : "")
                        + (tidied > 0 ? ", " + tidied + " leaked copy freed" : "")
                        + (Session.LevelWriter.Warnings.Count > 0 ? ", " + Session.LevelWriter.Warnings.Count + " warning(s)" : ""));
                else
                    Check.Fail(name, built == null ? "no block built" : DescribeDifference(built, expected, first));
            }

            // The whole file: UWSaveCodec.SaveWorld writes the loaded world over a copy of the folder.
            string scratch = Path.Combine(Path.GetTempPath(), "uwselfcheck-roundtrip", label);

            try
            {
                if (Directory.Exists(scratch))
                    Directory.Delete(scratch, true);

                Directory.CreateDirectory(scratch);
                File.Copy(Path.Combine(folder, "LEV.ARK"), Path.Combine(scratch, "LEV.ARK"));

                string name = "round trip: " + label + " LEV.ARK through UWSaveCodec.SaveWorld";

                if (!data.Session.SaveCodec.SaveWorld(scratch, null, -1))
                {
                    Check.Fail(name, "SaveWorld refused");
                }
                else
                {
                    byte[] written = File.ReadAllBytes(Path.Combine(scratch, "LEV.ARK"));
                    byte[] expected = (byte[])ark.Clone();
                    int first;

                    for (int level = 0; level < 9 && level < count; level++)
                    {
                        uint offset = BitConverter.ToUInt32(expected, 2 + (level * 4));

                        if (offset != 0 && offset + UWLevArkFile.Uw1.BlockSize <= expected.Length)
                        {
                            RepairActiveList(expected, (int)offset);
                            TidyLeakedCopies(expected, (int)offset);
                        }
                    }

                    if (SameBytes(written, expected, out first))
                        Check.Pass(name, ark.Length + " bytes identical");
                    else
                        Check.Fail(name, DescribeDifference(written, expected, first));
                }
            }
            finally
            {
                try
                {
                    if (Directory.Exists(scratch))
                        Directory.Delete(scratch, true);
                }
                catch
                {
                }
            }
        }

        /// <summary>
        /// What the writer must make of the leaked copy of a split stack (bug plan E2,
        /// UWLevelWriter.TidyLeakedObjectsApplied), worked out from the bytes alone: a slot neither
        /// reachable from the tiles nor on a free list, holding a stack of a kind that lies as a stack
        /// in the level too, goes onto the top of its free list, ascending. Returns how many.
        /// </summary>
        private static int TidyLeakedCopies(byte[] data, int block)
        {
            byte[] blockBytes = new byte[UWLevArkFile.Uw1.BlockSize];

            Array.Copy(data, block, blockBytes, 0, blockBytes.Length);

            HashSet<int> reach = new HashSet<int>();
            Stack<int> walk = new Stack<int>();

            for (int tile = 0; tile < UWLevArkLayout.TileCount; tile++)
            {
                int head = (int)(BitConverter.ToUInt32(blockBytes, tile * UWLevArkLayout.TileRecordSize)
                    >> UWLevArkLayout.TileFirstObjectShift);

                if (head != 0)
                    walk.Push(head);
            }

            while (walk.Count > 0)
            {
                int index = walk.Pop();

                if (index <= 0 || index >= UWLevArkLayout.ObjectCount || !reach.Add(index))
                    continue;

                int at = UWLevArkLayout.ObjectOffset(index);
                int word0 = BitConverter.ToUInt16(blockBytes, at);
                int next = BitConverter.ToUInt16(blockBytes, at + 4) >> 6;
                int special = BitConverter.ToUInt16(blockBytes, at + 6) >> 6;

                if (next != 0)
                    walk.Push(next);

                if ((word0 & 0x8000) == 0 && special != 0)
                    walk.Push(special);
            }

            List<int> mobileFree = UWLevArkCodec.ReadMobileFreeList(blockBytes, 0);
            List<int> staticFree = UWLevArkCodec.ReadStaticFreeList(blockBytes, 0);
            HashSet<int> stackKinds = new HashSet<int>();
            int freed = 0;

            foreach (int index in reach)
            {
                if (IsStackAt(blockBytes, index))
                    stackKinds.Add(BitConverter.ToUInt16(blockBytes, UWLevArkLayout.ObjectOffset(index)) & 0x1FF);
            }

            for (int index = UWLevArkLayout.FirstFreeMobileSlot; index < UWLevArkLayout.ObjectCount; index++)
            {
                if (reach.Contains(index) || mobileFree.Contains(index) || staticFree.Contains(index)
                    || !IsStackAt(blockBytes, index)
                    || !stackKinds.Contains(BitConverter.ToUInt16(blockBytes, UWLevArkLayout.ObjectOffset(index)) & 0x1FF))
                    continue;

                (UWLevArkLayout.IsMobileSlot(index) ? mobileFree : staticFree).Add(index);
                freed++;
            }

            if (freed == 0)
                return 0;

            UWLevArkCodec.WriteMobileFreeList(data, block, mobileFree);
            UWLevArkCodec.WriteStaticFreeList(data, block, staticFree);

            return freed;
        }

        /// <summary>The quantity bit and a count below 512 (a stack, not a special property).</summary>
        private static bool IsStackAt(byte[] block, int index)
        {
            int at = UWLevArkLayout.ObjectOffset(index);

            return (BitConverter.ToUInt16(block, at) & 0x8000) != 0 && (BitConverter.ToUInt16(block, at + 6) >> 6) < 512;
        }

        /// <summary>
        /// What the writer must make of a level block's list of active critters, worked out
        /// from the bytes alone: in the original's data the list holds exactly the creatures
        /// standing in a tile (UWLevelWriter.WriteActiveMobiles). Entries that hold none leave
        /// it (the last moving in), standing creatures it lacks are appended in tile order (creatures
        /// made during play). A non-creature in a mobile
        /// slot in a tile's list that is on the list is a thing in flight and stays where it is
        /// (UWMobileRecordCodec). Returns how many entries changed.
        /// </summary>
        private static int RepairActiveList(byte[] data, int block)
        {
            List<int> standing = new List<int>();
            List<int> inTiles = new List<int>();

            for (int tile = 0; tile < UWLevArkLayout.TileCount; tile++)
            {
                int index = (int)(BitConverter.ToUInt32(data, block + (tile * UWLevArkLayout.TileRecordSize))
                    >> UWLevArkLayout.TileFirstObjectShift);
                int guard = 0;

                while (index != 0 && index < UWLevArkLayout.ObjectCount && guard++ < UWLevArkLayout.ObjectCount)
                {
                    int at = block + UWLevArkLayout.MobileBase + (index < UWLevArkLayout.MobileCount
                        ? index * UWLevArkLayout.MobileRecordSize
                        : (UWLevArkLayout.MobileCount * UWLevArkLayout.MobileRecordSize)
                            + ((index - UWLevArkLayout.MobileCount) * UWLevArkLayout.StaticRecordSize));
                    int id = BitConverter.ToUInt16(data, at) & 0x1FF;

                    if (UWLevArkLayout.IsMobileSlot(index) && UWObjectIds.IsCreature(id) && !standing.Contains(index))
                        standing.Add(index);

                    if (UWLevArkLayout.IsMobileSlot(index) && id != 0 && !UWObjectIds.IsCreature(id))
                        inTiles.Add(index);

                    index = BitConverter.ToUInt16(data, at + 4) >> 6;
                }
            }

            List<int> list = UWLevArkCodec.ReadActiveMobiles(data, block);
            int changed = 0;

            foreach (int listed in new List<int>(list))
            {
                if (!standing.Contains(listed) && !inTiles.Contains(listed))
                {
                    UWLevArkCodec.RemoveActiveMobile(list, listed);
                    changed++;
                }
            }

            foreach (int index in standing)
            {
                if (!list.Contains(index))
                {
                    list.Add(index);
                    changed++;
                }
            }

            if (changed > 0)
                UWLevArkCodec.WriteActiveMobiles(data, block, list);

            return changed;
        }

        private static bool SameBytes(byte[] left, byte[] right, out int firstDifference)
        {
            firstDifference = -1;

            if (left == null || right == null)
                return left == right;

            int count = Math.Min(left.Length, right.Length);

            for (int at = 0; at < count; at++)
            {
                if (left[at] != right[at])
                {
                    firstDifference = at;

                    return false;
                }
            }

            if (left.Length != right.Length)
            {
                firstDifference = count;

                return false;
            }

            return true;
        }

        private static string DescribeDifference(byte[] built, byte[] original, int first)
        {
            if (built.Length != original.Length)
                return string.Format("length {0}, expected {1}", built.Length, original.Length);

            int differing = 0;

            for (int at = 0; at < built.Length; at++)
                if (built[at] != original[at])
                    differing++;

            return string.Format("{0} byte(s) differ, the first at 0x{1:X} (got {2:X2}, expected {3:X2})",
                differing, first, built[first], original[first]);
        }
    }
}
