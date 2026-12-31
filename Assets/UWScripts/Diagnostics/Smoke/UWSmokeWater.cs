using System.Collections;
using System.Collections.Generic;
using UnderworldRevisited.Uw1;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// WATER under the feet, and the first game's glowing rock gathered by walking over it.
    /// </summary>
    internal sealed class UWSmokeWater : UWSmokeStep
    {
        public UWSmokeWater(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>
        /// THE GLOWING ROCKS GATHERED BY TOUCH (the first game's UWGlowingRockRules): a rock goes into the pack, another is put
        /// down at the still player's feet - a rock that came near him since the last step counts as walked over, so the
        /// session's step gathers it into the carried one at once. After the frame order's report: the rock's own loop is not
        /// in the pinned order.
        /// </summary>
        internal IEnumerator RockGather()
        {
            UWInventory pack = Scene.Inventory;
            UWPlayerMotion motion = Scene.Session.PlayerState.Motion;

            if (!WorldReady() || pack == null || motion == null)
            {
                Fail("rock gather", "no world, pack or motion core");
                yield break;
            }

            UWGameSession session = Scene.Session;
            UWObject carried = session.World.Placement.BuildObject(UWGlowingRockRules.GlowingRockId, 1, -1);

            if (carried == null || !pack.Model.TryStoreAnywhere(carried))
            {
                Fail("rock gather", "no glowing rock could go into the pack");
                yield break;
            }

            int carriedBefore = carried.Quantity;
            UWTilePos tile = PlayerTile();

            UWObject lying = session.World.Placement.BuildObject(UWGlowingRockRules.GlowingRockId, 2, -1);
            Vector3 feet = UWPlayerMovement.FeetPointOf(motion);

            if (lying == null || !session.World.OwnWorld.Objects.DropAt(lying, feet.x, feet.z))
            {
                Fail("rock gather", "no glowing rock could be put down at the feet on " + tile.X + "/" + tile.Y);
                yield break;
            }

            // The step's list holds what its last run gathered until it runs again (only while a rock lies in the world).
            HashSet<UWObject> gathered = new HashSet<UWObject>();
            float until = Time.realtimeSinceStartup + 1f;

            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                gathered.UnionWith(session.RocksGathered);
            }

            int gatheredCount = gathered.Count;

            string text = "a rock put down at the still player's feet on " + tile.X + "/" + tile.Y + ": " + gatheredCount
                + " gathered, the carried one from " + carriedBefore + " to " + carried.Quantity;

            if (gatheredCount == 1 && carried.Quantity == carriedBefore + 2)
                Ok("rock gather", text);
            else
                Fail("rock gather", text);
        }

        /// <summary>
        /// THE WATER (the session's terrain step, UWSessionTerrain): the motion core is put on the open water tile nearest to
        /// the player, and for a second the step must see him swim with the swim counter at 0x60 (entering sets it), the view's
        /// component must answer the same, and the automap must hold the tile (the second game's only with its automap on).
        /// Then the core goes back where it stood. A level without water says so.
        /// </summary>
        internal IEnumerator Water()
        {
            UWPlayerMotion motion = Scene.Session.PlayerState.Motion;
            UWLevel level = Scene.Level;

            if (!WorldReady() || level == null || motion == null)
            {
                Fail("water", "no world, level or motion core");
                yield break;
            }

            int bestX = -1;
            int bestY = -1;
            int best = int.MaxValue;

            for (int y = 1; y < UWWorldScale.TilesPerAxis - 1; y++)
            {
                for (int x = 1; x < UWWorldScale.TilesPerAxis - 1; x++)
                {
                    UWTile tile = level.GetTile(x, y);

                    if (tile == null || tile.TileType != UWTile.TileTypeEnum.open || !Scene.Session.World.Queries.IsWaterTile(tile))
                        continue;

                    int distance = ((x - motion.TileX) * (x - motion.TileX)) + ((y - motion.TileY) * (y - motion.TileY));

                    if (distance < best)
                    {
                        best = distance;
                        bestX = x;
                        bestY = y;
                    }
                }
            }

            if (bestX < 0)
            {
                Ok("water", "no open water tile on level " + (Scene.LevelIndex + 1) + ", nothing to swim in");
                yield break;
            }

            UWGameSession session = Scene.Session;
            UWPlayerTerrain view = UnityEngine.Object.FindAnyObjectByType<UWPlayerTerrain>();
            int fromX = motion.Params.X;
            int fromY = motion.Params.Y;
            int fromZ = motion.Params.Z;
            int fromYaw = motion.CameraYaw;
            int swimming = 0;
            int viewAgrees = 0;
            int frames = 0;
            int counter = 0;
            float until = Time.realtimeSinceStartup + 1f;

            Scene.Holds.ReleaseAll();
            motion.PlaceInTile(bestX, bestY);

            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                frames++;

                // THE COUNTER ON ENTERING, read in the first swimming frame: the swim check on the player tick may add its dice
                // later in the second (a failed skill roll), so reading it later would give a value other than 0x60.
                if (session.Terrain.IsSwimming && swimming == 0)
                    counter = session.Terrain.SwimCounter;

                if (session.Terrain.IsSwimming)
                    swimming++;

                if (view != null && view.IsSwimming == session.Terrain.IsSwimming && view.SwimCounter == session.Terrain.SwimCounter)
                    viewAgrees++;
            }

            UWTilePos at = new UWTilePos(bestX, bestY);
            int mapByte = level.AutomapTiles != null ? level.AutomapTiles[at.Index] : 0;
            UWPlayerRecordUw2 fileUw2 = session.PlayerState.Record.FileUw2;
            bool mapOn = fileUw2?.Automap.IsOn != false;
            // The second game's record holds no counter for a session without one (UWSessionTerrain: only with its record).
            bool counterOk = counter == UWPlayerTerrainRules.SwimCounterOnEntering || (IsUw2 && fileUw2 == null);

            motion.PlaceAt(fromX, fromY, fromZ, fromYaw);
            yield return null;

            string text = "on water tile " + bestX + "/" + bestY + " for " + frames + " frames: swimming in " + swimming
                + ", the view's answer the same in " + viewAgrees + ", the counter 0x" + counter.ToString("X")
                + ", the map's byte 0x" + mapByte.ToString("X2") + (mapOn ? "" : " (the automap off)") + "; back at the core's "
                + motion.TileX + "/" + motion.TileY;

            if (swimming > 0 && swimming >= frames - 2 && viewAgrees == frames && counterOk && (mapByte != 0 || !mapOn))
                Ok("water", text);
            else
                Fail("water", text);
        }
    }
}
