using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// WHAT A THING HOLDS, over the shipped levels of both games and measured against the bytes of the level blocks alone.
    /// Every thing that lies on a square and holds something (a bag, a wand with its spell, a poisoned potion) is taken off
    /// the level without being opened, carried to another level and written into an inventory: its whole tree must come out
    /// as the block has it, down to the last bag in a bag. The levels left behind are then written, and their bytes are
    /// pinned.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The records of the test inventory start here, after the count and the nineteen slot words.</summary>
        private const int ContentsRecordBase = 64;

        private const int ContentsMaxDepth = 16;

        private void CheckContents(CheckContext context)
        {
            Check.Group("Contents (what a thing holds, by the level's bytes, carried away unopened and written)");

            UWGameSession before = Session;

            try
            {
                CheckContentsOfGame(new DataImport(context.DataPath, null, null, UWGameProfiles.Uw1), "UW1", ContentsPinUw1);

                if (context.Uw2DataPath != null)
                    CheckContentsOfGame(new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), "UW2", ContentsPinUw2);
                else
                    Check.Pass("contents: the second game", "no second game here: skipped");
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>Things carried away, things in them, and the hash of the levels' blocks written without them.</summary>
        private const string ContentsPinUw1 = "85 179 2BA2AE19";

        private const string ContentsPinUw2 = "103 221 AF6E6D31";

        private void CheckContentsOfGame(DataImport data, string game, string pin)
        {
            Session = data.Session;

            List<UWLevel> levels = data.Session.World.Levels;
            List<string> wrong = new List<string>();
            uint hash = 2166136261;
            int taken = 0;
            int inside = 0;

            for (int levelIndex = 0; levelIndex < levels.Count; levelIndex++)
            {
                UWLevel level = levels[levelIndex];

                if (level == null)
                    continue;

                byte[] block = ContentsBlockOf(data, levelIndex);
                UWLevel elsewhere = levels[levelIndex == 0 ? 1 : 0];
                UWLevel current = level;
                UWInventoryModel model = new UWInventoryModel(() => data, () => current, Session);
                UWWorldEdit edit = new UWWorldEdit(new UWTileQueries(level, data, Session));

                foreach (int index in ContentsHolders(block))
                {
                    UWObject thing = level.Masterlist[index];
                    string expected = ContentsTree(block, UWLevArkLayout.ObjectOffset, index, 0, ref inside);

                    current = level;

                    if (!edit.Remove(thing))
                    {
                        wrong.Add((levelIndex + 1) + "#" + index + " not taken");

                        continue;
                    }

                    model.PickUpToCursor(thing);

                    // Elsewhere, unopened: what it holds must not be looked up in this level's list.
                    current = elsewhere;

                    byte[] written = ContentsWrite(thing, elsewhere);
                    int unused = 0;
                    string got = ContentsTree(written, record => ContentsRecordBase + ((record - 1) * UWObjectRecordCodec.RecordSize), 1, 0, ref unused);

                    if (got != expected)
                        wrong.Add((levelIndex + 1) + "#" + index + " " + expected + " became " + got);

                    model.ReleaseCursorItem();
                    taken++;
                }

                foreach (byte at in Session.LevelWriter.BuildBlock(level, block))
                    hash = unchecked((hash ^ at) * 16777619);
            }

            Check.Str("contents: " + game + " - everything carried away unopened holds what the level's bytes say",
                string.Join("; ", wrong.GetRange(0, Math.Min(4, wrong.Count))), string.Empty);
            Check.Str("contents: " + game + " - things carried away, things in them, the levels written without them",
                taken + " " + inside + " " + hash.ToString("X8"), pin);
        }

        private static byte[] ContentsBlockOf(DataImport data, int levelIndex)
        {
            byte[] block = new byte[UWLevArkLayout.CommonBlockSize];
            UWSessionWorld world = data.Session.World;
            bool isUw2 = data.GameData.Profile.Game == UWGame.Uw2;
            byte[] from = isUw2 ? world.Ark.ReadBlock(UWLevArkFile.Uw2.MapBlock(levelIndex)) : world.RawLevelData;
            int start = isUw2 ? 0 : (int)BitConverter.ToUInt32(from, 2 + (levelIndex * 4));

            Array.Copy(from, start, block, 0, block.Length);

            return block;
        }

        /// <summary>The numbers of the things on the squares (no creature, nothing of the major classes 5 and 6: doors,
        /// furniture, switches, traps) that hold something, by the bytes.</summary>
        private static List<int> ContentsHolders(byte[] block)
        {
            List<int> holders = new List<int>();

            for (int tile = 0; tile < UWLevArkLayout.TileCount; tile++)
            {
                int at = (int)(BitConverter.ToUInt32(block, tile * UWLevArkLayout.TileRecordSize) >> UWLevArkLayout.TileFirstObjectShift);

                for (int step = 0; at != 0 && step < UWLevArkLayout.ObjectCount; step++)
                {
                    int offset = UWLevArkLayout.ObjectOffset(at);
                    int id = UWObjectRecordCodec.ReadId(block, offset);

                    if (UWLevArkLayout.IsStaticSlot(at) && UWObjectIds.Major(id) != 1 && UWObjectIds.Major(id) < 5
                        && !UWObjectRecordCodec.ReadIsQuantity(block, offset) && UWObjectRecordCodec.ReadQuantityOrLink(block, offset) != 0)
                        holders.Add(at);

                    at = UWObjectRecordCodec.ReadLink(block, offset);
                }
            }

            return holders;
        }

        /// <summary>A record and everything behind its special link as text: ids, qualities, owners, and the count where
        /// there is one. A trap or trigger in a thing takes what it points at along, as InvSaveNexts copies it.</summary>
        private static string ContentsTree(byte[] data, Func<int, int> offsetOf, int index, int depth, ref int inside)
        {
            int offset = offsetOf(index);
            StringBuilder text = new StringBuilder();

            text.Append(UWObjectRecordCodec.ReadId(data, offset).ToString("X3")).Append(':')
                .Append(BitConverter.ToUInt16(data, offset + 4) & 0x3F).Append(':').Append(BitConverter.ToUInt16(data, offset + 6) & 0x3F);

            int special = UWObjectRecordCodec.ReadQuantityOrLink(data, offset);

            if (UWObjectRecordCodec.ReadIsQuantity(data, offset))
                return text.Append('x').Append(special).ToString();

            if (special == 0 || depth > ContentsMaxDepth)
                return text.ToString();

            text.Append('(');

            for (int step = 0; special != 0 && step < UWLevArkLayout.ObjectCount; step++)
            {
                inside++;
                text.Append(' ').Append(ContentsTree(data, offsetOf, special, depth + 1, ref inside));
                special = UWObjectRecordCodec.ReadLink(data, offsetOf(special));
            }

            return text.Append(" )").ToString();
        }

        /// <summary>The thing alone in the first pack slot, written as an inventory while the player is on that level.</summary>
        private static byte[] ContentsWrite(UWObject thing, UWLevel level)
        {
            byte[] written = new byte[ContentsRecordBase];
            UWObject[] pack = new UWObject[UWInventoryWorkspace.BackpackSlotCount];

            pack[0] = thing;

            string error = UWInventoryWorkspace.WriteRecords(ref written, 0, 2, ContentsRecordBase,
                new UWObject[UWInventoryWorkspace.EquipmentSlotCount], pack);

            if (error != null)
                throw new InvalidOperationException(error);

            return written;
        }
    }
}
