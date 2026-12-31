using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE MOTION SWEEP (the test bench of the player's movers):
    /// many runs of the player's motion on the REAL levels, the way the game runs it - from random
    /// starts on open floor, with random headings and commands, in small steps at the frame
    /// lengths of 30, 60 and 144 frames a second - and each run compared between the movers. Synthetic
    /// layouts in whole frames are not enough to judge a modern feel; this is what a new mover has to pass.
    ///
    /// The movers: the original core in its Original mode (whole steps of 8 ticks, the default
    /// frame length) and in its Smooth mode (the precision mode, one step per rendered frame);
    /// the character motor joins them. A run is STUCK when the body moved less than a 32nd of a
    /// tile in its two seconds, INSIDE when it ends in rock (a solid tile, the closed half of a
    /// diagonal, a floor more than a level above its feet). Each run's start is printed so a case
    /// can be replayed.
    ///
    /// The self-check runs a short sweep (RegularRuns a level) and asserts what must hold of the
    /// original core; --sweep n runs n a level and prints the report.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The runs per level of the regular self-check.</summary>
        private const int RegularRuns = 12;

        /// <summary>One run's length: two seconds of PIT ticks.</summary>
        private const int SweepRunTicks = 512;

        /// <summary>The frame rates a run is played at.</summary>
        private static readonly int[] s_sweepFrameRates = { 30, 60, 144 };

        /// <summary>The motor's restarts from a run's end at a wall: how many, how long (a quarter
        /// second), at which frame rates - down to the smallest steps.</summary>
        private const int SweepRestarts = 8;

        private const int SweepRestartTicks = 64;

        /// <summary>The straight approaches to each move trigger in the trigger pass (one in the
        /// regular self-check).</summary>
        private const int TriggerApproaches = 12;

        private static readonly int[] s_sweepRestartRates = { 30, 60, 144, 240, 500 };

        /// <summary>Less than this many fine units (1/256 tile) moved is stuck.</summary>
        private const int SweepStuckFine = 8;

        /// <summary>The commands a run holds: the walk, and the modern scheme's free walk at an offset
        /// from the view (back, the sides, the diagonals).</summary>
        private static readonly int[] s_sweepFreeOffsets = { -1, 0x8000, 0x4000, 0xC000, 0x2000, 0xE000 };

        /// <summary>Where a run starts and how it is driven.</summary>
        private struct SweepStart
        {
            public int Level;

            public int TileX;

            public int TileY;

            public int FineX;

            public int FineY;

            public int Heading;

            /// <summary>-1 the walk forward, else the free walk's offset.</summary>
            public int FreeOffset;

            public int FrameRate;

            public int Seed;

            /// <summary>The walk value held (WalkRun the run, less a creep that holds at ledges).</summary>
            public int Walk;

            /// <summary>The tick of the run at which the mover jumps (-1: none).</summary>
            public int JumpTick;

            public override string ToString()
            {
                return "L" + Level + " " + TileX + "/" + TileY + " fine " + FineX + "/" + FineY + " heading " + Heading.ToString("X4")
                    + (FreeOffset < 0 ? " walk" : " free " + FreeOffset.ToString("X4")) + " " + FrameRate + "fps"
                    + (Walk != UWPlayerMotion.WalkRun ? " creep " + Walk : string.Empty) + (JumpTick >= 0 ? " jump at " + JumpTick : string.Empty);
            }
        }

        /// <summary>Where a run ended.</summary>
        private struct SweepEnd
        {
            public int X;

            public int Y;

            public int Z;

            /// <summary>The farthest it got from the start, in fine units.</summary>
            public int Moved;

            public bool Inside;

            public int Triggers;

            /// <summary>The move triggers met, by master-list index.</summary>
            public List<int> TriggerList;
        }

        /// <summary>A mover under test: placed, then driven frame by frame.</summary>
        private abstract class SweepMover
        {
            public abstract string Name { get; }

            public abstract void Place(LevelMotionWorld world, DataImport data, SweepStart start);

            /// <summary>One rendered frame of fineDt (1/256 tick) under the run's command.</summary>
            public abstract void Frame(int fineDt);

            public abstract int X { get; }

            public abstract int Y { get; }

            public abstract int Z { get; }
        }

        /// <summary>The original core, Original (whole steps of 8 ticks, the time between carried
        /// over) or Smooth (the precision mode, one step a frame) - as UWPlayerMovement drives it.</summary>
        private sealed class CoreSweepMover : SweepMover
        {
            private readonly bool _smooth;

            private UWPlayerMotion _motion;

            private int _freeOffset;

            private int _carried;

            private int _walk;

            private int _jumpTick;

            private long _elapsed;

            public CoreSweepMover(bool smooth)
            {
                _smooth = smooth;
            }

            public override string Name => _smooth ? "Smooth" : "Original";

            public override void Place(LevelMotionWorld world, DataImport data, SweepStart start)
            {
                _motion = new UWPlayerMotion(world, data.GameData.CommonObjectProperties);
                _motion.PlaceInTile(start.TileX, start.TileY);
                _motion.PlaceAt((start.TileX << 8) + start.FineX, (start.TileY << 8) + start.FineY, _motion.Params.Z, start.Heading);
                _motion.Precise = _smooth;
                _motion.FineTicks = _smooth;
                _motion.RampFrameTicks = 8;
                _freeOffset = start.FreeOffset;
                _carried = 0;
                _walk = start.Walk;
                _jumpTick = start.JumpTick;
                _elapsed = 0;
            }

            public override void Frame(int fineDt)
            {
                if (_smooth)
                {
                    ApplyCommand();
                    _motion.Frame(Math.Min(fineDt, UWPlayerMotion.MaxFrameTicks * UWMotionParams.FineTicksPerTick));
                    _elapsed += fineDt;

                    return;
                }

                _carried += fineDt;

                while (_carried >= 8 * UWMotionParams.FineTicksPerTick)
                {
                    _carried -= 8 * UWMotionParams.FineTicksPerTick;
                    ApplyCommand();
                    _motion.Frame(8);
                    _elapsed += 8 * UWMotionParams.FineTicksPerTick;
                }
            }

            private void ApplyCommand()
            {
                _motion.Walk = _walk;

                // The jump once its tick has come (the command reads it only on the ground).
                if (_jumpTick >= 0 && _elapsed >= (long)_jumpTick * UWMotionParams.FineTicksPerTick)
                {
                    _motion.MotionCommand = UWPlayerMotion.Command.Jump;
                    _jumpTick = -1;

                    return;
                }

                if (_freeOffset < 0)
                    _motion.MotionCommand = UWPlayerMotion.Command.Walk;
                else
                {
                    _motion.MotionCommand = UWPlayerMotion.Command.Free;
                    _motion.FreeOffset = _freeOffset;
                }
            }

            public override int X => _motion.Params.X;

            public override int Y => _motion.Params.Y;

            public override int Z => _motion.Params.Z;
        }

        /// <summary>The character motor: the run's command as a velocity at once - forward the
        /// walk's speed, back and to the sides three quarters of it (decision 1), a free direction
        /// between them by its angle - moved by collide and slide each rendered frame.</summary>
        private sealed class MotorSweepMover : SweepMover
        {
            private UWCharacterMotor _motor;

            private double _vx;

            private double _vy;

            private int _frame;

            private int _forward;

            private int _forwardSpeed;

            private double _speed;

            private int _jumpTick;

            private long _elapsed;

            private double _takeOff;

            /// <summary>The frames in which the feet rose more than a step on the ground without a jump,
            /// the landings higher than the jump's arc and a step reach, the frames with the head above
            /// the ceiling: the run reached what the original cannot ("beyond").</summary>
            public int Climbs;

            public int HighLandings;

            public int Ceilings;

            /// <summary>The frames in which a body holding at ledges left the ground without a jump.</summary>
            public int SlowFalls;

            /// <summary>The run met a wall or an object: its path is not the straight line.</summary>
            public bool EverTouched;

            /// <summary>The run's direction of motion (a unit vector).</summary>
            public double DirX;

            public double DirY;

            /// <summary>The frames of the run in which the motor halted though neither a wall met head-on
            /// nor a corner held it, and the first of them (-1: none).</summary>
            public int FalseHalts;

            public int FirstHalt;

            public override string Name => "Modern";

            public UWCharacterMotor Motor => _motor;

            public override void Place(LevelMotionWorld world, DataImport data, SweepStart start)
            {
                UWPlayerMotion shared = new UWPlayerMotion(world, data.GameData.CommonObjectProperties);

                _forwardSpeed = shared.ForwardSpeed;
                _forward = (short)((short)((UWPlayerMotion.WalkRun >> 2) * shared.ForwardSpeed) / 32);
                _motor = new UWCharacterMotor(world, data.GameData.CommonObjectProperties);
                _motor.PlaceOnFloor(start.TileX + (start.FineX / 256.0), start.TileY + (start.FineY / 256.0));
                Aim(start.Heading, start.FreeOffset, start.Walk, start.JumpTick);
            }

            /// <summary>A new command where the body stands: the heading, the free walk's offset (-1
            /// the walk), the walk value and the jump's tick (-1 none); the counts start anew.</summary>
            public void Aim(int heading, int freeOffset, int walk, int jumpTick)
            {
                int angle = freeOffset < 0 ? 0 : Math.Abs((int)(short)(freeOffset & 0xFFFF));
                double yaw = ((heading + Math.Max(0, freeOffset)) & 0xFFFF) * (Math.PI * 2.0 / 65536.0);

                _speed = _forward * ((double)walk / UWPlayerMotion.WalkRun) * (1.0 - (0.25 * Math.Min(angle, 0x4000) / 0x4000));

                // 1/65536 tile a tick, as the core's speed; x east by the sine, y north by the cosine.
                _vx = Math.Sin(yaw) * _speed / 65536.0;
                _vy = Math.Cos(yaw) * _speed / 65536.0;
                _jumpTick = jumpTick;
                _elapsed = 0;
                _frame = 0;
                FalseHalts = 0;
                FirstHalt = -1;
                Climbs = 0;
                HighLandings = 0;
                Ceilings = 0;
                SlowFalls = 0;
                EverTouched = false;
                DirX = Math.Sin(yaw);
                DirY = Math.Cos(yaw);
            }

            /// <summary>The highest a jump from the ground can lift the feet: the arc's apex (Vz squared
            /// over twice the gravity, in 256ths) and a step.</summary>
            private double JumpReach()
            {
                double vz = UWPlayerMotion.JumpSpeed - UWPlayerMotion.JumpEulerOffset;

                return (vz * vz / (2.0 * -UWPlayerMotion.JumpGravity * 256.0)) + (_motor.Step * 8);
            }

            public override void Frame(int fineDt)
            {
                double ticks = Math.Min(fineDt, UWPlayerMotion.MaxFrameTicks * UWMotionParams.FineTicksPerTick) / (double)UWMotionParams.FineTicksPerTick;

                double x0 = _motor.X;
                double y0 = _motor.Y;
                double z0 = _motor.Zf;
                bool grounded = _motor.Grounded;
                bool jumped = false;

                // On the ground the command sets the velocity at once and the ledge rule
                // the hold (the player's callback: below three tenths of the forward speed); the jump
                // as UWPlayerMotion.TakeOff in the precision mode.
                if (grounded)
                {
                    _motor.Vx = _vx;
                    _motor.Vy = _vy;
                    _motor.HoldAtLedges = _speed * 10.0 < _forwardSpeed * 3.0;

                    if (_jumpTick >= 0 && _elapsed >= (long)_jumpTick * UWMotionParams.FineTicksPerTick)
                    {
                        double vz = UWPlayerMotion.JumpSpeed;

                        if (_motor.Z > 0x280)
                        {
                            vz = (short)(vz * 5) / 6;

                            if (_motor.Z > 0x2C0)
                                vz = (short)((int)vz << 1) / 3;
                        }

                        _motor.Jump(vz - UWPlayerMotion.JumpEulerOffset, UWPlayerMotion.JumpGravity);
                        _takeOff = _motor.Zf;
                        _jumpTick = -1;
                        jumped = true;
                    }
                }

                double dx = _motor.Vx * ticks;
                double dy = _motor.Vy * ticks;

                _motor.Advance(ticks);
                _elapsed += fineDt;
                EverTouched |= _motor.Touched;

                if (grounded && !jumped && _motor.Grounded && _motor.Zf - z0 > (_motor.Step * 8) + 1.0e-6)
                    Climbs++;

                if (grounded && !jumped && !_motor.Grounded && _motor.HoldAtLedges)
                    SlowFalls++;

                if (!grounded && _motor.Grounded && _motor.Zf - _takeOff > JumpReach() + 1.0e-6)
                    HighLandings++;

                if (_motor.Grounded)
                    _takeOff = _motor.Zf;

                if (!_motor.Grounded && _motor.Zf > z0 + 1.0e-6 && _motor.Zf + (_motor.Height * 8) > (UWCharacterMotor.CeilingZ * 8) + 1.0e-6)
                    Ceilings++;

                double want = Math.Sqrt((dx * dx) + (dy * dy));
                double got = Math.Sqrt(((_motor.X - x0) * (_motor.X - x0)) + ((_motor.Y - y0) * (_motor.Y - y0)));

                if (grounded && want > 0.0 && got < want * 0.01 && !_motor.StepHeld && !Held(dx / want, dy / want))
                {
                    FalseHalts++;

                    if (FirstHalt < 0)
                        FirstHalt = _frame;
                }

                _frame++;
            }

            /// <summary>Whether the walls met hold the direction (dx, dy): no direction leaving every
            /// one of them alone keeps more than a 50th of the motion - a wall met head-on, a corner,
            /// a wedge the slide runs into. In the plane the best such direction is the motion itself
            /// or runs along one of the walls, so those are the candidates.</summary>
            private bool Held(double dx, double dy)
            {
                List<double> contacts = _motor.Contacts;

                if (Free(dx, dy, dx, dy))
                    return false;

                for (int i = 0; i < contacts.Count; i += 2)
                {
                    double tx = -contacts[i + 1];
                    double ty = contacts[i];

                    if (Free(tx, ty, dx, dy) || Free(-tx, -ty, dx, dy))
                        return false;
                }

                return true;
            }

            /// <summary>Whether the unit direction (ux, uy) runs into none of the walls met and keeps
            /// more than a 50th of the motion (dx, dy).</summary>
            private bool Free(double ux, double uy, double dx, double dy)
            {
                List<double> contacts = _motor.Contacts;

                if ((ux * dx) + (uy * dy) <= 0.02)
                    return false;

                for (int at = 0; at < contacts.Count; at += 2)
                {
                    if ((ux * contacts[at]) + (uy * contacts[at + 1]) < -1.0e-6)
                        return false;
                }

                return true;
            }

            public override int X => (int)Math.Floor(_motor.X * 256.0);

            public override int Y => (int)Math.Floor(_motor.Y * 256.0);

            public override int Z => _motor.Z;
        }

        private void CheckMotionSweep(CheckContext context)
        {
            Check.Group("Motion sweep on the real levels (the motor plan's test bench, M0)");

            DataImport data = context.Data;

            if (data == null || data.Session.World.Levels == null || data.Session.World.Levels.Count == 0)
            {
                Check.Pass("motion sweep", "skipped - no levels");

                return;
            }

            int runs = context.SweepRuns > 0 ? context.SweepRuns : RegularRuns;
            MotorSweepMover motor = new MotorSweepMover();
            SweepMover[] movers = { new CoreSweepMover(false), new CoreSweepMover(true), motor };
            Dictionary<string, int> stuck = new Dictionary<string, int>();
            Dictionary<string, int> inside = new Dictionary<string, int>();
            Dictionary<string, long> moved = new Dictionary<string, long>();
            Dictionary<string, int> triggers = new Dictionary<string, int>();
            List<string> examples = new List<string>();
            List<string> motorExamples = new List<string>();
            int total = 0;
            int compared = 0;
            int motorStuck = 0;
            int motorOverlap = 0;
            int motorHalts = 0;
            int restarts = 0;
            int motorBeyond = 0;
            int triggerRuns = 0;
            int triggerMismatches = 0;
            int triggersCompared = 0;
            int motorJumpsLanded = 0;
            double worstClearance = double.MaxValue;

            foreach (SweepMover mover in movers)
            {
                stuck[mover.Name] = 0;
                inside[mover.Name] = 0;
                moved[mover.Name] = 0;
                triggers[mover.Name] = 0;
            }

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count && levelIndex < 9; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];
                List<int> open = SweepOpenTiles(level);

                if (open.Count == 0)
                    continue;

                LevelMotionWorld world = new LevelMotionWorld(_context, level, data.GameData.Terrain, 1);
                Dictionary<int, int> tileOf = SweepObjectTiles(level);
                UWOriginalRandom random = new UWOriginalRandom(7919 + levelIndex);
                UWOriginalRandom restartRandom = new UWOriginalRandom(104729 + levelIndex);
                UWOriginalRandom variantRandom = new UWOriginalRandom(15485863 + levelIndex);
                UWOriginalRandom startRandom = new UWOriginalRandom(32452843 + levelIndex);

                for (int run = 0; run < runs; run++)
                {
                    int tile = open[random.Next() % open.Count];
                    SweepStart start = new SweepStart
                    {
                        Level = levelIndex + 1,
                        TileX = tile & 0x3F,
                        TileY = tile >> 6,
                        // Inside the tile by more than the player's box (radius 2 eighths), so the
                        // start does not overlap a neighbour's wall.
                        FineX = 64 + (random.Next() % 129),
                        FineY = 64 + (random.Next() % 129),
                        Heading = (random.Next() * 2) & 0xFFFF,
                        FreeOffset = s_sweepFreeOffsets[random.Next() % s_sweepFreeOffsets.Length],
                        FrameRate = s_sweepFrameRates[random.Next() % s_sweepFrameRates.Length],
                        Seed = random.Next(),
                        Walk = variantRandom.Next() % 6 == 0 ? UWPlayerMotion.WalkRun / 4 : UWPlayerMotion.WalkRun,
                        JumpTick = variantRandom.Next() % 3 == 0 ? variantRandom.Next() % (SweepRunTicks / 2) : -1
                    };

                    // Not inside an object (a doorway's closed door, a barrel): the game never puts
                    // the player there, so such a start is drawn again elsewhere.
                    for (int attempt = 0; attempt < 20 && SweepStartInObject(world, data, start); attempt++)
                    {
                        tile = open[startRandom.Next() % open.Count];
                        start.TileX = tile & 0x3F;
                        start.TileY = tile >> 6;
                        start.FineX = 64 + (startRandom.Next() % 129);
                        start.FineY = 64 + (startRandom.Next() % 129);
                    }

                    SweepEnd[] ends = new SweepEnd[movers.Length];

                    double clearance = 0.0;

                    for (int moverIndex = 0; moverIndex < movers.Length; moverIndex++)
                    {
                        ends[moverIndex] = SweepRun(movers[moverIndex], world, data, start);

                        if (movers[moverIndex] == motor)
                        {
                            clearance = motor.Motor.Clearance();

                            if (motor.FalseHalts > 0)
                            {
                                motorHalts++;

                                if (motorExamples.Count < 40)
                                    motorExamples.Add("halt    Modern " + motor.FalseHalts + " frames from frame " + motor.FirstHalt + "  " + start);
                            }

                            if (motor.Climbs + motor.HighLandings + motor.Ceilings + motor.SlowFalls > 0)
                            {
                                motorBeyond++;

                                if (motorExamples.Count < 40)
                                    motorExamples.Add("beyond  Modern climbs " + motor.Climbs + ", high landings " + motor.HighLandings + ", ceilings " + motor.Ceilings + ", slow falls " + motor.SlowFalls + "  " + start);
                            }

                            if (motor.Motor.Grounded)
                                motorJumpsLanded += start.JumpTick >= 0 ? 1 : 0;

                            // THE RESTARTS: from where the run ended - mostly at a wall - the motor
                            // sets off again in new directions, at frame rates up to the smallest
                            // steps, as a player turning at a wall and walking on.
                            if (motor.Motor.Touched && motor.Motor.Grounded)
                            {
                                double endX = motor.Motor.X;
                                double endY = motor.Motor.Y;
                                double endZ = motor.Motor.Zf;

                                for (int again = 0; again < SweepRestarts; again++)
                                {
                                    int heading = (restartRandom.Next() * 2) & 0xFFFF;
                                    int offset = s_sweepFreeOffsets[restartRandom.Next() % s_sweepFreeOffsets.Length];
                                    int rate = s_sweepRestartRates[restartRandom.Next() % s_sweepRestartRates.Length];
                                    int dt = (UWMotionParams.FineTicksPerTick * 256) / rate;

                                    motor.Motor.Place(endX, endY, endZ);
                                    motor.Aim(heading, offset, UWPlayerMotion.WalkRun, -1);
                                    restarts++;

                                    for (int time = 0; time < SweepRestartTicks * UWMotionParams.FineTicksPerTick; time += dt)
                                        motor.Frame(dt);

                                    if (motor.FalseHalts > 0)
                                    {
                                        motorHalts++;

                                        if (motorExamples.Count < 40)
                                            motorExamples.Add("halt    Modern restart at " + endX.ToString("0.00000", System.Globalization.CultureInfo.InvariantCulture) + "/" + endY.ToString("0.00000", System.Globalization.CultureInfo.InvariantCulture)
                                                + " heading " + heading.ToString("X4") + (offset < 0 ? " walk" : " free " + offset.ToString("X4")) + " " + rate + "fps, "
                                                + motor.FalseHalts + " frames from frame " + motor.FirstHalt + "  after " + start);
                                    }

                                    if (motor.Motor.Clearance() < -1.0 / 256.0)
                                    {
                                        motorOverlap++;

                                        if (motorExamples.Count < 40)
                                            motorExamples.Add("overlap Modern restart heading " + heading.ToString("X4") + " after " + start);
                                    }
                                }
                            }
                        }
                    }

                    total++;

                    for (int moverIndex = 0; moverIndex < movers.Length; moverIndex++)
                    {
                        moved[movers[moverIndex].Name] += ends[moverIndex].Moved;
                        triggers[movers[moverIndex].Name] += ends[moverIndex].Triggers;

                        if (ends[moverIndex].Moved < SweepStuckFine)
                            stuck[movers[moverIndex].Name]++;

                        if (ends[moverIndex].Inside)
                        {
                            inside[movers[moverIndex].Name]++;

                            if (motorExamples.Count < 40)
                                motorExamples.Add("inside  " + movers[moverIndex].Name + "  " + start);
                        }
                    }

                    // THE TRIGGERS: where the motor walked a straight line and the precision mode ended
                    // on it, both took the same path, so on the stretch they share they must meet the
                    // same move triggers - up to the band where the core's square box reaches beyond
                    // the motor's round one.
                    if (start.JumpTick < 0 && start.Walk == UWPlayerMotion.WalkRun && !motor.EverTouched)
                    {
                        int triggersMet;
                        int mismatch = SweepTriggerMismatch(level, tileOf, data, start, motor, ends[1], ends[2], out triggersMet);

                        triggersCompared += triggersMet;

                        if (mismatch >= 0)
                        {
                            triggerRuns++;

                            if (mismatch > 0)
                            {
                                triggerMismatches++;

                                if (motorExamples.Count < 40)
                                    motorExamples.Add("trigger Modern " + mismatch + " mismatched on the shared line  " + start);
                            }
                        }
                    }

                    // Smooth stuck where Original moved, or the reverse: the two modes of one core.
                    bool originalStuck = ends[0].Moved < SweepStuckFine;
                    bool smoothStuck = ends[1].Moved < SweepStuckFine;

                    // The motor stuck where either mode of the core moved, or ending in a wall.
                    if (ends[2].Moved < SweepStuckFine && (!originalStuck || !smoothStuck))
                    {
                        motorStuck++;

                        if (motorExamples.Count < 40)
                            motorExamples.Add("stuck   Modern, the core moved  " + start);
                    }

                    if (clearance < -1.0 / 256.0)
                    {
                        motorOverlap++;

                        if (motorExamples.Count < 40)
                            motorExamples.Add("overlap Modern " + clearance.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) + "  " + start);
                    }

                    worstClearance = Math.Min(worstClearance, clearance);

                    if (originalStuck != smoothStuck)
                    {
                        compared++;

                        if (examples.Count < 40)
                            examples.Add((smoothStuck ? "stuck   Smooth, Original moved  " : "stuck   Original, Smooth moved  ") + start);
                    }
                }
            }

            // THE KNOWN SPOTS (SAVE3): where earlier modern movers stuck, each
            // walked straight on at 60 frames a second; every mover's distance is reported.
            SweepStart[] known =
            {
                new SweepStart { Level = 3, TileX = 16, TileY = 50, FineX = 18, FineY = 96, Heading = 0xC19F, FreeOffset = -1, FrameRate = 60, Seed = 1, Walk = UWPlayerMotion.WalkRun, JumpTick = -1 },
                new SweepStart { Level = 3, TileX = 44, TileY = 52, FineX = 111, FineY = 235, Heading = 0x564B, FreeOffset = -1, FrameRate = 60, Seed = 2, Walk = UWPlayerMotion.WalkRun, JumpTick = -1 },
                new SweepStart { Level = 3, TileX = 3, TileY = 5, FineX = 127, FineY = 78, Heading = 0x7EA6, FreeOffset = -1, FrameRate = 60, Seed = 3, Walk = UWPlayerMotion.WalkRun, JumpTick = -1 }
            };
            StringBuilder knownText = new StringBuilder();

            foreach (SweepStart knownStart in known)
            {
                if (data.Session.World.Levels.Count < knownStart.Level)
                    continue;

                LevelMotionWorld knownWorld = new LevelMotionWorld(_context, data.Session.World.Levels[knownStart.Level - 1], data.GameData.Terrain, 1);

                knownText.Append(knownText.Length > 0 ? "; " : string.Empty).Append(knownStart.TileX).Append('/').Append(knownStart.TileY);

                foreach (SweepMover mover in movers)
                    knownText.Append(' ').Append(mover.Name).Append(' ')
                        .Append((SweepRun(mover, knownWorld, data, knownStart).Moved / 256.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            }

            Check.Pass("motion sweep: the known spots (tiles moved in two seconds)", knownText.ToString());

            // THE TRIGGER PASS: every move trigger of every level approached in straight lines from
            // several headings and side offsets, the precision mode against the motor.
            int passRuns = 0;
            int passTriggers = 0;
            int passMismatches = 0;
            int approaches = context.SweepRuns > 0 ? TriggerApproaches : 1;

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count && levelIndex < 9; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];
                LevelMotionWorld world = new LevelMotionWorld(_context, level, data.GameData.Terrain, 1);
                Dictionary<int, int> tileOf = SweepObjectTiles(level);
                UWOriginalRandom random = new UWOriginalRandom(49979687 + levelIndex);
                CoreSweepMover core = new CoreSweepMover(true);
                LevelMotionWorld coreWorld = new LevelMotionWorld(_context, level, data.GameData.Terrain, 1);
                LevelMotionWorld motorWorld = new LevelMotionWorld(_context, level, data.GameData.Terrain, 1);

                foreach (KeyValuePair<int, int> pair in tileOf)
                {
                    UWObject trigger = level.Masterlist[pair.Key];

                    if (trigger == null || trigger.ID != UWObjectMechanics.MoveTriggerId)
                        continue;

                    double bx = (pair.Value & 0x3F) + ((trigger.XPos + 0.5) / 8.0);
                    double by = (pair.Value >> 6) + ((trigger.YPos + 0.5) / 8.0);

                    for (int at = 0; at < approaches; at++)
                    {
                        int heading = (random.Next() * 2) & 0xFFFF;
                        double offset = (((random.Next() % 1001) / 1000.0) - 0.5) * 0.7;
                        double yaw = heading * (Math.PI * 2.0 / 65536.0);
                        double dx = Math.Sin(yaw);
                        double dy = Math.Cos(yaw);
                        double sx = bx - (dx * 1.5) + (dy * offset);
                        double sy = by - (dy * 1.5) - (dx * offset);
                        int tx = (int)Math.Floor(sx);
                        int ty = (int)Math.Floor(sy);
                        UWTile tile = level.GetTile(tx, ty);

                        if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                            continue;

                        SweepStart start = new SweepStart
                        {
                            Level = levelIndex + 1,
                            TileX = tx,
                            TileY = ty,
                            FineX = (int)((sx - tx) * 256.0),
                            FineY = (int)((sy - ty) * 256.0),
                            Heading = heading,
                            FreeOffset = -1,
                            FrameRate = 144,
                            Seed = 1,
                            Walk = UWPlayerMotion.WalkRun,
                            JumpTick = -1
                        };

                        if (SweepStartInObject(world, data, start))
                            continue;

                        int met;
                        int mismatch = SweepTriggerApproach(level, tileOf, data, start, coreWorld, motorWorld, core, motor, out met);

                        if (mismatch < 0)
                            continue;

                        passRuns++;
                        passTriggers += met;

                        if (mismatch > 0)
                        {
                            passMismatches++;

                            if (motorExamples.Count < 40)
                                motorExamples.Add("trigger Modern " + mismatch + " mismatched approaching a move trigger  " + start);
                        }
                    }
                }
            }

            string pass = passRuns + " straight approaches, " + passTriggers + " triggers on the shared line, mismatched " + passMismatches;

            Check.Pass("motion sweep: the trigger pass", pass);
            Check.Int("motion sweep: approaching each move trigger, the motor meets what the core meets", passMismatches, 0);

            StringBuilder summary = new StringBuilder();

            summary.Append(total).Append(" runs");

            foreach (SweepMover mover in movers)
                summary.Append("; ").Append(mover.Name).Append(" stuck ").Append(stuck[mover.Name])
                    .Append(", inside ").Append(inside[mover.Name])
                    .Append(", ").Append((moved[mover.Name] / (double)Math.Max(1, total) / 256.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))
                    .Append(" tiles a run, ").Append(triggers[mover.Name]).Append(" triggers");

            summary.Append("; the two modes disagree on ").Append(compared);
            summary.Append("; Modern restarted at a wall ").Append(restarts).Append(" times");
            summary.Append("; Modern stuck where the core moved ").Append(motorStuck)
                .Append(", halting without a head-on wall or a corner ").Append(motorHalts)
                .Append(", beyond the original's reach ").Append(motorBeyond)
                .Append(", triggers compared on ").Append(triggerRuns).Append(" straight runs (").Append(triggersCompared).Append(" triggers on the shared line), mismatched ").Append(triggerMismatches)
                .Append(", jump runs ended on the ground ").Append(motorJumpsLanded)
                .Append(", overlapping a wall ").Append(motorOverlap)
                .Append(" (worst clearance ").Append(worstClearance.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture)).Append(" tiles)");

            Check.Pass("motion sweep: the movers on the real levels", summary.ToString());
            Check.Int("motion sweep: the motor never stuck where the core moved", motorStuck, 0);
            Check.Int("motion sweep: the motor never overlaps a wall", motorOverlap, 0);
            Check.Int("motion sweep: the motor halts only head-on or in a corner", motorHalts, 0);
            Check.Int("motion sweep: the motor meets the move triggers the core meets on the same straight path", triggerMismatches, 0);
            Check.Int("motion sweep: the motor climbs no more than a step, lands no higher than a jump reaches, keeps its head under the ceiling, holds a slow player at ledges", motorBeyond, 0);
            Check.Int("motion sweep: the motor never ends in rock", inside[motor.Name], 0);

            if (context.SweepRuns > 0)
            {
                Console.WriteLine();
                Console.WriteLine("MOTION SWEEP: " + summary);
                Console.WriteLine("KNOWN SPOTS: " + knownText);
                Console.WriteLine("TRIGGER PASS: " + pass);

                foreach (string example in motorExamples)
                    Console.WriteLine("  " + example);

                foreach (string example in examples)
                    Console.WriteLine("  " + example);

                Console.WriteLine();
            }
        }

        /// <summary>The move triggers on a straight path, the motor's against the precision mode's
        /// (-1: the core did not end on the motor's line, no comparison). On the shared stretch -
        /// up to where the core ended, less a Margin - a trigger the motor met must lie within its
        /// reach (ObjectPad and a sampling Tolerance) and the core must have met it too; one the
        /// core met that lies clearly within the motor's reach the motor must have met. Between the
        /// two lies the band where the core's square box reaches beyond the round body.</summary>
        private static int SweepTriggerMismatch(UWLevel level, Dictionary<int, int> tileOf, DataImport data, SweepStart start, MotorSweepMover motor, SweepEnd core, SweepEnd modern, out int compared)
        {
            compared = 0;

            const double Margin = 0.375;
            double x0 = start.TileX + (start.FineX / 256.0);
            double y0 = start.TileY + (start.FineY / 256.0);
            double cx = (core.X / 256.0) - x0;
            double cy = (core.Y / 256.0) - y0;
            double along = (cx * motor.DirX) + (cy * motor.DirY);
            double across = Math.Abs((cx * motor.DirY) - (cy * motor.DirX));

            if (across > 1.0 / 64.0 || along < 2.0 * Margin)
                return -1;

            return SweepTriggerCompare(level, tileOf, data, x0, y0, motor.DirX, motor.DirY, along, core.TriggerList, modern.TriggerList, out compared);
        }

        /// <summary>The comparison itself: the triggers the core and the motor met, both along the
        /// line from (x0, y0) in direction (dx, dy) for along tiles; only triggers nearest
        /// the line before along less a Margin count.</summary>
        private static int SweepTriggerCompare(UWLevel level, Dictionary<int, int> tileOf, DataImport data, double x0, double y0,
            double dx, double dy, double along, List<int> coreList, List<int> modernList, out int compared)
        {
            const double Tolerance = 1.0 / 32.0;
            const double Margin = 0.375;
            double startX = x0;
            double startY = y0;
            double lineLength = along;
            double shared = lineLength - Margin;
            List<int> all = new List<int>(coreList);

            compared = 0;

            foreach (int index in modernList)
            {
                if (!all.Contains(index))
                    all.Add(index);
            }

            int mismatch = 0;

            foreach (int index in all)
            {
                UWObject trigger = level.Masterlist[index];
                UWCommonObjectProperties.Entry entry;
                int tile;

                if (trigger == null || !data.GameData.CommonObjectProperties.TryGet(trigger.ID, out entry) || !tileOf.TryGetValue(index, out tile))
                    continue;

                double half = ((entry.Radius & 7) + 0.5) / 8.0;
                double bx = (tile & 0x3F) + ((trigger.XPos + 0.5) / 8.0);
                double by = (tile >> 6) + ((trigger.YPos + 0.5) / 8.0);
                double nearest = double.MaxValue;
                double where = 0.0;

                // The box's distance to the shared stretch, sampled every 64th of a tile.
                for (double t = 0.0; t <= lineLength + 1.0e-9; t += 1.0 / 64.0)
                {
                    double px = startX + (dx * t);
                    double py = startY + (dy * t);
                    double gapX = Math.Max(0.0, Math.Abs(px - bx) - half);
                    double gapY = Math.Max(0.0, Math.Abs(py - by) - half);
                    double dist = Math.Sqrt((gapX * gapX) + (gapY * gapY));

                    if (dist < nearest)
                    {
                        nearest = dist;
                        where = t;
                    }
                }

                if (where > shared)
                    continue;

                compared++;

                bool core = coreList.Contains(index);
                bool modern = modernList.Contains(index);

                if (modern && (!core || nearest > UWCharacterMotor.ObjectPad + Tolerance))
                    mismatch++;
                else if (core && !modern && nearest < UWCharacterMotor.ObjectPad - Tolerance)
                    mismatch++;
            }

            return mismatch;
        }

        /// <summary>One straight approach of the trigger pass: the precision mode and the motor
        /// side by side in worlds of their own, frame by frame at 144 a second, until the motor
        /// meets anything or the core leaves the line (a deflection); then the triggers each met,
        /// compared over the stretch both walked (-1: too short to compare).</summary>
        private static int SweepTriggerApproach(UWLevel level, Dictionary<int, int> tileOf, DataImport data, SweepStart start,
            LevelMotionWorld coreWorld, LevelMotionWorld motorWorld, CoreSweepMover core, MotorSweepMover motor, out int compared)
        {
            const double Margin = 0.375;
            double x0 = start.TileX + (start.FineX / 256.0);
            double y0 = start.TileY + (start.FineY / 256.0);
            int fineDt = (UWMotionParams.FineTicksPerTick * 256) / start.FrameRate;
            double coreAlong = 0.0;
            double motorAlong = 0.0;

            compared = 0;
            coreWorld.Reset(start.Seed);
            motorWorld.Reset(start.Seed);
            core.Place(coreWorld, data, start);
            motor.Place(motorWorld, data, start);

            for (int frame = 0; frame < 2 * start.FrameRate; frame++)
            {
                core.Frame(fineDt);
                motor.Frame(fineDt);

                double cx = (core.X / 256.0) - x0;
                double cy = (core.Y / 256.0) - y0;

                if (motor.EverTouched || Math.Abs((cx * motor.DirY) - (cy * motor.DirX)) > 1.0 / 64.0)
                    break;

                coreAlong = (cx * motor.DirX) + (cy * motor.DirY);
                motorAlong = ((motor.Motor.X - x0) * motor.DirX) + ((motor.Motor.Y - y0) * motor.DirY);
            }

            double shared = Math.Min(coreAlong, motorAlong);

            if (shared < 2.0 * Margin)
                return -1;

            // Only what each met up to the shared length counts: the triggers beyond it are cut by
            // the comparison's Margin.
            return SweepTriggerCompare(level, tileOf, data, x0, y0, motor.DirX, motor.DirY, shared,
                coreWorld.Triggers, motorWorld.Triggers, out compared);
        }

        /// <summary>The tile of every object lying in one, by master-list index (y * 64 + x).</summary>
        private static Dictionary<int, int> SweepObjectTiles(UWLevel level)
        {
            Dictionary<UWObject, int> indexOf = new Dictionary<UWObject, int>();
            Dictionary<int, int> tileOf = new Dictionary<int, int>();

            for (int at = 0; at < level.Masterlist.Count; at++)
            {
                if (level.Masterlist[at] != null && !indexOf.ContainsKey(level.Masterlist[at]))
                    indexOf[level.Masterlist[at]] = at;
            }

            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    UWTile tile = level.GetTile(x, y);
                    int index;

                    if (tile == null || tile.ObjectsInTile == null)
                        continue;

                    foreach (UWObject obj in tile.ObjectsInTile)
                    {
                        if (obj != null && indexOf.TryGetValue(obj, out index))
                            tileOf[index] = (y << 6) + x;
                    }
                }
            }

            return tileOf;
        }

        /// <summary>Whether the body would start inside an object's box (or nearer to it than it keeps).</summary>
        private static bool SweepStartInObject(LevelMotionWorld world, DataImport data, SweepStart start)
        {
            UWCharacterMotor motor = new UWCharacterMotor(world, data.GameData.CommonObjectProperties);

            motor.PlaceOnFloor(start.TileX + (start.FineX / 256.0), start.TileY + (start.FineY / 256.0));

            return motor.Clearance() < 0.0;
        }

        /// <summary>The level's open tiles (type 1), as y * 64 + x.</summary>
        private static List<int> SweepOpenTiles(UWLevel level)
        {
            List<int> open = new List<int>();

            for (int y = 1; y < 63; y++)
            {
                for (int x = 1; x < 63; x++)
                {
                    UWTile tile = level.GetTile(x, y);

                    if (tile != null && tile.TileType == UWTile.TileTypeEnum.open)
                        open.Add((y << 6) + x);
                }
            }

            return open;
        }

        /// <summary>One run of one mover: two seconds of frames at the run's rate.</summary>
        private static SweepEnd SweepRun(SweepMover mover, LevelMotionWorld world, DataImport data, SweepStart start)
        {
            world.Reset(start.Seed);
            mover.Place(world, data, start);

            int x0 = mover.X;
            int y0 = mover.Y;
            int fineDt = (UWMotionParams.FineTicksPerTick * 256) / start.FrameRate;
            int elapsed = 0;
            int moved = 0;

            while (elapsed < SweepRunTicks * UWMotionParams.FineTicksPerTick)
            {
                mover.Frame(fineDt);
                elapsed += fineDt;
                moved = Math.Max(moved, Math.Abs(mover.X - x0) + Math.Abs(mover.Y - y0));
            }

            return new SweepEnd
            {
                X = mover.X,
                Y = mover.Y,
                Z = mover.Z,
                Moved = moved,
                Inside = SweepInside(world, mover.X, mover.Y, mover.Z),
                Triggers = world.Triggers.Count,
                TriggerList = new List<int>(world.Triggers)
            };
        }

        /// <summary>Whether a centre lies in rock: a solid tile, the closed half of a diagonal by more
        /// than a 32nd of a tile, or a floor more than a level above the feet.</summary>
        private static bool SweepInside(LevelMotionWorld world, int x, int y, int z)
        {
            int type;
            int floor;
            int terrain;

            if (!world.TryGetTile(x >> 8, y >> 8, out type, out floor, out terrain) || type == 0)
                return true;

            if (floor * 0x40 > z + 0x40)
                return true;

            int u = x & 0xFF;
            int v = y & 0xFF;
            const int Margin = 8;

            switch (type)
            {
                case 2: return v > u + Margin;
                case 3: return u + v > 0x100 + Margin;
                case 4: return u + v < 0x100 - Margin;
                case 5: return v < u - Margin;
                default: return false;
            }
        }
    }
}
