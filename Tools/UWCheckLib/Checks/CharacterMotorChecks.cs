using System;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE CHARACTER MOTOR'S GEOMETRY: each kind
    /// of contact on a small map against a hand-computed end - a wall met head-on, a long wall of
    /// many tiles slid along without a seam, a corner, a block's edge passed at the exact distance,
    /// a diagonal, a corridor, a step and a floor too high. Each walk is cut into many small steps,
    /// as the precision mode's frames, and once more into few, which must end at the same place.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckCharacterMotor()
        {
            Check.Group("Character motor: walls, corners and diagonals (M1)");

            double gap = UWCharacterMotor.DefaultRadius + UWCharacterMotor.Skin;

            // A wall met head-on: the body stops at its radius and the skin, nothing sideways.
            FakeMotionWorld world = new FakeMotionWorld(_context);

            world.Paint(10, 1, 10, 30, 0, 2, 0);

            UWCharacterMotor motor = MotorWalk(world, 8.5, 15.5, 2.0, 0.0, 200);

            Check.Near("motor: head-on, stops at the wall", motor.X, 10.0 - gap, 1.0e-9);
            Check.Near("motor: head-on, nothing sideways", motor.Y, 15.5, 1.0e-12);

            // A wall of thirty tiles, met at 30 degrees: the slide keeps the whole part along it -
            // a seam between two tiles would take some away - at every step count.
            world = new FakeMotionWorld(_context);
            world.Paint(1, 20, 30, 20, 0, 2, 0);

            double cos = Math.Cos(Math.PI / 6.0);
            double sin = Math.Sin(Math.PI / 6.0);

            motor = MotorWalk(world, 5.5, 19.5, 10.0 * cos, 10.0 * sin, 1000);
            Check.Near("motor: along a long wall, at the wall", motor.Y, 20.0 - gap, 1.0e-9);
            Check.Near("motor: along a long wall, no seam takes speed", motor.X, 5.5 + (10.0 * cos), 1.0e-9);
            Check.Near("motor: along a long wall, few steps end the same", MotorWalk(world, 5.5, 19.5, 10.0 * cos, 10.0 * sin, 7).X, motor.X, 1.0e-9);

            // A corner: the body ends in it, at the gap from both walls.
            world.Paint(10, 1, 10, 19, 0, 2, 0);
            motor = MotorWalk(world, 8.5, 18.5, 3.0, 3.0, 300);
            Check.Near("motor: a corner, at the east wall", motor.X, 10.0 - gap, 1.0e-9);
            Check.Near("motor: a corner, at the north wall", motor.Y, 20.0 - gap, 1.0e-9);

            // A block's edge passed exactly at the gap: the corner of the block is not met again.
            world = new FakeMotionWorld(_context);
            world.Paint(15, 15, 15, 15, 0, 2, 0);
            motor = MotorWalk(world, 13.0, 16.0 + gap, 4.0, 0.0, 500);
            Check.Near("motor: past a block's edge at the gap", motor.X, 17.0, 1.0e-6);

            // Into the block's corner a little off its diagonal: round it, slide along its south
            // side with the whole part along it, and on past it.
            motor = MotorWalk(world, 14.0, 13.9, 3.0, 3.0, 600);
            Check.Bool("motor: round a block's corner and on past it", motor.X > 16.9 && motor.Y > 15.5, true);

            // A diagonal wall of ten tiles (closed to the north-west), walked into due north: the
            // body slides north-east along it at the gap, the part along it kept.
            world = new FakeMotionWorld(_context);

            for (int k = 5; k <= 20; k++)
            {
                world.Paint(k, k, k, k, 2, 2, 0);
                world.Paint(k, k + 1, k, k + 1, 0, 2, 0);
            }

            motor = MotorWalk(world, 10.5, 8.5, 0.0, 5.0, 500);

            double root = Math.Sqrt(0.5);
            double toContact = (((10.5 - 8.5) * root) - gap) / root;
            double along = (5.0 - toContact) * root;

            Check.Near("motor: along a diagonal, at the gap", (motor.X - motor.Y) * root, gap, 1.0e-9);
            Check.Near("motor: along a diagonal, the part along it kept", motor.X, 10.5 + (along * root), 1.0e-9);
            Check.Near("motor: along a diagonal, few steps end the same", MotorWalk(world, 10.5, 8.5, 0.0, 5.0, 3).X, motor.X, 1.0e-9);

            // A straight wall running into a diagonal at 135 degrees (the core's stair and jump
            // there): walked along the wall, pressing into it a little, the body turns up the
            // diagonal without a halt. The wall's top at y = 4 up to x = 10, the diagonal (closed
            // to the south-east) from 10/4 on.
            world = new FakeMotionWorld(_context);
            world.Paint(1, 3, 10, 3, 0, 2, 0);

            for (int k = 10; k <= 20; k++)
            {
                world.Paint(k, k - 6, k, k - 6, 5, 2, 0);
                world.Paint(k + 1, k - 6, k + 1, k - 6, 0, 2, 0);
            }

            motor = MotorWalk(world, 6.5, 4.5, 6.0, -0.3, 600);
            Check.Near("motor: from a straight wall up the diagonal, at the gap", ((motor.Y - motor.X) + 6.0) * root, gap, 1.0e-9);
            Check.Bool("motor: from a straight wall up the diagonal, on along it", motor.X > 11.0 && motor.Y > 5.0, true);

            // A corridor one tile wide, walked 10 degrees off its axis: along it, never held.
            world = new FakeMotionWorld(_context);
            world.Paint(19, 3, 19, 28, 0, 2, 0);
            world.Paint(21, 3, 21, 28, 0, 2, 0);
            motor = MotorWalk(world, 20.5, 5.5, 10.0 * Math.Sin(Math.PI / 18.0), 10.0 * Math.Cos(Math.PI / 18.0), 800);
            Check.Near("motor: a corridor, at its east side", motor.X, 21.0 - gap, 1.0e-9);
            Check.Near("motor: a corridor, the part along it kept", motor.Y, 5.5 + (10.0 * Math.Cos(Math.PI / 18.0)), 1.0e-9);

            // A step of one level is walked onto; a floor two levels above it is a wall.
            world = new FakeMotionWorld(_context);
            world.Paint(6, 25, 7, 25, 1, 3, 0);
            world.Paint(8, 25, 8, 25, 1, 5, 0);
            motor = MotorWalk(world, 5.5, 25.5, 4.0, 0.0, 400);
            Check.Near("motor: up a step, stopped by a floor too high", motor.X, 8.0 - gap, 1.0e-9);
            Check.Int("motor: up a step, on its floor", motor.Z, 3 * 0x40);

            // Half over a ledge the body still stands on it (a lower floor beside, no wall forms).
            world = new FakeMotionWorld(_context);
            world.Paint(10, 10, 10, 10, 1, 4, 0);
            world.Paint(11, 10, 11, 10, 1, 3, 0);
            motor = MotorWalk(world, 11.5, 10.5, -0.6, 0.0, 60);
            Check.Int("motor: half over a ledge, on the higher floor", motor.Z, 4 * 0x40);
            Check.Bool("motor: half over a ledge, no wall it is in", motor.Clearance() >= 0.0, true);

            CheckMotorWallImpacts();
        }

        /// <summary>
        /// THE WALL IN THE AIR (GitHub issue 33, option C): the impact counts the whole speed as the core's
        /// bounce up to GrazeFromHeadOnDegrees off head-on, at a graze beyond it only the part into the wall, and a jump
        /// from against a wall carries no speed into it.
        /// </summary>
        private void CheckMotorWallImpacts()
        {
            const double Speed = 0.02;
            const double Ticks = 455.0 / 256.0;
            double jumpVz = UWPlayerMotion.JumpSpeed - UWPlayerMotion.JumpEulerOffset;
            FakeMotionWorld world = new FakeMotionWorld(_context);

            world.Paint(10, 1, 10, 30, 0, 2, 0);

            double headOn = MotorAirImpact(world, 9.4, 15.5, Speed, 0.0, jumpVz, false);

            Check.Near("motor: a jump head-on into a wall, the whole speed", headOn, Speed * 65536.0, 1.0e-6);

            double steep = MotorAirImpact(world, 9.4, 15.5, Speed * Math.Cos(Math.PI / 6.0), Speed * Math.Sin(Math.PI / 6.0), jumpVz, false);

            Check.Near("motor: a jump 30 degrees off head-on, still the whole speed", steep, Speed * 65536.0, 1.0e-6);

            double angle = Math.PI / 18.0;
            double graze = MotorAirImpact(world, 9.4, 15.5, Speed * Math.Sin(angle), Speed * Math.Cos(angle), jumpVz, false);

            Check.Near("motor: a jump grazing a wall at 10 degrees, the part into it", graze, Speed * Math.Sin(angle) * 65536.0, 1.0e-6);

            double pressed = MotorAirImpact(world, 9.4, 15.5, Speed, 0.0, jumpVz, true);

            Check.Near("motor: a jump from against a wall, no blow", pressed, 0.0, 1.0e-9);

            UWCharacterMotor motor = new UWCharacterMotor(world);

            motor.PlaceOnFloor(9.4, 15.5);
            motor.Vx = Speed * Math.Sin(angle);
            motor.Vy = Speed * Math.Cos(angle);

            for (int at = 0; at < 200; at++)
                motor.Advance(Ticks);

            motor.DropSpeedIntoContacts();
            Check.Near("motor: a jump from against a wall keeps the speed along it", motor.Vy, Speed * Math.Cos(angle), 1.0e-12);
            Check.Near("motor: a jump from against a wall, none into it", motor.Vx, 0.0, 1.0e-12);
        }

        /// <summary>The impacts a body takes in the air with the velocity (vx, vy) from (x, y): a jump at once,
        /// or with pressed first run against what is ahead on the ground and jumped from there.</summary>
        private static double MotorAirImpact(FakeMotionWorld world, double x, double y, double vx, double vy, double jumpVz,
            bool pressed)
        {
            const double Ticks = 455.0 / 256.0;
            UWCharacterMotor motor = new UWCharacterMotor(world);

            motor.PlaceOnFloor(x, y);
            motor.Vx = vx;
            motor.Vy = vy;

            if (pressed)
            {
                for (int at = 0; at < 200; at++)
                    motor.Advance(Ticks);

                motor.DropSpeedIntoContacts();
            }

            motor.Jump(jumpVz, UWPlayerMotion.JumpGravity);

            double impact = 0.0;

            for (int at = 0; at < 400 && (at == 0 || !motor.Grounded); at++)
            {
                motor.Advance(Ticks);
                impact += motor.WallImpact;
            }

            return impact;
        }

        /// <summary>
        /// THE BOUNCE OFF WALLS ON ICE (WallBounce): Modern bounces on the second game's ice as
        /// the core does there. Head-on the velocity mirrors at speed * e / 15, glancing (30 degrees off the wall)
        /// it leaves at 30 * e / 15 degrees, the whole speed at the hit goes into WallImpact; without WallBounce the
        /// motor slides along the wall.
        /// </summary>
        private void CheckMotorIceBounce()
        {
            Check.Group("Character motor: bounce off walls on ice");

            const double Speed = 0.02;
            FakeMotionWorld world = new FakeMotionWorld(_context);

            world.Paint(10, 1, 10, 30, 0, 2, 0);

            UWCharacterMotor motor = new UWCharacterMotor(world);

            motor.PlaceOnFloor(8.5, 15.5);
            motor.WallBounce = 9;
            motor.Vx = Speed;
            motor.Vy = 0.0;

            double impact = 0.0;

            for (int frame = 0; frame < 100; frame++)
            {
                motor.Advance(1.0);
                impact += motor.WallImpact;
            }

            Check.Near("ice bounce: head-on, back at speed * 9 / 15", motor.Vx, -Speed * 9.0 / 15.0, 1.0e-12);
            Check.Near("ice bounce: head-on, nothing sideways", motor.Vy, 0.0, 1.0e-12);
            Check.Near("ice bounce: head-on, the whole speed is the impact", impact, Speed * 65536.0, 1.0e-6);
            Check.Bool("ice bounce: head-on, away from the wall again", motor.X < 10.0 - UWCharacterMotor.DefaultRadius - 0.2, true);

            double off = 30.0 * Math.PI / 180.0;
            double leaveAngle = 18.0 * Math.PI / 180.0;

            motor = new UWCharacterMotor(world);
            motor.PlaceOnFloor(8.5, 5.5);
            motor.WallBounce = 9;
            motor.Vx = Speed * Math.Sin(off);
            motor.Vy = Speed * Math.Cos(off);

            for (int frame = 0; frame < 200; frame++)
                motor.Advance(1.0);

            Check.Near("ice bounce: 30 degrees off the wall leaves at 18 (e 9), across", motor.Vx, -Speed * 0.6 * Math.Sin(leaveAngle), 1.0e-12);
            Check.Near("ice bounce: ... and along", motor.Vy, Speed * 0.6 * Math.Cos(leaveAngle), 1.0e-12);

            motor = new UWCharacterMotor(world);
            motor.PlaceOnFloor(8.5, 5.5);
            motor.Vx = Speed * Math.Sin(off);
            motor.Vy = Speed * Math.Cos(off);

            for (int frame = 0; frame < 200; frame++)
                motor.Advance(1.0);

            Check.Near("ice bounce: without it the motor slides along the wall (at the wall)", motor.X, 10.0 - UWCharacterMotor.DefaultRadius - UWCharacterMotor.Skin, 1.0e-9);
            Check.Near("ice bounce: ... the velocity untouched", motor.Vx, Speed * Math.Sin(off), 1.0e-12);
        }

        private static UWCharacterMotor MotorWalk(FakeMotionWorld world, double x, double y, double dx, double dy, int steps)
        {
            UWCharacterMotor motor = new UWCharacterMotor(world);

            motor.PlaceOnFloor(x, y);

            for (int step = 0; step < steps; step++)
                motor.Move(dx / steps, dy / steps);

            return motor;
        }
    }
}
