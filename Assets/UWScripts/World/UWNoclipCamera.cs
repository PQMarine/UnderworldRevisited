using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Free debug camera without collision, toggled via DebugFunctions (key N).
    ///
    /// Replaces the former combination of FlyCam.cs (movement) and MouseLook.cs
    /// (looking around) with a single script. MouseLook was removed when the game controls
    /// were rebuilt, which left the spectator camera's look control behind as a "Missing Script"
    /// - this script closes the gap without reviving the removed legacy
    /// code.
    ///
    /// The mouse looks around immediately, without holding a key - unlike the
    /// game's original control scheme, where noclip plays no role anyway.
    /// </summary>
    public class UWNoclipCamera : UWSceneBehaviour
    {
        [Header("Movement (units per second, a tile is 64 wide)")]
        [SerializeField]
        private float _speed = 400f;

        [SerializeField]
        private float _sprintMultiplier = 3f;

        [Header("Look")]
        [SerializeField]
        private float _sensitivityX = 5f;

        [SerializeField]
        private float _sensitivityY = 5f;

        private float _pitch;
        private UWControls _controls;

        protected override void Entered()
        {
            _controls = new UWControls(Scene);

            // Its OnEnable ran before the scene was handed.
            if (isActiveAndEnabled)
                _controls.Enable();
        }

        private void OnDestroy()
        {
            _controls?.Dispose();
        }

        private void OnEnable()
        {
            _controls?.Enable();

            KeepSingleListener();

            _pitch = transform.localEulerAngles.x;

            // Euler angles are 0..360; for the clamp below this becomes -180..180.
            if (_pitch > 180f)
                _pitch -= 360f;
        }

        private void OnDisable()
        {
            _controls?.Disable();

            if (_levelCanvas != null)
                _levelCanvas.enabled = false;
        }

        // ------------------------------------------------- The level line

        /// <summary>Block 1's first world name in the second game's strings (by the project's numbering, original 75 + 1).</summary>
        private const int FirstWorldNameString = 76;

        /// <summary>The worlds with a name there: Britannia to the Ethereal Void.</summary>
        private const int NamedWorlds = 9;

        private const int LevelsPerWorld = 8;

        /// <summary>"The Ice Caverns, level 1 (25)"; a world without a name "World 9, level 1 (73)".</summary>
        private string SecondGameLevel(int level)
        {
            int world = (level - 1) / LevelsPerWorld;
            int inWorld = ((level - 1) % LevelsPerWorld) + 1;
            string worldName = world < NamedWorlds ? Scene.Session.Texts.Block(1, FirstWorldNameString + world) : null;

            if (string.IsNullOrEmpty(worldName))
                worldName = "World " + world;

            return UWText.Capitalised(worldName) + ", level " + inWorld + " (" + level + ")";
        }

        /// <summary>The line's size before the window's scale, and its distance from the top.</summary>
        private const int LevelTextSize = 14;

        private const float LevelTextTop = 44f;

        private static readonly Color s_levelTextColour = new Color(1f, 0.85f, 0.3f);

        private Canvas _levelCanvas;

        private Text _levelText;

        /// <summary>
        /// WHICH LEVEL THE CAMERA IS ON: a gold line at the top centre while noclip runs, "Level 3" in the first game. In the
        /// second the world by its name and the level within it, then the level's number - "The Ice Caverns, level 1 (25)"
        /// (past Britannia the bare numbers say nothing); the names are the game's own, block 1 of its strings from 76
        /// (Britannia, The Prison Tower, Killorn Keep, the Ice Caverns, ... the Ethereal Void), eight levels a world. On the
        /// kit, as the debug labels (UWDebugLabels), the rest English like the debug panel.
        /// </summary>
        private void ShowLevel()
        {
            if (Scene.Level == null)
                return;

            if (_levelCanvas == null)
            {
                _levelCanvas = UWUiKit.CreateOverlayCanvas(transform, "Noclip Level Canvas", UWUiSorting.DebugLabels);
                _levelText = UWUiKit.CreateText(_levelCanvas.transform, "Level", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), TextAnchor.UpperCenter,
                    s_levelTextColour, new UWUiKit.TextStyle { Font = UWUiKit.TextFontEnum.Interface, Effect = UWUiKit.TextEffectEnum.Shadow, KeepsItsFont = true });
                _levelText.supportRichText = false;
            }

            if (!_levelCanvas.enabled)
                _levelCanvas.enabled = true;

            int level = Scene.LevelIndex + 1;
            bool isUw2 = Scene.Installation.Game.Game == UWGame.Uw2;
            string text = isUw2 ? SecondGameLevel(level) : "Level " + level;
            float scale = Mathf.Max(1f, UWGuiTheme.Scale);
            int textSize = Mathf.RoundToInt(LevelTextSize * scale);

            if (_levelText.text != text)
                _levelText.text = text;

            if (_levelText.fontSize != textSize)
                _levelText.fontSize = textSize;

            Vector2 at = new Vector2(0f, -LevelTextTop * scale);
            Vector2 boxSize = new Vector2(320f, 28f) * scale;

            if (_levelText.rectTransform.anchoredPosition != at)
                _levelText.rectTransform.anchoredPosition = at;

            if (_levelText.rectTransform.sizeDelta != boxSize)
                _levelText.rectTransform.sizeDelta = boxSize;
        }

        private float _nextListenerCheck;

        /// <summary>
        /// Exactly ONE active AudioListener while noclip is running.
        ///
        /// Without a listener on this camera everything is silent, and Unity reports "no audio listeners" every frame - the
        /// player and its camera are disabled, and the listener here is switched off in the scene. Simply enabling it,
        /// however, gives "two listeners active": the sound engine and UWSoundPlayer (UWAudioListenerGuard) create one
        /// themselves if they find none, and that one stays alongside the one from the scene. Hence: at most one here, and
        /// only enabled when no other is active.
        /// It goes off with the object on exit; the player then hears through their own.
        /// </summary>
        private void KeepSingleListener()
        {
            AudioListener[] own = GetComponents<AudioListener>();
            AudioListener listener = own.Length > 0 ? own[0] : gameObject.AddComponent<AudioListener>();

            for (int at = 1; at < own.Length; at++)
                Destroy(own[at]);

            bool otherActive = false;

            foreach (AudioListener other in FindObjectsByType<AudioListener>())
            {
                if (other.gameObject != gameObject && other.enabled && other.gameObject.activeInHierarchy)
                {
                    otherActive = true;
                    break;
                }
            }

            listener.enabled = !otherActive;
        }

        private void Update()
        {
            // ONLY WHILE NOCLIP FLIES: leaving noclip only masks this camera (DebugFunctions.SetSpectatorView) and leaves its
            // object active, so OnDisable does not come. The body's object is off while it flies.
            GameObject body = Scene.Player;

            if (body == null || !body.activeInHierarchy)
                ShowLevel();
            else if (_levelCanvas != null && _levelCanvas.enabled)
                _levelCanvas.enabled = false;

            // Other scripts may create a listener later - check once per second.
            if (Time.unscaledTime >= _nextListenerCheck)
            {
                _nextListenerCheck = Time.unscaledTime + 1f;
                KeepSingleListener();
            }

            Vector2 lookDelta = Input.Value<Vector2>(_controls, UWAct.NoclipLook);

            transform.Rotate(0f, lookDelta.x * _sensitivityX, 0f, Space.World);

            _pitch = Mathf.Clamp(_pitch - (lookDelta.y * _sensitivityY), -89f, 89f);

            Vector3 euler = transform.eulerAngles;
            transform.eulerAngles = new Vector3(_pitch, euler.y, 0f);

            Vector2 move = Input.Value<Vector2>(_controls, UWAct.NoclipMove);
            float up = (Input.Held(_controls, UWAct.NoclipUp) ? 1f : 0f) - (Input.Held(_controls, UWAct.NoclipDown) ? 1f : 0f);

            Vector3 direction = (transform.forward * move.y) + (transform.right * move.x) + (Vector3.up * up);

            if (direction.sqrMagnitude > 1f)
                direction.Normalize();

            float speed = _speed * (Input.Held(_controls, UWAct.NoclipSprint) ? _sprintMultiplier : 1f);

            transform.position += direction * speed * Time.deltaTime;
        }
    }
}
