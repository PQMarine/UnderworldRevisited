using UWDataImport.UWData;

/// <summary>
/// THE GAME TICK'S HOST IN UNITY (cleanup plan 2, phase E step E4-0, 2026-12-06): answers IUWTickHost live from the
/// scene, as the rule loops asked before (decision D28). Since G-f3a (D145 (a)) only the scene's hosts and the view's
/// being shown: the facts are the session's. The flights, their motion and their picture's step time are the session's motion's
/// since G-f3b (UWSessionWorld.Motion). Put into UWProgramRun.Current.TickHost, and the stage hook to UWFrameOrder, by UWSessionClockFeed
/// before the first scene loads.
/// </summary>
public sealed class UWEngineTickHost : IUWTickHost
{
    public static readonly UWEngineTickHost Instance = new UWEngineTickHost();

    /// <summary>The game's UI is up and active (the view and the panel hang off the main camera; off in noclip).</summary>
    public bool IsViewShown => UWScene.GameUi != null && UWScene.GameUi.isActiveAndEnabled;

    public IUWLateTriggerHost LateTriggers => UWGameSession.Current != null ? UWGameSession.Current.World.Traps.LateTriggers : null;
}
