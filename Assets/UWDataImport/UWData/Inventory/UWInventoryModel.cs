#nullable enable

using System.Diagnostics.CodeAnalysis;
using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Inventory data model: eleven equipment slots, one per UWArmorItemMap.BodySlot
    /// (helmet/chest/gloves/legs/boots, which get a paperdoll graphic in UWCharacter, plus two
    /// rings and four hand places) plus a backpack with 8 fixed places (like the Backpack0-7
    /// slots from the documented PLAYER.DAT format). Taken over from a savegame via
    /// LoadFromSlots and handed back for saving via GetSavegameEquipment.
    /// </summary>
    public sealed partial class UWInventoryModel
    {
        private readonly Func<DataImport?> _data;

        private readonly Func<UWLevel?> _level;

        /// <param name="data">The game data, asked each time (it can be replaced by loading).</param>
        /// <param name="level">The current level, for resolving container contents.</param>
        public UWInventoryModel(Func<DataImport?> data, Func<UWLevel?> level, UWGameSession session)
        {
            _data = data;
            _level = level;
            _session = session;
        }

        /// <summary>The session whose player carries this.</summary>
        private readonly UWGameSession _session;

        private DataImport? Data => _data();

        private UWLevel? Level => _level();

        public const int BackpackSize = 8;

        /// <summary>Original: an opened container shows its contents in exactly the same
        /// grid as the backpack (see the ContainerInventory panel built by UWHudInventory, placed congruent with
        /// the backpack grid) - this is the visible WINDOW SIZE, not the
        /// capacity: a container can hold more contents (from the original level state), which are then paged through via ContainerScrollOffset.
        /// The real limit is the weight and the item type, see UWContainerCapacity.</summary>
        public const int ContainerSlotCount = 8;

        /// <summary>Why the last attempt to put something into a container failed - read by the
        /// UI to print the matching original message. Fits after a successful attempt.</summary>
        public UWContainerCapacity.ResultEnum LastContainerRejection { get; private set; }
            = UWContainerCapacity.ResultEnum.Fits;

        /// <summary>The container of the last rejection, for the message.</summary>
        public UWObject? LastContainerRejectionContainer { get; private set; }

        /// <summary>Clears the last refusal before a put, so a put that fails without a container's refusal says no old
        /// one (not every drop path resets it).</summary>
        public void ForgetContainerRejection()
        {
            LastContainerRejection = UWContainerCapacity.ResultEnum.Fits;
            LastContainerRejectionContainer = null;
        }

        /// <summary>Type and weight test in one place; remembers the reason for the UI.</summary>
        private bool ContainerAccepts(UWObject container, UWObject item, UWObject? replaced = null)
        {
            UWContainerCapacity.ResultEnum result = Data != null
                ? Data.GameData.ContainerCapacity.Check(container, item, replaced) : UWContainerCapacity.ResultEnum.Fits;

            LastContainerRejection = result;
            LastContainerRejectionContainer = result == UWContainerCapacity.ResultEnum.Fits
                ? null : container;

            return result == UWContainerCapacity.ResultEnum.Fits;
        }

        /// <summary>
        /// Every carried container AROUND receiver must have room for the item as well
        /// (UWContainerCapacity.HasRoomFor; ItemFitsSlot's loop over the open bags for a slot inside
        /// the open bag). A refusal names the receiving container, as the original's
        /// "The ... is too full." does. True when receiver lies in no carried container.
        /// </summary>
        private bool EnclosersHaveRoom(UWObject receiver, UWObject item, UWObject? replaced = null)
        {
            List<UWObject>? around = FindEnclosers(receiver);

            if (around == null || Data == null)
                return true;

            foreach (UWObject outer in around)
            {
                if (Data.GameData.ContainerCapacity.HasRoomFor(outer, item, replaced))
                    continue;

                LastContainerRejection = UWContainerCapacity.ResultEnum.TooHeavy;
                LastContainerRejectionContainer = receiver;

                return false;
            }

            return true;
        }

        /// <summary>How deep the search for the containers around a thing goes - a guard against a
        /// chain running in a circle, as the weight's (UWInventoryWeight).</summary>
        private const int MaxEncloserDepth = 16;

        /// <summary>The carried containers that hold obj, innermost first; null when it lies
        /// in none (in the pack, worn, or not carried). Only resolved contents are searched.</summary>
        private List<UWObject>? FindEnclosers(UWObject obj)
        {
            List<UWObject> path = new List<UWObject>();

            foreach (UWObject? root in Backpack)
            {
                if (FindPath(root, obj, path))
                    return path.Count > 0 ? path : null;
            }

            foreach (UWObject? root in EquipSlots)
            {
                if (FindPath(root, obj, path))
                    return path.Count > 0 ? path : null;
            }

            return null;
        }

        /// <summary>Depth first: true when obj is at or lies inside it; the containers on the
        /// way are added innermost first.</summary>
        private static bool FindPath(UWObject? at, UWObject obj, List<UWObject> path, int depth = 0)
        {
            if (at == null || depth > MaxEncloserDepth)
                return false;

            if (at == obj)
                return true;

            foreach (UWObject child in at.Contents)
            {
                if (FindPath(child, obj, path, depth + 1))
                {
                    path.Add(at);
                    return true;
                }
            }

            return false;
        }

        public UWObject?[] EquipSlots { get; } = new UWObject?[Enum.GetValues(typeof(UWArmorItemMap.BodySlot)).Length];

        public UWObject?[] Backpack { get; } = new UWObject?[BackpackSize];

        /// <summary>
        /// Which hand slot is the combat hand: the right hand for a right-hander, the left hand
        /// for a left-hander. UW.EXE reads the weapon from inventory slot 8 minus bit 0 of player
        /// byte 0x64 (set = right-handed), see UWPlayerFile.IsLeftHanded. See
        /// UWClassicPanelClick.TogglesFight for the usage.
        /// </summary>
        public UWArmorItemMap.BodySlot MainHandSlot
        {
            get { return IsLeftHanded ? UWArmorItemMap.BodySlot.LeftHandSlot : UWArmorItemMap.BodySlot.RightHandSlot; }
        }

        /// <summary>
        /// Handedness of the character, set from the save game or character creation
        /// (UWCharacter.Init); bit 0 of PLAYER.DAT 0x64 (set = right-handed).
        ///
        /// THE STATUS PASS NEEDS IT: PlayerStatusUpdate_ovr133_784 reads the weapon from
        /// inventory slot 8 minus that bit and the SHIELD from slot 7 plus it (labels 7EB and
        /// 887), so the two hands are not interchangeable. Without it the shield's armour and
        /// the weapon skill of the defence would come from the wrong hand.
        /// </summary>
        public bool IsLeftHanded { get; set; }

        /// <summary>
        /// The item that currently "sticks to the pointer" via original dragging (UWItemDrag). It is
        /// removed from its origin place IMMEDIATELY when the drag starts (not just hidden visually),
        /// as in the original: a dragged item is no longer in the backpack/equipped and
        /// therefore has no weight any more. Backpack/EquipSlots are thus the complete truth
        /// during a drag, no special handling in the UI required.
        /// </summary>
        public UWObject? CursorItem { get; private set; }

        /// <summary>Original: the currently opened container (bag/chest/...), no matter whether it
        /// is currently in the backpack or still standing in the world - Contents (see UWObject) is
        /// valid independently of the current location of the container object itself. Null
        /// if none is open. See TryOpenContainer/CloseContainer.</summary>
        public UWObject? OpenContainer { get; private set; }

        /// <summary>Original: index of the first visible container content in the 8-slot window
        /// (see ContainerSlotCount) - 0 right after opening, changeable via ScrollContainer
        /// as long as there are more contents than the window can show.</summary>
        public int ContainerScrollOffset { get; private set; }

        /// <summary>Fires on every actual change (not on failed
        /// attempts) - UWCharacter and the inventory UI hook in here.</summary>
        public event Action? InventoryChanged;

        /// <summary>
        /// True while InventoryChanged is raised for a change after which the original runs NO
        /// status pass (FixPlayerEquips): opening, closing and scrolling a container, and a light
        /// that only burned down a point (UnderworldExhumed BAGS.C, PLAYTIME.C DegradeLights - the
        /// pass comes only when a light goes out). Every other change is one where the original
        /// runs it, and that is where a worn curse strikes (UWCharacter).
        /// </summary>
        public bool IsQuietChange { get; private set; }

        /// <summary>InventoryChanged for a change without a status pass - see IsQuietChange.</summary>
        private void RaiseQuietChange()
        {
            IsQuietChange = true;

            try
            {
                InventoryChanged?.Invoke();
            }
            finally
            {
                IsQuietChange = false;
            }
        }

        /// <summary>
        /// Difference between the load the savegame records and our own sum -
        /// captured once on loading.
        ///
        /// WHY THERE IS ONE: the original never recomputes the load. PLAYER.DAT
        /// 0x4A is a running total - loaded with the save, raised by the weight of whatever goes
        /// into the inventory (the insert routines of overlays 117, 120 and 121), lowered by the
        /// inventory removal, set to 0 only by Armageddon. The weight of one
        /// object (ovr120_DDD) is the mass times the count for a stack below 512, else the mass
        /// plus everything linked below it (ovr117_FD1) - the same sum as
        /// UWCommonObjectProperties.WeighTenthStones.
        /// So whatever changes an object's weight
        /// in place leaves the total behind for good: a wand weighs nothing, its spell object
        /// four tenths, and when an empty wand loses the spell object (MagicChargeUpdate only
        /// unlinks and frees it) the four stay counted - see KeepWeightOf. That is how
        /// Henrietta's original save carries 414 where the objects sum to 404.
        ///
        /// Carried along, the offset makes our display the original's: it matches at the
        /// start and follows every movement, because only our sum changes. Saving writes the
        /// total back (UWSavegameWriter), as the original does.
        /// </summary>
        public int WeightOffsetTenthStones { get; private set; }

        /// <summary>An object leaves the inventory without passing the original's removal - its
        /// weight stays in the running total (see WeightOffsetTenthStones).</summary>
        public void KeepWeightOf(UWObject item)
        {
            if (Data != null)
                WeightOffsetTenthStones += Data.GameData.CommonObjectProperties.WeighTenthStones(item);
        }

        /// <summary>An object changes its weight in place (the bowl that becomes the stew): the
        /// running total keeps the weight it had before.</summary>
        public void KeepWeightChange(int beforeTenthStones, int afterTenthStones)
        {
            WeightOffsetTenthStones += beforeTenthStones - afterTenthStones;
        }

        /// <summary>The carried load in tenth-stones. What hangs at the pointer does not count -
        /// it is no longer in any place.</summary>
        public int GetCarriedTenthStones()
        {
            if (Data == null)
                return 0;

            UWCommonObjectProperties properties = Data.GameData.CommonObjectProperties;

            return properties.WeighTenthStones(Backpack) + properties.WeighTenthStones(EquipSlots) + WeightOffsetTenthStones;
        }

        /// <summary>
        /// Does an item still fit within the carrying capacity - maximum load from the record against
        /// the carried load, the same calculation as the display?
        /// count &gt; 0 weighs only that many pieces of a stack; 0 the whole item including
        /// contents. Without data nothing is refused.
        /// </summary>
        public bool CanCarry(UWObject item, int count = 0)
        {
            if (item == null || Data == null)
                return true;

            UWPlayerFile? player = Data.Session.PlayerState.Record.File;

            if (player == null)
                return true;

            UWCommonObjectProperties properties = Data.GameData.CommonObjectProperties;

            // A CONTAINER FROM THE WORLD weighs with its contents - but those are only resolved on
            // first use. Without this the first pick-up of a full bag counted only the bag, so it could
            // be taken although it was too heavy, and only later tries were refused. The whole tree
            // counts: a full bag in the bag weighs too.
            AdoptFromWorld(item);

            int weight = properties.WeighTenthStones(item);

            if (count > 0 && item.StackCount > count)
            {
                UWCommonObjectProperties.Entry entry;

                weight = properties.TryGet(item.ID, out entry) ? entry.MassTenthStones * count : 0;
            }

            return weight <= player.MaxWeight - GetCarriedTenthStones();
        }

        /// <summary>Counts the loads from a save game - the modern action bar resolves its paths
        /// only after the inventory they point into has come in (UWModernActionBar).</summary>
        public int LoadCount { get; private set; }

        /// <summary>The carried things at the top: the backpack, the equipment, the pointer's (the order of the
        /// chain a level takes them in; their numbers go back to a level in it, UWCarriedSlots.ReturnSlots).</summary>
        public List<UWObject> CarriedRoots()
        {
            List<UWObject> chain = new List<UWObject>();

            foreach (UWObject? item in Backpack)
            {
                if (item != null)
                    chain.Add(item);
            }

            foreach (UWObject? item in EquipSlots)
            {
                if (item != null)
                    chain.Add(item);
            }

            if (CursorItem != null)
                chain.Add(CursorItem);

            return chain;
        }

        /// <summary>
        /// Takes over a loaded save game's equipment and backpack, the hand and the carried weight (the running total at
        /// 0x4A), out of the record's workspace (UWInventoryWorkspace).
        ///
        /// The order of the eleven equipment places in the savegame differs from that of
        /// our paperdoll, hence the mapping table. The two "shoulder" places of the
        /// original are the circular areas next to the head, for us the off hands.
        /// </summary>
        public void LoadFromSlots(bool leftHanded, UWObject?[] equipment, UWObject?[] backpack, int carriedWeight)
        {
            LoadCount++;

            IsLeftHanded = leftHanded;

            for (int slot = 0; slot < s_savegameSlotMap.Length && slot < equipment.Length; slot++)
            {
                UWObject? item = equipment[slot];

                if (item != null)
                    EquipSlots[(int)s_savegameSlotMap[slot]] = item;
            }

            for (int slot = 0; slot < Backpack.Length && slot < backpack.Length; slot++)
                Backpack[slot] = backpack[slot];

            // Capture the reconciliation once, while nothing has been moved yet.
            if (Data != null && carriedWeight > 0)
            {
                WeightOffsetTenthStones = 0;
                WeightOffsetTenthStones = carriedWeight - GetCarriedTenthStones();
            }

            // Without the signal the paperdoll stays empty until something else touches the
            // inventory - UWCharacter only rebuilds it on InventoryChanged.
            InventoryChanged?.Invoke();

            ApplyCarriedLight();
        }

        /// <summary>The running game's inventory steps (IUWInventoryVariant): the first game's
        /// UWArmorItemMap without data.</summary>
        private IUWInventoryVariant? Variant => Data != null
            ? Data.GameData.Profile.Inventory : null;

        /// <summary>Whether the item fits the place (ItemFitsSlot's paperdoll part).</summary>
        public bool Fits(UWObject item, UWArmorItemMap.BodySlot slot)
        {
            return FitsBodySlot(item, slot);
        }

        private bool FitsBodySlot(UWObject item, UWArmorItemMap.BodySlot slot)
        {
            IUWInventoryVariant? variant = Variant;
            DataImport? data = Data;

            // NO SAME-WEAPON TEST HERE: ItemFitsSlot's cont test (uw1 inv/INVPANEL.C:584, the thing already in the hand of
            // the same item) would read as a refusal, but the original swaps two longswords on the weapon hand - the swap
            // takes the held one first, so the test never sees it. Only the stack part stays (the variants).

            return variant != null && data != null
                ? variant.FitsBodySlot(item, slot, MainHandSlot, data.GameData.ObjectClassProperties)
                : UWArmorItemMap.Fits(item, slot);
        }

        private bool PreferredSlot(UWObject item, out UWArmorItemMap.BodySlot slot)
        {
            IUWInventoryVariant? variant = Variant;
            DataImport? data = Data;

            return variant != null && data != null
                ? variant.TryGetPreferredBodySlot(item, data.GameData.ObjectClassProperties, out slot)
                : UWArmorItemMap.TryGetPreferredSlot(item, out slot);
        }

        /// <summary>Is the item in one of the four hand places?</summary>
        public bool IsInHandSlot(UWObject item)
        {
            foreach (UWArmorItemMap.BodySlot slot in s_handSlots)
            {
                if (EquipSlots[(int)slot] == item)
                    return true;
            }

            return false;
        }

        // ------------------------------------------------- Burning down

        /// <summary>
        /// Lets the burning light sources in the four hand places burn down - the original's
        /// UpdateInventoryLightSources_seg028_2985_3B6.
        ///
        /// THE RATE is the light table's first byte, which we call the DURATION (lantern 10,
        /// torch 3, candle 12, taper 0), indexed by the object number AND 0xF - for the four lit
        /// ones that is their own entry. Zero never burns down.
        ///
        /// THE COUNT IS NOT PER LIGHT but the player tick's own counter, 1 to 24 (counter,
        /// UWPlayerVitals.TickInCycle): a point is due when the counter divides by the rate. So a
        /// torch loses eight points per 24 ticks, while the lantern burns at 10 and 20 only and the
        /// candle at 12 and 24 - two each. As in the original, lighting and dousing a light between
        /// deductions keeps it whole.
        ///
        /// ticks is 1 for the player tick. Sleep passes its hours times 180 with counter 0,
        /// which makes 1 + hours * 180 / rate points (Sleep_ovr143_D1F).
        ///
        /// A light whose quality is not above the points due goes out: quality zero, back to the
        /// unlit object (LightBurnedOut switches the number and the picture).
        /// </summary>
        public void BurnTick(int ticks, int counter)
        {
            bool changed = false;
            bool wentOut = false;

            foreach (UWArmorItemMap.BodySlot slot in s_handSlots)
            {
                UWObject? item = EquipSlots[(int)slot];

                if (item == null || !UWObjectMechanics.IsLitLight(item.ID))
                    continue;

                int rate = GetBurnTicks(item.ID);

                if (rate <= 0)
                    continue;

                int points = counter % rate == 0 ? 1 : 0;

                if (ticks > 1)
                    points += ticks / rate;

                if (points == 0)
                    continue;

                changed = true;

                int last = _session.Game.Facts.Objects.BurntOutQuality;

                if (item.Quality - last > points)
                {
                    item.Quality = (ushort)(item.Quality - points);

                    continue;
                }

                item.Quality = (ushort)last;
                wentOut = true;

                LightBurnedOut?.Invoke(item);
            }

            if (!changed)
                return;

            ApplyCarriedLight();

            // Only a light that went out makes the status pass (DegradeLights' result).
            if (wentOut)
                NotifyChanged();
            else
                RaiseQuietChange();
        }

        /// <summary>How many ticks a quality point of this light source lasts. Zero means:
        /// it never burns down.</summary>
        private int GetBurnTicks(int objectId)
        {
            if (Data == null)
                return 0;

            return Data.GameData.ObjectProperties.GetLightDuration(objectId);
        }

        /// <summary>A light source has burned down. Whoever knows the image puts it out -
        /// switching the object number along with the image lives in UWItemDrag.</summary>
        public event System.Action<UWObject>? LightBurnedOut;

        /// <summary>Tells the UI that something in the inventory has changed. For
        /// changes TO the item itself - a doused lantern changes its image without
        /// changing its place, and would otherwise still look lit.</summary>
        public void NotifyChanged()
        {
            InventoryChanged?.Invoke();
        }

        /// <summary>
        /// Clears away everything the player character carries - equipment, backpack, what hangs
        /// at the pointer and an open container. For Armageddon (see UWMiscSpellRules), the
        /// only thing in the game that does this.
        ///
        /// The items are not dropped but cease to exist - exactly as
        /// the reference describes it (playerdat.ClearInventory).
        /// </summary>
        public void ClearAll()
        {
            for (int at = 0; at < EquipSlots.Length; at++)
                EquipSlots[at] = null;

            for (int at = 0; at < Backpack.Length; at++)
                Backpack[at] = null;

            CursorItem = null;
            CloseAllContainers();
            ContainerScrollOffset = 0;

            // Armageddon, the one caller that empties everything, sets the original's running
            // load to 0 - so nothing of the reconciliation may stay behind.
            WeightOffsetTenthStones = 0;

            ApplyCarriedLight();

            InventoryChanged?.Invoke();
        }

        /// <summary>
        /// Sets the carried light from a burning light source at the pointer or in one of the
        /// four hand places, because only there may a burning one lie; without one the light goes out.
        ///
        /// This also takes over a burning light source from the savegame (see
        /// LoadFromSlots): whoever leaves their game with a lit lantern finds it burning
        /// again on loading.
        /// </summary>
        public void ApplyCarriedLight()
        {
            int objectId = FindCarriedLight(out UWArmorItemMap.BodySlot? slot);

            CarriedLightChanged?.Invoke(new CarriedLight(objectId, slot, IsLeftHanded));
        }

        /// <summary>Raised whenever the carried light may have changed, with the burning light source that should shine
        /// (ObjectId 0 for none) and where it lies. The host turns the light on or off and places it.</summary>
        public event Action<CarriedLight>? CarriedLightChanged;

        /// <summary>
        /// THE CARRIED LIGHT AND WHERE IT BURNS (the light shines from the side it is
        /// carried on): the burning light source that gives the carried light (GetCarriedLightObjectId, 0 for none), the
        /// hand place it burns in - null on the pointer and with none - and the character's handedness, for the side of a
        /// light on the pointer (the main hand) and of a light spell (the other hand). Which source counts is the search's
        /// below, not the host's.
        /// </summary>
        public readonly struct CarriedLight
        {
            public readonly int ObjectId;

            public readonly UWArmorItemMap.BodySlot? Slot;

            public readonly bool IsLeftHanded;

            public CarriedLight(int objectId, UWArmorItemMap.BodySlot? slot, bool leftHanded)
            {
                ObjectId = objectId;
                Slot = slot;
                IsLeftHanded = leftHanded;
            }

            /// <summary>On the pointer: a burning light there counts before the hand places.</summary>
            public bool IsOnPointer => ObjectId > 0 && Slot == null;

            /// <summary>In a hand place on the left: the left hand or the left shoulder.</summary>
            public bool IsInLeftPlace => Slot == UWArmorItemMap.BodySlot.LeftHandSlot || Slot == UWArmorItemMap.BodySlot.LeftOffHandSlot;
        }

        /// <summary>
        /// A BURNING LIGHT SOURCE ONLY BURNS IN A HAND PLACE. Put anywhere else in the inventory -
        /// backpack, container, body slot - it goes out and turns back into its unlit number, the
        /// remaining fuel intact, as in the original. On the pointer it keeps burning: a picked-up
        /// burning lantern stays lit.
        ///
        /// It has to go out here, because GetCarriedLightObjectId only looks at the pointer and the
        /// hand places, and BurnTick walks the same places: a lit torch in the backpack would give
        /// no light and would not burn down either, so it would keep forever.
        /// </summary>
        public void ExtinguishOutsideHand(UWObject? item)
        {
            if (item == null || IsInHandSlot(item))
                return;

            DataImport? data = _data();

            if (UWObjectMechanics.Extinguish(item, data != null ? data.GameData.Textures : null))
                ApplyCarriedLight();
        }

        /// <summary>
        /// THE CARRIED LIGHT ANEW AFTER EVERY DROP FROM THE POINTER. The original
        /// recomputes the light in the inventory's routines themselves (FixPlayerEquips in AddToInventory,
        /// AddToOccupiedSlot, SwapItemsInBag; uw1 and uw2 inv/), so the model does it for every caller of both games.
        /// </summary>
        private bool Relight(bool dropped)
        {
            if (dropped)
                ApplyCarriedLight();

            return dropped;
        }

        /// <summary>
        /// Which burning light source gives the carried light: the one at the pointer first - in the
        /// original a picked-up burning lantern stays lit - then the first in a
        /// hand place. 0 if none burns.
        /// </summary>
        public int GetCarriedLightObjectId()
        {
            return FindCarriedLight(out _);
        }

        /// <summary>The search of GetCarriedLightObjectId, with the hand place the light burns in (null on the pointer and
        /// with none). Of equally bright ones the first found counts: the pointer, then the hand places in the original's
        /// order (right shoulder, left shoulder, right hand, left hand).</summary>
        private int FindCarriedLight(out UWArmorItemMap.BodySlot? slot)
        {
            slot = null;

            // THE BRIGHTEST ONE COUNTS, not the first one found: the original walks the four
            // places and keeps the maximum brightness (UW1_asm.asm ovr133_9C9, which then puts it
            // into the upper nibble of player byte 0x63). Taking the first would darken the room when a
            // candle is lit next to a burning lantern.
            UWObjectProperties? properties = Data != null ? Data.GameData.ObjectProperties : null;

            int brightest = 0;
            int brightness = -1;

            if (CursorItem != null && UWObjectMechanics.IsLitLight(CursorItem.ID))
            {
                brightest = CursorItem.ID;
                brightness = properties != null ? properties.GetLightBrightness(CursorItem.ID) : 0;
            }

            foreach (UWArmorItemMap.BodySlot handSlot in s_handSlots)
            {
                UWObject? item = EquipSlots[(int)handSlot];

                if (item == null || !UWObjectMechanics.IsLitLight(item.ID))
                    continue;

                int own = properties != null ? properties.GetLightBrightness(item.ID) : 0;

                // Without the table every burning one is worth the same, and then the first found
                // wins, as it did before.
                if (own > brightness)
                {
                    brightest = item.ID;
                    brightness = own;
                    slot = handSlot;
                }
            }

            return brightest;
        }


        /// <summary>
        /// The equipment in savegame order - the inverse of what
        /// LoadFromSlots distributes on loading. For saving (see
        /// UWSavegameWriter).
        /// </summary>
        public UWObject?[] GetSavegameEquipment()
        {
            UWObject?[] result = new UWObject?[s_savegameSlotMap.Length];

            for (int slot = 0; slot < s_savegameSlotMap.Length; slot++)
                result[slot] = EquipSlots[(int)s_savegameSlotMap[slot]];

            return result;
        }

        /// <summary>Our paperdoll place for the original's slot number (0 helmet ... 4 boots, 5/6
        /// the shoulders, 7/8 the hands, 9/10 the rings), as the slot table in PLAYER.DAT counts.</summary>
        public static UWArmorItemMap.BodySlot FromSavegameSlot(int slot)
        {
            return s_savegameSlotMap[System.Math.Max(0, System.Math.Min(s_savegameSlotMap.Length - 1, slot))];
        }

        /// <summary>From the place in the savegame to our paperdoll place.</summary>
        private static readonly UWArmorItemMap.BodySlot[] s_savegameSlotMap =
        {
            UWArmorItemMap.BodySlot.Helmet,
            UWArmorItemMap.BodySlot.Chest,
            UWArmorItemMap.BodySlot.Gloves,
            UWArmorItemMap.BodySlot.Legs,
            UWArmorItemMap.BodySlot.Boots,
            UWArmorItemMap.BodySlot.RightOffHandSlot,
            UWArmorItemMap.BodySlot.LeftOffHandSlot,
            UWArmorItemMap.BodySlot.RightHandSlot,
            UWArmorItemMap.BodySlot.LeftHandSlot,
            UWArmorItemMap.BodySlot.RightRing,
            UWArmorItemMap.BodySlot.LeftRing
        };

        /// <summary>
        /// Takes part of a stack to the pointer without touching the stack itself -
        /// its count is only reduced.
        ///
        /// This is how the original does it, and there is a visible reason: what hangs at the pointer
        /// weighs nothing. The carried load thus drops immediately on picking up, not only on
        /// dropping.
        ///
        /// For the WHOLE stack this is the wrong way - then it belongs out of its place like any other
        /// item, see BeginDragFrom*.
        /// </summary>
        public bool TakeFromStack(UWObject? source, int count)
        {
            // Only a real stack splits (UWObject.StackCount): a special property is one piece and
            // never comes apart.
            if (source == null || count < 1 || count >= source.StackCount)
                return false;

            CursorItem = source.CloneWithQuantity(count);

            if (CursorItem == null)
                return false;

            // The part taken keeps the stack's number, the rest gets a new one (ovr121_A14).
            _session.CarriedSlots.OnSplit(source, CursorItem);

            source.Quantity = (ushort)(source.Quantity - count);

            InventoryChanged?.Invoke();

            return true;
        }

        /// <summary>
        /// The four equivalent hand places. Only there may a burning light source lie.
        ///
        /// The ORDER matters: right shoulder, left shoulder, right hand, left hand -
        /// this is how the original searches for a free place. The two
        /// shoulders are for us the circular areas next to the head, i.e. the off-hand places.
        /// </summary>
        private static readonly UWArmorItemMap.BodySlot[] s_handSlots =
        {
            UWArmorItemMap.BodySlot.RightOffHandSlot,
            UWArmorItemMap.BodySlot.LeftOffHandSlot,
            UWArmorItemMap.BodySlot.RightHandSlot,
            UWArmorItemMap.BodySlot.LeftHandSlot
        };

        /// <summary>Puts the item into the first free hand place. Returns false if
        /// all four are occupied - then the caller reports "Your hands are full."</summary>
        public bool TryPlaceInFreeHandSlot(UWObject item)
        {
            foreach (UWArmorItemMap.BodySlot slot in s_handSlots)
            {
                if (EquipSlots[(int)slot] != null)
                    continue;

                EquipSlots[(int)slot] = item;

                InventoryChanged?.Invoke();

                return true;
            }

            return false;
        }

        /// <summary>
        /// Takes one piece away from the item - a torch from a stack, for example.
        ///
        /// For a stack the quantity drops, otherwise the item disappears from its
        /// place. The search covers backpack, equipment and open container.
        /// </summary>
        public bool TryConsumeOne(UWObject item)
        {
            if (item == null)
                return false;

            // A quantity field of 512 or more is not a count but a special link (an enchantment, a
            // spell) - UWObject. Counting it down would destroy enchanted armour at the anvil
            // on the paper doll and break its enchantment link.
            if (item.TryTakeOne())
            {
                InventoryChanged?.Invoke();

                return true;
            }

            for (int slot = 0; slot < Backpack.Length; slot++)
            {
                if (Backpack[slot] != item)
                    continue;

                Backpack[slot] = null;

                InventoryChanged?.Invoke();

                return true;
            }

            for (int slot = 0; slot < EquipSlots.Length; slot++)
            {
                if (EquipSlots[slot] != item)
                    continue;

                EquipSlots[slot] = null;

                InventoryChanged?.Invoke();

                return true;
            }

            if (OpenContainer != null && OpenContainer.Contents.Remove(item))
            {
                InventoryChanged?.Invoke();

                return true;
            }

            // Also from a closed bag anywhere in the pack - where FindCarried finds ammunition.
            if (RemoveFromCarriedContents(item))
            {
                InventoryChanged?.Invoke();

                return true;
            }

            return false;
        }

        /// <summary>
        /// The item in that body slot, or null - what the rules need to know about the player's
        /// equipment (UWArmourProtection's status pass).
        ///
        /// THE MODEL IS THE AUTHORITY: the rules take it directly.
        /// </summary>
        public UWObject? GetEquipped(UWArmorItemMap.BodySlot slot)
        {
            return EquipSlots[(int)slot];
        }

        /// <summary>
        /// The first carried item that matches, in the original's order (FindObjectInInventory_ovr120_21C,
        /// with its deepest mode as ammunition uses it): the eleven equipment slots in savegame
        /// order, then the backpack slots, then - slot by slot again - inside every container,
        /// depth first. So an arrow in a bag is found (the original shoots from a bag).
        /// </summary>
        public UWObject? FindCarried(Predicate<UWObject> match)
        {
            foreach (UWArmorItemMap.BodySlot slot in s_savegameSlotMap)
            {
                UWObject? item = EquipSlots[(int)slot];

                if (item != null && match(item))
                    return item;
            }

            foreach (UWObject? item in Backpack)
                if (item != null && match(item))
                    return item;

            foreach (UWArmorItemMap.BodySlot slot in s_savegameSlotMap)
            {
                UWObject? found = FindInContents(EquipSlots[(int)slot], match);

                if (found != null)
                    return found;
            }

            foreach (UWObject? item in Backpack)
            {
                UWObject? found = FindInContents(item, match);

                if (found != null)
                    return found;
            }

            return null;
        }

        /// <summary>The paperdoll slots and the backpack slots of the original's inventory.</summary>
        private const int InventoryTopSlots = 19;

        /// <summary>How deep find_obj follows bags in bags here; the original has no limit.</summary>
        private const int MaxContentsDepth = 8;

        /// <summary>FindObj with how 4 (inv/INVDATA.C) for an object number, as the inventory traps search (UWTrapRules.
        /// InventoryTrapMatches): null when it is not carried. slot is the top slot (0-10 the paperdoll, 11-18 the backpack)
        /// the object lies in or under - what the second game's inventory trap asks ObjWorn about.</summary>
        public UWObject? FindLikeFindObj(int wantedId, out int slot)
        {
            slot = -1;

            UWObject?[] top = new UWObject?[InventoryTopSlots];
            UWObject?[] equipment = GetSavegameEquipment();

            for (int at = 0; at < equipment.Length && at < InventoryTopSlots; at++)
                top[at] = equipment[at];

            for (int at = 0; at < Backpack.Length && equipment.Length + at < InventoryTopSlots; at++)
                top[equipment.Length + at] = Backpack[at];

            for (int topSlot = 0; topSlot < top.Length; topSlot++)
            {
                if (top[topSlot]?.ID == wantedId)
                {
                    slot = topSlot;

                    return top[topSlot];
                }
            }

            for (int topSlot = 0; topSlot < top.Length; topSlot++)
            {
                UWObject? item = top[topSlot];

                if (item == null || item.HasQuantity)
                    continue;

                UWObject? found = FindLinked(item, wantedId, 0);

                if (found != null)
                {
                    slot = topSlot;

                    return found;
                }
            }

            return null;
        }

        /// <summary>find_obj on an object's contents: each in turn, and inside each that carries
        /// no count, depth first.</summary>
        private static UWObject? FindLinked(UWObject owner, int wantedId, int depth)
        {
            if (depth > MaxContentsDepth)
                return null;

            foreach (UWObject item in owner.Contents)
            {
                if (item == null)
                    continue;

                if (item.ID == wantedId)
                    return item;

                if (item.HasQuantity)
                    continue;

                UWObject? found = FindLinked(item, wantedId, depth + 1);

                if (found != null)
                    return found;
            }

            return null;
        }

        private static UWObject? FindInContents(UWObject? container, Predicate<UWObject> match)
        {
            if (container == null || container.HasQuantity)
                return null;

            foreach (UWObject item in container.Contents)
            {
                if (item == null)
                    continue;

                if (match(item))
                    return item;

                UWObject? found = FindInContents(item, match);

                if (found != null)
                    return found;
            }

            return null;
        }

        /// <summary>Takes the item out of whichever carried container holds it, at any depth.</summary>
        private bool RemoveFromCarriedContents(UWObject item)
        {
            foreach (UWObject? carried in EquipSlots)
                if (RemoveFromContents(carried, item))
                    return true;

            foreach (UWObject? carried in Backpack)
                if (RemoveFromContents(carried, item))
                    return true;

            return false;
        }

        private static bool RemoveFromContents(UWObject? container, UWObject item)
        {
            if (container == null || container.HasQuantity)
                return false;

            if (container.Contents.Remove(item))
                return true;

            foreach (UWObject inner in container.Contents)
                if (RemoveFromContents(inner, item))
                    return true;

            return false;
        }

        public bool TryAddToBackpack(UWObject item)
        {
            for (int i = 0; i < Backpack.Length; i++)
            {
                if (Backpack[i] == null)
                {
                    Backpack[i] = item;
                    ExtinguishOutsideHand(item);
                    InventoryChanged?.Invoke();
                    return true;
                }
            }

            return false;
        }

        public void RemoveFromBackpack(int slot)
        {
            if (slot < 0 || slot >= Backpack.Length || Backpack[slot] == null)
                return;

            Backpack[slot] = null;
            InventoryChanged?.Invoke();
        }

        /// <summary>Takes an equipment piece off the paperdoll without attaching it to the
        /// pointer - for everything that is CONSUMED instead of moved (see
        /// UWDragSource.Consume).</summary>
        public void RemoveFromEquip(UWArmorItemMap.BodySlot slot)
        {
            if (EquipSlots[(int)slot] == null)
                return;

            EquipSlots[(int)slot] = null;
            InventoryChanged?.Invoke();
        }

        /// <summary>Takes a piece out of the open container without attaching it to the pointer.
        /// The place is the VISIBLE one, i.e. offset by the scroll offset - exactly as in
        /// BeginDragFromContainer.</summary>
        public void RemoveFromContainer(int slot)
        {
            List<UWObject>? contents = OpenContainer?.Contents;
            int index = ContentIndexOfShown(contents, ContainerScrollOffset + slot);

            if (contents == null || slot < 0 || index < 0 || index >= contents.Count)
                return;

            contents.RemoveAt(index);
            ClampContainerScrollOffset();
            InventoryChanged?.Invoke();
        }

        /// <summary>Starts an original drag from the backpack: the item disappears
        /// IMMEDIATELY from the backpack place and is then in CursorItem (see there).</summary>
        public void BeginDragFromBackpack(int slot)
        {
            if (slot < 0 || slot >= Backpack.Length || Backpack[slot] == null)
                return;

            CursorItem = Backpack[slot];
            Backpack[slot] = null;
            InventoryChanged?.Invoke();
        }

        /// <summary>Starts an original drag from an equipment slot (taking off): the
        /// item disappears IMMEDIATELY from the paperdoll and is then in CursorItem.</summary>
        public void BeginDragFromEquip(UWArmorItemMap.BodySlot slot)
        {
            UWObject? item = EquipSlots[(int)slot];

            if (item == null)
                return;

            CursorItem = item;
            EquipSlots[(int)slot] = null;
            InventoryChanged?.Invoke();
        }

        /// <summary>A thing went into a stack and is gone: the thing, then the stack it went into -
        /// for what points at single pieces (the modern action bar, UWModernActionBar).</summary>
        public event Action<UWObject, UWObject>? ItemMerged;

        /// <summary>
        /// Puts the item from the pointer onto a stack of the same kind (see CanStack).
        ///
        /// The QUALITY is the plain average of the two, rounded down, whatever the counts
        /// (AddToOccupiedSlot: (q1 + q2) >> 1, UnderworldExhumed INVPANEL.C): two torches with 40
        /// and 35 give a stack of two with 37.
        /// </summary>
        public bool TryStackInto(UWObject? target)
        {
            if (CursorItem == null || target == null || !CanStack(CursorItem, target, Data != null ? Data.GameData.CommonObjectProperties : null))
                return false;

            int targetCount = GetCount(target);
            int cursorCount = GetCount(CursorItem);
            int count = targetCount + cursorCount;

            target.Quality = (ushort)((target.Quality + CursorItem.Quality) >> 1);

            // A single piece without the quantity bit becomes a counted stack, as UW.EXE does.
            target.HasQuantity = true;
            target.Quantity = (ushort)count;
            _session.CarriedSlots.OnMerged(CursorItem);
            ItemMerged?.Invoke(CursorItem, target);
            CursorItem = null;

            InventoryChanged?.Invoke();

            return true;
        }

        /// <summary>The missiles, sling stone to arrow (0x10 to 0x12): they stack whatever their
        /// quality (AddTogether).</summary>
        private const int FirstMissileObjectId = 0x10;

        private const int LastMissileObjectId = 0x12;

        /// <summary>
        /// THE QUALITY BAND (AddTogether, UnderworldExhumed INVPANEL.C): two qualities match when
        /// they lie in the same sixteen (quality >> 4), and
        /// a ruined piece (quality 0) only with another ruined one. Differently worn things stay
        /// apart, while two torches with 40 and 35 go together.
        /// </summary>
        private static bool QualitiesMatch(int first, int second)
        {
            return (first >> 4) == (second >> 4) && ((first != 0 && second != 0) || first == second);
        }

        /// <summary>
        /// Whether two items can be stacked, e.g. the thing at the pointer onto an existing stack.
        ///
        /// The two match if they are the same object type, both carry a count (or are a single
        /// piece of a stackable kind), their qualities lie in the same band (QualitiesMatch - not
        /// asked for the missiles) and they stay below 512 together. Enchanted pieces also stay on
        /// their own, otherwise a stack would waste the enchantment, and keys only stack if they
        /// open the same lock.
        /// </summary>
        public bool CanStack(UWObject? first, UWObject second, UWCommonObjectProperties? properties = null)
        {
            if (first == null || second == null)
                return false;

            if (first.ID != second.ID)
                return false;

            // A KIND THAT NEVER STACKS (IUWObjectVariant.NeverStacks: the second game's storage crystals, AddTogether
            // inv/INVPANEL.C:705). Two crystals of Talorus's plot would otherwise merge and average their codes, and the
            // Bliy Skup Chamber would refuse them for good. The drop becomes a swap.
            if (_session.Game.Objects.NeverStacks(first.ID))
                return false;

            bool missile = first.ID >= FirstMissileObjectId && first.ID <= LastMissileObjectId;

            if (!missile && !QualitiesMatch(first.Quality, second.Quality))
                return false;

            // THE KIND MUST BE STACKABLE (COMOBJ.DAT byte 3 bits 6-7 not 1 or 3, AddTogether) - for
            // counted pieces too, not only for a piece without the count.
            UWCommonObjectProperties.Entry kind;

            if (properties != null && properties.TryGet(first.ID, out kind) && !kind.StartsWithQuantity)
                return false;

            // A PIECE WITHOUT THE QUANTITY BIT stacks too if its kind is stackable (COMOBJ.DAT byte 3,
            // bit 6 clear, UWCommonObjectProperties.StartsWithQuantity - the reference checks the same bit
            // in uimanager_inventory) and it counts as one: two lockpicks, one of them without the bit,
            // stack in the original. Without the table only
            // counted pieces stack. A piece without the bit but with a value in the field
            // carries a link there (enchantment, contents) and never stacks.
            if (!IsCountable(first, properties) || !IsCountable(second, properties))
                return false;

            if (first.IsEnchanted || second.IsEnchanted)
                return false;

            // Keys to different locks do not stack, as in the original - the lock ID is stored in the owner
            // field (UWObjectMechanics.GetKeyId). The reference does not check this.
            if (first.GetCategory() == UWObject.ObjectCategoryEnum.KeysLockpickLock
                && UWObjectMechanics.GetKeyId(first) != UWObjectMechanics.GetKeyId(second))
                return false;

            // A special property (an enchantment on the piece itself) never joins a pile, as
            // AddTogether refuses the 0x200 bit on either side (INVPANEL.C). The raw sum of the two fields
            // says the same, since 512 or more cannot stay below 512.
            if (first.HasSpecialProperty || second.HasSpecialProperty)
                return false;

            // The cap is the port's deliberate deviation, see UWObject.MaxStackCount.
            return GetCount(first) + GetCount(second) <= UWObject.MaxStackCount;
        }

        /// <summary>Pieces in an item (UWObject.StackCount: a 0 stays 0, as the field reads).</summary>
        private static int GetCount(UWObject item)
        {
            return item.StackCount;
        }

        /// <summary>Whether an item may take part in a stack - see CanStack.</summary>
        private static bool IsCountable(UWObject item, UWCommonObjectProperties? properties)
        {
            if (item.HasQuantity)
                return true;

            UWCommonObjectProperties.Entry entry;

            return properties != null && item.Contents.Count == 0
                && properties.TryGet(item.ID, out entry) && entry.StartsWithQuantity;
        }

        /// <summary>
        /// Combines two items if there is a rule for it - pole and strong
        /// thread into a fishing pole, three key parts into the Key of Infinity.
        ///
        /// THE RULES ARE IN CMB.DAT (UWObjectCombining). In Underworld 1 there are nine:
        ///
        ///   lit torch + incense               -> burning incense        (torch stays)
        ///   lit torch + corn                  -> popcorn                (torch stays)
        ///   strong thread + pole              -> fishing pole
        ///   any two of the three keys         -> a two-part key
        ///   two-part + third key              -> Key of Infinity
        ///
        /// AS THE ORIGINAL DOES IT (AddToOccupiedSlot, UnderworldExhumed inv/INVPANEL.C, with
        /// ObjsBeCombinable, CombineObjs and RemoveAfterCombine, obj/COMBINE.C):
        ///   - only a rule that uses up at least one of the two counts;
        ///   - neither may be a stack of more than one or hold anything - a handful of corn on a
        ///     lit torch is refused (the caller then swaps them);
        ///   - the result is a NEW object (CreateObj: quality 40, no owner, no flags);
        ///   - a used-up pointer item leaves the result on the pointer; a used-up target makes
        ///     room for it in the target's place when the pointer item stays, and is simply gone
        ///     when the pointer took the result.
        /// </summary>
        public bool TryCombineInto(UWObject? target)
        {
            if (CursorItem == null || target == null || Data == null)
                return false;

            if (!MayCombine(CursorItem) || !MayCombine(target))
                return false;

            int result;
            bool cursorConsumed;
            bool targetConsumed;

            if (!Data.GameData.ObjectCombining.TryCombine(CursorItem.ID, target.ID,
                out result, out cursorConsumed, out targetConsumed)
                || (!cursorConsumed && !targetConsumed))
                return false;

            UWObject? made = Data.GameData.ObjectFactory.CreatePictured(result);

            if (made == null)
                return false;

            if (cursorConsumed)
                CursorItem = made;

            if (targetConsumed)
            {
                if (cursorConsumed)
                    RemoveItem(target);
                else
                    ReplaceCarried(target, made);
            }

            InventoryChanged?.Invoke();

            return true;
        }

        /// <summary>ObjsBeCombinable's test of one side: not a stack of more than one (its raw
        /// link above 1 - a special link too), and nothing held - a container or an item with a
        /// chain.</summary>
        private static bool MayCombine(UWObject item)
        {
            if (item.HasQuantity)
                return item.Quantity <= 1;

            return item.Contents.Count == 0;
        }

        /// <summary>Puts replacement in the place of a carried old - a backpack place, an equipment
        /// slot, or its place in a container's contents.</summary>
        private void ReplaceCarried(UWObject old, UWObject replacement)
        {
            int at = Array.IndexOf(Backpack, old);

            if (at >= 0)
            {
                Backpack[at] = replacement;
                return;
            }

            at = Array.IndexOf(EquipSlots, old);

            if (at >= 0)
            {
                EquipSlots[at] = replacement;
                return;
            }

            foreach (UWObject item in EnumerateAll())
            {
                int inside = item.Contents.IndexOf(old);

                if (inside >= 0)
                {
                    item.Contents[inside] = replacement;
                    return;
                }
            }
        }

        /// <summary>
        /// Drops CursorItem onto a backpack place. A matching combining rule (TryCombineInto) or
        /// stack (TryStackInto) takes precedence. Otherwise, if the place is occupied, they are swapped -
        /// the item lying there moves into CursorItem and the drag seamlessly continues with it
        /// (confirmed against the original), instead of ending the drag. Every backpack place accepts
        /// every item, so this always succeeds as long as anything hangs at the pointer at all.
        /// </summary>
        public bool DropCursorItemInBackpack(int slot)
        {
            return Relight(DropCursorItemInBackpackWithoutRelight(slot));
        }

        private bool DropCursorItemInBackpackWithoutRelight(int slot)
        {
            if (CursorItem == null || slot < 0 || slot >= Backpack.Length)
                return false;

            // Combining rules first - only if none matches is the item stacked or
            // swapped (see TryCombineInto).
            if (TryCombineInto(Backpack[slot]))
                return true;

            // Like onto like makes a stack instead of a swap.
            if (TryStackInto(Backpack[slot]))
                return true;

            UWObject? displaced = Backpack[slot];
            Backpack[slot] = CursorItem;
            CursorItem = displaced;
            ExtinguishOutsideHand(Backpack[slot]);
            InventoryChanged?.Invoke();
            return true;
        }

        /// <summary>How putting a thing down on the page went.</summary>
        public enum PutOutcomeEnum
        {
            Placed,

            /// <summary>A container refused it: the reason is LastContainerRejection
            /// (UWItemMessages.ContainerRejection).</summary>
            Refused,

            /// <summary>No place took it (for the container icon, UWInventoryView.NoPlaceMessage).</summary>
            NoPlace
        }

        /// <summary>
        /// A THING DROPPED ON THE OPEN CONTAINER'S ICON goes ONE LEVEL UP, as closing goes: from a
        /// container opened inside another into that one, taking it like a
        /// drop onto the closed container with the same refusals; from one opened in the pack into
        /// the first free backpack place (DropCursorItemInFirstFreeBackpackSlot -
        /// a full pack refuses it, the thing stays on the pointer). The container stays open,
        /// unlike a click without a thing, which closes it.
        /// </summary>
        public PutOutcomeEnum PutOneLevelUp()
        {
            UWObject? parent = ParentContainer;

            if (parent != null)
                return DropCursorItemIntoContainerItem(parent) ? PutOutcomeEnum.Placed : PutOutcomeEnum.Refused;

            return DropCursorItemInFirstFreeBackpackSlot() ? PutOutcomeEnum.Placed : PutOutcomeEnum.NoPlace;
        }

        /// <summary>
        /// A THING DROPPED ON A BACKPACK PLACE: a container lying there takes it into its contents
        /// instead of being displaced (confirmed by the user) - it need not be open; anything else
        /// is combined, stacked or swapped (DropCursorItemInBackpack, which takes
        /// every thing as long as one hangs on the pointer).
        /// </summary>
        public PutOutcomeEnum DropOnBackpackSlot(int slot)
        {
            UWObject? there = slot >= 0 && slot < Backpack.Length ? Backpack[slot] : null;

            if (there != null && there.GetCategory() == UWObject.ObjectCategoryEnum.Containers)
                return DropCursorItemIntoContainerItem(there) ? PutOutcomeEnum.Placed : PutOutcomeEnum.Refused;

            return DropCursorItemInBackpack(slot) ? PutOutcomeEnum.Placed : PutOutcomeEnum.NoPlace;
        }

        /// <summary>
        /// Original: the container "opened" icon is itself a valid drop target during an original
        /// drag - puts CursorItem into the first free
        /// backpack place (no specific target place as in DropCursorItemInBackpack, hence
        /// also no swap when occupied - if the backpack is full, it simply fails and
        /// the item keeps sticking to the pointer). The container itself stays open, unlike a
        /// simple click without an item at the pointer, which
        /// closes it, see UWItemDrag.ReleasePending.
        /// </summary>
        public bool DropCursorItemInFirstFreeBackpackSlot()
        {
            return Relight(DropCursorItemInFirstFreeBackpackSlotWithoutRelight());
        }

        private bool DropCursorItemInFirstFreeBackpackSlotWithoutRelight()
        {
            if (CursorItem == null)
                return false;

            // A FREE PACK PLACE FIRST, even when the item would join a stack: ItemFitsSlot refuses
            // the open bag's own slot at once when no pack place is free ("There is no place to
            // put that.", the caller's), and only then PutObjectInBag looks for a matching object
            // (UnderworldExhumed inv/INVPANEL.C, inv/BAGS.C).
            int freeSlot = Array.IndexOf(Backpack, null);

            if (freeSlot < 0)
                return false;

            // A MATCHING STACK TAKES IT (same object, same quality - CanStack), as the original
            // does - anywhere in the player's own list, the paperdoll and the hands as well as the pack
            // (PutObjectInBag walks the player's whole top-level chain; ours the pack first).
            // A place of its own only when none matches.
            foreach (UWObject? inPack in Backpack)
            {
                if (inPack != null && TryStackInto(inPack))
                    return true;
            }

            foreach (UWObject? worn in EquipSlots)
            {
                if (worn != null && TryStackInto(worn))
                    return true;
            }

            Backpack[freeSlot] = CursorItem;
            CursorItem = null;
            ExtinguishOutsideHand(Backpack[freeSlot]);
            InventoryChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Drops CursorItem into an equipment slot. A container there takes it, like onto like is
        /// stacked (TryStackInto), a combining rule applies (TryCombineInto);
        /// otherwise only if the item type actually fits this slot
        /// per UWArmorItemMap (otherwise false, no change, the item
        /// keeps sticking to the pointer). If the slot is occupied, it is swapped as with the backpack instead of
        /// ending the drag.
        /// </summary>
        /// <param name="intoContainerThere">A container in the slot takes the item (the drop); false
        /// for putting a piece ON (the modern equip action), which swaps with the container.</param>
        public bool DropCursorItemInEquip(UWArmorItemMap.BodySlot slot, bool intoContainerThere = true)
        {
            return Relight(DropCursorItemInEquipWithoutRelight(slot, intoContainerThere));
        }

        private bool DropCursorItemInEquipWithoutRelight(UWArmorItemMap.BodySlot slot, bool intoContainerThere = true)
        {
            LastContainerRejection = UWContainerCapacity.ResultEnum.Fits;
            LastContainerRejectionContainer = null;

            UWObject? there = EquipSlots[(int)slot];

            // AS AddToOccupiedSlot (UnderworldExhumed inv/INVPANEL.C): a CONTAINER
            // in the slot takes the item (PutObjectInBag), in a hand or on a shoulder as in the
            // pack - the rune bag learns a stone (PutIntoRuneBag), and any other bag takes the item as well.
            if (intoContainerThere && CursorItem != null && there != null
                && there.GetCategory() == UWObject.ObjectCategoryEnum.Containers)
                return DropCursorItemIntoContainerItem(there);

            if (TryStackInto(there))
                return true;

            // Then the combining, before any swap - the lit torch in a shoulder or hand slot takes
            // the incense or the corn there, as in the pack and in bags.
            if (intoContainerThere && there != null && TryCombineInto(there))
                return true;

            if (CursorItem == null || !FitsBodySlot(CursorItem, slot))
                return false;

            UWObject? displaced = EquipSlots[(int)slot];
            EquipSlots[(int)slot] = CursorItem;
            CursorItem = displaced;
            ExtinguishOutsideHand(EquipSlots[(int)slot]);
            InventoryChanged?.Invoke();
            return true;
        }

        /// <summary>Everything the character carries: backpack, equipment, and what lies in containers,
        /// as far as their contents are already resolved - for the conversation functions.
        /// </summary>
        public IEnumerable<UWObject> EnumerateAll()
        {
            foreach (UWObject? item in Backpack)
            {
                foreach (UWObject inner in EnumerateWithContents(item))
                    yield return inner;
            }

            foreach (UWObject? item in EquipSlots)
            {
                foreach (UWObject inner in EnumerateWithContents(item))
                    yield return inner;
            }
        }

        private static IEnumerable<UWObject> EnumerateWithContents(UWObject? item)
        {
            if (item == null)
                yield break;

            yield return item;

            foreach (UWObject child in item.Contents)
            {
                foreach (UWObject inner in EnumerateWithContents(child))
                    yield return inner;
            }
        }

        /// <summary>Takes a thing out of the inventory wherever it lies - backpack, equipment
        /// or container. For give_ptr_npc (see UWConversationInventoryFunctions).</summary>
        public bool RemoveItem(UWObject item)
        {
            for (int slot = 0; slot < Backpack.Length; slot++)
            {
                if (Backpack[slot] == item)
                {
                    Backpack[slot] = null;
                    InventoryChanged?.Invoke();
                    return true;
                }
            }

            for (int slot = 0; slot < EquipSlots.Length; slot++)
            {
                if (EquipSlots[slot] == item)
                {
                    EquipSlots[slot] = null;
                    InventoryChanged?.Invoke();
                    return true;
                }
            }

            foreach (UWObject container in EnumerateAll())
            {
                if (container.Contents.Remove(item))
                {
                    InventoryChanged?.Invoke();
                    return true;
                }
            }

            return false;
        }

        /// <summary>Attaches a thing to the pointer that comes from elsewhere - from the trade area
        /// of a conversation (see UWConversationInventoryFunctions). The caller has already taken it
        /// out of there.</summary>
        public void BeginDragFromExternal(UWObject? item)
        {
            if (item == null || CursorItem != null)
                return;

            AdoptFromWorld(item);

            CursorItem = item;
            InventoryChanged?.Invoke();
        }

        /// <summary>Takes the thing off the pointer and returns it - for the trade area. Null
        /// if nothing hangs there.</summary>
        public UWObject? TakeCursorItem()
        {
            UWObject? item = CursorItem;

            CursorItem = null;

            if (item != null)
                InventoryChanged?.Invoke();

            return item;
        }

        /// <summary>A thing picked up from the world goes straight to the pointer. The host removes it
        /// from the world and then calls NotifyChanged.</summary>
        public void PickUpToCursor(UWObject item)
        {
            if (item == null)
                return;

            AdoptFromWorld(item);

            CursorItem = item;
        }

        /// <summary>
        /// A THING FROM THE WORLD (or a partner's inventory) BECOMES THE PLAYER'S: the triggers in it take their targets
        /// along while the current level's list is the one their links name (UWObject.ResolveContentsDeep). The inventory
        /// then holds no link into a level any more.
        /// </summary>
        private void AdoptFromWorld(UWObject item)
        {
            UWLevel? level = Level;

            if (level != null)
                item.ResolveContentsDeep(level.Masterlist);
        }

        /// <summary>The host has placed the pointer item in the world: it leaves the pointer.</summary>
        public void ReleaseCursorItem()
        {
            if (CursorItem == null)
                return;

            CursorItem = null;
            InventoryChanged?.Invoke();
        }

        /// <summary>
        /// Equips an item on a specific slot, regardless of where it comes from.
        /// Only checks whether item and slot match per UWArmorItemMap - does NOT care
        /// where an already equipped item goes (see displaced) or whether the
        /// new item has to be removed from the backpack - the respective caller does that
        /// (see TryAutoEquip for the usual backpack case).
        /// </summary>
        public bool TryEquip(UWObject item, UWArmorItemMap.BodySlot slot, out UWObject? displaced)
        {
            displaced = null;

            if (!FitsBodySlot(item, slot))
                return false;

            displaced = EquipSlots[(int)slot];
            EquipSlots[(int)slot] = item;
            InventoryChanged?.Invoke();

            return true;
        }

        /// <summary>
        /// Equip via click/auto: finds the matching slot itself, swaps any
        /// already equipped item into the same backpack place (keeps the UI's slot indices
        /// stable), or puts it into the first free backpack place if the item did not come from the backpack.
        /// </summary>
        public bool TryAutoEquip(UWObject item)
        {
            if (!PreferredSlot(item, out UWArmorItemMap.BodySlot slot))
                return false;

            int backpackIndex = Array.IndexOf(Backpack, item);

            // An item from outside the backpack would push the equipped one into the backpack; with
            // a full backpack that item would be lost. Refuse instead. No caller today: the modern
            // bags equip through the pointer (UWModernBagDrag.Equip). The original controls swap the
            // equipped item onto the pointer (DropCursorItemInEquip).
            if (backpackIndex < 0 && EquipSlots[(int)slot] != null && Array.IndexOf(Backpack, null) < 0)
                return false;

            if (!TryEquip(item, slot, out UWObject? displaced))
                return false;

            if (backpackIndex >= 0)
                Backpack[backpackIndex] = displaced;
            else if (displaced != null)
                TryAddToBackpack(displaced);

            InventoryChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// THE MODERN SCHEME'S PUT-AWAY (with the backpack full, picking up and taking off must still
        /// work: the bags are to be filled where possible). The thing
        /// at the pointer goes onto a matching stack in the backpack or in a carried container, else
        /// onto a free backpack place, else into the first carried container that takes it (weight
        /// and type, see UWContainerCapacity), in carrying order, the bags around it asked as well
        /// (issue 13). The rune bag is left out: it learns a stone only when one is put in on purpose.
        /// False if nothing takes it - the thing stays at the pointer.
        /// </summary>
        public bool DropCursorItemAnywhere()
        {
            return Relight(DropCursorItemAnywhereWithoutRelight());
        }

        private bool DropCursorItemAnywhereWithoutRelight()
        {
            if (CursorItem == null)
                return false;

            UWCommonObjectProperties? properties = Data != null ? Data.GameData.CommonObjectProperties : null;

            foreach (UWObject? inPack in Backpack)
            {
                if (inPack != null && TryStackInto(inPack))
                    return true;
            }

            List<UWObject> containers = GetCarriedContainers();

            foreach (UWObject container in containers)
            {
                foreach (UWObject inside in container.Contents)
                {
                    if (!CanStack(CursorItem, inside, properties))
                        continue;

                    if (DropCursorItemIntoContainerItem(container, true))
                        return true;

                    break;
                }
            }

            if (DropCursorItemInFirstFreeBackpackSlot())
                return true;

            foreach (UWObject container in containers)
            {
                if (ContainerAccepts(container, CursorItem) && DropCursorItemIntoContainerItem(container, true))
                    return true;
            }

            LastContainerRejection = UWContainerCapacity.ResultEnum.Fits;
            LastContainerRejectionContainer = null;

            return false;
        }

        /// <summary>DropCursorItemAnywhere for a thing that is not at the pointer yet - picked up
        /// from the world. It passes the pointer the way PickUpToCursor does (its chain comes
        /// along); if nothing takes it, the pointer is empty again and false comes back.</summary>
        public bool TryStoreAnywhere(UWObject item)
        {
            if (CursorItem != null)
                return false;

            PickUpToCursor(item);

            if (DropCursorItemAnywhere())
                return true;

            CursorItem = null;

            return false;
        }

        /// <summary>Where GiveToPlayer put the thing.</summary>
        public enum GiveOutcome
        {
            /// <summary>On the pointer, as the original's place_new puts it.</summary>
            Hand,

            /// <summary>In the backpack or a carried bag.</summary>
            Stored,

            /// <summary>Nowhere: the host lays it at the player's feet.</summary>
            Floor
        }

        /// <summary>
        /// A THING THE GAME HANDS THE PLAYER - the fish, the Cup of Wonder, the silver seed, the
        /// Key of Truth. The original puts each on the cursor with place_new (UnderworldExhumed
        /// USEITEMS.C; go_fish in WORLDEV.C, play_cup_tune in SOUND.C, the tree in UseObj,
        /// mantra_advance in SKILLS.C) and knows no other place: with the cursor
        /// occupied place_new returns null, the shrine and the cup then give nothing and can be
        /// tried again, while the fish and the seed are written through a null pointer. In the
        /// original that case hardly arises, since a click with a held object is a use of that
        /// object, not a talk or a use of the pole.
        ///
        /// Ours can hold something while these happen, so one rule serves all four: the pointer when it is
        /// free, else the backpack, else the floor at the player's feet - the thing is never
        /// refused and never lost. preferBags puts it away first, as the modern scheme does
        /// with what it picks up (the seed would stay on the pointer there); only
        /// without room does it go onto the pointer. Weight is not asked here: go_fish checks
        /// it before the catch (UWFishingRules), the others never do.
        /// </summary>
        public GiveOutcome GiveToPlayer(UWObject item, bool preferBags)
        {
            if (item == null)
                return GiveOutcome.Floor;

            AdoptFromWorld(item);

            if (preferBags && TryStoreAnywhere(item))
                return GiveOutcome.Stored;

            if (CursorItem == null)
            {
                BeginDragFromExternal(item);

                return GiveOutcome.Hand;
            }

            if (TryAddToBackpack(item))
                return GiveOutcome.Stored;

            return GiveOutcome.Floor;
        }

        /// <summary>TryUnequip for the modern scheme: the piece goes wherever DropCursorItemAnywhere
        /// finds room, not only into the backpack.</summary>
        public bool TryUnequipAnywhere(UWArmorItemMap.BodySlot slot)
        {
            UWObject? item = EquipSlots[(int)slot];

            if (item == null || CursorItem != null)
                return false;

            EquipSlots[(int)slot] = null;
            CursorItem = item;

            if (DropCursorItemAnywhere())
                return true;

            CursorItem = null;
            EquipSlots[(int)slot] = item;

            return false;
        }

        /// <summary>Every carried container but the rune bag, in carrying
        /// order (EnumerateAll): the backpack depth first, then the equipment.</summary>
        private List<UWObject> GetCarriedContainers()
        {
            List<UWObject> containers = new List<UWObject>();

            foreach (UWObject item in EnumerateAll())
            {
                if (item.GetCategory() == UWObject.ObjectCategoryEnum.Containers
                    && item.ID != UWObjectMechanics.RuneBagId)
                    containers.Add(item);
            }

            return containers;
        }

        /// <summary>Puts an equipped item back into the backpack. Fails (the item
        /// stays equipped) if the backpack is full.</summary>
        public bool TryUnequip(UWArmorItemMap.BodySlot slot)
        {
            UWObject? item = EquipSlots[(int)slot];

            if (item == null || !TryAddToBackpack(item))
                return false;

            EquipSlots[(int)slot] = null;
            InventoryChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Opens a container (original: click on a Containers item in the backpack, or
        /// right-click use on a container in the world, see UWSessionUse).
        /// If the same container is already open, it is closed instead (toggle). Only fails if the
        /// item is not a container.
        /// </summary>
        public bool TryOpenContainer(UWObject container)
        {
            if (container == null || container.GetCategory() != UWObject.ObjectCategoryEnum.Containers)
                return false;

            if (OpenContainer == container)
            {
                CloseContainer();
                return true;
            }

            // A CONTAINER INSIDE A CONTAINER keeps the one it was opened from, so that closing
            // goes back one level instead of all the way out, as in the original.
            // Opening one that is already somewhere in the path - stepping back by
            // hand - cuts the path there rather than stacking it up again.
            int inPath = _containerPath.IndexOf(container);

            if (inPath >= 0)
                _containerPath.RemoveRange(inPath, _containerPath.Count - inPath);
            else if (OpenContainer != null && OpenContainer.Contents.Contains(container))
                _containerPath.Add(OpenContainer);
            else
                _containerPath.Clear();

            OpenContainer = container;
            ContainerScrollOffset = 0;
            RaiseQuietChange();
            return true;
        }

        /// <summary>The containers this one was opened from, outermost first - see
        /// TryOpenContainer.</summary>
        private readonly List<UWObject> _containerPath = new List<UWObject>();

        /// <summary>
        /// Whether a container is open: the open one or one it was opened from. The original turns
        /// every bag of its open chain into the open item (OpenTheBag/MakeBagClose, UnderworldExhumed
        /// BAGS.C: even minor class to odd), so such a bag on the paperdoll shows its open picture.
        /// </summary>
        public bool IsContainerOpen(UWObject? container)
        {
            return container != null && (container == OpenContainer || _containerPath.Contains(container));
        }

        /// <summary>The container the open one was opened from, or null when it was opened from
        /// the pack - where closing goes back to, and where an item dropped on the container
        /// icon goes (see UWItemDrag).</summary>
        public UWObject? ParentContainer
        {
            get { return _containerPath.Count > 0 ? _containerPath[_containerPath.Count - 1] : null; }
        }

        /// <summary>Closes the open container: back into the one it was opened from, or into the
        /// backpack when there is none.</summary>
        public void CloseContainer()
        {
            if (OpenContainer == null)
                return;

            if (_containerPath.Count > 0)
            {
                OpenContainer = _containerPath[_containerPath.Count - 1];
                _containerPath.RemoveAt(_containerPath.Count - 1);
            }
            else
            {
                OpenContainer = null;
            }

            ContainerScrollOffset = 0;
            RaiseQuietChange();
        }

        /// <summary>Out of every container at once - for a level change or a new game.</summary>
        public void CloseAllContainers()
        {
            _containerPath.Clear();

            if (OpenContainer == null)
                return;

            OpenContainer = null;
            ContainerScrollOffset = 0;
            RaiseQuietChange();
        }

        /// <summary>
        /// Original: dropping CursorItem directly onto a container item (backpack place)
        /// puts it into its contents instead of displacing the container itself (confirmed by the
        /// user) - the container does not need to be open/have been opened for this.
        /// Fails if nothing hangs at the pointer, the target is not a
        /// container, or the container does not take the item
        /// (UWContainerCapacity, see LastContainerRejection).
        /// </summary>
        /// <param name="checkEnclosers">The containers around container must have room too -
        /// a drop into a slot of an open container (see EnclosersHaveRoom).</param>
        public bool DropCursorItemIntoContainerItem(UWObject container, bool checkEnclosers = false)
        {
            return Relight(DropCursorItemIntoContainerItemWithoutRelight(container, checkEnclosers));
        }

        private bool DropCursorItemIntoContainerItemWithoutRelight(UWObject container, bool checkEnclosers = false)
        {
            if (CursorItem == null || container == null
                || container.GetCategory() != UWObject.ObjectCategoryEnum.Containers)
                return false;

            // THE RUNE BAG KEEPS NO OBJECTS: a stone becomes its rune (UWPlayerFile.
            // TryLearnRuneStone) and is gone.
            if (container.ID == UWObjectMechanics.RuneBagId)
                return PutIntoRuneBag(container);

            if (checkEnclosers && !EnclosersHaveRoom(container, CursorItem))
                return false;

            if (!ContainerAccepts(container, CursorItem))
                return false;

            // Dropped onto a closed container, the item is stacked automatically if something
            // matching lies inside, as in the original.
            foreach (UWObject inside in container.Contents)
            {
                if (TryStackInto(inside))
                    return true;
            }

            container.Contents.Add(CursorItem);
            CursorItem = null;
            ExtinguishOutsideHand(container.Contents[container.Contents.Count - 1]);
            InventoryChanged?.Invoke();
            return true;
        }

        /// <summary>A runestone put into the rune bag was learned (the second game's rune page shows it).</summary>
        public event Action? RuneStoneLearned;

        /// <summary>The stone at the pointer goes into the rune bag: learned and gone, or refused
        /// with the rune bag's own message for anything that is not a rune stone. THE ORIGINAL
        /// ASKS EVERY INVENTORY SLOT for the bag - pack, hands, shoulders and the slots of an open
        /// container alike -, so all three drops lead
        /// here: DropCursorItemIntoContainerItem, DropCursorItemInEquip, DropCursorItemInContainer.
        /// </summary>
        private bool PutIntoRuneBag(UWObject bag)
        {
            UWPlayerFile? player = Data != null ? Data.Session.PlayerState.Record.File : null;

            if (player == null || CursorItem == null || !player.TryLearnRuneStone(CursorItem.ID))
            {
                LastContainerRejection = UWContainerCapacity.ResultEnum.RunesOnly;
                LastContainerRejectionContainer = bag;

                return false;
            }

            LastContainerRejection = UWContainerCapacity.ResultEnum.Fits;
            LastContainerRejectionContainer = null;
            CursorItem = null;
            RuneStoneLearned?.Invoke();
            InventoryChanged?.Invoke();

            return true;
        }

        /// <summary>For UWGameUI/UWItemDrag: the item at a specific visible place in the
        /// currently open container (see OpenContainer), taking
        /// ContainerScrollOffset into account - or null if nothing lies there (yet).</summary>
        public UWObject? GetContainerItem(int slot)
        {
            List<UWObject>? contents = OpenContainer?.Contents;
            int index = ContentIndexOfShown(contents, ContainerScrollOffset + slot);

            if (contents == null || slot < 0 || index < 0 || index >= contents.Count)
                return null;

            return contents[index];
        }

        /// <summary>Starts an original drag from the open container: the item
        /// disappears IMMEDIATELY from its Contents list and is then in CursorItem - exactly
        /// the same behaviour as with backpack/equipment/world, no exception (confirmed by the
        /// user). The list is compact (no gaps) - unlike the backpack, following
        /// places move up one position on removal (hence, after
        /// removal, clamp the scroll offset back if the window end then
        /// lies beyond it).</summary>
        public void BeginDragFromContainer(int slot)
        {
            List<UWObject>? contents = OpenContainer?.Contents;
            int index = ContentIndexOfShown(contents, ContainerScrollOffset + slot);

            if (contents == null || slot < 0 || index < 0 || index >= contents.Count)
                return;

            CursorItem = contents[index];
            contents.RemoveAt(index);
            ClampContainerScrollOffset();
            InventoryChanged?.Invoke();
        }

        /// <summary>
        /// Puts the thing at the pointer back INTO a container's contents at a place, shifting the
        /// things behind it on - for returning it where it was taken from (UWModernBags). Not a
        /// drop onto that place: the contents are compact, so after the take the neighbour sits
        /// there, and a drop would swap with it (equipping a weapon from a bag would leave the
        /// thing to its right on the pointer). Capacity is checked as for any drop.
        /// </summary>
        public bool InsertCursorItemInContainer(UWObject container, int index)
        {
            if (CursorItem == null || container == null
                || container.GetCategory() != UWObject.ObjectCategoryEnum.Containers)
                return false;

            List<UWObject> contents = container.Contents;

            if (!ContainerAccepts(container, CursorItem))
                return false;

            int clampedIndex = Math.Max(0, Math.Min(index, contents.Count));

            contents.Insert(clampedIndex, CursorItem);
            CursorItem = null;
            ExtinguishOutsideHand(contents[clampedIndex]);
            InventoryChanged?.Invoke();
            return true;
        }

        /// <summary>BeginDragFromContainer for ANY carried container (see DropCursorItemInContainerAt):
        /// the item at index of its compact contents leaves for the pointer.</summary>
        public void BeginDragFromContainerItem(UWObject container, int index)
        {
            List<UWObject>? contents = container.Contents;

            if (CursorItem != null || index < 0 || index >= contents.Count)
                return;

            CursorItem = contents[index];
            contents.RemoveAt(index);

            if (container == OpenContainer)
                ClampContainerScrollOffset();

            InventoryChanged?.Invoke();
        }

        /// <summary>
        /// Drops CursorItem at a visible place in the open container (taking
        /// ContainerScrollOffset into account) - if the click hits an already
        /// occupied place, it is combined, stacked or swapped (as with the backpack); if it hits a free place
        /// (even in the middle of the current page, if it is not quite full), it is appended to the end
        /// of the list. Type and weight are checked first (UWContainerCapacity) - combining is
        /// exempt from it, because it produces no additional object.
        /// </summary>
        public bool DropCursorItemInContainer(int slot)
        {
            return Relight(DropCursorItemInContainerWithoutRelight(slot));
        }

        private bool DropCursorItemInContainerWithoutRelight(int slot)
        {
            if (OpenContainer == null || slot < 0 || slot >= ContainerSlotCount)
                return false;

            return DropCursorItemInContainerAt(OpenContainer, ContentIndexOfShown(OpenContainer.Contents, ContainerScrollOffset + slot));
        }

        /// <summary>
        /// DropCursorItemInContainer for ANY carried container, not only the open one - the modern
        /// scheme's bags show several at once (UWModernBags). index counts in the compact
        /// contents list; at or past its end the item is appended.
        /// </summary>
        public bool DropCursorItemInContainerAt(UWObject container, int index)
        {
            return Relight(DropCursorItemInContainerAtWithoutRelight(container, index));
        }

        private bool DropCursorItemInContainerAtWithoutRelight(UWObject container, int index)
        {
            if (CursorItem == null || index < 0
                || container.GetCategory() != UWObject.ObjectCategoryEnum.Containers)
                return false;

            List<UWObject> contents = container.Contents;
            int dropIndex = index;

            // A CONTAINER LYING IN THIS ONE takes the item, as one in the backpack does
            // (DropCursorItemIntoContainerItem) - the rune bag learns a stone there too, as in the
            // original. Every other container goes through the same drop and takes the item when it
            // accepts it, so the ingredients go into the bowl lying in a sack.
            if (dropIndex < contents.Count && contents[dropIndex] != null
                && contents[dropIndex].GetCategory() == UWObject.ObjectCategoryEnum.Containers)
                return DropCursorItemIntoContainerItem(contents[dropIndex], true);

            if (dropIndex < contents.Count)
            {
                // Combining works in the container window just as in the backpack. It turns two
                // objects into one and never makes the contents heavier, so it goes before the
                // capacity test.
                if (TryCombineInto(contents[dropIndex]))
                    return true;

                // A SWAP takes the item lying there out again, so its weight does not count -
                // but stacking leaves it inside, so there it does.
                bool stacks = CanStack(CursorItem, contents[dropIndex],
                    Data != null ? Data.GameData.CommonObjectProperties : null);

                // The containers around this one need room as well (ItemFitsSlot).
                if (!EnclosersHaveRoom(container, CursorItem, stacks ? null : contents[dropIndex]))
                    return false;

                if (!ContainerAccepts(container, CursorItem, stacks ? null : contents[dropIndex]))
                    return false;

                if (TryStackInto(contents[dropIndex]))
                    return true;

                UWObject displaced = contents[dropIndex];
                contents[dropIndex] = CursorItem;
                CursorItem = displaced;
            }
            else
            {
                if (!EnclosersHaveRoom(container, CursorItem) || !ContainerAccepts(container, CursorItem))
                    return false;

                contents.Add(CursorItem);
                CursorItem = null;
            }

            ExtinguishOutsideHand(contents[dropIndex >= 0 && dropIndex < contents.Count ? dropIndex : contents.Count - 1]);
            InventoryChanged?.Invoke();
            return true;
        }

        /// <summary>For the DownArrow (decreases ContainerScrollOffset, see
        /// UWItemDrag/ScrollContainer) - named after the direction of the offset, not after the
        /// arrow itself, to avoid exactly the confusion caused by the properties originally
        /// named "CanScrollContainerUp/Down" (the UpArrow
        /// INCREASES the offset, see ScrollContainer - so "Up" referred to neither of the two
        /// here).</summary>
        public bool CanDecreaseContainerScrollOffset => ContainerScrollOffset > 0;

        /// <summary>For the UpArrow (increases ContainerScrollOffset). Original special case (confirmed by
        /// the user): if the currently visible contents fill the window EXACTLY (e.g.
        /// exactly 8 items with ContainerSlotCount=8), you can still scroll one more
        /// time - the result is then a completely empty row. Hence "&lt;=" instead of "&lt;":
        /// on an exact match (offset+ContainerSlotCount==count) the arrow stays active for
        /// ONE more step, only after that (no content left, not even partially)
        /// does it disappear.</summary>
        public bool CanIncreaseContainerScrollOffset
        {
            get
            {
                List<UWObject>? contents = OpenContainer?.Contents;
                return contents != null && ContainerScrollOffset + ContainerSlotCount <= ShownCount(contents);
            }
        }

        /// <summary>Original: the scroll arrows on the container panel (BUTTONS.GR 27/28, see
        /// UWGameUI.Init) page the 8-slot window by delta places - clamped to the
        /// valid range, so an attempt beyond the end/start simply has no
        /// effect instead of being an error.</summary>
        public void ScrollContainer(int delta)
        {
            if (OpenContainer == null)
                return;

            int oldOffset = ContainerScrollOffset;
            ContainerScrollOffset += delta;
            ClampContainerScrollOffset();

            if (ContainerScrollOffset != oldOffset)
                RaiseQuietChange();
        }

        /// <summary>
        /// Only a safety net against negative/far out-of-range values - the
        /// actual limit of how far scrolling can go is already enforced by
        /// CanIncreaseContainerScrollOffset (the UpArrow disappears as soon as no new
        /// content would become visible). Hence deliberately clamped GENEROUSLY (last valid
        /// item index, not "count minus window size") - with the tighter formula a
        /// single row step (see ScrollContainer) would wrongly be cut off early and a
        /// partially empty last window (confirmed by the user, see ScrollContainer) would
        /// not be reachable at all.
        /// </summary>
        private void ClampContainerScrollOffset()
        {
            List<UWObject>? contents = OpenContainer?.Contents;
            int maxOffset = contents == null ? 0 : Math.Max(0, ShownCount(contents) - 1);
            ContainerScrollOffset = Math.Max(0, Math.Min(maxOffset, ContainerScrollOffset));
        }

        /// <summary>
        /// AN OPEN CONTAINER SHOWS NO INVISIBLE THING (FixOpenBag and OpenTheBag, inv/BAGS.C of both games, skip
        /// OBJ_INVIS): the box Felix gives on the second game's level 14, enchanted
        /// with Create Food, would show its spell object as "SPEL" - an enchanted container keeps its spell in its contents,
        /// invisible. The places count the shown things only: this is where the shown-th shown thing lies in the
        /// contents, or the contents' end when there are fewer (a drop there appends).
        /// </summary>
        public static int ContentIndexOfShown(List<UWObject>? contents, int shown)
        {
            if (shown < 0)
                return -1;

            // Contents not loaded yet: the place as it is (DropCursorItemInContainerAt loads them).
            if (contents == null)
                return shown;

            int shownCount = 0;

            for (int at = 0; at < contents.Count; at++)
            {
                if (contents[at] != null && contents[at].IsHidden)
                    continue;

                if (shownCount == shown)
                    return at;

                shownCount++;
            }

            return contents.Count;
        }

        /// <summary>How many things of the contents are shown (ContentIndexOfShown).</summary>
        public static int ShownCount(List<UWObject> contents)
        {
            int shown = 0;

            foreach (UWObject item in contents)
            {
                if (item == null || !item.IsHidden)
                    shown++;
            }

            return shown;
        }
    }
}
