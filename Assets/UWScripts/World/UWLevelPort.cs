using UnderworldRevisited.Shared;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE FRONT END'S PORT OF THE LEVEL (IUWLevelPort), the same in both games: the build's pictures (UWLevelPicture),
    /// and after a level change the render path's refresh, the player's body, the music and the use-on mode's end.
    /// </summary>
    public sealed class UWLevelPort : IUWLevelPort
    {
        private readonly UWGameSession _session;

        private readonly UWSceneObjects _scene;

        public UWLevelPort(UWGameSession session, UWSceneObjects scene)
        {
            _session = session;
            _scene = scene;
        }

        public void Entered()
        {
            if (_scene.LevelPicture != null)
                _scene.LevelPicture.EnterLevel();
        }

        public void Draw()
        {
            if (_scene.LevelPicture != null)
                _scene.LevelPicture.Draw();
        }

        public void LevelBuilt()
        {
            if (_scene.LevelPicture != null)
                _scene.LevelPicture.RefreshRenderPath();
        }

        /// <summary>The body drawn where the session's motion stands and faces (UWPlayerMovement.FollowMotion).</summary>
        public void PlayerMoved()
        {
            if (_scene.PlayerMovement != null)
                _scene.PlayerMovement.FollowMotion();
        }

        /// <summary>The level's load, the weapon sheathed or drawn (IUWMusicDirector.LevelChanged: the second game's walking
        /// theme, kept within a world; the first game's level themes run on).</summary>
        public void LevelMusic()
        {
            _scene.Audio.Music.LevelChanged(_session.Command.IsFight);
        }

        public void NightMusic()
        {
            _scene.Audio.MusicUw2?.Walking(UWMusicSelectorUw2.PickFirst, true);
            _scene.Audio.MusicUw2?.Walking(UWMusicSelectorUw2.PickRandom);
        }

        public void EndUseOn()
        {
            UWPlayerUseOn useOn = UWPlayerUseOn.Of(_session);

            if (useOn != null && useOn.IsWaiting)
                useOn.Cancel();
        }
    }
}
