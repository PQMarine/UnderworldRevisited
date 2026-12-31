using System.Collections;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// A GAME'S CUTSCENES as UWIntroPlayer plays them: the script by the game's table, its interpreter and what that asks for.
    /// The input lock, the pointer, the click and what follows the end stay with UWIntroPlayer. One per scene, made by the front
    /// end of the loaded data (IUWGameFrontEnd.CreateCutscenePlayer).
    /// </summary>
    public interface IUWCutscenePlayer
    {
        /// <summary>What the opening's logos are drawn on; false when it cannot be made ready.</summary>
        bool PrepareLogos(int cutscene);

        /// <summary>The cutscene ready to run, as the coroutine that plays it to its end; null when its files are missing.</summary>
        IEnumerator Play(int cutscene);

        /// <summary>A cutscene's interpreter is at work: the clicks and keys are its own (not the logos', nor the victory
        /// screens').</summary>
        bool IsRunning { get; }

        /// <summary>A mouse button in the running cutscene.</summary>
        void Click();

        /// <summary>The keys in the running cutscene, once a frame; fresh in the frame it started in, whose key does not
        /// count.</summary>
        void ReadKeys(bool fresh);

        /// <summary>The interpreter goes.</summary>
        void Stop();
    }
}
