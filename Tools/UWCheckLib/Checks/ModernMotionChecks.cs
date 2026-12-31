using System;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// MODERN THROUGH THE PLAYER'S MOTION: UWPlayerMotion with Modern set, frames of 60 a second as the host runs it,
    /// the motor doing the motion and the shared part the rest. The rules every mode is held to (PreciseMotionChecks'
    /// ledge rules: a creep holds at a ledge, a run goes over and lands, a ten-step fall hurts, levitation hovers
    /// and flies, slow fall at its cap, walking into water swims), then what is Modern's own: the
    /// slide along a wall without the view turning, back and the sides at three quarters of the
    /// forward speed, the jump's apex as the original's, a placement from outside taken over, the
    /// easy step asking the motor, a move trigger reaching the world.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const int ModernFrameA = 1092;

        private const int ModernFrameB = 1093;

        private void CheckModernMotion(DataImport data)
        {
            Check.Group("Modern motion through UWPlayerMotion (the character motor in the game's frame, M4)");

            CheckLedgeRules(new MotionStepMode
            {
                Name = "modern",
                Make = (world, tileX, tileY) => MakeModernPlayer(world, data, tileX, tileY),
                Run = (player, command, walk, ticks) => RunFine(player, command, walk, ticks, ModernFrameA, ModernFrameB),
                FreeFrame = ModernFrameA,
                LandFrames = 2000,
                FallFrames = 3000,
                SlowFallFrames = 2000,
                LandsName = "a run goes over it and lands on floor 0",
                HoverName = "levitating off the ledge hovers at its height",
                HoldsHeight = false
            });

            // A wall at y 20, met at 30 degrees: the body slides along it, the view stays.
            FakeMotionWorld testWorld = new FakeMotionWorld(_context);
            testWorld.Paint(1, 20, 30, 20, 0, 2, 0);

            UWPlayerMotion testPlayer = MakeModernPlayer(testWorld, data, 8, 18);
            int yaw = 0x4000 - 0x1555;
            bool deflected = false;

            testPlayer.CameraYaw = yaw;

            for (int at = 0; at < 240; at++)
            {
                testPlayer.MotionCommand = UWPlayerMotion.Command.Walk;
                testPlayer.Walk = UWPlayerMotion.WalkRun;
                testPlayer.Frame((at & 1) == 0 ? ModernFrameA : ModernFrameB);
                deflected |= testPlayer.Last.Deflected;
            }

            Check.Bool("modern: along a wall, the view stays where it looks", testPlayer.CameraYaw == yaw && !deflected, true);
            Check.Bool("modern: ... at the wall and on along it", testPlayer.FineY > (20 << 8) - 0x45 && testPlayer.FineX > (12 << 8), true);

            // Back and the sides at three quarters of the walk forward (decision 1).
            double forward = ModernDistance(data, UWPlayerMotion.Command.Walk);

            Check.Near("modern: back at three quarters of forward", ModernDistance(data, UWPlayerMotion.Command.Back) / forward, 0.75, 0.01);
            Check.Near("modern: a side step at three quarters of forward", ModernDistance(data, UWPlayerMotion.Command.SlideRight) / forward, 0.75, 0.01);

            // The slow walk slows back and the sides alike; without a walk value (the classic
            // scheme's keys) they run at three quarters of the run.
            double slow = ModernDistance(data, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkSlow);

            Check.Bool("modern: the slow walk is slower forward", slow < forward * 0.6, true);
            Check.Near("modern: ... back at three quarters of it", ModernDistance(data, UWPlayerMotion.Command.Back, UWPlayerMotion.WalkSlow) / slow, 0.75, 0.02);
            Check.Near("modern: ... a side step at three quarters of it", ModernDistance(data, UWPlayerMotion.Command.SlideLeft, UWPlayerMotion.WalkSlow) / slow, 0.75, 0.02);
            Check.Near("modern: a side step without a walk value at three quarters of the run", ModernDistance(data, UWPlayerMotion.Command.SlideLeft, 0) / forward, 0.75, 0.01);

            // The jump from standing: its apex as the original's within 6 fine z, down on its floor.
            testWorld = new FakeMotionWorld(_context);
            testPlayer = MakeModernPlayer(testWorld, data, 16, 16);
            testPlayer.MotionCommand = UWPlayerMotion.Command.Jump;
            testPlayer.Frame(ModernFrameA);

            int apex = testPlayer.Params.Z;
            int damage = 0;
            int frames;

            for (frames = 0; frames < 2000 && (testPlayer.Params.Gravity != 0 || testPlayer.IsAirborne); frames++)
            {
                testPlayer.MotionCommand = UWPlayerMotion.Command.None;
                testPlayer.Frame(ModernFrameA);
                apex = Math.Max(apex, testPlayer.Params.Z);
                damage = Math.Max(damage, testPlayer.Last.FallDamage);
            }

            UWPlayerMotion original = MakePrecisePlayer(new FakeMotionWorld(_context), data, 16, 16, false);

            Check.Bool("modern: the jump's apex within 6 fine z of the original's", Math.Abs(apex - CoreJump(original, 8)) <= 6, true);
            Check.Bool("modern: ... down on its floor without damage", testPlayer.Params.Z == 0x80 && damage == 0, true);

            // A placement from outside (a teleport, a load) is where the next frame goes on from.
            testPlayer.PlaceAt((20 << 8) + 0x80, (10 << 8) + 0x80, 0x80, 0);
            RunFine(testPlayer, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 32, ModernFrameA, ModernFrameB);
            Check.Bool("modern: a placement from outside is taken over", testPlayer.TileX == 20 && testPlayer.Params.Y > (10 << 8) + 0x80, true);

            // The easy step asks the motor: half a tile in the open, refused into a wall.
            testWorld = new FakeMotionWorld(_context);
            testWorld.Paint(1, 20, 30, 20, 0, 2, 0);
            testPlayer = MakeModernPlayer(testWorld, data, 8, 10);
            Check.Bool("modern: the easy step in the open", testPlayer.EasyStep(UWEasyMovement.CommandStepForward, 0) && testPlayer.Params.Y == (10 << 8) + 0x80 + 0x80, true);
            testPlayer.PlaceAt((8 << 8) + 0x80, (19 << 8) + 0x66, 0x80, 0);
            Check.Bool("modern: ... refused into a wall", testPlayer.EasyStep(UWEasyMovement.CommandStepForward, 0), false);

            // A BRIDGE OVER WATER (SAVE3 level 3 at 32/16): the bridge's top at the
            // height of the floor before it, one level over the water - walked across, never swum.
            testWorld = new FakeMotionWorld(_context);
            testWorld.Paint(1, 1, 30, 30, 1, 12, 0);
            testWorld.Paint(1, 16, 30, 17, 1, 11, 1);
            testWorld.AddBody(16, 16, new UWMotionBody { Index = 61, ItemId = MotorBridge, XPos = 0, YPos = 0, ZPos = 94 });
            testWorld.AddBody(16, 17, new UWMotionBody { Index = 62, ItemId = MotorBridge, XPos = 0, YPos = 0, ZPos = 94 });
            testPlayer = MakeModernPlayer(testWorld, data, 16, 14);
            testPlayer.CameraYaw = 0;

            bool swam = false;

            for (int at = 0; at < 200; at++)
            {
                testPlayer.MotionCommand = UWPlayerMotion.Command.Walk;
                testPlayer.Walk = UWPlayerMotion.WalkRun;
                testPlayer.Frame((at & 1) == 0 ? ModernFrameA : ModernFrameB);
                swam |= testPlayer.CurrentState != UWPlayerMotion.State.Normal;

            }

            Check.Bool("modern: a bridge over water is walked across, not swum", !swam && testPlayer.TileY >= 18, true);

            // The same on the real level: SAVE3's spot (level 3, from 32/15 fine 95/133 north over the
            // bridge on 32/16 and 32/17).
            if (data.Session.World.Levels != null && data.Session.World.Levels.Count >= 3)
            {
                LevelMotionWorld level = new LevelMotionWorld(_context, data.Session.World.Levels[2], data.GameData.Terrain, 1);
                UWPlayerMotion real = new UWPlayerMotion(level, data.GameData.CommonObjectProperties);

                real.PlaceInTile(32, 15);
                real.PlaceAt((32 << 8) + 95, (15 << 8) + 133, real.Params.Z, 428);
                real.Precise = true;
                real.FineTicks = true;
                real.Modern = true;
                real.RampFrameTicks = 0;

                bool realSwam = false;

                for (int at = 0; at < 200; at++)
                {
                    real.MotionCommand = UWPlayerMotion.Command.Walk;
                    real.Walk = UWPlayerMotion.WalkRun;
                    real.Frame((at & 1) == 0 ? ModernFrameA : ModernFrameB);
                    realSwam |= real.CurrentState != UWPlayerMotion.State.Normal;
                }

                Check.Bool("modern: SAVE3's bridge on level 3 (32/16, 32/17) walked across, not swum", !realSwam && real.TileY >= 18, true);
            }

            // A move trigger walked through reaches the world.
            testWorld = new FakeMotionWorld(_context);
            testWorld.AddBody(10, 8, new UWMotionBody { Index = 60, ItemId = UWObjectMechanics.MoveTriggerId, XPos = 4, YPos = 4, ZPos = 16 });
            testPlayer = MakeModernPlayer(testWorld, data, 8, 8);
            testPlayer.CameraYaw = 0x4000;
            RunFine(testPlayer, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 256, ModernFrameA, ModernFrameB);
            Check.Bool("modern: a move trigger walked through reaches the world", testWorld.Log.Contains("trigger 60"), true);

            CheckModernLedges(data);
            CheckModernWallImpact(data);
            CheckModernFallIntoWater(data);
        }

        /// <summary>
        /// A FALL INTO WATER STOPS DEAD WITHOUT DAMAGE (UW2: a teleport's falling arrival over water must not hurt in
        /// Modern, as in Classic and the original; do_zbounce's water case). A run off a ledge twelve levels
        /// high: onto dry floor it hurts in both, into water in neither.
        /// </summary>
        private void CheckModernFallIntoWater(DataImport data)
        {
            Session.Random.Use(new FixedRandomSource(false));

            try
            {
                string result = "";

                foreach (bool modern in new[] { false, true })
                {
                    foreach (int terrain in new[] { 0, 1 })
                    {
                        FakeMotionWorld world = new FakeMotionWorld(_context);

                        world.Paint(1, 1, 11, FakeMotionWorld.Size - 2, 1, 12, 0);
                        world.Paint(12, 1, FakeMotionWorld.Size - 2, FakeMotionWorld.Size - 2, 1, 0, terrain);

                        UWPlayerMotion player = modern ? MakeModernPlayer(world, data, 10, 16) : MakeFinePlayer(world, data, 10, 16);
                        int damage = 0;

                        player.CameraYaw = 0x4000;

                        for (int at = 0; at < 400; at++)
                        {
                            player.MotionCommand = UWPlayerMotion.Command.Walk;
                            player.Walk = UWPlayerMotion.WalkRun;

                            if (player.Frame((at & 1) == 0 ? ModernFrameA : ModernFrameB))
                                damage += player.Last.FallDamage;
                        }

                        result += (result.Length > 0 ? ", " : "") + (modern ? "Modern " : "core ") + (terrain == 1 ? "water " : "floor ")
                            + (damage > 0 ? "hurts" : "none");
                    }
                }

                Check.Str("modern: a fall into water does no damage, onto a floor it does - in both", result,
                    "core floor hurts, core water none, Modern floor hurts, Modern water none");
            }
            finally
            {
                Session.Random.Use(null);
            }
        }

        /// <summary>
        /// THE WALL IN THE AIR HURTS (the damage when bouncing off the wall): a run and a jump into the face of a ledge
        /// too high, head-on and at 30 and 60
        /// degrees, the roll held low so the Acrobat check never softens it. The impact value, the
        /// damage and the landing sounds of Modern as the precision mode's (the core's bounce counts
        /// the whole speed at the hit, whatever the angle).
        /// </summary>
        private void CheckModernWallImpact(DataImport data)
        {
            Session.Random.Use(new FixedRandomSource(false));

            try
            {
                foreach (int angle in new[] { 0, 0x1555, 0x2AAA })
                {
                    string core = ModernWallJump(data, angle, false);
                    string modern = ModernWallJump(data, angle, true);

                    Check.Str("modern: a jump into a wall at " + (angle * 360 / 0x10000) + " degrees hurts as the core's (" + core + ")", modern, core);
                }

                // THE SHADOW RAMP: Modern's ramp at once and a jump at the wall after a run of half a tile
                // down to an eighth - the damage is the one the core takes from the same run with the original's ramp (none),
                // not the core's at once (4). The original's ramp reaches the run in about half a tile, so a longer run hurts
                // in all three alike (the checks above).
                foreach (int start in new[] { 0, 32, 64, 96 })
                {
                    string shortAtOnce = ModernWallJump(data, 0, false, 12, 0, start);
                    string shortRamped = ModernWallJump(data, 0, false, 12, UWPlayerMotion.OriginalFrameTicks, start);
                    string shortModern = ModernWallJump(data, 0, true, 12, 0, start);

                    string damage = DamageOf(shortAtOnce) + " " + DamageOf(shortRamped) + " " + DamageOf(shortModern);

                    Check.Str("modern: at once, a jump at a wall after " + ((128 - start) / 256.0).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)
                        + " of a tile hurts as the original's ramp from that run (damage at once, ramped, Modern)", damage, "damage 4 damage 0 damage 0");
                }

                // GitHub issue 33: run against the wall until it holds the body, then jump with the run
                // still held - the jump goes up, no blow from the wall: as the core's, which stands still at a wall and
                // jumps from there (its landing's value 2 does no damage).
                string pressedCore = ModernPressedWallJumpCore(data);

                Check.Str("modern: a jump from against a wall, run held, as the core's (" + pressedCore + ", issue 33)",
                    ModernPressedWallJump(data), pressedCore);
            }
            finally
            {
                Session.Random.Use(null);
            }
        }

        /// <summary>A run east from 11/16 against the face of a ledge four levels up at x 14 until it holds the
        /// body, then a jump with the run held on: the highest impact value and damage until the body is down.</summary>
        private string ModernPressedWallJump(DataImport data)
        {
            return PressedWallJump(data, true);
        }

        private string ModernPressedWallJumpCore(DataImport data)
        {
            return PressedWallJump(data, false);
        }

        private string PressedWallJump(DataImport data, bool modern)
        {
            FakeMotionWorld world = new FakeMotionWorld(_context);
            world.Paint(14, 1, 30, 30, 1, 6, 0);

            UWPlayerMotion player = MakeFinePlayer(world, data, 8, 16);
            int value = 0;
            int damage = 0;

            player.Modern = modern;
            player.RampFrameTicks = 0;
            player.PlaceAt((11 << 8) + 128, (16 << 8) + 128, 0x80, 0x4000);

            for (int at = 0; at < 1500; at++)
            {
                player.MotionCommand = at == 600 ? UWPlayerMotion.Command.Jump : UWPlayerMotion.Command.Walk;
                player.Walk = UWPlayerMotion.WalkRun;
                player.Frame(ModernFrameA);

                if (at < 600)
                    continue;

                value = Math.Max(value, player.Last.ImpactValue);
                damage = Math.Max(damage, player.Last.FallDamage);

                if (at > 604 && player.Params.Gravity == 0 && !player.IsAirborne && player.Params.Vz == 0)
                    break;
            }

            return "value " + value + ", damage " + damage;
        }

        /// <summary>The "damage N" part of ModernWallJump's result.</summary>
        private static string DamageOf(string result)
        {
            int at = result.IndexOf("damage ", System.StringComparison.Ordinal);
            int end = at >= 0 ? result.IndexOf(',', at) : -1;

            return at < 0 ? result : end < 0 ? result.Substring(at) : result.Substring(at, end - at);
        }

        /// <summary>A run east from 11/16, a jump at 12.5 into the face of a ledge four levels up at
        /// x 14, the heading turned by angle from straight at it; the highest impact value and damage
        /// and the number of landing sounds until the body is down again.</summary>
        private string ModernWallJump(DataImport data, int angle, bool modern, int startTile = 11, int rampTicks = 0, int startFine = 128)
        {
            FakeMotionWorld world = new FakeMotionWorld(_context);
            world.Paint(14, 1, 30, 30, 1, 6, 0);

            UWPlayerMotion player = MakeFinePlayer(world, data, 8, 16);
            int value = 0;
            int damage = 0;
            int sounds = 0;
            bool jumped = false;

            player.Modern = modern;
            player.RampFrameTicks = rampTicks;
            player.PlaceAt((startTile << 8) + startFine, (16 << 8) + 128, 0x80, 0x4000 - angle);

            for (int at = 0; at < 1200; at++)
            {
                bool now = !jumped && player.Params.X >= (12 << 8) + 128;

                player.MotionCommand = now ? UWPlayerMotion.Command.Jump : jumped ? UWPlayerMotion.Command.None : UWPlayerMotion.Command.Walk;
                player.Walk = UWPlayerMotion.WalkRun;
                jumped |= now;
                player.Frame(ModernFrameA);
                value = Math.Max(value, player.Last.ImpactValue);
                damage = Math.Max(damage, player.Last.FallDamage);
                sounds += player.Last.LandingSound ? 1 : 0;

                if (jumped && at > 3 && player.Params.Gravity == 0 && !player.IsAirborne && player.Params.Vz == 0)
                    break;
            }

            return "value " + value + ", damage " + damage + ", sounds " + sounds;
        }

        /// <summary>
        /// THE LEDGES: where one bounces off in the original, Modern sets one
        /// onto the ledge (SAVE3 on level 1, a run north from 11/25 and a jump at the ledge of
        /// 11/28, possible with Original but clearly harder). In the air the motor loses the
        /// motion into a face and steps onto a floor only rising and more than the core's radius
        /// below its top. Checked as a grid against the precision mode - running jumps at ledges two
        /// to four levels up from 51 distances, standing jumps one to three levels up - and on the
        /// real spot against Original: Modern may not be easier there.
        /// </summary>
        private void CheckModernLedges(DataImport data)
        {
            int runMismatch = 0;
            int standMismatch = 0;
            StringBuilder where = new StringBuilder();

            for (int levels = 1; levels <= 4; levels++)
            {
                for (int d = 0; d <= 400; d += 8)
                {
                    if (levels >= 2 && ModernLedgeJump(data, levels, d, false) != ModernLedgeJump(data, levels, d, true))
                    {
                        runMismatch++;
                        where.Append("run +").Append(levels).Append(" d").Append(d).Append("; ");
                    }

                    // The standing jump's far end may differ by the arc's last per cent (the motor's arc
                    // is the continuous one of the precision mode's take-off, a little longer).
                    if (levels <= 3 && d < 384 && ModernStandJump(data, levels, d, false) != ModernStandJump(data, levels, d, true))
                    {
                        standMismatch++;
                        where.Append("stand +").Append(levels).Append(" d").Append(d).Append("; ");
                    }
                }
            }

            Check.Str("modern: running jumps at ledges land where the precision mode's land", where.ToString(), string.Empty);
            Check.Int("modern: ... and standing jumps", standMismatch + runMismatch, 0);

            if (data.Session.World.Levels == null || data.Session.World.Levels.Count < 1)
                return;

            int original = ModernSave3Jumps(data, 0);
            int modern = ModernSave3Jumps(data, 2);

            Check.Bool("modern: SAVE3's run and jump on level 1 (11/25 to 11/28) no easier than Original (Original "
                + original + ", Modern " + modern + " of 113 jump points)", modern > 0 && modern <= original + 2, true);
        }

        /// <summary>SAVE3's spot on level 1: from 11/25 fine 165/8 north at a run, the jump pressed at
        /// one of 113 points of the run-up (a 64th of a tile apart from y 25.25 on); how many land on
        /// the floor-5 ledge of 11/28. Mode 0 Original (8-tick frames), 2 Modern.</summary>
        private int ModernSave3Jumps(DataImport data, int mode)
        {
            int wins = 0;

            for (int jumpY = (25 << 8) + 64; jumpY <= (27 << 8); jumpY += 4)
            {
                LevelMotionWorld world = new LevelMotionWorld(_context, data.Session.World.Levels[0], data.GameData.Terrain, 1);
                UWPlayerMotion player = new UWPlayerMotion(world, data.GameData.CommonObjectProperties);

                player.PlaceInTile(11, 25);
                player.PlaceAt((11 << 8) + 165, (25 << 8) + 8, player.Params.Z, 232);
                player.Precise = mode > 0;
                player.FineTicks = mode > 0;
                player.Modern = mode == 2;
                player.RampFrameTicks = 0;

                bool jumped = false;
                int dt = mode == 0 ? 8 : ModernFrameA;

                for (int at = 0; at < 1500; at++)
                {
                    bool now = !jumped && player.Params.Y >= jumpY;

                    player.MotionCommand = now ? UWPlayerMotion.Command.Jump : jumped ? UWPlayerMotion.Command.None : UWPlayerMotion.Command.Walk;
                    player.Walk = UWPlayerMotion.WalkRun;
                    jumped |= now;
                    player.Frame(dt);

                    if (jumped && at > 3 && player.Params.Gravity == 0 && !player.IsAirborne && player.Params.Vz == 0)
                        break;
                }

                if (player.Params.Z >= 5 * 0x40 && player.Params.Z < 0x400)
                    wins++;
            }

            return wins;
        }

        /// <summary>A standing jump (half the forward speed) east from d fine units before touching
        /// the face at x 14 of a ledge levels up.</summary>
        private string ModernStandJump(DataImport data, int levels, int d, bool modern)
        {
            FakeMotionWorld world = new FakeMotionWorld(_context);
            world.Paint(14, 1, 30, 30, 1, 2 + levels, 0);

            UWPlayerMotion p = MakeFinePlayer(world, data, 8, 16);
            p.Modern = modern;
            p.RampFrameTicks = 0;
            p.PlaceAt((14 << 8) - 64 - d, (16 << 8) + 128, 0x80, 0x4000);
            p.MotionCommand = UWPlayerMotion.Command.StandingJump;
            p.Frame(ModernFrameA);

            for (int at = 0; at < 1200; at++)
            {
                p.MotionCommand = UWPlayerMotion.Command.None;
                p.Frame((at & 1) == 0 ? ModernFrameA : ModernFrameB);

                if (p.Params.Gravity == 0 && !p.IsAirborne && p.Params.Vz == 0)
                    break;
            }

            return p.Params.Z >= (2 + levels) * 0x40 && p.Params.Z < 0x400 ? "L" : "-";
        }

        /// <summary>Run east at the ledge (face at x 14) and jump when the centre is d fine units from
        /// where it would touch the face; 'L' landed on the ledge, '-' not. The precision mode or Modern.</summary>
        private string ModernLedgeJump(DataImport data, int levels, int d, bool modern)
        {
            FakeMotionWorld world = new FakeMotionWorld(_context);
            world.Paint(14, 1, 30, 30, 1, 2 + levels, 0);

            UWPlayerMotion p = MakeFinePlayer(world, data, 8, 16);
            p.Modern = modern;
            p.RampFrameTicks = 0;
            p.CameraYaw = 0x4000;

            // The core's box touches at x 14 - 2.5 eighths about, the motor at 14 - 0.25.
            int jumpAt = (14 << 8) - 64 - d;
            bool jumped = false;

            for (int at = 0; at < 1200; at++)
            {
                p.MotionCommand = !jumped && p.Params.X >= jumpAt ? UWPlayerMotion.Command.Jump : UWPlayerMotion.Command.Walk;
                p.Walk = UWPlayerMotion.WalkRun;

                if (p.MotionCommand == UWPlayerMotion.Command.Jump)
                    jumped = true;

                p.Frame((at & 1) == 0 ? ModernFrameA : ModernFrameB);

                if (jumped && p.Params.Gravity == 0 && !p.IsAirborne && at > 5)
                    break;
            }

            return p.Params.Z >= (2 + levels) * 0x40 ? "L" : "-";
        }

        /// <summary>A player of Modern: the precision mode with fine ticks, the motor, at once.</summary>
        private static UWPlayerMotion MakeModernPlayer(FakeMotionWorld world, DataImport data, int tileX, int tileY)
        {
            UWPlayerMotion player = MakeFinePlayer(world, data, tileX, tileY);

            player.Modern = true;
            player.RampFrameTicks = 0;

            return player;
        }

        /// <summary>How far a command carries a Modern player in the open in 128 ticks at a walk value
        /// (the run by default), in fine units.</summary>
        private double ModernDistance(DataImport data, UWPlayerMotion.Command command, int walk = UWPlayerMotion.WalkRun)
        {
            UWPlayerMotion player = MakeModernPlayer(new FakeMotionWorld(_context), data, 16, 16);
            float x = player.FineX;
            float y = player.FineY;

            RunFine(player, command, walk, 128, ModernFrameA, ModernFrameB);

            return Math.Sqrt(((player.FineX - x) * (player.FineX - x)) + ((player.FineY - y) * (player.FineY - y)));
        }
    }
}
