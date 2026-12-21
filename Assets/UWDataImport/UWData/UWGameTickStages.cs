using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE STAGES OF THE GAME TICK (cleanup plan 2, phase E step E4-11, 2026-12-07): each rule loop of the frame order
	/// recorded in step E0 is a stage. Its rule part is a step of the session (E4-1 to E4-10); what is still the engine's -
	/// the loops not moved yet (Interaction, the second game's world view, attack, sleep and interface: E4b, E5, E8) and the
	/// picture around a step - runs through the stages' host (IUWTickStages) at the stage's place. MovementTriggers has no
	/// loop of its own: the movement's move triggers after the picture took the step.
	/// </summary>
	public enum UWTickStage
	{
		Character,
		Interaction,
		Movement,
		MovementTriggers,
		WorldViewUw2,
		VitalsUw2,
		AttackUw2,
		DeathUw2,
		/// <summary>The view's black (UWSessionBlack, G-f3a D146 (a)): stepped for both games where the second game's sleep loop
		/// stepped it (its stage SleepUw2 until then), with or without a picture; the first game's ran on a coroutine after
		/// the frame.</summary>
		Black,
		Creatures,
		GameScreenUw2,
		Void,
		Flights,
		RockGather,
		AnimationExpiry,
		Terrain,
		Death,
		Doors,
		MovementLate,
		LateTriggers,
		GameScreenLateUw2,

		/// <summary>The first game's weapon: the swing's frames and the blow at its strike frame (UWCharacter's part after the
		/// player's step until E4b-3, its own stage after the physics since).</summary>
		Weapon,

		/// <summary>The second game's world view's input: camp by key and a door's use (out of WorldViewUw2 in E4b-6, which
		/// keeps the light of the player's tile after the movement).</summary>
		WorldViewInputUw2,

		/// <summary>The pending teleport carried out (new_player_pos): a teleport trap's move, recorded in the last frame, made
		/// before anything else of this one (E4b-7).</summary>
		NewPlayerPos,

		/// <summary>The first game's victory check (check_victory, the 3D view's handler 10), only when flagged; after the pending
		/// teleport, before the doors (E4b-8; until then part of the creatures' stage, every frame).</summary>
		Victory,

		/// <summary>The first game's weapon hand steps (update_screen's adjust_weapon): after the player's tick and the Void,
		/// before the input - the attack reads the step at its own stage (Weapon) in the next frame (cleanup plan 2 E5c,
		/// D31).</summary>
		WeaponSteps
	}

	/// <summary>What the first game's victory check found (UWGameSession.StepVictory).</summary>
	public enum UWVictoryOutcome
	{
		None,

		/// <summary>The end trap's mode: the victory's sequence and screens.</summary>
		Win,

		/// <summary>The talisman counter at 0: the journey through the moongate into the void.</summary>
		Launch
	}

	/// <summary>
	/// THE ENGINE'S PART OF EACH STAGE (E4-11): the loops of a stage that are in the scene, what each does before the
	/// stage's rule (all of an engine loop's work; the gates and reads of a moved one) and after it (the picture of what it
	/// did). The Unity side's is UWTickStages, which each loop joins as it starts. Since G-f3d-1 the pictures no longer
	/// gate a rule: Before is their own work and says only whether their After follows.
	/// </summary>
	public interface IUWTickStages
	{
		/// <summary>A loop of the stage is in the scene and runs: the stage is marked and its pictures run.</summary>
		bool Has(UWTickStage peStage);

		/// <summary>Each loop's part before the rule; true when one of them follows after it.</summary>
		bool Before(UWTickStage peStage);

		/// <summary>The part after the rule, for the loops that went on, with the rule's answer.</summary>
		void After(UWTickStage peStage, bool pbResult);
	}

	/// <summary>
	/// THE ORDER OF THE STAGES (E4-11): the order the smoke run recorded in step E0 (D19: today's order first; E4b moves it
	/// onto the original's pass, one position a commit), ONE LIST FOR BOTH GAMES - each game's recorded order (UWSmokeRun's
	/// pinned FrameOrderUw1 and FrameOrderUw2) is a part of it in the same order; a stage's rule runs for the game that has
	/// it (IsStageOf, since G-f3d-1; until then while a loop of the game's scene had joined it), its pictures for the loops
	/// joined. The clock's
	/// feed comes before the early stages, the presentation's late loops (UWUpdateOrder Terrain, Shake) after the late
	/// ones. The glowing rocks were never seen in a recording; they stand after the flights (D27).
	/// E4b-1 (2026-12-07): the doors and the animations' expiry first, as the original's check_physics runs update_animobj
	/// (the animated objects, doors among them) before the player's move and the mobiles' walk; they were the first of the
	/// late stages and after the flights.
	/// E4b-3 (2026-12-07): the attack after the physics, as display_scr runs player_attack after check_physics - the first
	/// game's weapon (Weapon, out of the Character stage's part after the player's step) and the second game's attack
	/// (AttackUw2, after the vitals) stand after the terrain. The charge stays with the first game's input (Interaction)
	/// until the input moves (E4b-6); the second game's swing frames stay late (GameScreenLateUw2), as the original draws
	/// the weapon's frames in the panels' redraw (adjust_weapon).
	/// E4b-4 (2026-12-07): the death test after the attack, as display_scr tests the hit points after player_attack - the
	/// second game's (DeathUw2) moves from after the vitals to after its attack; the first game's stood last already.
	/// E4b-5 (2026-12-07): the player's step last, after the death test, as display_scr runs duration_check (and the second
	/// game's paralysis) after it - the first game's Character and the second game's VitalsUw2 were the first after the
	/// doors. The host's frame moves whole: its clock and noise (check_physics' delta and make_noise, after the mobiles'
	/// walk there too, so the creatures hear the last pass's noise as there) and the stale status with it; a death the tick
	/// itself deals is noticed in the next pass, as in the original.
	/// E4b-6 (2026-12-07): the input actions last, as input_dispatch handles its event after display_scr and update_screen -
	/// the first game's Interaction (clicks, use, look, the weapon button and its charge, the compass arrows, the modern
	/// keys), the second game's world view's input (WorldViewInputUw2: camp by key, a door's use; its light of the player's
	/// tile stays after the movement, where the sweep of the render band reads it) and interface (commands, panels, keys)
	/// close the early tick; what a click does is seen by the creatures in the next pass's walk. The held keys of the movement stay
	/// in the movement (the original polls them in move_physics), the second game's sleep blink where it was.
	/// E4b-7 (2026-12-07): the pending teleport first (NewPlayerPos, 'UWLevelLoader.NewPlayerPos'), as new_player_pos runs
	/// before check_physics: the first game's teleport trap only records the move (do_teleport) and the next frame makes
	/// it, so the rest of the trap's frame runs on the old place. The second game's trap teleports keep their blink, whose
	/// black comes after the frame too; the stage has nothing to do there.
	/// E4b-8 (2026-12-07): the victory check after it (Victory, 'UWLevelLoader.Victory'), as the 3D view's handler 10
	/// (check_victory) runs after new_player_pos and before check_physics, and only when its change bit is set - the last
	/// talisman, the end trap, a world's build (UWGameSession.VictoryCheckDue); it was part of the creatures' stage, after
	/// the scheduler, every running frame.
	/// After E4b (2026-12-07, a candidate of E4b-5): the first game's Void effects (Void) after the player's step, as
	/// display_scr runs them on level 9 after duration_check; they stood after the creatures. A drain they deal is noticed
	/// by the next frame's death test, as the tick's own damage.
	/// E5e (2026-12-09): the player's noise for the creatures (make_noise) out of the player's step into the terrain's
	/// stage, after its rule, as move_physics runs it after parse_effect - before the attack, whose noise is the frame's
	/// last word as in the original.
	/// E8c (2026-12-11): NewPlayerPos is both games' (D43) - the second game's trap and spell teleports are recorded as
	/// the first game's and made at this stage (UWLevelTravel.RunPending), a fading move between its fade out and its
	/// fade in with the clock held (D44; the first game's with the same black, D45).
	/// </summary>
	public static class UWTickOrder
	{
		public static readonly UWTickStage[] Early =
		{
			UWTickStage.NewPlayerPos, UWTickStage.Victory,
			UWTickStage.Doors, UWTickStage.AnimationExpiry,
			UWTickStage.Movement, UWTickStage.MovementTriggers, UWTickStage.WorldViewUw2, UWTickStage.Black,
			UWTickStage.Creatures, UWTickStage.Flights, UWTickStage.RockGather,
			UWTickStage.Terrain, UWTickStage.Weapon, UWTickStage.AttackUw2, UWTickStage.DeathUw2, UWTickStage.Death,
			UWTickStage.Character, UWTickStage.Void, UWTickStage.VitalsUw2, UWTickStage.WeaponSteps,
			UWTickStage.Interaction, UWTickStage.WorldViewInputUw2, UWTickStage.GameScreenUw2
		};

		public static readonly UWTickStage[] Late =
		{
			UWTickStage.MovementLate, UWTickStage.LateTriggers, UWTickStage.GameScreenLateUw2
		};

		/// <summary>
		/// A STAGE WITH A RULE OF THE SESSION (cleanup plan 2, phase G step G-f3d-1, 2026-12-19, D157 (a)): its rule runs in
		/// every frame of a game that has the stage (IsStageOf), a picture joined or not; the pictures only follow (Before,
		/// After). Until then a rule ran only while a loop of its stage had joined and its Before went on - only the flights'
		/// touch, the animations' expiry (G-d1) and the view's black (G-f3a) ran without one. G-f3d-2 (2026-12-19) adds the
		/// attack (Weapon, AttackUw2) and the weapon hands' steps (WeaponSteps, the second game's at GameScreenLateUw2).
		/// G-f4c-2 (2026-12-20) adds the first game's weapon in hand (Interaction) and the second game's light minimum of the
		/// player's tile (WorldViewUw2), both the scene's until then. The
		/// other stages are the engine's alone (the input loops, the second game's interface, the late movement's speed)
		/// and run only through their pictures.
		/// </summary>
		public static bool HasRule(UWTickStage peStage)
		{
			switch (peStage)
			{
				case UWTickStage.NewPlayerPos:
				case UWTickStage.Victory:
				case UWTickStage.Doors:
				case UWTickStage.AnimationExpiry:
				case UWTickStage.Movement:
				case UWTickStage.MovementTriggers:
				case UWTickStage.Black:
				case UWTickStage.Creatures:
				case UWTickStage.Flights:
				case UWTickStage.RockGather:
				case UWTickStage.Terrain:
				case UWTickStage.DeathUw2:
				case UWTickStage.Death:
				case UWTickStage.Character:
				case UWTickStage.Void:
				case UWTickStage.VitalsUw2:
				case UWTickStage.LateTriggers:
				case UWTickStage.Weapon:
				case UWTickStage.WeaponSteps:
				case UWTickStage.Interaction:
				case UWTickStage.WorldViewUw2:
				case UWTickStage.AttackUw2:
				case UWTickStage.GameScreenLateUw2:
					return true;

				default:
					return false;
			}
		}

		/// <summary>
		/// WHICH GAME HAS THE STAGE (G-f3d-1): the first game's own (its player's step, weapon, death, Void, glowing rocks,
		/// victory and input), the second game's own (its vitals, attack, death, world view and interface); the rest both
		/// games'. Each game's recorded frame order (UWSmokeRun's FrameOrderUw1 and FrameOrderUw2) is its part of
		/// Early and Late. Two stages run the same step in each game (the player's step: Character or VitalsUw2; the death:
		/// Death or DeathUw2), so a game runs only its own.
		/// </summary>
		public static bool IsStageOf(UWGame peGame, UWTickStage peStage)
		{
			switch (peStage)
			{
				case UWTickStage.Character:
				case UWTickStage.Weapon:
				case UWTickStage.WeaponSteps:
				case UWTickStage.Death:
				case UWTickStage.Void:
				case UWTickStage.RockGather:
				case UWTickStage.Victory:
				case UWTickStage.Interaction:
					return peGame == UWGame.Uw1;

				case UWTickStage.VitalsUw2:
				case UWTickStage.AttackUw2:
				case UWTickStage.DeathUw2:
				case UWTickStage.WorldViewUw2:
				case UWTickStage.WorldViewInputUw2:
				case UWTickStage.GameScreenUw2:
				case UWTickStage.GameScreenLateUw2:
					return peGame == UWGame.Uw2;

				default:
					return true;
			}
		}

		/// <summary>The loop's name as the frame order records it ("Class.Method"); null for a stage without a loop.</summary>
		public static string NameOf(UWTickStage peStage)
		{
			switch (peStage)
			{
				case UWTickStage.Character: return "UWCharacter.Update";
				case UWTickStage.Interaction: return "Interaction.Update";
				case UWTickStage.Movement: return "UWPlayerMovement.Update";
				case UWTickStage.WorldViewUw2: return "UWWorldViewUw2.Update";
				case UWTickStage.VitalsUw2: return "UWVitalsUw2.Update";
				case UWTickStage.AttackUw2: return "UWAttackUw2.Update";
				case UWTickStage.DeathUw2: return "UWDeathUw2.Update";
				case UWTickStage.Creatures: return "UWCritterDriver.Update";
				case UWTickStage.GameScreenUw2: return "UWGameScreenUw2.Update";
				case UWTickStage.Void: return "UWVoidEffects.Update";
				case UWTickStage.Flights: return "UWProjectileFlight.Update";
				case UWTickStage.RockGather: return "UWTouchGather.Update";
				case UWTickStage.AnimationExpiry: return "UWAnimationExpiry.Update";
				case UWTickStage.Terrain: return "UWPlayerTerrain.Update";
				case UWTickStage.Death: return "UWDeath.Update";
				case UWTickStage.Doors: return "UWLevelLoader.Doors";
				case UWTickStage.MovementLate: return "UWPlayerMovement.LateUpdate";
				case UWTickStage.LateTriggers: return "UWMotionHost.LateUpdate";
				case UWTickStage.GameScreenLateUw2: return "UWGameScreenUw2.LateUpdate";
				case UWTickStage.Weapon: return "UWCharacter.Weapon";
				case UWTickStage.WorldViewInputUw2: return "UWWorldViewUw2.Input";
				case UWTickStage.NewPlayerPos: return "UWLevelLoader.NewPlayerPos";
				case UWTickStage.Victory: return "UWLevelLoader.Victory";
				case UWTickStage.WeaponSteps: return "UWCharacter.WeaponSteps";
				default: return null;
			}
		}
	}

	public sealed partial class UWGameSession
	{
		/// <summary>
		/// THE GAME TICK, ITS EARLY PART (E4-11, 2026-12-07): the frame's stages of the Updates, in the recorded order,
		/// from one slot after the look (UWUpdateOrder.Tick) - after the clock's feed began the frame (BeginFrame). A stage
		/// with a picture joined marks its name and lets the picture's part run before; a stage of the running game with a
		/// rule runs its step, with or without a picture (G-f3d-1, D157 (a)); the pictures that went on follow after
		/// (IUWTickStages).
		/// </summary>
		public void Tick(IUWTickHost pIHost, IUWTickStages pIStages)
		{
			foreach (UWTickStage leStage in UWTickOrder.Early)
				fRunStage(leStage, pIHost, pIStages);
		}

		/// <summary>The game tick's late part (E4-11): the stages of the LateUpdates, before the presentation's late loops.</summary>
		public void LateTick(IUWTickHost pIHost, IUWTickStages pIStages)
		{
			foreach (UWTickStage leStage in UWTickOrder.Late)
				fRunStage(leStage, pIHost, pIStages);
		}

		private void fRunStage(UWTickStage peStage, IUWTickHost pIHost, IUWTickStages pIStages)
		{
			bool lbJoined = pIStages != null && pIStages.Has(peStage);
			bool lbRule = UWTickOrder.HasRule(peStage) && UWTickOrder.IsStageOf(Game.Game, peStage);

			if (!lbJoined && !lbRule)
				return;

			// The frame order records a loop's name, so only a stage with a picture joined marks it.
			string lsName = lbJoined ? UWTickOrder.NameOf(peStage) : null;

			if (lsName != null)
				MarkStage(lsName);

			// The pictures' part before: their own work; whether each follows after (G-f3d-1: no longer the rule's gate).
			bool lbWent = lbJoined && pIStages.Before(peStage);
			bool lbResult = !lbRule || fRunRule(peStage, pIHost);

			if (lbWent)
				pIStages.After(peStage, lbResult);
		}

		/// <summary>The movement's step ran this frame (no motion or the second game's blink: not); its triggers' stage
		/// follows only then (the movement's picture asked it until G-f3d-1).</summary>
		private bool mbMovementRan;

		/// <summary>The stage's rule: the session's step (true for a stage that is the engine's alone).</summary>
		private bool fRunRule(UWTickStage peStage, IUWTickHost pIHost)
		{
			switch (peStage)
			{
				case UWTickStage.Character:
				{
					// The flasks after the player's step (UWCharacter's part after the rule until G-f4c-2).
					bool lbStepped = StepPlayer();

					StepFlasks();

					return lbStepped;
				}

				case UWTickStage.VitalsUw2:
					return StepVitalsUw2();

				case UWTickStage.NewPlayerPos:
					return StepNewPlayerPos();

				case UWTickStage.Movement:
					mbMovementRan = StepMovement(pIHost, Movement.Switches, Movement.Input);
					return mbMovementRan;

				case UWTickStage.MovementTriggers:
					if (!mbMovementRan)
						return false;

					mbMovementRan = false;
					StepMovementTriggers(pIHost);
					return true;

				case UWTickStage.Creatures:
					StepCreatures(pIHost);
					return StepScheduler(pIHost);

				case UWTickStage.Victory:
					return StepVictoryAndAct(pIHost) != UWVictoryOutcome.None;

				case UWTickStage.Void:
					return StepVoid(pIHost);

				case UWTickStage.Flights:
					return StepFlightTouch(pIHost);

				case UWTickStage.Black:
					Black.Step(FrameRealSeconds);
					return true;

				case UWTickStage.RockGather:
					return StepRockGather(pIHost);

				case UWTickStage.AnimationExpiry:
					return StepAnimationExpiry(pIHost);

				case UWTickStage.Terrain:
					StepTerrain(pIHost);
					StepNoise();
					return true;

				case UWTickStage.Death:
				case UWTickStage.DeathUw2:
					return StepDeath(pIHost);

				case UWTickStage.Doors:
					StepDoors(pIHost);
					return true;

				case UWTickStage.LateTriggers:
					StepLateTriggers(pIHost);
					return true;

				case UWTickStage.Weapon:
				case UWTickStage.AttackUw2:
					return Attack.Run();

				case UWTickStage.WeaponSteps:
					return StepWeaponSteps();

				case UWTickStage.Interaction:
					return StepWeaponInHand();

				case UWTickStage.WorldViewUw2:
					return StepLightMinimumUw2();

				case UWTickStage.GameScreenLateUw2:
					// The flasks before the hand's step (the screen's late frame until G-f4c-2).
					StepFlasks();

					return StepWeaponUw2();

				default:
					return true;
			}
		}
	}
}
