using UnderworldRevisited.Shared;
using UnderworldRevisited.World;

namespace UnderworldRevisited.Uw2
{
    /// <summary>The second game's port of the world's things: a changed thing in the pack (a potion) shows its new look in the
    /// slot.</summary>
    public sealed class UWWorldPortUw2 : UWWorldPort
    {
        private UWSceneUw2 Uw2 => Scene.Uw2;

        public UWWorldPortUw2(UWSceneObjects scene)
            : base(scene)
        {
        }

        protected override bool RedrawCarried()
        {
            if (Uw2.Screen == null)
                return false;

            Scene.Session.PlayerState.Inventory?.NotifyChanged();

            return true;
        }
    }
}
