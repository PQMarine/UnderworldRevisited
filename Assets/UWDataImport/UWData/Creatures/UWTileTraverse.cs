#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE TRIPLE TEST of the creature's tile routes, TraverseMultipleTiles_seg006_1477_6F6:
    /// is the middle tile B passable from A
    /// towards C? Three entry cases - no A (the start tile: the B-C edge and a step up of at most
    /// one level, nothing about B itself), no C (the goal: the drop into B against the budget and
    /// B's terrain, unless an object carries the creature), and the full triple (the B-C edge,
    /// closed doors in B by their orientation, the heights with a one-level step up, drops of two
    /// or more costing their depth less one, B's impassable terrain, and the two jumps of a
    /// creature with table byte 0x0A bit 5: over a pit and over impassable terrain). Fliers get
    /// the walls and doors only. Reading aid: the private notes motion-path.md section 3.
    ///
    /// The per-creature context (the handler's masks, the COMOBJ height, the jump bit) is set
    /// before a route runs; the budget is the route's (UWTileRoute.Budget).
    /// </summary>
    public sealed class UWTileTraverse
    {
        /// <summary>The wall bits of TileTraverseFlags as the routine tests them: 2 the -x side
        /// (west), 4 the +x side (east), 8 the -y side (south), 0x10 the +y side (north).</summary>
        public const int WallWest = 2;

        public const int WallEast = 4;

        public const int WallSouth = 8;

        public const int WallNorth = 0x10;

        /// <summary>The "bound to the floor" bit of the impassable mask (land 0x1010, swimmer
        /// 0x10A8; a flier's 0x80 lacks it): without it only walls and doors are tested.</summary>
        public const int FloorBoundBit = 0x1000;

        /// <summary>The handler masks per kind: +4 impassable terrain, +6 cost terrain
        /// (InitVariablesAndDelegates_seg006_1477_28E, see UWCreatureMotion for the blocks).</summary>
        private static readonly int[] s_impassableByKind = { 0x1010, 0x80, 0x10A8 };

        private static readonly int[] s_costByKind = { 0x20, 0, 0 };

        /// <summary>Table byte 0x0A bit 5: the creature may jump (a pit, impassable terrain).</summary>
        public const int JumpRowBit = 0x20;

        /// <summary>The slope type that rises in a step direction: north (+y) 6, east (+x) 8,
        /// south (-y) 7, west (-x) 9 (tables dseg_BA and dseg_BF).</summary>
        private static int RisingSlope(int dx, int dy)
        {
            if (dy > 0)
                return 6;

            if (dx > 0)
                return 8;

            if (dy < 0)
                return 7;

            return 9;
        }

        private readonly IUWMotionWorld _world;

        private readonly UWCommonObjectProperties _properties;

        private readonly UWTileRoute _route;

        private readonly List<UWMotionBody> _bodies = new List<UWMotionBody>();

        /// <summary>The handler's impassable terrain mask (+4).</summary>
        public int ImpassableMask;

        /// <summary>The handler's cost terrain mask (+6).</summary>
        public int CostMask;

        /// <summary>dseg_246C: the creature's COMOBJ height.</summary>
        public int CreatureHeight;

        /// <summary>Table byte 0x0A bit 5.</summary>
        public bool CanJump;

        public UWTileTraverse(IUWMotionWorld world, UWCommonObjectProperties properties, UWTileRoute route)
        {
            _world = world;
            _properties = properties;
            _route = route;
        }

        /// <summary>The context of one creature: the masks of its kind - the lava-proof quirk of
        /// UWCreatureMotion adds the lava bit to the kind's cost mask for the session (the path is
        /// planned after the step, when the original has set it back into the block) - its height
        /// and its jump bit.</summary>
        public void SetCreature(UWCreatureMotion.Kind kind, int creatureHeight, bool canJump)
        {
            int kindIndex = (int)kind;

            ImpassableMask = s_impassableByKind[kindIndex];
            CostMask = s_costByKind[kindIndex] | (_world.Session.Quirks.LavaFlagKept[kindIndex] ? 0x20 : 0);
            CreatureHeight = creatureHeight;
            CanJump = canJump;
        }

        private UWCommonObjectProperties.Entry EntryOf(int itemId)
        {
            UWCommonObjectProperties.Entry entry;

            if (_properties.TryGet(itemId, out entry))
                return entry;

            return default;
        }

        /// <summary>The tile's type, floor nibble and terrain; off the map solid, floor 0.</summary>
        private void Tile(int x, int y, out int type, out int floor, out int terrain)
        {
            if (!_world.TryGetTile(x, y, out type, out floor, out terrain))
            {
                type = 0;
                floor = 0;
                terrain = 0;
            }
        }

        private static int Wall(int type)
        {
            return type >= 0 && type < UWMotionTables.TileTraverseFlags.Length ? UWMotionTables.TileTraverseFlags[type] : 0;
        }

        /// <summary>The original's form is "(id &gt;&gt; 4) == 0x14 and (id &amp; 0xF) &lt; 8": the
        /// eight closed doors 0x140 to 0x147.</summary>
        private static bool IsClosedDoor(int itemId)
        {
            return UWObjectIds.IsClosedDoor(itemId);
        }

        /// <summary>
        /// The triple test (UWTileRoute.TripleDelegate). A.x == 0: no previous tile; C.x == 0: no
        /// next tile. heightIn is the level the creature arrives with; heightOut the level
        /// it leaves with; cost accumulates against the route's budget; climb is dseg_244F,
        /// set on a jump.
        /// </summary>
        public bool Triple(int ax, int ay, int bx, int by, int cx, int cy,
            int heightIn, ref int heightOut, ref int cost, out bool climb)
        {
            climb = false;

            int typeA, floorA, terrainA;
            int typeB, floorB, terrainB;
            int typeC, floorC, terrainC;

            Tile(ax, ay, out typeA, out floorA, out terrainA);
            Tile(bx, by, out typeB, out floorB, out terrainB);
            Tile(cx, cy, out typeC, out floorC, out terrainC);

            int budget = _route.Budget;
            bool floorBound = (ImpassableMask & FloorBoundBit) != 0;

            // ---- case 1: no previous tile (lines 41836-41997).
            if (ax == 0)
            {
                heightOut = heightIn;

                if (!EdgeOpen(typeB, typeC, bx, by, cx, cy))
                    return false;

                if (!floorBound)
                    return true;

                int hc = floorC;

                if (typeC >= 6 && typeC <= 9 && RisingSlope(cx - bx, cy - by) != typeC)
                    hc++;

                return hc <= heightIn + 1;
            }

            // ---- case 2: no next tile, the goal (lines 42014-42179).
            if (cx == 0)
            {
                heightOut = heightIn;

                if (!floorBound)
                    return true;

                int top = FirstStandableTop(bx, by);
                int hb = floorB;
                bool onObject = false;

                if (top > hb)
                {
                    hb = top;
                    onObject = true;
                }

                if (floorA > hb + 1)
                {
                    heightOut = hb;
                    cost = (cost + (heightIn - heightOut) - 1) & 0xFF;

                    if (cost > budget)
                        return false;
                }

                if (!onObject)
                {
                    if ((ImpassableMask & (8 << terrainB)) != 0)
                        return false;

                    if ((CostMask & (8 << terrainB)) != 0)
                    {
                        cost = (cost + 2) & 0xFF;

                        if (cost > budget)
                            return false;
                    }
                }

                return true;
            }

            // ---- case 3: the full triple (lines 42184-43070).
            heightOut = heightIn;

            if (!EdgeOpen(typeB, typeC, bx, by, cx, cy))
                return false;

            int objectTop;

            if (!WalkObjects(ax, ay, bx, by, cx, cy, out objectTop))
                return false;

            if (!floorBound)
            {
                // GUESS what the value means: a flying level from the creature's height.
                heightOut = 0x10 - ((CreatureHeight + 3) >> 2);

                return true;
            }

            int hab = floorB > floorA ? floorB : floorA;
            int hbc0 = floorB > floorC ? floorB : floorC;
            int hbc = hbc0;
            bool drop = false;
            bool onObj = false;

            if (heightIn > hab)
                hab = heightIn;

            if (typeC >= 6 && typeC <= 9 && RisingSlope(cx - bx, cy - by) != typeC)
                hbc++;

            if (((hab > hbc ? hab : hbc) * 8) + CreatureHeight > 0x7F)
                return false;

            if (hab > hbc + 1)
            {
                if (hab > objectTop + 1)
                {
                    // A drop of two or more levels: d - 1 against the budget.
                    drop = true;
                    heightOut = hbc > objectTop ? hbc : objectTop;
                    cost = (cost + (hab - heightOut) - 1) & 0xFF;

                    if (cost > budget)
                        return false;
                }
                else
                {
                    // Landing on the object in B.
                    hbc = objectTop;
                    hbc0 = objectTop;
                    onObj = true;
                }
            }
            else if (objectTop != 0 && hab >= objectTop && hab <= objectTop + 1)
                onObj = true;

            if (hbc > hab + 1)
                return false;

            if (hab > floorB + 1 && !drop && !onObj)
            {
                // B is a pit below the level of A and C.
                if ((ImpassableMask & (8 << terrainB)) != 0)
                    return false;

                if ((CostMask & (8 << terrainC)) != 0)
                {
                    cost = (cost + 2) & 0xFF;

                    if (cost >= budget)
                        return false;
                }

                if (hab > objectTop + 1)
                {
                    heightOut = hab;

                    if (hab < hbc)
                        return false;

                    if (!CanJump)
                        return false;

                    cost = (cost + 1) & 0xFF;

                    if (cost >= budget)
                        return false;

                    climb = true;

                    return true;
                }

                heightOut = hbc0;

                return true;
            }

            // The normal path.
            if ((ImpassableMask & (8 << terrainB)) == 0 || onObj)
            {
                heightOut = hbc0;

                return true;
            }

            // B's terrain is impassable and nothing carries the creature: the jump over B.
            if ((ImpassableMask & (8 << terrainC)) != 0)
                return false;

            if ((CostMask & (8 << terrainC)) != 0)
            {
                cost = (cost + 2) & 0xFF;

                if (cost > budget)
                    return false;
            }

            if (!CanJump)
                return false;

            cost = (cost + 1) & 0xFF;

            if (cost >= budget)
                return false;

            climb = true;

            return true;
        }

        /// <summary>The B-C edge on both tiles: C closed on its near side, or B closed on its
        /// far side, blocks (lines 41845-41954 and 42188-42270; the first case runs all eight
        /// tests, only the matching ones can fire).</summary>
        private static bool EdgeOpen(int typeB, int typeC, int bx, int by, int cx, int cy)
        {
            int wallB = Wall(typeB);
            int wallC = Wall(typeC);

            if (cx > bx)
                return (wallC & WallWest) == 0 && (wallB & WallEast) == 0;

            if (cx < bx)
                return (wallC & WallEast) == 0 && (wallB & WallWest) == 0;

            if (cy > by)
                return (wallC & WallSouth) == 0 && (wallB & WallNorth) == 0;

            if (cy < by)
                return (wallC & WallNorth) == 0 && (wallB & WallSouth) == 0;

            return true;
        }

        /// <summary>Case 2: the first object of B that can be stood on (COMOBJ flags bit 1) with a
        /// non-zero top, (zpos + height) &gt;&gt; 3; 0 when none.</summary>
        private int FirstStandableTop(int bx, int by)
        {
            _bodies.Clear();
            _world.GetBodiesInTile(bx, by, _bodies);

            foreach (UWMotionBody body in _bodies)
            {
                UWCommonObjectProperties.Entry entry = EntryOf(body.ItemId);

                if (!entry.Is3DModel)
                    continue;

                int top = (body.ZPos + entry.Height) >> 3;

                if (top != 0)
                    return top;
            }

            return 0;
        }

        /// <summary>
        /// Case 3's walk of B's object list (lines 42272-42636): a closed door 0x140-0x147 blocks
        /// by its orientation against the way the creature passes through B; the first object
        /// that can be stood on gives the top the heights use, and ends the walk. False when a
        /// door blocks.
        /// </summary>
        private bool WalkObjects(int ax, int ay, int bx, int by, int cx, int cy, out int top)
        {
            top = 0;
            _bodies.Clear();
            _world.GetBodiesInTile(bx, by, _bodies);

            int doorCase = -1;

            foreach (UWMotionBody body in _bodies)
            {
                int itemId = body.ItemId & 0x1FF;

                if (IsClosedDoor(itemId))
                {
                    if (doorCase < 0)
                        doorCase = PassCase(ax, ay, bx, by, cx, cy);

                    if (DoorBlocks(doorCase, body.Direction & 3, body.XPos, body.YPos))
                        return false;

                    continue;
                }

                UWCommonObjectProperties.Entry entry = EntryOf(itemId);

                if (!entry.Is3DModel)
                    continue;

                top = (body.ZPos + entry.Height) >> 3;

                if (top != 0)
                    break;
            }

            return true;
        }

        /// <summary>The way through B: the edge entered from A and the edge left towards C
        /// (lines 42343-42424): 0 W-N, 1 W-E, 2 W-S, 3 E-N, 4 E-W, 5 E-S, 6 S-W, 7 S-N, 8 S-E,
        /// 9 N-W, 10 N-S, 11 N-E.</summary>
        private static int PassCase(int ax, int ay, int bx, int by, int cx, int cy)
        {
            if (ax < bx)
                return cy > by ? 0 : cy == by ? 1 : 2;

            if (ax > bx)
                return cy > by ? 3 : cy == by ? 4 : 5;

            if (ay < by)
                return cx < bx ? 6 : cx == bx ? 7 : 8;

            return cx < bx ? 9 : cx == bx ? 10 : 11;
        }

        /// <summary>
        /// The door table (the jump table at 43087, 12 cases on 6 handlers): a door with heading
        /// bits 0 sits on the north or south edge (its ypos says which), one with heading 2 on
        /// the west or east edge (its xpos); a straight pass needs the door parallel to it, a turn
        /// is blocked by a door on either edge it uses, the diagonal headings 1 and 3 go by the
        /// turn alone. The lock state is not consulted.
        /// </summary>
        private static bool DoorBlocks(int doorCase, int direction, int xPos, int yPos)
        {
            switch (doorCase)
            {
                case 1:
                case 4:
                    // W-E straight (handler C36): only a door with heading 0 lets it pass.
                    return direction != 0;

                case 7:
                case 10:
                    // S-N straight (C29): only heading 2 passes.
                    return direction != 2;

                case 0:
                case 9:
                    // W and N (C42).
                    return direction == 0 ? yPos > 3 : direction == 2 ? xPos < 4 : direction == 1;

                case 3:
                case 11:
                    // E and N (CAC).
                    return direction == 0 ? yPos > 3 : direction == 2 ? xPos > 3 : direction == 3;

                case 2:
                case 6:
                    // W and S (C77).
                    return direction == 0 ? yPos < 4 : direction == 2 ? xPos < 4 : direction == 3;

                default:
                    // 5, 8: E and S (CDA).
                    return direction == 0 ? yPos < 4 : direction == 2 ? xPos > 3 : direction == 1;
            }
        }
    }
}
