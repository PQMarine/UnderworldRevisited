#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE CONVERSATION FUNCTIONS ON THINGS AND CREATURES OF THE LEVEL (UWConversationTrade.ObjectFunctions; BABLHACK.C):
    /// x_obj_stuff and x_obj_pos read and write a thing's record, place_object puts one of the partner's things onto a tile,
    /// set_attitude and set_race_attitude turn creatures, remove_talker takes the partner out of the world.
    /// </summary>
    public sealed class UWConversationObjectFunctions
    {
        private readonly UWConversationTrade _trade;

        internal UWConversationObjectFunctions(UWConversationTrade trade)
        {
            _trade = trade;
        }

        /// <summary>The functions of this class (UWConversationFunctionTable).</summary>
        internal static void RegisterFunctions(UWConversationFunctionTable table)
        {
            table.RegisterTrade("x_obj_stuff", (trade, call) => trade.ObjectFunctions.XObjStuff(call.Arguments, call.Addresses));

            table.RegisterTrade("place_object", (trade, call) => trade.ObjectFunctions.PlaceObject(call.Argument(0), call.Argument(1), call.Argument(2)));

            table.RegisterTrade("set_attitude", (trade, call) =>
            {
                trade.ObjectFunctions.SetAttitudeOf(call.Argument(0), call.Argument(1));
                return 0;
            });

            table.RegisterTrade("set_race_attitude", (trade, call) =>
            {
                trade.ObjectFunctions.SetRaceAttitude(call.Argument(0), call.Argument(1), call.Argument(2));
                return 0;
            });

            table.RegisterTrade("remove_talker", (trade, call) =>
            {
                trade.ObjectFunctions.RemoveTalker();
                return 0;
            });
        }

        /// <summary>What the second game binds on top (conv/BABLHACK.C).</summary>
        internal static void RegisterFunctionsUw2(UWConversationFunctionTable table)
        {
            table.RegisterTrade("x_obj_pos", (trade, call) => trade.ObjectFunctions.XObjPos(call.Arguments, call.Addresses));
        }

        // ------------------------------------------------- Fields of a thing (x_obj_stuff)

        /// <summary>
        /// x_obj_stuff(handle, mode, identified, owner, flags, link, flag1, flag0, quality):
        /// reads (mode 0) or sets the fields of an item - each field only if it is
        /// not -1. "identified" is the object's heading, in which the original
        /// keeps the degree of identification; "flags" the three flag bits plus enchantment; "link"
        /// the quantity field.
        /// </summary>
        private int XObjStuff(IReadOnlyList<int> arguments, IReadOnlyList<int> addresses)
        {
            UWObject? item = _trade.Handles.Resolve(UWConversationVM.Argument(arguments, 0));

            if (item == null || _trade.Vm == null || addresses == null || addresses.Count < 9)
                return 0;

            bool set = UWConversationVM.Argument(arguments, 1) != 0;

            for (int field = FirstObjectField; field < FirstObjectField + s_objectFields.Length; field++)
            {
                int value = UWConversationVM.Argument(arguments, field);

                if (value == -1)
                    continue;

                // "identified" (the heading) is neither read nor written for doors and
                // switches (major class 5) or for objects that really use their heading (render type
                // 2 in COMOBJ.DAT byte 9) - UW.EXE x_obj_stuff_ovr094_74A checks both.
                if (field == 2 && !HasIdentificationField(item))
                    continue;

                // The link by the game's rule (UWConversationFacts.XObjStuffLinkSpecial).
                if (field == LinkObjectField)
                {
                    bool special = _trade.Facts.XObjStuffLinkSpecial;

                    if (set)
                        item.Quantity = (ushort)XObjStuffLinkWritten(special, value);
                    else
                        _trade.Vm.WriteMemory(addresses[field], XObjStuffLinkRead(special, LinkFieldOf(item)));

                    continue;
                }

                if (set)
                    SetObjectField(item, field, value);
                else
                    _trade.Vm.WriteMemory(addresses[field], GetObjectField(item, field));
            }

            return 0;
        }

        /// <summary>Word 3's field as the original holds it: a thing without the quantity bit names the first thing in it
        /// there.</summary>
        private int LinkFieldOf(UWObject item)
        {
            return !item.HasQuantity && item.Contents.Count > 0
                ? _trade.Game.CarriedSlots.NumberOf(item.Contents[0]) : item.Quantity;
        }

        /// <summary>The link x_obj_stuff reads back from an item's quantity field: without bit 0x200 in the first game
        /// (link &amp; 0x1FF), the raw ten bits in the second (UWConversationFacts.XObjStuffLinkSpecial).</summary>
        public static int XObjStuffLinkRead(bool linkSpecial, int quantity)
        {
            return quantity & (linkSpecial ? 0x1FF : 0x3FF);
        }

        /// <summary>The quantity field x_obj_stuff writes for a link: with bit 0x200 set in the first game
        /// (LINK_SPECIAL | link), the raw ten bits in the second.</summary>
        public static int XObjStuffLinkWritten(bool linkSpecial, int value)
        {
            return (linkSpecial ? value | 0x200 : value) & 0x3FF;
        }

        private bool HasIdentificationField(UWObject item)
        {
            if (UWObjectIds.Major(item.ID) == DoorMajorClass)
                return false;

            UWCommonObjectProperties.Entry entry;

            return _trade.Data == null
                || !_trade.Data.GameData.CommonObjectProperties.TryGet(item.ID, out entry)
                || (entry.Byte9 & 0x3) != DirectionalRenderType;
        }

        /// <summary>Doors and switches - see HasIdentificationField.</summary>
        private const int DoorMajorClass = UWObjectMechanics.DoorMajorClass;

        /// <summary>COMOBJ.DAT byte 9 render type of objects whose heading is a real direction.</summary>
        private const int DirectionalRenderType = UWObjectMechanics.DirectionalRenderType;

        /// <summary>One field of x_obj_stuff: how it is read and how it is written.</summary>
        private readonly struct ObjectField
        {
            public readonly Func<UWObject, int> Get;

            public readonly Action<UWObject, int> Set;

            public ObjectField(Func<UWObject, int> get, Action<UWObject, int> set)
            {
                Get = get;
                Set = set;
            }
        }

        /// <summary>The first field of x_obj_stuff after handle and mode.</summary>
        private const int FirstObjectField = 2;

        /// <summary>x_obj_stuff's link (the quantity field).</summary>
        private const int LinkObjectField = 5;

        /// <summary>
        /// The fields of x_obj_stuff, "identified" to "quality", read and written as UW.EXE
        /// x_obj_stuff_ovr094_74A does it - one row per field.
        ///
        /// READING: "link" is the 10-bit field above the owner; its top bit 0x200 marks a quantity
        /// or special link and is masked off (0x1FF). The two single flags come back as their raw
        /// bits (0x400 and 0x200 of the first word), not as 0 or 1. "flags" is OBJ_FLAGS, the four
        /// bits with the enchanted bit on top - UWObject.Flags holds exactly those.
        ///
        /// WRITING "link" always sets bit 0x200: (value | 0x200) &amp; 0x3FF - so a script cannot
        /// store an object list link through this function. SET_FLAGS writes all four bits, the
        /// enchanted bit among them.
        /// </summary>
        private static readonly ObjectField[] s_objectFields =
        {
            // 2 identified (the heading)
            new ObjectField(item => item.Heading,
                (item, value) => item.Heading = (ushort)(value & 0x7)),
            // 3 owner
            new ObjectField(item => item.Owner,
                (item, value) => item.Owner = (ushort)(value & 0x3F)),
            // 4 flags
            new ObjectField(item => item.Flags & UWObjectRecordCodec.FlagsMask,
                (item, value) => item.Flags = (ushort)(value & UWObjectRecordCodec.FlagsMask)),
            // 5 link (read and written in XObjStuff by the game's rule: XObjStuffLinkRead, XObjStuffLinkWritten)
            new ObjectField(item => XObjStuffLinkRead(true, item.Quantity),
                (item, value) => item.Quantity = (ushort)XObjStuffLinkWritten(true, value)),
            // 6 flag1
            new ObjectField(item => ((item.Flags >> 1) & 0x1) << 10,
                (item, value) => item.Flags = (ushort)((item.Flags & ~0x2) | ((value & 0x1) << 1))),
            // 7 flag0
            new ObjectField(item => (item.Flags & 0x1) << 9,
                (item, value) => item.Flags = (ushort)((item.Flags & ~0x1) | (value & 0x1))),
            // 8 quality
            new ObjectField(item => item.Quality,
                (item, value) => item.Quality = (ushort)(value & 0x3F)),
        };

        private static int GetObjectField(UWObject item, int field)
        {
            int row = field - FirstObjectField;

            return row >= 0 && row < s_objectFields.Length ? s_objectFields[row].Get(item) : 0;
        }

        private static void SetObjectField(UWObject item, int field, int value)
        {
            int row = field - FirstObjectField;

            if (row >= 0 && row < s_objectFields.Length)
                s_objectFields[row].Set(item, value);
        }

        // ------------------------------------------------- Place

        private const int ObjectPositionSet = 1;

        private const int ObjectPositionReadTile = 2;

        private const int ObjectPositionHighestZ = 0x7F;

        /// <summary>x_obj_pos(handle, mode, x, y, z): mode 1 sets the fine position and height (a z above 0x7F the
        /// floor of the tile), 2 reads the tile and height, anything else the fine position and height; a variable
        /// holding -1 is left alone.</summary>
        private int XObjPos(IReadOnlyList<int> arguments, IReadOnlyList<int> addresses)
        {
            UWObject? item = _trade.Handles.Resolve(UWConversationVM.Argument(arguments, 0));

            if (item == null || _trade.Vm == null || addresses == null || addresses.Count < 5)
                return 0;

            int x = UWConversationVM.Argument(arguments, 2);
            int y = UWConversationVM.Argument(arguments, 3);
            int z = UWConversationVM.Argument(arguments, 4);
            int mode = UWConversationVM.Argument(arguments, 1);

            if (mode == ObjectPositionSet)
            {
                if (x != -1)
                    item.XPos = (byte)x;

                if (y != -1)
                    item.YPos = (byte)y;

                if (z != -1)
                {
                    UWTile? tile = z > ObjectPositionHighestZ && _trade.Level != null ? _trade.Level.GetTile(x, y) : null;

                    item.ZPos = tile != null ? (byte)(tile.FloorHeight >> 1) : (byte)z;
                }

                return 0;
            }

            bool readsTile = mode == ObjectPositionReadTile;

            if (x != -1)
                _trade.Vm.WriteMemory(addresses[2], readsTile ? item.TileX : item.XPos);

            if (y != -1)
                _trade.Vm.WriteMemory(addresses[3], readsTile ? item.TileY : item.YPos);

            if (z != -1)
                _trade.Vm.WriteMemory(addresses[4], item.ZPos);

            return 0;
        }

        /// <summary>place_object(handle, x, y): an item from the partner's possessions goes
        /// onto a tile of the level - or, with a negative x, down at the player's feet (BABLHACK.C).</summary>
        private int PlaceObject(int handle, int tileX, int tileY)
        {
            UWObject? item = _trade.Handles.Resolve(handle);
            List<UWObject>? inventory = _trade.PartnerGoods.GetChain();

            if (item == null || inventory == null || _trade.World == null || !inventory.Remove(item))
                return 0;

            item.Link = 0;

            if (tileX < 0)
            {
                if (_trade.World != null)
                    _trade.World.Objects.DropAtPlayer(item);

                return 1;
            }
            item.XPos = 3;
            item.YPos = 3;

            // SET_Z to the tile's floor (place_object, BABLHACK.C): an inventory item's own height
            // must not lift it, the host places at this spot and never below the floor.
            item.ZPos = 0;

            // At the item's own fine spot (place_object sets only z, to the floor; 3/3 above), not
            // the tile centre: Judy's Key of Love lies on 33/8 at 3/3.
            return _trade.World != null && _trade.World.Objects.Spawn(item, new UWTilePos(tileX, tileY)) ? 1 : 0;
        }

        // ------------------------------------------------- Creatures

        /// <summary>remove_talker: the partner disappears from the world - display included. The
        /// conversation runs to its end as usual.</summary>
        private void RemoveTalker()
        {
            if (_trade.Npc == null || _trade.World == null)
                return;

            _trade.World.Objects.Remove(_trade.Npc);
        }

        /// <summary>
        /// set_attitude(whoami, attitude): the FIRST critter of the level's active mobile list with
        /// this whoami takes the attitude (set_attitude through gronk_whoami(who, 0, ...), BABLHACK.C
        /// and SPELLS.C: the walk stops after the first match). The list holds
        /// every mobile object in use, in the original's order (UWLevel.ActiveMobiles).
        /// </summary>
        private void SetAttitudeOf(int whoAmI, int attitude)
        {
            UWNpc? npc = UWTrapRules.FindActiveByWhoAmI(_trade.Level, whoAmI);

            if (npc != null)
                ApplyAttitude(npc, attitude);
        }

        /// <summary>
        /// set_race_attitude(race, attitude, range) (BABLHACK.C): every critter of
        /// the partner's item type whose creature row names this race (CRIT.DAT byte 9,
        /// GeneralType) and that is no loner (byte 0x0A bit 7, UWNpc.AttitudeLocked) takes
        /// the attitude - on the tiles from range before to range past the partner's tile (word
        /// 0x16), clipped to 1..63; range 0 is the tile alone.
        /// </summary>
        private void SetRaceAttitude(int race, int attitude, int range)
        {
            UWLevel? level = _trade.Level;

            if (_trade.Npc == null || level == null || level.ActiveMobiles == null)
                return;

            int firstX = Math.Max(1, _trade.Npc.RecordTileX - range);
            int firstY = Math.Max(1, _trade.Npc.RecordTileY - range);
            int lastX = _trade.Npc.RecordTileX + range >= UWWorldScale.TilesPerAxis ? UWWorldScale.TilesPerAxis - 1 : _trade.Npc.RecordTileX + range;
            int lastY = _trade.Npc.RecordTileY + range >= UWWorldScale.TilesPerAxis ? UWWorldScale.TilesPerAxis - 1 : _trade.Npc.RecordTileY + range;

            foreach (int index in level.ActiveMobiles)
            {
                UWNpc? npc = index > 0 && index < level.Masterlist.Count ? level.Masterlist[index] as UWNpc : null;

                if (npc == null || npc.ID != _trade.Npc.ID || RaceOf(npc) != race)
                    continue;

                if (npc.AttitudeLocked || npc.RecordTileX < firstX || npc.RecordTileX > lastX
                    || npc.RecordTileY < firstY || npc.RecordTileY > lastY)
                    continue;

                npc.Attitude = attitude & UWNpcRecordCodec.AttitudeMask;
            }
        }

        /// <summary>The race of a critter's kind: Creature[].race, CRIT.DAT byte 9 (GeneralType); -1
        /// without a row.</summary>
        private int RaceOf(UWNpc npc)
        {
            UWObjectClassProperties.Critter stats;

            return _trade.Data != null
                && _trade.Data.GameData.ObjectClassProperties.TryGetCritter(npc.ID, out stats) ? stats.GeneralType : -1;
        }

        /// <summary>
        /// SET_ATTITUDE on the object alone (set_mob_att, BABLHACK.C): through the record, so the
        /// living critter sees it at once. The partner's script variable npc_attitude is not
        /// touched - at the end update_converse_data writes the variable over the object, as in the
        /// original.
        /// </summary>
        private void ApplyAttitude(UWNpc npc, int attitude)
        {
            npc.Attitude = attitude & UWNpcRecordCodec.AttitudeMask;
        }
    }
}
