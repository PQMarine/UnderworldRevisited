using UnderworldRevisited.Shared;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE FRONT END'S PORT OF WHAT THE RULES SHOW AND PLAY (IUWPresentationPort), one for both games: the lines to the message
    /// scroll (UWMessageLog), the sound effects at the player, the effect pictures (UWEffectPictures), the screen's shake and
    /// the running game's music.
    ///
    /// The rules reach it as the session's presentation (UWSessionPresentation), which takes the view's flash and black to the
    /// session's black. Everything of the scene is looked up at the call: the port outlives a scene.
    /// </summary>
    public sealed class UWPresentationPort : IUWPresentationPort
    {
        private readonly UWSceneObjects _scene;

        public UWPresentationPort(UWSceneObjects scene)
        {
            _scene = scene;
        }

        /// <summary>A game's port, its session's.</summary>
        public static UWPresentationPort Of(UWGameSession session) => (UWPresentationPort)session.Ports.Presentation;

        // ------------------------------------------------- Messages

        public bool ShowsMessages => true;

        public void AddMessage(string message)
        {
            _scene.Scroll.AddMessage(message);
        }

        /// <summary>A long text; leading come before it.</summary>
        public void ShowPagedText(string text, params string[] leading)
        {
            _scene.Scroll.ShowPagedText(text, leading);
        }

        public void AddGeneralMessage(int index)
        {
            _scene.Scroll.AddGeneralMessage(index);
        }

        public string GetGeneralMessage(int index)
        {
            return _scene.Scroll.GetGeneralMessage(index);
        }

        public void ClearMessages()
        {
            _scene.Scroll.ResetMessages();
        }

        // ------------------------------------------------- Sound, effects, the view

        public void PlaySoundAtPlayer(int effect, int volume = 0)
        {
            _scene.Audio.PlayEffect(effect, volume);
        }

        /// <summary>The picture stands at the spot's eighths and height; sprites have their pivot at
        /// the bottom edge, so at a floor's height they stand on it instead of in it.</summary>
        public void ShowEffect(int effectObjectId, UWSpot at, float seconds, int startFrame = 0)
        {
            if (_scene.Level == null || _scene.Level.TileData == null
                || !at.IsOnMap)
                return;

            _scene.Effects.Show(effectObjectId, UWWorld.PointOf(at), seconds, 0f, startFrame);
        }

        /// <summary>do_sfx(4, ...): the large channel of the screen's shake.</summary>
        public void ShakeScreen(int duration)
        {
            UWScreenShake shake = UWScreenShake.Ensure(_scene);

            if (shake != null)
                shake.Shake(UWScreenShake.LargeChannel, duration);
        }

        /// <summary>The running game's music director's Request (IUWMusicDirector), the theme by its own numbers: the first
        /// game's night, the second game's combat themes (set_new_music).</summary>
        public void ChangeMusicTheme(int theme)
        {
            _scene.Audio.Music.Request(theme);
        }

        public void StartMusicTheme(int theme)
        {
            _scene.Audio.Music.Load(theme);
        }

        public void PlayFightMusic(UWFightChange change)
        {
            _scene.Audio.Music.FightChanged(change);
        }
    }
}
