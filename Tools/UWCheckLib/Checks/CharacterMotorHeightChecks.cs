using System;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE CHARACTER MOTOR'S HEIGHTS: the
    /// jump envelope measured against the original core in the same run - the apex of a standing
    /// jump against the original's (whole 8-tick steps), the reach of a running jump against the
    /// precision mode's at the same speed, with and without Leap - and the heights by hand: a slow
    /// player held at a ledge, a fast one falling off it and landing, a step down without a fall,
    /// a jump onto a ledge three levels up and not four, a slope, the ceiling. Frames of 144 a
    /// second (455 fine ticks), as the game runs.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>A frame of 144 a second in ticks.</summary>
        private const double MotorFrameTicks = 455.0 / 256.0;

        private void CheckCharacterMotorHeights(DataImport data)
        {
            Check.Group("Character motor: heights, ledges and jumps (M2)");

            CheckMotorJumpEnvelope(data, false);
            CheckMotorJumpEnvelope(data, true);

            double jumpVz = UWPlayerMotion.JumpSpeed - UWPlayerMotion.JumpEulerOffset;

            // A drop of two levels: a creep holds with the centre at the edge, a run falls and lands.
            FakeMotionWorld world = new FakeMotionWorld(_context);
            world.Paint(12, 10, 20, 20, 1, 0, 0);

            double maxZ;
            bool airborne;
            double landed;
            UWCharacterMotor motor = MotorRun(world, 9.5, 15.5, 0.004, 0.0, true, 0.0, 0.0, 400, out maxZ, out airborne, out landed);

            Check.Bool("motor heights: a creep holds at a ledge of two levels, on the ground", motor.Grounded && !airborne, true);
            Check.Near("motor heights: ... the centre at the edge", motor.X, 12.0 - UWCharacterMotor.Skin, 1.0e-9);
            Check.Near("motor heights: ... at its height", motor.Zf, 2 * 0x40, 1.0e-9);

            motor = MotorRun(world, 9.5, 15.5, 0.0125, 0.0, false, 0.0, 0.0, 400, out maxZ, out airborne, out landed);
            Check.Bool("motor heights: a run falls off it and lands below", airborne && motor.Grounded && motor.Zf == 0.0 && landed < 0.0, true);

            // A step down of one level: followed on the ground, no fall.
            world = new FakeMotionWorld(_context);
            world.Paint(12, 10, 20, 20, 1, 1, 0);
            motor = MotorRun(world, 9.5, 15.5, 0.0125, 0.0, false, 0.0, 0.0, 400, out maxZ, out airborne, out landed);
            Check.Bool("motor heights: a step down of one level, on the ground all the way", !airborne && motor.Zf == 0x40, true);

            // A running jump at a ledge three levels up lands on it; four levels up it does not.
            world = new FakeMotionWorld(_context);
            world.Paint(14, 10, 20, 20, 1, 5, 0);
            motor = MotorRun(world, 12.5, 15.5, 0.0125, 0.0, false, jumpVz, UWPlayerMotion.JumpGravity, 400, out maxZ, out airborne, out landed);
            Check.Bool("motor heights: a running jump lands on a ledge three levels up", motor.Grounded && motor.Zf == 5 * 0x40 && motor.X > 14.0 - UWCharacterMotor.DefaultRadius, true);

            world = new FakeMotionWorld(_context);
            world.Paint(14, 10, 20, 20, 1, 6, 0);
            motor = MotorRun(world, 12.5, 15.5, 0.0125, 0.0, false, jumpVz, UWPlayerMotion.JumpGravity, 400, out maxZ, out airborne, out landed);
            Check.Bool("motor heights: ... and not on one four levels up", motor.Grounded && motor.Zf == 2 * 0x40 && motor.X < 14.0 - UWCharacterMotor.DefaultRadius, true);

            // A slope rising north from floor 2 to the floor 3 beyond it: its height at the centre,
            // walked up on the ground.
            world = new FakeMotionWorld(_context);
            world.Paint(10, 15, 10, 15, 6, 2, 0);
            world.Paint(10, 16, 10, 20, 1, 3, 0);
            motor = new UWCharacterMotor(world);
            motor.PlaceOnFloor(10.5, 15.5);
            Check.Near("motor heights: a slope's height at the centre (floor * 0x40 + across >> 2)", motor.Zf, (2 * 0x40) + (128 >> 2), 1.0e-9);

            motor = MotorRun(world, 10.5, 14.5, 0.0, 0.0125, false, 0.0, 0.0, 300, out maxZ, out airborne, out landed);
            Check.Bool("motor heights: up the slope on the ground onto the floor above", !airborne && motor.Zf == 3 * 0x40 && motor.Y > 17.0, true);

            // The ceiling: a jump from floor 12 stops with the head at coarse 0x80.
            world = new FakeMotionWorld(_context);
            world.Paint(5, 5, 8, 8, 1, 12, 0);
            motor = MotorRun(world, 6.5, 6.5, 0.0, 0.0, false, jumpVz, UWPlayerMotion.JumpGravity, 400, out maxZ, out airborne, out landed);
            Check.Near("motor heights: a jump under the ceiling stops with the head at it", maxZ, (UWCharacterMotor.CeilingZ - UWCharacterMotor.DefaultHeight) * 8, 1.0e-9);
            Check.Bool("motor heights: ... and lands back on its floor", motor.Grounded && motor.Zf == 12 * 0x40, true);
        }

        /// <summary>The motor's jump against the core's: the standing apex against the original's
        /// (8-tick steps) within 6 fine z, as the precision mode is held to; the running reach
        /// against the precision mode's at 144 frames a second, per unit of speed, within 1.5 per cent.</summary>
        private void CheckMotorJumpEnvelope(DataImport data, bool leap)
        {
            string name = leap ? "with Leap" : "without Leap";
            int gravity = leap ? UWPlayerMotion.LeapGravity : UWPlayerMotion.JumpGravity;
            double jumpVz = UWPlayerMotion.JumpSpeed - UWPlayerMotion.JumpEulerOffset;
            FakeMotionWorld world = new FakeMotionWorld(_context);

            // The original's standing apex.
            UWPlayerMotion core = MakePrecisePlayer(world, data, 4, 16, false);

            if (leap)
                core.Abilities |= UWPlayerMotion.AbilityLeap;

            int z0 = core.Params.Z;
            int apex = CoreJump(core, 8);

            // The precision mode's running reach: the run at its full speed first.
            UWPlayerMotion smooth = MakeFinePlayer(world, data, 2, 16);

            smooth.PlaceAt((2 << 8) + 128, (16 << 8) + 128, smooth.Params.Z, 0x4000);

            if (leap)
                smooth.Abilities |= UWPlayerMotion.AbilityLeap;

            for (int at = 0; at < 120; at++)
            {
                smooth.MotionCommand = UWPlayerMotion.Command.Walk;
                smooth.Walk = UWPlayerMotion.WalkRun;
                smooth.Frame(455);
            }

            int speed = smooth.Params.Speed;
            int x0 = smooth.Params.X;

            CoreJump(smooth, 455);

            double smoothReach = (smooth.Params.X - x0) / (double)speed;

            // The motor: the same take-off and gravity, the arc exact.
            double maxZ;
            bool airborne;
            double landed;
            UWCharacterMotor motor = MotorRun(world, 4.5, 16.5, 0.0, 0.0, false, jumpVz, gravity, 2000, out maxZ, out airborne, out landed);

            Check.Bool("motor jump " + name + ": the standing apex within 6 fine z of the original's (" + (apex - z0) + ", motor "
                + (maxZ - motor.Zf).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ")", Math.Abs((maxZ - motor.Zf) - (apex - z0)) <= 6.0, true);

            motor = MotorRun(world, 2.5, 16.5, speed / 65536.0, 0.0, false, jumpVz, gravity, 2000, out maxZ, out airborne, out landed);

            double motorReach = (motor.X - 2.5) * 256.0 / speed;

            Check.Bool("motor jump " + name + ": the running reach within 1.5 per cent of the precision mode's ("
                + (smoothReach * speed).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " fine, motor "
                + (motorReach * speed).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + ")", Math.Abs(motorReach / smoothReach - 1.0) <= 0.015, true);
        }

        /// <summary>The core's jump from where it stands, frames of dt until it is down again; the
        /// apex in fine z.</summary>
        private static int CoreJump(UWPlayerMotion player, int dt)
        {
            player.MotionCommand = UWPlayerMotion.Command.Jump;
            player.Frame(dt);

            int apex = player.Params.Z;

            for (int at = 0; at < 3000 && (player.Params.Gravity != 0 || player.IsAirborne || player.Params.Vz != 0); at++)
            {
                player.MotionCommand = UWPlayerMotion.Command.None;
                player.Frame(dt);
                apex = Math.Max(apex, player.Params.Z);
            }

            return apex;
        }

        /// <summary>The motor placed on the floor at (x, y), given a velocity in tiles a tick
        /// (held on the ground, kept in the air) and, with a vertical speed, a jump at once; then
        /// frames of 144 a second, ending early once a jump is down again. The highest feet, whether
        /// it left the ground, the speed of its last landing.</summary>
        private static UWCharacterMotor MotorRun(FakeMotionWorld world, double x, double y, double vx, double vy, bool hold,
            double jumpVz, double gravity, int frames, out double maxZ, out bool airborne, out double landed,
            UWCommonObjectProperties props = null)
        {
            UWCharacterMotor motor = new UWCharacterMotor(world, props);

            motor.PlaceOnFloor(x, y);
            motor.HoldAtLedges = hold;
            motor.Vx = vx;
            motor.Vy = vy;
            maxZ = motor.Zf;
            airborne = false;
            landed = 0.0;

            if (jumpVz != 0.0)
                motor.Jump(jumpVz, gravity);

            for (int at = 0; at < frames; at++)
            {
                motor.Advance(MotorFrameTicks);
                maxZ = Math.Max(maxZ, motor.Zf);

                if (!motor.Grounded)
                    airborne = true;

                if (motor.LandedVz != 0.0)
                    landed = motor.LandedVz;

                if (jumpVz != 0.0 && motor.Grounded)
                    break;
            }

            return motor;
        }
    }
}
