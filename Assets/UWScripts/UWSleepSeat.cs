using UWDataImport.UWData;

/// <summary>
/// THE NIGHT'S PART IN THE SCENE (cleanup plan 2 phase E2 step E10d, 2026-12-12; IUWNightScene since G-f4c-1): the seat is
/// the session's (UWSessionSleepSeat: the log, the schedules, the record, the dream as the session's sequence); this is
/// what it asks of the scene - the night's lines, punt_void with the pointer and the scroll, the walking themes, the
/// dream's picture. Until G-f4c-1 this class was the whole seat (IUWSleepSeat).
/// </summary>
public sealed class UWSleepSeat : IUWNightScene
{
    public static readonly UWSleepSeat Instance = new UWSleepSeat();

    /// <summary>The second game's sleep scroll, the first game's interaction.</summary>
    public IUWPresentation NightLines
    {
        get
        {
            if (UWGameRun.IsSecondGame)
                return UWSleepUw2.Current != null ? UWSleepUw2.Current.NightLines : null;

            return UWPresentation.For(UWWorld.Of(UWScene.LevelLoader), UWScene.Interaction);
        }
    }

    public void WakeFromVoid()
    {
        UWSleepUw2.WakeFromVoid();
    }

    /// <summary>The night's music: the world's first walking theme as the night begins, a walking theme by chance on waking
    /// (UW2 plan phase 5 part A).</summary>
    public void WakingMusic()
    {
        UWAudioService.MusicUw2?.Walking(UWMusicSelectorUw2.PickFirst, true);
        UWAudioService.MusicUw2?.Walking(UWMusicSelectorUw2.PickRandom);
    }

    /// <summary>The night's black lies over the cutscenes (UWUiSorting.NightUw2 above Intro): the dream takes its place, as
    /// the original's full-screen cutscene covers the faded view (per user 2026-11-17: the view's window stayed black in the
    /// dream's picture until the night's time ran out). The sequence plays on the session already.</summary>
    public void ShowDream(int piCutscene)
    {
        UWSequencePresenter.Show(UWGameSession.Current, piCutscene);
    }
}
