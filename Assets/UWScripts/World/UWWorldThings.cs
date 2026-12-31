using UnderworldRevisited.Shared;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// A THING IN THE WORLD BY ITS RECORD: the modern windows hold the
    /// thing's UWObject and hand it to IUWModernWorld. A thing that left the world has no picture any more (UWWorldView drops it
    /// with the object), so the lookup fails (UWSceneObjects.PictureOf).
    /// </summary>
    public static class UWWorldThings
    {
        /// <summary>A pictured thing the picker judged pickable, taken whole or count of it without asking (the modern E,
        /// the free pointer's drag, the world menu). True when it was taken.</summary>
        public static bool TakeWithoutAsking(UWSceneObjects scene, UWEntityInfo entity, int count, UWTakeDestination to)
        {
            return entity != null && entity.ObjectData != null && entity.CanBePickedUp
                && scene.Session.Hand.Take(entity.ObjectData, count, to) == UWTakeOutcome.Taken;
        }

        /// <summary>Whether the thing still lies in the world.</summary>
        public static bool IsInWorld(UWSceneObjects scene, UWObject obj)
        {
            return scene.PictureOf(obj) != null;
        }
    }
}
