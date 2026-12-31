#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// How a creature moves and where it stands: its step on the motion core, the lines and paths its mind asks for, the
    /// places it is set down on (the follower's jump, the sleep ambush, a conversation, the night) and the shove. A part of
    /// UWCreatureActor (Movement); the record is the one place, the picture follows it.
    /// </summary>
    public sealed class UWCreatureMovement
    {
        private readonly UWCreatureActor _actor;

        private readonly ICreatureWorld? _world;

        private readonly UWNpc _npc;

        internal UWCreatureMovement(UWCreatureActor actor, ICreatureWorld? world)
        {
            _actor = actor;
            _world = world;
            _npc = actor.Npc;

            _spawnTileX = _npc.RecordTileX;
            _spawnTileY = _npc.RecordTileY;
            _spawnFineX = _npc.FineX;
            _spawnFineY = _npc.FineY;
            _spawnZPos = _npc.ZPos;
        }

        /// <summary>Where the record stood at build time: tile, eighth and zpos.</summary>
        private readonly int _spawnTileX;

        private readonly int _spawnTileY;

        private readonly int _spawnFineX;

        private readonly int _spawnFineY;

        private readonly int _spawnZPos;

        /// <summary>The record has left the spot it was set up on - the world's capture only relinks it and
        /// pulls it clear of the walls then, so whoever stood still keeps its place exactly as loaded.
        /// Any change of tile, eighth or zpos counts, as any of them moved the body by more than the
        /// one unit the old test asked for (an eighth is 8 units, a zpos step 2).</summary>
        public bool HasMoved => _npc.RecordTileX != _spawnTileX || _npc.RecordTileY != _spawnTileY
            || _npc.FineX != _spawnFineX || _npc.FineY != _spawnFineY || _npc.ZPos != _spawnZPos;

        // ------------------------------------------------- The step (contract section 3)

        /// <summary>What the last step on the motion core left behind (the F1 overlay).</summary>
        private StepResult _lastStep;

        /// <summary>What the last step on the motion core left behind (the F1 overlay).</summary>
        public StepResult LastStep => _lastStep;

        /// <summary>
        /// The step of the previous decision on the motion core (UWCreatureMotion.Step),
        /// called by the brain in the middle of its update: the
        /// record moves - eighth, height, tile, heading byte, speed, gravity, pitch, contact
        /// state - and the body follows the record. The tile list is relinked when the tile
        /// changed. The lava burn of the write-back (1 in 5 per moving update) is 1 point of
        /// PLAIN fire on the UWDamageable, charged to nobody (attacker 0); the resistances of
        /// COMOBJ decide in UWHealth. The walls, doors, the player, other creatures, bridges,
        /// ledges, water and lava are all the core's.
        /// </summary>
        internal StepResult RunMotion()
        {
            _lastStep = default(StepResult);

            if (_actor.IsRemoved || _world == null)
                return _lastStep;

            UWCreatureMotion? motion = _world.Motion;

            if (motion == null)
                return _lastStep;

            // The interval that has just elapsed: the picture glides over it.
            int interval = _npc.Interval;

            _lastStep = motion.Step(_npc, _actor.Index, MotionKind());

            // A LYING OBJECT in the collision scan carries a transient index of the world (4096 and
            // up); the brain's door actions and GetObject want the level's master-list index, as a
            // creature's index is. UseDoor on the transient index would find no door, and goblins
            // would stand at closed doors without opening them.
            if (_lastStep.HitObject && _world.TryGetStaticObject(_lastStep.HitObjectIndex, out UWObject? hit))
                _lastStep.HitObjectIndex = hit != null ? IndexOf(hit) : 0;

            if (_lastStep.TileChanged)
                _world.MoveObjectData(_npc, _npc.RecordTileX, _npc.RecordTileY);

            if (_lastStep.LavaBurn)
                _actor.Damage(_actor.View.DamageTarget, UWBlow.Lava(1));

            if (_lastStep.Collided)
                _actor.Trace("step: collided{0}{1}{2}{3}{4}", _lastStep.HitClosedDoor ? ", closed door" : _lastStep.HitObject ? " with object " + _lastStep.HitObjectIndex : "",
                    _lastStep.HeadingDeflected ? ", deflected to " + _npc.FineHeading : "", _lastStep.Stuck ? ", stuck" : "",
                    _lastStep.Drowned ? ", drowned" : "", _lastStep.TouchedCeiling ? ", ceiling" : "");

            _actor.View.PlaceBody(interval);

            return _lastStep;
        }

        private UWCreatureMotion.Kind MotionKind()
        {
            return _actor.HasStats ? UWCreatureMotion.KindOf(_actor.Stats) : UWCreatureMotion.Kind.Land;
        }

        private int IndexOf(UWObject obj)
        {
            UWLevel? level = _actor.Level();

            if (level == null)
                return 0;

            int index = level.Masterlist.IndexOf(obj);

            return index < 0 ? 0 : index;
        }

        // ------------------------------------------------- The ways

        /// <summary>
        /// seg006_1477_1938: the straight tile line from the creature's tile to the destination,
        /// walked one axis at a time (the original tests the three tiles around every step of a
        /// Bresenham walk), each step through the creature's own passability - walker, flier or
        /// swimmer, water, lava against the range budget, closed doors when it could open them.
        /// It is UWTileRoute.StraightLine with this creature's triple test: every tile of the line tested as the
        /// middle of a triple, the destination included, with budget 0 - so water on the way or at
        /// the destination fails it for a land creature, a drop of two levels fails it, a closed
        /// door across the way fails it (deviation 14).
        /// </summary>
        internal bool IsStraightLineClear(int toTileX, int toTileY)
        {
            if (!PrepareRoute())
                return false;

            UWTile? tile = _actor.GetTileAt(_npc.RecordTileX, _npc.RecordTileY);
            int start = tile != null ? tile.FloorHeight >> 4 : _npc.FloorLevel;

            // CLEAR ONLY WHEN CLEAR (crit_head_for_loc: beeline(...) == 1): the line to the own tile
            // (LineSameTile, -1) is none, which a creature arriving home meets.
            return Route.StraightLine(_npc.RecordTileX, _npc.RecordTileY, toTileX, toTileY, start, Traverse.Triple)
                == UWTileRoute.LineClear;
        }

        private UWTileRoute? _route;

        private UWTileRoute Route => _route ?? throw new InvalidOperationException("PrepareRoute comes first.");

        private UWTileTraverse? _traverse;

        private UWTileTraverse Traverse => _traverse ?? throw new InvalidOperationException("PrepareRoute comes first.");

        /// <summary>The level's shared route and triple test with this creature's context: the
        /// handler masks of its kind, its COMOBJ height, its jump bit (table byte 0x0A bit 5).</summary>
        private bool PrepareRoute()
        {
            UWTileTraverse? traverse = _world?.Traverse;

            if (traverse == null)
                return false;

            _route = _world?.Route;
            _traverse = traverse;

            _actor.GetOwnSize(out int radius, out int height);

            traverse.SetCreature(MotionKind(), height,
                _actor.HasStats && (_actor.Stats.RowByte(0x0A) & UWTileTraverse.JumpRowBit) != 0);

            return true;
        }

        /// <summary>
        /// PathFindBetweenTiles of the original (flood_path; UWTileRoute.FindPath with this creature's
        /// triple test): the breadth-first search in the box with the range budget,
        /// the goal next to the start accepted untested, a farther goal tested as the middle of the
        /// final triple; the squares and their jump flags go to the brain, which stores them in one of
        /// the level's sixteen slots and follows them (deviation 14). Every closed door blocks by its
        /// orientation whatever the creature's door skill (UWTileTraverse), as in the original.
        /// </summary>
        internal bool TryFindPath(int fromX, int fromY, int fromHeight, int toTileX, int toTileY, int toHeight,
            int rangeBudget, List<UWTilePos> squares, List<bool> jumps)
        {
            squares.Clear();
            jumps.Clear();

            if (!PrepareRoute())
                return false;

            if (!Route.FindPath(fromX, fromY, fromHeight, toTileX, toTileY, toHeight,
                rangeBudget, Traverse.Triple) || Route.Tiles.Count < 2)
                return false;

            squares.AddRange(Route.Tiles);
            jumps.AddRange(Route.Jumps);

            return true;
        }

        /// <summary>flood_path's range for the ambush: no danger at all.</summary>
        private const int AmbushPathRange = 0;

        /// <summary>
        /// The sleep ambush's path (wander_that_monster, UnderworldExhumed CRITTIME.C): set_critter_vars
        /// for this creature, then flood_path from its tile and height to to at toHeight with
        /// range 0 - the brain's own search (UWTileRoute.FindPath with this creature's triple test)
        /// with no danger allowed: no drop of more than a level, no costly terrain, a closed door
        /// blocked by its orientation alone, whatever the creature's door skill. path gets the
        /// tiles, start first, and heights the height the search left for each (UWTileRoute.HeightAt,
        /// the original's STILES[x][y].height) - the level the creature has there, a bridge's where it
        /// crosses one.
        /// </summary>
        public bool TryGetPathTo(UWTilePos to, int toHeight, List<UWTilePos> path, List<int> heights)
        {
            path.Clear();
            heights.Clear();

            if (!PrepareRoute())
                return false;

            if (!Route.FindPath(_npc.RecordTileX, _npc.RecordTileY, _npc.FloorLevel, to.X, to.Y, toHeight,
                AmbushPathRange, Traverse.Triple))
                return false;

            path.AddRange(Route.Tiles);

            foreach (UWTilePos tile in Route.Tiles)
                heights.Add(Route.HeightAt(tile.X, tile.Y));

            return true;
        }

        // ------------------------------------------------- Set down somewhere else

        // The level's sixteen stored creature paths are the session's, cleared with every level build
        // (ICritterServices.PathSlots).

        /// <summary>
        /// Goal 3's relocation: the record onto the tile centre at floor height, relinked, the body
        /// there at once. UW.EXE checks nothing; here a solid tile or one outside the map refuses
        /// (deviation 37, kept for safety) - a creature inside a wall would be worse than a skipped
        /// jump - and so does the wrong medium for a walker or a swimmer. A DEVIATION SWITCH
        /// (deviations.followerLandsWhereItCanStand, FollowerLandsWhereItCanStand): off, only a tile
        /// outside the map refuses.
        ///
        /// ONE WRITE, HERE: seg007_1798_3E4 (UnderworldExhumed AI.C)
        /// moves the follower to the middle of the tile at the tile's height times eight, a flier too.
        /// The record is written once, at floor height, so the body does not show a flier at its old
        /// height above the floor until the next step.
        /// </summary>
        internal bool Teleport(int tileX, int tileY)
        {
            UWTile? tile = _actor.GetTileAt(tileX, tileY);

            if (tile == null)
                return false;

            if (_actor.Session.Rules.Deviations.FollowerLandsWhereItCanStand)
            {
                if (tile.TileType == UWTile.TileTypeEnum.solid)
                    return false;

                if (!_actor.IsFlying && _actor.IsSwimming != IsWater(tile))
                    return false;
            }

            Relocate(tileX, tileY, 4, 4, (tile.FloorHeight >> 4) << 3);
            _actor.Trace("teleported to {0}/{1}", tileX, tileY);

            return true;
        }

        /// <summary>Our deviation 37 is on by default (the rule set's
        /// deviations.followerLandsWhereItCanStand).</summary>
        public const bool FollowerLandsWhereItCanStand = true;

        private bool IsWater(UWTile tileData)
        {
            DataImport? data = _actor.Data();

            if (data == null)
                return false;

            UWTerrain terrain = data.GameData.Terrain;

            return terrain.IsWaterFloor(tileData.TextureFloor);
        }

        /// <summary>
        /// Sets the creature down on a sub-tile spot (0..7 each) of a tile at a height (zpos) IF IT FITS THERE -
        /// the sleep ambush (UWSleepRules.TryAmbush), as wander_that_monster does it (UnderworldExhumed
        /// CRITTIME.C:348-358): can_place with the creature's kind, ITS OWN INDEX (on its own tile it is not in
        /// its own way), its kind's flier bit and range, then the record onto the tile at exactly that height.
        /// Nothing else is asked.
        ///
        /// The tile's ground is not asked (the original has no rule against a land creature on a water tile here), and the
        /// creature is set down at the given height, not at the TILE's floor: a bridge's tile is
        /// water or a chasm under it, and the height there is the bridge's, so a sleeper across a bridge
        /// (the gray goblin on level 1, 37/24 and 37/25) can come over it.
        /// </summary>
        public bool PlaceAtSpot(UWTilePos tile, int subX, int subY, int zPos, int range)
        {
            IUWWorld? world = _actor.World;

            if (world == null || _npc == null)
                return false;

            if (!world.Objects.CanPlace(_npc.ID, _actor.Index, (tile.X << 3) + (subX & 7), (tile.Y << 3) + (subY & 7), zPos,
                _actor.IsFlying, range))
                return false;

            Relocate(tile.X, tile.Y, subX & 7, subY & 7, zPos);
            _actor.Trace("set down by the sleep ambush on {0}/{1} at {2}/{3}, height {4}", tile.X, tile.Y, subX, subY, zPos);

            return true;
        }

        /// <summary>teleport_critter (uw2 critter/CRITTIME.C:374, G5 part 2: a conversation's teleport_talker): to the spot
        /// and zpos worked out by UWConversationRulesUw2.TeleportCritter, the transient bits 0, 1, 4 and 5 of byte 0x19
        /// cleared. False for a dead creature.</summary>
        public bool TeleportTo(UWTilePos tile, int subX, int subY, int zPos)
        {
            if (_actor.IsDead)
                return false;

            Relocate(tile.X, tile.Y, subX & 7, subY & 7, zPos);
            _npc.TargetConfirmed = false;
            _npc.HeardSomething = false;
            _npc.MadeStand = false;
            _npc.Relentless = false;
            _actor.Trace("teleported by a conversation to {0}/{1} at {2}/{3}, z {4}", tile.X, tile.Y, subX, subY, zPos);

            return true;
        }

        /// <summary>The record onto a tile, eighth and height, the tile list relinked, the body
        /// there at once.</summary>
        private void Relocate(int tileX, int tileY, int fineX, int fineY, int zPos)
        {
            _npc.RecordTileX = tileX;
            _npc.RecordTileY = tileY;
            _npc.FineX = fineX;
            _npc.FineY = fineY;
            _npc.ZPos = zPos & UWObjectRecordCodec.ZPosMask;

            if (_world != null)
                _world.MoveObjectData(_npc, tileX, tileY);

            _actor.View.SetBodyNow();
        }

        /// <summary>
        /// The night's time pass rewrote the record (UWLevelExit.PassTime): the body
        /// stands at the record's spot and facing at once. The pass heals a wounded creature half way
        /// to its kind's average in the record, which the health reads.
        /// </summary>
        public void FollowRecord()
        {
            if (_actor.Health == null || _actor.IsDead)
                return;

            _actor.View.SetBodyNow();

            _actor.Trace("time passed: tile {0}/{1}, facing {2}, hp {3}", _npc.RecordTileX, _npc.RecordTileY,
                _npc.FacingEighth, _npc.HitPoints);
        }

        // ------------------------------------------------- Push

        /// <summary>
        /// A shove - the player walking into the creature (UWPlayerMovement), a missile or thrown thing striking it
        /// (UWSessionMotion.PushObject): the momentum
        /// transfer's write-back on the record (UWCreatureMotion.Push) - the pusher's 16-bit
        /// heading, the speed and the vertical speed in the stepper's units. The creature's next
        /// update moves it that way before its mind decides anew; in the original an opponent can
        /// be pushed away by walking into it, and the core keeps it out of
        /// walls and water on that step.
        /// </summary>
        public void Push(int heading, int speed, int vz)
        {
            if (_actor.IsRemoved || !TakesPush(_actor.Session.Rules, _npc.WhoAmI))
                return;

            UWCreatureMotion.Push(_npc, heading, speed, vz);
            _actor.Trace("pushed: heading {0}, speed {1}", _npc.FineHeading, _npc.Speed);
        }

        /// <summary>Whether a creature with this conversation takes a push under these rules.</summary>
        public static bool TakesPush(UWRules rules, int whoAmI)
        {
            if (rules == null || !rules.Deviations.UnpushableNpcs || whoAmI <= 0)
                return true;

            return Array.IndexOf(rules.Story.UnpushableNpcs, whoAmI) < 0;
        }

        /// <summary>
        /// WHO CANNOT BE PUSHED (a deviation): Judy stands guard on level 5 at the
        /// edge of her ledge, lava below. A push - the player's walk, a creature's bump - carries her over the edge in
        /// one step, at a speed where the land callback no longer stops her: the step after it already sees the drop
        /// and she falls (the GOG original does the same). With her goes the way to the Key of
        /// Love. The creatures on story.unpushableNpcs take no push while deviations.unpushableNpcs is on; nothing
        /// else of them changes, and nothing is written into the save.
        /// </summary>
        public const bool UnpushableNpcsApplied = true;

        /// <summary>Judy's conversation (block 7 name at 23 + 17).</summary>
        public static readonly int[] UnpushableNpcs = { 23 };
    }
}
