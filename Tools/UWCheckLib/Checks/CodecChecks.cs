using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The codecs (UWObjectRecordCodec, UWNpcRecordCodec,
    /// UWLevArkLayout, UWLevArkCodec): the
    /// layout numbers against the original's level.h, the flag bits against object.h, and encode(decode(record)) identity on every record of DATA and of every
    /// save under --saves - plus the LOADED objects written back through the codecs against
    /// the file's bytes, which is what the save round trip of UWLevelWriter rests on.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckCodecs(CheckContext context)
        {
            Check.Group("Codecs (UWObjectRecordCodec, UWNpcRecordCodec, UWLevArkLayout, UWLevArkCodec)");

            CheckLevArkLayout();
            CheckObjectRecordBits();

            if (context.Data != null)
            {
                CheckCodecsOnWorld(context.Data, context.DataPath, "DATA");
                CheckCodecsOnInventory(Path.Combine(context.DataPath, "PLAYER.DAT"), "DATA");
            }

            if (string.IsNullOrEmpty(context.SavesPath))
            {
                Check.Pass("codecs: saves", "none given (--saves <folder> checks every SAVE* in it)");

                return;
            }

            foreach (string save in Directory.GetDirectories(context.SavesPath))
            {
                if (!File.Exists(Path.Combine(save, "LEV.ARK")) || !File.Exists(Path.Combine(save, "PLAYER.DAT")))
                    continue;

                string name = Path.GetFileName(save);
                DataImport data;

                try
                {
                    data = new DataImport(context.DataPath, save, null, UWGameProfiles.Uw1);
                }
                catch (Exception exception)
                {
                    Check.Fail("codecs: " + name + " loads", exception.Message);

                    continue;
                }

                CheckCodecsOnWorld(data, save, name);
                CheckCodecsOnInventory(Path.Combine(save, "PLAYER.DAT"), name);
            }
        }

        // ------------------------------------------------- the layout, level.h

        private static void CheckLevArkLayout()
        {
            Check.Int("layout: a level block is 0x7C08 bytes (LEVEL_SIZE)", UWLevArkFile.Uw1.BlockSize, 0x7C08);
            Check.Int("layout: the tile map fills 0x4000 bytes, the mobile objects start there",
                UWLevArkLayout.TileMapSize, UWLevArkLayout.MobileBase);
            Check.Int("layout: 256 mobile records of 27 bytes end at the static ones, 0x5B00",
                UWLevArkLayout.MobileBase + (UWLevArkLayout.MobileCount * UWLevArkLayout.MobileRecordSize), UWLevArkLayout.StaticBase);
            Check.Int("layout: 768 static records of 8 bytes end at the mobile free list, 0x7300",
                UWLevArkLayout.MobileBase + UWLevArkLayout.ObjectListSize, UWLevArkLayout.MobileFreeListOffset);
            Check.Int("layout: the mobile free list's 254 entries end at the static one, 0x74FC",
                UWLevArkLayout.MobileFreeListOffset + (UWLevArkLayout.MobileFreeListCapacity * 2), UWLevArkLayout.StaticFreeListOffset);
            Check.Int("layout: the static free list's 768 entries end at the active list, 0x7AFC",
                UWLevArkLayout.StaticFreeListOffset + (UWLevArkLayout.StaticFreeListCapacity * 2), UWLevArkLayout.ActiveMobileListOffset);
            Check.Int("layout: the active list's 260 bytes end at nactive, 0x7C00",
                UWLevArkLayout.ActiveMobileListOffset + UWLevArkLayout.ActiveMobileListCapacity, UWLevArkLayout.ActiveMobileCountOffset);
            Check.Seq("layout: nactive, nmobfree, nstaticfree, magic at 0x7C00, 02, 04, 06",
                new[] { UWLevArkLayout.ActiveMobileCountOffset, UWLevArkLayout.MobileFreeTopOffset, UWLevArkLayout.StaticFreeTopOffset, UWLevArkLayout.MagicOffset },
                new[] { 0x7C00, 0x7C02, 0x7C04, 0x7C06 });
            Check.Int("layout: the magic word ends the block", UWLevArkLayout.MagicOffset + 2, UWLevArkFile.Uw1.BlockSize);
            Check.Int("layout: the player's record is object 1 at 0x401B", UWLevArkLayout.PlayerSlotOffset, 0x401B);
            Check.Int("layout: object 256 is the first static record", UWLevArkLayout.ObjectOffset(UWLevArkLayout.MobileCount), UWLevArkLayout.StaticBase);
            Check.Int("layout: object 1023 is the last one before the free lists",
                UWLevArkLayout.ObjectOffset(UWLevArkLayout.ObjectCount - 1) + UWLevArkLayout.StaticRecordSize, UWLevArkLayout.MobileFreeListOffset);
            Check.Seq("layout: the five kinds of blocks start at 0, 9, 18, 27, 36 (LEVARK_*)",
                new[] { UWLevArkFile.Uw1.MapBlock(0), UWLevArkFile.Uw1.AnimationBlock(0), UWLevArkFile.Uw1.TextureMapBlock(0), UWLevArkFile.Uw1.AutomapBlock(0), UWLevArkFile.Uw1.MapNoteBlock(0) },
                new[] { 0, 9, 18, 27, 36 });
            Check.Int("layout: 36 + 99 note blocks are the file's 135", UWLevArkFile.Uw1.DeclaredBlockCount, 135);

            // The second game's file (UW2 plan phase 1 step 2; UE FORMATS.md "LEV.ARK").
            UWLevArkFile uw2 = UWLevArkFile.Uw2;

            Check.Seq("layout: the second game's maps, overlays (inside), texture maps, automaps, notes at 0, -1, 0x50, 0xA0, 0xF0; 320 blocks",
                new[] { uw2.MapBlock(0), uw2.AnimationBlock(0), uw2.TextureMapBlock(0), uw2.AutomapBlock(0), uw2.MapNoteBlock(0), uw2.DeclaredBlockCount },
                new[] { 0, -1, 0x50, 0xA0, 0xF0, 320 });
            Check.Seq("layout: the second game's block - overlays right after the magic word, 64 of 6 bytes, then 64 timer words to its end",
                new[] { uw2.OverlayOffset, uw2.TimerOffset, uw2.TimerOffset + (uw2.TimerCount * 2) },
                new[] { UWLevArkLayout.CommonBlockSize, UWLevArkLayout.CommonBlockSize + (UWAnimationOverlay.MaxEntries * UWAnimationOverlay.EntryLength), 0x7E08 });
            Check.Str("layout: the level block of each game knows its levels (the first's 1-9 at 0-8, its overlay block 9 of level 0, note 134 of level 98)",
                UWLevArkFile.Uw1.MapLevelOf(8) + " " + UWLevArkFile.Uw1.MapLevelOf(9) + " " + UWLevArkFile.Uw1.AnimationLevelOf(9) + " "
                + UWLevArkFile.Uw1.MapNoteLevelOf(134) + " " + uw2.MapLevelOf(79) + " " + uw2.AnimationLevelOf(9), "8 -1 0 98 79 -1");

            // The active list's two operations, active_critter and free_critter.
            List<int> active = new List<int> { 5, 9, 12, 20 };

            UWLevArkCodec.RemoveActiveMobile(active, 9);
            Check.Seq("layout: free_critter moves the last entry into the hole", active.ToArray(), new[] { 5, 20, 12 });
            UWLevArkCodec.RemoveActiveMobile(active, 12);
            Check.Seq("layout: ... and simply shortens the list when the last one goes", active.ToArray(), new[] { 5, 20 });
            Check.Bool("layout: a slot not in the list is reported", UWLevArkCodec.RemoveActiveMobile(active, 77), false);
            UWLevArkCodec.AddActiveMobile(active, 9);
            UWLevArkCodec.AddActiveMobile(active, 9);
            Check.Seq("layout: active_critter appends, once", active.ToArray(), new[] { 5, 20, 9 });

            // A free list written and read: the pointer is the top entry's index, -1 when empty.
            byte[] block = new byte[UWLevArkFile.Uw1.BlockSize];

            UWLevArkCodec.WriteMobileFreeList(block, 0, new List<int> { 250, 7, 3 });
            Check.Int("layout: nmobfree is the index of the top entry", (short)UWBinary.Read16(block, UWLevArkLayout.MobileFreeTopOffset), 2);
            Check.Seq("layout: the mobile free list reads back in storage order, the top last",
                UWLevArkCodec.ReadMobileFreeList(block, 0).ToArray(), new[] { 250, 7, 3 });
            UWLevArkCodec.WriteStaticFreeList(block, 0, new List<int>());
            Check.Int("layout: an empty free list stores -1", (short)UWBinary.Read16(block, UWLevArkLayout.StaticFreeTopOffset), -1);
            Check.Int("layout: ... and reads back empty", UWLevArkCodec.ReadStaticFreeList(block, 0).Count, 0);
        }

        // ------------------------------------------------- the record bits, object.h

        private static void CheckObjectRecordBits()
        {
            byte[] record = new byte[UWObjectRecordCodec.RecordSize];
            byte[] again = new byte[UWObjectRecordCodec.RecordSize];

            UWBinary.Write16(record, 0, 0x1E00 | 0x123);
            UWBinary.Write16(record, 2, (5 << 13) | (6 << 10) | (3 << 7) | 0x7F);
            UWBinary.Write16(record, 4, (0x3FF << 6) | 0x3F);
            UWBinary.Write16(record, 6, (0x2AA << 6) | 0x15);

            UWObject decoded = new UWObject((ushort)UWObjectRecordCodec.ReadId(record, 0));

            UWObjectRecordCodec.Read(record, 0, decoded);

            Check.Int("record: the id is the nine low bits (ID_ITEM)", decoded.ID, 0x123);
            Check.Int("record: ID_FLAGS 0x1E00 reads as FOUR bits (OBJ_FLAGS)", decoded.Flags, 0xF);
            Check.Bool("record: ID_ENCHANT 0x1000 is bit 3 of them, IsEnchanted", decoded.IsEnchanted, true);
            Check.Seq("record: xpos, ypos, heading, zpos from word 1",
                new[] { (int)decoded.XPos, (int)decoded.YPos, (int)decoded.Heading, decoded.ZPos }, new[] { 5, 6, 3, 0x7F });
            Check.Seq("record: link and quality from word 2, quantity and owner from word 3",
                new[] { (int)decoded.Link, (int)decoded.Quality, (int)decoded.Quantity, (int)decoded.Owner }, new[] { 0x3FF, 0x3F, 0x2AA, 0x15 });
            Check.Bool("record: doordir, invisible and is_quant are clear here",
                decoded.DoorDirection || decoded.IsHidden || decoded.HasQuantity, false);

            UWObjectRecordCodec.Write(again, 0, decoded);
            Check.Bool("record: encode(decode(record)) is the record", SameBytes(again, record, out _), true);

            decoded.IsEnchanted = false;
            Check.Int("record: clearing IsEnchanted clears bit 3 of Flags, nothing else", decoded.Flags, 0x7);
            decoded.Flags = 8;
            Check.Bool("record: Flags 8 is enchanted - one store, not two", decoded.IsEnchanted, true);

            // The chain-removal trap counts its flags down through SET_FLAGS
            // (trigger_obj_del); a count that falls from 8 to 7 must stay 7 after a save,
            // so the writer does not re-add the enchanted bool to the three flag bits.
            decoded.Flags = 7;
            UWObjectRecordCodec.Write(again, 0, decoded);
            Check.Int("record: SET_FLAGS writes all four bits - 7 stays 7 (B13)", (UWBinary.Read16(again, 0) >> 9) & 0x1F, 7);
            decoded.Flags = 0xF;
            UWObjectRecordCodec.Write(again, 0, decoded);
            Check.Int("record: ... and 15 stays 15", (UWBinary.Read16(again, 0) >> 9) & 0x1F, 0xF);

            UWBinary.Write16(record, 0, 0xE000 | 0x1FF);
            UWObjectRecordCodec.Read(record, 0, decoded);
            Check.Bool("record: bit 13 doordir, 14 invisible, 15 is_quant",
                decoded.DoorDirection && decoded.IsHidden && decoded.HasQuantity && decoded.Flags == 0, true);
            Check.Bool("record: ReadIsQuantity sees bit 15 in the bytes", UWObjectRecordCodec.ReadIsQuantity(record, 0), true);
            Check.Int("record: ReadLink and ReadQuantityOrLink see words 2 and 3",
                UWObjectRecordCodec.ReadLink(record, 0) + UWObjectRecordCodec.ReadQuantityOrLink(record, 0), 0x3FF + 0x2AA);

            // The writer's three overrides: id, link and the last field.
            UWObjectRecordCodec.Write(again, 0, decoded, 0x80, 0x155, 0x3AA);
            Check.Seq("record: the writer's id, link and quantity overrides land in their fields",
                new[] { UWObjectRecordCodec.ReadId(again, 0), UWObjectRecordCodec.ReadLink(again, 0), UWObjectRecordCodec.ReadQuantityOrLink(again, 0) },
                new[] { 0x80, 0x155, 0x3AA });
            UWObjectRecordCodec.ClearId(again, 0);
            Check.Int("record: ClearId frees the slot's number and keeps the rest", UWBinary.Read16(again, 0), 0xE000);

            // The nineteen creature bytes: parse, write back, and the parsed fields.
            byte[] npcBytes = new byte[UWNpcRecordCodec.ByteCount];

            for (int at = 0; at < npcBytes.Length; at++)
                npcBytes[at] = (byte)(0x11 * (at + 1));

            UWNpc npc = new UWNpc(0x40);

            UWNpcRecordCodec.Read(npcBytes, 0, npc);
            Check.Int("npc: hit points are byte 0x08 as it is", npc.HitPoints, 0x11);
            Check.Seq("npc: goal and gtarg from word 0x0B",
                new[] { (int)npc.Goal, (int)npc.GTarg }, new[] { 0x44 & 0xF, (0x5544 >> 4) & 0xFF });
            Check.Seq("npc: backup goal and attitude from word 0x0D",
                new[] { (int)npc.BackupGoal, (int)npc.Attitude }, new[] { 0x66 & 0xF, 0x7766 >> 14 });
            Check.Bool("npc: the spawned, no-healing, loot and talked-to bits of word 0x0D",
                npc.IsTemporary == ((0x7766 & 0x100) != 0) && npc.NoLevelExitHealing == ((0x7766 & 0x200) != 0)
                && npc.LootSpawned == ((0x7766 & 0x1000) != 0) && npc.TalkedTo == ((0x7766 & 0x2000) != 0), true);
            int home = UWBinary.Read16(npcBytes, 14);

            Check.Seq("npc: the current tile from word 0x16", new[] { (int)npc.RecordTileX, (int)npc.RecordTileY },
                new[] { home >> 10, (home >> 4) & 0x3F });
            Check.Seq("npc: facing residual, the fed bit, whoami from 0x18, 0x19, 0x1A",
                new[] { (int)npc.FacingResidual, npc.Fed ? 1 : 0, (int)npc.WhoAmI }, new[] { npcBytes[16] & 0x1F, npcBytes[17] >> 7, (int)npcBytes[18] });
            Check.Bool("npc: the ally bit is bit 6 of byte 0x19", npc.IsAlly, (npcBytes[17] & 0x40) != 0);
            Check.Bool("npc: attitude locked is bit 7 of byte 0x0A", npc.AttitudeLocked, (npcBytes[2] & 0x80) != 0);

            byte[] npcAgain = new byte[UWNpcRecordCodec.ByteCount];

            UWNpcRecordCodec.Write(npcAgain, 0, npc);
            Check.Bool("npc: encode(decode(bytes)) is the bytes", SameBytes(npcAgain, npcBytes, out _), true);

            npc.HitPoints = 0x77;
            npc.Goal = 5;
            npc.Attitude = 0;
            UWNpcRecordCodec.Write(npcAgain, 0, npc);
            Check.Seq("npc: a changed field lands in its bits and the neighbours stay",
                new[] { (int)npcAgain[0], UWBinary.Read16(npcAgain, 3), UWBinary.Read16(npcAgain, 5) },
                new[] { 0x77, (0x5544 & ~0xF) | 5, 0x7766 & 0x3FFF });
        }

        // ------------------------------------------------- real records

        /// <summary>Every object record of the nine levels: decoded and encoded again, and
        /// the loaded model encoded, both against the file's bytes; then the three lists.</summary>
        private static void CheckCodecsOnWorld(DataImport data, string folder, string label)
        {
            byte[] ark = File.ReadAllBytes(Path.Combine(folder, "LEV.ARK"));
            List<uint> offsets = UWLevArkCodec.ReadBlockOffsets(ark);

            Check.Int("codecs: " + label + " LEV.ARK declares 135 blocks", offsets.Count, UWLevArkFile.Uw1.DeclaredBlockCount);

            int magic = 0;
            int recordMismatch = 0;
            int npcMismatch = 0;
            int modelMismatch = 0;
            int listMismatch = 0;
            int orderMismatch = 0;
            byte[] buffer = new byte[UWLevArkLayout.MobileRecordSize];

            for (int levelIndex = 0; levelIndex < UWLevArkFile.Uw1.LevelCount; levelIndex++)
            {
                int start = (int)offsets[UWLevArkFile.Uw1.MapBlock(levelIndex)];
                UWLevel level = data.Session.World.Levels != null && levelIndex < data.Session.World.Levels.Count ? data.Session.World.Levels[levelIndex] : null;

                if (start == 0 || start + UWLevArkFile.Uw1.BlockSize > ark.Length || level == null || level.Masterlist == null)
                {
                    Check.Fail("codecs: " + label + " level " + (levelIndex + 1) + " has a block and a loaded level", "missing");

                    continue;
                }

                if (UWBinary.Read16(ark, start + UWLevArkLayout.MagicOffset) == UWLevArkLayout.Magic)
                    magic++;

                for (int index = 0; index < UWLevArkLayout.ObjectCount; index++)
                {
                    int at = start + UWLevArkLayout.ObjectOffset(index);
                    bool mobile = UWLevArkLayout.IsMobileSlot(index);
                    ushort id = (ushort)UWObjectRecordCodec.ReadId(ark, at);
                    UWObject fresh = mobile ? new UWNpc(id) : new UWObject(id);

                    UWObjectRecordCodec.Read(ark, at, fresh);
                    UWObjectRecordCodec.Write(buffer, 0, fresh);

                    if (!SameSpan(buffer, 0, ark, at, UWObjectRecordCodec.RecordSize))
                        recordMismatch++;

                    if (mobile)
                    {
                        UWNpcRecordCodec.Read(ark, at + UWObjectRecordCodec.RecordSize, (UWNpc)fresh);
                        UWNpcRecordCodec.Write(buffer, UWObjectRecordCodec.RecordSize, (UWNpc)fresh);

                        if (!SameSpan(buffer, UWObjectRecordCodec.RecordSize, ark, at + UWObjectRecordCodec.RecordSize, UWNpcRecordCodec.ByteCount))
                            npcMismatch++;
                    }

                    UWObject loaded = index < level.Masterlist.Count ? level.Masterlist[index] : null;

                    if (loaded == null)
                    {
                        modelMismatch++;

                        continue;
                    }

                    // What a thing holds is resolved at the load; its link is the number of the first of them.
                    if (loaded.Contents.Count > 0)
                        loaded.Quantity = (ushort)level.Masterlist.IndexOf(loaded.Contents[0]);

                    UWObjectRecordCodec.Write(buffer, 0, loaded);

                    if (loaded.Contents.Count > 0)
                        loaded.Quantity = 0;

                    if (mobile && loaded is UWNpc npc)
                        UWNpcRecordCodec.Write(buffer, UWObjectRecordCodec.RecordSize, npc);

                    int length = mobile ? UWLevArkLayout.MobileRecordSize : UWLevArkLayout.StaticRecordSize;

                    if (!SameSpan(buffer, 0, ark, at, length))
                        modelMismatch++;
                }

                // The three lists through the codec: read, written onto a copy, identical.
                byte[] copy = new byte[UWLevArkFile.Uw1.BlockSize];

                Array.Copy(ark, start, copy, 0, copy.Length);

                List<int> mobileFree = UWLevArkCodec.ReadMobileFreeList(ark, start);
                List<int> staticFree = UWLevArkCodec.ReadStaticFreeList(ark, start);
                List<int> active = UWLevArkCodec.ReadActiveMobiles(ark, start);

                UWLevArkCodec.WriteMobileFreeList(copy, 0, mobileFree);
                UWLevArkCodec.WriteStaticFreeList(copy, 0, staticFree);
                UWLevArkCodec.WriteActiveMobiles(copy, 0, active);

                if (!SameSpan(copy, 0, ark, start, UWLevArkFile.Uw1.BlockSize))
                    listMismatch++;

                // The loaded level's own lists agree with the codec's reading.
                for (int at = 0; at < active.Count; at++)
                {
                    if (level.GetActiveMobileOrder(active[at]) != at)
                        orderMismatch++;
                }

                foreach (int slot in staticFree)
                {
                    if (!level.IsStaticSlotFree(slot))
                        orderMismatch++;
                }
            }

            Check.Int("codecs: " + label + ": every level block ends with the magic word", magic, UWLevArkFile.Uw1.LevelCount);
            Check.Int("codecs: " + label + ": 9 x 1024 object records decode and encode identically", recordMismatch, 0);
            Check.Int("codecs: " + label + ": 9 x 256 creature records decode and encode identically", npcMismatch, 0);
            Check.Int("codecs: " + label + ": the loaded objects write back the file's bytes", modelMismatch, 0);
            Check.Int("codecs: " + label + ": the free lists and the active list read and write identically", listMismatch, 0);
            Check.Int("codecs: " + label + ": the loaded level's lists agree with the codec's", orderMismatch, 0);
        }

        /// <summary>The inventory records of PLAYER.DAT: the same eight bytes as a level's.</summary>
        private static void CheckCodecsOnInventory(string playerDat, string label)
        {
            byte[] plain = UWPlayerRecordUw1.Load(Path.GetDirectoryName(playerDat)).Workspace;
            byte[] buffer = new byte[UWObjectRecordCodec.RecordSize];
            int records = 0;
            int mismatch = 0;

            for (int at = UWPlayerFile.NewWorkspaceSize; at + UWPlayerFile.SavedObjectSize <= plain.Length; at += UWPlayerFile.SavedObjectSize)
            {
                UWObject decoded = new UWObject((ushort)UWObjectRecordCodec.ReadId(plain, at));

                UWObjectRecordCodec.Read(plain, at, decoded);
                UWObjectRecordCodec.Write(buffer, 0, decoded);
                records++;

                if (!SameSpan(buffer, 0, plain, at, UWObjectRecordCodec.RecordSize))
                    mismatch++;
            }

            Check.Int("codecs: " + label + " PLAYER.DAT: " + records + " inventory records decode and encode identically", mismatch, 0);
        }

        private static bool SameSpan(byte[] left, int leftAt, byte[] right, int rightAt, int length)
        {
            for (int at = 0; at < length; at++)
            {
                if (left[leftAt + at] != right[rightAt + at])
                    return false;
            }

            return true;
        }
    }
}
