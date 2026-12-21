using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace UWDataImport.UWData
{
	/// <summary>What the trace's script asks of the run that plays it (G-f4c-1): the pictures' part and the run's own lines.
	/// The Unity trace (UWSessionTraceRun) answers it; the run without Unity (G-f4c-2) with nothing to show.</summary>
	public interface IUWTraceScene
	{
		/// <summary>An easy step moved the player: the body shown at once (the movement's transform).</summary>
		void PlayerPlaced();

		/// <summary>A window holds the world's input (the easy step's gate).</summary>
		bool WorldInputBlocked { get; }

		/// <summary>The script's weapon toggle changed the fight mode (the second game's music answers it).</summary>
		void FightChanged(bool pbFight);

		/// <summary>The save's sound and music switches.</summary>
		bool SoundEnabled { get; }

		bool MusicEnabled { get; }

		/// <summary>The save is written: the run's own files beside it (the help's notes).</summary>
		void SavedTo(string psFolder);

		/// <summary>The second's state line is written: the run adds its own lines after it (the sounds, the lines said).</summary>
		void SecondEnded(int piSecond);
	}

	/// <summary>
	/// THE TRACE'S SCRIPT ON THE CORE (cleanup plan 2, phase G step G-f4c-1, D177 (a), 2026-12-20): the scripted minute and a
	/// half of the session trace (UWSessionTraceRun since E4b-0, its script until G-f4c-1), played frame by frame over the
	/// session alone - the input, the actions at their frames and the lines, the state line of every second read from the
	/// core. The Unity trace plays it in the running game; the run without Unity (G-f4c-2) plays the same script, so the two
	/// cannot drift apart.
	///
	/// THE MINUTE: ten seconds standing while the creatures act, fifteen walking and turning with a jump, five of easy steps
	/// and turns, a level change down and ten seconds there, the way back, a save into the scratch slot at 50 s, the weapon
	/// drawn at 51 s, the attack button held two seconds from 52 s through UWAttackFrameScript, the weapon put away at 57 s.
	/// After it (E10-0, D58; H0): Speed at 58 s, the nearest creature killed at 59 s, a night on the ground at 60 s, four
	/// seconds in the nearest water from 65 s, the first game's silver tree at 74 s, a trap's deadly damage at 75 s; a
	/// sequence (UWSessionSequence) is ended after a second of playing.
	///
	/// THE STATE LINE (every second): the clocks, the generator's rolls, the level, the player's place, heading and vitals,
	/// the record's hash, the weapon hand and the attack while they matter, every creature's record; and a hash of all of it.
	/// Until G-f4c-1 the level came from the level loader, the attack and the hand from the scene's screens; their core
	/// sources are the same objects (World.LevelIndex, the session player's attack, swing and steps).
	///
	/// THE ACTIONS on the core since G-f4c-1: the travel through the session's travel seat, the weapon through the session's
	/// command, the night through UWSessionSleep, the tree through UWSilverTreeRules on the session's level, the creature
	/// chosen by the record's place (the drawn body's place until then: the swimmer's drawn offset is not the record's), the
	/// water by the session's tile questions, the save through UWSessionSave.
	/// </summary>
	public sealed class UWTraceScript
	{
		public const int FramesPerSecond = 60;

		public const int Seconds = 90;

		public const int Seed = 0x5EED;

		/// <summary>The real time of every frame of the run.</summary>
		public const float FrameSeconds = 1f / FramesPerSecond;

		/// <summary>E10-0 (D58): the night, the tree and the death, after the first minute.</summary>
		private const int SleepFrame = 3600;

		private const int TreeFrame = 4440;

		private const int DeathFrame = 4500;

		/// <summary>Step H0: Speed into the active spells, a creature killed, four seconds in the water and back.</summary>
		private const int SpellFrame = 3480;

		private const int KillFrame = 3540;

		private const int WaterFrame = 3900;

		private const int WaterBackFrame = 4140;

		/// <summary>The Speed spell's stability: a few player ticks.</summary>
		private const int SpellStability = 2;

		/// <summary>A sequence (a dream's, the death's) is ended after this many frames of playing.</summary>
		private const int SequenceFrames = 60;

		private readonly UWGameSession mOSession;

		private readonly bool mbUw2;

		private readonly string msScratch;

		private readonly IUWTraceScene mIScene;

		private readonly TraceInput mOInput = new TraceInput();

		private int miStartLevel;

		private int miStartX;

		private int miStartY;

		private int miNext;

		private UWPlayerVitals mOWatchedVitals;

		private int miBeforeWaterX = -1;

		private int miBeforeWaterY = -1;

		private int miSequenceFrames;

		/// <summary>The blows that reached their hit frame (a pending blow taken), and the run's fine tick of the last (E5-0).</summary>
		private int miStrikes;

		private long mlLastStrike = -1;

		private bool mbBlowWasPending;

		/// <param name="psScratch">The run's scratch folder: the save goes to its SAVE2.</param>
		public UWTraceScript(UWGameSession pOSession, bool pbUw2, string psScratch, IUWTraceScene pIScene)
		{
			mOSession = pOSession;
			mbUw2 = pbUw2;
			msScratch = psScratch;
			mIScene = pIScene;
		}

		/// <summary>The trace's lines, in order (the run adds its own through SecondEnded).</summary>
		public List<string> Lines { get; } = new List<string>();

		/// <summary>Every second's whole state, the hash's text (the .detail file).</summary>
		public List<string> Detail { get; } = new List<string>();

		/// <summary>The script's movement input: walk at a run, turn, one jump.</summary>
		public IUWMovementInput Input => mOInput;

		/// <summary>The frames the script plays.</summary>
		public int Frames => Seconds * FramesPerSecond;

		/// <summary>The world stands: the start's place and the level to travel to; the start's text for the first line.</summary>
		public string Begin()
		{
			UWPlayerMotion lOMotion = mOSession.PlayerState.Motion;
			int liLevels = mbUw2 ? UWLevArkFile.Uw2LevelCount : UWLevArkFile.Uw1.LevelCount;

			miStartLevel = mOSession.World.LevelIndex;
			miStartX = lOMotion != null ? lOMotion.TileX : 32;
			miStartY = lOMotion != null ? lOMotion.TileY : 32;
			miNext = miStartLevel + 1 < liLevels && (mbUw2 || miStartLevel + 1 < 8) ? miStartLevel + 1 : miStartLevel - 1;

			return "start level " + (miStartLevel + 1) + " tile " + miStartX + "/" + miStartY + "; seed " + Seed.ToString("X") + ", "
				+ FramesPerSecond + " frames a second, Original motion of 16 ticks";
		}

		/// <summary>What the script does before frame piFrame (counted from the trace's start).</summary>
		public void BeforeFrame(int piFrame)
		{
			fWatchVitals();
			fScript(piFrame);
			fEndLongSequence();
		}

		/// <summary>After frame piFrame: the attack watched, and at a second's end its state line.</summary>
		public void AfterFrame(int piFrame)
		{
			fWatchAttack();

			if ((piFrame + 1) % FramesPerSecond != 0)
				return;

			int liSecond = (piFrame + 1) / FramesPerSecond;

			Lines.Add(fSecond(liSecond));
			mIScene.SecondEnded(liSecond);
		}

		/// <summary>The run is over: the scripted attack and the vitals' watch let go.</summary>
		public void End()
		{
			UWAttackFrameScript.Scripted = null;

			if (mOWatchedVitals != null)
			{
				mOWatchedVitals.KillRewarded -= fOnKillRewarded;
				mOWatchedVitals.ActiveSpellsChanged -= fOnActiveSpellsChanged;
				mOWatchedVitals.FiveMinuteBlockDue -= fOnFiveMinuteBlock;
				mOWatchedVitals = null;
			}
		}

		private void fScript(int piFrame)
		{
			mOInput.Walk = false;
			mOInput.Turn = 0;

			if (piFrame >= 600 && piFrame < 1500)
			{
				int liInSegment = (piFrame - 600) % 150;

				mOInput.Walk = liInSegment < 120;
				mOInput.Turn = liInSegment >= 120 ? UWPlayerMotion.TurnInputStep : 0;

				if (piFrame == 900)
					mOInput.Jump = true;
			}
			else if (piFrame >= 1500 && piFrame < 1800 && (piFrame - 1500) % 30 == 0)
			{
				int liCommand = ((piFrame - 1500) / 30) % 3 == 2 ? UWEasyMovement.CommandTurnRight : UWEasyMovement.CommandStepForward;

				if (mOSession.EasyMove(UWProgramRun.Current.TickHost, liCommand, mIScene.WorldInputBlocked))
					mIScene.PlayerPlaced();
			}
			else if (piFrame == 1800)
			{
				UWTilePos lOThere = fOpenTileNearMiddle(miNext);

				Lines.Add("travel to level " + (miNext + 1) + " tile " + lOThere.X + "/" + lOThere.Y);
				fTravel(miNext, lOThere.X, lOThere.Y);
			}
			else if (piFrame == 2400)
			{
				Lines.Add("travel back to level " + (miStartLevel + 1) + " tile " + miStartX + "/" + miStartY);
				fTravel(miStartLevel, miStartX, miStartY);
			}
			else if (piFrame == 3000)
			{
				Lines.Add(fSave());
			}
			else if (piFrame == 3060 || piFrame == 3420)
			{
				// A BLOW INTO THE AIR (E5-0): the weapon drawn at 3060 (51 s), put away at 3420 (57 s).
				if (piFrame == 3420)
					UWAttackFrameScript.Scripted = null;

				Lines.Add(piFrame == 3060 ? "draw the weapon" : "put the weapon away");
				fToggleWeapon();
			}
			else if (piFrame == SleepFrame)
				Lines.Add(fSleep());
			else if (piFrame == TreeFrame && !mbUw2)
				Lines.Add("plant a silver tree: " + (UWSilverTreeRules.TreeLevel != 0 ? "one stands on level " + UWSilverTreeRules.TreeLevel
					: fPlantTree() + " level " + UWSilverTreeRules.TreeLevel));
			else if (piFrame == SpellFrame)
				Lines.Add(fSpell());
			else if (piFrame == KillFrame)
				Lines.Add(fKill());
			else if (piFrame == WaterFrame)
				Lines.Add(fIntoWater());
			else if (piFrame == WaterBackFrame)
				Lines.Add(fOutOfWater());
			else if (piFrame == DeathFrame)
			{
				Lines.Add("a trap's damage of 0x7FFF to the player");

				if (mOSession.World.LevelWorld != null)
					mOSession.World.LevelWorld.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Trap(0x7FFF)));
			}
			else if (piFrame >= 3120 && piFrame < 3420)
			{
				// Pressed at 3120 (52 s), held two seconds through the wind-up and the hold, let go at 3240, then up.
				UWAttackFrameScript.Scripted = new UWAttackFrameInput
				{
					WentDown = piFrame == 3120,
					Held = piFrame < 3240,
					WentUp = piFrame == 3240,
					AimsAtWorld = piFrame == 3120,
					PointerAimsAtWorld = true,
					PointerInWorld = true,
					Kind = AttackTypes.Slash,
					Column = UWAttackFrameInput.NoColumn
				};
			}
		}

		/// <summary>A night on the ground through the session (E10-0; UWSessionSleep since G-f4c-1).</summary>
		private string fSleep()
		{
			if (mOSession.World.LevelWorld == null)
				return "sleep: no world";

			bool lbSlept = UWSessionSleep.Night(mOSession, null, false, false, false);

			if (mbUw2)
				return "sleep on the ground: " + (mOSession.Black.IsNight ? "the night" : "refused");

			return "sleep on the ground: " + (lbSlept ? "slept" : "refused");
		}

		/// <summary>The session's vitals' kill, spell and five-minute events as lines (step H0): watched anew when the vitals
		/// are another (the second game makes new vitals with a new record).</summary>
		private void fWatchVitals()
		{
			UWPlayerVitals lOVitals = mOSession.PlayerState.Vitals;

			if (lOVitals == mOWatchedVitals)
				return;

			if (mOWatchedVitals != null)
			{
				mOWatchedVitals.KillRewarded -= fOnKillRewarded;
				mOWatchedVitals.ActiveSpellsChanged -= fOnActiveSpellsChanged;
				mOWatchedVitals.FiveMinuteBlockDue -= fOnFiveMinuteBlock;
			}

			mOWatchedVitals = lOVitals;

			if (lOVitals == null)
				return;

			lOVitals.KillRewarded += fOnKillRewarded;
			lOVitals.ActiveSpellsChanged += fOnActiveSpellsChanged;
			lOVitals.FiveMinuteBlockDue += fOnFiveMinuteBlock;
		}

		private void fOnKillRewarded(bool pbRewarded)
		{
			Lines.Add("the vitals: a kill" + (pbRewarded ? ", rewarded" : ""));
		}

		private void fOnActiveSpellsChanged(bool pbHastened, bool pbRoamingSight, bool pbTimeFrozen, bool pbTelekinesis)
		{
			Lines.Add("the vitals: the active spells changed, hastened " + pbHastened + ", roaming " + pbRoamingSight
				+ ", frozen " + pbTimeFrozen + ", telekinesis " + pbTelekinesis);
		}

		private void fOnFiveMinuteBlock()
		{
			Lines.Add("the vitals: the five-minute block");
		}

		/// <summary>Speed into the active spells, as a cast puts it there (step H0).</summary>
		private string fSpell()
		{
			UWPlayerVitals lOVitals = mOSession.PlayerState.Vitals;

			if (lOVitals == null)
				return "a spell: no vitals";

			return "a spell: Speed " + (lOVitals.TryAddActiveSpell(UWMiscSpellRules.MajorClass, UWMiscSpellRules.SpeedEffectMinor,
				SpellStability) ? "begins" : "refused");
		}

		/// <summary>The living creature nearest to the player killed by the player's blow (step H0): the distance from the
		/// player's feet to the record's place, in the world's units as the bodies stood.</summary>
		private string fKill()
		{
			UWPlayerMotion lOMotion = mOSession.PlayerState.Motion;
			UWCreatureActor lOBest = null;
			float lfBest = float.MaxValue;
			float lfPlayerX = lOMotion != null ? (lOMotion.FineX * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize : 0f;
			float lfPlayerY = lOMotion != null ? lOMotion.FineZ * UWWorldScale.UnitsPerOriginalUnit : 0f;
			float lfPlayerZ = lOMotion != null ? (lOMotion.FineY * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize : 0f;

			foreach (UWCreatureActor lOActor in mOSession.World.Actors.Active)
			{
				UWCritterRecord lORecord = lOActor != null ? lOActor.Record : null;

				if (lORecord == null || lOActor.IsDead)
					continue;

				float lfDx = UWUnits.SubTileToWorldAxis(lORecord.TileX, lORecord.FineX) - lfPlayerX;
				float lfDy = UWUnits.ZPosToWorld(lORecord.ZPos) - lfPlayerY;
				float lfDz = UWUnits.SubTileToWorldAxis(lORecord.TileY, lORecord.FineY) - lfPlayerZ;
				float lfDistance = (float)Math.Sqrt((lfDx * lfDx) + (lfDy * lfDy) + (lfDz * lfDz));

				if (lfDistance < lfBest)
				{
					lfBest = lfDistance;
					lOBest = lOActor;
				}
			}

			if (lOBest == null || mOSession.World.LevelWorld == null)
				return "a kill: no living creature";

			string lsName = lOBest.Npc != null ? "id 0x" + lOBest.Npc.ID.ToString("X") : "?";

			mOSession.World.LevelWorld.Damage(UWDamageTarget.Creature(lOBest.Index, lOBest.Body), UWBlow.PlayerBlow(0x7FFF));

			return "a kill: " + lsName + (lOBest.IsDead ? " dead" : " alive");
		}

		/// <summary>The player into the nearest open water tile of the level (step H0); nothing when the level has none.</summary>
		private string fIntoWater()
		{
			UWPlayerMotion lOMotion = mOSession.PlayerState.Motion;
			UWLevel lOLevel = mOSession.World.CurrentLevel;
			UWTileQueries lOTiles = mOSession.World.Queries;

			if (lOLevel == null || lOMotion == null || lOTiles == null)
				return "into the water: no level or motion";

			int liBestX = -1;
			int liBestY = -1;
			int liBest = int.MaxValue;

			for (int liY = 1; liY < UWWorldScale.TilesPerAxis - 1; liY++)
			{
				for (int liX = 1; liX < UWWorldScale.TilesPerAxis - 1; liX++)
				{
					UWTile lOTile = lOLevel.GetTile(liX, liY);

					if (lOTile == null || lOTile.TileType != UWTile.TileTypeEnum.open || !lOTiles.IsWaterTile(lOTile))
						continue;

					int liDistance = ((liX - lOMotion.TileX) * (liX - lOMotion.TileX)) + ((liY - lOMotion.TileY) * (liY - lOMotion.TileY));

					if (liDistance < liBest)
					{
						liBest = liDistance;
						liBestX = liX;
						liBestY = liY;
					}
				}
			}

			if (liBestX < 0)
				return "into the water: none on level " + (mOSession.World.LevelIndex + 1);

			miBeforeWaterX = lOMotion.TileX;
			miBeforeWaterY = lOMotion.TileY;
			lOMotion.PlaceInTile(liBestX, liBestY);

			return "into the water at " + liBestX + "/" + liBestY;
		}

		/// <summary>Back to the tile before the water (step H0).</summary>
		private string fOutOfWater()
		{
			UWPlayerMotion lOMotion = mOSession.PlayerState.Motion;

			if (miBeforeWaterX < 0 || lOMotion == null)
				return "out of the water: was not in it";

			lOMotion.PlaceInTile(miBeforeWaterX, miBeforeWaterY);

			return "out of the water to " + miBeforeWaterX + "/" + miBeforeWaterY + (mOSession.Terrain.IsSwimming ? ", still swimming" : "");
		}

		/// <summary>A sequence that played SequenceFrames frames is ended the regular way, so what waits for it goes on.</summary>
		private void fEndLongSequence()
		{
			UWSessionSequence lOSequence = mOSession.Sequence;

			if (!lOSequence.IsPlaying)
			{
				miSequenceFrames = 0;
				return;
			}

			if (++miSequenceFrames < SequenceFrames)
				return;

			miSequenceFrames = 0;
			Lines.Add("a sequence ended");
			lOSequence.End();
		}

		/// <summary>The weapon hand's toggle as each game's click makes it: the first game's toggle_fightmode, whose change
		/// forgets a charge and a pending blow; the second game's fight icon chosen (deal_with_icons).</summary>
		private void fToggleWeapon()
		{
			UWSessionCommand lOCommand = mOSession.Command;
			bool lbWasFight = lOCommand.IsFight;

			if (mbUw2)
				lOCommand.Choose(UWCommandMode.Fight);
			else
				lOCommand.ToggleFight();

			if (lbWasFight == lOCommand.IsFight)
				return;

			if (!mbUw2)
				mOSession.Attack.Reset();

			mIScene.FightChanged(lOCommand.IsFight);
		}

		/// <summary>The attack's state after a frame: a pending blow taken counts a strike at the run's fine tick.</summary>
		private void fWatchAttack()
		{
			UWPlayerAttackState lOState = mOSession.PlayerState.Attack;
			bool lbPending = lOState != null && lOState.BlowPending;

			if (mbBlowWasPending && !lbPending)
			{
				miStrikes++;
				mlLastStrike = mOSession.Clock.RunFineTicks;
			}

			mbBlowWasPending = lbPending;
		}

		/// <summary>The weapon hand as the line shows it: the first game's swing state and picture count, the second game's
		/// weapon state and swing step's flag. Empty while nothing is drawn, nothing attacks and nothing struck yet, so the
		/// lines before the blow keep their hashes.</summary>
		private string fAttackPart()
		{
			UWPlayerAttackState lOState = mOSession.PlayerState.Attack;
			string lsHand;
			bool lbAway;

			if (mbUw2)
			{
				UWWeaponStepsUw2 lOSteps = mOSession.PlayerState.StepsUw2;

				lbAway = lOSteps.IsHidden;
				lsHand = lOSteps.IsHidden ? "h" : lOSteps.IsReady ? "r" : lOSteps.IsSwinging ? "s" + lOSteps.SwingFlag : "m";
			}
			else
			{
				UWWeaponSwing lOSwing = mOSession.PlayerState.Swing;

				lbAway = lOSwing.State == UWWeaponSwing.AttackStatusEnum.Seathed;
				lsHand = (int)lOSwing.State + ":" + lOSwing.FrameVersion;
			}

			if (lbAway && miStrikes == 0 && (lOState == null || !lOState.IsAttacking))
				return string.Empty;

			return " A" + lsHand + "," + (lOState != null ? lOState.PlayPow + "," + lOState.IsAttacking + "," + lOState.BlowPending : "-")
				+ "," + miStrikes + "," + mlLastStrike;
		}

		/// <summary>The open tile nearest the level's middle whose eight neighbours are open too and none of the nine carries water
		/// or lava (a closed place would kill the player on arrival, lava a few seconds later, and a death's flow runs on real
		/// time).</summary>
		private UWTilePos fOpenTileNearMiddle(int piLevel)
		{
			List<UWLevel> lOLevels = mOSession.World.Levels;
			UWLevel lOLevel = lOLevels != null && piLevel >= 0 && piLevel < lOLevels.Count ? lOLevels[piLevel] : null;
			UWTilePos lOBest = new UWTilePos(32, 32);
			int liBest = int.MaxValue;

			if (lOLevel == null || lOLevel.TileData == null)
				return lOBest;

			UWTileQueries lOTiles = new UWTileQueries(lOLevel, mOSession.World.Data);

			for (int liAt = 0; liAt < lOLevel.TileData.Length; liAt++)
			{
				int liX = liAt % UWWorldScale.TilesPerAxis;
				int liY = liAt / UWWorldScale.TilesPerAxis;
				bool lbSafe = true;

				for (int liDy = -1; liDy <= 1 && lbSafe; liDy++)
				{
					for (int liDx = -1; liDx <= 1 && lbSafe; liDx++)
					{
						UWTile lOTile = lOTiles.GetTile(liX + liDx, liY + liDy);

						lbSafe = lOTile != null && lOTile.TileType == UWTile.TileTypeEnum.open && !lOTiles.IsDestructiveTile(lOTile);
					}
				}

				if (!lbSafe)
					continue;

				int liDistance = (liX - 32) * (liX - 32) + (liY - 32) * (liY - 32);

				if (liDistance < liBest)
				{
					liBest = liDistance;
					lOBest = new UWTilePos(liX, liY);
				}
			}

			return lOBest;
		}

		private void fTravel(int piLevel, int piTileX, int piTileY)
		{
			mOSession.World.LevelWorld?.Travel(UWTravelTarget.NowTo(piLevel + 1, piTileX, piTileY));
		}

		/// <summary>The first soil that takes the seed on the session's level (the smoke run's PlantTree, on the core): at most
		/// eight tries; the line of each try to the world's presentation. The tile planted at, or empty.</summary>
		private string fPlantTree()
		{
			const int MaxTries = 8;

			UWLevel lOLevel = mOSession.World.CurrentLevel;
			UWWorldPlacement lOPlacement = mOSession.World.IsLevelBuilt ? mOSession.World.Placement : null;
			IUWWorld lIWorld = mOSession.World.LevelWorld;

			if (lOLevel == null || lOPlacement == null)
				return "";

			int liTries = 0;
			string lsPlanted = "";

			for (int liY = 0; liY < 64 && lsPlanted.Length == 0 && liTries < MaxTries; liY++)
			{
				for (int liX = 0; liX < 64 && lsPlanted.Length == 0 && liTries < MaxTries; liX++)
				{
					if (!UWSilverTreeRules.CanTakeRoot(lOLevel, new UWTilePos(liX, liY)))
						continue;

					liTries++;

					UWSilverTreeRules.PlantOutcome leOutcome = UWSilverTreeRules.PlantAt(lOLevel, lOPlacement,
						new UWTilePos((liX << 3) + 4, (liY << 3) + 4), mOSession.World.LevelIndex + 1);

					if (lIWorld != null && lIWorld.Presentation != null)
						lIWorld.Presentation.AddGeneralMessage(UWSilverTreeRules.MessageOf(leOutcome));

					if (leOutcome == UWSilverTreeRules.PlantOutcome.Planted && UWSilverTreeRules.TreeLevel != 0)
						lsPlanted = " (planted at " + liX + "/" + liY + ")";
				}
			}

			return lsPlanted;
		}

		/// <summary>
		/// The save at 50 s into the scratch slot SAVE2, and the hash of EVERY FILE the save left there, by name (one save path
		/// for both games, step S0, 2026-12-15). The scratch root is made anew for every run, so the slot is empty before.
		/// </summary>
		private string fSave()
		{
			string lsSlot = Path.Combine(msScratch, "SAVE2");

			Directory.CreateDirectory(lsSlot);

			string lsError = UWSessionSave.Write(mOSession, lsSlot, "trace", mIScene.SoundEnabled, mIScene.MusicEnabled);

			if (lsError != null)
				return "save FAILED: " + lsError;

			mIScene.SavedTo(lsSlot);

			List<string> lsFiles = new List<string>();

			foreach (string lsFile in Directory.GetFiles(lsSlot))
				lsFiles.Add(Path.GetFileName(lsFile));

			lsFiles.Sort(StringComparer.Ordinal);

			StringBuilder lOLine = new StringBuilder("save");

			foreach (string lsName in lsFiles)
				lOLine.Append(' ').Append(lsName).Append(' ').Append(FileHash(Path.Combine(lsSlot, lsName)));

			return lOLine.ToString();
		}

		/// <summary>The first twelve bytes of a file's SHA-1 in hex; "(none)" without the file. A gzip file (the combat log,
		/// COMBAT.GZ) by its content (G-f4c-2): the compressor's bytes differ between the engine's runtime and the run
		/// without it for the same text.</summary>
		public static string FileHash(string psFile)
		{
			if (!File.Exists(psFile))
				return "(none)";

			byte[] lyBytes = File.ReadAllBytes(psFile);

			if (psFile.EndsWith(".GZ", StringComparison.OrdinalIgnoreCase))
			{
				using (MemoryStream lOPlain = new MemoryStream())
				{
					using (GZipStream lOZip = new GZipStream(new MemoryStream(lyBytes), CompressionMode.Decompress))
						lOZip.CopyTo(lOPlain);

					lyBytes = lOPlain.ToArray();
				}
			}

			using (SHA1 lOSha = SHA1.Create())
				return Hex(lOSha.ComputeHash(lyBytes));
		}

		public static string Hex(byte[] pyHash)
		{
			StringBuilder lOText = new StringBuilder();

			for (int liAt = 0; liAt < 12; liAt++)
				lOText.Append(pyHash[liAt].ToString("X2"));

			return lOText.ToString();
		}

		/// <summary>The second's line: the summary, and the hash of the whole state.</summary>
		private string fSecond(int piSecond)
		{
			UWPlayerMotion lOMotion = mOSession.PlayerState.Motion;
			UWPlayerVitals lOVitals = mOSession.PlayerState.Vitals;
			StringBuilder lOAll = new StringBuilder();
			int liLevel = mOSession.World.LevelIndex;

			lOAll.Append(mOSession.Schedule.Now).Append(' ').Append(mOSession.Schedule.RunTicks).Append(' ')
				.Append(mOSession.CritterClock.Clock).Append(' ').Append(mOSession.Random.Draws).Append(" L").Append(liLevel);

			if (lOMotion != null)
				lOAll.Append(" P").Append(lOMotion.Params.X).Append(',').Append(lOMotion.Params.Y).Append(',').Append(lOMotion.Params.Z)
					.Append(',').Append(lOMotion.CameraYaw);

			if (lOVitals != null)
				lOAll.Append(" V").Append(lOVitals.CurrentHP).Append(',').Append(lOVitals.CurrentMana).Append(',').Append(lOVitals.Hunger)
					.Append(',').Append(lOVitals.Poison).Append(" X").Append(lOVitals.Experience);

			// The player's record as a whole (both games keep it live, E11a): its numbers - experience, skill points, the
			// counters - moved without the second's line showing it once (E4b-6 found 6 experience that way).
			UWPlayerFile lOFile = mOSession.PlayerState.Record.File;

			if (lOFile != null && lOFile.Record != null)
			{
				using (SHA1 lORecordSha = SHA1.Create())
					lOAll.Append(" R").Append(Hex(lORecordSha.ComputeHash(lOFile.Record)));
			}

			lOAll.Append(fAttackPart());

			int liCreatures = 0;

			foreach (UWCreatureActor lOActor in mOSession.World.Actors.Active)
			{
				UWCritterRecord lORecord = lOActor != null ? lOActor.Record : null;

				if (lORecord == null)
					continue;

				liCreatures++;
				lOAll.Append(" C").Append(lORecord.ItemId).Append(',').Append(lORecord.X).Append(',').Append(lORecord.Y).Append(',')
					.Append(lORecord.ZPos).Append(',').Append(lORecord.FineHeading).Append(',').Append(lORecord.HitPoints).Append(',')
					.Append(lORecord.Goal).Append(',').Append(lORecord.GTarg).Append(',').Append(lORecord.Attitude);
			}

			string lsHash;

			Detail.Add(piSecond.ToString("D2") + " " + lOAll);

			using (SHA1 lOSha = SHA1.Create())
				lsHash = Hex(lOSha.ComputeHash(Encoding.ASCII.GetBytes(lOAll.ToString())));

			return string.Format("second {0:D2} level {1} tile {2} hp {3} xp {4} rolls {5} creatures {6} clock {7}{8} = {9}",
				piSecond, liLevel + 1, lOMotion != null ? lOMotion.TileX + "/" + lOMotion.TileY : "-",
				lOVitals != null ? lOVitals.CurrentHP.ToString() : "-", lOVitals != null ? lOVitals.Experience.ToString() : "-",
				mOSession.Random.Draws, liCreatures, mOSession.Schedule.Now, miStrikes > 0 ? " strikes " + miStrikes + " last " + mlLastStrike : "",
				lsHash);
		}

		/// <summary>The script's input: walk at a run, turn, one jump.</summary>
		private sealed class TraceInput : IUWMovementInput
		{
			public bool Walk;

			public int Turn;

			public bool Jump;

			public bool ReadEasyMovement()
			{
				return false;
			}

			public void BuildCommand(UWPlayerMotion pOMotion, bool pbEasyHeld, UWMotionStepper pOStepper)
			{
				if (Jump)
				{
					pOStepper.PressJump(UWPlayerMotion.Command.Jump);
					Jump = false;
				}

				if (Walk)
				{
					pOMotion.MotionCommand = UWPlayerMotion.Command.Walk;
					pOMotion.Walk = UWPlayerMotion.WalkRun;
				}

				pOMotion.TurnInput = Turn;
			}

			public void EndWalk()
			{
			}
		}
	}
}
