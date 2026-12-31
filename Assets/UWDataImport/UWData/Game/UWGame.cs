#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE GAME: which of the two
    /// Underworld games a game data, a session or a profile belongs to. Everything that differs
    /// between them hangs off the game's profile (IUWGameProfile); no rule asks the id itself.
    /// </summary>
    public enum UWGame
    {
        /// <summary>Ultima Underworld: The Stygian Abyss (1992).</summary>
        Uw1 = 1,

        /// <summary>Ultima Underworld II: Labyrinth of Worlds (1993) - its profile,
        /// the install facts only brings its rules.</summary>
        Uw2 = 2
    }
}
