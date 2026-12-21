using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SCENE'S SEAT OF THE WORLD (cleanup plan 2, phase G step G-f3c-1, 2026-12-19): what the core world (UWLevelWorld)
	/// cannot answer itself - the pictures, the sounds, the scroll, and the few rule hosts still made by the scene. The
	/// Unity side's UWWorld is it; the self-check has none, and the core world then shows nothing and fires nothing that
	/// needs the scene. Each member is the picture or the scene's part of a member that was UWWorld's or the level
	/// loader's whole until this step.
	/// </summary>
	public interface IUWWorldScene
	{
		/// <summary>The world's presentation: its lines to the scene's message scroll (UWPresentation).</summary>
		IUWPresentation Presentation { get; }

		/// <summary>The scroll the djinn's oil writes to (UWDjinnUw2.ScrollOf: the second game's sleep scroll while
		/// the player sleeps, else the world's presentation).</summary>
		IUWPresentation ScrollPresentation { get; }

		/// <summary>The scene's part of a level change: the build's pictures, the body drawn, the music, the screen's fight
		/// (the level loader; the whole travel seat until G-f4b, now the session's UWSessionTravelSeat).</summary>
		IUWTravelScene TravelScene { get; }

		/// <summary>The scene's part of a trap's firing: the pictures, the sounds, the camera, the talk (the trigger system;
		/// every trap host was the scene's until G-f4b, now the session's UWSessionTraps).</summary>
		IUWTrapScene TrapScene { get; }

		/// <summary>The scene's part of a night: the lines, the Void's pointer, the music, the dream's picture (G-f4c-1; the
		/// seat is the session's UWSessionSleepSeat).</summary>
		IUWNightScene NightScene { get; }

		/// <summary>The scene's part of the avatar's LeaveCombatMode: the drawn weapon put away on the game's screen.</summary>
		void LeaveFight();

		/// <summary>The picture of the object at that index in the level's list shown or hidden; the invisible bit is
		/// the rule's (UWWorldObjects.SetHidden).</summary>
		void ShowObjectHidden(int piObject, bool pbHidden);

		/// <summary>The object's picture built again from its look; for a thing without a picture in the world the
		/// pack drawn again. False when neither was there to draw.</summary>
		bool RedrawPicture(UWObject pOObject);

		/// <summary>An effect's picture (the animated object pOEffectObjectId) at a spot for so many seconds.</summary>
		void ShowEffectAt(int piEffectObjectId, UWSpot pOSpot, float pfSeconds);

		/// <summary>An effect's picture at the centre of an object's picture: put_effect on an object whose kind has no
		/// numbers in COMOBJ.</summary>
		void ShowEffectAtPicture(UWObject pOObject, int piEffectObjectId, float pfSeconds);

		/// <summary>The water's splash where a thing was put down (the second game's; IUWGameProfile's
		/// Motion.PutDownSplashes decides before).</summary>
		void ShowSplash(UWObject pOObject, int piTileX, int piTileY);

		/// <summary>The picture of a creature the night removes, hidden at once (before the respawn looks for
		/// crowding).</summary>
		void HideCreature(UWNpc pONpc);

		/// <summary>The tile blast's host: the door's burst, the smoke, a bag's spill, a dropped picture.</summary>
		IUWBlastHost BlastHost { get; }

		/// <summary>The player as the shooter of his magic satellite (the second game's attack).</summary>
		object SatelliteShooter { get; }

		/// <summary>The motion world the placement's fit tests ask, made with the scene's pictures (UWMotionHost.MakeFor).</summary>
		IUWMotionWorld PlacementMotion();

		/// <summary>The creatures' seat (G-f3c-2): their blows' pictures, the talk, the music, a remote camera's eye.</summary>
		IUWCreatureScene CreatureScene { get; }

		/// <summary>The scene's rows of the player's death (G-f3d-1: the session's death step starts the flow over it; the
		/// first game's UWDeath, the second game's UWDeathUw2); null when the scene has none running - the death waits.</summary>
		IUWDeathSeat DeathSeat { get; }

		/// <summary>The won game's end: its cutscene and screens (G-f3d-1: the victory check's Win).</summary>
		void PlayEnd();

		/// <summary>A view for the journey into the void, new for each launch (it holds the flight's claim on the camera);
		/// null: the flight runs without one.</summary>
		UWEndgameSequence.IHost EndgameCamera();

		/// <summary>The wait per step of the journey into the void (the setting; 0: one step a running frame).</summary>
		float MoongateStepSeconds { get; }
	}

	/// <summary>
	/// THE CORE WORLD (cleanup plan 2, phase G step G-f3c-1, 2026-12-19): IUWWorld from the session alone - its level, its
	/// data, its tile questions, its world edit and placement (UWSessionWorld), its creatures, bodies and doors, its
	/// motion and its player. The picture and the scene's part of a member go through the seat (IUWWorldScene, null in a
	/// check). Until this step the one implementation was the Unity component UWWorld beside the level loader, which
	/// answered most members through the loader's wrappers in world units; UWWorld now forwards here (decision D152 (a))
	/// and is the seat.
	///
	/// THE LEVEL IS THE SESSION'S: the one the build entered (UWSessionWorld.EnterLevel), not the loader's index - the two
	/// differ only while a level change is being carried out.
	/// </summary>
	public sealed class UWLevelWorld : IUWWorld
	{
		private readonly UWGameSession mOSession;

		private readonly UWSessionWorld mOWorld;

		private UWSessionAvatar mOPlayer;

		private Bodies mOBodies;

		private DoorList mODoors;

		/// <summary>A site's body that is missing (TargetOf in the scene): the site found none, so nothing is looked up for
		/// it either - the blow falls on nothing, as the site's own call on a null body did.</summary>
		public static readonly object NoBody = new object();

		/// <summary>The radius in eighths around the player's feet of place_object (BABLHACK.C).</summary>
		private const int PlaceObjectRange = 6;

		/// <summary>The radius in eighths of end_barter's PlaceObjectAtNPC and near_mob_put_at.</summary>
		private const int BarterDropRadius = 5;

		/// <summary>The lift of the drops around the player above the motion's feet, in world units: the skin of the
		/// capsule the player carried (UWPlayerMovement.BottomAboveFeet), which the drops scattered from.</summary>
		private const float FeetLift = 0.05f;

		public UWLevelWorld(UWGameSession pOSession, UWSessionWorld pOWorld)
		{
			mOSession = pOSession;
			mOWorld = pOWorld;
		}

		/// <summary>The scene's seat (UWSessionWorld.Scene), null without a scene.</summary>
		private IUWWorldScene Scene => mOWorld.Scene;

		public DataImport Data => mOWorld.Data;

		public UWGameSession Session => mOSession;

		public UWLevel Level => mOWorld.CurrentLevel;

		/// <summary>The level entered, 0 before the first (the loader's index started there).</summary>
		public int LevelIndex => mOWorld.LevelIndex < 0 ? 0 : mOWorld.LevelIndex;

		public int LevelCount => Data != null && Data.Levels != null ? Data.Levels.Count : 0;

		public UWTileQueries Tiles => mOWorld.Queries;

		/// <summary>The seat's presentation; without a seat a silent one that plays nothing.</summary>
		public IUWPresentation Presentation => Scene != null ? Scene.Presentation : mOWorld.Lines ?? UWSilentPresentation.Of(null);

		/// <summary>The player as the rules see him: the session's avatar (UWSessionAvatar), the seat leaving the fight.</summary>
		public IUWPlayerAvatar Player => mOPlayer ?? (mOPlayer = new UWSessionAvatar(mOSession, fLeaveFight));

		private void fLeaveFight()
		{
			if (Scene != null)
				Scene.LeaveFight();
		}

		/// <summary>The player's move to another place: the session's travel with the seat carrying it out (the level
		/// loader's Travel until this step; with or without a scene since G-f4c-1). False without the data.</summary>
		public bool Travel(UWTravelTarget pOTarget)
		{
			IUWTravelSeat lISeat = mOWorld.TravelSeat;

			if (mOSession == null || Data == null || lISeat == null)
				return false;

			UWLevelTravel lOTravel = mOSession.Travel;

			if (!lOTravel.Request(mOSession, pOTarget, lISeat))
				return false;

			if (pOTarget.AtOnce && lOTravel.TakePending(out UWTravelTarget lONow))
				lOTravel.Carry(mOSession, lONow, lISeat);

			return true;
		}

		private UWObject fObjectAt(int piObject)
		{
			UWLevel lOLevel = Level;

			return lOLevel != null ? lOLevel.ObjectAt(piObject) : null;
		}

		public void SetObjectHidden(int piObject, bool pbHidden)
		{
			if (Scene != null)
				Scene.ShowObjectHidden(piObject, pbHidden);
		}

		public bool RedrawObject(int piObject)
		{
			UWObject lOObject = fObjectAt(piObject);

			return lOObject != null && Redraw(lOObject);
		}

		public bool RedrawCarriedObject(UWObject pOObject)
		{
			return Redraw(pOObject);
		}

		/// <summary>
		/// AN OBJECT DRAWN AGAIN AFTER A CHANGE OF KIND (the level loader's RedrawObject until this step): its look taken
		/// anew from its new id (found 2026-11-15: hack 10 turned the armoury's hand axe into a cudgel and the axe stayed on
		/// the floor), a lying thing's body from the new kind (G-a1), then the seat's picture. False without one.
		/// </summary>
		public bool Redraw(UWObject pOObject)
		{
			UWLevel lOLevel = Level;
			DataImport lOData = Data;

			if (pOObject != null && lOData != null && lOLevel != null)
			{
				UWObjectAppearance.Apply(pOObject, lOData.Textures, lOLevel.TextureInfos);

				UWTile lOTile = lOLevel.GetTile(pOObject.TileX, pOObject.TileY);

				if (lOTile != null && lOTile.ObjectsInTile != null && lOTile.ObjectsInTile.Contains(pOObject))
					mOWorld.Bodies.Renew(pOObject, lOData.CommonObjectProperties, lOLevel);
			}

			return pOObject != null && Scene != null && Scene.RedrawPicture(pOObject);
		}

		// ------------------------------------------------- Creatures

		public int FindCreatures(UWTileArea pOArea, UWCreatureFilter peFilter, List<UWCreatureRef> pOInto)
		{
			return mOWorld.Actors.FindCreatures(pOArea, peFilter, pOInto);
		}

		/// <summary>The creature at that place of the level's mobile list, while its object holds the slot (decision D17;
		/// UWWorld.fActorAt until this step). Null for 0, the player's 1 and a slot no creature in the world holds. The
		/// smoke run holds it against the creature behind the picture (UWWorld.CheckCreaturesByIndex).</summary>
		public UWCreatureActor ActorAt(int piCreature)
		{
			UWCreatureActor lOActor = mOWorld.Actors.AtIndex(piCreature);
			UWLevel lOLevel = lOActor != null ? Level : null;

			if (lOLevel != null && lOLevel.Masterlist != null && piCreature < lOLevel.Masterlist.Count
				&& lOLevel.Masterlist[piCreature] != lOActor.Npc)
				return null;

			return lOActor;
		}

		/// <summary>The creature behind a reference: by its index first, else the actor carrying its record.</summary>
		private UWCreatureActor fActorOf(UWCreatureRef pOCreature)
		{
			UWLevelActors lOActors = mOWorld.Actors;

			if (pOCreature.Record == null)
				return null;

			UWCreatureActor lOByIndex = lOActors.AtIndex(pOCreature.Index);

			if (lOByIndex != null && lOByIndex.Record == pOCreature.Record)
				return lOByIndex;

			IReadOnlyList<UWCreatureActor> lOActive = lOActors.Active;

			for (int liAt = 0; liAt < lOActive.Count; liAt++)
			{
				if (lOActive[liAt] != null && lOActive[liAt].Record == pOCreature.Record)
					return lOActive[liAt];
			}

			return null;
		}

		// ------------------------------------------------- Damage

		/// <summary>A blow lands (UWBlowRouting) on the session's bodies.</summary>
		public void Damage(UWDamageTarget pOTarget, UWBlow pOBlow)
		{
			UWBlowRouting.Land(mOBodies ?? (mOBodies = new Bodies(this)), pOTarget, pOBlow);
		}

		/// <summary>The bodies behind UWBlowRouting: a creature's by its index, a thing's by its object's slot, the
		/// session player's vitals, the session's missiles.</summary>
		private sealed class Bodies : IUWBlowBodies
		{
			private readonly UWLevelWorld mOOwner;

			public Bodies(UWLevelWorld pOOwner)
			{
				mOOwner = pOOwner;
			}

			private UWBody fBodyOf(UWDamageTarget pOTarget)
			{
				if (pOTarget.Body is UWBody lOBody)
					return lOBody;

				if (pOTarget.Body == NoBody)
					return null;

				UWSessionWorld lOWorld = mOOwner.mOWorld;

				if (pOTarget.Kind == UWDamageTargetKind.Creature)
				{
					UWCreatureActor lOActor = lOWorld.Actors.AtIndex(pOTarget.Index);

					return lOActor != null ? lOActor.Body : null;
				}

				return lOWorld.Bodies.Of(pOTarget.Object, lOWorld.Actors, mOOwner.Level);
			}

			public bool CreatureTakesBlows(UWDamageTarget pOTarget)
			{
				UWBody lOBody = fBodyOf(pOTarget);

				return lOBody != null && lOBody.TakesBlows;
			}

			public void DamageBody(UWDamageTarget pOTarget, int piDamage, int piDamageType, int piAttacker)
			{
				UWBody lOBody = fBodyOf(pOTarget);

				if (lOBody != null)
					lOBody.ApplyDamage(piDamage, piDamageType, piAttacker);
			}

			public void PlayerStruckBy(int piAttacker)
			{
				if (mOOwner.mOSession != null)
					mOOwner.mOSession.Game.Death.PlayerStruckBy(piAttacker);
			}

			public void DamagePlayer(UWDamageRequest pORequest)
			{
				UWPlayerVitals lOVitals = mOOwner.mOSession != null ? mOOwner.mOSession.PlayerState.Vitals : null;

				if (lOVitals != null)
					UWDamagePipeline.Apply(lOVitals, pORequest);
			}

			public void StrikeThingInFlight(int piFlightIndex, int piDamage, int piDamageType)
			{
				UWMissileWorld lOMissiles = mOOwner.fMissiles;

				if (lOMissiles != null)
					lOMissiles.StrikeThing(piFlightIndex, piDamage, piDamageType);
			}
		}

		/// <summary>The session's missiles (UWSessionMotion.Missiles), null before the motion is made.</summary>
		private UWMissileWorld fMissiles => mOWorld.Motion != null ? mOWorld.Motion.Missiles : null;

		// ------------------------------------------------- Doors

		public IUWDoors Doors => mODoors ?? (mODoors = new DoorList(mOWorld));

		private sealed class DoorList : IUWDoors
		{
			private readonly UWSessionWorld mOWorld;

			public DoorList(UWSessionWorld pOWorld)
			{
				mOWorld = pOWorld;
			}

			public IReadOnlyList<IUWDoor> All => mOWorld.Doors.All;

			public IUWDoor Find(UWObject pODoorData)
			{
				return mOWorld.Doors.Find(pODoorData);
			}

			public void RunFrames(int piFrames)
			{
				mOWorld.Doors.RunFrames(piFrames);
			}

			public bool Quiet
			{
				get => mOWorld.Doors.Quiet;
				set => mOWorld.Doors.Quiet = value;
			}
		}

		// ------------------------------------------------- Objects

		/// <summary>
		/// An object out of the world (UWWorldEdit.Remove). WHAT ITS TILE LIST HELD DECIDES (decision D150 (a)): until this
		/// step the loader also counted an object as removed whose picture it still held although no list did.
		/// </summary>
		public bool Remove(UWObject pOObject)
		{
			return pOObject != null && mOWorld.Edit.Remove(pOObject);
		}

		/// <summary>
		/// The gift to the hand (UWInventory.GiveToPlayer until this step): into the session player's inventory, and where
		/// it does not go there onto the floor at his place, at the tail of the tile's list (ReturnObject's Obj_AddEnd).
		/// False without an inventory, or on the floor without a motion. The second game's gift goes to its own pack now;
		/// the first game's inventory component answered for both until then.
		/// </summary>
		public bool GiveToHand(UWObject pOItem, bool pbPreferBags)
		{
			UWInventoryModel lOInventory = mOSession != null ? mOSession.PlayerState.Inventory : null;

			if (pOItem == null || lOInventory == null)
				return false;

			if (lOInventory.GiveToPlayer(pOItem, pbPreferBags) != UWInventoryModel.GiveOutcome.Floor)
				return true;

			UWPlayerMotion lOMotion = mOSession.PlayerState.Motion;

			return lOMotion != null && fDropAtPoint(pOItem, UWUnits.OriginalToWorldAxis(lOMotion.Params.X),
				UWUnits.OriginalToWorldAxis(lOMotion.Params.Y), UWWorldEdit.Arrival.PutDown);
		}

		/// <summary>
		/// A thing put on the floor at a world point (the loader's SpawnDroppedObject without a heading, a put-down's wall
		/// distance or a rest height): the tile under the point, the stored eighth nearest to it, the floor's height there
		/// (a slope's too), no flat floor needed. False before the level is built.
		/// </summary>
		private bool fDropAtPoint(UWObject pOObject, float pfWorldX, float pfWorldZ, UWWorldEdit.Arrival peArrival)
		{
			UWWorldPlacement lOPlacement = fPlacement;

			if (pOObject == null || lOPlacement == null)
				return false;

			UWTilePos lOTile = UWTileQueries.WorldToTile(pfWorldX, pfWorldZ);

			return lOPlacement.PlaceAtFloor(pOObject, lOTile.X, lOTile.Y, UWTileQueries.WorldToSubTile(pfWorldX, lOTile.X),
				UWTileQueries.WorldToSubTile(pfWorldZ, lOTile.Y), lOPlacement.FloorZPosAtPoint(lOTile.X, lOTile.Y, pfWorldX, pfWorldZ),
				peArrival, false, true, -1, -1);
		}

		/// <summary>The placement of the level in play, null before it is built.</summary>
		private UWWorldPlacement fPlacement => mOWorld.IsLevelBuilt && Level != null ? mOWorld.Placement : null;

		public bool Spawn(UWObject pOObject, UWTilePos pOTile)
		{
			UWWorldPlacement lOPlacement = fPlacement;

			return lOPlacement != null && lOPlacement.PlaceAtTemplate(pOObject, pOTile.X, pOTile.Y);
		}

		public bool PutAt(UWObject pOObject, UWTilePos pOTile, int piRange)
		{
			UWWorldPlacement lOPlacement = fPlacement;

			return lOPlacement != null && lOPlacement.PutAtTemplate(pOObject, pOTile.X, pOTile.Y, piRange);
		}

		public bool SpawnNewObject(int piObjectId, UWTilePos pOTile, int piQuantity, UWWorldEdit.Arrival peArrival)
		{
			UWWorldPlacement lOPlacement = fPlacement;

			return lOPlacement != null && lOPlacement.SpawnById(piObjectId, pOTile.X, pOTile.Y, peArrival, piQuantity);
		}

		/// <summary>The player's feet as the drops scatter from them: the motion's fine place in world units, lifted by the
		/// old capsule's skin. False without a motion.</summary>
		private bool fTryGetFeet(out float pfX, out float pfHeight, out float pfZ)
		{
			UWPlayerMotion lOMotion = mOSession != null ? mOSession.PlayerState.Motion : null;

			pfX = lOMotion != null ? (lOMotion.FineX * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize : 0f;
			pfZ = lOMotion != null ? (lOMotion.FineY * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize : 0f;
			pfHeight = lOMotion != null ? (lOMotion.FineZ * UWWorldScale.UnitsPerOriginalUnit) + FeetLift : 0f;

			return lOMotion != null;
		}

		/// <summary>
		/// place_object with a negative x (BABLHACK.C): put_at at the player's tile with its fine position 0/0,
		/// drop_around_place's stay_centered set, range 6 and nocull.
		/// </summary>
		public void DropAtPlayer(UWObject pOItem)
		{
			UWWorldPlacement lOPlacement = fPlacement;

			if (lOPlacement == null || pOItem == null || !fTryGetFeet(out float lfX, out float lfHeight, out float lfZ))
				return;

			UWTilePos lOTile = UWTileQueries.WorldToTile(lfX, lfZ);

			lOPlacement.ScatterAround(pOItem, UWTileQueries.WorldToEighths(UWUnits.EighthsToWorldAxis(lOTile.X << 3)),
				UWTileQueries.WorldToEighths(UWUnits.EighthsToWorldAxis(lOTile.Y << 3)), lfHeight, PlaceObjectRange, lOTile, false, true,
				true, false, 0);
		}

		/// <summary>end_barter's PlaceObjectAtNPC: around the player's feet, radius 5; no second try when the culling took it.</summary>
		public void DropAroundPlayer(UWObject pOItem)
		{
			UWWorldPlacement lOPlacement = fPlacement;

			if (lOPlacement == null || pOItem == null || !fTryGetFeet(out float lfX, out float lfHeight, out float lfZ))
				return;

			lOPlacement.ScatterAround(pOItem, UWTileQueries.WorldToEighths(lfX), UWTileQueries.WorldToEighths(lfZ), lfHeight,
				BarterDropRadius, UWTileQueries.WorldToTile(lfX, lfZ), false, false, false, false, 0);
		}

		/// <summary>near_mob_put_at(talking_to, item, 5, cull): around the partner's own spot from its record.</summary>
		public bool DropAtCreature(UWObject pOItem, UWNpc pONpc)
		{
			UWWorldPlacement lOPlacement = fPlacement;

			if (lOPlacement == null || pOItem == null || pONpc == null)
				return false;

			UWCreatureActor lOActor = mOWorld.Actors.ActorOf(pONpc);
			UWCritterRecord lORecord = lOActor != null ? lOActor.Record : null;
			int liX = lORecord != null ? lORecord.X : (pONpc.TileX << 3) + (pONpc.XPos & 7);
			int liY = lORecord != null ? lORecord.Y : (pONpc.TileY << 3) + (pONpc.YPos & 7);
			int liZ = lORecord != null ? lORecord.ZPos : pONpc.ZPos;

			return lOPlacement.ScatterAround(pOItem, liX, liY, UWUnits.ZPosToWorld(liZ), BarterDropRadius,
				new UWTilePos(liX >> 3, liY >> 3));
		}

		/// <summary>A thing at the point on the floor of its tile, at the head of the tile's list (creat_spell's Obj_Add).</summary>
		public bool DropObjectAt(UWObject pOObject, float pfWorldX, float pfWorldZ)
		{
			return fDropAtPoint(pOObject, pfWorldX, pfWorldZ, UWWorldEdit.Arrival.Created);
		}

		/// <summary>
		/// THE PLAYER'S PUT-DOWN (ReturnObject's Obj_AddEnd; cleanup plan 2 G-f3e-1, the loader's SpawnDroppedObject with
		/// the put-down until then): at the eighth the drop spot found, at the tail of its tile's list, on the floor there or
		/// on what can_place stood it on (piRestZPos, -1 for the floor). It lies in the player's facing (piHeadingEighth,
		/// ours, per user 2026-09-07) unless the heading holds what the lore check found out. OURS, the wall distance rule
		/// (Docs/DEVIATIONS.md, bug plan B): the eighth is pulled clear of the tile's edges by the thing's radius, steps
		/// included, and out of a diagonal tile's solid half, else the nearest eighth of the tile that keeps both is taken.
		/// False before the level is built or when the tile has no such eighth.
		/// </summary>
		public bool PutDownFromHand(UWObject pOObject, int piX8, int piY8, int piRestZPos, int piHeadingEighth)
		{
			UWWorldPlacement lOPlacement = fPlacement;
			UWTileQueries lOQueries = lOPlacement != null ? lOPlacement.Queries : null;

			if (pOObject == null || lOQueries == null)
				return false;

			int liTileX = piX8 >> 3;
			int liTileY = piY8 >> 3;
			UWTile lOTile = Level.GetTile(liTileX, liTileY);

			if (lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid)
				return false;

			if (!UWLoreCheck.CanBeIdentified(pOObject, Data != null ? Data.CommonObjectProperties : null))
				pOObject.Heading = (ushort)(piHeadingEighth & 7);

			int liRadius = UWPlacement.PlacementRadius(lOQueries, pOObject.ID);
			int liX = piX8 & 7;
			int liY = piY8 & 7;

			lOQueries.KeepClearOfEdges(liTileX, liTileY, ref liX, ref liY, liRadius, true);

			if (fInSolidHalf(lOTile, liTileX, liTileY, liX, liY)
				&& !fNearestClearEighth(lOQueries, lOTile, liTileX, liTileY, liRadius, UWUnits.EighthsToWorldAxis(piX8),
					UWUnits.EighthsToWorldAxis(piY8), out liX, out liY))
				return false;

			float lfWorldX = UWUnits.SubTileToWorldAxis(liTileX, liX);
			float lfWorldZ = UWUnits.SubTileToWorldAxis(liTileY, liY);

			return lOPlacement.PlaceAtFloor(pOObject, liTileX, liTileY, liX, liY,
				lOPlacement.FloorZPosAtPoint(liTileX, liTileY, lfWorldX, lfWorldZ), UWWorldEdit.Arrival.PutDown, false, true,
				piRestZPos, -1);
		}

		/// <summary>The eighths of a tile along an axis.</summary>
		private const int EighthsPerTile = 8;

		/// <summary>The eighth of the tile nearest to the point that the edges leave where it is and that lies in the open
		/// half; false when there is none.</summary>
		private static bool fNearestClearEighth(UWTileQueries pOQueries, UWTile pOTile, int piTileX, int piTileY, int piRadius,
			float pfWorldX, float pfWorldZ, out int piX, out int piY)
		{
			float lfBest = float.MaxValue;

			piX = -1;
			piY = -1;

			for (int liX = 0; liX < EighthsPerTile; liX++)
			{
				for (int liY = 0; liY < EighthsPerTile; liY++)
				{
					int liClearX = liX;
					int liClearY = liY;

					pOQueries.KeepClearOfEdges(piTileX, piTileY, ref liClearX, ref liClearY, piRadius, true);

					if (liClearX != liX || liClearY != liY || fInSolidHalf(pOTile, piTileX, piTileY, liX, liY))
						continue;

					float lfX = UWUnits.SubTileToWorldAxis(piTileX, liX) - pfWorldX;
					float lfZ = UWUnits.SubTileToWorldAxis(piTileY, liY) - pfWorldZ;
					float lfDistance = (lfX * lfX) + (lfZ * lfZ);

					if (lfDistance < lfBest)
					{
						lfBest = lfDistance;
						piX = liX;
						piY = liY;
					}
				}
			}

			return piX >= 0;
		}

		/// <summary>Whether an eighth of a diagonal tile lies in its solid half (the open half is named by the type, where
		/// the floor's triangle lies).</summary>
		private static bool fInSolidHalf(UWTile pOTile, int piTileX, int piTileY, int piX, int piY)
		{
			float lfX = (UWUnits.SubTileToWorldAxis(piTileX, piX) - UWUnits.TileCentreToWorldAxis(piTileX)) / UWWorldScale.TileHalfSize;
			float lfZ = (UWUnits.SubTileToWorldAxis(piTileY, piY) - UWUnits.TileCentreToWorldAxis(piTileY)) / UWWorldScale.TileHalfSize;
			float lfOpenX;
			float lfOpenZ;

			switch (pOTile.TileType)
			{
				case UWTile.TileTypeEnum.diagonal_ne: lfOpenX = 1f; lfOpenZ = 1f; break;
				case UWTile.TileTypeEnum.diagonal_nw: lfOpenX = -1f; lfOpenZ = 1f; break;
				case UWTile.TileTypeEnum.diagonal_se: lfOpenX = 1f; lfOpenZ = -1f; break;
				case UWTile.TileTypeEnum.diagonal_sw: lfOpenX = -1f; lfOpenZ = -1f; break;
				default: return false;
			}

			return (lfX * lfOpenX) + (lfZ * lfOpenZ) < 0f;
		}

		public bool SpawnWardRune(int piTileX, int piTileY)
		{
			return Level != null && UWTrapRules.CastTrapSpell(mOWorld.Edit, Data != null ? Data.CommonObjectProperties : null,
				piTileX, piTileY, UWObjectMechanics.WardTrapId);
		}

		/// <summary>
		/// A boulder below the ceiling, falling (tremor_area's put_at with range 0 first, per user 2026-11-05): where it
		/// does not fit at the point the culling test decides, and a boulder it takes is never made.
		/// </summary>
		public bool DropBoulder(int piObjectId, int piTileX, int piTileY)
		{
			UWTileQueries lOTiles = Tiles;

			if (lOTiles != null
				&& !mOWorld.Placement.ObjectFitsAt(piObjectId, (piTileX << 3) + UWMissileWorld.BoulderSubTile,
					(piTileY << 3) + UWMissileWorld.BoulderSubTile, UWMissileWorld.BoulderSpawnZPos)
				&& lOTiles.Culls(piObjectId, 1))
				return false;

			UWMissileWorld lOMissiles = fMissiles;

			return lOMissiles != null && lOMissiles.DropBoulder(piObjectId, piTileX, piTileY) != null;
		}

		public bool DropThing(UWObject pOObject, int piTileX, int piTileY)
		{
			UWMissileWorld lOMissiles = fMissiles;

			return pOObject != null && lOMissiles != null && lOMissiles.DropThing(pOObject, piTileX, piTileY) != null;
		}

		/// <summary>can_place over the current level (UWWorldPlacement.ObjectFitsAt).</summary>
		public bool CanPlace(int piItemId, int piX8, int piY8, int piZ, bool pbFlier, int piRange)
		{
			return mOWorld.Placement.ObjectFitsAt(piItemId, piX8, piY8, piZ, pbFlier, piRange);
		}

		public bool CanPlace(int piItemId, int piIndex, int piX8, int piY8, int piZ, bool pbFlier, int piRange)
		{
			return mOWorld.Placement.ObjectFitsAt(piItemId, piIndex, piX8, piY8, piZ, pbFlier, piRange);
		}

		/// <summary>The magic satellite through the missiles; the player's with the seat's shooter.</summary>
		public bool LaunchSatellite(int piX8, int piY8, int piZ, int piHeading, int piSpeedByte, int piOwner)
		{
			UWMissileWorld lOMissiles = fMissiles;

			return lOMissiles != null && lOMissiles.LaunchSatellite(piX8, piY8, piZ, piHeading, piSpeedByte, piOwner,
				piOwner == 1 && Scene != null ? Scene.SatelliteShooter : null) != null;
		}

		// ------------------------------------------------- Area spells

		public UWTargetSpellRules.Result ConfuseCreature(int piCreature)
		{
			UWCreatureActor lOActor = ActorAt(piCreature);

			return lOActor != null ? lOActor.Confuse() : UWTargetSpellRules.Result.Missed;
		}

		public UWTargetSpellRules.Result CastTargetSpellOnCreature(int piCreature, int piMinorClass)
		{
			return UWTargetSpellRules.Cast(piMinorClass, ActorAt(piCreature), this);
		}

		public UWTargetSpellRules.Result HitCreatureGoal(int piCreature, int piGoal, int piGTarg, int piAttitude)
		{
			UWCreatureActor lOActor = ActorAt(piCreature);

			return lOActor != null ? lOActor.HitCritterGoal(piGoal, piGTarg, piAttitude, "mind") : UWTargetSpellRules.Result.Missed;
		}

		public bool SetCreatureGoal(int piCreature, int piGoal, int piGTarg, int piAttitude)
		{
			UWCreatureActor lOActor = ActorAt(piCreature);

			return lOActor != null && lOActor.SetGoalBySpell(piGoal, piGTarg, piAttitude);
		}

		public int CreatureHitPoints(int piCreature)
		{
			UWCreatureActor lOActor = ActorAt(piCreature);

			return lOActor != null ? lOActor.CurrentHitPoints : 0;
		}

		/// <summary>put_effect on an object (EFFECT.C): at its spot, its feet plus piEighths eighths of its COMOBJ height;
		/// without numbers for its kind at the centre of its picture.</summary>
		public void ShowEffectAtObject(int piObject, int piEffectObjectId, float pfSeconds, int piEighths = UWAreaSpellRules.SpellEffectEighths)
		{
			UWObject lOObject = fObjectAt(piObject);

			if (lOObject == null || Scene == null)
				return;

			UWCommonObjectProperties lOProperties = Data != null ? Data.CommonObjectProperties : null;

			if (lOProperties != null && lOProperties.TryGet(lOObject.ID, out UWCommonObjectProperties.Entry lOEntry))
			{
				Scene.ShowEffectAt(piEffectObjectId, new UWSpot(new UWTilePos(lOObject.TileX, lOObject.TileY), lOObject.XPos, lOObject.YPos,
					UWAreaSpellRules.CreatureEffectZPos(lOObject.ZPos, lOEntry.Height, piEighths)), pfSeconds);

				return;
			}

			Scene.ShowEffectAtPicture(lOObject, piEffectObjectId, pfSeconds);
		}

		/// <summary>The tile blast (UWTileBlastRules.Strike) with the seat's host; nothing before a level.</summary>
		public void StrikeTile(UWTilePos pOTile, int piDiceCount, int piDiceRange, int piDamageType, int piAttacker)
		{
			if (Level == null)
				return;

			UWTileBlastRules.Strike(this, Scene != null ? Scene.BlastHost : null, pOTile, piDiceCount, piDiceRange, piDamageType, piAttacker);
		}

		// ------------------------------------------------- A found creature

		public void TalkTo(UWCreatureRef pOCreature)
		{
			UWCreatureActor lOActor = fActorOf(pOCreature);

			if (lOActor != null)
				lOActor.Talk();
		}

		public int CreatureTravelRange(UWCreatureRef pOCreature)
		{
			UWCreatureActor lOActor = fActorOf(pOCreature);

			return lOActor != null ? lOActor.TravelRange : 0;
		}

		public bool TryGetCreaturePath(UWCreatureRef pOCreature, UWTilePos pOTo, int piToHeight, List<UWTilePos> pOPath, List<int> pOHeights)
		{
			UWCreatureActor lOActor = fActorOf(pOCreature);

			return lOActor != null && lOActor.TryGetPathTo(pOTo, piToHeight, pOPath, pOHeights);
		}

		public bool PlaceCreature(UWCreatureRef pOCreature, UWTilePos pOTile, int piSubX, int piSubY, int piZPos, int piRange)
		{
			UWCreatureActor lOActor = fActorOf(pOCreature);

			return lOActor != null && lOActor.PlaceAtSpot(pOTile, piSubX, piSubY, piZPos, piRange);
		}

		public bool TeleportCreature(int piCreature, UWTilePos pOTile, int piSubX, int piSubY, int piZPos)
		{
			UWCreatureActor lOActor = ActorAt(piCreature);

			return lOActor != null && lOActor.TeleportTo(pOTile, piSubX, piSubY, piZPos);
		}

		public bool KillCreature(int piCreature)
		{
			UWCreatureActor lOActor = ActorAt(piCreature);

			return lOActor != null && lOActor.KillOutright();
		}

		/// <summary>The session's schedule host (the second game's), null otherwise (UWSessionScheduleHost, G-f4b).</summary>
		public IUWScheduleHost Schedules => UWSessionScheduleHost.For(mOSession);

		// ------------------------------------------------- The level's own time

		/// <summary>
		/// THE RESPAWN PASS (UWRespawnRules: which creation traps respawn, only those out of the player's way, the
		/// one-in-four roll) from the player's floor tile, each trap fired through the seat's trap host. From the player's
		/// five-minute block when its roll came up, with the distance test, and from the night with 0, which switches the
		/// distance test off (Sleep_ovr143_D1F). UWTriggerSystem.RespawnCreatures until phase G step G-f3c-1.
		/// </summary>
		public int RunRespawn(bool pbAnyDistance)
		{
			UWLevel lOLevel = Level;

			if (lOLevel == null || lOLevel.TileData == null)
				return 0;

			return UWRespawnRules.Run(lOLevel, Player.FloorSpot.Tile, pbAnyDistance,
				(pOTrap, piTileX, piTileY) => mOWorld.Traps.FireRespawnTrap(pOTrap, piTileX, piTileY));
		}

		/// <summary>The level-exit pass on the living level (UWLevelExit.PassTime): the creatures stay in the world, so a
		/// changed one follows its record.</summary>
		public void LetTimePassForCreatures()
		{
			if (Level == null || mOSession == null)
				return;

			int liSentHome = UWLevelExit.PassTime(mOWorld.Edit, new NightCreatureHost(this), out int liRemoved, mOSession.Game);

			if (liSentHome > 0 || liRemoved > 0)
				UWLog.Info(string.Format("The night passed: {0} creatures sent home, {1} removed.", liSentHome, liRemoved));
		}

		public int CollectGarbage(int piRange, int piLimit)
		{
			return Level != null ? mOWorld.Edit.CollectGarbage(piRange, piLimit) : 0;
		}

		/// <summary>
		/// THE SECOND GAME'S PRESSURE PLATES on a square (check_pplate; G-f3c-2, D155 (a)): a thing coming to rest, picked up
		/// or put down at this height asks UWTrapRulesUw2.CheckPlates in this mode, through a trap host of the setter that
		/// the seat makes (its lines to the scroll); no seat, no plates. The callers decide the game. Until G-f3c-2 the
		/// session's motion asked its scene (IUWMotionScene.CheckPlates) and the second game's world view the trigger
		/// system, each with the loader's level.
		/// </summary>
		public bool CheckPlates(int piTileX, int piTileY, int piZPos, int piPlateMode, UWTrapRules.Setter peSetter)
		{
			UWTile lOTile = Level != null ? Level.GetTile(piTileX, piTileY) : null;
			IUWTrapHost lIHost = lOTile != null ? mOWorld.Traps.IntoScroll(peSetter) : null;

			return lIHost != null && UWTrapRulesUw2.CheckPlates(lOTile, piZPos, piPlateMode, lIHost);
		}

		/// <summary>What the night's time pass asks: a temporary creature vanishes at once (its picture hidden by the seat
		/// before the respawner looks for crowding), and a changed creature follows its record.</summary>
		private sealed class NightCreatureHost : IUWCreatureTimeHost
		{
			private readonly UWLevelWorld mOOwner;

			public NightCreatureHost(UWLevelWorld pOOwner)
			{
				mOOwner = pOOwner;
			}

			public UWSpot PlayerSpot => mOOwner.Player.FeetSpot;

			public void RemoveCreature(UWNpc pONpc)
			{
				if (mOOwner.Scene != null)
					mOOwner.Scene.HideCreature(pONpc);

				UWLevelExit.RemoveFromLevel(mOOwner.mOWorld.Edit, pONpc);
			}

			public void CreatureChanged(UWNpc pONpc)
			{
				UWCreatureActor lOActor = mOOwner.mOWorld.Actors.ActorOf(pONpc);

				if (lOActor != null)
					lOActor.FollowRecord();
			}
		}
	}
}
