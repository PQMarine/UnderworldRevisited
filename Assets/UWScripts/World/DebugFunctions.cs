using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// The debug keys of the scene: noclip (N) with the level keys (Page Down a level deeper, Page Up
    /// back), the debug brightness, the shader globals dump (Shift+F12) and the forced creature
    /// cast (Shift+F11), and the noclip entry the debug tools' jump uses (EnterSpectator). It draws nothing.
    /// </summary>
    public class DebugFunctions : UWSceneBehaviour
    {
        private bool _toggle;
        private GameObject _player, _spectatorCam;
        private UWLighting _lighting;
        private UWControls _controls;

        protected override void Entered()
        {
            _controls = new UWControls(Scene);
            _controls.Enable();
        }

        private void OnDestroy()
        {
            _controls?.Dispose();
        }

        // Use this for initialization
        void Start ()
        {
            _toggle = false;
            _player = Scene.Player;
            _spectatorCam = Scene.SpectatorCamera;
            SetSpectatorView(false);
        }

        // Update is called once per frame
        void Update ()
        {
            // UWLighting is only created by UWSceneStart in its own Start() via
            // AddComponent - depending on script execution order it may not exist yet at this
            // script's own Start(), so pick it up here instead of looking for it
            // once in Start().
            if (_lighting == null)
                _lighting = Scene.Lighting;

            // The keys are UWHotkeys' rows, in the order: N, the level keys, F11, Shift+F12, Shift+F11.
            if (_keys == null)
                _keys = new DebugKeys(this);

            // With the debug keys switched off in the Controls window: out of noclip at once,
            // the keys are silent (UWHotkeyGate.DebugKeysOff).
            if (_toggle && !Settings.DebugKeys)
                ToggleSpectator();

            UWHotkeys.Route(UWHotkeySite.DebugKeys, _keys);

        }

        private DebugKeys _keys;

        /// <summary>The debug keys' gates and handlers (UWHotkeys), on this component's own controls.</summary>
        private sealed class DebugKeys : UWHotkeyPort
        {
            private readonly DebugFunctions _debug;

            public DebugKeys(DebugFunctions debug)
                : base(debug.Scene)
            {
                _debug = debug;
            }

            protected override UWControls Controls => _debug._controls;

            public override bool Gate(UWHotkeyGate gate, UWHotkeyRow row)
            {
                switch (gate)
                {
                    // N and B are silent in the main menu and character creation (see UWSceneObjects.IsScreenMenuOpen).
                    case UWHotkeyGate.ScreenMenu: return _debug.Scene.IsScreenMenuOpen
                        || (_debug.Uw2.Screen != null && _debug.Scene.Screens.IsConversationOpen);

                    // Switch level directly to get to a spot quickly - only in noclip mode, since the
                    // player does not move along with it.
                    case UWHotkeyGate.Noclip: return _debug._toggle && _debug.Scene.Data != null;
                    case UWHotkeyGate.Lighting: return _debug._lighting != null;
                    default: return false;
                }
            }

            public override bool Run(UWHotkeyHandler handler)
            {
                switch (handler)
                {
                    case UWHotkeyHandler.ToggleNoclip:
                        _debug.ToggleSpectator();
                        return true;

                    case UWHotkeyHandler.NextLevel:
                        _debug.JumpLevel(1);
                        return true;

                    case UWHotkeyHandler.PreviousLevel:
                        _debug.JumpLevel(-1);
                        return true;

                    case UWHotkeyHandler.ToggleBrightness:
                        _debug._lighting.ToggleDebugBrightness();
                        return true;

                    case UWHotkeyHandler.DumpShaderGlobals:
                        UWShaderGlobalsDump.Dump(_debug.Scene);
                        return true;

                    // Shift+F11: the nearest creature with a spell casts its second one at once (its first
                    // when the second slot is empty) - for the test of a creature's area spell, which the
                    // original rolls with its caster strength out of 128 and only out of melee reach.
                    case UWHotkeyHandler.ForceCast:
                        _debug.ForceNearestCast();
                        return true;

                    default:
                        return false;
                }
            }
        }

        /// <summary>N: into noclip or out of it.</summary>
        private void ToggleSpectator()
        {
            if (!_toggle)
            {
                _toggle = !_toggle;

                _spectatorCam.transform.position = _player.transform.position;
                _spectatorCam.transform.localRotation = _player.transform.localRotation;
                _player.SetActive(false);
                _spectatorCam.SetActive(true);
                SetSpectatorView(true);

                if (_lighting != null && !_lighting.IsBright)
                    _lighting.ToggleDebugBrightness();
            }
            else
                LeaveSpectator();
        }

        /// <summary>Whether noclip runs.</summary>
        public bool IsSpectating => _toggle;

        /// <summary>Out of noclip: the body is put at the camera's place (UWPlayerMovement.OnEnable takes it). Nothing when
        /// noclip does not run. N, and the smoke run's step 'noclip'.</summary>
        public void LeaveSpectator()
        {
            if (!_toggle || _player == null || _spectatorCam == null)
                return;

            _toggle = false;
            _player.transform.position = _spectatorCam.transform.position;
            SetSpectatorView(false);
            _player.SetActive(true);

            // Back to the normal light with the end of noclip; otherwise
            // the debug brightness would stay on after leaving.
            if (_lighting != null && _lighting.IsBright)
                _lighting.ToggleDebugBrightness();
        }

        private void ForceNearestCast()
        {
            if (_player == null)
                return;

            UWCritter nearest = null;
            float nearestDistance = float.MaxValue;

            // The creatures from the world's search.
            List<UWCritter> critters = new List<UWCritter>();

            if (Scene.World != null)
                Scene.World.FindCritters(UWTileArea.WholeLevel, UWCreatureFilter.Any, critters);

            foreach (UWCritter critter in critters)
            {
                if (critter == null || critter.Brain == null)
                    continue;

                float distance = (critter.transform.position - _player.transform.position).sqrMagnitude;

                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = critter;
                }
            }

            if (nearest == null)
            {
                Debug.Log("ForceCast: no creature");
                return;
            }

            bool started = nearest.Brain.ForceSpell(2) || nearest.Brain.ForceSpell(1);
            UWNpc npc = nearest.Npc;

            Debug.Log(string.Format("ForceCast: {0} id {1} {2}; goal {3} anim {4} slot {5} frame {6} interval {7} tile {8}/{9} dist {10:F1}",
                nearest.name, npc != null ? npc.ItemId : -1, started ? "casts" : "has no spell",
                npc != null ? npc.Goal : -1, npc != null ? nearest.Actor.Animation : -1,
                npc != null ? npc.SpellSlot : -1, npc != null ? npc.Frame : -1,
                npc != null ? npc.Interval : -1, npc != null ? npc.RecordTileX : -1,
                npc != null ? npc.RecordTileY : -1, Mathf.Sqrt(nearestDistance)));
        }

        /// <summary>What the spectator camera renders in noclip mode (its layers from the scene).
        /// </summary>
        private int _spectatorMask = -1;

        private bool _spectatorMaskKnown;

        /// <summary>
        /// THE SPECTATOR CAMERA stays active outside noclip mode as well - the scene starts it
        /// active, FindGameObjectWithTag only finds it so, and it is the one camera covering the
        /// whole screen. But outside noclip it only CLEARS the screen black behind the game camera's
        /// small viewport and draws nothing (otherwise, while a window is dragged,
        /// Unity's default blue would show around the frame - this camera's clear colour - and it would draw
        /// the whole level a second time every frame under the game camera).
        /// </summary>
        private void SetSpectatorView(bool view)
        {
            Camera camera = _spectatorCam != null ? _spectatorCam.GetComponent<Camera>() : null;

            if (camera == null)
                return;

            if (!_spectatorMaskKnown)
            {
                _spectatorMask = camera.cullingMask;
                _spectatorMaskKnown = true;
            }

            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.cullingMask = view ? _spectatorMask : 0;
        }

        /// <summary>
        /// Turns on noclip mode and places the camera at a position.
        ///
        /// For jumping into a SOLID tile (see UWDebugTools): there the player would
        /// otherwise stand inside rock. If the mode is already on, only the camera is moved.
        /// </summary>
        public void EnterSpectator(Vector3 position)
        {
            if (_spectatorCam == null || _player == null)
                return;

            if (!_toggle)
            {
                _toggle = true;

                _spectatorCam.transform.localRotation = _player.transform.localRotation;
                _player.SetActive(false);
                _spectatorCam.SetActive(true);
                SetSpectatorView(true);

                if (_lighting != null && !_lighting.IsBright)
                    _lighting.ToggleDebugBrightness();
            }

            _spectatorCam.transform.position = position;
        }

        /// <summary>
        /// Loads the next or previous level (debug) and moves the noclip camera along.
        ///
        /// The player torch is attached to the (now deactivated) player, so the noclip camera brings
        /// no light of its own - therefore place it at a raised spot above the map centre
        /// instead of the old position (now from another level), which could lie in solid
        /// geometry.
        /// </summary>
        private void JumpLevel(int direction)
        {
            if (!Scene.Session.LevelBuild.BuildNext(Scene.Data, direction))
                return;

            // The second game's level load picks the walking theme as a teleport's does (GAMEWRAP.C:457); the first game's
            // level themes run on (IUWMusicDirector.LevelChanged).
            Scene.Audio.Music.LevelChanged(Scene.Controller.IsFightMode);
            _spectatorCam.transform.position = new Vector3(32 * 64f, 200f, 32 * 64f);
        }
    }
}
