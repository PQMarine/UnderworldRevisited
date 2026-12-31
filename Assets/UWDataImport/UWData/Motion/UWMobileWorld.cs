#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// What the mobile world asks of the engine that runs it (UWMobileWorld): the level in play, the running session, the
    /// object tables, and where the player stands - the only body the core does not own. The session's motion (UWSessionMotion); the
    /// self-check builds its own.
    /// </summary>
    public interface IUWMobileWorldHost
    {
        /// <summary>The level in play, null before one is built.</summary>
        UWLevel? Level { get; }

        /// <summary>The running game: its actors (World.Actors), its traps (Game.Traps), its clock (Schedule).</summary>
        UWGameSession Session { get; }

        /// <summary>COMOBJ, null before the data is there.</summary>
        UWCommonObjectProperties Properties { get; }

        /// <summary>TERRAIN.DAT, null before the data is there.</summary>
        UWTerrain Terrain { get; }

        /// <summary>The player's body for the collision scans and the tile it stands in: on the motion core his params block,
        /// before it the engine's own estimate of his feet. False when there is none.</summary>
        bool TryGetPlayerBody(out int tileX, out int tileY, out UWMotionBody body);

        /// <summary>The player's spot from his params block on the motion core - eighths (X &gt;&gt; 5) and his feet's zpos;
        /// false while he does not move on the motion core.</summary>
        bool TryGetPlayerEighths(out int x8, out int y8, out int feetZ);
    }

    /// <summary>
    /// THE MOBILE WORLD, THE CORE'S: the bodies of a tile as the collision scans see them (the lying things, the creatures'
    /// records from the core's actor list, the player, the flights), the transient indices those scans know the flights and
    /// the lying things by, the flights' list with their mobile slots, the probes over the same bodies (the closing door, the
    /// player's blow), the pass test for peaceful people, the player's touch of a missile at its launch, and the queues of
    /// what the motion met (move triggers, the second game's runes) with the second game's plates and timers. The engine
    /// keeps the firing (the trap and spell hosts are its) and the pictures.
    ///
    /// THE CREATURE OF A CREATION TRAP: its actor is in the core's list as soon as it is put into its tile (the view attaches
    /// and joins at once, ObjectPlaced), so no bridge for a body not yet alive is needed; the smoke run checks the joining at
    /// once.
    /// </summary>
    public sealed class UWMobileWorld
    {
        /// <summary>The player's index as a mover and a body.</summary>
        public const int PlayerIndex = 1;

        /// <summary>The indices the flights and the lying objects are known by in the collision scans - transient, the level's
        /// slots are not taken (a deviation): the flights from 1024, the lying things from 4096; below
        /// are the level's own indices of the creatures and the player.</summary>
        public const int FirstFlightIndex = 1024;

        public const int FirstStaticIndex = 4096;

        private readonly IUWMobileWorldHost _host;

        private readonly IUWMotionWorld _motionWorld;

        public UWMobileWorld(IUWMobileWorldHost host, IUWMotionWorld motionWorld)
        {
            _host = host;
            _motionWorld = motionWorld;
        }

        /// <summary>The COMOBJ entry of an object id, or the empty entry before the data is there.</summary>
        public UWCommonObjectProperties.Entry Entry(int itemId)
        {
            UWCommonObjectProperties properties = _host.Properties;

            return properties.TryGet(itemId, out UWCommonObjectProperties.Entry entry) ? entry : default;
        }

        private UWLevelActors? Actors => _host.Session.World.Actors;

        // ------------------------------------------------- The tiles

        /// <summary>IUWMotionWorld.TryGetTile on the level in play.</summary>
        public bool TryGetTile(int tileX, int tileY, out int type, out int floorNibble, out int terrain)
        {
            return ReadTile(_host.Level, _host.Terrain, tileX, tileY, out type, out floorNibble, out terrain);
        }

        /// <summary>
        /// A tile as the motion core reads it: the type, the floor height nibble and the floor's terrain class - the second
        /// game's class itself, ice as 3 (UW2 plan phase 2 step 4 part C; the core makes it the contact 1 &lt;&lt; class as
        /// set_resterr does), the first game's 1 water, 2 lava. False off the map.
        /// </summary>
        public static bool ReadTile(UWLevel? level, UWTerrain terrain, int tileX, int tileY, out int type, out int floorNibble,
            out int terrainClass)
        {
            type = 0;
            floorNibble = 0;
            terrainClass = 0;

            UWTile? tile = level != null ? level.GetTile(tileX, tileY) : null;

            if (tile == null)
                return false;

            type = (int)tile.TileType & 0xF;
            floorNibble = (tile.FloorHeight >> 4) & 0xF;

            if (terrain.Uw2 != null)
                terrainClass = terrain.Uw2.Class(tile.TextureFloor);
            else
                terrainClass = ((int)terrain.GetFloorTerrain(tile.TextureFloor) & 0xFF) >> 4;

            return true;
        }

        // ------------------------------------------------- The transient indices

        private readonly Dictionary<UWObject, int> _staticIndex = new Dictionary<UWObject, int>();

        private readonly Dictionary<int, UWObject> _staticByIndex = new Dictionary<int, UWObject>();

        private int _nextFlightIndex = FirstFlightIndex;

        private int _nextStaticIndex = FirstStaticIndex;

        /// <summary>The level the transient static indices belong to; another level starts them afresh (the objects of the old
        /// one are gone).</summary>
        private UWLevel? _indexedLevel;

        /// <summary>The next transient index of a flight (from FirstFlightIndex up).</summary>
        public int NewFlightIndex()
        {
            return _nextFlightIndex++;
        }

        /// <summary>A collision index of a lying object.</summary>
        public static bool IsStaticIndex(int index)
        {
            return index >= FirstStaticIndex;
        }

        /// <summary>An index a creature of the level can have: above the player's, below the flights'.</summary>
        public static bool IsCreatureIndex(int index)
        {
            return index > PlayerIndex && index < FirstFlightIndex;
        }

        /// <summary>The lying object's transient index, given on first asking.</summary>
        public int StaticIndexOf(UWObject lyingObject)
        {
            UWLevel? level = _host.Level;

            if (level != _indexedLevel)
            {
                _staticIndex.Clear();
                _staticByIndex.Clear();
                _nextStaticIndex = FirstStaticIndex;
                _indexedLevel = level;
            }

            if (!_staticIndex.TryGetValue(lyingObject, out int index))
            {
                index = _nextStaticIndex++;
                _staticIndex[lyingObject] = index;
                _staticByIndex[index] = lyingObject;
            }

            return index;
        }

        /// <summary>The lying object behind a transient static index, or null.</summary>
        public UWObject? StaticObjectAt(int index)
        {
            return _staticByIndex.TryGetValue(index, out UWObject lyingObject) ? lyingObject : null;
        }

        /// <summary>A lying thing left its tile (knocked loose): both maps forget it, so it comes back to rest as the same object
        /// with a fresh index.</summary>
        public void ForgetStatic(int index)
        {
            if (_staticByIndex.TryGetValue(index, out UWObject lyingObject))
            {
                _staticByIndex.Remove(index);

                _staticIndex.Remove(lyingObject);
            }
        }

        /// <summary>The creature actor in the world with this index, or null (the player, a flight, a lying thing).</summary>
        public UWCreatureActor? ActorAt(int index)
        {
            UWLevelActors? actors = Actors;

            return IsCreatureIndex(index) && actors != null ? actors.AtIndex(index) : null;
        }

        // ------------------------------------------------- The flights

        /// <summary>The flights the clock steps, in the order they joined.</summary>
        private readonly List<UWFlight> _flights = new List<UWFlight>();

        private readonly List<UWFlight> _walk = new List<UWFlight>();

        /// <summary>How many flights are on the list (gone ones until the next walk included).</summary>
        public int FlightCount => _flights.Count;

        /// <summary>
        /// THE DUE STEPS of every flight at this clock not in walked (ProcessMobileObjects; the creatures' walk steps the flights
        /// that hold a slot on the active list in that list's order, mixed with the creatures, and this the rest); stepped for
        /// each whose phase moved. A flight that ends in its step has already been taken out.
        /// </summary>
        public void RunDue(UWMobileObjectMotion motion, UWCritterClock clock, Action<UWFlight> stepped,
            ICollection<UWFlight>? walked = null)
        {
            if (motion == null)
                return;

            _walk.Clear();
            _walk.AddRange(_flights);

            foreach (UWFlight flight in _walk)
            {
                if (walked == null || !walked.Contains(flight))
                    RunDueOne(flight, motion, clock, stepped);
            }
        }

        /// <summary>One flight's due steps at this clock (the mobiles' walk), stepped when its phase moved.</summary>
        public void RunDueOne(UWFlight flight, UWMobileObjectMotion motion, UWCritterClock clock, Action<UWFlight> stepped)
        {
            if (motion == null || flight == null)
                return;

            int phase = flight.Record.Phase;

            if (motion.RunDueSteps(flight.Record, clock) && flight.Record.Phase != phase && stepped != null)
                stepped(flight);
        }

        /// <summary>The flight on the list that holds this mobile slot, or null (a flight without a slot holds 0).</summary>
        public UWFlight? FlightInSlot(int slot)
        {
            if (slot <= PlayerIndex)
                return null;

            foreach (UWFlight flight in _flights)
            {
                if (flight != null && flight.Record != null && flight.Record.Slot == slot)
                    return flight;
            }

            return null;
        }

        /// <summary>
        /// THE ROOM FOR A NEW FLIGHT. A flight starts only in a tile of the level that is not solid, and with a mobile slot for
        /// its object, as missile_fire takes one with Obj_Alloc(1) and makes no missile without it: when the free list is empty,
        /// far things are tidied away once (Obj_GarbageCollect(3, 5), collectGarbage with range and limit) and the flight is
        /// refused if that freed none (UnderworldExhumed obj/OBJECTS.C Obj_Alloc, combat/MISSILE.C missile_fire). A record that
        /// holds its slot already (the debris of a thing destroyed in flight) needs none; a level without a free list (one made
        /// without a file) refuses none. False without a level.
        /// </summary>
        public bool HasRoomForFlight(UWMobileRecord record, Func<int, int, int> collectGarbage)
        {
            UWLevel? level = _host.Level;
            UWTile? tile = level != null ? level.GetTile(record.TileX, record.TileY) : null;

            if (level == null || tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                return false;

            if (level.FreeMobileSlots == null || level.FreeMobileSlots.Count > 0 || HoldsSlot(level, record))
                return true;

            collectGarbage(UWObjectLimitRules.CullRange, UWObjectLimitRules.MobileCullLimit);

            return level.FreeMobileSlots.Count > 0;
        }

        /// <summary>
        /// A flight joins the list the clock steps and the collision scans ask - and the level's things in flight
        /// (UWLevel.InFlight), which go into a save and stay with the level while the player is elsewhere. Its
        /// object holds a mobile slot on the active list while it flies, as Obj_Alloc(1) gives every missile and static_to_mob
        /// every thing set moving (UnderworldExhumed obj/OBJECTS.C:225-245, combat/MISSILE.C:258-310, motion/OBJPHYS.C:362-385);
        /// a flight read from the level data has its slot already. A new flight is made only with room for it
        /// (HasRoomForFlight); one read from the level data without a free slot flies on, and the writer finds it one on
        /// saving.
        /// </summary>
        public void AddFlight(UWFlight flight)
        {
            _flights.Add(flight);

            UWLevel? level = _host.Level;
            UWMobileRecord? record = flight.Record;

            if (level == null || record.Object == null)
                return;

            if (!level.InFlight.Contains(record))
                level.InFlight.Add(record);

            // A carried thing thrown gives its static slot back, as static_to_mob and missile_fire free the record the flight was
            // made from (motion/OBJPHYS.C:382, combat/MISSILE.C:115); where it comes to rest it takes the top of the list
            // (UWWorldEdit, slots at creation).
            if (UWLevArkLayout.IsStaticSlot(record.Object.SlotIndex))
            {
                level.ReturnStaticSlot(record.Object.SlotIndex);
                record.Object.SlotIndex = 0;
            }

            if (!HoldsSlot(level, record))
                record.Slot = level.TryPlaceInFreeMobileSlot(record.Object, out int slot) ? slot : 0;
        }

        /// <summary>Whether the record's object holds its mobile slot on the active list.</summary>
        public static bool HoldsSlot(UWLevel level, UWMobileRecord record)
        {
            int slot = record.Slot;

            return slot > 0 && UWLevArkLayout.IsMobileSlot(slot)
                && slot < level.Masterlist.Count && level.Masterlist[slot] == record.Object
                && level.GetActiveMobileOrder(slot) != int.MaxValue;
        }

        /// <summary>
        /// The flight is over: out of the list and of the level's things in flight, endView for its picture, its mobile slot back
        /// on the free list (Obj_Free, OBJECTS.C:250-262). A thing that comes to rest (rests) is a lying object from now on, in a
        /// static slot of its own as mob_to_static gives it (OBJPHYS.C:455-467): its old mobile number is forgotten, and it takes
        /// its static one where it is placed (UWWorldEdit.Place, slots at creation).
        /// </summary>
        public void EndFlight(UWMobileRecord record, bool rests, Action<UWFlight> endView)
        {
            for (int at = _flights.Count - 1; at >= 0; at--)
            {
                UWFlight flight = _flights[at];

                if (flight != null && flight.Record == record)
                {
                    _flights.RemoveAt(at);

                    if (endView != null)
                        endView(flight);
                }
            }

            UWLevel? level = _host.Level;

            if (level == null || record == null || !level.InFlight.Remove(record) || record.Object == null)
                return;

            if (!HoldsSlot(level, record))
                return;

            level.ReleaseMobileSlotAt(record.Slot);

            if (rests)
                level.Masterlist[record.Slot] = null;

            record.Slot = 0;
        }

        /// <summary>The level is left or built anew: the flights' records stay in that level's InFlight and fly on when the
        /// player comes back; not stepped any more from here, so none of them lands in the new level.</summary>
        public void ForgetFlights()
        {
            _flights.Clear();
        }

        /// <summary>The level's things in flight wiped with every object (Armageddon): endView for each, the list
        /// emptied.</summary>
        public void EndAllFlights(Action<UWFlight> endView)
        {
            foreach (UWFlight flight in _flights)
            {
                if (flight != null && endView != null)
                    endView(flight);
            }

            _flights.Clear();
        }

        /// <summary>The flight with this transient index, or null.</summary>
        public UWFlight? FlightAt(int index)
        {
            foreach (UWFlight flight in _flights)
            {
                if (flight != null && flight.Record.Index == index)
                    return flight;
            }

            return null;
        }

        // ------------------------------------------------- The bodies of a tile

        /// <summary>
        /// IUWMotionWorld.GetBodiesInTile: the lying things of the tile's list in its order (creatures left out), the creatures
        /// standing in the tile by their live records in the actors' order (UWLevelActors, the core's list), the
        /// player, and the flights in the tile.
        /// </summary>
        public void GetBodiesInTile(int tileX, int tileY, List<UWMotionBody> into)
        {
            UWLevel? level = _host.Level;
            UWTile? tile = level != null ? level.GetTile(tileX, tileY) : null;

            if (tile == null)
                return;

            foreach (UWObject obj in tile.ObjectsInTile)
            {
                if (obj == null || obj is UWNpc)
                    continue;

                into.Add(new UWMotionBody
                {
                    Index = StaticIndexOf(obj),
                    ItemId = obj.ID,
                    XPos = obj.XPos,
                    YPos = obj.YPos,
                    ZPos = obj.ZPos,
                    Direction = obj.Heading & 7
                });
            }

            UWLevelActors? actors = Actors;

            if (actors != null)
            {
                for (int at = 0; at < actors.Count; at++)
                {
                    UWCreatureActor actor = actors.Active[at];
                    UWNpc npc = actor.Npc;

                    if (npc == null || npc.RecordTileX != tileX || npc.RecordTileY != tileY)
                        continue;

                    into.Add(new UWMotionBody
                    {
                        Index = actor.Index,
                        ItemId = npc.ItemId,
                        XPos = npc.FineX,
                        YPos = npc.FineY,
                        ZPos = npc.ZPos,
                        IsMobile = true,
                        IsCreature = true,
                        Direction = npc.FacingEighth
                    });
                }
            }

            if (_host.TryGetPlayerBody(out int playerX, out int playerY, out UWMotionBody player) && playerX == tileX
                && playerY == tileY)
                into.Add(player);

            foreach (UWFlight flight in _flights)
            {
                if (flight != null && flight.Record.TileX == tileX && flight.Record.TileY == tileY)
                    into.Add(flight.Record.ToBody());
            }
        }

        // ------------------------------------------------- Walking through peaceful people (UWCreaturePass)

        private Func<int, UWMotionBody, bool>? _passesThrough;

        /// <summary>The pass test for the cores that move the player and the creatures; never on the blow's, the doors' or the
        /// arrival's core.</summary>
        public Func<int, UWMotionBody, bool> PassesThrough => _passesThrough ?? (_passesThrough = CanPassThrough);

        /// <summary>The creatures the aid has let pass on this level (by mobile index): such a one keeps passing while it
        /// overlaps the player, so nobody sticks when it turns hostile or the aid is switched off in the middle.</summary>
        private readonly HashSet<int> _passing = new HashSet<int>();

        private UWLevel? _passingLevel;

        /// <summary>
        /// UWCreaturePass for a mover and a body: the player and a creature, either way round. True when the aid works here
        /// and the creature is peaceful - or it was let pass before and still overlaps the player. Every other pair is the
        /// original's.
        /// </summary>
        private bool CanPassThrough(int mover, UWMotionBody body)
        {
            int creature;

            if (mover == PlayerIndex && body.IsCreature)
                creature = body.Index;
            else if (body.Index == PlayerIndex && mover != PlayerIndex)
                creature = mover;
            else
                return false;

            UWLevel? level = _host.Level;

            if (level != _passingLevel)
            {
                _passingLevel = level;
                _passing.Clear();
            }

            UWCreatureActor? actor = ActorAt(creature);
            UWNpc? npc = actor != null ? actor.Npc : null;

            if (npc == null || level == null)
                return false;

            if (_host.Session.Program.PassesPeaceful(_host.Session.Game.Game) && UWCreaturePass.IsPeaceful(npc.Goal, npc.GTarg, npc.Attitude, npc.IsAlly))
            {
                _passing.Add(creature);

                return true;
            }

            if (!_passing.Contains(creature))
                return false;

            if (OverlapsPlayer(npc))
                return true;

            _passing.Remove(creature);

            return false;
        }

        /// <summary>Whether the player's box and a creature's overlap (UWCreaturePass.Overlap); false while he does not move
        /// on the motion core.</summary>
        private bool OverlapsPlayer(UWNpc npc)
        {
            if (!_host.TryGetPlayerEighths(out int x8, out int y8, out int _))
                return false;

            return UWCreaturePass.Overlap(x8, y8, Entry(UWObjectMechanics.AdventurerObjectId).Radius,
                (npc.RecordTileX << 3) + npc.FineX, (npc.RecordTileY << 3) + npc.FineY, Entry(npc.ItemId).Radius);
        }

        // ------------------------------------------------- The player's touch at the launch

        /// <summary>
        /// The contact at the launch ends when the player is out of the missile's reach (UWMissileHitRules.InTouchReach) - from
        /// then on every meeting strikes (UWMissiles.HitPlayerWalkingIn). Asked every frame by the flight's picture, as before:
        /// in the flight's step a missile held by Freeze Time would keep the contact while the player walks away and back.
        /// </summary>
        public void UpdatePlayerTouch(UWFlight flight)
        {
            if (flight.TouchingPlayer && !InPlayerReach(flight.Record))
                flight.TouchingPlayer = false;
        }

        /// <summary>The touch at the launch of every flight, in the list's order (the session's touch step).</summary>
        public void UpdatePlayerTouches()
        {
            foreach (UWFlight flight in _flights)
            {
                if (flight != null)
                    UpdatePlayerTouch(flight);
            }
        }

        /// <summary>The player's motion - his eighth, his feet, his COMOBJ box - within the touch reach of the record.</summary>
        public bool InPlayerReach(UWMobileRecord record)
        {
            if (!_host.TryGetPlayerEighths(out int x8, out int y8, out int feetZ))
                return false;

            UWCommonObjectProperties.Entry player = Entry(UWObjectMechanics.AdventurerObjectId);
            UWCommonObjectProperties.Entry missile = Entry(record.ItemId);

            return UWMissileHitRules.InTouchReach(x8, y8, feetZ, player.Radius & 7, player.Height,
                (record.TileX << 3) + (record.XPos & 7), (record.TileY << 3) + (record.YPos & 7), record.ZPos,
                missile.Radius & 7, missile.Height);
        }

        // ------------------------------------------------- The probes

        /// <summary>A core of its own for the doorway test, so no running step's records are touched.</summary>
        private UWMotionCore? _doorCore;

        private const int DoorFirstId = 0x140;

        private const int DoorLastId = 0x14F;

        /// <summary>Ids 0x148-0x14F are the open doors of 0x140-0x147.</summary>
        private const int DoorOpenBit = 8;

        /// <summary>Kind 6 is the portcullis, which rises without its z changing.</summary>
        private const int PortcullisKind = 6;

        /// <summary>OpenDoor raises a door's z by this; closing takes it off again.</summary>
        private const int DoorOpenRise = 0x18;

        /// <summary>can_place's range in check_door.</summary>
        private const int DoorwayRange = 8;

        /// <summary>
        /// check_door and toast_animobj (EFFECT.C): a closing door tests every frame, and once more when it would shut, whether
        /// the CLOSED door fits where it stands - can_place with the closed id (0x140 + the door's kind and state), its own
        /// object number skipped, at its fine spot, its z less the 0x18 that opening raised it (not a portcullis), as a flier,
        /// range 8. Anything solid in the box - a creature, the player, a barrel - turns it round (it does not shut on a goblin
        /// standing in the doorway). The test is the motion core's CheckIfItemFitsInTile over this world's bodies.
        ///
        /// THE PLAYER IS ONE OF THOSE BODIES, and this is the whole test (self-check group Doorway): the door is blocked with the
        /// player up to five eighths before or behind its own eighth, free from six. As watched in the original: anyone in the
        /// doorway turns a closing door round, and it blocks again only when wholly shut; on level 1 the door on 21/15 at fine 0
        /// of its tile shuts with the player at fine 192 of the same tile, six eighths away, and the player walks out afterwards -
        /// so it is the door's own circle at the door's own spot, not its tile. Walking at a CLOSED door the player stops five
        /// eighths past the door's eighth (fine 0 of the next tile for a door at sub-tile 3, fine 160 of the door's tile for one
        /// at 0); that stop is the motion core's collision with the door object, and the pole puzzle on level 1 rests on it (from
        /// there the button behind the portcullis on 56/49 is beyond the hand).
        /// </summary>
        public bool ClosedDoorBlocked(UWObject door)
        {
            UWCommonObjectProperties properties = _host.Properties;

            if (door == null)
                return false;

            int id = door.ID;

            if (id < DoorFirstId || id > DoorLastId)
                return false;

            int closedId = id & ~DoorOpenBit;
            int z = door.ZPos;

            if ((id & DoorOpenBit) != 0 && (id & 7) != PortcullisKind)
                z -= DoorOpenRise;

            if (_doorCore == null)
                _doorCore = new UWMotionCore(_motionWorld, properties);

            int index = StaticIndexOf(door);

            _doorCore.Mover = new UWMotionBody
            {
                Index = index,
                ItemId = closedId,
                XPos = door.XPos,
                YPos = door.YPos,
                ZPos = z,
                Direction = door.Heading & 7
            };

            return !_doorCore.CheckIfItemFitsInTile(closedId, index, (door.TileX << 3) + door.XPos,
                (door.TileY << 3) + door.YPos, z, true, DoorwayRange, out int _, out int _);
        }

        /// <summary>A core of its own for the blow's probe, so no running step's records are touched.</summary>
        private UWMotionCore? _blowCore;

        /// <summary>
        /// WHAT THE PLAYER'S BLOW STRIKES (resolve_attack, UWPlayerAttack.PickBlowTarget) over this world's bodies: the lying
        /// objects of the level data, the creatures' live records. The probe in the original's units: centre in eighths, z,
        /// radius and height. Returns PickBlowTarget's answer; on a hit lyingObject is the lying object or actor the creature.
        /// </summary>
        public int FindBlowTarget(int x8, int y8, int z, int radius, int height, int attackerX8, int attackerY8,
            out UWObject? lyingObject, out UWCreatureActor? actor)
        {
            lyingObject = null;
            actor = null;

            UWCommonObjectProperties properties = _host.Properties;

            if (_blowCore == null)
                _blowCore = new UWMotionCore(_motionWorld, properties);

            // The player is the mover: object 127, a creature (ObjectCheck's isnpc).
            _blowCore.Mover = new UWMotionBody
            {
                Index = PlayerIndex,
                ItemId = UWObjectMechanics.AdventurerObjectId,
                IsMobile = true,
                IsCreature = true
            };
            _blowCore.SetCalc(x8, y8, z, radius, height, 1);

            int found = UWPlayerAttack.PickBlowTarget(_blowCore, attackerX8, attackerY8, body =>
            {
                UWCreatureActor? bodyActor = ActorAt(body.Index);

                return bodyActor != null && bodyActor.IsAlly;
            });

            if (found < 0)
                return found;

            int index = _blowCore.Records[found].Body.Index;

            if (IsStaticIndex(index))
                lyingObject = StaticObjectAt(index);
            else
                actor = ActorAt(index);

            return found;
        }

        /// <summary>
        /// WHAT A CREATURE'S BLOW STRIKES - resolve_attack for critter_attack (UnderworldExhumed uw1 combat/COMBAT.C:232-272,
        /// 787-810): weapon size 2, so a probe of radius 3 and height (2 * 2 + 1) * 4, its bottom the creature's z plus height *
        /// (ninth / 3) / 3 (the ninth is AI.C's rand() % 9, the brain's swing), moved 5 eighths along the full facing
        /// (move_along). ObjectCheck, process_objlist and set_hitobj as for the player's blow (UWPlayerAttack.PickBlowTarget; no
        /// ally rule - that is the player's alone). With no object in the probe the terrain test and the wall walk from the
        /// creature's eighth (UWPlayerAttack.FindWallCollision; the spark, no sound - the miss is the attacker's). Returns
        /// PickBlowTarget's answer; on a hit player, actor or lyingObject says what. The original's rule is followed: no PhysX
        /// capsules over the whole body to find the defender.
        /// </summary>
        public int FindCreatureBlowTarget(UWCreatureActor attacker, int ninth, out UWObject? lyingObject, out UWCreatureActor? actor,
            out bool player, out bool wall, out int sparkX8, out int sparkY8, out int sparkZ)
        {
            lyingObject = null;
            actor = null;
            player = false;
            wall = false;
            sparkX8 = 0;
            sparkY8 = 0;
            sparkZ = 0;

            UWCommonObjectProperties properties = _host.Properties;
            UWNpc? npc = attacker != null ? attacker.Npc : null;

            if (attacker == null || npc == null)
                return UWPlayerAttack.BlowFoundNothing;

            if (_blowCore == null)
                _blowCore = new UWMotionCore(_motionWorld, properties);

            int x8 = (npc.RecordTileX << 3) + npc.FineX;
            int y8 = (npc.RecordTileY << 3) + npc.FineY;
            int heading = npc.FullFacing;
            int size = UWCritterCombat.CritterBlowReach;

            UWCritterCombat.GetBlowProbe(npc.ZPos, Entry(npc.ItemId).Height, ninth, size, out int bottom, out int top);

            int probeX8 = x8;
            int probeY8 = y8;

            UWAreaSpellRules.MoveAlong(ref probeX8, ref probeY8, heading, size + 3);

            // The creature is the mover (ObjectCheck's isnpc), and its own record is skipped by its index.
            _blowCore.Mover = new UWMotionBody
            {
                Index = attacker.Index,
                ItemId = npc.ItemId,
                XPos = npc.FineX,
                YPos = npc.FineY,
                ZPos = npc.ZPos,
                IsMobile = true,
                IsCreature = true,
                Direction = npc.FacingEighth
            };
            _blowCore.SetCalc(probeX8, probeY8, bottom, size + 1, top - bottom, attacker.Index);

            int found = UWPlayerAttack.PickBlowTarget(_blowCore, x8, y8, null);

            if (found == UWPlayerAttack.BlowFoundNothing)
            {
                wall = UWPlayerAttack.FindWallCollision(_blowCore, probeX8, probeY8, bottom, size, top - bottom,
                    x8, y8, heading, out sparkX8, out sparkY8, out sparkZ);

                return found;
            }

            if (found < 0)
                return found;

            int index = _blowCore.Records[found].Body.Index;

            if (index == PlayerIndex)
                player = true;
            else if (IsStaticIndex(index))
                lyingObject = StaticObjectAt(index);
            else
                actor = ActorAt(index);

            return found;
        }

        /// <summary>The player's drop from the pointer (ReturnObject, on a core of its own).</summary>
        public bool FindDropSpot(int itemId, int playerRadius, int itemRadius, int x8, int y8, int z, int heading,
            out int spotX8, out int spotY8, out int restZ)
        {
            spotX8 = x8;
            spotY8 = y8;
            restZ = -1;

            UWCommonObjectProperties properties = _host.Properties;

            if (_dropCore == null)
                _dropCore = new UWMotionCore(_motionWorld, properties);

            return FindDropSpot(_dropCore, itemId, playerRadius, itemRadius, x8, y8, z, heading,
                out spotX8, out spotY8, out restZ);
        }

        private UWMotionCore? _dropCore;

        /// <summary>ReturnObject's second try: three eighths further along the heading.</summary>
        public const int DropFurther = 3;

        /// <summary>
        /// WHERE THE PLAYER PUTS THE THING FROM THE POINTER, as ReturnObject (UnderworldExhumed uw1 combat/MISSILE.C:169-232)
        /// decides it: from the player's eighth, dist = player radius + thing radius + 1 along the 256-step
        /// heading (move_along), can_place(thing, index 0, there, the player's z, flier, range dist); if it fits, three
        /// eighths further and can_place again. can_place is the core's CheckIfItemFitsInTile (the terrain with dist as the
        /// step allowance, the things in the way, a thing under it only if one stands on it) - no line of sight and no ban
        /// on slopes of its own. restZ is the top of what it would stand on (a bridge's planks, a table) or -1 for the
        /// floor: ours lays the thing on the floor of the spot where the original leaves it at the feet' height and deletes
        /// it inside a floor (Docs/DEVIATIONS.md, "Something put down lies on the floor"). The core's Mover is set to the
        /// thing here.
        /// </summary>
        private bool FindDropSpot(UWMotionCore core, int itemId, int playerRadius, int itemRadius, int x8,
            int y8, int z, int heading, out int spotX8, out int spotY8, out int restZ)
        {
            int distance = playerRadius + itemRadius + 1;
            int x = x8;
            int y = y8;

            core.Mover = new UWMotionBody { Index = 0, ItemId = itemId };

            UWAreaSpellRules.MoveAlong(ref x, ref y, heading, distance);

            bool fits = DropFits(core, itemId, x, y, z, distance, out restZ);

            if (fits)
            {
                UWAreaSpellRules.MoveAlong(ref x, ref y, heading, DropFurther);
                fits = DropFits(core, itemId, x, y, z, distance, out restZ);
            }

            spotX8 = x;
            spotY8 = y;

            if (!fits)
                restZ = -1;

            return fits;
        }

        private static bool DropFits(UWMotionCore core, int itemId, int x8, int y8, int z, int range, out int restZ)
        {
            bool fits = core.CheckIfItemFitsInTile(itemId, 0, x8, y8, z, true, range, out int standZ, out int unusedState);

            restZ = fits && core.StoodOnRecord >= 0 ? standZ : -1;

            return fits;
        }

        /// <summary>The player's blow that met no object: where it meets the wall, the spark's eighths and z
        /// (UWPlayerAttack.FindWallCollision on the blow's core), or false.</summary>
        public bool FindWallImpact(int probeX8, int probeY8, int z, int weaponSize, int height, int attackerX8,
            int attackerY8, int heading, out int sparkX8, out int sparkY8, out int sparkZ)
        {
            sparkX8 = 0;
            sparkY8 = 0;
            sparkZ = 0;

            UWCommonObjectProperties properties = _host.Properties;

            if (_blowCore == null)
                _blowCore = new UWMotionCore(_motionWorld, properties);

            return UWPlayerAttack.FindWallCollision(_blowCore, probeX8, probeY8, z, weaponSize, height,
                attackerX8, attackerY8, heading, out sparkX8, out sparkY8, out sparkZ);
        }

        // ------------------------------------------------- What the motion met: move triggers and runes

        private struct Pending
        {
            public int Mover;

            public UWObject Trigger;

            public bool IsCreature;
        }

        private readonly List<UWObject> _pendingPlayerTriggers = new List<UWObject>();

        private readonly List<Pending> _pendingOtherTriggers = new List<Pending>();

        private readonly List<Pending> _pendingRunes = new List<Pending>();

        /// <summary>How often one trigger fires at most while the player moves in its reach: once per clock unit
        /// (UWTriggerPacer, which carries the reasoning).</summary>
        private readonly UWTriggerPacer _playerTriggerPacer = new UWTriggerPacer(64);

        /// <summary>When each other mover's trigger last fired, on the game's clock.</summary>
        private readonly UWTriggerPacer _otherTriggerPacer = new UWTriggerPacer(256);

        /// <summary>Whether the player's steps queued a move trigger that FirePlayerTriggers has not fired yet.</summary>
        public bool HasPendingPlayerTriggers => _pendingPlayerTriggers.Count > 0;

        /// <summary>How many triggers of creatures and things and how many runes wait.</summary>
        public int PendingOtherTriggers => _pendingOtherTriggers.Count;

        public int PendingRunes => _pendingRunes.Count;

        /// <summary>
        /// A mover's box met a record of class 6 (CollideObjects_seg029_29EE_173 -> Trigger_ovr153_3B). The a_move trigger has
        /// COMOBJ height 32 and radius 2 and is not solid, so it enters every scan; the original fires it on EVERY scan in which
        /// the boxes overlap, so on every motion frame while the mover moves in its reach, not on entering (the text of the
        /// poison needles on level 3 "comes very often" on entering).
        ///
        /// WHO SETS IT OFF is the game's (IUWTrapVariant.IsMoveTrigger and MaySetOff: the player by flags bit 2, a creature by
        /// bit 3, a thing unless bit 3 is set without bit 2). Queued here and fired after the motion: inside the step a
        /// teleport would be overwritten by the step's own write-back - the player's by FirePlayerTriggers after his frame, the
        /// others by FireOtherTriggers at the frame's end. Returns the CollideObjects result: 2, nothing.
        /// </summary>
        public int TriggerMove(int moverIndex, int otherIndex)
        {
            if (!IsStaticIndex(otherIndex))
                return 2;

            UWObject? trigger = StaticObjectAt(otherIndex);
            IUWTrapVariant traps = _host.Session.Game.Traps;

            if (trigger == null || !traps.IsMoveTrigger(trigger.ID))
                return 2;

            if (moverIndex == PlayerIndex)
            {
                if (traps.MaySetOff(trigger, UWTrapRules.Setter.Player) && !_pendingPlayerTriggers.Contains(trigger))
                    _pendingPlayerTriggers.Add(trigger);

                return 2;
            }

            bool creature = ActorAt(moverIndex) != null;

            if (!traps.MaySetOff(trigger, creature ? UWTrapRules.Setter.Creature : UWTrapRules.Setter.Thing))
                return 2;

            foreach (Pending pending in _pendingOtherTriggers)
            {
                if (pending.Mover == moverIndex && pending.Trigger == trigger)
                    return 2;
            }

            _pendingOtherTriggers.Add(new Pending { Mover = moverIndex, Trigger = trigger, IsCreature = creature });

            return 2;
        }

        /// <summary>
        /// A BODY RAN INTO A RUNE: the second game's flam and tym runes are usable and not solid, so the core hands
        /// them over as the struck object that uses itself (OBJPHYS.C's UseObj -> UseRune). Queued for after the motion, as the
        /// triggers: the rune leaves the world, and the flam rune's explosion is shown. Once per rune; the player or a creature.
        /// </summary>
        public void QueueRune(int otherIndex, int moverIndex)
        {
            if (!_host.Session.Game.Facts.Traps.RunesOnContact || !IsStaticIndex(otherIndex))
                return;

            UWObject? rune = StaticObjectAt(otherIndex);

            if (rune == null || !UWRuneRulesUw2.IsRune(rune.ID))
                return;

            foreach (Pending pending in _pendingRunes)
            {
                if (pending.Trigger == rune)
                    return;
            }

            _pendingRunes.Add(new Pending { Mover = moverIndex, Trigger = rune, IsCreature = moverIndex != PlayerIndex });
        }

        /// <summary>
        /// The move triggers the player's motion met since the last call, each fired once by fire - unless it fired in the
        /// same clock unit (UWTriggerPacer) or an earlier firing took it out of its tile. A level change by one of them drops the
        /// rest. One batch for both games; only the firing is each game's.
        /// </summary>
        public void FirePlayerTriggers(Action<UWObject> fire)
        {
            if (_pendingPlayerTriggers.Count == 0)
                return;

            UWObject[] triggers = _pendingPlayerTriggers.ToArray();
            UWLevel? level = _host.Level;
            long now = _host.Session.Schedule.Now;

            _pendingPlayerTriggers.Clear();
            _playerTriggerPacer.BeginBatch();

            foreach (UWObject trigger in triggers)
            {
                if (_host.Level != level)
                    break;

                if (!_playerTriggerPacer.IsReady(trigger, PlayerIndex, now) || !StillListed(trigger))
                    continue;

                _playerTriggerPacer.MarkFired(trigger, PlayerIndex, now);
                fire(trigger);
            }
        }

        /// <summary>
        /// The triggers creatures and things met this frame, fired after all their steps with the same spacing as the player's,
        /// with the mover as the one struck: fire(trigger, the creature's actor or null, the thing's index or 0). A creature
        /// gone from the world meanwhile and a trigger taken out of its tile are skipped; a level change drops the rest.
        /// </summary>
        public void FireOtherTriggers(Action<UWObject, UWCreatureActor?, int> fire)
        {
            if (_pendingOtherTriggers.Count == 0)
                return;

            Pending[] pending = _pendingOtherTriggers.ToArray();
            UWLevel? level = _host.Level;
            long now = _host.Session.Schedule.Now;

            _pendingOtherTriggers.Clear();
            _otherTriggerPacer.BeginBatch();

            foreach (Pending at in pending)
            {
                if (_host.Level != level)
                    break;

                if (!_otherTriggerPacer.IsReady(at.Trigger, at.Mover, now))
                    continue;

                UWCreatureActor? actor = at.IsCreature ? ActorAt(at.Mover) : null;

                if ((at.IsCreature && actor == null) || !StillListed(at.Trigger))
                    continue;

                _otherTriggerPacer.MarkFired(at.Trigger, at.Mover, now);
                fire(at.Trigger, actor, at.IsCreature ? 0 : at.Mover);
            }
        }

        /// <summary>The queued runes, each still in its tile, used by fire(rune, the creature's actor or null for the player,
        /// whether a creature ran into it); a creature gone meanwhile is skipped, a level change drops the rest. With fire
        /// null the queue is only emptied (no host to fire them).</summary>
        public void FireRunes(Action<UWObject, UWCreatureActor?, bool>? fire)
        {
            if (_pendingRunes.Count == 0)
                return;

            Pending[] pending = _pendingRunes.ToArray();
            UWLevel? level = _host.Level;

            _pendingRunes.Clear();

            if (fire == null)
                return;

            foreach (Pending at in pending)
            {
                if (_host.Level != level)
                    break;

                if (!StillListed(at.Trigger))
                    continue;

                UWCreatureActor? actor = at.IsCreature ? ActorAt(at.Mover) : null;

                if (at.IsCreature && actor == null)
                    continue;

                fire(at.Trigger, actor, at.IsCreature);
            }
        }

        /// <summary>
        /// Whether a queued trigger still lies in its tile's list. A one-shot trigger that an earlier firing of the same batch
        /// took out (its own, or another mover's) is not met any more - the original fires each inside its mover's own step,
        /// after the cleanup of the one before. This matters for the rune of warding: two creatures over it in one frame must not
        /// both be hit.
        /// </summary>
        public bool StillListed(UWObject trigger)
        {
            UWTile? tile = _host.Level != null ? _host.Level.GetTile(trigger.TileX, trigger.TileY) : null;

            return tile != null && tile.ObjectsInTile.Contains(trigger);
        }

        // ------------------------------------------------- The second game's plates and timers

        /// <summary>Where each mover stood when last looked at: the player under PlayerIndex, a creature by its record.</summary>
        private readonly Dictionary<object, UWSpot> _lastSpots = new Dictionary<object, UWSpot>();

        private UWLevel? _platesLevel;

        /// <summary>The player was put onto a square since the last frame (PlayerSetUp).</summary>
        private bool _playerSetUp;

        /// <summary>
        /// player_setup (uw2 PHYSICS.C:497, after every teleport): the player is put onto his square, not moved there - the next
        /// frame's comparison runs only the exit plates of the square he left (UWTrapRulesUw2.PlayerSetUp), not the enter plates
        /// of the one he arrives on (so a drain's teleport onto a square whose enter trigger sends back does not bounce the
        /// player back at once).
        /// </summary>
        public void PlayerSetUp()
        {
            _playerSetUp = true;
        }

        /// <summary>
        /// change_GrSq, set_phys_data and hgt_change for the second game: the player's feet and every creature's record are
        /// compared with where they stood the frame before; a change of square or of height on it is moved(was, now, the
        /// creature's actor or null for the player), the player's square after a set-up setUpFrom(was). The original asks at
        /// every step of its physics; ours once a frame, after the motion. A new level starts the record afresh; a level change
        /// by a plate ends the walk.
        /// </summary>
        public void FollowPlates(UWSpot playerFeet, Action<UWSpot, UWSpot, UWCreatureActor?> moved, Action<UWSpot> setUpFrom)
        {
            UWLevel? level = _host.Level;

            if (level == null)
                return;

            if (level != _platesLevel)
            {
                _lastSpots.Clear();
                _platesLevel = level;
            }

            FollowMover(PlayerIndex, playerFeet, null, moved, setUpFrom);

            UWLevelActors? actors = Actors;

            if (actors == null)
                return;

            foreach (UWCreatureActor actor in new List<UWCreatureActor>(actors.Active))
            {
                UWNpc npc = actor.Npc;

                if (npc != null)
                    FollowMover(npc, new UWSpot(new UWTilePos(npc.RecordTileX, npc.RecordTileY), npc.FineX, npc.FineY,
                        npc.ZPos), actor, moved, setUpFrom);

                if (_host.Level != level)
                    return;
            }
        }

        private void FollowMover(object key, UWSpot now, UWCreatureActor? actor, Action<UWSpot, UWSpot, UWCreatureActor?> moved,
            Action<UWSpot> setUpFrom)
        {
            if (!now.IsOnMap)
                return;

            bool known = _lastSpots.TryGetValue(key, out UWSpot was);

            _lastSpots[key] = now;

            if (actor == null && _playerSetUp)
            {
                _playerSetUp = false;

                if (known && (was.Tile.X != now.Tile.X || was.Tile.Y != now.Tile.Y))
                    setUpFrom(was);

                return;
            }

            if (!known || (was.Tile.X == now.Tile.X && was.Tile.Y == now.Tile.Y && was.ZPos == now.ZPos))
                return;

            moved(was, now, actor);
        }

        /// <summary>The animation steps' clock: one step per 0x40 PIT ticks of game time (4 a second, update_animobj).</summary>
        public const long TimerStepTicks = 0x40;

        private long _timerTicks = -1;

        /// <summary>update_animobj's running step number, carried from one call to the next.</summary>
        public int TimerTick { get; set; }

        /// <summary>How many animation steps of the timers are due at this game clock, the clock moved on by them; 0 for none.
        /// A clock set back starts afresh.</summary>
        public int TimerStepsDue(long now)
        {
            if (_timerTicks < 0 || now < _timerTicks)
                _timerTicks = now;

            int steps = (int)((now - _timerTicks) / TimerStepTicks);

            if (steps <= 0)
                return 0;

            _timerTicks += steps * TimerStepTicks;

            return steps;
        }
    }
}
