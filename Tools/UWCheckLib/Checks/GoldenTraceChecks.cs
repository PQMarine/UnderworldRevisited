using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public static partial class SelfChecks
    {
        /// <summary>
        /// THE GOLDEN TRACE (cleanup plan 2, phase A step 1, 2026-11-28): a real level of each game, a seeded generator and
        /// a fixed script of input, run through the core frame by frame, and what happened pinned in Pins/golden-trace.txt -
        /// a hash of the state for every second and the list of events (a tile changed, a move trigger met, a landing,
        /// fall damage, water entered, a state changed). The same file is later the C++ twin's oracle.
        ///
        /// WHAT IT REACHES TODAY is what runs in the core on a real level: the player's motion (UWPlayerMotion over the
        /// level's tiles and objects, LevelMotionWorld), in the original's 32 frames a second and in the modern motion's
        /// 60. The creatures, the blow, the spells and the level change still live on the Unity side; phases D and E move
        /// them into the core, and with them into this trace (the plan's walk, use, fight, cast and level change).
        ///
        /// The script: walk north, turn, run, jump, walk back, slide both ways, turn east and walk into whatever is there,
        /// a standing jump, four easy steps, run south. The start is a fixed open tile of the level (the second game's new
        /// game tile, the first game's middle open tile of level 1). Re-record with --only GoldenTrace --record when a
        /// change of the motion is meant.
        /// </summary>
        private static void fCheckGoldenTrace(CheckContext pOContext)
        {
            Check.Group("Golden trace (the player's motion on a real level of each game, scripted, pinned per second)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                DataImport lOUw1 = pOContext.Data;

                if (lOUw1 != null && lOUw1.Levels != null && lOUw1.Levels.Count > 0)
                {
                    UWLevel lOLevel = lOUw1.Levels[0];
                    int liTile = fGoldenMiddleOpenTile(lOLevel);

                    fGoldenRun("uw1", lOUw1, lOLevel, liTile % UWWorldScale.TilesPerAxis, liTile / UWWorldScale.TilesPerAxis, false, lONow);
                    fGoldenRun("uw1", lOUw1, lOLevel, liTile % UWWorldScale.TilesPerAxis, liTile / UWWorldScale.TilesPerAxis, true, lONow);
                }

                if (pOContext.Uw2DataPath != null)
                {
                    DataImport lOUw2 = new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    if (lOUw2.Levels != null && lOUw2.Levels.Count > 0 && lOUw2.Levels[0] != null)
                    {
                        fGoldenRun("uw2", lOUw2, lOUw2.Levels[0], UWGameProfileUw2.NewGameTileX, UWGameProfileUw2.NewGameTileY, false, lONow);
                        fGoldenRun("uw2", lOUw2, lOUw2.Levels[0], UWGameProfileUw2.NewGameTileX, UWGameProfileUw2.NewGameTileY, true, lONow);
                    }
                }
                else
                {
                    Check.Pass("golden trace: uw2", "no second game here: skipped");
                }

                fComparePins(pOContext, "golden-trace.txt", "golden trace", lONow, lsKey => lsKey.Substring(0, lsKey.IndexOf(' ', 4)));
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>The open tile halfway through the level's list of open tiles in tile order.</summary>
        private static int fGoldenMiddleOpenTile(UWLevel pOLevel)
        {
            List<int> liOpen = new List<int>();

            for (int liAt = 0; liAt < pOLevel.TileData.Length; liAt++)
                if (pOLevel.TileData[liAt] != null && pOLevel.TileData[liAt].TileType == UWTile.TileTypeEnum.open)
                    liOpen.Add(liAt);

            return liOpen.Count > 0 ? liOpen[liOpen.Count / 2] : 0;
        }

        /// <summary>One scripted run; its per-second hashes and its events into pONow under "game mode ...".</summary>
        private static void fGoldenRun(string psGame, DataImport pOData, UWLevel pOLevel, int piTileX, int piTileY, bool pbModern,
            SortedDictionary<string, string> pONow)
        {
            UWGameSession.MakeCurrent(new UWGameSession(pOData.GameData, 0x1234));

            LevelMotionWorld lOWorld = new LevelMotionWorld(pOLevel, pOData.Terrain, 0x1234);
            UWPlayerMotion lOPlayer = new UWPlayerMotion(lOWorld, pOData.CommonObjectProperties);
            string lsMode = pbModern ? "modern" : "original";
            int liFramesPerSecond = pbModern ? 60 : 32;

            lOPlayer.PlaceInTile(piTileX, piTileY);
            lOPlayer.Precise = pbModern;
            lOPlayer.FineTicks = pbModern;
            lOPlayer.Modern = pbModern;
            lOPlayer.RampFrameTicks = 0;

            if (psGame == "uw2" && pOData.Terrain != null && pOData.Terrain.Uw2 != null)
            {
                UWTerrainUw2 lOTerrain = pOData.Terrain.Uw2;

                lOPlayer.TerrainWordAt = (piTx, piTy) =>
                {
                    UWTile lOTile = pOLevel.GetTile(piTx, piTy);

                    return lOTile != null ? lOTerrain.Word(lOTile.TextureFloor) : 0;
                };
            }

            List<string> lsEvents = new List<string>();
            StringBuilder lOSecond = new StringBuilder();
            int liYaw = 0;
            int liFrame = 0;
            int liSecond = 0;
            int liTriggersSeen = 0;

            void Event(string psWhat)
            {
                lsEvents.Add(string.Format("{0}:{1}", liFrame, psWhat));
            }

            void Run(double pdSeconds, UWPlayerMotion.Command peCommand, int piWalk, int piTurnPerFrame)
            {
                int liCount = (int)(pdSeconds * liFramesPerSecond);

                for (int liAt = 0; liAt < liCount; liAt++)
                {
                    liYaw = (liYaw + piTurnPerFrame) & 0xFFFF;
                    lOPlayer.MotionYaw = liYaw;
                    lOPlayer.MotionCommand = peCommand;
                    lOPlayer.Walk = piWalk;
                    lOPlayer.Frame(pbModern ? ((liFrame & 1) == 0 ? ModernFrameA : ModernFrameB) : 8);

                    UWPlayerMotion.FrameResult lOResult = lOPlayer.Last;

                    if (lOResult.TileChanged)
                        Event("tile " + (lOPlayer.Params.X >> 8) + "/" + (lOPlayer.Params.Y >> 8));
                    if (lOResult.ImpactValue > 0 || lOResult.FallDamage > 0)
                        Event("impact " + lOResult.ImpactValue + " damage " + lOResult.FallDamage);
                    if (lOResult.EnteredWater)
                        Event("water");
                    if (lOResult.StateChanged)
                        Event("state " + lOPlayer.CurrentState);
                    if (lOResult.HeadOnStop)
                        Event("wall");

                    for (; liTriggersSeen < lOWorld.Triggers.Count; liTriggersSeen++)
                        Event("trigger " + lOWorld.Triggers[liTriggersSeen]);

                    lOSecond.Append(lOPlayer.Params.X).Append(',').Append(lOPlayer.Params.Y).Append(',').Append(lOPlayer.Params.XFrac).Append(',').Append(lOPlayer.Params.YFrac).Append(',').Append(lOPlayer.Params.Z).Append(',')
                        .Append(lOPlayer.MotionYaw & 0xFFFF).Append(',').Append(lOPlayer.Params.Speed).Append(',').Append(lOPlayer.Params.Contact)
                        .Append(',').Append((int)lOPlayer.CurrentState).Append(';');

                    liFrame++;

                    if (liFrame % liFramesPerSecond == 0)
                    {
                        pONow[string.Format("{0} {1} second {2:00}", psGame, lsMode, liSecond++)] = fGoldenHash(lOSecond.ToString())
                            + " at " + (lOPlayer.Params.X >> 8) + "/" + (lOPlayer.Params.Y >> 8) + " z" + lOPlayer.Params.Z;
                        lOSecond.Clear();
                    }
                }
            }

            Run(2, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkSlow, 0);
            Run(1, UWPlayerMotion.Command.None, 0, 0x4000 / liFramesPerSecond);
            Run(2, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 0);
            Run(1.0 / liFramesPerSecond, UWPlayerMotion.Command.Jump, UWPlayerMotion.WalkRun, 0);
            Run(1.5, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 0);
            Run(1, UWPlayerMotion.Command.Back, UWPlayerMotion.WalkSlow, 0);
            Run(1, UWPlayerMotion.Command.SlideLeft, UWPlayerMotion.WalkSlow, 0);
            Run(1, UWPlayerMotion.Command.SlideRight, UWPlayerMotion.WalkSlow, 0);
            Run(1, UWPlayerMotion.Command.None, 0, 0x4000 / liFramesPerSecond);
            Run(3, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 0);
            Run(1.0 / liFramesPerSecond, UWPlayerMotion.Command.StandingJump, 0, 0);
            Run(1.5, UWPlayerMotion.Command.None, 0, 0);

            foreach (int liStep in new[] { UWEasyMovement.CommandStepForward, UWEasyMovement.CommandStepForward, UWEasyMovement.CommandStepBack,
                UWEasyMovement.CommandStepForward })
                Event("easy " + lOPlayer.EasyStep(liStep, liYaw) + " " + (lOPlayer.Params.X >> 8) + "/" + (lOPlayer.Params.Y >> 8));

            Run(2, UWPlayerMotion.Command.None, 0, 0x8000 / liFramesPerSecond / 2);
            Run(3, UWPlayerMotion.Command.Walk, UWPlayerMotion.WalkRun, 0);

            pONow[string.Format("{0} {1} events", psGame, lsMode)] = lsEvents.Count + " " + fGoldenHash(string.Join("|", lsEvents));
            pONow[string.Format("{0} {1} end", psGame, lsMode)] = (lOPlayer.Params.X >> 8) + "/" + (lOPlayer.Params.Y >> 8) + " fine "
                + (lOPlayer.Params.X & 0xFF) + "/" + (lOPlayer.Params.Y & 0xFF) + " z" + lOPlayer.Params.Z + " yaw " + (lOPlayer.MotionYaw & 0xFFFF)
                + " " + lOPlayer.CurrentState + ", " + liFrame + " frames, the generator at " + UWRandom.Next(0x8000);

            Check.Pass(string.Format("golden trace: {0} {1} ran", psGame, lsMode),
                liFrame + " frames from " + piTileX + "/" + piTileY + ", " + lsEvents.Count + " events, " + lOWorld.Triggers.Count + " triggers");
        }

        private static string fGoldenHash(string psText)
        {
            using (SHA256 lOHash = SHA256.Create())
                return Convert.ToHexString(lOHash.ComputeHash(Encoding.UTF8.GetBytes(psText))).Substring(0, 24);
        }
    }
}
