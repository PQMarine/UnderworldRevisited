#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// ONE STORED PATH (struct PathRec, UnderworldExhumed PATHFIND.C: store_path,
    /// set_next_square_on_path): the squares of a found path from the start, the jump flag of each,
    /// how many steps have been taken, and the square the creature heads for now. The original packs
    /// two direction bits and one jump bit per step; ours keeps the squares themselves, which come
    /// to the same squares in the same order.
    /// </summary>
    public sealed class UWCritterPath
    {
        private readonly List<UWTilePos> _squares = new List<UWTilePos>();

        private readonly List<bool> _jumps = new List<bool>();

        /// <summary>The steps of the path (the original's pathlen, PathRec.index).</summary>
        public int Length => _squares.Count - 1;

        /// <summary>The steps taken (flag.bits.count).</summary>
        public int Count { get; private set; }

        /// <summary>The square the creature heads for now (PathRec x, y).</summary>
        public int X { get; private set; }

        public int Y { get; private set; }

        /// <summary>The step into the current square is a leap (flag.bits.slope).</summary>
        public bool JumpStep { get; private set; }

        /// <summary>store_path: the squares (start first, the goal last) and their jump flags; the
        /// creature stands on the start square, no step taken yet.</summary>
        public void Store(IReadOnlyList<UWTilePos> squares, IReadOnlyList<bool> jumps)
        {
            _squares.Clear();
            _jumps.Clear();

            for (int at = 0; at < squares.Count; at++)
            {
                _squares.Add(squares[at]);
                _jumps.Add(jumps != null && at < jumps.Count && jumps[at]);
            }

            Count = 0;
            JumpStep = false;

            if (_squares.Count > 0)
            {
                X = _squares[0].X;
                Y = _squares[0].Y;
            }
        }

        /// <summary>set_next_square_on_path: the next square and its jump flag; false at the end of
        /// the path.</summary>
        public bool Advance()
        {
            if (Count >= Length)
                return false;

            Count++;
            X = _squares[Count].X;
            Y = _squares[Count].Y;
            JumpStep = _jumps[Count];

            return true;
        }

        /// <summary>The square the step after the current one leads to - where a leap lands
        /// (do_that_jump_kinda_thing: the current square plus the direction of the next step).
        /// False at the end of the path, where the original reads past the stored directions.</summary>
        public bool TryGetSquareAfter(out int x, out int y)
        {
            if (Count + 1 > Length)
            {
                x = X;
                y = Y;

                return false;
            }

            x = _squares[Count + 1].X;
            y = _squares[Count + 1].Y;

            return true;
        }

        /// <summary>
        /// close_to_square (PATHFIND.C): does a creature on tile (tileX, tileY) at the fine
        /// position (fineX, fineY) count as being on the path square? Unless the step is a leap,
        /// within two eighths of the edge towards the square counts as there.
        /// </summary>
        public static bool CloseToSquare(bool jump, int tileX, int tileY, int fineX, int fineY,
            int pathX, int pathY)
        {
            if (!jump)
            {
                if (fineX >= UWCritterRules.PathCornerCutFineHigh && pathX > tileX)
                    tileX++;
                else if (fineX <= UWCritterRules.PathCornerCutFineLow && pathX < tileX)
                    tileX--;

                if (fineY >= UWCritterRules.PathCornerCutFineHigh && pathY > tileY)
                    tileY++;
                else if (fineY <= UWCritterRules.PathCornerCutFineLow && pathY < tileY)
                    tileY--;
            }

            return tileX == pathX && tileY == pathY;
        }
    }

    /// <summary>
    /// THE SIXTEEN PATH SLOTS of a level (paths[], freepaths, find_free_path and clear_paths,
    /// UnderworldExhumed PATHFIND.C): a creature that finds a path stores it in a free slot and
    /// follows it until it ends, it collides, its destination changes or its animation is neither
    /// walk nor stand; with all sixteen taken, find_free_path fails and the creature wanders.
    /// Cleared with every level build (init_level_creature_stuff). The session's, like the clock
    /// and the alarm.
    /// </summary>
    public sealed class UWCritterPathSlots
    {
        public const int SlotCount = UWCritterRules.PathSlots;

        private readonly UWCritterPath[] _paths = new UWCritterPath[SlotCount];

        /// <summary>The creature (its mobile index) that stored the path of a slot, -1 for none.
        /// Ours only - see IsOwner.</summary>
        private readonly int[] _owners = new int[SlotCount];

        /// <summary>One bit per free slot (freepaths, 0xFFFF when all are free).</summary>
        private int _free = AllFree;

        private const int AllFree = (1 << SlotCount) - 1;

        public UWCritterPathSlots()
        {
            for (int at = 0; at < SlotCount; at++)
            {
                _paths[at] = new UWCritterPath();
                _owners[at] = NoOwner;
            }
        }

        private const int NoOwner = -1;

        /// <summary>
        /// WHETHER THIS CREATURE STORED THE SLOT'S PATH. The original keeps no owner: the has-a-path
        /// bit (byte 0x15 bit 7) is also the "collided with a mobile" bit the physics sets, so a
        /// creature that touched the player or another creature follows - and later frees - the
        /// path of whatever slot its word 0x16 names, another creature's included. Ours lets such a
        /// creature neither follow nor free a path it did not store (the bit still lets it cross a
        /// water or lava edge, UWCreatureMotion); its next update searches its own (a deviation).
        /// </summary>
        public bool IsOwner(int slot, int owner)
        {
            int maskedSlot = slot & (SlotCount - 1);

            return (_free & (1 << maskedSlot)) == 0 && _owners[maskedSlot] == owner;
        }

        /// <summary>The path of a slot.</summary>
        public UWCritterPath this[int slot] => _paths[slot & (SlotCount - 1)];

        /// <summary>How many slots are free.</summary>
        public int FreeCount
        {
            get
            {
                int count = 0;

                for (int at = 0; at < SlotCount; at++)
                {
                    if ((_free & (1 << at)) != 0)
                        count++;
                }

                return count;
            }
        }

        /// <summary>find_free_path: the lowest free slot, without taking it; false when all
        /// sixteen are taken.</summary>
        public bool TryFindFree(out int slot)
        {
            for (int at = 0; at < SlotCount; at++)
            {
                if ((_free & (1 << at)) != 0)
                {
                    slot = at;

                    return true;
                }
            }

            slot = 0;

            return false;
        }

        /// <summary>freepaths &amp;= ~(1 &lt;&lt; slot): the slot is taken, by this creature.</summary>
        public void Take(int slot, int owner)
        {
            int maskedSlot = slot & (SlotCount - 1);

            _free &= ~(1 << maskedSlot);
            _owners[maskedSlot] = owner;
        }

        /// <summary>freepaths |= 1 &lt;&lt; slot: the slot is free again.</summary>
        public void Free(int slot)
        {
            int maskedSlot = slot & (SlotCount - 1);

            _free |= 1 << maskedSlot;
            _owners[maskedSlot] = NoOwner;
        }

        /// <summary>clear_paths: every slot free.</summary>
        public void Clear()
        {
            _free = AllFree;

            for (int at = 0; at < SlotCount; at++)
                _owners[at] = NoOwner;
        }
    }
}
