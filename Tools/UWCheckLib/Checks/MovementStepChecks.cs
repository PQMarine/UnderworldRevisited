using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Phase E step E4-10 (2026-12-07): the movement's step of the game tick - the input's command walks the motion in
    /// Original's whole steps of 16 ticks, a jump press waits for the next step, a window's block ends the walk and stops
    /// the command while gravity runs on, a run off a ten-step ledge lands with its sound and hurts through the world's
    /// player body, the easy turn snaps onto the eighth and gives the clock its 0x40, the second game's blink holds the
    /// player, and its paralysis takes the easy step.
    /// </summary>
    public static partial class SelfChecks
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

            public void BuildCommand(UWPlayerMotion pOMotion, bool pbEasyHeld, UWMotionStepper pOStepper)
            {
                if (JumpNow)
                {
                    pOStepper.PressJump(UWPlayerMotion.Command.Jump);
                    JumpNow = false;
                }

                if (Walk)
                {
                    pOMotion.MotionCommand = UWPlayerMotion.Command.Walk;
                    pOMotion.Walk = UWPlayerMotion.WalkRun;
                }
            }

            public void EndWalk()
            {
                Ends++;
            }
        }

        private static void fCheckMovementStep(DataImport pOData)
        {
            if (pOData == null)
                return;

            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                foreach (IUWGameProfile lOGame in new IUWGameProfile[] { UWGameProfiles.Uw1, UWGameProfiles.Uw2 })
                {
                    bool lbUw2 = lOGame == UWGameProfiles.Uw2;
                    UWGameSession lOSession = new UWGameSession(lOGame, 1);
                    FakeMotionWorld lOMotionWorld = new FakeMotionWorld();

                    lOMotionWorld.Paint(1, 1, 30, 30, 1, 10, 0);
                    lOMotionWorld.Paint(14, 1, 30, 30, 1, 0, 0);

                    UWPlayerMotion lOMotion = fMakePlayer(lOMotionWorld, pOData, 10, 8);
                    FakeWorld lOWorld = new FakeWorld { Level = new UWLevel(0) { TileData = fOpenMap() }, Data = pOData };
                    TickHostStub lOHost = new TickHostStub { World = lOWorld, Session = lOSession };
                    MovementInputStub lOInput = new MovementInputStub();
                    UWMovementSwitches lOSwitches = new UWMovementSwitches { OriginalFrameTicks = 16, SmoothStepTicks = 4 };
                    List<string> lOSeen = new List<string>();
                    int liSounds = 0;

                    UWGameSession.MakeCurrent(lOSession);
                    lOSession.PlayerState.TakeMotion(lOMotion);
                    lOSession.Movement.LandingSound += (piEffect, piVolume) => liSounds++;
                    lOMotion.CameraYaw = 0x4000;

                    void Frames(string psWhat, int piFrames)
                    {
                        int liRan = 0;
                        int liX = lOMotion.Params.X;

                        for (int liFrame = 0; liFrame < piFrames; liFrame++)
                        {
                            lOSession.BeginFrame(new UWFrameInput(0.0625, false, false));

                            if (lOSession.StepMovement(lOHost, lOSwitches, lOInput))
                                liRan++;

                            lOSession.StepMovementTriggers(lOHost);
                        }

                        lOSeen.Add(psWhat + " ran " + liRan + " moved " + (lOMotion.Params.X - liX) + " z " + lOMotion.Params.Z
                            + (lOMotion.IsAirborne ? " air" : "") + " blows " + lOWorld.Blows.Count + " sounds " + liSounds + " ends " + lOInput.Ends);
                    }

                    Frames("still", 2);
                    lOInput.JumpNow = true;
                    Frames("jump", 30);
                    lOInput.Walk = true;
                    lOSwitches.InputBlocked = true;
                    Frames("blocked", 4);
                    lOSwitches.InputBlocked = false;
                    Frames("run off", 40);
                    lOInput.Walk = false;
                    Frames("landed", 40);

                    long llNow = lOSession.Schedule.Now;
                    bool lbTurned = lOSession.EasyMove(lOHost, UWEasyMovement.CommandTurnRight, false);

                    lOSeen.Add("easy turn " + lbTurned + " yaw " + lOMotion.CameraYaw.ToString("X") + " clock +" + (lOSession.Schedule.Now - llNow)
                        + ", blocked " + lOSession.EasyMove(lOHost, UWEasyMovement.CommandTurnRight, true));

                    lOHost.IsBlinking = true;
                    Frames("blink", 2);
                    lOHost.IsBlinking = false;

                    Check.Str("movement step (" + (lbUw2 ? "UW2" : "UW1") + "): steps run, moved, z, air, blows, landing sounds, walks ended; "
                        + "the easy turn", string.Join(", ", lOSeen),
                        ("still ran 2 moved 0 z 640 blows 0 sounds 0 ends 0, jump ran 30 moved 0 z 640 blows 0 sounds 1 ends 0, "
                            + "blocked ran 4 moved 0 z 640 blows 0 sounds 1 ends 4, run off ran 40 moved 1840 z 28 air blows 0 sounds 1 ends 4, "
                            + (lbUw2
                                ? "landed ran 40 moved 345 z 0 blows 1 sounds 2 ends 4, easy turn True yaw 6000 clock +64, blocked False, "
                                    + "blink ran 0 moved 0 z 0 blows 1 sounds 2 ends 6"
                                : "landed ran 40 moved 25 z 0 blows 1 sounds 2 ends 4, easy turn True yaw 6000 clock +64, blocked False, "
                                    + "blink ran 2 moved 0 z 0 blows 1 sounds 2 ends 4")));
                }
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }
    }
}
