using System;

namespace UWDataImport.UWData
{
	/// <summary>What player_is_dead does with this death (IUWDeathVariant.Decide).</summary>
	public enum UWDeathOutcome
	{
		/// <summary>The first game's last talisman is gone: no death, the hit points set (UWDeathRules.SparedVitality).</summary>
		Spared,

		/// <summary>The second game's castle people killed the player on level 1: put_player_in_jail.</summary>
		Jail,

		/// <summary>The second game's player dies in the Ethereal Void: punt_void wakes them, the death comes again.</summary>
		Void,

		/// <summary>The death, then npp_func's return: the first game's silver tree, the second game's gem.</summary>
		Return,

		/// <summary>The death, then real_death(1): the final cutscene and the main menu.</summary>
		Final
	}

	/// <summary>The death's world as the seat finds it when the death is due (IUWDeathSeat), what the game's rules read.</summary>
	public sealed class UWDeathFacts
	{
		/// <summary>The level the player died on, 1-based.</summary>
		public int Level;

		/// <summary>The levels the game has.</summary>
		public int LevelCount;

		/// <summary>The level the player died on.</summary>
		public UWLevel CurrentLevel;

		/// <summary>A level by its 0-based index, null where there is none (the first game's tree search).</summary>
		public Func<int, UWLevel> LevelAt;

		/// <summary>The second game's player record (last_hit, the Void, the pits); null in the first game.</summary>
		public UWPlayerFile FileUw2;

		/// <summary>The session player's vitals.</summary>
		public UWPlayerVitals Vitals;

		/// <summary>The second game's waking stain's place in its square, set by the return's place (do_gem's xoff and yoff,
		/// 1 to 5; the original sets the fine x from yoff and the fine y from xoff, uw2 SKILLS.C:705-706). E10f D59.</summary>
		public int StainFineX;

		public int StainFineY;
	}

	/// <summary>
	/// THE STEPS OF player_is_dead WHERE THE GAMES PART (cleanup plan 2 phase E2 step E10c, 2026-12-12; uw1 game/SKILLS.C:820,
	/// uw2 :802): the gates, the loss, the bones, npp_func's place and the black and cutscene around the return. The shape
	/// is UWDeathFlow's.
	/// </summary>
	public interface IUWDeathVariant
	{
		/// <summary>Whether the tick may take a due death now (UWGameTick.StepDeathDetection; twins Z1, 2026-12-16, a game
		/// test in the tick until then): UW1 not while the end plays and only with the world and the character up; UW2 not
		/// while talking.</summary>
		bool MayTakeDeath(bool pbTalking, bool pbEnding, bool pbWorldAndCharacter);

		/// <summary>The gates in the original's order: the first game spares the player whose last talisman is gone, the
		/// second jails a player the castle's people killed on level 1 and wakes one who dies in the Void; then the return
		/// or the end.</summary>
		UWDeathOutcome Decide(UWDeathFacts pOFacts);

		/// <summary>What the death takes before its loss besides the experience (the second game's pits: the fighters stand
		/// down, the list, the record and Jospur's debt go).</summary>
		void OnDying(UWDeathFacts pOFacts);

		/// <summary>The experience the death takes (the first game an eighth, the second a ninth).</summary>
		int ExperienceLoss(int piExperience);

		/// <summary>Bones where the player died (the first game).</summary>
		bool LeavesBones { get; }

		/// <summary>The cutscene at the return's arrival, under the held clock (the first game's 0x102 at the tree; at the death's
		/// place before E10f D51), -1 for none.</summary>
		int ReturnCutscene { get; }

		/// <summary>The return goes through the view's black (both originals' fadeout3d(5); the first game's since E10f D52).</summary>
		bool ReturnFades { get; }

		/// <summary>real_death(1)'s cutscene.</summary>
		int FinalCutscene { get; }

		/// <summary>npp_func's place: the first game's silver tree on its level, the second game's square near the gem (its
		/// roll here). False where there is none (the tree is gone from its level): the end.</summary>
		bool ReturnPlace(UWDeathFacts pOFacts, out UWTravelTarget pOPlace);

		/// <summary>A creature struck the player: the second game's player object keeps who did (UWDeathRulesUw2.PlayerLastHit,
		/// the jail); the first game keeps nothing. UWWorld.PlayerStruckBy; per-game ifs I2, 2026-12-17.</summary>
		void PlayerStruckBy(int piAttacker);
	}

	/// <summary>
	/// What player_is_dead asks of the scene (the death's seat: the first game's UWDeath, the second game's UWDeathUw2):
	/// the music, the fight and the cursor, the bones put down, the clock held, a cutscene waited for, the view's black,
	/// the move and what follows it, the main menu - and the second game's jail and Void wake, still whole on the seat.
	/// </summary>
	public interface IUWDeathSeat
	{
		/// <summary>The session's death step took a death and starts the flow with these facts (G-f3d-1): the seat keeps
		/// the session (a flow cut off with the scene gives the session its mark back) and the facts (the second game's
		/// stain).</summary>
		void Dying(UWGameSession pOSession, UWDeathFacts pOFacts);

		void PutInJail(UWDeathFacts pOFacts);

		void WakeFromVoid();

		/// <summary>The death's theme at once.</summary>
		void DeathMusic();

		/// <summary>clear_fight_state.</summary>
		void EndFight();

		/// <summary>The thing on the cursor goes down.</summary>
		void DropCursorThing();

		/// <summary>The bones put down where the player died.</summary>
		void LeaveBones(int piObjectId);

		/// <summary>The world stands (UWGameClock's death hold).</summary>
		void HoldClock();

		void ReleaseClock();

		/// <summary>The cutscene played and waited for, then pfThen (at once when nothing can play it).</summary>
		void PlayCutscene(int piCutscene, Action pfThen);

		/// <summary>The view's black: pfAtBlack at its full black (IUWViewBlack.Blink). False when no black can be shown.</summary>
		bool Black(Action pfAtBlack);

		/// <summary>new_player_pos at once to the return's place.</summary>
		void Travel(UWTravelTarget pOPlace);

		/// <summary>What the scene does after the return's numbers (the first game's flasks and theme 4; the second game's
		/// stain, automap, theme 10 and the line).</summary>
		void AfterReturn(UWTravelTarget pOPlace);

		/// <summary>The game is over: the main menu with a session of its own. False when the scene has no menu.</summary>
		bool LeaveToMenu();
	}

	/// <summary>
	/// THE DEATH ONCE (cleanup plan 2 phase E2 step E10c, 2026-12-12): player_is_dead for both games, one shape - the gates,
	/// then the death marked in the session (UWSessionFlow), the game's loss before it, the death's theme, the experience,
	/// the fight ended, the cursor's thing down, the bones; then the return (the view's black, npp_func's place, the move,
	/// do_resurrect's or do_gem's numbers, the scene's rest, the return's cutscene under the held clock - the original's
	/// order since E10f D51) or the end (the final cutscene under the held clock, the menu; also when the place is gone).
	/// Until E10c two MonoBehaviours each had a copy (UWDeath.fDie, a coroutine; UWDeathUw2.fDie), each its own order.
	///
	/// NOT ON THE SCHEDULER: the death's waits (the cutscene, the black) run while the game's clock stands, and the world
	/// scheduler stands with it; each wait is the seat's and calls the flow on.
	/// </summary>
	public sealed class UWDeathFlow
	{
		private readonly UWGameSession mOSession;

		private readonly IUWDeathVariant mIVariant;

		private readonly IUWDeathSeat mISeat;

		private readonly UWDeathFacts mOFacts;

		public UWDeathFlow(UWGameSession pOSession, IUWDeathVariant pIVariant, IUWDeathSeat pISeat, UWDeathFacts pOFacts)
		{
			mOSession = pOSession;
			mIVariant = pIVariant;
			mISeat = pISeat;
			mOFacts = pOFacts;
		}

		/// <summary>What the gates found (Run).</summary>
		public UWDeathOutcome Outcome { get; private set; }

		/// <summary>The death due: player_is_dead from its gates.</summary>
		public void Run()
		{
			UWPlayerVitals lOVitals = mOFacts.Vitals;

			Outcome = mIVariant.Decide(mOFacts);

			switch (Outcome)
			{
				case UWDeathOutcome.Spared:
					lOVitals.ApplyConversationValues(lOVitals.Hunger, UWDeathRules.SparedVitality, lOVitals.CurrentMana, lOVitals.Poison);

					return;

				case UWDeathOutcome.Jail:
					mISeat.PutInJail(mOFacts);

					return;

				case UWDeathOutcome.Void:
					// The hit points stay as they are, so the death comes again where the player lies, as player_is_dead is
					// asked again on the next frame in the original (G6, the Void).
					mISeat.WakeFromVoid();
					mOSession.DeathWatch.Rearm();

					return;
			}

			mOSession.Flow.BeginDeath();
			mIVariant.OnDying(mOFacts);
			mISeat.DeathMusic();
			lOVitals.ChangeExperience(-mIVariant.ExperienceLoss(lOVitals.Experience), mOFacts.Level);
			mISeat.EndFight();
			mISeat.DropCursorThing();

			if (mIVariant.LeavesBones)
				mISeat.LeaveBones(UWEndgameRules.RollBonesObjectId());

			if (Outcome == UWDeathOutcome.Final)
			{
				mISeat.HoldClock();
				mISeat.PlayCutscene(mIVariant.FinalCutscene, fLeave);

				return;
			}

			// The world stands from here to the return's end: both originals fadeout3d(5) after the experience and before the
			// move (uw1 SKILLS.C:834, uw2 :846), and the return's cutscene plays at the arrival (E10f D51: uw1 :861-873 moves to
			// the tree with new_player_pos, do_resurrect's numbers and theme, then runcutscene(0x102); ours played it at the
			// death's place until then). The clock held for both games and the first game's black since E10f D52.
			mISeat.HoldClock();

			fToReturn();
		}

		private void fToReturn()
		{
			if (!mIVariant.ReturnFades || !mISeat.Black(fReturn))
				fReturn();
		}

		/// <summary>npp_func: the place, the move, the numbers (do_resurrect, do_gem: the maximum less 2 and a roll, the mana
		/// less an eighth and 2, no poison, no spells), the scene's rest.</summary>
		private void fReturn()
		{
			// No place to return to (the tree gone from its level): real_death(1), the final cutscene and the menu.
			if (!mIVariant.ReturnPlace(mOFacts, out UWTravelTarget lOPlace))
			{
				mISeat.PlayCutscene(mIVariant.FinalCutscene, fLeave);

				return;
			}

			UWPlayerVitals lOVitals = mOFacts.Vitals;

			mISeat.Travel(lOPlace);
			lOVitals.ApplyConversationValues(lOVitals.Hunger, UWDeathRules.ResurrectionHitPoints(lOVitals.MaxHP),
				UWDeathRules.ResurrectionMana(lOVitals.MaxMana), 0);
			lOVitals.EndAllSpells();
			mISeat.AfterReturn(lOPlace);

			if (mIVariant.ReturnCutscene >= 0)
				mISeat.PlayCutscene(mIVariant.ReturnCutscene, fEndReturn);
			else
				fEndReturn();
		}

		/// <summary>The return is over: the clock let go, the session no longer dying.</summary>
		private void fEndReturn()
		{
			mISeat.ReleaseClock();
			mOSession.Flow.EndDeath();
		}

		/// <summary>real_death: the menu; a scene without one goes on with the world running.</summary>
		private void fLeave()
		{
			if (mISeat.LeaveToMenu())
				return;

			mISeat.ReleaseClock();
			mOSession.Flow.EndDeath();
		}
	}

	/// <summary>The first game's player_is_dead (uw1 game/SKILLS.C:820-879; UWDeathRules).</summary>
	public sealed class UWDeathVariantUw1 : IUWDeathVariant
	{
		public bool MayTakeDeath(bool pbTalking, bool pbEnding, bool pbWorldAndCharacter) => !pbEnding && pbWorldAndCharacter;

		/// <summary>The skulls and the tree (the return's cutscene).</summary>
		public const int DeathCutscene = 0x102;

		/// <summary>real_death(1)'s skulls.</summary>
		public const int FinalDeathCutscene = 0x103;

		public UWDeathOutcome Decide(UWDeathFacts pOFacts)
		{
			switch (UWDeathRules.Decide(UWQuestFlags.Get(UWPlayerData.TalismanQuestFlag), UWSilverTreeRules.TreeLevel,
				pOFacts.Level - 1, pOFacts.LevelCount))
			{
				case UWDeathRules.Outcome.Spared:
					return UWDeathOutcome.Spared;

				case UWDeathRules.Outcome.Resurrect:
					return UWDeathOutcome.Return;

				default:
					return UWDeathOutcome.Final;
			}
		}

		/// <summary>The first game has no pits.</summary>
		public void OnDying(UWDeathFacts pOFacts)
		{
		}

		public int ExperienceLoss(int piExperience) => UWDeathRules.ExperienceLoss(piExperience);

		public bool LeavesBones => true;

		public int ReturnCutscene => DeathCutscene;

		public bool ReturnFades => true;

		public int FinalCutscene => FinalDeathCutscene;

		/// <summary>do_resurrect's place: the silver tree on its level (do_teleport with the coordinates 0x3F, no room test;
		/// SKILLS.C:863-867), the first one in the level's squares.</summary>
		public bool ReturnPlace(UWDeathFacts pOFacts, out UWTravelTarget pOPlace)
		{
			int liLevelIndex = UWSilverTreeRules.TreeLevel - 1;
			UWLevel lOLevel = pOFacts.LevelAt != null && liLevelIndex >= 0 && liLevelIndex < pOFacts.LevelCount ? pOFacts.LevelAt(liLevelIndex) : null;

			pOPlace = default;

			if (lOLevel == null || lOLevel.TileData == null)
				return false;

			for (int liAt = 0; liAt < lOLevel.TileData.Length; liAt++)
			{
				UWTile lOTile = lOLevel.TileData[liAt];

				if (lOTile == null || lOTile.ObjectsInTile == null)
					continue;

				foreach (UWObject lOObject in lOTile.ObjectsInTile)
				{
					if (lOObject == null || lOObject.ID != UWSilverTreeRules.TreeObjectId)
						continue;

					pOPlace = UWTravelTarget.NowTo(liLevelIndex + 1, liAt % UWWorldScale.TilesPerAxis, liAt / UWWorldScale.TilesPerAxis);

					return true;
				}
			}

			return false;
		}

		public void PlayerStruckBy(int piAttacker)
		{
		}
	}

	/// <summary>The second game's player_is_dead (uw2 game/SKILLS.C:802; UWDeathRulesUw2).</summary>
	public sealed class UWDeathVariantUw2 : IUWDeathVariant
	{
		public bool MayTakeDeath(bool pbTalking, bool pbEnding, bool pbWorldAndCharacter) => !pbTalking;

		/// <summary>Jail first (level 1, the player object's last_hit a castle person not a loner), then the Void, then the
		/// gem or the end.</summary>
		public UWDeathOutcome Decide(UWDeathFacts pOFacts)
		{
			UWLevel lOLevel = pOFacts.CurrentLevel;
			int liKiller = UWDeathRulesUw2.PlayerLastHit(pOFacts.FileUw2);
			UWNpc lOKiller = lOLevel != null && liKiller > 0 && liKiller < lOLevel.Masterlist.Count ? lOLevel.Masterlist[liKiller] as UWNpc : null;

			if (UWDeathRulesUw2.Decide(pOFacts.Level, lOKiller) == UWDeathRulesUw2.OutcomeEnum.Jail)
				return UWDeathOutcome.Jail;

			if (UWPlayerRecordUw2.IsInVoid(pOFacts.FileUw2))
				return UWDeathOutcome.Void;

			return UWDeathRulesUw2.Decide(pOFacts.Level) == UWDeathRulesUw2.OutcomeEnum.Gem ? UWDeathOutcome.Return : UWDeathOutcome.Final;
		}

		/// <summary>The pits lost: the fighters stand down, then the list, the record and Jospur's debt go.</summary>
		public void OnDying(UWDeathFacts pOFacts)
		{
			UWDeathRulesUw2.PitFightersStandDown(pOFacts.CurrentLevel, pOFacts.FileUw2);
			UWPlayerRecordUw2.ClearPits(pOFacts.FileUw2);
		}

		public int ExperienceLoss(int piExperience) => UWDeathRulesUw2.ExperienceLoss(piExperience);

		public bool LeavesBones => false;

		public int ReturnCutscene => -1;

		/// <summary>player_is_dead's fadeout3d(5): the way to the gem goes through the black (per user in the original
		/// 2026-11-17, test 70.2: a moment of black, then the gem).</summary>
		public bool ReturnFades => true;

		/// <summary>real_death(1)'s skulls (CS403; the presentation's UWCutsceneRunnerUw2.FinalDeathCutscene, outside the rule
		/// set's assembly).</summary>
		public int FinalCutscene => 0x103;

		/// <summary>do_gem's place: move_along from the gem's place by a random heading (UWAreaSpellRules.MoveAlong), do_teleport
		/// with the coordinates 0x3F (SKILLS.C:853-857).</summary>
		/// <summary>do_gem's rand() % 5 + 1 for the stain's place in its square.</summary>
		public const int StainOffsetRoll = 5;

		public bool ReturnPlace(UWDeathFacts pOFacts, out UWTravelTarget pOPlace)
		{
			// do_gem's rolls in its order (uw2 SKILLS.C:680-682; E10f D59, one roll until then): xoff and yoff, then
			// move_along's.
			int liXOff = UWRandom.Next(UWOriginalRandom.Range) % StainOffsetRoll + 1;
			int liYOff = UWRandom.Next(UWOriginalRandom.Range) % StainOffsetRoll + 1;
			UWTilePos lOGemTile = UWAreaSpellRules.MoveAlong(new UWTilePos(UWDeathRulesUw2.GemTileX, UWDeathRulesUw2.GemTileY),
				UWRandom.Next(UWOriginalRandom.Range), UWDeathRulesUw2.GemDistance);

			pOFacts.StainFineX = liYOff;
			pOFacts.StainFineY = liXOff;

			pOPlace = UWTravelTarget.NowTo(UWDeathRulesUw2.GemLevel, lOGemTile.X, lOGemTile.Y);

			return true;
		}

		public void PlayerStruckBy(int piAttacker)
		{
			UWDeathRulesUw2.SetPlayerLastHit(UWPlayerStore.CurrentFileUw2, piAttacker);
		}
	}
}
