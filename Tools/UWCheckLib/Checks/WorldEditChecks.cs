using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE ONE PLACE WHERE A LEVEL'S OBJECT LISTS CHANGE:
    /// UWWorldEdit on level 1 of the loaded world - a slot reserved and given back, an object
    /// placed, moved, forgotten and removed with the tile chain, the free lists and the events
    /// in step, the culling of a full level. The world is changed; the runner reloads it.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>EFFECT.C update_animobj and toast_animobj: only listed class-7
        /// objects animate; a finite length runs out and the object goes when its class has
        /// flag 0x20 (the blood splash saved right after a blow).</summary>
        private static void CheckAnimationFate()
        {
            Check.Group("Animation list fate (EFFECT.C update_animobj, toast_animobj)");

            List<UWObject> master = new List<UWObject>();

            for (int at = 0; at < 8; at++)
                master.Add(new UWObject(0x1C0));

            byte[] block = new byte[UWAnimationOverlay.BlockLength];

            // Object 5 for ever, object 6 with two frames left.
            UWBinary.Write16(block, 0, 5 << 6);
            UWBinary.Write16(block, 2, 0xFFFF);
            UWBinary.Write16(block, 6, 6 << 6);
            UWBinary.Write16(block, 8, 2);

            // Load takes offset 0 for a missing block, so the block sits at 1.
            byte[] padded = new byte[UWAnimationOverlay.BlockLength + 1];

            System.Array.Copy(block, 0, padded, 1, block.Length);

            UWAnimationOverlay list = UWAnimationOverlay.Load(padded, 1, master);

            ExpectBool("the block loads with two entries", list.IsLoaded && list.Entries.Count == 2, true);

            const int RemoveAndCycle = 0x21;

            ExpectInt("listed for ever: animates", (int)list.GetFate(master[5], true, RemoveAndCycle, out int _),
                (int)UWAnimationOverlay.Fate.Forever);
            ExpectInt("two frames left: plays out and goes", (int)list.GetFate(master[6], true, RemoveAndCycle, out int length),
                (int)UWAnimationOverlay.Fate.ExpiresAndGoes);
            ExpectInt("... with its length", length, 2);
            ExpectInt("a class without flag 0x20 stops instead", (int)list.GetFate(master[6], true, 0x01, out int _),
                (int)UWAnimationOverlay.Fate.ExpiresAndStops);
            ExpectInt("the level's object off the list stands still", (int)list.GetFate(master[7], true, RemoveAndCycle, out int _),
                (int)UWAnimationOverlay.Fate.StandsStill);
            ExpectInt("a view-only effect keeps its own clock", (int)list.GetFate(new UWObject(0x1C0), false, RemoveAndCycle, out int _),
                (int)UWAnimationOverlay.Fate.Forever);
            ExpectInt("an unloaded list leaves everything animating",
                (int)new UWAnimationOverlay().GetFate(master[7], true, RemoveAndCycle, out int _), (int)UWAnimationOverlay.Fate.Forever);
        }

        private void CheckWorldEdit(CheckContext context)
        {
            Check.Group("World edit (UWWorldEdit: slots, tile chain, events)");

            DataImport data = context.Data;
            UWLevel level = data.Session.World.Levels != null && data.Session.World.Levels.Count > 0 ? data.Session.World.Levels[0] : null;

            if (level == null || level.TileData == null)
            {
                Check.Fail("world edit", "no level 1");

                return;
            }

            UWTileQueries queries = new UWTileQueries(level, data, Session);
            UWWorldEdit edit = new UWWorldEdit(queries);
            List<string> events = new List<string>();

            edit.ObjectPlaced += (obj, x, y) => events.Add(string.Format("placed {0:X} {1}/{2}", obj.ID, x, y));
            edit.ObjectRemoved += obj => events.Add(string.Format("removed {0:X}", obj.ID));
            edit.ObjectMoved += (obj, fromX, fromY, toX, toY) =>
                events.Add(string.Format("moved {0:X} {1}/{2} {3}/{4}", obj.ID, fromX, fromY, toX, toY));
            edit.LevelCleared += () => events.Add("cleared");

            UWTilePos first;
            UWTilePos second;
            UWTilePos solid;

            if (!FindWorldEditTiles(queries, out first, out second, out solid))
            {
                Check.Fail("world edit", "level 1 has no two dry open tiles");

                return;
            }

            CheckWorldEditPlacement(data, level, edit, events, first, second, solid);
            CheckWorldEditOrder(context, level, edit, first, second);
            CheckWorldEditCreature(data, level, edit, events, first);
            CheckWorldEditFullLevel(data, level, edit, events, first);
            CheckWorldEditListsAgree(level);
            CheckWorldEditEffects(data, level, edit, events, first);
            CheckLevelChangeOrder(data);
            CheckSlotsAtCreation(context);
            CheckWorldEditWipe(data, level, edit, events, first);
        }

        /// <summary>
        /// SLOTS AT CREATION, on level 3 of a world of
        /// its own: a thing has its number from the moment it joins the level, keeps it while the player carries it,
        /// and gives it back when it is destroyed - to the next new thing, as the original's Obj_Free and Obj_Alloc
        /// pass it on. The file: a level in which only the inventory took its slots comes back byte for byte, the
        /// carried things' slots are free in it and on top again, and the writer numbers only what no placement saw.
        /// </summary>
        private void CheckSlotsAtCreation(CheckContext context)
        {
            UWGameSession before = Session;

            try
            {
                const int LevelIndex = 2;

                DataImport data = context.Data;
                UWGameSession session = UWSaveCodec.Load(data.GameData, null);
                UWLevel level = session.World.Levels.Count > LevelIndex ? session.World.Levels[LevelIndex] : null;
                UWTileQueries queries = level != null ? new UWTileQueries(level, data, Session) : null;
                UWTilePos first = default(UWTilePos);
                UWTilePos second = default(UWTilePos);
                UWTilePos solid;
                UWObject old = null;

                if (level == null || level.FreeStaticSlots == null || level.FreeStaticSlots.Count < 16
                    || !FindWorldEditTiles(queries, out first, out second, out solid))
                {
                    Check.Fail("slots at creation", "level 3 has no free list or no two dry open tiles");

                    return;
                }

                foreach (UWTile tile in level.TileData)
                {
                    if (old != null || tile == null || tile.ObjectsInTile == null)
                        continue;

                    old = tile.ObjectsInTile.Find(at => at != null && !(at is UWNpc) && at.ID > 0 && at.ID < UWObjectIds.FirstContainer
                        && UWLevArkLayout.IsStaticSlot(level.Masterlist.IndexOf(at)));
                }

                if (old == null)
                {
                    Check.Fail("slots at creation", "level 3 has no lying thing");

                    return;
                }

                UWCommonObjectProperties properties = data.GameData.CommonObjectProperties;
                byte[] original = session.World.Ark.ReadBlock(session.Game.LevArk.MapBlock(LevelIndex));
                List<int> fileFree = UWLevArkCodec.ReadStaticFreeList(original, 0);
                UWWorldEdit edit = new UWWorldEdit(queries);
                List<UWObject> carried = new List<UWObject>();

                edit.CarriedRoots = () => carried;

                // The inventory arrives: a sack with two things in it and a dagger.
                UWObject sack = new UWObjectFactory(properties, null).Create(UWObjectIds.FirstContainer);

                sack.HasQuantity = false;
                sack.Quantity = 0;
                sack.Contents.Add(new UWObjectFactory(properties, null).Create(1));
                sack.Contents.Add(new UWObjectFactory(properties, null).Create(2));

                UWObject dagger = new UWObjectFactory(properties, null).Create(3);

                carried.Add(sack);
                carried.Add(dagger);
                edit.ArriveInLevel(carried, UWObjectLimitRules.CountObjects(carried), first.X, first.Y);

                Check.Bool("slots at creation: a level in which only the inventory took its slots is saved byte for byte",
                    SameBlock(Session.LevelWriter.BuildBlock(level, original), original), true);

                // A carried thing put down brings its number along, and takes it along again when it is picked up.
                int daggerSlot = dagger.SlotIndex;
                bool put = edit.Place(dagger, first.X, first.Y, 3, 3, 0, false, UWWorldEdit.Arrival.PutDown) == UWWorldEdit.PlaceResult.Placed;

                carried.Remove(dagger);
                Check.Bool("slots at creation: a carried thing put down lies in the slot it was carried in (" + daggerSlot + ")",
                    put && level.Masterlist.IndexOf(dagger) == daggerSlot && dagger.SlotIndex == 0 && !level.IsStaticSlotFree(daggerSlot), true);

                edit.Remove(dagger);
                carried.Add(dagger);
                edit.SettleLeftSlots();
                Check.Bool("slots at creation: ... and picked up again it carries that number, which is not free",
                    dagger.SlotIndex == daggerSlot && !level.IsStaticSlotFree(daggerSlot), true);

                // A thing of the level picked up keeps its number; the next new thing takes the top of the free list.
                int oldIndex = level.Masterlist.IndexOf(old);
                int top = level.FreeStaticSlots[level.FreeStaticSlots.Count - 1];

                edit.Remove(old);
                carried.Add(old);

                UWObject created = new UWObjectFactory(properties, null).Create(4);

                put = edit.Place(created, first.X, first.Y, 3, 3, 0, false, UWWorldEdit.Arrival.PutDown) == UWWorldEdit.PlaceResult.Placed;
                Check.Bool("slots at creation: a new thing takes the top of the free list at once (" + top + ")",
                    put && level.Masterlist.IndexOf(created) == top && !level.IsStaticSlotFree(top), true);
                Check.Bool("slots at creation: a thing of the level picked up keeps its number (" + oldIndex + ") as its carried one",
                    old.SlotIndex == oldIndex && !level.IsStaticSlotFree(oldIndex), true);

                put = edit.Place(old, second.X, second.Y, 3, 3, 0, false, UWWorldEdit.Arrival.PutDown) == UWWorldEdit.PlaceResult.Placed;
                carried.Remove(old);
                Check.Bool("slots at creation: ... and lies in it again when it is put down elsewhere",
                    put && level.Masterlist.IndexOf(old) == oldIndex && old.SlotIndex == 0, true);

                // Destroyed: the slot goes back, and the next new thing takes it.
                edit.Remove(old);

                UWObject next = new UWObjectFactory(properties, null).Create(5);

                put = edit.Place(next, second.X, second.Y, 3, 3, 0, false, UWWorldEdit.Arrival.PutDown) == UWWorldEdit.PlaceResult.Placed;
                Check.Bool("slots at creation: a thing destroyed gives its slot back, and the next new thing takes it (" + oldIndex + ")",
                    put && level.Masterlist.IndexOf(next) == oldIndex, true);

                // The file: nothing left for the writer to number, the carried things' slots free and on top as they were.
                byte[] saved = Session.LevelWriter.BuildBlock(level, original, out _, out int numberedAtSave);
                List<int> savedFree = UWLevArkCodec.ReadStaticFreeList(saved, 0);

                Check.Int("slots at creation: saved, the writer had nothing to number", numberedAtSave, 0);
                Check.Seq("slots at creation: ... the four carried things' slots are free in the file and on top, in the file's order",
                    savedFree.GetRange(Math.Max(0, savedFree.Count - 4), Math.Min(4, savedFree.Count)).ToArray(),
                    fileFree.GetRange(fileFree.Count - 4, 4).ToArray());
                Check.Bool("slots at creation: ... the new thing's slot is not, and the list has one less",
                    !savedFree.Contains(top) && savedFree.Count == fileFree.Count - 1, true);

                // A thing no placement saw - put into a lying sack by hand - is the writer's to number still.
                UWObject lying = new UWObjectFactory(properties, null).Create(UWObjectIds.FirstContainer);

                lying.HasQuantity = false;
                lying.Quantity = 0;
                lying.Contents.Add(new UWObjectFactory(properties, null).Create(6));
                edit.Place(lying, first.X, first.Y, 3, 3, 0, false, UWWorldEdit.Arrival.PutDown);
                Check.Bool("slots at creation: a sack put down has its number, and so has what is in it",
                    UWLevArkLayout.IsStaticSlot(level.Masterlist.IndexOf(lying))
                    && UWLevArkLayout.IsStaticSlot(level.Masterlist.IndexOf(lying.Contents[0])), true);

                UWObject unseen = new UWObjectFactory(properties, null).Create(7);

                lying.Contents.Add(unseen);
                Session.LevelWriter.BuildBlock(level, original, out _, out int numberedUnseen);
                Check.Bool("slots at creation: a thing no placement saw is numbered by the writer (1), and its slot leaves the level's list",
                    numberedUnseen == 1 && UWLevArkLayout.IsStaticSlot(level.Masterlist.IndexOf(unseen))
                    && !level.IsStaticSlotFree(level.Masterlist.IndexOf(unseen)), true);

                // The level's list run empty although slots are free (lost where nobody told the level): they come back.
                List<int> freeNow = new List<int>(level.FreeStaticSlots);

                while (level.TakeStaticSlot() > 0)
                {
                }

                UWObject last = new UWObjectFactory(properties, null).Create(8);

                freeNow.Sort();
                put = edit.Place(last, second.X, second.Y, 3, 3, 0, false, UWWorldEdit.Arrival.PutDown) == UWWorldEdit.PlaceResult.Placed;
                Check.Bool("slots at creation: the list run empty, every slot nothing holds comes back and the highest is taken",
                    put && level.Masterlist.IndexOf(last) == freeNow[freeNow.Count - 1]
                    && level.FreeStaticSlots.Count == freeNow.Count - 1, true);
                Check.Bool("slots at creation: ... not the carried things' (" + sack.SlotIndex + ", " + daggerSlot + ")",
                    !level.IsStaticSlotFree(sack.SlotIndex) && !level.IsStaticSlotFree(sack.Contents[1].SlotIndex)
                    && !level.IsStaticSlotFree(daggerSlot), true);
            }
            finally
            {
                Session = before;
            }
        }

        private static bool SameBlock(byte[] one, byte[] other)
        {
            if (one == null || other == null || one.Length != other.Length)
                return false;

            for (int at = 0; at < one.Length; at++)
            {
                if (one[at] != other[at])
                    return false;
            }

            return true;
        }

        /// <summary>Two dry open tiles of level 1 (no water, no lava) and a solid one.</summary>
        private static bool FindWorldEditTiles(UWTileQueries queries, out UWTilePos first, out UWTilePos second,
            out UWTilePos solid)
        {
            List<UWTilePos> open = new List<UWTilePos>();

            solid = new UWTilePos(0, 0);

            for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
            {
                for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                {
                    UWTile tile = queries.GetTile(x, y);

                    if (tile != null && tile.TileType == UWTile.TileTypeEnum.open && !queries.IsDestructiveTile(tile))
                        open.Add(new UWTilePos(x, y));
                }
            }

            first = open.Count > 0 ? open[0] : new UWTilePos(0, 0);
            second = open.Count > 1 ? open[1] : new UWTilePos(0, 0);

            return open.Count > 1 && queries.GetTile(0, 0).TileType == UWTile.TileTypeEnum.solid;
        }

        /// <summary>An item into a tile, on to another, off the map's lists again; a solid tile
        /// refuses and leaves the record as it was.</summary>
        private void CheckWorldEditPlacement(DataImport data, UWLevel level, UWWorldEdit edit,
            List<string> events, UWTilePos first, UWTilePos second, UWTilePos solid)
        {
            UWTile firstTile = level.GetTile(first.X, first.Y);
            UWTile secondTile = level.GetTile(second.X, second.Y);
            UWObject dagger = data.GameData.ObjectFactory.Create(1);
            int before = firstTile.ObjectsInTile.Count;

            events.Clear();

            Check.Bool("place: an item into a dry open tile", edit.Place(dagger, first.X, first.Y, 5, 2, 7, true,
                UWWorldEdit.Arrival.PutDown) == UWWorldEdit.PlaceResult.Placed, true);
            Check.Bool("place: ... put down, appended at the end of the tile's chain",
                firstTile.ObjectsInTile.Count == before + 1 && firstTile.ObjectsInTile[before] == dagger, true);
            Check.Int("place: ... the record names the tile and the spot (x*1000 + y*100 + xpos*10 + ypos)",
                (dagger.TileX * 1000) + (dagger.TileY * 100) + (dagger.XPos * 10) + dagger.YPos,
                (first.X * 1000) + (first.Y * 100) + 52);
            Check.Int("place: ... and the height", dagger.ZPos, 7);
            Check.Str("place: ... ObjectPlaced after it joined the list", string.Join("; ", events),
                string.Format("placed 1 {0}/{1}", first.X, first.Y));

            events.Clear();
            edit.Move(dagger, first.X, first.Y);
            Check.Int("move: within its tile nothing happens", events.Count, 0);

            edit.Move(dagger, second.X, second.Y);
            Check.Bool("move: out of the first tile's chain", firstTile.ObjectsInTile.Contains(dagger), false);
            Check.Bool("move: ... to the head of the second's (set_phys_data's Obj_Add)",
                secondTile.ObjectsInTile[0] == dagger, true);
            Check.Int("move: ... the record follows", (dagger.TileX * 100) + dagger.TileY, (second.X * 100) + second.Y);
            Check.Str("move: ... ObjectMoved names both tiles", string.Join("; ", events),
                string.Format("moved 1 {0}/{1} {2}/{3}", first.X, first.Y, second.X, second.Y));

            events.Clear();
            Check.Bool("remove: the item leaves the world", edit.Remove(dagger), true);
            Check.Bool("remove: ... out of the chain", secondTile.ObjectsInTile.Contains(dagger), false);
            Check.Str("remove: ... ObjectRemoved for the picture", string.Join("; ", events), "removed 1");
            Check.Bool("remove: a second time it is in no list", edit.Remove(dagger), false);

            UWObject rock = data.GameData.ObjectFactory.Create(1);

            rock.TileX = 9;
            rock.XPos = 1;
            events.Clear();
            Check.Bool("place: a solid tile refuses", edit.Place(rock, solid.X, solid.Y, 5, 5, 5, true,
                UWWorldEdit.Arrival.PutDown) == UWWorldEdit.PlaceResult.Refused, true);
            Check.Int("place: ... the record is left as it was", (rock.TileX * 10) + rock.XPos, 91);
            Check.Int("place: ... and nothing is told", events.Count, 0);

            // A CREATURE PUT DOWN takes the tile into its record (drop_around_place's SET_HOMEX and SET_HOMEY): a
            // creation trap's copy of a creature of this level; put at the point itself (put_at's fallback) it keeps the word.
            UWNpc template = null;

            foreach (UWObject obj in level.Masterlist)
            {
                if (obj is UWNpc npc && level.GetTile(npc.TileX, npc.TileY) != null
                    && (npc.TileX != second.X || npc.TileY != second.Y) && (npc.TileX != first.X || npc.TileY != first.Y))
                {
                    template = npc;

                    break;
                }
            }

            if (template == null)
            {
                Check.Fail("place: a creature's tile", "no creature with its bytes on this level");

                return;
            }

            int templateTile = (template.RecordTileX * 100) + template.RecordTileY;
            UWNpc copy = UWObject.Clone(template, level.Masterlist) as UWNpc;
            UWNpc atPoint = UWObject.Clone(template, level.Masterlist) as UWNpc;

            Check.Bool("place: a creation trap's copy of a creature put down", edit.Place(copy, second.X, second.Y, 4, 4,
                copy.ZPos, true, UWWorldEdit.Arrival.PutDown) == UWWorldEdit.PlaceResult.Placed, true);
            Check.Int("place: ... its record takes the tile it was put on (drop_around_place, SET_HOMEX/Y)",
                (copy.RecordTileX * 100) + copy.RecordTileY, (second.X * 100) + second.Y);
            Check.Int("place: ... the template's record keeps its own", (template.RecordTileX * 100) + template.RecordTileY, templateTile);
            Check.Bool("place: a copy put at the point itself (put_at's fallback)", edit.Place(atPoint, first.X, first.Y, 4, 4,
                atPoint.ZPos, true, UWWorldEdit.Arrival.PutAtPoint) == UWWorldEdit.PlaceResult.Placed, true);
            Check.Int("place: ... keeps the copied tile word, as the original does",
                (atPoint.RecordTileX * 100) + atPoint.RecordTileY, templateTile);
            edit.Remove(copy);
            edit.Remove(atPoint);
        }

        /// <summary>
        /// THE ORDER WITHIN A SQUARE: Obj_Add puts an object at
        /// the head of a square's list, Obj_AddEnd at its tail, and UWWorldEdit.Arrival says which
        /// an arrival is. A creature walking into a square with objects lands at the head
        /// (set_phys_data), what is put down lands at the tail (drop_around_place, ReturnObject),
        /// what is made on the spot or comes to rest at the head (creat_spell, mob_to_static), the
        /// debris takes the place of what it replaces (SET_ITEM). The saved chain is the list's
        /// order: the moved creature is the first object of its square in the block written.
        /// </summary>
        private void CheckWorldEditOrder(CheckContext context, UWLevel level, UWWorldEdit edit,
            UWTilePos first, UWTilePos second)
        {
            DataImport data = context.Data;
            UWTile firstTile = level.GetTile(first.X, first.Y);
            UWObject dropped = data.GameData.ObjectFactory.Create(1);
            UWObject thrown = data.GameData.ObjectFactory.Create(2);
            UWObject food = data.GameData.ObjectFactory.Create(0xB0);
            UWObject atPoint = data.GameData.ObjectFactory.Create(3);
            UWObject bat = data.GameData.ObjectFactory.Create(0x40);

            Check.Seq("order: head for Moved, Landed, Created, PutAtPoint; not for PutDown, InPlace",
                new[]
                {
                    UWWorldEdit.JoinsAtHead(UWWorldEdit.Arrival.Moved) ? 1 : 0,
                    UWWorldEdit.JoinsAtHead(UWWorldEdit.Arrival.Landed) ? 1 : 0,
                    UWWorldEdit.JoinsAtHead(UWWorldEdit.Arrival.Created) ? 1 : 0,
                    UWWorldEdit.JoinsAtHead(UWWorldEdit.Arrival.PutAtPoint) ? 1 : 0,
                    UWWorldEdit.JoinsAtHead(UWWorldEdit.Arrival.PutDown) ? 1 : 0,
                    UWWorldEdit.JoinsAtHead(UWWorldEdit.Arrival.InPlace) ? 1 : 0
                },
                new[] { 1, 1, 1, 1, 0, 0 });

            edit.Place(dropped, first.X, first.Y, 3, 3, 0, false, UWWorldEdit.Arrival.PutDown);
            Check.Bool("order: put down - the tail",
                firstTile.ObjectsInTile[firstTile.ObjectsInTile.Count - 1] == dropped, true);

            edit.Place(thrown, first.X, first.Y, 3, 3, 0, false, UWWorldEdit.Arrival.Landed);
            Check.Bool("order: come to rest - the head", firstTile.ObjectsInTile[0] == thrown, true);

            edit.Place(food, first.X, first.Y, 3, 3, 0, false, UWWorldEdit.Arrival.Created);
            Check.Bool("order: conjured on the spot - the head, before the landed one",
                firstTile.ObjectsInTile[0] == food && firstTile.ObjectsInTile[1] == thrown, true);

            edit.Place(atPoint, first.X, first.Y, 3, 3, 0, false, UWWorldEdit.Arrival.PutAtPoint);
            Check.Bool("order: put_at with no spot - the head", firstTile.ObjectsInTile[0] == atPoint, true);

            // A creature in the next square walks into the first, which holds objects now.
            edit.Place(bat, second.X, second.Y, 3, 3, 0, false, UWWorldEdit.Arrival.Created);
            edit.Move(bat, first.X, first.Y);
            Check.Bool("order: a creature walking into a square with objects - the head",
                firstTile.ObjectsInTile.Count > 1 && firstTile.ObjectsInTile[0] == bat, true);

            // The thrown thing becomes debris where it lies: the pile takes its place.
            int at = edit.ListIndexOf(thrown);
            UWObject debris = data.GameData.ObjectFactory.Create(UWObjectIds.FirstDebris);

            edit.Remove(thrown);
            edit.Place(debris, first.X, first.Y, 3, 3, 0, false, UWWorldEdit.Arrival.InPlace, at);
            Check.Bool("order: debris in place of what it replaces (index " + at + ")",
                at > 0 && edit.ListIndexOf(debris) == at, true);

            CheckSavedChainOrder(context, level, firstTile, bat);

            foreach (UWObject placed in new[] { dropped, food, atPoint, bat, debris })
                edit.Remove(placed);
        }

        /// <summary>The block UWLevelWriter builds from the level: the square's chain holds the
        /// list's ids in the list's order, the moved creature first.</summary>
        private void CheckSavedChainOrder(CheckContext context, UWLevel level, UWTile tile, UWObject first)
        {
            string arkPath = context.DataPath != null ? Path.Combine(context.DataPath, "LEV.ARK") : null;

            if (arkPath == null || !File.Exists(arkPath))
            {
                Check.Fail("order: the saved chain", "no LEV.ARK");

                return;
            }

            byte[] ark = File.ReadAllBytes(arkPath);
            uint offset = BitConverter.ToUInt32(ark, 2 + (UWLevArkFile.Uw1.MapBlock(level.LevelNumber - 1) * 4));
            byte[] original = new byte[UWLevArkFile.Uw1.BlockSize];

            Array.Copy(ark, (int)offset, original, 0, original.Length);

            byte[] built = Session.LevelWriter.BuildBlock(level, original);
            int tileAt = ((tile.Z * UWWorldScale.TilesPerAxis) + tile.X) * UWLevArkLayout.TileRecordSize;
            int index = (int)(BitConverter.ToUInt32(built, tileAt) >> UWLevArkLayout.TileFirstObjectShift);
            List<int> chain = new List<int>();
            List<int> list = new List<int>();

            for (int guard = 0; index != 0 && guard < 1024; guard++)
            {
                int record = index < UWLevArkLayout.MobileCount
                    ? UWLevArkLayout.MobileBase + (index * UWLevArkLayout.MobileRecordSize)
                    : UWLevArkLayout.StaticBase + ((index - UWLevArkLayout.MobileCount) * UWLevArkLayout.StaticRecordSize);

                chain.Add(BitConverter.ToUInt16(built, record) & 0x1FF);
                index = BitConverter.ToUInt16(built, record + 4) >> 6;
            }

            foreach (UWObject obj in tile.ObjectsInTile)
                list.Add(obj.ID);

            Check.Str("order: the saved chain is the list's order", string.Join(",", chain), string.Join(",", list));
            Check.Int("order: ... the moved creature first", chain.Count > 0 ? chain[0] : -1, first.ID);
        }

        /// <summary>A creature takes its mobile slot from the top of the free list when placed and
        /// gives it back on removal - onto the top again, out of the active list; Forget gives it
        /// back without a word to the picture.</summary>
        private static void CheckWorldEditCreature(DataImport data, UWLevel level, UWWorldEdit edit,
            List<string> events, UWTilePos at)
        {
            int top = level.FreeMobileSlots.Count > 0 ? level.FreeMobileSlots[level.FreeMobileSlots.Count - 1] : -1;
            int free = level.FreeMobileSlots.Count;
            UWObject bat = data.GameData.ObjectFactory.Create(0x40);

            Check.Bool("creature: placed", edit.Place(bat, at.X, at.Y, 3, 3, 0, false, UWWorldEdit.Arrival.Created)
                == UWWorldEdit.PlaceResult.Placed, true);
            Check.Int("creature: ... takes the top of the mobile free list", level.Masterlist.IndexOf(bat), top);
            Check.Int("creature: ... which leaves it", level.FreeMobileSlots.Count, free - 1);
            Check.Bool("creature: ... and joins the active list at the end",
                level.ActiveMobiles.Count > 0 && level.ActiveMobiles[level.ActiveMobiles.Count - 1] == top, true);

            events.Clear();
            Check.Bool("creature: removed", edit.Remove(bat), true);
            Check.Bool("creature: ... its slot is the top of the free list again",
                level.FreeMobileSlots.Count == free && level.FreeMobileSlots[free - 1] == top, true);
            Check.Int("creature: ... and out of the active list", level.GetActiveMobileOrder(top), int.MaxValue);

            UWObject secondBat = data.GameData.ObjectFactory.Create(0x40);

            edit.Place(secondBat, at.X, at.Y, 3, 3, 0, false, UWWorldEdit.Arrival.Created);
            Check.Int("creature: the next one takes the same slot", level.Masterlist.IndexOf(secondBat), top);

            events.Clear();
            Check.Bool("forget: a dying creature leaves the list", edit.Forget(secondBat), true);
            Check.Int("forget: ... without a word to the picture", events.Count, 0);
            Check.Bool("forget: ... and gives its slot back",
                level.FreeMobileSlots.Count == free && level.FreeMobileSlots[free - 1] == top, true);
        }

        /// <summary>A level with no static slot left: GetFreeObject culls up to ten far objects
        /// and refuses the new one when that does not suffice.</summary>
        private static void CheckWorldEditFullLevel(DataImport data, UWLevel level, UWWorldEdit edit,
            List<string> events, UWTilePos at)
        {
            int mobile;
            int staticCount;

            UWObjectLimitRules.CountUsage(level, out mobile, out staticCount);

            // The player carries what fills the level to the last slot: nothing to cull for.
            edit.CarriedObjectCount = () => UWObjectLimitRules.StaticSlots - staticCount - 1;
            edit.PlayerTile = () => at;
            events.Clear();

            UWObject last = data.GameData.ObjectFactory.Create(1);

            Check.Bool("full: the last slot is taken without culling",
                edit.Place(last, at.X, at.Y, 3, 3, 0, false, UWWorldEdit.Arrival.PutDown)
                == UWWorldEdit.PlaceResult.Placed, true);
            Check.Int("full: ... nothing culled (its own ObjectPlaced only)", events.Count, 1);

            // Now carrying as much as the level holds: every request culls, and it never suffices.
            edit.CarriedObjectCount = () => UWObjectLimitRules.StaticSlots;
            events.Clear();

            UWObject refused = data.GameData.ObjectFactory.Create(1);
            UWWorldEdit.PlaceResult result = edit.Place(refused, at.X, at.Y, 3, 3, 0, false,
                UWWorldEdit.Arrival.PutDown);
            int culled = events.FindAll(entry => entry.StartsWith("removed")).Count;

            Check.Bool("full: an object finds no slot and is refused", result == UWWorldEdit.PlaceResult.Refused, true);
            Check.Bool("full: ... after culling some far objects, ten at most (" + culled + ")",
                culled > 0 && culled <= UWObjectLimitRules.StaticCullLimit, true);
            Check.Bool("full: ... and only removals were told",
                events.TrueForAll(entry => entry.StartsWith("removed")), true);

            edit.CarriedObjectCount = null;
            edit.Remove(last);
        }

        /// <summary>Decision 8: an effect takes the top of the static free list while it lives and
        /// counts against the static slots, as put_effect's CreateObj does; with no slot free there
        /// is no effect, and nothing is culled for one. Giving the slots back, the last first,
        /// leaves the free list as it was.</summary>
        private static void CheckWorldEditEffects(DataImport data, UWLevel level, UWWorldEdit edit,
            List<string> events, UWTilePos at)
        {
            // What the checks before this one took away is settled first (UWLevel.LeftStaticSlots).
            edit.SettleLeftSlots();

            List<int> freeBefore = new List<int>(level.FreeStaticSlots);
            int top = freeBefore[freeBefore.Count - 1];
            int mobile;
            int staticCount;
            int token;

            UWObjectLimitRules.CountUsage(level, out mobile, out staticCount);
            events.Clear();

            Check.Bool("effect: takes a slot", edit.TryTakeEffectSlot(out token), true);
            Check.Bool("effect: ... the top of the static free list",
                level.FreeStaticSlots.Count == freeBefore.Count - 1 && !level.IsStaticSlotFree(top), true);
            Check.Int("effect: ... held while it lives", edit.EffectSlotsHeld, 1);

            int countAfter;

            UWObjectLimitRules.CountUsage(level, out mobile, out countAfter);
            Check.Int("effect: ... in no tile list (the count of the level is the same)", countAfter, staticCount);
            Check.Int("effect: ... and nothing told to the view", events.Count, 0);

            edit.ReleaseEffectSlot(token);
            Check.Bool("effect: ended, its slot is the top again",
                level.FreeStaticSlots.Count == freeBefore.Count && level.FreeStaticSlots[freeBefore.Count - 1] == top, true);
            Check.Int("effect: ... none held", edit.EffectSlotsHeld, 0);

            edit.ReleaseEffectSlot(token);
            Check.Int("effect: giving it back twice changes nothing", level.FreeStaticSlots.Count, freeBefore.Count);

            // One static slot left: the first effect takes it, the second finds none and culls nothing.
            edit.CarriedObjectCount = () => UWObjectLimitRules.StaticSlots - staticCount - 1;

            int first;
            int second;

            Check.Bool("effect: the last free slot", edit.TryTakeEffectSlot(out first), true);
            Check.Bool("effect: then there is none - no effect", edit.TryTakeEffectSlot(out second), false);
            Check.Int("effect: ... and nothing was culled for it", events.Count, 0);

            UWObject item = data.GameData.ObjectFactory.Create(1);

            edit.PlayerTile = () => at;

            UWWorldEdit.PlaceResult result = edit.Place(item, at.X, at.Y, 3, 3, 0, false,
                UWWorldEdit.Arrival.PutDown);

            Check.Bool("effect: a running effect's slot counts for an object placed meanwhile (it culls)",
                events.Exists(entry => entry.StartsWith("removed")), true);

            if (result != UWWorldEdit.PlaceResult.Refused)
                edit.Remove(item);

            edit.CarriedObjectCount = null;

            int third;

            edit.TryTakeEffectSlot(out third);
            edit.ReleaseAllEffectSlots();
            Check.Int("effect: all given back, none held", edit.EffectSlotsHeld, 0);

            // The thing placed meanwhile took a number and gave it back, and the
            // culled things' numbers came back with it: every slot free before is free again, and one more for each
            // thing that went.
            int staticNow;

            edit.SettleLeftSlots();
            UWObjectLimitRules.CountUsage(level, out mobile, out staticNow);
            Check.Bool("effect: ... every static slot free before is free again, and the culled things' with them",
                freeBefore.TrueForAll(level.IsStaticSlotFree)
                && level.FreeStaticSlots.Count == freeBefore.Count + (staticCount - staticNow), true);
        }

        /// <summary>
        /// Decision 9, the original's GetLevel (GAMEWRAP.C): the level is there, the carried
        /// objects take their numbers in the order of their chain (a container before its
        /// contents), and only then is room made - culling only what the slots did not cover.
        /// Leaving gives back the effects' slots and then the carried ones, so the free list is
        /// what it was. On level 2 of the loaded world.
        /// </summary>
        private void CheckLevelChangeOrder(DataImport data)
        {
            UWLevel level = data.Session.World.Levels.Count > 1 ? data.Session.World.Levels[1] : null;

            if (level == null || level.FreeStaticSlots == null || level.FreeStaticSlots.Count < 8)
            {
                Check.Fail("level change", "level 2 has no static free list to take from");

                return;
            }

            UWWorldEdit edit = new UWWorldEdit(new UWTileQueries(level, data, Session));
            UWObject sack = data.GameData.ObjectFactory.Create(UWObjectIds.FirstContainer);

            sack.HasQuantity = false;
            sack.Quantity = 0;
            sack.Contents.Add(data.GameData.ObjectFactory.Create(1));
            sack.Contents.Add(data.GameData.ObjectFactory.Create(2));

            UWObject dagger = data.GameData.ObjectFactory.Create(1);
            List<UWObject> chain = new List<UWObject> { sack, dagger };
            int carriedCount = UWObjectLimitRules.CountObjects(chain);
            List<int> freeBefore = new List<int>(level.FreeStaticSlots);
            int top = freeBefore.Count - 1;
            int culled = edit.ArriveInLevel(chain, carriedCount, 32, 32);

            Check.Int("level change: four carried objects arrive in a level with room, nothing culled", culled, 0);
            Check.Seq("level change: ... numbered in chain order, the sack before its contents, from the top",
                new[] { sack.SlotIndex, sack.Contents[0].SlotIndex, sack.Contents[1].SlotIndex, dagger.SlotIndex },
                new[] { freeBefore[top], freeBefore[top - 1], freeBefore[top - 2], freeBefore[top - 3] });

            int token;

            edit.TryTakeEffectSlot(out token);
            edit.LeaveLevel(chain);

            List<int> freeAfter = new List<int>(level.FreeStaticSlots);
            List<int> sortedBefore = new List<int>(freeBefore);

            freeAfter.Sort();
            sortedBefore.Sort();
            Check.Bool("level change: leaving gives back the effect's slot and the carried ones - the same slots free",
                string.Join(",", freeAfter) == string.Join(",", sortedBefore), true);
            Check.Int("level change: ... the effect's first, so it lies below the four carried ones (ClearObjectList's order)",
                level.FreeStaticSlots[level.FreeStaticSlots.Count - 5], freeBefore[top - 4]);
            Check.Int("level change: ... no number left on the carried objects",
                sack.SlotIndex + sack.Contents[0].SlotIndex + sack.Contents[1].SlotIndex + dagger.SlotIndex, 0);

            // A full level: the inventory exceeds the free static slots by five.
            int mobile;
            int staticCount;

            UWObjectLimitRules.CountUsage(level, out mobile, out staticCount);

            bool numberedFirst = true;
            int removed = 0;

            edit.ObjectRemoved += obj =>
            {
                if (removed++ == 0)
                    numberedFirst = chain.TrueForAll(carried => carried.SlotIndex > 0);
            };

            culled = edit.ArriveInLevel(chain, UWObjectLimitRules.StaticSlots - staticCount + 5, 32, 32);

            Check.Bool("level change: arriving in a full level culls (" + culled + ")", culled > 0 && culled == removed, true);
            Check.Bool("level change: ... after the carried objects took their numbers", numberedFirst, true);

            UWObjectLimitRules.CountUsage(level, out mobile, out int staticAfter);
            Check.Bool("level change: ... until level and inventory fit (" + staticAfter + " in the level)",
                staticAfter + UWObjectLimitRules.StaticSlots - staticCount + 5 <= UWObjectLimitRules.StaticSlots, true);

            edit.LeaveLevel(chain);
        }

        /// <summary>Armageddon (WipeAll): every tile list empty and the object store as Map_ObjFix
        /// (OBJECTS.C) leaves it - every slot free, the highest on top, the active list and the
        /// animation list empty. Runs last: level 1 stays empty until the runner reloads.</summary>
        private static void CheckWorldEditWipe(DataImport data, UWLevel level, UWWorldEdit edit,
            List<string> events, UWTilePos at)
        {
            events.Clear();
            edit.WipeAll();

            int left = 0;

            foreach (UWTile tile in level.TileData)
                left += tile.ObjectsInTile.Count;

            Check.Int("wipe: no object left in any tile", left, 0);
            Check.Str("wipe: ... LevelCleared once, nothing else", string.Join("; ", events), "cleared");
            Check.Int("wipe: every mobile slot from 2 is free", level.FreeMobileSlots.Count, 254);
            Check.Int("wipe: ... the highest on top", level.FreeMobileSlots[level.FreeMobileSlots.Count - 1], 255);
            Check.Int("wipe: every static slot is free", level.FreeStaticSlots.Count, 768);
            Check.Int("wipe: ... the highest on top", level.FreeStaticSlots[level.FreeStaticSlots.Count - 1], 1023);
            Check.Int("wipe: the active list is empty", level.ActiveMobiles.Count, 0);
            Check.Int("wipe: the animation list is empty", level.Animations.Entries.Count, 0);

            UWObject bat = data.GameData.ObjectFactory.Create(0x40);

            edit.Place(bat, at.X, at.Y, 3, 3, 0, false, UWWorldEdit.Arrival.Created);
            Check.Int("wipe: a creature made afterwards takes slot 255", level.Masterlist.IndexOf(bat), 255);
            Check.Int("wipe: ... the first of the active list", level.GetActiveMobileOrder(255), 0);
        }

        /// <summary>No slot both free and in use: the mobile free list and the active list are
        /// disjoint, and no creature in a tile list sits on a free slot.</summary>
        private static void CheckWorldEditListsAgree(UWLevel level)
        {
            HashSet<int> free = new HashSet<int>(level.FreeMobileSlots);
            int clashes = 0;

            foreach (int active in level.ActiveMobiles)
            {
                if (free.Contains(active))
                    clashes++;
            }

            foreach (UWTile tile in level.TileData)
            {
                foreach (UWObject obj in tile.ObjectsInTile)
                {
                    int index = obj is UWNpc ? level.Masterlist.IndexOf(obj) : -1;

                    if (index >= 0 && free.Contains(index))
                        clashes++;
                }
            }

            Check.Int("lists: no mobile slot is free and in use at once", clashes, 0);
        }
    }
}
