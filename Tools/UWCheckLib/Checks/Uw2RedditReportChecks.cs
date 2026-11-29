using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public static partial class SelfChecks
    {
        /// <summary>
        /// A PLAYER'S REPORT ON REDDIT (2026-11-29), the motion's two points, in Original and in Modern on the level data:
        /// (1) the trap floor of UW2 level 3 at 60/58 opens under a player standing still and he falls past the teleport
        /// trigger hanging above the pit's floor - it must be met (the original's fall aims at its top, set_targz); (3) the
        /// ice level's stairs arrive at L26 6/32, where the return trigger lies one eighth into the player's box - a first
        /// step south must not meet it (the original's grid), a step north must.
        /// </summary>
        private static void fCheckUw2RedditReport(CheckContext pOContext)
        {
            Check.Group("A player's report on Reddit, the motion's points (UW2)");

            string lsData = pOContext.Uw2DataPath;

            if (lsData == null)
            {
                Check.Pass("reddit report", "no second game here: skipped");

                return;
            }

            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                foreach (bool lbModern in new[] { false, true })
                {
                    string lsMode = lbModern ? "Modern" : "Original";

                    // (1) The pit opens under the player standing in 60/58: both squares' floors drop to 0 (the pit traps
                    // #910 and #894), the player falls straight down.
                    DataImport lOImport = new DataImport(lsData, null, null, UWGameProfiles.Uw2);

                    UWGameSession.MakeCurrent(lOImport.Session);

                    LevelMotionWorld lOLevel = new LevelMotionWorld(lOImport.Levels[2], lOImport.Terrain, 1);
                    UWPlayerMotion lOMotion = fRedditMotion(lOLevel, lOImport, lbModern, 60, 58, 0);

                    lOImport.Levels[2].GetTile(60, 58).FloorHeight = 0;
                    lOImport.Levels[2].GetTile(60, 59).FloorHeight = 0;

                    // As the trap does for the player on the square (UWTrapRulesUw2.fMovePlayerWithFloor): the floor sank
                    // from 12 to 0 under the feet, the fall begins.
                    lOMotion.FollowFloor(12 << 3, 0, false);

                    int liFrame = fRedditRun(lOLevel, lOMotion, lbModern, 0, 400);

                    Check.Bool("reddit 1: " + lsMode + ", the trap floor at 60/58 opens under a standing player and the falling "
                        + "body meets the teleport trigger above the pit's floor (frame " + liFrame + ", z " + lOMotion.Params.Z + ")",
                        liFrame >= 0, true);

                    // (3) Arrival at L26 6/32: south first meets nothing, north meets the return trigger.
                    foreach (bool lbSouth in new[] { true, false })
                    {
                        lOImport = new DataImport(lsData, null, null, UWGameProfiles.Uw2);
                        UWGameSession.MakeCurrent(lOImport.Session);

                        lOLevel = new LevelMotionWorld(lOImport.Levels[25], lOImport.Terrain, 1);
                        lOMotion = fRedditMotion(lOLevel, lOImport, lbModern, 6, 32, lbSouth ? 0x8000 : 0);
                        liFrame = fRedditRun(lOLevel, lOMotion, lbModern, UWPlayerMotion.WalkRun / 4, 40);

                        Check.Bool("reddit 3: " + lsMode + ", arriving at L26 6/32 and walking " + (lbSouth ? "south meets no trigger"
                            : "north meets the return trigger") + " (frame " + liFrame + ")", lbSouth ? liFrame < 0 : liFrame >= 0, true);
                    }

                    // Found while testing (per user 2026-11-29): the ice slope of level 4, 50-53/61, falling west to flat ice -
                    // standing still on 50/61 the player slides down and on across the flat ice, as Original and Smooth do (the
                    // original's stale slide push no longer brakes Modern's motor).
                    lOImport = new DataImport(lsData, null, null, UWGameProfiles.Uw2);
                    UWGameSession.MakeCurrent(lOImport.Session);

                    UWLevel lOIce = lOImport.Levels[3];
                    UWTerrainUw2 lOTerrain = lOImport.Terrain.Uw2;

                    lOLevel = new LevelMotionWorld(lOIce, lOImport.Terrain, 1);
                    lOMotion = fRedditMotion(lOLevel, lOImport, lbModern, 50, 61, 0);
                    lOMotion.TerrainWordAt = (piTx, piTy) =>
                    {
                        UWTile lOTile = lOIce.GetTile(piTx, piTy);

                        return lOTile != null ? lOTerrain.Word(lOTile.TextureFloor) : 0;
                    };

                    for (int liAt = 0; liAt < (lbModern ? 120 : 64); liAt++)
                    {
                        lOMotion.MotionCommand = UWPlayerMotion.Command.None;
                        lOMotion.Frame(lbModern ? ((liAt & 1) == 0 ? ModernFrameA : ModernFrameB) : 8);
                    }

                    Check.Bool("ice slope off to flat ice: " + lsMode + ", from 50/61 standing still slides west past 48.5 in two seconds (x "
                        + (lOMotion.FineX / 256.0).ToString("F2") + ")", lOMotion.FineX / 256.0 < 48.5, true);
                }
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        private static UWPlayerMotion fRedditMotion(LevelMotionWorld pOLevel, DataImport pOImport, bool pbModern, int piTileX, int piTileY, int piHeading)
        {
            UWPlayerMotion lOMotion = new UWPlayerMotion(pOLevel, pOImport.CommonObjectProperties);

            lOMotion.PlaceInTile(piTileX, piTileY);
            lOMotion.Precise = pbModern;
            lOMotion.FineTicks = pbModern;
            lOMotion.Modern = pbModern;
            lOMotion.RampFrameTicks = pbModern ? 0 : 8;
            lOMotion.CameraYaw = piHeading;
            lOMotion.PlaceAt(lOMotion.Params.X, lOMotion.Params.Y, lOMotion.Params.Z, piHeading);

            return lOMotion;
        }

        /// <summary>Frames at a walk speed until a move trigger is met; its frame, -1 for none.</summary>
        private static int fRedditRun(LevelMotionWorld pOLevel, UWPlayerMotion pOMotion, bool pbModern, int piWalk, int piFrames)
        {
            for (int liAt = 0; liAt < piFrames; liAt++)
            {
                pOMotion.MotionCommand = UWPlayerMotion.Command.Walk;
                pOMotion.Walk = piWalk;

                if (pbModern)
                    pOMotion.Frame((liAt & 1) == 0 ? ModernFrameA : ModernFrameB);
                else
                    pOMotion.Frame(8);

                if (pOLevel.Triggers.Count > 0)
                    return liAt;
            }

            return -1;
        }
    }
}
