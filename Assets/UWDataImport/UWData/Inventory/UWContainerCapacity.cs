#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// Whether a container takes an item: the TYPE test (rune bag, quiver, map case, bowl) and
    /// the WEIGHT test against the capacity from OBJECTS.DAT
    /// (UWObjectClassProperties.Container).
    ///
    /// The visible eight places are only the window (see UWInventoryModel.ContainerSlotCount),
    /// never the limit; the limit is the weight.
    /// </summary>
    public sealed class UWContainerCapacity
    {
        public enum ResultEnum
        {
            Fits,

            /// <summary>Wrong type for a restricted container.</summary>
            WrongType,

            /// <summary>Wrong type, and the container is the rune bag - it has its own
            /// message in the original.</summary>
            RunesOnly,

            /// <summary>Right type, but the capacity would be exceeded.</summary>
            TooHeavy
        }

        private readonly UWObjectClassProperties _classes;

        private readonly UWCommonObjectProperties _common;

        private readonly IUWInventoryVariant _variant;

        /// <summary>The containers of one installation (UWGameData.ContainerCapacity): its tables, and its game's mask.</summary>
        public UWContainerCapacity(UWObjectClassProperties classes, UWCommonObjectProperties common, IUWInventoryVariant variant)
        {
            _classes = classes;
            _common = common;
            _variant = variant;
        }

        /// <param name="replaced">An item that leaves the container in the same move (swapping
        /// places) - its weight does not count against the capacity.</param>
        public ResultEnum Check(UWObject container, UWObject item, UWObject? replaced = null)
        {
            // Unknown container (an id outside the table): let it through rather than block the player.
            if (container == null || item == null || !_classes.TryGetContainer(container.ID, out UWObjectClassProperties.Container entry))
                return ResultEnum.Fits;

            // WEIGHT FIRST: a sack too heavy for the map case gives "The map case is too
            // full.", not the type message, as in the original.
            if (!FitsWeight(container, item, replaced, entry.CapacityTenthStones))
                return ResultEnum.TooHeavy;

            if (!_variant.MatchesContainerMask(entry.ObjectMask, item, _classes))
                return container.ID == UWObjectIds.RuneBag ? ResultEnum.RunesOnly : ResultEnum.WrongType;

            return ResultEnum.Fits;
        }

        /// <summary>
        /// The weight test alone, for a container AROUND the receiving one: ItemFitsSlot
        /// (UnderworldExhumed inv/INVPANEL.C) requires, for a slot inside the
        /// open bag, room for the item in every open bag up the chain as well, not only in the
        /// bag that takes it (no type test for those). So a full sack cannot be overfilled
        /// through a box opened inside it. True for an unknown container or one without a limit.
        /// </summary>
        public bool HasRoomFor(UWObject container, UWObject item, UWObject? replaced = null)
        {
            return container == null || item == null || !_classes.TryGetContainer(container.ID, out UWObjectClassProperties.Container entry)
                || FitsWeight(container, item, replaced, entry.CapacityTenthStones);
        }

        /// <summary>
        /// The capacity counts the contents WITHOUT the container itself, and the item to be
        /// added with everything inside it. The test is "over the capacity". CAPACITY 0 MEANS NO
        /// LIMIT (the same routine as the masks: a zero capacity skips the comparison) -
        /// quiver and rune bag carry 0, so an arrow that weighs a tenth is never "too heavy" for the quiver.
        /// </summary>
        private bool FitsWeight(UWObject container, UWObject item, UWObject? replaced, int capacityTenthStones)
        {
            if (capacityTenthStones == 0)
                return true;

            int inside = _common.WeighTenthStones(container.Contents) - _common.WeighTenthStones(replaced);

            return inside + _common.WeighTenthStones(item) <= capacityTenthStones;
        }
    }
}
