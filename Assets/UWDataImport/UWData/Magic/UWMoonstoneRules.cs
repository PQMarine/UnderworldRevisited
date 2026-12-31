#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHERE THE MOONSTONE IS, for Gate Travel: PLAYER.DAT 0x5E, lower nibble, the dungeon level
    /// (1-based) the stone lies on, 0 while nobody knows - in the pack, or never put down.
    ///
    /// THE ORIGINAL KEEPS IT UP TO DATE IN TWO PLACES, both through
    /// CheckIfItemID_Or_ContainsItemID_seg027_C36 with the stone's id, so a container holding it
    /// counts as well:
    ///   - putting the object in hand into the world, dropped or thrown
    ///     (the pointer handler of the inventory, in the case after
    ///     DropOrThrowByPlayer_seg025_355 succeeded): the current dungeon level;
    ///   - taking an object from the world (Pickup_seg024_A9E): 0.
    /// A new character starts with 2, where the stone lies (the character setup writes it).
    /// Gate Travel reads it (GateTravel_seg038_1759): 0 gives "The moonstone is not available.",
    /// anything else teleports to that level and searches the level for the stone, into
    /// containers as well (FindTeleportToObject_ovr143_14AD).
    ///
    /// The byte is kept up to date as the original does, not only read from the save, so a stone put
    /// down elsewhere is found by Gate Travel at once.
    /// </summary>
    public sealed class UWMoonstoneRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.MoonstoneRules).</summary>
        public UWMoonstoneRules(UWGameSession session)
        {
            _session = session;
        }

        public const int MoonstoneId = UWObjectMechanics.MoonstoneObjectId;

        /// <summary>How deep containers are searched - a guard against a looping chain.</summary>
        private const int MaxContainerDepth = 8;

        /// <summary>The object in hand went into the world, dropped or thrown, on this dungeon
        /// level (1-based).</summary>
        public void OnPutIntoWorld(UWObject item, int dungeonLevel)
        {
            if (IsOrContainsMoonstone(item))
                _session.Story.MoonstoneLevel = dungeonLevel & 0xF;
        }

        /// <summary>An object was taken from the world onto the pointer or into the pack.</summary>
        public void OnTakenFromWorld(UWObject item)
        {
            if (IsOrContainsMoonstone(item))
                _session.Story.MoonstoneLevel = 0;
        }

        /// <summary>The stone itself, or a container with the stone somewhere inside.</summary>
        public static bool IsOrContainsMoonstone(UWObject item)
        {
            return IsOrContains(item, 0);
        }

        private static bool IsOrContains(UWObject candidate, int depth)
        {
            if (candidate == null)
                return false;

            if (candidate.ID == MoonstoneId)
                return true;

            if (depth >= MaxContainerDepth)
                return false;

            foreach (UWObject item in candidate.Contents)
            {
                if (IsOrContains(item, depth + 1))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// The object in a tile list that is the stone or holds it - where Gate Travel lands. Null when the level has none.
        /// </summary>
        public static UWObject? FindHolderInLevel(UWLevel? level)
        {
            if (level == null)
                return null;

            foreach (UWTile tile in level.TileData)
            {
                if (tile == null || tile.ObjectsInTile == null)
                    continue;

                foreach (UWObject item in tile.ObjectsInTile)
                {
                    if (IsOrContainsMoonstone(item))
                        return item;
                }
            }

            return null;
        }
    }
}
