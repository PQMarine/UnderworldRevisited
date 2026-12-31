#nullable enable

using System.Diagnostics.CodeAnalysis;
using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE ONE PLACE WHERE THE OBJECT LISTS OF A LEVEL CHANGE DURING PLAY: an object put into a tile (Place), taken out
    /// (Remove), dropped from the data while its picture lives on (Forget), moved into another tile's list (Move), the whole
    /// level emptied (WipeAll).
    ///
    /// Each change raises an event, and the Unity side (UWWorldView) builds or destroys the
    /// picture: ObjectPlaced after an object joined a tile list, ObjectRemoved after it left
    /// the world, ObjectMoved after it changed tiles, LevelCleared after WipeAll. Forget raises
    /// nothing - a dying creature keeps its picture for the death animation.
    ///
    /// THE SLOTS: the original's Obj_Alloc (OBJECTS.C) pops a record from the level's free list
    /// and garbage collects first when the list is empty (Obj_GarbageCollect, range 3, five
    /// mobile or ten static objects); Obj_Free pushes it back. Ours does not hand out static
    /// numbers while playing - the slots are counted (UWObjectLimitRules), and UWLevelWriter
    /// numbers new objects on saving. A creature takes its mobile slot at once
    /// (UWLevel.TryPlaceInFreeMobileSlot) and gives it back when it leaves the world for good
    /// (UWLevel.ReleaseMobileSlot), as the whoami lists need its number. An effect holds a
    /// static slot while it lives and never culls (TryTakeEffectSlot); WipeAll
    /// empties the whole store as Map_ObjFix does.
    ///
    /// THE ORDER WITHIN A SQUARE (as the original): where an object joins a tile's list is decided in one place, by how it
    /// arrives (Arrival, JoinsAtHead, Link) - the original's Obj_Add puts it at the head, Obj_AddEnd at the
    /// tail. The order is data: LEV.ARK keeps it in the chains, the area spells walk it
    /// (UWAreaWalk), the class 7 spells take the first creature of it.
    ///
    /// One instance per level; UWSessionWorld builds it with the level and hands in the two
    /// things the rules cannot know: how many objects the player carries (they hold static
    /// slots of this level, see UWObjectLimitRules.MakeRoomForInventory) and the player's tile
    /// (the culling's centre).
    /// </summary>
    public sealed class UWWorldEdit
    {
        /// <summary>What Place did with an object.</summary>
        public enum PlaceResult
        {
            /// <summary>Not placed: no tile, a solid tile, or no slot even after culling.</summary>
            Refused,

            /// <summary>In the tile's list.</summary>
            Placed,

            /// <summary>Placed and at once taken by water or lava (UWTileQueries.TileSwallows).</summary>
            Swallowed
        }

        /// <summary>
        /// HOW AN OBJECT COMES INTO A TILE'S LIST, which decides where in it (JoinsAtHead). In the original every insertion
        /// into a square's list is Obj_Add (the head) or Obj_AddEnd (the tail), OBJECTS.C; a level's reading keeps the chains of
        /// LEV.ARK as they are, in both.
        /// </summary>
        public enum Arrival
        {
            /// <summary>A creature or a moving thing changes squares: set_phys_data (motion/OBJPHYS.C)
            /// takes it out of the old list and Obj_Adds it to the new one - and so do the far
            /// follower's jump to its target (goal 3, AI.C), up_crit's way home and
            /// wander_that_monster's step (CRITTIME.C). The head.</summary>
            Moved,

            /// <summary>A thrown or knocked-loose thing, or one that fell from where it was put
            /// (obj_deal's static_to_mob), comes to rest: mob_to_static
            /// (OBJPHYS.C) Obj_Adds the static record that replaces the mobile one - static_to_mob,
            /// up_mob's fallback and the flight itself had put it at the head before. The
            /// head.</summary>
            Landed,

            /// <summary>A new object made on the spot and Obj_Added there: creat_spell's food and
            /// monster (SPELLS.C), build_corpse's blood (PATHFIND.C), the silver tree (SKILLS.C), the
            /// emerald trap's Vas stone (WORLDEV.C), cast_trap_spell's trigger and trap (TRIGGER.C).
            /// The head.</summary>
            Created,

            /// <summary>put_at (motion/COLLIDE.C) when drop_around_place found no spot: the object
            /// is Obj_Added at the point itself. The head.</summary>
            PutAtPoint,

            /// <summary>drop_around_place's spot (COLLIDE.C, Obj_AddEnd) - put_at and near_mob_put_at
            /// for loot, corpses, spilled contents, barter, the create trap's copy, bones, rock
            /// pieces and worn-out junk - and the other Obj_AddEnds: ReturnObject (the player puts
            /// something down, MISSILE.C), place_object at a square (BABLHACK.C), the moongate
            /// (SKILLS.C). The tail.</summary>
            PutDown,

            /// <summary>An object becomes another where it lies: remove_object's debris (DAMAGE.C)
            /// and the burnt incense (UseUnique, USEITEMS.C) change only the id (SET_ITEM), so the
            /// record keeps its place in the chain. Ours takes the old one out and puts the new one
            /// at the index the old one held (Place's inPlaceAt, from ListIndexOf).</summary>
            InPlace
        }

        /// <summary>Whether an arrival joins at the head of the list (Obj_Add); PutDown joins at
        /// the tail (Obj_AddEnd), InPlace where the replaced object lay.</summary>
        public static bool JoinsAtHead(Arrival arrival)
        {
            return arrival != Arrival.PutDown && arrival != Arrival.InPlace;
        }

        /// <summary>THE ONE PLACE A TILE'S LIST GAINS AN OBJECT, where JoinsAtHead puts it.
        /// inPlaceAt: InPlace's index, clamped to the list (none: the tail); any other arrival
        /// ignores it.</summary>
        private static void Link(UWTile tile, UWObject obj, Arrival arrival, int inPlaceAt)
        {
            List<UWObject> list = tile.ObjectsInTile;

            if (arrival == Arrival.InPlace)
                list.Insert(inPlaceAt < 0 || inPlaceAt > list.Count ? list.Count : inPlaceAt, obj);
            else if (JoinsAtHead(arrival))
                list.Insert(0, obj);
            else
                list.Add(obj);
        }

        /// <summary>Where in its tile's list an object lies now, -1 when in none - for an InPlace
        /// arrival, taken before the old object goes.</summary>
        public int ListIndexOf(UWObject obj)
        {
            UWTile? tile = Queries.FindTileHolding(obj);

            return tile != null ? tile.ObjectsInTile.IndexOf(obj) : -1;
        }

        public UWWorldEdit(UWTileQueries queries)
        {
            Queries = queries;
        }

        public UWTileQueries Queries { get; }

        private UWGameSession Session => Queries.Session;

        public UWLevel? Level => Queries.Level;

        /// <summary>The level whose lists change; every way in has asked Level first.</summary>
        private UWLevel OwnLevel => Level ?? throw new InvalidOperationException("no level whose lists could change");

        /// <summary>How many objects the player carries, with the contents of containers - they
        /// count against the level's static slots. Null counts none.</summary>
        public Func<int>? CarriedObjectCount { get; set; }

        /// <summary>What the player carries, the roots only (equipment, backpack, the thing at the pointer) - for the
        /// question which static slots are held (slots at creation). Null: nothing is carried.</summary>
        public Func<IEnumerable<UWObject?>>? CarriedRoots { get; set; }

        /// <summary>The player's tile, the centre the culling keeps its distance from. Null
        /// stands far off the map, so every tile qualifies.</summary>
        public Func<UWTilePos>? PlayerTile { get; set; }

        /// <summary>Where the notes on a full level go (the program's log); null drops them.</summary>
        public Action<string>? Log { get; set; }

        /// <summary>An object put down on a water tile that can take it (obj_deal's water, before the water decides):
        /// the second game's splash and do_filanium hang here (UWSessionWorld.PutInWater). Null does nothing.</summary>
        public Action<UWObject, int, int>? PutInWater { get; set; }

        /// <summary>An object joined the list of tile (x, y) - in the list already, its record
        /// placed.</summary>
        public event Action<UWObject, int, int>? ObjectPlaced;

        /// <summary>The session world's bodies: a thing placed gets its body by the data
        /// here (UWBodies.Renew), before the views hear of it (ObjectPlaced). Null: no bodies kept (a tool, a check without a
        /// session).</summary>
        public UWBodies? Bodies { get; set; }

        /// <summary>The session world's creatures: a creature placed joins the world by the
        /// data here (UWLevelActors.Arrive), and leaves when it is removed or everything is wiped.
        /// Null: no creatures kept (a tool, a check without a session).</summary>
        public UWLevelActors? Actors { get; set; }

        /// <summary>The session world's doors: a door placed gets its actor by the data here
        /// (UWDoorActors.Arrive). Null: no doors kept.</summary>
        public UWDoorActors? Doors { get; set; }

        /// <summary>A thing just placed, before ObjectPlaced: its body, a creature's actor, a door's actor - by the data.</summary>
        private void Arrive(UWObject obj)
        {
            GiveBody(obj);

            if (Actors != null)
                Actors.Arrive(obj);

            if (Doors != null)
                Doors.Arrive(obj, Level);
        }

        /// <summary>The body of a thing just placed, before ObjectPlaced.</summary>
        private void GiveBody(UWObject obj)
        {
            if (Bodies != null)
                Bodies.Renew(obj, Queries != null && Queries.Data != null ? Queries.Data.GameData.CommonObjectProperties : null, Level);
        }

        /// <summary>An object left the world for good (or was asked to - the view may hold a
        /// picture of something the lists no longer had).</summary>
        public event Action<UWObject>? ObjectRemoved;

        /// <summary>An object moved from the list of tile (x, y) to that of tile (x, y).</summary>
        public event Action<UWObject, int, int, int, int>? ObjectMoved;

        /// <summary>WipeAll emptied every tile list.</summary>
        public event Action? LevelCleared;

        /// <summary>Where the culling centres when nobody tells: far off the map.</summary>
        private static readonly UWTilePos s_noPlayerTile = new UWTilePos(-100, -100);

        // ------------------------------------------------- Slots

        /// <summary>
        /// GetFreeObject for an object about to join the level (UWObjectLimitRules): an object
        /// already in a tile list keeps its slot; otherwise, if its kind has no free slot, far
        /// objects are culled - range 3, five at most for a creature, ten for anything else - and
        /// the object is refused when that freed nothing. Culling frees the slots of whatever it
        /// takes, so three creatures culled for a static slot leave the static list empty and the
        /// object is refused all the same - as in the original (Obj_Alloc, OBJECTS.C).
        /// </summary>
        public bool ReserveSlot(UWObject obj)
        {
            if (Level == null || Queries.FindTileHolding(obj) != null)
                return true;

            bool mobile = UWObjectLimitRules.NeedsMobileSlot(obj);

            if (UWObjectLimitRules.HasFreeSlot(Level, mobile, HeldStaticSlots()))
                return true;

            UWTilePos player = CurrentPlayerTile();

            int culled = UWObjectLimitRules.Cull(Level, player.X, player.Y, UWObjectLimitRules.CullRange,
                mobile ? UWObjectLimitRules.MobileCullLimit : UWObjectLimitRules.StaticCullLimit,
                CullsForSpace, RemoveCulled);

            bool free = UWObjectLimitRules.HasFreeSlot(Level, mobile, HeldStaticSlots());

            Log?.Invoke(string.Format("Level {0} full ({1} slots): culled {2}, {3}", Level.LevelNumber,
                mobile ? "mobile" : "static", culled, free ? "slot free" : "object " + obj.ID + " refused"));

            return free;
        }

        /// <summary>
        /// The inventory arrives in the level (UWObjectLimitRules.MakeRoomForInventory): if level
        /// and inventory together exceed the static slots, far objects are culled in steps of ten
        /// until they fit. Returns how many objects went.
        /// </summary>
        public int MakeRoomForInventory(int carriedObjects, int playerTileX, int playerTileY)
        {
            if (Level == null || carriedObjects <= 0)
                return 0;

            return UWObjectLimitRules.MakeRoomForInventory(Level, playerTileX, playerTileY, carriedObjects,
                CullsForSpace, RemoveCulled);
        }

        /// <summary>
        /// THE PLAYER'S THINGS OUT OF THE LEVEL BEING LEFT: the effects' slots, then the carried objects'
        /// (carriedChain). SaveLevel frees the inventory's records
        /// (FreePlayerInv; ours UWCarriedSlots.ReturnSlots, ClearObjectList_ovr118_4BE), after the running effects gave
        /// back theirs - they took them last.
        /// </summary>
        public void LeaveLevel(IList<UWObject> carriedChain)
        {
            ReleaseAllEffectSlots();

            // What left the tiles' lists and is held by nothing goes back first, in the order of play; a thing picked up
            // here takes its number along as a carried one, so that the next line gives it back.
            SettleLeftSlots();

            UWCarriedSlots.ReturnSlots(Level, carriedChain);
        }

        /// <summary>
        /// THE PLAYER'S THINGS INTO THE LEVEL JUST BUILT - one order for loading a game and for walking into another level.
        ///
        /// The original keeps the inventory in the static records of the level the player is on
        /// (UWCarriedSlots). Its GetLevel (GAMEWRAP.C) runs SavePlayerInv (the inventory into the
        /// workspace), Map_Load (the level with its own free lists), then RestorePlayerInv
        /// (INVSAVE.C), whose InvRestoreNexts takes one static record per carried object with
        /// Obj_Alloc (OBJECTS.C) - and Obj_Alloc garbage collects (range 3, ten objects) only when
        /// the free stack is empty. RestoreGame reaches the same order through GetLevel. So: the
        /// level first, then the slots, then room only where the slots did not suffice.
        ///
        /// Ours counts the slots (UWObjectLimitRules): they do not suffice when the level's objects
        /// and the inventory together exceed the static slots, and MakeRoomForInventory culls exactly
        /// what is missing, nothing when nothing is. The numbers come from the in-memory free list
        /// (UWCarriedSlots.TakeSlots, in the order of the chain), which does not follow the objects placed while playing,
        /// so it does not decide whether to cull.
        ///
        /// carriedObjects counts what holds a slot, contents included. Returns how many objects were culled around the
        /// player's tile.
        /// </summary>
        public int ArriveInLevel(IList<UWObject> carriedChain, int carriedObjects, int playerTileX, int playerTileY)
        {
            if (Level == null)
                return 0;

            Session.QuestThingGuard.ProtectCarried(carriedChain);
            UWCarriedSlots.TakeSlots(Level, carriedChain);

            return MakeRoomForInventory(carriedObjects, playerTileX, playerTileY);
        }

        /// <summary>The static slots held outside the tile lists: the carried objects and the
        /// effects running.</summary>
        private int HeldStaticSlots()
        {
            return (CarriedObjectCount != null ? CarriedObjectCount() : 0) + _effectSlots.Count;
        }

        // ------------------------------------------------- Numbers

        /// <summary>Who holds what, taken once for a placement: the things lying in the level, the things carried, and
        /// the carried things by the numbers they hold.</summary>
        private sealed class Census
        {
            public Census(HashSet<UWObject> lying, HashSet<UWObject> carried)
            {
                Lying = lying;
                Carried = carried;
            }

            public HashSet<UWObject> Lying { get; }
            public HashSet<UWObject> Carried { get; }

            /// <summary>Who holds a slot as its carried number (UWObject.SlotIndex).</summary>
            public Dictionary<int, UWObject> CarriedNumbers { get; } = new Dictionary<int, UWObject>();
        }

        private Census TakeCensus()
        {
            Census census = new Census(UWObjectLimitRules.LyingObjects(Level),
                UWObjectLimitRules.WithContents(CarriedRoots != null ? CarriedRoots() : null));

            foreach (UWObject carried in census.Carried)
            {
                if (carried.SlotIndex > 0 && !census.CarriedNumbers.ContainsKey(carried.SlotIndex))
                    census.CarriedNumbers[carried.SlotIndex] = carried;
            }

            // A thing handed over without a placement - to a creature, in a conversation - still has its carried number,
            // and the writer keeps it (UWLevelWriter: Shak's repair).
            foreach (UWObject lying in census.Lying)
            {
                if (lying.SlotIndex > 0 && !census.CarriedNumbers.ContainsKey(lying.SlotIndex))
                    census.CarriedNumbers[lying.SlotIndex] = lying;
            }

            return census;
        }

        /// <summary>
        /// Whether something alive holds a static slot: a running effect, a carried thing by its carried number, or the
        /// object the level's list names there - if that lies in the level or is carried without a number of its own,
        /// and this is its place in the list (its first; a later one is an old record). except: the object asking,
        /// which does not stand in its own way.
        /// </summary>
        private bool Holds(Census census, int index, UWObject? except)
        {
            foreach (KeyValuePair<int, int> effect in _effectSlots)
            {
                if (effect.Value == index)
                    return true;
            }

            UWObject carried;

            if (census.CarriedNumbers.TryGetValue(index, out carried) && carried != except)
                return true;

            List<UWObject?> master = OwnLevel.Masterlist;
            UWObject? there = index < master.Count ? master[index] : null;

            if (there == null || there == except)
                return false;

            if (!census.Lying.Contains(there) && !(census.Carried.Contains(there) && there.SlotIndex == 0))
                return false;

            return master.IndexOf(there) == index;
        }

        /// <summary>
        /// THE SLOTS OF WHAT LEFT THE TILES' LISTS (UWLevel.LeftStaticSlots), settled in the order the things left: a
        /// thing the player carries now KEEPS its number, as the original's does, whose inventory lies in the level's
        /// own slots - it becomes its carried number (UWObject.SlotIndex); a number nothing holds goes back onto the
        /// top of the free list, as Obj_Free puts it there the moment the object is destroyed (UnderworldExhumed
        /// obj/OBJECTS.C). Run before a number is taken and before the level is left; UWLevelWriter settles the file's
        /// list by itself.
        /// </summary>
        public void SettleLeftSlots()
        {
            if (Level != null && Level.LeftStaticSlots.Count > 0)
                Settle(TakeCensus());
        }

        private void Settle(Census census)
        {
            List<UWObject?> master = OwnLevel.Masterlist;

            foreach (int index in new List<int>(OwnLevel.LeftStaticSlots))
            {
                UWObject? there = index < master.Count ? master[index] : null;

                if (there != null && there.SlotIndex == 0 && census.Carried.Contains(there)
                    && master.IndexOf(there) == index && !census.CarriedNumbers.ContainsKey(index))
                {
                    there.SlotIndex = index;
                    census.CarriedNumbers[index] = there;

                    continue;
                }

                if (!Holds(census, index, null))
                    OwnLevel.ReturnStaticSlot(index);
            }

            OwnLevel.ClearLeftStaticSlots();
        }

        /// <summary>
        /// OBJ_ALLOC(0): the top of the level's static free list, after what left was settled. A number something
        /// still holds was stale on the list and is passed over. A list run empty although the count found room
        /// (ReserveSlot) lost slots to things used up where nobody told the level - in the inventory, in a creature's
        /// belongings: every static slot nothing holds goes back then, the lowest first, and the top is taken. 0 when
        /// even that gave none (the writer finds the thing a number on saving).
        /// </summary>
        private int TakeStaticSlot(ref Census? census)
        {
            if (census == null)
                census = TakeCensus();

            if (OwnLevel.LeftStaticSlots.Count > 0)
                Settle(census);

            for (int pass = 0; pass < 2; pass++)
            {
                for (int index = OwnLevel.TakeStaticSlot(); index > 0; index = OwnLevel.TakeStaticSlot())
                {
                    if (!Holds(census, index, null))
                        return index;
                }

                if (pass > 0)
                    break;

                for (int index = UWLevArkLayout.MobileCount; index < UWLevArkLayout.ObjectCount; index++)
                {
                    if (!Holds(census, index, null))
                        OwnLevel.ReturnStaticSlot(index);
                }
            }

            return 0;
        }

        /// <summary>
        /// A THING HAS ITS NUMBER FROM THE MOMENT IT JOINS THE LEVEL, as the original's has, where every object is a record of
        /// the level's list from Obj_Alloc on (OBJECTS.C, CreateObj in MAPADDR.C). The object, then what is in it:
        ///   - a thing the player carried brings its carried number along (UWCarriedSlots: the inventory lies in the
        ///     level's static slots), and an old place of its own in the list is given up;
        ///   - a thing that has a place in the list keeps it - one picked up here and put down again;
        ///   - a new thing takes the top of the static free list (TakeStaticSlot).
        /// The level's list names it there from now on, and the writer keeps the number.
        /// </summary>
        private void GiveNumbers(UWObject obj, ref Census? census, int depth)
        {
            if (obj == null || depth > UWObjectLimitRules.MaxDepth)
                return;

            if (!(obj is UWNpc))
                GiveNumber(obj, ref census);

            foreach (UWObject inside in obj.Contents)
                GiveNumbers(inside, ref census, depth + 1);
        }

        private void GiveNumber(UWObject obj, ref Census? census)
        {
            List<UWObject?> master = OwnLevel.Masterlist;
            int has = master.IndexOf(obj);
            int carried = obj.SlotIndex;

            obj.SlotIndex = 0;

            if (UWLevArkLayout.IsStaticSlot(carried) && carried != has)
            {
                if (census == null)
                    census = TakeCensus();

                if (!Holds(census, carried, obj))
                {
                    // The place it had before it was carried to another level and back is given up (a mobile one is
                    // its flight's to end, UWMobileWorld.EndFlight).
                    if (UWLevArkLayout.IsStaticSlot(has))
                    {
                        master[has] = null;
                        OwnLevel.NoteStaticSlotLeft(has);
                    }

                    while (master.Count <= carried)
                        master.Add(null);

                    master[carried] = obj;
                    OwnLevel.ClaimStaticSlot(carried);
                    census.CarriedNumbers.Remove(carried);

                    return;
                }
            }

            // A place among the mobile slots is the writer's business, as it was.
            if (has >= 0 && !UWLevArkLayout.IsStaticSlot(has))
                return;

            if (census == null)
                census = TakeCensus();

            if (has >= 0)
            {
                if (!Holds(census, has, obj))
                {
                    OwnLevel.ClaimStaticSlot(has);

                    return;
                }

                // Its old place went to something else meanwhile: a new one.
                master[has] = null;
            }

            int index = TakeStaticSlot(ref census);

            if (index <= 0)
                return;

            while (master.Count <= index)
                master.Add(null);

            master[index] = obj;
        }

        /// <summary>A thing leaves the tiles' lists: its static slot, and those of what is in it, are noted in the
        /// order they leave (UWLevel.LeftStaticSlots) - whether it was destroyed or picked up shows when they are
        /// settled.</summary>
        private static void NoteLeft(UWLevel? level, UWObject obj, bool withContents, int depth)
        {
            if (level == null || obj == null || depth > UWObjectLimitRules.MaxDepth)
                return;

            if (!(obj is UWNpc))
                level.NoteStaticSlotLeft(level.Masterlist.IndexOf(obj));

            if (!withContents)
                return;

            foreach (UWObject inside in obj.Contents)
                NoteLeft(level, inside, true, depth + 1);
        }

        // ------------------------------------------------- Effects

        /// <summary>The slots the running effects hold, in the order they were taken: the token the
        /// picture keeps, and the static slot popped for it (0 when the in-memory free list had
        /// none to give - the count above is what decides).</summary>
        private readonly List<KeyValuePair<int, int>> _effectSlots = new List<KeyValuePair<int, int>>();

        private int _lastEffectToken;

        /// <summary>How many effects hold a slot now.</summary>
        public int EffectSlotsHeld => _effectSlots.Count;

        /// <summary>
        /// AN EFFECT TAKES A STATIC SLOT WHILE IT LIVES: the original's put_effect (EFFECT.C) makes the blood, dust,
        /// sparks and spell pictures with CreateObj(cls + FIRST_ANIMOBJ, 0), a static record from the free
        /// list (MAPADDR.C), and makes no effect when it gets none; toast_animobj frees it when
        /// its frames run out. Ours takes the top of the level's static free list for it and
        /// counts it against the static slots (HeldStaticSlots), and gives both back in
        /// ReleaseEffectSlot. An effect never culls (Obj_Alloc would garbage
        /// collect first; ours shows nothing instead) and is never a candidate for the culling:
        /// it lies in no tile list, the animation list does not hold it, and so no save ever
        /// reaches it. False, and no token, when the level has no static slot free.
        ///
        /// put_effect has no liquid roll; it appends the effect to the tile at the given height.
        /// </summary>
        public bool TryTakeEffectSlot(out int token)
        {
            token = 0;

            if (Level == null || !UWObjectLimitRules.HasFreeSlot(Level, false, HeldStaticSlots()))
                return false;

            token = ++_lastEffectToken;
            _effectSlots.Add(new KeyValuePair<int, int>(token, Level.TakeStaticSlot()));

            return true;
        }

        /// <summary>Whether this effect's slot is still held (not given back, not wiped with the level): a slot taken at the
        /// blow for a picture that comes later.</summary>
        public bool HoldsEffectSlot(int token)
        {
            return _effectSlots.FindIndex(entry => entry.Key == token) >= 0;
        }

        /// <summary>The effect ended (its picture is gone): its slot goes back onto the top of the
        /// static free list, as Obj_Free does. A token given back already is ignored.</summary>
        public void ReleaseEffectSlot(int token)
        {
            int at = _effectSlots.FindIndex(entry => entry.Key == token);

            if (at < 0)
                return;

            int slot = _effectSlots[at].Value;

            _effectSlots.RemoveAt(at);

            if (slot > 0 && Level != null)
                Level.ReturnStaticSlot(slot);
        }

        /// <summary>Every running effect's slot back, the last taken first, so the free list is
        /// what it was before them - when the level is left (LeaveLevel) or torn down.</summary>
        public void ReleaseAllEffectSlots()
        {
            for (int at = _effectSlots.Count - 1; at >= 0; at--)
                ReleaseEffectSlot(_effectSlots[at].Key);
        }

        private UWTilePos CurrentPlayerTile()
        {
            return PlayerTile != null ? PlayerTile() : s_noPlayerTile;
        }

        /// <summary>
        /// Obj_GarbageCollect (UnderworldExhumed OBJECTS.C) with its own range and count: tiles
        /// more than 10 - range from the player (taxicab), row by row, each object through the
        /// culling test with that range, until limit went. The night calls it with range 1 and
        /// 20 (player_sleep, SKILLS.C; UWSleepRules), the slot reservation above with range 3.
        /// Returns how many objects went; their pictures go with them (ObjectRemoved).
        /// </summary>
        public int CollectGarbage(int range, int limit)
        {
            if (Level == null)
                return 0;

            UWTilePos player = CurrentPlayerTile();

            return UWObjectLimitRules.Cull(Level, player.X, player.Y, range, limit,
                candidate => Session.ObjectLimitRules.Culls(candidate, range,
                    Queries.Data != null ? Queries.Data.GameData.CommonObjectProperties : null, Level.Masterlist),
                RemoveCulled);
        }

        /// <summary>The culling test with the range GetFreeObject uses.</summary>
        private bool CullsForSpace(UWObject candidate)
        {
            return Session.ObjectLimitRules.Culls(candidate, UWObjectLimitRules.CullRange,
                Queries.Data != null ? Queries.Data.GameData.CommonObjectProperties : null, OwnLevel.Masterlist);
        }

        private void RemoveCulled(UWObject culled, int tileX, int tileY)
        {
            culled.TileX = tileX;
            culled.TileY = tileY;
            Remove(culled);
        }

        // ------------------------------------------------- Place, Remove, Forget, Move

        /// <summary>A creature's current tile into its record (word 0x16).</summary>
        public void SetCreatureTile(UWNpc npc, int tileX, int tileY)
        {
            npc.RecordTileX = tileX;
            npc.RecordTileY = tileY;
        }

        /// <summary>
        /// Puts an object into the list of tile (x, y) at the given fine position and height: a
        /// slot first (ReserveSlot, culling if the level is full), a creature's mobile slot, the
        /// record's place, the tile list (where arrival puts it, Link), the animation list for an animated object, then
        /// ObjectPlaced. The record is left untouched when the object is refused.
        ///
        /// In water and lava only what actually sinks is lost - see
        /// UWCommonObjectProperties.Entry.SinksInLiquid. The roll comes before the object joins
        /// the list, the entry is still added first and removed afterwards, so the picture is
        /// built against the same tile list as usual. canSink false: a flying projectile does
        /// not sink, even if it starts above lava - it does not lie there, it only flies over it
        /// (otherwise the tile would swallow the fire elemental's fireball the moment it
        /// was thrown); nothing sinks that lies above the floor - on a
        /// bridge over the water it stays dry. LAVA SPARES quality class 3 and fire-resistant
        /// objects before it culls (keys, incense, strong thread - Tybal dies on lava in his lair
        /// and takes them with him); see UWLiquidCulling.SparedByLava. A
        /// THROWN object lands on the motion core instead (UWMobileObjectMotion, UWLiquidCulling) -
        /// the talisman in the volcano's lava and the splash of a landing are decided there.
        ///
        /// NO SPLASH HERE: the splash belongs to what FALLS into the water, not to what is put
        /// down there (a drowning gives exactly ONE splash, the
        /// creature's own, although what it left behind goes into the water as well) - that is the first
        /// game; the second one's obj_deal splashes, which PutInWater's handler shows (UWSessionWorld.PutInWater).
        /// </summary>
        public PlaceResult Place(UWObject obj, int tileX, int tileY, int xPos, int yPos, int zPos,
            bool canSink, Arrival arrival, int inPlaceAt = -1)
        {
            UWLevel? level = Level;
            UWTile? tile = level != null ? level.GetTile(tileX, tileY) : null;

            if (obj == null || level == null || tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                return PlaceResult.Refused;

            // A SLOT FOR IT, as GetFreeObject hands one out - culling far objects when the level is
            // full, and refusing the object when even that frees nothing (UWObjectLimitRules).
            if (!ReserveSlot(obj))
                return PlaceResult.Refused;

            // A creature made at runtime (a trap's copy, a summoning) takes its index now, as the
            // original's GetFreeObject hands it out - see UWLevel.TryPlaceInFreeMobileSlot.
            if (obj is UWNpc && level.Masterlist.IndexOf(obj) < 0)
                level.TryPlaceInFreeMobileSlot(obj, out int _);

            // Every other thing takes its number now too, and what is in it (GiveNumbers).
            Census? census = null;

            GiveNumbers(obj, ref census, 0);

            obj.TileX = tileX;
            obj.TileY = tileY;
            obj.XPos = (ushort)xPos;
            obj.YPos = (ushort)yPos;
            obj.ZPos = zPos;

            // drop_around_place GIVES A MOBILE OBJECT ITS TILE (SET_HOMEX, SET_HOMEY: UnderworldExhumed motion/COLLIDE.C), word
            // 0x16 of the record, which the motion and our body take as where it stands. So a creation trap's copy stands and counts
            // on the tile where put_at put it, not on its template's tile. put_at's point itself (PutAtPoint, no spot fitted) leaves
            // the word as it was, as the original does.
            if (arrival == Arrival.PutDown && obj is UWNpc creature)
                SetCreatureTile(creature, tileX, tileY);

            // A CREATURE NEVER SINKS ON PLACEMENT: drop_around_place (COLLIDE.C) settles only a static
            // object through obj_deal, where water and lava take it; a mobile one just gets its home
            // tile, and creat_spell adds a summoned one directly. A land creature in the water is the
            // motion's business (drowning).
            // obj_deal's water: do_filanium before the water decides (the second game's djinn quest, UWDjinnRulesUw2.OilInWater).
            if (canSink && !(obj is UWNpc) && PutInWater != null && Queries.IsWaterTile(tile))
                PutInWater(obj, tileX, tileY);

            bool sinks = canSink && !(obj is UWNpc) && Queries.TileSwallows(tile, obj);

            Link(tile, obj, arrival, inPlaceAt);

            // An animated object placed in a tile goes onto the level's animation list, as
            // add_animobj does in the original (UWAnimationOverlay).
            if (UWObjectIds.IsAnimated(obj.ID))
                level.Animations.Add(obj, UWAnimationOverlay.Forever, tileX, tileY);

            Arrive(obj);
            ObjectPlaced?.Invoke(obj, tileX, tileY);

            if (!sinks)
                return PlaceResult.Placed;

            // Out of the lists again; its picture goes with ObjectRemoved (never a creature, see
            // above).
            tile.ObjectsInTile.Remove(obj);
            level.Animations.Remove(obj);
            ObjectRemoved?.Invoke(obj);
            NoteLeft(Level, obj, true, 0);

            return PlaceResult.Swallowed;
        }

        /// <summary>
        /// OBJ_ALLOC(0) WITH ITS NUMBER, for a static record another record must name at once: the
        /// trap a spell-laid trigger links to (cast_trap_spell, TRIGGER.C). The slot is
        /// reserved as for any placed object (ReserveSlot, culling a full level); the number is the
        /// top of the level's static free list, and the object takes that place in the Masterlist,
        /// where UWLevelWriter keeps it and the trap chain finds it (UWObjectMechanics.
        /// GetLinkedObject). The number comes as every placed thing's does (TakeStaticSlot).
        /// 0 when no number was free.
        /// </summary>
        public int TakeStaticNumber(UWObject obj)
        {
            if (Level == null || !ReserveSlot(obj))
                return 0;

            List<UWObject?> master = Level.Masterlist;
            Census? census = null;
            int taken = TakeStaticSlot(ref census);

            if (taken <= 0)
                return 0;

            while (master.Count <= taken)
                master.Add(null);

            master[taken] = obj;

            return taken;
        }

        /// <summary>Obj_Free for a number from TakeStaticNumber whose object never joined a list.</summary>
        public void ReturnStaticNumber(int index)
        {
            if (Level != null && index > 0)
                Level.ReturnStaticSlot(index);
        }

        /// <summary>
        /// OBJ_ADD: the object at the HEAD of the tile's list (Arrival.Created), its record's place
        /// left as it is - for a trap or a trigger a spell lays (cast_trap_spell). Any tile, a solid one too: the original makes no tile test there. No
        /// slot test (TakeStaticNumber did it), no sinking, no animation list. Raises ObjectPlaced.
        /// </summary>
        public bool AddAtHead(UWObject obj, int tileX, int tileY)
        {
            UWLevel? level = Level;
            UWTile? tile = level != null ? level.GetTile(tileX, tileY) : null;

            if (level == null || tile == null)
                return false;

            obj.TileX = tileX;
            obj.TileY = tileY;

            // One that TakeStaticNumber did not number (the trigger above the trap) takes its number here.
            Census? census = null;

            GiveNumbers(obj, ref census, 0);

            Link(tile, obj, Arrival.Created, -1);

            Arrive(obj);
            ObjectPlaced?.Invoke(obj, tileX, tileY);

            return true;
        }

        /// <summary>
        /// Removes an object from the world for good - from the list of the tile its record
        /// names, from the animation list, and (ObjectRemoved) its picture: a pickup, the
        /// a_delete object trap, the culling. A creature gone for good gives its slot back
        /// (UWLevel.ReleaseMobileSlot). An item that leaves the world here may live on elsewhere -
        /// in the inventory, in an NPC's after a conversation - so its static slot is only noted
        /// (NoteLeft) and goes back once nothing holds it (SettleLeftSlots).
        ///
        /// WHAT THE TILE LIST HELD DECIDES: the object counts as removed only when its tile list held it, not
        /// when the picture alone still did. False for an object off the map.
        /// </summary>
        public bool Remove(UWObject obj)
        {
            if (obj == null || Level == null
                || !new UWTilePos(obj.TileX, obj.TileY).IsOnMap)
                return false;

            UWTile? tile = Level.GetTile(obj.TileX, obj.TileY);

            bool removed = tile != null && tile.ObjectsInTile.Remove(obj);

            NoteWanderer(obj, "removed");

            Level.Animations.Remove(obj);

            // A creature removed leaves the world with its object.
            if (Actors != null)
                Actors.LeaveObject(obj);

            ObjectRemoved?.Invoke(obj);

            if (removed && obj is UWNpc)
                Level.ReleaseMobileSlot(obj);

            // A thing's static slot waits until it shows whether the thing lives on (UWLevel.LeftStaticSlots).
            if (removed)
                NoteLeft(Level, obj, true, 0);

            return removed;
        }

        /// <summary>A creature out of whichever tile list holds it, its slot back and ObjectRemoved raised
        /// (Obj_FreeLinkChain in up_crit). Remove looks in the tile the object records, so that is set from the
        /// list first.</summary>
        public void RemoveCreature(UWNpc npc)
        {
            UWTile? holding = Queries != null ? Queries.FindTileHolding(npc) : null;

            if (holding != null)
            {
                npc.TileX = holding.X;
                npc.TileY = holding.Z;
            }

            Remove(npc);
        }

        /// <summary>
        /// DIAGNOSIS for creatures that vanish from the data: a wandering creature leaving the level writes a trap log line
        /// with the methods that took it away.
        /// </summary>
        private void NoteWanderer(UWObject obj, string how)
        {
            if (!(obj is UWNpc npc) || !npc.IsTemporary)
                return;

            // The callers from the stack trace's text, not its frames' methods (StackFrame.GetMethod is
            // reflection, the one trim warning of the core under NativeAOT); "   at Ns.Type.Method(...)" gives "Type.Method".
            System.Text.StringBuilder callers = new System.Text.StringBuilder();
            string[] frames = new System.Diagnostics.StackTrace(2, false).ToString().Split('\n');
            int named = 0;

            for (int at = 0; at < frames.Length && named < 5; at++)
            {
                string frame = frames[at].Trim();

                if (frame.StartsWith("at ", StringComparison.Ordinal))
                    frame = frame.Substring(3);

                int paren = frame.IndexOf('(');

                if (paren > 0)
                    frame = frame.Substring(0, paren);

                int lastDot = frame.LastIndexOf('.');
                int typeDot = lastDot > 0 ? frame.LastIndexOf('.', lastDot - 1) : -1;

                if (typeDot >= 0)
                    frame = frame.Substring(typeDot + 1);

                if (frame.Length == 0)
                    continue;

                if (callers.Length > 0)
                    callers.Append(" < ");

                callers.Append(frame);
                named++;
            }

            Session.TrapLog.Note(string.Format("{0}: wanderer id 0x{1:X}, object {2}, hp {3}, on {4}/{5}, by {6}", how, npc.ID,
                Level != null ? Level.Masterlist.IndexOf(npc) : -1, npc.HitPoints, npc.TileX, npc.TileY,
                callers));
        }

        /// <summary>
        /// Removes an object from its tile's list WITHOUT touching the picture - for a creature
        /// that dies: its death animation is still running, but in the data it is already gone.
        /// Otherwise it would be back on re-entering the level and in the save game. A dead
        /// creature gives its slot back (UWLevel.ReleaseMobileSlot, AddToFreeObjectsList).
        /// </summary>
        public bool Forget(UWObject obj)
        {
            bool forgotten = Unlink(Queries, obj);

            if (forgotten)
                NoteWanderer(obj, "died");

            if (forgotten && obj is UWNpc && Level != null)
                Level.ReleaseMobileSlot(obj);

            return forgotten;
        }

        /// <summary>
        /// Moves an object into the list of another tile - a creature that walked on, at the HEAD
        /// of the new list (Arrival.Moved: set_phys_data's Obj_Add).
        /// If it stays on its tile, the order stays as well. Whatever is in no list is not
        /// re-inserted. The picture moves by itself (the creature's own motion); ObjectMoved
        /// tells who wants to know.
        /// </summary>
        public void Move(UWObject obj, int tileX, int tileY)
        {
            UWTile? from;

            if (RelinkFrom(Queries, obj, tileX, tileY, out from) && (from.X != tileX || from.Z != tileY))
                ObjectMoved?.Invoke(obj, from.X, from.Z, tileX, tileY);
        }

        /// <summary>The data half of Forget, for the callers that work on UWTileQueries alone
        /// (UWLevelExit, UWWorldCapture): out of the list of whichever tile holds it.</summary>
        public static bool Unlink(UWTileQueries queries, UWObject obj)
        {
            UWTile? tile = queries != null ? queries.FindTileHolding(obj) : null;

            if (queries == null || tile == null || !tile.ObjectsInTile.Remove(obj))
                return false;

            // A thing set flying or taken out of its list otherwise: its static slot is noted (NoteLeft); what is in it
            // stays with it.
            NoteLeft(queries.Level, obj, false, 0);

            return true;
        }

        /// <summary>The data half of Move, for the callers that work on UWTileQueries alone: false
        /// when the object is in no list or the target is no tile.</summary>
        public static bool Relink(UWTileQueries queries, UWObject obj, int tileX, int tileY)
        {
            return RelinkFrom(queries, obj, tileX, tileY, out UWTile? _);
        }

        private static bool RelinkFrom(UWTileQueries queries, UWObject obj, int tileX, int tileY, [NotNullWhen(true)] out UWTile? from)
        {
            from = null;

            if (queries == null || queries.GetTile(tileX, tileY) == null)
                return false;

            UWTile? current = queries.FindTileHolding(obj);
            UWTile? target = queries.GetTile(tileX, tileY);

            if (current == null || target == null)
                return false;

            if (current != target)
            {
                current.ObjectsInTile.Remove(obj);
                Link(target, obj, Arrival.Moved, -1);
            }

            obj.TileX = tileX;
            obj.TileY = tileY;
            from = current;

            return true;
        }

        // ------------------------------------------------- The whole level

        /// <summary>
        /// Armageddon: every tile list emptied - items, creatures, doors, triggers, everything -
        /// then LevelCleared for the pictures. The original's clearobj (UWEDIT.C) runs
        /// Map_ObjFix (OBJECTS.C), which empties every tile and refills the free lists with every
        /// slot (UWLevel.ResetObjectStore), so the slots of the wiped creatures are free again.
        /// </summary>
        public void WipeAll()
        {
            for (int at = 0; Level != null && at < Level.TileData.Length; at++)
            {
                UWTile tile = Level.TileData[at];

                if (tile != null)
                    tile.ObjectsInTile.Clear();
            }

            if (Level != null)
                Level.ResetObjectStore();

            // Every creature leaves with its object.
            if (Actors != null)
                Actors.Clear();

            LevelCleared?.Invoke();
        }
    }
}
