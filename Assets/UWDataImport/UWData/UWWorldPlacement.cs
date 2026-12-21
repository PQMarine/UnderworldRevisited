using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE PLACEMENT IN EIGHTHS (cleanup plan 2, phase G step G-a3, 2026-12-17): where a thing put into the world comes to
	/// lie - its tile, its eighth spot, its height - and the spots the original's put_at, drop_around_place and
	/// near_mob_put_at pick, beside UWWorldEdit, which does the slot, the lists and the liquid (Place). Until G-a3 this
	/// was UWLevelLoader's spawn family, which took world positions (Vector3) and turned them into eighths and zpos
	/// before UWWorldEdit.Place; its methods are thin wrappers in world units now, for the callers that still hold a world
	/// point (the player's drop, a creature's remains, the conversation's place_object at the feet) until they move
	/// (phase G steps G-b and G-c).
	///
	/// TRANSCRIBED AS IT WAS: every method measures the floor at the same point the loader did - the eighth spot's
	/// (UWUnits.SubTileToWorldAxis) for a thing with a spot, the tile's centre for one put in the middle of a tile, the
	/// caller's point for one that comes with a floor height of its own (PlaceAtFloor) - with the same core arithmetic
	/// (UWTileQueries.FloorHeightAt, UWUnits.WorldToZPos), so nothing lies an eighth or a zpos step elsewhere than
	/// before (self-check group Placement).
	/// </summary>
	public sealed class UWWorldPlacement
	{
		public UWWorldPlacement(UWWorldEdit pOEdit)
		{
			Edit = pOEdit;
		}

		/// <summary>The slots, the lists and the liquid (UWWorldEdit.Place).</summary>
		public UWWorldEdit Edit { get; }

		public UWTileQueries Queries => Edit != null ? Edit.Queries : null;

		public UWLevel Level => Edit != null ? Edit.Level : null;

		private DataImport fData => Queries != null ? Queries.Data : null;

		/// <summary>The bodies the fit tests ask (can_place over the running world: the things, the creatures, the
		/// player), asked only when a fit test runs (the Unity host makes its motion world on demand); set by the host.
		/// Without one no spot fits.</summary>
		public Func<IUWMotionWorld> MotionWorld { get; set; }

		// ------------------------------------------------- The fit tests (can_place)

		private UWMotionCore mOArrivalCore;

		private IUWMotionWorld mOArrivalWorld;

		/// <summary>A motion core of its own for the fit tests (arrival, scatter, put_at), so no running step's records are
		/// touched; made anew when the world is. Null without a level, data or a motion world.</summary>
		public UWMotionCore ArrivalCore
		{
			get
			{
				DataImport lOData = fData;
				UWCommonObjectProperties lOProperties = lOData != null ? lOData.CommonObjectProperties : null;
				IUWMotionWorld lOWorld = Level != null && lOProperties != null && MotionWorld != null ? MotionWorld() : null;

				if (lOWorld == null)
					return null;

				if (mOArrivalCore == null || mOArrivalWorld != lOWorld)
				{
					mOArrivalWorld = lOWorld;
					mOArrivalCore = new UWMotionCore(lOWorld, lOProperties);
				}

				return mOArrivalCore;
			}
		}

		/// <summary>
		/// can_place as drop_around_place asks it (UnderworldExhumed motion/COLLIDE.C): the object at x, y in eighths and
		/// the coarse height z, as a flier, range 0 - the terrain and every solid object around, the player and the
		/// creatures included (UWMotionCore.CheckIfItemFitsInTile over the motion world's bodies). The object is not in
		/// the world yet: index 0.
		/// </summary>
		public bool ObjectFitsAt(int piItemId, int piX8, int piY8, int piZ)
		{
			return ObjectFitsAt(piItemId, piX8, piY8, piZ, true, 0);
		}

		/// <summary>can_place with its last two arguments: pbFlier lets the object hang above what it would rest on,
		/// piRange is how far it may (plant_seed asks 0 and 0).</summary>
		public bool ObjectFitsAt(int piItemId, int piX8, int piY8, int piZ, bool pbFlier, int piRange)
		{
			return ObjectFitsAt(piItemId, 0, piX8, piY8, piZ, pbFlier, piRange);
		}

		/// <summary>can_place with its index argument too (curP->index): 0 for an object that is not in the world yet;
		/// the index in the level's list of one that is - the scan passes over it, so it is not in its own way, and a
		/// creature's makes the mover a creature (ObjectCheck's isnpc: the box one narrower, switches passed). The
		/// sleep ambush asks it for the creature it sets down (wander_that_monster, CRITTIME.C:349).</summary>
		public bool ObjectFitsAt(int piItemId, int piIndex, int piX8, int piY8, int piZ, bool pbFlier, int piRange)
		{
			UWMotionCore lOCore = ArrivalCore;

			if (lOCore == null)
				return false;

			List<UWObject> lOList = Level != null ? Level.Masterlist : null;
			bool lbMobile = piIndex > 0 && piIndex < UWLevArkLayout.MobileCount;
			bool lbCreature = lbMobile && lOList != null && piIndex < lOList.Count && lOList[piIndex] is UWNpc;

			lOCore.Mover = new UWMotionBody
			{
				Index = piIndex,
				ItemId = piItemId,
				XPos = piX8 & 7,
				YPos = piY8 & 7,
				ZPos = piZ,
				IsMobile = lbMobile,
				IsCreature = lbCreature
			};

			return lOCore.CheckIfItemFitsInTile(piItemId, piIndex, piX8, piY8, piZ, pbFlier, piRange, out int _, out int _);
		}

		/// <summary>The index a created creature asks can_place with before it is in the world: not 0 (so the mover counts
		/// as a creature, as the original's freshly allocated mobile slot does), below the static slots, and no body's.</summary>
		private const int NewCreatureIndex = -1;

		/// <summary>can_place for a created creature as drop_around_place asks it (flier, range 0) with the copy's own mobile
		/// slot: a creature mover, so its box and every creature's are one narrower (ObjectCheck's isnpc).</summary>
		private bool fNewCreatureFitsAt(int piItemId, int piX8, int piY8, int piZ)
		{
			UWMotionCore lOCore = ArrivalCore;

			if (lOCore == null)
				return false;

			lOCore.Mover = new UWMotionBody
			{
				Index = NewCreatureIndex,
				ItemId = piItemId,
				XPos = piX8 & 7,
				YPos = piY8 & 7,
				ZPos = piZ,
				IsMobile = true,
				IsCreature = true
			};

			return lOCore.CheckIfItemFitsInTile(piItemId, NewCreatureIndex, piX8, piY8, piZ, true, 0, out int _, out int _);
		}

		// ------------------------------------------------- A new thing

		/// <summary>
		/// A new object of this kind with its picture's appearance, not yet in the world, or null without data or a level:
		/// CreateObj (UWObjectFactory) - a caller's count or quality is kept, anything else is CreateObj's own (quality 40,
		/// the stack rule of COMOBJ; until 2026-10-12 a quality of minus one meant 0 and a count of 0 no quantity bit).
		/// AN ANIMATED OBJECT CARRIES ITS FRAME IN THE OWNER FIELD: add_animobj writes the class's first ANIMO.GR frame
		/// there, and a save must hold the number (a silver tree planted here showed frame 0 in the original, 2026-10-11).
		/// </summary>
		public UWObject BuildObject(int piObjectId, int piQuantity, int piQuality)
		{
			DataImport lOData = fData;
			UWLevel lOLevel = Level;

			if (lOData == null || lOLevel == null)
				return null;

			UWObject lOObject = UWObjectFactory.Create(piObjectId, lOData.CommonObjectProperties,
				piQuantity > 0 ? piQuantity : UWObjectFactory.Unset, piQuality >= 0 ? piQuality : UWObjectFactory.Unset);

			UWObjectClassProperties.AnimationObject lOAnimation;

			if (lOData.ObjectClassProperties != null && lOData.ObjectClassProperties.TryGetAnimationObject(piObjectId, out lOAnimation))
				lOObject.Owner = lOAnimation.StartFrame;

			return UWObjectAppearance.Apply(lOObject, lOData.Textures, lOLevel.TextureInfos) ? lOObject : null;
		}

		/// <summary>
		/// A new object of this kind in the centre of a tile, for what comes into being during play without a template in
		/// the object list. piQuantity: a count for a stack or 0 for CreateObj's rule; piQuality 0..63 or -1 for CreateObj's
		/// 40; pOPrepare sets fields on the fresh object before it is placed (the planted silver tree's tenacious bit).
		/// </summary>
		public bool SpawnById(int piObjectId, int piTileX, int piTileY, UWWorldEdit.Arrival peArrival, int piQuantity = 0,
			int piQuality = -1, Action<UWObject> pOPrepare = null)
		{
			UWObject lOObject = PrepareNew(piObjectId, piTileX, piTileY, piQuantity, piQuality, pOPrepare);

			return lOObject != null && PlaceInTile(lOObject, piTileX, piTileY, peArrival);
		}

		/// <summary>SpawnById's object before it is placed: built, prepared, at the tile's centre spot 3/3 and half the
		/// floor height (the fields the placement then writes anew) - for a caller that places it at its own point.</summary>
		public UWObject PrepareNew(int piObjectId, int piTileX, int piTileY, int piQuantity, int piQuality,
			Action<UWObject> pOPrepare)
		{
			UWObject lOObject = BuildObject(piObjectId, piQuantity, piQuality);

			if (lOObject == null)
				return null;

			pOPrepare?.Invoke(lOObject);

			// Centre of the tile: the sub-tile fields of a freshly built object are 0, and that would be the tile corner.
			lOObject.XPos = 3;
			lOObject.YPos = 3;

			UWTile lOTile = Level.GetTile(piTileX, piTileY);

			if (lOTile != null)
				lOObject.ZPos = lOTile.FloorHeight / 2;

			return lOObject;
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
		/// THE ONE RULE OF WHERE (the loader's fSpawnObjectAt until G-a3): a tile that is not solid (and with
		/// pbRequireFlatFloor not a slope or a diagonal), the floor's zpos given or measured at the eighth spot
		/// (FloorAtSpot), a height above it kept (a template's, what can_place stood it on, a thing come to rest:
		/// piMinimumZPos) - and a thing above the floor does not sink, on a bridge over the water it stays dry. False when
		/// the tile refuses it. Places nothing (self-check group Placement asks it on every tile).
		/// </summary>
		public bool Resolve(int piTileX, int piTileY, int piXPos, int piYPos, int piFloorZPos, bool pbRequireFlatFloor,
			bool pbCanSinkInLiquid, int piMinimumZPos, out Spot pOSpot)
		{
			pOSpot = default(Spot);

			UWLevel lOLevel = Level;
			UWTile lOTile = lOLevel != null ? lOLevel.GetTile(piTileX, piTileY) : null;

			if (lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid)
				return false;

			if (pbRequireFlatFloor && UWTileQueries.IsUnevenFloor(lOTile.TileType))
				return false;

			int liXPos = piXPos & 7;
			int liYPos = piYPos & 7;
			int liZPos = piFloorZPos != FloorAtSpot ? piFloorZPos
				: UWUnits.WorldToZPos(UWTileQueries.FloorHeightAt(lOTile, UWUnits.SubTileToWorldAxis(piTileX, liXPos),
					UWUnits.SubTileToWorldAxis(piTileY, liYPos), piTileX, piTileY));

			bool lbAboveFloor = piMinimumZPos > liZPos;

			pOSpot = new Spot
			{
				TileX = piTileX,
				TileY = piTileY,
				XPos = liXPos,
				YPos = liYPos,
				ZPos = lbAboveFloor ? piMinimumZPos : liZPos,
				CanSink = pbCanSinkInLiquid && !lbAboveFloor
			};

			return true;
		}

		/// <summary>The spot PlaceInTile resolves: the eighth nearest the tile's centre, the floor measured at the centre
		/// itself.</summary>
		public bool ResolveInTile(int piTileX, int piTileY, out Spot pOSpot)
		{
			float lfX = UWUnits.TileCentreToWorldAxis(piTileX);
			float lfZ = UWUnits.TileCentreToWorldAxis(piTileY);

			return Resolve(piTileX, piTileY, UWTileQueries.WorldToSubTile(lfX, piTileX), UWTileQueries.WorldToSubTile(lfZ, piTileY),
				FloorZPosAtPoint(piTileX, piTileY, lfX, lfZ), false, true, -1, out pOSpot);
		}

		/// <summary>Resolve, then UWWorldEdit.Place: the slot, the lists and the liquid are its; where in the tile's list it
		/// goes is peArrival's (piInPlaceAt for InPlace).</summary>
		private bool fPlace(UWObject pOObject, int piTileX, int piTileY, int piXPos, int piYPos, int piFloorZPos,
			UWWorldEdit.Arrival peArrival, bool pbRequireFlatFloor, bool pbCanSinkInLiquid, int piMinimumZPos, int piInPlaceAt)
		{
			return pOObject != null
				&& Resolve(piTileX, piTileY, piXPos, piYPos, piFloorZPos, pbRequireFlatFloor, pbCanSinkInLiquid, piMinimumZPos,
					out Spot lOSpot)
				&& fPlace(pOObject, lOSpot, peArrival, piInPlaceAt);
		}

		private bool fPlace(UWObject pOObject, Spot pOSpot, UWWorldEdit.Arrival peArrival, int piInPlaceAt)
		{
			return Edit.Place(pOObject, pOSpot.TileX, pOSpot.TileY, pOSpot.XPos, pOSpot.YPos, pOSpot.ZPos, pOSpot.CanSink, peArrival,
				piInPlaceAt) != UWWorldEdit.PlaceResult.Refused;
		}

		/// <summary>A thing at an eighth spot of a tile, on the floor there (or at piMinimumZPos above it).</summary>
		public bool PlaceAt(UWObject pOObject, int piTileX, int piTileY, int piXPos, int piYPos, UWWorldEdit.Arrival peArrival,
			bool pbRequireFlatFloor = false, bool pbCanSinkInLiquid = true, int piMinimumZPos = -1, int piInPlaceAt = -1)
		{
			return fPlace(pOObject, piTileX, piTileY, piXPos, piYPos, FloorAtSpot, peArrival, pbRequireFlatFloor,
				pbCanSinkInLiquid, piMinimumZPos, piInPlaceAt);
		}

		/// <summary>A thing at an eighth spot with the floor's zpos measured by the caller - at a point between the spots
		/// (a drop, a tile's centre); the loader's world-unit wrappers measure it with UWTileQueries.FloorHeightAt.</summary>
		public bool PlaceAtFloor(UWObject pOObject, int piTileX, int piTileY, int piXPos, int piYPos, int piFloorZPos,
			UWWorldEdit.Arrival peArrival, bool pbRequireFlatFloor = false, bool pbCanSinkInLiquid = true,
			int piMinimumZPos = -1, int piInPlaceAt = -1)
		{
			return fPlace(pOObject, piTileX, piTileY, piXPos, piYPos, piFloorZPos, peArrival, pbRequireFlatFloor,
				pbCanSinkInLiquid, piMinimumZPos, piInPlaceAt);
		}

		/// <summary>The floor's zpos at a world point within a tile (UWTileQueries.FloorHeightAt, on a slope between its
		/// edges) - what PlaceAtFloor takes; 0 outside the level.</summary>
		public int FloorZPosAtPoint(int piTileX, int piTileY, float pfWorldX, float pfWorldZ)
		{
			UWTile lOTile = Level != null ? Level.GetTile(piTileX, piTileY) : null;

			return lOTile != null ? UWUnits.WorldToZPos(UWTileQueries.FloorHeightAt(lOTile, pfWorldX, pfWorldZ, piTileX, piTileY)) : 0;
		}

		/// <summary>
		/// A thing in the centre of a tile (create traps that give a target tile): the eighth spot nearest the centre, the
		/// floor measured at the centre itself.
		/// </summary>
		public bool PlaceInTile(UWObject pOObject, int piTileX, int piTileY, UWWorldEdit.Arrival peArrival)
		{
			return pOObject != null && ResolveInTile(piTileX, piTileY, out Spot lOSpot) && fPlace(pOObject, lOSpot, peArrival, -1);
		}

		/// <summary>
		/// For a_create_object trap: the copy keeps the template's spot in the tile and HEIGHT and only moves to the new
		/// tile (TriggerCreateObjectTrap: CopyArray, then MoveObjectToCoordinates with tile times 8 plus the template's
		/// xpos/ypos and its zpos); nothing ends up below the floor, nothing sinks. Garamon's ghost, whose template stands
		/// at ZPos 24, floats in the original (2026-09-13). AT THE TAIL of the tile's list (PutDown): the trap's put_at with
		/// stay_centered, whose first spot is this one, and the conversation's place_object at a square append.
		/// </summary>
		public bool PlaceAtTemplate(UWObject pOObject, int piTileX, int piTileY)
		{
			return pOObject != null && PlaceAt(pOObject, piTileX, piTileY, pOObject.XPos, pOObject.YPos, UWWorldEdit.Arrival.PutDown,
				false, true, pOObject.ZPos);
		}

		/// <summary>A thing come to rest on the motion core (UWMotionHost.PlaceAtRest): at the record's eighth and height
		/// - the core has already decided that the liquid did not take it, so no sinking here. peArrival: Landed for the
		/// motion core (mob_to_static's Obj_Add, the head), InPlace with piInPlaceAt for a thing that only changed its id
		/// where it lay.</summary>
		public bool PlaceResting(UWObject pOObject, int piTileX, int piTileY, UWWorldEdit.Arrival peArrival, int piInPlaceAt = -1)
		{
			return pOObject != null && PlaceAt(pOObject, piTileX, piTileY, pOObject.XPos, pOObject.YPos, peArrival, false, false,
				pOObject.ZPos, piInPlaceAt);
		}

		/// <summary>put_at's culling range when no spot fits (Obj_Elem_Fate(10, obj), motion/COLLIDE.C).</summary>
		public const int PutAtCullRange = 10;

		/// <summary>
		/// PUT_AT WITH STAY_CENTERED AT THE TEMPLATE'S SPOT (TRAP_CREATE_OBJECT, uw1 event/TRIGGER.C:316, motion/COLLIDE.C
		/// drop_around_place; reported 2026-11-05, rats made on level 3 stood in one spot): the template's own fine spot and
		/// height first, then up to 23 random spots within piRange eighths, each axis on its own; the first that can_place
		/// accepts takes it, at the tail of its tile's list. When none does, the culling test (Obj_Elem_Fate(10) over the
		/// object and what it holds) decides, and a copy it spares goes on the point at the head of the list. A creature
		/// copy asks as a creature mover (its own mobile slot; UW2's castle guards, hand test 353).
		/// </summary>
		public bool PutAtTemplate(UWObject pOObject, int piTileX, int piTileY, int piRange)
		{
			if (pOObject == null || Level == null)
				return false;

			int liZ = pOObject.ZPos;
			int liCentreX = (piTileX << 3) + pOObject.XPos;
			int liCentreY = (piTileY << 3) + pOObject.YPos;
			UWWorldEdit.Arrival leArrival = UWWorldEdit.Arrival.PutDown;
			bool lbCreature = pOObject is UWNpc;

			if (!UWScatterRules.TryPickSpot(liCentreX, liCentreY, piRange,
				(piX, piY) => lbCreature ? fNewCreatureFitsAt(pOObject.ID, piX, piY, liZ) : ObjectFitsAt(pOObject.ID, piX, piY, liZ),
				out int liX, out int liY, true))
			{
				DataImport lOData = fData;

				if (UWObjectLimitRules.Culls(pOObject, PutAtCullRange, lOData != null ? lOData.CommonObjectProperties : null,
					Level.Masterlist))
					return false;

				leArrival = UWWorldEdit.Arrival.PutAtPoint;
			}

			return PlaceAt(pOObject, liX >> 3, liY >> 3, liX & 7, liY & 7, leArrival, false, true, liZ);
		}

		/// <summary>Whether a thing may be put down in this tile - PlaceAt's tile tests without placing anything, so the
		/// caller can still change the thing (put out a light) before it appears.</summary>
		public bool CanDropAt(int piTileX, int piTileY, bool pbRequireFlatFloor)
		{
			UWTile lOAt = Level != null && Level.TileData != null ? Level.GetTile(piTileX, piTileY) : null;

			if (lOAt == null || lOAt.TileType == UWTile.TileTypeEnum.solid)
				return false;

			return !pbRequireFlatFloor || !UWTileQueries.IsUnevenFloor(lOAt.TileType);
		}

		// ------------------------------------------------- Around a point (UWScatterRules)

		/// <summary>
		/// Puts an object down AROUND a point in eighths as the original spills a creature's loot and remains
		/// (UWScatterRules): up to 24 spots within the radius, each axis rolled on its own, the first that fits - which may
		/// lie in a neighbouring tile; if none fits, the culling test either takes the object or it lies on the point
		/// itself. Returns false when the object is gone.
		///
		/// FITS is the tile part of the original's test (UWPlacement.FootprintFits: inside the level, not solid, in the open
		/// half of a diagonal, a floor no higher than the point - pfPointHeight, the point's height in world units, until
		/// the callers hand in a record's zpos, phase G steps G-b and G-c).
		///
		/// pOFallbackTile: where the object goes (the middle of that tile) if even the point is refused - the original has
		/// no such case; ours can meet it when a body's position stands over a wall's tile.
		/// pbStayCentered, pbNoCull: drop_around_place's stay_centered and put_at's nocull (place_object at the feet).
		/// THE ORDER IN THE LIST (2026-10-18): a spot found joins its tile's list at the tail (Obj_AddEnd); the point itself,
		/// when no spot fitted, at the head (put_at's Obj_Add).
		/// pbAvoidWorldContainers: a spot keeps the two radii away from any barrel, chest or nightstand in its tile (per
		/// user, 2026-09-16: nothing from a spilled barrel comes to rest on the next one).
		/// pbFitsLikeCanPlace: the whole of drop_around_place's test, can_place at piZ - the rock hammer's pieces (per user
		/// on the original 2026-10-15).
		/// </summary>
		public bool ScatterAround(UWObject pOObject, int piCentreX8, int piCentreY8, float pfPointHeight, int piRadiusEighths,
			UWTilePos? pOFallbackTile = null, bool pbAvoidWorldContainers = false, bool pbStayCentered = false,
			bool pbNoCull = false, bool pbFitsLikeCanPlace = false, int piZ = 0)
		{
			UWTileQueries lOQueries = Queries;

			if (pOObject == null || Level == null || lOQueries == null)
				return false;

			UWWorldEdit.Arrival leArrival = UWWorldEdit.Arrival.PutDown;

			if (!UWPlacement.TryScatter(lOQueries, piCentreX8, piCentreY8, piRadiusEighths, lOQueries.ObjectRadius(pOObject.ID),
				pfPointHeight, fScatterAlsoFits(pOObject.ID, pbAvoidWorldContainers, pbFitsLikeCanPlace, piZ),
				out int liX, out int liY, pbStayCentered))
			{
				if (!pbNoCull && lOQueries.Culls(pOObject.ID, UWStackRules.Count(pOObject)))
					return false;

				leArrival = UWWorldEdit.Arrival.PutAtPoint;
			}

			if (PlaceAt(pOObject, liX >> 3, liY >> 3, liX & 7, liY & 7, leArrival))
				return true;

			return pOFallbackTile.HasValue
				&& PlaceInTile(pOObject, pOFallbackTile.Value.X, pOFallbackTile.Value.Y, UWWorldEdit.Arrival.PutAtPoint);
		}

		/// <summary>A new object of this kind put down around a point (ScatterAround); piOwner, when given, goes into word 3
		/// bits 0-6 (the kind of a corpse, build_corpse).</summary>
		public bool ScatterNewAround(int piObjectId, int piQuantity, int piQuality, int piCentreX8, int piCentreY8,
			float pfPointHeight, int piRadiusEighths, UWTilePos? pOFallbackTile = null, int piOwner = -1)
		{
			UWObject lOObject = BuildObject(piObjectId, piQuantity, piQuality);

			if (lOObject != null && piOwner >= 0)
				lOObject.Owner = (ushort)(piOwner & 0x3F);

			return lOObject != null && ScatterAround(lOObject, piCentreX8, piCentreY8, pfPointHeight, piRadiusEighths, pOFallbackTile);
		}

		/// <summary>The extra test of a scatter spot: the container clearance, can_place, both or none.</summary>
		private Func<int, int, bool> fScatterAlsoFits(int piItemId, bool pbAvoidWorldContainers, bool pbFitsLikeCanPlace, int piZ)
		{
			if (!pbAvoidWorldContainers && !pbFitsLikeCanPlace)
				return null;

			return (piX, piY) => (!pbAvoidWorldContainers || fClearOfWorldContainers(piX, piY, piItemId))
				&& (!pbFitsLikeCanPlace || ObjectFitsAt(piItemId, piX, piY, piZ));
		}

		/// <summary>Whether a spot in eighths keeps clear of the world containers in its tile: the horizontal distance to
		/// the nearest barrel, chest or nightstand at least the two radii (UWPlacement.PlacementRadius, in world units).</summary>
		private bool fClearOfWorldContainers(int piX, int piY, int piObjectId)
		{
			UWTileQueries lOQueries = Queries;
			float lfClearance = (UWPlacement.PlacementRadius(lOQueries, piObjectId)
				+ UWPlacement.PlacementRadius(lOQueries, UWObjectMechanics.BarrelObjectId)) * UWWorldScale.SubTileStep;

			return fDistanceToWorldContainer(piX >> 3, piY >> 3, UWUnits.EighthsToWorldAxis(piX), UWUnits.EighthsToWorldAxis(piY))
				>= lfClearance;
		}

		/// <summary>Distance to the nearest barrel, chest or nightstand in this tile, measured horizontally; huge if there is
		/// none.</summary>
		private float fDistanceToWorldContainer(int piTileX, int piTileY, float pfSpotX, float pfSpotZ)
		{
			UWTile lOTile = Level != null && Level.TileData != null ? Level.GetTile(piTileX, piTileY) : null;

			if (lOTile == null || lOTile.ObjectsInTile == null)
				return float.MaxValue;

			float lfNearest = float.MaxValue;

			foreach (UWObject lOOther in lOTile.ObjectsInTile)
			{
				if (lOOther == null || !UWObjectMechanics.IsWorldContainer(lOOther.ID))
					continue;

				UWVector3 lOAt = UWDrawnPlace.Spot(piTileX, piTileY, lOOther);
				float lfDx = lOAt.X - pfSpotX;
				float lfDz = lOAt.Z - pfSpotZ;
				float lfDistance = (float)Math.Sqrt((lfDx * lfDx) + (lfDz * lfDz));

				if (lfDistance < lfNearest)
					lfNearest = lfDistance;
			}

			return lfNearest;
		}
	}
}
