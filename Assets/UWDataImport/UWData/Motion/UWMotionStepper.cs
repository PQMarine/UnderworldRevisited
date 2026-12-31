#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// What the stepper runs: one frame of the player's motion. The host (UWPlayerMovement) sets
    /// the command, runs UWPlayerMotion.Frame and acts on the frame's result; the self-check
    /// records the calls instead.
    /// </summary>
    public interface IUWMotionStepTarget
    {
        /// <summary>Original mode, before each whole step: the host keeps the state the view is
        /// interpolated from (the fine position and the camera yaw before the step).</summary>
        void BeforeStep();

        /// <summary>One frame of the motion: dt PIT ticks in the Original mode, 1/256 ticks
        /// (UWMotionParams.FineTicksPerTick) in the Smooth mode, under command - the held walk,
        /// or the pending jump in its place for this one frame.</summary>
        void RunFrame(int dt, UWPlayerMotion.Command command);
    }

    /// <summary>
    /// HOW MANY MOTION FRAMES A RENDERED FRAME RUNS: the tick
    /// accumulator and the two loops of the motion switch (UWUserSettings.MotionSmooth), engine-free
    /// so that the self-check can drive them with any frame length. The arithmetic is the player
    /// movement host's, operation for operation in float.
    ///
    /// The rendered frame's time comes in fine ticks from the session's clock (UWSessionClock.FrameFineTicks,
    /// 256 to a PIT tick) and is added to the remainder, CAPPED at MaxFrameTicks plus one step: as
    /// the original caps its frame at 0x40 ticks (UWPlayerMotion.MaxFrameTicks), a long frame does not
    /// become a long step and the rest is dropped. A held clock (no time) runs nothing. The remainder stays
    /// a float of PIT ticks; with fine ticks coming in every value in it is an exact 256th.
    ///
    /// ORIGINAL runs whole steps of the chosen frame length (UWUserSettings.OriginalFrameTicks: 4, 8,
    /// 12 or 16 ticks) while the remainder holds one, the view drawn between the last two states
    /// (Alpha). The game rules therefore see the same steps at 30, 60 or 144 frames a second; only
    /// the picture follows the monitor (Docs/DEVIATIONS.md, Rules: no rule hangs on the frame rate).
    ///
    /// SMOOTH (the precision mode's second stage, FineTicks) runs ONE frame per
    /// rendered frame with the time it took in 1/256 ticks; the remainder below a 1/256 tick carries
    /// over, and past MaxFrameTicks the frame is cut and the remainder dropped.
    ///
    /// THE PENDING JUMP: a jump is a press, and a press must wait for a step - with 16-tick steps only every fourth rendered
    /// frame at 60 Hz runs one, and a press in a frame without one would be gone by the next. So the
    /// jump is kept here until the next frame that runs takes it, in place of the held walk for
    /// that one frame; the walk goes on after it.
    /// </summary>
    public sealed class UWMotionStepper
    {
        /// <summary>The PIT ticks not yet handed to a frame.</summary>
        public float Remainder { get; private set; }

        /// <summary>Every fine tick handed in so far (AddFineTicks) - for a check against the clock.</summary>
        public long Fed { get; private set; }

        /// <summary>A jump pressed but not yet taken by a frame (None without one).</summary>
        public UWPlayerMotion.Command PendingJump { get; private set; } = UWPlayerMotion.Command.None;

        /// <summary>The input pressed a jump (Jump or StandingJump): the next frame that runs takes
        /// it. A second press before then replaces the first.</summary>
        public void PressJump(UWPlayerMotion.Command jump)
        {
            PendingJump = jump;
        }

        /// <summary>A modal window holds the controls, or there is no world: the press is dropped.</summary>
        public void DropPendingJump()
        {
            PendingJump = UWPlayerMotion.Command.None;
        }

        /// <summary>The motion was placed (a level entry, a load, a teleport): no time is owed.</summary>
        public void ResetTime()
        {
            Remainder = 0f;
        }

        /// <summary>The step length of the mode: Smooth's step (only the cap uses it there, see the
        /// class), clamped to 1..MaxFrameTicks; Original's frame length as chosen.</summary>
        public static int StepTicks(bool smooth, int smoothStepTicks, int originalFrameTicks)
        {
            if (!smooth)
                return originalFrameTicks;

            if (smoothStepTicks < 1)
                return 1;

            return smoothStepTicks > UWPlayerMotion.MaxFrameTicks ? UWPlayerMotion.MaxFrameTicks : smoothStepTicks;
        }

        /// <summary>
        /// One rendered frame: AddFineTicks, then Run. Returns how many frames ran.
        /// </summary>
        public int Advance(int fineTicks, bool smooth, int stepTicks, UWPlayerMotion.Command held, IUWMotionStepTarget target)
        {
            AddFineTicks(fineTicks, stepTicks);

            return Run(smooth, stepTicks, held, target);
        }

        /// <summary>The rendered frame's time in fine ticks (256 to a PIT tick) onto the remainder, capped (see
        /// the class). The host adds it before it reads the input, as it did before the split: a
        /// placement in between (ResetTime) then drops this frame's time too.</summary>
        public void AddFineTicks(int fineTicks, int stepTicks)
        {
            if (fineTicks > 0)
            {
                Fed += fineTicks;
                Remainder += fineTicks / (float)UWMotionParams.FineTicksPerTick;
            }

            if (Remainder > UWPlayerMotion.MaxFrameTicks + stepTicks)
                Remainder = UWPlayerMotion.MaxFrameTicks + stepTicks;
        }

        /// <summary>Runs the mode's frames on target, with held as the command of every frame but
        /// the one that takes the pending jump. Returns how many frames ran.</summary>
        public int Run(bool smooth, int stepTicks, UWPlayerMotion.Command held, IUWMotionStepTarget target)
        {
            return smooth ? RunSmooth(held, target) : RunOriginal(stepTicks, held, target);
        }

        /// <summary>Original's view: how far between the state before the last step (0) and the
        /// current one (1) the picture is drawn - the remainder over the step.</summary>
        public float Alpha(int stepTicks)
        {
            return Remainder / stepTicks;
        }

        private int RunSmooth(UWPlayerMotion.Command held, IUWMotionStepTarget target)
        {
            int fine = UWRounding.Floor(Remainder * UWMotionParams.FineTicksPerTick);
            int mostFine = UWPlayerMotion.MaxFrameTicks * UWMotionParams.FineTicksPerTick;

            if (fine > mostFine)
            {
                fine = mostFine;
                Remainder = 0f;
            }
            else
                Remainder -= fine / (float)UWMotionParams.FineTicksPerTick;

            if (fine <= 0)
                return 0;

            target.RunFrame(fine, TakeCommand(held));

            return 1;
        }

        private int RunOriginal(int stepTicks, UWPlayerMotion.Command held, IUWMotionStepTarget target)
        {
            int frames = 0;

            while (stepTicks > 0 && Remainder >= stepTicks)
            {
                Remainder -= stepTicks;

                target.BeforeStep();
                target.RunFrame(stepTicks, TakeCommand(held));
                frames++;
            }

            return frames;
        }

        /// <summary>The pending jump takes this one frame in place of the walk, then the walk goes on.</summary>
        private UWPlayerMotion.Command TakeCommand(UWPlayerMotion.Command held)
        {
            if (PendingJump == UWPlayerMotion.Command.None)
                return held;

            UWPlayerMotion.Command jump = PendingJump;

            PendingJump = UWPlayerMotion.Command.None;

            return jump;
        }
    }
}
