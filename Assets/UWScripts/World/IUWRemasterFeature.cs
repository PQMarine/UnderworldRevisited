using UnderworldRevisited.Shared;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// One of Remastered's own additions to the world - the placed lights (UWRemasterLights), the
    /// ground shadows (UWRemasterGroundShadows) - as a child of UWRemasterRenderPath. The path ticks them while it is in force and clears them
    /// when it goes. Each follows its own settings (on, off, strength) in Tick.
    /// </summary>
    public interface IUWRemasterFeature
    {
        /// <summary>Every frame while Remastered is in force.</summary>
        void Tick(UWSettings settings);

        /// <summary>Remastered goes: everything the feature put into the world goes with it.</summary>
        void Clear();

        /// <summary>The scene goes.</summary>
        void Dispose();
    }
}
