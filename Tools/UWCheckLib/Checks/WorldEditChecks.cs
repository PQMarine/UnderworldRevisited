using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE ONE PLACE WHERE A LEVEL'S OBJECT LISTS CHANGE (cleanup step 2.12, 2026-10-12):
    /// UWWorldEdit on level 1 of the loaded world - a slot reserved and given back, an object
    /// placed, moved, forgotten and removed with the tile chain, the free lists and the events
    /// in step, the culling of a full level. The world is changed; the runner reloads it.
    /// </summary>
    public static partial class SelfChecks
    {
        /// <summary>EFFECT.C update_animobj and toast_animobj (2026-10-17): only listed class-7
        /// objects animate; a finite length runs out and the object goes when its class has
        /// flag 0x20 (the blood splash saved right after a blow, per user in the original).</summary>
        private static void fCheckAnimationFate()
        {
            Check.Group("Animation list fate (EFFECT.C update_animobj, toast_animobj)");

            List<UWObject> lOMaster = new List<UWObject>();

            for (int liAt = 0; liAt < 8; liAt++)
                lOMaster.Add(new UWObject(0x1C0));

            byte[] lyBlock = new byte[UWAnimationOverlay.BlockLength];

            // Object 5 for ever, object 6 with two frames left.
            UWBinary.Write16(lyBlock, 0, 5 << 6);
            UWBinary.Write16(lyBlock, 2, 0xFFFF);
            UWBinary.Write16(lyBlock, 6, 6 << 6);
            UWBinary.Write16(lyBlock, 8, 2);

            // Load takes offset 0 for a missing block, so the block sits at 1.
            byte[] lyPadded = new byte[UWAnimationOverlay.BlockLength + 1];

            System.Array.Copy(lyBlock, 0, lyPadded, 1, lyBlock.Length);

            UWAnimationOverlay lOList = UWAnimationOverlay.Load(lyPadded, 1, lOMaster);

            fExpectBool("the block loads with two entries", lOList.IsLoaded && lOList.Entries.Count == 2, true);

            const int RemoveAndCycle = 0x21;

            fExpectInt("listed for ever: animates", (int)lOList.GetFate(lOMaster[5], true, RemoveAndCycle, out int _),
                (int)UWAnimationOverlay.Fate.Forever);
            fExpectInt("two frames left: plays out and goes", (int)lOList.GetFate(lOMaster[6], true, RemoveAndCycle, out int liLength),
                (int)UWAnimationOverlay.Fate.ExpiresAndGoes);
            fExpectInt("... with its length", liLength, 2);
            fExpectInt("a class without flag 0x20 stops instead", (int)lOList.GetFate(lOMaster[6], true, 0x01, out int _),
                (int)UWAnimationOverlay.Fate.ExpiresAndStops);
            fExpectInt("the level's object off the list stands still", (int)lOList.GetFate(lOMaster[7], true, RemoveAndCycle, out int _),
                (int)UWAnimationOverlay.Fate.StandsStill);
            fExpectInt("a view-only effect keeps its own clock", (int)lOList.GetFate(new UWObject(0x1C0), false, RemoveAndCycle, out int _),
                (int)UWAnimationOverlay.Fate.Forever);
            fExpectInt("an unloaded list leaves everything animating",
                (int)new UWAnimationOverlay().GetFate(lOMaster[7], true, RemoveAndCycle, out int _), (int)UWAnimationOverlay.Fate.Forever);
        }

        private static void fCheckWorldEdit(CheckContext pOContext)
        {
            Check.Group("World edit (UWWorldEdit: slots, tile chain, events)");

            DataImport lOData = pOContext.Data;
            UWLevel lOLevel = lOData.Levels != null && lOData.Levels.Count > 0 ? lOData.Levels[0] : null;

            if (lOLevel == null || lOLevel.TileData == null)
            {
                Check.Fail("world edit", "no level 1");

                return;
            }

            UWTileQueries lOQueries = new UWTileQueries(lOLevel, lOData);
            UWWorldEdit lOEdit = new UWWorldEdit(lOQueries);
            List<string> lOEvents = new List<string>();

            lOEdit.ObjectPlaced += (pOObject, piX, piY) => lOEvents.Add(string.Format("placed {0:X} {1}/{2}", pOObject.ID, piX, piY));
            lOEdit.ObjectRemoved += pOObject => lOEvents.Add(string.Format("removed {0:X}", pOObject.ID));
            lOEdit.ObjectMoved += (pOObject, piFromX, piFromY, piToX, piToY) =>
                lOEvents.Add(string.Format("moved {0:X} {1}/{2} {3}/{4}", pOObject.ID, piFromX, piFromY, piToX, piToY));
            lOEdit.LevelCleared += () => lOEvents.Add("cleared");

            UWTilePos lOFirst;
            UWTilePos lOSecond;
            UWTilePos lOSolid;

            if (!fFindWorldEditTiles(lOQueries, out lOFirst, out lOSecond, out lOSolid))
            {
                Check.Fail("world edit", "level 1 has no two dry open tiles");

                return;
            }

            fCheckWorldEditPlacement(lOData, lOLevel, lOEdit, lOEvents, lOFirst, lOSecond, lOSolid);
            fCheckWorldEditOrder(pOContext, lOLevel, lOEdit, lOFirst, lOSecond);
            fCheckWorldEditCreature(lOData, lOLevel, lOEdit, lOEvents, lOFirst);
            fCheckWorldEditFullLevel(lOData, lOLevel, lOEdit, lOEvents, lOFirst);
            fCheckWorldEditListsAgree(lOLevel);
            fCheckWorldEditEffects(lOData, lOLevel, lOEdit, lOEvents, lOFirst);
            fCheckLevelChangeOrder(lOData);
            fCheckSlotsAtCreation(pOContext);
            fCheckWorldEditWipe(lOData, lOLevel, lOEdit, lOEvents, lOFirst);
        }

        /// <summary>
        /// SLOTS AT CREATION (2026-12-03, cleanup plan 2 phase D2 step W13c, decision D15), on level 3 of a world of
        /// its own: a thing has its number from the moment it joins the level, keeps it while the player carries it,
        /// and gives it back when it is destroyed - to the next new thing, as the original's Obj_Free and Obj_Alloc
        /// pass it on. The file: a level in which only the inventory took its slots comes back byte for byte, the
        /// carried things' slots are free in it and on top again, and the writer numbers only what no placement saw.
        /// </summary>
        private static void fCheckSlotsAtCreation(CheckContext pOContext)
        {
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                const int LevelIndex = 2;

                DataImport lOData = pOContext.Data;
                UWGameSession lOSession = UWSaveCodec.Load(lOData.GameData, null);
                UWLevel lOLevel = lOSession.World.Levels.Count > LevelIndex ? lOSession.World.Levels[LevelIndex] : null;
                UWTileQueries lOQueries = lOLevel != null ? new UWTileQueries(lOLevel, lOData) : null;
                UWTilePos lOFirst = default(UWTilePos);
                UWTilePos lOSecond = default(UWTilePos);
                UWTilePos lOSolid;
                UWObject lOOld = null;

                if (lOLevel == null || lOLevel.FreeStaticSlots == null || lOLevel.FreeStaticSlots.Count < 16
                    || !fFindWorldEditTiles(lOQueries, out lOFirst, out lOSecond, out lOSolid))
                {
                    Check.Fail("slots at creation", "level 3 has no free list or no two dry open tiles");

                    return;
                }

                foreach (UWTile lOTile in lOLevel.TileData)
                {
                    if (lOOld != null || lOTile == null || lOTile.ObjectsInTile == null)
                        continue;

                    lOOld = lOTile.ObjectsInTile.Find(pOAt => pOAt != null && !(pOAt is UWNpc) && pOAt.ID > 0 && pOAt.ID < UWObjectIds.FirstContainer
                        && UWLevArkLayout.IsStaticSlot(lOLevel.Masterlist.IndexOf(pOAt)));
                }

                if (lOOld == null)
                {
                    Check.Fail("slots at creation", "level 3 has no lying thing");

                    return;
                }

                UWCommonObjectProperties lOProperties = lOData.CommonObjectProperties;
                byte[] lyOriginal = lOSession.World.Ark.ReadBlock(lOSession.Game.LevArk.MapBlock(LevelIndex));
                List<int> lOFileFree = UWLevArkCodec.ReadStaticFreeList(lyOriginal, 0);
                UWWorldEdit lOEdit = new UWWorldEdit(lOQueries);
                List<UWObject> lOCarried = new List<UWObject>();

                lOEdit.CarriedRoots = () => lOCarried;

                // The inventory arrives: a sack with two things in it and a dagger.
                UWObject lOSack = UWObjectFactory.Create(UWObjectIds.FirstContainer, lOProperties);

                lOSack.HasQuantity = false;
                lOSack.Quantity = 0;
                lOSack.EnsureContentsLoaded(lOLevel.Masterlist);
                lOSack.Contents.Add(UWObjectFactory.Create(1, lOProperties));
                lOSack.Contents.Add(UWObjectFactory.Create(2, lOProperties));

                UWObject lODagger = UWObjectFactory.Create(3, lOProperties);

                lOCarried.Add(lOSack);
                lOCarried.Add(lODagger);
                UWLevelChangeRules.Arrive(lOEdit, lOCarried, UWObjectLimitRules.CountObjects(lOCarried), lOFirst.X, lOFirst.Y);

                Check.Bool("slots at creation: a level in which only the inventory took its slots is saved byte for byte",
                    fSameBlock(UWLevelWriter.BuildBlock(lOLevel, lyOriginal), lyOriginal), true);

                // A carried thing put down brings its number along, and takes it along again when it is picked up.
                int liDagger = lODagger.SlotIndex;
                bool lbPut = lOEdit.Place(lODagger, lOFirst.X, lOFirst.Y, 3, 3, 0, false, UWWorldEdit.Arrival.PutDown) == UWWorldEdit.PlaceResult.Placed;

                lOCarried.Remove(lODagger);
                Check.Bool("slots at creation: a carried thing put down lies in the slot it was carried in (" + liDagger + ")",
                    lbPut && lOLevel.Masterlist.IndexOf(lODagger) == liDagger && lODagger.SlotIndex == 0 && !lOLevel.IsStaticSlotFree(liDagger), true);

                lOEdit.Remove(lODagger);
                lOCarried.Add(lODagger);
                lOEdit.SettleLeftSlots();
                Check.Bool("slots at creation: ... and picked up again it carries that number, which is not free",
                    lODagger.SlotIndex == liDagger && !lOLevel.IsStaticSlotFree(liDagger), true);

                // A thing of the level picked up keeps its number; the next new thing takes the top of the free list.
                int liOld = lOLevel.Masterlist.IndexOf(lOOld);
                int liTop = lOLevel.FreeStaticSlots[lOLevel.FreeStaticSlots.Count - 1];

                lOEdit.Remove(lOOld);
                lOCarried.Add(lOOld);

                UWObject lONew = UWObjectFactory.Create(4, lOProperties);

                lbPut = lOEdit.Place(lONew, lOFirst.X, lOFirst.Y, 3, 3, 0, false, UWWorldEdit.Arrival.PutDown) == UWWorldEdit.PlaceResult.Placed;
                Check.Bool("slots at creation: a new thing takes the top of the free list at once (" + liTop + ")",
                    lbPut && lOLevel.Masterlist.IndexOf(lONew) == liTop && !lOLevel.IsStaticSlotFree(liTop), true);
                Check.Bool("slots at creation: a thing of the level picked up keeps its number (" + liOld + ") as its carried one",
                    lOOld.SlotIndex == liOld && !lOLevel.IsStaticSlotFree(liOld), true);

                lbPut = lOEdit.Place(lOOld, lOSecond.X, lOSecond.Y, 3, 3, 0, false, UWWorldEdit.Arrival.PutDown) == UWWorldEdit.PlaceResult.Placed;
                lOCarried.Remove(lOOld);
                Check.Bool("slots at creation: ... and lies in it again when it is put down elsewhere",
                    lbPut && lOLevel.Masterlist.IndexOf(lOOld) == liOld && lOOld.SlotIndex == 0, true);

                // Destroyed: the slot goes back, and the next new thing takes it.
                lOEdit.Remove(lOOld);

                UWObject lONext = UWObjectFactory.Create(5, lOProperties);

                lbPut = lOEdit.Place(lONext, lOSecond.X, lOSecond.Y, 3, 3, 0, false, UWWorldEdit.Arrival.PutDown) == UWWorldEdit.PlaceResult.Placed;
                Check.Bool("slots at creation: a thing destroyed gives its slot back, and the next new thing takes it (" + liOld + ")",
                    lbPut && lOLevel.Masterlist.IndexOf(lONext) == liOld, true);

                // The file: nothing left for the writer to number, the carried things' slots free and on top as they were.
                byte[] lySaved = UWLevelWriter.BuildBlock(lOLevel, lyOriginal);
                List<int> lOSavedFree = UWLevArkCodec.ReadStaticFreeList(lySaved, 0);

                Check.Int("slots at creation: saved, the writer had nothing to number", UWLevelWriter.LastNumbered, 0);
                Check.Seq("slots at creation: ... the four carried things' slots are free in the file and on top, in the file's order",
                    lOSavedFree.GetRange(Math.Max(0, lOSavedFree.Count - 4), Math.Min(4, lOSavedFree.Count)).ToArray(),
                    lOFileFree.GetRange(lOFileFree.Count - 4, 4).ToArray());
                Check.Bool("slots at creation: ... the new thing's slot is not, and the list has one less",
                    !lOSavedFree.Contains(liTop) && lOSavedFree.Count == lOFileFree.Count - 1, true);

                // A thing no placement saw - put into a lying sack by hand - is the writer's to number still.
                UWObject lOLying = UWObjectFactory.Create(UWObjectIds.FirstContainer, lOProperties);

                lOLying.HasQuantity = false;
                lOLying.Quantity = 0;
                lOLying.EnsureContentsLoaded(lOLevel.Masterlist);
                lOLying.Contents.Add(UWObjectFactory.Create(6, lOProperties));
                lOEdit.Place(lOLying, lOFirst.X, lOFirst.Y, 3, 3, 0, false, UWWorldEdit.Arrival.PutDown);
                Check.Bool("slots at creation: a sack put down has its number, and so has what is in it",
                    UWLevArkLayout.IsStaticSlot(lOLevel.Masterlist.IndexOf(lOLying))
                    && UWLevArkLayout.IsStaticSlot(lOLevel.Masterlist.IndexOf(lOLying.Contents[0])), true);

                UWObject lOUnseen = UWObjectFactory.Create(7, lOProperties);

                lOLying.Contents.Add(lOUnseen);
                UWLevelWriter.BuildBlock(lOLevel, lyOriginal);
                Check.Bool("slots at creation: a thing no placement saw is numbered by the writer (1), and its slot leaves the level's list",
                    UWLevelWriter.LastNumbered == 1 && UWLevArkLayout.IsStaticSlot(lOLevel.Masterlist.IndexOf(lOUnseen))
                    && !lOLevel.IsStaticSlotFree(lOLevel.Masterlist.IndexOf(lOUnseen)), true);

                // The level's list run empty although slots are free (lost where nobody told the level): they come back.
                List<int> lOFreeNow = new List<int>(lOLevel.FreeStaticSlots);

                while (lOLevel.TakeStaticSlot() > 0)
                {
                }

                UWObject lOLast = UWObjectFactory.Create(8, lOProperties);

                lOFreeNow.Sort();
                lbPut = lOEdit.Place(lOLast, lOSecond.X, lOSecond.Y, 3, 3, 0, false, UWWorldEdit.Arrival.PutDown) == UWWorldEdit.PlaceResult.Placed;
                Check.Bool("slots at creation: the list run empty, every slot nothing holds comes back and the highest is taken",
                    lbPut && lOLevel.Masterlist.IndexOf(lOLast) == lOFreeNow[lOFreeNow.Count - 1]
                    && lOLevel.FreeStaticSlots.Count == lOFreeNow.Count - 1, true);
                Check.Bool("slots at creation: ... not the carried things' (" + lOSack.SlotIndex + ", " + liDagger + ")",
                    !lOLevel.IsStaticSlotFree(lOSack.SlotIndex) && !lOLevel.IsStaticSlotFree(lOSack.Contents[1].SlotIndex)
                    && !lOLevel.IsStaticSlotFree(liDagger), true);
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        private static bool fSameBlock(byte[] pyOne, byte[] pyOther)
        {
            if (pyOne == null || pyOther == null || pyOne.Length != pyOther.Length)
                return false;

            for (int liAt = 0; liAt < pyOne.Length; liAt++)
            {
                if (pyOne[liAt] != pyOther[liAt])
                    return false;
            }

            return true;
        }

        /// <summary>Two dry open tiles of level 1 (no water, no lava) and a solid one.</summary>
        private static bool fFindWorldEditTiles(UWTileQueries pOQueries, out UWTilePos pOFirst, out UWTilePos pOSecond,
            out UWTilePos pOSolid)
        {
            List<UWTilePos> lOOpen = new List<UWTilePos>();

            pOSolid = new UWTilePos(0, 0);

            for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
            {
                for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                {
                    UWTile lOTile = pOQueries.GetTile(liX, liY);

                    if (lOTile != null && lOTile.TileType == UWTile.TileTypeEnum.open && !pOQueries.IsDestructiveTile(lOTile))
                        lOOpen.Add(new UWTilePos(liX, liY));
                }
            }

            pOFirst = lOOpen.Count > 0 ? lOOpen[0] : new UWTilePos(0, 0);
            pOSecond = lOOpen.Count > 1 ? lOOpen[1] : new UWTilePos(0, 0);

            return lOOpen.Count > 1 && pOQueries.GetTile(0, 0).TileType == UWTile.TileTypeEnum.solid;
        }

        /// <summary>An item into a tile, on to another, off the map's lists again; a solid tile
        /// refuses and leaves the record as it was.</summary>
        private static void fCheckWorldEditPlacement(DataImport pOData, UWLevel pOLevel, UWWorldEdit pOEdit,
            List<string> pOEvents, UWTilePos pOFirst, UWTilePos pOSecond, UWTilePos pOSolid)
        {
            UWTile lOFirst = pOLevel.GetTile(pOFirst.X, pOFirst.Y);
            UWTile lOSecond = pOLevel.GetTile(pOSecond.X, pOSecond.Y);
            UWObject lODagger = UWObjectFactory.Create(1, pOData.CommonObjectProperties);
            int liBefore = lOFirst.ObjectsInTile.Count;

            pOEvents.Clear();

            Check.Bool("place: an item into a dry open tile", pOEdit.Place(lODagger, pOFirst.X, pOFirst.Y, 5, 2, 7, true,
                UWWorldEdit.Arrival.PutDown) == UWWorldEdit.PlaceResult.Placed, true);
            Check.Bool("place: ... put down, appended at the end of the tile's chain",
                lOFirst.ObjectsInTile.Count == liBefore + 1 && lOFirst.ObjectsInTile[liBefore] == lODagger, true);
            Check.Int("place: ... the record names the tile and the spot (x*1000 + y*100 + xpos*10 + ypos)",
                (lODagger.TileX * 1000) + (lODagger.TileY * 100) + (lODagger.XPos * 10) + lODagger.YPos,
                (pOFirst.X * 1000) + (pOFirst.Y * 100) + 52);
            Check.Int("place: ... and the height", lODagger.ZPos, 7);
            Check.Str("place: ... ObjectPlaced after it joined the list", string.Join("; ", pOEvents),
                string.Format("placed 1 {0}/{1}", pOFirst.X, pOFirst.Y));

            pOEvents.Clear();
            pOEdit.Move(lODagger, pOFirst.X, pOFirst.Y);
            Check.Int("move: within its tile nothing happens", pOEvents.Count, 0);

            pOEdit.Move(lODagger, pOSecond.X, pOSecond.Y);
            Check.Bool("move: out of the first tile's chain", lOFirst.ObjectsInTile.Contains(lODagger), false);
            Check.Bool("move: ... to the head of the second's (set_phys_data's Obj_Add)",
                lOSecond.ObjectsInTile[0] == lODagger, true);
            Check.Int("move: ... the record follows", (lODagger.TileX * 100) + lODagger.TileY, (pOSecond.X * 100) + pOSecond.Y);
            Check.Str("move: ... ObjectMoved names both tiles", string.Join("; ", pOEvents),
                string.Format("moved 1 {0}/{1} {2}/{3}", pOFirst.X, pOFirst.Y, pOSecond.X, pOSecond.Y));

            pOEvents.Clear();
            Check.Bool("remove: the item leaves the world", pOEdit.Remove(lODagger), true);
            Check.Bool("remove: ... out of the chain", lOSecond.ObjectsInTile.Contains(lODagger), false);
            Check.Str("remove: ... ObjectRemoved for the picture", string.Join("; ", pOEvents), "removed 1");
            Check.Bool("remove: a second time it is in no list", pOEdit.Remove(lODagger), false);
            Check.Bool("remove: ... unless the picture still held it", pOEdit.Remove(lODagger, true), true);

            UWObject lORock = UWObjectFactory.Create(1, pOData.CommonObjectProperties);

            lORock.TileX = 9;
            lORock.XPos = 1;
            pOEvents.Clear();
            Check.Bool("place: a solid tile refuses", pOEdit.Place(lORock, pOSolid.X, pOSolid.Y, 5, 5, 5, true,
                UWWorldEdit.Arrival.PutDown) == UWWorldEdit.PlaceResult.Refused, true);
            Check.Int("place: ... the record is left as it was", (lORock.TileX * 10) + lORock.XPos, 91);
            Check.Int("place: ... and nothing is told", pOEvents.Count, 0);

            // A CREATURE PUT DOWN takes the tile into its record (drop_around_place's SET_HOMEX and SET_HOMEY, 2026-12-02): a
            // creation trap's copy of a creature of this level; put at the point itself (put_at's fallback) it keeps the word.
            UWNpc lOTemplate = null;

            foreach (UWObject lOObject in pOLevel.Masterlist)
            {
                if (lOObject is UWNpc lONpc && lONpc.RawNpcBytes != null && pOLevel.GetTile(lONpc.TileX, lONpc.TileY) != null
                    && (lONpc.TileX != pOSecond.X || lONpc.TileY != pOSecond.Y) && (lONpc.TileX != pOFirst.X || lONpc.TileY != pOFirst.Y))
                {
                    lOTemplate = lONpc;

                    break;
                }
            }

            if (lOTemplate == null)
            {
                Check.Fail("place: a creature's tile", "no creature with its bytes on this level");

                return;
            }

            UWCritterRecord lOTemplateRecord = new UWCritterRecord(lOTemplate);
            int liTemplateTile = (lOTemplateRecord.TileX * 100) + lOTemplateRecord.TileY;
            UWNpc lOCopy = UWObject.Clone(lOTemplate, pOLevel.Masterlist) as UWNpc;
            UWNpc lOAtPoint = UWObject.Clone(lOTemplate, pOLevel.Masterlist) as UWNpc;

            Check.Bool("place: a creation trap's copy of a creature put down", pOEdit.Place(lOCopy, pOSecond.X, pOSecond.Y, 4, 4,
                lOCopy.ZPos, true, UWWorldEdit.Arrival.PutDown) == UWWorldEdit.PlaceResult.Placed, true);
            Check.Int("place: ... its record takes the tile it was put on (drop_around_place, SET_HOMEX/Y)",
                (new UWCritterRecord(lOCopy).TileX * 100) + new UWCritterRecord(lOCopy).TileY, (pOSecond.X * 100) + pOSecond.Y);
            Check.Int("place: ... the template's record keeps its own", (lOTemplateRecord.TileX * 100) + lOTemplateRecord.TileY, liTemplateTile);
            Check.Bool("place: a copy put at the point itself (put_at's fallback)", pOEdit.Place(lOAtPoint, pOFirst.X, pOFirst.Y, 4, 4,
                lOAtPoint.ZPos, true, UWWorldEdit.Arrival.PutAtPoint) == UWWorldEdit.PlaceResult.Placed, true);
            Check.Int("place: ... keeps the copied tile word, as the original does",
                (new UWCritterRecord(lOAtPoint).TileX * 100) + new UWCritterRecord(lOAtPoint).TileY, liTemplateTile);
            pOEdit.Remove(lOCopy);
            pOEdit.Remove(lOAtPoint);
        }

        /// <summary>
        /// THE ORDER WITHIN A SQUARE (cleanup 4.0 follow-up, 2026-10-18): Obj_Add puts an object at
        /// the head of a square's list, Obj_AddEnd at its tail, and UWWorldEdit.Arrival says which
        /// an arrival is. A creature walking into a square with objects lands at the head
        /// (set_phys_data), what is put down lands at the tail (drop_around_place, ReturnObject),
        /// what is made on the spot or comes to rest at the head (creat_spell, mob_to_static), the
        /// debris takes the place of what it replaces (SET_ITEM). The saved chain is the list's
        /// order: the moved creature is the first object of its square in the block written.
        /// </summary>
        private static void fCheckWorldEditOrder(CheckContext pOContext, UWLevel pOLevel, UWWorldEdit pOEdit,
            UWTilePos pOFirst, UWTilePos pOSecond)
        {
            DataImport lOData = pOContext.Data;
            UWTile lOFirst = pOLevel.GetTile(pOFirst.X, pOFirst.Y);
            UWObject lODropped = UWObjectFactory.Create(1, lOData.CommonObjectProperties);
            UWObject lOThrown = UWObjectFactory.Create(2, lOData.CommonObjectProperties);
            UWObject lOFood = UWObjectFactory.Create(0xB0, lOData.CommonObjectProperties);
            UWObject lOAtPoint = UWObjectFactory.Create(3, lOData.CommonObjectProperties);
            UWObject lOBat = UWObjectFactory.Create(0x40, lOData.CommonObjectProperties);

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

            pOEdit.Place(lODropped, pOFirst.X, pOFirst.Y, 3, 3, 0, false, UWWorldEdit.Arrival.PutDown);
            Check.Bool("order: put down - the tail",
                lOFirst.ObjectsInTile[lOFirst.ObjectsInTile.Count - 1] == lODropped, true);

            pOEdit.Place(lOThrown, pOFirst.X, pOFirst.Y, 3, 3, 0, false, UWWorldEdit.Arrival.Landed);
            Check.Bool("order: come to rest - the head", lOFirst.ObjectsInTile[0] == lOThrown, true);

            pOEdit.Place(lOFood, pOFirst.X, pOFirst.Y, 3, 3, 0, false, UWWorldEdit.Arrival.Created);
            Check.Bool("order: conjured on the spot - the head, before the landed one",
                lOFirst.ObjectsInTile[0] == lOFood && lOFirst.ObjectsInTile[1] == lOThrown, true);

            pOEdit.Place(lOAtPoint, pOFirst.X, pOFirst.Y, 3, 3, 0, false, UWWorldEdit.Arrival.PutAtPoint);
            Check.Bool("order: put_at with no spot - the head", lOFirst.ObjectsInTile[0] == lOAtPoint, true);

            // A creature in the next square walks into the first, which holds objects now.
            pOEdit.Place(lOBat, pOSecond.X, pOSecond.Y, 3, 3, 0, false, UWWorldEdit.Arrival.Created);
            pOEdit.Move(lOBat, pOFirst.X, pOFirst.Y);
            Check.Bool("order: a creature walking into a square with objects - the head",
                lOFirst.ObjectsInTile.Count > 1 && lOFirst.ObjectsInTile[0] == lOBat, true);

            // The thrown thing becomes debris where it lies: the pile takes its place.
            int liAt = pOEdit.ListIndexOf(lOThrown);
            UWObject lODebris = UWObjectFactory.Create(UWObjectIds.FirstDebris, lOData.CommonObjectProperties);

            pOEdit.Remove(lOThrown);
            pOEdit.Place(lODebris, pOFirst.X, pOFirst.Y, 3, 3, 0, false, UWWorldEdit.Arrival.InPlace, liAt);
            Check.Bool("order: debris in place of what it replaces (index " + liAt + ")",
                liAt > 0 && pOEdit.ListIndexOf(lODebris) == liAt, true);

            fCheckSavedChainOrder(pOContext, pOLevel, lOFirst, lOBat);

            foreach (UWObject lOPlaced in new[] { lODropped, lOFood, lOAtPoint, lOBat, lODebris })
                pOEdit.Remove(lOPlaced);
        }

        /// <summary>The block UWLevelWriter builds from the level: the square's chain holds the
        /// list's ids in the list's order, the moved creature first.</summary>
        private static void fCheckSavedChainOrder(CheckContext pOContext, UWLevel pOLevel, UWTile pOTile, UWObject pOFirst)
        {
            string lsArk = pOContext.DataPath != null ? Path.Combine(pOContext.DataPath, "LEV.ARK") : null;

            if (lsArk == null || !File.Exists(lsArk))
            {
                Check.Fail("order: the saved chain", "no LEV.ARK");

                return;
            }

            byte[] lyArk = File.ReadAllBytes(lsArk);
            uint luOffset = BitConverter.ToUInt32(lyArk, 2 + (UWLevArkFile.Uw1.MapBlock(pOLevel.LevelNumber - 1) * 4));
            byte[] lyOriginal = new byte[UWLevArkFile.Uw1.BlockSize];

            Array.Copy(lyArk, (int)luOffset, lyOriginal, 0, lyOriginal.Length);

            byte[] lyBuilt = UWLevelWriter.BuildBlock(pOLevel, lyOriginal);
            int liTileAt = ((pOTile.Z * UWWorldScale.TilesPerAxis) + pOTile.X) * UWLevArkLayout.TileRecordSize;
            int liIndex = (int)(BitConverter.ToUInt32(lyBuilt, liTileAt) >> UWLevArkLayout.TileFirstObjectShift);
            List<int> lOChain = new List<int>();
            List<int> lOList = new List<int>();

            for (int liGuard = 0; liIndex != 0 && liGuard < 1024; liGuard++)
            {
                int liRecord = liIndex < UWLevArkLayout.MobileCount
                    ? UWLevArkLayout.MobileBase + (liIndex * UWLevArkLayout.MobileRecordSize)
                    : UWLevArkLayout.StaticBase + ((liIndex - UWLevArkLayout.MobileCount) * UWLevArkLayout.StaticRecordSize);

                lOChain.Add(BitConverter.ToUInt16(lyBuilt, liRecord) & 0x1FF);
                liIndex = BitConverter.ToUInt16(lyBuilt, liRecord + 4) >> 6;
            }

            foreach (UWObject lOObject in pOTile.ObjectsInTile)
                lOList.Add(lOObject.ID);

            Check.Str("order: the saved chain is the list's order", string.Join(",", lOChain), string.Join(",", lOList));
            Check.Int("order: ... the moved creature first", lOChain.Count > 0 ? lOChain[0] : -1, pOFirst.ID);
        }

        /// <summary>A creature takes its mobile slot from the top of the free list when placed and
        /// gives it back on removal - onto the top again, out of the active list; Forget gives it
        /// back without a word to the picture.</summary>
        private static void fCheckWorldEditCreature(DataImport pOData, UWLevel pOLevel, UWWorldEdit pOEdit,
            List<string> pOEvents, UWTilePos pOAt)
        {
            int liTop = pOLevel.FreeMobileSlots.Count > 0 ? pOLevel.FreeMobileSlots[pOLevel.FreeMobileSlots.Count - 1] : -1;
            int liFree = pOLevel.FreeMobileSlots.Count;
            UWObject lOBat = UWObjectFactory.Create(0x40, pOData.CommonObjectProperties);

            Check.Bool("creature: placed", pOEdit.Place(lOBat, pOAt.X, pOAt.Y, 3, 3, 0, false, UWWorldEdit.Arrival.Created)
                == UWWorldEdit.PlaceResult.Placed, true);
            Check.Int("creature: ... takes the top of the mobile free list", pOLevel.Masterlist.IndexOf(lOBat), liTop);
            Check.Int("creature: ... which leaves it", pOLevel.FreeMobileSlots.Count, liFree - 1);
            Check.Bool("creature: ... and joins the active list at the end",
                pOLevel.ActiveMobiles.Count > 0 && pOLevel.ActiveMobiles[pOLevel.ActiveMobiles.Count - 1] == liTop, true);

            pOEvents.Clear();
            Check.Bool("creature: removed", pOEdit.Remove(lOBat), true);
            Check.Bool("creature: ... its slot is the top of the free list again",
                pOLevel.FreeMobileSlots.Count == liFree && pOLevel.FreeMobileSlots[liFree - 1] == liTop, true);
            Check.Int("creature: ... and out of the active list", pOLevel.GetActiveMobileOrder(liTop), int.MaxValue);

            UWObject lOSecondBat = UWObjectFactory.Create(0x40, pOData.CommonObjectProperties);

            pOEdit.Place(lOSecondBat, pOAt.X, pOAt.Y, 3, 3, 0, false, UWWorldEdit.Arrival.Created);
            Check.Int("creature: the next one takes the same slot", pOLevel.Masterlist.IndexOf(lOSecondBat), liTop);

            pOEvents.Clear();
            Check.Bool("forget: a dying creature leaves the list", pOEdit.Forget(lOSecondBat), true);
            Check.Int("forget: ... without a word to the picture", pOEvents.Count, 0);
            Check.Bool("forget: ... and gives its slot back",
                pOLevel.FreeMobileSlots.Count == liFree && pOLevel.FreeMobileSlots[liFree - 1] == liTop, true);
        }

        /// <summary>A level with no static slot left: GetFreeObject culls up to ten far objects
        /// and refuses the new one when that does not suffice.</summary>
        private static void fCheckWorldEditFullLevel(DataImport pOData, UWLevel pOLevel, UWWorldEdit pOEdit,
            List<string> pOEvents, UWTilePos pOAt)
        {
            int liMobile;
            int liStatic;

            UWObjectLimitRules.CountUsage(pOLevel, out liMobile, out liStatic);

            // The player carries what fills the level to the last slot: nothing to cull for.
            pOEdit.CarriedObjectCount = () => UWObjectLimitRules.StaticSlots - liStatic - 1;
            pOEdit.PlayerTile = () => pOAt;
            pOEvents.Clear();

            UWObject lOLast = UWObjectFactory.Create(1, pOData.CommonObjectProperties);

            Check.Bool("full: the last slot is taken without culling",
                pOEdit.Place(lOLast, pOAt.X, pOAt.Y, 3, 3, 0, false, UWWorldEdit.Arrival.PutDown)
                == UWWorldEdit.PlaceResult.Placed, true);
            Check.Int("full: ... nothing culled (its own ObjectPlaced only)", pOEvents.Count, 1);

            // Now carrying as much as the level holds: every request culls, and it never suffices.
            pOEdit.CarriedObjectCount = () => UWObjectLimitRules.StaticSlots;
            pOEvents.Clear();

            UWObject lORefused = UWObjectFactory.Create(1, pOData.CommonObjectProperties);
            UWWorldEdit.PlaceResult leResult = pOEdit.Place(lORefused, pOAt.X, pOAt.Y, 3, 3, 0, false,
                UWWorldEdit.Arrival.PutDown);
            int liCulled = pOEvents.FindAll(psEvent => psEvent.StartsWith("removed")).Count;

            Check.Bool("full: an object finds no slot and is refused", leResult == UWWorldEdit.PlaceResult.Refused, true);
            Check.Bool("full: ... after culling some far objects, ten at most (" + liCulled + ")",
                liCulled > 0 && liCulled <= UWObjectLimitRules.StaticCullLimit, true);
            Check.Bool("full: ... and only removals were told",
                pOEvents.TrueForAll(psEvent => psEvent.StartsWith("removed")), true);

            pOEdit.CarriedObjectCount = null;
            pOEdit.Remove(lOLast);
        }

        /// <summary>Decision 8: an effect takes the top of the static free list while it lives and
        /// counts against the static slots, as put_effect's CreateObj does; with no slot free there
        /// is no effect, and nothing is culled for one. Giving the slots back, the last first,
        /// leaves the free list as it was.</summary>
        private static void fCheckWorldEditEffects(DataImport pOData, UWLevel pOLevel, UWWorldEdit pOEdit,
            List<string> pOEvents, UWTilePos pOAt)
        {
            // What the checks before this one took away is settled first (UWLevel.LeftStaticSlots).
            pOEdit.SettleLeftSlots();

            List<int> lOFreeBefore = new List<int>(pOLevel.FreeStaticSlots);
            int liTop = lOFreeBefore[lOFreeBefore.Count - 1];
            int liMobile;
            int liStatic;
            int liToken;

            UWObjectLimitRules.CountUsage(pOLevel, out liMobile, out liStatic);
            pOEvents.Clear();

            Check.Bool("effect: takes a slot", pOEdit.TryTakeEffectSlot(out liToken), true);
            Check.Bool("effect: ... the top of the static free list",
                pOLevel.FreeStaticSlots.Count == lOFreeBefore.Count - 1 && !pOLevel.IsStaticSlotFree(liTop), true);
            Check.Int("effect: ... held while it lives", pOEdit.EffectSlotsHeld, 1);

            int liCountAfter;

            UWObjectLimitRules.CountUsage(pOLevel, out liMobile, out liCountAfter);
            Check.Int("effect: ... in no tile list (the count of the level is the same)", liCountAfter, liStatic);
            Check.Int("effect: ... and nothing told to the view", pOEvents.Count, 0);

            pOEdit.ReleaseEffectSlot(liToken);
            Check.Bool("effect: ended, its slot is the top again",
                pOLevel.FreeStaticSlots.Count == lOFreeBefore.Count && pOLevel.FreeStaticSlots[lOFreeBefore.Count - 1] == liTop, true);
            Check.Int("effect: ... none held", pOEdit.EffectSlotsHeld, 0);

            pOEdit.ReleaseEffectSlot(liToken);
            Check.Int("effect: giving it back twice changes nothing", pOLevel.FreeStaticSlots.Count, lOFreeBefore.Count);

            // One static slot left: the first effect takes it, the second finds none and culls nothing.
            pOEdit.CarriedObjectCount = () => UWObjectLimitRules.StaticSlots - liStatic - 1;

            int liFirst;
            int liSecond;

            Check.Bool("effect: the last free slot", pOEdit.TryTakeEffectSlot(out liFirst), true);
            Check.Bool("effect: then there is none - no effect", pOEdit.TryTakeEffectSlot(out liSecond), false);
            Check.Int("effect: ... and nothing was culled for it", pOEvents.Count, 0);

            UWObject lOItem = UWObjectFactory.Create(1, pOData.CommonObjectProperties);

            pOEdit.PlayerTile = () => pOAt;

            UWWorldEdit.PlaceResult leResult = pOEdit.Place(lOItem, pOAt.X, pOAt.Y, 3, 3, 0, false,
                UWWorldEdit.Arrival.PutDown);

            Check.Bool("effect: a running effect's slot counts for an object placed meanwhile (it culls)",
                pOEvents.Exists(psEvent => psEvent.StartsWith("removed")), true);

            if (leResult != UWWorldEdit.PlaceResult.Refused)
                pOEdit.Remove(lOItem);

            pOEdit.CarriedObjectCount = null;

            int liThird;

            pOEdit.TryTakeEffectSlot(out liThird);
            pOEdit.ReleaseAllEffectSlots();
            Check.Int("effect: all given back, none held", pOEdit.EffectSlotsHeld, 0);

            // Since the slots at creation (2026-12-03) the thing placed meanwhile took a number and gave it back, and the
            // culled things' numbers came back with it: every slot free before is free again, and one more for each
            // thing that went.
            int liStaticNow;

            pOEdit.SettleLeftSlots();
            UWObjectLimitRules.CountUsage(pOLevel, out liMobile, out liStaticNow);
            Check.Bool("effect: ... every static slot free before is free again, and the culled things' with them",
                lOFreeBefore.TrueForAll(pOLevel.IsStaticSlotFree)
                && pOLevel.FreeStaticSlots.Count == lOFreeBefore.Count + (liStatic - liStaticNow), true);
        }

        /// <summary>
        /// Decision 9, the original's GetLevel (GAMEWRAP.C): the level is there, the carried
        /// objects take their numbers in the order of their chain (a container before its
        /// contents), and only then is room made - culling only what the slots did not cover.
        /// Leaving gives back the effects' slots and then the carried ones, so the free list is
        /// what it was. On level 2 of the loaded world.
        /// </summary>
        private static void fCheckLevelChangeOrder(DataImport pOData)
        {
            UWLevel lOLevel = pOData.Levels.Count > 1 ? pOData.Levels[1] : null;

            if (lOLevel == null || lOLevel.FreeStaticSlots == null || lOLevel.FreeStaticSlots.Count < 8)
            {
                Check.Fail("level change", "level 2 has no static free list to take from");

                return;
            }

            UWWorldEdit lOEdit = new UWWorldEdit(new UWTileQueries(lOLevel, pOData));
            UWObject lOSack = UWObjectFactory.Create(UWObjectIds.FirstContainer, pOData.CommonObjectProperties);

            lOSack.HasQuantity = false;
            lOSack.Quantity = 0;
            lOSack.EnsureContentsLoaded(lOLevel.Masterlist);
            lOSack.Contents.Add(UWObjectFactory.Create(1, pOData.CommonObjectProperties));
            lOSack.Contents.Add(UWObjectFactory.Create(2, pOData.CommonObjectProperties));

            UWObject lODagger = UWObjectFactory.Create(1, pOData.CommonObjectProperties);
            List<UWObject> lOChain = new List<UWObject> { lOSack, lODagger };
            int liCarried = UWObjectLimitRules.CountObjects(lOChain);
            List<int> lOFreeBefore = new List<int>(lOLevel.FreeStaticSlots);
            int liTop = lOFreeBefore.Count - 1;
            int liCulled = UWLevelChangeRules.Arrive(lOEdit, lOChain, liCarried, 32, 32);

            Check.Int("level change: four carried objects arrive in a level with room, nothing culled", liCulled, 0);
            Check.Seq("level change: ... numbered in chain order, the sack before its contents, from the top",
                new[] { lOSack.SlotIndex, lOSack.Contents[0].SlotIndex, lOSack.Contents[1].SlotIndex, lODagger.SlotIndex },
                new[] { lOFreeBefore[liTop], lOFreeBefore[liTop - 1], lOFreeBefore[liTop - 2], lOFreeBefore[liTop - 3] });

            int liToken;

            lOEdit.TryTakeEffectSlot(out liToken);
            UWLevelChangeRules.Leave(lOEdit, lOChain);

            List<int> lOFreeAfter = new List<int>(lOLevel.FreeStaticSlots);
            List<int> lOSortedBefore = new List<int>(lOFreeBefore);

            lOFreeAfter.Sort();
            lOSortedBefore.Sort();
            Check.Bool("level change: leaving gives back the effect's slot and the carried ones - the same slots free",
                string.Join(",", lOFreeAfter) == string.Join(",", lOSortedBefore), true);
            Check.Int("level change: ... the effect's first, so it lies below the four carried ones (ClearObjectList's order)",
                lOLevel.FreeStaticSlots[lOLevel.FreeStaticSlots.Count - 5], lOFreeBefore[liTop - 4]);
            Check.Int("level change: ... no number left on the carried objects",
                lOSack.SlotIndex + lOSack.Contents[0].SlotIndex + lOSack.Contents[1].SlotIndex + lODagger.SlotIndex, 0);

            // A full level: the inventory exceeds the free static slots by five.
            int liMobile;
            int liStatic;

            UWObjectLimitRules.CountUsage(lOLevel, out liMobile, out liStatic);

            bool lbNumberedFirst = true;
            int liRemoved = 0;

            lOEdit.ObjectRemoved += pOObject =>
            {
                if (liRemoved++ == 0)
                    lbNumberedFirst = lOChain.TrueForAll(pOCarried => pOCarried.SlotIndex > 0);
            };

            liCulled = UWLevelChangeRules.Arrive(lOEdit, lOChain, UWObjectLimitRules.StaticSlots - liStatic + 5, 32, 32);

            Check.Bool("level change: arriving in a full level culls (" + liCulled + ")", liCulled > 0 && liCulled == liRemoved, true);
            Check.Bool("level change: ... after the carried objects took their numbers", lbNumberedFirst, true);

            UWObjectLimitRules.CountUsage(lOLevel, out liMobile, out int liStaticAfter);
            Check.Bool("level change: ... until level and inventory fit (" + liStaticAfter + " in the level)",
                liStaticAfter + UWObjectLimitRules.StaticSlots - liStatic + 5 <= UWObjectLimitRules.StaticSlots, true);

            UWLevelChangeRules.Leave(lOEdit, lOChain);
        }

        /// <summary>Armageddon (WipeAll): every tile list empty and the object store as Map_ObjFix
        /// (OBJECTS.C) leaves it - every slot free, the highest on top, the active list and the
        /// animation list empty. Runs last: level 1 stays empty until the runner reloads.</summary>
        private static void fCheckWorldEditWipe(DataImport pOData, UWLevel pOLevel, UWWorldEdit pOEdit,
            List<string> pOEvents, UWTilePos pOAt)
        {
            pOEvents.Clear();
            pOEdit.WipeAll();

            int liLeft = 0;

            foreach (UWTile lOTile in pOLevel.TileData)
                liLeft += lOTile.ObjectsInTile.Count;

            Check.Int("wipe: no object left in any tile", liLeft, 0);
            Check.Str("wipe: ... LevelCleared once, nothing else", string.Join("; ", pOEvents), "cleared");
            Check.Int("wipe: every mobile slot from 2 is free", pOLevel.FreeMobileSlots.Count, 254);
            Check.Int("wipe: ... the highest on top", pOLevel.FreeMobileSlots[pOLevel.FreeMobileSlots.Count - 1], 255);
            Check.Int("wipe: every static slot is free", pOLevel.FreeStaticSlots.Count, 768);
            Check.Int("wipe: ... the highest on top", pOLevel.FreeStaticSlots[pOLevel.FreeStaticSlots.Count - 1], 1023);
            Check.Int("wipe: the active list is empty", pOLevel.ActiveMobiles.Count, 0);
            Check.Int("wipe: the animation list is empty", pOLevel.Animations.Entries.Count, 0);

            UWObject lOBat = UWObjectFactory.Create(0x40, pOData.CommonObjectProperties);

            pOEdit.Place(lOBat, pOAt.X, pOAt.Y, 3, 3, 0, false, UWWorldEdit.Arrival.Created);
            Check.Int("wipe: a creature made afterwards takes slot 255", pOLevel.Masterlist.IndexOf(lOBat), 255);
            Check.Int("wipe: ... the first of the active list", pOLevel.GetActiveMobileOrder(255), 0);
        }

        /// <summary>No slot both free and in use: the mobile free list and the active list are
        /// disjoint, and no creature in a tile list sits on a free slot.</summary>
        private static void fCheckWorldEditListsAgree(UWLevel pOLevel)
        {
            HashSet<int> lOFree = new HashSet<int>(pOLevel.FreeMobileSlots);
            int liClashes = 0;

            foreach (int liActive in pOLevel.ActiveMobiles)
            {
                if (lOFree.Contains(liActive))
                    liClashes++;
            }

            foreach (UWTile lOTile in pOLevel.TileData)
            {
                foreach (UWObject lOObject in lOTile.ObjectsInTile)
                {
                    int liIndex = lOObject is UWNpc ? pOLevel.Masterlist.IndexOf(lOObject) : -1;

                    if (liIndex >= 0 && lOFree.Contains(liIndex))
                        liClashes++;
                }
            }

            Check.Int("lists: no mobile slot is free and in use at once", liClashes, 0);
        }
    }
}
