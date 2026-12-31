#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Writes a level back into its LEV.ARK block - tiles, object lists, free lists.
    ///
    /// THE REFERENCE DOES THIS DIFFERENTLY: it keeps the raw block bytes in memory and changes
    /// them directly during play, its writer only copies. We break them up into UWTile and
    /// UWObject on load. That is why the block is REBUILT from the model here - on top of the
    /// original block: only what the model knows is overwritten, everything else stays byte
    /// for byte. A level in which nothing has changed therefore comes out byte-identical.
    /// That is exactly what the round-trip test checks.
    ///
    /// THE LAYOUT OF A BLOCK is UWLevArkLayout's (0x7C08 bytes: tiles, mobile and static
    /// objects, the two free lists, the active mobile list and the three counts); the records
    /// are written by UWObjectRecordCodec and UWNpcRecordCodec, the lists by UWLevArkCodec.
    ///
    /// WHO LIVES AND WHO DOES NOT: what counts is what is reachable from the tiles - via the
    /// chain (Link) and via the special link in the quantity field, as long as an object
    /// carries no quantity. This is done twice: once on the original bytes, once on the
    /// model. What was reachable only in the original has been removed (picked up, slain);
    /// what exists only in the model and has no number is new (put down, conjured,
    /// dropped). The free list itself is NOT recalculated from reachability - that would
    /// lose slots the original occupies for reasons we do not know. The list is only
    /// extended by what was removed and shortened by what is new, both at the TOP, just as
    /// the original itself releases and allocates.
    ///
    /// THE MODEL'S OBJECTS STAY UNCHANGED - only the bytes get the new references. Sole
    /// exception: after writing, a new object is placed into the Masterlist at its number,
    /// so the next save recognises it and does not move it again.
    ///
    /// THE ORDER OF THE WORK is the order of the collected list (order: tile by tile, each
    /// object followed by its contents), not a dictionary's enumeration.
    /// It decides which new creature is appended to the active list first.
    ///
    /// THE THINGS IN FLIGHT (UWLevel.InFlight) go back into their tiles' lists as the
    /// original keeps them: mobile records (a mobile slot, the nineteen bytes from the motion's
    /// record, UWMobileRecordCodec) on the active mobile list, at their place in the list (the head
    /// once they changed tiles). The original and ours load them as flights again.
    /// </summary>
    public sealed class UWLevelWriter
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.LevelWriter).</summary>
        public UWLevelWriter(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>What could not be written during the last call - for instance because the
        /// free list was empty. Empty means: everything is in. The session's diagnostics
        /// (UWSessionDiagnostics.WriterWarnings).</summary>
        public List<string> Warnings
        {
            get { return _session.Diagnostics.WriterWarnings; }
        }

        public byte[] BuildBlock(UWLevel level, byte[] original)
        {
            return BuildBlock(level, original, out _, out _);
        }

        /// <summary>The block; indices: the number every object got, for the animation list that follows the level
        /// (UWSaveCodec.SaveWorld); numbered: how many objects the writer had to number itself, the ones that came without
        /// a number (a thing placed through UWWorldEdit has its number already).</summary>
        public byte[] BuildBlock(UWLevel? level, byte[] original, out Dictionary<UWObject, int> indices, out int numbered)
        {
            byte[] block = (byte[])original.Clone();
            indices = new Dictionary<UWObject, int>();
            numbered = 0;

            if (level == null
                || original.Length < UWLevArkLayout.CommonBlockSize)
                return block;

            List<UWObject?> master = level.Masterlist;

            // --- 0. The tiles' lists as they go into the file: each with its flights linked back in.
            Dictionary<UWObject, UWMobileRecord> flights = new Dictionary<UWObject, UWMobileRecord>();
            List<UWObject>?[] chains = ChainsWithFlights(level, flights);

            // --- 1. Who sits where in the file - an object's number is its slot in the
            //        Masterlist, as long as it is below 1024.
            Dictionary<UWObject, int> originalIndex = new Dictionary<UWObject, int>();

            for (int at = 0; at < UWLevArkLayout.ObjectCount && at < master.Count; at++)
            {
                UWObject? there = master[at];

                if (there != null && !originalIndex.ContainsKey(there))
                    originalIndex[there] = at;
            }

            HashSet<int> reachOriginal = ReachFromBytes(original);

            // --- 2. What is alive now, including chain order
            HashSet<UWObject> live = new HashSet<UWObject>();
            Dictionary<UWObject, List<UWObject>> children = new Dictionary<UWObject, List<UWObject>>();
            HashSet<UWObject> unresolved = new HashSet<UWObject>();
            List<UWObject> order = new List<UWObject>();

            for (int tile = 0; tile < UWLevArkLayout.TileCount && tile < level.TileData.Length; tile++)
            {
                List<UWObject>? chain = chains[tile];

                if (chain == null)
                    continue;

                foreach (UWObject obj in chain)
                    Collect(obj, master, live, children, unresolved, order);
            }

            // --- 3. Numbers: whoever has one keeps it - every thing placed in the level
            //        (UWWorldEdit, slots at creation) has one; what comes without one gets a slot from the top
            //        of the free list.
            // THE STATIC FREE LIST IS THE LEVEL'S OWN: a thing
            // takes its number when it joins the level and the slot of one destroyed goes back then (UWWorldEdit), so the
            // list in memory has the order of play, as the original's has. The file's list is the level's
            // with what the level cannot know settled below (HELD WHILE PLAYING, FREE IN THE FILE).
            List<int> mobileFree = UWLevArkCodec.ReadMobileFreeList(original, 0);
            List<int> fileStaticFree = UWLevArkCodec.ReadStaticFreeList(original, 0);
            bool levelsList = level.FreeStaticSlots != null;
            List<int> staticFree = levelsList ? new List<int>(level.FreeStaticSlots) : fileStaticFree;

            indices = new Dictionary<UWObject, int>();
            HashSet<int> used = new HashSet<int>();

            foreach (UWObject obj in order)
            {
                int index;

                // A flight keeps only a mobile number - the slot its record holds first; one that was a
                // lying object (knocked loose, a throw from the bag) gets a mobile slot, as
                // static_to_mob and missile_fire take one.
                UWMobileRecord flight;

                if (flights.TryGetValue(obj, out flight) && flight.Slot >= UWLevArkLayout.FirstFreeMobileSlot
                    && UWLevArkLayout.IsMobileSlot(flight.Slot) && flight.Slot < master.Count
                    && master[flight.Slot] == obj && !used.Contains(flight.Slot))
                {
                    indices[obj] = flight.Slot;
                    used.Add(flight.Slot);
                }
                else if (originalIndex.TryGetValue(obj, out index) && index >= UWLevArkLayout.FirstFreeMobileSlot
                    && (flight == null || UWLevArkLayout.IsMobileSlot(index)))
                {
                    indices[obj] = index;
                    used.Add(index);
                }
            }

            // Removed: was reachable in the original, is not any more. The slot goes onto the
            // top of the free list - before anything new is allocated, just as in the original.
            List<int> removed = new List<int>();

            foreach (int index in reachOriginal)
            {
                if (index >= UWLevArkLayout.FirstFreeMobileSlot && !used.Contains(index))
                    removed.Add(index);
            }

            removed.Sort();

            // Occupied slots have no business being on any free list.
            mobileFree.RemoveAll(index => used.Contains(index));
            staticFree.RemoveAll(index => used.Contains(index));

            if (levelsList)
            {
                // ... nor on the level's own.
                foreach (int index in new List<int>(level.FreeStaticSlots))
                {
                    if (used.Contains(index))
                        level.ClaimStaticSlot(index);
                }

                // What left the tiles' lists and was not settled yet (UWLevel.LeftStaticSlots), in the order it left. A
                // thing the player picked up is among them: what he carries lies in no slot of the file.
                foreach (int index in level.LeftStaticSlots)
                {
                    if (UWLevArkLayout.IsStaticSlot(index) && !used.Contains(index) && !staticFree.Contains(index))
                        staticFree.Add(index);
                }
            }

            foreach (int index in removed)
            {
                List<int> list = UWLevArkLayout.IsMobileSlot(index) ? mobileFree : staticFree;

                if (!list.Contains(index))
                    list.Add(index);
            }

            // The leaked copies of a split stack go back onto the free list, after the removed.
            TidyLeakedCopies(level, original, reachOriginal, used, mobileFree, staticFree);

            // HELD WHILE PLAYING, FREE IN THE FILE: the slots the carried things and the running effects took from the
            // level's list (UWCarriedSlots, UWWorldEdit.TryTakeEffectSlot) - free in the file read, off the level's list,
            // used by nothing written. They go back last, in the file's own order, so they are on top again: the
            // inventory takes the same numbers on loading (the original frees its inventory onto the top before it writes
            // the level, FreePlayerInv in inv/INVSAVE.C), and a level nothing happened in comes back byte for byte.
            if (levelsList)
            {
                foreach (int index in fileStaticFree)
                {
                    if (!used.Contains(index) && !staticFree.Contains(index))
                        staticFree.Add(index);
                }
            }

            // What comes without a number still gets one here, from the top: a thing made where no placement saw it (a
            // creature's belongings, a flight without a mobile slot). numbered counts them.
            List<UWObject> dropped = new List<UWObject>();
            numbered = 0;

            foreach (UWObject obj in order)
            {
                if (indices.ContainsKey(obj))
                    continue;

                // Critters need a mobile slot with the extra bytes, and so does a thing in flight.
                bool critter = UWObjectIds.IsCreature(obj.ID);
                bool flight = flights.ContainsKey(obj);
                List<int> list = critter || flight ? mobileFree : staticFree;

                // An item may take a mobile slot if need be, but a critter may not take a
                // static one - it would lack the extra bytes. A flight without a mobile slot is
                // written as a lying object where it is.
                if (list.Count == 0 && !critter && mobileFree.Count > 0)
                    list = mobileFree;

                if (list.Count == 0 && flight && staticFree.Count > 0)
                {
                    list = staticFree;
                    Warnings.Add(string.Format("Level {0}: no mobile slot for object {1} in flight, saved lying", level.LevelNumber, obj.ID));
                }

                if (list.Count == 0)
                {
                    dropped.Add(obj);
                    Warnings.Add(string.Format("Level {0}: no free slot for object {1}", level.LevelNumber, obj.ID));
                    continue;
                }

                int index = list[list.Count - 1];

                // A CARRIED OBJECT KEEPS ITS NUMBER: in the original it already lives in that static
                // slot (UWCarriedSlots), and handing it over - to Shak for repair - does not move it.
                // A conversation may have kept the number (Shak's global 2, take_id_from_npc), so a
                // new one from the top of the free list would lose the item after saving.
                if (!critter && !flight && UWLevArkLayout.IsStaticSlot(obj.SlotIndex) && staticFree.Contains(obj.SlotIndex))
                {
                    index = obj.SlotIndex;
                    staticFree.Remove(index);
                }
                else
                    list.RemoveAt(list.Count - 1);

                indices[obj] = index;
                used.Add(index);
                numbered++;

                if (levelsList)
                    level.ClaimStaticSlot(index);
            }

            // --- 4. Chain successors: tile chains and child chains
            Dictionary<UWObject, int> successors = new Dictionary<UWObject, int>();

            for (int tile = 0; tile < UWLevArkLayout.TileCount && tile < level.TileData.Length; tile++)
            {
                List<UWObject>? chain = chains[tile];

                if (chain != null)
                    LinkChain(chain, indices, successors);
            }

            foreach (KeyValuePair<UWObject, List<UWObject>> pair in children)
                LinkChain(pair.Value, indices, successors);

            // --- 5. Write records, in the collected order
            foreach (UWObject obj in order)
            {
                int index;

                if (!indices.TryGetValue(obj, out index))
                    continue;

                int offset = UWLevArkLayout.ObjectOffset(index);

                int next;

                if (!successors.TryGetValue(obj, out next))
                    next = 0;

                int special = obj.Quantity & UWObjectRecordCodec.QuantityMask;

                if (!obj.HasQuantity && !unresolved.Contains(obj))
                {
                    List<UWObject> kids;

                    special = children.TryGetValue(obj, out kids) && kids.Count > 0
                        && indices.ContainsKey(kids[0])
                        ? indices[kids[0]]
                        : 0;
                }

                UWObjectRecordCodec.Write(block, offset, obj, obj.ID, next, special);

                UWMobileRecord flight;

                if (flights.TryGetValue(obj, out flight))
                {
                    UWBinary.Write16(block, offset + 2, UWMobileRecordCodec.PositionWord(flight));

                    if (UWLevArkLayout.IsMobileSlot(index))
                    {
                        byte[] mobile = UWMobileRecordCodec.Write(flight, (obj as UWNpc)?.RawNpcBytes);

                        System.Array.Copy(mobile, 0, block, offset + UWObjectRecordCodec.RecordSize, mobile.Length);
                    }
                }
                else if (UWLevArkLayout.IsMobileSlot(index) && obj is UWNpc npc)
                    UWNpcRecordCodec.Write(block, offset + UWObjectRecordCodec.RecordSize, npc);
            }

            // A removed slot loses its object number - that is how the original releases
            // (ObjectFreeLists.ReleaseFreeObject sets item_id to zero).
            foreach (int index in removed)
            {
                if (used.Contains(index))
                    continue;

                UWObjectRecordCodec.ClearId(block, UWLevArkLayout.ObjectOffset(index));
            }

            // --- 6. Tiles
            for (int tileIndex = 0; tileIndex < UWLevArkLayout.TileCount && tileIndex < level.TileData.Length; tileIndex++)
            {
                UWTile tile = level.TileData[tileIndex];

                if (tile == null)
                    continue;

                int head = 0;

                List<UWObject>? chain = chains[tileIndex];

                if (chain != null)
                {
                    foreach (UWObject obj in chain)
                    {
                        if (obj != null && indices.ContainsKey(obj))
                        {
                            head = indices[obj];
                            break;
                        }
                    }
                }

                // The floor texture stays as it was in the file: at runtime it only changes
                // for display (maze navigation, see UWMazeNavigation).
                uint word = tile.RawTileData;

                word = (word & ~0xFu) | ((uint)tile.TileType & 0xFu);
                word = (word & ~0xF0u) | ((uint)tile.FloorHeight & 0xF0u);
                word = (word & ((1u << UWLevArkLayout.TileFirstObjectShift) - 1)) | ((uint)head << UWLevArkLayout.TileFirstObjectShift);

                UWBinary.Write32(block, tileIndex * UWLevArkLayout.TileRecordSize, (int)word);
            }

            // --- 7. Free lists and active critters
            UWLevArkCodec.WriteMobileFreeList(block, 0, mobileFree);
            UWLevArkCodec.WriteStaticFreeList(block, 0, staticFree);
            WriteActiveMobiles(block, original, level, chains, flights, order, indices);

            // --- 8. New objects into the Masterlist at their number
            foreach (KeyValuePair<UWObject, int> pair in indices)
            {
                int current;

                if (originalIndex.TryGetValue(pair.Key, out current) && current == pair.Value)
                    continue;

                while (master.Count <= pair.Value)
                    master.Add(null);

                master[pair.Value] = pair.Key;
            }

            return block;
        }

        /// <summary>
        /// The tiles' lists with the level's flights linked back in (UWLevel.InFlight): each at its
        /// place (UWMobileRecord.ChainPosition, the head once it changed tiles), the lowest place first
        /// so that two flights of one tile come back in their order. A tile without flights gives its
        /// own list. flights collects the flights by their objects.
        /// </summary>
        private static List<UWObject>?[] ChainsWithFlights(UWLevel level, Dictionary<UWObject, UWMobileRecord> flights)
        {
            List<UWObject>?[] chains = new List<UWObject>?[UWLevArkLayout.TileCount];
            bool[] copied = new bool[UWLevArkLayout.TileCount];

            for (int tileIndex = 0; tileIndex < UWLevArkLayout.TileCount && tileIndex < level.TileData.Length; tileIndex++)
            {
                UWTile tile = level.TileData[tileIndex];

                chains[tileIndex] = tile != null ? tile.ObjectsInTile : null;
            }

            List<UWMobileRecord> added = new List<UWMobileRecord>();

            foreach (UWMobileRecord flight in level.InFlight)
            {
                if (flight != null && flight.Object != null && !flights.ContainsKey(flight.Object))
                {
                    flights[flight.Object] = flight;
                    added.Add(flight);
                }
            }

            // Stable: two flights at the same place keep the order of InFlight.
            foreach (UWMobileRecord flight in Enumerable.OrderBy(added, record => record.ChainPosition))
            {
                int tile = ((flight.TileY & 0x3F) * UWWorldScale.TilesPerAxis) + (flight.TileX & 0x3F);

                if (!(flight.Object is UWObject thing))
                    continue;

                List<UWObject>? chain = chains[tile];

                if (tile >= level.TileData.Length || level.TileData[tile] == null
                    || (chain != null && chain.Contains(thing)))
                {
                    flights.Remove(thing);

                    continue;
                }

                if (chain == null || !copied[tile])
                {
                    chain = chain != null ? new List<UWObject>(chain) : new List<UWObject>();
                    chains[tile] = chain;
                    copied[tile] = true;
                }

                chain.Insert(Math.Max(0, Math.Min(flight.ChainPosition, chain.Count)), thing);
            }

            return chains;
        }

        /// <summary>Adds an object and everything attached to it to the order.
        /// </summary>
        private static void Collect(UWObject obj, List<UWObject?> master, HashSet<UWObject> live,
            Dictionary<UWObject, List<UWObject>> children, HashSet<UWObject> unresolved, List<UWObject> order)
        {
            if (obj == null || !live.Add(obj))
                return;

            order.Add(obj);

            if (obj.HasQuantity)
                return;

            List<UWObject> kids = new List<UWObject>();

            if (obj.LinksToTarget && obj.Contents.Count == 0 && obj.Quantity != 0
                && (obj.Quantity >= master.Count || master[obj.Quantity] == null))
            {
                // A trap's or trigger's link that names nothing - then the field stays as it was.
                unresolved.Add(obj);
                return;
            }

            // In chain order - the bytes depend on it. At most ObjectCount objects behind a link, a circle
            // ends the walk.
            foreach (UWObject held in UWObjectChain.Held(obj, master, UWLevArkLayout.ObjectCount))
            {
                if (held != null)
                    kids.Add(held);
            }

            if (kids.Count == 0)
                return;

            children[obj] = kids;

            foreach (UWObject kid in kids)
                Collect(kid, master, live, children, unresolved, order);
        }

        private static void LinkChain(List<UWObject> chain, Dictionary<UWObject, int> index, Dictionary<UWObject, int> next)
        {
            UWObject? previous = null;

            foreach (UWObject obj in chain)
            {
                if (obj == null || !index.ContainsKey(obj))
                    continue;

                // Whoever already has a place in a chain stays there.
                if (next.ContainsKey(obj))
                    continue;

                if (previous != null)
                    next[previous] = index[obj];

                next[obj] = 0;
                previous = obj;
            }
        }

        /// <summary>
        /// THE LEAKED COPY OF A SPLIT STACK (UnderworldExhumed issue 9; a deviation, on by default with the
        /// option "Fix bugs of the original"). The original cuts
        /// a floor stack for "Move how many?" before it weighs the part: the part keeps the stack's
        /// number, the rest becomes a new record. On "too heavy" the cut is undone, the stack is whole
        /// again at its old number - and the new record stays allocated, in no tile list and on no free
        /// list. Loading such a save the original says "Problems in object list" (example: level 2,
        /// slot 516, 50 sling stones of a stack of 150).
        ///
        /// Freed here: a slot neither reachable nor free that holds a stack (the quantity bit, a count
        /// below 512) of a kind that lies as a stack in the level as well - the copy no other record
        /// can name. Any other slot neither reachable nor free stays as it is, with a warning (the original
        /// may have reasons we do not know). Off (deviations.tidyLeakedObjects false): the slot stays, as the
        /// original writes it.
        /// </summary>
        public const bool TidyLeakedObjectsApplied = true;

        private void TidyLeakedCopies(UWLevel level, byte[] original, HashSet<int> reach, HashSet<int> used,
            List<int> mobileFree, List<int> staticFree)
        {
            List<int> unknown;
            List<int> leaked = FindLeakedCopies(original, reach, out unknown);

            if (unknown.Count > 0)
                Warnings.Add(string.Format("Level {0}: {1} slot(s) neither free nor reachable, left as they are ({2})",
                    level.LevelNumber, unknown.Count, string.Join(", ", unknown)));

            if (!_session.Rules.Deviations.TidyLeakedObjects)
                return;

            foreach (int index in leaked)
            {
                List<int> list = UWLevArkLayout.IsMobileSlot(index) ? mobileFree : staticFree;

                if (!used.Contains(index) && !list.Contains(index))
                    list.Add(index);
            }
        }

        /// <summary>The leaked copies of split stacks in a block, ascending (see TidyLeakedObjectsApplied);
        /// unknown the other slots neither reachable nor free. reach null: walked here.</summary>
        public static List<int> FindLeakedCopies(byte[] block, HashSet<int> reach, out List<int> unknown)
        {
            HashSet<int> reachable = reach ?? ReachFromBytes(block);
            HashSet<int> free = new HashSet<int>(UWLevArkCodec.ReadMobileFreeList(block, 0));
            HashSet<int> stackKinds = new HashSet<int>();
            List<int> leaked = new List<int>();

            free.UnionWith(UWLevArkCodec.ReadStaticFreeList(block, 0));
            unknown = new List<int>();

            foreach (int index in reachable)
            {
                if (IsStackRecord(block, index))
                    stackKinds.Add(UWObjectRecordCodec.ReadId(block, UWLevArkLayout.ObjectOffset(index)));
            }

            for (int index = UWLevArkLayout.FirstFreeMobileSlot; index < UWLevArkLayout.ObjectCount; index++)
            {
                if (reachable.Contains(index) || free.Contains(index))
                    continue;

                if (IsStackRecord(block, index)
                    && stackKinds.Contains(UWObjectRecordCodec.ReadId(block, UWLevArkLayout.ObjectOffset(index))))
                    leaked.Add(index);
                else
                    unknown.Add(index);
            }

            return leaked;
        }

        /// <summary>A record that holds a stack: the quantity bit and a count, not a special property.</summary>
        private static bool IsStackRecord(byte[] block, int index)
        {
            int offset = UWLevArkLayout.ObjectOffset(index);

            return UWObjectRecordCodec.ReadIsQuantity(block, offset)
                && UWObjectRecordCodec.ReadQuantityOrLink(block, offset) < UWObject.SpecialPropertyThreshold;
        }

        /// <summary>Reachable slots, directly from the original bytes - the same rules as
        /// Collect: chain and, without the quantity bit, special link.</summary>
        private static HashSet<int> ReachFromBytes(byte[] block)
        {
            HashSet<int> reach = new HashSet<int>();
            Stack<int> stack = new Stack<int>();

            for (int tile = 0; tile < UWLevArkLayout.TileCount; tile++)
            {
                int head = (int)(UWBinary.Read32(block, tile * UWLevArkLayout.TileRecordSize) >> UWLevArkLayout.TileFirstObjectShift);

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

            return reach;
        }

        /// <summary>
        /// The list of active critters - the ones the original's critter loop moves.
        ///
        /// WHAT BELONGS ON IT: Obj_Alloc (OBJECTS.C) appends every mobile it hands out
        /// (active_critter) and Obj_Free takes it off (free_critter, the last entry moving into
        /// the hole). In the original's own data that comes to exactly the creatures standing in
        /// a tile, in all nine levels of the game's LEV.ARK and every level of SAVE4_ORIGINAL;
        /// a creature hanging in a trap as its template is not on it.
        ///
        /// So the list keeps its order, loses every entry that no longer holds a creature
        /// standing in a tile, and gains, at the end in the collected order, every such creature
        /// it lacks. It is not rebuilt from the old bytes plus what this writer
        /// itself allocated: a creature made during play (a summoning, a creation trap)
        /// takes its slot at once (UWLevel.TryPlaceInFreeMobileSlot), so it would be left off, and a
        /// goblin summoned in ours would stand frozen in the original and could not be pushed.
        ///
        /// A THING IN FLIGHT belongs on it as well: Obj_Alloc(1) appended it at the
        /// launch (UnderworldExhumed obj/OBJECTS.C:236), and move_mobile steps it from there
        /// (critter/AI.C:1539-1567).
        /// </summary>
        private static void WriteActiveMobiles(byte[] block, byte[] original, UWLevel level, List<UWObject>?[] chains,
            Dictionary<UWObject, UWMobileRecord> flights, List<UWObject> order, Dictionary<UWObject, int> index)
        {
            HashSet<int> standing = new HashSet<int>();
            List<int> standingInOrder = new List<int>();
            HashSet<UWObject> inTiles = new HashSet<UWObject>();

            foreach (List<UWObject>? chain in chains)
            {
                if (chain != null)
                    inTiles.UnionWith(chain);
            }

            foreach (UWObject obj in order)
            {
                int slot;

                if (!inTiles.Contains(obj) || !(UWObjectIds.IsCreature(obj.ID) || flights.ContainsKey(obj))
                    || !index.TryGetValue(obj, out slot) || !UWLevArkLayout.IsMobileSlot(slot))
                    continue;

                if (standing.Add(slot))
                    standingInOrder.Add(slot);
            }

            List<int> list = level.ActiveMobiles != null
                ? new List<int>(level.ActiveMobiles)
                : UWLevArkCodec.ReadActiveMobiles(original, 0);

            foreach (int listed in new List<int>(list))
            {
                if (!standing.Contains(listed))
                    UWLevArkCodec.RemoveActiveMobile(list, listed);
            }

            foreach (int slot in standingInOrder)
                UWLevArkCodec.AddActiveMobile(list, slot);

            UWLevArkCodec.WriteActiveMobiles(block, 0, list);
        }
    }
}
