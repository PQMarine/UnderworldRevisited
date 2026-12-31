using System.Collections.Generic;
using System.IO;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE CINEMATIC CAMERA: a debug tool for videos of the port that flies the view along points
    /// set in the game, smoothly and at an even speed. Only with the debug keys on (UWUserSettings.DebugKeys), never in
    /// the game's own logic.
    ///
    /// KEYS, read off the keyboard (none of them is bound in the game's walk; skipped while text is typed):
    ///   Insert        the current view becomes the next point (the player's eye, or the noclip camera of N)
    ///   Delete        takes the last point away; Shift+Delete all of them
    ///   Home          plays the flight, or stops it
    ///   End           the speed: slow, normal, fast
    ///   Ctrl+Home     shows or hides the small window: the keys, the nine slots with their paths, buttons
    ///
    /// NINE SLOTS: each holds one path for one game and level; a click on a slot's row in the
    /// window chooses it. A slot that holds a path of another game or level takes no point until it is cleared.
    ///
    /// HOW IT FLIES: as a claim on UWRemoteCamera (the camera that Roaming Sight and the camera trap use), at the lowest
    /// priority. The player's body, Camera.main and the creatures stay where they are, the light goes with the view, the
    /// controls are held while it flies, and a level change ends it - all of that is UWRemoteCamera's own. Nothing of the
    /// existing code is changed for it: this component creates itself after the scene is loaded and only reads the keys.
    ///
    /// THE PATH is a centripetal Catmull-Rom curve through the points for the place and through yaw and pitch for the
    /// look, run at an even speed along its length, easing in and out. The slots are kept in cinematic-path.json beside the
    /// settings at every change, so the same flight can be filmed again in every graphics mode and another day.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class UWCinematicCamera : UWSceneBehaviour
    {
        /// <summary>Below the spell (10) and the trap (20): either of them lies over a flight.</summary>
        private const int Priority = 5;

        private const string FileName = "cinematic-path.json";

        /// <summary>World units a second: slow, normal, fast (a tile is 64).</summary>
        private static readonly float[] s_speeds = { 24f, 48f, 96f };

        /// <summary>The carried light's place beside the eye stretched by this (at the walking place the
        /// flight showed hardly any shadows): as when walking, twice, four times.</summary>
        private static readonly float[] s_spreads = { 1f, 2f, 4f };

        private static readonly string[] s_spreadNames = { "as walking", "wider", "far" };

        /// <summary>Seconds of easing in and out at the ends.</summary>
        private const float EaseSeconds = 1.2f;

        /// <summary>Samples per segment for the length table.</summary>
        private const int SamplesPerSegment = 64;

        [System.Serializable]
        private sealed class PathFile
        {
            public string Game;

            public int Level;

            public int Speed = 1;

            public List<Point> Points = new List<Point>();
        }

        public const int SlotCount = 9;

        [System.Serializable]
        private sealed class SlotsFile
        {
            public int Active;

            /// <summary>How far the carried light stands beside the flying eye: an index into s_spreads.</summary>
            public int Light = 1;

            public List<PathFile> Slots = new List<PathFile>();
        }

        [System.Serializable]
        private sealed class Point
        {
            public Vector3 Position;

            public float Yaw;

            public float Pitch;
        }

        private SlotsFile _file;

        /// <summary>The chosen slot's path.</summary>
        private PathFile Path => _file.Slots[_file.Active];

        private int _claim;

        private bool _flying;

        private float _travelled;

        private float _length;

        private readonly List<float> _lengths = new List<float>();

        protected override void Entered()
        {
            JoinPointer(UWDataImport.UWData.UWPointerLayer.CinematicCamera, at => _window && _windowOnScreen.Contains(at));
        }

        private void Update()
        {
            Keyboard keys = Keyboard.current;

            if (keys == null || !Settings.DebugKeys || Input.IsTextEntryActive || Scene.Data == null)
            {
                if (_flying)
                    Stop(null);

                _window = false;

                return;
            }

            if (keys.homeKey.wasPressedThisFrame && keys.ctrlKey.isPressed)
                _window = !_window;
            else if (keys.homeKey.wasPressedThisFrame)
            {
                if (_flying)
                    Stop("Cinematic camera: stopped.");
                else
                    StartFlight();
            }
            else if (!_flying && keys.insertKey.wasPressedThisFrame)
                AddPoint();
            else if (!_flying && keys.deleteKey.wasPressedThisFrame)
                Remove(keys.shiftKey.isPressed);
            else if (keys.endKey.wasPressedThisFrame)
                NextSpeed();

            if (_flying)
                Fly();
        }

        // ------------------------------------------------- Points

        private void AddPoint()
        {
            Camera camera = Scene.ViewCamera;

            if (camera == null)
                return;

            Load();

            string game = Game();
            int level = Scene.LevelIndex;

            // A slot with a path of another game or level keeps it: choose another slot or clear this one.
            if (Path.Points.Count > 0 && (Path.Game != game || Path.Level != level))
            {
                Say("Cinematic camera: slot " + (_file.Active + 1) + " holds a path of " + Path.Game + " level " + (Path.Level + 1)
                    + " - choose another slot or clear it (Shift+Delete).");

                return;
            }

            Path.Game = game;
            Path.Level = level;

            Vector3 angles = camera.transform.eulerAngles;

            Path.Points.Add(new Point { Position = camera.transform.position, Yaw = angles.y, Pitch = Signed(angles.x) });
            Save();
            Say("Cinematic camera: slot " + (_file.Active + 1) + ", point " + Path.Points.Count + " set.");
        }

        private void Remove(bool all)
        {
            Load();

            if (Path.Points.Count == 0)
                return;

            if (all)
                Path.Points.Clear();
            else
                Path.Points.RemoveAt(Path.Points.Count - 1);

            Save();
            Say("Cinematic camera: slot " + (_file.Active + 1) + ", " + Path.Points.Count + " points left.");
        }

        private void NextSpeed()
        {
            Load();
            Path.Speed = (Path.Speed + 1) % s_speeds.Length;
            Save();
            Say("Cinematic camera: slot " + (_file.Active + 1) + ", speed " + SpeedName(Path.Speed) + ".");
        }

        // ------------------------------------------------- Flight

        private void StartFlight()
        {
            Load();

            if (Path.Points.Count < 2)
            {
                Say("Cinematic camera: set at least two points (Insert).");

                return;
            }

            if (Path.Game != Game() || Path.Level != Scene.LevelIndex)
            {
                Say("Cinematic camera: the path belongs to " + Path.Game + " level " + (Path.Level + 1) + ".");

                return;
            }

            UWRemoteCamera remote = UWRemoteCamera.Ensure(Scene);

            if (remote == null)
                return;

            UnwrapYaw();
            Measure();

            Point first = Path.Points[0];

            _travelled = 0f;
            _flying = true;

            // A hidden interface (H) stays hidden while the view flies.
            Modern.InterfaceHide.HoldHidden = Modern.InterfaceHide.IsHidden;

            BorrowMainCameraLook(remote);

            // Where the carried light stands from the walking eye, before the remote view takes it to its own eye.
            Camera mainEye = Camera.main;

            _lightFromEye = Scene.Lighting != null && mainEye != null ? Scene.Lighting.CarriedLightFromEye(mainEye.transform) : Vector3.zero;

            // The carried light beside the flying eye, after the remote camera has put it at the eye (UWLighting.PlaceAtView).
            Application.onBeforeRender -= PlaceLight;
            Application.onBeforeRender += PlaceLight;
            _claim = remote.Begin(Priority, first.Position, first.Yaw, first.Pitch, false, OnClaimEnded);
        }

        /// <summary>The camera ended the claim itself (a level change, the scene torn down).</summary>
        private void OnClaimEnded()
        {
            Application.onBeforeRender -= PlaceLight;
            ReturnCameraLook();
            _claim = 0;
            _flying = false;
            Modern.InterfaceHide.HoldHidden = false;
        }

        private void Stop(string line)
        {
            int claim = _claim;

            _flying = false;
            _claim = 0;
            Modern.InterfaceHide.HoldHidden = false;
            Application.onBeforeRender -= PlaceLight;
            ReturnCameraLook();

            if (claim != 0 && Scene.RemoteCamera != null)
                Scene.RemoteCamera.End(claim);

            if (line != null)
                Say(line);
        }

        private void Fly()
        {
            UWRemoteCamera remote = Scene.RemoteCamera;

            if (remote == null || !remote.HasClaim(_claim))
            {
                _flying = false;
                Modern.InterfaceHide.HoldHidden = false;

                return;
            }

            float speed = s_speeds[Mathf.Clamp(Path.Speed, 0, s_speeds.Length - 1)];
            float ease = Mathf.Min(EaseSeconds * speed, _length * 0.5f);
            float factor = 1f;

            // Slow at both ends, never quite at rest (a tenth of the speed), so the flight always moves on.
            if (ease > 0f)
                factor = Mathf.Clamp(Mathf.Min(_travelled, _length - _travelled) / ease, 0.1f, 1f);

            _travelled += speed * factor * Time.unscaledDeltaTime;

            if (_travelled >= _length)
            {
                Pose(_length, remote);
                Stop("Cinematic camera: done.");

                return;
            }

            Pose(_travelled, remote);
        }

        private void Pose(float distance, UWRemoteCamera remote)
        {
            At(distance, out int segment, out float t);

            List<Point> points = Path.Points;
            Point point0 = points[Mathf.Max(segment - 1, 0)];
            Point point1 = points[segment];
            Point point2 = points[segment + 1];
            Point point3 = points[Mathf.Min(segment + 2, points.Count - 1)];

            Vector3 position = CatmullRom(point0.Position, point1.Position, point2.Position, point3.Position, t);
            float yaw = CatmullRom(point0.Yaw, point1.Yaw, point2.Yaw, point3.Yaw, t);
            float pitch = CatmullRom(point0.Pitch, point1.Pitch, point2.Pitch, point3.Pitch, t);

            remote.SetPose(_claim, position, yaw, pitch);
        }

        // ------------------------------------------------- The curve

        /// <summary>The cumulative length at every sample, for an even speed.</summary>
        private void Measure()
        {
            _lengths.Clear();
            _lengths.Add(0f);

            float total = 0f;
            List<Point> points = Path.Points;

            for (int segment = 0; segment < points.Count - 1; segment++)
            {
                Vector3 previous = points[segment].Position;
                Vector3 position0 = points[Mathf.Max(segment - 1, 0)].Position;
                Vector3 position3 = points[Mathf.Min(segment + 2, points.Count - 1)].Position;

                for (int sample = 1; sample <= SamplesPerSegment; sample++)
                {
                    Vector3 next = CatmullRom(position0, points[segment].Position, points[segment + 1].Position, position3,
                        sample / (float)SamplesPerSegment);

                    total += Vector3.Distance(previous, next);
                    _lengths.Add(total);
                    previous = next;
                }
            }

            // Points at one spot (a turn on the place): the turn still takes its time, a tile's worth of travel.
            _length = Mathf.Max(total, 1f);

            if (total < 1f)
            {
                for (int at = 0; at < _lengths.Count; at++)
                    _lengths[at] = at / (float)(_lengths.Count - 1) * _length;
            }
        }

        /// <summary>The segment and its parameter at a distance along the path.</summary>
        private void At(float distance, out int segment, out float t)
        {
            int low = 0;
            int high = _lengths.Count - 1;

            while (high - low > 1)
            {
                int mid = (low + high) / 2;

                if (_lengths[mid] < distance)
                    low = mid;
                else
                    high = mid;
            }

            float span = _lengths[high] - _lengths[low];
            float sample = low + (span > 0f ? (distance - _lengths[low]) / span : 0f);

            segment = Mathf.Clamp((int)(sample / SamplesPerSegment), 0, Path.Points.Count - 2);
            t = Mathf.Clamp01((sample - (segment * SamplesPerSegment)) / SamplesPerSegment);
        }

        /// <summary>The yaws as one running angle, so a turn across north goes the short way round.</summary>
        private void UnwrapYaw()
        {
            List<Point> points = Path.Points;

            for (int at = 1; at < points.Count; at++)
                points[at].Yaw = points[at - 1].Yaw + Mathf.DeltaAngle(points[at - 1].Yaw, points[at].Yaw);
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            return new Vector3(CatmullRom(p0.x, p1.x, p2.x, p3.x, t), CatmullRom(p0.y, p1.y, p2.y, p3.y, t),
                CatmullRom(p0.z, p1.z, p2.z, p3.z, t));
        }

        private static float CatmullRom(float p0, float p1, float p2, float p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;

            return 0.5f * ((2f * p1) + ((p2 - p0) * t) + (((2f * p0) - (5f * p1) + (4f * p2) - p3) * t2)
                + (((3f * p1) - p0 - (3f * p2) + p3) * t3));
        }

        private static float Signed(float angle)
        {
            return angle > 180f ? angle - 360f : angle;
        }

        // ------------------------------------------------- The window (Ctrl+Home)

        private bool _window;

        private UWKitRows _kit;

        /// <summary>Where the window stood when last drawn, in screen pixels with y up: what it covers for the click (UWPointerLayers).</summary>
        private Rect _windowOnScreen;

        private const float WindowWidth = 360f;

        private const float RowHeight = 20f;

        private const float Pad = 8f;

        private const float Margin = 12f;

        private const float ButtonGap = 4f;

        private static readonly Color s_ground = new Color(0.04f, 0.04f, 0.05f, 0.78f);

        private static readonly Color s_buttonGround = new Color(0.14f, 0.14f, 0.16f, 0.9f);

        private static readonly Color s_buttonHover = new Color(0.24f, 0.24f, 0.28f, 0.95f);

        private static readonly Color s_activeGround = new Color(0.20f, 0.26f, 0.34f, 0.9f);

        // ------------------------------------------------- The flying camera's look

        private UniversalAdditionalCameraData _borrowed;

        /// <summary>The carried light from the walking eye, measured at the flight's start (UWLighting.CarriedLightFromEye).</summary>
        private Vector3 _lightFromEye;

        private bool _ownPostProcessing;

        private AntialiasingMode _ownAntialiasing;

        private bool _ownShadows;

        /// <summary>
        /// THE MAIN CAMERA'S LOOK FOR THE FLIGHT: the
        /// remote camera keeps URP's defaults for post-processing and antialiasing, which the render path sets on it only
        /// while the world resolution or the gamma force post-processing (UWRenderPathHost.ApplyCameraFlags) - so in
        /// Remastered and Palette colours the flight would lose the Volume (tonemapping, bloom, the colours' own passes). For the
        /// flight it takes the main camera's values, and gives its own back after it; Roaming Sight and the camera trap
        /// are untouched.
        /// </summary>
        private void BorrowMainCameraLook(UWRemoteCamera remote)
        {
            Camera main = Camera.main;
            UniversalAdditionalCameraData mainData = main != null ? main.GetComponent<UniversalAdditionalCameraData>() : null;
            UniversalAdditionalCameraData remoteData = remote != null && remote.ViewCamera != null
                ? remote.ViewCamera.GetComponent<UniversalAdditionalCameraData>() : null;

            if (mainData == null || remoteData == null)
                return;

            _borrowed = remoteData;
            _ownPostProcessing = remoteData.renderPostProcessing;
            _ownAntialiasing = remoteData.antialiasing;
            _ownShadows = remoteData.renderShadows;

            remoteData.renderPostProcessing = mainData.renderPostProcessing;
            remoteData.antialiasing = mainData.antialiasing;
            remoteData.renderShadows = mainData.renderShadows;
        }

        private void ReturnCameraLook()
        {
            if (_borrowed == null)
                return;

            _borrowed.renderPostProcessing = _ownPostProcessing;
            _borrowed.antialiasing = _ownAntialiasing;
            _borrowed.renderShadows = _ownShadows;
            _borrowed = null;
        }

        /// <summary>Before the frame renders: the light beside the flying eye (only while this flight's claim renders).</summary>
        private void PlaceLight()
        {
            UWRemoteCamera remote = Scene.RemoteCamera;

            if (!_flying || remote == null || !remote.IsClaimActive(_claim) || Scene.Lighting == null)
                return;

            // The spread stretches the sideways and forward part; the drop below the eye stays as when walking.
            float spread = s_spreads[Mathf.Clamp(_file.Light, 0, s_spreads.Length - 1)];
            Vector3 fromEye = new Vector3(_lightFromEye.x * spread, _lightFromEye.y, _lightFromEye.z * spread);

            Scene.Lighting.PlaceAtView(remote.transform.position, remote.transform.eulerAngles.y, fromEye);
        }

        private void OnDestroy()
        {
            Application.onBeforeRender -= PlaceLight;
            if (_kit != null)
                _kit.Dispose();
        }

        private void LateUpdate()
        {
            bool shown = _window && Settings.DebugKeys && Scene.Data != null;

            if (_kit == null)
            {
                if (!shown)
                    return;

                _kit = new UWKitRows(Scene, transform, UWUiSorting.CinematicCamera, UWDataImport.UWData.UWPointerLayer.CinematicCamera) { FixedPalette = UWGuiTheme.Plain };
            }

            _kit.Begin(shown, false, false, false);

            if (!shown)
            {
                _windowOnScreen = default;

                return;
            }

            Load();

            UWKitRows.HelpLook text = Look(UWGuiTheme.Plain.Text);
            UWKitRows.HelpLook dim = Look(UWGuiTheme.Plain.DimText);
            UWKitRows.HelpLook accent = Look(UWGuiTheme.Plain.Accent);
            float inner = WindowWidth - (2f * Pad);
            float height = Pad + (RowHeight * (2 + SlotCount + 1 + 3 + 6)) + Pad;
            Rect window = new Rect(_kit.Width - WindowWidth - Margin, Margin, WindowWidth, height);
            float x = window.x + Pad;
            float y = window.y + Pad;

            _kit.Fill(window, s_ground);

            _kit.HelpText(new Rect(x, y, inner, RowHeight), "Cinematic camera" + (_flying ? "  - flying" : string.Empty), accent);
            y += RowHeight;
            _kit.HelpText(new Rect(x, y, inner, RowHeight), "Now: " + Game() + " level " + (Scene.LevelIndex + 1)
                + "   (a click on a slot chooses it)", dim);
            y += RowHeight;

            // The slots, the chosen one lit; a click chooses one (not while flying).
            for (int slotIndex = 0; slotIndex < SlotCount; slotIndex++)
            {
                PathFile slot = _file.Slots[slotIndex];
                string line = (slotIndex + 1) + "   " + (slot.Points.Count == 0 ? "empty"
                    : slot.Game + " level " + (slot.Level + 1) + ", " + slot.Points.Count + " points, " + SpeedName(slot.Speed));
                bool active = slotIndex == _file.Active;

                if (_kit.HelpButton(new Rect(x, y, inner, RowHeight - 2f), line, active ? accent : text,
                    active ? s_activeGround : s_buttonGround, s_buttonHover, UWGuiTheme.Plain.Text) && !_flying)
                {
                    _file.Active = slotIndex;
                    Save();
                }

                y += RowHeight;
            }

            y += RowHeight * 0.5f;

            // The buttons, two rows.
            float button = (inner - (2f * ButtonGap)) / 3f;

            if (Button(x, y, button, "Add point") && !_flying)
                AddPoint();

            if (Button(x + button + ButtonGap, y, button, "Remove last") && !_flying)
                Remove(false);

            if (Button(x + (2f * (button + ButtonGap)), y, button, "Clear slot") && !_flying)
                Remove(true);

            y += RowHeight + ButtonGap;

            if (Button(x, y, button, _flying ? "Stop" : "Play"))
            {
                if (_flying)
                    Stop("Cinematic camera: stopped.");
                else
                    StartFlight();
            }

            if (Button(x + button + ButtonGap, y, button, "Speed: " + SpeedName(Path.Speed)))
                NextSpeed();

            if (Button(x + (2f * (button + ButtonGap)), y, button, "Close"))
                _window = false;

            y += RowHeight + ButtonGap;

            // The light beside the flying eye, for the shadows (Palette colours, Remastered).
            if (Button(x, y, inner, "Light: " + s_spreadNames[Mathf.Clamp(_file.Light, 0, s_spreadNames.Length - 1)]))
            {
                _file.Light = (Mathf.Clamp(_file.Light, 0, s_spreads.Length - 1) + 1) % s_spreads.Length;
                Save();
            }

            y += RowHeight + (RowHeight * 0.5f);

            // The keys.
            string[] keys =
            {
                "Insert       add the current view as a point",
                "Delete       remove the last point (Shift: clear the slot)",
                "Home         play or stop",
                "End          speed: slow, normal, fast",
                "Ctrl+Home    this window;  H hides the interface",
                "Saved at every change: cinematic-path.json"
            };

            foreach (string key in keys)
            {
                _kit.HelpText(new Rect(x, y, inner, RowHeight), key, dim);
                y += RowHeight;
            }

            _kit.End();

            float scale = UWGuiTheme.Scale;

            _windowOnScreen = new Rect(window.x * scale, Screen.height - (window.yMax * scale), window.width * scale,
                window.height * scale);
        }

        private bool Button(float x, float y, float width, string text)
        {
            return _kit.HelpButton(new Rect(x, y, width, RowHeight), text, Look(UWGuiTheme.Plain.Text, TextAnchor.MiddleCenter),
                s_buttonGround, s_buttonHover, UWGuiTheme.Plain.Text);
        }

        private static UWKitRows.HelpLook Look(Color colour, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            return new UWKitRows.HelpLook { Size = 13, Colour = colour, Anchor = anchor };
        }

        private static string SpeedName(int speed)
        {
            return speed == 0 ? "slow" : speed == 1 ? "normal" : "fast";
        }

        // ------------------------------------------------- File, game, line

        /// <summary>The game a path belongs to: the running session's (the question here is only which game, not whether a
        /// world runs).</summary>
        private string Game()
        {
            return Scene.Game.IsSecondGame ? "UW2" : "UW1";
        }

        private void Load()
        {
            if (_file != null)
                return;

            _file = new SlotsFile();

            try
            {
                string file = Scene.UserFolder.Combine(FileName);

                if (File.Exists(file))
                {
                    string text = File.ReadAllText(file);
                    SlotsFile read = JsonUtility.FromJson<SlotsFile>(text);

                    if (read != null && read.Slots != null && read.Slots.Count > 0)
                        _file = read;
                    else
                    {
                        // The first version's file held one path: it becomes slot 1.
                        PathFile old = JsonUtility.FromJson<PathFile>(text);

                        if (old != null && old.Points != null && old.Points.Count > 0)
                            _file.Slots.Add(old);
                    }
                }
            }
            catch (System.Exception error)
            {
                Debug.LogWarning("[Cinematic] " + FileName + " could not be read: " + error.Message);
            }

            while (_file.Slots.Count < SlotCount)
                _file.Slots.Add(new PathFile());

            for (int at = 0; at < _file.Slots.Count; at++)
            {
                if (_file.Slots[at] == null)
                    _file.Slots[at] = new PathFile();

                if (_file.Slots[at].Points == null)
                    _file.Slots[at].Points = new List<Point>();
            }

            _file.Active = Mathf.Clamp(_file.Active, 0, SlotCount - 1);
        }

        private void Save()
        {
            try
            {
                File.WriteAllText(Scene.UserFolder.Combine(FileName), JsonUtility.ToJson(_file, true));
            }
            catch (System.Exception error)
            {
                Debug.LogWarning("[Cinematic] " + FileName + " could not be written: " + error.Message);
            }
        }

        /// <summary>The line in the game's message scroll (debug text, English), and in the log.</summary>
        private void Say(string line)
        {
            Debug.Log("[Cinematic] " + line);

            Scene.Session.Presentation.AddMessage(line);
        }
    }
}
