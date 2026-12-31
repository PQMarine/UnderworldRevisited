#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE INPUT THE MOVEMENT'S STEP ASKS FOR: the player's keys, pointer and pad turned into the original's frame command.
    /// The scene supplies it.
    /// </summary>
    public interface IUWMovementInput
    {
        /// <summary>The easy movement's modifier and keys; a held one may step at once (UWGameSession.EasyMove). True when
        /// the modifier claims the walk keys this frame.</summary>
        bool ReadEasyMovement();

        /// <summary>The frame's command into the motion (MotionCommand, Walk, TurnInput, FreeOffset) and a jump press into
        /// the stepper, which keeps it until a step takes it.</summary>
        void BuildCommand(UWPlayerMotion motion, bool easyHeld, UWMotionStepper stepper);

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
    /// THE PLAYER'S MOVEMENT IN THE SESSION (the rule half of what UWPlayerMovement runs in its Update): the frame's ticks into
    /// the stepper, the motion's switches, the character's values the motion reads (the abilities, Acrobat and Swimming, the
    /// level, the load), the command the input builds, the steps with their results - the fall damage, held while the step's
    /// move triggers wait, and the landing's sound - then the triggers themselves and the held damage, and the easy movement's
    /// step with what it gives the world. The state before the last step is kept for the picture, which draws the body between
    /// the two. Each step measures the player's Momentum from the core's place.
    ///
    /// WHAT STAYS UNITY'S (UWPlayerMovement): the input (IUWMovementInput), the transform's read-back (anyone else moved it) and
    /// its write from the motion, and the picture's measured speed for the head bob and the weapon's jitter (UWPlayerFootsteps).
    /// </summary>
    public sealed class UWSessionMovement : IUWMotionStepTarget
    {
        /// <summary>The frame's motion switches and the input that builds its command, set by the engine's part of the
        /// movement's stage before the game tick runs the step.</summary>
        public UWMovementSwitches Switches;

        public IUWMovementInput? Input;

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
        public event Action<int, int>? LandingSound;

        /// <summary>
        /// THE PLAYER'S MOMENTUM, the speed make_noise and the quietness read (the original's PN.speed), in its units, 0 to
        /// UWFootstepRules.FullMomentum: the DISTANCE REALLY TRAVELLED by the motion core's place in the last motion step over
        /// that step's ticks. Turning on the spot and walking head-on into a wall move nothing and make no momentum. The velocity
        /// is 1/65536 tile per PIT tick and the place 256 fine units a tile, so the speed is the fine distance * 256 over the
        /// ticks (UWMotionCore: v * dt >> 13 eighth-steps of 32 fine units) - whole numbers only, see MeasureStep.
        /// </summary>
        public int Momentum { get; private set; }

        /// <summary>Momentum against the full run, 0 to 1 (the quietness's MovementFraction).</summary>
        public float MomentumFraction => Momentum / (float)UWFootstepRules.FullMomentum;

        /// <summary>The motion the state before the last step belongs to; another one starts it afresh.</summary>
        private UWPlayerMotion? _prevOf;

        private int _lastAbilities = -1;

        /// <summary>Fall damage held while the step's move triggers wait (see RunFrame).</summary>
        private int _heldFallDamage;

        private readonly UWGameSession _session;

        /// <summary>The player's movement of one game session (UWGameSession.Movement).</summary>
        public UWSessionMovement(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The state before the last step onto the current one: after a placement, a teleport, an easy step.</summary>
        public void Snap(UWPlayerMotion? motion)
        {
            if (motion == null)
                return;

            PrevFineX = motion.FineX;
            PrevFineY = motion.FineY;
            PrevFineZ = motion.FineZ;
            PrevYaw = motion.CameraYaw;
            _prevOf = motion;
        }

        /// <summary>The look's turn goes onto both states at once (UWPlayerMovement.TurnBy): the mouse does not wait for a step.</summary>
        public void TurnPrev(int turn)
        {
            PrevYaw = (PrevYaw + turn) & 0xFFFF;
        }

        /// <summary>A heading set from outside (a placement's): the state before the last step takes it too.</summary>
        public void SetPrevYaw(int yaw)
        {
            PrevYaw = yaw & 0xFFFF;
        }

        /// <summary>No world, or the second game's blink holds the player: no walk, no pending jump.</summary>
        public void StandStill(IUWMovementInput? input)
        {
            input?.EndWalk();
            Stepper.DropPendingJump();
            Momentum = 0;
        }

        /// <summary>
        /// ONE FRAME OF THE MOVEMENT up to the steps. Returns false when nothing ran: no motion (no world), or the second
        /// game's teleport blink holds the player where the trigger stopped him (UW2 level 3, the pit at 50/27: the original's
        /// new_player_pos fades out, moves him and fades in with no physics frame between).
        /// </summary>
        public bool Step(in UWMovementSwitches switches, IUWMovementInput? input)
        {
            UWPlayerMotion? motion = _session.PlayerState.Motion;
            if (motion == null || (_session.Game.Facts.Motion.BlinkHoldsMovement && _session.Black.IsBlinking))
            {
                StandStill(input);

                return false;
            }

            if (_prevOf != motion)
                Snap(motion);

            bool smooth = switches.Smooth;
            int step = UWMotionStepper.StepTicks(smooth, switches.SmoothStepTicks, switches.OriginalFrameTicks);
            bool modern = smooth && switches.Modern;

            StepTicks = step;

            // LEAVING MODERN: the round body may stand where the original's square box reaches into
            // rock - a diagonal, a rock corner, a solid thing - and the core would stick there. The nearest place the
            // original accepts first (UWPlayerMotion.OriginalSpot, usually an eighth or two away).
            if (motion.Modern && !modern && motion.MoveToOriginalSpot())
            {
                UWLog.Info("[Motion] Leaving Modern: moved to the nearest place the original accepts.");
                Snap(motion);
            }

            motion.Precise = smooth;
            motion.FineTicks = smooth;
            motion.Modern = modern;
            motion.RampFrameTicks = modern ? switches.ModernRampTicks : switches.SmoothRampTicks;
            motion.ImpactRampFrameTicks = switches.OriginalFrameTicks;

            // A long frame does not become a long step: as the original caps its frame at 0x40 ticks, at most that many are
            // simulated and the rest is dropped. The frame's game time in fine ticks from the session's clock (none while
            // the game is held or a conversation is open).
            Stepper.AddFineTicks(_session.Clock.FrameFineTicks, step);

            // The second game's paralysis stops the input as a window does: do_player_input gives no speed, gravity runs.
            bool blocked = switches.InputBlocked || IsParalysed();

            // While a window holds the controls the character stands still - gravity still runs, the frames go on without
            // a command - and a cursor walk ends, so its pointer clamp does not outlive a conversation an NPC started while the left
            // button was down.
            if (blocked)
                StandStill(input);

            SyncFromPlayer(motion);

            bool easy = !blocked && input != null && input.ReadEasyMovement();

            motion.MotionCommand = UWPlayerMotion.Command.None;
            motion.Walk = 0;
            motion.TurnInput = 0;
            motion.FreeOffset = 0;

            // The jump has the right of way over the easy movement: shift is both the easy movement's key and the standing
            // jump's (shift J), and with shift down the walk's keys stay with the easy steps.
            if (!blocked && input != null)
                input.BuildCommand(motion, easy, Stepper);

            // THE STEPS: Smooth one frame with the time this frame took, Original whole steps of its frame length, the
            // pending jump in place of the walk for one frame.
            Stepper.Run(smooth, step, motion.MotionCommand, this);

            if (smooth)
                Snap(motion);

            return true;
        }

        /// <summary>The second game's paralysis (the record's; IUWPlayerVariant.IsParalysed): no input, no easy step.</summary>
        public bool IsParalysed()
        {
            return _session.Game.Player.IsParalysed(_session.PlayerState.Record);
        }

        /// <summary>
        /// The player's values the frame reads: the motion abilities of the status (a change re-applies the state, as
        /// UWPlayerMotion.ReapplyState says), Acrobat for the fall and Swimming, the level for the second game's falls, the load for the
        /// motion weight - the second game's skills and load from its record, as the original reads them there.
        /// </summary>
        private void SyncFromPlayer(UWPlayerMotion motion)
        {
            UWSessionPlayer player = _session.PlayerState;
            int abilities = player.Status != null ? player.Status.MotionAbilities : 0;

            motion.Abilities = abilities;

            if (abilities != _lastAbilities)
            {
                if (_lastAbilities >= 0)
                    motion.ReapplyState();

                _lastAbilities = abilities;
            }

            UWPlayerVitals? vitals = player.Vitals;

            if (vitals != null)
            {
                motion.AcrobatSkill = vitals.Skills.GetSkill(UWSkill.Acrobat);
                motion.SwimmingSkill = vitals.Skills.GetSkill(UWSkill.Swimming);
            }

            if (_session.World.LevelIndex >= 0)
                motion.LevelNumber = _session.World.LevelIndex + 1;

            IUWWorld? world = _session.World.LevelWorld;
            DataImport? data = world != null ? world.Data : null;
            UWInventoryModel? inventory = player.Inventory;

            if (data == null || inventory == null)
                return;

            if (player.Record.File != null)
            {
                motion.MaxWeight = player.Record.File.MaxWeight;
                motion.CarriedWeight = Math.Max(0, inventory.GetCarriedTenthStones());
            }
        }

        /// <summary>Original, before each whole step: the state the picture is drawn from.</summary>
        void IUWMotionStepTarget.BeforeStep()
        {
            Snap(_session.PlayerState.Motion);
        }

        /// <summary>One frame of the motion under the stepper's command (the held walk, or the pending jump in its place),
        /// its result acted on; the held command stands again afterwards.</summary>
        void IUWMotionStepTarget.RunFrame(int dt, UWPlayerMotion.Command command)
        {
            UWPlayerMotion? motion = _session.PlayerState.Motion;

            if (motion == null)
                return;

            UWPlayerMotion.Command held = motion.MotionCommand;

            motion.MotionCommand = command;

            int fromX = SubFineX(motion);
            int fromY = SubFineY(motion);

            if (motion.Frame(dt))
                FrameResultOf(motion);

            motion.MotionCommand = held;
            MeasureStep(motion, fromX, fromY, dt);
        }

        /// <summary>The step's momentum (Momentum) in whole numbers, as the core counts: the horizontal distance in 1/256 of a
        /// fine unit (the place with its carried fraction) is the speed times the step's PIT ticks, so the speed is that
        /// distance over the ticks - Smooth's dt is in fine ticks (FineTicksPerTick to the tick), so there it is the distance
        /// * FineTicksPerTick over dt. Rounded to the nearest, at most the full run. Public for a check that runs the motion's
        /// frames itself.</summary>
        public void MeasureStep(UWPlayerMotion motion, int fromX, int fromY, int dt)
        {
            if (dt <= 0)
                return;

            long x = SubFine(motion.Params.X, motion.Params.XFrac) - fromX;
            long y = SubFine(motion.Params.Y, motion.Params.YFrac) - fromY;
            long distance = Root((x * x) + (y * y));
            long numerator = motion.FineTicks ? distance * UWMotionParams.FineTicksPerTick : distance;
            long speed = ((2 * numerator) + dt) / (2L * dt);

            Momentum = (int)Math.Min(UWFootstepRules.FullMomentum, speed);
        }

        /// <summary>The motion's place in 1/256 of a fine unit, for MeasureStep's start.</summary>
        public static int SubFineX(UWPlayerMotion motion) => SubFine(motion.Params.X, motion.Params.XFrac);

        public static int SubFineY(UWPlayerMotion motion) => SubFine(motion.Params.Y, motion.Params.YFrac);

        private static int SubFine(int fine, int frac) => (fine << 8) + (frac & 0xFF);

        /// <summary>The square root rounded down (Newton in whole numbers).</summary>
        private static long Root(long value)
        {
            if (value <= 0)
                return 0;

            long root = value;
            long next = (root + 1) >> 1;

            while (next < root)
            {
                root = next;
                next = (root + (value / root)) >> 1;
            }

            return root;
        }

        /// <summary>
        /// What the frame's result asks of the game: the fall damage (the impact block of ApplyPlayerMotion, the value after
        /// the Acrobat check above three) and the landing sound at value * 4 - 60, the splash over water. A FALL ONTO A
        /// TELEPORT HURTS NOT: the original's fall touches the trigger on its way down, the teleport answers 0x10 and no
        /// impact is left - ours fires the player's move triggers after the frame, so a step that queued one holds its fall
        /// damage until they have fired (StepTriggers).
        /// </summary>
        private void FrameResultOf(UWPlayerMotion motion)
        {
            UWPlayerMotion.FrameResult result = motion.Last;
            UWMobileWorld? flights = _session.World.Motion != null ? _session.World.Motion.Mobile : null;

            if (result.FallDamage > 0 && flights != null && flights.HasPendingPlayerTriggers)
                _heldFallDamage += result.FallDamage;
            else if (result.FallDamage > 0)
                DealFallDamage(result.FallDamage);

            // Landing in water SPLASHES instead of thudding (effect 5, as a thrown thing): walking into water is silent, the
            // landing block of ApplyPlayerMotion_seg008_90D is the only thing that sounds after a fall. Lava lands as ground.
            if (result.LandingSound)
            {
                bool lava = motion.Params.Contact == UWMotionTables.ContactLava;
                bool liquid = motion.IsInWater || lava;

                LandingSound?.Invoke(liquid && !lava ? UWSoundEffectId.Splash : UWSoundEffectId.Landing,
                    UWImpactRules.GetVolume(result.ImpactValue));
            }
        }

        /// <summary>The fall and the wall hit through the world's player body, both games.</summary>
        private void DealFallDamage(int damage)
        {
            IUWWorld? world = _session.World.LevelWorld;

            if (world != null)
                world.Blows.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Fall(damage)));
        }

        /// <summary>
        /// THE MOVE TRIGGERS THE STEPS MET, fired after the frame (and after the picture took the motion's place, so that a
        /// teleport is not overwritten by the step), each once unless it fired in the same clock unit - the second game's on
        /// its own rules, whose teleport is carried out after the blink. Then the held fall damage: dropped when the
        /// triggers teleported, dealt otherwise.
        /// </summary>
        public void StepTriggers()
        {
            int teleportsBefore = _session.Travel.Count;
            UWMobileWorld? flights = _session.World.Motion != null ? _session.World.Motion.Mobile : null;

            if (flights != null && flights.HasPendingPlayerTriggers)
            {
                IUWLateTriggerHost? triggers = _session.World.Traps.LateTriggers;

                if (triggers != null)
                {
                    IUWTrapVariant traps = _session.Game.Traps;

                    // A host of its own for each trigger, as each firing had.
                    flights.FirePlayerTriggers(trigger =>
                    {
                        IUWTrapHost? trap = triggers.PlayerMoves();

                        if (trap == null)
                            return;

                        traps.FireMoveTrigger(_session, trigger, trap);
                    });
                }
            }

            if (_heldFallDamage <= 0)
                return;

            int held = _heldFallDamage;

            _heldFallDamage = 0;

            if (_session.Travel.Count == teleportsBefore)
                DealFallDamage(held);
            else
                UWLog.Info("[Motion] A fall onto a teleport: no fall damage (" + held + "), as do_zbounce stops on the trigger.");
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
        public bool EasyMove(int command, bool inputBlocked)
        {
            UWPlayerMotion? motion = _session.PlayerState.Motion;

            if (inputBlocked || IsParalysed())
                return false;

            if (motion == null || !motion.MayEasyMove)
                return false;

            if (UWEasyMovement.IsTurn(command))
            {
                motion.CameraYaw = UWEasyMovement.Turn(motion.CameraYaw, command) & 0xFFFF;
                motion.MotionYaw = motion.CameraYaw;
                Snap(motion);
                motion.EndEasyTurn();
            }
            else
            {
                if (UWEasyMovement.GetStepDistance(command) <= 0)
                    return false;

                if (!motion.EasyStep(command, motion.CameraYaw))
                    return false;

                Snap(motion);
            }

            ReportEasyStep();

            return true;
        }

        private void ReportEasyStep()
        {
            _session.Schedule.AddEasyStep();

            _session.PlayerState.Vitals?.ReportEasyMovementStep();

            // make_noise with easy: the step's footstep at once (UWPlayerNoiseRules; both games in the core, the
            // first game's was UWPlayerFootsteps.EasyStep).
            _session.EasyStepNoise();

            if (!_session.Program.ClockHolds.IsTalking)
                _session.StepCreaturesFixed();
        }
    }
}
