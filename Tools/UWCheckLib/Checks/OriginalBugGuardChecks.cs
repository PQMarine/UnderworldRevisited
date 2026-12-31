using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// BUGS OF THE ORIGINAL THAT OURS AVOIDS: guards, so
    /// that a later change cannot bring them back.
    ///
    /// D, THE DISK VERSION'S INVENTORY BUG: there a full level could cost carried objects on a level
    /// change. Ours keeps the inventory apart; arriving, it takes its numbers and culls only far,
    /// worthless world objects to make room (UWWorldEdit.ArriveInLevel, UWObjectLimitRules.
    /// MakeRoomForInventory), as the CD version does.
    ///
    /// E1, THE STACK SPLIT LEAK (UnderworldExhumed issue 9): the original cuts a floor stack for
    /// "Move how many?" before it weighs the part, and on "too heavy" the new record of the cut
    /// stays allocated and unreachable - "Problems in object list" on loading. Ours weighs first
    /// (UWSessionHand.Take: UWPickupRules.Check before UWInventoryModel.TakeFromStack), and the
    /// level writer numbers world objects from the reachable ones and the file's free list, so a
    /// split never leaves a slot that is neither free nor reachable.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckOriginalBugGuards(CheckContext context)
        {
            Check.Group("Bugs of the original already avoided (bug plan D, E1)");

            DataImport data = context.Data;
            UWLevel level = data.Session.World.Levels != null && data.Session.World.Levels.Count > 1 ? data.Session.World.Levels[1] : null;

            if (level == null || level.TileData == null || data.GameData.CommonObjectProperties == null)
            {
                Check.Fail("bug guards", "no level 2 or no COMOBJ.DAT");

                return;
            }

            // E2 first: it builds blocks from the level as loaded, which D and E1 then change.
            CheckLeakedCopyTidy(context, level);
            CheckDebrisSpell(data.GameData.CommonObjectProperties);
            CheckFullLevelInventoryGuard(data, level);
            CheckStackSplitGuard(context, data, level);
        }

        /// <summary>
        /// E2: an artificial leak in the block of level 2 as the original leaves one - a static slot off
        /// the free list holding a copy of a stack lying in a tile, itself in no tile - and an unknown
        /// orphan (the same slot holding no stack). With deviations.tidyLeakedObjects the writer frees
        /// the copy on top of the free list and the balance is whole again; without it the block stays
        /// as it was; the unknown orphan stays either way, with a warning.
        /// </summary>
        private void CheckLeakedCopyTidy(CheckContext context, UWLevel level)
        {
            string arkPath = context.DataPath != null ? Path.Combine(context.DataPath, "LEV.ARK") : null;

            if (arkPath == null || !File.Exists(arkPath) || Session.Rules == null)
            {
                Check.Fail("bug guard E2", "no LEV.ARK or no rules");

                return;
            }

            byte[] ark = File.ReadAllBytes(arkPath);
            uint offset = BitConverter.ToUInt32(ark, 2 + (UWLevArkFile.Uw1.MapBlock(level.LevelNumber - 1) * 4));
            byte[] clean = new byte[UWLevArkFile.Uw1.BlockSize];

            Array.Copy(ark, (int)offset, clean, 0, clean.Length);

            // A stack lying in a tile to copy, and the top of the static free list to leak into.
            HashSet<UWObject> inTiles = new HashSet<UWObject>();

            foreach (UWTile tile in level.TileData)
            {
                if (tile != null && tile.ObjectsInTile != null)
                    inTiles.UnionWith(tile.ObjectsInTile);
            }

            int stack = -1;

            for (int index = UWLevArkLayout.MobileCount; index < UWLevArkLayout.ObjectCount && stack < 0; index++)
            {
                int at = UWLevArkLayout.ObjectOffset(index);
                int count = UWObjectRecordCodec.ReadQuantityOrLink(clean, at);

                if (UWObjectRecordCodec.ReadIsQuantity(clean, at) && count > 1 && count < UWObject.SpecialPropertyThreshold
                    && level.Masterlist != null && index < level.Masterlist.Count && inTiles.Contains(level.Masterlist[index]))
                    stack = index;
            }

            List<int> free = UWLevArkCodec.ReadStaticFreeList(clean, 0);

            if (stack < 0 || free.Count == 0)
            {
                Check.Fail("bug guard E2", "level 2 has no stack in a tile or no free static slot");

                return;
            }

            int leak = free[free.Count - 1];
            int leakAt = UWLevArkLayout.ObjectOffset(leak);
            byte[] leaked = (byte[])clean.Clone();

            Array.Copy(leaked, UWLevArkLayout.ObjectOffset(stack), leaked, leakAt, UWLevArkLayout.StaticRecordSize);
            UWBinary.Write16(leaked, leakAt + 4, UWBinary.Read16(leaked, leakAt + 4) & 0x3F);
            free.RemoveAt(free.Count - 1);
            UWLevArkCodec.WriteStaticFreeList(leaked, 0, free);

            List<int> unknownCopies;

            Check.Str("guard E2: the leaked copy of stack " + stack + " in slot " + leak + " is found, nothing else",
                string.Join(",", UWLevelWriter.FindLeakedCopies(leaked, null, out unknownCopies)) + " / " + string.Join(",", unknownCopies),
                leak + " / ");
            Check.Int("guard E2: ... the leaked block is one short of the balance", SlotBalance(leaked), SlotBalance(clean) - 1);

            UWRulesDeviations deviations = Session.Rules.Deviations;
            bool before = deviations.TidyLeakedObjects;

            // The level as it is read from those bytes: the leaked slot is not on its free list either (the writer goes
            // by the level's own list, slots at creation).
            bool wasFree = level.ClaimStaticSlot(leak);

            try
            {
                deviations.TidyLeakedObjects = true;

                byte[] tidied = Session.LevelWriter.BuildBlock(level, leaked);
                List<int> freeAfter = UWLevArkCodec.ReadStaticFreeList(tidied, 0);

                Check.Int("guard E2: saved with the fix, the balance is whole", SlotBalance(tidied), SlotBalance(clean));
                Check.Int("guard E2: ... the copy's slot on top of the free list",
                    freeAfter.Count > 0 ? freeAfter[freeAfter.Count - 1] : -1, leak);

                deviations.TidyLeakedObjects = false;
                Check.Bool("guard E2: saved without it, the block stays as the original wrote it",
                    SameBytes(Session.LevelWriter.BuildBlock(level, leaked), leaked), true);

                // An orphan that holds no stack: left alone and reported, with the fix on.
                byte[] unknown = (byte[])leaked.Clone();

                UWBinary.Write16(unknown, leakAt, UWBinary.Read16(unknown, leakAt) & ~UWObjectRecordCodec.IsQuantityBit);
                UWBinary.Write16(unknown, leakAt + 6, 0);
                deviations.TidyLeakedObjects = true;
                Session.LevelWriter.Warnings.Clear();

                byte[] kept = Session.LevelWriter.BuildBlock(level, unknown);

                Check.Bool("guard E2: an orphan that holds no stack stays, with a warning",
                    SameBytes(kept, unknown) && Session.LevelWriter.Warnings.Exists(line => line.Contains("neither free nor reachable")), true);
                Session.LevelWriter.Warnings.Clear();
            }
            finally
            {
                deviations.TidyLeakedObjects = before;

                if (wasFree)
                    level.ReturnStaticSlot(leak);
            }
        }

        /// <summary>
        /// THE DEBRIS THAT KEEPS A POTION'S SPELL (UWObjectDamageRules.DebrisLosesSpellApplied):
        /// a potion as the levels carry it (the quantity bit, flags 12 with the enchanted
        /// bit, 512 plus rune spell 30 in the quantity field) becomes a fresh pile, as the blast and a
        /// smashed thing leave one, and a pile in place, as a thing in flight becomes one. With
        /// deviations.debrisLosesSpell no pile carries a spell; without it both carry the potion's
        /// spell, uncharged, as the original's SET_ITEM keeps it. A pile of something without the
        /// quantity bit (a wand) keeps nothing either way.
        /// </summary>
        private void CheckDebrisSpell(UWCommonObjectProperties common)
        {
            if (Session.Rules == null)
            {
                Check.Fail("debris spell", "no rules");

                return;
            }

            const int Potion = 0xBB;
            const int Wand = 0x98;
            const int SpellField = 512 + 30;
            int debris = UWObjectDamageRules.FirstDebrisObjectId;

            UWObject MakePotion()
            {
                UWObject potion = new UWObjectFactory(common, null).Create(Potion);

                potion.HasQuantity = true;
                potion.Quantity = SpellField;
                potion.Flags = 12;

                return potion;
            }

            string SpellOf(UWObject pile)
            {
                UWObject spell = Session.ObjectMechanics.FindSpellObject(pile);

                return spell != null ? "spell " + (spell.Quantity & 0x3F) : "none";
            }

            UWRulesDeviations deviations = Session.Rules.Deviations;
            bool before = deviations.DebrisLosesSpell;

            try
            {
                Check.Str("debris spell: the potion itself carries rune spell 30", SpellOf(MakePotion()), "spell 30");

                foreach (bool fix in new[] { false, true })
                {
                    deviations.DebrisLosesSpell = fix;

                    string expected = fix ? "none" : "spell 30";
                    string which = fix ? "with the fix" : "as the original";
                    UWObject fresh = new UWObjectFactory(common, null).Create(debris);

                    Session.ObjectDamageRules.CarryIntoPile(MakePotion(), fresh, common);
                    Check.Str("debris spell " + which + ": the fresh pile of a blast", SpellOf(fresh), expected);

                    UWObject inPlace = MakePotion();

                    inPlace.ID = (ushort)debris;
                    Session.ObjectDamageRules.DropCarriedSpell(inPlace, common);
                    Check.Str("debris spell " + which + ": the pile a thing in flight becomes", SpellOf(inPlace), expected);

                    UWObject freshPile = new UWObjectFactory(common, null).Create(debris);

                    Check.Bool("debris spell " + which + ": ... the dropped spell leaves a plain pile's quantity",
                        !fix || (inPlace.HasQuantity == freshPile.HasQuantity && inPlace.Quantity == freshPile.Quantity
                            && !inPlace.IsEnchanted), true);

                    UWObject wand = new UWObjectFactory(common, null).Create(Wand);
                    UWObject wandPile = new UWObjectFactory(common, null).Create(debris);

                    wand.HasQuantity = false;
                    wand.Quantity = 5;
                    Session.ObjectDamageRules.CarryIntoPile(wand, wandPile, common);
                    Check.Str("debris spell " + which + ": a wand's pile keeps nothing", SpellOf(wandPile), "none");
                }
            }
            finally
            {
                deviations.DebrisLosesSpell = before;
            }
        }

        /// <summary>
        /// D: level 2 filled to the last static slot, far junk and far keys among the filling, near
        /// junk around the player; a large inventory (a sack of twenty and thirty loose things, keys
        /// among them) arrives. No carried object goes, nothing near the player goes, no key goes,
        /// nothing that holds against the highest culling range goes, and afterwards level and
        /// inventory fit the static slots.
        /// </summary>
        private void CheckFullLevelInventoryGuard(DataImport data, UWLevel level)
        {
            UWCommonObjectProperties properties = data.GameData.CommonObjectProperties;
            UWWorldEdit edit = new UWWorldEdit(new UWTileQueries(level, data, Session));
            int highestRange = UWObjectLimitRules.CullRange + UWLiquidCulling.RangeDice - 1;
            int junk = FindCullableId(properties, highestRange);
            UWTilePos player = FirstOpenTile(level, 32, 32);

            if (junk < 0 || !player.IsOnMap)
            {
                Check.Fail("bug guard D", "no cullable object id or no open tile on level 2");

                return;
            }

            Check.Bool("guard D: a key holds against the highest culling range",
                UWObjectLimitRules.IsTenacious(new UWObject(0x100), highestRange, properties), true);

            // The level to its last static slot: near junk first, then far junk with a key every 25th.
            int mobile;
            int staticCount;

            UWObjectLimitRules.CountUsage(level, out mobile, out staticCount);

            List<UWObject> near = new List<UWObject>();
            List<UWObject> farKeys = new List<UWObject>();
            int toFill = UWObjectLimitRules.StaticSlots - staticCount;
            int placed = 0;

            for (int y = 0; y < UWWorldScale.TilesPerAxis && placed < toFill; y++)
            {
                for (int x = 0; x < UWWorldScale.TilesPerAxis && placed < toFill; x++)
                {
                    UWTile tile = level.GetTile(x, y);

                    if (tile == null || tile.TileType != UWTile.TileTypeEnum.open)
                        continue;

                    bool far = UWObjectLimitRules.TileQualifies(x, y, player.X, player.Y, UWObjectLimitRules.CullRange);

                    for (int per = 0; per < 4 && placed < toFill; per++)
                    {
                        bool key = far && placed % 25 == 24;
                        UWObject fill = new UWObjectFactory(properties, null).Create(key ? 0x100 : junk);

                        if (edit.Place(fill, x, y, 3, 3, 0, false, UWWorldEdit.Arrival.Created)
                            != UWWorldEdit.PlaceResult.Placed)
                            continue;

                        placed++;

                        if (!far)
                            near.Add(fill);
                        else if (key)
                            farKeys.Add(fill);
                    }
                }
            }

            UWObjectLimitRules.CountUsage(level, out mobile, out staticCount);
            Check.Int("guard D: level 2 holds an object in every static slot", staticCount, UWObjectLimitRules.StaticSlots);

            // The inventory: a sack of twenty, thirty loose things, every tenth a key.
            UWObject sack = new UWObjectFactory(properties, null).Create(UWObjectIds.FirstContainer);

            sack.HasQuantity = false;
            sack.Quantity = 0;

            for (int at = 0; at < 20; at++)
                sack.Contents.Add(new UWObjectFactory(properties, null).Create(1 + (at % 2)));

            List<UWObject> chain = new List<UWObject> { sack };

            for (int at = 0; at < 30; at++)
                chain.Add(new UWObjectFactory(properties, null).Create(at % 10 == 9 ? 0x100 : 1));

            HashSet<UWObject> carried = new HashSet<UWObject>(chain);

            carried.UnionWith(sack.Contents);

            int carriedCount = UWObjectLimitRules.CountObjects(chain);
            List<UWObject> removed = new List<UWObject>();
            List<UWTilePos> removedAt = new List<UWTilePos>();

            edit.ObjectRemoved += obj =>
            {
                removed.Add(obj);
                removedAt.Add(new UWTilePos(obj.TileX, obj.TileY));
            };

            int culled = edit.ArriveInLevel(chain, carriedCount, player.X, player.Y);

            Check.Bool("guard D: arriving with " + carriedCount + " carried objects in a full level culls (" + culled + ")",
                culled > 0 && culled == removed.Count, true);
            Check.Bool("guard D: ... no carried object among them", removed.TrueForAll(obj => !carried.Contains(obj)), true);
            Check.Bool("guard D: ... the inventory whole, the sack with its twenty",
                chain.Count == 31 && sack.Contents.Count == 20 && UWObjectLimitRules.CountObjects(chain) == carriedCount, true);

            bool farOnly = true;

            for (int at = 0; at < removedAt.Count; at++)
                farOnly &= UWObjectLimitRules.TileQualifies(removedAt[at].X, removedAt[at].Y, player.X, player.Y,
                    UWObjectLimitRules.CullRange);

            Check.Bool("guard D: ... only from tiles beyond the culling distance", farOnly, true);
            Check.Bool("guard D: ... nothing near the player", near.TrueForAll(obj => !removed.Contains(obj)), true);
            Check.Bool("guard D: ... no key of the level (" + farKeys.Count + " far ones)",
                farKeys.Count > 0 && farKeys.TrueForAll(obj => !removed.Contains(obj)), true);
            Check.Bool("guard D: ... nothing that holds against the highest culling range",
                removed.TrueForAll(obj => !UWObjectLimitRules.IsTenacious(obj, highestRange, properties)), true);

            UWObjectLimitRules.CountUsage(level, out mobile, out staticCount);
            Check.Bool("guard D: ... until level and inventory fit (" + staticCount + " + " + carriedCount + ")",
                staticCount + carriedCount <= UWObjectLimitRules.StaticSlots, true);

            edit.LeaveLevel(chain);
        }

        /// <summary>
        /// E1: a floor stack of sling stones on level 2, the player able to carry a few. Taking more
        /// than he can is refused before anything is cut, and the saved block stays the same; taking
        /// one cuts the stack, keeps the count, and the saved block holds no slot that is neither
        /// free nor reachable - nor after the piece is put down elsewhere.
        /// </summary>
        private void CheckStackSplitGuard(CheckContext context, DataImport data, UWLevel level)
        {
            string arkPath = context.DataPath != null ? Path.Combine(context.DataPath, "LEV.ARK") : null;

            if (arkPath == null || !File.Exists(arkPath) || data.Session.PlayerState.Record.FileUw1 == null)
            {
                Check.Fail("bug guard E1", "no LEV.ARK or no player");

                return;
            }

            UWCommonObjectProperties properties = data.GameData.CommonObjectProperties;
            byte[] ark = File.ReadAllBytes(arkPath);
            uint offset = BitConverter.ToUInt32(ark, 2 + (UWLevArkFile.Uw1.MapBlock(level.LevelNumber - 1) * 4));
            byte[] original = new byte[UWLevArkFile.Uw1.BlockSize];

            Array.Copy(ark, (int)offset, original, 0, original.Length);

            // A character with 400 tenth-stones, as in the pickup check; the runner reloads afterwards.
            UWPlayerRecordUw1 strong = UWPlayerRecordUw1.FromPlain(data.Session.PlayerState.Record.FileUw1.ToPlain());

            UWBinary.Write16(strong.Record, UWPlayerRecordLayout.MaxWeight, 400);
            data.Session.PlayerState.Record.Replace(strong);

            UWInventoryModel model = new UWInventoryModel(() => data, () => null, Session);
            int stone = UWObjectMechanics.SlingStoneObjectId;
            int capacity = data.Session.PlayerState.Record.FileUw1.MaxWeight - model.GetCarriedTenthStones();
            UWCommonObjectProperties.Entry entry;

            if (!properties.TryGet(stone, out entry) || entry.MassTenthStones <= 0 || capacity <= 0)
            {
                Check.Fail("bug guard E1", "no sling stone mass or no capacity");

                return;
            }

            UWWorldEdit edit = new UWWorldEdit(new UWTileQueries(level, data, Session));
            UWTilePos at = FirstOpenTile(level, 32, 32);
            UWTilePos elsewhere = FirstOpenTile(level, at.X + 1, at.Y);
            int stackSize = (capacity / entry.MassTenthStones) + 3;
            UWObject stack = new UWObjectFactory(properties, null).Create(stone);

            stack.HasQuantity = true;
            stack.Quantity = (ushort)stackSize;

            if (!at.IsOnMap || !elsewhere.IsOnMap
                || edit.Place(stack, at.X, at.Y, 3, 3, 0, false,
                    UWWorldEdit.Arrival.Created) != UWWorldEdit.PlaceResult.Placed)
            {
                Check.Fail("bug guard E1", "the stack found no open tile on level 2");

                return;
            }

            UWLevel carriedBefore = Session.World.CurrentLevel;

            Session.World.CurrentLevel = level;

            try
            {
                byte[] before = Session.LevelWriter.BuildBlock(level, original);
                int balance = SlotBalance(before);
                int reach = ReachableSlots(before);

                // Too heavy: refused by the weight check, which comes before any cut.
                int tooMany = stackSize - 1;

                Check.Int("guard E1: " + tooMany + " of " + stackSize + " stones near the weight limit are too heavy",
                    (int)Session.PickupRules.Check(stack, tooMany, true, model).Outcome, (int)UWPickupRules.Outcome.TooHeavy);
                Check.Int("guard E1: ... the stack untouched", stack.Quantity, stackSize);
                Check.Bool("guard E1: ... and the saved block is the same as before",
                    SameBytes(Session.LevelWriter.BuildBlock(level, original), before), true);

                // One stone fits: the cut keeps the count, and no slot leaks.
                Check.Bool("guard E1: one stone can be taken", Session.PickupRules.Check(stack, 1, true, model).CanTake, true);
                Check.Bool("guard E1: ... cut from the stack", model.TakeFromStack(stack, 1), true);
                Check.Int("guard E1: ... stack and pointer hold the whole count",
                    stack.Quantity + (model.CursorItem != null ? model.CursorItem.Quantity : 0), stackSize);

                byte[] cut = Session.LevelWriter.BuildBlock(level, original);

                Check.Int("guard E1: ... the saved block: reachable plus free slots as before", SlotBalance(cut), balance);
                Check.Int("guard E1: ... the same objects reachable (the piece is on the pointer)", ReachableSlots(cut), reach);

                // Put down on the next tile: one slot more reachable, one less free, the balance held.
                UWObject piece = model.CursorItem;

                Check.Bool("guard E1: the piece put down elsewhere",
                    piece != null && edit.Place(piece, elsewhere.X, elsewhere.Y, 3, 3,
                        0, false, UWWorldEdit.Arrival.PutDown)
                    == UWWorldEdit.PlaceResult.Placed, true);

                byte[] down = Session.LevelWriter.BuildBlock(level, original);

                Check.Int("guard E1: ... the saved block: one more reachable", ReachableSlots(down), reach + 1);
                Check.Int("guard E1: ... reachable plus free slots as before", SlotBalance(down), balance);

                edit.Remove(piece);
                edit.Remove(stack);
            }
            finally
            {
                Session.World.CurrentLevel = carriedBefore;
            }
        }

        /// <summary>An object id the culling test can take even at its highest range, for filler.</summary>
        private static int FindCullableId(UWCommonObjectProperties properties, int highestRange)
        {
            for (int id = 0xB0; id < 0x140; id++)
            {
                UWCommonObjectProperties.Entry entry;

                if (!properties.TryGet(id, out entry))
                    continue;

                if (!UWObjectLimitRules.IsTenacious(new UWObject((ushort)id), highestRange, properties))
                    return id;
            }

            return -1;
        }

        /// <summary>The first open tile from the given one on, row by row; off the map when none.</summary>
        private static UWTilePos FirstOpenTile(UWLevel level, int fromX, int fromY)
        {
            for (int at = (fromY * UWWorldScale.TilesPerAxis) + fromX; at < UWLevArkLayout.TileCount; at++)
            {
                int x = at % UWWorldScale.TilesPerAxis;
                int y = at / UWWorldScale.TilesPerAxis;
                UWTile tile = level.GetTile(x, y);

                if (tile != null && tile.TileType == UWTile.TileTypeEnum.open)
                    return new UWTilePos(x, y);
            }

            return new UWTilePos(-1, -1);
        }

        /// <summary>Slots a block reaches from its tiles - chains and, without the quantity bit,
        /// the special link - as the original's object list check walks them.</summary>
        private static int ReachableSlots(byte[] block)
        {
            HashSet<int> reach = new HashSet<int>();
            Stack<int> stack = new Stack<int>();

            for (int tile = 0; tile < UWLevArkLayout.TileCount; tile++)
            {
                int head = (int)(BitConverter.ToUInt32(block, tile * UWLevArkLayout.TileRecordSize)
                    >> UWLevArkLayout.TileFirstObjectShift);

                if (head != 0)
                    stack.Push(head);
            }

            while (stack.Count > 0)
            {
                int index = stack.Pop();

                if (index <= 0 || index >= UWLevArkLayout.ObjectCount || !reach.Add(index))
                    continue;

                int offset = UWLevArkLayout.ObjectOffset(index);
                int next = UWObjectRecordCodec.ReadLink(block, offset);
                int special = UWObjectRecordCodec.ReadQuantityOrLink(block, offset);

                if (next != 0)
                    stack.Push(next);

                if (!UWObjectRecordCodec.ReadIsQuantity(block, offset) && special != 0)
                    stack.Push(special);
            }

            return reach.Count;
        }

        /// <summary>Reachable slots plus both free lists: a leak lowers it, a slot both free and
        /// reachable raises it.</summary>
        private static int SlotBalance(byte[] block)
        {
            return ReachableSlots(block) + UWLevArkCodec.ReadMobileFreeList(block, 0).Count
                + UWLevArkCodec.ReadStaticFreeList(block, 0).Count;
        }
    }
}
