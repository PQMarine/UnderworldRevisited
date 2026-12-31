using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE LATE TRIGGERS' STAGE OF THE FRAME on the level object: the loop of the frame order's "UWMotionHost.LateUpdate"; the
    /// session's step runs it. The motion cores are the session's (UWSessionMotion), their pictures the motion's port's
    /// (UWMotionPort).
    /// </summary>
    public class UWMotionHost : UWSceneBehaviour, IUWTickLoop
    {
        /// <summary>The component on the level object, made when it is missing.</summary>
        public static void Ensure(UWSceneObjects scene)
        {
            if (scene.LevelObject != null && scene.LevelObject.GetComponent<UWMotionHost>() == null)
                scene.Add<UWMotionHost>(scene.LevelObject);
        }

        /// <summary>The game tick runs this loop's stages.</summary>
        private void Start()
        {
            Scene.Stages.Join(this, UWTickStage.LateTriggers);
        }

        /// <summary>The late triggers' stage of the game tick: the session's step.</summary>
        bool IUWTickLoop.BeforeRule(UWTickStage stage)
        {
            return true;
        }

        void IUWTickLoop.AfterRule(UWTickStage stage, bool result)
        {
        }
    }
}
