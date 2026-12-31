#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SESSION'S FLOWS THAT TAKE THE GAME OUT OF PLAY: whether a death's
    /// flow runs and whether the won game's end runs. They are the session's, so a new or loaded game starts with neither,
    /// by construction, and the session's own steps read them (the death's detection, the victory check). The flows
    /// themselves are the games'.
    /// </summary>
    public sealed class UWSessionFlow
    {
        /// <summary>A death's flow runs (the first game's from the death to the tree or the menu, the second game's final
        /// death): a second death waits, the first game's pending move waits.</summary>
        public bool IsDying { get; private set; }

        /// <summary>The won game's end runs (the first game's victory: cutscene 1 and the two screens; the second game's
        /// ending: cutscene 2, the two screens and the credits), until the main menu: the first game's death waits, the
        /// victory check finds nothing.</summary>
        public bool IsEnding { get; private set; }

        public void BeginDeath()
        {
            IsDying = true;
        }

        public void EndDeath()
        {
            IsDying = false;
        }

        /// <summary>False when the end runs already.</summary>
        public bool BeginEnding()
        {
            if (IsEnding)
                return false;

            IsEnding = true;

            return true;
        }

        public void EndEnding()
        {
            IsEnding = false;
        }
    }
}
