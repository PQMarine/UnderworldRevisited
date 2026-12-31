using UnderworldRevisited.Shared;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// A GAME'S PART OF THE INPUT'S ORDER (UWWorldInputLoop): its screens that have the input before the world, and the clicks
    /// that belong to something waiting. It keeps nothing of its own.
    /// </summary>
    public interface IUWWorldInputGame
    {
        /// <summary>A conversation is open and no other window before it: the modern windows' things can be looked at.</summary>
        bool LooksOverWindows(UWSceneObjects scene);

        /// <summary>One of the game's screens or states has the whole input of this frame.</summary>
        bool TakesInput(UWSceneObjects scene);

        /// <summary>This frame's click was a waiting spell's, a used thing's or the frame's own; the keys still go on.</summary>
        bool TakesClick(UWSceneObjects scene);
    }
}
