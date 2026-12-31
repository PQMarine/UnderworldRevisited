using System;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// UWMotionStepper, the host's tick accumulator and the two
    /// loops of the motion switch. Pinned: Original runs whole steps of its frame length, the same
    /// number at any frame rate (Docs/DEVIATIONS.md, Rules), each after the host kept its
    /// interpolation state; a long frame is capped at MaxFrameTicks plus a step; a held clock runs
    /// nothing; Smooth runs one frame per rendered frame in 1/256 ticks with the remainder carried
    /// and cut past MaxFrameTicks; a jump pressed in a frame without a step waits for the next one
    /// and takes exactly one frame. With the game data the real motion walks through the stepper:
    /// the same place at 32, 64 and 128 frames a second, and a pressed jump leaves the ground.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>frames rendered frames of 1/fps seconds; returns the frames the motion ran.</summary>
        private static int Advance(UWMotionStepper stepper, int fps, int frames, bool smooth, int step,
            UWPlayerMotion.Command held, IUWMotionStepTarget target)
        {
            int ran = 0;

            // The frames' lengths in fine ticks (65536 a second) without a rounding: frame n ends at n * 65536 / fps.
            for (int at = 0; at < frames; at++)
                ran += stepper.Advance((int)(((at + 1L) * 65536 / fps) - ((long)at * 65536 / fps)), smooth, step, held, target);

            return ran;
        }

        /// <summary>One frame of seconds in fine ticks (65536 a second), as the session clock's first frame gives it.</summary>
        private static int Fine(double seconds)
        {
            return (int)Math.Floor(seconds * 65536.0);
        }

        private static void CheckMotionStepper()
        {
            Check.Group("Motion stepper (UWMotionStepper - cleanup step 4.7)");

            CheckStepperOriginal();
            CheckStepperSmooth();
            CheckStepperJump();
        }

        private static void CheckStepperOriginal()
        {
            // The same steps at any frame rate: one second at 32, 64 and 128 fps (exact in float).
            foreach (int fps in new[] { 32, 64, 128 })
            {
                UWMotionStepper stepper = new UWMotionStepper();
                RecordingStepTarget target = new RecordingStepTarget();

                ExpectInt("original: one second at " + fps + " fps runs 32 steps of 8 ticks",
                    Advance(stepper, fps, fps, false, 8, UWPlayerMotion.Command.Walk, target), 32);
                ExpectInt("original: ... 256 ticks in all at " + fps + " fps", target.TotalDt, 256);
            }

            // And within a step at the usual rates.
            foreach (int fps in new[] { 30, 60, 144, 240 })
            {
                UWMotionStepper stepper = new UWMotionStepper();
                RecordingStepTarget target = new RecordingStepTarget();
                int steps = Advance(stepper, fps, fps * 4, false, 16, UWPlayerMotion.Command.Walk, target);

                ExpectBool("original: four seconds at " + fps + " fps run 64 steps of 16 ticks (within one)",
                    Math.Abs(steps - 64) <= 1, true);
            }

            UWMotionStepper order = new UWMotionStepper();
            RecordingStepTarget orderTarget = new RecordingStepTarget();

            order.Advance(Fine(1.0 / 16.0), false, 4, UWPlayerMotion.Command.Walk, orderTarget);
            ExpectBool("original: a 1/16 s frame runs four 4-tick steps, each after the host kept its view state",
                string.Join(",", orderTarget.Calls) == "before,frame,before,frame,before,frame,before,frame", true);
            ExpectInt("original: ... all with the held walk", orderTarget.Count(UWPlayerMotion.Command.Walk), 4);

            UWMotionStepper few = new UWMotionStepper();
            RecordingStepTarget fewTarget = new RecordingStepTarget();

            ExpectInt("original: a 1/60 s frame runs no 16-tick step", few.Advance(Fine(1.0 / 60.0), false, 16,
                UWPlayerMotion.Command.Walk, fewTarget), 0);
            ExpectBool("original: ... and keeps the 4.27 ticks", few.Remainder == 1092f / 256f, true);
            ExpectBool("original: ... the view drawn that far towards the next step",
                few.Alpha(16) == 1092f / 256f / 16f, true);

            UWMotionStepper longStepper = new UWMotionStepper();
            RecordingStepTarget longTarget = new RecordingStepTarget();

            ExpectInt("original: a one-second hitch runs at most (0x40 + 8) / 8 = 9 steps",
                longStepper.Advance(Fine(1.0), false, 8, UWPlayerMotion.Command.Walk, longTarget), 9);
            ExpectBool("original: ... and drops the rest", longStepper.Remainder == 0f, true);

            UWMotionStepper held = new UWMotionStepper();
            RecordingStepTarget heldTarget = new RecordingStepTarget();

            held.Advance(Fine(1.0 / 60.0), false, 8, UWPlayerMotion.Command.Walk, heldTarget);

            float before = held.Remainder;

            ExpectInt("original: a held clock runs nothing", held.Advance(0, false, 8, UWPlayerMotion.Command.Walk, heldTarget), 0);
            ExpectBool("original: ... and owes nothing new", held.Remainder == before, true);

            held.ResetTime();
            ExpectBool("original: a placement clears what was owed", held.Remainder == 0f, true);

            ExpectInt("step: Original takes the chosen frame length", UWMotionStepper.StepTicks(false, 4, 12), 12);
            ExpectInt("step: Smooth takes its own step", UWMotionStepper.StepTicks(true, 4, 12), 4);
            ExpectInt("step: ... at least one tick", UWMotionStepper.StepTicks(true, 0, 12), 1);
            ExpectInt("step: ... at most MaxFrameTicks", UWMotionStepper.StepTicks(true, 100, 12), UWPlayerMotion.MaxFrameTicks);
        }

        private static void CheckStepperSmooth()
        {
            UWMotionStepper stepper = new UWMotionStepper();
            RecordingStepTarget target = new RecordingStepTarget();

            ExpectInt("smooth: a rendered frame runs one motion frame", stepper.Advance(Fine(1.0 / 60.0), true, 4,
                UWPlayerMotion.Command.Walk, target), 1);
            ExpectInt("smooth: ... of 1/60 s in 1/256 ticks, floored", target.Dts[0], (int)Math.Floor((256f / 60f) * 256f));
            ExpectBool("smooth: ... without a step's view state", target.Calls.Contains("before"), false);

            Advance(stepper, 60, 59, true, 4, UWPlayerMotion.Command.Walk, target);
            ExpectInt("smooth: one second at 60 fps runs 60 frames", target.Dts.Count, 60);
            ExpectBool("smooth: ... 256 ticks of 1/256 in all, the remainder carried (within 2)",
                Math.Abs(target.TotalDt - (256 * UWMotionParams.FineTicksPerTick)) <= 2, true);

            UWMotionStepper stepper144 = new UWMotionStepper();
            RecordingStepTarget target144 = new RecordingStepTarget();

            Advance(stepper144, 144, 144, true, 4, UWPlayerMotion.Command.Walk, target144);
            ExpectBool("smooth: ... and the same at 144 fps (within 2)",
                Math.Abs(target144.TotalDt - (256 * UWMotionParams.FineTicksPerTick)) <= 2, true);

            UWMotionStepper longStepper = new UWMotionStepper();
            RecordingStepTarget longTarget = new RecordingStepTarget();

            longStepper.Advance(Fine(1.0), true, 4, UWPlayerMotion.Command.Walk, longTarget);
            ExpectInt("smooth: a one-second hitch is cut to MaxFrameTicks", longTarget.Dts[0],
                UWPlayerMotion.MaxFrameTicks * UWMotionParams.FineTicksPerTick);
            ExpectBool("smooth: ... and drops the rest", longStepper.Remainder == 0f, true);

            UWMotionStepper held = new UWMotionStepper();
            RecordingStepTarget heldTarget = new RecordingStepTarget();

            ExpectInt("smooth: a held clock runs nothing", held.Advance(0, true, 4, UWPlayerMotion.Command.Walk, heldTarget), 0);
        }

        private static void CheckStepperJump()
        {
            UWMotionStepper stepper = new UWMotionStepper();
            RecordingStepTarget target = new RecordingStepTarget();

            // 16-tick steps at 60 fps: the first three frames run none.
            stepper.PressJump(UWPlayerMotion.Command.Jump);
            Advance(stepper, 60, 3, false, 16, UWPlayerMotion.Command.Walk, target);
            ExpectInt("jump: pressed in frames without a step it waits", (int)stepper.PendingJump, (int)UWPlayerMotion.Command.Jump);

            stepper.Advance(0, false, 16, UWPlayerMotion.Command.Walk, target);
            ExpectInt("jump: ... a held clock keeps it", (int)stepper.PendingJump, (int)UWPlayerMotion.Command.Jump);

            Advance(stepper, 60, 8, false, 16, UWPlayerMotion.Command.Walk, target);
            ExpectBool("jump: the next step takes it", target.Commands.Count >= 2 && target.Commands[0] == UWPlayerMotion.Command.Jump, true);
            ExpectInt("jump: ... in place of the walk for exactly one frame", target.Count(UWPlayerMotion.Command.Jump), 1);
            ExpectInt("jump: ... the walk goes on after it", (int)target.Commands[1], (int)UWPlayerMotion.Command.Walk);
            ExpectInt("jump: ... and it is gone", (int)stepper.PendingJump, (int)UWPlayerMotion.Command.None);

            UWMotionStepper many = new UWMotionStepper();
            RecordingStepTarget manyTarget = new RecordingStepTarget();

            many.PressJump(UWPlayerMotion.Command.StandingJump);
            many.Advance(Fine(1.0 / 16.0), false, 4, UWPlayerMotion.Command.None, manyTarget);
            ExpectInt("jump: of four steps in one frame only the first jumps", manyTarget.Count(UWPlayerMotion.Command.StandingJump), 1);
            ExpectInt("jump: ... the first", (int)manyTarget.Commands[0], (int)UWPlayerMotion.Command.StandingJump);

            UWMotionStepper smooth = new UWMotionStepper();
            RecordingStepTarget smoothTarget = new RecordingStepTarget();

            smooth.PressJump(UWPlayerMotion.Command.Jump);
            Advance(smooth, 60, 2, true, 4, UWPlayerMotion.Command.Walk, smoothTarget);
            ExpectBool("jump: Smooth takes it with the next frame, then walks",
                smoothTarget.Commands[0] == UWPlayerMotion.Command.Jump && smoothTarget.Commands[1] == UWPlayerMotion.Command.Walk, true);

            UWMotionStepper dropped = new UWMotionStepper();

            dropped.PressJump(UWPlayerMotion.Command.Jump);
            dropped.DropPendingJump();
            ExpectInt("jump: a window taking the controls drops it", (int)dropped.PendingJump, (int)UWPlayerMotion.Command.None);
        }

        /// <summary>The real motion through the stepper (needs COMOBJ.DAT).</summary>
        private void CheckMotionStepperWalk(DataImport data)
        {
            Check.Group("Motion stepper with the motion (cleanup step 4.7)");

            if (data == null || data.GameData.CommonObjectProperties == null)
            {
                Fail("motion stepper", "no COMOBJ.DAT");

                return;
            }

            Session.Random.Reseed(31);

            int firstY = -1;
            bool same = true;

            foreach (int fps in new[] { 32, 64, 128 })
            {
                UWPlayerMotion player = MakePlayer(new FakeMotionWorld(_context), data, 8, 4);
                UWMotionStepper stepper = new UWMotionStepper();
                MotionStepTarget target = new MotionStepTarget(player);

                player.MotionCommand = UWPlayerMotion.Command.Walk;
                player.Walk = UWPlayerMotion.WalkRun;
                Advance(stepper, fps, fps, false, 8, UWPlayerMotion.Command.Walk, target);

                if (firstY < 0)
                    firstY = player.Params.Y;
                else if (player.Params.Y != firstY)
                    same = false;
            }

            ExpectBool("walk: a second's run in Original ends on the same unit at 32, 64 and 128 fps", same, true);
            ExpectBool("walk: ... and has moved", firstY > (4 << 8) + 0x80, true);

            UWPlayerMotion jumper = MakePlayer(new FakeMotionWorld(_context), data, 8, 8);
            UWMotionStepper jumpStepper = new UWMotionStepper();
            MotionStepTarget jumpTarget = new MotionStepTarget(jumper);

            jumpStepper.PressJump(UWPlayerMotion.Command.StandingJump);
            Advance(jumpStepper, 60, 1, false, 16, UWPlayerMotion.Command.None, jumpTarget);
            ExpectBool("jump: still on the ground in a frame without a step", jumper.IsAirborne, false);
            Advance(jumpStepper, 60, 3, false, 16, UWPlayerMotion.Command.None, jumpTarget);
            ExpectBool("jump: ... off it after the next step", jumper.IsAirborne || jumper.Params.Vz > 0, true);
        }
    }
}
