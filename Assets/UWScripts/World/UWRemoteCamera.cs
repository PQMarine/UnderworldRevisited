using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// The remote camera: a view that is not attached to the character's head.
    ///
    /// Two things need it - a_do trap 2 (the camera jumps to the trap while the
    /// player holds the look, see UpdateRelease) and the spell Roaming Sight (the view flies across the
    /// level while the character stands still).
    ///
    /// A SECOND CAMERA, NOT THE MOVED PLAYER CAMERA. UWCharacter sits on the player camera
    /// (see UWFrontEndUw1.InitialiseUi), and a good dozen places measure
    /// against Camera.main when they mean "where is the character": the creatures use it to find their
    /// target (UWLevelCreatures.SnapshotPlayer), the trespass trap its radius, the
    /// trap projectile launch its direction, the area spell its view axis. If the
    /// player camera flew away, the creatures would chase the camera for minutes during
    /// Roaming Sight. This way Camera.main stays with the body, and only the IMAGE moves.
    ///
    /// CLAIM STACK instead of a single state: the camera trap can be triggered during Roaming
    /// Sight. The trap's claim has the higher number, lays itself on top,
    /// and after the release the view falls back to the remembered flight pose - not to the
    /// player. The original cannot do this: there both share the same six global
    /// values, and at the end the trap unconditionally reattaches to the character.
    /// </summary>
    public sealed class UWRemoteCamera : UWSceneBehaviour
    {
        /// <summary>The trap's claim lies above that of the spell.</summary>
        public const int TrapPriority = 20;

        public const int SpellPriority = 10;

        /// <summary>The camera itself. It deliberately carries NO MainCamera tag and no
        /// audio listener - both stay with the character.</summary>
        public Camera ViewCamera { get; private set; }

        /// <summary>Is there any claim at all?</summary>
        public bool IsActive
        {
            get { return _claims.Count > 0; }
        }

        /// <summary>The camera, made when there is none. Called from UWFrontEndUw1 once the
        /// UI is up - the same pattern as the other self-created components.</summary>
        public static UWRemoteCamera Ensure(UWSceneObjects scene)
        {
            if (scene.RemoteCamera != null)
                return scene.RemoteCamera;

            GameObject host = new GameObject("UWRemoteCamera");

            return scene.Add<UWRemoteCamera>(host);
        }

        private struct Claim
        {
            public int Id;

            public int Priority;

            public Vector3 Position;

            public float Yaw;

            public float Pitch;

            /// <summary>Roll around the view axis, in degrees - so far only for the pull into the moongate.</summary>
            public float Roll;

            /// <summary>The trap view: it lasts only while the player holds the button or key
            /// that looked at the trigger (see UpdateRelease).</summary>
            public bool EndOnRelease;

            public System.Action OnEnd;
        }

        /// <summary>Ordered by priority from bottom to top; the last entry renders.
        /// </summary>
        private readonly List<Claim> _claims = new List<Claim>();

        private int _nextClaimId = 1;

        private UWControlScheme _scheme;

        private int _levelAtStart = -1;

        // The six values of the topmost claim in ORIGINAL UNITS. Only for reading along in the
        // Inspector; the world pose is what is tracked. They are here because this way the camera trap
        // can be checked directly against the reference (there DoCameraX/Y/Z/H/Pitch/Roll).
        [Header("Read-only: the topmost claim in original units")]
        [SerializeField]
        private short _doCameraX;

        [SerializeField]
        private short _doCameraY;

        [SerializeField]
        private short _doCameraZ;

        [SerializeField]
        private short _doCameraH;

        [SerializeField]
        private short _doCameraPitch;

        [SerializeField]
        private short _doCameraRoll;

        private void Awake()
        {
            ViewCamera = gameObject.GetComponent<Camera>();

            if (ViewCamera == null)
                ViewCamera = gameObject.AddComponent<Camera>();

            Camera main = Camera.main;

            if (main != null)
            {
                ViewCamera.CopyFrom(main);
                ViewCamera.depth = main.depth + 1;
            }

            // CopyFrom does NOT copy the URP additional data. Without these lines URP creates it at
            // runtime with default values - it works, but the intent would be stated nowhere.
            UniversalAdditionalCameraData data = gameObject.GetComponent<UniversalAdditionalCameraData>();

            if (data == null)
                data = gameObject.AddComponent<UniversalAdditionalCameraData>();

            data.renderType = CameraRenderType.Base;

            // The tag belongs to the player camera. Camera.main must keep finding that one.
            gameObject.tag = "Untagged";

            ViewCamera.enabled = false;
        }

        /// <summary>Releases the lock when the scene is torn down - otherwise the
        /// controls would stay locked.</summary>
        private void OnDisable()
        {
            EndAll();
        }

        /// <summary>
        /// Registers a claim on the view and returns its number. Numbers start at one, so
        /// zero can stand for "no claim"; a claim is never rejected. The number is never
        /// reused, so an expired claim cannot
        /// accidentally operate someone else's.
        /// </summary>
        public int Begin(int priority, Vector3 position, float yaw, float pitch,
            bool endOnRelease, System.Action onEnd)
        {
            Claim claim = new Claim
            {
                Id = _nextClaimId++,
                Priority = priority,
                Position = position,
                Yaw = yaw,
                Pitch = pitch,
                EndOnRelease = endOnRelease,
                OnEnd = onEnd
            };

            int at = _claims.Count;

            while (at > 0 && _claims[at - 1].Priority > priority)
                at--;

            _claims.Insert(at, claim);

            EnsureRefs();

            _levelAtStart = Scene.LevelIndex;

            return claim.Id;
        }

        /// <summary>Is this claim on top, i.e. currently rendering?</summary>
        public bool IsClaimActive(int claim)
        {
            return _claims.Count > 0 && _claims[_claims.Count - 1].Id == claim;
        }

        /// <summary>Is this claim still on the stack - possibly displaced?</summary>
        public bool HasClaim(int claim)
        {
            return Find(claim) >= 0;
        }

        public bool SetPose(int claim, Vector3 position, float yaw, float pitch, float roll = 0f)
        {
            int at = Find(claim);

            if (at < 0)
                return false;

            Claim claimEntry = _claims[at];

            claimEntry.Position = position;
            claimEntry.Yaw = yaw;
            claimEntry.Pitch = pitch;
            claimEntry.Roll = roll;

            _claims[at] = claimEntry;

            return true;
        }

        public bool GetPose(int claim, out Vector3 position, out float yaw, out float pitch)
        {
            int at = Find(claim);

            if (at < 0)
            {
                position = Vector3.zero;
                yaw = 0f;
                pitch = 0f;

                return false;
            }

            position = _claims[at].Position;
            yaw = _claims[at].Yaw;
            pitch = _claims[at].Pitch;

            return true;
        }

        public void End(int claim)
        {
            int at = Find(claim);

            if (at < 0)
                return;

            System.Action onEnd = _claims[at].OnEnd;

            _claims.RemoveAt(at);

            // After removal another claim is on top again: it does not need to re-arm,
            // since it did not trigger anything.
            if (onEnd != null)
                onEnd();
        }


        public void EndAll()
        {
            while (_claims.Count > 0)
                End(_claims[_claims.Count - 1].Id);
        }

        private int Find(int claim)
        {
            for (int at = 0; at < _claims.Count; at++)
            {
                if (_claims[at].Id == claim)
                    return at;
            }

            return -1;
        }

        private void EnsureRefs()
        {
            if (_scheme == null)
                _scheme = Scene.ControlScheme;
        }

        /// <summary>
        /// LATE, not in Update: UWViewportCamera.Apply sets the viewport rect and field of view
        /// of the player camera in Update, and there is no fixed script execution order in the
        /// project. The only reliable thing is that all Updates run before all LateUpdates.
        /// </summary>
        private void LateUpdate()
        {
            EnsureRefs();

            if (_claims.Count == 0)
            {
                if (ViewCamera != null)
                    ViewCamera.enabled = false;

                if (_scheme != null)
                    _scheme.IsRemoteCameraActive = false;

                FollowWithLight(false);

                return;
            }

            // A level change ends every view - the tile below then belongs to
            // a different level. The reference cleans up at the same point.
            if (_levelAtStart >= 0 && Scene.LevelIndex != _levelAtStart)
            {
                EndAll();

                return;
            }

            if (_scheme != null)
                _scheme.IsRemoteCameraActive = true;

            UpdateRelease();

            if (_claims.Count == 0)
                return;

            Claim top = _claims[_claims.Count - 1];

            transform.SetPositionAndRotation(top.Position,
                Quaternion.Euler(top.Pitch, top.Yaw, top.Roll));

            FollowWithLight(true);

            MirrorOriginalValues(top);

            if (ViewCamera == null)
                return;

            // The viewport comes ready-made from the player camera: it already holds the hole
            // in the original scheme, the stretched aspect ratio of the VGA display and the
            // field of view derived back from it. So the remote image sits correctly by itself
            // and follows every scheme change and every window size.
            Camera main = Camera.main;

            if (main != null)
            {
                ViewCamera.rect = main.rect;
                ViewCamera.aspect = main.aspect;
                ViewCamera.fieldOfView = main.fieldOfView;
            }

            ViewCamera.enabled = true;
        }

        /// <summary>
        /// THE TRAP VIEW LASTS WHILE THE LOOK IS HELD (as in the original): the
        /// camera picture shows only as long as the right mouse button that looked at the orb is
        /// held, and it ends on the release. Meanwhile the WORLD RUNS ON, around the player as at
        /// the camera's spot - the slugs in front of the moonstone move. DoTrapCamera_ovr114_4FE
        /// waits for that release (ClickEventRelated_seg013_1CC9_367 with 1) and does not halt the
        /// game loop, so it is not a modal wait. Any held key or button keeps the view, so it works in every scheme.
        /// </summary>
        private void UpdateRelease()
        {
            Claim top = _claims[_claims.Count - 1];

            if (!top.EndOnRelease)
                return;

            bool anyHeld = Input.AnyKeyHeld
                || (Input.Pointer.HasMouse
                    && (Input.Pointer.LeftHeld || Input.Pointer.RightHeld
                        || Input.Pointer.MiddleHeld));

            if (!anyHeld)
                End(top.Id);
        }

        /// <summary>The player light goes with the view while one is claimed and back to the body
        /// after it (UWLighting.FollowRemoteView; in the original every light is around the eye).</summary>
        private void FollowWithLight(bool follow)
        {
            UWLighting lighting = Scene.Lighting;

            if (lighting != null)
                lighting.FollowRemoteView(follow ? transform.position : (Vector3?)null);
        }

        private void MirrorOriginalValues(Claim claim)
        {
            _doCameraX = (short)UWViewpoint.WorldToOriginalX(claim.Position.x);
            _doCameraY = (short)UWViewpoint.WorldToOriginalY(claim.Position.z);
            _doCameraZ = (short)UWViewpoint.WorldToOriginalZ(claim.Position.y);
            _doCameraH = UWViewpoint.DegreesToAngle(claim.Yaw);
            _doCameraPitch = (short)-UWViewpoint.DegreesToAngle(claim.Pitch);
            _doCameraRoll = UWViewpoint.DegreesToAngle(claim.Roll);
        }
    }
}
