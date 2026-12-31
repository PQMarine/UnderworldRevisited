#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PORT OF WHAT THE RULES SHOW AND PLAY, fire and forget: the lines for the game's message scroll, the sounds at the
    /// player, an effect picture on a spot, the screen's shake, a theme. ONE PLACE FOR THE LINES OF A GAME: a use,
    /// a cast, a trap, a night and a blow all speak through it. Nothing here changes the game; without a port nothing is
    /// shown. The rules see it as the session's presentation (UWSessionPresentation).
    /// </summary>
    public interface IUWPresentationPort : IUWMessageSink
    {
        /// <summary>False while there is no scroll to write to, and in a silent scope: the lines are dropped, and traps that
        /// only talk do nothing (the trap rules ask this).</summary>
        bool ShowsMessages { get; }

        // AddMessage, AddGeneralMessage and GetGeneralMessage are IUWMessageSink's; a silent scope
        // answers GetGeneralMessage empty.

        /// <summary>A sound effect at the player, without a position (UW.EXE's sound at the
        /// avatar). volume is added to the effect's own volume (play_effect_here's vol; the second game's line of
        /// power).</summary>
        void PlaySoundAtPlayer(int effect, int volume = 0);

        /// <summary>An effect picture stands on a spot for seconds, its animation starting on
        /// startFrame. Nothing when the level has none loaded or the spot is off the map.</summary>
        void ShowEffect(int effectObjectId, UWSpot at, float seconds, int startFrame = 0);

        /// <summary>The view shakes on the large channel for this many ticks (the quake, Tremor, a
        /// failed sip); a new value overwrites a running one.</summary>
        void ShakeScreen(int duration);

        /// <summary>Asks the music for a theme, by the running game's numbers. Not possible during the fanfare.</summary>
        void ChangeMusicTheme(int theme);

        /// <summary>A theme at once (load_new_music: the second game's death and end); the first game asks for it as for any
        /// other.</summary>
        void StartMusicTheme(int theme);

        /// <summary>The music answers a change of the fight mode.</summary>
        void PlayFightMusic(UWFightChange change);

        /// <summary>The message scroll emptied, with what waits for a page.</summary>
        void ClearMessages();
    }

    /// <summary>
    /// What the rules show and play through their world (IUWWorld.Presentation): the port's lines, sounds and pictures, the
    /// view's flash and black, which are the session's (UWSessionBlack), and the cutscene, the session's sequence
    /// (UWSessionSequence). A headless check may ignore all of it
    /// (Tools/UWSelfCheck WorldChecks logs it instead).
    ///
    /// THE SILENT SCOPE: a firing without a message channel (the respawn's create-object traps) drops its lines and still
    /// shakes, flashes and plays - see UWSilentPresentation.
    /// </summary>
    public interface IUWPresentation : IUWPresentationPort
    {
        /// <summary>A brief flash of the view window in a palette colour.</summary>
        void FlashWindow(int paletteColour, float seconds);

        /// <summary>The view window goes black for a moment - the night without a dream.</summary>
        void ShowNightBlack(float seconds);

        /// <summary>Plays a cutscene. False when nothing can show it.</summary>
        bool PlayCutscene(int cutscene);
    }

    /// <summary>
    /// THE SILENT SCOPE of a presentation: the lines for the message scroll are dropped and
    /// GetGeneralMessage answers empty, everything else - sounds, effects, shake, flash, cutscenes -
    /// goes on to the presentation inside. This is what a trap firing without a message channel gets:
    /// its lines are dropped, while a quake or a cutscene in the same chain still plays.
    /// </summary>
    public sealed class UWSilentPresentation : IUWPresentation
    {
        private readonly IUWPresentation? _inner;

        /// <summary>The silent scope of inner (which may be null: then nothing plays at all).
        /// Silencing a silent scope gives it back unchanged.</summary>
        public static IUWPresentation Of(IUWPresentation? inner)
        {
            return inner is UWSilentPresentation ? inner : new UWSilentPresentation(inner);
        }

        private UWSilentPresentation(IUWPresentation? inner)
        {
            _inner = inner;
        }

        public bool ShowsMessages => false;

        public void AddMessage(string message)
        {
        }

        public void AddGeneralMessage(int index)
        {
        }

        public string GetGeneralMessage(int index)
        {
            return string.Empty;
        }

        public void PlaySoundAtPlayer(int effect, int volume = 0)
        {
            _inner?.PlaySoundAtPlayer(effect, volume);
        }

        public void ShowEffect(int effectObjectId, UWSpot at, float seconds, int startFrame = 0)
        {
            _inner?.ShowEffect(effectObjectId, at, seconds, startFrame);
        }

        public void ShakeScreen(int duration)
        {
            _inner?.ShakeScreen(duration);
        }

        public void FlashWindow(int paletteColour, float seconds)
        {
            _inner?.FlashWindow(paletteColour, seconds);
        }

        public void ShowNightBlack(float seconds)
        {
            _inner?.ShowNightBlack(seconds);
        }

        public bool PlayCutscene(int cutscene)
        {
            return _inner != null && _inner.PlayCutscene(cutscene);
        }

        public void ChangeMusicTheme(int theme)
        {
            _inner?.ChangeMusicTheme(theme);
        }

        public void StartMusicTheme(int theme)
        {
            _inner?.StartMusicTheme(theme);
        }

        public void PlayFightMusic(UWFightChange change)
        {
            _inner?.PlayFightMusic(change);
        }

        public void ClearMessages()
        {
        }
    }
}
