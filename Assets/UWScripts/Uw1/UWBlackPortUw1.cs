using UnderworldRevisited.Shared;

namespace UnderworldRevisited.Uw1
{
    /// <summary>The first game's port of the view's black: drawn in its window (UWHudPictures); the classic scheme's night is a modal
    /// hold, the pointer shows as for the conversation and the cutscene.</summary>
    public sealed class UWBlackPortUw1 : UWBlackPort
    {
        public UWBlackPortUw1(UWSceneObjects scene)
            : base(scene)
        {
        }

        protected override IUWBlackSurface Surface => Scene.GameUi != null ? Scene.GameUi.Pictures.BlackSurface : null;

        protected override bool NightHoldsModal => !Scene.UiScheme.Policy.FlashFillsScreen;
    }
}
