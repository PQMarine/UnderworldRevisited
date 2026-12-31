using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// TWO POINTS OF THE MOTION, in Original and in Modern on the level data: (1) the trap floor of UW2 level 3 at 60/58
        /// opens under a player standing still and he falls past the teleport trigger hanging above the pit's floor - it must
        /// be met (the original's fall aims at its top, set_targz); (3) the ice level's stairs arrive at L26 6/32, where the
        /// return trigger lies one eighth into the player's box - a first step south must not meet it (the original's grid), a
        /// step north must.
        /// </summary>
        private void CheckUw2RedditReport(CheckContext context)
        {
            Check.Group("A player's report on Reddit, the motion's points (UW2)");

            string data = context.Uw2DataPath;

            if (data == null)
            {
                Check.Pass("reddit report", "no second game here: skipped");

                return;
            }

            UWGameSession before = Session;

            try
            {
                foreach (bool modern in new[] { false, true })
                {
                    string mode = modern ? "Modern" : "Original";

                    // (1) The pit opens under the player standing in 60/58: both squares' floors drop to 0 (the pit traps
                    // #910 and #894), the player falls straight down.
                    DataImport import = new DataImport(data, null, null, UWGameProfiles.Uw2);

                    Session = import.Session;

                    LevelMotionWorld level = new LevelMotionWorld(_context, import.Session.World.Levels[2], import.GameData.Terrain, 1);
                    UWPlayerMotion motion = RedditMotion(level, import, modern, 60, 58, 0);

                    import.Session.World.Levels[2].GetTile(60, 58).FloorHeight = 0;
                    import.Session.World.Levels[2].GetTile(60, 59).FloorHeight = 0;

                    // As the trap does for the player on the square (UWTrapRulesUw2.MovePlayerWithFloor): the floor sank from 12 to 0
                    // under the feet, the fall begins.
                    motion.FollowFloor(12 << 3, 0, false);

                    int frame = RedditRun(level, motion, modern, 0, 400);

                    Check.Bool("reddit 1: " + mode + ", the trap floor at 60/58 opens under a standing player and the falling "
                        + "body meets the teleport trigger above the pit's floor (frame " + frame + ", z " + motion.Params.Z + ")",
                        frame >= 0, true);

                    // (3) Arrival at L26 6/32: south first meets nothing, north meets the return trigger.
                    foreach (bool south in new[] { true, false })
                    {
                        import = new DataImport(data, null, null, UWGameProfiles.Uw2);
                        Session = import.Session;

                        level = new LevelMotionWorld(_context, import.Session.World.Levels[25], import.GameData.Terrain, 1);
                        motion = RedditMotion(level, import, modern, 6, 32, south ? 0x8000 : 0);
                        frame = RedditRun(level, motion, modern, UWPlayerMotion.WalkRun / 4, 40);

                        Check.Bool("reddit 3: " + mode + ", arriving at L26 6/32 and walking " + (south ? "south meets no trigger"
                            : "north meets the return trigger") + " (frame " + frame + ")", south ? frame < 0 : frame >= 0, true);
                    }

                    // The ice slope of level 4, 50-53/61, falling west to flat ice: standing still on 50/61 the player slides down and on
                    // across the flat ice, as Original and Smooth do (the original's stale slide push does not brake Modern's motor).
                    import = new DataImport(data, null, null, UWGameProfiles.Uw2);
                    Session = import.Session;

                    UWLevel ice = import.Session.World.Levels[3];
                    UWTerrainUw2 terrain = import.GameData.Terrain.Uw2;

                    level = new LevelMotionWorld(_context, ice, import.GameData.Terrain, 1);
                    motion = RedditMotion(level, import, modern, 50, 61, 0);
                    motion.TerrainWordAt = (tx, ty) =>
                    {
                        UWTile tile = ice.GetTile(tx, ty);

                        return tile != null ? terrain.Word(tile.TextureFloor) : 0;
                    };

                    for (int at = 0; at < (modern ? 120 : 64); at++)
                    {
                        motion.MotionCommand = UWPlayerMotion.Command.None;
                        motion.Frame(modern ? ((at & 1) == 0 ? ModernFrameA : ModernFrameB) : 8);
                    }

                    Check.Bool("ice slope off to flat ice: " + mode + ", from 50/61 standing still slides west past 48.5 in two seconds (x "
                        + (motion.FineX / 256.0).ToString("F2") + ")", motion.FineX / 256.0 < 48.5, true);
                }
            }
            finally
            {
                Session = before;
            }
        }

        private static UWPlayerMotion RedditMotion(LevelMotionWorld level, DataImport import, bool modern, int tileX, int tileY, int heading)
        {
            UWPlayerMotion motion = new UWPlayerMotion(level, import.GameData.CommonObjectProperties);

            motion.PlaceInTile(tileX, tileY);
            motion.Precise = modern;
            motion.FineTicks = modern;
            motion.Modern = modern;
            motion.RampFrameTicks = modern ? 0 : 8;
            motion.CameraYaw = heading;
            motion.PlaceAt(motion.Params.X, motion.Params.Y, motion.Params.Z, heading);

            return motion;
        }

        /// <summary>Frames at a walk speed until a move trigger is met; its frame, -1 for none.</summary>
        private static int RedditRun(LevelMotionWorld level, UWPlayerMotion motion, bool modern, int walk, int frames)
        {
            for (int at = 0; at < frames; at++)
            {
                motion.MotionCommand = UWPlayerMotion.Command.Walk;
                motion.Walk = walk;

                if (modern)
                    motion.Frame((at & 1) == 0 ? ModernFrameA : ModernFrameB);
                else
                    motion.Frame(8);

                if (level.Triggers.Count > 0)
                    return at;
            }

            return -1;
        }
    }
}
