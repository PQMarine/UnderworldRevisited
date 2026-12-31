using System;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE FRONT END'S PORT OF THE CUTSCENE'S PICTURE (IUWSequencePort), the same in both games: the session's sequence shown by
    /// the scene's cutscene player, which locks the input while it runs. The player's own end (the last frame, Escape) ends the
    /// session's sequence; the session's end (the trace's script after its frames) ends the picture through Finish, so what waits
    /// for it goes on the same way either way. Everything of the scene is looked up at the call: the port outlives a scene.
    /// </summary>
    public sealed class UWSequencePort : IUWSequencePort
    {
        private readonly UWSceneObjects _scene;

        public UWSequencePort(UWSceneObjects scene)
        {
            _scene = scene;
        }

        public bool CanShow => _scene.IntroPlayer != null;

        /// <summary>The player calls back at once when the cutscene does not start (its files are missing); without a player the
        /// sequence ends at once too.</summary>
        public void Show(int cutscene, Action ended)
        {
            UWIntroPlayer player = _scene.IntroPlayer;

            if (player != null)
                player.PlayCutscene(cutscene, ended);
            else
                ended();
        }

        public void Stop(int cutscene)
        {
            UWIntroPlayer player = _scene.IntroPlayer;

            if (player != null && player.IsPlaying && player.Cutscene == cutscene)
                player.Finish();
        }
    }
}
