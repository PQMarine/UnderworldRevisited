using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE DEATH'S SEAT WITHOUT A SCENE (cleanup plan 2, phase G step G-f4c-2, 2026-12-20): the rows of player_is_dead the
	/// death's flow (UWDeathFlow) asks of its seat, from the session alone - the run without Unity (UWGameFacade) takes its
	/// deaths here, the game's scene keeps its own seats (UWDeath, UWDeathUw2) with the pictures and the music. Each row does
	/// what the scene's seat does to the rules: the fight ended (the first game's command and attack, the second game's
	/// attack), the bones put down at the player's feet, the clock's death hold, the cutscene as the session's sequence
	/// (waited for until it ends), the view's black on the session, the move through the travel seat, the second game's
	/// stain, automap and line after the return, the Void's punt_void through the night's seat.
	///
	/// NOT HERE (the scene's alone until phase G2): the second game's jail (put_player_in_jail's guards, British, the cell's
	/// trigger and move), the thing on the pointer (no pointer without a scene) and the main menu after the end. The jail
	/// logs and leaves the player where he is; without a menu the flow ends as the scene's does without one.
	/// </summary>
	public sealed class UWSessionDeathSeat : IUWDeathSeat
	{
		private readonly UWGameSession mOSession;

		private UWDeathFacts mOFacts;

		public UWSessionDeathSeat(UWGameSession pOSession)
		{
			mOSession = pOSession;
		}

		private bool fSecondGame => mOSession.Game.Game == UWGame.Uw2;

		public void Dying(UWGameSession pOSession, UWDeathFacts pOFacts)
		{
			mOFacts = pOFacts;
			UWLog.Info("[Session] The player dies on level " + pOFacts.Level + " (no scene).");
		}

		public void PutInJail(UWDeathFacts pOFacts)
		{
			UWDeathRulesUw2.PutInJail(mOSession, pOFacts.Vitals, pOFacts.Level);
		}

		public void WakeFromVoid()
		{
			mOSession.World.SleepSeat.WakeFromVoid();
		}

		public void DeathMusic()
		{
		}

		/// <summary>clear_fight_state: the first game's weapon put away with its attack reset (Interaction.LeaveCombatMode),
		/// the second game's attack cleared (UWAttackUw2.ClearFight).</summary>
		public void EndFight()
		{
			if (fSecondGame)
			{
				mOSession.Attack.Clear();
				return;
			}

			if (!mOSession.Command.IsFight)
				return;

			mOSession.Command.LeaveFight();
			mOSession.Attack.Reset();
		}

		public void DropCursorThing()
		{
		}

		/// <summary>The bones at the player's feet as UWDeath puts them: the floor's point under the motion's place, then the
		/// owner, the feet's height and the motion's eighth.</summary>
		public void LeaveBones(int piObjectId)
		{
			UWPlayerMotion lOMotion = mOSession.PlayerState.Motion;
			UWObject lOBones = lOMotion != null
				? fPutDown(piObjectId, UWUnits.OriginalToWorldAxis(lOMotion.Params.X), UWUnits.OriginalToWorldAxis(lOMotion.Params.Y), -1, -1)
				: null;

			if (lOBones == null)
				return;

			lOBones.Owner = (ushort)UWEndgameRules.BonesOwner;
			lOBones.ZPos = lOMotion.FeetZPos;
			lOBones.XPos = (ushort)((lOMotion.Params.X & 0xFF) >> 5);
			lOBones.YPos = (ushort)((lOMotion.Params.Y & 0xFF) >> 5);
		}

		public void HoldClock()
		{
			UWClockHolds.Hold(UWClockHolds.DeathHold);
		}

		public void ReleaseClock()
		{
			UWClockHolds.Release(UWClockHolds.DeathHold);
		}

		/// <summary>The cutscene as the session's sequence (D180 (a)): pfThen at its end, in that frame (the scene's seat the
		/// same since G-f4c-2); not when another sequence takes its place.</summary>
		public void PlayCutscene(int piCutscene, Action pfThen)
		{
			mOSession.Sequence.Play(piCutscene, pfThen);
		}

		public bool Black(Action pfAtBlack)
		{
			return mOSession.Black.Blink(pfAtBlack, null);
		}

		public void Travel(UWTravelTarget pOPlace)
		{
			mOSession.World.LevelWorld?.Travel(pOPlace);
		}

		/// <summary>The first game: the flasks' fill (its rolls are the game's; theme 4 is music). The second game: do_gem's
		/// stain on an open square at its floor and fine place, the automap on, the line.</summary>
		public void AfterReturn(UWTravelTarget pOPlace)
		{
			if (!fSecondGame)
			{
				mOSession.PlayerState.Flasks.StartFill();
				return;
			}

			UWLevel lOLevel = mOSession.World.CurrentLevel;
			UWTile lOTile = lOLevel != null ? lOLevel.GetTile(pOPlace.TileX, pOPlace.TileY) : null;

			if (lOTile != null && lOTile.TileType == UWTile.TileTypeEnum.open)
			{
				UWObject lOStain = fPutDown(UWDeathRulesUw2.WakingStain, UWUnits.TileCentreToWorldAxis(pOPlace.TileX),
					UWUnits.TileCentreToWorldAxis(pOPlace.TileY), pOPlace.TileX, pOPlace.TileY);

				if (lOStain != null && mOFacts != null)
				{
					lOStain.ZPos = lOTile.FloorHeight / 2;
					lOStain.XPos = (ushort)mOFacts.StainFineX;
					lOStain.YPos = (ushort)mOFacts.StainFineY;
				}
			}

			UWAutomapStateUw2.TurnOn(mOSession.PlayerState.Record.FileUw2);

			IUWWorld lIWorld = mOSession.World.LevelWorld;

			lIWorld?.Presentation.AddMessage(UWText.Block(mOSession.World.Data, 1, UWDeathRulesUw2.RegainString + 1, string.Empty));
		}

		public bool LeaveToMenu()
		{
			return false;
		}

		/// <summary>A new object put down at a world point as the level loader's SpawnObjectById with a place does: in the
		/// tile under the point (or the tile given), the eighth nearest to it, the floor's height there.</summary>
		private UWObject fPutDown(int piObjectId, float pfWorldX, float pfWorldZ, int piTileX, int piTileY)
		{
			UWSessionWorld lOWorld = mOSession.World;

			if (lOWorld.CurrentLevel == null || !lOWorld.IsLevelBuilt)
				return null;

			UWWorldPlacement lOPlacement = lOWorld.Placement;

			if (piTileX < 0)
			{
				UWTilePos lOAt = UWTileQueries.WorldToTile(pfWorldX, pfWorldZ);

				piTileX = lOAt.X;
				piTileY = lOAt.Y;
			}

			UWObject lOObject = lOPlacement.PrepareNew(piObjectId, piTileX, piTileY, 0, -1, null);

			if (lOObject == null)
				return null;

			bool lbPlaced = lOPlacement.PlaceAtFloor(lOObject, piTileX, piTileY, UWTileQueries.WorldToSubTile(pfWorldX, piTileX),
				UWTileQueries.WorldToSubTile(pfWorldZ, piTileY), lOPlacement.FloorZPosAtPoint(piTileX, piTileY, pfWorldX, pfWorldZ),
				UWWorldEdit.Arrival.PutDown, false, true, -1, -1);

			return lbPlaced ? lOObject : null;
		}
	}
}
