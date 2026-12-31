#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE AID "WALK THROUGH PEACEFUL PEOPLE": in the
    /// second game's castle, Britannia's first level, peaceful people stand in the passages and the original makes the
    /// player wait or walk around them. With the aid (Gameplay, Aids; off by default, both schemes, every motion mode)
    /// the player and a creature that is not turned against him pass through each other.
    ///
    /// A SWITCH PER GAME FOR EVERY LEVEL (in the second game Killorn Keep and Talorus have passages
    /// one tile wide that people stand in too): PassPeaceful for the second game, PassPeacefulUw1 for the first; the
    /// engine's host (IUWChoicesPort.PassesPeaceful, read through UWProgramRun) answers for the running game.
    ///
    /// WHO IS PEACEFUL: the conversation's own test, UWClickRules.IsAgainstThePlayer - not hostile, not attacking,
    /// withdrawing from or making a stand against the player; an ally counts as peaceful.
    ///
    /// HOW (the host, UWSessionMotion): a pass test on the cores that MOVE the player or a creature
    /// (UWMotionCore.PassesThrough, UWCharacterMotor.PassesThrough) - never on the blow's core, the doors' or the fit
    /// tests, so a peaceful one can still be struck and a door still meets him. Null, the cores are the original's.
    /// </summary>
    public static class UWCreaturePass
    {
        /// <summary>Whether a creature lets the player through: not turned against him (UWClickRules).</summary>
        public static bool IsPeaceful(int goal, int gTarg, int attitude, bool ally)
        {
            return !UWClickRules.IsAgainstThePlayer(goal, gTarg, attitude, ally);
        }

        /// <summary>
        /// Whether the player and a creature overlap, in eighths of a tile (the cores' boxes: a radius of r reaches r + 1/2
        /// eighths from the centre, a creature's box one eighth smaller): such a pair keeps passing until it is apart, so
        /// nobody sticks when a creature turns hostile in the middle of a passage or the aid is switched off.
        /// </summary>
        public static bool Overlap(int playerX8, int playerY8, int playerRadius, int creatureX8, int creatureY8,
            int creatureRadius)
        {
            int reach = (playerRadius & 7) + Math.Max((creatureRadius & 7) - 1, 0);

            return Math.Abs(playerX8 - creatureX8) <= reach && Math.Abs(playerY8 - creatureY8) <= reach;
        }
    }
}
