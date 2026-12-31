using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE PLAYER'S INPUT INTO THE WORLD, one for both games: the classic scheme's right button (UWClassicWorldGesture), the
    /// modern scheme's keys and free pointer (UWModernWorldInput), and what both come to (UWWorldUse). Each game's tick runs
    /// them behind its own screens' gates. Made anew with every scene (UWSceneObjects.Loaded): a press does not outlive its
    /// world.
    /// </summary>
    public sealed class UWWorldInput
    {
        public UWWorldInput(UWSceneObjects scene)
        {
            Use = new UWWorldUse(scene);
            Classic = new UWClassicWorldGesture(scene);
            Modern = new UWModernWorldInput(scene);
        }

        public UWClassicWorldGesture Classic { get; }

        public UWModernWorldInput Modern { get; }

        public UWWorldUse Use { get; }
    }
}
