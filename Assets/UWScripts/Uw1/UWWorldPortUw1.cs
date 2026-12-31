using UnderworldRevisited.Shared;
using UnderworldRevisited.World;

namespace UnderworldRevisited.Uw1
{
    /// <summary>The first game's port of the world's things: its pack follows the inventory by itself.</summary>
    public sealed class UWWorldPortUw1 : UWWorldPort
    {
        public UWWorldPortUw1(UWSceneObjects scene)
            : base(scene)
        {
        }

        protected override bool RedrawCarried() => false;
    }
}
