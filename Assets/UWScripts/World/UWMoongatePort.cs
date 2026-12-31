using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE FRONT END'S PORT OF THE FLIGHT INTO THE MOONGATE (IUWMoongatePort): the main camera's place, the remote view with this
    /// flight's claim on it, and the time of a step (the setting UWSettings.MoongateStepSeconds; 0: one step per frame). The
    /// sequence (the messages, the gate, the camera's 64 steps, the journey to the void) is UWEndgameSequence.
    /// </summary>
    public sealed class UWMoongatePort : IUWMoongatePort
    {
        private readonly UWSceneObjects _scene;

        public UWMoongatePort(UWSceneObjects scene)
        {
            _scene = scene;
        }

        private UWRemoteCamera _remote;

        private int _claim = -1;

        public float StepSeconds
        {
            get
            {
                UWSettings settings = _scene.Tuning;

                return settings != null ? settings.MoongateStepSeconds : UWMoongateFlight.DefaultStepSeconds;
            }
        }

        public bool TryGetCamera(out UWVector3 position, out float yaw)
        {
            Camera camera = Camera.main;

            position = new UWVector3(0f, 0f, 0f);
            yaw = 0f;

            if (camera == null)
                return false;

            Vector3 at = camera.transform.position;

            position = new UWVector3(at.x, at.y, at.z);
            yaw = camera.transform.eulerAngles.y;

            return true;
        }

        public void BeginCamera(UWMoongateFlight.Pose pose)
        {
            _remote = UWRemoteCamera.Ensure(_scene);
            _claim = _remote != null
                ? _remote.Begin(UWRemoteCamera.TrapPriority, ToVector(pose.Position), pose.Yaw, 0f, false, null)
                : -1;
        }

        public void SetCameraPose(UWMoongateFlight.Pose pose)
        {
            if (_claim >= 0 && _remote != null)
                _remote.SetPose(_claim, ToVector(pose.Position), pose.Yaw, 0f, pose.Roll);
        }

        public void EndCamera()
        {
            if (_claim >= 0 && _remote != null)
                _remote.End(_claim);

            _claim = -1;
        }

        private static Vector3 ToVector(UWVector3 position)
        {
            return new Vector3(position.X, position.Y, position.Z);
        }
    }
}
