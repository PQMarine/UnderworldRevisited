#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHERE THE PLAYER ARRIVES. Every move of
    /// the player to a tile - a level change by stairs or trap, a teleport on the same level, Gate
    /// Travel, the silver tree, the void - ends in new_player_pos (game/UWEDIT.C:450-484 of
    /// UnderworldExhumed), which does not simply put him on the tile: find_good_x_and_y
    /// (event/WORLDEV.C:76-167) searches outward from it for a tile where the adventurer fits
    /// (can_place), and only if none is found a second pass searches again, CLEARING every tile it
    /// tries of all objects with a height and all mobiles; if that finds nothing either the player
    /// dies (hp 0). A same-level teleport by a trap asks the first search already before it moves
    /// anyone (do_teleport, WORLDEV.C:175-200) and does nothing when it fails.
    ///
    /// THE SEARCH: breadth first, ring by ring, from the target. A ring holds at most twenty tiles
    /// (more are dropped, not kept for later). The box is the target less four, clamped to 1 and
    /// 0x3A, to that plus nine, clamped to 0x3E - so ten tiles wide, four to the low side and five
    /// to the high. An open (or sloped) tile passes on to its four neighbours in the order -x, -y,
    /// +x, +y; a diagonal only to its two open sides; a wall to none. Each tile is asked as the
    /// tiles come: is there room for the adventurer at fine 3/3 of the tile, at its floor height
    /// (plus half a step on a slope), not as a flier, with a step allowance of 8.
    ///
    /// TWO SLIPS OF THE ORIGINAL ARE NOT COPIED: it clears only nine bytes of its eighteen-byte
    /// visited array (the upper rows of the box start with whatever the stack held) and its tenth
    /// column writes one past the array. Ours starts with nothing visited and keeps all ten columns.
    /// </summary>
    public static class UWArrivalRules
    {
        /// <summary>The box starts this many tiles below the target...</summary>
        public const int BoxReachBelow = 4;

        /// <summary>...and reaches this many beyond its start.</summary>
        public const int BoxSpan = 9;

        /// <summary>The box's start is clamped to 1..0x3A, its end to 0x3E.</summary>
        public const int BoxLowest = 1;

        public const int BoxHighestStart = 0x3A;

        public const int BoxHighestEnd = 0x3E;

        /// <summary>A ring of the search holds at most this many tiles.</summary>
        public const int RingLimit = 20;

        /// <summary>can_place is asked at the tile's eighth 3 on both axes.</summary>
        public const int TestFineEighth = 3;

        /// <summary>A sloped tile (tile_walls bit 0x20) is asked half a step above its floor.</summary>
        public const int SlopeLift = 4;

        /// <summary>can_place's step allowance here.</summary>
        public const int FitStep = 8;

        /// <summary>The special coordinate do_teleport skips the search for (Gate Travel and the
        /// silver tree pass it and set the real tile later).</summary>
        public const int NoSearchCoordinate = 0x3F;

        /// <summary>
        /// find_good_x_and_y: the first tile from (x, y) outward where fits says the
        /// adventurer fits. type gives a tile's type (solid outside the map), clear - the second
        /// pass only - empties a tile before it is asked. False when no tile in the box fits.
        /// </summary>
        public static bool FindGoodXAndY(int x, int y, Func<int, int, UWTile.TileTypeEnum> type,
            Func<int, int, bool> fits, Action<int, int>? clear, out int foundX, out int foundY)
        {
            foundX = x;
            foundY = y;

            int xMin = Math.Min(Math.Max(BoxLowest, x - BoxReachBelow), BoxHighestStart);
            int yMin = Math.Min(Math.Max(BoxLowest, y - BoxReachBelow), BoxHighestStart);
            int xMax = Math.Min(xMin + BoxSpan, BoxHighestEnd);
            int yMax = Math.Min(yMin + BoxSpan, BoxHighestEnd);

            HashSet<int> visited = new HashSet<int> { Key(x, y) };
            List<int> current = new List<int> { Key(x, y) };

            while (current.Count > 0)
            {
                List<int> next = new List<int>();

                foreach (int key in current)
                {
                    int tileX = key >> 8;
                    int tileY = key & 0xFF;

                    if (clear != null)
                        clear(tileX, tileY);

                    if (fits(tileX, tileY))
                    {
                        foundX = tileX;
                        foundY = tileY;

                        return true;
                    }

                    switch (type(tileX, tileY))
                    {
                        case UWTile.TileTypeEnum.solid:
                            break;

                        case UWTile.TileTypeEnum.diagonal_se:
                            Visit(tileX + 1, tileY, next, visited, xMin, xMax, yMin, yMax);
                            Visit(tileX, tileY - 1, next, visited, xMin, xMax, yMin, yMax);
                            break;

                        case UWTile.TileTypeEnum.diagonal_sw:
                            Visit(tileX - 1, tileY, next, visited, xMin, xMax, yMin, yMax);
                            Visit(tileX, tileY - 1, next, visited, xMin, xMax, yMin, yMax);
                            break;

                        case UWTile.TileTypeEnum.diagonal_ne:
                            Visit(tileX + 1, tileY, next, visited, xMin, xMax, yMin, yMax);
                            Visit(tileX, tileY + 1, next, visited, xMin, xMax, yMin, yMax);
                            break;

                        case UWTile.TileTypeEnum.diagonal_nw:
                            Visit(tileX - 1, tileY, next, visited, xMin, xMax, yMin, yMax);
                            Visit(tileX, tileY + 1, next, visited, xMin, xMax, yMin, yMax);
                            break;

                        default:
                            Visit(tileX - 1, tileY, next, visited, xMin, xMax, yMin, yMax);
                            Visit(tileX, tileY - 1, next, visited, xMin, xMax, yMin, yMax);
                            Visit(tileX + 1, tileY, next, visited, xMin, xMax, yMin, yMax);
                            Visit(tileX, tileY + 1, next, visited, xMin, xMax, yMin, yMax);
                            break;
                    }
                }

                current = next;
            }

            return false;
        }

        /// <summary>The z can_place is asked at: the tile's floor (its four-bit height times
        /// eight) plus half a step on a slope.</summary>
        public static int GetTestZ(UWTile tile)
        {
            int z = (tile.FloorHeight >> 4) << 3;

            return tile.TileType >= UWTile.TileTypeEnum.slope_n ? z + SlopeLift : z;
        }

        /// <summary>
        /// The fit itself: can_place for the adventurer (0x7F, object 1, so the player's own body
        /// is not in its way) at fine 3/3 of the tile, at GetTestZ, not as a flier, step 8 -
        /// against the solid bodies core's world reports.
        /// </summary>
        public static bool AdventurerFits(UWMotionCore core, UWTile? tile, int tileX, int tileY)
        {
            if (core == null || tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                return false;

            int z = GetTestZ(tile);

            core.Mover = new UWMotionBody
            {
                Index = 1,
                ItemId = UWObjectMechanics.AdventurerObjectId,
                XPos = TestFineEighth,
                YPos = TestFineEighth,
                ZPos = z,
                IsMobile = true,
                IsCreature = true
            };

            return core.CheckIfItemFitsInTile(UWObjectMechanics.AdventurerObjectId, 1,
                (tileX << 3) + TestFineEighth, (tileY << 3) + TestFineEighth, z, false, FitStep,
                out int _, out int _);
        }

        /// <summary>Whether the second pass deletes an object from a tile it tries: anything with
        /// a height in COMOBJ, and every mobile (find_good_x_and_y's clear branch).</summary>
        public static bool IsClearedForArrival(UWObject obj, UWCommonObjectProperties? properties)
        {
            if (obj == null)
                return false;

            if (obj is UWNpc)
                return true;

            UWCommonObjectProperties.Entry entry;

            return properties != null && properties.TryGet(obj.ID, out entry) && entry.Height != 0;
        }

        private static int Key(int x, int y)
        {
            return (x << 8) | (y & 0xFF);
        }

        /// <summary>VISIT: a tile not yet seen, inside the box, while the ring has room.</summary>
        private static void Visit(int x, int y, List<int> next, HashSet<int> visited,
            int xMin, int xMax, int yMin, int yMax)
        {
            if (next.Count >= RingLimit || x < xMin || x > xMax || y < yMin || y > yMax)
                return;

            if (!visited.Add(Key(x, y)))
                return;

            next.Add(Key(x, y));
        }
    }
}
