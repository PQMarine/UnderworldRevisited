#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The object limit of a level, as the original keeps it while playing
    /// (GetFreeObject_seg027_446 and CullObjects_seg027_2861_329):
    ///
    /// a level holds 256 mobile slots (creatures; 0 and 1 are never handed out) and 768 static
    /// ones, the same tables in memory as in LEV.ARK. Every new object takes a slot from the free
    /// list of its kind. When that list is EMPTY, the original first culls: row by row from
    /// tile 0/0, on tiles whose distance from the player's tile (|dx| + |dy|) is above 10 minus
    /// the range, it runs the culling test with that range over every object of the tile chain
    /// and removes what fails - with RANGE 3 for both lists (tiles more than 7 away), up to FIVE
    /// objects for a mobile slot and TEN for a static one. If the list is still empty then, the
    /// new object is not made.
    ///
    /// The range is 3 plus the roll of 0 to 2 and NOT shifted by one as the water's base of 11 is
    /// (see UWLiquidCulling). This follows from what the original did on a level filled to 768
    /// static slots when one sack was thrown: it emptied the
    /// apple tile 50/2 (distance 8) and left 51/2 (distance 7) alone, took 63 objects of
    /// priority 4 and 5 all over the map, and none of priority 6 or more - of the 70 candidates
    /// of priority up to 5, 7 stayed, as the second roll lets some through. NOT UNDERSTOOD: 63 objects
    /// means seven or more calls for a throw that put only two objects into the level (the sack
    /// and the wand in it).
    ///
    /// OURS keeps no free lists while playing, so the slots are counted: every object reachable
    /// from the tile lists (with the contents of containers and creatures) holds one - a loaded
    /// object the slot its place in the object list gives it, a new one a mobile slot if it is a
    /// creature and a static one otherwise, as UWLevelWriter hands them out. One difference is
    /// known: what flies (a missile, a throw in the air) is not in our tile lists and so holds no
    /// slot, while the original's holds a mobile one.
    /// </summary>
    public sealed class UWObjectLimitRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.ObjectLimitRules).</summary>
        public UWObjectLimitRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>Slots 2 to 255.</summary>
        public const int MobileSlots = 254;

        /// <summary>Slots 256 to 1023.</summary>
        public const int StaticSlots = 768;

        public const int FirstMobileSlot = 2;

        public const int FirstStaticSlot = 256;

        public const int SlotCount = 1024;

        /// <summary>The range both lists cull with (GetFreeObject pushes 3 as the first
        /// argument).</summary>
        public const int CullRange = 3;

        /// <summary>How many objects one call culls at most, for a mobile and a static slot.</summary>
        public const int MobileCullLimit = 5;

        public const int StaticCullLimit = 10;

        /// <summary>A tile qualifies when its distance is above this minus the range.</summary>
        private const int CullDistanceBase = 10;

        internal const int MaxDepth = 16;

        /// <summary>Whether a NEW object of this kind needs a mobile slot.</summary>
        public static bool NeedsMobileSlot(UWObject obj)
        {
            return UWObjectIds.IsCreature(obj.ID);
        }

        /// <summary>Counts the slots in use - see the class comment.</summary>
        public static void CountUsage(UWLevel level, out int mobile, out int staticCount)
        {
            mobile = 0;
            staticCount = 0;

            if (level == null)
                return;

            Dictionary<UWObject, int> slots = new Dictionary<UWObject, int>();
            List<UWObject?> master = level.Masterlist;

            for (int at = 0; at < SlotCount && at < master.Count; at++)
            {
                UWObject? there = master[at];

                if (there != null && !slots.ContainsKey(there))
                    slots[there] = at;
            }

            HashSet<UWObject> seen = new HashSet<UWObject>();

            foreach (UWTile tile in level.TileData)
            {
                if (tile == null || tile.ObjectsInTile == null)
                    continue;

                foreach (UWObject obj in tile.ObjectsInTile)
                    Count(obj, master, slots, seen, 0, ref mobile, ref staticCount);
            }
        }

        /// <summary>
        /// EVERYTHING THAT LIES IN THE LEVEL: the tiles' lists with what hangs below each object (a container's
        /// contents, a creature's belongings, a trap's chain), and what hangs below the things in flight - not the
        /// flights themselves, which hold mobile slots (UWMobileWorld.AddFlight). For the question which static slots
        /// are held (UWWorldEdit, slots at creation).
        /// </summary>
        public static HashSet<UWObject> LyingObjects(UWLevel? level)
        {
            HashSet<UWObject> seen = new HashSet<UWObject>();

            if (level == null)
                return seen;

            foreach (UWTile tile in level.TileData)
            {
                if (tile == null || tile.ObjectsInTile == null)
                    continue;

                foreach (UWObject obj in tile.ObjectsInTile)
                    Gather(obj, level.Masterlist, seen, 0);
            }

            foreach (UWMobileRecord flight in level.InFlight)
            {
                if (flight == null || flight.Object == null || seen.Contains(flight.Object))
                    continue;

                foreach (UWObject child in Children(flight.Object, level.Masterlist))
                    Gather(child, level.Masterlist, seen, 1);
            }

            return seen;
        }

        /// <summary>The given objects with everything in them: what the player carries.</summary>
        public static HashSet<UWObject> WithContents(IEnumerable<UWObject?>? roots)
        {
            HashSet<UWObject> seen = new HashSet<UWObject>();

            if (roots == null)
                return seen;

            foreach (UWObject? root in roots)
                Gather(root, null, seen, 0);

            return seen;
        }

        private static void Gather(UWObject? obj, List<UWObject?>? master, HashSet<UWObject> seen, int depth)
        {
            if (obj == null || depth > MaxDepth || !seen.Add(obj))
                return;

            foreach (UWObject child in Children(obj, master))
                Gather(child, master, seen, depth + 1);
        }

        private static void Count(UWObject obj, List<UWObject?> master, Dictionary<UWObject, int> slots,
            HashSet<UWObject> seen, int depth, ref int mobile, ref int staticCount)
        {
            if (obj == null || depth > MaxDepth || !seen.Add(obj))
                return;

            int slot;
            bool isMobile = slots.TryGetValue(obj, out slot) && slot >= FirstMobileSlot
                ? slot < FirstStaticSlot
                : NeedsMobileSlot(obj);

            if (isMobile)
                mobile++;
            else
                staticCount++;

            foreach (UWObject child in Children(obj, master))
                Count(child, master, slots, seen, depth + 1, ref mobile, ref staticCount);
        }

        /// <summary>What hangs below an object: what it holds, or what a trap's or trigger's link names in the level's list.</summary>
        private static IEnumerable<UWObject> Children(UWObject obj, List<UWObject?>? master)
        {
            return UWObjectChain.Held(obj, master, SlotCount);
        }

        /// <summary>Whether a slot of this kind is free. inventoryObjects: the player's
        /// inventory, which the original keeps in the current level's static slots (see
        /// MakeRoomForInventory).</summary>
        public static bool HasFreeSlot(UWLevel level, bool mobile, int inventoryObjects = 0)
        {
            int mobileCount;
            int staticCount;

            CountUsage(level, out mobileCount, out staticCount);

            return mobile ? mobileCount < MobileSlots : staticCount + inventoryObjects < StaticSlots;
        }

        /// <summary>How many objects the inventory holds: everything given, with the contents of
        /// containers.</summary>
        public static int CountObjects(IEnumerable<UWObject?>? roots)
        {
            HashSet<UWObject> seen = new HashSet<UWObject>();
            int count = 0;

            if (roots != null)
                foreach (UWObject? root in roots)
                    count += CountTree(root, seen, 0);

            return count;
        }

        private static int CountTree(UWObject? obj, HashSet<UWObject> seen, int depth)
        {
            if (obj == null || depth > MaxDepth || !seen.Add(obj))
                return 0;

            int count = 1;

            foreach (UWObject child in obj.Contents)
                count += CountTree(child, seen, depth + 1);

            return count;
        }

        /// <summary>
        /// THE INVENTORY ARRIVES IN THE LEVEL. The original keeps the player's inventory in
        /// the object lists of the level he is on, so loading a game or entering a level asks
        /// GetFreeObject for a static slot per carried object, and with the list empty every
        /// such request culls (range 3, up to ten). Saving writes the inventory back to
        /// PLAYER.DAT and frees those slots again. A game loaded and saved at once, with nothing
        /// thrown, thus loses as many objects as the inventory holds (64 in the test case).
        ///
        /// Ours keeps the inventory apart, so it counts it against the static slots (HasFreeSlot)
        /// and, on arrival, culls in the same steps of ten until level and inventory fit or
        /// nothing more goes. Returns how many objects went.
        /// </summary>
        public static int MakeRoomForInventory(UWLevel level, int playerX, int playerY, int inventoryObjects,
            Func<UWObject, bool> culls, Action<UWObject, int, int> remove)
        {
            int mobile;
            int staticCount;

            CountUsage(level, out mobile, out staticCount);

            int missing = staticCount + inventoryObjects - StaticSlots;
            int culled = 0;

            while (missing > 0)
            {
                int now = Cull(level, playerX, playerY, CullRange, StaticCullLimit, culls, remove);

                if (now == 0)
                    break;

                culled += now;
                missing -= now;
            }

            return culled;
        }

        /// <summary>Whether CullObjects looks at this tile at all.</summary>
        public static bool TileQualifies(int tileX, int tileY, int playerX, int playerY, int range)
        {
            return Math.Abs(playerY - tileY) + Math.Abs(playerX - tileX) > CullDistanceBase - range;
        }

        /// <summary>
        /// CullObjects: row by row, the tiles that qualify, each object of the tile list that
        /// culls condemns goes through remove (object, tile x, tile y), until limit went.
        /// Returns how many went.
        /// </summary>
        public static int Cull(UWLevel level, int playerX, int playerY, int range, int limit,
            Func<UWObject, bool> culls, Action<UWObject, int, int> remove)
        {
            int removed = 0;

            if (level == null)
                return 0;

            for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
            {
                for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                {
                    if (!TileQualifies(x, y, playerX, playerY, range))
                        continue;

                    UWTile? tile = level.GetTile(x, y);

                    if (tile == null || tile.ObjectsInTile.Count == 0)
                        continue;

                    foreach (UWObject obj in tile.ObjectsInTile.ToArray())
                    {
                        if (obj == null || !culls(obj))
                            continue;

                        remove(obj, x, y);

                        if (++removed >= limit)
                            return removed;
                    }
                }
            }

            return removed;
        }

        /// <summary>
        /// The culling test of ObjectCulling with a given range argument, over the object and
        /// what hangs below it (a container or creature with something valuable stays): the
        /// range is rolled once - the argument plus 0 to 2, as the original's culling
        /// bears out (see the class comment); an object with word 0 bit 13 set is
        /// never culled; and if the value test condemns it, the routine's second roll (0 to 9)
        /// still saves it when it reaches the range.
        /// </summary>
        public bool Culls(UWObject obj, int rangeArgument, UWCommonObjectProperties? properties,
            List<UWObject?>? master)
        {
            if (obj == null || properties == null)
                return false;

            return CullingTest(obj, rangeArgument, properties, master, RandomDraw);
        }

        /// <summary>One draw of the rules' random source as the original's RNG gives it, 0 to
        /// 0x7FFF - the test forms its rolls from it the way UW.EXE does.</summary>
        private int RandomDraw()
        {
            return _session.Random.Next(UWOriginalRandom.Range);
        }

        /// <summary>
        /// THE ONE CULLING TEST (ObjectCulling_seg027_2861_226, Obj_Elem_Fate of OBJECTS.C): true
        /// when the object is to be removed. A range argument above 0 gains a roll of 0 to 2
        /// (RNG * 3 / 0x8000); an argument of 0 draws nothing and never culls. The object stays
        /// when it is tenacious against that range (IsTenacious) or holds something that is, at
        /// any depth: Obj_Check walks the object's chain and, depth first, the contents of every
        /// object in it (RunCodeOnObjectChain_seg027_117). Otherwise it goes
        /// when the second roll, 0 to 9 (RNG * 10 / 0x8000), is below the range, which at the
        /// liquids' ten is always.
        ///
        /// Shared by GetFreeObject's culling (Culls),
        /// the motion core's landing in water and lava (UWMobileObjectMotion, which hands in its own world's
        /// draws, so its sequence is unchanged) and a bag destroyed by fire
        /// (UWObjectDamageRules.DestroyedBagIsSpared). random gives one draw of 0 to 0x7FFF.
        /// master is the list a trap's or trigger's link names (UWObjectChain.Held; null follows none). An object the
        /// table does not know counts as priority 0, as ComObjData is indexed by the item alone.
        /// </summary>
        public static bool CullingTest(UWObject? obj, int rangeArgument, UWCommonObjectProperties? properties,
            List<UWObject?>? master, Func<int> random)
        {
            if (obj == null)
                return false;

            int range = rangeArgument;

            if (range != 0)
                range += (int)(((long)random() * UWLiquidCulling.RangeDice) / UWOriginalRandom.Range);

            if (IsTenacious(obj, range, properties))
                return false;

            if (HoldsTenacious(obj, range, properties, master, 0))
                return false;

            return ((long)random() * UWLiquidCulling.SecondChanceDice) / UWOriginalRandom.Range < range;
        }

        /// <summary>Obj_Check with chkTenacious over what hangs below the object: each child, then
        /// depth first its own contents, before the next child.</summary>
        private static bool HoldsTenacious(UWObject obj, int range, UWCommonObjectProperties? properties,
            List<UWObject?>? master, int depth)
        {
            if (depth > MaxDepth)
                return false;

            foreach (UWObject child in Children(obj, master))
            {
                if (child == null)
                    continue;

                if (IsTenacious(child, range, properties)
                    || HoldsTenacious(child, range, properties, master, depth + 1))
                    return true;
            }

            return false;
        }

        /// <summary>chkTenacious: word 0 bit 13 protects outright; otherwise the culling priority
        /// (COMOBJ byte 9 bits 2-5) plus half the extra count of a stack must be GREATER than the
        /// range (UWLiquidCulling.Swallows, the value rule of the liquids). The stack count is
        /// the is_quant word below 0x200 (UWObject.StackCount).</summary>
        public static bool IsTenacious(UWObject obj, int range, UWCommonObjectProperties? properties)
        {
            if (obj.DoorDirection)
                return true;

            UWCommonObjectProperties.Entry entry;

            if (properties == null || !properties.TryGet(obj.ID, out entry))
                entry = default;

            return !UWLiquidCulling.Swallows(entry.CullingPriority, obj.StackCount, range);
        }
    }
}
