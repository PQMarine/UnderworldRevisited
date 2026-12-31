#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// How the original puts an object down AROUND a point - the loot a creature spills and the
    /// remains it leaves (InsertObjectToList_seg026_133F, with its callers
    /// MoveObjectToCoordinates_seg026_122B, PlaceObjectAtNPC_seg026_12E5 and SpillInventory_ovr150_0):
    ///
    /// the point is given in EIGHTHS of a tile (tile * 8 + the sub-tile spot) together with a
    /// radius; up to 24 times a spot is rolled, each axis on its own, centre - radius plus
    /// 0 to 2 * radius, and the first one the object FITS at is taken - so the spot can lie in a
    /// neighbouring tile. If none of the 24 fits, the culling test decides (ObjectCulling with
    /// the range 0x0A, the one the liquids use): what it culls is gone, what it spares lies on
    /// the point itself.
    ///
    /// The radius is 6 eighths for what a creature carries (SpillInventory) and 4 for the
    /// corpse it may leave; its blood goes straight onto its own spot (DropNPCRemains).
    ///
    /// WHAT "FITS" MEANS in the original (its item-fit test in segment 26, see UWEasyMovement)
    /// is its full motion test: no wall and no higher floor under the object's footprint, and no object in the way
    /// that cannot be stood on. The host checks the tile part - open, the open half of a
    /// diagonal, a floor no higher than the point - over every eighth of the object's radius, so loot
    /// cannot lie against a wall; the object part belongs to the motion code that stays on Unity's physics.
    /// </summary>
    public sealed class UWScatterRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.ScatterRules).</summary>
        public UWScatterRules(UWGameSession session)
        {
            _session = session;
        }

        public const int Tries = 24;

        /// <summary>SpillInventory hands MoveObjectToCoordinates 6.</summary>
        public const int LootRadius = 6;

        /// <summary>The remains go down with 4.</summary>
        public const int RemainsRadius = 4;

        /// <summary>Rolls up to Tries spots around the centre and returns the first that
        /// fits accepts; false if none did.</summary>
        /// <param name="stayCentered">drop_around_place's stay_centered: the first try is the
        /// centre itself (place_object at the player's feet).</param>
        public bool TryPickSpot(int centreX, int centreY, int radius,
            Func<int, int, bool> fits, out int x, out int y, bool stayCentered = false)
        {
            int span = (radius * 2) + 1;

            for (int attempt = 0; attempt < Tries; attempt++)
            {
                if (attempt == 0 && stayCentered)
                {
                    x = centreX;
                    y = centreY;
                }
                else
                {
                    x = centreX - radius + _session.Random.Next(span);
                    y = centreY - radius + _session.Random.Next(span);
                }

                if (fits(x, y))
                    return true;
            }

            x = centreX;
            y = centreY;

            return false;
        }
    }
}
