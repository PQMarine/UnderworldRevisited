using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE THEFT, ONCE FOR BOTH GAMES (cleanup plan 2 phase E2 step E9a, 2026-12-12): the original's player_grabbed
	/// (critter/CRITTIME.C in both games) - every creature of the owner's race around the stolen thing that minds it and
	/// sees it loses one step of goodwill and says so by its new attitude (critter_get_told); afterwards the thing belongs
	/// to nobody while owner &amp; 0x1F is within the game's limit, and the second game clears a container's contents too
	/// (clear_owner). player_did_bad and the trespass hand it the PLAYER as the stolen thing: seen at his spot, nothing
	/// cleared.
	///
	/// WHERE THEY LOOK (2026-09-23): at the thing itself - its eighth on its tile and its zpos plus COMOBJ height plus 12
	/// (UWCritterRules.GetTheftSightZ); the player at his floor spot with the adventurer's height. WHO MINDS IT:
	/// UWCritterRules.MindsTheft (the race, bit 5 and the locked attitude, the first game's knights). THE AREA: seven
	/// tiles back and eight forward (UWCritterRules.TheftAreaBack/Forward), the first game's trespass its own lopsided one.
	///
	/// Until E9a these were two copies in the engine (UWWorldPickup.ReportTheft with UWTriggerSystem.AngerRaceAround for the
	/// first game, UWTriggerSystem.PlayerGrabbedUw2 / PlayerDidBadUw2 for the second) that searched the creature VIEWS
	/// (UWCritter) for what the actor answers; now the search is the session's actors (UWLevelActors.FindActors).
	/// </summary>
	public static class UWTheftRules
	{
		/// <summary>
		/// player_grabbed(thing, 0): a thing that can have an owner and has one, taken by the player. Returns how many were
		/// angered. pfSay takes the lines (the first game's message scroll, the second game's); null sends none and angers
		/// nobody, as the engine copies did.
		/// </summary>
		public static int ThingGrabbed(IUWWorld pIWorld, UWObject pOThing, Action<string> pfSay)
		{
			DataImport lOData = pIWorld != null ? pIWorld.Data : null;

			if (pOThing == null || pOThing.Owner == 0 || !fCanOwn(lOData, pOThing.ID))
				return 0;

			int liOwner = pOThing.Owner;
			IUWCritterVariant lIGame = pIWorld.Session.Game.Critter;
			int liAngered = fTold(pIWorld, liOwner, new UWTilePos(pOThing.TileX, pOThing.TileY),
				UWCritterRules.TheftAreaBack, UWCritterRules.TheftAreaForward,
				(pOThing.TileX << 3) + pOThing.XPos, (pOThing.TileY << 3) + pOThing.YPos,
				UWCritterRules.GetTheftSightZ(pOThing.ZPos, fHeight(lOData, pOThing.ID)), pfSay);

			// Whether anyone saw it or not; the top bits of the byte stay with the owner.
			if (UWCritterRules.ClearsOwnerAfterTheft(liOwner, lIGame.TheftClearOwnerLimit))
				pOThing.Owner = 0;

			if (lIGame.TheftClearsContents && pOThing.GetCategory() == UWObject.ObjectCategoryEnum.Containers && pOThing.Contents != null)
				foreach (UWObject lOIn in pOThing.Contents)
					if (fCanOwn(lOData, lOIn.ID))
						lOIn.Owner = 0;

			return liAngered;
		}

		/// <summary>player_did_bad(owner): the player is the stolen thing, seen at his spot within the theft's area (the
		/// second game's dump of a bag, the guarded book, an emptied barrel or chest, the trap's hack 5). Returns how many were
		/// angered.</summary>
		public static int PlayerDidBad(IUWWorld pIWorld, int piOwner, Action<string> pfSay)
		{
			return PlayerSeen(pIWorld, piOwner, UWCritterRules.TheftAreaBack, UWCritterRules.TheftAreaForward, pfSay);
		}

		/// <summary>
		/// player_grabbed with the player as the thing, in an area of the caller's: the first game's trespass trap hands its
		/// own lopsided area (UWTrapRules.fFireTrespassTrap), the second game's did-bad the theft's. The player's spot is
		/// the cell the motion core stands in (the avatar's FloorSpot: (pos >> 5) &amp; 7 and the floor's zpos under it), the
		/// height the adventurer's while playing (127, height 23; slot 1 on disk holds 63 with height 0). Nowhere: nobody.
		/// The lines to the world's presentation - a trap firing's world carries the firing's channel (the trespass, the
		/// second game's hack 5 and special deaths; IUWTrapHost.AngerRaceNearPlayer until E9b).
		/// </summary>
		public static int PlayerSeen(IUWWorld pIWorld, int piOwner, int piTilesBack, int piTilesForward)
		{
			return pIWorld != null && pIWorld.Presentation != null
				? PlayerSeen(pIWorld, piOwner, piTilesBack, piTilesForward, pIWorld.Presentation.AddMessage) : 0;
		}

		/// <summary>PlayerSeen with the lines to pfSay.</summary>
		public static int PlayerSeen(IUWWorld pIWorld, int piOwner, int piTilesBack, int piTilesForward, Action<string> pfSay)
		{
			UWSpot lOPlayer = pIWorld != null && pIWorld.Player != null ? pIWorld.Player.FloorSpot : UWSpot.Nowhere;

			if (piOwner == 0 || !lOPlayer.IsOnMap)
				return 0;

			return fTold(pIWorld, piOwner, lOPlayer.Tile, piTilesBack, piTilesForward, lOPlayer.EighthsX, lOPlayer.EighthsY,
				UWCritterRules.GetTheftSightZ(lOPlayer.ZPos, fHeight(pIWorld.Data, UWObjectMechanics.AdventurerObjectId)), pfSay);
		}

		/// <summary>critter_get_told over the area: every creature whose body's tile lies within piTilesBack below and
		/// piTilesForward above the centre on both axes, that minds the owner and sees the point, loses goodwill and says so
		/// by its new attitude (UWItemMessages.Angered with the game's line base). The order is the actors' list.</summary>
		private static int fTold(IUWWorld pIWorld, int piOwner, UWTilePos pOCentre, int piTilesBack, int piTilesForward,
			int piSeenX8, int piSeenY8, int piSeenZ, Action<string> pfSay)
		{
			UWLevelActors lOActors = pIWorld != null && pIWorld.Session != null && pIWorld.Session.World != null
				? pIWorld.Session.World.Actors : null;
			DataImport lOData = pIWorld != null ? pIWorld.Data : null;

			if (piOwner == 0 || lOActors == null || lOData == null || pfSay == null)
				return 0;

			UWGameSession lOSession = pIWorld.Session;
			int liKnightQuest = lOSession.Game.Critter.KnightsForgiveTheft ? lOSession.Quests.Get(UWCritterRules.TheftKnightQuest) : 0;
			List<UWCreatureActor> lOFound = new List<UWCreatureActor>();

			lOActors.FindActors(UWTileArea.Around(pOCentre, piTilesBack, piTilesForward, UWCreatureTile.Body), UWCreatureFilter.HasObject, lOFound);

			int liAngered = 0;

			foreach (UWCreatureActor lOActor in lOFound)
			{
				int liId = lOActor.Npc.ID;

				if (!UWCritterRules.MindsTheft(piOwner, fRace(lOData, liId), lOActor.IsAttitudeLocked, liKnightQuest))
					continue;

				// Only whoever actually SEES it: the area is the coarse pre-selection, as in the original.
				if (!lOActor.CanSeeTheftAt(piSeenX8, piSeenY8, piSeenZ))
					continue;

				int liAttitude = lOActor.Anger();

				if (liAttitude < 0)
					continue;

				liAngered++;

				// "a goblin is angered by your action." - the name as the scroll prints it (per user, 2026-09-16).
				pfSay(UWItemMessages.Angered(lOData, liId, liAttitude, lOData.GameData.Profile.Texts.TheftMessageBase));
			}

			return liAngered;
		}

		/// <summary>COMOBJ's can_own.</summary>
		private static bool fCanOwn(DataImport pOData, int piObjectId)
		{
			return pOData != null && pOData.CommonObjectProperties != null
				&& pOData.CommonObjectProperties.TryGet(piObjectId, out UWCommonObjectProperties.Entry lOEntry) && lOEntry.CanHaveOwner;
		}

		/// <summary>An object's height from COMOBJ.DAT, 0 if unknown.</summary>
		private static int fHeight(DataImport pOData, int piObjectId)
		{
			return pOData != null && pOData.CommonObjectProperties != null
				&& pOData.CommonObjectProperties.TryGet(piObjectId, out UWCommonObjectProperties.Entry lOEntry) ? lOEntry.Height : 0;
		}

		/// <summary>A creature's race, the critter table's general type (byte 9); -1 unknown.</summary>
		private static int fRace(DataImport pOData, int piObjectId)
		{
			return pOData.ObjectClassProperties != null && pOData.ObjectClassProperties.TryGetCritter(piObjectId, out UWObjectClassProperties.Critter lOCritter)
				? lOCritter.GenericNameIndex
				: -1;
		}
	}
}
