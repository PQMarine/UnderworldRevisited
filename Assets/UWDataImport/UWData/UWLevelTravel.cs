using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE PLAYER'S MOVE TO ANOTHER PLACE, ONCE FOR BOTH GAMES (cleanup plan 2 phase E2, E8; the session's). The originals
	/// do it in two parts (UnderworldExhumed event/WORLDEV.C and game/UWEDIT.C, the same shape in both games):
	///
	///   do_teleport, THE REQUEST (Request, E8a): the game's own refusal (IUWTravelVariant); on the level the player is on
	///     the strict room search must find a tile near the target, else nothing happens - unless the caller knows the
	///     square (the coordinates 0x3F, UWTravelTarget.NoRoomTest); then NewPlayerX, NewPlayerY and NewPlayerLevel are
	///     written and nothing moves. A later request replaces an earlier one, as the three words do.
	///   new_player_pos, THE MOVE (Carry, E8b): at the start of the next pass (RunPending at the tick's stage
	///     NewPlayerPos, E8c - both games' since D43), between its fade out and its fade in when the target fades
	///     (IsFading; D44 the world stands, D45 the first game's too), or at once by the callers that call it themselves
	///     (UWTravelTarget.AtOnce). ChangeLevel when the level differs - the level
	///     left written down, its creatures sent home, do_level_hacks(from, 1), the next level in hand,
	///     do_level_hacks(to, 0) - then the arrival's search (the strict pass, the clearing one, else hp 0), the heading,
	///     player_setup. The steps that differ by game are IUWTravelVariant's rows, the scene's are IUWTravelSeat's.
	///
	/// Until E8a the first game kept the pending move in the level loader, the second game had none (its move was made at
	/// once or at its blink's black) and held do_teleport's tests inside the move. Until E8b each game had its own
	/// carrying out in the level loader (TravelTo, fUw2TeleportNow), with the second game's level hacks beside it.
	/// </summary>
	public sealed class UWLevelTravel
	{
		/// <summary>A requested move waits for its carrying out.</summary>
		public bool HasPending { get; private set; }

		/// <summary>The waiting move: its level resolved (never 0), its square the room test's.</summary>
		public UWTravelTarget Pending { get; private set; }

		/// <summary>How many requests were accepted (do_teleport's answer 0x10): the player's movement asks whether its
		/// triggers teleported - a fall that ended on one leaves no impact (UWSessionMovement.StepTriggers).</summary>
		public int Count { get; private set; }

		/// <summary>
		/// do_teleport for the player. False when the game refuses it or the level the player is on has no room near
		/// the target; then nothing is recorded. pISeat searches the level (and serves the game's rows).
		/// </summary>
		public bool Request(UWGameSession pOSession, UWTravelTarget pOTarget, IUWTravelSeat pISeat)
		{
			UWLevel lOLevel = pOSession != null ? pOSession.World.CurrentLevel : null;

			if (lOLevel == null || pISeat == null)
				return false;

			// The move's black runs (the world stands, nothing asks in the original): counted, not taken.
			if (IsFading)
			{
				Count++;

				return false;
			}

			IUWTravelVariant lIGame = pOSession.Game.Travel;
			int liHere = lOLevel.LevelNumber;

			if (lIGame.Refuses(pOSession, pOTarget))
				return false;

			lIGame.BeforeRoomTest(pOSession, pOTarget);

			if (pOTarget.LevelFrom(liHere) == liHere && !pOTarget.NoRoomTest
				&& pOTarget.TileX != UWArrivalRules.NoSearchCoordinate && pOTarget.TileY != UWArrivalRules.NoSearchCoordinate)
			{
				if (!pISeat.FindArrivalTile(pOTarget.TileX, pOTarget.TileY, false, out int liX, out int liY))
				{
					UWLog.Info(string.Format("[Travel] To tile {0}/{1} of this level: no room, nothing happens.", pOTarget.TileX, pOTarget.TileY));

					return false;
				}

				pOTarget.TileX = liX;
				pOTarget.TileY = liY;
			}

			pOTarget.Level = pOTarget.LevelFrom(liHere);
			lIGame.Accepted(pOSession, pOTarget, liHere, pISeat);

			Pending = pOTarget;
			HasPending = true;
			Count++;

			return true;
		}

		/// <summary>The move's black runs: the view fades out, the move is made at full black, the view fades in
		/// (NewPlyFade 3). The world stands meanwhile, and a request is not taken (Request).</summary>
		public bool IsFading { get; private set; }

		/// <summary>
		/// THE STAGE NewPlayerPos, the tick's first (new_player_pos, the pass's first handler): the move that waits is
		/// carried out - a fading one between its fade out and its fade in (IUWTravelSeat.Black), another at once. A
		/// fading move waits while another black runs (IUWTravelSeat.BlackBusy); a seat that can show no black moves at once. Until E8c only the first game's move waited for this stage,
		/// without a black; the second game's was made at the call or at its blink's black.
		/// </summary>
		public void RunPending(UWGameSession pOSession, IUWTravelSeat pISeat)
		{
			if (IsFading || pISeat == null || !HasPending)
				return;

			// A fading move waits while another black lies over the view (the night's): it starts its own after it.
			if (Pending.Fade && pISeat.BlackBusy)
				return;

			if (!TakePending(out UWTravelTarget lOMove))
				return;

			if (lOMove.Fade)
			{
				IsFading = true;

				if (pISeat.Black(() => Carry(pOSession, lOMove, pISeat), () => IsFading = false))
					return;

				IsFading = false;
			}

			Carry(pOSession, lOMove, pISeat);
		}

		/// <summary>new_player_pos with no room at all: hp 0 (uw1 game/UWEDIT.C, uw2 game/UWEDIT.C:479-485).</summary>
		public const int NoRoomDamage = 0x7FFF;

		/// <summary>
		/// new_player_pos for the player: the move pOTarget (its level resolved by Request, or by the level in hand)
		/// carried out. False when nothing moved - a level the world does not have. No move is refused for following another
		/// closely: the original has no lockout (E8d candidate 2, 2026-12-11; the first game dropped a move asked for within
		/// 192 ticks of the last one, a lockout made for the trigger volumes of phase D). A move that found no
		/// room is carried out: the player lies dead on the target's square.
		/// </summary>
		public bool Carry(UWGameSession pOSession, UWTravelTarget pOTarget, IUWTravelSeat pISeat)
		{
			UWLevel lOLevel = pOSession != null ? pOSession.World.CurrentLevel : null;

			if (lOLevel == null || pISeat == null)
				return false;

			IUWTravelVariant lIGame = pOSession.Game.Travel;
			int liFrom = lOLevel.LevelNumber;
			int liTo = pOTarget.LevelFrom(liFrom);

			// Any move made drops one that still waits (a death's return, the debug jump).
			HasPending = false;

			lIGame.Starting(pOSession, pOTarget, liFrom);

			if (!pISeat.HasLevel(liTo))
			{
				UWLog.Warning("[Travel] To level " + liTo + ", which is not in this world.");

				return false;
			}

			bool lbChanged = liTo != liFrom;

			// ChangeLevel (GAMEWRAP.C): SaveLevel, do_level_hacks(from, 1), GetLevel, do_level_hacks(to, 0) - only when the
			// level differs (new_player_pos). E8d candidate 1 (2026-12-11): the first game built its level anew for a move
			// within it as well - a fresh creature clock and kin alarm, the flights forgotten, the effects' slots released.
			if (lbChanged)
			{
				// clear_fight_state and the use-on mode's end, before anything of the level goes.
				pISeat.EndFightAndUseOn();

				// What happened here into the level's data before its scene goes - otherwise everything would be as
				// before on coming back (UWWorldCapture.CaptureLevel).
				pISeat.CaptureLevel();

				// On leaving a level the original tidies up among its creatures: home to the home tile, wounds partly
				// healed, allies independent again, the attitude per race balanced (UWLevelExit; the second game's
				// level moves on as if time had passed, G3 part H5).
				if (pISeat.Edit != null)
					UWLevelExit.LeaveLevel(pISeat.Edit, pOSession.Game);

				lIGame.Leaving(pOSession, liFrom, liTo, pISeat);

				// The carried objects leave the old level's static slots (ClearObjectList_ovr118_4BE), after the
				// running effects gave back theirs, and take new ones in the next (ovr118_3CB) - UWCarriedSlots and
				// UWLevelChangeRules.
				// Both games (E8e, D46: the second game's carried things took no numbers until then).
				IList<UWObject> lOCarried = pISeat.CarriedChain();

				UWLevelChangeRules.Leave(pISeat.Edit, lOCarried);

				pISeat.BuildLevel(liTo);

				// GetLevel's order (decision 9): the level is built, the slots are taken, room is made only for what
				// they did not cover - around the tile the player arrives on. RestorePlayerInv ends with
				// FixPlayerEquips: a worn curse strikes on arrival (the player host's pass, 2026-10-12).
				if (lOCarried != null)
				{
					int liCarried = pISeat.CarriedObjectCount();
					int liCulled = UWLevelChangeRules.Arrive(pISeat.Edit, lOCarried, liCarried, fOnMap(pOTarget.TileX), fOnMap(pOTarget.TileY));

					pOSession.PlayerState.Host?.RequestStatusPass();

					if (liCulled > 0)
						UWLog.Info(string.Format("[Travel] Level {0}: {1} carried objects arrived in a full level, culled {2}.", liTo, liCarried, liCulled));
				}

				lIGame.Built(pOSession, liTo, pOTarget.TileX, pOTarget.TileY, pISeat);
			}

			// npp_func, after ChangeLevel and before the search.
			pOTarget.AfterLevel?.Invoke();

			// WHERE HE ARRIVES (new_player_pos, UWArrivalRules): the nearest tile with room, then the same search
			// clearing what stands in the way, then - nowhere at all - death, without the set-up.
			bool lbFound = pISeat.FindArrivalTile(pOTarget.TileX, pOTarget.TileY, false, out int liX, out int liY)
				|| pISeat.FindArrivalTile(pOTarget.TileX, pOTarget.TileY, true, out liX, out liY);

			if (!lbFound)
			{
				pISeat.PlacePlayer(pOTarget.TileX, pOTarget.TileY);

				if (pISeat.World != null)
					pISeat.World.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.ArrivalNowhere(NoRoomDamage)));

				UWLog.Info(string.Format("[Travel] To level {0}, tile {1}/{2}: no room - the player dies.", liTo, pOTarget.TileX, pOTarget.TileY));

				return true;
			}

			if (pOTarget.HasHeading)
				pISeat.SetHeading(pOTarget.Heading);

			pISeat.PlacePlayer(liX, liY);

			// player_setup: put onto the square, not moved there - no enter plates at the arrival.
			pISeat.PlayerSetUp();

			if (pOTarget.Falls)
				pISeat.DropFromCeiling(liX, liY);

			if (pOTarget.HasArrivalZPos && liX == pOTarget.TileX && liY == pOTarget.TileY)
				pISeat.RaisePlayerTo(liX, liY, pOTarget.ArrivalZPos);

			UWLog.Info(string.Format("[Travel] To level {0}, tile {1}/{2} for {3}/{4}{5}.", liTo, liX, liY, pOTarget.TileX, pOTarget.TileY,
				pOTarget.Falls ? ", falling" : string.Empty));

			lIGame.Arrived(pOSession, liTo, lbChanged, liX, liY, pISeat);

			return true;
		}

		private static int fOnMap(int piTile)
		{
			return piTile < 0 ? 0 : (piTile > UWWorldScale.TilesPerAxis - 1 ? UWWorldScale.TilesPerAxis - 1 : piTile);
		}

		/// <summary>The waiting move handed to who carries it out; nothing waits afterwards.</summary>
		public bool TakePending(out UWTravelTarget pOTarget)
		{
			pOTarget = Pending;

			if (!HasPending)
				return false;

			HasPending = false;

			return true;
		}

		/// <summary>A move made by another way drops the one that waits (a death's return, the debug jump).</summary>
		public void DropPending()
		{
			HasPending = false;
		}
	}
}
