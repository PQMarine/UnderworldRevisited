using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE GAME TICK'S DRIVER: one object beside the clock's feed, at one slot right after the look (UWUpdateOrder.Tick),
    /// runs the session's tick in its Update and the late part in its LateUpdate (UWGameSession.Tick, LateTick) through the
    /// loops of each stage (UWTickStages). The stages run in the recorded order (UWTickOrder) in every frame, also after a
    /// scene's reload, when the engine would otherwise put the loops of the same slot in another order (the creatures before
    /// the player's movement).
    /// </summary>
    [DefaultExecutionOrder(UWUpdateOrder.Tick)]
    public sealed class UWGameTickDriver : UWSceneBehaviour
    {
        // ONLY A BEGUN SESSION TICKS: between a leaving path's End and the new scene's Begin the old session
        // stays the scene's but no stage runs it. THE ATTACK'S INPUT GOES IN BEFORE THE TICK: the devices
        // through the game's port (UWSessionAttack.ReadInput); the session's attack stage reads it.
        private void Update()
        {
            if (!Scene.Game.HasBegun)
                return;

            Scene.Session.Attack.ReadInput();
            Scene.Session.Tick();
        }

        private void LateUpdate()
        {
            if (!Scene.Game.HasBegun)
                return;

            Scene.Session.LateTick();
        }
    }
}
