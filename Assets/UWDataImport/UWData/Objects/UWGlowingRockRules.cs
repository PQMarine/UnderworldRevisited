#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The glowing rocks (0x129, "a glowing rock"; the disassembly calls them zanium). In the original one gathers them by
    /// walking over them; they do not block the player.
    ///
    /// NOT SOLID: COMOBJ.DAT gives the rock height 4, but byte 6 bit 0 - "solid", which the
    /// collision reads for the struck object (motion_collisions: without it the mover passes) - is
    /// clear. It is the only object with a height that is not solid (the move trigger aside).
    ///
    /// TOUCHED, IT USES ITSELF on whoever walks into it: byte 6 bit 1 makes the collision call
    /// ObjectUse(rock, mover) (UWCommonObjectProperties.UsedWhenThrown - the same bit carries the
    /// missiles' hit), and Class_4_2_ObjectUsage_seg040_352B_16C4 runs, for a rock lying in the
    /// world, the branch GlowingRock_seg040_352B_186E:
    ///
    ///   - only for the player as the one who touches it;
    ///   - the rock that takes it in: the one at the pointer (ObjectInHand), else the first
    ///     carried one - FindObjectInInventory 4/2/9 over the equipment and backpack slots
    ///     (mode 2), then inside the containers (mode 4);
    ///   - none carried: nothing happens, and the player walks on through it;
    ///   - else the touched rock's quantity (word +6 bits 6-15) is added to the carried one's,
    ///     masked to ten bits, the slot is redrawn and the touched rock is cleared from the world.
    ///
    /// So the FIRST rock is picked up by hand like anything else; after that the others join it
    /// by walking over them. The rock weighs nothing (COMOBJ mass 0), so the carried weight does
    /// not change.
    /// </summary>
    public sealed class UWGlowingRockRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.GlowingRockRules).</summary>
        public UWGlowingRockRules(UWGameSession session)
        {
            _session = session;
        }

        public const int GlowingRockId = UWObjectIds.GlowingRock;

        /// <summary>The ten bits of the quantity field.</summary>
        private const int QuantityMask = 0x3FF;

        /// <summary>Below this the feet count as standing still (world units).</summary>
        public const float MoveThreshold = 0.01f;

        /// <summary>The adventurer's body height in zpos steps from COMOBJ.DAT (23 without the table).</summary>
        public static int PlayerBodyHeightZ(UWCommonObjectProperties? common)
        {
            return common != null && common.TryGet(UWObjectMechanics.AdventurerObjectId, out UWCommonObjectProperties.Entry entry)
                ? entry.Height : 23;
        }

        /// <summary>
        /// THE TOUCH IS THE ORIGINAL'S COLLISION TEST: the two boxes overlap per axis -
        /// horizontally within the rock's radius plus the player's (COMOBJ.DAT, UWTileQueries.TriggerReach) around where the
        /// rock lies in its tile (UWDrawnPlace.Object), vertically between the feet and the top of the body against the
        /// rock's height from its stored zpos. feetX and feetZ are the feet's world point east and north.
        /// </summary>
        public static bool Touches(UWTileQueries tiles, UWCommonObjectProperties? common, UWObject rock, UWTilePos tile,
            float feetX, float feetZ, int feetZPos, int bodyHeightZ)
        {
            if (tiles == null || rock == null)
                return false;

            float reach = tiles.TriggerReach(rock.ID);
            UWVector3 at = UWDrawnPlace.Object(tile.X, tile.Y, rock);

            if (Math.Abs(feetX - at.X) > reach || Math.Abs(feetZ - at.Z) > reach)
                return false;

            int height = 0;

            if (common != null && common.TryGet(rock.ID, out UWCommonObjectProperties.Entry entry))
                height = entry.Height;

            int bottom = rock.ZPos;

            return feetZPos <= bottom + height && feetZPos + bodyHeightZ >= bottom;
        }

        /// <summary>An object that is gathered by walking over it.</summary>
        public static bool IsGatheredByTouch(int objectId)
        {
            return objectId == GlowingRockId;
        }

        /// <summary>The carried rock a touched one joins: at the pointer first, then in the slots,
        /// then inside the containers (UWInventoryModel.FindCarried keeps that order).</summary>
        private UWObject? FindCarriedRock()
        {
            UWInventoryModel? inventory = _session.PlayerState.Inventory;

            if (inventory == null)
                return null;

            if (inventory.CursorItem != null && inventory.CursorItem.ID == GlowingRockId)
                return inventory.CursorItem;

            return inventory.FindCarried(item => item.ID == GlowingRockId);
        }

        /// <summary>
        /// The player touched a rock lying in the world: true when a carried rock took it in -
        /// its quantity is added, the touched rock's static slot goes back to the level's free
        /// list, and the caller takes it out of the world. False when none is carried.
        /// </summary>
        public bool TryGather(UWObject touched, UWLevel level)
        {
            if (touched == null || touched.ID != GlowingRockId)
                return false;

            UWObject? carried = FindCarriedRock();

            if (carried == null || carried == touched)
                return false;

            carried.Quantity = (ushort)((carried.Quantity + touched.Quantity) & QuantityMask);

            level?.ReturnStaticSlot(touched.SlotIndex);

            return true;
        }
    }
}
