using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE FRONT END'S PORT OF THE TRAPS (IUWTrapPort), the same in both games: a lever's picture, the geometry, the pictures of
    /// what a trap put into a square, a trap's missile sound, the crystal ball's camera. The rules of a firing and its hosts are
    /// the session's (UWSessionTraps). Everything of the scene is looked up at the call: the port outlives a scene.
    /// </summary>
    public sealed class UWTrapPort : IUWTrapPort
    {
        private readonly UWSceneObjects _scene;

        public UWTrapPort(UWSceneObjects scene)
        {
            _scene = scene;
        }

        public bool AlwaysFireCreateObjectTraps => _scene.SceneStart != null && _scene.SceneStart.AlwaysFireCreateObjectTraps;

        /// <summary>The core stepped a lever or flipped a button in its record: its picture shows the record
        /// (UWHeightLever, UWSwitchVisual), nothing of the state is kept here.</summary>
        public void WallControlMoved(UWObject control)
        {
            UWEntityInfo entity = _scene.PictureOf(control);

            if (entity == null)
                return;

            entity.GetComponent<UWHeightLever>()?.ShowRecord();
            entity.GetComponent<UWSwitchVisual>()?.ShowRecord();
        }

        public void RebuildGeometry()
        {
            if (_scene.LevelPicture != null)
                _scene.LevelPicture.RebuildGeometry();
        }

        public void ObjectHeightChanged(UWObject obj, int oldZPos)
        {
            UWEntityInfo entity = _scene.PictureOf(obj);

            if (entity != null)
                entity.transform.position += Vector3.up * (UWUnits.ZPosToWorld(obj.ZPos) - UWUnits.ZPosToWorld(oldZPos));
        }

        public void SpawnPendingObjectsInTile(int tileX, int tileY)
        {
            if (_scene.LevelPicture != null)
                _scene.LevelPicture.SpawnPendingObjectsInTile(tileX, tileY);
        }

        /// <summary>The game's sound of a trap's missile at its spot.</summary>
        public void MissileSound(UWObject from, UWTrapLaunch launch)
        {
            _scene.Audio.PlayEffectAt(launch.Sound, UWViewpoint.SubTileToWorld(launch.TileX, launch.TileY, from), launch.Volume);
        }

        /// <summary>crystal_ball's view (UWTrapEffects.CrystalBall decided the square and the end): lit at level 6
        /// (set_light(6) before it; UWLighting.BeginCrystalBallLight), the light back before ended - the
        /// core's status pass, both games'.</summary>
        public bool ShowVision(UWObject trap, int tileX, int tileY, System.Action ended)
        {
            Vector3 position = UWViewpoint.SubTileToWorld(tileX, tileY, trap);
            UWLighting lighting = _scene.Lighting;

            if (lighting != null)
                lighting.BeginCrystalBallLight();

            return UWRemoteCamera.Ensure(_scene).Begin(UWRemoteCamera.TrapPriority,
                position, UWHeadings.EighthToDegrees(trap.Heading), 0f, true,
                () =>
                {
                    if (lighting != null)
                        lighting.EndCrystalBallLight();

                    ended?.Invoke();
                }) > 0;
        }

        public UWTilePos RoamingEyeTile
        {
            get
            {
                Camera eye = _scene.IsRoaming ? _scene.ViewCamera : null;

                return eye != null ? UWTileQueries.WorldToTile(eye.transform.position.x, eye.transform.position.z) : UWSpot.Nowhere.Tile;
            }
        }
    }
}
