using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public static partial class SelfChecks
    {
        /// <summary>
        /// THE SAVE BYTES (cleanup plan 2, phase A step 2, 2026-11-28): the round trips (SaveRoundTripChecks, the second
        /// game's in Uw2WorldChecks) prove that an UNCHANGED world writes back byte for byte. This one pins what the writer
        /// makes of a CHANGED one: every level of both games is loaded into a session of its own, given the same two
        /// edits - the first item of the static list has its quality and owner bit 0 flipped, the first living creature
        /// loses one hit point - and written through the real path (UWSaveCodec.SaveWorld for the first game, UWSaveCodecUw2 for
        /// the second). The SHA-256 of every block (the first game's nine level blocks and its whole LEV.ARK, the second
        /// game's blocks as UWArk reads them) is pinned in Pins/save-bytes.txt. A refactor of the writer, the codecs or the
        /// record layout that changes a single written byte shows here. Re-record with --only SaveBytes --record when a
        /// change is meant.
        /// </summary>
        private static void fCheckSaveBytes(CheckContext pOContext)
        {
            Check.Group("Save bytes (both games' levels written back after fixed edits, pinned)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            string lsScratchRoot = Path.Combine(Path.GetTempPath(), "uwselfcheck-savebytes");
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (Directory.Exists(lsScratchRoot))
                    Directory.Delete(lsScratchRoot, true);

                Directory.CreateDirectory(lsScratchRoot);

                fSaveBytesUw1(pOContext.Data.GameData, Path.Combine(lsScratchRoot, "uw1"), lONow);

                if (pOContext.Uw2DataPath != null)
                    fSaveBytesUw2(new UWGameData(pOContext.Uw2DataPath, null, UWGameProfiles.Uw2), Path.Combine(lsScratchRoot, "uw2"), lONow);
                else
                    Check.Pass("save bytes: uw2", "no second game here: skipped");

                fComparePins(pOContext, "save-bytes.txt", "save bytes", lONow, lsKey => lsKey.Substring(0, 3));
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);

                try
                {
                    if (Directory.Exists(lsScratchRoot))
                        Directory.Delete(lsScratchRoot, true);
                }
                catch
                {
                }
            }
        }

        private static void fSaveBytesUw1(UWGameData pOData, string psScratch, SortedDictionary<string, string> pONow)
        {
            UWGameSession lOSession = UWSaveCodec.Load(pOData, null);
            string lsEdits = fSaveBytesEdit(lOSession.World.Levels);

            Directory.CreateDirectory(psScratch);
            File.Copy(Path.Combine(pOData.DataPath, "LEV.ARK"), Path.Combine(psScratch, "LEV.ARK"));

            if (!UWSaveCodec.SaveWorld(lOSession, psScratch))
            {
                Check.Fail("save bytes: uw1 LEV.ARK through SaveWorld", "refused");

                return;
            }

            byte[] lyArk = File.ReadAllBytes(Path.Combine(psScratch, "LEV.ARK"));
            int liCount = lyArk[0] | (lyArk[1] << 8);

            for (int liLevel = 0; liLevel < UWLevArkFile.Uw1.LevelCount && liLevel < liCount; liLevel++)
            {
                uint luOffset = BitConverter.ToUInt32(lyArk, 2 + (liLevel * 4));

                if (luOffset == 0 || luOffset + UWLevArkFile.Uw1.BlockSize > lyArk.Length)
                    continue;

                byte[] lyBlock = new byte[UWLevArkFile.Uw1.BlockSize];

                Array.Copy(lyArk, (int)luOffset, lyBlock, 0, lyBlock.Length);
                pONow[string.Format("uw1 level {0} block", liLevel + 1)] = fSaveBytesHash(lyBlock);
            }

            pONow["uw1 LEV.ARK"] = fSaveBytesHash(lyArk);
            Check.Pass("save bytes: uw1 edits", lsEdits);
        }

        private static void fSaveBytesUw2(UWGameData pOData, string psScratch, SortedDictionary<string, string> pONow)
        {
            UWGameSession lOSession = UWSaveCodec.Load(pOData, null);
            string lsEdits = fSaveBytesEdit(lOSession.World.Levels);
            string lsError = UWSaveCodec.Save(lOSession, psScratch, new UWSaveCodecUw2(0,
                (UWGameProfileUw2.NewGameTileX << 8) + 0x80, (UWGameProfileUw2.NewGameTileY << 8) + 0x80, 0, 0, true, true), "save bytes");

            if (lsError != null)
            {
                Check.Fail("save bytes: uw2 through UWSaveCodecUw2", lsError);

                return;
            }

            UWArk lOArk = UWArk.Read(Path.Combine(psScratch, "LEV.ARK"), UWArk.LayoutEnum.Uw2);

            for (int liBlock = 0; liBlock < lOArk.BlockCount; liBlock++)
            {
                byte[] lyBlock = lOArk.ReadBlock(liBlock);

                if (lyBlock != null && lyBlock.Length > 0)
                    pONow[string.Format("uw2 block {0:000}", liBlock)] = fSaveBytesHash(lyBlock);
            }

            Check.Pass("save bytes: uw2 edits", lsEdits);

            // One save codec C3 (D97 (b), D98 (a)): the second game too makes the .bak copies and adopts the slot.
            Check.Bool("save codec: uw2 a save makes the slot the loaded save", lOSession.World.SavegamePath == psScratch, true);
            ExpectSaveBackups("uw2", psScratch, new[] { "PLAYER.DAT", "LEV.ARK", "BGLOBALS.DAT", "SCD.ARK" }, piStep =>
                UWSaveCodec.Save(lOSession, psScratch, new UWSaveCodecUw2(0,
                    ((UWGameProfileUw2.NewGameTileX + piStep) << 8) + 0x80, (UWGameProfileUw2.NewGameTileY << 8) + 0x80, 0, 0, true, true), "save bytes"));
        }

        /// <summary>The two fixed edits on every level; returns how many of each were made.</summary>
        private static string fSaveBytesEdit(List<UWLevel> pOLevels)
        {
            int liItems = 0;
            int liCreatures = 0;

            foreach (UWLevel lOLevel in pOLevels)
            {
                if (lOLevel == null || lOLevel.Masterlist == null)
                    continue;

                List<UWObject> lOList = lOLevel.Masterlist;
                UWObject lOItem = null;
                UWNpc lONpc = null;

                // ONLY WHAT LIES IN THE WORLD, reached through the tiles' lists in tile order: the first game's list also
                // holds the free slots, which the writer leaves as they are (a first try edited one, and the block came
                // out unchanged).
                if (lOLevel.TileData != null)
                {
                    foreach (UWTile lOTile in lOLevel.TileData)
                    {
                        if (lOTile == null || lOTile.FirstObjectIndex == 0)
                            continue;

                        foreach (UWObject lOAt in UWObjectChain.WalkFrom(lOTile.FirstObjectIndex, lOList, lOList.Count, SaveBytesChainSteps))
                        {
                            if (lOAt == null)
                                continue;

                            if (lONpc == null && lOAt is UWNpc lOCreature && UWObjectIds.IsCreature(lOCreature.ID) && lOCreature.HitPoints > 1)
                                lONpc = lOCreature;
                            else if (lOItem == null && !(lOAt is UWNpc) && lOAt.ID > 0 && lOAt.ID < SaveBytesFirstTrap)
                                lOItem = lOAt;
                        }

                        if (lOItem != null && lONpc != null)
                            break;
                    }
                }

                if (lOItem != null)
                {
                    lOItem.Quality = (ushort)((lOItem.Quality ^ 1) & 0x3F);
                    lOItem.Owner = (ushort)((lOItem.Owner ^ 1) & 0x3F);
                    liItems++;
                }

                if (lONpc != null)
                {
                    lONpc.HitPoints--;
                    liCreatures++;
                }
            }

            return liItems + " items, " + liCreatures + " creatures";
        }

        /// <summary>The longest tile list walked.</summary>
        private const int SaveBytesChainSteps = 256;

        /// <summary>Traps and triggers (0x180 up) are left alone, so no chain is touched.</summary>
        private const int SaveBytesFirstTrap = 0x180;

        private static string fSaveBytesHash(byte[] pyBytes)
        {
            using (SHA256 lOHash = SHA256.Create())
                return Convert.ToHexString(lOHash.ComputeHash(pyBytes)).Substring(0, 32);
        }
    }
}
