using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// THE GAME TICK'S DRIVER (cleanup plan 2, phase E step E4-11, 2026-12-07): one object beside the clock's feed, at one slot
/// right after the look (UWUpdateOrder.Tick; D29 per user: one driver), runs the session's tick in its Update and the late
/// part in its LateUpdate (UWGameSession.Tick, LateTick) through the loops of each stage (UWTickStages). The stages run in
/// the recorded order (UWTickOrder) in every frame - also after a scene's reload, when the engine had put the loops of the
/// same slot in another order (the creatures before the player's movement; seen in the compare commit's smoke runs).
/// </summary>
[DefaultExecutionOrder(UWUpdateOrder.Tick)]
public sealed class UWGameTickDriver : MonoBehaviour
{
    // ONLY A BEGUN SESSION TICKS (G-e1, D128 (a)): between a leaving path's End and the new scene's Begin the old session
    // stays Current but no stage runs it. THE ATTACK'S INPUT GOES IN BEFORE THE TICK (cleanup plan 2 G-f3d-2, D158 (a)):
    // the game's seat and its devices (UWAttackScene.WriteInput); the session's attack stage reads it.
    private void Update()
    {
        if (!UWGameSession.HasBegun)
            return;

        UWAttackScene.WriteInput(UWGameSession.Current);
        UWGameSession.Current.Tick(UWProgramRun.Current.TickHost, UWTickStages.Instance);
    }

    private void LateUpdate()
    {
        if (!UWGameSession.HasBegun)
            return;

        UWGameSession.Current.LateTick(UWProgramRun.Current.TickHost, UWTickStages.Instance);
    }
}
