#nullable enable

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace UWDataImport.UWData
{
    public class UWObject
    {
        public enum ObjectCategoryEnum
        {
            Unknown = -1,
            WeaponsAndMissiles,
            ArmorAndClothing,
            Monsters,
            Containers,
            LightSources,
            Wands,
            Treasure,
            Comestibles,
            SceneryAndJunk,
            RunesAndKeyOfInfinityParts,
            KeysLockpickLock,
            QuestItems,
            InventoryItemsMiscStuff,
            BooksAndScrolls,
            Doors,
            Furniture,
            PillarSomeDecalsForceFieldSpecialTmapObj,
            Switches,
            Traps,
            Triggers,
            ExplosionsSplatsFountainSilverTreeMovingThings
        }

        public enum Headings
        {
            South,
            SouthWest,
            West,
            NorthWest,
            North,
            NorthEast,
            East,
            SouthEast
        }

        public ushort ID;

        public ushort Link;

        public ushort Quality;

        public ushort Owner;

        public ushort Quantity;

        /// <summary>The flags, bits 9-12 of the record's first word: FOUR bits, as the original's
        /// OBJ_FLAGS reads and SET_FLAGS writes them (object.h), with the enchanted bit as the top
        /// one. This is the single truth: there is no separate enchanted flag, which would re-add a
        /// stale bit after a four-bit write had cleared it. See
        /// UWObjectRecordCodec.</summary>
        public ushort Flags;

        /// <summary>Bit 3 of Flags, bit 12 of the word (ID_ENCHANT) - a view on Flags, not a
        /// second store.</summary>
        public bool IsEnchanted
        {
            get { return (Flags & UWObjectRecordCodec.EnchantedFlag) != 0; }
            set
            {
                Flags = (ushort)(value
                    ? Flags | UWObjectRecordCodec.EnchantedFlag
                    : Flags & ~UWObjectRecordCodec.EnchantedFlag);
            }
        }

        public bool DoorDirection;

        public bool IsHidden;

        public bool HasQuantity;

        public int ZPos;

        public ushort Heading;

        public ushort YPos;

        public ushort XPos;

        public int TileX;

        public int TileY;

        /// <summary>
        /// Brought into the game only at runtime by a spawner trap, not loaded from the
        /// object list.
        ///
        /// The original keeps a bit on the object for this and checks it during the regular
        /// refill: if a creature spawned this way is already roaming near the player,
        /// no further one is added (see UWRespawnRules.Run). Without that the
        /// monsters pile up at a spot where one stays for a longer time.
        /// </summary>
        public bool WasSpawned;

        /// <summary>Created during play: the port's WasSpawned, or for a creature the original's bit
        /// (UWNpc.IsTemporary, word 0x0D bit 8), which is what the save carries. The
        /// respawn's crowding check asks this, not WasSpawned alone, which no save keeps: after a load a
        /// trap would otherwise put a second creature onto the first.</summary>
        public bool IsSpawned
        {
            get { return WasSpawned || (this is UWNpc npc && npc.IsTemporary); }
        }

        /// <summary>Marks an object made during play; a creature gets the original's bit too, so
        /// the mark survives the save and the level exit removes it (UWLevelExit).</summary>
        public void MarkSpawned()
        {
            WasSpawned = true;

            if (this is UWNpc npc)
                npc.IsTemporary = true;
        }

        /// <summary>
        /// The object's number in the current level's object list while it is carried, 0 while
        /// it has none (see UWCarriedSlots). In the original the inventory lives in the level's
        /// static slots, and the barter seeds each item's appraisal with that number.
        /// </summary>
        public int SlotIndex;

        public UWTexture? Texture { get; set; }

        public UWTexture? Icon { get; set; }

        public Headings HeadingEnum => (Headings)Heading;

        public UWObject(ushort itemId)
        {
            ID = itemId;
            if (ID != 320)
            {
            }
        }

        public UWObject? GetNextObjectInLine(List<UWObject?> masterObjectList)
        {
            if (Link == 0)
            {
                return null;
            }
            return masterObjectList[Link];
        }

        // ------------------------------------------------- The stack

        /// <summary>
        /// THE ONE DEFINITION OF A STACK: whether an object's count field is a count at all, how
        /// many pieces it is, and how one piece comes off it.
        ///
        /// The link word of an is_quant object (HasQuantity) is a count below 512 and a
        /// special property from 512 on - the word less 0x200 is then an enchantment, a string
        /// index and so on (uw-formats.txt 4.3). UW.EXE tests exactly this wherever it counts a
        /// stack: is_quant and not (link and 0x200) - chkTenacious, ItemWeight, invRemoveObject,
        /// the look, eat and barter code (UnderworldExhumed OBJECTS.C, INVDATA.C, LOOK.C,
        /// USEITEMS.C, BARTER.C). The ENCHANTED flag plays no part in it: an
        /// enchanted is_quant object carries its spell in the same word from 512 on, so the
        /// threshold already excludes it (GetItemEnchantment reads the word and 0x1FF, whatever
        /// the 0x200 bit).
        ///
        /// StackCount keeps the original's raw reading (0 stays 0, as chkTenacious and the barter value
        /// multiply with it); PieceCount is for the places that show or prompt for a number.
        /// From here on the quantity field is a special property, not a count.
        /// </summary>
        public const int SpecialPropertyThreshold = 512;

        /// <summary>
        /// The largest count a stack may reach. A DELIBERATE DEVIATION: the original's
        /// AddTogether merges while the total stays below 999, and a total from 512 to 998 then
        /// sets the special bit - the stack turns into something else (in the original 300 and 250
        /// arrows combined become a single arrow). Ours stops at 511 and
        /// puts the rest on a free slot.
        /// </summary>
        public const int MaxStackCount = SpecialPropertyThreshold - 1;

        /// <summary>Is the quantity field really a count - so may one subtract from it, or
        /// split and join the pile? False without the quantity bit (the word is a link to an
        /// object chain) and from 512 on (a special property).</summary>
        public bool IsStackable => HasQuantity && Quantity < SpecialPropertyThreshold;

        /// <summary>The quantity bit is set but the word is a special property (an enchantment
        /// on the object itself, a string index), not a count.</summary>
        public bool HasSpecialProperty => HasQuantity && Quantity >= SpecialPropertyThreshold;

        /// <summary>How many pieces, as UW.EXE reads it: the count of a stackable object (a 0
        /// stays 0), 1 for anything else - a single piece without the bit, a container, an
        /// enchanted object.</summary>
        public int StackCount => IsStackable ? Quantity : 1;

        /// <summary>StackCount, but never below 1 - for a shown number, a "Move how many?" prompt,
        /// a weight. A quantity field of 0 (an object placed without a count) is one piece.</summary>
        public int PieceCount => System.Math.Max(1, StackCount);

        /// <summary>More than one piece in a pile.</summary>
        public bool IsStack => StackCount > 1;

        /// <summary>
        /// Takes one piece off a stack: the count drops by one and the object stays where it is.
        /// False when the object is a single piece (or no count at all) - then the caller
        /// removes the whole object, as invRemoveObject does when the stack is not larger than
        /// what is taken.
        /// </summary>
        public bool TryTakeOne()
        {
            if (!IsStack)
                return false;

            Quantity = (ushort)(Quantity - 1);

            return true;
        }

        /// <summary>
        /// THE BARTER'S JOIN: may added's count go onto this pile, which keeps
        /// its own quality? Both counted stacks of the same item, and the sum within the limit. The
        /// barter code tests exactly this wherever two piles meet - a drop on a trade slot
        /// (CombineToSlot_ovr097_D30), coins the partner receives (npc_inv_add,
        /// probablyTradeObjects_ovr097_100A) and an item he creates (npc_inv_create), UnderworldExhumed
        /// BARTER.C - with no quality band, unlike the inventory's AddTogether. The original's limit
        /// is a sum below 999; ours stops at MaxStackCount (see there).
        /// </summary>
        public bool CanJoinBarterStack(UWObject added)
        {
            return IsStackable && added.IsStackable && ID == added.ID && Quantity + added.Quantity <= MaxStackCount;
        }

        /// <summary>Container contents (only relevant for Containers, but usable in general).
        /// According to uw-formats.txt, word 0006 (already parsed here as Owner/Quantity,
        /// see UWLevel.load_object_list) is not a quantity field when HasQuantity=false, but a
        /// "sp_link": index of the FIRST contained object. Its neighbours in the same
        /// container are linked together via the normal link chain (GetNextObjectInLine) -
        /// the same chaining mechanism as in UWTile.LoadObjects, only anchored at a different
        /// starting point (the container object itself instead of a tile).
        ///
        /// THE LIST IS THE ONE TRUTH about what a thing holds: loading a level or an inventory follows the links once
        /// (ResolveContents), the rules read and change only this list, and the writers make the links from it. Never null.
        /// The original keeps numbers instead, which always name the CURRENT level's list, and renumbers the whole carried
        /// tree on every change of level (INVSAVE.C InvSaveNexts, InvRestoreNexts); with the list nothing is to be renumbered.
        /// A trap or trigger in a level is the exception, see LinksToTarget.</summary>
        public List<UWObject> Contents => _contents ??= new List<UWObject>();

        private List<UWObject>? _contents;

        /// <summary>
        /// Whether the special link names what the object acts on instead of what it holds: a trap or trigger (major
        /// class 6). Its target lies in the level by itself, on a square of its own, so in a level Quantity stays the
        /// target's index and Contents is empty (UWObjectMechanics.GetLinkedObject). Once carried the target comes along
        /// in Contents (ResolveContentsDeep), because the index would name something else on the next level
        /// (UWObjectMechanics.HasTarget, GetLinkedObject read both).
        /// </summary>
        public bool LinksToTarget => UWObjectIds.Major(ID) == UWObjectMechanics.TrapMajorClass;

        /// <summary>The contents set outright - a thing that gets something put inside by a rule (the second game's
        /// ruined cure potion and its poison trap). The link fields follow when the level or the
        /// inventory is written.</summary>
        public void SetContents(List<UWObject> contents)
        {
            _contents = contents;
        }

        /// <summary>
        /// A copy of the same item with a different quantity - for splitting a
        /// stack while dragging. Container contents are NOT copied along: a stack is never
        /// a container, and split contents would exist twice.
        /// </summary>
        public UWObject CloneWithQuantity(int quantity)
        {
            UWObject copy = new UWObject(ID)
            {
                Flags = Flags,
                DoorDirection = DoorDirection,
                IsHidden = IsHidden,
                HasQuantity = HasQuantity,
                ZPos = ZPos,
                Heading = Heading,
                YPos = YPos,
                XPos = XPos,
                Quality = Quality,
                Link = 0,
                Owner = Owner,
                Quantity = (ushort)quantity,
                Texture = Texture,
                Icon = Icon
            };

            return copy;
        }

        /// <summary>The special link of the file turned into Contents, from the list the link names; the link is void
        /// afterwards (Quantity 0). Nothing for a thing with the quantity bit, whose field is a count, or for one already
        /// resolved.</summary>
        public void ResolveContents(IList<UWObject?> records)
        {
            if (HasQuantity || Quantity == 0 || Contents.Count > 0)
                return;

            // A chain that points back into itself would run forever (out of memory when dumping all
            // containers of the nine levels). The original walks the
            // same links, so such a chain can only come from damaged data or from an object
            // whose sp_link is not a container link at all. UWObjectChain stops at the first
            // object seen twice.
            foreach (UWObject item in UWObjectChain.Walk(this, records, records.Count))
                Contents.Add(item);

            Quantity = 0;
        }

        /// <summary>
        /// THE WHOLE TREE RESOLVED from the level's list when a thing leaves the world for the inventory. The things in
        /// it have their contents since the load; what is left are the traps and triggers among them (LinksToTarget): with
        /// the target in Contents no link into this level's list is carried off, which on another level would name whatever
        /// lies there. A thing seen twice and a thing with a count are not walked.
        /// </summary>
        public void ResolveContentsDeep(IList<UWObject?> records)
        {
            HashSet<UWObject> seen = new HashSet<UWObject>();
            Stack<UWObject> open = new Stack<UWObject>();

            open.Push(this);

            while (open.Count > 0)
            {
                UWObject container = open.Pop();

                if (container == null || container.HasQuantity || !seen.Add(container))
                    continue;

                container.ResolveContents(records);

                foreach (UWObject item in container.Contents)
                    open.Push(item);
            }
        }

        /// <summary>A copy with the same fields and nothing in it; a creature's has bytes of its own.</summary>
        protected virtual UWObject CopyFields()
        {
            UWObject copy = (UWObject)MemberwiseClone();

            // The list belongs to the original: sharing it, a created creature would carry and drop the template's very items.
            copy._contents = null;

            return copy;
        }

        /// <summary>
        /// A copy of the object as the create-object trap makes one (UnderworldExhumed TRIGGER.C
        /// TRAP_CREATE_OBJECT): the record copied field by field, and of what the
        /// template holds (a container's contents, a creature's inventory, a wand's spell) only
        /// the FIRST item, copied as well, with its own next link and its own contents cut. The
        /// copy's chain is its own: a thing the created container holds is not the one the
        /// template holds.
        ///
        /// masterlist is for a trap or trigger as the template, whose link names a record of the level (LinksToTarget);
        /// without it the copy keeps the link.
        /// </summary>
        [return: NotNullIfNotNull("template")]
        public static UWObject? Clone(UWObject template, List<UWObject?>? masterlist = null)
        {
            if (template == null)
                return null;

            UWObject copy = template.CopyFields();

            if (template.HasQuantity)
                return copy;

            UWObject? first = null;

            foreach (UWObject held in UWObjectChain.Held(template, masterlist, 1))
            {
                first = held;
                break;
            }

            if (first == null)
                return copy;

            copy.Quantity = 0;

            UWObject firstCopy = first.CopyFields();

            firstCopy.Link = 0;

            if (!firstCopy.HasQuantity)
                firstCopy.Quantity = 0;

            copy.Contents.Add(firstCopy);

            return copy;
        }

        public override string ToString()
        {
            return $"ID: {ID}, Link: {Link}";
        }

        public ObjectCategoryEnum GetCategory()
        {
            if (ID <= 31)
            {
                return ObjectCategoryEnum.WeaponsAndMissiles;
            }
            if (ID >= 32 && ID <= 63)
            {
                return ObjectCategoryEnum.ArmorAndClothing;
            }
            if (ID >= 64 && ID <= 127)
            {
                return ObjectCategoryEnum.Monsters;
            }
            if (ID >= 128 && ID <= 143)
            {
                return ObjectCategoryEnum.Containers;
            }
            if (ID >= 144 && ID <= 151)
            {
                return ObjectCategoryEnum.LightSources;
            }
            if (ID >= 152 && ID <= 159)
            {
                return ObjectCategoryEnum.Wands;
            }
            if (ID >= 160 && ID <= 175)
            {
                return ObjectCategoryEnum.Treasure;
            }
            if (ID >= 176 && ID <= 191)
            {
                return ObjectCategoryEnum.Comestibles;
            }
            if (ID >= 192 && ID <= 223)
            {
                return ObjectCategoryEnum.SceneryAndJunk;
            }
            if (ID >= 224 && ID <= 255)
            {
                return ObjectCategoryEnum.RunesAndKeyOfInfinityParts;
            }
            if (ID >= 256 && ID <= 271)
            {
                return ObjectCategoryEnum.KeysLockpickLock;
            }
            if (ID >= 272 && ID <= 287)
            {
                return ObjectCategoryEnum.QuestItems;
            }
            if (ID >= 288 && ID <= 303)
            {
                return ObjectCategoryEnum.InventoryItemsMiscStuff;
            }
            if (ID >= 304 && ID <= 319)
            {
                return ObjectCategoryEnum.BooksAndScrolls;
            }
            if (ID >= 320 && ID <= 335)
            {
                return ObjectCategoryEnum.Doors;
            }
            if (ID >= 336 && ID <= 351)
            {
                return ObjectCategoryEnum.Furniture;
            }
            if (ID >= 352 && ID <= 367)
            {
                return ObjectCategoryEnum.PillarSomeDecalsForceFieldSpecialTmapObj;
            }
            if (ID >= 368 && ID <= 383)
            {
                return ObjectCategoryEnum.Switches;
            }
            if (ID >= 384 && ID <= 415)
            {
                return ObjectCategoryEnum.Traps;
            }
            if (ID >= 416 && ID <= 447)
            {
                return ObjectCategoryEnum.Triggers;
            }
            if (ID >= 448 && ID <= 463)
            {
                return ObjectCategoryEnum.ExplosionsSplatsFountainSilverTreeMovingThings;
            }
            return ObjectCategoryEnum.Unknown;
        }
    }
}
