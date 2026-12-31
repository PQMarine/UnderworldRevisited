using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// A glowing rock lying in the world, gathered by walking over it (UWGlowingRockRules): when the
    /// player's body touches it while moving and he carries a glowing rock, the touched one joins it
    /// and leaves the world. Put on the rock's sprite by UWObjectSpawner; its collider is a trigger,
    /// as the rock is not solid.
    ///
    /// THE RULE IS THE SESSION'S STEP (UWGameSession.StepRockGather): once a frame it walks the rocks on the player's tile
    /// and its neighbours - the original's collision test (UWGlowingRockRules.Touches) with the motion core's feet, during
    /// a motion step, so only while the player moves: standing on a rock and then picking up another by hand gathers the
    /// first on the next step, not at once; a rock put down at a still player's feet counts as walked over. A rock's Update
    /// only lets the first one in the frame run the step - there is no step without a rock in the world.
    /// </summary>
    public class UWTouchGather : MonoBehaviour, IUWTickLoop
    {
        private UWSceneObjects _scene;

        public void Initialise(UWSceneObjects scene)
        {
            _scene = scene;
        }

        /// <summary>The game tick runs this loop's stages.</summary>
        private void Start()
        {
            _scene.Stages.Join(this, UWTickStage.RockGather);
        }

        /// <summary>The rocks' stage of the game tick: the session's gather. The first game's rule
        /// (UWGlowingRockRules): an object of the same number in the second game gathers nothing.</summary>
        bool IUWTickLoop.BeforeRule(UWTickStage stage)
        {
            return !_scene.Game.IsSecondGameWorld;
        }

        void IUWTickLoop.AfterRule(UWTickStage stage, bool result)
        {
        }
    }
}
