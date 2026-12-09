using UWDataImport.UWData;

/// <summary>
/// THE GAME TICK'S HOST IN UNITY (cleanup plan 2, phase E step E4-0, 2026-12-06): answers IUWTickHost live from the
/// scene, as the rule loops asked before (decision D28) - the held game clock (UWGameClock) and an open conversation of
/// either game. Put into UWProgramRun.Current.TickHost, and the stage hook to UWFrameOrder, by UWSessionClockFeed
/// before the first scene loads.
/// </summary>
public sealed class UWEngineTickHost : IUWTickHost
{
    public static readonly UWEngineTickHost Instance = new UWEngineTickHost();

    public bool IsClockHeld => UWGameClock.IsHeld;

    public bool IsTalking => UWConversationController.IsAnyOpen || UWConversationScreenUw2.IsOpen;

    public bool IsLevelLoaded => UWScene.LevelLoader != null && UWScene.LevelLoader.CurrentLevel != null;

    public bool HasWorld => UWScene.LevelLoader != null && UWScene.LevelLoader.HasWorld;

    public bool HasCharacter => UWScene.Character != null;

    public bool IsVictoryRunning => UWEndgame.IsVictoryRunning;

    public bool IsDeathRunning => UWDeath.IsDying || UWDeathUw2.IsDying;

    public UWMobileWorld Flights => UWMotionHost.Instance != null ? UWMotionHost.Instance.Mobile : null;

    public UWMobileObjectMotion FlightMotion => UWMotionHost.Instance != null ? UWMotionHost.Instance.ObjectMotion : null;

    public int LevelIndex => UWScene.LevelLoader != null ? UWScene.LevelLoader.CurrentLevelIndex : -1;

    /// <summary>The game's UI is up and active (the view and the panel hang off the main camera; off in noclip).</summary>
    public bool IsViewShown => UWScene.GameUi != null && UWScene.GameUi.isActiveAndEnabled;

    public IUWWorld World => UWScene.World;

    public IUWLateTriggerHost LateTriggers => UWTriggerSystem.LateTriggersOf(UWScene.LevelLoader);

    public bool IsWorldRunning => UWGameRun.IsWorldRunning;

    public float PlayerMomentum => UWScene.PlayerMovement != null ? UWScene.PlayerMovement.MomentumFraction : 0f;

    public bool IsBlinking => UWSleepUw2.Current != null && UWSleepUw2.Current.IsBlinking;

    public int TeleportCount => UWScene.LevelLoader != null ? UWScene.LevelLoader.TeleportCount : 0;

    public void FlightStepped(UWFlight pOFlight)
    {
        if (UWMotionHost.Instance != null)
            UWMotionHost.Instance.OnFlightStepped(pOFlight);
    }
}
