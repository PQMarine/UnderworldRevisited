using UnderworldRevisited.Shared;

namespace UnderworldRevisited.Uw2
{
    /// <summary>The second game's port of the view's black: drawn over its view (UWViewBlackUw2), the night's hold a plain one.</summary>
    public sealed class UWBlackPortUw2 : UWBlackPort
    {
        private UWSceneUw2 Uw2 => Scene.Uw2;

        public UWBlackPortUw2(UWSceneObjects scene)
            : base(scene)
        {
        }

        protected override IUWBlackSurface Surface => Uw2.Black != null ? Uw2.Black.BlackSurface : null;

        protected override bool NightHoldsModal => false;
    }
}
