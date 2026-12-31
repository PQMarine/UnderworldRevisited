using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE SAVE BYTES: the round trips (SaveRoundTripChecks, the second
        /// game's in Uw2WorldChecks) prove that an UNCHANGED world writes back byte for byte. This one pins what the writer
        /// makes of a CHANGED one: every level of both games is loaded into a session of its own, given the same two
        /// edits - the first item of the static list has its quality and owner bit 0 flipped, the first living creature
        /// loses one hit point - and written through the real path (UWSaveCodec.SaveWorld for the first game, UWSaveCodecUw2 for
        /// the second). The SHA-256 of every block (the first game's nine level blocks and its whole LEV.ARK, the second
        /// game's blocks as UWArk reads them) is pinned in Pins/save-bytes.txt. A refactor of the writer, the codecs or the
        /// record layout that changes a single written byte shows here. Re-record with --only SaveBytes --record when a
        /// change is meant.
        /// </summary>
        private void CheckSaveBytes(CheckContext context)
        {
            Check.Group("Save bytes (both games' levels written back after fixed edits, pinned)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            string scratchRoot = Path.Combine(Path.GetTempPath(), "uwselfcheck-savebytes");
            UWGameSession before = Session;

            try
            {
                if (Directory.Exists(scratchRoot))
                    Directory.Delete(scratchRoot, true);

                Directory.CreateDirectory(scratchRoot);

                SaveBytesUw1(context.Data.GameData, Path.Combine(scratchRoot, "uw1"), now);

                if (context.Uw2DataPath != null)
                    SaveBytesUw2(new UWGameData(context.Uw2DataPath, null, UWGameProfiles.Uw2), Path.Combine(scratchRoot, "uw2"), now);
                else
                    Check.Pass("save bytes: uw2", "no second game here: skipped");

                ComparePins(context, "save-bytes.txt", "save bytes", now, key => key.Substring(0, 3));
            }
            finally
            {
                Session = before;

                try
                {
                    if (Directory.Exists(scratchRoot))
                        Directory.Delete(scratchRoot, true);
                }
                catch
                {
                }
            }
        }

        private static void SaveBytesUw1(UWGameData data, string scratch, SortedDictionary<string, string> now)
        {
            UWGameSession session = UWSaveCodec.Load(data, null);
            string edits = SaveBytesEdit(session.World.Levels);

            Directory.CreateDirectory(scratch);
            File.Copy(Path.Combine(data.DataPath, "LEV.ARK"), Path.Combine(scratch, "LEV.ARK"));

            if (!session.SaveCodec.SaveWorld(scratch))
            {
                Check.Fail("save bytes: uw1 LEV.ARK through SaveWorld", "refused");

                return;
            }

            byte[] ark = File.ReadAllBytes(Path.Combine(scratch, "LEV.ARK"));
            int count = ark[0] | (ark[1] << 8);

            for (int level = 0; level < UWLevArkFile.Uw1.LevelCount && level < count; level++)
            {
                uint offset = BitConverter.ToUInt32(ark, 2 + (level * 4));

                if (offset == 0 || offset + UWLevArkFile.Uw1.BlockSize > ark.Length)
                    continue;

                byte[] block = new byte[UWLevArkFile.Uw1.BlockSize];

                Array.Copy(ark, (int)offset, block, 0, block.Length);
                now[string.Format("uw1 level {0} block", level + 1)] = SaveBytesHash(block);
            }

            now["uw1 LEV.ARK"] = SaveBytesHash(ark);
            Check.Pass("save bytes: uw1 edits", edits);
        }

        private static void SaveBytesUw2(UWGameData data, string scratch, SortedDictionary<string, string> now)
        {
            UWGameSession session = UWSaveCodec.Load(data, null);
            string edits = SaveBytesEdit(session.World.Levels);
            string error = session.SaveCodec.Save(scratch, new UWSaveCodecUw2(0,
                (UWGameProfileUw2.NewGameTileX << 8) + 0x80, (UWGameProfileUw2.NewGameTileY << 8) + 0x80, 0, 0, true, true), "save bytes");

            if (error != null)
            {
                Check.Fail("save bytes: uw2 through UWSaveCodecUw2", error);

                return;
            }

            UWArk ark = UWArk.Read(Path.Combine(scratch, "LEV.ARK"), UWArk.LayoutEnum.Uw2);

            for (int block = 0; block < ark.BlockCount; block++)
            {
                byte[] blockBytes = ark.ReadBlock(block);

                if (blockBytes != null && blockBytes.Length > 0)
                    now[string.Format("uw2 block {0:000}", block)] = SaveBytesHash(blockBytes);
            }

            Check.Pass("save bytes: uw2 edits", edits);

            // One save codec C3 (D97 (b), D98 (a)): the second game too makes the .bak copies and adopts the slot.
            Check.Bool("save codec: uw2 a save makes the slot the loaded save", session.World.SavegamePath == scratch, true);
            ExpectSaveBackups("uw2", scratch, new[] { "PLAYER.DAT", "LEV.ARK", "BGLOBALS.DAT", "SCD.ARK" }, step =>
                session.SaveCodec.Save(scratch, new UWSaveCodecUw2(0,
                    ((UWGameProfileUw2.NewGameTileX + step) << 8) + 0x80, (UWGameProfileUw2.NewGameTileY << 8) + 0x80, 0, 0, true, true), "save bytes"));
        }

        /// <summary>The two fixed edits on every level; returns how many of each were made.</summary>
        private static string SaveBytesEdit(List<UWLevel> levels)
        {
            int items = 0;
            int creatures = 0;

            foreach (UWLevel level in levels)
            {
                if (level == null || level.Masterlist == null)
                    continue;

                List<UWObject> list = level.Masterlist;
                UWObject item = null;
                UWNpc npc = null;

                // ONLY WHAT LIES IN THE WORLD, reached through the tiles' lists in tile order: the first game's list also
                // holds the free slots, which the writer leaves as they are (a first try edited one, and the block came
                // out unchanged).
                if (level.TileData != null)
                {
                    foreach (UWTile tile in level.TileData)
                    {
                        if (tile == null || tile.FirstObjectIndex == 0)
                            continue;

                        foreach (UWObject at in UWObjectChain.WalkFrom(tile.FirstObjectIndex, list, list.Count, SaveBytesChainSteps))
                        {
                            if (at == null)
                                continue;

                            if (npc == null && at is UWNpc creature && UWObjectIds.IsCreature(creature.ID) && creature.HitPoints > 1)
                                npc = creature;
                            else if (item == null && !(at is UWNpc) && at.ID > 0 && at.ID < SaveBytesFirstTrap)
                                item = at;
                        }

                        if (item != null && npc != null)
                            break;
                    }
                }

                if (item != null)
                {
                    item.Quality = (ushort)((item.Quality ^ 1) & 0x3F);
                    item.Owner = (ushort)((item.Owner ^ 1) & 0x3F);
                    items++;
                }

                if (npc != null)
                {
                    npc.HitPoints--;
                    creatures++;
                }
            }

            return items + " items, " + creatures + " creatures";
        }

        /// <summary>The longest tile list walked.</summary>
        private const int SaveBytesChainSteps = 256;

        /// <summary>Traps and triggers (0x180 up) are left alone, so no chain is touched.</summary>
        private const int SaveBytesFirstTrap = 0x180;

        private static string SaveBytesHash(byte[] bytes)
        {
            using (SHA256 hash = SHA256.Create())
                return Convert.ToHexString(hash.ComputeHash(bytes)).Substring(0, 32);
        }
    }
}
