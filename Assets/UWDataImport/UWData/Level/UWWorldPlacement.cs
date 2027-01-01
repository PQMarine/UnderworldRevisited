#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PLACEMENT IN EIGHTHS: where a thing put into the world comes to
    /// lie - its tile, its eighth spot, its height - and the spots the original's put_at, drop_around_place and
    /// near_mob_put_at pick, beside UWWorldEdit, which does the slot, the lists and the liquid (Place). The methods that
    /// take world positions (Vector3) are thin wrappers in world units, for the callers that still hold a world
    /// point (the player's drop, a creature's remains, the conversation's place_object at the feet).
    ///
    /// TRANSCRIBED AS IT WAS: every method measures the floor at the same point - the eighth spot's
    /// (UWUnits.SubTileToWorldAxis) for a thing with a spot, the tile's centre for one put in the middle of a tile, the
    /// caller's point for one that comes with a floor height of its own (PlaceAtFloor) - with the same core arithmetic
    /// (UWTileQueries.FloorHeightAt, UWUnits.WorldToZPos), so nothing lies an eighth or a zpos step elsewhere
    /// (self-check group Placement).
    /// </summary>
    public sealed class UWWorldPlacement
    {
        public UWWorldPlacement(UWWorldEdit edit)
        {
            Edit = edit;
        }

        /// <summary>The slots, the lists and the liquid (UWWorldEdit.Place).</summary>
        public UWWorldEdit Edit { get; }

        public UWTileQueries Queries => Edit.Queries;

        public UWLevel? Level => Edit.Level;

        private DataImport? Data => Queries.Data;

        /// <summary>The bodies the fit tests ask (can_place over the running world: the things, the creatures, the
        /// player), asked only when a fit test runs (the Unity host makes its motion world on demand); set by the host.
        /// Without one no spot fits.</summary>
        public Func<IUWMotionWorld?>? MotionWorld { get; set; }

        // ------------------------------------------------- The fit tests (can_place)

        private UWMotionCore? _arrivalCore;

        private IUWMotionWorld? _arrivalWorld;

        /// <summary>A motion core of its own for the fit tests (arrival, scatter, put_at), so no running step's records are
        /// touched; made anew when the world is. Null without a level, data or a motion world.</summary>
        public UWMotionCore? ArrivalCore
        {
            get
            {
                DataImport? data = Data;
                UWCommonObjectProperties? properties = data != null ? data.GameData.CommonObjectProperties : null;
                IUWMotionWorld? world = Level != null && properties != null && MotionWorld != null ? MotionWorld() : null;

                if (world == null || properties == null)
                    return null;

                if (_arrivalCore == null || _arrivalWorld != world)
                {
                    _arrivalWorld = world;
                    _arrivalCore = new UWMotionCore(world, properties);
                }

                return _arrivalCore;
            }
        }

        /// <summary>
        /// can_place as drop_around_place asks it (UnderworldExhumed motion/COLLIDE.C): the object at x, y in eighths and
        /// the coarse height z, as a flier, range 0 - the terrain and every solid object around, the player and the
        /// creatures included (UWMotionCore.CheckIfItemFitsInTile over the motion world's bodies). The object is not in
        /// the world yet: index 0.
        /// </summary>
        public bool ObjectFitsAt(int itemId, int x8, int y8, int z)
        {
            return ObjectFitsAt(itemId, x8, y8, z, true, 0);
        }

        /// <summary>can_place with its last two arguments: flier lets the object hang above what it would rest on,
        /// range is how far it may (plant_seed asks 0 and 0).</summary>
        public bool ObjectFitsAt(int itemId, int x8, int y8, int z, bool flier, int range)
        {
            return ObjectFitsAt(itemId, 0, x8, y8, z, flier, range);
        }

        /// <summary>can_place with its index argument too (curP->index): 0 for an object that is not in the world yet;
        /// the index in the level's list of one that is - the scan passes over it, so it is not in its own way, and a
        /// creature's makes the mover a creature (ObjectCheck's isnpc: the box one narrower, switches passed). The
        /// sleep ambush asks it for the creature it sets down (wander_that_monster, CRITTIME.C:349).</summary>
        public bool ObjectFitsAt(int itemId, int index, int x8, int y8, int z, bool flier, int range)
        {
            return ObjectFitsAt(itemId, index, x8, y8, z, flier, range, out int _);
        }

        /// <summary>can_place for a creature of this level with its own slot, so it is not in its own way: what sends one
        /// home asks it (up_crit, UWLevelExit).</summary>
        public bool CreatureFitsAt(UWNpc npc, int x8, int y8, int z, bool flier, int range)
        {
            return ObjectFitsAt(npc.ID, Math.Max(0, UWAreaWalk.MobileIndexOf(Level, npc)), x8, y8, z, flier, range);
        }

        private bool ObjectFitsAt(int itemId, int index, int x8, int y8, int z, bool flier, int range, out int stand)
        {
            UWMotionCore? core = ArrivalCore;

            stand = 0;

            if (core == null)
                return false;

            List<UWObject?>? list = Level != null ? Level.Masterlist : null;
            bool mobile = index > 0 && index < UWLevArkLayout.MobileCount;
            bool creature = mobile && list != null && index < list.Count && list[index] is UWNpc;

            core.Mover = new UWMotionBody
            {
                Index = index,
                ItemId = itemId,
                XPos = x8 & 7,
                YPos = y8 & 7,
                ZPos = z,
                IsMobile = mobile,
                IsCreature = creature
            };

            return core.CheckIfItemFitsInTile(itemId, index, x8, y8, z, flier, range, out stand, out int _);
        }

        /// <summary>Whether a thing at this height would lie still where the player stands (the player's own body passed over):
        /// the floor no more than its radius below it, or a thing to stand on - what obj_deal asks before it lets it fall
        /// (TerrainCheck with the thing's radius, hits0 bit 3).</summary>
        public bool RestsAtPlayer(int itemId, int x8, int y8, int z)
        {
            UWMotionCore? core = ArrivalCore;

            if (core == null || Data == null || !Data.GameData.CommonObjectProperties.TryGet(itemId, out UWCommonObjectProperties.Entry entry))
                return true;

            core.Mover = new UWMotionBody
            {
                Index = UWLevelActors.PlayerIndex,
                ItemId = itemId,
                XPos = x8 & 7,
                YPos = y8 & 7,
                ZPos = z
            };

            core.CheckIfItemFitsInTile(itemId, UWLevelActors.PlayerIndex, x8, y8, z, true, entry.Radius & 7, out int _, out int state);

            return state != UWMotionTables.ContactAirborne;
        }

        /// <summary>The index a created creature asks can_place with before it is in the world: not 0 (so the mover counts
        /// as a creature, as the original's freshly allocated mobile slot does), below the static slots, and no body's.</summary>
        private const int NewCreatureIndex = -1;

        /// <summary>can_place for a created creature as drop_around_place asks it (flier, range 0) with the copy's own mobile
        /// slot: a creature mover, so its box and every creature's are one narrower (ObjectCheck's isnpc).</summary>
        private bool NewCreatureFitsAt(int itemId, int x8, int y8, int z)
        {
            UWMotionCore? core = ArrivalCore;

            if (core == null)
                return false;

            core.Mover = new UWMotionBody
            {
                Index = NewCreatureIndex,
                ItemId = itemId,
                XPos = x8 & 7,
                YPos = y8 & 7,
                ZPos = z,
                IsMobile = true,
                IsCreature = true
            };

            return core.CheckIfItemFitsInTile(itemId, NewCreatureIndex, x8, y8, z, true, 0, out int _, out int _);
        }

        // ------------------------------------------------- A new thing

        /// <summary>
        /// A new object of this kind with its picture's appearance, not yet in the world, or null without data or a level:
        /// CreateObj (UWObjectFactory) - a caller's count or quality is kept, anything else is CreateObj's own (quality 40,
        /// the stack rule of COMOBJ).
        /// AN ANIMATED OBJECT CARRIES ITS FRAME IN THE OWNER FIELD: add_animobj writes the class's first ANIMO.GR frame
        /// there, and a save must hold the number (a silver tree planted here shows frame 0 in the original).
        /// </summary>
        public UWObject? BuildObject(int objectId, int quantity, int quality)
        {
            DataImport? data = Data;
            UWLevel? level = Level;

            if (data == null || level == null)
                return null;

            UWObject created = data.GameData.ObjectFactory.Create(objectId, quantity > 0 ? quantity : UWObjectFactory.Unset,
                quality >= 0 ? quality : UWObjectFactory.Unset);

            UWObjectClassProperties.AnimationObject animation;

            if (data.GameData.ObjectClassProperties.TryGetAnimationObject(objectId, out animation))
                created.Owner = animation.StartFrame;

            return UWObjectAppearance.Apply(created, data.GameData.Textures, level.TextureInfos) ? created : null;
        }

        /// <summary>
        /// A new object of this kind in the centre of a tile, for what comes into being during play without a template in
        /// the object list. quantity: a count for a stack or 0 for CreateObj's rule; quality 0..63 or -1 for CreateObj's
        /// 40; prepare sets fields on the fresh object before it is placed (the planted silver tree's tenacious bit).
        /// </summary>
        public bool SpawnById(int objectId, int tileX, int tileY, UWWorldEdit.Arrival arrival, int quantity = 0,
            int quality = -1, Action<UWObject>? prepare = null)
        {
            UWObject? created = PrepareNew(objectId, tileX, tileY, quantity, quality, prepare);

            return created != null && PlaceInTile(created, tileX, tileY, arrival);
        }

        /// <summary>SpawnById's object before it is placed: built, prepared, at the tile's centre spot 3/3 and half the
        /// floor height (the fields the placement then writes anew) - for a caller that places it at its own point.</summary>
        public UWObject? PrepareNew(int objectId, int tileX, int tileY, int quantity, int quality,
            Action<UWObject>? prepare)
        {
            UWObject? created = BuildObject(objectId, quantity, quality);

            if (created == null)
                return null;

            prepare?.Invoke(created);

            // Centre of the tile: the sub-tile fields of a freshly built object are 0, and that would be the tile corner.
            created.XPos = 3;
            created.YPos = 3;

            UWTile? tile = Queries.GetTile(tileX, tileY);

            if (tile != null)
                created.ZPos = tile.FloorHeight / 2;

            return created;
        }

        // ------------------------------------------------- Where it lies

        /// <summary>The floor at a spot not yet measured: Resolve measures it at the eighth spot.</summary>
        public const int FloorAtSpot = int.MinValue;

        /// <summary>Where a thing comes to lie, before UWWorldEdit.Place: its tile, eighth spot and zpos, and whether the
        /// liquid there may take it.</summary>
        public struct Spot
        {
            public int TileX;

            public int TileY;

            public int XPos;

            public int YPos;

            public int ZPos;

            public bool CanSink;

            public override string ToString()
            {
                return TileX + "," + TileY + " " + XPos + "/" + YPos + " z" + ZPos + (CanSink ? " sinks" : " dry");
            }
        }

        /// <summary>
        /// THE ONE RULE OF WHERE: a tile that is not solid (and with
        /// requireFlatFloor not a slope or a diagonal), the floor's zpos given or measured at the eighth spot
        /// (FloorAtSpot), a height above it kept (a template's, what can_place stood it on, a thing come to rest:
        /// minimumZPos) - and a thing above the floor does not sink, on a bridge over the water it stays dry. False when
        /// the tile refuses it. Places nothing (self-check group Placement asks it on every tile).
        /// </summary>
        public bool Resolve(int tileX, int tileY, int xPos, int yPos, int floorZPos, bool requireFlatFloor,
            bool canSinkInLiquid, int minimumZPos, out Spot spot)
        {
            spot = default(Spot);

            UWLevel? level = Level;
            UWTile? tile = level != null ? level.GetTile(tileX, tileY) : null;

            if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                return false;

            if (requireFlatFloor && UWTileQueries.IsUnevenFloor(tile.TileType))
                return false;

            int maskedXPos = xPos & 7;
            int maskedYPos = yPos & 7;
            int zPos = floorZPos != FloorAtSpot ? floorZPos
                : UWUnits.WorldToZPos(UWTileQueries.FloorHeightAt(tile, UWUnits.SubTileToWorldAxis(tileX, maskedXPos),
                    UWUnits.SubTileToWorldAxis(tileY, maskedYPos), tileX, tileY));

            bool aboveFloor = minimumZPos > zPos;

            spot = new Spot
            {
                TileX = tileX,
                TileY = tileY,
                XPos = maskedXPos,
                YPos = maskedYPos,
                ZPos = aboveFloor ? minimumZPos : zPos,
                CanSink = canSinkInLiquid && !aboveFloor
            };

            return true;
        }

        /// <summary>The spot PlaceInTile resolves: the eighth nearest the tile's centre, the floor measured at the centre
        /// itself.</summary>
        public bool ResolveInTile(int tileX, int tileY, out Spot spot)
        {
            float x = UWUnits.TileCentreToWorldAxis(tileX);
            float z = UWUnits.TileCentreToWorldAxis(tileY);

            return Resolve(tileX, tileY, UWTileQueries.WorldToSubTile(x, tileX), UWTileQueries.WorldToSubTile(z, tileY),
                FloorZPosAtPoint(tileX, tileY, x, z), false, true, -1, out spot);
        }

        /// <summary>Resolve, then UWWorldEdit.Place: the slot, the lists and the liquid are its; where in the tile's list it
        /// goes is arrival's (inPlaceAt for InPlace).</summary>
        private bool Place(UWObject obj, int tileX, int tileY, int xPos, int yPos, int floorZPos,
            UWWorldEdit.Arrival arrival, bool requireFlatFloor, bool canSinkInLiquid, int minimumZPos, int inPlaceAt)
        {
            return Resolve(tileX, tileY, xPos, yPos, floorZPos, requireFlatFloor, canSinkInLiquid, minimumZPos,
                    out Spot spot)
                && Place(obj, spot, arrival, inPlaceAt);
        }

        private bool Place(UWObject obj, Spot spot, UWWorldEdit.Arrival arrival, int inPlaceAt)
        {
            return Edit.Place(obj, spot.TileX, spot.TileY, spot.XPos, spot.YPos, spot.ZPos, spot.CanSink, arrival,
                inPlaceAt) != UWWorldEdit.PlaceResult.Refused;
        }

        /// <summary>A thing at an eighth spot of a tile, on the floor there (or at minimumZPos above it).</summary>
        public bool PlaceAt(UWObject obj, int tileX, int tileY, int xPos, int yPos, UWWorldEdit.Arrival arrival,
            bool requireFlatFloor = false, bool canSinkInLiquid = true, int minimumZPos = -1, int inPlaceAt = -1)
        {
            return Place(obj, tileX, tileY, xPos, yPos, FloorAtSpot, arrival, requireFlatFloor,
                canSinkInLiquid, minimumZPos, inPlaceAt);
        }

        /// <summary>A thing at an eighth spot with the floor's zpos measured by the caller - at a point between the spots
        /// (a drop, a tile's centre: FloorZPosAtPoint).</summary>
        public bool PlaceAtFloor(UWObject obj, int tileX, int tileY, int xPos, int yPos, int floorZPos,
            UWWorldEdit.Arrival arrival, bool requireFlatFloor = false, bool canSinkInLiquid = true,
            int minimumZPos = -1, int inPlaceAt = -1)
        {
            return Place(obj, tileX, tileY, xPos, yPos, floorZPos, arrival, requireFlatFloor,
                canSinkInLiquid, minimumZPos, inPlaceAt);
        }

        /// <summary>The floor's zpos at a world point within a tile (UWTileQueries.FloorHeightAt, on a slope between its
        /// edges) - what PlaceAtFloor takes; 0 outside the level.</summary>
        public int FloorZPosAtPoint(int tileX, int tileY, float worldX, float worldZ)
        {
            UWTile? tile = Level != null ? Level.GetTile(tileX, tileY) : null;

            return tile != null ? UWUnits.WorldToZPos(UWTileQueries.FloorHeightAt(tile, worldX, worldZ, tileX, tileY)) : 0;
        }

        /// <summary>
        /// A thing in the centre of a tile (create traps that give a target tile): the eighth spot nearest the centre, the
        /// floor measured at the centre itself.
        /// </summary>
        public bool PlaceInTile(UWObject obj, int tileX, int tileY, UWWorldEdit.Arrival arrival)
        {
            return ResolveInTile(tileX, tileY, out Spot spot) && Place(obj, spot, arrival, -1);
        }

        /// <summary>
        /// For a_create_object trap: the copy keeps the template's spot in the tile and HEIGHT and only moves to the new
        /// tile (TriggerCreateObjectTrap: CopyArray, then MoveObjectToCoordinates with tile times 8 plus the template's
        /// xpos/ypos and its zpos); nothing ends up below the floor, nothing sinks. Garamon's ghost, whose template stands
        /// at ZPos 24, floats in the original. AT THE TAIL of the tile's list (PutDown): the trap's put_at with
        /// stay_centered, whose first spot is this one, and the conversation's place_object at a square append.
        /// </summary>
        public bool PlaceAtTemplate(UWObject obj, int tileX, int tileY)
        {
            return PlaceAt(obj, tileX, tileY, obj.XPos, obj.YPos, UWWorldEdit.Arrival.PutDown,
                false, true, obj.ZPos);
        }

        /// <summary>A thing come to rest on the motion core (UWSessionMotion.PlaceAtRest): at the record's eighth and height
        /// - the core has already decided that the liquid did not take it, so no sinking here. arrival: Landed for the
        /// motion core (mob_to_static's Obj_Add, the head), InPlace with inPlaceAt for a thing that only changed its id
        /// where it lay.</summary>
        public bool PlaceResting(UWObject obj, int tileX, int tileY, UWWorldEdit.Arrival arrival, int inPlaceAt = -1)
        {
            return PlaceAt(obj, tileX, tileY, obj.XPos, obj.YPos, arrival, false, false,
                obj.ZPos, inPlaceAt);
        }

        /// <summary>put_at's culling range when no spot fits (Obj_Elem_Fate(10, obj), motion/COLLIDE.C).</summary>
        public const int PutAtCullRange = 10;

        /// <summary>
        /// PUT_AT WITH STAY_CENTERED AT THE TEMPLATE'S SPOT (TRAP_CREATE_OBJECT, uw1 event/TRIGGER.C:316, motion/COLLIDE.C
        /// drop_around_place; rats made on level 3 do not stand in one spot): the template's own fine spot and
        /// height first, then up to 23 random spots within range eighths, each axis on its own; the first that can_place
        /// accepts takes it, at the tail of its tile's list. When none does, the culling test (Obj_Elem_Fate(10) over the
        /// object and what it holds) decides, and a copy it spares goes on the point at the head of the list. A creature
        /// copy asks as a creature mover (its own mobile slot; UW2's castle guards).
        /// </summary>
        public bool PutAtTemplate(UWObject obj, int tileX, int tileY, int range)
        {
            if (Level == null)
                return false;

            int z = obj.ZPos;
            int centreX = (tileX << 3) + obj.XPos;
            int centreY = (tileY << 3) + obj.YPos;
            UWWorldEdit.Arrival arrival = UWWorldEdit.Arrival.PutDown;
            bool creature = obj is UWNpc;

            if (!Edit.Queries.Session.ScatterRules.TryPickSpot(centreX, centreY, range,
                (x, y) => creature ? NewCreatureFitsAt(obj.ID, x, y, z) : ObjectFitsAt(obj.ID, x, y, z),
                out int foundX, out int foundY, true))
            {
                DataImport? data = Data;

                if (Edit.Queries.Session.ObjectLimitRules.Culls(obj, PutAtCullRange, data != null ? data.GameData.CommonObjectProperties : null,
                    Level.Masterlist))
                    return false;

                arrival = UWWorldEdit.Arrival.PutAtPoint;
            }

            return PlaceAt(obj, foundX >> 3, foundY >> 3, foundX & 7, foundY & 7, arrival, false, true, z);
        }

        /// <summary>
        /// PUT_AT AROUND A POINT (motion/COLLIDE.C near_mob_put_at, drop_around_place): up to 24 random spots within range eighths
        /// of the point, the first where can_place takes the thing at height z, at the tail of its tile's list. Without one the
        /// culling test (Obj_Elem_Fate(10)) decides: the thing is gone, or it lies on the point, at the head of the list. Where
        /// obj_deal would let it fall it lies at once on what it would come to rest on - the floor, a bridge, a table.
        /// </summary>
        public bool PutAtPoint(UWObject obj, int x8, int y8, int z, int range)
        {
            if (Level == null)
                return false;

            UWWorldEdit.Arrival arrival = UWWorldEdit.Arrival.PutDown;

            if (!Edit.Queries.Session.ScatterRules.TryPickSpot(x8, y8, range, (x, y) => ObjectFitsAt(obj.ID, x, y, z),
                out int foundX, out int foundY))
            {
                if (Edit.Queries.Session.ObjectLimitRules.Culls(obj, PutAtCullRange, Data?.GameData.CommonObjectProperties, Level.Masterlist))
                    return false;

                arrival = UWWorldEdit.Arrival.PutAtPoint;
            }

            return PlaceAt(obj, foundX >> 3, foundY >> 3, foundX & 7, foundY & 7, arrival, false, true, ThingUnder(obj.ID, foundX, foundY, z));
        }

        /// <summary>The top of the thing a new one at this spot and height would come to rest on, -1 for the floor.</summary>
        private int ThingUnder(int itemId, int x8, int y8, int z)
        {
            return ObjectFitsAt(itemId, 0, x8, y8, z, true, 0, out int stand) && ArrivalCore?.StoodOnRecord >= 0 ? stand : -1;
        }

        /// <summary>Whether a thing may be put down in this tile - PlaceAt's tile tests without placing anything, so the
        /// caller can still change the thing (put out a light) before it appears.</summary>
        public bool CanDropAt(int tileX, int tileY, bool requireFlatFloor)
        {
            UWTile? at = Level != null ? Level.GetTile(tileX, tileY) : null;

            if (at == null || at.TileType == UWTile.TileTypeEnum.solid)
                return false;

            return !requireFlatFloor || !UWTileQueries.IsUnevenFloor(at.TileType);
        }

        // ------------------------------------------------- Around a point (UWScatterRules)

        /// <summary>
        /// Puts an object down AROUND a point in eighths as the original spills a creature's loot and remains
        /// (UWScatterRules): up to 24 spots within the radius, each axis rolled on its own, the first that fits - which may
        /// lie in a neighbouring tile; if none fits, the culling test either takes the object or it lies on the point
        /// itself. Returns false when the object is gone.
        ///
        /// FITS is the tile part of the original's test (UWPlacement.FootprintFits: inside the level, not solid, in the open
        /// half of a diagonal, a floor no higher than the point - pointHeight, the point's height in world units).
        ///
        /// fallbackTile: where the object goes (the middle of that tile) if even the point is refused - the original has
        /// no such case; ours can meet it when a body's position stands over a wall's tile.
        /// stayCentered, noCull: drop_around_place's stay_centered and put_at's nocull (place_object at the feet).
        /// THE ORDER IN THE LIST: a spot found joins its tile's list at the tail (Obj_AddEnd); the point itself,
        /// when no spot fitted, at the head (put_at's Obj_Add).
        /// avoidWorldContainers: a spot keeps the two radii away from any barrel, chest or nightstand in its tile (nothing
        /// from a spilled barrel comes to rest on the next one).
        /// fitsLikeCanPlace: the whole of drop_around_place's test, can_place at z - the rock hammer's pieces.
        /// </summary>
        public bool ScatterAround(UWObject obj, int centreX8, int centreY8, float pointHeight, int radiusEighths,
            UWTilePos? fallbackTile = null, bool avoidWorldContainers = false, bool stayCentered = false,
            bool noCull = false, bool fitsLikeCanPlace = false, int z = 0)
        {
            UWTileQueries queries = Queries;

            if (Level == null || queries == null)
                return false;

            UWWorldEdit.Arrival arrival = UWWorldEdit.Arrival.PutDown;

            if (!queries.TryScatter(centreX8, centreY8, radiusEighths, queries.ObjectRadius(obj.ID),
                pointHeight, ScatterAlsoFits(obj.ID, avoidWorldContainers, fitsLikeCanPlace, z),
                out int x, out int y, stayCentered))
            {
                if (!noCull && queries.Culls(obj.ID, obj.StackCount))
                    return false;

                arrival = UWWorldEdit.Arrival.PutAtPoint;
            }

            if (PlaceAt(obj, x >> 3, y >> 3, x & 7, y & 7, arrival))
                return true;

            return fallbackTile.HasValue
                && PlaceInTile(obj, fallbackTile.Value.X, fallbackTile.Value.Y, UWWorldEdit.Arrival.PutAtPoint);
        }

        /// <summary>A new object of this kind put down around a point (ScatterAround); owner, when given, goes into word 3
        /// bits 0-6 (the kind of a corpse, build_corpse).</summary>
        public bool ScatterNewAround(int objectId, int quantity, int quality, int centreX8, int centreY8,
            float pointHeight, int radiusEighths, UWTilePos? fallbackTile = null, int owner = -1)
        {
            UWObject? created = BuildObject(objectId, quantity, quality);

            if (created != null && owner >= 0)
                created.Owner = (ushort)(owner & 0x3F);

            return created != null && ScatterAround(created, centreX8, centreY8, pointHeight, radiusEighths, fallbackTile);
        }

        /// <summary>The extra test of a scatter spot: the container clearance, can_place, both or none.</summary>
        private Func<int, int, bool>? ScatterAlsoFits(int itemId, bool avoidWorldContainers, bool fitsLikeCanPlace, int z)
        {
            if (!avoidWorldContainers && !fitsLikeCanPlace)
                return null;

            return (x, y) => (!avoidWorldContainers || ClearOfWorldContainers(x, y, itemId))
                && (!fitsLikeCanPlace || ObjectFitsAt(itemId, x, y, z));
        }

        /// <summary>Whether a spot in eighths keeps clear of the world containers in its tile: the horizontal distance to
        /// the nearest barrel, chest or nightstand at least the two radii (UWTileQueries.PlacementRadius, in world units).</summary>
        private bool ClearOfWorldContainers(int x, int y, int objectId)
        {
            UWTileQueries queries = Queries;
            float clearance = (queries.PlacementRadius(objectId)
                + queries.PlacementRadius(UWObjectMechanics.BarrelObjectId)) * UWWorldScale.SubTileStep;

            return DistanceToWorldContainer(x >> 3, y >> 3, UWUnits.EighthsToWorldAxis(x), UWUnits.EighthsToWorldAxis(y))
                >= clearance;
        }

        /// <summary>Distance to the nearest barrel, chest or nightstand in this tile, measured horizontally; huge if there is
        /// none.</summary>
        private float DistanceToWorldContainer(int tileX, int tileY, float spotX, float spotZ)
        {
            UWTile? tile = Level != null ? Level.GetTile(tileX, tileY) : null;

            if (tile == null)
                return float.MaxValue;

            float nearest = float.MaxValue;

            foreach (UWObject other in tile.ObjectsInTile)
            {
                if (other == null || !UWObjectMechanics.IsWorldContainer(other.ID))
                    continue;

                UWVector3 at = UWDrawnPlace.Spot(tileX, tileY, other);
                float dx = at.X - spotX;
                float dz = at.Z - spotZ;
                float distance = (float)Math.Sqrt((dx * dx) + (dz * dz));

                if (distance < nearest)
                    nearest = distance;
            }

            return nearest;
        }
    }
}
