using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE GOLDEN TRACE: a real level of each game, a seeded generator and
        /// a fixed script of input, run through the core frame by frame, and what happened pinned in Pins/golden-trace.txt -
        /// a hash of the state for every second and the list of events (a tile changed, a move trigger met, a landing,
        /// fall damage, water entered, a state changed).
        ///
        /// WHAT IT REACHES is what runs in the core on a real level: the player's motion (UWPlayerMotion over the
        /// level's tiles and objects, LevelMotionWorld), in the original's 32 frames a second and in the modern motion's
        /// 60. The script has no creatures, attacks, spells or level changes.
        ///
        /// The script: walk north, turn, run, jump, walk back, slide both ways, turn east and walk into whatever is there,
        /// a standing jump, four easy steps, run south. The start is a fixed open tile of the level (the second game's new
        /// game tile, the first game's middle open tile of level 1). Re-record with --only GoldenTrace --record when a
        /// change of the motion is meant.
        /// </summary>
        private void CheckGoldenTrace(CheckContext context)
        {
            Check.Group("Golden trace (the player's motion on a real level of each game, scripted, pinned per second)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession before = Session;

            try
            {
                DataImport uw1 = context.Data;

                if (uw1 != null && uw1.Session.World.Levels != null && uw1.Session.World.Levels.Count > 0)
                {
                    UWLevel level = uw1.Session.World.Levels[0];
                    int tile = GoldenMiddleOpenTile(level);

                    GoldenRun("uw1", uw1, level, tile % UWWorldScale.TilesPerAxis, tile / UWWorldScale.TilesPerAxis, false, now);
                    GoldenRun("uw1", uw1, level, tile % UWWorldScale.TilesPerAxis, tile / UWWorldScale.TilesPerAxis, true, now);
                }

                if (context.Uw2DataPath != null)
                {
                    DataImport uw2 = new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    if (uw2.Session.World.Levels != null && uw2.Session.World.Levels.Count > 0 && uw2.Session.World.Levels[0] != null)
                    {
                        GoldenRun("uw2", uw2, uw2.Session.World.Levels[0], UWGameProfileUw2.NewGameTileX, UWGameProfileUw2.NewGameTileY, false, now);
                        GoldenRun("uw2", uw2, uw2.Session.World.Levels[0], UWGameProfileUw2.NewGameTileX, UWGameProfileUw2.NewGameTileY, true, now);
                    }
                }
                else
                {
                    Check.Pass("golden trace: uw2", "no second game here: skipped");
                }

                ComparePins(context, "golden-trace.txt", "golden trace", now, key => key.Substring(0, key.IndexOf(' ', 4)));
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>The open tile halfway through the level's list of open tiles in tile order.</summary>
        private static int GoldenMiddleOpenTile(UWLevel level)
        {
            List<int> open = new List<int>();

            for (int at = 0; at < level.TileData.Length; at++)
                if (level.TileData[at] != null && level.TileData[at].TileType == UWTile.TileTypeEnum.open)
                    open.Add(at);

            return open.Count > 0 ? open[open.Count / 2] : 0;
        }

        /// <summary>One scripted run; its per-second hashes and its events into now under "game mode ...".</summary>
        private void GoldenRun(string game, DataImport data, UWLevel level, int tileX, int tileY, bool modern,
            SortedDictionary<string, string> now)
        {
            Session = new UWGameSession(data.GameData, 0x1234);

            LevelMotionWorld world = new LevelMotionWorld(_context, level, data.GameData.Terrain, 0x1234);
            UWPlayerMotion player = new UWPlayerMotion(world, data.GameData.CommonObjectProperties);
            string mode = modern ? "modern" : "original";
            int framesPerSecond = modern ? 60 : 32;

            player.PlaceInTile(tileX, tileY);
            player.Precise = modern;
            player.FineTicks = modern;
            player.Modern = modern;
            player.RampFrameTicks = 0;

            if (game == "uw2" && data.GameData.Terrain != null && data.GameData.Terrain.Uw2 != null)
            {
                UWTerrainUw2 terrain = data.GameData.Terrain.Uw2;

                player.TerrainWordAt = (tx, ty) =>
                {
                    UWTile tile = level.GetTile(tx, ty);

                    return tile != null ? terrain.Word(tile.TextureFloor) : 0;
                };
            }

            List<string> events = new List<string>();
            StringBuilder secondTrace = new StringBuilder();
            int yaw = 0;
            int frame = 0;
            int second = 0;
            int triggersSeen = 0;

            void Event(string what)
            {
                events.Add(string.Format("{0}:{1}", frame, what));
            }

            void Run(double seconds, UWPlayerMotion.Command command, int walk, int turnPerFrame)
            {
                int count = (int)(seconds * framesPerSecond);

                for (int at = 0; at < count; at++)
                {
                    yaw = (yaw + turnPerFrame) & 0xFFFF;
                    player.MotionYaw = yaw;
                    player.MotionCommand = command;
                    player.Walk = walk;
                    player.Frame(modern ? ((frame & 1) == 0 ? ModernFrameA : ModernFrameB) : 8);

                    UWPlayerMotion.FrameResult result = player.Last;

                    if (result.TileChanged)
                        Event("tile " + (player.Params.X >> 8) + "/" + (player.Params.Y >> 8));
                    if (result.ImpactValue > 0 || result.FallDamage > 0)
                        Event("impact " + result.ImpactValue + " damage " + result.FallDamage);
                    if (result.EnteredWater)
                        Event("water");
                    if (result.StateChanged)
                        Event("state " + player.CurrentState);
                    if (result.HeadOnStop)
                        Event("wall");

                    for (; triggersSeen < world.Triggers.Count; triggersSeen++)
                        Event("trigger " + world.Triggers[triggersSeen]);

                    secondTrace.Append(player.Params.X).Append(',').Append(player.Params.Y).Append(',').Append(player.Params.XFrac).Append(',').Append(player.Params.YFrac).Append(',').Append(player.Params.Z).Append(',')
                        .Append(player.MotionYaw & 0xFFFF).Append(',').Append(player.Params.Speed).Append(',').Append(player.Params.Contact)
                        .Append(',').Append((int)player.CurrentState).Append(';');

                    frame++;

                    if (frame % framesPerSecond == 0)
                    {
                        now[string.Format("{0} {1} second {2:00}", game, mode, second++)] = GoldenHash(secondTrace.ToString())
                            + " at " + (player.Params.X >> 8) + "/" + (player.Params.Y >> 8) + " z" + player.Params.Z;
                        secondTrace.Clear();
                    }
                }
            }

            Run(2, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkSlow, 0);
            Run(1, UWPlayerMotion.Command.None, 0, 0x4000 / framesPerSecond);
            Run(2, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 0);
            Run(1.0 / framesPerSecond, UWPlayerMotion.Command.Jump, UWPlayerMotion.WalkRun, 0);
            Run(1.5, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 0);
            Run(1, UWPlayerMotion.Command.Back, UWPlayerMotion.WalkSlow, 0);
            Run(1, UWPlayerMotion.Command.SlideLeft, UWPlayerMotion.WalkSlow, 0);
            Run(1, UWPlayerMotion.Command.SlideRight, UWPlayerMotion.WalkSlow, 0);
            Run(1, UWPlayerMotion.Command.None, 0, 0x4000 / framesPerSecond);
            Run(3, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 0);
            Run(1.0 / framesPerSecond, UWPlayerMotion.Command.StandingJump, 0, 0);
            Run(1.5, UWPlayerMotion.Command.None, 0, 0);

            foreach (int step in new[] { UWEasyMovement.CommandStepForward, UWEasyMovement.CommandStepForward, UWEasyMovement.CommandStepBack,
                UWEasyMovement.CommandStepForward })
                Event("easy " + player.EasyStep(step, yaw) + " " + (player.Params.X >> 8) + "/" + (player.Params.Y >> 8));

            Run(2, UWPlayerMotion.Command.None, 0, 0x8000 / framesPerSecond / 2);
            Run(3, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 0);

            now[string.Format("{0} {1} events", game, mode)] = events.Count + " " + GoldenHash(string.Join("|", events));
            now[string.Format("{0} {1} end", game, mode)] = (player.Params.X >> 8) + "/" + (player.Params.Y >> 8) + " fine "
                + (player.Params.X & 0xFF) + "/" + (player.Params.Y & 0xFF) + " z" + player.Params.Z + " yaw " + (player.MotionYaw & 0xFFFF)
                + " " + player.CurrentState + ", " + frame + " frames, the generator at " + Session.Random.Next(0x8000);

            Check.Pass(string.Format("golden trace: {0} {1} ran", game, mode),
                frame + " frames from " + tileX + "/" + tileY + ", " + events.Count + " events, " + world.Triggers.Count + " triggers");
        }

        private static string GoldenHash(string text)
        {
            using (SHA256 hash = SHA256.Create())
                return Convert.ToHexString(hash.ComputeHash(Encoding.UTF8.GetBytes(text))).Substring(0, 24);
        }
    }
}
