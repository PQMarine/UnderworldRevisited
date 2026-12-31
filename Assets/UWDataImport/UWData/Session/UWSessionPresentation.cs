#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT THE SESSION'S RULES SHOW AND PLAY, one for both games (UWGameSession.Presentation; the core world hands it on as its
    /// own): the lines, the sounds, the effects, the shake and the theme go to the front end's port
    /// (IUWPresentationPort), the view's flash and the night's black to the session's black, the cutscene to its sequence.
    /// Without a port nothing is shown and nothing said, and the view stays as it is: a flash or a black holds the rules, so
    /// it runs only where it is seen.
    /// </summary>
    public sealed class UWSessionPresentation : IUWPresentation
    {
        private readonly UWGameSession _session;

        public UWSessionPresentation(UWGameSession session)
        {
            _session = session;
        }

        private IUWPresentationPort? Port => _session.Ports.Presentation;

        public bool ShowsMessages => Port != null && Port.ShowsMessages;

        public void AddMessage(string message)
        {
            Port?.AddMessage(message);
        }

        public void AddGeneralMessage(int index)
        {
            Port?.AddGeneralMessage(index);
        }

        public string GetGeneralMessage(int index)
        {
            return Port != null ? Port.GetGeneralMessage(index) : string.Empty;
        }

        public void PlaySoundAtPlayer(int effect, int volume = 0)
        {
            Port?.PlaySoundAtPlayer(effect, volume);
        }

        public void ShowEffect(int effectObjectId, UWSpot at, float seconds, int startFrame = 0)
        {
            Port?.ShowEffect(effectObjectId, at, seconds, startFrame);
        }

        public void ShakeScreen(int duration)
        {
            Port?.ShakeScreen(duration);
        }

        public void FlashWindow(int paletteColour, float seconds)
        {
            if (Port != null)
                _session.Black.Flash(paletteColour, seconds);
        }

        public void ShowNightBlack(float seconds)
        {
            if (Port != null)
                _session.Black.Night(seconds);
        }

        /// <summary>The cutscene as the session's sequence. False without a presentation, or where the front end has no
        /// cutscene player now.</summary>
        public bool PlayCutscene(int cutscene)
        {
            IUWSequencePort? picture = _session.Ports.Sequence;

            if (Port == null || (picture != null && !picture.CanShow))
                return false;

            _session.Sequence.Play(cutscene, null);

            return true;
        }

        public void ChangeMusicTheme(int theme)
        {
            Port?.ChangeMusicTheme(theme);
        }

        public void StartMusicTheme(int theme)
        {
            Port?.StartMusicTheme(theme);
        }

        public void PlayFightMusic(UWFightChange change)
        {
            Port?.PlayFightMusic(change);
        }

        public void ClearMessages()
        {
            Port?.ClearMessages();
        }
    }
}
