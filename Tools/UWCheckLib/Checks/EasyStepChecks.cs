using System;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE EASY STEP ON THE MOTION CORE: UWPlayerMotion.EasyStep with the
    /// original's CheckIfItemFitsInTile in UWMotionCore, on the small map with the real COMOBJ.
    /// Flat floor, wall, one floor step up and two, the ledge refused without W and walked off
    /// with it, water refused from the shore without W and walked in it, the shore from the
    /// water, levitation over the ledge holding its height, a solid object in the way, standing
    /// on a 3D model, the gate while falling.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>A fresh map and a player at the centre of tile 8,8 facing +y, the tile ahead
        /// painted as given.</summary>
        private UWPlayerMotion EasyPlayer(DataImport data, int aheadType, int aheadFloor, int aheadTerrain,
            out FakeMotionWorld world)
        {
            world = new FakeMotionWorld(_context);
            world.Paint(8, 9, 8, 12, aheadType, aheadFloor, aheadTerrain);

            return MakePlayer(world, data, 8, 8);
        }

        /// <summary>The first object id in the given range that matches, -1 if none.</summary>
        private static int FindObject(DataImport data, int from, int to, Func<UWCommonObjectProperties.Entry, bool> test)
        {
            for (int id = from; id <= to; id++)
            {
                UWCommonObjectProperties.Entry entry;

                if (data.GameData.CommonObjectProperties.TryGet(id, out entry) && test(entry))
                    return id;
            }

            return -1;
        }

        /// <summary>The creation trap's put_at (the stacked rats): can_place refuses a creature where
        /// another of its kind stands, and takes it a tile away.</summary>
        private void CheckCreatureOnCreature(DataImport data)
        {
            int id = FindObject(data, 0x40, 0x7E, entry => entry.Radius > 0 && entry.Height > 0);
            FakeMotionWorld world = new FakeMotionWorld(_context);
            UWMotionCore core = new UWMotionCore(world, data.GameData.CommonObjectProperties);
            int z = 2 * 8;
            int spotX8 = (10 << 3) + 3;
            int spotY8 = (10 << 3) + 3;

            world.AddBody(10, 10, new UWMotionBody { Index = 5, ItemId = id, XPos = 3, YPos = 3, ZPos = z, IsMobile = true, IsCreature = true });

            bool Fits(int x8, int y8)
            {
                core.Mover = new UWMotionBody { Index = 0, ItemId = id, XPos = x8 & 7, YPos = y8 & 7, ZPos = z };

                return core.CheckIfItemFitsInTile(id, 0, x8, y8, z, true, 0, out int _, out int _);
            }

            Check.Str("put_at: a creature where one of its kind stands; a tile away",
                Fits(spotX8, spotY8) + " " + Fits(spotX8 + 8, spotY8), "False True");
        }

        private void CheckEasyStep(DataImport data)
        {
            Check.Group("Easy step (seg008_1B2A_216 with CheckIfItemFitsInTile on the core)");

            CheckCreatureOnCreature(data);

            if (data == null || data.GameData.CommonObjectProperties == null)
            {
                Fail("easy step", "no COMOBJ.DAT");

                return;
            }

            FakeMotionWorld world;
            UWPlayerMotion player;

            // ------------------------------------------------- flat floor
            player = EasyPlayer(data, 1, 2, 0, out world);
            ExpectBool("easy: a step forward on flat floor", player.EasyStep(UWEasyMovement.CommandStepForward, 0), true);
            ExpectInt("easy: ... half a tile along +y", player.Params.Y, (8 << 8) + 0x80 + 0x80);
            ExpectInt("easy: ... nothing across", player.Params.X, (8 << 8) + 0x80);
            ExpectInt("easy: ... the height kept", player.Params.Z, 0x80);
            ExpectInt("easy: ... into the next tile", player.CurrentTileY, 9);
            ExpectBool("easy: a step back", player.EasyStep(UWEasyMovement.CommandStepBack, 0), true);
            ExpectInt("easy: ... a quarter tile", player.Params.Y, (8 << 8) + 0x80 + 0x40);

            // ------------------------------------------------- wall and steps
            player = EasyPlayer(data, 0, 2, 0, out world);
            ExpectBool("easy: a wall ahead refuses the step", player.EasyStep(UWEasyMovement.CommandStepForward, 0), false);
            ExpectInt("easy: ... the player stays", player.Params.Y, (8 << 8) + 0x80);

            player = EasyPlayer(data, 1, 3, 0, out world);
            ExpectBool("easy: one floor step up is taken", player.EasyStep(UWEasyMovement.CommandStepForward, 0), true);
            ExpectInt("easy: ... standing on it at once", player.Params.Z, 3 * 8 * 8);

            player = EasyPlayer(data, 1, 4, 0, out world);
            ExpectBool("easy: two floor steps up refuse", player.EasyStep(UWEasyMovement.CommandStepForward, 0), false);

            // ------------------------------------------------- the ledge
            player = EasyPlayer(data, 1, 0, 0, out world);
            ExpectBool("easy: the ledge refuses a plain step", player.EasyStep(UWEasyMovement.CommandStepForward, 0), false);
            ExpectBool("easy: ... W steps off it", player.EasyStep(UWEasyMovement.CommandRunForward, 0), true);
            ExpectInt("easy: ... and the fall begins", player.Params.Gravity, -4);
            ExpectBool("easy: ... no step while falling", player.EasyStep(UWEasyMovement.CommandRunForward, 0), false);

            int maxZ;
            bool sound;
            int damage;

            // Half a tile on, the box still leans two eighths over the edge and stands on it.
            ExpectBool("easy: ... settling", RunUntilSettled(player, 200, out maxZ, out sound, out damage) > 0, true);
            ExpectInt("easy: ... still on the edge with the back of the box", player.Params.Z, 0x80);
            ExpectBool("easy: ... the next W step", player.EasyStep(UWEasyMovement.CommandRunForward, 0), true);
            ExpectBool("easy: ... landing below", RunUntilSettled(player, 200, out maxZ, out sound, out damage) > 0, true);
            ExpectInt("easy: ... on floor 0", player.Params.Z, 0);

            // ------------------------------------------------- water
            player = EasyPlayer(data, 1, 2, 1, out world);
            ExpectBool("easy: a plain step from the shore into water refuses", player.EasyStep(UWEasyMovement.CommandStepForward, 0), false);
            ExpectBool("easy: ... W goes in", player.EasyStep(UWEasyMovement.CommandRunForward, 0), true);
            ExpectInt("easy: ... swimming", player.Params.Contact, UWMotionTables.ContactWater);
            ExpectInt("easy: ... the tile state is water", player.PreviousTileState, UWMotionTables.ContactWater);
            ExpectBool("easy: a plain step on in the water", player.EasyStep(UWEasyMovement.CommandStepForward, 0), true);
            player.EasyStep(UWEasyMovement.CommandStepBack, 0);
            player.EasyStep(UWEasyMovement.CommandStepBack, 0);
            ExpectBool("easy: a plain step back onto the shore", player.EasyStep(UWEasyMovement.CommandStepBack, 0), true);
            ExpectInt("easy: ... on the ground again", player.PreviousTileState, UWMotionTables.ContactGround);

            // ------------------------------------------------- levitation over the ledge
            player = EasyPlayer(data, 1, 0, 0, out world);
            player.Abilities = UWPlayerMotion.AbilityLevitate;
            ExpectBool("easy: levitating, a plain step over the ledge", player.EasyStep(UWEasyMovement.CommandStepForward, 0), true);
            ExpectBool("easy: ... and another out over the drop", player.EasyStep(UWEasyMovement.CommandStepForward, 0), true);
            ExpectInt("easy: ... the height held", player.Params.Z, 0x80);
            ExpectInt("easy: ... no gravity", player.Params.Gravity, 0);
            ExpectInt("easy: ... in the air", player.Params.Contact, UWMotionTables.ContactAirborne);

            // Modern, levitating three floor steps over flat floor: the step keeps the
            // height and the player in the air - the motion state levitating (bits 8), so no footstep.
            player = EasyPlayer(data, 1, 2, 0, out world);
            player.Modern = true;
            player.Abilities = UWPlayerMotion.AbilityLevitate;
            player.Params.Z = 0x80 + (3 * 64);
            ExpectBool("easy: Modern, levitating high, a step forward", player.EasyStep(UWEasyMovement.CommandStepForward, 0), true);
            ExpectInt("easy: ... the height held", player.Params.Z, 0x80 + (3 * 64));
            ExpectInt("easy: ... in the air, levitating (motion bits 8)", player.Params.Contact * 100 + player.SurfaceBits,
                (UWMotionTables.ContactAirborne * 100) + 8);

            // ------------------------------------------------- objects
            int block = FindObject(data, 0x140, 0x1BF, e => e.IsSolid && !e.Is3DModel && e.Height > 8 && (e.Radius & 7) > 0 && (e.Radius & 7) < 4);

            if (block < 0)
                Fail("easy: a solid object that is no 3D model", "none in COMOBJ 0x140-0x1BF");
            else
            {
                player = EasyPlayer(data, 1, 2, 0, out world);
                world.AddBody(8, 9, new UWMotionBody { Index = 0x200, ItemId = block, XPos = 4, YPos = 1, ZPos = 16 });
                ExpectBool("easy: a solid object in the way refuses (0x" + block.ToString("X") + ")",
                    player.EasyStep(UWEasyMovement.CommandStepForward, 0), false);
            }

            int tableId = FindObject(data, 0x140, 0x1BF, e => e.IsSolid && e.Is3DModel && e.Height >= 8 && e.Height <= 16 && (e.Radius & 7) > 0 && (e.Radius & 7) < 4);

            if (tableId < 0)
                Fail("easy: a 3D model to stand on", "none in COMOBJ 0x140-0x1BF with a height of 8 to 16");
            else
            {
                UWCommonObjectProperties.Entry table;

                // Floating at 16 over a floor of 0, so that no ledge corner is higher than the top.
                data.GameData.CommonObjectProperties.TryGet(tableId, out table);
                world = new FakeMotionWorld(_context);
                world.Paint(1, 1, 30, 30, 1, 0, 0);
                player = MakePlayer(world, data, 8, 8);
                player.Abilities = UWPlayerMotion.AbilityLevitate;
                player.Params.Z = 0x80;
                world.AddBody(8, 9, new UWMotionBody { Index = 0x200, ItemId = tableId, XPos = 4, YPos = 1, ZPos = 0 });
                ExpectBool("easy: a step onto a 3D model below the feet (0x" + tableId.ToString("X") + ")",
                    player.EasyStep(UWEasyMovement.CommandStepForward, 0), true);
                ExpectInt("easy: ... standing on its top", player.Params.Z, table.Height * 8);
                ExpectInt("easy: ... as on the ground", player.Params.Contact, UWMotionTables.ContactGround);
            }

            // ------------------------------------------------- move triggers (Trigger_ovr153_3B via CollideObjects)
            player = EasyPlayer(data, 1, 2, 0, out world);
            world.AddBody(8, 9, new UWMotionBody { Index = 0x300, ItemId = UWObjectMechanics.MoveTriggerId, XPos = 4, YPos = 2, ZPos = 16 });
            world.Log.Clear();
            player.EasyStep(UWEasyMovement.CommandStepForward, 0);
            ExpectInt("trigger: an easy step into reach tells the world", world.Log.FindAll(s => s == "trigger 768").Count, 1);
            player.EasyStep(UWEasyMovement.CommandStepForward, 0);
            ExpectInt("trigger: ... and the next step inside reach again", world.Log.FindAll(s => s == "trigger 768").Count, 2);

            player = EasyPlayer(data, 1, 2, 0, out world);
            world.AddBody(8, 9, new UWMotionBody { Index = 0x300, ItemId = UWObjectMechanics.MoveTriggerId, XPos = 4, YPos = 2, ZPos = 16 });
            world.Log.Clear();
            RunFrames(player, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkSlow, 12);
            ExpectBool("trigger: walking over it the motion frames tell the world more than once",
                world.Log.FindAll(s => s == "trigger 768").Count > 1, true);
            world.Log.Clear();
            RunFrames(player, UWPlayerMotion.Command.None, 0, 10);
            world.Log.Clear();
            RunFrames(player, UWPlayerMotion.Command.None, 0, 5);
            ExpectInt("trigger: standing still, no frame and no trigger", world.Log.Count, 0);

            // ------------------------------------------------- the gate
            player = EasyPlayer(data, 1, 2, 0, out world);
            player.Params.Speed = player.MotionWeight;
            ExpectBool("easy: no step at the motion weight's speed", player.MayEasyMove, false);
            player.Params.Speed = player.MotionWeight - 1;
            ExpectBool("easy: ... but just below it", player.EasyStep(UWEasyMovement.CommandStepForward, 0), true);
            ExpectInt("easy: ... and the step clears the speed", player.Params.Speed, 0);
        }
    }
}
