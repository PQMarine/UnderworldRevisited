using System;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PLAYER ON THE MOTION CORE: frames of
    /// UWPlayerMotion on the small map with the real COMOBJ. The placement and its z table, the
    /// walk's acceleration to the 822 of a run, the stop, the turn, the back and the slides, the
    /// jump and its landing, the height cuts of a high jump, the standing jump, the ledge held at
    /// a creep and walked off at a run, the fall and its impact, water and the swim speed, the
    /// water edge, water walking, lava, levitation off a ledge with the fly commands, slow fall,
    /// the slope snap, the quake bounce, the motion weight under load, the camera follow at a
    /// wall.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>A player on the small map at a tile centre, facing +y.</summary>
        private static UWPlayerMotion MakePlayer(FakeMotionWorld world, DataImport data, int tileX, int tileY)
        {
            UWPlayerMotion player = new UWPlayerMotion(world, data.GameData.CommonObjectProperties);

            player.PlaceInTile(tileX, tileY);

            return player;
        }

        /// <summary>Frames of 16 ticks with one command held.</summary>
        private static void RunFrames(UWPlayerMotion player, UWPlayerMotion.Command command, int walk, int frames)
        {
            for (int at = 0; at < frames; at++)
            {
                player.MotionCommand = command;
                player.Walk = walk;
                player.Frame(16);
            }
        }

        /// <summary>Frames without a command until the player stands on the ground again with no
        /// vertical motion, or the limit is reached. Returns the frames taken, -1 at the limit;
        /// maxZ gets the highest fine z seen.</summary>
        private static int RunUntilSettled(UWPlayerMotion player, int limit, out int maxZ, out bool soundHeard, out int damage)
        {
            maxZ = player.Params.Z;
            soundHeard = false;
            damage = 0;

            for (int at = 0; at < limit; at++)
            {
                player.MotionCommand = UWPlayerMotion.Command.None;
                player.Frame(16);

                if (player.Params.Z > maxZ)
                    maxZ = player.Params.Z;

                if (player.Last.LandingSound)
                    soundHeard = true;

                if (player.Last.FallDamage > damage)
                    damage = player.Last.FallDamage;

                if (player.Params.Gravity == 0 && player.Params.Vz == 0 && !player.IsAirborne && player.Params.Speed == 0)
                    return at + 1;
            }

            return -1;
        }

        private void CheckPlayerMotion(DataImport data)
        {
            Check.Group("Player motion (the engine-free core, stage 3)");

            if (data == null || data.GameData.CommonObjectProperties == null)
            {
                Fail("player motion", "no COMOBJ.DAT");

                return;
            }

            Session.Random.Reseed(31);

            // ------------------------------------------------- the placement
            FakeMotionWorld world = new FakeMotionWorld(_context);
            UWPlayerMotion player = MakePlayer(world, data, 8, 8);

            ExpectInt("player: placed at the tile centre x", player.Params.X, (8 << 8) + 0x80);
            ExpectInt("player: ... y", player.Params.Y, (8 << 8) + 0x80);
            ExpectInt("player: ... the table's z for floor 2", player.Params.Z, 0x80);
            ExpectInt("player: ... stands on the ground", player.Params.Contact, UWMotionTables.ContactGround);
            ExpectInt("player: ... in the normal state", (int)player.CurrentState, (int)UWPlayerMotion.State.Normal);
            ExpectInt("player: ... with the full forward speed", player.ForwardSpeed, 0x3AC);
            ExpectInt("player: ... the feet in zpos steps are the params' z over eight (phys_affect_player)", player.FeetZPos, 0x80 >> 3);
            ExpectInt("player: ... and the collision body carries the same height", player.Body.ZPos, player.FeetZPos);
            ExpectInt("player: the z table ends in zeros (floors 14 and 15)", UWPlayerMotion.PlaceZByFloor[14] + UWPlayerMotion.PlaceZByFloor[15], 0);
            ExpectInt("player: ... and climbs by 0x40 (floor 13)", UWPlayerMotion.PlaceZByFloor[13], 0x340);

            ExpectBool("player: nothing to do runs no frame", player.Frame(16) && player.Frame(16), false);

            // ------------------------------------------------- the walk
            int y0 = player.Params.Y;

            RunFrames(player, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 1);
            ExpectInt("player: the first frame of a run accelerates by the motion weight", player.Params.Speed, 0x60);
            RunFrames(player, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 12);
            ExpectInt("player: ... and settles at (0x70 >> 2) * 0x3AC / 32 = 822", player.Params.Speed, 822);
            ExpectBool("player: ... moving along +y", player.Params.Y > y0, true);
            ExpectInt("player: ... the heading is the camera's", player.MotionYaw, player.CameraYaw);

            RunFrames(player, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkSlow, 12);
            ExpectInt("player: the slow walk settles at 352", player.Params.Speed, 352);

            RunFrames(player, UWPlayerMotion.Command.None, 0, 3);
            ExpectInt("player: the stop takes the speed down by 0x60 a frame", player.Params.Speed, 352 - (3 * 0x60));
            RunFrames(player, UWPlayerMotion.Command.None, 0, 2);
            ExpectInt("player: ... to zero", player.Params.Speed, 0);

            // ------------------------------------------------- the turn
            int yaw0 = player.CameraYaw;

            player.TurnInput = UWPlayerMotion.TurnInputStep;
            RunFrames(player, UWPlayerMotion.Command.Walk, 0, 1);
            ExpectInt("player: the turn key turns the camera by (16 * 15) * 22 / 4 a frame", (player.CameraYaw - yaw0) & 0xFFFF, 1320);
            player.TurnInput = 0;
            RunFrames(player, UWPlayerMotion.Command.None, 0, 1);

            // ------------------------------------------------- back and the slides
            player = MakePlayer(world, data, 8, 8);
            y0 = player.Params.Y;
            RunFrames(player, UWPlayerMotion.Command.Back, 0, 6);
            ExpectInt("player: back targets 0xBC", player.Params.Speed, 0xBC);
            ExpectBool("player: ... along -y", player.Params.Y < y0, true);
            ExpectInt("player: ... the camera still faces +y", player.CameraYaw, 0);

            player = MakePlayer(world, data, 8, 8);
            int x0 = player.Params.X;
            RunFrames(player, UWPlayerMotion.Command.SlideRight, 0, 6);
            ExpectInt("player: a slide targets 0xEB", player.Params.Speed, 0xEB);
            ExpectBool("player: ... right is +x", player.Params.X > x0, true);
            player = MakePlayer(world, data, 8, 8);
            RunFrames(player, UWPlayerMotion.Command.SlideLeft, 0, 6);
            ExpectBool("player: ... left is -x", player.Params.X < x0, true);

            // ------------------------------------------------- the jump
            player = MakePlayer(world, data, 8, 8);
            RunFrames(player, UWPlayerMotion.Command.Jump, 0, 1);
            ExpectInt("player: the jump takes off at 0x263 under gravity -4", player.Params.Gravity, -4);
            ExpectBool("player: ... and is airborne after the first frame", player.IsAirborne, true);

            int maxZ;
            bool sound;
            int damage;
            int frames = RunUntilSettled(player, 60, out maxZ, out sound, out damage);

            ExpectBool("player: ... comes down again", frames > 0, true);
            ExpectBool("player: ... having risen", maxZ > 0x80, true);
            ExpectInt("player: ... onto the floor it left", player.Params.Z, 0x80);
            ExpectInt("player: ... unhurt", damage, 0);
            ExpectBool("player: ... and heard", sound, true);

            player = MakePlayer(world, data, 8, 8);
            player.Abilities = UWPlayerMotion.AbilityLeap;
            RunFrames(player, UWPlayerMotion.Command.Jump, 0, 1);
            ExpectInt("player: Leap jumps under gravity -2", player.Params.Gravity, -2);

            int leapMax;
            RunUntilSettled(player, 120, out leapMax, out sound, out damage);
            ExpectBool("player: ... and higher", leapMax > maxZ, true);

            world.Paint(20, 4, 24, 12, 1, 11, 0);
            player = MakePlayer(world, data, 22, 8);
            ExpectInt("player: placed on floor 11 at 0x2C0", player.Params.Z, 0x2C0);
            RunFrames(player, UWPlayerMotion.Command.Jump, 0, 1);
            world.Paint(20, 4, 24, 12, 1, 12, 0);
            player = MakePlayer(world, data, 22, 8);
            ExpectInt("player: placed on floor 12 at 0x300", player.Params.Z, 0x300);

            // The cut is made before the core's first integration adds gravity * dt: read the
            // vertical speed right after the command by a frame of one tick.
            player.MotionCommand = UWPlayerMotion.Command.Jump;
            player.Frame(1);
            ExpectInt("player: a jump above 0x2C0 takes off at 0x263 * 5 / 6 * 2 / 3 less one tick of gravity", player.Params.Vz, ((0x263 * 5 / 6) * 2 / 3) - 4);
            world.Paint(20, 4, 24, 12, 1, 10, 0);
            player = MakePlayer(world, data, 22, 8);
            player.MotionCommand = UWPlayerMotion.Command.Jump;
            player.Frame(1);
            ExpectInt("player: a jump at 0x280 takes off at the full 0x263", player.Params.Vz, 0x263 - 4);
            world.Paint(20, 4, 24, 12, 1, 2, 0);

            player = MakePlayer(world, data, 8, 8);
            RunFrames(player, UWPlayerMotion.Command.StandingJump, 0, 1);
            ExpectBool("player: the standing jump from rest takes off", player.Params.Gravity == -4, true);
            ExpectInt("player: ... at half the forward speed", player.Params.Speed, 0x3AC / 2);
            y0 = player.Params.Y;
            RunUntilSettled(player, 60, out maxZ, out sound, out damage);
            ExpectBool("player: ... and lands farther along +y", player.Params.Y > y0, true);

            player = MakePlayer(world, data, 8, 8);
            RunFrames(player, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 3);
            RunFrames(player, UWPlayerMotion.Command.StandingJump, 0, 1);
            ExpectInt("player: the standing jump while moving does nothing", player.Params.Gravity, 0);

            // ------------------------------------------------- the ledge
            world = new FakeMotionWorld(_context);
            world.Paint(12, 1, 30, 30, 1, 0, 0);
            player = MakePlayer(world, data, 10, 8);
            player.CameraYaw = 0x4000;
            RunFrames(player, UWPlayerMotion.Command.Walk, 0x18, 80);
            // The box leans over the edge until its back corners leave the upper tile (the
            // flags 0x1000 come with the whole box over the lower floor), two eighths past it.
            ExpectBool("player: a creep (176 < 282) holds at a two-step ledge", player.Params.X < (12 << 8) + 0x48 && player.Params.Gravity == 0, true);
            ExpectInt("player: ... on floor 2", player.Params.Z, 0x80);

            player = MakePlayer(world, data, 10, 8);
            player.CameraYaw = 0x4000;
            RunFrames(player, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 12);
            ExpectBool("player: a run walks off it", player.Params.X >= (12 << 8), true);
            frames = RunUntilSettled(player, 60, out maxZ, out sound, out damage);
            ExpectBool("player: ... and lands", frames > 0, true);
            ExpectInt("player: ... on floor 0", player.Params.Z, 0);

            world.Paint(12, 1, 30, 30, 1, 3, 0);
            player = MakePlayer(world, data, 10, 8);
            player.CameraYaw = 0x4000;
            RunFrames(player, UWPlayerMotion.Command.Walk, 0x18, 40);
            ExpectBool("player: a one-step rise is climbed at a creep", player.Params.X >= (12 << 8), true);
            ExpectInt("player: ... onto floor 3", player.Params.Z, 0xC0);

            // ------------------------------------------------- a fall that hurts
            world = new FakeMotionWorld(_context);
            world.Paint(1, 1, 30, 30, 1, 10, 0);
            world.Paint(12, 1, 30, 30, 1, 0, 0);
            player = MakePlayer(world, data, 10, 8);
            player.CameraYaw = 0x4000;
            player.AcrobatSkill = 0;
            RunFrames(player, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 12);
            frames = RunUntilSettled(player, 120, out maxZ, out sound, out damage);
            ExpectBool("player: a ten-step fall lands", frames > 0, true);
            ExpectBool("player: ... hurts", damage > 3, true);
            ExpectBool("player: ... and is heard", sound, true);

            // ------------------------------------------------- water
            world = new FakeMotionWorld(_context);
            world.Paint(12, 1, 30, 30, 1, 2, 1);
            player = MakePlayer(world, data, 10, 8);
            player.CameraYaw = 0x4000;

            bool entered = false;
            bool edge = false;

            for (int at = 0; at < 40; at++)
            {
                player.MotionCommand = UWPlayerMotion.Command.Walk;
                player.Walk = UWPlayerMotion.WalkRun;
                player.Frame(16);

                if (player.Last.EnteredWater)
                    entered = true;

                if (player.Params.Contact == 0x20)
                    edge = true;
            }

            ExpectBool("player: walking into water enters it", entered, true);
            ExpectBool("player: ... through the edge state first", edge, true);
            ExpectInt("player: ... swimming", (int)player.CurrentState, (int)UWPlayerMotion.State.Swimming);
            ExpectInt("player: ... at three tenths", player.ForwardSpeed, 0x3AC * 3 / 10);
            ExpectInt("player: ... the surface bit 1", player.SurfaceBits, 1);
            ExpectInt("player: ... on the water", player.Params.Contact, UWMotionTables.ContactWater);
            ExpectBool("player: ... in the water", player.IsInWater, true);

            // parse_playin takes the jump keys only on the ground and out of the water, then they walk.
            RunFrames(player, UWPlayerMotion.Command.Jump, UWPlayerMotion.WalkRun, 1);
            ExpectInt("player: ... the jump key does not lift a swimmer", player.Params.Vz, 0);
            ExpectBool("player: ... he swims on", player.IsInWater, true);
            RunFrames(player, UWPlayerMotion.Command.StandingJump, UWPlayerMotion.WalkRun, 1);
            ExpectInt("player: ... nor does the standing jump", player.Params.Vz, 0);

            player = MakePlayer(world, data, 10, 8);
            RunFrames(player, UWPlayerMotion.Command.Jump, 0, 1);
            ExpectBool("player: the jump key jumps on the ground", player.Params.Vz > 0, true);
            RunFrames(player, UWPlayerMotion.Command.None, 0, 4);

            int rising = player.Params.Vz;

            RunFrames(player, UWPlayerMotion.Command.Jump, 0, 1);
            ExpectBool("player: ... and not again in the air", player.Params.Vz < rising, true);

            player = MakePlayer(world, data, 10, 8);
            player.CameraYaw = 0x4000;
            player.Abilities = UWPlayerMotion.AbilityWaterWalk;
            RunFrames(player, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 40);
            ExpectInt("player: water walking keeps the normal state over water", (int)player.CurrentState, (int)UWPlayerMotion.State.Normal);
            ExpectInt("player: ... standing on the water", player.Params.Contact, UWMotionTables.ContactWater);
            ExpectBool("player: ... not in it: no swimming, the weapon stays (issue 11)", player.IsInWater, false);

            // ------------------------------------------------- lava
            world = new FakeMotionWorld(_context);
            world.Paint(12, 1, 30, 30, 1, 2, 2);
            player = MakePlayer(world, data, 10, 8);
            player.CameraYaw = 0x4000;
            RunFrames(player, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 40);
            ExpectInt("player: lava is state 2", (int)player.CurrentState, (int)UWPlayerMotion.State.Lava);
            ExpectInt("player: ... at half speed", player.ForwardSpeed, 0x3AC * 5 / 10);
            ExpectInt("player: ... surface bit 2", player.SurfaceBits, 2);

            // ------------------------------------------------- the hop of Levitate and Fly
            {
                FakeMotionWorld hopWorld = new FakeMotionWorld(_context);
                UWPlayerMotion hop = MakePlayer(hopWorld, data, 10, 8);

                RunFrames(hop, UWPlayerMotion.Command.None, 0, 2);

                int start = hop.Params.Z;
                int top = start;

                hop.StopFalling();
                hop.Abilities = UWPlayerMotion.AbilityLevitate;
                hop.ReapplyState();

                for (int frame = 0; frame < 30; frame++)
                {
                    hop.MotionCommand = UWPlayerMotion.Command.None;
                    hop.Frame(16);

                    if (hop.Params.Z > top)
                        top = hop.Params.Z;
                }

                ExpectBool("player: Levitate's hop lifts off the ground (phys_bounce_up)", top > start, true);

                FakeMotionWorld hopWorld2 = new FakeMotionWorld(_context);
                UWPlayerMotion fine = MakePlayer(hopWorld2, data, 10, 8);

                fine.Precise = true;
                fine.FineTicks = true;

                for (int frame = 0; frame < 20; frame++)
                    fine.Frame(256);

                start = fine.Params.Z;
                top = start;
                fine.StopFalling();
                fine.Abilities = UWPlayerMotion.AbilityLevitate;
                fine.ReapplyState();

                for (int frame = 0; frame < 200; frame++)
                {
                    fine.MotionCommand = UWPlayerMotion.Command.None;
                    fine.Frame(256);

                    if (fine.Params.Z > top)
                        top = fine.Params.Z;
                }

                ExpectBool("player: ... in the smooth mode too", top > start, true);
            }

            // ------------------------------------------------- levitation
            world = new FakeMotionWorld(_context);
            world.Paint(12, 1, 30, 30, 1, 0, 0);
            player = MakePlayer(world, data, 10, 8);
            player.CameraYaw = 0x4000;
            player.Abilities = UWPlayerMotion.AbilityLevitate;
            RunFrames(player, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 14);
            ExpectBool("player: levitating off a ledge does not fall", player.Params.X >= (12 << 8) && player.Params.Gravity == 0, true);
            ExpectInt("player: ... stays at its height", player.Params.Z, 0x80);
            ExpectInt("player: ... in the levitating state", (int)player.CurrentState, (int)UWPlayerMotion.State.Levitating);
            ExpectInt("player: ... at one tenth", player.ForwardSpeed, 0x3AC / 10);
            ExpectInt("player: ... surface bit 8", player.SurfaceBits, 8);

            int z0 = player.Params.Z;

            RunFrames(player, UWPlayerMotion.Command.FlyUp, 0, 4);
            ExpectBool("player: fly up rises", player.Params.Z > z0, true);
            ExpectBool("player: ... at a vertical speed", player.Params.Vz > 0, true);

            // Letting go of E: the decay of four fifths a frame stops the rise within a few
            // frames and holds the height (as in the original).
            RunFrames(player, UWPlayerMotion.Command.None, 0, 12);
            ExpectInt("player: ... letting go stops the rise", player.Params.Vz, 0);
            z0 = player.Params.Z;
            RunFrames(player, UWPlayerMotion.Command.None, 0, 10);
            ExpectInt("player: ... and holds the height", player.Params.Z, z0);
            RunFrames(player, UWPlayerMotion.Command.FlyDown, 0, 4);
            ExpectBool("player: fly down sinks", player.Params.Z < z0, true);
            RunFrames(player, UWPlayerMotion.Command.FlyDown, 0, 40);
            ExpectInt("player: ... down to the floor", player.Params.Z, 0);
            ExpectInt("player: ... where he stands again", (int)player.CurrentState, (int)UWPlayerMotion.State.Normal);

            player = MakePlayer(world, data, 10, 8);
            player.CameraYaw = 0x4000;
            player.Abilities = UWPlayerMotion.AbilitySlowFall;

            for (int at = 0; at < 60 && !player.IsAirborne; at++)
                RunFrames(player, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 1);

            ExpectBool("player: slow fall leaves the ledge airborne", player.IsAirborne, true);
            ExpectInt("player: ... in state 6", (int)player.CurrentState, (int)UWPlayerMotion.State.SlowFalling);
            ExpectInt("player: ... at two tenths", player.ForwardSpeed, 0x3AC * 2 / 10);
            ExpectInt("player: ... gravity on, nothing integrated yet in the frame that left the ledge", player.Params.Vz, 0);
            ExpectInt("player: ... the speed still whole (the cap bites from -0x5E on)", player.Params.Speed, 822);

            // THE AIRBORNE PART OF ProcessPlayerTileState RUNS EVERY FRAME (label D8, the early
            // exit of an unchanged state lands on it): the fall is capped at -0x5E and the speed
            // halved frame after frame until nothing is left - one sinks straight down.
            player.MotionCommand = UWPlayerMotion.Command.None;
            player.Frame(16);
            ExpectInt("player: ... the next frame falls at gravity * dt", player.Params.Vz, -64);
            player.Frame(16);
            ExpectInt("player: ... and is capped at -0x5E from then on", player.Params.Vz, -0x5E);
            ExpectInt("player: ... with the speed halved", player.Params.Speed, 822 / 2);
            RunFrames(player, UWPlayerMotion.Command.None, 0, 6);
            ExpectInt("player: ... still capped six frames on", player.Params.Vz, -0x5E);
            ExpectInt("player: ... and the momentum gone", player.Params.Speed, 0);

            // ------------------------------------------------- the slope snap
            world = new FakeMotionWorld(_context);
            world.Paint(12, 8, 12, 8, 6, 2, 0);
            player = MakePlayer(world, data, 10, 8);
            player.CameraYaw = 0x4000;

            int zInSlope = -1;

            for (int at = 0; at < 40 && zInSlope < 0; at++)
            {
                player.MotionCommand = UWPlayerMotion.Command.Walk;
                player.Walk = UWPlayerMotion.WalkRun;
                player.Frame(16);

                if (player.TileX == 12 && (player.Params.X & 0xFF) > 0x60)
                    zInSlope = player.Params.Z;
            }

            ExpectInt("player: on a slope rising +y at mid tile the z is floor * 64 + 0x80 / 4", zInSlope, 0x80 + (0x80 >> 2));
            player = MakePlayer(world, data, 12, 8);
            ExpectInt("player: placed on a slope the table's z gets 0x20", player.Params.Z, 0x80 + 0x20);

            // ------------------------------------------------- the quake, the weight, the wall
            world = new FakeMotionWorld(_context);
            player = MakePlayer(world, data, 8, 8);
            player.Bounce(4);
            ExpectInt("player: the quake bounce sets 4 * 0x2F / 4", player.Params.Vz, 0x2F);
            ExpectInt("player: ... under gravity -2", player.Params.Gravity, -2);
            frames = RunUntilSettled(player, 60, out maxZ, out sound, out damage);
            ExpectBool("player: ... and comes down", frames > 0, true);

            player = MakePlayer(world, data, 8, 8);
            player.CarriedWeight = 60;
            player.MaxWeight = 100;
            player.ReapplyState();
            ExpectInt("player: a load above half the capacity lowers the weight to 0x60 - 60 * 0x60 / 200", player.MotionWeight, 0x60 - 28);
            player.CarriedWeight = 50;
            player.ReapplyState();
            ExpectInt("player: ... half the capacity keeps 0x60", player.MotionWeight, 0x60);

            player = MakePlayer(world, data, 2, 8);
            player.CameraYaw = 0xC000;
            RunFrames(player, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 20);
            ExpectBool("player: running west into the border wall stops at it", player.Params.X >= (1 << 8) && player.Params.Speed == 0, true);
            ExpectInt("player: ... the camera still faces west", player.CameraYaw, 0xC000);

            player = MakePlayer(world, data, 2, 8);
            player.CameraYaw = 0xC000 + 0x1000;

            bool deflected = false;

            for (int at = 0; at < 30; at++)
            {
                player.MotionCommand = UWPlayerMotion.Command.Walk;
                player.Walk = UWPlayerMotion.WalkRun;
                player.Frame(16);

                if (player.Last.Deflected)
                    deflected = true;
            }

            ExpectBool("player: running at the wall askew slides along it", deflected && player.Params.Y > (8 << 8) + 0x80, true);
            ExpectBool("player: ... and the camera has followed towards the wall's line", player.CameraYaw != 0xD000, true);
        }
    }
}
