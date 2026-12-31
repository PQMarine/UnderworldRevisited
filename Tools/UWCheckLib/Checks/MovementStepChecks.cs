using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The movement's step of the game tick - the input's command walks the motion in
    /// Original's whole steps of 16 ticks, a jump press waits for the next step, a window's block ends the walk and stops
    /// the command while gravity runs on, a run off a ten-step ledge lands with its sound and hurts through the world's
    /// player body, the easy turn snaps onto the eighth and gives the clock its 0x40, the second game's blink holds the
    /// player, and its paralysis takes the easy step.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private sealed class MovementInputStub : IUWMovementInput
        {
            public bool Walk;

            public bool JumpNow;

            public int Ends;

            public bool ReadEasyMovement()
            {
                return false;
            }

            public void BuildCommand(UWPlayerMotion motion, bool easyHeld, UWMotionStepper stepper)
            {
                if (JumpNow)
                {
                    stepper.PressJump(UWPlayerMotion.Command.Jump);
                    JumpNow = false;
                }

                if (Walk)
                {
                    motion.MotionCommand = UWPlayerMotion.Command.Walk;
                    motion.Walk = UWPlayerMotion.WalkRun;
                }
            }

            public void EndWalk()
            {
                Ends++;
            }
        }

        private void CheckMovementStep(DataImport data)
        {
            if (data == null)
                return;

            UWGameSession before = Session;

            try
            {
                foreach (IUWGameProfile game in new IUWGameProfile[] { UWGameProfiles.Uw1, UWGameProfiles.Uw2 })
                {
                    bool isUw2 = game == UWGameProfiles.Uw2;
                    UWGameSession session = new UWGameSession(game, 1);
                    FakeMotionWorld motionWorld = new FakeMotionWorld(_context);

                    motionWorld.Paint(1, 1, 30, 30, 1, 10, 0);
                    motionWorld.Paint(14, 1, 30, 30, 1, 0, 0);

                    UWPlayerMotion motion = MakePlayer(motionWorld, data, 10, 8);
                    FakeWorld world = new FakeWorld(_context) { Level = new UWLevel(0) { TileData = OpenMap() }, Data = data };
                    TickStub tick = new TickStub { World = world, Session = session };
                    MovementInputStub input = new MovementInputStub();
                    UWMovementSwitches switches = new UWMovementSwitches { OriginalFrameTicks = 16, SmoothStepTicks = 4 };
                    List<string> seen = new List<string>();
                    int sounds = 0;

                    Session = session;
                    session.PlayerState.TakeMotion(motion);
                    session.Movement.LandingSound += (effect, volume) => sounds++;
                    motion.CameraYaw = 0x4000;

                    void Frames(string what, int frames)
                    {
                        int ran = 0;
                        int x = motion.Params.X;

                        for (int frame = 0; frame < frames; frame++)
                        {
                            session.BeginFrame(new UWFrameInput(0.0625, false, false));

                            if (session.StepMovement(switches, input))
                                ran++;

                            session.StepMovementTriggers();
                        }

                        seen.Add(what + " ran " + ran + " moved " + (motion.Params.X - x) + " z " + motion.Params.Z
                            + (motion.IsAirborne ? " air" : "") + " blows " + world.BlowLines.Count + " sounds " + sounds + " ends " + input.Ends);
                    }

                    Frames("still", 2);
                    input.JumpNow = true;
                    Frames("jump", 30);
                    input.Walk = true;
                    switches.InputBlocked = true;
                    Frames("blocked", 4);
                    switches.InputBlocked = false;
                    Frames("run off", 40);
                    input.Walk = false;
                    Frames("landed", 40);

                    long now = session.Schedule.Now;
                    bool turned = session.EasyMove(UWEasyMovement.CommandTurnRight, false);

                    seen.Add("easy turn " + turned + " yaw " + motion.CameraYaw.ToString("X") + " clock +" + (session.Schedule.Now - now)
                        + ", blocked " + session.EasyMove(UWEasyMovement.CommandTurnRight, true));

                    tick.IsBlinking = true;
                    Frames("blink", 2);
                    tick.IsBlinking = false;

                    Check.Str("movement step (" + (isUw2 ? "UW2" : "UW1") + "): steps run, moved, z, air, blows, landing sounds, walks ended; "
                        + "the easy turn", string.Join(", ", seen),
                        ("still ran 2 moved 0 z 640 blows 0 sounds 0 ends 0, jump ran 30 moved 0 z 640 blows 0 sounds 1 ends 0, "
                            + "blocked ran 4 moved 0 z 640 blows 0 sounds 1 ends 4, run off ran 40 moved 1840 z 28 air blows 0 sounds 1 ends 4, "
                            + (isUw2
                                ? "landed ran 40 moved 345 z 0 blows 1 sounds 2 ends 4, easy turn True yaw 6000 clock +64, blocked False, "
                                    + "blink ran 0 moved 0 z 0 blows 1 sounds 2 ends 6"
                                : "landed ran 40 moved 25 z 0 blows 1 sounds 2 ends 4, easy turn True yaw 6000 clock +64, blocked False, "
                                    + "blink ran 2 moved 0 z 0 blows 1 sounds 2 ends 4")));
                }
            }
            finally
            {
                Session = before;
            }
        }
    }
}
