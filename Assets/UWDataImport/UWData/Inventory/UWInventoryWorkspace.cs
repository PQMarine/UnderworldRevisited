#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The inventory of a PLAYER.DAT workspace as objects: the workspace UWPlayerFile reads for both games - the
    /// player object, the cursor object, the slot words (an object's number in bits 6-15) and the saved objects
    /// from 0x5B, eight bytes each, numbered from 1 (Underworld Exhumed docs/FORMATS.md "PLAYER.DAT") - turned
    /// into UWObject instances through the one codec: every record
    /// read through UWObjectRecordCodec, the eleven equipment places and the eight of the backpack from the slots,
    /// the containers' contents resolved against the records themselves, not the level's.
    /// </summary>
    public sealed class UWInventoryWorkspace
    {
        public const int EquipmentSlotCount = 11;

        public const int BackpackSlotCount = 8;

        /// <summary>The records by their number; 0 is none.</summary>
        public List<UWObject?> Records { get; } = new List<UWObject?> { null };

        /// <summary>The eleven places in the save's order (helmet, chest, gloves, leggings, boots,
        /// shoulders, hands, rings - UWInventoryModel.FromSavegameSlot).</summary>
        public UWObject?[] Equipment { get; } = new UWObject?[EquipmentSlotCount];

        public UWObject?[] Backpack { get; } = new UWObject?[BackpackSlotCount];

        /// <summary>The top level as the save chains it, from the player object's link (word 3 at PlayerLinkOffset):
        /// the order RestorePlayerInv's InvRestoreNexts takes the records in, and so the order the carried things take
        /// their level numbers in on loading (UWCarriedSlots).</summary>
        public List<UWObject> Chain { get; } = new List<UWObject>();

        public static UWInventoryWorkspace Read(UWPlayerFile file)
        {
            UWInventoryWorkspace result = new UWInventoryWorkspace();
            if (file == null)
                return result;

            byte[] workspace = file.Workspace;

            for (int at = UWPlayerFile.WorkspaceHeaderSize + UWPlayerFile.SavedObjectSize;
                at + UWPlayerFile.SavedObjectSize <= workspace.Length; at += UWPlayerFile.SavedObjectSize)
            {
                UWObject item = new UWObject((ushort)UWObjectRecordCodec.ReadId(workspace, at));

                UWObjectRecordCodec.Read(workspace, at, item);
                result.Records.Add(item);
            }

            for (int slot = 0; slot < EquipmentSlotCount + BackpackSlotCount; slot++)
            {
                int number = file.Slot(slot);

                if (number < 1 || number >= result.Records.Count)
                    continue;

                if (slot < EquipmentSlotCount)
                    result.Equipment[slot] = result.Records[number];
                else
                    result.Backpack[slot - EquipmentSlotCount] = result.Records[number];
            }

            for (int record = 1; record < result.Records.Count; record++)
                result.Records[record]?.ResolveContents(result.Records);

            if (workspace.Length >= PlayerLinkOffset + 2)
                result.Chain.AddRange(UWObjectChain.WalkFrom(UWBinary.ReadU16(workspace, PlayerLinkOffset) >> 6,
                    result.Records, result.Records.Count, result.Records.Count));

            return result;
        }

        /// <summary>
        /// THE INVENTORY WRITTEN: the records renumbered from 1, the pack's eight first and then the eleven places, each
        /// depth first with what hangs off it; the slot words at slotOffset, the top level linked as a
        /// chain, the count plus one at countOffset, the records from recordOffset (record 1), the array
        /// cut or grown to them. The objects themselves are not changed: an item picked up from the world has a number from
        /// the level's list, not from this one, and the game goes on after saving. The remarks below are the first game's,
        /// where the code was found and checked.
        /// </summary>
        public static string? WriteRecords(ref byte[] plain, int countOffset, int slotOffset, int recordOffset,
            UWObject?[] equipment, UWObject?[] backpack)
        {
            if (plain.Length < recordOffset)
                return "PLAYER.DAT is too short for an inventory.";

            List<UWObject> order = new List<UWObject>();
            Dictionary<UWObject, int> index = new Dictionary<UWObject, int>();
            Dictionary<UWObject, List<UWObject>> children = new Dictionary<UWObject, List<UWObject>>();

            UWObject?[] top = new UWObject?[EquipmentSlotCount + BackpackSlotCount];

            for (int slot = 0; slot < EquipmentSlotCount; slot++)
                top[slot] = slot < equipment.Length ? equipment[slot] : null;

            for (int slot = 0; slot < BackpackSlotCount; slot++)
                top[EquipmentSlotCount + slot] = slot < backpack.Length ? backpack[slot] : null;

            // THE ORDER: first the eight backpack slots, then the eleven equipment slots, each
            // depth first with its contents - the reference's "DOS-canonical order"
            // (PlayerDatWriter.SerializeUw1Canonical). It is NOT the original's rule: UW.EXE writes the
            // player's object chain depth first in chain order and loads any order, by link and by
            // saved index (UnderworldExhumed INVSAVE.C InvSaveNexts, putInInv). So this order is ours
            // and harmless.
            List<UWObject> topEmitted = new List<UWObject>();

            for (int slot = EquipmentSlotCount; slot < top.Length; slot++)
                CollectTop(top[slot], topEmitted, order, index, children);

            for (int slot = 0; slot < EquipmentSlotCount; slot++)
                CollectTop(top[slot], topEmitted, order, index, children);

            // Ten bits for the index - the format holds no more.
            if (order.Count > 1023)
                return "Too many items for the format (" + order.Count + ").";

            byte[] written = new byte[recordOffset + (order.Count * UWObjectRecordCodec.RecordSize)];
            System.Array.Copy(plain, written, recordOffset);

            for (int slot = 0; slot < top.Length; slot++)
            {
                UWObject? item = top[slot];
                int record = item != null && index.TryGetValue(item, out int number) ? number : 0;

                UWBinary.Write16(written, slotOffset + (slot * 2), record << 6);
            }

            // Who follows whom: siblings in a chain point to each other via link.
            Dictionary<UWObject, int> successors = new Dictionary<UWObject, int>();

            foreach (KeyValuePair<UWObject, List<UWObject>> pair in children)
            {
                for (int at = 0; at < pair.Value.Count; at++)
                    successors[pair.Value[at]] = at + 1 < pair.Value.Count ? index[pair.Value[at + 1]] : 0;
            }

            // THE TOP LEVEL IS ITSELF A CHAIN. The original walks the chain from record one and stops
            // at the first record without a link, so a zero link everywhere would leave only what sits in
            // record one (the crown in the helmet slot). The slot table alone is not enough for the
            // original; our own loader only reads that. So every top-level item points to the next one,
            // as in a SAVE3 written by the original.
            for (int at = 0; at < topEmitted.Count; at++)
                successors[topEmitted[at]] = at + 1 < topEmitted.Count ? index[topEmitted[at + 1]] : 0;

            HashSet<UWObject> topSet = new HashSet<UWObject>(topEmitted);

            // THE NUMBER OF RECORDS PLUS ONE is at 0xD2, sixteen bits, in plain text.
            // The original reads from it how many records to load. Checked on all four of the
            // user's save games (15, 29, 63 and 67 records - each stores
            // one more).
            UWBinary.Write16(written, countOffset, order.Count + 1);

            for (int at = 0; at < order.Count; at++)
            {
                UWObject item = order[at];
                int offset = recordOffset + (at * UWObjectRecordCodec.RecordSize);

                int writtenId = item.ID & 0x1FF;

                // AN OPEN SACK AT THE TOP OF THE INVENTORY IS WRITTEN CLOSED. A container of
                // classes 128 to 139 knows its open state via bit 0 of the object number. The
                // original closes every bag it has open before it saves - the open one and those
                // it was opened from, nested ones included (UnderworldExhumed INVSAVE.C
                // makePlayerInvCopy -> BAGS.C FixBagArea, CloseAllBags, MakeBagClose: an odd
                // inclass below 12 loses its bit). We never set the bit when a bag is opened (only the
                // picture changes, UWObjectIds.OpenPicture), so no bag the player opened can reach this
                // file open, nested or not; an odd number only comes from the data, and only at
                // the top is it closed here. 143, the rune bag, is outside 128 to 139.
                if (topSet.Contains(item) && UWObjectIds.HasOpenPicture(writtenId)
                    && (writtenId & 0x1) != 0)
                    writtenId &= ~0x1;

                int next = successors.ContainsKey(item) ? successors[item] : 0;

                // Quantity field: a real quantity stays, a special link points to the
                // new number of the first thing held - or to nothing.
                int special = item.Quantity;

                if (!item.HasQuantity)
                {
                    List<UWObject> kids;

                    special = children.TryGetValue(item, out kids) && kids.Count > 0
                        ? index[kids[0]] : 0;
                }

                // The record itself is UWObjectRecordCodec's (the same eight bytes as in the level's object list).
                UWObjectRecordCodec.Write(written, offset, item, writtenId, next, special);
            }

            plain = written;

            return null;
        }

        /// <summary>A top-level slot: records it for the top-level chain
        /// and adds it together with its contents.</summary>
        private static void CollectTop(UWObject? item, List<UWObject> top, List<UWObject> order,
            Dictionary<UWObject, int> index, Dictionary<UWObject, List<UWObject>> children)
        {
            if (item == null || index.ContainsKey(item))
                return;

            top.Add(item);
            CollectInventory(item, order, index, children);
        }

        /// <summary>Adds a thing and everything hanging off it to the order.
        /// Numbers start at one; the format has no record zero.</summary>
        private static void CollectInventory(UWObject item, List<UWObject> order,
            Dictionary<UWObject, int> index, Dictionary<UWObject, List<UWObject>> children)
        {
            if (item == null || index.ContainsKey(item))
                return;

            order.Add(item);
            index[item] = order.Count;

            // A carried thing holds everything in its list, a trap's or trigger's target too (UWObject.ResolveContentsDeep).
            List<UWObject> kids = new List<UWObject>();

            if (!item.HasQuantity)
            {
                foreach (UWObject held in item.Contents)
                {
                    if (held != null)
                        kids.Add(held);
                }
            }

            if (kids.Count == 0)
                return;

            children[item] = kids;

            foreach (UWObject kid in kids)
                CollectInventory(kid, order, index, children);
        }

        /// <summary>
        /// The inventory into the PLAYER.DAT record of either game: the count word
        /// and the workspace laid out as one array - the count at 0, the workspace from 2 - written by
        /// WriteRecords (slots at 2 + 0x23, record 1 at 2 + 0x5B + 8, as UWPlayerFile reads them); then the
        /// player object's link (word 3, bits 6-15) points at record 1 when there is one (the original walks the chain from there, INVSAVE.C), and the record's
        /// running weight at 0x4A takes carriedWeight. Returns null or what failed.
        /// </summary>
        public static string? WriteInto(UWPlayerFile file, UWObject?[] equipment, UWObject?[] backpack, int carriedWeight)
        {
            if (file == null || file.Workspace.Length < UWPlayerFile.WorkspaceHeaderSize)
                return "no workspace to write into";

            // At least the header and the empty record 0 (a workspace made for a new character
            // can hold the header alone; UWPlayerFile.NewWorkspaceSize).
            byte[] data = new byte[CountWordSize + System.Math.Max(file.Workspace.Length, UWPlayerFile.WorkspaceHeaderSize + UWPlayerFile.SavedObjectSize)];

            System.Array.Copy(file.Workspace, 0, data, CountWordSize, file.Workspace.Length);

            string? error = WriteRecords(ref data, 0, CountWordSize + UWPlayerFile.SlotsOffset,
                CountWordSize + UWPlayerFile.WorkspaceHeaderSize + UWPlayerFile.SavedObjectSize,
                equipment, backpack);

            if (error != null)
                return error;

            int count = UWBinary.ReadU16(data, 0);
            byte[] workspace = new byte[data.Length - CountWordSize];

            System.Array.Copy(data, CountWordSize, workspace, 0, workspace.Length);

            int link = UWBinary.ReadU16(workspace, PlayerLinkOffset);

            UWBinary.Write16(workspace, PlayerLinkOffset, (link & 0x3F) | ((count > 1 ? 1 : 0) << 6));
            file.SetWorkspace(count, workspace);
            file.WriteWeight(carriedWeight);

            return null;
        }

        /// <summary>The count word before the workspace in PLAYER.DAT.</summary>
        public const int CountWordSize = 2;

        /// <summary>The player object's word 3 in the workspace: its link, the head of the carried chain.</summary>
        public const int PlayerLinkOffset = 6;

        /// <summary>
        /// Gives every record its picture (UWObjectAppearance, as UWObjectFactory does for an object made
        /// during play). Without it a
        /// carried object put down in the world has no picture to be drawn with: the object builder skips
        /// an object without one.
        /// </summary>
        public void AssignPictures(UWTextures textures)
        {
            for (int record = 1; record < Records.Count; record++)
            {
                if (Records[record] != null)
                    UWObjectAppearance.Apply(Records[record], textures, null);
            }
        }
    }
}
