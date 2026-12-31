using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE PICTURE OF A MOVING LEAF: what DoorMover and PortcullisMover share as views of the core's leaf motion
    /// (UWDoorMotion of the door's UWDoorActor). The session world's door clock steps the motion on the original's grid
    /// (UWDoorActors.Advance); the view shows how far its picture glides open (UWDoorMotion.Shown; the subclass turns the
    /// leaf or lifts the grate by the change) and plays the start and shut sounds (none while the second game's quick_time
    /// holds).
    ///
    /// A DOOR DOES NOT CLOSE ONTO THE PLAYER. In the original, while the door is closing, anyone in its doorway makes it
    /// spring back open, and the collision comes back only with the door COMPLETELY shut. The closing leaf asks the core's
    /// check_door for anything in the doorway, the player included (UWDoorActor.ClosedLeafBlocked).
    /// </summary>
    public abstract class UWDoorLeafView : MonoBehaviour, IUsableDoor
    {
        private UWDoorActor _actor;

        private UWDoorMotion _motion;

        /// <summary>How far open the pose shows; the leaf moves by the difference to the motion's Shown.</summary>
        private float _shown;

        private Vector3 _soundAt;

        private bool _soundAtSet;

        private int _startOrder;

        private UWSceneObjects _scene;

        /// <summary>The motion this view shows; null until the level build binds the door.</summary>
        public UWDoorMotion Motion => _motion;

        public bool IsClosed => _motion != null && _motion.IsClosed;

        /// <summary>The leaf or grate is on its way. The original has swapped the door for the moving door 0x1CF meanwhile,
        /// and looking says so.</summary>
        public bool IsMoving => _motion != null && _motion.IsMoving;

        public bool IsHeadingClosed => _motion != null && _motion.IsHeadingClosed;

        /// <summary>The level build hands the core's door in (UWObjectSpawner); its motion is begun already.</summary>
        public void Bind(UWDoorActor actor, UWSceneObjects scene)
        {
            Unbind();

            _scene = scene;
            _actor = actor;
            _motion = actor != null ? actor.Motion : null;

            if (_motion == null)
                return;

            _motion.Started += OnStarted;
            _motion.Shut += OnShut;
        }

        private void Unbind()
        {
            if (_motion == null)
                return;

            _motion.Started -= OnStarted;
            _motion.Shut -= OnShut;
        }

        protected virtual void OnDestroy()
        {
            Unbind();
        }

        /// <summary>The closed pose is the one the spawner gave; a door open from the start is shown at its end at once.</summary>
        protected virtual void Start()
        {
            // Where the door's sounds come from, before the leaf moves.
            _soundAt = transform.position;
            _soundAtSet = true;

            RememberClosedPose();
            _shown = 0f;
            ShowOpen();
        }

        private void Update()
        {
            ShowOpen();
        }

        private void ShowOpen()
        {
            if (_motion == null || !DidStartPose)
                return;

            float change = _motion.Shown - _shown;

            if (change != 0f)
                ShowOpenChange(change);

            _shown = _motion.Shown;
        }

        /// <summary>Start has run far enough to show poses (the closed pose is remembered).</summary>
        private bool DidStartPose => _soundAtSet;

        private void OnStarted()
        {
            _startOrder = _scene.DoorShutSounds.NextStartOrder();

            if (_actor == null || !_actor.IsQuiet)
                _scene.Audio.PlayEffectAt(StartSound, SoundAt);
        }

        private void OnShut()
        {
            if (DidStartPose)
            {
                ShowShut();
                _shown = 0f;
            }

            if (_actor == null || !_actor.IsQuiet)
                _scene.DoorShutSounds.Request(ShutSound, SoundAt, _startOrder);
        }

        private Vector3 SoundAt => _soundAtSet ? _soundAt : transform.position;

        /// <summary>Remembers the closed pose (Start, before anything moves).</summary>
        protected abstract void RememberClosedPose();

        /// <summary>Moves the leaf by a change of the motion's Open (degrees for a door, lift for a portcullis).</summary>
        protected abstract void ShowOpenChange(float change);

        /// <summary>The leaf at its closed pose, the moment it shuts.</summary>
        protected abstract void ShowShut();

        protected abstract int StartSound { get; }

        protected abstract int ShutSound { get; }
    }
}
