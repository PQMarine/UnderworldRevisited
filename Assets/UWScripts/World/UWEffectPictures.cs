using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE PICTURES THAT BELONG TO NO TILE: the short effects (blood, a flash, smoke, a splash) and what flies. Drawn into the
    /// level shown (UWLevelPicture.Objects), in no list and no save. ONE FOR THE PROGRAM (UWSceneObjects.Effects): the scene is
    /// looked up at the call, and nothing is shown without a level.
    /// </summary>
    public sealed class UWEffectPictures
    {
        /// <summary>How long the splash picture stays. The original spawns the class-7 object with
        /// an animation duration of 3 and has no seconds anywhere; the port has no frame timing
        /// for effects, so this is the length of the blow effects.</summary>
        public const float SplashSeconds = 0.6f;

        /// <summary>No slot taken before: Show takes its own.</summary>
        private const int NoToken = -1;

        private readonly UWSceneObjects _scene;

        public UWEffectPictures(UWSceneObjects scene)
        {
            _scene = scene;
        }

        /// <summary>The pictures of the level shown, null without one.</summary>
        private UWWorldView View => _scene.LevelPicture != null && _scene.Level != null ? _scene.LevelPicture.Objects : null;

        private UWWorldEdit Edit => _scene.Session.World.Edit;

        // ------------------------------------------------- The effects

        /// <summary>
        /// An effect picture at a world position for some seconds: a blood splatter on a hit, for example. It disappears by itself
        /// and is no item one could pick up or look at. depthBias, when above 0,
        /// sorts the picture as if it stood that many world units nearer the camera (the billboard
        /// shaders' _DepthBias): the flash on a struck chest stands at the chest's own spot as in
        /// the original, and still draws over the model.
        ///
        /// OFF THE MODEL PATH: the effect holds
        /// a static slot while it lives, as put_effect's CreateObj takes one (UWWorldEdit.
        /// TryTakeEffectSlot), and there is no effect when the level has none free - no culling for
        /// it, no tile list, no liquid swallowing it, no registry entry; UWEffectLifetime gives the
        /// slot back when the picture goes.
        /// </summary>
        public void Show(int objectId, Vector3 at, float seconds, float depthBias = 0f, int startFrame = 0)
        {
            Draw(objectId, at, seconds, depthBias, startFrame, NoToken);
        }

        /// <summary>
        /// THE SLOT AT THE BLOW: put_effect takes its object as the blow lands; a picture
        /// that comes later (the melee's blood after the swing's delay, UWHitFeedback) takes the slot now and hands the token
        /// to ShowInSlot. False when the level has none free - there is no effect then, as in the original.
        /// </summary>
        public bool TryTakeSlot(out int token)
        {
            token = NoToken;

            return _scene.Level != null && Edit.TryTakeEffectSlot(out token);
        }

        /// <summary>Show with the slot taken at the blow (TryTakeSlot). A slot the level gave up meanwhile (a
        /// level change wiped it) shows nothing; a picture that fails gives the slot back.</summary>
        public void ShowInSlot(int token, int objectId, Vector3 at, float seconds, float depthBias = 0f)
        {
            if (Edit.HoldsEffectSlot(token))
                Draw(objectId, at, seconds, depthBias, 0, token);
        }

        private void Draw(int objectId, Vector3 at, float seconds, float depthBias, int startFrame, int takenToken)
        {
            UWWorldView view = View;

            // A view-only stand-in from the factory, as put_effect makes one with CreateObj
            // (EFFECT.C); it enters no list and no save.
            UWObject created = view != null ? _scene.Data.GameData.ObjectFactory.CreatePictured(objectId) : null;

            if (created == null || !TryStand(created, at, out UWTile tile))
            {
                GiveBack(takenToken);

                return;
            }

            int token = takenToken;

            if (token == NoToken && !Edit.TryTakeEffectSlot(out token))
                return;

            List<GameObject> nodes = view.SpawnUnlisted(created, created.TileX, created.TileY, tile, false);

            if (nodes.Count == 0)
                GiveBack(token);

            foreach (GameObject node in nodes)
            {
                // Bring back to the given height: the record lies at the floor height of its
                // tile, as for a dropped item.
                // A blood splatter belongs where the hit happened, though - in the original
                // it appears on the enemy, not at its feet.
                node.transform.position = at;
                MakeUntouchable(node);

                if (depthBias > 0f)
                    SortNearer(node, depthBias);

                // add_animobj's start picture (a flame of fireball_effect starts on 0 to 2).
                if (startFrame > 0)
                {
                    UWAnimatedBillboard animated = node.GetComponentInChildren<UWAnimatedBillboard>();

                    if (animated != null)
                        animated.StartAt(startFrame);
                }

                node.AddComponent<UWEffectLifetime>().Hold(Edit, token);

                Object.Destroy(node, seconds);
            }
        }

        private void GiveBack(int token)
        {
            if (token != NoToken)
                Edit.ReleaseEffectSlot(token);
        }

        private static void SortNearer(GameObject node, float depthBias)
        {
            foreach (Renderer renderer in node.GetComponentsInChildren<Renderer>())
            {
                MaterialPropertyBlock block = new MaterialPropertyBlock();

                renderer.GetPropertyBlock(block);
                block.SetFloat(UWShaderIds.DepthBias, depthBias);
                renderer.SetPropertyBlock(block);
            }
        }

        // ------------------------------------------------- What flies

        /// <summary>
        /// EVERYTHING THAT FLIES GETS ITS PICTURE HERE - the player's shot and throw, a
        /// creature's missile, a spell, an arrow trap. The original creates them all through the
        /// one routine PrepareProjectileObject_seg025_791 (callers: MissileRelease_seg025_9F for
        /// the bow, DropOrThrowByPlayer_seg025_355 for the throw, NPCMissileLaunch_seg025_262 for
        /// a creature, ProjectileSpell_seg025_2B1 for a spell), and a shot arrow looks exactly
        /// like a thrown one there. So the choice is made in one place: an arrow or a bolt takes the
        /// 3D model aimed along the flight, everything else the object's own picture. Whoever makes it fly moves it and takes it
        /// away (UWProjectileFlight). Null when nothing can be drawn there.
        /// </summary>
        public GameObject ShowFlying(int objectId, Vector3 at, Vector3 direction)
        {
            UWWorldView view = View;

            // A view-only stand-in from the factory; it enters no list and no save.
            UWObject created = view != null ? _scene.Data.GameData.ObjectFactory.CreatePictured(objectId) : null;

            if (created == null)
                return null;

            GameObject flying = null;

            if ((objectId == UWObjectMechanics.ArrowObjectId || objectId == UWObjectMechanics.CrossbowBoltObjectId)
                && direction.sqrMagnitude > 0.0001f)
                flying = DrawArrow(view, created, at, direction);

            return flying != null ? flying : DrawFlyingSprite(view, created, at);
        }

        /// <summary>
        /// An arrow or a crossbow bolt as a real 3D MODEL from uw.exe (model 0x08, see UW3DModelImport.ModelIndex.Arrow). Null
        /// if there is no uw.exe or the model does not load - then the sprite flies.
        ///
        /// THE MODEL NEEDS NO CORRECTION: its arrow points along its own +Z, so a LookRotation of the flight direction is
        /// already right. A quarter turn would make the tip point to the RIGHT.
        /// </summary>
        private GameObject DrawArrow(UWWorldView view, UWObject created, Vector3 at, Vector3 direction)
        {
            if (_scene.LevelArt.Models == null)
                return null;

            GameObject arrow = view.SpawnModel(created, (int)UWDataImport.UW3DModelImport.ModelIndex.Arrow, at,
                Quaternion.LookRotation(direction.normalized));

            // A projectile should not intercept anything - it checks its path itself (see
            // UWProjectileFlight), and a body of its own would get in the way.
            if (arrow != null)
                MakeUntouchable(arrow);

            return arrow;
        }

        /// <summary>
        /// The object's own picture in flight, drawn as if appended to its tile and registered. It does not sink, it does not lie
        /// there. Null when the point lies in a solid tile. No slot: the flight's room is
        /// the core's (UWMobileWorld.HasRoomForFlight).
        /// </summary>
        private GameObject DrawFlyingSprite(UWWorldView view, UWObject created, Vector3 at)
        {
            if (!TryStand(created, at, out UWTile tile))
                return null;

            GameObject flying = null;

            foreach (GameObject node in view.SpawnUnlisted(created, created.TileX, created.TileY, tile, true))
            {
                flying = node;
                flying.transform.position = at;
                NoItem(flying);
            }

            return flying;
        }

        // ------------------------------------------------- Both

        /// <summary>A view-only stand-in's record at a world point: its tile, the nearest eighth spot and the floor
        /// height there, as UWWorldPlacement gives a placed object. False in a solid tile or off the level.</summary>
        private bool TryStand(UWObject obj, Vector3 point, out UWTile tile)
        {
            UWTilePos at = UWTileQueries.WorldToTile(point.x, point.z);

            tile = _scene.Level.GetTile(at.X, at.Y);

            if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                return false;

            obj.TileX = at.X;
            obj.TileY = at.Y;
            obj.XPos = UWTileQueries.WorldToSubTile(point.x, at.X);
            obj.YPos = UWTileQueries.WorldToSubTile(point.z, at.Y);
            obj.ZPos = UWUnits.WorldToZPos(UWTileQueries.FloorHeightAt(tile, point.x, point.z, at.X, at.Y));

            return true;
        }

        /// <summary>No look, no pickup, and nothing meets it.</summary>
        private static void MakeUntouchable(GameObject node)
        {
            NoItem(node);

            UWPickTarget pick = node.GetComponent<UWPickTarget>();

            if (pick != null)
                pick.Met = false;
        }

        /// <summary>No look, no pickup: it is not an item.</summary>
        private static void NoItem(GameObject node)
        {
            UWEntityInfo info = node.GetComponent<UWEntityInfo>();

            if (info == null)
                return;

            info.CanBePickedUp = false;
            info.Description = string.Empty;
        }
    }
}
