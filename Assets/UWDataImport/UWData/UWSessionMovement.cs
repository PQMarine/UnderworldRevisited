using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE INPUT THE MOVEMENT'S STEP ASKS FOR (cleanup plan 2 phase E step E4-10): the player's keys, pointer and pad turned
	/// into the original's frame command. The scene's until the input actions come (E4b).
	/// </summary>
	public interface IUWMovementInput
	{
		/// <summary>The easy movement's modifier and keys; a held one may step at once (UWGameSession.EasyMove). True when
		/// the modifier claims the walk keys this frame.</summary>
		bool ReadEasyMovement();

		/// <summary>The frame's command into the motion (MotionCommand, Walk, TurnInput, FreeOffset) and a jump press into
		/// the stepper, which keeps it until a step takes it.</summary>
		void BuildCommand(UWPlayerMotion pOMotion, bool pbEasyHeld, UWMotionStepper pOStepper);

		/// <summary>The walk ends: a window holds the controls, or there is no world to walk in.</summary>
		void EndWalk();
	}

	/// <summary>The motion's switches of the frame (the Graphics menu's Motion rows; the scene's settings).</summary>
	public struct UWMovementSwitches
	{
		/// <summary>Smooth (the precision mode, one frame per rendered frame) or Original (whole steps).</summary>
		public bool Smooth;

		/// <summary>Modern: the character motor on top of Smooth.</summary>
		public bool Modern;

		/// <summary>The Smooth step's ticks (without effect since FineTicks; UWMotionStepper.StepTicks).</summary>
		public int SmoothStepTicks;

		/// <summary>Original's frame length: 4, 8, 12 or 16 ticks.</summary>
		public int OriginalFrameTicks;

		public int ModernRampTicks;

		public int SmoothRampTicks;

		/// <summary>A window holds the controls (a conversation, the full-screen map): no command, gravity runs.</summary>
		public bool InputBlocked;
	}

	/// <summary>
	/// THE PLAYER'S MOVEMENT IN THE SESSION (cleanup plan 2 phase E step E4-10, 2026-12-07; the rule half of what
	/// UWPlayerMovement ran in its Update until then): the frame's ticks into the stepper, the motion's switches, the
	/// character's values the motion reads (the abilities, Acrobat and Swimming, the level, the load), the command the
	/// input builds, the steps with their results - the fall damage, held while the step's move triggers wait, and the
	/// landing's sound - then the triggers themselves and the held damage, and the easy movement's step with what it gives
	/// the world. The state before the last step is kept for the picture, which draws the body between the two. Each step
	/// measures the player's Momentum from the core's place (E9d, D48).
	///
	/// WHAT STAYS UNITY'S (UWPlayerMovement): the input (IUWMovementInput, until E4b), the transform's read-back (anyone
	/// else moved it) and its write from the motion, and the picture's measured speed for the head bob and the weapon's
	/// jitter (UWPlayerFootsteps).
	/// </summary>
	public sealed class UWSessionMovement : IUWMotionStepTarget
	{
		/// <summary>The frame's motion switches and the input that builds its command, set by the engine's part of the
		/// movement's stage before the game tick runs the step (E4-11).</summary>
		public UWMovementSwitches Switches;

		public IUWMovementInput Input;

		/// <summary>How many motion frames a rendered frame runs, the tick remainder and the pending jump.</summary>
		public UWMotionStepper Stepper { get; } = new UWMotionStepper();

		/// <summary>The fine position (with its carried fraction) and the camera yaw before the last whole step: the
		/// picture of Original with Even draws between these and the current ones.</summary>
		public float PrevFineX { get; private set; }

		public float PrevFineY { get; private set; }

		public float PrevFineZ { get; private set; }

		public int PrevYaw { get; private set; }

		/// <summary>The step ticks of the last step: the picture's fraction (Alpha).</summary>
		public int StepTicks { get; private set; } = 1;

		/// <summary>How far the picture is between the state before the last step and the current one.</summary>
		public float Alpha => Stepper.Alpha(StepTicks);

		/// <summary>The landing's sound: the effect (the splash over water) and its volume.</summary>
		public event Action<int, int> LandingSound;

		/// <summary>
		/// THE PLAYER'S MOMENTUM, the speed make_noise and the quietness read (the original's PN.speed), in its units, 0 to
		/// UWFootstepRules.FullMomentum: the DISTANCE REALLY TRAVELLED by the motion core's place in the last motion step over
		/// that step's ticks (cleanup plan 2 phase E2 step E9d, D48; measured on the picture's transform over Unity's time
		/// until then). Turning on the spot and walking head-on into a wall move nothing and make no momentum (per user
		/// 2026-09-11, 2026-09-23). The velocity is 1/65536 tile per PIT tick and the place 256 fine units a tile, so the
		/// speed is the fine distance * 256 over the ticks (UWMotionCore: v * dt >> 13 eighth-steps of 32 fine units) -
		/// whole numbers only, see MeasureStep.
		/// </summary>
		public int Momentum { get; private set; }

		/// <summary>Momentum against the full run, 0 to 1 (the quietness's MovementFraction).</summary>
		public float MomentumFraction => Momentum / (float)UWFootstepRules.FullMomentum;

		/// <summary>The motion the state before the last step belongs to; another one starts it afresh.</summary>
		private UWPlayerMotion mOPrevOf;

		private int miLastAbilities = -1;

		/// <summary>Fall damage held while the step's move triggers wait (see RunFrame).</summary>
		private int miHeldFallDamage;

		private UWGameSession mOSession;

		private IUWTickHost mIHost;

		/// <summary>The state before the last step onto the current one: after a placement, a teleport, an easy step.</summary>
		public void Snap(UWPlayerMotion pOMotion)
		{
			if (pOMotion == null)
				return;

			PrevFineX = pOMotion.FineX;
			PrevFineY = pOMotion.FineY;
			PrevFineZ = pOMotion.FineZ;
			PrevYaw = pOMotion.CameraYaw;
			mOPrevOf = pOMotion;
		}

		/// <summary>The look's turn goes onto both states at once (UWPlayerMovement.TurnBy): the mouse does not wait for a step.</summary>
		public void TurnPrev(int piTurn)
		{
			PrevYaw = (PrevYaw + piTurn) & 0xFFFF;
		}

		/// <summary>A heading set from outside (the loader's): the state before the last step takes it too.</summary>
		public void SetPrevYaw(int piYaw)
		{
			PrevYaw = piYaw & 0xFFFF;
		}

		/// <summary>No world, or the second game's blink holds the player: no walk, no pending jump.</summary>
		public void StandStill(IUWMovementInput pIInput)
		{
			pIInput?.EndWalk();
			Stepper.DropPendingJump();
			Momentum = 0;
		}

		/// <summary>
		/// ONE FRAME OF THE MOVEMENT up to the steps. Returns false when nothing ran: no motion (no world), or the second
		/// game's teleport blink holds the player where the trigger stopped him (per user 2026-11-22, UW2 level 3, the pit
		/// 50/27: the original's new_player_pos fades out, moves him and fades in with no physics frame between).
		/// </summary>
		public bool Step(UWGameSession pOSession, IUWTickHost pIHost, in UWMovementSwitches pOSwitches, IUWMovementInput pIInput)
		{
			UWPlayerMotion lOMotion = pOSession.PlayerState.Motion;
			bool lbUw2 = pOSession.Game != null && pOSession.Game.Game == UWGame.Uw2;

			if (lOMotion == null || (lbUw2 && pIHost != null && pIHost.IsBlinking))
			{
				StandStill(pIInput);

				return false;
			}

			if (mOPrevOf != lOMotion)
				Snap(lOMotion);

			bool lbSmooth = pOSwitches.Smooth;
			int liStep = UWMotionStepper.StepTicks(lbSmooth, pOSwitches.SmoothStepTicks, pOSwitches.OriginalFrameTicks);
			bool lbModern = lbSmooth && pOSwitches.Modern;

			StepTicks = liStep;

			// LEAVING MODERN (per user 2026-11-11): the round body may stand where the original's square box reaches into
			// rock - a diagonal, a rock corner, a solid thing - and the core would stick there. The nearest place the
			// original accepts first (UWPlayerMotion.OriginalSpot, usually an eighth or two away).
			if (lOMotion.Modern && !lbModern && lOMotion.MoveToOriginalSpot())
			{
				UWLog.Info("[Motion] Leaving Modern: moved to the nearest place the original accepts.");
				Snap(lOMotion);
			}

			lOMotion.Precise = lbSmooth;
			lOMotion.FineTicks = lbSmooth;
			lOMotion.Modern = lbModern;
			lOMotion.RampFrameTicks = lbModern ? pOSwitches.ModernRampTicks : pOSwitches.SmoothRampTicks;
			lOMotion.ImpactRampFrameTicks = pOSwitches.OriginalFrameTicks;

			// A long frame does not become a long step: as the original caps its frame at 0x40 ticks, at most that many are
			// simulated and the rest is dropped. The frame's game time in fine ticks from the session's clock (none while
			// the game is held or a conversation is open).
			Stepper.AddFineTicks(pOSession.Clock.FrameFineTicks, liStep);

			// The second game's paralysis stops the input as a window does: do_player_input gives no speed, gravity runs.
			bool lbBlocked = pOSwitches.InputBlocked || IsParalysed(pOSession);

			// While a window holds the controls the character stands still - gravity still runs, the frames go on without
			// a command - and a cursor walk ends (its pointer clamp outlived a conversation an NPC started while the left
			// button was down, per user 2026-09-19).
			if (lbBlocked)
				StandStill(pIInput);

			fSyncFromPlayer(pOSession, pIHost, lOMotion, lbUw2);

			bool lbEasy = !lbBlocked && pIInput != null && pIInput.ReadEasyMovement();

			lOMotion.MotionCommand = UWPlayerMotion.Command.None;
			lOMotion.Walk = 0;
			lOMotion.TurnInput = 0;
			lOMotion.FreeOffset = 0;

			// The jump has the right of way over the easy movement: shift is both the easy movement's key and the standing
			// jump's (shift J), and with shift down the walk's keys stay with the easy steps.
			if (!lbBlocked && pIInput != null)
				pIInput.BuildCommand(lOMotion, lbEasy, Stepper);

			// THE STEPS: Smooth one frame with the time this frame took, Original whole steps of its frame length, the
			// pending jump in place of the walk for one frame.
			mOSession = pOSession;
			mIHost = pIHost;
			Stepper.Run(lbSmooth, liStep, lOMotion.MotionCommand, this);
			mOSession = null;
			mIHost = null;

			if (lbSmooth)
				Snap(lOMotion);

			return true;
		}

		/// <summary>The second game's paralysis (the record's): no input, no easy step.</summary>
		public static bool IsParalysed(UWGameSession pOSession)
		{
			UWPlayerFile lOFile = pOSession.Game != null && pOSession.Game.Game == UWGame.Uw2 ? pOSession.PlayerState.Record.FileUw2 : null;

			return lOFile != null && UWPlayerRecordUw2.Paralysis(lOFile) != 0;
		}

		/// <summary>
		/// The player's values the frame reads: the motion abilities of the status (a change re-applies the state, as
		/// UWPlayerMotion.ReapplyState says), Acrobat for the fall and Swimming, the level for the second game's falls, the load for the
		/// motion weight - the second game's skills and load from its record, as the original reads them there.
		/// </summary>
		private void fSyncFromPlayer(UWGameSession pOSession, IUWTickHost pIHost, UWPlayerMotion pOMotion, bool pbUw2)
		{
			UWSessionPlayer lOPlayer = pOSession.PlayerState;
			int liAbilities = lOPlayer.Status != null ? lOPlayer.Status.MotionAbilities : 0;

			pOMotion.Abilities = liAbilities;

			if (liAbilities != miLastAbilities)
			{
				if (miLastAbilities >= 0)
					pOMotion.ReapplyState();

				miLastAbilities = liAbilities;
			}

			UWPlayerVitals lOVitals = lOPlayer.Vitals;

			if (lOVitals != null)
			{
				pOMotion.AcrobatSkill = lOVitals.GetSkill(UWPlayerData.Skill.Acrobat);
				pOMotion.SwimmingSkill = lOVitals.GetSkill(UWPlayerData.Skill.Swimming);
			}

			if (pIHost != null && pIHost.LevelIndex >= 0)
				pOMotion.LevelNumber = pIHost.LevelIndex + 1;

			UWPlayerFile lOFile = pbUw2 ? lOPlayer.Record.FileUw2 : null;

			if (lOFile != null)
			{
				pOMotion.SwimmingSkill = UWPlayerRecordUw2.Skill(lOFile, UWPlayerRecordUw2.SwimmingSkill);
				pOMotion.AcrobatSkill = UWPlayerRecordUw2.Skill(lOFile, UWPlayerRecordUw2.NamedSkillsFrom + (int)UWPlayerData.Skill.Acrobat);
			}

			IUWWorld lIWorld = pIHost != null ? pIHost.World : null;
			DataImport lOData = lIWorld != null ? lIWorld.Data : null;
			UWInventoryModel lOInventory = lOPlayer.Inventory;

			if (lOData == null || lOInventory == null)
				return;

			if (lOFile != null)
			{
				pOMotion.MaxWeight = UWPlayerRecord.MaxWeight(lOFile);
				pOMotion.CarriedWeight = Math.Max(0, lOInventory.GetCarriedTenthStones(lOData.CommonObjectProperties));
			}
			else if (!pbUw2 && lOPlayer.Record.CharacterUw1 != null)
			{
				pOMotion.MaxWeight = lOPlayer.Record.CharacterUw1.MaxWeight;
				pOMotion.CarriedWeight = Math.Max(0, lOInventory.GetCarriedTenthStones(lOData.CommonObjectProperties));
			}
		}

		/// <summary>Original, before each whole step: the state the picture is drawn from.</summary>
		void IUWMotionStepTarget.BeforeStep()
		{
			Snap(mOSession.PlayerState.Motion);
		}

		/// <summary>One frame of the motion under the stepper's command (the held walk, or the pending jump in its place),
		/// its result acted on; the held command stands again afterwards.</summary>
		void IUWMotionStepTarget.RunFrame(int piDt, UWPlayerMotion.Command peCommand)
		{
			UWPlayerMotion lOMotion = mOSession.PlayerState.Motion;
			UWPlayerMotion.Command leHeld = lOMotion.MotionCommand;

			lOMotion.MotionCommand = peCommand;

			int liFromX = SubFineX(lOMotion);
			int liFromY = SubFineY(lOMotion);

			if (lOMotion.Frame(piDt))
				fFrameResult(lOMotion);

			lOMotion.MotionCommand = leHeld;
			MeasureStep(lOMotion, liFromX, liFromY, piDt);
		}

		/// <summary>The step's momentum (Momentum) in whole numbers, as the core counts: the horizontal distance in 1/256 of a
		/// fine unit (the place with its carried fraction) is the speed times the step's PIT ticks, so the speed is that
		/// distance over the ticks - Smooth's dt is in fine ticks (FineTicksPerTick to the tick), so there it is the distance
		/// * FineTicksPerTick over dt. Rounded to the nearest, at most the full run. Public for a check that runs the motion's
		/// frames itself.</summary>
		public void MeasureStep(UWPlayerMotion pOMotion, int piFromX, int piFromY, int piDt)
		{
			if (piDt <= 0)
				return;

			long llX = fSubFine(pOMotion.Params.X, pOMotion.Params.XFrac) - piFromX;
			long llY = fSubFine(pOMotion.Params.Y, pOMotion.Params.YFrac) - piFromY;
			long llDistance = fRoot((llX * llX) + (llY * llY));
			long llNumerator = pOMotion.FineTicks ? llDistance * UWMotionParams.FineTicksPerTick : llDistance;
			long llSpeed = ((2 * llNumerator) + piDt) / (2L * piDt);

			Momentum = (int)Math.Min(UWFootstepRules.FullMomentum, llSpeed);
		}

		/// <summary>The motion's place in 1/256 of a fine unit, for MeasureStep's start.</summary>
		public static int SubFineX(UWPlayerMotion pOMotion) => fSubFine(pOMotion.Params.X, pOMotion.Params.XFrac);

		public static int SubFineY(UWPlayerMotion pOMotion) => fSubFine(pOMotion.Params.Y, pOMotion.Params.YFrac);

		private static int fSubFine(int piFine, int piFrac) => (piFine << 8) + (piFrac & 0xFF);

		/// <summary>The square root rounded down (Newton in whole numbers).</summary>
		private static long fRoot(long plValue)
		{
			if (plValue <= 0)
				return 0;

			long llRoot = plValue;
			long llNext = (llRoot + 1) >> 1;

			while (llNext < llRoot)
			{
				llRoot = llNext;
				llNext = (llRoot + (plValue / llRoot)) >> 1;
			}

			return llRoot;
		}

		/// <summary>
		/// What the frame's result asks of the game: the fall damage (the impact block of ApplyPlayerMotion, the value after
		/// the Acrobat check above three) and the landing sound at value * 4 - 60, the splash over water. A FALL ONTO A
		/// TELEPORT HURTS NOT (per user 2026-11-22; cleanup plan 2 G22 for the first game): the original's fall touches the
		/// trigger on its way down, the teleport answers 0x10 and no impact is left - ours fires the player's move triggers
		/// after the frame, so a step that queued one holds its fall damage until they have fired (StepTriggers).
		/// </summary>
		private void fFrameResult(UWPlayerMotion pOMotion)
		{
			UWPlayerMotion.FrameResult lOResult = pOMotion.Last;
			UWMobileWorld lOFlights = mIHost != null ? mIHost.Flights : null;

			if (lOResult.FallDamage > 0 && lOFlights != null && lOFlights.HasPendingPlayerTriggers)
				miHeldFallDamage += lOResult.FallDamage;
			else if (lOResult.FallDamage > 0)
				fDealFallDamage(mIHost, lOResult.FallDamage);

			// Landing in water SPLASHES instead of thudding (effect 5, as a thrown thing): walking into water is silent, the
			// landing block of ApplyPlayerMotion_seg008_90D is the only thing that sounds after a fall. Lava lands as ground.
			if (lOResult.LandingSound)
			{
				bool lbLava = pOMotion.Params.Contact == UWMotionTables.ContactLava;
				bool lbLiquid = pOMotion.IsInWater || lbLava;

				LandingSound?.Invoke(lbLiquid && !lbLava ? UWSoundEffectId.Splash : UWSoundEffectId.Landing,
					UWImpactRules.GetVolume(lOResult.ImpactValue));
			}
		}

		/// <summary>The fall and the wall hit through the world's player body, both games.</summary>
		private static void fDealFallDamage(IUWTickHost pIHost, int piDamage)
		{
			IUWWorld lIWorld = pIHost != null ? pIHost.World : null;

			if (lIWorld != null)
				lIWorld.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Fall(piDamage)));
		}

		/// <summary>
		/// THE MOVE TRIGGERS THE STEPS MET, fired after the frame (and after the picture took the motion's place, so that a
		/// teleport is not overwritten by the step), each once unless it fired in the same clock unit - the second game's on
		/// its own rules, whose teleport is carried out after the blink. Then the held fall damage: dropped when the
		/// triggers teleported, dealt otherwise.
		/// </summary>
		public void StepTriggers(UWGameSession pOSession, IUWTickHost pIHost)
		{
			int liTeleportsBefore = pIHost != null ? pIHost.TeleportCount : 0;
			UWMobileWorld lOFlights = pIHost != null ? pIHost.Flights : null;

			if (lOFlights != null && lOFlights.HasPendingPlayerTriggers)
			{
				IUWLateTriggerHost lITriggers = pIHost.LateTriggers;

				if (lITriggers != null)
				{
					bool lbUw2 = pOSession.Game != null && pOSession.Game.Game == UWGame.Uw2;

					// A host of its own for each trigger, as each firing had.
					lOFlights.FirePlayerTriggers(pOTrigger =>
					{
						IUWTrapHost lITrap = lITriggers.PlayerMoves();

						if (lITrap == null)
							return;

						if (lbUw2)
							UWTrapRulesUw2.UseTrigger(null, pOTrigger, UWTrapRulesUw2.MoveMode, lITrap);
						else
							UWTrapRules.TryFireMoveTrigger(pOTrigger, lITrap);
					});
				}
			}

			if (miHeldFallDamage <= 0)
				return;

			int liHeld = miHeldFallDamage;

			miHeldFallDamage = 0;

			if (pIHost == null || pIHost.TeleportCount == liTeleportsBefore)
				fDealFallDamage(pIHost, liHeld);
			else
				UWLog.Info("[Motion] A fall onto a teleport: no fall damage (" + liHeld + "), as do_zbounce stops on the trigger.");
		}

		/// <summary>
		/// ONE COMMAND OF THE EASY MOVEMENT (UWEasyMovement): a turn snaps onto the 45 degree line, a step carries half a
		/// tile forward or a quarter back and does nothing when something is in the way (UWPlayerMotion.EasyStep: the
		/// target, CheckIfItemFitsInTile, the floor-kind rule, the drop) - behind the original's gate (MayEasyMove: no turn
		/// and no step while gravity acts or the speed has reached the motion weight). A step or turn gives the session's
		/// clock its 0x40 (check_physics' game_clock += 0x40), the vitals their step, the second game's record clock, the
		/// footstep, and the world's creatures their fixed step of 64 ticks (seg034_2F89_334) unless someone talks.
		/// Returns whether it moved; the picture then takes the motion's place.
		/// </summary>
		public bool EasyMove(UWGameSession pOSession, IUWTickHost pIHost, int piCommand, bool pbInputBlocked)
		{
			UWPlayerMotion lOMotion = pOSession.PlayerState.Motion;

			if (pbInputBlocked || IsParalysed(pOSession))
				return false;

			if (lOMotion == null || !lOMotion.MayEasyMove)
				return false;

			if (UWEasyMovement.IsTurn(piCommand))
			{
				lOMotion.CameraYaw = UWEasyMovement.Turn(lOMotion.CameraYaw, piCommand) & 0xFFFF;
				lOMotion.MotionYaw = lOMotion.CameraYaw;
				Snap(lOMotion);
				lOMotion.EndEasyTurn();
			}
			else
			{
				if (UWEasyMovement.GetStepDistance(piCommand) <= 0)
					return false;

				if (!lOMotion.EasyStep(piCommand, lOMotion.CameraYaw))
					return false;

				Snap(lOMotion);
			}

			fReportEasyStep(pOSession, pIHost);

			return true;
		}

		private static void fReportEasyStep(UWGameSession pOSession, IUWTickHost pIHost)
		{
			pOSession.Schedule.AddEasyStep();

			UWPlayerVitals lOVitals = pOSession.PlayerState.Vitals;

			if (pOSession.Game != null && pOSession.Game.Game == UWGame.Uw2)
			{
				UWPlayerFile lOFile = pOSession.PlayerState.Record.FileUw2;

				if (lOVitals != null && lOFile != null)
				{
					lOVitals.ReportEasyMovementStep();
					UWPlayerRecordUw2.SetGameClock(lOFile, UWPlayerRecordUw2.GameClock(lOFile) + UWEasyMovement.ClockAdvance);
				}
			}
			else
				lOVitals?.ReportEasyMovementStep();

			// make_noise with easy: the step's footstep at once (UWPlayerNoiseRules; both games in the core since E9d, the
			// first game's was UWPlayerFootsteps.EasyStep).
			pOSession.EasyStepNoise();

			if (pIHost == null || !pIHost.IsTalking)
				pOSession.StepCreaturesFixed(pIHost);
		}
	}
}
