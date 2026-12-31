using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE FRONT END'S PORT OF THE WORLD'S THINGS (IUWWorldPort), what both games share of it: a picture hidden, shown or drawn
    /// again, an effect at a picture, the splash, and what a blast on a square shows - the door's sound, the smoke, a picture
    /// without a place in the lists destroyed. Everything of the scene is looked up at the call: the port outlives a scene.
    /// </summary>
    public abstract class UWWorldPort : IUWWorldPort
    {
        protected UWWorldPort(UWSceneObjects scene)
        {
            Scene = scene;
        }

        /// <summary>The scene's objects, those of the scene that is loaded.</summary>
        protected UWSceneObjects Scene { get; }

        /// <summary>The portcullis among the doors (OpenDoor's inclass 6).</summary>
        private const int PortcullisInClass = 6;

        /// <summary>The picture only; the invisible bit is written by the rule (IUWWorldObjects.SetHidden).</summary>
        public void ShowHidden(UWObject obj, bool hidden)
        {
            UWEntityInfo entity = Scene.PictureOf(obj);

            if (entity != null)
                entity.gameObject.SetActive(!hidden);
        }

        public bool Redraw(UWObject obj)
        {
            UWWorldView pictures = Scene.Pictures;

            return obj != null && ((pictures != null && pictures.Redraw(obj)) || RedrawCarried());
        }

        /// <summary>A CARRIED THING has no picture in the world: the pack drawn again. False where nothing was drawn.</summary>
        protected abstract bool RedrawCarried();

        /// <summary>An effect's picture at the middle of the object's picture's bounds, else at the picture's place.</summary>
        public void ShowEffectAtPicture(UWObject obj, int effectObjectId, float seconds)
        {
            UWEntityInfo entity = Scene.PictureOf(obj);

            if (entity == null)
                return;

            UWPickTarget shape = UWPickTarget.ShapeOf(entity);

            Scene.Effects.Show(effectObjectId, shape != null ? shape.WorldBounds.center : entity.transform.position, seconds);
        }

        /// <summary>The second game's splash where a thing was put down: the class-7 object at the thing's eighth.</summary>
        public void ShowSplash(UWObject obj, int tileX, int tileY)
        {
            if (obj != null)
                Scene.Effects.Show(UWObjectMechanics.SplashEffectObjectId, UWViewpoint.OriginalToWorld((tileX << 8) + (obj.XPos << 5) + 0xF,
                    (tileY << 8) + (obj.YPos << 5) + 0xF, obj.ZPos << 3), UWEffectPictures.SplashSeconds);
        }

        public void PlayDoorBurst(UWObject door, UWTilePos tile)
        {
            Scene.Audio.PlayEffectAt((door.ID & 7) == PortcullisInClass ? UWSoundEffectId.Portcullis : UWSoundEffectId.Door,
                UWObjectSpawner.GetObjectWorldPosition(tile.X, tile.Y, door));
        }

        /// <summary>The smoke on the thing's data position plus the animated objects' height correction (it would sit a
        /// little too high on the entity's own position).</summary>
        public void ShowSmoke(UWObject obj, UWTilePos tile, float seconds)
        {
            Scene.Effects.Show(UWObjectDamageRules.SmokeObjectId,
                UWObjectSpawner.GetObjectWorldPosition(tile.X, tile.Y, obj) + new Vector3(0f, UWObjectSpawner.AnimatedHeightOffset(Scene.Tuning), 0f),
                seconds);
        }

        public void DropPicture(UWObject obj)
        {
            UWEntityInfo entity = Scene.PictureOf(obj);

            if (entity != null)
            {
                Scene.Session.World.Edit.Forget(obj);
                Object.Destroy(entity.gameObject);
            }
        }
    }
}
