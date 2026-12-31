#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE STAGES OF THE GAME TICK: each rule loop of the frame order is a stage. Its rule part is a step of the session;
    /// what is still the engine's - the loops not moved yet (the world's input, the second game's sleep and interface)
    /// and the picture around a step - runs through the stages' port (IUWStagesPort) at the stage's place.
    /// MovementTriggers has no loop of its own: the movement's move triggers run after the picture took the step.
    /// </summary>
    public enum UWTickStage
    {
        Character,
        WorldInput,
        Movement,
        MovementTriggers,
        WorldViewUw2,
        VitalsUw2,
        AttackUw2,

        /// <summary>The view's black (UWSessionBlack): stepped for both games where the second game's sleep loop stepped it,
        /// with or without a picture.</summary>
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
        /// player's step, its own stage after the physics since).</summary>
        Weapon,

        /// <summary>The pending teleport carried out (new_player_pos): a teleport trap's move, recorded in the last frame, made
        /// before anything else of this one.</summary>
        NewPlayerPos,

        /// <summary>The first game's victory check (check_victory, the 3D view's handler 10), only when flagged; after the pending
        /// teleport, before the doors.</summary>
        Victory,

        /// <summary>The first game's weapon hand steps (update_screen's adjust_weapon): after the player's tick and the Void,
        /// before the input - the attack reads the step at its own stage (Weapon) in the next frame.</summary>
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
    /// THE PORT OF THE GAME TICK'S STAGES, the engine's part of each: the loops of a stage that are in the scene, what each does before the
    /// stage's rule (all of an engine loop's work; the gates and reads of a moved one) and after it (the picture of what it
    /// did). The Unity side's is UWTickStages, which each loop joins as it starts. The pictures do not gate a rule: Before
    /// is their own work and says only whether their After follows.
    /// </summary>
    public interface IUWStagesPort
    {
        /// <summary>A loop of the stage is in the scene and runs: the stage is marked and its pictures run.</summary>
        bool Has(UWTickStage stage);

        /// <summary>Each loop's part before the rule; true when one of them follows after it.</summary>
        bool Before(UWTickStage stage);

        /// <summary>The part after the rule, for the loops that went on, with the rule's answer.</summary>
        void After(UWTickStage stage, bool result);
    }

    /// <summary>
    /// THE ORDER OF THE STAGES: the order the smoke run recorded, ONE LIST FOR BOTH GAMES - each game's recorded order
    /// (UWSmokeFrameOrder's pinned FrameOrderUw1 and FrameOrderUw2) is a part of it in the same order; a stage's rule runs for the
    /// game that has it (IsStageOf), its pictures for the loops joined. The clock's feed comes before the early stages, the
    /// presentation's late loops (UWUpdateOrder Terrain, Shake) after the late ones. The glowing rocks were never seen in a
    /// recording; they stand after the flights.
    /// The order follows the original's pass:
    /// The pending teleport comes first (NewPlayerPos), as new_player_pos runs before
    /// check_physics: the first game's teleport trap only records the move (do_teleport) and the next frame makes it, so the
    /// rest of the trap's frame runs on the old place. Both games' trap and spell teleports are recorded as the first game's
    /// and made at this stage (UWLevelTravel.RunPending), a fading move between its fade out and its fade in with the clock
    /// held.
    /// The victory check follows (Victory), as the 3D view's handler 10 (check_victory) runs after
    /// new_player_pos and before check_physics, and only when its change bit is set - the last talisman, the end trap, a
    /// world's build (UWGameSession.VictoryCheckDue).
    /// The doors and the animations' expiry come next, as the original's check_physics runs update_animobj (the animated
    /// objects, doors among them) before the player's move and the mobiles' walk.
    /// The attack stands after the physics, as display_scr runs player_attack after check_physics - the first game's weapon
    /// (Weapon) and the second game's attack (AttackUw2, after the vitals) stand after the terrain. The charge stays with
    /// the world's input (WorldInput); the second game's swing frames stay late (GameScreenLateUw2), as the original
    /// draws the weapon's frames in the panels' redraw (adjust_weapon).
    /// The death test comes after the attack, as display_scr tests the hit points after player_attack.
    /// The first game's Void effects (Void) come after the player's step, as display_scr runs them on level 9 after
    /// duration_check. A drain they deal is noticed by the next frame's death test, as the tick's own damage.
    /// The player's step is last, after the death test, as display_scr runs duration_check (and the second game's paralysis)
    /// after it - the first game's Character and the second game's VitalsUw2. The host's frame moves whole: its clock and
    /// noise (check_physics' delta and make_noise, after the mobiles' walk there too, so the creatures hear the last pass's
    /// noise as there) and the stale status with it; a death the tick itself deals is noticed in the next pass, as in the
    /// original.
    /// The player's noise for the creatures (make_noise) is made in the terrain's stage, after its rule, as move_physics
    /// runs it after parse_effect - before the attack, whose noise is the frame's last word as in the original.
    /// The input actions come last, as input_dispatch handles its event after display_scr and update_screen - the world's
    /// input of both games (WorldInput: clicks, use, look, the compass arrows, the modern keys, camp by key) and the second
    /// game's interface (commands, panels, keys) close the
    /// early tick; what a click does is seen by the creatures in the next pass's walk. The held keys of the movement stay in
    /// the movement (the original polls them in move_physics), the second game's sleep blink where it is.
    /// </summary>
    public static class UWTickOrder
    {
        public static readonly UWTickStage[] Early =
        {
            UWTickStage.NewPlayerPos, UWTickStage.Victory,
            UWTickStage.Doors, UWTickStage.AnimationExpiry,
            UWTickStage.Movement, UWTickStage.MovementTriggers, UWTickStage.WorldViewUw2, UWTickStage.Black,
            UWTickStage.Creatures, UWTickStage.Flights, UWTickStage.RockGather,
            UWTickStage.Terrain, UWTickStage.Weapon, UWTickStage.AttackUw2, UWTickStage.Death,
            UWTickStage.Character, UWTickStage.Void, UWTickStage.VitalsUw2, UWTickStage.WeaponSteps,
            UWTickStage.WorldInput, UWTickStage.GameScreenUw2
        };

        public static readonly UWTickStage[] Late =
        {
            UWTickStage.MovementLate, UWTickStage.LateTriggers, UWTickStage.GameScreenLateUw2
        };

        /// <summary>
        /// A STAGE WITH A RULE OF THE SESSION: its rule runs in every frame of a game that has the stage (IsStageOf), a picture
        /// joined or not; the pictures only follow (Before, After). The attack (Weapon, AttackUw2), the weapon hands' steps
        /// (WeaponSteps, the second game's at GameScreenLateUw2), the first game's weapon in hand (WorldInput) and the second
        /// game's light minimum of the player's tile (WorldViewUw2) are among them. The other stages are the engine's alone (the
        /// input loops, the second game's interface, the late movement's speed) and run only through their pictures.
        /// </summary>
        public static bool HasRule(UWTickStage stage)
        {
            switch (stage)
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
                case UWTickStage.Death:
                case UWTickStage.Character:
                case UWTickStage.Void:
                case UWTickStage.VitalsUw2:
                case UWTickStage.LateTriggers:
                case UWTickStage.Weapon:
                case UWTickStage.WeaponSteps:
                case UWTickStage.WorldInput:
                case UWTickStage.WorldViewUw2:
                case UWTickStage.AttackUw2:
                case UWTickStage.GameScreenLateUw2:
                    return true;

                default:
                    return false;
            }
        }

        /// <summary>
        /// WHICH GAME HAS THE STAGE: the first game's own (its player's step, weapon, Void, glowing rocks,
        /// victory), the second game's own (its vitals, attack, world view and interface); the rest both
        /// games'. Each game's recorded frame order (UWSmokeFrameOrder's FrameOrderUw1 and FrameOrderUw2) is its part of
        /// Early and Late. The player's step has a stage in each game (Character or VitalsUw2), so a game runs only its own.
        /// </summary>
        public static bool IsStageOf(UWGame game, UWTickStage stage)
        {
            switch (stage)
            {
                case UWTickStage.Character:
                case UWTickStage.Weapon:
                case UWTickStage.WeaponSteps:
                case UWTickStage.Void:
                case UWTickStage.RockGather:
                case UWTickStage.Victory:
                    return game == UWGame.Uw1;

                case UWTickStage.VitalsUw2:
                case UWTickStage.AttackUw2:
                case UWTickStage.WorldViewUw2:
                case UWTickStage.GameScreenUw2:
                case UWTickStage.GameScreenLateUw2:
                    return game == UWGame.Uw2;

                default:
                    return true;
            }
        }

        /// <summary>The loop's name as the frame order records it ("Class.Method"); null for a stage without a loop.</summary>
        public static string? NameOf(UWTickStage stage)
        {
            switch (stage)
            {
                case UWTickStage.Character: return "UWCharacter.Update";
                case UWTickStage.WorldInput: return "UWWorldInputLoop.Update";
                case UWTickStage.Movement: return "UWPlayerMovement.Update";
                case UWTickStage.WorldViewUw2: return "UWWorldViewUw2.Update";
                case UWTickStage.VitalsUw2: return "UWVitalsUw2.Update";
                case UWTickStage.AttackUw2: return "UWWorldViewUw2.Waiting";
                case UWTickStage.Creatures: return "UWCritterDriver.Update";
                case UWTickStage.GameScreenUw2: return "UWGameScreenUw2.Update";
                case UWTickStage.Flights: return "UWProjectileFlight.Update";
                case UWTickStage.RockGather: return "UWTouchGather.Update";
                case UWTickStage.AnimationExpiry: return "UWAnimationExpiry.Update";
                case UWTickStage.Terrain: return "UWPlayerTerrain.Update";
                case UWTickStage.Doors: return "UWLevelPicture.Doors";
                case UWTickStage.MovementLate: return "UWPlayerMovement.LateUpdate";
                case UWTickStage.LateTriggers: return "UWMotionHost.LateUpdate";
                case UWTickStage.GameScreenLateUw2: return "UWGameScreenUw2.LateUpdate";
                case UWTickStage.Weapon: return "UWCharacter.Weapon";
                case UWTickStage.WeaponSteps: return "UWCharacter.WeaponSteps";
                default: return null;
            }
        }
    }

    public sealed partial class UWGameSession
    {
        /// <summary>
        /// THE GAME TICK, ITS EARLY PART: the frame's stages of the Updates, in the recorded order,
        /// from one slot after the look (UWUpdateOrder.Tick) - after the clock's feed began the frame (BeginFrame). A stage
        /// with a picture joined marks its name and lets the picture's part run before; a stage of the running game with a
        /// rule runs its step, with or without a picture; the pictures that went on follow after (IUWStagesPort).
        /// </summary>
        public void Tick()
        {
            foreach (UWTickStage stage in UWTickOrder.Early)
                RunStage(stage);
        }

        /// <summary>The game tick's late part: the stages of the LateUpdates, before the presentation's late loops.</summary>
        public void LateTick()
        {
            foreach (UWTickStage stage in UWTickOrder.Late)
                RunStage(stage);
        }

        private void RunStage(UWTickStage stage)
        {
            IUWStagesPort? stages = Ports.Stages;
            bool joined = stages != null && stages.Has(stage);
            bool rule = UWTickOrder.HasRule(stage) && UWTickOrder.IsStageOf(Game.Game, stage);

            if (!joined && !rule)
                return;

            // The frame order records a loop's name, so only a stage with a picture joined marks it.
            string? name = joined ? UWTickOrder.NameOf(stage) : null;

            if (name != null)
                Program.MarkStage(name);

            // The pictures' part before: their own work; whether each follows after is its result, not the rule's gate.
            bool went = stages != null && joined && stages.Before(stage);
            bool result = !rule || RunRule(stage);

            if (went)
                stages?.After(stage, result);
        }

        /// <summary>The movement's step ran this frame (no motion or the second game's blink: not); its triggers' stage
        /// follows only then.</summary>
        private bool _movementRan;

        /// <summary>The stage's rule: the session's step (true for a stage that is the engine's alone).</summary>
        private bool RunRule(UWTickStage stage)
        {
            switch (stage)
            {
                case UWTickStage.Character:
                {
                    // The flasks after the player's step.
                    bool stepped = StepPlayer();

                    StepFlasks();

                    return stepped;
                }

                case UWTickStage.VitalsUw2:
                    return StepVitalsUw2();

                case UWTickStage.NewPlayerPos:
                    return StepNewPlayerPos();

                case UWTickStage.Movement:
                    _movementRan = StepMovement(Movement.Switches, Movement.Input);
                    return _movementRan;

                case UWTickStage.MovementTriggers:
                    if (!_movementRan)
                        return false;

                    _movementRan = false;
                    StepMovementTriggers();
                    return true;

                case UWTickStage.Creatures:
                    StepCreatures();
                    return StepScheduler();

                case UWTickStage.Victory:
                    return StepVictoryAndAct() != UWVictoryOutcome.None;

                case UWTickStage.Void:
                    return StepVoid();

                case UWTickStage.Flights:
                    return StepFlightTouch();

                case UWTickStage.Black:
                    Black.Step(FrameRealSeconds);
                    return true;

                case UWTickStage.RockGather:
                    return StepRockGather();

                case UWTickStage.AnimationExpiry:
                    return StepAnimationExpiry();

                case UWTickStage.Terrain:
                    StepTerrain();
                    StepNoise();
                    return true;

                case UWTickStage.Death:
                    return StepDeath();

                case UWTickStage.Doors:
                    StepDoors();
                    return true;

                case UWTickStage.LateTriggers:
                    StepLateTriggers();
                    return true;

                case UWTickStage.Weapon:
                case UWTickStage.AttackUw2:
                    return Attack.Run();

                case UWTickStage.WeaponSteps:
                    return StepWeaponSteps();

                case UWTickStage.WorldInput:
                    return StepWeaponInHand();

                case UWTickStage.WorldViewUw2:
                    return StepLightMinimumUw2();

                case UWTickStage.GameScreenLateUw2:
                    // The flasks before the hand's step.
                    StepFlasks();

                    return StepWeaponUw2();

                default:
                    return true;
            }
        }
    }
}
