using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>What a blast on a square asks of the pictures' side (UWTileBlastRules.Strike): the place of the level in play,
	/// the door's sound, the smoke's picture, a destroyed bag dumped, a picture without a place in the lists, the djinn's
	/// scroll. The first and the second game's world answers (UWTileBlast).</summary>
	public interface IUWBlastHost
	{
		/// <summary>The placement of the level in play (the debris pile); null before the level is built.</summary>
		UWWorldPlacement Placement { get; }

		/// <summary>OpenDoor's sound where a bodiless door the blast broke stands (0x14 a portcullis, 0xB any other).</summary>
		void PlayDoorBurst(UWObject pODoor, UWTilePos pOTile);

		/// <summary>The smoke over a burnt thing where it lay, for pfSeconds (drawn by the rule).</summary>
		void ShowSmoke(UWObject pOThing, UWTilePos pOTile, float pfSeconds);

		/// <summary>A bag the fate did not spare: its use triggers, then dumped without a lock test or a line
		/// (DumpTheBag(obj, 0)).</summary>
		void DumpDestroyedBag(UWObject pOBag);

		/// <summary>A thing the world could not remove from its lists: its data forgotten and its picture gone.</summary>
		void DropPicture(UWObject pOThing);

		/// <summary>Where the second game's djinn speaks (the sleep's scroll while it shows, else the world's).</summary>
		IUWPresentation DjinnScroll { get; }
	}

	/// <summary>
	/// EVERYTHING ON ONE SQUARE TAKES A BLOW OF ITS OWN - the explosion of a fireball or lightning bolt and every square of
	/// Sheet Lightning and Flame Wind (UW.EXE DamageObjectsInTile_seg038_3307_182A, damage_square in UnderworldExhumed
	/// combat/SPELLS.C:864-878; the rules in UWObjectDamageRules). The core's since cleanup plan 2 phase G step G-b4
	/// (2026-12-17); UWTileBlast (Unity) found the bodies through the pictures' components until then.
	///
	/// WHO IS STRUCK: the square's list in its order as it was before the first blow (UWAreaWalk.DamageSquare) - nothing the
	/// blast itself puts there is struck by it -, the player at its head when his feet stand there (the motion core's tile,
	/// decision D21). No square test: a wall square's list is struck too (Flame Wind's cross; per user 2026-10-18).
	/// - A CREATURE: its actor's body takes UWBlow.Blast through the world (no armour; the dying one too, 4.12c); the roll
	///   before the blow; a creature without an actor (the void's drifting ones) is passed over without a roll.
	/// - A DOOR OR A CHEST WITH A BODY (UWBodies, by the data since G-a1): word 0 bit 13 protects; the roll; a broken one is
	///   passed over; else the blow through the world.
	/// - A DOOR WITHOUT A BODY (one in a wall square): its record wears and bursts open (UWDoorRules) with OpenDoor's sound.
	/// - A LOOSE THING: worn (UWObjectDamageRules.Wear); at 0 remove_object's fate - a bag spared or dumped (no smoke for a
	///   container), the second game's djinn bottle, the remains with the smoke drawn here (RollSmokeSeconds, a session
	///   draw), then gone or a debris pile in its place in the list on its own spot.
	/// NO FLASH, NO BLOOD, NO EYES: damage_square hands each object straight to damage_item; the hit effects are do_damage's.
	/// Each body is struck once (the 'done' set), a creature listed twice too.
	/// </summary>
	public static class UWTileBlastRules
	{
		/// <param name="piAttacker">Whom the struck creatures hold responsible: a creature's index, UWCritterBrain.PlayerIndex,
		/// or UWBlow.NoBlastAttacker (-1) for nobody.</param>
		public static void Strike(IUWWorld pIWorld, IUWBlastHost pIHost, UWTilePos pOTile, int piDiceCount, int piDiceRange,
			int piDamageType, int piAttacker)
		{
			UWLevel lOLevel = pIWorld != null ? pIWorld.Level : null;
			UWTile lOTile = lOLevel != null ? lOLevel.GetTile(pOTile.X, pOTile.Y) : null;

			if (lOTile == null)
				return;

			HashSet<UWBody> lODone = new HashSet<UWBody>();
			UWSessionWorld lOSession = pIWorld.Session != null ? pIWorld.Session.World : null;
			UWCommonObjectProperties lOCommon = pIWorld.Data != null ? pIWorld.Data.CommonObjectProperties : null;

			UWAreaWalk.DamageSquare(lOTile,
				() => fStrikePlayer(pIWorld, pOTile, piDiceCount, piDiceRange, piDamageType),
				pOObject =>
				{
					if (pOObject is UWNpc)
						fStrikeCreature(pIWorld, lOSession, pOObject, piDiceCount, piDiceRange, piDamageType, piAttacker, lODone);
					else
						fStrikeObject(pIWorld, pIHost, lOSession, lOLevel, pOTile, lOCommon, pOObject, piDiceCount, piDiceRange,
							piDamageType, piAttacker, lODone);
				});
		}

		private static void fStrikeCreature(IUWWorld pIWorld, UWSessionWorld pOSession, UWObject pONpc, int piDiceCount,
			int piDiceRange, int piDamageType, int piAttacker, HashSet<UWBody> pODone)
		{
			UWCreatureActor lOActor = pOSession != null ? pOSession.Actors.ActorOf(pONpc) : null;
			UWBody lOBody = lOActor != null ? lOActor.Body : null;

			if (lOBody == null || !lOBody.TakesBlows || !pODone.Add(lOBody))
				return;

			pIWorld.Damage(UWDamageTarget.Creature(lOActor.Index, lOBody),
				UWBlow.Blast(UWRandom.RollDice(piDiceCount, piDiceRange), piDamageType, piAttacker));
		}

		private static void fStrikeObject(IUWWorld pIWorld, IUWBlastHost pIHost, UWSessionWorld pOSession, UWLevel pOLevel,
			UWTilePos pOTile, UWCommonObjectProperties pOCommon, UWObject pOObject, int piDiceCount, int piDiceRange,
			int piDamageType, int piAttacker, HashSet<UWBody> pODone)
		{
			// WORD 0 BIT 13 PROTECTS (DamageObjectAndDoors) - a door too, whatever its hit points.
			if (pOObject.DoorDirection)
				return;

			UWBody lOBody = pOSession != null ? pOSession.Bodies.Of(pOObject, pOSession.Actors, pOLevel) : null;
			int liRoll = UWRandom.RollDice(piDiceCount, piDiceRange);

			if (lOBody != null)
			{
				if (lOBody.Health.IsDestroyed || !pODone.Add(lOBody))
					return;

				pIWorld.Damage(UWDamageTarget.ObjectOf(null, lOBody), UWBlow.Blast(liRoll, piDamageType, piAttacker));

				return;
			}

			UWCommonObjectProperties.Entry lOEntry = default;

			if (pOCommon == null || !pOCommon.TryGet(pOObject.ID, out lOEntry))
				return;

			int liDamage = UWDamageTypes.Scale(lOEntry.Resistances, liRoll, piDamageType);

			// A DOOR WITHOUT A BODY - one in a wall square: its record takes damage_object and remove_object and stays a door.
			if (UWObjectIds.IsDoor(pOObject.ID))
			{
				if (UWDoorRules.WearRecord(pOObject, liDamage, lOEntry.QualityClass) && UWDoorRules.BurstOpenRecord(pOLevel, pOObject)
					&& pIHost != null)
					pIHost.PlayDoorBurst(pOObject, pOTile);

				return;
			}

			if (!UWObjectDamageRules.Wear(pOObject.Quality, liDamage, lOEntry.QualityClass, false, out int liQuality))
			{
				pOObject.Quality = (ushort)liQuality;

				return;
			}

			pOObject.Quality = 0;

			fDestroy(pIWorld, pIHost, pOLevel, pOTile, pOCommon, pOObject, piDamageType);
		}

		/// <summary>remove_object for a worn-out loose thing (DamageObject_Debris).</summary>
		private static void fDestroy(IUWWorld pIWorld, IUWBlastHost pIHost, UWLevel pOLevel, UWTilePos pOTile,
			UWCommonObjectProperties pOCommon, UWObject pOObject, int piDamageType)
		{
			UWObjectDamageRules.Remains leRemains;

			if (UWObjectDamageRules.SpillsWhenDestroyed(pOObject.ID))
			{
				// A BAG the culling test spares is LEFT AS IT IS, worn to 0 with its contents (Obj_Elem_Fate 10).
				if (UWObjectDamageRules.DestroyedBagIsSpared(pOObject, pOCommon, pOLevel.Masterlist))
					return;

				// Otherwise its contents fall first, and NO SMOKE FOR A CONTAINER (per user on the original 2026-10-12).
				if (pIHost != null)
					pIHost.DumpDestroyedBag(pOObject);

				leRemains = UWObjectDamageRules.Remains.Debris;
			}
			else
			{
				// The second game's djinn bottle (remove_object's own branch): absorbed it is gone, otherwise plain debris.
				UWDjinnRulesUw2.BottleOutcome leBottle = fBottle(pIWorld, pIHost, pOObject.ID, pOTile);

				leRemains = leBottle == UWDjinnRulesUw2.BottleOutcome.Absorbed ? UWObjectDamageRules.Remains.Gone
					: leBottle != UWDjinnRulesUw2.BottleOutcome.NotTheBottle ? UWObjectDamageRules.Remains.Debris
					: UWObjectDamageRules.DecideRemains(pOObject.ID, piDamageType);
			}

			// THE SMOKE STANDS WHERE THE THING LAY (SpawnClass7Object copies its sub-position and zpos).
			if (leRemains == UWObjectDamageRules.Remains.DebrisWithSmoke)
			{
				float lfSeconds = UWObjectDamageRules.RollSmokeSeconds();

				if (pIHost != null)
					pIHost.ShowSmoke(pOObject, pOTile, lfSeconds);
			}

			if (leRemains == UWObjectDamageRules.Remains.Gone)
				fRemove(pIWorld, pIHost, pOObject);
			else
				fReplaceWithDebris(pIWorld, pIHost, pOTile, pOCommon, pOObject);
		}

		private static UWDjinnRulesUw2.BottleOutcome fBottle(IUWWorld pIWorld, IUWBlastHost pIHost, int piItemId, UWTilePos pOTile)
		{
			if (piItemId != UWDjinnRulesUw2.BottleId)
				return UWDjinnRulesUw2.BottleOutcome.NotTheBottle;

			UWPlayerFile lOFile = pIWorld.Data != null && pIWorld.Data.Session != null ? pIWorld.Data.Session.PlayerState.Record.FileUw2 : null;

			return UWDjinnRulesUw2.Break(piItemId, lOFile, pIWorld.LevelIndex + 1, pOTile.X, pOTile.Y, pIWorld,
				pIHost != null ? pIHost.DjinnScroll : pIWorld.Presentation);
		}

		private static void fRemove(IUWWorld pIWorld, IUWBlastHost pIHost, UWObject pOObject)
		{
			if (!pIWorld.Remove(pOObject) && pIHost != null)
				pIHost.DropPicture(pOObject);
		}

		/// <summary>The pile in the thing's place of its tile's list, on the thing's own spot: debris of the game's kind and
		/// quality, carrying what the thing carried (UWObjectDamageRules.CarryIntoPile).</summary>
		private static void fReplaceWithDebris(IUWWorld pIWorld, IUWBlastHost pIHost, UWTilePos pOTile,
			UWCommonObjectProperties pOCommon, UWObject pOObject)
		{
			UWWorldPlacement lOPlacement = pIHost != null ? pIHost.Placement : null;
			int liListIndex = lOPlacement != null ? lOPlacement.Edit.ListIndexOf(pOObject) : -1;
			bool lbOwnTile = pOObject.TileX == pOTile.X && pOObject.TileY == pOTile.Y;
			int liXPos = lbOwnTile ? pOObject.XPos : UWTileQueries.WorldToSubTile(UWUnits.TileCentreToWorldAxis(pOTile.X), pOTile.X);
			int liYPos = lbOwnTile ? pOObject.YPos : UWTileQueries.WorldToSubTile(UWUnits.TileCentreToWorldAxis(pOTile.Y), pOTile.Y);

			fRemove(pIWorld, pIHost, pOObject);

			if (lOPlacement == null)
				return;

			IUWCombatVariant lICombat = UWGameSession.Current.Game.Combat;
			UWObject lOPile = lOPlacement.PrepareNew(lICombat.DebrisOf(pOObject.ID, UWDamageTypes.Physical, pIWorld.Data), pOTile.X, pOTile.Y, 0,
				lICombat.DebrisQuality, pOPile => UWObjectDamageRules.CarryIntoPile(pOObject, pOPile, pOCommon));

			if (lOPile != null)
				lOPlacement.PlaceAtFloor(lOPile, pOTile.X, pOTile.Y, liXPos, liYPos, lOPlacement.FloorZPosAtPoint(pOTile.X, pOTile.Y,
					UWUnits.SubTileToWorldAxis(pOTile.X, liXPos), UWUnits.SubTileToWorldAxis(pOTile.Y, liYPos)), UWWorldEdit.Arrival.InPlace,
					piInPlaceAt: liListIndex);
		}

		private static void fStrikePlayer(IUWWorld pIWorld, UWTilePos pOTile, int piDiceCount, int piDiceRange, int piDamageType)
		{
			// The player's tile is the motion core's (D21); without a body nobody is struck.
			if (pIWorld.Player == null || pIWorld.Player.FeetSpot.Tile != pOTile)
				return;

			// Plain damage of the blast's type, no armour, no halving; the player keeps no attacker.
			pIWorld.Damage(UWDamageTarget.ThePlayer,
				UWBlow.ToPlayer(UWDamageRequest.Blast(UWRandom.RollDice(piDiceCount, piDiceRange), piDamageType)));
		}
	}
}
