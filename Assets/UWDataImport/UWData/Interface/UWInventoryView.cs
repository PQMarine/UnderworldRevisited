#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE INVENTORY PAGE AS BOTH SCHEMES SHOW IT: what the eight
    /// slots, the hands and rings, the open container's picture, its scroll arrows and the
    /// weight circle show, and what a click on the page's controls and slots does. The classic
    /// frame (UWHudInventory) and the modern original page (UWModernInventoryPage) both draw from
    /// it instead of reading UWInventoryModel themselves, and the classic drag (UWItemDrag) and the
    /// modern bags (UWModernBags) share its "one level up" of the container icon and its drop
    /// onto a backpack slot holding a container.
    ///
    /// A renderer keeps its own instance and calls Refresh once a frame before it draws; it
    /// draws what the view says and turns screen points into the page's spots
    /// (UWClickRules.InventorySpotAt). Release-based input, the frame guards, the drag itself and
    /// where a click is allowed at all (the panel turned away, the map open) stay in the Unity
    /// controllers.
    /// </summary>
    public sealed class UWInventoryView
    {
        /// <summary>The page's eight slots - the backpack's places, or the open container's window
        /// on its contents (UWInventoryModel.ContainerSlotCount, the same grid).</summary>
        public const int SlotCount = UWInventoryModel.BackpackSize;

        /// <summary>
        /// A CLICK ON A SCROLL ARROW PAGES ONE WHOLE ROW (confirmed by the user): four places, the
        /// columns of the grid. The up arrow (the left one, UWClickRules.InventorySpot.ScrollLeft)
        /// moves the whole content up - the second row becomes the first and the ones further back
        /// in the container come into view - so it RAISES the offset; the down arrow lowers it.
        /// </summary>
        public const int ScrollStep = UWClassicLayout.Backpack.Columns;

        /// <summary>One slot as it shows: the thing, its picture (its icon, else its world
        /// picture) and its count.</summary>
        public struct Slot
        {
            public UWObject? Item;

            public UWTexture? Picture;

            /// <summary>The pieces (UWObject.PieceCount), 0 for an empty slot.</summary>
            public int Count;

            /// <summary>Single things get no number - only what is there more than once.</summary>
            public bool ShowsCount
            {
                get { return Count > 1; }
            }
        }

        /// <summary>The eight backpack places, also while a container covers them.</summary>
        public readonly Slot[] Backpack = new Slot[SlotCount];

        /// <summary>The open container's eight places from the scroll offset on; empty while none
        /// is open.</summary>
        public readonly Slot[] Container = new Slot[SlotCount];

        /// <summary>The rings and the four hand places, in the order of
        /// UWPaperdollLayout.IconSlots - a stack can lie there too, such as torches in the hand.</summary>
        public readonly Slot[] Hands = new Slot[UWPaperdollLayout.IconSlots.Length];

        /// <summary>The open container (UWInventoryModel.OpenContainer), null for the backpack.</summary>
        public UWObject? OpenContainer { get; private set; }

        /// <summary>Whether the page shows an open container's contents instead of the backpack.</summary>
        public bool ShowsContainer
        {
            get { return OpenContainer != null; }
        }

        /// <summary>The picture above the open container's slots - its open variant
        /// (UWObjectAppearance.OpenContainerPicture), null when none is open or the picture is
        /// missing. It is also the button that closes the container.</summary>
        public UWTexture? ContainerPicture { get; private set; }

        /// <summary>
        /// The arrows show only while there is something to page to in their direction. The up
        /// arrow raises the offset, so it shows while more content lies behind the window - also
        /// for one step after a window filled exactly, which then shows an empty row
        /// (UWInventoryModel.CanIncreaseContainerScrollOffset); the down arrow while the offset is
        /// above 0. Containers with more than eight things come from the original's level state.
        /// </summary>
        public bool ShowsScrollUp { get; private set; }

        public bool ShowsScrollDown { get; private set; }

        /// <summary>What the circle below the paper doll shows: the carrying capacity left in whole
        /// stones, never below 0 (UWInventoryWeight.RemainingStones) - computed from the inventory,
        /// so the number follows every move.</summary>
        public int RemainingStones { get; private set; }

        /// <summary>The slot of the page as it shows: the container's while one is open, else the
        /// backpack's.</summary>
        public Slot PageSlot(int slot)
        {
            return ShowsContainer ? Container[slot] : Backpack[slot];
        }

        private UWObject? _pictureFor;

        private UWTextures? _pictureTextures;

        /// <summary>Reads the model; data gives the pictures, the player's capacity and the
        /// masses. Nothing without a model. maxLoad, when given, is the most the character carries
        /// in tenths (the modern page asks its game's host, IUWModernCharacter.MaxLoad); without it the
        /// first game's player data.</summary>
        public void Refresh(UWInventoryModel? model, DataImport? data, int maxLoad = -1)
        {
            UWObject? open = model != null ? model.OpenContainer : null;

            OpenContainer = open;

            UWTextures? textures = data != null ? data.GameData.Textures : null;

            Slot Shown(UWObject? item) => MakeSlot(item, model != null && model.IsContainerOpen(item), textures);

            for (int slot = 0; slot < SlotCount; slot++)
            {
                Backpack[slot] = Shown(model != null && slot < model.Backpack.Length ? model.Backpack[slot] : null);
                Container[slot] = Shown(open != null && model != null ? model.GetContainerItem(slot) : null);
            }

            for (int slot = 0; slot < Hands.Length; slot++)
                Hands[slot] = Shown(model != null ? model.GetEquipped(UWPaperdollLayout.IconSlots[slot].Slot) : null);

            // The picture is looked up again only when the container or the pictures change.

            if (open != _pictureFor || textures != _pictureTextures)
            {
                _pictureFor = open;
                _pictureTextures = textures;
                ContainerPicture = UWObjectAppearance.OpenContainerPicture(textures, open);
            }

            ShowsScrollUp = open != null && model != null && model.CanIncreaseContainerScrollOffset;
            ShowsScrollDown = open != null && model != null && model.CanDecreaseContainerScrollOffset;

            int max = maxLoad >= 0 ? maxLoad : data?.Session.PlayerState.Record.File?.MaxWeight ?? 0;

            RemainingStones = model != null && data != null
                ? UWInventoryWeight.RemainingStones(max, model.GetCarriedTenthStones())
                : 0;
        }

        /// <summary>A slot's thing with its picture - an open container's open one, wherever it lies
        /// (UWInventoryModel.IsContainerOpen: a bag opened from the paperdoll shows open there).</summary>
        private static Slot MakeSlot(UWObject? item, bool isOpen, UWTextures? textures)
        {
            UWTexture? picture = item != null ? item.Icon ?? item.Texture : null;

            if (isOpen)
                picture = UWObjectAppearance.OpenContainerPicture(textures, item) ?? picture;

            return new Slot
            {
                Item = item,
                Picture = picture,
                Count = item != null ? item.PieceCount : 0
            };
        }

        // ------------------------------------------------- What a click does

        /// <summary>The page's controls above the slots, shown only with a container open.</summary>
        public enum ControlEnum
        {
            None,
            ScrollUp,
            ScrollDown,
            ContainerIcon
        }

        /// <summary>The control a spot of the page stands for. Whether it shows - and so takes the
        /// click - is the renderer's (ShowsScrollUp, ShowsScrollDown, ContainerPicture).</summary>
        public static ControlEnum ControlOf(UWClickRules.InventorySpot spot)
        {
            switch (spot)
            {
                case UWClickRules.InventorySpot.ScrollLeft: return ControlEnum.ScrollUp;
                case UWClickRules.InventorySpot.ScrollRight: return ControlEnum.ScrollDown;
                case UWClickRules.InventorySpot.ContainerIcon: return ControlEnum.ContainerIcon;
                default: return ControlEnum.None;
            }
        }

        /// <summary>How far a click on an arrow moves the container's offset (ScrollStep up, minus
        /// it down), 0 for anything else. The arrows also work with a thing on the pointer: they
        /// only scroll, the thing stays on it.</summary>
        public static int ScrollDeltaOf(ControlEnum control)
        {
            switch (control)
            {
                case ControlEnum.ScrollUp: return ScrollStep;
                case ControlEnum.ScrollDown: return -ScrollStep;
                default: return 0;
            }
        }

        /// <summary>"There is no place to put that." - general message 259, ItemFitsSlot's 0x102
        /// (original wording, confirmed by the user), when the container icon finds no free
        /// backpack place.</summary>
        public const int NoPlaceMessage = UWStringIds.NoPlaceToPutMessage;
    }
}
