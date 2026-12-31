using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// URP's additional data of one camera slot - the player camera, the remote view - looked up again
    /// only when the slot's camera is another one. The camera flags are written every frame, so
    /// asking the camera for its component each time would cost a lookup per writer per frame.
    /// </summary>
    public sealed class UWCameraDataSlot
    {
        private Camera _camera;

        private UniversalAdditionalCameraData _data;

        /// <summary>The data of this camera, null for none (a destroyed camera reads as none).</summary>
        public UniversalAdditionalCameraData Get(Camera camera)
        {
            if (camera == null)
                return null;

            if (!ReferenceEquals(camera, _camera) || _data == null)
            {
                _camera = camera;
                _data = camera.GetComponent<UniversalAdditionalCameraData>();
            }

            return _data;
        }
    }
}
