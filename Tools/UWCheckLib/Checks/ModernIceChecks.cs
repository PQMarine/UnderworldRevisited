using System;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S ICE IN EVERY MOTION MODE (Original bounces off a wall on ice and keeps
    /// its momentum, Modern must not slide along the wall without turning). A run on ground into ice of the most slippery kind
    /// (floor bits 0, elasticity 15, as on the Ice Caverns' levels), at 30 degrees off a wall: after the hit the motion
    /// leaves the wall mirrored, at full speed, in Smooth (the core) and in Modern (the motor) alike.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckModernIce(CheckContext context)
        {
            Check.Group("Ice in every motion mode (UW2)");

            string data = context.Uw2DataPath;

            if (data == null)
            {
                Check.Pass("ice modes", "no second game here: skipped");

                return;
            }

            DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);
            UWGameSession before = Session;

            Session = import.Session;

            try
            {
                foreach (bool modern in new[] { false, true })
                {
                    string mode = modern ? "Modern" : "Smooth";
                    string trace;
                    int yaw = IceWallRun(import, modern, out int speed, out double minDistance, out trace);

                    Console.WriteLine("    [" + mode + "] " + trace);
                    Check.Bool("ice modes: " + mode + " leaves the wall mirrored (motion yaw near 0xD555, got 0x" + yaw.ToString("X") + ")",
                        Math.Abs((short)(yaw - 0xD555)) < 0x300, true);
                    Check.Bool("ice modes: " + mode + " keeps the run's speed on elasticity 15 (got " + speed + ")", speed > 800, true);
                }

                IceHeadOn(import);
                IceSave3Walk(import);
                IceSave3FlyUp(import);
                IceGripSpeeds(import);
                IceSlopeJump(import);
                GemFacetWalk(import);
                IceLevelSweep(import, 24);
                IceThrownThingRests(import);
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>A THING THROWN ONTO ICE COMES TO REST (SAVE3 in the ice caves, level 25 at 12/31: a
        /// note thrown on the ice 215 must not go on moving with its landing sound repeating, nor a pack thrown before vanish).
        /// On ice obj_deal does nothing (OBJPHYS.C:565, UWMotionFacts.IceHoldsPlacedObjects); without the case the floor
        /// test sees no floor (bit 8 is 8 &lt;&lt; 3 there) and makes it mobile again, round after round.</summary>
        private void IceThrownThingRests(DataImport import)
        {
            const int Note = 0x136;

            foreach (int terrain in new[] { UWTerrainUw2.ClassIce, 0 })
            {
                FakeMotionWorld world = new FakeMotionWorld(_context);
                UWMobileObjectMotion motion = new UWMobileObjectMotion(world, world, import.GameData.CommonObjectProperties);

                world.Paint(1, 1, FakeMotionWorld.Size - 2, FakeMotionWorld.Size - 2, 1, 2, terrain);

                string where = terrain == 0 ? "ground" : "ice";
                bool thrown = Throw(world, motion, import, Note, 2, 0, out UWMobileRecord record);
                int steps = thrown ? Fly(world, motion, record, out int lowest) : -1;

                Check.Bool("ice modes: a note thrown onto " + where + " comes to rest once (steps " + steps + ", rested "
                    + world.Rested + ", removed " + world.Removed + ")", steps > 0 && world.Rested == 1 && world.Removed == 0, true);
            }
        }

        /// <summary>HEAD ON TO A WALL ON GLASSY ICE: from standing on glassy ice two tiles before a wall, the walk held
        /// straight at it. Smooth and Modern are traced side by side.</summary>
        private void IceHeadOn(DataImport import)
        {
            foreach (int mode in new[] { 0, 1, 2 })
            {
                bool modern = mode == 2;
                FakeMotionWorld world = new FakeMotionWorld(_context);

                world.Paint(2, 1, 19, 30, 1, 2, UWTerrainUw2.ClassIce);
                world.Paint(20, 1, 20, 30, 0, 2, 0);

                UWPlayerMotion player = new UWPlayerMotion(world, import.GameData.CommonObjectProperties);

                player.PlaceInTile(18, 16);
                player.TerrainWordAt = (x, y) => UWTerrainUw2.ClassIce << 6;
                player.Precise = mode > 0;
                player.FineTicks = mode > 0;
                player.Modern = modern;
                player.RampFrameTicks = 0;
                player.CameraYaw = 0x4000;
                player.MotionYaw = 0x4000;

                string trace = string.Empty;

                for (int frame = 0; frame < 240; frame++)
                {
                    player.MotionCommand = UWPlayerMotion.Command.Walk;
                    player.Walk = UWPlayerMotion.WalkRun;
                    player.Frame(mode == 0 ? 8 : (frame & 1) == 0 ? ModernFrameA : ModernFrameB);

                    if ((frame % (mode == 0 ? 2 : 8)) == 0)
                        trace += string.Format("{0}:{1:F3} y{2:X} s{3} {4}|", frame, player.FineX / 256f, player.MotionYaw, player.Params.Speed, player.CurrentState);
                }

                if (Environment.GetEnvironmentVariable("UR_ICE_TRACE") != null)
                    Console.WriteLine("    [head-on " + (mode == 2 ? "Modern" : mode == 1 ? "Smooth" : "Original") + "] " + trace);
            }
        }

        /// <summary>SAVE3: level 25, 14/17 fine 93/76, heading 43091, the walk held straight on
        /// for 18 seconds in Original, Smooth and Modern, without and with Fly (SAVE3 had Fly active, class 1 minor 5).
        /// UR_ICE_TRACE prints the traces.</summary>
        private void IceSave3Walk(DataImport import)
        {
            UWLevel level = import.Session.World.Levels[24];
            UWTerrainUw2 terrain = import.GameData.Terrain.Uw2;

            UWRulesDeviations deviations = import.Session.Rules.Deviations;
            bool fixBefore = deviations.GroundedFlightBouncesOnIce;

            for (int run = 0; run < 9; run++)
            {
                int mode = run % 3;
                bool fly = run >= 3;
                bool bugFixed = run < 6;

                deviations.GroundedFlightBouncesOnIce = bugFixed;
                LevelMotionWorld world = new LevelMotionWorld(_context, level, import.GameData.Terrain, 1);
                UWPlayerMotion player = new UWPlayerMotion(world, import.GameData.CommonObjectProperties);

                player.PlaceInTile(14, 17);
                player.PlaceAt((14 << 8) + 93, (17 << 8) + 76, player.Params.Z, 43091);
                player.TerrainWordAt = (tx, ty) =>
                {
                    UWTile tile = level.GetTile(tx, ty);

                    return tile != null ? terrain.Word(tile.TextureFloor) : 0;
                };
                player.Precise = mode > 0;
                player.FineTicks = mode > 0;
                player.Modern = mode == 2;
                player.RampFrameTicks = 0;
                player.Abilities = fly ? UWPlayerMotion.AbilityFly : 0;

                string trace = string.Empty;
                int frames = mode == 0 ? 18 * 32 : 18 * 60;
                bool turned = false;

                for (int frame = 0; frame < frames; frame++)
                {
                    player.MotionCommand = UWPlayerMotion.Command.Walk;
                    player.Walk = UWPlayerMotion.WalkRun;
                    player.Frame(mode == 0 ? 8 : (frame & 1) == 0 ? ModernFrameA : ModernFrameB);
                    turned |= (player.MotionYaw & 0xFFFF) != 43091;

                    if ((frame % (mode == 0 ? 16 : 30)) == 0)
                        trace += string.Format("{0:F1}s:{1:F2}/{2:F2} y{3:X} s{4} b{5}|", frame / (mode == 0 ? 32.0 : 60.0), player.FineX / 256f,
                            player.FineY / 256f, player.MotionYaw, player.Params.Speed,
                            (terrain.Word(level.GetTile((int)(player.FineX / 256f), (int)(player.FineY / 256f)).TextureFloor) >> 3) & 7);
                }

                string modeName = (mode == 2 ? "Modern" : mode == 1 ? "Smooth" : "Original");

                if (Environment.GetEnvironmentVariable("UR_ICE_TRACE") != null)
                    Console.WriteLine("    [save3" + (fly ? bugFixed ? " fly fixed " : " fly original " : " ") + modeName + "] " + trace);

                // Without flight the ice bounces the walk off the first wall; under Fly or Levitate the original sets the
                // slide flag (PHYSICS.C:489, motionbits & 0x14 -> PN.flags 0x80): no bounce, head-on it stops at the wall.
                // Its bug fixed (deviations.GroundedFlightBouncesOnIce): on the ground the flight
                // changes nothing, the walk bounces.
                Check.Bool("ice modes: SAVE3's walk, " + modeName + (!fly ? " bounces off the walls" : bugFixed
                    ? " under Fly with the bug fixed bounces as without it" : " under Fly as the original stops at the wall without a bounce"),
                    turned, !fly || bugFixed);
            }

            deviations.GroundedFlightBouncesOnIce = fixBefore;
        }

        /// <summary>SAVE3 UNDER FLY (climbing with E kills very fast): from SAVE3's spot the
        /// fly-up command held for 10 seconds in Original, Smooth and Modern. Summed: the fall damage the frames ask for.</summary>
        private void IceSave3FlyUp(DataImport import)
        {
            UWLevel level = import.Session.World.Levels[24];
            UWTerrainUw2 terrain = import.GameData.Terrain.Uw2;

            UWRulesDeviations deviations = import.Session.Rules.Deviations;
            bool fixBefore = deviations.GroundedFlightBouncesOnIce;

            for (int run = 0; run < 9; run++)
            {
                int mode = run % 3;
                int kind = run / 3;
                bool walkFirst = kind > 0;
                bool bugFixed = kind == 2;

                deviations.GroundedFlightBouncesOnIce = kind != 1;

                LevelMotionWorld world = new LevelMotionWorld(_context, level, import.GameData.Terrain, 1);
                UWPlayerMotion player = new UWPlayerMotion(world, import.GameData.CommonObjectProperties);

                player.PlaceInTile(14, 17);
                player.PlaceAt((14 << 8) + 93, (17 << 8) + 76, player.Params.Z, 43091);
                player.TerrainWordAt = (tx, ty) =>
                {
                    UWTile tile = level.GetTile(tx, ty);

                    return tile != null ? terrain.Word(tile.TextureFloor) : 0;
                };
                player.Precise = mode > 0;
                player.FineTicks = mode > 0;
                player.Modern = mode == 2;
                player.RampFrameTicks = 0;
                player.Abilities = UWPlayerMotion.AbilityFly;

                string trace = string.Empty;
                int rate = mode == 0 ? 32 : 60;
                int walk = walkFirst ? 6 * rate : 0;
                int frames = walk + (10 * rate);
                int damage = 0;
                int hits = 0;

                for (int frame = 0; frame < frames; frame++)
                {
                    player.MotionCommand = frame < walk ? UWPlayerMotion.Command.Walk : UWPlayerMotion.Command.FlyUp;
                    player.Walk = UWPlayerMotion.WalkRun;
                    player.Frame(mode == 0 ? 8 : (frame & 1) == 0 ? ModernFrameA : ModernFrameB);
                    damage += player.Last.FallDamage;

                    if (player.Last.FallDamage > 0)
                        hits++;

                    if ((frame % (mode == 0 ? 16 : 30)) == 0 || player.Last.ImpactValue > 0)
                        trace += string.Format("{0:F2}s:z{1} vz{2} g{3} iv{4} fd{5}|", frame / (mode == 0 ? 32.0 : 60.0), player.Params.Z,
                            player.Params.Vz, player.Params.Gravity, player.Last.ImpactValue, player.Last.FallDamage);
                }

                string modeName = (mode == 2 ? "Modern" : mode == 1 ? "Smooth" : "Original");

                if (Environment.GetEnvironmentVariable("UR_ICE_TRACE") != null)
                    Console.WriteLine("    [save3 fly up " + kind + " " + modeName + "] damage " + damage + " in " + hits + " frames: " + trace);

                // Kind 0 rises from the spot, 2 walks first with the original's bug fixed: no damage. Kind 1 walks first as
                // the original (in the original it rises only a minimal step and dies very fast): stuck
                // at the wall the ice keeps the run's speed (munge_vectors at strength 0 or less, no head-on stop on ice),
                // each step adds it as impact (MOTION.C:399, value 3), and with a vertical speed it is doubled to 6, above 3
                // (PHYSICS.C:601-608), every frame. The core reproduces it; Modern's motor rises off the wall.
                if (kind == 1)
                {
                    if (mode == 0)
                        Check.Bool("ice modes: SAVE3's walk into the wall then fly up, Original as the original hurts every frame (got " + damage + " in " + hits + ")",
                            damage > 1000, true);
                }
                else
                    Check.Bool("ice modes: SAVE3's fly up" + (bugFixed ? " after the walk with the bug fixed, " : " from the spot, ") + modeName + " does no damage (got " + damage + ")",
                        damage == 0, true);
            }

            deviations.GroundedFlightBouncesOnIce = fixBefore;
        }

        /// <summary>THE ICE GRIP'S RUN (under Half the run must not sink to a walk): the run held for three
        /// seconds (checked after one, before the wall) from standing on SAVE3's ice, in Original and Modern, under each ice grip. Half keeps the run's speed
        /// on the straight as Full does (the original's munge_vectors loses a sixteenth a call; Half blends without
        /// the loss, UWIceGrip.Blend). UR_ICE_TRACE prints the speed every quarter second.</summary>
        private void IceGripSpeeds(DataImport import)
        {
            UWLevel level = import.Session.World.Levels[24];
            UWTerrainUw2 terrain = import.GameData.Terrain.Uw2;
            IUWChoicesPort before = Session.Program.Choices;

            foreach (UWIceGripEnum mode in new[] { UWIceGripEnum.Off, UWIceGripEnum.Half, UWIceGripEnum.Full })
            {
                Session.Program.Choices = new FakeChoicesPort { IceGrip = mode };

                foreach (bool modern in new[] { false, true })
                {
                    LevelMotionWorld world = new LevelMotionWorld(_context, level, import.GameData.Terrain, 1);
                    UWPlayerMotion player = new UWPlayerMotion(world, import.GameData.CommonObjectProperties);

                    player.PlaceInTile(14, 17);
                    player.PlaceAt((14 << 8) + 93, (17 << 8) + 76, player.Params.Z, 43091);
                    player.TerrainWordAt = (tx, ty) =>
                    {
                        UWTile tile = level.GetTile(tx, ty);

                        return tile != null ? terrain.Word(tile.TextureFloor) : 0;
                    };
                    player.Precise = modern;
                    player.FineTicks = modern;
                    player.Modern = modern;
                    player.RampFrameTicks = 0;

                    string trace = string.Empty;
                    int rate = modern ? 60 : 32;
                    int atOne = 0;

                    for (int frame = 0; frame < 3 * rate; frame++)
                    {
                        player.MotionCommand = UWPlayerMotion.Command.Walk;
                        player.Walk = UWPlayerMotion.WalkRun;
                        player.Frame(modern ? (frame & 1) == 0 ? ModernFrameA : ModernFrameB : 8);

                        if (frame == rate)
                            atOne = player.Params.Speed;

                        if (frame % (rate / 4) == 0)
                            trace += string.Format("{0:F2}s s{1} st{2} fw{3}|", frame / (double)rate, player.Params.Speed, player.CurrentState, player.ForwardSpeed);
                    }

                    if (Environment.GetEnvironmentVariable("UR_ICE_TRACE") != null)
                        Console.WriteLine("    [grip " + mode + (modern ? " Modern" : " Original") + "] " + trace);

                    if (mode != UWIceGripEnum.Off)
                        Check.Bool("ice grip: " + mode + (modern ? ", Modern" : ", Original") + " keeps the run on ice after a second, before the wall (speed " + atOne + ")",
                            atOne >= 780, true);
                }
            }

            Session.Program.Choices = before;
        }

        /// <summary>LEVEL 33'S ICE SLOPE AND JUMP TRAP (the trap at 31/18 must throw the player over
        /// the block at 31/20, and the ice grip must not leave him stuck): from standing at 31/12 the slope's push takes
        /// him down under every ice grip (ice slopes stay the original's) in Original, Smooth and Modern; on entering
        /// 31/18 the jump trap there (0x192 quality 24, owner 0, heading 3: at least 141) as UWTrapRulesUw2.FireJump
        /// calls it must fire, and the jump must carry him off the trap's tile (the halved speed is kept: the
        /// next frame must not take the full speed again, or he hits the block's face). UR_ICE_TRACE prints the run.</summary>
        private void IceSlopeJump(DataImport import)
        {
            UWLevel level = import.Session.World.Levels[32];
            UWTerrainUw2 terrain = import.GameData.Terrain.Uw2;
            IUWChoicesPort before = Session.Program.Choices;

            foreach (UWIceGripEnum grip in new[] { UWIceGripEnum.Off, UWIceGripEnum.Half, UWIceGripEnum.Full })
            foreach (int mode in new[] { 0, 1, 2 })
            {
                Session.Program.Choices = new FakeChoicesPort { IceGrip = grip };
                LevelMotionWorld world = new LevelMotionWorld(_context, level, import.GameData.Terrain, 33);
                UWPlayerMotion player = new UWPlayerMotion(world, import.GameData.CommonObjectProperties);

                player.PlaceInTile(31, 12);
                player.TerrainWordAt = (tx, ty) =>
                {
                    UWTile tile = level.GetTile(tx, ty);

                    return tile != null ? terrain.Word(tile.TextureFloor) : 0;
                };
                player.Precise = mode > 0;
                player.FineTicks = mode > 0;
                player.Modern = mode == 2;
                player.RampFrameTicks = 0;

                string trace = string.Empty;
                int rate = mode == 0 ? 32 : 60;
                bool fired = false;
                bool jumped = false;
                double maxY = 0.0;

                for (int frame = 0; frame < 8 * rate; frame++)
                {
                    player.MotionCommand = UWPlayerMotion.Command.None;
                    player.Frame(mode == 0 ? 8 : (frame & 1) == 0 ? ModernFrameA : ModernFrameB);

                    int ty = (int)(player.FineY / 256f);
                    string jump = string.Empty;

                    if (!fired && ty == 18)
                    {
                        int vxy = Math.Abs(player.Params.Vx) + Math.Abs(player.Params.Vy);

                        fired = true;
                        jumped = player.Jump(24, false, 3);
                        jump = " JUMP(vxy " + vxy + ", speed " + player.Params.Speed + ")=" + jumped;
                    }

                    maxY = Math.Max(maxY, player.FineY / 256.0);

                    if ((frame % (rate / 8)) == 0 || jump.Length > 0)
                        trace += string.Format("{0:F2}s:{1:F2}/{2:F2} z{3} vz{4} g{5} s{6}{7}|", frame / (double)rate, player.FineX / 256f,
                            player.FineY / 256f, player.Params.Z, player.Params.Vz, player.Params.Gravity, player.Params.Speed, jump);
                }

                string modeName = grip + ", " + (mode == 2 ? "Modern" : mode == 1 ? "Smooth" : "Original");

                if (Environment.GetEnvironmentVariable("UR_ICE_TRACE") != null)
                    Console.WriteLine("    [slope jump " + modeName + "] " + trace);

                Check.Bool("ice slope: level 33, " + modeName + ": slides to the jump trap at 31/18 and is thrown (furthest y " + maxY.ToString("F2") + ")",
                    jumped && maxY >= 19.5, true);
            }

            Session.Program.Choices = before;
        }

        /// <summary>THE ICE CAVERNS' OWN WALLS: every slippery ice tile (floor bits 0-6) beside a solid tile to one side,
        /// the player in its middle at the run's speed, heading at 30 and 60 degrees off that wall towards it, run
        /// on for 120 frames in Smooth and in Modern. Counted: where the motion ends heading away from the wall.</summary>
        private void IceLevelSweep(DataImport import, int level)
        {
            UWLevel levelData = import.Session.World.Levels[level];
            UWTerrainUw2 terrain = import.GameData.Terrain.Uw2;
            int[] dx = { 1, -1, 0, 0 };
            int[] dy = { 0, 0, 1, -1 };
            int cases = 0;
            int smoothAway = 0;
            int modernAway = 0;
            string differ = string.Empty;

            for (int y = 1; y < 63; y++)
            {
                for (int x = 1; x < 63; x++)
                {
                    UWTile tile = levelData.GetTile(x, y);

                    if (tile == null || (int)tile.TileType != 1 || terrain.Class(tile.TextureFloor) != UWTerrainUw2.ClassIce
                        || terrain.Flow(tile.TextureFloor) == 7)
                        continue;

                    for (int side = 0; side < 4; side++)
                    {
                        UWTile next = levelData.GetTile(x + dx[side], y + dy[side]);

                        if (next == null || (int)next.TileType != 0)
                            continue;

                        // The wall's normal points back (-dx, -dy); the tangent turned a quarter.
                        double wall = Math.Atan2(dx[side], dy[side]);

                        foreach (double off in new[] { 30.0, 60.0 })
                        {
                            foreach (int turn in new[] { -1, 1 })
                            {
                                double headingRadians = wall + (turn * (90.0 - off) * Math.PI / 180.0);
                                int heading = (int)Math.Round(headingRadians * 65536.0 / (2.0 * Math.PI)) & 0xFFFF;
                                bool smooth = IceRunAway(import, levelData, x, y, heading, dx[side], dy[side], false);
                                bool modern = IceRunAway(import, levelData, x, y, heading, dx[side], dy[side], true);

                                cases++;
                                smoothAway += smooth ? 1 : 0;
                                modernAway += modern ? 1 : 0;

                                if (smooth != modern && differ.Length < 400)
                                    differ += x + "/" + y + " h" + heading.ToString("X") + " side " + side + " off " + off + (turn < 0 ? "L" : "R") + " S" + (smooth ? 1 : 0) + "M" + (modern ? 1 : 0) + "; ";
                            }
                        }
                    }
                }
            }

            Console.WriteLine("    [sweep level " + (level + 1) + "] " + cases + " runs, away from the wall: Smooth " + smoothAway + ", Modern " + modernAway + ". Differ: " + differ);
            Check.Bool("ice modes: level " + (level + 1) + "'s ice walls, Modern turns away where Smooth does (Smooth " + smoothAway + ", Modern " + modernAway + " of " + cases + ")",
                modernAway >= smoothAway - (cases / 20), true);
        }

        /// <summary>One run of the sweep: true when the motion ends heading away from the wall (its part along the
        /// wall's direction pdX, pdY below zero).</summary>
        private bool IceRunAway(DataImport import, UWLevel level, int x, int y, int heading, int dx, int dy, bool modern)
        {
            LevelMotionWorld world = new LevelMotionWorld(_context, level, import.GameData.Terrain, 1);
            UWPlayerMotion player = new UWPlayerMotion(world, import.GameData.CommonObjectProperties);
            UWTerrainUw2 terrain = import.GameData.Terrain.Uw2;

            player.PlaceInTile(x, y);
            player.TerrainWordAt = (tx, ty) =>
            {
                UWTile tile = level.GetTile(tx, ty);

                return tile != null ? terrain.Word(tile.TextureFloor) : 0;
            };
            player.Precise = true;
            player.FineTicks = true;
            player.Modern = modern;
            player.RampFrameTicks = 0;
            player.CameraYaw = heading;
            player.MotionYaw = heading;

            // One frame to take the ice's state, then the run's speed set along the heading.
            player.MotionCommand = UWPlayerMotion.Command.None;
            player.Frame(ModernFrameA);
            player.MotionYaw = heading;
            player.Params.Heading = heading;
            player.Params.Speed = 822;

            bool tracing = Environment.GetEnvironmentVariable("UR_ICE_TRACE") == x + "/" + y + "/" + heading.ToString("X");
            string trace = string.Empty;

            for (int frame = 0; frame < 120; frame++)
            {
                player.MotionCommand = UWPlayerMotion.Command.Walk;
                player.Walk = UWPlayerMotion.WalkRun;
                player.Frame((frame & 1) == 0 ? ModernFrameA : ModernFrameB);

                if (tracing && (frame % 4) == 0)
                    trace += string.Format("{0}:{1:F3}/{2:F3} y{3:X} s{4} {5}|", frame, player.FineX / 256f, player.FineY / 256f, player.MotionYaw, player.Params.Speed, player.CurrentState);
            }

            if (tracing)
                Console.WriteLine("    [trace " + (modern ? "Modern" : "Smooth") + "] " + trace);

            double yaw = (player.MotionYaw & 0xFFFF) * 2.0 * Math.PI / 65536.0;

            return (Math.Sin(yaw) * dx) + (Math.Cos(yaw) * dy) < -0.05;
        }

        /// <summary>Ground to x 12, ice of floor bits 0 from 12 to 19, a wall at x 20 running north: a run from 6/4
        /// at heading 0x2AAB (60 degrees east of north, so 60 degrees off the wall), held throughout. Mirrored off the
        /// wall it leaves at 0xD555. Returns the motion yaw after 400 frames; the trace lists it every 16.</summary>
        private int IceWallRun(DataImport import, bool modern, out int speed, out double minX, out string trace)
        {
            FakeMotionWorld world = new FakeMotionWorld(_context);

            world.Paint(12, 1, 19, 30, 1, 2, UWTerrainUw2.ClassIce);
            world.Paint(20, 1, 20, 30, 0, 2, 0);

            UWPlayerMotion player = new UWPlayerMotion(world, import.GameData.CommonObjectProperties);

            player.PlaceInTile(6, 4);
            player.TerrainWordAt = (x, y) => x >= 12 && x <= 19 ? UWTerrainUw2.ClassIce << 6 : 0;
            player.Precise = true;
            player.FineTicks = true;
            player.Modern = modern;
            player.RampFrameTicks = 0;
            player.CameraYaw = 0x2AAB;
            player.MotionYaw = 0x2AAB;

            trace = string.Empty;
            minX = double.MaxValue;

            for (int frame = 0; frame < 400; frame++)
            {
                player.MotionCommand = UWPlayerMotion.Command.Walk;
                player.Walk = UWPlayerMotion.WalkRun;
                player.Frame((frame & 1) == 0 ? ModernFrameA : ModernFrameB);

                if ((frame & 15) == 0)
                    trace += string.Format("{0}:{1:F2}/{2:F2} y{3:X} s{4} {5}  ", frame, player.FineX / 256f, player.FineY / 256f,
                        player.MotionYaw, player.Params.Speed, player.CurrentState);
            }

            speed = player.Params.Speed;

            return player.MotionYaw & 0xFFFF;
        }
    }
}
