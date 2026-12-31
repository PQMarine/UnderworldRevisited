using System;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PRECISION MODE of the player's motion (UWMotionParams.Precise, the host's Smooth motion):
    /// the core carries the sub-fine fraction and the per-call rules are rates per
    /// original frame, so small steps add up exactly. Checked here: the flag off leaves the
    /// original's call-by-call results alone; with it on the speeds are symmetric and the
    /// step size does not matter (2, 4, 8 and 16 ticks reach the same place), the ramp takes
    /// the original's time whatever the step, the view's displacement per step is even, and
    /// the rules of the original - the ledge at a creep and a run, the fall's damage, the
    /// levitation stop, the slow fall's cap, the water edge, the jump apex - hold.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static UWPlayerMotion MakePrecisePlayer(FakeMotionWorld world, DataImport data, int tileX, int tileY, bool precise)
        {
            UWPlayerMotion player = MakePlayer(world, data, tileX, tileY);

            player.Precise = precise;

            return player;
        }

        /// <summary>Runs ticks of a held command in steps of step ticks.</summary>
        private static void RunTicks(UWPlayerMotion player, UWPlayerMotion.Command command, int walk, int ticks, int step)
        {
            for (int at = 0; at < ticks; at += step)
            {
                player.MotionCommand = command;
                player.Walk = walk;
                player.Frame(step);
            }
        }

        /// <summary>The fine distance a run along the heading covers in ticks after the ramp,
        /// along the axis the heading points at (+-), with the carried fraction.</summary>
        private static float RunDistance(FakeMotionWorld world, DataImport data, int heading, UWPlayerMotion.Command command,
            int ticks, int step, bool precise, out float spread)
        {
            UWPlayerMotion player = MakePrecisePlayer(world, data, 16, 16, precise);

            player.CameraYaw = heading;

            // The ramp first: two original frames' worth beyond the longest ramp.
            RunTicks(player, command, UWPlayerMotion.WalkRun, 256, step);

            // The axis the motion runs along: the heading's, turned a quarter for the slides.
            bool slide = command == UWPlayerMotion.Command.SlideLeft || command == UWPlayerMotion.Command.SlideRight;
            bool headingX = heading == 0x4000 || heading == 0xC000;
            bool alongX = slide ? !headingX : headingX;
            float start = alongX ? player.FineX : player.FineY;
            float last = start;
            float min = float.MaxValue;
            float max = float.MinValue;

            for (int at = 0; at < ticks; at += step)
            {
                player.MotionCommand = command;
                player.Walk = UWPlayerMotion.WalkRun;
                player.Frame(step);

                float now = alongX ? player.FineX : player.FineY;
                float moved = Math.Abs(now - last);

                last = now;
                min = Math.Min(min, moved);
                max = Math.Max(max, moved);
            }

            spread = max - min;

            return Math.Abs(last - start);
        }

        private void CheckPreciseMotion(DataImport data)
        {
            Check.Group("Precise motion (the Smooth mode's precision core)");

            if (data == null || data.GameData.CommonObjectProperties == null)
            {
                Fail("precise motion", "no COMOBJ.DAT");

                return;
            }

            Session.Random.Reseed(47);

            FakeMotionWorld fakeWorld = new FakeMotionWorld(_context);

            // ------------------------------------------------- the speeds: the original drops fractions, the precision mode does not
            float spread;
            float plusY = RunDistance(fakeWorld, data, 0x0000, UWPlayerMotion.Command.Walk, 256, 4, false, out spread);
            float minusY = RunDistance(fakeWorld, data, 0x8000, UWPlayerMotion.Command.Walk, 256, 4, false, out spread);

            ExpectBool("precise: without the flag a 4-tick run along -y is faster than +y (the dropped fraction)", minusY > plusY + 4f, true);

            // 822 / 65536 tile a tick = 822 / 256 fine a tick: 821.9 fine in 256 ticks.
            const float RunPerTick = 822f / 256f;

            plusY = RunDistance(fakeWorld, data, 0x0000, UWPlayerMotion.Command.Walk, 256, 4, true, out spread);
            minusY = RunDistance(fakeWorld, data, 0x8000, UWPlayerMotion.Command.Walk, 256, 4, true, out spread);
            ExpectBool("precise: a run along +y covers 822 / 256 fine a tick within one per cent", Math.Abs(plusY - (RunPerTick * 256f)) < RunPerTick * 2.56f, true);
            ExpectBool("precise: ... and -y the same distance within 2 fine", Math.Abs(plusY - minusY) <= 2f, true);
            ExpectBool("precise: ... evenly, the step's displacement spread below one fine", spread < 1f, true);

            float plusX = RunDistance(fakeWorld, data, 0x0000, UWPlayerMotion.Command.SlideRight, 256, 4, true, out spread);
            float minusX = RunDistance(fakeWorld, data, 0x0000, UWPlayerMotion.Command.SlideLeft, 256, 4, true, out spread);
            ExpectBool("precise: a slide covers 0xEB / 256 fine a tick within one per cent", Math.Abs(plusX - (0xEB / 256f * 256f)) < 0xEB / 100f, true);
            ExpectBool("precise: ... both ways alike within 2 fine", Math.Abs(plusX - minusX) <= 2f, true);

            // Swimming at three tenths: 246 / 256 = 0.96 fine a tick - the DOSBox cycles=max stall.
            FakeMotionWorld pool = new FakeMotionWorld(_context);
            pool.Paint(1, 1, 30, 30, 1, 2, 1);

            UWPlayerMotion swimmer = MakePrecisePlayer(pool, data, 16, 16, false);
            RunTicks(swimmer, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 64, 1);
            float start = swimmer.FineY;
            RunTicks(swimmer, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 128, 1);
            ExpectInt("precise: without the flag a swimmer at one tick a call does not move (0.96 fine truncated)", (int)(swimmer.FineY - start), 0);

            swimmer = MakePrecisePlayer(pool, data, 16, 16, true);
            RunTicks(swimmer, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 64, 1);
            start = swimmer.FineY;
            RunTicks(swimmer, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 128, 1);
            ExpectBool("precise: ... with it he swims 246 / 256 fine a tick", Math.Abs(swimmer.FineY - start - (246f / 256f * 128f)) < 3f, true);

            // ------------------------------------------------- the step size does not matter
            float at2 = RunDistance(fakeWorld, data, 0x0000, UWPlayerMotion.Command.Walk, 256, 2, true, out spread);
            float at8 = RunDistance(fakeWorld, data, 0x0000, UWPlayerMotion.Command.Walk, 256, 8, true, out spread);
            float at16 = RunDistance(fakeWorld, data, 0x0000, UWPlayerMotion.Command.Walk, 256, 16, true, out spread);
            ExpectBool("precise: steps of 2, 4, 8 and 16 ticks cover the same distance within 2 fine",
                Math.Abs(at2 - plusY) <= 2f && Math.Abs(at8 - plusY) <= 2f && Math.Abs(at16 - plusY) <= 2f, true);

            // ------------------------------------------------- the ramp is the original's per second
            UWPlayerMotion precisePlayer = MakePrecisePlayer(fakeWorld, data, 16, 16, true);
            RunTicks(precisePlayer, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 64, 4);
            ExpectInt("precise: after 64 ticks (four original frames) the run is at 4 * 0x60", precisePlayer.Params.Speed, 4 * 0x60);
            RunTicks(precisePlayer, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 96, 4);
            ExpectInt("precise: ... and at 822 after ten", precisePlayer.Params.Speed, 822);

            UWPlayerMotion coarse = MakePrecisePlayer(fakeWorld, data, 16, 16, true);
            RunTicks(coarse, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 64, 16);
            ExpectInt("precise: the same ramp in 16-tick steps", coarse.Params.Speed, 4 * 0x60);

            precisePlayer = MakePrecisePlayer(fakeWorld, data, 16, 16, false);
            RunTicks(precisePlayer, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 64, 4);
            ExpectInt("precise: without the flag the ramp is per call (16 calls reach the run)", precisePlayer.Params.Speed, 822);

            // The Smooth ramp's own frame (RampFrameTicks): 8 reaches the run in 80 ticks, 0 at once.
            precisePlayer = MakePrecisePlayer(fakeWorld, data, 16, 16, true);
            precisePlayer.RampFrameTicks = 8;
            RunTicks(precisePlayer, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 64, 4);
            ExpectInt("precise: a ramp frame of 8 ticks is at 8 * 0x60 after 64 ticks", precisePlayer.Params.Speed, 8 * 0x60);
            RunTicks(precisePlayer, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 16, 4);
            ExpectInt("precise: ... and at the run after 80", precisePlayer.Params.Speed, 822);
            precisePlayer = MakePrecisePlayer(fakeWorld, data, 16, 16, true);
            precisePlayer.RampFrameTicks = 0;
            RunTicks(precisePlayer, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 4, 4);
            ExpectInt("precise: a ramp frame of 0 is the run at once", precisePlayer.Params.Speed, 822);
            RunTicks(precisePlayer, UWPlayerMotion.Command.None, 0, 4, 4);
            ExpectInt("precise: ... and the stop at once", precisePlayer.Params.Speed, 0);

            // ------------------------------------------------- the rules
            CheckLedgeRules(new MotionStepMode
            {
                Name = "precise",
                Make = (world, tileX, tileY) => MakePrecisePlayer(world, data, tileX, tileY, true),
                Run = (player, command, walk, ticks) => RunTicks(player, command, walk, ticks, 4),
                FreeFrame = 4,
                LandFrames = 400,
                FallFrames = 600,
                SlowFallFrames = 400,
                LandsName = "a run goes over it and lands",
                HoverName = "levitating off the ledge hovers",
                HoldsHeight = true
            });

            // ------------------------------------------------- the jump apex: the original's 16-tick arc
            precisePlayer = MakePrecisePlayer(fakeWorld, data, 16, 16, false);
            precisePlayer.MotionCommand = UWPlayerMotion.Command.Jump;
            precisePlayer.Frame(16);

            int maxZ;
            bool sound;
            int apexDamage;
            RunUntilSettled(precisePlayer, 60, out maxZ, out sound, out apexDamage);

            UWPlayerMotion fine = MakePrecisePlayer(fakeWorld, data, 16, 16, true);
            fine.MotionCommand = UWPlayerMotion.Command.Jump;
            fine.Frame(2);

            int fineMax = fine.Params.Z;
            int frames;

            for (frames = 0; frames < 2000 && (fine.Params.Gravity != 0 || fine.IsAirborne); frames++)
            {
                fine.MotionCommand = UWPlayerMotion.Command.None;
                fine.Frame(2);
                fineMax = Math.Max(fineMax, fine.Params.Z);
            }

            ExpectBool("precise: the 2-tick jump peaks where the 16-tick one does (within 6 fine z; measured 290 = 290)", Math.Abs(fineMax - maxZ) <= 6, true);
            ExpectInt("precise: ... and lands on its floor", fine.Params.Z, 0x80);

            CheckFineTicks(data, maxZ);
            CheckIceStrength();
        }

        /// <summary>A player in the precision mode with fine ticks (1/256 tick a unit).</summary>
        private static UWPlayerMotion MakeFinePlayer(FakeMotionWorld world, DataImport data, int tileX, int tileY)
        {
            UWPlayerMotion player = MakePrecisePlayer(world, data, tileX, tileY, true);

            player.FineTicks = true;
            player.RampFrameTicks = 8;

            return player;
        }

        /// <summary>Frames of a frame time in fine ticks (alternating two values for a frame time
        /// that is no whole number) until ticks whole ticks have passed.</summary>
        private static void RunFine(UWPlayerMotion player, UWPlayerMotion.Command command, int walk, int ticks, int fineDtA, int fineDtB)
        {
            long left = (long)ticks * UWMotionParams.FineTicksPerTick;

            for (int at = 0; left > 0; at++)
            {
                // The last frame takes what is left, so the budget is exact.
                int dt = (int)Math.Min(left, (at & 1) == 0 ? fineDtA : fineDtB);

                player.MotionCommand = command;
                player.Walk = walk;
                player.Frame(dt);
                left -= dt;
            }
        }

        /// <summary>
        /// THE SECOND GAME'S ICE in the precision mode: Modern and Smooth must not steer on
        /// ice at full speed, as the original cannot. At a run the original's strength is 0 or less for every
        /// grip, so munge_vectors keeps the old motion; the precision mode gives 0 there, and a small grip
        /// scaled to short frames adds up to the original frame's value.
        /// </summary>
        private static void CheckIceStrength()
        {
            bool allNone = true;

            for (int bits = 0; bits < 7; bits++)
            {
                if (UWPlayerMotion.IceGrip(bits, UWPlayerMotion.BaseForwardSpeed, UWPlayerMotion.BaseForwardSpeed, false) > 0)
                    allNone = false;
            }

            ExpectBool("ice: at the run (0x3AC) no grip steers in the original (strength 0 or less for bits 0-6)", allNone, true);
            ExpectBool("ice: from standing the grip steers (bits 0: 0x18)", UWPlayerMotion.IceGrip(0, 0, 0x60, false) == 0x18, true);

            double carry = 0.0;
            int run = UWPlayerMotion.IceGrip(6, UWPlayerMotion.BaseForwardSpeed, UWPlayerMotion.BaseForwardSpeed, false);
            int sum = 0;

            for (int frame = 0; frame < 64; frame++)
                sum += UWPlayerMotion.IceStrengthPerFrame(run, true, 1.0, ref carry);

            ExpectInt("ice: precise, at the run 64 one-tick frames blend nothing (was 1 a frame)", sum, 0);

            carry = 0.0;
            sum = 0;

            for (int frame = 0; frame < 16; frame++)
                sum += UWPlayerMotion.IceStrengthPerFrame(4, true, 1.0, ref carry);

            ExpectInt("ice: precise, a grip of 4 over 16 one-tick frames adds up to 4 (not 16)", sum, 4);
            ExpectInt("ice: without the precision mode the per-call value", UWPlayerMotion.IceStrengthPerFrame(4, false, 1.0, ref carry), 4);

            // THE ICE GRIP (a gameplay aid): Off the original's, Half at least a sixteenth, Full the whole way.
            ExpectInt("ice grip: Off keeps the original's strength at the run", UWIceGrip.Strength(run, UWIceGripEnum.Off), run);
            ExpectInt("ice grip: Half steers at the run with a sixteenth", UWIceGrip.Strength(run, UWIceGripEnum.Half), UWIceGrip.HalfStrength);
            ExpectInt("ice grip: Half keeps a stronger original grip", UWIceGrip.Strength(0x30, UWIceGripEnum.Half), 0x30);
            ExpectInt("ice grip: Full takes the whole way", UWIceGrip.Strength(run, UWIceGripEnum.Full), UWMotionVariantUw2.MungeFull);
        }

        /// <summary>
        /// THE SECOND STAGE (FineTicks): one call per rendered frame with the frame's real time.
        /// The same places as with 4-tick steps whatever the frame rate - 60 fps (1092.27 fine
        /// ticks, so 1092 and 1093 alternating), 144 (455) and 240 (273) -, the ramp per second,
        /// an even view, and the rules: the ledge at a creep and a run, the fall's damage, the
        /// levitation stop, the slow fall, water, the jump apex of the original.
        /// </summary>
        private void CheckFineTicks(DataImport data, int apex16)
        {
            FakeMotionWorld fakeWorld = new FakeMotionWorld(_context);

            // The reference: the precision mode in 4-tick steps, 256 ticks of running after the ramp.
            UWPlayerMotion reference = MakePrecisePlayer(fakeWorld, data, 16, 16, true);
            reference.RampFrameTicks = 8;
            RunTicks(reference, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 256, 4);
            float start = reference.FineY;
            RunTicks(reference, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 256, 4);
            float referenceDistance = reference.FineY - start;

            int[,] fineRates = { { 1092, 1093 }, { 455, 455 }, { 273, 273 }, { 4096, 4096 } };
            string[] rates = { "60 fps", "144 fps", "240 fps", "16 fps" };

            for (int at = 0; at < rates.Length; at++)
            {
                UWPlayerMotion player = MakeFinePlayer(fakeWorld, data, 16, 16);

                RunFine(player, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 256, fineRates[at, 0], fineRates[at, 1]);

                float from = player.FineY;
                float last = from;
                float min = float.MaxValue;
                float max = float.MinValue;
                long left = 256L * UWMotionParams.FineTicksPerTick;

                for (int frame = 0; left > 0; frame++)
                {
                    int dt = (int)Math.Min(left, (frame & 1) == 0 ? fineRates[at, 0] : fineRates[at, 1]);

                    player.MotionCommand = UWPlayerMotion.Command.Walk;
                    player.Walk = UWPlayerMotion.WalkRun;
                    player.Frame(dt);
                    left -= dt;

                    float moved = (player.FineY - last) / dt;

                    last = player.FineY;
                    min = Math.Min(min, moved);
                    max = Math.Max(max, moved);
                }

                ExpectBool("fine ticks: a run at " + rates[at] + " covers the 4-tick distance within 2 fine", Math.Abs((player.FineY - from) - referenceDistance) <= 2f, true);
                ExpectBool("fine ticks: ... at an even speed per fine tick", (max - min) * fineRates[at, 0] < 1f, true);
            }

            // The ramp per second with the fraction carried: 8 * 0x60 after 64 ticks at 60 fps.
            UWPlayerMotion ramp = MakeFinePlayer(fakeWorld, data, 16, 16);
            RunFine(ramp, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 64, 1092, 1093);
            ExpectBool("fine ticks: the ramp is at 8 * 0x60 after 64 ticks at 60 fps (within 2)", Math.Abs(ramp.Params.Speed - (8 * 0x60)) <= 2, true);
            RunFine(ramp, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 32, 1092, 1093);
            ExpectInt("fine ticks: ... and at the run after 96", ramp.Params.Speed, 822);

            // The rules at 60 fps.
            CheckLedgeRules(new MotionStepMode
            {
                Name = "fine ticks",
                Make = (world, tileX, tileY) => MakeFinePlayer(world, data, tileX, tileY),
                Run = (player, command, walk, ticks) => RunFine(player, command, walk, ticks, 1092, 1093),
                FreeFrame = 1092,
                LandFrames = 2000,
                FallFrames = 3000,
                SlowFallFrames = 2000,
                LandsName = "a run goes over it and lands on floor 0",
                HoverName = "levitating off the ledge hovers at its height",
                HoldsHeight = false
            });

            UWPlayerMotion jump = MakeFinePlayer(fakeWorld, data, 16, 16);
            jump.MotionCommand = UWPlayerMotion.Command.Jump;
            jump.Frame(1092);

            int apex = jump.Params.Z;
            int frames;

            for (frames = 0; frames < 2000 && (jump.Params.Gravity != 0 || jump.IsAirborne); frames++)
            {
                jump.MotionCommand = UWPlayerMotion.Command.None;
                jump.Frame(1092);
                apex = Math.Max(apex, jump.Params.Z);
            }

            ExpectBool("fine ticks: the jump at 60 fps peaks where the original's does (within 6 fine z)", Math.Abs(apex - apex16) <= 6, true);
            ExpectInt("fine ticks: ... and lands on its floor", jump.Params.Z, 0x80);
        }

        /// <summary>
        /// One step mode of the rules both precision stages are held to: its name in the
        /// expectations, the player it makes, how a held command runs for a number of whole
        /// ticks, the time of one frame without a command and how many of them a landing may
        /// take, and the two expectations whose wording differs. The original's call-by-call mode
        /// (PlayerMotionChecks) pins more per frame and keeps its own sequence.
        /// </summary>
        private sealed class MotionStepMode
        {
            public string Name;

            /// <summary>A player on the world at a tile centre.</summary>
            public Func<FakeMotionWorld, int, int, UWPlayerMotion> Make;

            /// <summary>Command, walk, whole ticks.</summary>
            public Action<UWPlayerMotion, UWPlayerMotion.Command, int, int> Run;

            /// <summary>The time of one frame without a command, in the mode's own units.</summary>
            public int FreeFrame;

            public int LandFrames;

            public int FallFrames;

            public int SlowFallFrames;

            public string LandsName;

            public string HoverName;

            /// <summary>Whether the stop of the levitation is followed by a second that keeps the height.</summary>
            public bool HoldsHeight;
        }

        /// <summary>A player of the mode two tiles before the edge at 12, facing +x.</summary>
        private static UWPlayerMotion FacingTheEdge(MotionStepMode mode, FakeMotionWorld world)
        {
            UWPlayerMotion player = mode.Make(world, 10, 8);

            player.CameraYaw = 0x4000;

            return player;
        }

        /// <summary>
        /// The rules the user confirmed, in one step mode: the two-step ledge held at a creep and
        /// run over, a ten-step fall that hurts, levitation off the ledge with fly up and the stop,
        /// slow fall at its cap, and walking into water.
        /// </summary>
        private void CheckLedgeRules(MotionStepMode mode)
        {
            string prefix = mode.Name + ": ";
            FakeMotionWorld ledge = new FakeMotionWorld(_context);
            ledge.Paint(12, 1, 30, 30, 1, 0, 0);

            UWPlayerMotion player = FacingTheEdge(mode, ledge);
            mode.Run(player, UWPlayerMotion.Command.Walk, 0x18, 1600);
            ExpectBool(prefix + "a creep holds at the two-step ledge", player.Params.X < (12 << 8) + 0x48 && player.Params.Gravity == 0, true);

            player = FacingTheEdge(mode, ledge);
            mode.Run(player, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 400);

            int frames = 0;

            for (; frames < mode.LandFrames && (player.Params.Gravity != 0 || player.IsAirborne); frames++)
            {
                player.MotionCommand = UWPlayerMotion.Command.None;
                player.Frame(mode.FreeFrame);
            }

            ExpectBool(prefix + mode.LandsName, frames < mode.LandFrames && player.Params.Z == 0, true);

            FakeMotionWorld high = new FakeMotionWorld(_context);
            high.Paint(1, 1, 30, 30, 1, 10, 0);
            high.Paint(12, 1, 30, 30, 1, 0, 0);
            player = FacingTheEdge(mode, high);
            mode.Run(player, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 400);

            int damage = 0;

            for (frames = 0; frames < mode.FallFrames && (player.Params.Gravity != 0 || player.IsAirborne); frames++)
            {
                player.MotionCommand = UWPlayerMotion.Command.None;
                player.Frame(mode.FreeFrame);
                damage = Math.Max(damage, player.Last.FallDamage);
            }

            ExpectBool(prefix + "a ten-step fall hurts", damage > 3, true);

            player = FacingTheEdge(mode, ledge);
            player.Abilities = UWPlayerMotion.AbilityLevitate;
            mode.Run(player, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 400);
            ExpectBool(prefix + mode.HoverName, player.Params.X >= (12 << 8) && player.Params.Gravity == 0 && player.Params.Z == 0x80, true);
            mode.Run(player, UWPlayerMotion.Command.FlyUp, 0, 32);
            ExpectBool(prefix + "fly up rises", player.Params.Vz > 0, true);
            mode.Run(player, UWPlayerMotion.Command.None, 0, 256);
            ExpectInt(prefix + "letting go stops within a second", player.Params.Vz, 0);

            if (mode.HoldsHeight)
            {
                int held = player.Params.Z;
                mode.Run(player, UWPlayerMotion.Command.None, 0, 256);
                ExpectInt(prefix + "... and holds the height", player.Params.Z, held);
            }

            player = FacingTheEdge(mode, ledge);
            player.Abilities = UWPlayerMotion.AbilitySlowFall;
            mode.Run(player, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 400);

            bool capped = true;

            for (frames = 0; frames < mode.SlowFallFrames && player.Params.Gravity != 0; frames++)
            {
                player.MotionCommand = UWPlayerMotion.Command.None;
                player.Frame(mode.FreeFrame);

                if (player.Params.Vz < -0x5E - 16)
                    capped = false;
            }

            ExpectBool(prefix + "slow fall stays at the cap", capped, true);
            ExpectInt(prefix + "... and takes the momentum", player.Params.Speed, 0);

            FakeMotionWorld shore = new FakeMotionWorld(_context);
            shore.Paint(12, 1, 30, 30, 1, 2, 1);
            player = FacingTheEdge(mode, shore);
            mode.Run(player, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 640);
            ExpectInt(prefix + "walking into water swims", (int)player.CurrentState, (int)UWPlayerMotion.State.Swimming);
        }
    }
}
