using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// WHERE A MOVE OF THE PLAYER GOES - one target type for both games (cleanup plan 2 phase E2, E8a, 2026-12-11), what
	/// do_teleport receives and new_player_pos carries out (UnderworldExhumed event/WORLDEV.C, game/UWEDIT.C): the level,
	/// the square, the second game's trap word (trap_teleport_data: the fall, the heading; its automap bit) and how the
	/// caller wants it made. Until E8a the first game passed a level index and a tile through three entries of IUWWorld
	/// and the second game its own UWTravelTarget through a fourth.
	/// </summary>
	public struct UWTravelTarget
	{
		/// <summary>The 1-based level; 0 for the level the player is on.</summary>
		public int Level;

		public int TileX;

		public int TileY;

		/// <summary>Arrives near the ceiling, falling (the second game's player_setup with how 0).</summary>
		public bool Falls;

		/// <summary>Whether the arrival sets the heading, and the 16-bit heading it sets.</summary>
		public bool HasHeading;

		public int Heading;

		/// <summary>Whether the second game's trap stops the automap.</summary>
		public bool AutomapOff;

		/// <summary>The original's coordinates 0x3F: do_teleport skips its room test on the same level, the caller knows
		/// the square (Gate Travel's stone, the silver tree, the gem, the dream's return).</summary>
		public bool NoRoomTest;

		/// <summary>NewPlyFade 3: the view fades out before the move and in after it (a trap, a spell). The callers that
		/// move at once clear it.</summary>
		public bool Fade;

		/// <summary>The caller carries the move out itself, right after the request (the originals call new_player_pos
		/// directly: the death's return, the Void launch, a conversation's end, the jail). Else the move is made at the
		/// next tick's start.</summary>
		public bool AtOnce;

		/// <summary>npp_func: what the caller wants done inside the move, after the level's change and before the arrival's
		/// search (the second game's waking from the Void asks for its theme there, do_dreamret). Null for none.</summary>
		public System.Action AfterLevel;

		/// <summary>Ours: the player stands at this height (zpos) when he arrives on the square asked for, if it is above its
		/// floor (the Void's return to a bridge, UWVoidRulesUw2.WakesAtSleepHeightApplied); with nothing to stand on he falls.</summary>
		public bool HasArrivalZPos;

		public int ArrivalZPos;

		/// <summary>A trap's or a spell's move: recorded, faded.</summary>
		public static UWTravelTarget Faded(int piLevel, int piTileX, int piTileY)
		{
			return new UWTravelTarget { Level = piLevel, TileX = piTileX, TileY = piTileY, Fade = true };
		}

		/// <summary>A move the caller makes at once, without the fade.</summary>
		public static UWTravelTarget Now(int piLevel, int piTileX, int piTileY)
		{
			return new UWTravelTarget { Level = piLevel, TileX = piTileX, TileY = piTileY, AtOnce = true };
		}

		/// <summary>As Now, to a square the caller chose itself: no room test on the same level.</summary>
		public static UWTravelTarget NowTo(int piLevel, int piTileX, int piTileY)
		{
			return new UWTravelTarget { Level = piLevel, TileX = piTileX, TileY = piTileY, AtOnce = true, NoRoomTest = true };
		}

		/// <summary>The level the target takes the player to: its own, or piCurrentLevel for 0.</summary>
		public int LevelFrom(int piCurrentLevel)
		{
			return Level == 0 ? piCurrentLevel : Level;
		}
	}

	/// <summary>
	/// WHAT THE REQUEST AND THE MOVE ASK OF THE GAME'S WORLD (the engine's side of the level travel; the level loader).
	/// </summary>
	public interface IUWTravelSeat
	{
		/// <summary>find_good_x_and_y over the level the player is on (UWArrivalRules): the strict pass, or the pass that
		/// clears what stands in the way.</summary>
		bool FindArrivalTile(int piTileX, int piTileY, bool pbClear, out int piFoundX, out int piFoundY);

		/// <summary>arena_player_runs' talk: the first fighter speaks to the player who ran.</summary>
		void TalkAfterRun(UWNpc pOFighter);

		// ------------------------------------------------- The carrying out's rows (E8b)

		/// <summary>The world of things of the level in hand (doors, things taken out and put down, damage).</summary>
		IUWWorld World { get; }

		/// <summary>The lists of the level in hand; another after BuildLevel.</summary>
		UWWorldEdit Edit { get; }

		/// <summary>The trap host of the level in hand, for the second game's leaving triggers; null where there is none.</summary>
		IUWTrapHost Traps { get; }

		/// <summary>Whether the world has the level (1-based; the second game's world has places without one).</summary>
		bool HasLevel(int piLevel);

		/// <summary>SaveLevel's part of ours: the level in play goes into its data (UWWorldCapture.CaptureLevel).</summary>
		void CaptureLevel();

		/// <summary>GetLevel: the level (1-based) becomes the one in hand, its scene built.</summary>
		void BuildLevel(int piLevel);

		/// <summary>What the player carries, as its chain runs (UWCarriedSlots), and how many objects that is with
		/// contents.</summary>
		IList<UWObject> CarriedChain();

		int CarriedObjectCount();

		/// <summary>The player onto the tile's centre, on its floor.</summary>
		void PlacePlayer(int piTileX, int piTileY);

		/// <summary>The player turned to a heading (the original's 16 bit circle).</summary>
		void SetHeading(int piHeading);

		/// <summary>player_setup: put onto the square, not moved there (no enter plates at the arrival).</summary>
		void PlayerSetUp();

		/// <summary>player_setup with how 0: the player near the ceiling over the tile and falling, when that is above
		/// where he stands.</summary>
		void DropFromCeiling(int piTileX, int piTileY);

		/// <summary>The player at the tile's centre at this height (zpos) when it is above the floor there, then falling
		/// onto what holds him (UWTravelTarget.HasArrivalZPos).</summary>
		void RaisePlayerTo(int piTileX, int piTileY, int piZPos);

		/// <summary>ChangeLevel's Sched_SetAllClocks: the new level catches up on its schedules (the second game's).</summary>
		void CatchUpSchedules();

		/// <summary>The level's load as the music hears it (IUWMusicDirector.LevelChanged).</summary>
		void LevelMusic();

		// ------------------------------------------------- The move's black (E8c)

		/// <summary>
		/// fadeout3d, the move, fadein3d (new_player_pos with NewPlyFade 3): the view fades out, pfAtBlack runs at full
		/// black, the view fades in, pfAtEnd runs. THE WORLD STANDS MEANWHILE (D44; the original's fades run inside the
		/// one call): the seat holds the clock from the call to the end. False when no black can be shown now (the view
		/// is black already - a night's sleep): nothing is held, the caller moves at once.
		/// </summary>
		bool Black(System.Action pfAtBlack, System.Action pfAtEnd);

		/// <summary>
		/// Another black holds the view and ends by itself - another blink with its action or end waiting, the first
		/// game's window black: a fading move WAITS for its end (UWLevelTravel.RunPending). The second game's night is
		/// not busy: its black takes the move at its middle (UWViewBlack.Blink; hand test 374, 2026-12-11 - the move was
		/// first made at once in the night's first, still clear frame and the Void showed before the night; then it
		/// waited for the night's end and the camp showed between the two blacks; in the original, per user, no
		/// picture shows between them).
		/// </summary>
		bool BlackBusy { get; }

		/// <summary>
		/// ChangeLevel's first steps, both games (GAMEWRAP.C): clear_fight_state - a swing or an aimed shot under way ends,
		/// the weapon ready - and the use-on mode with its thing at the pointer ends (GameInputMode 2, CursorObjPtr 0).
		/// E8d candidate 4 (2026-12-11): neither was done on our level change.
		/// </summary>
		void EndFightAndUseOn();
	}

	/// <summary>
	/// THE STEPS OF THE LEVEL TRAVEL WHERE THE GAMES PART (E8a): what do_teleport tests and does for the player beyond
	/// the room test both games share - the first game nothing; the second game its refusal asleep in the Void, the
	/// jail's escape and the pits' run (uw2 event/WORLDEV.C:187-219).
	/// </summary>
	public interface IUWTravelVariant
	{
		/// <summary>Whether the request is refused before anything else (UW2: asleep in the Void, out of its world).</summary>
		bool Refuses(UWGameSession pOSession, UWTravelTarget pOTarget);

		/// <summary>The night's black fades out and in (UWSessionBlack.FadeSeconds each), its time between; the first game's is
		/// a hard black (G-f3a, the view black's style row until then).</summary>
		bool NightFades { get; }

		/// <summary>A blink asked for while the night is black takes the night's black (its action at the night's middle, its
		/// end at the night's end); otherwise the night and a flash make a move wait and refuse a blink. The second game's
		/// (hand test 374).</summary>
		bool BlinkRidesNight { get; }

		/// <summary>The request's effects before the room test (UW2: out of the cell is an escape).</summary>
		void BeforeRoomTest(UWGameSession pOSession, UWTravelTarget pOTarget);

		/// <summary>The request is accepted, the target's level and square final (UW2: a fighter of the pits who leaves his
		/// quarter of the arena has run).</summary>
		void Accepted(UWGameSession pOSession, UWTravelTarget pOTarget, int piFromLevel, IUWTravelSeat pISeat);

		// ------------------------------------------------- The carrying out's rows (E8b, UWLevelTravel.Carry)

		// The row CarriedTakeNumbers (the second game's carried things took no numbers) went with E8e (D46, 2026-12-11):
		// both games' carried things give their numbers back and take new ones on every change of level.

		/// <summary>The move begins (UW2: a trap's target with the bit stops the automap on the level left).</summary>
		void Starting(UWGameSession pOSession, UWTravelTarget pOTarget, int piFromLevel);

		/// <summary>do_level_hacks(from, 1) and what else belongs to leaving, the level left still in hand and its
		/// creatures sent home already (UW1: Tybal's orb gives the mana back; UW2: the level hacks, the automap's level).
		/// Only on a change of level (ChangeLevel).</summary>
		void Leaving(UWGameSession pOSession, int piFromLevel, int piToLevel, IUWTravelSeat pISeat);

		/// <summary>do_level_hacks(to, 0)'s part before the arrival's search, the new level in hand (UW2: on level 1 the
		/// player forgets who struck him last, the door on the asked square opens, the Tombs' undead die; then the mana capped
		/// and the schedules caught up, ChangeLevel's last calls, E8f). Only on a change
		/// of level; piTileX/piTileY are the square asked for, before the arrival's search (NewPlayerX/Y).</summary>
		void Built(UWGameSession pOSession, int piToLevel, int piTileX, int piTileY, IUWTravelSeat pISeat);

		/// <summary>The player stands on his square (UW2: the music, npp_func's pits).
		/// Not reached when the level had no room and the player died.</summary>
		void Arrived(UWGameSession pOSession, int piToLevel, bool pbLevelChanged, int piTileX, int piTileY, IUWTravelSeat pISeat);
	}

	public sealed class UWTravelVariantUw1 : IUWTravelVariant
	{
		public bool NightFades => false;

		public bool BlinkRidesNight => false;

		/// <summary>Nothing: the first game's teleport has no bits beside its place.</summary>
		public void Starting(UWGameSession pOSession, UWTravelTarget pOTarget, int piFromLevel)
		{
		}

		/// <summary>Tybal's orb drains the mana in its lair and gives it back on leaving (UWTybalOrbRules); the first
		/// game's do_level_hacks has no more for ours.</summary>
		public void Leaving(UWGameSession pOSession, int piFromLevel, int piToLevel, IUWTravelSeat pISeat)
		{
			UWTybalOrbRules.OnLevelChange(pOSession.PlayerState.Vitals, piFromLevel - 1, piToLevel - 1);
		}

		/// <summary>Nothing: the first game has no arriving hack before the search.</summary>
		public void Built(UWGameSession pOSession, int piToLevel, int piTileX, int piTileY, IUWTravelSeat pISeat)
		{
		}

		/// <summary>Nothing: the first game's level themes run on, it has no schedules and no pits.</summary>
		public void Arrived(UWGameSession pOSession, int piToLevel, bool pbLevelChanged, int piTileX, int piTileY, IUWTravelSeat pISeat)
		{
		}

		public bool Refuses(UWGameSession pOSession, UWTravelTarget pOTarget)
		{
			return false;
		}

		public void BeforeRoomTest(UWGameSession pOSession, UWTravelTarget pOTarget)
		{
		}

		public void Accepted(UWGameSession pOSession, UWTravelTarget pOTarget, int piFromLevel, IUWTravelSeat pISeat)
		{
		}
	}

	public sealed class UWTravelVariantUw2 : IUWTravelVariant
	{
		public bool NightFades => true;

		public bool BlinkRidesNight => true;

		/// <summary>The teleport trap's bit: the automap stops on the level left (UWAutomapStateUw2.StopByTrap).</summary>
		public void Starting(UWGameSession pOSession, UWTravelTarget pOTarget, int piFromLevel)
		{
			UWPlayerFile lOFile = fFile(pOSession);

			if (!pOTarget.AutomapOff || lOFile == null)
				return;

			UWAutomapStateUw2.StopByTrap(lOFile, piFromLevel);
			UWLog.Info("[Session] The teleport trap stops the automap on level " + piFromLevel + ".");
		}

		/// <summary>do_level_hacks(from, 1) with the level still in hand (UWLevelHacksUw2.Leaving, G6 part 5), then the
		/// automap's change of level.</summary>
		public void Leaving(UWGameSession pOSession, int piFromLevel, int piToLevel, IUWTravelSeat pISeat)
		{
			UWPlayerFile lOFile = fFile(pOSession);

			if (lOFile == null)
				return;

			UWLevelHacksUw2.Leaving(pOSession, piFromLevel, lOFile, pISeat.World, pISeat.Traps);
			UWAutomapStateUw2.ChangeLevel(lOFile, piFromLevel, piToLevel);
		}

		/// <summary>do_level_hacks(to, 0) inside ChangeLevel, before new_player_pos's search: on level 1 the player object
		/// forgets who struck him last, and UWLevelHacksUw2.Arriving (G6 part 5) - the door on the ASKED square opens
		/// (gruesome_door_hack on NewPlayerX/Y), the Tombs' undead die. E8d candidate 3 (2026-12-11): the door looked for on
		/// the square the search FOUND, after it - a shut door took its square's room and the player stood beside it
		/// (Pins/teleports.txt: L02 #1010 to 37/40, L03 #1012 to 15/53).
		/// Then ChangeLevel's last two calls (E8f, D47, 2026-12-12), both still before the search and the player's move:
		/// restore_mana(ThePlayer, 0) caps the mana at its maximum (UWPlayerVitals.CapManaOnLevelChange; it was not done
		/// on our change of level), and Sched_SetAllClocks(1) lets the new level catch up on its schedules
		/// (CatchUpSchedules, G6 part 1; it ran in Arrived, after the search, so a creature a schedule moved onto the
		/// asked square did not yet take its room).</summary>
		public void Built(UWGameSession pOSession, int piToLevel, int piTileX, int piTileY, IUWTravelSeat pISeat)
		{
			UWPlayerFile lOFile = fFile(pOSession);

			if (lOFile != null)
			{
				if (piToLevel == 1)
					UWDeathRulesUw2.SetPlayerLastHit(lOFile, 0);

				UWLevelHacksUw2.Arriving(pOSession, piToLevel, piTileX, piTileY, lOFile, pISeat.World);
			}

			pOSession.PlayerState.Vitals?.CapManaOnLevelChange();
			pISeat.CatchUpSchedules();
		}

		/// <summary>The level's walking theme (GAMEWRAP.C:457, set_random_walking_music(-2); UW2 plan phase 5 part A), and
		/// new_player_pos's npp_func: set_me_inarena after a challenge or a fight's set-up (G6 part 4). The schedules
		/// moved to Built (E8f).</summary>
		public void Arrived(UWGameSession pOSession, int piToLevel, bool pbLevelChanged, int piTileX, int piTileY, IUWTravelSeat pISeat)
		{
			UWPlayerFile lOFile = fFile(pOSession);

			if (pbLevelChanged)
				pISeat.LevelMusic();

			if (lOFile != null && UWArenaRulesUw2.Arrive(lOFile))
				UWLog.Info("[Session] In the pits.");
		}

		/// <summary>do_teleport: asleep in the Void, no teleport leads out of its world (G6, the Void).</summary>
		public bool Refuses(UWGameSession pOSession, UWTravelTarget pOTarget)
		{
			UWPlayerFile lOFile = fFile(pOSession);

			if (lOFile == null || !UWVoidRulesUw2.TeleportRefused(lOFile, pOTarget.Level))
				return false;

			UWLog.Info("[Session] Asleep in the Void: the teleport to level " + pOTarget.Level + " does not go.");

			return true;
		}

		/// <summary>do_teleport's jail test (G6 part 3): out of the cell by a teleport is an escape (quest 112 off, 124
		/// on).</summary>
		public void BeforeRoomTest(UWGameSession pOSession, UWTravelTarget pOTarget)
		{
			UWPlayerFile lOFile = fFile(pOSession);

			if (lOFile != null && UWDeathRulesUw2.CheckEscape(lOFile, pOTarget.Level, pOTarget.TileX, pOTarget.TileY))
				UWLog.Info("[Session] Out of the jail by a teleport: escaped (quest 124).");
		}

		/// <summary>do_teleport's pits test (G6 part 4): in a fight, a teleport to another level, out of the arena or into
		/// another of its quarters is running away (arena_player_runs).</summary>
		public void Accepted(UWGameSession pOSession, UWTravelTarget pOTarget, int piFromLevel, IUWTravelSeat pISeat)
		{
			UWPlayerFile lOFile = fFile(pOSession);
			UWPlayerMotion lOMotion = pOSession.PlayerState.Motion;

			if (lOFile == null || lOMotion == null || !UWPlayerRecordUw2.IsInPits(lOFile))
				return;

			UWTilePos lOFrom = UWSessionAvatar.FeetSpotOf(lOMotion).Tile;

			if (!UWArenaRulesUw2.TeleportRuns(lOFile, pOTarget.Level, piFromLevel, pOTarget.TileX, pOTarget.TileY, lOFrom.X, lOFrom.Y))
				return;

			UWArenaRulesUw2.PlayerRuns(lOFile, pOSession.World.CurrentLevel, pONpc =>
			{
				if (pONpc != null && pISeat != null)
					pISeat.TalkAfterRun(pONpc);
			});
			UWLog.Info("[Session] Out of the pit fight by a teleport: running away.");
		}

		private static UWPlayerFile fFile(UWGameSession pOSession)
		{
			return pOSession != null ? pOSession.PlayerState.Record.FileUw2 : null;
		}
	}
}
