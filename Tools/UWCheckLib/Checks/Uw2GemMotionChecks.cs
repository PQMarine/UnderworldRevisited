using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE LARGE BLACKROCK GEM'S FACETS CAN BE REACHED: on level 5 the player walks from 28/37 north towards the gem at
    /// 28/40 (fine 3/3, COMOBJ radius 5) in each motion mode; the south facet's move trigger (28/39, fine 2/7) must be hit
    /// before the gem stops him.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void GemFacetWalk(DataImport import)
        {
            UWLevel level = import.Session.World.Levels[4];
            UWObject facet = level.GetTile(28, 39).ObjectsInTile.Find(o => o != null && o.ID == UWObjectMechanics.MoveTriggerId);
            int facetIndex = level.Masterlist.IndexOf(facet);

            foreach (int mode in new[] { 0, 1, 2 })
            foreach (bool north in new[] { false, true })
            {
                LevelMotionWorld world = new LevelMotionWorld(_context, level, import.GameData.Terrain, 5);
                UWPlayerMotion player = new UWPlayerMotion(world, import.GameData.CommonObjectProperties);

                player.PlaceInTile(28, north ? 43 : 37);
                player.CameraYaw = north ? 0x8000 : 0;
                player.MotionYaw = north ? 0x8000 : 0;
                player.Precise = mode > 0;
                player.FineTicks = mode > 0;
                player.Modern = mode == 2;
                player.RampFrameTicks = 0;
                player.TerrainWordAt = (tx, ty) =>
                {
                    UWTile tile = level.GetTile(tx, ty);

                    return tile != null ? import.GameData.Terrain.Uw2.Word(tile.TextureFloor) : 0;
                };

                int rate = mode == 0 ? 32 : 60;
                double furthest = north ? 99.0 : 0.0;

                for (int frame = 0; frame < 4 * rate; frame++)
                {
                    player.MotionCommand = UWPlayerMotion.Command.Walk;
                    player.Walk = UWPlayerMotion.WalkRun;
                    player.Frame(mode == 0 ? 8 : (frame & 1) == 0 ? ModernFrameA : ModernFrameB);
                    furthest = north ? Math.Min(furthest, player.FineY / 256.0) : Math.Max(furthest, player.FineY / 256.0);
                }

                string modeName = mode == 2 ? "Modern" : mode == 1 ? "Smooth" : "Original";

                Check.Str("uw2 gem: level 5, " + modeName + (north ? ": walking south at the gem hits a north facet's trigger (furthest y " : ": walking north at the gem hits the south facet's trigger (furthest y ")
                    + furthest.ToString("F2") + ", triggers " + string.Join(",", world.Triggers) + ")",
                    (north ? world.Triggers.Exists(i => level.Masterlist[i].TileY == 40 && level.Masterlist[i].YPos == 6) : world.Triggers.Contains(facetIndex)).ToString(), "True");
            }

            WallTriggerWalk(import);
            FrazniumFieldWalk(import);
            BenchClimbWalk(import);
        }

        /// <summary>
        /// UP ONTO THE BENCH WITH A RUNNING JUMP (UW2 level 4): one must jump onto the bench in front, and must be on it to get
        /// on behind it. The bench 0x150 (height 9, radius 2) stands on 54/10 at fine 4/5 and fills the one tile wide passage.
        /// The player runs south from 54/11, jumps a little way on and must come onto the bench (north of y 10.6) in each motion
        /// mode. Modern runs up to full speed sooner, meets the bench's side with its feet still below the top, and the motor
        /// drops the speed into it for the rest of the jump unless it is handled.
        /// </summary>
        private void BenchClimbWalk(DataImport import)
        {
            UWLevel level = import.Session.World.Levels[3];
            List<string> results = new List<string>();
            List<string> detail = new List<string>();

            foreach (int mode in new[] { 0, 1, 2 })
            foreach (int yaw in new[] { 33323, 0x8000, 0x7800, 0x8800 })
            {
                LevelMotionWorld world = new LevelMotionWorld(_context, level, import.GameData.Terrain, 5);
                UWPlayerMotion player = new UWPlayerMotion(world, import.GameData.CommonObjectProperties);
                int rate = mode == 0 ? 32 : 60;
                double furthest = 99.0;
                bool jumped = false;

                player.PlaceAt((54 << 8) + 102, (11 << 8) + 159, 504, yaw);
                player.Precise = mode > 0;
                player.FineTicks = mode > 0;
                player.Modern = mode == 2;
                player.RampFrameTicks = 0;
                player.TerrainWordAt = (tx, ty) =>
                {
                    UWTile tile = level.GetTile(tx, ty);

                    return tile != null ? import.GameData.Terrain.Uw2.Word(tile.TextureFloor) : 0;
                };

                for (int frame = 0; frame < 4 * rate; frame++)
                {
                    // A running jump a little way on, as one climbs it (one has to jump).
                    bool jumpNow = !jumped && player.FineY / 256.0 < 11.50;

                    jumped |= jumpNow;
                    player.MotionCommand = jumpNow ? UWPlayerMotion.Command.Jump : UWPlayerMotion.Command.Walk;
                    player.Walk = UWPlayerMotion.WalkRun;
                    player.Frame(mode == 0 ? 8 : (frame & 1) == 0 ? ModernFrameA : ModernFrameB);
                    furthest = Math.Min(furthest, player.FineY / 256.0);

                }

                results.Add(furthest < 10.6 ? "1" : "0");
                detail.Add(furthest.ToString("F2"));
            }

            Check.Str("uw2 level 4: a running jump south from 54/11 comes onto the bench on 54/10 (Original, Smooth, Modern; SAVE2's heading, south, a little either way; furthest y "
                + string.Join(" ", detail) + ")", string.Join("", results), "111111111111");
        }

        /// <summary>
        /// THE FRAZNIUM FORCE FIELD LETS THE WEARER THROUGH IN EACH MOTION MODE. Level 16: the field 0x16D at 31/33 fine 3/3,
        /// move triggers that lower it (owner 1) at the centres of 30/33 and 32/33 and that raise it for the wearer (owner 0) at
        /// fine 0 and 6 of 31/33 (hack 11, check_fraznium). The player walks west from 32/33; the trap's effect is played here
        /// (the field to z 0x7F or 0) and the host's pacer too (a trigger once a quarter second); he must reach 30/33. In the
        /// original he stutters briefly and passes.
        /// </summary>
        private void FrazniumFieldWalk(DataImport import)
        {
            UWLevel level = import.Session.World.Levels[15];
            UWObject field = level.GetTile(31, 33).ObjectsInTile.Find(o => o != null && o.ID == UWTrapRulesUw2.ForceFieldId);
            List<string> results = new List<string>();

            if (field == null)
            {
                Check.Fail("uw2 level 16: the fraznium force field", "no field at 31/33");
                return;
            }

            int fieldZ = field.ZPos;

            foreach (int mode in new[] { 0, 1, 2 })
            foreach (int start in new[] { 0, 1, 2 })
            {
                LevelMotionWorld world = new LevelMotionWorld(_context, level, import.GameData.Terrain, 5);
                UWPlayerMotion player = new UWPlayerMotion(world, import.GameData.CommonObjectProperties);
                int rate = mode == 0 ? 32 : 60;
                List<int> reported = new List<int>();
                Dictionary<int, long> firedUnit = new Dictionary<int, long>();
                double clock = 0.0;

                field.ZPos = fieldZ;
                world.OnTrigger = index => reported.Add(index);

                // SAVE2's spot (fine 174/154 in 32/33, heading 48593) and two more headings from there.
                player.PlaceAt((32 << 8) + 174, (33 << 8) + 154, 768, start == 0 ? 48593 : start == 1 ? 0xC000 : 0xB800);
                player.Precise = mode > 0;
                player.FineTicks = mode > 0;
                player.Modern = mode == 2;
                player.RampFrameTicks = 0;
                player.TerrainWordAt = (tx, ty) =>
                {
                    UWTile tile = level.GetTile(tx, ty);

                    return tile != null ? import.GameData.Terrain.Uw2.Word(tile.TextureFloor) : 0;
                };

                for (int frame = 0; frame < 4 * rate && player.TileX > 30; frame++)
                {
                    int ticks = mode == 0 ? 8 : (frame & 1) == 0 ? ModernFrameA : ModernFrameB;

                    reported.Clear();
                    player.MotionCommand = UWPlayerMotion.Command.Walk;
                    player.Walk = UWPlayerMotion.WalkRun;
                    player.Frame(ticks);
                    clock += mode == 0 ? ticks : ticks / 256.0;

                    // The host after the frame: the reported triggers in order, each once a clock unit (UWTriggerPacer,
                    // 16 PIT ticks), the trap's effect on the field.
                    long unit = (long)(clock / UWTriggerPacer.SpacingTicks);

                    foreach (int index in reported)
                    {
                        if (firedUnit.TryGetValue(index, out long last) && last >= unit)
                            continue;

                        firedUnit[index] = unit;
                        field.ZPos = level.Masterlist[index].TileX == 31 ? 0x7F : 0;
                    }
                }

                results.Add(player.TileX <= 30 ? "1" : "0");
            }

            field.ZPos = fieldZ;

            Check.Str("uw2 level 16: wearing fraznium, walking west from 32/33 passes the force field at 31/33 (Original, Smooth, Modern; from SAVE2's spot at its heading, due west, a little south of west)",
                string.Join("", results), "111111111");
        }

        /// <summary>
        /// A MOVE TRIGGER INSIDE A WALL: at the dead end 44/33 on level 5 the trigger lies in the solid tile 44/32 at fine 3/6,
        /// two eighths behind the wall face; walking south from 44/35 into the wall must fire it in each motion mode.
        /// </summary>
        private void WallTriggerWalk(DataImport import)
        {
            UWLevel level = import.Session.World.Levels[4];
            UWObject trigger = level.GetTile(44, 32).ObjectsInTile.Find(o => o != null && o.ID == UWObjectMechanics.MoveTriggerId);
            int triggerIndex = level.Masterlist.IndexOf(trigger);
            List<string> results = new List<string>();

            foreach (int mode in new[] { 0, 1, 2 })
            foreach (int yaw in new[] { 0x8000, 0x7800, 0x8800 })
            {
                LevelMotionWorld world = new LevelMotionWorld(_context, level, import.GameData.Terrain, 5);
                UWPlayerMotion player = new UWPlayerMotion(world, import.GameData.CommonObjectProperties);

                player.PlaceInTile(44, 35);
                player.CameraYaw = yaw;
                player.MotionYaw = yaw;
                player.Precise = mode > 0;
                player.FineTicks = mode > 0;
                player.Modern = mode == 2;
                player.RampFrameTicks = 0;
                player.TerrainWordAt = (tx, ty) =>
                {
                    UWTile tile = level.GetTile(tx, ty);

                    return tile != null ? import.GameData.Terrain.Uw2.Word(tile.TextureFloor) : 0;
                };

                int rate = mode == 0 ? 32 : 60;

                for (int frame = 0; frame < 4 * rate; frame++)
                {
                    player.MotionCommand = UWPlayerMotion.Command.Walk;
                    player.Walk = UWPlayerMotion.WalkRun;
                    player.Frame(mode == 0 ? 8 : (frame & 1) == 0 ? ModernFrameA : ModernFrameB);
                }

                results.Add(world.Triggers.Contains(triggerIndex) ? "1" : "0");
            }

            Check.Str("uw2 level 5: walking south into the dead end 44/33 fires the trigger in the wall 44/32 (Original, Smooth, Modern; straight, a little left, a little right)",
                string.Join("", results), "111111111");
        }
    }
}
