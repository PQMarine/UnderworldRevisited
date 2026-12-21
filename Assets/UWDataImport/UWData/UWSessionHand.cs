using System;

namespace UWDataImport.UWData
{
	/// <summary>Where a thing taken from the world goes.</summary>
	public enum UWTakeDestination
	{
		/// <summary>Onto the pointer (player_3dget's DoInventoryDrag): the classic drag, Get, the free pointer, a menu.</summary>
		Pointer,

		/// <summary>Into the pack, onto a stack or into a bag that takes it (UWInventoryModel.TryStoreAnywhere): the first
		/// game's modern E, which has no pointer to put it on; a pack without room keeps it in the world.</summary>
		Pack
	}

	/// <summary>What a take did.</summary>
	public enum UWTakeOutcome
	{
		/// <summary>Nothing taken; a refusal has said why.</summary>
		Refused,

		/// <summary>The stack's count is being asked; the answer goes to UWSessionHand.AnswerCount.</summary>
		Asked,

		/// <summary>Taken (the whole or a part).</summary>
		Taken
	}

	/// <summary>What putting the thing on the pointer into the world did.</summary>
	public enum UWDropOutcome
	{
		/// <summary>Nothing on the pointer.</summary>
		Nothing,

		/// <summary>No room in front: the line and the sound, the thing stays on the pointer.</summary>
		NoRoom,

		/// <summary>Put down in front of the player.</summary>
		Dropped,

		/// <summary>Thrown.</summary>
		Thrown
	}

	/// <summary>
	/// THE SCENE'S SEAT OF THE HAND (cleanup plan 2 phase G step G-f3e-1): what the core cannot do itself - the game's
	/// scroll and sounds, the count box, the trap hosts the triggers fire through, the shooter a throw is credited to. The
	/// picture of a thing taken goes with the world's ObjectRemoved (UWWorldView), of one put down with its placement. Each game's front end is one (UWHandSceneUw1, UWHandSceneUw2). Without a seat the
	/// rules run: nothing is said or shown, a stack is taken whole, no trigger fires.
	/// </summary>
	public interface IUWHandScene
	{
		/// <summary>A line of the game's block 1 (the port's numbering) to the game's scroll.</summary>
		void Say(int piGeneralString);

		/// <summary>A line as it stands: the owners' cries at a theft.</summary>
		void SayLine(string psLine);

		/// <summary>A sound at the player, piVolume added to the effect's own.</summary>
		void PlaySound(int piEffect, int piVolume);

		/// <summary>Opens the game's count box for a stack (AskHowMany, the most piMaximum); its answer comes back through
		/// UWSessionHand.AnswerCount. False when the scene asks nothing here: the stack is taken whole.</summary>
		bool AskCount(UWObject pOThing, int piMaximum);

		/// <summary>The hosts the pick-up trigger fires through (UWTriggerSystem's); null: no trigger fires.</summary>
		IUWTrapHosts TrapHosts { get; }

		/// <summary>The player as the shooter of a throw (the flight's owner).</summary>
		object Shooter { get; }
	}

	/// <summary>
	/// THE PLAYER'S HAND IN THE WORLD (cleanup plan 2 phase G step G-f3e-1, 2026-12-19; D159 to D163): taking a thing from the
	/// world and putting the thing on the pointer into it, one path for both games in the original's order, on the
	/// session's world, motion, missiles and the session player's inventory, record and vitals. The picture chooses the
	/// target (the picker, the pointer's place in the view window) and hands it over; the core carries it out at once and
	/// answers (D163 (a)). Until this step the first game's UWWorldPickup and UWPlayerThrow and the second game's copies in
	/// UWWorldViewUw2 carried the sequences in Unity.
	///
	/// TAKE (player_3dget, release_3d; uw1 and uw2 ui/INTERACT.C): the reach (InPickRange, BlockingTerrain: the game's
	/// lines) - the count asked for a stack (AskHowMany: the core holds the question, D161 (a)) - the weight of the count
	/// (EncumCheck) - the game's steps before player_grabbed (the second game's guarded book, the moonstone) - the theft -
	/// a part of a stack is counted off and the rest stays; the whole fires its pick-up trigger (checkTrap mode 2) while
	/// it still lies there and leaves its tile - the second game's plates with release - onto the pointer or into the pack.
	///
	/// DROP OR THROW (ReturnObject; uw1 and uw2 combat/MISSILE.C): from the game's row of the view window up the thing is
	/// thrown (missile_fire, class 0xF, its properties along); else it is put down a little in front of the player where
	/// it fits (can_place twice, UWMobileWorld.FindDropSpot), a lit light put out; without room the game's line and
	/// sound and it stays on the pointer. Then the moonstone is noted and the second game's plates feel it.
	/// </summary>
	public sealed class UWSessionHand
	{
		/// <summary>A count that takes the stack whole.</summary>
		public const int WholeStack = 0;

		/// <summary>A count the scene asks for (AskHowMany); a single thing or no seat takes the whole.</summary>
		public const int AskCount = -1;

		/// <summary>missile_class 0xF: what the player throws (ReturnObject).</summary>
		public const int ThrownAmmoType = 0xF;

		private readonly UWGameSession mOSession;

		private UWObject mOAsked;

		private UWTakeDestination meAskedTo;

		public UWSessionHand(UWGameSession pOSession)
		{
			mOSession = pOSession;
		}

		/// <summary>The scene's seat; null without one.</summary>
		public IUWHandScene Scene { get; private set; }

		/// <summary>The front end's seat for what follows (UWHandScene.Hand hands it in before each intent).</summary>
		public void UseScene(IUWHandScene pIScene)
		{
			Scene = pIScene;
		}

		/// <summary>The seat goes with its scene; an open question goes with it.</summary>
		public void LeaveScene(IUWHandScene pIScene)
		{
			if (Scene != pIScene)
				return;

			Scene = null;
			mOAsked = null;
		}

		/// <summary>A stack's count is being asked (AnswerCount takes the answer).</summary>
		public bool IsAskingCount => mOAsked != null;

		/// <summary>The thing whose count is asked, null when none is.</summary>
		public UWObject AskedThing => mOAsked;

		// ------------------------------------------------- Take

		/// <summary>
		/// Takes a thing from the world (the picture judged it pickable): piCount pieces of a stack (WholeStack for all,
		/// AskCount to ask the scene), to peTo. A new take drops a question still open.
		/// </summary>
		public UWTakeOutcome Take(UWObject pOThing, int piCount, UWTakeDestination peTo)
		{
			mOAsked = null;

			UWInventoryModel lOInventory = mOSession.PlayerState.Inventory;

			if (pOThing == null || lOInventory == null || (peTo == UWTakeDestination.Pointer && lOInventory.CursorItem != null))
				return UWTakeOutcome.Refused;

			// InPickRange and BlockingTerrain: game_sprint(inrange + ...) in the game's block 1.
			IUWObjectVariant lIObjects = mOSession.Game.Objects;
			int liRefusal = UWPlayerReach.TakeRefusalString(UWPlayerReach.ForTake(mOSession, pOThing), lIObjects);
			UWPickupRules.Result lOReach = UWPickupRules.Check(pOThing, WholeStack, liRefusal < 0, null, liRefusal, lIObjects);

			if (!lOReach.CanTake)
			{
				fSay(lOReach.MessageIndex);

				return UWTakeOutcome.Refused;
			}

			int liTotal = UWStackRules.CountAtLeastOne(pOThing);

			// AskHowMany after the reach, before the weight.
			if (piCount == AskCount && liTotal > 1 && Scene != null)
			{
				mOAsked = pOThing;
				meAskedTo = peTo;

				if (Scene.AskCount(pOThing, liTotal))
					return UWTakeOutcome.Asked;

				mOAsked = null;
			}

			return fTakeCount(pOThing, piCount > 0 ? Math.Min(piCount, liTotal) : liTotal, peTo);
		}

		/// <summary>The count box's answer: so many pieces of the asked stack are taken; 0 (or less) cancels. Refused
		/// without a question open.</summary>
		public UWTakeOutcome AnswerCount(int piCount)
		{
			UWObject lOThing = mOAsked;

			mOAsked = null;

			if (lOThing == null || piCount <= 0)
				return UWTakeOutcome.Refused;

			UWInventoryModel lOInventory = mOSession.PlayerState.Inventory;

			if (lOInventory == null || (meAskedTo == UWTakeDestination.Pointer && lOInventory.CursorItem != null))
				return UWTakeOutcome.Refused;

			return fTakeCount(lOThing, Math.Min(piCount, UWStackRules.CountAtLeastOne(lOThing)), meAskedTo);
		}

		/// <summary>player_3dget from EncumCheck on: the weight of the count, the game's steps, the theft, then the part
		/// counted off or the whole off its tile.</summary>
		private UWTakeOutcome fTakeCount(UWObject pOThing, int piCount, UWTakeDestination peTo)
		{
			UWInventoryModel lOInventory = mOSession.PlayerState.Inventory;
			UWSessionWorld lOWorld = mOSession.World;
			UWPickupRules.Result lOWeight = UWPickupRules.Check(pOThing, piCount, true, lOInventory, -1, mOSession.Game.Objects);

			if (!lOWeight.CanTake)
			{
				fSay(lOWeight.MessageIndex);

				return UWTakeOutcome.Refused;
			}

			bool lbPart = piCount < UWStackRules.CountAtLeastOne(pOThing);

			// ITS CHAIN IS RESOLVED while the level's list is at hand (a container's contents, a wand's spell), before it
			// leaves the tile.
			if (!lbPart && lOWorld.CurrentLevel != null && lOWorld.CurrentLevel.Masterlist != null)
				pOThing.EnsureContentsLoadedDeep(lOWorld.CurrentLevel.Masterlist);

			// The pack first: without room the thing stays in the world before anyone is angered (the first game's modern
			// E, per user 2026-10-03: a full backpack stopped every pickup).
			if (peTo == UWTakeDestination.Pack && (lbPart || !lOInventory.TryStoreAnywhere(pOThing)))
			{
				fSay(UWStringIds.NoPlaceToPutMessage);

				return UWTakeOutcome.Refused;
			}

			IUWHandVariant lIHand = mOSession.Game.Hand;
			Action<string> lfSay = fSayLine;

			lIHand.BeforeGrabbed(mOSession, pOThing, lfSay);

			// PICKING UP IS THE THEFT, the moment the thing leaves its place (player_grabbed before release_3d).
			if (lOWorld.LevelWorld != null)
				UWTheftRules.ThingGrabbed(lOWorld.LevelWorld, pOThing, lfSay);

			if (lbPart)
			{
				// The asked part is taken, the rest stays where it lies (AskHowMany's split).
				lOInventory.TakeFromStack(pOThing, piCount);
				fCheckPlates(lIHand, pOThing, UWTrapRulesUw2.ReleaseMode);

				return UWTakeOutcome.Taken;
			}

			// release_3d: the pick-up trigger while the thing still lies on its tile (checkTrap mode 2), then Obj_Rem.
			IUWTrapHosts lIHosts = Scene != null ? Scene.TrapHosts : null;

			if (lIHosts != null)
				mOSession.Game.Traps.SetOff(UWTriggerKind.PickUp, pOThing, -1, -1, UWTrapRules.Setter.Player, 0, lIHosts);

			if (lOWorld.CurrentLevel != null)
				lOWorld.OwnWorld.Remove(pOThing);

			fCheckPlates(lIHand, pOThing, UWTrapRulesUw2.ReleaseMode);

			if (peTo == UWTakeDestination.Pointer)
			{
				lOInventory.PickUpToCursor(pOThing);
				lOInventory.NotifyChanged();
			}

			return UWTakeOutcome.Taken;
		}

		// ------------------------------------------------- Drop or throw

		/// <summary>
		/// ReturnObject: the thing on the pointer into the world, the pointer at piX, piY of the game's view window (X from
		/// the left, Y from the bottom, the original's coordinates; the picture maps the screen onto it). From the game's
		/// row up it is thrown; else put down in front, a throw whose start is blocked too.
		/// </summary>
		public UWDropOutcome DropOrThrow(int piX, int piY)
		{
			UWInventoryModel lOInventory = mOSession.PlayerState.Inventory;
			UWObject lOThing = lOInventory != null ? lOInventory.CursorItem : null;

			if (lOThing == null)
				return UWDropOutcome.Nothing;

			IUWHandVariant lIHand = mOSession.Game.Hand;

			if (piY >= lIHand.ThrowRow && fThrow(lOThing, piX, piY, lIHand))
			{
				fLeftPointer(lOInventory, lOThing, lIHand);

				return UWDropOutcome.Thrown;
			}

			if (!fPutDown(lOThing))
			{
				if (Scene != null)
				{
					Scene.Say(lIHand.NoSpaceToDropString);
					Scene.PlaySound(lIHand.NoSpaceSound, lIHand.NoSpaceVolume);
				}

				return UWDropOutcome.NoRoom;
			}

			fLeftPointer(lOInventory, lOThing, lIHand);

			// The thing put down arrives on its square (obj_deal, then check_pplate's enter).
			fCheckPlates(lIHand, lOThing, UWTrapRulesUw2.EnterMode);

			return UWDropOutcome.Dropped;
		}

		/// <summary>missile_fire from the player: the throw's aim from the pointer (player_settr), the thing's id and
		/// quality as the flight's; what is a missile (major 0, minor 1) hurts with its own table type and the missile skill's
		/// base. False when the start is blocked or nothing can fly here.</summary>
		private bool fThrow(UWObject pOThing, int piX, int piY, IUWHandVariant pIHand)
		{
			UWSessionMotion lOMotion = mOSession.World.Motion;
			DataImport lOData = mOSession.World.Data;

			if (lOMotion == null || lOMotion.Missiles == null || lOData == null)
				return false;

			UWPlayerRangedRules.AimOfSessionPlayer(piX, piY, pIHand.AimCentreX, pIHand.AimCentreY, out int liHeading, out int liPitch);

			bool lbMissile = UWMissileHitRules.HurtsWhatItHits(pOThing.ID) && lOData.ObjectProperties != null;
			UWPlayerVitals lOVitals = mOSession.PlayerState.Vitals;
			int liSkill = lOVitals != null ? lOVitals.GetSkill(UWPlayerData.Skill.Missile) : 0;

			return lOMotion.Missiles.LaunchFromSessionPlayer(pOThing, pOThing.ID, liHeading, liPitch, ThrownAmmoType,
				lbMissile ? UWPlayerAttack.GetThrownMissileBaseDamage(lOData, pOThing.ID, liSkill) : UWAttackResolution.NoMissileDamage,
				lbMissile ? UWPlayerAttack.GetMissileDamageType(lOData, pOThing.ID) : UWDamageTypes.Missile, -1,
				Scene != null ? Scene.Shooter : null, pOThing.Quality, mOSession.Game.Combat.ThrowSound) != null;
		}

		/// <summary>
		/// ReturnObject's drop from the player's eighth, feet and heading (the motion's): (player radius + item radius + 1)
		/// eighths ahead, then three more, where it must fit both times (UWMobileWorld.FindDropSpot); a lit light goes out
		/// once it is sure to fit; put down at the tail of the tile's list (UWLevelWorld.PutDownFromHand), lying in the
		/// player's facing (ours, per user 2026-09-07). False without room.
		/// </summary>
		private bool fPutDown(UWObject pOThing)
		{
			UWPlayerMotion lOMotion = mOSession.PlayerState.Motion;
			UWSessionMotion lOWorldMotion = mOSession.World.Motion;
			DataImport lOData = mOSession.World.Data;

			if (lOMotion == null || lOWorldMotion == null || lOData == null || mOSession.World.CurrentLevel == null)
				return false;

			int liX8 = lOMotion.Params.X >> 5;
			int liY8 = lOMotion.Params.Y >> 5;
			int liHeading = (lOMotion.CameraYaw >> 8) & 0xFF;

			if (!lOWorldMotion.Mobile.FindDropSpot(pOThing.ID, fRadius(lOData, UWObjectMechanics.AdventurerObjectId), fRadius(lOData, pOThing.ID),
				liX8, liY8, lOMotion.FeetZPos, liHeading, out int liSpotX8, out int liSpotY8, out int liRestZPos))
				return false;

			UWObjectMechanics.ExtinguishInWorld(pOThing, lOData.Textures);

			return mOSession.World.OwnWorld.PutDownFromHand(pOThing, liSpotX8, liSpotY8, liRestZPos,
				UWHeadings.DegreesToEighth(UWUnits.AngleToDegrees(lOMotion.CameraYaw)));
		}

		/// <summary>The thing is out of the hand: off the pointer, the carried light anew, the moonstone noted.</summary>
		private void fLeftPointer(UWInventoryModel pOInventory, UWObject pOThing, IUWHandVariant pIHand)
		{
			pOInventory.ReleaseCursorItem();
			pOInventory.ApplyCarriedLight();
			pIHand.OnPutIntoWorld(mOSession, pOThing);
		}

		/// <summary>The second game's check_pplate on the thing's square at its height, set off by the thing.</summary>
		private void fCheckPlates(IUWHandVariant pIHand, UWObject pOThing, int piMode)
		{
			if (pIHand.ChecksPlates && mOSession.World.CurrentLevel != null)
				mOSession.World.OwnWorld.CheckPlates(pOThing.TileX, pOThing.TileY, pOThing.ZPos, piMode, UWTrapRules.Setter.Thing);
		}

		private static int fRadius(DataImport pOData, int piObjectId)
		{
			return pOData.CommonObjectProperties != null && pOData.CommonObjectProperties.TryGet(piObjectId, out UWCommonObjectProperties.Entry lOEntry)
				? lOEntry.Radius : 0;
		}

		private void fSay(int piString)
		{
			if (piString >= 0 && Scene != null)
				Scene.Say(piString);
		}

		private void fSayLine(string psLine)
		{
			if (Scene != null)
				Scene.SayLine(psLine);
		}
	}
}
