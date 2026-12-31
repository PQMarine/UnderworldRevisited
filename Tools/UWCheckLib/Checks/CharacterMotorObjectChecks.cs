using System;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE CHARACTER MOTOR'S OBJECTS: each kind of
    /// object on a small map, with the COMOBJ entries of the player's installation - a closed door
    /// stops the body at its box and the reach of one eighth, an open one (raised by 0x18) lets it
    /// through, a box is slid along, a bridge carries the body over a drop, a creature blocks and
    /// is pushed, a move trigger fires when walked through and not when passed at a distance, and a
    /// step up that would lift the head into a raised gate is not taken.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const int MotorDoorClosed = 0x140;

        private const int MotorDoorOpen = 0x148;

        private const int MotorBridge = 0x164;

        private const int MotorRat = 0x40;

        private const int MotorGate = 0x16D;

        private void CheckCharacterMotorObjects(DataImport data)
        {
            Check.Group("Character motor: objects, doors, creatures and triggers (M3)");

            UWCommonObjectProperties props = data.GameData.CommonObjectProperties;
            double gap = UWCharacterMotor.ObjectPad + UWCharacterMotor.Skin;

            // A closed door in the middle of tile 10/15 (eighth 4/4, its z the floor's): the body
            // stops where its box (radius 3) and the reach of one eighth meet.
            FakeMotionWorld world = new FakeMotionWorld(_context);
            world.AddBody(10, 15, new UWMotionBody { Index = 50, ItemId = MotorDoorClosed, XPos = 4, YPos = 4, ZPos = 16 });

            UWCharacterMotor motor = MotorObjectRun(world, props, 8.5, 15.5625, 0.0125, 0.0, 300);
            double doorWest = 10.0 + (4.5 / 8.0) - (3.5 / 8.0);

            Check.Near("motor objects: a closed door stops the body at its box and the reach", motor.X, doorWest - gap, 1.0e-9);
            Check.Int("motor objects: ... and a door is not pushed (no mass)", world.Pushes, 0);

            // The same door open: its z raised by 0x18, above the head.
            world = new FakeMotionWorld(_context);
            world.AddBody(10, 15, new UWMotionBody { Index = 50, ItemId = MotorDoorOpen, XPos = 4, YPos = 4, ZPos = 16 + 0x18 });
            motor = MotorObjectRun(world, props, 8.5, 15.5625, 0.0125, 0.0, 300);
            Check.Bool("motor objects: an open door lets the body through", motor.X > 11.5 && !motor.Touched, true);

            // The closed door met at 30 degrees: slid along with the part along it kept.
            world = new FakeMotionWorld(_context);
            world.AddBody(10, 15, new UWMotionBody { Index = 50, ItemId = MotorDoorClosed, XPos = 4, YPos = 4, ZPos = 16 });
            motor = MotorObjectRun(world, props, 9.0, 15.3, 0.0125 * Math.Cos(Math.PI / 6.0), 0.0125 * Math.Sin(Math.PI / 6.0), 60);
            Check.Near("motor objects: a door met at an angle is slid along, at its box", motor.X, doorWest - gap, 1.0e-9);
            Check.Near("motor objects: ... the part along it kept", motor.Y, 15.3 + (60 * MotorFrameTicks * 0.0125 * Math.Sin(Math.PI / 6.0)), 1.0e-9);

            // A bridge (a 3D model over the whole tile, two coarse z high) over a drop of two levels.
            world = new FakeMotionWorld(_context);
            world.Paint(12, 10, 12, 20, 1, 0, 0);
            world.AddBody(12, 15, new UWMotionBody { Index = 51, ItemId = MotorBridge, XPos = 4, YPos = 4, ZPos = 16 });

            double maxZ;
            bool airborne;
            double landed;

            motor = MotorRun(world, 10.5, 15.5, 0.0125, 0.0, false, 0.0, 0.0, 300, out maxZ, out airborne, out landed, props);
            Check.Bool("motor objects: a bridge carries the body over a drop, on the ground all the way", !airborne && motor.X > 14.0 && motor.Zf == 2 * 0x40 && maxZ == 18 * 8, true);

            // A creature (radius 2, one eighth smaller for the player): blocks and is pushed.
            world = new FakeMotionWorld(_context);
            world.AddBody(10, 15, new UWMotionBody { Index = 52, ItemId = MotorRat, XPos = 4, YPos = 4, ZPos = 16, IsMobile = true, IsCreature = true });
            motor = MotorObjectRun(world, props, 8.5, 15.5625, 0.0125, 0.0, 300);
            Check.Near("motor objects: a creature blocks with its box one eighth smaller", motor.X, 10.0 + (4.5 / 8.0) - (1.5 / 8.0) - gap, 1.0e-9);
            Check.Bool("motor objects: ... and is pushed along the motion (heading east)", world.Pushes > 0 && world.Log.Contains("push 52 heading 16384 vz 0"), true);

            // A move trigger walked through fires; passed half a tile beside it, it does not.
            world = new FakeMotionWorld(_context);
            world.AddBody(10, 15, new UWMotionBody { Index = 53, ItemId = UWObjectMechanics.MoveTriggerId, XPos = 4, YPos = 4, ZPos = 16 });
            MotorObjectRun(world, props, 8.5, 15.5625, 0.0125, 0.0, 300);
            Check.Bool("motor objects: a move trigger walked through fires", world.Log.Contains("trigger 53"), true);

            world = new FakeMotionWorld(_context);
            world.AddBody(10, 15, new UWMotionBody { Index = 53, ItemId = UWObjectMechanics.MoveTriggerId, XPos = 4, YPos = 4, ZPos = 16 });
            MotorObjectRun(world, props, 8.5, 16.1, 0.0125, 0.0, 300);
            Check.Bool("motor objects: ... and passed half a tile beside it does not", world.Log.Contains("trigger 53"), false);

            // A fall straight down onto a move trigger fires it on touching down, in the same cell (UW2 level 3, the pit 50/27:
            // Modern would otherwise stand on the teleport trigger; do_zbounce hands the
            // object landed on to do_objhit). Standing on it fires nothing.
            world = new FakeMotionWorld(_context);
            world.AddBody(10, 15, new UWMotionBody { Index = 53, ItemId = UWObjectMechanics.MoveTriggerId, XPos = 4, YPos = 4, ZPos = 16 });
            motor = new UWCharacterMotor(world, props);
            motor.PlaceOnFloor(10.5625, 15.5625);

            double floor = motor.Zf;

            for (int at = 0; at < 60; at++)
                motor.Advance(MotorFrameTicks);

            bool standing = world.Log.Contains("trigger 53");

            motor.Place(10.5625, 15.5625, floor + 0x100);
            motor.Jump(0.0, UWCharacterMotor.FallGravity);

            for (int at = 0; at < 600 && !world.Log.Contains("trigger 53"); at++)
                motor.Advance(MotorFrameTicks);

            bool fired = world.Log.Contains("trigger 53");

            for (int at = 0; at < 600 && !motor.Grounded; at++)
                motor.Advance(MotorFrameTicks);

            // The fall meets it at its top, as the original's set_targz aims, not only on touching down (UW2 level 3's trap
            // floors); the body lands on the floor after it.
            Check.Bool("motor objects: a fall straight onto a move trigger fires it (at its top or on touching down), standing on it does not",
                !standing && fired && motor.Grounded && motor.Zf == floor, true);

            // A step up of one level into tile 11 under a raised gate whose bottom is above the head
            // now but would not be after the step: the step is not taken, the body stays clear of it.
            world = new FakeMotionWorld(_context);
            world.Paint(11, 10, 11, 20, 1, 3, 0);
            world.AddBody(11, 15, new UWMotionBody { Index = 54, ItemId = MotorGate, XPos = 4, YPos = 4, ZPos = 40 });
            motor = MotorObjectRun(world, props, 9.5, 15.5625, 0.0125, 0.0, 300);
            Check.Bool("motor objects: no step up into a raised gate", motor.X < 11.0 + (4.5 / 8.0) - (3.5 / 8.0) && motor.Clearance() >= 0.0, true);
        }

        /// <summary>The motor with the objects placed at (x, y) and walked at (vx, vy) tiles a
        /// tick for frames frames of 144 a second.</summary>
        private static UWCharacterMotor MotorObjectRun(FakeMotionWorld world, UWCommonObjectProperties props, double x, double y,
            double vx, double vy, int frames)
        {
            double maxZ;
            bool airborne;
            double landed;

            return MotorRun(world, x, y, vx, vy, false, 0.0, 0.0, frames, out maxZ, out airborne, out landed, props);
        }
    }
}
