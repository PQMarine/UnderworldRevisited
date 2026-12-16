using UWDataImport.UWData;

/// <summary>
/// THE NIGHT'S SEAT IN THE SCENE (cleanup plan 2 phase E2 step E10d, 2026-12-12; IUWSleepSeat): what UWSleepRules.Night asks
/// of the engine in either game - punt_void, the log, the second game's schedules, walking themes and record, the dream's
/// cutscene in the night's stead. The game's rows decide which of them a night asks for (IUWPlayerVariant); the first
/// game's night asks only for the log.
/// </summary>
public sealed class UWSleepSeat : IUWSleepSeat
{
    public static readonly UWSleepSeat Instance = new UWSleepSeat();

    public void WakeFromVoid()
    {
        UWSleepUw2.WakeFromVoid();
    }

    public void Log(string psLine)
    {
        UnityEngine.Debug.Log(psLine);
    }

    public void RunSchedules()
    {
        UWScheduleHostUw2.RunAll();
    }

    /// <summary>The night's music: the world's first walking theme as the night begins, a walking theme by chance on waking
    /// (UW2 plan phase 5 part A).</summary>
    public void WakingMusic()
    {
        UWAudioService.MusicUw2?.Walking(UWMusicSelectorUw2.PickFirst, true);
        UWAudioService.MusicUw2?.Walking(UWMusicSelectorUw2.PickRandom);
    }

    /// <summary>At once: the record is what comes back before the next tick (UWVitalsUw2.fTakeFromRecord).</summary>
    public void WriteRecord()
    {
        if (UWVitalsUw2.Current != null)
            UWVitalsUw2.Current.WriteToRecord();
    }

    public bool CanShowDreams => UWScene.IntroPlayer != null;

    /// <summary>The night's black lies over the cutscenes (UWUiSorting.NightUw2 above Intro): the dream takes its place, as
    /// the original's full-screen cutscene covers the faded view (per user 2026-11-17: the view's window stayed black in the
    /// dream's picture until the night's time ran out).</summary>
    public void ShowDream(int piCutscene)
    {
        UWViewBlack.Current?.EndNight();

        UWIntroPlayer lOPlayer = UWScene.IntroPlayer;

        if (lOPlayer != null)
            lOPlayer.PlayCutscene(piCutscene);
    }
}
