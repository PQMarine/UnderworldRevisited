using System.Collections.Generic;
using UnityEngine;
using UnderworldRevisited.Build;
using UWDataImport.UWData;

/// <summary>
/// The pictures' side of a blast on a square (UWTileBlastRules.Strike, the core's since cleanup plan 2 phase G step G-b4,
/// 2026-12-17; the whole rule lived here until then and found the bodies through the pictures' components): the door's
/// sound, the smoke's picture at the animated objects' height, a destroyed bag dumped through the use seat, a picture
/// without a place in the lists destroyed, the djinn's scroll.
/// </summary>
public static class UWTileBlast
{
    /// <summary>This level's host of the blast (IUWWorldScene.BlastHost): the core world strikes the square with it
    /// (UWLevelWorld.StrikeTile, phase G step G-f3c-1; Strike here until then).</summary>
    public static IUWBlastHost HostOf(UWLevelLoader pOLoader)
    {
        return pOLoader != null ? new Host(pOLoader) : null;
    }

    /// <summary>The portcullis among the doors (OpenDoor's inclass 6).</summary>
    private const int PortcullisInClass = 6;

    private sealed class Host : IUWBlastHost
    {
        private readonly UWLevelLoader mOLoader;

        public Host(UWLevelLoader pOLoader)
        {
            mOLoader = pOLoader;
        }

        public UWWorldPlacement Placement => mOLoader.LevelPlacement;

        public void PlayDoorBurst(UWObject pODoor, UWTilePos pOTile)
        {
            UWAudioService.PlayEffectAt((pODoor.ID & 7) == PortcullisInClass ? UWSoundEffectId.Portcullis : UWSoundEffectId.Door,
                UWObjectSpawner.GetObjectWorldPosition(pOTile.X, pOTile.Y, pODoor));
        }

        /// <summary>The smoke on the thing's data position plus the animated objects' height correction (it sat a little
        /// too high on the entity's own position, per user 2026-09-27).</summary>
        public void ShowSmoke(UWObject pOThing, UWTilePos pOTile, float pfSeconds)
        {
            mOLoader.SpawnEffectAt(UWObjectDamageRules.SmokeObjectId,
                UWObjectSpawner.GetObjectWorldPosition(pOTile.X, pOTile.Y, pOThing) + new Vector3(0f, UWObjectSpawner.AnimatedHeightOffset, 0f),
                pfSeconds);
        }

        public void DumpDestroyedBag(UWObject pOBag)
        {
            if (mOLoader.TryGetEntity(pOBag, out UWEntityInfo lOEntity) && lOEntity != null)
                UWPlayerUse.Current.SpillDestroyedBag(lOEntity);
        }

        public void DropPicture(UWObject pOThing)
        {
            if (mOLoader.TryGetEntity(pOThing, out UWEntityInfo lOEntity) && lOEntity != null)
            {
                mOLoader.ForgetObjectData(pOThing);
                Object.Destroy(lOEntity.gameObject);
            }
        }

        public IUWPresentation DjinnScroll => UWDjinnUw2.ScrollOf(UWWorld.Of(mOLoader));
    }
}
